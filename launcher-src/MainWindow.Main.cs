using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace BigAuraLauncher
{
    public enum StatusKind { Info, Ok, Warn, Error, Busy }

    public class PresetCardView
    {
        public SelCard Card;
        public FrameworkElement RecPill;
    }

    /// <summary>Dashboard: sidebar navigation, hero, presets, saves, settings, sticky play bar.</summary>
    public partial class MainWindow
    {
        private Grid _mainView;
        private bool _inSetup;
        private readonly List<FrameworkElement> _pages = new List<FrameworkElement>();
        private readonly List<RadioButton> _nav = new List<RadioButton>();
        private int _pageIndex = -1;
        private bool _navSync;

        // hero
        private Border _heroA, _heroB;
        private List<ImageBrush> _heroBrushes = new List<ImageBrush>();
        private int _heroFront, _heroIndex;
        private DispatcherTimer _slideTimer;
        private TextBlock _gpuChip, _vramChip, _cpuChip;
        private Border _vramChipBorder;

        // presets
        private readonly Dictionary<string, PresetCardView> _mainCards = new Dictionary<string, PresetCardView>();
        private TextBlock _recHint;
        private StackPanel _detailContent;
        private TextBlock _detailTitle, _detailWhy, _detailTip;
        private StackPanel _detailSpecs;
        private Border _detailIconHost;

        // saves page
        private TextBlock _gamePathText;
        private StatusLine _gameStatus;
        private StackPanel _savesList;
        private Spinner _savesSpinner;
        private StatusLine _savesStatus;
        private CheckBox _autoPullSwitch;
        private Button _copyBtn, _linkBtn;
        private TextBlock _dataDirText;
        private readonly List<SelCard> _mainSaveCards = new List<SelCard>();

        // settings
        private readonly List<RadioButton> _fpsSegs = new List<RadioButton>();
        private static readonly int[] FpsValues = { 30, 40, 60, 0 };
        private readonly List<RadioButton> _outResSegs = new List<RadioButton>();
        private readonly List<RadioButton> _renScaleSegs = new List<RadioButton>();
        private readonly List<RadioButton> _upscalerSegs = new List<RadioButton>();
        private TextBlock _resLiveBadge, _resPreviewText, _homeResSummary;
        private StatusLine _resWarnLine;
        private CheckBox _keepSwitch, _logsSwitch;

        // updates
        private Button _updateDownloadBtn, _updateCheckBtn;
        private TextBlock _updateCheckIcon, _updateCheckText;
        private Spinner _updateCheckSpinner;
        private Border _updateBanner;
        private TextBlock _updateBannerTitle, _updateBannerSub;

        // footer
        private SolidColorBrush _statusDot;
        private TextBlock _statusText;
        private Button _playBtn, _prepBtn;
        private TextBlock _playTitle, _playSub;

        private void ShowMain(bool animate)
        {
            _inSetup = false;
            bool first = _mainView == null;
            if (first) BuildMainView();
            SwapBody(_mainView, animate);
            ShowPage(0, false);

            UpdateHardwareUi();
            UpdateRecommendedUi();
            SelectPreset(_selectedPresetId);
            RefreshGameStatus();
            RebuildSavesLists();
            ApplyHeroImages();
            OnUpdateAvailableChanged(false);
            if (first || animate) PlayEntrance();
            UpdateAmbientAnimations();
        }

        private void PlayEntrance()
        {
            var home = (ScrollViewer)_pages[0];
            var st = (StackPanel)home.Content;
            int i = 0;
            foreach (UIElement child in st.Children)
            {
                Anim.In(child, 0, 18, 420, 60 + i * 70);
                i++;
            }
            for (int k = 0; k < _nav.Count; k++) Anim.In(_nav[k], -10, 0, 360, 80 + k * 60);
            foreach (var kv in _mainCards) Anim.In(kv.Value.Card.Root, 0, 14, 380, 260 + Array.IndexOf(_presets.Select(p => p.Id).ToArray(), kv.Key) * 70);
        }

        private void BuildMainView()
        {
            _mainView = new Grid();
            _mainView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _mainView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _mainView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            _mainView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---- sidebar ----
            var side = new DockPanel { Margin = new Thickness(0, 8, 0, 14) };
            var boost = new StackPanel();
            boost.Children.Add(new TextBlock { Text = "\uEB51", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, Foreground = WarmGradient() });
            boost.Children.Add(new TextBlock { Text = "boost\nupdate x2", FontSize = 9.5, LineHeight = 11.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextAlignment = TextAlignment.Center, Foreground = T.B(T.Muted), Opacity = 0.85, Margin = new Thickness(0, 5, 0, 0) });
            var donate = new Button { Content = boost, Height = 62, Width = 76, Padding = new Thickness(2), Foreground = T.B(T.Warn), ToolTip = "Поддержать автора и ускорить обновления x2" };
            donate.SetResourceReference(StyleProperty, "Btn.Ghost");
            donate.Click += delegate { OpenUrl(DonateUrl); };
            DockPanel.SetDock(donate, Dock.Bottom);
            side.Children.Add(donate);

            _updateDownloadBtn = BuildGreenSvgDownloadButton();
            _updateDownloadBtn.Visibility = Visibility.Collapsed;
            _updateDownloadBtn.Click += delegate { PromptOrDownloadUpdate(); };
            DockPanel.SetDock(_updateDownloadBtn, Dock.Bottom);
            side.Children.Add(_updateDownloadBtn);

            _updateCheckBtn = BuildUpdateCheckButton();
            DockPanel.SetDock(_updateCheckBtn, Dock.Bottom);
            side.Children.Add(_updateCheckBtn);

            var navStack = new StackPanel();
            AddNav(navStack, Glyph.Play, "Играть");
            AddNav(navStack, Glyph.Save, "Сейвы");
            AddNav(navStack, Glyph.Settings, "Опции");
            side.Children.Add(navStack);
            _mainView.Children.Add(side);

            var divider = new Border { Width = 1, Background = T.B(T.Line), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            _mainView.Children.Add(divider);

            // ---- pages ----
            var pagesHost = new Grid { Margin = new Thickness(26, 4, 18, 0) };
            Grid.SetColumn(pagesHost, 1);
            _pages.Add(Ui.Scroll(BuildHomePage()));
            _pages.Add(Ui.Scroll(BuildSavesPage()));
            _pages.Add(Ui.Scroll(BuildSettingsPage()));
            foreach (FrameworkElement p in _pages)
            {
                p.Visibility = Visibility.Collapsed;
                pagesHost.Children.Add(p);
            }
            _mainView.Children.Add(pagesHost);

            // ---- footer ----
            var footer = BuildFooter();
            Grid.SetRow(footer, 1);
            Grid.SetColumnSpan(footer, 2);
            _mainView.Children.Add(footer);
        }

        private void AddNav(StackPanel host, string glyph, string label)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = glyph, FontFamily = T.Icons, FontSize = 19, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) });
            var rb = new RadioButton { Content = Ui.FollowPresenter(sp), GroupName = "nav" };
            rb.SetResourceReference(StyleProperty, "Nav");
            int index = _nav.Count;
            rb.Checked += delegate { if (!_navSync) ShowPage(index, true); };
            _nav.Add(rb);
            host.Children.Add(rb);
        }

        private void ShowPage(int index, bool animate)
        {
            if (index == _pageIndex) return;
            int prev = _pageIndex;
            _pageIndex = index;
            for (int j = 0; j < _pages.Count; j++)
            {
                FrameworkElement page = _pages[j];
                int jj = j;
                if (j == index)
                {
                    page.Visibility = Visibility.Visible;
                    page.IsHitTestVisible = true;
                    if (animate) Anim.In(page, 0, 14, 320, 40);
                    else { page.BeginAnimation(OpacityProperty, null); page.Opacity = 1; }
                }
                else if (j == prev && animate)
                {
                    page.IsHitTestVisible = false;
                    Anim.Out_(page, 0, -8, 150, () => { if (_pageIndex != jj) page.Visibility = Visibility.Collapsed; });
                }
                else page.Visibility = Visibility.Collapsed;
            }
            _navSync = true;
            _nav[index].IsChecked = true;
            _navSync = false;
            if (index == 1 && !_scanningSaves) RefreshSavesStatus();
            UpdateAmbientAnimations();
        }

        // ===================== HOME =====================

        private UIElement BuildHomePage()
        {
            var st = new StackPanel { Margin = new Thickness(0, 4, 8, 24) };
            _updateBanner = BuildUpdateBanner();
            st.Children.Add(_updateBanner);
            st.Children.Add(BuildHero());

            var head = new Grid { Margin = new Thickness(0, 26, 0, 14) };
            head.Children.Add(new TextBlock { Text = "Профиль запуска", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg) });
            _recHint = new TextBlock { FontSize = 12.5, Foreground = T.B(T.Muted), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2) };
            head.Children.Add(_recHint);
            st.Children.Add(head);

            st.Children.Add(BuildPresetRow(_mainCards, id =>
            {
                SelectPreset(id);
                if (!_inSetup) SaveLauncherConfig();
            }));

            st.Children.Add(BuildQuickResolutionBar());
            st.Children.Add(BuildDetailCard());
            st.Children.Add(BuildSupportCard());
            return st;
        }

        private static LinearGradientBrush WarmGradient()
        {
            var g = new LinearGradientBrush(Color.FromRgb(0xFF, 0xB3, 0x47), Color.FromRgb(0xFF, 0x4F, 0x8B), 20);
            g.Freeze();
            return g;
        }

        /// <summary>Warm gradient pill that opens the donation page.</summary>
        private Button BuildDonateButton(string text)
        {
            var label = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(new TextBlock { Text = "\uEB52", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 15, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 9, 0) });
            label.Children.Add(new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });

            var face = new FrameworkElementFactory(typeof(Border));
            face.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
            face.SetValue(Border.BackgroundProperty, WarmGradient());
            face.SetValue(Border.PaddingProperty, new Thickness(20, 0, 22, 0));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            face.AppendChild(cp);

            var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xFF, 0x5F, 0x7E), BlurRadius = 20, ShadowDepth = 0, Opacity = 0.35 };
            var btn = new Button { Content = label, Height = 46, Cursor = System.Windows.Input.Cursors.Hand, Template = new ControlTemplate(typeof(Button)) { VisualTree = face }, Effect = glow, ToolTip = "Откроется DonationAlerts", VerticalAlignment = VerticalAlignment.Center };
            btn.MouseEnter += delegate { glow.Opacity = 0.75; };
            btn.MouseLeave += delegate { glow.Opacity = 0.35; };
            btn.Click += delegate { OpenUrl(DonateUrl); };
            return btn;
        }

        private UIElement BuildSupportCard()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Ui.IconTile(Glyph.Heart, T.Warn, 42));
            var mid = new StackPanel { Margin = new Thickness(16, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock { Text = "Поддержать автора", FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg) });
            mid.Children.Add(new TextBlock { Text = "Сборка бесплатная. Донат помогает выпускать обновления в 2 раза быстрее.", FontSize = 12.5, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetColumn(mid, 1);
            g.Children.Add(mid);
            var btn = BuildDonateButton("Ускорить обновления x2");
            Grid.SetColumn(btn, 2);
            g.Children.Add(btn);
            var card = Ui.Card(g, new Thickness(18, 16, 18, 16));
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private UIElement BuildQuickResolutionBar()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.Children.Add(Ui.IconTile(Glyph.Monitor, T.Accent2, 34));

            var mid = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock { Text = "Нативное (рендер) и выводимое разрешение", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Muted) });
            _homeResSummary = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            mid.Children.Add(_homeResSummary);
            Grid.SetColumn(mid, 1);
            g.Children.Add(mid);

            var btn = Ui.Button("Btn.Secondary", Glyph.Settings, "Изменить разрешение");
            btn.Padding = new Thickness(14, 7, 14, 7);
            btn.VerticalAlignment = VerticalAlignment.Center;
            btn.Click += delegate { ShowPage(2, true); };
            Grid.SetColumn(btn, 2);
            g.Children.Add(btn);

            var card = Ui.Card(g, new Thickness(18, 12, 18, 12));
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private UIElement BuildHero()
        {
            var g = new Grid { Height = 268 };

            var baseBg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            baseBg.GradientStops.Add(new GradientStop(T.C("#0F2A24"), 0));
            baseBg.GradientStops.Add(new GradientStop(T.C("#10161F"), 0.6));
            baseBg.GradientStops.Add(new GradientStop(T.C("#0C1016"), 1));
            baseBg.Freeze();
            g.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = baseBg });

            _heroA = new Border { CornerRadius = new CornerRadius(20), Opacity = 0 };
            _heroB = new Border { CornerRadius = new CornerRadius(20), Opacity = 0 };
            g.Children.Add(_heroA);
            g.Children.Add(_heroB);

            var side = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            side.GradientStops.Add(new GradientStop(Color.FromArgb(0xF0, 0x0B, 0x0D, 0x12), 0));
            side.GradientStops.Add(new GradientStop(Color.FromArgb(0xB0, 0x0B, 0x0D, 0x12), 0.45));
            side.GradientStops.Add(new GradientStop(Color.FromArgb(0x10, 0x0B, 0x0D, 0x12), 1));
            side.Freeze();
            var bottom = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            bottom.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x0B, 0x0D, 0x12), 0.45));
            bottom.GradientStops.Add(new GradientStop(Color.FromArgb(0xC0, 0x0B, 0x0D, 0x12), 1));
            bottom.Freeze();
            g.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = side });
            g.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = bottom });
            g.Children.Add(new Border { CornerRadius = new CornerRadius(20), BorderBrush = T.B(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1) });

            var content = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(32, 0, 32, 28) };
            var badges = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var b1 = Ui.Badge("RT OFF", T.Accent);
            b1.Margin = new Thickness(0, 0, 8, 0);
            badges.Children.Add(b1);
            badges.Children.Add(Ui.Badge("v0.7.6 · BindShape · ColdResidency", T.C("#C7CEDB")));
            content.Children.Add(badges);

            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(new TextBlock { Text = "AURA", FontFamily = T.FontBlack, FontSize = 58, Foreground = T.B(T.Fg), Margin = new Thickness(-2, -6, 0, -4) });
            title.Children.Add(new TextBlock { Text = "big-aura", FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = T.AccentGradient(), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14, 0, 0, 12) });
            content.Children.Add(title);
            content.Children.Add(new TextBlock
            {
                Text = "Оптимизированная сборка под GTX / RTX / RX — до 2× FPS без VRS-мыла и засветов.",
                FontSize = 14,
                Foreground = T.B(T.C("#B5BDCC")),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 6, 0, 16)
            });

            var chips = new WrapPanel();
            chips.Children.Add(Ui.Chip(Glyph.Monitor, _gpuSummary, T.Accent, out _gpuChip));
            _vramChipBorder = Ui.Chip(Glyph.Memory, "", T.Accent2, out _vramChip);
            _vramChipBorder.Visibility = Visibility.Collapsed;
            chips.Children.Add(_vramChipBorder);
            chips.Children.Add(Ui.Chip(Glyph.Chip, "", T.Info, out _cpuChip));
            content.Children.Add(chips);
            g.Children.Add(content);
            return g;
        }

        private UIElement BuildPresetRow(Dictionary<string, PresetCardView> target, Action<string> onPick)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < (_presets.Count + 1) / 2; i++)
            {
                if (i > 0) row.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
                row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            for (int i = 0; i < _presets.Count; i++)
            {
                PresetProfile p = _presets[i];
                PresetCardView v = BuildPresetCard(p);
                string id = p.Id;
                v.Card.Clicked += () => onPick(id);
                target[id] = v;
                Grid.SetColumn(v.Card.Root, i % 2 * 2);
                Grid.SetRow(v.Card.Root, i / 2 * 2);
                row.Children.Add(v.Card.Root);
            }
            return row;
        }

        private PresetCardView BuildPresetCard(PresetProfile p)
        {
            var st = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(Ui.IconTile(p.Glyph, T.Accent, 40));
            top.Children.Add(new TextBlock { Text = p.Title, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 1) });
            st.Children.Add(top);
            st.Children.Add(new TextBlock { Text = p.Subtitle, FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap, MinHeight = 32 });

            var tags = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var badge = Ui.Badge(p.Badge, T.Muted);
            badge.Margin = new Thickness(0, 0, 8, 0);
            tags.Children.Add(badge);
            var rec = new Border
            {
                Background = T.B(T.A(T.Accent, 0x1F)),
                BorderBrush = T.B(T.A(T.Accent, 0x55)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 3, 8, 3),
                Visibility = Visibility.Hidden,
                Child = new TextBlock { Text = "★ ДЛЯ ВАШЕГО ПК", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = T.B(T.AccentLight) }
            };
            tags.Children.Add(rec);
            st.Children.Add(tags);

            st.Children.Add(new Border { Height = 1, Background = T.B(T.Line), Margin = new Thickness(0, 12, 0, 12) });

            var stats = new Grid();
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.75, GridUnitType.Star) });
            AddStat(stats, 0, "РЕНДЕР", p.RenderText);
            AddStat(stats, 1, "VRAM", string.Format(CultureInfo.InvariantCulture, "{0:0.0} GB", p.CardBudget / 1000.0));
            AddStat(stats, 2, "ГОРОД", p.CityText);
            st.Children.Add(stats);

            var card = new SelCard(st, new Thickness(18, 16, 18, 16));
            return new PresetCardView { Card = card, RecPill = rec };
        }

        private static void AddStat(Grid g, int col, string label, string value)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = label, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = T.B(T.Subtle) });
            sp.Children.Add(new TextBlock { Text = value, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(sp, col);
            g.Children.Add(sp);
        }

        private UIElement BuildDetailCard()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _detailContent = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            _detailIconHost = new Border();
            head.Children.Add(_detailIconHost);
            _detailTitle = new TextBlock { FontSize = 16, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            head.Children.Add(_detailTitle);
            _detailContent.Children.Add(head);
            _detailWhy = new TextBlock { FontSize = 13, Foreground = T.B(T.C("#C3CAD8")), TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(0, 0, 0, 12) };
            _detailContent.Children.Add(_detailWhy);
            _detailSpecs = new StackPanel();
            _detailContent.Children.Add(_detailSpecs);
            g.Children.Add(_detailContent);

            var tipSp = new StackPanel();
            var tipHead = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            tipHead.Children.Add(Ui.Icon(Glyph.Info, 13, T.Warn));
            tipHead.Children.Add(new TextBlock { Text = "Совет", FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = T.B(T.Warn), Margin = new Thickness(8, 0, 0, 0) });
            tipSp.Children.Add(tipHead);
            _detailTip = new TextBlock { FontSize = 12.5, Foreground = T.B(T.C("#D9CFB4")), TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
            tipSp.Children.Add(_detailTip);
            var tip = new Border
            {
                Background = T.B(T.A(T.Warn, 0x0E)),
                BorderBrush = T.B(T.A(T.Warn, 0x33)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 14, 16, 14),
                VerticalAlignment = VerticalAlignment.Top,
                Child = tipSp
            };
            Grid.SetColumn(tip, 2);
            g.Children.Add(tip);

            var card = Ui.Card(g, new Thickness(22, 20, 22, 20));
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private void SelectPreset(string id)
        {
            PresetProfile p = Preset(id);
            bool changed = _selectedPresetId != p.Id || _detailTitle == null || _detailTitle.Text == "";
            _selectedPresetId = p.Id;
            foreach (var kv in _mainCards) kv.Value.Card.Selected = kv.Key == p.Id;
            foreach (var kv in _wCards) kv.Value.Card.Selected = kv.Key == p.Id;

            if (_detailTitle != null)
            {
                bool textChanged = _detailTitle.Text != p.Title + " — " + p.Subtitle;
                _detailTitle.Text = p.Title + " — " + p.Subtitle;
                _detailIconHost.Child = Ui.IconTile(p.Glyph, T.Accent, 32);
                _detailWhy.Text = p.WhySummary;
                _detailTip.Text = p.TipText;
                _detailSpecs.Children.Clear();
                foreach (string s in p.Specs)
                {
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
                    var ic = Ui.Icon(Glyph.Check, 11, T.Accent);
                    ic.Margin = new Thickness(0, 1, 10, 0);
                    row.Children.Add(ic);
                    row.Children.Add(new TextBlock { Text = s, FontSize = 12.5, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap });
                    _detailSpecs.Children.Add(row);
                }
                if (textChanged && changed) Anim.In(_detailContent, 10, 0, 280);
            }
            if (_wPresetWhy != null) _wPresetWhy.Text = p.WhySummary;
            UpdatePlaySub();
            UpdateResolutionUi();
        }

        private void UpdatePlaySub()
        {
            if (_playSub == null) return;
            _playSub.Text = Preset(_selectedPresetId).Title + " · " + FormatEffectiveResolutionShort() + " · " + (_fpsLimit == 0 ? "без лока" : FpsLimitFor(Preset(_selectedPresetId)) + " FPS");
        }

        private void UpdateResolutionUi()
        {
            string full = FormatEffectiveResolutionFull();
            if (_homeResSummary != null) _homeResSummary.Text = full;
            if (_resLiveBadge != null) _resLiveBadge.Text = FormatEffectiveResolutionShort();
            if (_resPreviewText != null)
            {
                string monitor = "";
                try
                {
                    var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                    monitor = string.Format("  ·  Экран: {0}×{1}", b.Width, b.Height);
                }
                catch { }
                _resPreviewText.Text = "Итого: " + full + monitor;
            }
            if (_resWarnLine != null)
            {
                string warn = GetResolutionWarning();
                if (string.IsNullOrEmpty(warn)) _resWarnLine.Root.Visibility = Visibility.Collapsed;
                else
                {
                    _resWarnLine.Root.Visibility = Visibility.Visible;
                    _resWarnLine.Set(Glyph.Warning, warn, T.Warn);
                }
            }
        }

        private void UpdateHardwareUi()
        {
            string cpu = string.Format("{0} потоков CPU", Environment.ProcessorCount);
            if (_gpuChip != null)
            {
                _gpuChip.Text = _gpuSummary;
                _cpuChip.Text = cpu;
                _vramChip.Text = _vramSummary;
                _vramChipBorder.Visibility = string.IsNullOrEmpty(_vramSummary) ? Visibility.Collapsed : Visibility.Visible;
            }
            if (_wGpuText != null)
                _wGpuText.Text = _gpuSummary + (string.IsNullOrEmpty(_vramSummary) ? "" : " · " + _vramSummary) + "\n" + cpu;
        }

        private void UpdateRecommendedUi()
        {
            foreach (var kv in _mainCards) kv.Value.RecPill.Visibility = kv.Key == _recommendedPresetId ? Visibility.Visible : Visibility.Hidden;
            foreach (var kv in _wCards) kv.Value.RecPill.Visibility = kv.Key == _recommendedPresetId ? Visibility.Visible : Visibility.Hidden;
            UpdateRtUi();
            string hint = "Под вашу видеокарту подходит " + Preset(_recommendedPresetId).Title;
            if (_recHint != null) _recHint.Text = hint;
            if (_wRecHint != null) _wRecHint.Text = hint;
        }

        // ---- hero slideshow (runs only while visible, focused and idle) ----

        private void LoadHeroImagesAsync()
        {
            string dir = Path.Combine(_rootDir, "docs", "screenshots");
            Task.Run(() =>
            {
                var list = new List<ImageBrush>();
                try
                {
                    if (!Directory.Exists(dir)) return list;
                    var files = Directory.GetFiles(dir, "*.jpg").Concat(Directory.GetFiles(dir, "*.png")).OrderBy(f => f).ToList();
                    // Start with the night downtown shot if present — it reads best behind the title.
                    var preferred = files.FirstOrDefault(f => f.IndexOf("downtown", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (preferred != null) { files.Remove(preferred); files.Insert(0, preferred); }
                    foreach (string f in files)
                    {
                        try
                        {
                            var bi = new BitmapImage();
                            bi.BeginInit();
                            bi.CacheOption = BitmapCacheOption.OnLoad;
                            bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                            bi.DecodePixelWidth = 1280;
                            bi.UriSource = new Uri(f);
                            bi.EndInit();
                            bi.Freeze();
                            var brush = new ImageBrush(bi) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right };
                            brush.Freeze();
                            list.Add(brush);
                        }
                        catch { }
                    }
                }
                catch { }
                return list;
            }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                _heroBrushes = t.Result ?? new List<ImageBrush>();
                ApplyHeroImages();
                ApplyWizardBanner();
                UpdateAmbientAnimations();
            })));
        }

        private void ApplyHeroImages()
        {
            if (_heroA == null || _heroBrushes.Count == 0 || _heroA.Background != null) return;
            _heroIndex = 0;
            _heroFront = 0;
            _heroA.Background = _heroBrushes[0];
            Panel.SetZIndex(_heroA, 1);
            Panel.SetZIndex(_heroB, 0);
            Anim.Fade(_heroA, 1, 900);
        }

        private void UpdateAmbientAnimations()
        {
            bool run = _mainView != null && !_inSetup && _pageIndex == 0 && IsActive &&
                       WindowState != WindowState.Minimized && !_isBusy && _heroBrushes.Count > 1;
            if (run)
            {
                if (_slideTimer == null)
                {
                    _slideTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(7) };
                    _slideTimer.Tick += delegate { NextHeroSlide(); };
                }
                if (!_slideTimer.IsEnabled) _slideTimer.Start();
            }
            else if (_slideTimer != null && _slideTimer.IsEnabled) _slideTimer.Stop();
        }

        private void NextHeroSlide()
        {
            if (_heroBrushes.Count < 2) return;
            _heroIndex = (_heroIndex + 1) % _heroBrushes.Count;
            Border front = _heroFront == 0 ? _heroA : _heroB;
            Border back = _heroFront == 0 ? _heroB : _heroA;
            back.Background = _heroBrushes[_heroIndex];
            back.BeginAnimation(OpacityProperty, null);
            back.Opacity = 0;
            Panel.SetZIndex(back, 1);
            Panel.SetZIndex(front, 0);
            Anim.Fade(back, 1, 1400, 0, () => { front.BeginAnimation(OpacityProperty, null); front.Opacity = 0; });
            _heroFront = 1 - _heroFront;
        }

        // ===================== SAVES PAGE =====================

        private UIElement BuildSavesPage()
        {
            var st = new StackPanel { Margin = new Thickness(0, 10, 8, 24) };
            st.Children.Add(Ui.SectionHeader("Игра и сохранения", "Где лежит игра и откуда подтянуть прогресс. Перед любым переносом текущие сейвы бэкапятся в save-backups."));

            // game folder
            var gg = new Grid();
            gg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            gg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            gg.Children.Add(Ui.IconTile(Glyph.Folder, T.Accent, 42));
            var gs = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            gs.Children.Add(new TextBlock { Text = "Папка игры", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            _gamePathText = new TextBlock { FontSize = 12.5, Foreground = T.B(T.Muted), FontFamily = T.FontMono, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            gs.Children.Add(_gamePathText);
            Grid.SetColumn(gs, 1);
            gg.Children.Add(gs);
            var gb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var openGame = Ui.Button("Btn.Ghost", Glyph.FolderOpen, null);
            openGame.ToolTip = "Открыть папку игры";
            openGame.Click += delegate { if (IsGameDir(_gameDir)) OpenFolder(_gameDir); };
            openGame.Margin = new Thickness(0, 0, 6, 0);
            var browse = Ui.Button("Btn.Secondary", Glyph.Folder, "Обзор…");
            browse.Click += delegate { BrowseGameDir(); };
            gb.Children.Add(openGame);
            gb.Children.Add(browse);
            Grid.SetColumn(gb, 2);
            gg.Children.Add(gb);
            var gameStack = new StackPanel();
            gameStack.Children.Add(gg);
            _gameStatus = new StatusLine();
            _gameStatus.Root.Margin = new Thickness(0, 16, 0, 0);
            gameStack.Children.Add(_gameStatus.Root);
            st.Children.Add(Ui.Card(gameStack));

            // found saves
            var ss = new StackPanel();
            var sh = new Grid();
            var sht = new StackPanel();
            sht.Children.Add(new TextBlock { Text = "Найденные сохранения", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            sht.Children.Add(new TextBlock { Text = "Автопоиск по AppData, соседним сборкам и папкам игр на дисках", FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 3, 0, 0) });
            sh.Children.Add(sht);
            var shr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _savesSpinner = new Spinner(16, T.Accent) { Margin = new Thickness(0, 0, 10, 0) };
            shr.Children.Add(_savesSpinner);
            var pick = Ui.Button("Btn.Ghost", Glyph.Folder, "Указать папку…");
            pick.Margin = new Thickness(0, 0, 6, 0);
            pick.Click += delegate { PickManualSavesFolder(); };
            shr.Children.Add(pick);
            var rescan = Ui.Button("Btn.Ghost", Glyph.Refresh, "Обновить");
            rescan.Click += delegate { RefreshSavesAsync(); };
            shr.Children.Add(rescan);
            sh.Children.Add(shr);
            ss.Children.Add(sh);
            _savesStatus = new StatusLine();
            _savesStatus.Root.Margin = new Thickness(0, 14, 0, 0);
            ss.Children.Add(_savesStatus.Root);
            _savesList = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            ss.Children.Add(_savesList);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            _copyBtn = Ui.Button("Btn.Secondary", Glyph.Copy, "Скопировать в сборку");
            _copyBtn.ToolTip = "Безопасно: копия выбранных сейвов попадёт в data\\ этой сборки";
            _copyBtn.Margin = new Thickness(0, 0, 8, 0);
            _copyBtn.Click += delegate
            {
                SaveCandidate c = SelectedSaveCandidate();
                if (c != null) ImportSavesFromCandidate(c, true);
            };
            _linkBtn = Ui.Button("Btn.Secondary", Glyph.Link, "Сделать общими");
            _linkBtn.ToolTip = "Сборка будет писать прямо в выбранную папку data (общий прогресс с другой сборкой)";
            _linkBtn.Click += delegate
            {
                SaveCandidate c = SelectedSaveCandidate();
                if (c != null && ShowDialog("Общая папка data", "Сборка будет читать и писать сейвы прямо в:\n" + c.DataRootDir + "\n\nПрогресс станет общим с другой сборкой.", Glyph.Link, T.Info, "Подключить", "Отмена"))
                    LinkSavesToCandidate(c, true);
            };
            actions.Children.Add(_copyBtn);
            actions.Children.Add(_linkBtn);
            ss.Children.Add(actions);
            var savesCard = Ui.Card(ss);
            savesCard.Margin = new Thickness(0, 14, 0, 0);
            st.Children.Add(savesCard);

            // auto-pull + active folder
            var ap = new StackPanel();
            _autoPullSwitch = Ui.Switch("Подтягивать свежие сейвы перед стартом", "Если в папке сборки пусто — перед запуском автоматически скопировать самые свежие найденные сохранения.");
            _autoPullSwitch.IsChecked = _autoPullSaves;
            _autoPullSwitch.Click += delegate { _autoPullSaves = _autoPullSwitch.IsChecked == true; SaveLauncherConfig(); };
            ap.Children.Add(_autoPullSwitch);
            ap.Children.Add(new Border { Height = 1, Background = T.B(T.Line), Margin = new Thickness(0, 16, 0, 16) });
            var ad = new Grid();
            ad.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ad.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var adt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            adt.Children.Add(new TextBlock { Text = "Активная папка data", FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            _dataDirText = new TextBlock { FontSize = 12, Foreground = T.B(T.Muted), FontFamily = T.FontMono, Margin = new Thickness(0, 4, 12, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            adt.Children.Add(_dataDirText);
            ad.Children.Add(adt);
            var openSaves = Ui.Button("Btn.Secondary", Glyph.FolderOpen, "Папка сейвов");
            openSaves.Click += delegate { OpenFolder(Path.Combine(_dataDir, "7952987A", "saves")); };
            Grid.SetColumn(openSaves, 1);
            ad.Children.Add(openSaves);
            ap.Children.Add(ad);
            var apCard = Ui.Card(ap);
            apCard.Margin = new Thickness(0, 14, 0, 0);
            st.Children.Add(apCard);
            return st;
        }

        private SelCard BuildSaveCard(SaveCandidate c)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Ui.IconTile(Glyph.Save, T.Info, 36));
            var mid = new StackPanel { Margin = new Thickness(14, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock { Text = c.SourceName, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), TextTrimming = TextTrimming.CharacterEllipsis });
            mid.Children.Add(new TextBlock { Text = c.DataRootDir, FontSize = 11.5, FontFamily = T.FontMono, Foreground = T.B(T.Subtle), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = c.DataRootDir });
            Grid.SetColumn(mid, 1);
            g.Children.Add(mid);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            right.Children.Add(new TextBlock { Text = c.SlotCount + " " + Plural(c.SlotCount, "файл", "файла", "файлов"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), HorizontalAlignment = HorizontalAlignment.Right });
            right.Children.Add(new TextBlock { Text = FriendlyDate(c.LastWrite), FontSize = 11.5, Foreground = T.B(T.Muted), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetColumn(right, 2);
            g.Children.Add(right);
            var card = new SelCard(g, new Thickness(14, 12, 14, 12));
            card.Root.Margin = new Thickness(0, 0, 0, 8);
            return card;
        }

        private static string Plural(int n, string one, string few, string many)
        {
            int m10 = n % 10, m100 = n % 100;
            if (m10 == 1 && m100 != 11) return one;
            if (m10 >= 2 && m10 <= 4 && (m100 < 10 || m100 >= 20)) return few;
            return many;
        }

        private static string FriendlyDate(DateTime t)
        {
            TimeSpan d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "только что";
            if (d.TotalHours < 1) return (int)d.TotalMinutes + " мин назад";
            if (t.Date == DateTime.Today) return "сегодня, " + t.ToString("HH:mm");
            if (t.Date == DateTime.Today.AddDays(-1)) return "вчера, " + t.ToString("HH:mm");
            return t.ToString("dd.MM.yyyy HH:mm");
        }

        private void RebuildSavesLists()
        {
            if (_savesList != null)
            {
                _savesList.Children.Clear();
                _mainSaveCards.Clear();
                for (int i = 0; i < _foundSaves.Count; i++)
                {
                    SelCard card = BuildSaveCard(_foundSaves[i]);
                    int idx = i;
                    card.Clicked += () => SelectSave(idx);
                    _mainSaveCards.Add(card);
                    _savesList.Children.Add(card.Root);
                    Anim.In(card.Root, 0, 10, 280, i * 50);
                }
                _savesList.Visibility = _foundSaves.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            RebuildWizardSaves();
            SelectSave(_selectedSaveIndex);
            RefreshSavesStatus();
        }

        private void SelectSave(int idx)
        {
            _selectedSaveIndex = idx;
            for (int i = 0; i < _mainSaveCards.Count; i++) _mainSaveCards[i].Selected = i == idx;
            for (int i = 0; i < _wSaveCards.Count; i++) _wSaveCards[i].Selected = i == idx;
            if (_wFreshCard != null) _wFreshCard.Selected = idx < 0;
            if (_copyBtn != null)
            {
                _copyBtn.IsEnabled = idx >= 0 && idx < _foundSaves.Count;
                _linkBtn.IsEnabled = _copyBtn.IsEnabled;
            }
            UpdateWizardSaveMode();
        }

        private void OnSavesScanStateChanged()
        {
            if (_savesSpinner != null) { if (_scanningSaves) _savesSpinner.Start(); else _savesSpinner.Stop(); }
            if (_wSavesSpinner != null) { if (_scanningSaves) _wSavesSpinner.Start(); else _wSavesSpinner.Stop(); }
            RefreshSavesStatus();
        }

        private void RefreshSavesStatus()
        {
            int local = ActiveSaveCount();
            if (_savesStatus != null)
            {
                if (_scanningSaves) _savesStatus.Set(Glyph.Refresh, "Ищем сохранения на ПК…", T.Muted);
                else if (local > 0) _savesStatus.Set(Glyph.Check, string.Format("В активной папке уже есть сейвы ({0} {1}). Других источников найдено: {2}.", local, Plural(local, "файл", "файла", "файлов"), _foundSaves.Count), T.Accent);
                else if (_foundSaves.Count > 0) _savesStatus.Set(Glyph.Info, string.Format("Найдено источников: {0}. При запуске свежие сейвы подтянутся автоматически — или перенесите вручную.", _foundSaves.Count), T.Warn);
                else _savesStatus.Set(Glyph.Info, "Сторонние сохранения не найдены — при запуске начнётся новая игра.", T.Muted);
                _dataDirText.Text = _dataDir;
            }
            UpdateWizardSavesHint(local);
        }

        private void RefreshGameStatus()
        {
            bool engine = File.Exists(_auraExe);
            bool game = IsGameDir(_gameDir);
            string path = game ? _gameDir : (_detectingGame ? "Ищем…" : "Не выбрана");
            string glyph; string text; Color color;
            if (!engine) { glyph = Glyph.Error; text = "Не найден engine\\aura.exe — распакуйте полный архив сборки и запускайте лаунчер из него."; color = T.Danger; }
            else if (_detectingGame && !game) { glyph = Glyph.Refresh; text = "Ищем игру на дисках…"; color = T.Muted; }
            else if (!game) { glyph = Glyph.Warning; text = "Папка игры не выбрана — нажмите «Обзор» и укажите папку с game_scarlett_master.exe."; color = T.Warn; }
            else
            {
                bool trueKeys = File.Exists(Path.Combine(_gameDir, "amd_fidelityfx_loader_xbox.dll"));
                glyph = Glyph.Check;
                text = trueKeys ? "Игра найдена · TrueKeys / loader DLL на месте. Файлы игры не изменяются." : "Игра найдена и готова к запуску. Файлы игры не изменяются.";
                color = T.Accent;
            }
            if (_gameStatus != null)
            {
                _gamePathText.Text = path;
                _gamePathText.ToolTip = game ? _gameDir : null;
                _gameStatus.Set(glyph, text, color);
            }
            if (_wGameStatus != null)
            {
                _wGamePath.Text = path;
                _wGameStatus.Set(glyph, text, color);
                if (_detectingGame) _wGameSpinner.Start(); else _wGameSpinner.Stop();
                UpdateWizardNav();
            }
            if (!_isBusy && _statusText != null && _statusText.Text == "")
            {
                if (!engine) SetStatus("Движок не найден — запуск невозможен.", StatusKind.Error);
                else if (!game && !_detectingGame) SetStatus("Укажите папку игры во вкладке «Сейвы».", StatusKind.Warn);
                else SetStatus("Готово к запуску.", StatusKind.Ok);
            }
        }

        // ===================== SETTINGS PAGE =====================

        private readonly List<RadioButton> _rtSegs = new List<RadioButton>();
        private TextBlock _rtText;

        private UIElement BuildRayTracingCard()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "Трассировка лучей (RT)", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            _rtText = new TextBlock { FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(_rtText);
            var segs = new StackPanel { Orientation = Orientation.Horizontal };
            string[] labels = { "Авто", "Вкл", "Выкл" }, values = { "auto", "on", "off" };
            for (int i = 0; i < values.Length; i++)
            {
                string v = values[i];
                var rb = new RadioButton { Content = labels[i], GroupName = "rt", IsChecked = v == _rtMode };
                rb.SetResourceReference(StyleProperty, "Seg");
                rb.Checked += delegate { _rtMode = v; if (!_inSetup) SaveLauncherConfig(); };
                _rtSegs.Add(rb);
                segs.Children.Add(rb);
            }
            sp.Children.Add(new Border
            {
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 14, 0, 0),
                Child = segs
            });
            UpdateRtUi();
            var card = Ui.Card(sp);
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private void UpdateRtUi()
        {
            if (_rtText == null) return;
            _rtText.Text = _hasHardwareRt
                ? "«Авто»: RT только в Quality. «Вкл» снижает FPS и занимает больше видеопамяти, в Ghetto не действует. Первый запуск после смены дольше: игра собирает шейдеры."
                : "Нужна видеокарта RTX, RX 6000 и новее или Intel Arc. На вашей работает облегчённый свет без RT.";
            foreach (var rb in _rtSegs) rb.IsEnabled = _hasHardwareRt;
        }

        private TextBlock _consoleText;

        private UIElement BuildConsoleCard()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "Режим консоли", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            _consoleText = new TextBlock { FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(_consoleText);
            var segs = new StackPanel { Orientation = Orientation.Horizontal };
            string[] labels = { "Xbox Series S", "Xbox Series X" }, values = { "series-s", "series-x" };
            for (int i = 0; i < values.Length; i++)
            {
                string v = values[i];
                var rb = new RadioButton { Content = labels[i], GroupName = "console", IsChecked = v == _console };
                rb.SetResourceReference(StyleProperty, "Seg");
                rb.Checked += delegate { _console = v; UpdateConsoleUi(); UpdateResolutionUi(); if (!_inSetup) SaveLauncherConfig(); };
                segs.Children.Add(rb);
            }
            sp.Children.Add(new Border
            {
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 14, 0, 0),
                Child = segs
            });
            UpdateConsoleUi();
            var card = Ui.Card(sp);
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private void UpdateConsoleUi()
        {
            if (_consoleText == null) return;
            _consoleText.Text = _console == "series-x"
                ? "Игра считает, что запущена на Series X. Режим новый, проверен мало. Нужно больше видеопамяти: на картах до 8 ГБ возможны фризы. Графику, заданную профилем, режим не повышает. Первый запуск может быть дольше."
                : "Игра считает, что запущена на Series S: меньше видеопамяти. Подходит для карт до 8 ГБ.";
        }

        private UIElement BuildCoresCard()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "Ядра процессора", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            var text = new TextBlock { FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(text);
            var segs = new StackPanel { Orientation = Orientation.Horizontal };
            string[] labels = { "Авто", "Все ядра", "Только быстрые" }, values = { "auto", "free", "fast" };
            for (int i = 0; i < values.Length; i++)
            {
                string v = values[i];
                var rb = new RadioButton { Content = labels[i], GroupName = "cores", IsChecked = v == _coresMode };
                rb.SetResourceReference(StyleProperty, "Seg");
                rb.Checked += delegate { _coresMode = v; if (!_inSetup) SaveLauncherConfig(); };
                segs.Children.Add(rb);
            }
            sp.Children.Add(new Border
            {
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 14, 0, 0),
                Child = segs
            });
            text.Text = "Для процессоров Intel с большими и малыми ядрами. «Авто»: если больших ядер четыре или меньше, игра получает все, иначе только большие. Если FPS низкий, сравните «Все ядра» и «Только быстрые» в одном месте города.";
            var card = Ui.Card(sp);
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private UIElement BuildSettingsPage()
        {
            var st = new StackPanel { Margin = new Thickness(0, 10, 8, 24) };
            st.Children.Add(Ui.SectionHeader("Настройки", "Применяются при следующем запуске игры."));

            // FPS limit
            var fp = new StackPanel();
            var fh = new Grid();
            var fht = new StackPanel();
            fht.Children.Add(new TextBlock { Text = "Лимит FPS", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            fht.Children.Add(new TextBlock { Text = "40 FPS даёт самый ровный фреймтайм на 6 GB картах. «Без лока» — для замеров.", FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
            fh.Children.Add(fht);
            fp.Children.Add(fh);
            var segHost = new Border
            {
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 14, 0, 0)
            };
            var segs = new StackPanel { Orientation = Orientation.Horizontal };
            string[] labels = { "30", "40 · реком.", "60", "Без лока" };
            for (int i = 0; i < FpsValues.Length; i++)
            {
                var rb = new RadioButton { Content = labels[i], GroupName = "fps", IsChecked = FpsValues[i] == _fpsLimit };
                rb.SetResourceReference(StyleProperty, "Seg");
                int v = FpsValues[i];
                rb.Checked += delegate { _fpsLimit = v; UpdatePlaySub(); if (!_inSetup) SaveLauncherConfig(); };
                _fpsSegs.Add(rb);
                segs.Children.Add(rb);
            }
            if (!_fpsSegs.Any(r => r.IsChecked == true)) _fpsSegs[1].IsChecked = true;
            segHost.Child = segs;
            fp.Children.Add(segHost);
            st.Children.Add(Ui.Card(fp));

            // Resolution & native render scale
            st.Children.Add(BuildResolutionSettingsCard());

            st.Children.Add(BuildConsoleCard());

            st.Children.Add(BuildRayTracingCard());

            st.Children.Add(BuildCoresCard());

            // switches
            var sw = new StackPanel();
            _keepSwitch = Ui.Switch("Сохранять мои настройки из F10", "Не перезаписывать settings.ini пресетом при запуске — оставить то, что вы поменяли в игре.");
            _keepSwitch.IsChecked = _keepSettings;
            _keepSwitch.Click += delegate { _keepSettings = _keepSwitch.IsChecked == true; SaveLauncherConfig(); UpdatePlaySub(); UpdateResolutionUi(); };
            sw.Children.Add(_keepSwitch);
            sw.Children.Add(new Border { Height = 1, Background = T.B(T.Line), Margin = new Thickness(0, 16, 0, 16) });
            _logsSwitch = Ui.Switch("Подробный тайминг-лог", "Для диагностики и разбора в ИИ. Немного нагружает CPU — в обычной игре лучше выключить.");
            _logsSwitch.IsChecked = _detailedLogs;
            _logsSwitch.Click += delegate { _detailedLogs = _logsSwitch.IsChecked == true; SaveLauncherConfig(); };
            sw.Children.Add(_logsSwitch);
            var swCard = Ui.Card(sw);
            swCard.Margin = new Thickness(0, 14, 0, 0);
            st.Children.Add(swCard);

            // tools
            var tl = new StackPanel();
            tl.Children.Add(new TextBlock { Text = "Инструменты", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 0, 0, 12) });
            var wrap = new WrapPanel();
            Action<string, string, Action> tool = (g, t, a) =>
            {
                var b = Ui.Button("Btn.Secondary", g, t);
                b.Margin = new Thickness(0, 0, 8, 8);
                b.Click += delegate { a(); };
                wrap.Children.Add(b);
            };
            tool(Glyph.Shortcut, "Ярлык на рабочий стол", () => { if (CreateDesktopShortcut()) Toast(Glyph.Check, "Ярлык «AURA (big-aura)» создан на рабочем столе", T.Accent); });
            tool(Glyph.Doc, "Папка логов", () => OpenFolder(Path.Combine(_rootDir, "logs")));
            tool(Glyph.Save, "Папка сейвов", () => OpenFolder(Path.Combine(_dataDir, "7952987A", "saves")));
            tool(Glyph.FolderOpen, "Папка сборки", () => OpenFolder(_rootDir));
            tool(Glyph.Wand, "Мастер установки", () => ShowSetup(true));
            tool(Glyph.Memory, "Файл подкачки (16 ГБ ОЗУ)", () =>
            {
                if (ShowDialog("Файл подкачки", "Задать фиксированный файл подкачки 12–24 ГБ на SSD (по объёму ОЗУ). Нужны права администратора и перезагрузка. Если ОЗУ больше 24 ГБ, ничего не изменится.", Glyph.Memory, T.Warn, "Настроить", "Отмена"))
                    RunPagefileSetup(false);
            });
            tool(Glyph.Back, "Подкачка: вернуть Windows", () =>
            {
                if (ShowDialog("Вернуть файл подкачки", "Файл подкачки снова будет выбирать Windows. Нужны права администратора и перезагрузка.", Glyph.Memory, T.Warn, "Вернуть", "Отмена"))
                    RunPagefileSetup(true);
            });
            tool(Glyph.Refresh, "Проверить обновления", () => CheckForUpdatesAsync(true));
            tl.Children.Add(wrap);
            var tlCard = Ui.Card(tl, new Thickness(20, 18, 20, 10));
            tlCard.Margin = new Thickness(0, 14, 0, 0);
            st.Children.Add(tlCard);

            // hotkeys
            var hk = new StackPanel();
            hk.Children.Add(new TextBlock { Text = "Горячие клавиши в игре", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 0, 0, 14) });
            var hkg = new UniformGrid { Columns = 3 };
            Action<string, string> key = (k, d) =>
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
                sp.Children.Add(Ui.KeyCap(k));
                sp.Children.Add(new TextBlock { Text = d, FontSize = 12.5, Foreground = T.B(T.Muted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
                hkg.Children.Add(sp);
            };
            key("F9", "FPS / VRAM оверлей");
            key("F10", "Меню настроек");
            key("F11", "Скрыть баннер");
            hk.Children.Add(hkg);
            var hkCard = Ui.Card(hk);
            hkCard.Margin = new Thickness(0, 14, 0, 0);
            st.Children.Add(hkCard);

            // support
            var sg = new Grid();
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.Children.Add(Ui.IconTile(Glyph.Heart, T.Warn, 42));
            var sgt = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            sgt.Children.Add(new TextBlock { Text = "Настройка под ваш ПК", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            sgt.Children.Add(new TextBlock { Text = "Личный пресет или готовый промпт — закиньте на чай и оставьте контакт в комментарии.", FontSize = 12, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetColumn(sgt, 1);
            sg.Children.Add(sgt);
            var donate = BuildDonateButton("На чай");
            Grid.SetColumn(donate, 2);
            sg.Children.Add(donate);
            var warmBg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            warmBg.GradientStops.Add(new GradientStop(T.A(T.Warn, 0x14), 0));
            warmBg.GradientStops.Add(new GradientStop(T.A(T.Warn, 0x04), 1));
            warmBg.Freeze();
            var support = new Border
            {
                Background = warmBg,
                BorderBrush = T.B(T.A(T.Warn, 0x33)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(20, 18, 20, 18),
                Margin = new Thickness(0, 14, 0, 0),
                Child = sg
            };
            st.Children.Add(support);

            st.Children.Add(new TextBlock
            {
                Text = "big-aura launcher v" + Version + "  ·  сборка " + _rootDir,
                FontSize = 11.5,
                Foreground = T.B(T.Subtle),
                Margin = new Thickness(2, 16, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            return st;
        }

        // ===================== FOOTER =====================

        private UIElement BuildFooter()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new Grid { VerticalAlignment = VerticalAlignment.Center };
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _statusDot = T.M(T.Muted);
            var dotHalo = new Grid { Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 10, 0) };
            dotHalo.Children.Add(new Ellipse { Width = 16, Height = 16, Fill = _statusDot, Opacity = 0.18 });
            dotHalo.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = _statusDot });
            left.Children.Add(dotHalo);
            var lt = new StackPanel();
            _statusText = new TextBlock { Text = "", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), TextTrimming = TextTrimming.CharacterEllipsis };
            lt.Children.Add(_statusText);
            var hints = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            Action<string, string> hint = (k, d) =>
            {
                hints.Children.Add(new Border
                {
                    Background = T.B(T.Surface),
                    BorderBrush = T.B(T.Border),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(5, 0, 5, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = k, FontSize = 10.5, FontFamily = T.FontMono, Foreground = T.B(T.Muted) }
                });
                hints.Children.Add(new TextBlock { Text = d, FontSize = 11.5, Foreground = T.B(T.Subtle), Margin = new Thickness(6, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center });
            };
            hint("F9", "оверлей");
            hint("F10", "настройки");
            hint("F11", "баннер");
            lt.Children.Add(hints);
            Grid.SetColumn(lt, 1);
            left.Children.Add(lt);
            g.Children.Add(left);
            return BuildFooterRest(g);
        }

        private static System.Windows.Shapes.Path CreateSvgDownloadGlyph(double size, Color color)
        {
            var p = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M12 3V15M12 15L7 10M12 15L17 10M4 17V19C4 20.1 4.9 21 6 21H18C19.1 21 20 20.1 20 19V17"),
                Stroke = T.B(color),
                StrokeThickness = 2.1,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform
            };
            return p;
        }

        private Button BuildGreenSvgDownloadButton()
        {
            var box = new Grid { Width = 38, Height = 38 };
            var bg = new Border
            {
                Background = T.B(T.A(T.Accent, 0x22)),
                BorderBrush = T.B(T.A(T.Accent, 0x99)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Child = new Viewbox
                {
                    Width = 18,
                    Height = 18,
                    Child = CreateSvgDownloadGlyph(18, T.Accent)
                }
            };
            var dot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = T.B(T.AccentLight),
                Stroke = T.B(T.Rail),
                StrokeThickness = 1.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -2, -2, 0)
            };
            box.Children.Add(bg);
            box.Children.Add(dot);

            var btn = new Button
            {
                Content = box,
                Width = 60,
                Height = 46,
                Margin = new Thickness(0, 0, 0, 6),
                ToolTip = "Доступно обновление — нажмите, чтобы скачать"
            };
            btn.SetResourceReference(StyleProperty, "Btn.Ghost");
            return btn;
        }

        /// <summary>Always in the sidebar; the green download button takes its place once an update is found.</summary>
        private Button BuildUpdateCheckButton()
        {
            var icon = new Grid { Height = 20 };
            _updateCheckIcon = new TextBlock { Text = Glyph.Refresh, FontFamily = T.Icons, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _updateCheckSpinner = new Spinner(18, T.Accent) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            icon.Children.Add(_updateCheckIcon);
            icon.Children.Add(_updateCheckSpinner);
            _updateCheckText = new TextBlock { FontSize = 9.5, LineHeight = 11.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 5, 0, 0) };
            var sp = new StackPanel();
            sp.Children.Add(icon);
            sp.Children.Add(_updateCheckText);
            var btn = new Button { Content = sp, Height = 62, Width = 76, Padding = new Thickness(2), Margin = new Thickness(0, 0, 0, 6), ToolTip = "Проверить обновления на GitHub (сейчас v" + Version + ")" };
            btn.SetResourceReference(StyleProperty, "Btn.Ghost");
            btn.Click += delegate { CheckForUpdatesAsync(true); };
            _updateCheckText.Text = UpdateCheckLabel;
            return btn;
        }

        private const string UpdateCheckLabel = "Проверить\nобновления";

        private void SetUpdateCheckBusy(bool busy)
        {
            if (_updateCheckBtn == null) return;
            _updateCheckBtn.IsEnabled = !busy;
            _updateCheckIcon.Visibility = busy ? Visibility.Hidden : Visibility.Visible;
            _updateCheckText.Text = busy ? "Проверяем\nGitHub…" : UpdateCheckLabel;
            if (busy) _updateCheckSpinner.Start(); else _updateCheckSpinner.Stop();
        }

        private Border BuildUpdateBanner()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBox = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(10),
                Background = T.B(T.A(T.Accent, 0x20)),
                BorderBrush = T.B(T.A(T.Accent, 0x55)),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Viewbox { Width = 18, Height = 18, Child = CreateSvgDownloadGlyph(18, T.Accent) }
            };
            g.Children.Add(iconBox);

            var texts = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            _updateBannerTitle = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg) };
            _updateBannerSub = new TextBlock { FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            texts.Children.Add(_updateBannerTitle);
            texts.Children.Add(_updateBannerSub);
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var goBtn = Ui.Button("Btn.Primary", null, "Обновиться");
            goBtn.Padding = new Thickness(14, 7, 14, 7);
            goBtn.Margin = new Thickness(0, 0, 8, 0);
            goBtn.Click += delegate { if (_availableUpdate != null) DownloadAndApplyUpdate(_availableUpdate); };

            var muteBtn = Ui.Button("Btn.Ghost", null, "Больше не показывать");
            muteBtn.Margin = new Thickness(0, 0, 4, 0);
            muteBtn.Click += delegate { DismissUpdateBanner(true); };

            var closeBtn = Ui.Button("Btn.Ghost", Glyph.Close, null);
            closeBtn.ToolTip = "Скрыть до следующего запуска";
            closeBtn.Click += delegate { DismissUpdateBanner(false); };

            btns.Children.Add(goBtn);
            btns.Children.Add(muteBtn);
            btns.Children.Add(closeBtn);
            Grid.SetColumn(btns, 2);
            g.Children.Add(btns);

            var bannerBg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            bannerBg.GradientStops.Add(new GradientStop(T.A(T.Accent, 0x1A), 0));
            bannerBg.GradientStops.Add(new GradientStop(T.A(T.Accent, 0x06), 1));
            bannerBg.Freeze();

            return new Border
            {
                Background = bannerBg,
                BorderBrush = T.B(T.A(T.Accent, 0x55)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 14),
                Visibility = Visibility.Collapsed,
                Child = g
            };
        }

        private void OnUpdateAvailableChanged(bool showBannerNow)
        {
            if (_updateCheckBtn != null) _updateCheckBtn.Visibility = _availableUpdate == null ? Visibility.Visible : Visibility.Collapsed;
            if (_availableUpdate == null)
            {
                if (_updateDownloadBtn != null) _updateDownloadBtn.Visibility = Visibility.Collapsed;
                if (_updateBanner != null) _updateBanner.Visibility = Visibility.Collapsed;
                return;
            }

            if (_updateDownloadBtn != null)
            {
                _updateDownloadBtn.ToolTip = string.Format("Доступна новая версия {0} — нажмите, чтобы скачать обновление", _availableUpdate.TagName);
                if (_updateDownloadBtn.Visibility != Visibility.Visible)
                {
                    _updateDownloadBtn.Visibility = Visibility.Visible;
                    Anim.In(_updateDownloadBtn, 0, 8, 280);
                }
            }

            bool dismissed = string.Equals(_availableUpdate.TagName, _dismissedUpdateTag, StringComparison.OrdinalIgnoreCase);
            if (_updateBanner != null && (showBannerNow || !dismissed))
            {
                _updateBannerTitle.Text = string.Format("Доступно обновление {0} (сейчас v{1})", _availableUpdate.TagName, Version);
                string firstLine = (_availableUpdate.Notes ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim().TrimStart('#', '-', '*', ' ')).FirstOrDefault(l => l.Length > 0);
                _updateBannerSub.Text = !string.IsNullOrEmpty(firstLine)
                    ? firstLine
                    : "Сейвы, кэш и ваши настройки останутся нетронутыми.";
                if (_updateBanner.Visibility != Visibility.Visible)
                {
                    _updateBanner.Visibility = Visibility.Visible;
                    Anim.In(_updateBanner, 0, -10, 320);
                }
            }
        }

        private UIElement BuildFooterRest(Grid g)
        {

            _prepBtn = new Button { Content = Ui.IconLabel(Glyph.Flame, "Прогреть шейдеры"), Height = 52, Padding = new Thickness(20, 0, 20, 0), ToolTip = "Скомпилировать шейдеры заранее (~2–5 мин) — меньше фризов в первой сессии" };
            _prepBtn.SetResourceReference(StyleProperty, "Btn.Secondary");
            _prepBtn.Click += delegate { PrepareShaders(); };
            _prepBtn.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_prepBtn, 1);
            g.Children.Add(_prepBtn);

            var pc = new StackPanel { Orientation = Orientation.Horizontal };
            pc.Children.Add(new TextBlock { Text = Glyph.Play, FontFamily = T.Icons, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            var pt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _playTitle = new TextBlock { Text = "ИГРАТЬ", FontSize = 17, FontWeight = FontWeights.Black };
            _playSub = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Opacity = 0.72, Margin = new Thickness(0, -1, 0, 0) };
            pt.Children.Add(_playTitle);
            pt.Children.Add(_playSub);
            pc.Children.Add(pt);
            _playBtn = new Button { Content = pc, MinWidth = 220, Height = 56, Padding = new Thickness(26, 0, 30, 0), IsDefault = false };
            _playBtn.SetResourceReference(StyleProperty, "Btn.Primary");
            _playBtn.Click += delegate { Play(); };
            Grid.SetColumn(_playBtn, 3);
            g.Children.Add(_playBtn);

            var footer = new Border
            {
                Background = T.B(T.Rail),
                BorderBrush = T.B(T.Line),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(26, 14, 22, 16),
                Child = g
            };
            UpdatePlaySub();
            UpdateResolutionUi();
            return footer;
        }

        private Border BuildResolutionSettingsCard()
        {
            var root = new StackPanel();

            var hdr = new Grid();
            var ht = new StackPanel();
            ht.Children.Add(new TextBlock { Text = "Разрешение и апскейл", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            ht.Children.Add(new TextBlock { Text = "Можно отдельно задать выводимое разрешение окна/экрана и внутреннее (нативное) разрешение рендера.", FontSize = 12, Foreground = T.B(T.Muted), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
            hdr.Children.Add(ht);

            var badgeBorder = new Border
            {
                Background = T.B(T.A(T.Accent, 0x1E)),
                BorderBrush = T.B(T.A(T.Accent, 0x55)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            _resLiveBadge = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = T.B(T.AccentLight) };
            badgeBorder.Child = _resLiveBadge;
            hdr.Children.Add(badgeBorder);
            root.Children.Add(hdr);

            // 1. Output resolution
            root.Children.Add(new TextBlock { Text = "Выводимое разрешение (экран)", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 16, 0, 6) });
            var outItems = new[]
            {
                Tuple.Create("auto", "По профилю (1080p)"),
                Tuple.Create("1280x720", "720p (1280×720)"),
                Tuple.Create("1664x936", "900p (1664×936)"),
                Tuple.Create("1920x1080", "1080p (1920×1080)"),
                Tuple.Create("2560x1440", "1440p (2560×1440)"),
                Tuple.Create("3840x2160", "4K (3840×2160)"),
                Tuple.Create("1280x800", "1280×800"),
                Tuple.Create("1680x1050", "1680×1050"),
                Tuple.Create("1920x1200", "1920×1200"),
                Tuple.Create("2560x1600", "2560×1600"),
                Tuple.Create("3440x1440", "3440×1440 (21:9)")
            };
            root.Children.Add(BuildWrapSegGroup("outres", outItems, _outputResolution, _outResSegs, val =>
            {
                _outputResolution = val;
                SaveLauncherConfig();
                UpdatePlaySub();
                UpdateResolutionUi();
            }));

            // 2. Native / internal render scale
            root.Children.Add(new TextBlock { Text = "Нативное / внутреннее разрешение (рендер)", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 14, 0, 6) });
            var scaleItems = new[]
            {
                Tuple.Create("auto", "По профилю"),
                Tuple.Create("1.0", "100% Натив"),
                Tuple.Create("0.77", "77% Ultra Q"),
                Tuple.Create("0.667", "67% Quality"),
                Tuple.Create("0.58", "58% Balanced"),
                Tuple.Create("0.5", "50% Perf"),
                Tuple.Create("0.333", "33% Ultra Perf")
            };
            root.Children.Add(BuildWrapSegGroup("renscale", scaleItems, _renderScale, _renScaleSegs, val =>
            {
                _renderScale = val;
                SaveLauncherConfig();
                UpdatePlaySub();
                UpdateResolutionUi();
            }));

            // 3. Upscaler backend
            root.Children.Add(new TextBlock { Text = "Апскейлер", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 14, 0, 6) });
            var upItems = new[]
            {
                Tuple.Create("auto", "По профилю (FSR)"),
                Tuple.Create("fsr", "FSR"),
                Tuple.Create("dlss", "DLSS"),
                Tuple.Create("xess", "XeSS"),
                Tuple.Create("off", "TAAU (выкл)")
            };
            root.Children.Add(BuildWrapSegGroup("upscaler", upItems, _upscaler, _upscalerSegs, val =>
            {
                _upscaler = val;
                SaveLauncherConfig();
                UpdatePlaySub();
                UpdateResolutionUi();
            }));

            _resPreviewText = new TextBlock { FontSize = 12, FontFamily = T.FontMono, Foreground = T.B(T.Accent2), Margin = new Thickness(0, 14, 0, 0), TextWrapping = TextWrapping.Wrap };
            root.Children.Add(_resPreviewText);

            _resWarnLine = new StatusLine();
            _resWarnLine.Root.Margin = new Thickness(0, 10, 0, 0);
            _resWarnLine.Root.Visibility = Visibility.Collapsed;
            root.Children.Add(_resWarnLine.Root);

            var card = Ui.Card(root);
            card.Margin = new Thickness(0, 14, 0, 0);
            return card;
        }

        private Border BuildWrapSegGroup(string groupName, Tuple<string, string>[] items, string currentVal, List<RadioButton> bucket, Action<string> onPick)
        {
            var host = new Border
            {
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4)
            };
            var wrap = new WrapPanel();
            bool any = false;
            foreach (var item in items)
            {
                string val = item.Item1;
                bool matched = string.Equals(val, currentVal, StringComparison.OrdinalIgnoreCase);
                if (matched) any = true;
                var rb = new RadioButton
                {
                    Content = item.Item2,
                    GroupName = groupName,
                    IsChecked = matched,
                    Height = 32,
                    Padding = new Thickness(12, 0, 12, 0),
                    FontSize = 12.2,
                    Margin = new Thickness(0, 1, 2, 1)
                };
                rb.SetResourceReference(StyleProperty, "Seg");
                rb.Checked += delegate { onPick(val); };
                bucket.Add(rb);
                wrap.Children.Add(rb);
            }
            if (!any && bucket.Count > 0) bucket[0].IsChecked = true;
            host.Child = wrap;
            return host;
        }

        private void SetStatus(string text, StatusKind kind)
        {
            if (_statusText == null) return;
            Color c = kind == StatusKind.Ok ? T.Accent : kind == StatusKind.Warn ? T.Warn : kind == StatusKind.Error ? T.Danger : kind == StatusKind.Busy ? T.Accent2 : T.Muted;
            Anim.Color(_statusDot, c, 300);
            if (_statusText.Text != text)
            {
                _statusText.Text = text;
                _statusText.ToolTip = text;
                Anim.In(_statusText, 0, 6, 260);
            }
        }

        private void SetBusy(bool busy, bool inGame, string status, StatusKind kind = StatusKind.Info)
        {
            _isBusy = busy;
            if (_playBtn != null)
            {
                _playBtn.IsEnabled = !busy;
                _prepBtn.IsEnabled = !busy;
                string title = inGame ? "В ИГРЕ" : busy ? "ПОДОЖДИТЕ" : "ИГРАТЬ";
                if (_playTitle.Text != title) { _playTitle.Text = title; Anim.In(_playTitle, 0, 6, 240); }
            }
            SetStatus(status, busy ? StatusKind.Busy : kind);
            UpdateAmbientAnimations();
        }
    }
}
