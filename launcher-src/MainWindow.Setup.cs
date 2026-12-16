using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace BigAuraLauncher
{
    /// <summary>First-run installer wizard: welcome → game folder → saves → profile → finish.</summary>
    public partial class MainWindow
    {
        private class StepView
        {
            public SolidColorBrush CircleBg, CircleBd, TitleFg, LineBg;
            public TextBlock Number, Check;
            public int State = -1;
        }

        private static readonly string[] StepTitles = { "Добро пожаловать", "Папка игры", "Сохранения", "Профиль", "Готово" };
        private static readonly string[] StepSubs = { "Что сделает мастер", "game_scarlett_master.exe", "Перенос прогресса", "Под вашу видеокарту", "Ярлык и прогрев" };

        private Grid _setupView;
        private readonly List<FrameworkElement> _wPages = new List<FrameworkElement>();
        private readonly List<StepView> _wSteps = new List<StepView>();
        private int _wIndex = -1;
        private Button _wBack, _wNext;
        private TextBlock _wNextText, _wStepLabel;

        private Border _wBanner;
        private TextBlock _wGpuText;
        private StatusLine _wEngineWarn;

        private TextBlock _wGamePath;
        private StatusLine _wGameStatus;
        private Spinner _wGameSpinner;

        private StackPanel _wSavesList;
        private Spinner _wSavesSpinner;
        private TextBlock _wSavesHint;
        private readonly List<SelCard> _wSaveCards = new List<SelCard>();
        private SelCard _wFreshCard;
        private FrameworkElement _wModeRow;
        private RadioButton _wModeCopy, _wModeLink;
        private TextBlock _wModeDesc;

        private readonly Dictionary<string, PresetCardView> _wCards = new Dictionary<string, PresetCardView>();
        private TextBlock _wRecHint, _wPresetWhy;

        private CheckBox _wShortcut, _wPrepare;
        private StackPanel _wSummary;

        private void ShowSetup(bool animate)
        {
            _inSetup = true;
            if (_setupView == null) BuildSetupView();
            UpdateAmbientAnimations();
            SwapBody(_setupView, animate);
            _wIndex = -1;
            GoStep(0, false);
            Anim.In(_wPages[0], 0, 18, 420, 120);

            UpdateHardwareUi();
            UpdateRecommendedUi();
            SelectPreset(_selectedPresetId);
            RefreshGameStatus();
            RebuildSavesLists();
            ApplyWizardBanner();
        }

        private void BuildSetupView()
        {
            _setupView = new Grid();
            _setupView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(272) });
            _setupView.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ---- stepper rail ----
            var rail = new DockPanel { Margin = new Thickness(28, 18, 22, 22) };
            var brand = new StackPanel { Margin = new Thickness(0, 0, 0, 34) };
            DockPanel.SetDock(brand, Dock.Top);
            brand.Children.Add(new TextBlock { Text = "Установка", FontSize = 24, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg) });
            brand.Children.Add(new TextBlock { Text = "big-aura · RT OFF edition", FontSize = 12.5, Foreground = T.B(T.Muted), Margin = new Thickness(0, 4, 0, 0) });
            rail.Children.Add(brand);

            var hw = new StackPanel();
            DockPanel.SetDock(hw, Dock.Bottom);
            hw.Children.Add(Ui.Caption("Ваше железо"));
            _wGpuText = new TextBlock { FontSize = 12, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, LineHeight = 18, Text = _gpuSummary };
            hw.Children.Add(_wGpuText);
            rail.Children.Add(hw);

            var steps = new StackPanel();
            for (int i = 0; i < StepTitles.Length; i++) steps.Children.Add(BuildStep(i));
            rail.Children.Add(steps);

            var railBorder = new Border { Background = T.B(T.A(T.Rail, 0xE6)), BorderBrush = T.B(T.Line), BorderThickness = new Thickness(0, 1, 1, 0), Child = rail };
            _setupView.Children.Add(railBorder);

            // ---- content ----
            var right = new Grid { Margin = new Thickness(40, 8, 34, 0) };
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(right, 1);

            var host = new Grid { ClipToBounds = true };
            _wPages.Add(Ui.Scroll(BuildWelcomeStep()));
            _wPages.Add(Ui.Scroll(BuildGameStep()));
            _wPages.Add(Ui.Scroll(BuildSavesStep()));
            _wPages.Add(Ui.Scroll(BuildProfileStep()));
            _wPages.Add(Ui.Scroll(BuildFinishStep()));
            foreach (FrameworkElement p in _wPages) { p.Visibility = Visibility.Collapsed; host.Children.Add(p); }
            right.Children.Add(host);

            var nav = new Grid { Margin = new Thickness(0, 0, 0, 22) };
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _wBack = Ui.Button("Btn.Ghost", Glyph.Back, "Назад");
            _wBack.Height = 44;
            _wBack.Click += delegate { if (_wIndex > 0) GoStep(_wIndex - 1, true); };
            nav.Children.Add(_wBack);
            _wStepLabel = new TextBlock { FontSize = 12.5, Foreground = T.B(T.Subtle), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_wStepLabel, 2);
            nav.Children.Add(_wStepLabel);
            var nc = new StackPanel { Orientation = Orientation.Horizontal };
            _wNextText = new TextBlock { Text = "Далее", VerticalAlignment = VerticalAlignment.Center };
            nc.Children.Add(_wNextText);
            nc.Children.Add(new TextBlock { Text = Glyph.Forward, FontFamily = T.Icons, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 1, 0, 0) });
            _wNext = new Button { Content = nc, Height = 46, MinWidth = 150, FontSize = 14, Padding = new Thickness(24, 0, 24, 0) };
            _wNext.SetResourceReference(StyleProperty, "Btn.Primary");
            _wNext.Click += delegate { WizardNext(); };
            Grid.SetColumn(_wNext, 4);
            nav.Children.Add(_wNext);
            var navBorder = new Border { BorderBrush = T.B(T.Line), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 16, 0, 0), Child = nav };
            Grid.SetRow(navBorder, 1);
            right.Children.Add(navBorder);
            _setupView.Children.Add(right);
        }

        private UIElement BuildStep(int i)
        {
            var sv = new StepView
            {
                CircleBg = T.M(T.Surface),
                CircleBd = T.M(T.Border),
                TitleFg = T.M(T.Subtle),
                LineBg = T.M(T.Border)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(i < StepTitles.Length - 1 ? 26 : 0) });

            var circle = new Grid { Width = 32, Height = 32 };
            circle.Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = sv.CircleBg, BorderBrush = sv.CircleBd, BorderThickness = new Thickness(1.5) });
            sv.Number = new TextBlock { Text = (i + 1).ToString(), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = sv.TitleFg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sv.Check = new TextBlock { Text = Glyph.Check, FontFamily = T.Icons, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = T.B(T.C("#03140D")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = 0 };
            circle.Children.Add(sv.Number);
            circle.Children.Add(sv.Check);
            g.Children.Add(circle);

            var txt = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = StepTitles[i], FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = sv.TitleFg });
            txt.Children.Add(new TextBlock { Text = StepSubs[i], FontSize = 11.5, Foreground = T.B(T.Subtle), Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);

            if (i < StepTitles.Length - 1)
            {
                var line = new Border { Width = 2, CornerRadius = new CornerRadius(1), Background = sv.LineBg, Margin = new Thickness(0, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Center };
                Grid.SetRow(line, 1);
                g.Children.Add(line);
            }
            _wSteps.Add(sv);
            return g;
        }

        private void UpdateSteps()
        {
            for (int i = 0; i < _wSteps.Count; i++)
            {
                StepView s = _wSteps[i];
                int state = i < _wIndex ? 2 : i == _wIndex ? 1 : 0;
                if (s.State == state) continue;
                s.State = state;
                Anim.Color(s.CircleBg, state == 2 ? T.Accent : state == 1 ? T.SelectedBg : T.Surface, 300);
                Anim.Color(s.CircleBd, state == 0 ? T.Border : T.Accent, 300);
                Anim.Color(s.TitleFg, state == 1 ? T.Fg : state == 2 ? T.C("#C3CAD8") : T.Subtle, 300);
                Anim.Color(s.LineBg, state == 2 ? T.A(T.Accent, 0x99) : T.Border, 400);
                Anim.Fade(s.Number, state == 2 ? 0 : 1, 200);
                Anim.Fade(s.Check, state == 2 ? 1 : 0, 220);
                if (state == 2) Anim.Pop(s.Check, 0.4, 360);
                s.Number.Foreground = state == 1 ? T.B(T.AccentLight) : T.B(T.Subtle);
            }
        }

        private void GoStep(int i, bool animate)
        {
            if (i == _wIndex) return;
            int prev = _wIndex;
            int dir = i > prev ? 1 : -1;
            _wIndex = i;
            for (int j = 0; j < _wPages.Count; j++)
            {
                FrameworkElement page = _wPages[j];
                int jj = j;
                if (j == i)
                {
                    page.Visibility = Visibility.Visible;
                    page.IsHitTestVisible = true;
                    ((ScrollViewer)page).ScrollToTop();
                    if (animate) Anim.In(page, 46 * dir, 0, 360, 40);
                    else { page.BeginAnimation(OpacityProperty, null); page.Opacity = 1; Anim.Translate(page).BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, null); }
                }
                else if (j == prev && animate)
                {
                    page.IsHitTestVisible = false;
                    Anim.Out_(page, -36 * dir, 0, 180, () => { if (_wIndex != jj) page.Visibility = Visibility.Collapsed; });
                }
                else page.Visibility = Visibility.Collapsed;
            }
            if (i == 4) FillSummary();
            UpdateSteps();
            UpdateWizardNav();
        }

        private void UpdateWizardNav()
        {
            if (_wNext == null || _wIndex < 0) return;
            _wBack.Visibility = _wIndex == 0 ? Visibility.Hidden : Visibility.Visible;
            _wStepLabel.Text = string.Format("Шаг {0} из {1}", _wIndex + 1, StepTitles.Length);
            _wNextText.Text = _wIndex == 0 ? "Начать" : _wIndex == StepTitles.Length - 1 ? "Завершить" : "Далее";
            bool can = true;
            if (_wIndex == 1) can = IsGameDir(_gameDir);
            _wNext.IsEnabled = can;
        }

        private void WizardNext()
        {
            if (_wIndex < StepTitles.Length - 1) GoStep(_wIndex + 1, true);
            else FinishSetup();
        }

        // ---------- step pages ----------

        private UIElement BuildWelcomeStep()
        {
            var st = new StackPanel { Margin = new Thickness(0, 10, 8, 20) };

            var banner = new Grid { Height = 190 };
            var baseBg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            baseBg.GradientStops.Add(new GradientStop(T.C("#0F2A24"), 0));
            baseBg.GradientStops.Add(new GradientStop(T.C("#10161F"), 1));
            baseBg.Freeze();
            banner.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = baseBg });
            _wBanner = new Border { CornerRadius = new CornerRadius(20), Opacity = 0 };
            banner.Children.Add(_wBanner);
            var shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0xEE, 0x0B, 0x0D, 0x12), 0));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0x0B, 0x0D, 0x12), 1));
            shade.Freeze();
            banner.Children.Add(new Border { CornerRadius = new CornerRadius(20), Background = shade });
            banner.Children.Add(new Border { CornerRadius = new CornerRadius(20), BorderBrush = T.B(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1) });
            var bc = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(28, 0, 0, 26) };
            bc.Children.Add(BuildLogo(54));
            var bct = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            bct.Children.Add(new TextBlock { Text = "AURA", FontFamily = T.FontBlack, FontSize = 34, Foreground = T.B(T.Fg), Margin = new Thickness(0, -4, 0, -4) });
            bct.Children.Add(new TextBlock { Text = "big-aura · оптимизированная сборка", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = T.AccentGradient() });
            bc.Children.Add(bct);
            banner.Children.Add(bc);
            st.Children.Add(banner);

            st.Children.Add(new TextBlock { Text = "Добро пожаловать", FontSize = 28, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 26, 0, 8) });
            st.Children.Add(new TextBlock
            {
                Text = "Мастер за минуту подготовит сборку: найдёт игру, перенесёт сохранения и подберёт профиль под вашу видеокарту. Файлы самой игры не изменяются — кэш, сейвы и логи живут в папке сборки.",
                FontSize = 14,
                Foreground = T.B(T.Muted),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 21,
                MaxWidth = 680,
                HorizontalAlignment = HorizontalAlignment.Left
            });

            var feats = new Grid { Margin = new Thickness(0, 22, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) feats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                feats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
            AddFeature(feats, 0, Glyph.Folder, "Найдём игру", "Автопоиск game_scarlett_master.exe на всех дисках");
            AddFeature(feats, 2, Glyph.Save, "Перенесём сейвы", "Из других сборок — с бэкапом текущих");
            AddFeature(feats, 4, Glyph.Bolt, "Подберём профиль", "По модели видеокарты и объёму VRAM");
            st.Children.Add(feats);

            _wEngineWarn = new StatusLine();
            _wEngineWarn.Root.Margin = new Thickness(0, 18, 0, 0);
            if (!File.Exists(_auraExe))
                _wEngineWarn.Set(Glyph.Error, "Не найдена папка engine\\aura.exe рядом с лаунчером. Распакуйте полный архив сборки — без движка игра не запустится.", T.Danger);
            else _wEngineWarn.Root.Visibility = Visibility.Collapsed;
            st.Children.Add(_wEngineWarn.Root);
            return st;
        }

        private static void AddFeature(Grid g, int col, string glyph, string title, string desc)
        {
            var sp = new StackPanel();
            sp.Children.Add(Ui.IconTile(glyph, T.Accent, 36));
            sp.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), Margin = new Thickness(0, 12, 0, 4) });
            sp.Children.Add(new TextBlock { Text = desc, FontSize = 12, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap });
            var card = Ui.Card(sp, new Thickness(16, 16, 16, 16));
            Grid.SetColumn(card, col);
            g.Children.Add(card);
        }

        private void ApplyWizardBanner()
        {
            if (_wBanner == null || _heroBrushes.Count == 0 || _wBanner.Background != null) return;
            _wBanner.Background = _heroBrushes[0];
            Anim.Fade(_wBanner, 1, 900);
        }

        private UIElement BuildGameStep()
        {
            var st = new StackPanel { Margin = new Thickness(0, 14, 8, 20) };
            st.Children.Add(Ui.SectionHeader("Где установлена игра?", "Нужна папка, в которой лежит game_scarlett_master.exe. Мы уже попробовали найти её сами."));

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Ui.IconTile(Glyph.Folder, T.Accent, 46));
            var mid = new StackPanel { Margin = new Thickness(16, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(Ui.Caption("Папка игры"));
            _wGamePath = new TextBlock { FontSize = 13.5, FontFamily = T.FontMono, Foreground = T.B(T.Fg), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, -4, 0, 0) };
            mid.Children.Add(_wGamePath);
            Grid.SetColumn(mid, 1);
            g.Children.Add(mid);
            var rb = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _wGameSpinner = new Spinner(18, T.Accent) { Margin = new Thickness(0, 0, 12, 0) };
            rb.Children.Add(_wGameSpinner);
            var browse = Ui.Button("Btn.Secondary", Glyph.Folder, "Выбрать папку…");
            browse.Click += delegate { BrowseGameDir(); };
            rb.Children.Add(browse);
            Grid.SetColumn(rb, 2);
            g.Children.Add(rb);
            var cs = new StackPanel();
            cs.Children.Add(g);
            _wGameStatus = new StatusLine();
            _wGameStatus.Root.Margin = new Thickness(0, 16, 0, 0);
            cs.Children.Add(_wGameStatus.Root);
            st.Children.Add(Ui.Card(cs, new Thickness(22, 20, 22, 20)));

            var tip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 18, 0, 0) };
            tip.Children.Add(Ui.Icon(Glyph.Info, 13, T.Subtle));
            tip.Children.Add(new TextBlock { Text = "Обычно это папка …\\Game. Можно выбрать и родительскую — мы заглянем внутрь.", FontSize = 12.5, Foreground = T.B(T.Subtle), Margin = new Thickness(10, 0, 0, 0), TextWrapping = TextWrapping.Wrap });
            st.Children.Add(tip);
            return st;
        }

        private UIElement BuildSavesStep()
        {
            var st = new StackPanel { Margin = new Thickness(0, 14, 8, 20) };
            st.Children.Add(Ui.SectionHeader("Сохранения", "Если играли в другой сборке — продолжите с того же места. Текущие сейвы сборки перед переносом бэкапятся."));

            var head = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            _wSavesHint = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.C("#C3CAD8")), VerticalAlignment = VerticalAlignment.Center };
            head.Children.Add(_wSavesHint);
            var hr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _wSavesSpinner = new Spinner(16, T.Accent) { Margin = new Thickness(0, 0, 10, 0) };
            hr.Children.Add(_wSavesSpinner);
            var pick = Ui.Button("Btn.Ghost", Glyph.Folder, "Указать папку…");
            pick.Margin = new Thickness(0, 0, 6, 0);
            pick.Click += delegate { PickManualSavesFolder(); };
            hr.Children.Add(pick);
            var rescan = Ui.Button("Btn.Ghost", Glyph.Refresh, "Обновить");
            rescan.Click += delegate { RefreshSavesAsync(); };
            hr.Children.Add(rescan);
            head.Children.Add(hr);
            st.Children.Add(head);

            _wSavesList = new StackPanel();
            st.Children.Add(_wSavesList);

            var mode = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            mode.Children.Add(Ui.Caption("Как подключить"));
            var segHost = new Border
            {
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var segs = new StackPanel { Orientation = Orientation.Horizontal };
            _wModeCopy = new RadioButton { Content = Ui.FollowPresenter(Ui.IconLabel(Glyph.Copy, "Скопировать в сборку", 12)), GroupName = "wmode", IsChecked = true };
            _wModeCopy.SetResourceReference(StyleProperty, "Seg");
            _wModeLink = new RadioButton { Content = Ui.FollowPresenter(Ui.IconLabel(Glyph.Link, "Общая папка data", 12)), GroupName = "wmode" };
            _wModeLink.SetResourceReference(StyleProperty, "Seg");
            _wModeCopy.Checked += delegate { UpdateWizardSaveMode(); };
            _wModeLink.Checked += delegate { UpdateWizardSaveMode(); };
            segs.Children.Add(_wModeCopy);
            segs.Children.Add(_wModeLink);
            segHost.Child = segs;
            mode.Children.Add(segHost);
            _wModeDesc = new TextBlock { FontSize = 12.5, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 10, 0, 0) };
            mode.Children.Add(_wModeDesc);
            _wModeRow = mode;
            st.Children.Add(mode);
            return st;
        }

        private void RebuildWizardSaves()
        {
            if (_wSavesList == null) return;
            _wSavesList.Children.Clear();
            _wSaveCards.Clear();
            for (int i = 0; i < _foundSaves.Count; i++)
            {
                SelCard card = BuildSaveCard(_foundSaves[i]);
                int idx = i;
                card.Clicked += () => SelectSave(idx);
                _wSaveCards.Add(card);
                _wSavesList.Children.Add(card.Root);
                Anim.In(card.Root, 0, 10, 280, i * 50);
            }

            bool hasLocal = ActiveSaveCount() > 0;
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(Ui.IconTile(hasLocal ? Glyph.Check : Glyph.Add, T.Muted, 36));
            var t = new StackPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = hasLocal ? "Оставить текущие сейвы сборки" : "Начать новую игру", FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg) });
            t.Children.Add(new TextBlock { Text = hasLocal ? "Ничего не переносить — в сборке уже есть прогресс" : "Ничего не переносить, чистый старт", FontSize = 11.5, Foreground = T.B(T.Subtle), Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            _wFreshCard = new SelCard(g, new Thickness(14, 12, 14, 12));
            _wFreshCard.Root.Margin = new Thickness(0, 0, 0, 8);
            _wFreshCard.Clicked += () => SelectSave(-1);
            _wSavesList.Children.Add(_wFreshCard.Root);
            Anim.In(_wFreshCard.Root, 0, 10, 280, _foundSaves.Count * 50);

            // With existing local progress, the safe default is to keep it.
            if (hasLocal && _inSetup) _selectedSaveIndex = -1;
        }

        private void UpdateWizardSaveMode()
        {
            if (_wModeRow == null) return;
            bool show = _selectedSaveIndex >= 0 && _selectedSaveIndex < _foundSaves.Count;
            if (show && _wModeRow.Visibility != Visibility.Visible) { _wModeRow.Visibility = Visibility.Visible; Anim.In(_wModeRow, 0, 8, 260); }
            else if (!show) _wModeRow.Visibility = Visibility.Collapsed;
            _wModeDesc.Text = _wModeLink.IsChecked == true
                ? "Сборка будет читать и писать прямо в выбранную папку data — прогресс общий с другой сборкой."
                : "Безопасно: копия сейвов попадёт в папку data этой сборки, оригинал не трогаем.";
        }

        private void UpdateWizardSavesHint(int local)
        {
            if (_wSavesHint == null) return;
            if (_scanningSaves) _wSavesHint.Text = "Ищем сохранения на ПК…";
            else if (_foundSaves.Count > 0) _wSavesHint.Text = string.Format("Найдено источников: {0} — выберите, откуда продолжить", _foundSaves.Count);
            else _wSavesHint.Text = local > 0 ? "Других сохранений не найдено — в сборке уже есть прогресс" : "Сохранения не найдены — начнём новую игру";
        }

        private UIElement BuildProfileStep()
        {
            var st = new StackPanel { Margin = new Thickness(0, 14, 8, 20) };
            st.Children.Add(Ui.SectionHeader("Профиль запуска", "Подобрали под ваше железо. Сменить можно в любой момент на главном экране."));
            var rec = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            rec.Children.Add(new TextBlock { Text = "★", FontSize = 13, Foreground = T.AccentGradient(), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            _wRecHint = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.AccentLight), VerticalAlignment = VerticalAlignment.Center };
            rec.Children.Add(_wRecHint);
            st.Children.Add(rec);
            st.Children.Add(BuildPresetRow(_wCards, id => SelectPreset(id)));
            _wPresetWhy = new TextBlock { FontSize = 13, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(2, 16, 0, 0) };
            st.Children.Add(_wPresetWhy);
            return st;
        }

        private UIElement BuildFinishStep()
        {
            var st = new StackPanel { Margin = new Thickness(0, 14, 8, 20) };
            st.Children.Add(Ui.SectionHeader("Всё готово", "Проверьте настройки и завершите установку."));
            _wSummary = new StackPanel();
            st.Children.Add(Ui.Card(_wSummary, new Thickness(22, 16, 22, 16)));

            var sw = new StackPanel();
            _wShortcut = Ui.Switch("Ярлык на рабочем столе", "«AURA (big-aura)» — запускает этот лаунчер.");
            _wShortcut.IsChecked = true;
            sw.Children.Add(_wShortcut);
            sw.Children.Add(new Border { Height = 1, Background = T.B(T.Line), Margin = new Thickness(0, 16, 0, 16) });
            _wPrepare = Ui.Switch("Прогреть шейдеры после установки", "~2–5 минут в отдельном окне, зато меньше фризов в первой сессии.");
            _wPrepare.IsChecked = false;
            sw.Children.Add(_wPrepare);
            var swCard = Ui.Card(sw);
            swCard.Margin = new Thickness(0, 14, 0, 0);
            st.Children.Add(swCard);
            return st;
        }

        private void FillSummary()
        {
            _wSummary.Children.Clear();
            PresetProfile p = Preset(_selectedPresetId);
            SaveCandidate c = SelectedSaveCandidate();
            string saves = c == null
                ? (ActiveSaveCount() > 0 ? "Оставить текущие сейвы сборки" : "Новая игра")
                : (_wModeLink.IsChecked == true ? "Общая папка: " : "Копия из: ") + c.SourceName;
            AddSummaryRow(Glyph.Folder, "Игра", IsGameDir(_gameDir) ? _gameDir : "не выбрана", true);
            AddSummaryRow(Glyph.Save, "Сохранения", saves, false);
            AddSummaryRow(p.Glyph, "Профиль", p.Title + " · " + p.Subtitle, false);
            AddSummaryRow(Glyph.Monitor, "Видеокарта", _gpuSummary + (string.IsNullOrEmpty(_vramSummary) ? "" : " · " + _vramSummary), false);
            int k = 0;
            foreach (UIElement row in _wSummary.Children) Anim.In(row, 0, 8, 280, 80 + k++ * 60);
        }

        private void AddSummaryRow(string glyph, string label, string value, bool mono)
        {
            var g = new Grid { Margin = new Thickness(0, 7, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var ic = Ui.Icon(glyph, 14, T.Accent);
            ic.HorizontalAlignment = HorizontalAlignment.Left;
            g.Children.Add(ic);
            var l = new TextBlock { Text = label, FontSize = 13, Foreground = T.B(T.Muted), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(l, 1);
            g.Children.Add(l);
            var v = new TextBlock { Text = value, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = value };
            if (mono) v.FontFamily = T.FontMono;
            Grid.SetColumn(v, 2);
            g.Children.Add(v);
            _wSummary.Children.Add(g);
        }

        private void FinishSetup()
        {
            SaveCandidate c = SelectedSaveCandidate();
            if (c != null)
            {
                if (_wModeLink.IsChecked == true) LinkSavesToCandidate(c, false);
                else if (!ImportSavesFromCandidate(c, false)) return;
            }
            SaveLauncherConfig();
            WriteLegacyPlayCmd();
            bool shortcut = _wShortcut.IsChecked == true && CreateDesktopShortcut();
            bool prepare = _wPrepare.IsChecked == true;

            ShowMain(true);
            SetStatus("Установка завершена — готово к запуску.", StatusKind.Ok);
            Toast(Glyph.Check, shortcut ? "Установка завершена · ярлык на рабочем столе" : "Установка завершена", T.Accent);
            if (prepare)
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
                t.Tick += delegate { t.Stop(); PrepareShaders(); };
                t.Start();
            }
        }
    }
}
