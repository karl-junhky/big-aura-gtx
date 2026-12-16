using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace BigAuraLauncher
{
    /// <summary>Palette + brush factories. Frozen brushes for static use, mutable ones for animation.</summary>
    public static class T
    {
        public static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static Color A(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public static readonly Color Bg = C("#0B0D12");
        public static readonly Color Rail = C("#0E1117");
        public static readonly Color Panel = C("#11141B");
        public static readonly Color Surface = C("#151922");
        public static readonly Color SurfaceHi = C("#1B202B");
        public static readonly Color SelectedBg = C("#11241E");
        public static readonly Color Line = C("#1F2430");
        public static readonly Color Border = C("#252B38");
        public static readonly Color BorderHi = C("#353D50");
        public static readonly Color Fg = C("#E9EDF5");
        public static readonly Color Muted = C("#8C94A8");
        public static readonly Color Subtle = C("#5C6479");
        public static readonly Color Accent = C("#34D399");
        public static readonly Color AccentLight = C("#6EE7B7");
        public static readonly Color Accent2 = C("#2DD4BF");
        public static readonly Color Warn = C("#FBBF24");
        public static readonly Color Danger = C("#F87171");
        public static readonly Color Info = C("#60A5FA");

        public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static SolidColorBrush M(Color c) { return new SolidColorBrush(c); }

        public static readonly FontFamily Icons = new FontFamily("Segoe MDL2 Assets");
        public static readonly FontFamily Font = new FontFamily("Segoe UI");
        public static readonly FontFamily FontBlack = new FontFamily("Segoe UI Black");
        public static readonly FontFamily FontMono = new FontFamily("Consolas");

        public static LinearGradientBrush AccentGradient()
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            g.GradientStops.Add(new GradientStop(AccentLight, 0));
            g.GradientStops.Add(new GradientStop(Accent, 0.5));
            g.GradientStops.Add(new GradientStop(Accent2, 1));
            g.Freeze();
            return g;
        }
    }

    public static class Glyph
    {
        private static string G(int c) { return ((char)c).ToString(); }
        public static readonly string Play = G(0xE768);
        public static readonly string Home = G(0xE80F);
        public static readonly string Save = G(0xE74E);
        public static readonly string Settings = G(0xE713);
        public static readonly string Folder = G(0xE8B7);
        public static readonly string FolderOpen = G(0xE838);
        public static readonly string Refresh = G(0xE72C);
        public static readonly string Close = G(0xE8BB);
        public static readonly string Min = G(0xE921);
        public static readonly string Max = G(0xE922);
        public static readonly string Restore = G(0xE923);
        public static readonly string Check = G(0xE73E);
        public static readonly string Warning = G(0xE7BA);
        public static readonly string Error = G(0xEA39);
        public static readonly string Info = G(0xE946);
        public static readonly string Link = G(0xE71B);
        public static readonly string Copy = G(0xE8C8);
        public static readonly string Heart = G(0xEB51);
        public static readonly string Monitor = G(0xE7F4);
        public static readonly string Chip = G(0xE950);
        public static readonly string Bolt = G(0xE945);
        public static readonly string Eye = G(0xE890);
        public static readonly string Balance = G(0xE7F4);
        public static readonly string Back = G(0xE72B);
        public static readonly string Forward = G(0xE72A);
        public static readonly string Shortcut = G(0xE8A7);
        public static readonly string Doc = G(0xE8A5);
        public static readonly string Flame = G(0xE895);
        public static readonly string Keyboard = G(0xE765);
        public static readonly string Wand = G(0xE771);
        public static readonly string Memory = G(0xE9D9);
        public static readonly string Clock = G(0xE823);
        public static readonly string Add = G(0xE710);
    }

    public static class Anim
    {
        public static readonly IEasingFunction Out = MakeOut();
        public static readonly IEasingFunction Back = MakeBack();

        private static IEasingFunction MakeOut() { var e = new CubicEase { EasingMode = EasingMode.EaseOut }; e.Freeze(); return e; }
        private static IEasingFunction MakeBack() { var e = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }; e.Freeze(); return e; }

        public static Duration Ms(int ms) { return new Duration(TimeSpan.FromMilliseconds(ms)); }

        public static void Color(SolidColorBrush b, Color to, int ms)
        {
            if (b == null || b.IsFrozen) return;
            b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, Ms(ms)) { EasingFunction = Out });
        }

        public static void Fade(UIElement e, double to, int ms, int delay = 0, Action done = null)
        {
            var a = new DoubleAnimation(to, Ms(ms)) { EasingFunction = Out, BeginTime = TimeSpan.FromMilliseconds(delay) };
            if (done != null) a.Completed += delegate { done(); };
            e.BeginAnimation(UIElement.OpacityProperty, a);
        }

        public static TranslateTransform Translate(UIElement e)
        {
            var tt = e.RenderTransform as TranslateTransform;
            if (tt == null || tt.IsFrozen)
            {
                tt = new TranslateTransform();
                e.RenderTransform = tt;
            }
            return tt;
        }

        public static ScaleTransform Scale(FrameworkElement e)
        {
            var st = e.RenderTransform as ScaleTransform;
            if (st == null || st.IsFrozen)
            {
                st = new ScaleTransform(1, 1);
                e.RenderTransform = st;
                e.RenderTransformOrigin = new Point(0.5, 0.5);
            }
            return st;
        }

        /// <summary>Fade + slide in from an offset. Used for page transitions and staggered entrance.</summary>
        public static void In(UIElement e, double dx, double dy, int ms, int delay = 0)
        {
            var tt = Translate(e);
            var begin = TimeSpan.FromMilliseconds(delay);
            e.Opacity = 0;
            e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(ms)) { EasingFunction = Out, BeginTime = begin });
            tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, 0, Ms(ms + 80)) { EasingFunction = Out, BeginTime = begin });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, 0, Ms(ms + 80)) { EasingFunction = Out, BeginTime = begin });
        }

        public static void Out_(UIElement e, double dx, double dy, int ms, Action done)
        {
            var tt = Translate(e);
            var a = new DoubleAnimation(0, Ms(ms)) { EasingFunction = Out };
            a.Completed += delegate { if (done != null) done(); };
            e.BeginAnimation(UIElement.OpacityProperty, a);
            tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(dx, Ms(ms)) { EasingFunction = Out });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(dy, Ms(ms)) { EasingFunction = Out });
        }

        public static void Pop(FrameworkElement e, double from, int ms, int delay = 0)
        {
            var st = Scale(e);
            var begin = TimeSpan.FromMilliseconds(delay);
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(from, 1, Ms(ms)) { EasingFunction = Back, BeginTime = begin });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(from, 1, Ms(ms)) { EasingFunction = Back, BeginTime = begin });
        }
    }

    /// <summary>Small factory helpers so the layout code stays readable.</summary>
    public static class Ui
    {
        public static TextBlock Text(string text, double size, Color color, FontWeight weight)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = T.B(color), FontWeight = weight, TextWrapping = TextWrapping.Wrap };
        }

        public static TextBlock Text(string text, double size, Color color)
        {
            return Text(text, size, color, FontWeights.Normal);
        }

        public static TextBlock Icon(string glyph, double size, Color color)
        {
            return new TextBlock
            {
                Text = glyph,
                FontFamily = T.Icons,
                FontSize = size,
                Foreground = T.B(color),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
        }

        /// <summary>Icon + label that inherits Foreground from the hosting button.</summary>
        public static StackPanel IconLabel(string glyph, string text, double iconSize = 14)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            if (!string.IsNullOrEmpty(glyph))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = glyph,
                    FontFamily = T.Icons,
                    FontSize = iconSize,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 1, string.IsNullOrEmpty(text) ? 0 : 9, 0)
                });
            }
            if (!string.IsNullOrEmpty(text))
            {
                sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            }
            return sp;
        }

        /// <summary>
        /// UIElement content is a logical child of its control, so its TextBlocks inherit the control's
        /// Foreground, not the template's animated TextElement.Foreground. Bind them to the presenter instead.
        /// </summary>
        public static T FollowPresenter<T>(T root) where T : DependencyObject
        {
            var tb = root as TextBlock;
            if (tb != null)
            {
                tb.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding
                {
                    Path = new PropertyPath(System.Windows.Documents.TextElement.ForegroundProperty),
                    RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ContentPresenter), 1)
                });
                return root;
            }
            var panel = root as Panel;
            if (panel != null) foreach (UIElement c in panel.Children) FollowPresenter(c);
            return root;
        }

        public static Button Button(string style, string glyph, string text)
        {
            var b = new Button { Content = IconLabel(glyph, text) };
            b.SetResourceReference(FrameworkElement.StyleProperty, style);
            return b;
        }

        public static Border Card(UIElement child, Thickness padding)
        {
            return new Border
            {
                Background = T.B(T.Surface),
                BorderBrush = T.B(T.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = padding,
                Child = child
            };
        }

        public static Border Card(UIElement child)
        {
            return Card(child, new Thickness(20, 18, 20, 18));
        }

        public static Border Chip(string glyph, string text, Color color, out TextBlock label)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = T.Icons,
                FontSize = 12,
                Foreground = T.B(color),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 8, 0)
            });
            label = new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = T.B(T.Fg),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 320
            };
            sp.Children.Add(label);
            return new Border
            {
                Background = T.B(Color.FromArgb(0x99, 0x11, 0x14, 0x1B)),
                BorderBrush = T.B(Color.FromArgb(0x60, 0x45, 0x50, 0x66)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(12, 6, 14, 6),
                Margin = new Thickness(0, 0, 8, 0),
                Child = sp
            };
        }

        public static Border Badge(string text, Color color)
        {
            return new Border
            {
                Background = T.B(T.A(color, 0x1F)),
                BorderBrush = T.B(T.A(color, 0x55)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 3, 8, 3),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = T.B(color) }
            };
        }

        public static CheckBox Switch(string title, string description)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = T.B(T.Fg), TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(description))
                sp.Children.Add(new TextBlock { Text = description, FontSize = 12, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            var cb = new CheckBox { Content = sp, Padding = new Thickness(0) };
            cb.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
            return cb;
        }

        public static StackPanel SectionHeader(string title, string subtitle)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg) });
            if (!string.IsNullOrEmpty(subtitle))
                sp.Children.Add(new TextBlock { Text = subtitle, FontSize = 13, Foreground = T.B(T.Muted), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        public static TextBlock Caption(string text)
        {
            return new TextBlock
            {
                Text = text.ToUpperInvariant(),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = T.B(T.Subtle),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        public static Border IconTile(string glyph, Color color, double size = 38)
        {
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size * 0.3),
                Background = T.B(T.A(color, 0x1C)),
                BorderBrush = T.B(T.A(color, 0x40)),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                Child = Icon(glyph, size * 0.42, color)
            };
        }

        public static Border KeyCap(string key)
        {
            return new Border
            {
                Background = T.B(T.SurfaceHi),
                BorderBrush = T.B(T.BorderHi),
                BorderThickness = new Thickness(1, 1, 1, 2.5),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(9, 3, 9, 3),
                MinWidth = 34,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = key, FontSize = 12, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg), HorizontalAlignment = HorizontalAlignment.Center, FontFamily = T.FontMono }
            };
        }

        public static ScrollViewer Scroll(UIElement content)
        {
            return new ScrollViewer
            {
                Content = content,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                PanningMode = PanningMode.VerticalOnly
            };
        }
    }

    /// <summary>Status line: coloured icon + text (game found, saves state...).</summary>
    public class StatusLine
    {
        public readonly Border Root;
        private readonly TextBlock _icon;
        private readonly TextBlock _text;
        private readonly SolidColorBrush _bg;
        private readonly SolidColorBrush _bd;
        private readonly SolidColorBrush _fg;

        public StatusLine()
        {
            _bg = T.M(T.A(T.Muted, 0x14));
            _bd = T.M(T.A(T.Muted, 0x30));
            _fg = T.M(T.Muted);
            _icon = new TextBlock { FontFamily = T.Icons, FontSize = 13, Foreground = _fg, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 10, 0) };
            _text = new TextBlock { FontSize = 12.5, Foreground = T.B(T.Fg), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var dp = new DockPanel();
            DockPanel.SetDock(_icon, Dock.Left);
            dp.Children.Add(_icon);
            dp.Children.Add(_text);
            Root = new Border
            {
                Background = _bg,
                BorderBrush = _bd,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9, 12, 9),
                Child = dp
            };
        }

        public void Set(string glyph, string text, Color color)
        {
            bool changed = _text.Text != text;
            _icon.Text = glyph;
            _text.Text = text;
            Anim.Color(_bg, T.A(color, 0x14), 250);
            Anim.Color(_bd, T.A(color, 0x38), 250);
            Anim.Color(_fg, color, 250);
            if (changed) Anim.In(_text, 0, 4, 260);
        }
    }

    /// <summary>Selectable card with animated hover/selection. Used for presets and save sources.</summary>
    public class SelCard
    {
        public readonly Border Root;
        public event Action Clicked;
        private readonly SolidColorBrush _bg;
        private readonly SolidColorBrush _bd;
        private readonly Border _check;
        private readonly TranslateTransform _lift;
        private bool _selected;
        private bool _hover;

        public SelCard(UIElement content, Thickness padding)
        {
            _bg = T.M(T.Surface);
            _bd = T.M(T.Border);
            _lift = new TranslateTransform();

            _check = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = T.AccentGradient(),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -6, -6, 0),
                Opacity = 0,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.6, 0.6),
                Child = new TextBlock { Text = Glyph.Check, FontFamily = T.Icons, FontSize = 11, FontWeight = FontWeights.Bold, Foreground = T.B(T.C("#03140D")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };

            var g = new Grid();
            g.Children.Add(content);
            g.Children.Add(_check);

            Root = new Border
            {
                Background = _bg,
                BorderBrush = _bd,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(16),
                Padding = padding,
                Cursor = Cursors.Hand,
                Child = g,
                RenderTransform = _lift,
                Focusable = true,
                FocusVisualStyle = null
            };
            Root.MouseEnter += delegate { _hover = true; Update(); };
            Root.MouseLeave += delegate { _hover = false; Update(); };
            Root.MouseLeftButtonUp += delegate { if (Clicked != null) Clicked(); };
            Root.KeyDown += (s, e) =>
            {
                if ((e.Key == Key.Enter || e.Key == Key.Space) && Clicked != null) { Clicked(); e.Handled = true; }
            };
        }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                Update();
                var st = (ScaleTransform)_check.RenderTransform;
                if (value)
                {
                    Anim.Fade(_check, 1, 180);
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.5, 1, Anim.Ms(320)) { EasingFunction = Anim.Back });
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.5, 1, Anim.Ms(320)) { EasingFunction = Anim.Back });
                }
                else
                {
                    Anim.Fade(_check, 0, 150);
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.6, Anim.Ms(150)));
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.6, Anim.Ms(150)));
                }
            }
        }

        private void Update()
        {
            Color bg = _selected ? T.SelectedBg : (_hover ? T.SurfaceHi : T.Surface);
            Color bd = _selected ? T.Accent : (_hover ? T.BorderHi : T.Border);
            Anim.Color(_bg, bg, 200);
            Anim.Color(_bd, bd, 200);
            _lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(_hover ? -3 : 0, Anim.Ms(220)) { EasingFunction = Anim.Out });
        }
    }

    /// <summary>Rotating arc. Animation runs only while visible (no idle GPU cost).</summary>
    public class Spinner : Grid
    {
        private readonly RotateTransform _rot;
        public Spinner(double size, Color color)
        {
            Width = size;
            Height = size;
            double r = size / 2 - 1.5;
            double c = size / 2;
            var path = new Path
            {
                Stroke = T.B(color),
                StrokeThickness = 2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "M{0},{1} A{2},{2} 0 1 1 {3},{4}", c, c - r, r, c - r, c))
            };
            _rot = new RotateTransform(0, c, c);
            path.RenderTransform = _rot;
            Children.Add(new Ellipse { Stroke = T.B(T.A(color, 0x30)), StrokeThickness = 2, Margin = new Thickness(0.5) });
            Children.Add(path);
            Visibility = Visibility.Collapsed;
        }

        public void Start()
        {
            Visibility = Visibility.Visible;
            _rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, Anim.Ms(850)) { RepeatBehavior = RepeatBehavior.Forever });
        }

        public void Stop()
        {
            _rot.BeginAnimation(RotateTransform.AngleProperty, null);
            Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Modern Explorer-style folder picker (IFileOpenDialog), falls back to the old tree dialog.</summary>
    public static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogRcw { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int fdap);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc,
            [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellItem ppv);

        public static string Pick(Window owner, string title, string initialDir)
        {
            try
            {
                var dlg = (IFileDialog)new FileOpenDialogRcw();
                dlg.SetOptions(0x20 | 0x40 | 0x8); // PICKFOLDERS | FORCEFILESYSTEM | NOCHANGEDIR
                dlg.SetTitle(title);
                dlg.SetOkButtonLabel("Выбрать папку");
                if (!string.IsNullOrEmpty(initialDir) && System.IO.Directory.Exists(initialDir))
                {
                    try
                    {
                        IShellItem folder;
                        SHCreateItemFromParsingName(initialDir, IntPtr.Zero, typeof(IShellItem).GUID, out folder);
                        if (folder != null) dlg.SetFolder(folder);
                    }
                    catch { }
                }
                IntPtr hwnd = owner != null ? new System.Windows.Interop.WindowInteropHelper(owner).Handle : IntPtr.Zero;
                int hr = dlg.Show(hwnd);
                if (hr != 0) return null;
                IShellItem result;
                dlg.GetResult(out result);
                string path;
                result.GetDisplayName(0x80058000, out path); // SIGDN_FILESYSPATH
                return path;
            }
            catch
            {
                using (var fb = new System.Windows.Forms.FolderBrowserDialog())
                {
                    fb.Description = title;
                    if (!string.IsNullOrEmpty(initialDir) && System.IO.Directory.Exists(initialDir)) fb.SelectedPath = initialDir;
                    return fb.ShowDialog() == System.Windows.Forms.DialogResult.OK ? fb.SelectedPath : null;
                }
            }
        }
    }
}
