using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;

namespace BigAuraLauncher
{
    public class PresetProfile
    {
        public string Id;
        public string Title;
        public string Subtitle;
        public string Badge;
        public string Glyph;
        public string IniFile;
        public string CmdFile;
        public double Scale;
        public int CardBudget;
        public int StreamBudget;
        public int CardOver;
        public int KeepSmall;
        public int KeptMips;
        public int CardCopiesMb;
        public int TexBlock;
        public int CopySlabMb;
        public int CardHeapMb;
        public string RenderText;
        public string CityText;
        public string WhySummary;
        public string[] Specs;
        public string TipText;
    }

    public class UpdateInfo
    {
        public string TagName;
        public Version ParsedVersion;
        public string Notes;
        public string HtmlUrl;
        public string ZipUrl;
        public string ZipName;
        public long ZipSize;
        public string ExeUrl;
    }

    public class SaveCandidate
    {
        public string SourceName;
        public string DataRootDir;
        public string SavesDir;
        public int SlotCount;
        public DateTime LastWrite;
    }

    /// <summary>
    /// Core state + game/saves logic. UI lives in MainWindow.Main.cs (dashboard)
    /// and MainWindow.Setup.cs (first-run installer wizard).
    /// </summary>
    public partial class MainWindow : Window
    {
        public const string Version = "1.0.9";
        private const string DonateUrl = "https://www.donationalerts.com/r/shhriff";
        private const string ReleasesUrl = "https://github.com/karl-junhky/big-aura-gtx/releases";
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/karl-junhky/big-aura-gtx/releases/latest";

        private readonly string _rootDir;
        private readonly string _engineDir;
        private readonly string _auraExe;
        private readonly string _configIniPath;
        private readonly bool _startInSetup;

        private string _gameDir;
        private string _dataDir;
        private string _cacheDir;
        private string _modsDir;
        private string _selectedPresetId = "cleanfast";
        private string _recommendedPresetId = "cleanfast";
        private bool _presetFromConfig;
        private bool _hasHardwareRt;
        private string _gpuSummary = "Определяем видеокарту…";
        private string _vramSummary = "";
        private double _vramGb;

        private int _fpsLimit = 40;
        private string _outputResolution = "auto";
        private string _renderScale = "auto";
        private string _upscaler = "auto";
        private bool _keepSettings;
        private bool _detailedLogs;
        private string _rtMode = "auto"; // auto | on | off
        private string _coresMode = "auto"; // auto | free | fast: LARP_CORES, auto lets the engine decide
        private string _console = "series-s"; // series-s | series-x: the console the game thinks it runs on
        private bool _autoPullSaves = true;

        private readonly List<PresetProfile> _presets;
        private List<SaveCandidate> _foundSaves = new List<SaveCandidate>();
        private int _selectedSaveIndex = 0;
        private bool _isBusy;
        private bool _scanningSaves;
        private bool _rescanSavesRequested;
        private bool _detectingGame;
        private readonly List<SaveCandidate> _manualSaves = new List<SaveCandidate>();
        private string _dismissedUpdateTag = "";
        private UpdateInfo _availableUpdate;
        private bool _checkingUpdate;
        private bool _manualCheck;
        private bool _updating;

        public MainWindow(bool setup)
        {
            _rootDir = ResolveRootDir();
            _engineDir = Path.Combine(_rootDir, "engine");
            _auraExe = Path.Combine(_engineDir, "aura.exe");
            _configIniPath = Path.Combine(_rootDir, "launcher-config.ini");
            _startInSetup = setup || !File.Exists(_configIniPath);

            _presets = BuildPresets();
            LoadPathsAndConfig();
            BuildWindowChrome();
            BuildShell();

            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_startInSetup) ShowSetup(false); else ShowMain(false);

            // Everything slow (WMI, disk scans, JPEG decode) happens off the UI thread.
            Task.Run(() => LoadHardwareInfo()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(OnHardwareLoaded)));
            LoadHeroImagesAsync();

            if (string.IsNullOrEmpty(_gameDir)) DetectGameAsync();
            else { RefreshGameStatus(); RefreshSavesAsync(); }
            CheckForUpdatesAsync(false);
        }

        private string ResolveRootDir()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (File.Exists(Path.Combine(exeDir, "engine", "aura.exe"))) return exeDir;
            DirectoryInfo parent = Directory.GetParent(exeDir);
            if (parent != null && File.Exists(Path.Combine(parent.FullName, "engine", "aura.exe"))) return parent.FullName;
            return exeDir;
        }

        private List<PresetProfile> BuildPresets()
        {
            return new List<PresetProfile>
            {
                new PresetProfile
                {
                    Id = "cleanfast",
                    Title = "CleanFast",
                    Subtitle = "6 GB · GTX 1660 / 1660S / RTX 2060",
                    Badge = "БАЛАНС",
                    Glyph = BigAuraLauncher.Glyph.Balance,
                    IniFile = "settings-fps-30-cleanfast.ini",
                    CmdFile = "PLAY-6GB-CLEANFAST.cmd",
                    Scale = 0.667,
                    CardBudget = 4850, StreamBudget = 800, CardOver = 3, KeepSmall = 64, KeptMips = 32,
                    CardCopiesMb = 192, TexBlock = 16, CopySlabMb = 2, CardHeapMb = 32,
                    RenderText = "720p→1080p",
                    CityText = "50%",
                    WhySummary = "Оптимальный баланс между чёткой картинкой и стабильными 30–40+ FPS на 6 GB картах. Без мыла VRS, с новым светом по сетке сцены, дальними тенями и плотной укладкой видеопамяти против фризов.",
                    Specs = new[] { "Рендер 1280×720 → 1080p (FSR Balanced)", "CardBudget 4850 MB · Stream 800 MB", "Толпа 50% · трафик 50% · GI medium", "Новый свет · тени до 350 м · без белых искр ночью" },
                    TipText = "Для GTX 1660 SUPER: лёгкий разгон GPU (+120 Core / +600 Mem / PL 108%) поднимает город с 23–26 до 30–40 FPS. Встроенный FrameGen на 6 GB лучше не включать — съедает VRAM."
                },
                new PresetProfile
                {
                    Id = "turbo",
                    Title = "Turbo",
                    Subtitle = "4–6 GB · GTX 1650 / RX 570–580",
                    Badge = "МАКС. FPS",
                    Glyph = BigAuraLauncher.Glyph.Bolt,
                    IniFile = "settings-fps-4gb-turbo.ini",
                    CmdFile = "PLAY-4-6GB-TURBO.cmd",
                    Scale = 0.667,
                    CardBudget = 3450, StreamBudget = 850, CardOver = 3, KeepSmall = 48, KeptMips = 24,
                    CardCopiesMb = 128, TexBlock = 16, CopySlabMb = 2, CardHeapMb = 32,
                    RenderText = "720p→1080p",
                    CityText = "10%",
                    WhySummary = "Для видеокарт с 4 GB VRAM (GTX 1650) или слабых систем, где игра упирается в нехватку видеопамяти и процессора в плотном городе.",
                    Specs = new[] { "Рендер 1280×720 → 1080p (FSR Balanced)", "CardBudget 3450 MB · Stream 850 MB", "Толпа 10% · трафик 10% · lod_scale 0.5", "SoftRT + бережный бюджет VRAM под 4 GB" },
                    TipText = "Выбирайте для 4 GB видеокарт (GTX 1650) или при предупреждении VRAM FULL. Картинка остаётся чистой (720p, без VRS), но машин и пешеходов меньше."
                },
                new PresetProfile
                {
                    Id = "ghetto",
                    Title = "Ghetto",
                    Subtitle = "Слабый ПК · максимум FPS",
                    Badge = "ГЕТТО 60",
                    Glyph = BigAuraLauncher.Glyph.Bolt,
                    IniFile = "settings-ghetto-60.ini",
                    CmdFile = "PLAY-GHETTO-60FPS.cmd",
                    Scale = 0.34,
                    CardBudget = 4850, StreamBudget = 600, CardOver = 4, KeepSmall = 64, KeptMips = 32,
                    CardCopiesMb = 192, TexBlock = 16, CopySlabMb = 2, CardHeapMb = 32,
                    RenderText = "367p→1080p",
                    CityText = "10%",
                    WhySummary = "Вырезано всё, что можно: теней от солнца и ламп нет, толпа и трафик 10%, рендер 653×367. На GTX 1660 SUPER около 40 FPS в городе и 45–60 в лёгких сценах. Миссии лучше проходить на CleanFast: машин почти нет, персонажи в катсценах могут пропадать.",
                    Specs = new[] { "Рендер 653×367 → 1080p (FSR Ultra Perf)", "CardBudget 4850 MB · Stream 600 MB", "Толпа 10% · трафик 10% · lod_scale 0.25", "Без теней солнца и ламп · лимит 60 FPS" },
                    TipText = "Лимит FPS в этом профиле поднимается до 60 сам. Для 4 GB карт бюджет видеопамяти автоматически снижается до 3450 MB. Первый запуск долгий: собираются шейдеры."
                },
                new PresetProfile
                {
                    Id = "rtxlaptop",
                    Title = "RTX Laptop",
                    Subtitle = "RTX 4050 / 3050 / 2060 Laptop · 6 GB · Core i5/i7 H",
                    Badge = "НОУТБУК",
                    Glyph = BigAuraLauncher.Glyph.Chip,
                    IniFile = "settings-rtx-laptop.ini",
                    CmdFile = "PLAY-RTX-LAPTOP.cmd",
                    Scale = 0.667,
                    CardBudget = 4700, StreamBudget = 800, CardOver = 3, KeepSmall = 64, KeptMips = 32,
                    CardCopiesMb = 192, TexBlock = 16, CopySlabMb = 2, CardHeapMb = 32,
                    RenderText = "720p→1080p DLSS",
                    CityText = "25%",
                    WhySummary = "CleanFast под ноутбуки с RTX: та же чистая картинка, но апскейл через DLSS вместо FSR, бюджет видеопамяти с запасом под экран ноутбука и меньше толпы и трафика, чтобы разгрузить процессор. В логах такого ноутбука упор в CPU (prep 24–30 мс), а не в видеокарту.",
                    Specs = new[] { "Рендер 1280×720 → 1080p (DLSS)", "CardBudget 4700 MB · Stream 800 MB", "Толпа 25% · трафик 25% · GI medium", "Свет по сетке сцены · дальние тени · лимит 40 FPS" },
                    TipText = "Включите в MSI Center сценарий Extreme Performance, играйте от розетки и закройте браузер: у игры 9–10 GB в ОЗУ, на 16 GB остаётся меньше 1 GB. Разгон видеокарты тут почти ничего не даст, FPS держит процессор. Подробности: docs\\LAPTOP-RTX.md."
                },
                new PresetProfile
                {
                    Id = "rtxlite",
                    Title = "RTX Laptop Lite",
                    Subtitle = "То же, но легче для процессора",
                    Badge = "БОЛЬШЕ FPS",
                    Glyph = BigAuraLauncher.Glyph.Bolt,
                    IniFile = "settings-rtx-laptop-lite.ini",
                    CmdFile = "PLAY-RTX-LAPTOP-LITE.cmd",
                    Scale = 0.58,
                    CardBudget = 4700, StreamBudget = 700, CardOver = 3, KeepSmall = 64, KeptMips = 32,
                    CardCopiesMb = 192, TexBlock = 16, CopySlabMb = 2, CardHeapMb = 32,
                    RenderText = "625p→1080p DLSS",
                    CityText = "10%",
                    WhySummary = "Для случая, когда CleanFast всё равно упирается в процессор. Толпа и трафик 10%, без света по сетке (он тратит CPU-потоки), тени от солнца low, меньше обновлений текстур за кадр. Картинка чуть проще, но тени и свет остаются, как в CleanFast.",
                    Specs = new[] { "Рендер 1114×626 → 1080p (DLSS)", "CardBudget 4700 MB · Stream 700 MB", "Толпа 10% · трафик 10% · lod_scale 0.5", "Без света по сетке · тени солнца low · лимит 40 FPS" },
                    TipText = "Если и здесь FPS не растёт, дело в системе, а не в настройках игры: режим питания ноутбука, одноканальная ОЗУ, нехватка свободной памяти. Запустите CHECK-MY-PC.cmd и пришлите вывод."
                },
                new PresetProfile
                {
                    Id = "quality",
                    Title = "Quality",
                    Subtitle = "8+ GB · RTX 3060 Ti / 4060+ / RX 6700+",
                    Badge = "1080P НАТИВ",
                    Glyph = BigAuraLauncher.Glyph.Eye,
                    IniFile = "settings-fps-8gb-1080p.ini",
                    CmdFile = "PLAY-8GB-1080P.cmd",
                    Scale = 1.0,
                    CardBudget = 6800, StreamBudget = 1400, CardOver = 2, KeepSmall = 128, KeptMips = 64,
                    CardCopiesMb = 256, TexBlock = 16, CopySlabMb = 4, CardHeapMb = 64,
                    RenderText = "1080p натив",
                    CityText = "50%",
                    WhySummary = "Нативное разрешение 1080p без даунскейла и повышенная дальность прорисовки для видеокарт с запасом видеопамяти от 8 GB.",
                    Specs = new[] { "Нативные 1920×1080 (Scale 1.0, FSR Quality)", "CardBudget 6800 MB · Stream 1400 MB", "Толпа 50% · трафик 50% · текстуры medium", "Дальность прорисовки выше (lod_scale 0.75)" },
                    TipText = "Не включайте на 6 GB карте — нативный 1080p + medium текстуры переполнят видеопамять и вызовут фризы по шине PCIe."
                }
            };
        }

        private PresetProfile Preset(string id)
        {
            return _presets.FirstOrDefault(x => x.Id == id) ?? _presets[0];
        }

        // ===================== WINDOW / SHELL =====================

        private Grid _rootGrid;
        private Grid _bodyHost;
        private Grid _overlayLayer;
        private StackPanel _toastHost;
        private TextBlock _maxGlyph;

        private void BuildWindowChrome()
        {
            Title = "big-aura";
            Width = 1120;
            Height = 720;
            MinWidth = 980;
            MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            Background = T.B(T.Bg);
            Foreground = T.B(T.Fg);
            FontFamily = T.Font;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            string ico = Path.Combine(_rootDir, "launcher-src", "icon.ico");
            if (File.Exists(ico))
            {
                try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(ico)); } catch { }
            }

            StateChanged += delegate
            {
                // Borderless windows overflow the screen by the resize border when maximized.
                _rootGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
                if (_maxGlyph != null) _maxGlyph.Text = WindowState == WindowState.Maximized ? Glyph.Restore : Glyph.Max;
                UpdateAmbientAnimations();
            };
            Activated += delegate { UpdateAmbientAnimations(); };
            Deactivated += delegate { UpdateAmbientAnimations(); };
            Closing += delegate { CloseAllDialogs(); };
        }

        private void BuildShell()
        {
            _rootGrid = new Grid();
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Soft ambient glow behind everything (static, rendered once).
            var glow = new Border
            {
                IsHitTestVisible = false,
                Background = new RadialGradientBrush
                {
                    Center = new Point(0.15, 0.0),
                    GradientOrigin = new Point(0.15, 0.0),
                    RadiusX = 0.7,
                    RadiusY = 0.9,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(T.A(T.Accent, 0x16), 0),
                        new GradientStop(T.A(T.Accent, 0x00), 1)
                    }
                }
            };
            Grid.SetRowSpan(glow, 2);
            _rootGrid.Children.Add(glow);

            _rootGrid.Children.Add(BuildTitleBar());

            _bodyHost = new Grid();
            Grid.SetRow(_bodyHost, 1);
            _rootGrid.Children.Add(_bodyHost);

            _overlayLayer = new Grid { Visibility = Visibility.Collapsed };
            Grid.SetRow(_overlayLayer, 1);
            _rootGrid.Children.Add(_overlayLayer);

            _toastHost = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 12, 20, 0),
                Width = 360
            };
            Grid.SetRow(_toastHost, 1);
            _rootGrid.Children.Add(_toastHost);

            Content = _rootGrid;
        }

        private UIElement BuildTitleBar()
        {
            var bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(BuildLogo(24));
            left.Children.Add(new TextBlock { Text = "big-aura", FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 1) });
            left.Children.Add(new TextBlock { Text = "launcher  ·  v" + Version, FontSize = 12, Foreground = T.B(T.Subtle), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
            bar.Children.Add(left);

            var chrome = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            var minB = ChromeButton(Glyph.Min, "Btn.Chrome");
            minB.Click += delegate { WindowState = WindowState.Minimized; };
            var maxB = ChromeButton(Glyph.Max, "Btn.Chrome");
            _maxGlyph = (TextBlock)maxB.Content;
            maxB.Click += delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            var closeB = ChromeButton(Glyph.Close, "Btn.ChromeClose");
            closeB.Click += delegate { Close(); };
            chrome.Children.Add(minB);
            chrome.Children.Add(maxB);
            chrome.Children.Add(closeB);
            Grid.SetColumn(chrome, 1);
            bar.Children.Add(chrome);
            return bar;
        }

        private Button ChromeButton(string glyph, string style)
        {
            var b = new Button { Content = Ui.FollowPresenter(new TextBlock { Text = glyph, FontFamily = T.Icons, FontSize = 10 }) };
            b.SetResourceReference(StyleProperty, style);
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            return b;
        }

        public static FrameworkElement BuildLogo(double size)
        {
            var g = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(new Border { CornerRadius = new CornerRadius(size * 0.3), Background = T.AccentGradient() });
            g.Children.Add(new TextBlock
            {
                Text = "A",
                FontFamily = T.FontBlack,
                FontSize = size * 0.62,
                Foreground = T.B(T.C("#03140D")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, size * 0.04)
            });
            return g;
        }

        /// <summary>Swaps the body between installer wizard and dashboard with a soft cross-fade.</summary>
        private void SwapBody(FrameworkElement next, bool animate)
        {
            var old = _bodyHost.Children.Cast<UIElement>().ToList();
            if (!_bodyHost.Children.Contains(next)) _bodyHost.Children.Add(next);
            next.Visibility = Visibility.Visible;
            foreach (UIElement o in old)
            {
                if (o == next) continue;
                UIElement captured = o;
                captured.IsHitTestVisible = false;
                Anim.Out_(captured, 0, -10, 200, () => _bodyHost.Children.Remove(captured));
            }
            next.IsHitTestVisible = true;
            if (animate) Anim.In(next, 0, 16, 380, 80); else next.Opacity = 1;
        }

        // ===================== HARDWARE =====================

        private void LoadHardwareInfo()
        {
            var gpus = new List<string>();
            string rec = null;
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                {
                    foreach (ManagementObject obj in s.Get())
                    {
                        string name = (obj["Name"] ?? "").ToString();
                        if (string.IsNullOrEmpty(name) || name.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Parsec", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        gpus.Add(name);
                        string u = name.ToUpperInvariant();
                        if (u.Contains("RTX") || u.Contains("RX 6") || u.Contains("RX 7") || u.Contains("RX 9") || u.Contains("ARC "))
                            _hasHardwareRt = true;
                        if (u.Contains("4070") || u.Contains("4080") || u.Contains("4090") || u.Contains("3070") || u.Contains("3080") ||
                            u.Contains("3090") || u.Contains("3060 TI") || u.Contains("6700") || u.Contains("6800") || u.Contains("6900") ||
                            u.Contains("7700") || u.Contains("7800") || u.Contains("7900") || u.Contains("2080") || u.Contains("1080 TI") ||
                            u.Contains("4060") || u.Contains("3060 12") || u.Contains("5070") || u.Contains("5080") || u.Contains("5090") || u.Contains("5060"))
                            rec = "quality";
                        else if (rec == null && (u.Contains("1650") || u.Contains("1050") || u.Contains("1060 3") || u.Contains("RX 570") ||
                                 u.Contains("RX 580") || u.Contains("3050 4")))
                            rec = "turbo";
                    }
                }
            }
            catch { }

            _vramGb = ReadVramGb();
            bool rtxLaptop = gpus.Any(g => { string u = g.ToUpperInvariant(); return u.Contains("RTX") && (u.Contains("LAPTOP") || u.Contains("MAX-Q") || u.Contains("MOBILE")); });
            if (rtxLaptop && _vramGb > 4.5 && _vramGb < 7.5 && (rec == null || rec == "quality"))
                rec = "rtxlaptop";
            if (rec == null && _vramGb > 0)
            {
                if (_vramGb >= 7.5) rec = "quality";
                else if (_vramGb <= 4.5) rec = "turbo";
            }
            _recommendedPresetId = rec ?? "cleanfast";
            _gpuSummary = gpus.Count > 0 ? string.Join(" + ", gpus.ToArray()) : "GPU не определён";
            _vramSummary = _vramGb > 0 ? string.Format(CultureInfo.InvariantCulture, "{0:0.#} GB VRAM", _vramGb) : "";
        }

        /// <summary>WMI caps AdapterRAM at 4 GB, so read the real size from the display driver keys.</summary>
        private static double ReadVramGb()
        {
            double best = 0;
            try
            {
                using (var cls = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (cls == null) return 0;
                    foreach (string sub in cls.GetSubKeyNames())
                    {
                        if (sub.Length != 4) continue;
                        try
                        {
                            using (var k = cls.OpenSubKey(sub))
                            {
                                if (k == null) continue;
                                object v = k.GetValue("HardwareInformation.qwMemorySize");
                                double bytes = 0;
                                if (v is long) bytes = (long)v;
                                else if (v is int) bytes = (uint)(int)v;
                                else if (v is byte[] && ((byte[])v).Length >= 4)
                                {
                                    byte[] arr = (byte[])v;
                                    bytes = arr.Length >= 8 ? BitConverter.ToInt64(arr, 0) : BitConverter.ToUInt32(arr, 0);
                                }
                                else
                                {
                                    object v2 = k.GetValue("HardwareInformation.MemorySize");
                                    if (v2 is int) bytes = (uint)(int)v2;
                                    else if (v2 is byte[] && ((byte[])v2).Length >= 4) bytes = BitConverter.ToUInt32((byte[])v2, 0);
                                }
                                double gb = bytes / (1024.0 * 1024 * 1024);
                                if (gb > best) best = gb;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return Math.Round(best, 1);
        }

        private int ComputeThinThreads()
        {
            return Math.Max(2, Math.Min(6, Environment.ProcessorCount / 2));
        }

        private void OnHardwareLoaded()
        {
            if (!_presetFromConfig) _selectedPresetId = _recommendedPresetId;
            UpdateHardwareUi();
            UpdateRecommendedUi();
            SelectPreset(_selectedPresetId);
            if (!_inSetup && !_pagefileAsked) OfferPagefileSetupAsync();
        }

        // ===================== PAGEFILE (16 GB and less) =====================

        private bool _pagefileAsked;

        private static double ReadRamGb()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                    foreach (ManagementObject o in s.Get())
                        return Convert.ToDouble(o["TotalPhysicalMemory"], CultureInfo.InvariantCulture) / (1024.0 * 1024 * 1024);
            }
            catch { }
            return 0;
        }

        /// <summary>True when no fixed pagefile of 16 GB or more is set by hand.</summary>
        private static bool PagefileLooksSmall()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT InitialSize FROM Win32_PageFileSetting"))
                    foreach (ManagementObject o in s.Get())
                        if (Convert.ToInt64(o["InitialSize"], CultureInfo.InvariantCulture) >= 12000) return false;
            }
            catch { }
            return true;
        }

        private void OfferPagefileSetupAsync()
        {
            Task.Run(() =>
            {
                double ram = ReadRamGb();
                return ram > 0 && ram <= 16.5 && PagefileLooksSmall();
            }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                bool need = false;
                try { need = t.Result; } catch { }
                if (!need || _inSetup || _pagefileAsked) return;
                _pagefileAsked = true;
                SaveLauncherConfig();
                if (ShowDialog("Мало оперативной памяти",
                    "У вас 16 ГБ ОЗУ или меньше. Игра занимает 9–10 ГБ, и при маленьком файле подкачки Windows подвисает на доли секунды и секунды. Лаунчер может задать фиксированный файл подкачки 12–24 ГБ на SSD. Понадобятся права администратора и перезагрузка. Отменить можно кнопкой «Файл подкачки» в Опциях.",
                    Glyph.Memory, T.Warn, "Настроить", "Не сейчас"))
                    RunPagefileSetup(false);
            })));
        }

        private void RunPagefileSetup(bool undo)
        {
            string script = Path.Combine(_rootDir, "tools", "SETUP-PAGEFILE.ps1");
            if (!File.Exists(script))
            {
                Toast(Glyph.Warning, "Не найден tools\\SETUP-PAGEFILE.ps1", T.Warn);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Yes" + (undo ? " -Undo" : ""),
                    UseShellExecute = true
                });
                Toast(Glyph.Check, "Подтвердите запрос администратора, потом перезагрузите ПК", T.Accent);
            }
            catch (Exception ex) { Toast(Glyph.Warning, "Не удалось запустить: " + ex.Message, T.Warn); }
        }

        // ===================== CONFIG =====================

        private void LoadPathsAndConfig()
        {
            _gameDir = ReadConfiguredPath("game-dir.txt");
            if (!IsGameDir(_gameDir)) _gameDir = null;

            _dataDir = ReadConfiguredPath("data-dir.txt");
            if (string.IsNullOrEmpty(_dataDir)) _dataDir = Path.Combine(_rootDir, "data");
            _cacheDir = ReadConfiguredPath("cache-dir.txt");
            if (string.IsNullOrEmpty(_cacheDir)) _cacheDir = Path.Combine(_rootDir, "cache");
            _modsDir = ReadConfiguredPath("mods-dir.txt");
            if (string.IsNullOrEmpty(_modsDir)) _modsDir = Path.Combine(_rootDir, "mods");

            if (!File.Exists(_configIniPath)) return;
            try
            {
                foreach (string line in File.ReadAllLines(_configIniPath, Encoding.UTF8))
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = line.Substring(0, idx).Trim();
                    string v = line.Substring(idx + 1).Trim();
                    if (k == "preset" && _presets.Any(p => p.Id == v)) { _selectedPresetId = v; _presetFromConfig = true; }
                    else if (k == "fps_limit") { int f; if (int.TryParse(v, out f)) _fpsLimit = f; }
                    else if (k == "output_resolution" && IsSupportedOutputResolution(v)) _outputResolution = NormalizeOutputResolution(v);
                    else if (k == "render_scale" && IsSupportedRenderScale(v)) _renderScale = NormalizeRenderScale(v);
                    else if (k == "upscaler" && IsSupportedUpscaler(v)) _upscaler = NormalizeUpscaler(v);
                    else if (k == "keep_settings") _keepSettings = v == "1";
                    else if (k == "detailed_logs") _detailedLogs = v == "1";
                    else if (k == "ray_tracing" && (v == "auto" || v == "on" || v == "off")) _rtMode = v;
                    else if (k == "cores" && (v == "auto" || v == "free" || v == "fast")) _coresMode = v;
                    else if (k == "console" && (v == "series-s" || v == "series-x")) _console = v;
                    else if (k == "auto_pull_saves") _autoPullSaves = v != "0";
                    else if (k == "dismissed_update") _dismissedUpdateTag = v;
                    else if (k == "pagefile_asked") _pagefileAsked = v == "1";
                }
            }
            catch { }
        }

        private void SaveLauncherConfig()
        {
            var sb = new StringBuilder();
            sb.AppendLine("preset = " + _selectedPresetId);
            sb.AppendLine("fps_limit = " + _fpsLimit.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("output_resolution = " + _outputResolution);
            sb.AppendLine("render_scale = " + _renderScale);
            sb.AppendLine("upscaler = " + _upscaler);
            sb.AppendLine("keep_settings = " + (_keepSettings ? "1" : "0"));
            sb.AppendLine("detailed_logs = " + (_detailedLogs ? "1" : "0"));
            sb.AppendLine("ray_tracing = " + _rtMode);
            sb.AppendLine("cores = " + _coresMode);
            sb.AppendLine("console = " + _console);
            sb.AppendLine("auto_pull_saves = " + (_autoPullSaves ? "1" : "0"));
            if (!string.IsNullOrEmpty(_dismissedUpdateTag))
                sb.AppendLine("dismissed_update = " + _dismissedUpdateTag);
            sb.AppendLine("pagefile_asked = " + (_pagefileAsked ? "1" : "0"));
            try { File.WriteAllText(_configIniPath, sb.ToString(), Encoding.UTF8); } catch { }
        }

        private static readonly string[] AllowedOutputResolutions =
        {
            "auto", "1280x720", "1664x936", "1920x1080", "2560x1440", "3840x2160",
            "1280x800", "1680x1050", "1920x1200", "2560x1600", "3440x1440", "3840x2400"
        };

        private static readonly string[] AllowedRenderScales =
        {
            "auto", "1.0", "0.77", "0.667", "0.58", "0.5", "0.333"
        };

        private static readonly string[] AllowedUpscalers =
        {
            "auto", "fsr", "dlss", "xess", "off"
        };

        private static bool IsSupportedOutputResolution(string v)
        {
            return AllowedOutputResolutions.Any(x => string.Equals(x, (v ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeOutputResolution(string v)
        {
            string hit = AllowedOutputResolutions.FirstOrDefault(x => string.Equals(x, (v ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            return hit ?? "auto";
        }

        private static bool IsSupportedRenderScale(string v)
        {
            if (string.Equals((v ?? "").Trim(), "auto", StringComparison.OrdinalIgnoreCase)) return true;
            double d;
            return double.TryParse((v ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d >= 0.33 && d <= 1.0;
        }

        private static string NormalizeRenderScale(string v)
        {
            string t = (v ?? "").Trim();
            if (string.Equals(t, "auto", StringComparison.OrdinalIgnoreCase)) return "auto";
            double d;
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return "auto";
            foreach (string s in AllowedRenderScales)
            {
                if (s == "auto") continue;
                double sv;
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out sv) && Math.Abs(sv - d) < 0.005)
                    return s;
            }
            return Math.Max(0.33, Math.Min(1.0, d)).ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static bool IsSupportedUpscaler(string v)
        {
            return AllowedUpscalers.Any(x => string.Equals(x, (v ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeUpscaler(string v)
        {
            string hit = AllowedUpscalers.FirstOrDefault(x => string.Equals(x, (v ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            return hit ?? "auto";
        }

        private void GetEffectiveResolution(out int outW, out int outH, out int renW, out int renH, out double scale, out string upscalerName)
        {
            PresetProfile p = Preset(_selectedPresetId);
            outW = 1920; outH = 1080;
            if (_outputResolution != "auto")
            {
                string[] parts = _outputResolution.Split('x');
                int w, h;
                if (parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h))
                {
                    outW = w; outH = h;
                }
            }

            scale = p.Scale;
            if (_renderScale != "auto")
            {
                double parsed;
                if (double.TryParse(_renderScale, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && parsed >= 0.33 && parsed <= 1.0)
                    scale = parsed;
            }

            renW = (int)Math.Round(outW * scale / 2.0) * 2;
            renH = (int)Math.Round(outH * scale / 2.0) * 2;
            if (Math.Abs(scale - 1.0) < 0.001) { renW = outW; renH = outH; }

            if (_upscaler == "fsr") upscalerName = "FSR";
            else if (_upscaler == "dlss") upscalerName = "DLSS";
            else if (_upscaler == "xess") upscalerName = "XeSS";
            else if (_upscaler == "off") upscalerName = "TAAU";
            else if (_selectedPresetId == "rtxlaptop" || _selectedPresetId == "rtxlite") upscalerName = "DLSS";
            else upscalerName = "FSR";
        }

        private string FormatEffectiveResolutionShort()
        {
            int ow, oh, rw, rh; double sc; string up;
            GetEffectiveResolution(out ow, out oh, out rw, out rh, out sc, out up);
            if (_keepSettings && _outputResolution == "auto" && _renderScale == "auto")
                return "из F10";
            if (rw == ow && rh == oh)
                return string.Format("{0}×{1} натив", ow, oh);
            return string.Format("{0}p→{1}p", rh, oh);
        }

        private string FormatEffectiveResolutionFull()
        {
            int ow, oh, rw, rh; double sc; string up;
            GetEffectiveResolution(out ow, out oh, out rw, out rh, out sc, out up);
            if (_keepSettings && _outputResolution == "auto" && _renderScale == "auto")
                return "Из настроек F10 (settings.ini)";
            if (rw == ow && rh == oh)
                return string.Format("{0}×{1} натив (100% · {2})", ow, oh, up);
            return string.Format("{0}×{1} → {2}×{3} ({4}% · {5})", rw, rh, ow, oh, (int)Math.Round(sc * 100), up);
        }

        private string GetResolutionWarning()
        {
            int ow, oh, rw, rh; double sc; string up;
            GetEffectiveResolution(out ow, out oh, out rw, out rh, out sc, out up);
            bool isNative = Math.Abs(sc - 1.0) < 0.001;
            if (isNative && _console == "series-s")
            {
                bool allowedOut = (ow == 1280 && (oh == 720 || oh == 800)) ||
                                  (ow == 1664 && oh == 936) ||
                                  (ow == 1680 && oh == 1050) ||
                                  (ow == 1920 && (oh == 1080 || oh == 1200)) ||
                                  (ow == 2560 && oh == 1440);
                if (!allowedOut)
                    return "На Series S режим 100% натив поддерживается при выводе до 2560×1440 (иначе движок вернёт 66.7%).";
                if (up == "XeSS" || up == "TAAU")
                    return "Для 100% натива на Series S выберите апскейлер FSR или DLSS (иначе движок сбросит масштаб на 66.7%).";
            }
            if (_vramGb > 0 && _vramGb <= 6.5 && (ow * oh > 1920 * 1080 || rw * rh > 1664 * 936))
                return "Внимание: высокое разрешение на 4–6 GB VRAM повышает риск переполнения видеопамяти и фризов.";
            return "";
        }

        private string ReadConfiguredPath(string fileName)
        {
            try
            {
                string f = Path.Combine(_rootDir, fileName);
                if (!File.Exists(f)) return null;
                string line = File.ReadAllLines(f, Encoding.UTF8).FirstOrDefault();
                if (string.IsNullOrWhiteSpace(line)) return null;
                return line.Trim().Trim('﻿').Trim().Trim('"');
            }
            catch { return null; }
        }

        private static bool IsGameDir(string dir)
        {
            try { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "game_scarlett_master.exe")); }
            catch { return false; }
        }

        private void SetGameDir(string dir)
        {
            _gameDir = dir;
            WriteTextTrimmed(Path.Combine(_rootDir, "game-dir.txt"), dir);
            RefreshGameStatus();
            RefreshSavesAsync();
        }

        // ===================== GAME FOLDER =====================

        private void DetectGameAsync()
        {
            _detectingGame = true;
            RefreshGameStatus();
            Task.Run(() => AutoDetectGameDir()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                _detectingGame = false;
                string found = t.Result;
                if (!string.IsNullOrEmpty(found) && !IsGameDir(_gameDir)) SetGameDir(found);
                else { RefreshGameStatus(); RefreshSavesAsync(); }
            })));
        }

        private string AutoDetectGameDir()
        {
            var probes = new List<string> { Path.Combine(_rootDir, "game"), Path.Combine(_rootDir, "Game") };
            DirectoryInfo parent = Directory.GetParent(_rootDir);
            if (parent != null)
            {
                probes.Add(Path.Combine(parent.FullName, "game", "Game"));
                probes.Add(Path.Combine(parent.FullName, "Game"));
                probes.Add(Path.Combine(parent.FullName, "game"));
            }
            foreach (string drv in new[] { "C:", "D:", "E:", "F:", "G:" })
            {
                try { if (!Directory.Exists(drv + "\\")) continue; } catch { continue; }
                probes.Add(drv + @"\Games\AURA\Game");
                probes.Add(drv + @"\Games\AURA");
                probes.Add(drv + @"\Games\GTA6\Game");
                probes.Add(drv + @"\AURA\Game");
                probes.Add(drv + @"\game\Game");
                try
                {
                    foreach (string sub in Directory.GetDirectories(drv + "\\"))
                    {
                        probes.Add(sub);
                        probes.Add(Path.Combine(sub, "Game"));
                    }
                }
                catch { }
            }
            foreach (string p in probes.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { if (IsGameDir(p)) return Path.GetFullPath(p); } catch { }
            }
            return "";
        }

        private void BrowseGameDir()
        {
            string picked = FolderPicker.Pick(this, "Папка с игрой (где лежит game_scarlett_master.exe)", _gameDir);
            if (string.IsNullOrEmpty(picked)) return;
            if (IsGameDir(Path.Combine(picked, "Game"))) picked = Path.Combine(picked, "Game");
            if (!IsGameDir(picked))
            {
                ShowDialog("Это не папка игры", "В выбранной папке нет файла game_scarlett_master.exe. Укажите папку, где он лежит (обычно …\\Game).", Glyph.Warning, T.Warn, "Понятно", null);
                return;
            }
            SetGameDir(picked);
            Toast(Glyph.Check, "Папка игры сохранена", T.Accent);
        }

        // ===================== SAVES =====================

        private void RefreshSavesAsync()
        {
            if (_scanningSaves)
            {
                _rescanSavesRequested = true;
                return;
            }
            _scanningSaves = true;
            _rescanSavesRequested = false;
            OnSavesScanStateChanged();
            Task.Run(() => FindAllSaveCandidates()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                _scanningSaves = false;
                var scanned = t.Result ?? new List<SaveCandidate>();
                var combined = new List<SaveCandidate>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string activeNorm = NormalizePath(Path.Combine(_dataDir, "7952987A", "saves"));
                foreach (SaveCandidate m in _manualSaves)
                {
                    string n = NormalizePath(m.SavesDir);
                    if (n != activeNorm && seen.Add(n)) combined.Add(m);
                }
                foreach (SaveCandidate s in scanned)
                {
                    string n = NormalizePath(s.SavesDir);
                    if (n != activeNorm && seen.Add(n)) combined.Add(s);
                }
                _foundSaves = combined;
                _selectedSaveIndex = _foundSaves.Count > 0 ? 0 : -1;
                OnSavesScanStateChanged();
                RebuildSavesLists();
                if (_rescanSavesRequested)
                {
                    _rescanSavesRequested = false;
                    RefreshSavesAsync();
                }
            })));
        }

        private static readonly HashSet<string> SkipScanNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "windows", "program files", "program files (x86)", "programdata", "$recycle.bin",
            "system volume information", "recovery", "perflogs", "msocache", ".git", "node_modules",
            "shader-replace", "dlss", "dlss-int8", "fsr", "xess", "streamline", "save-backups", "logs"
        };

        private static bool ShouldSkipDir(string path)
        {
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name)) return true;
            if (name.StartsWith("$") || name.StartsWith(".")) return true;
            if (SkipScanNames.Contains(name)) return true;
            if (name.StartsWith("cache", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void AddSubtreeRoots(List<Tuple<string, string>> roots, string baseDir, string labelPrefix, int depth)
        {
            if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir)) return;
            roots.Add(Tuple.Create(labelPrefix, baseDir));
            if (depth <= 0) return;
            try
            {
                foreach (string sub in Directory.GetDirectories(baseDir))
                {
                    if (ShouldSkipDir(sub)) continue;
                    string subLabel = labelPrefix + " / " + Path.GetFileName(sub);
                    roots.Add(Tuple.Create(subLabel, sub));
                    if (depth >= 2)
                    {
                        try
                        {
                            foreach (string sub2 in Directory.GetDirectories(sub))
                            {
                                if (ShouldSkipDir(sub2)) continue;
                                roots.Add(Tuple.Create(Path.GetFileName(sub) + " / " + Path.GetFileName(sub2), sub2));
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private List<SaveCandidate> FindAllSaveCandidates()
        {
            var results = new List<SaveCandidate>();
            try
            {
                var roots = new List<Tuple<string, string>>();

                // 1. Around game folder (_gameDir, parent, grandparent — catches ports unpacked inside/beside Game)
                if (!string.IsNullOrEmpty(_gameDir) && Directory.Exists(_gameDir))
                {
                    AddSubtreeRoots(roots, _gameDir, "Папка игры", 2);
                    DirectoryInfo gp = Directory.GetParent(_gameDir);
                    if (gp != null)
                    {
                        AddSubtreeRoots(roots, gp.FullName, "Рядом с игрой", 2);
                        DirectoryInfo ggp = gp.Parent;
                        if (ggp != null && ggp.Parent != null) AddSubtreeRoots(roots, ggp.FullName, "Папка игры (верх.)", 1);
                    }
                }

                // 2. Siblings of big-aura folder
                DirectoryInfo launcherParent = Directory.GetParent(_rootDir);
                if (launcherParent != null)
                {
                    try
                    {
                        foreach (string sub in Directory.GetDirectories(launcherParent.FullName))
                        {
                            if (string.Equals(sub, _rootDir, StringComparison.OrdinalIgnoreCase)) continue;
                            if (ShouldSkipDir(sub)) continue;
                            AddSubtreeRoots(roots, sub, "Сборка " + Path.GetFileName(sub), 1);
                        }
                    }
                    catch { }
                }

                // 3. AppData (Local & Roaming) — VODKA/AURA/Kelvaroq/LarpCity/GTA ports
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(localApp) && Directory.Exists(localApp))
                {
                    roots.Add(Tuple.Create("VODKA / LARP (AppData)", Path.Combine(localApp, "larp")));
                    roots.Add(Tuple.Create("VODKA (AppData)", Path.Combine(localApp, "vodka")));
                    roots.Add(Tuple.Create("AURA (AppData)", Path.Combine(localApp, "aura")));
                    roots.Add(Tuple.Create("Kelvaroq (AppData)", Path.Combine(localApp, "kelvaroq")));
                    try
                    {
                        foreach (string sub in Directory.GetDirectories(localApp))
                        {
                            string n = Path.GetFileName(sub).ToLowerInvariant();
                            if (n.Contains("larp") || n.Contains("aura") || n.Contains("vodka") ||
                                n.Contains("kelvaroq") || n.Contains("americas") || n.Contains("gta") ||
                                n.Contains("pivo") || n.Contains("xenia") || n.Contains("scarlett"))
                            {
                                AddSubtreeRoots(roots, sub, Path.GetFileName(sub) + " (AppData)", 2);
                            }
                        }
                    }
                    catch { }
                }
                string roamApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrEmpty(roamApp) && Directory.Exists(roamApp))
                {
                    try
                    {
                        foreach (string sub in Directory.GetDirectories(roamApp))
                        {
                            string n = Path.GetFileName(sub).ToLowerInvariant();
                            if (n.Contains("larp") || n.Contains("aura") || n.Contains("vodka") ||
                                n.Contains("kelvaroq") || n.Contains("gta") || n.Contains("xenia"))
                            {
                                AddSubtreeRoots(roots, sub, Path.GetFileName(sub) + " (Roaming)", 1);
                            }
                        }
                    }
                    catch { }
                }

                // 4. User folders (Desktop, Downloads, Documents, Saved Games — where first ports are commonly unpacked)
                string userProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var userFolders = new[]
                {
                    Tuple.Create("Рабочий стол", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
                    Tuple.Create("Загрузки", string.IsNullOrEmpty(userProf) ? "" : Path.Combine(userProf, "Downloads")),
                    Tuple.Create("Документы", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
                    Tuple.Create("Сохранённые игры", string.IsNullOrEmpty(userProf) ? "" : Path.Combine(userProf, "Saved Games"))
                };
                foreach (var uf in userFolders)
                {
                    AddSubtreeRoots(roots, uf.Item2, uf.Item1, 2);
                }

                // 5. All fixed drive roots (depth 2, skipping Windows/Program Files)
                try
                {
                    foreach (DriveInfo di in DriveInfo.GetDrives())
                    {
                        if (di.DriveType != DriveType.Fixed || !di.IsReady) continue;
                        AddSubtreeRoots(roots, di.RootDirectory.FullName, "Диск " + di.Name.TrimEnd('\\'), 2);
                    }
                }
                catch { }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string currentSavesNorm = NormalizePath(Path.Combine(_dataDir, "7952987A", "saves"));
                string selfRootNorm = NormalizePath(_rootDir);

                foreach (var item in roots)
                {
                    string basePath = item.Item2;
                    if (string.IsNullOrEmpty(basePath)) continue;
                    string baseNorm = NormalizePath(basePath);
                    if (baseNorm == selfRootNorm || baseNorm.StartsWith(selfRootNorm + "\\", StringComparison.OrdinalIgnoreCase)) continue;

                    TryCollectCandidate(item.Item1, basePath, seen, currentSavesNorm, results, false);
                }
            }
            catch { }
            return results.OrderByDescending(x => x.LastWrite).ThenByDescending(x => x.SlotCount).ToList();
        }

        private static bool TryCollectCandidate(string label, string candidateDir, HashSet<string> seen, string currentSavesNorm, List<SaveCandidate> results, bool allowDirectSaves)
        {
            if (string.IsNullOrEmpty(candidateDir) || !Directory.Exists(candidateDir)) return false;

            // Layout A: <dir>\data\7952987A\saves (standard portable build / game folder)
            // Layout B: <dir>\7952987A\saves (when <dir> is already a `data` folder or title container)
            // Layout C: <dir>\saves (when <dir> is `7952987A`)
            // Layout D: <dir> itself when manually picked and looks like a saves tree (SARC* or 0009*)
            var layouts = new List<Tuple<string, string>>();
            string dataSub = Path.Combine(candidateDir, "data");
            layouts.Add(Tuple.Create(dataSub, Path.Combine(dataSub, "7952987A", "saves")));
            layouts.Add(Tuple.Create(candidateDir, Path.Combine(candidateDir, "7952987A", "saves")));
            string dirName = Path.GetFileName(candidateDir.TrimEnd('\\'));
            if (string.Equals(dirName, "7952987A", StringComparison.OrdinalIgnoreCase))
            {
                DirectoryInfo dp = Directory.GetParent(candidateDir);
                layouts.Add(Tuple.Create(dp != null ? dp.FullName : candidateDir, Path.Combine(candidateDir, "saves")));
            }
            if (allowDirectSaves)
            {
                if (string.Equals(dirName, "saves", StringComparison.OrdinalIgnoreCase))
                {
                    DirectoryInfo tp = Directory.GetParent(candidateDir);
                    DirectoryInfo dp = tp != null ? tp.Parent : null;
                    string dataRoot = (tp != null && string.Equals(tp.Name, "7952987A", StringComparison.OrdinalIgnoreCase) && dp != null) ? dp.FullName : candidateDir;
                    layouts.Add(Tuple.Create(dataRoot, candidateDir));
                }
                else
                {
                    layouts.Add(Tuple.Create(candidateDir, Path.Combine(candidateDir, "saves")));
                    layouts.Add(Tuple.Create(candidateDir, candidateDir));
                }
            }

            foreach (var lay in layouts)
            {
                try
                {
                    string savesDir = lay.Item2;
                    if (!Directory.Exists(savesDir)) continue;
                    string norm = NormalizePath(savesDir);
                    if (norm == currentSavesNorm || !seen.Add(norm)) continue;
                    if (allowDirectSaves && norm == NormalizePath(candidateDir) && !LooksLikeSaveTree(savesDir)) continue;
                    int filesCount = CountSaveFiles(savesDir);
                    if (filesCount == 0) continue;
                    results.Add(new SaveCandidate
                    {
                        SourceName = label,
                        DataRootDir = Path.GetFullPath(lay.Item1),
                        SavesDir = Path.GetFullPath(savesDir),
                        SlotCount = filesCount,
                        LastWrite = GetNewestWriteTime(savesDir)
                    });
                    return true;
                }
                catch { }
            }
            return false;
        }

        private static bool LooksLikeSaveTree(string dir)
        {
            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string n = Path.GetFileName(sub);
                    if (n.StartsWith("0009", StringComparison.OrdinalIgnoreCase) ||
                        n.StartsWith("SARC", StringComparison.OrdinalIgnoreCase)) return true;
                }
                return Directory.GetDirectories(dir, "SARC*", SearchOption.AllDirectories).Length > 0;
            }
            catch { return false; }
        }

        private void PickManualSavesFolder()
        {
            string picked = FolderPicker.Pick(this, "Выберите папку старой сборки, data, 7952987A или saves (или папку с игрой)", _gameDir);
            if (string.IsNullOrEmpty(picked)) return;
            var temp = new List<SaveCandidate>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string currentNorm = NormalizePath(Path.Combine(_dataDir, "7952987A", "saves"));
            if (!TryCollectCandidate("Выбрано: " + Path.GetFileName(picked), picked, seen, currentNorm, temp, true))
            {
                // Search 1 level deeper inside the picked folder just in case
                try
                {
                    foreach (string sub in Directory.GetDirectories(picked))
                    {
                        if (TryCollectCandidate("Выбрано: " + Path.GetFileName(sub), sub, seen, currentNorm, temp, false))
                            break;
                    }
                }
                catch { }
            }

            if (temp.Count == 0)
            {
                ShowDialog("Сейвы не найдены",
                    "В выбранной папке не обнаружены файлы сохранений (7952987A\\saves или SARC*).\n\nПопробуйте выбрать папку старой сборки целиком или папку data внутри неё.",
                    Glyph.Warning, T.Warn, "Закрыть", null);
                return;
            }

            SaveCandidate found = temp[0];
            _manualSaves.RemoveAll(m => NormalizePath(m.SavesDir) == NormalizePath(found.SavesDir));
            _manualSaves.Insert(0, found);
            _foundSaves.RemoveAll(m => NormalizePath(m.SavesDir) == NormalizePath(found.SavesDir));
            _foundSaves.Insert(0, found);
            _selectedSaveIndex = 0;
            RebuildSavesLists();
            Toast(Glyph.Check, "Найдены сейвы: " + found.SourceName, T.Accent);
        }

        private static string NormalizePath(string p)
        {
            try { return Path.GetFullPath(p).TrimEnd('\\').ToUpperInvariant(); }
            catch { return (p ?? "").TrimEnd('\\').ToUpperInvariant(); }
        }

        private static int CountSaveFiles(string savesDir)
        {
            try
            {
                if (!Directory.Exists(savesDir)) return 0;
                return Directory.GetFiles(savesDir, "*", SearchOption.AllDirectories).Count(f => new FileInfo(f).Length > 0);
            }
            catch { return 0; }
        }

        private static DateTime GetNewestWriteTime(string dir)
        {
            DateTime max = Directory.GetLastWriteTime(dir);
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    DateTime t = File.GetLastWriteTime(f);
                    if (t > max) max = t;
                }
            }
            catch { }
            return max;
        }

        private SaveCandidate SelectedSaveCandidate()
        {
            if (_selectedSaveIndex < 0 || _selectedSaveIndex >= _foundSaves.Count) return null;
            return _foundSaves[_selectedSaveIndex];
        }

        private int ActiveSaveCount()
        {
            return CountSaveFiles(Path.Combine(_dataDir, "7952987A", "saves"));
        }

        private bool ImportSavesFromCandidate(SaveCandidate c, bool feedback)
        {
            try
            {
                string targetTitle = Path.Combine(_dataDir, "7952987A");
                string targetSaves = Path.Combine(targetTitle, "saves");
                BackupCurrentSaves(targetSaves);
                CopyDirectory(c.SavesDir, targetSaves);
                string srcStorage = Path.Combine(c.DataRootDir, "7952987A", "storage");
                if (Directory.Exists(srcStorage)) CopyDirectory(srcStorage, Path.Combine(targetTitle, "storage"));
                if (feedback) Toast(Glyph.Check, "Сейвы скопированы из «" + c.SourceName + "»", T.Accent);
                RefreshSavesStatus();
                return true;
            }
            catch (Exception ex)
            {
                ShowDialog("Не удалось скопировать сейвы", ex.Message, Glyph.Error, T.Danger, "Закрыть", null);
                return false;
            }
        }

        private void LinkSavesToCandidate(SaveCandidate c, bool feedback)
        {
            _dataDir = c.DataRootDir;
            WriteTextTrimmed(Path.Combine(_rootDir, "data-dir.txt"), _dataDir);
            try
            {
                DirectoryInfo dp = Directory.GetParent(c.DataRootDir);
                string modsNearby = dp != null ? Path.Combine(dp.FullName, "mods") : null;
                if (modsNearby != null && Directory.Exists(modsNearby))
                {
                    _modsDir = modsNearby;
                    WriteTextTrimmed(Path.Combine(_rootDir, "mods-dir.txt"), _modsDir);
                }
            }
            catch { }
            if (feedback) Toast(Glyph.Link, "Подключена общая папка data", T.Accent);
            RefreshSavesStatus();
        }

        private void BackupCurrentSaves(string targetSaves)
        {
            if (CountSaveFiles(targetSaves) == 0) return;
            string backupDir = Path.Combine(_rootDir, "save-backups", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            CopyDirectory(targetSaves, backupDir);
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            foreach (string sub in Directory.GetDirectories(sourceDir))
                CopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)));
        }

        // ===================== ACTIONS =====================

        private bool CreateDesktopShortcut()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string lnkPath = Path.Combine(desktop, "AURA (big-aura).lnk");
                string selfExe = Process.GetCurrentProcess().MainModule.FileName;
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic sc = shell.CreateShortcut(lnkPath);
                sc.TargetPath = selfExe;
                sc.WorkingDirectory = _rootDir;
                sc.Description = "Запуск AURA через big-aura";
                sc.IconLocation = selfExe + ",0";
                sc.Save();
                return true;
            }
            catch (Exception ex)
            {
                ShowDialog("Не удалось создать ярлык", ex.Message, Glyph.Warning, T.Warn, "Закрыть", null);
                return false;
            }
        }

        /// <summary>Keeps the legacy PLAY.cmd (used by README / old shortcuts) pointing at the chosen preset.</summary>
        private void WriteLegacyPlayCmd()
        {
            try
            {
                PresetProfile p = Preset(_selectedPresetId);
                File.WriteAllText(Path.Combine(_rootDir, "PLAY.cmd"), "@echo off\r\ncall \"%~dp0" + p.CmdFile + "\"\r\n", Encoding.ASCII);
            }
            catch { }
        }

        private void PrepareShaders()
        {
            if (_isBusy || !ValidateReadyForRun()) return;
            SaveLauncherConfig();
            PresetProfile p = Preset(_selectedPresetId);
            SetBusy(true, false, "Прогрев шейдеров запущен в отдельном окне консоли…");

            Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = EngineFor(p),
                        Arguments = "prepare-shaders --prepare-mode balanced",
                        WorkingDirectory = _engineDir,
                        UseShellExecute = false
                    };
                    ApplyEnvironment(psi, p, 40, false);
                    using (Process proc = Process.Start(psi))
                    {
                        proc.WaitForExit();
                        int code = proc.ExitCode;
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (code == 0)
                            {
                                SetBusy(false, false, "Шейдеры прогреты — можно играть без фризов.", StatusKind.Ok);
                                Toast(Glyph.Check, "Прогрев шейдеров завершён", T.Accent);
                            }
                            else SetBusy(false, false, string.Format("Прогрев завершился с кодом {0}.", code), StatusKind.Warn);
                        }));
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(() => SetBusy(false, false, "Ошибка прогрева: " + ex.Message, StatusKind.Error)));
                }
            });
        }

        private void Play()
        {
            if (_isBusy || !ValidateReadyForRun()) return;

            if (Process.GetProcessesByName("aura").Length > 0 || Process.GetProcessesByName("aura-ghetto").Length > 0 || Process.GetProcessesByName("vodka").Length > 0 ||
                Process.GetProcessesByName("pivo").Length > 0)
            {
                ShowDialog("Игра уже запущена", "Сначала закройте текущую сессию игры, затем запускайте снова.", Glyph.Warning, T.Warn, "Понятно", null);
                return;
            }

            string activeSaves = Path.Combine(_dataDir, "7952987A", "saves");
            if (_autoPullSaves && CountSaveFiles(activeSaves) == 0 && _foundSaves.Count > 0)
            {
                SaveCandidate best = SelectedSaveCandidate() ?? _foundSaves[0];
                ImportSavesFromCandidate(best, false);
            }

            SaveLauncherConfig();
            PresetProfile p = Preset(_selectedPresetId);

            try
            {
                Directory.CreateDirectory(_cacheDir);
                Directory.CreateDirectory(_dataDir);
                Directory.CreateDirectory(_modsDir);
                BackupCurrentSaves(activeSaves);

                string titleData = Path.Combine(_dataDir, "7952987A");
                Directory.CreateDirectory(titleData);
                string settingsPath = Path.Combine(titleData, "settings.ini");
                string presetIni = Path.Combine(_rootDir, "presets", p.IniFile);
                if (!_keepSettings && File.Exists(presetIni))
                {
                    string firstBak = settingsPath + ".before-big-aura.bak";
                    if (File.Exists(settingsPath) && !File.Exists(firstBak)) File.Copy(settingsPath, firstBak, true);
                    File.Copy(presetIni, settingsPath, true);
                }
                RepairSettings(settingsPath);

                int effOw, effOh, effRw, effRh; double effSc; string effUp;
                GetEffectiveResolution(out effOw, out effOh, out effRw, out effRh, out effSc, out effUp);
                string logDir = Path.Combine(_rootDir, "logs", string.Format("{0}-{1}p-card{2}{3}",
                    DateTime.Now.ToString("yyyyMMdd-HHmmss"), effRh, CardBudgetFor(p), _console == "series-x" ? "-seriesx" : ""));
                Directory.CreateDirectory(logDir);

                string titleExe = Path.Combine(_gameDir, "game_scarlett_master.exe");
                var psi = new ProcessStartInfo
                {
                    FileName = EngineFor(p),
                    Arguments = string.Format("run \"{0}\" --execute --console {3} --stream-budget {1} --card-budget {2} -- -skipToIIS",
                        titleExe, p.StreamBudget, CardBudgetFor(p), _console),
                    WorkingDirectory = _engineDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                ApplyEnvironment(psi, p, FpsLimitFor(p), _detailedLogs);

                SetBusy(true, true, "Игра запущена · " + p.Title + " · лог пишется в logs\\" + Path.GetFileName(logDir));
                Task.Run(() => RunGameProcess(psi, logDir));
            }
            catch (Exception ex)
            {
                SetBusy(false, false, "Ошибка запуска: " + ex.Message, StatusKind.Error);
                ShowDialog("Не удалось запустить игру", ex.Message, Glyph.Error, T.Danger, "Закрыть", null);
            }
        }

        private void RunGameProcess(ProcessStartInfo psi, string logDir)
        {
            int exitCode = -1;
            try
            {
                // The launcher steps aside while the game runs: lower priority, no ambient animations.
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                using (var proc = new Process { StartInfo = psi })
                using (var outWriter = new StreamWriter(Path.Combine(logDir, "log.txt"), false, Encoding.UTF8) { AutoFlush = true })
                using (var errWriter = new StreamWriter(Path.Combine(logDir, "log.err"), false, Encoding.UTF8) { AutoFlush = true })
                {
                    object outLock = new object();
                    object errLock = new object();
                    proc.OutputDataReceived += (s, ev) => { if (ev.Data != null) lock (outLock) outWriter.WriteLine(ev.Data); };
                    proc.ErrorDataReceived += (s, ev) => { if (ev.Data != null) lock (errLock) errWriter.WriteLine(ev.Data); };
                    proc.Start();
                    try { proc.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.WaitForExit();
                    exitCode = proc.ExitCode;
                }
            }
            catch (Exception ex)
            {
                Dispatcher.BeginInvoke(new Action(() => SetBusy(false, false, "Ошибка процесса: " + ex.Message, StatusKind.Error)));
                return;
            }
            finally
            {
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal; } catch { }
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (exitCode == 0) SetBusy(false, false, "Сессия завершена. Лог: logs\\" + Path.GetFileName(logDir), StatusKind.Ok);
                else SetBusy(false, false, string.Format("Игра завершилась с кодом {0}. Смотрите logs\\{1}\\log.err", exitCode, Path.GetFileName(logDir)), StatusKind.Warn);
                RefreshSavesStatus();
            }));
        }

        /// <summary>Ghetto always runs with at least a 60 FPS limit; 0 stays "no limit".</summary>
        private int FpsLimitFor(PresetProfile p)
        {
            return p.Id == "ghetto" && _fpsLimit > 0 && _fpsLimit < 60 ? 60 : _fpsLimit;
        }

        /// <summary>Ghetto has an engine of its own: the draws it leaves out are not in aura.exe.</summary>
        private string EngineFor(PresetProfile p)
        {
            return p.Id == "ghetto" ? Path.Combine(_engineDir, "aura-ghetto.exe") : _auraExe;
        }

        private int CardBudgetFor(PresetProfile p)
        {
            return p.Id == "ghetto" && _vramGb > 0 && _vramGb <= 4.5 ? 3450 : p.CardBudget;
        }

        // Auto keeps ray tracing to Quality. Ghetto drops the passes it needs.
        private bool UsesHardwareRt(PresetProfile p)
        {
            if (!_hasHardwareRt || p.Id == "ghetto" || _rtMode == "off") return false;
            return _rtMode == "on" || p.Id == "quality";
        }

        /// <summary>
        /// The engine ignores a value that is not on its list and runs with the default, which is 100% crowd and traffic.
        /// Profiles up to v1.0.8 wrote such values (15%, 20%, 35%), and they stay in the file when F10 settings are kept.
        /// </summary>
        internal static string RepairSettingLine(string line)
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) return line;
            string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
            double[] allowed;
            bool percent = false, nearest = false;
            switch (key)
            {
                case "crowd_density":
                case "traffic_density": allowed = new double[] { 0, 10, 25, 40, 50, 65, 75, 85, 100, 125, 150 }; percent = true; break;
                case "max_tex_upgrades_per_frame": allowed = new double[] { 1, 2, 5, 10, 20, 40 }; break;
                case "upscaler_sharpening": allowed = new double[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1 }; nearest = true; break;
                case "small_cull_threshold": allowed = new double[] { 0, 0.5, 1, 2, 4 }; break;
                case "lod_scale":
                case "grass_lod": allowed = new double[] { 0.25, 0.5, 0.75, 1, 1.5, 2, 4 }; nearest = true; break;
                default: return line;
            }
            // "0.35" is the engine's other way to write 35%.
            if (percent && !value.EndsWith("%")) return line;
            double v;
            if (!double.TryParse(value.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return line;
            if (allowed.Any(a => Math.Abs(a - v) < 0.0001)) return line;
            double best = nearest ? allowed.OrderBy(a => Math.Abs(a - v)).First()
                                  : allowed.Where(a => a < v).DefaultIfEmpty(allowed[0]).Max();
            return line.Substring(0, eq) + "= " + best.ToString(CultureInfo.InvariantCulture) + (percent ? "%" : "");
        }

        private static void RepairSettings(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string old = File.ReadAllText(path);
                string now = string.Join("\n", old.Split('\n').Select(l =>
                    l.EndsWith("\r") ? RepairSettingLine(l.Substring(0, l.Length - 1)) + "\r" : RepairSettingLine(l)));
                if (now != old) File.WriteAllText(path, now, new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>
        /// Auto is 1080p. Without a size given, Series X starts at 3840x2160, and the game keeps its last size in its
        /// own save, so a 4K run would carry over to Series S. A size picked in F10 stays when F10 settings are kept.
        /// </summary>
        private bool PinsDefaultOutput()
        {
            if (!_keepSettings) return true;
            if (_console != "series-x") return false;
            try
            {
                string ini = Path.Combine(_dataDir, "7952987A", "settings.ini");
                foreach (string line in File.ReadAllLines(ini))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim() == "resolution")
                        return line.Substring(eq + 1).Trim().ToLowerInvariant() == "default";
                }
            }
            catch { }
            return true;
        }

        private void ApplyEnvironment(ProcessStartInfo psi, PresetProfile p, int fpsLimit, bool detailedLogs)
        {
            var keysToClear = psi.EnvironmentVariables.Keys.Cast<string>()
                .Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (string k in keysToClear) psi.EnvironmentVariables.Remove(k);
            var env = psi.EnvironmentVariables;
            var inv = CultureInfo.InvariantCulture;

            env["LARP_GAME_DIR"] = _gameDir;
            env["LARP_CACHE_DIR"] = _cacheDir;
            env["LARP_DATA_DIR"] = _dataDir;
            env["LARP_MODS_DIR"] = _modsDir;
            env["LARP_FRAME_RATE"] = fpsLimit.ToString(inv);
            if (_outputResolution != "auto")
                env["LARP_RESOLUTION"] = _outputResolution;
            else if (PinsDefaultOutput())
                env["LARP_RESOLUTION"] = "1920x1080";
            if (_renderScale != "auto")
                env["LARP_UPSCALER_SCALE"] = _renderScale;
            else if (!_keepSettings)
                env["LARP_UPSCALER_SCALE"] = p.Scale.ToString(inv);
            if (_upscaler != "auto")
                env["LARP_UPSCALER"] = _upscaler;
            else if (p.Id == "rtxlaptop" || p.Id == "rtxlite")
                env["LARP_UPSCALER"] = "dlss";
            env["LARP_MEM_LOG"] = detailedLogs ? "1" : "0";
            env["LARP_CARD_TIMES"] = detailedLogs ? "1" : "0";
            env["LARP_FP16_FULL"] = "0";

            env["LARP_DLSS_PATH"] = Path.Combine(_engineDir, "dlss");
            env["LARP_FSR_PATH"] = Path.Combine(_engineDir, "fsr");
            env["LARP_XESS_PATH"] = Path.Combine(_engineDir, "xess");
            env["LARP_STREAMLINE_DIR"] = Path.Combine(_engineDir, "streamline");
            env["LARP_SHADER_REPLACE"] = Path.Combine(_engineDir, "shader-replace");
            env["LARP_SHADER_OFF"] = "adc5c689b0552cc2,89a622617919c92a,a6a6702e5c2a8ba9,b7a81f5b96f4ca93";

            // GTX 16xx / non-DXR1.1 & CleanFast/Turbo: proven SoftRT + RDNA1 ambient stand-in.
            // Setting LARP_RT=off + LARP_SOFT_RT=0 causes white haze / overexposure on GTX 1650/1660.
            bool hardwareRt = UsesHardwareRt(p);
            if (!hardwareRt)
            {
                env["LARP_SOFT_RT"] = "1";
                env["LARP_SOFT_RT_MISS"] = "1";
                env["LARP_RDNA1_AMBIENT"] = "0.85";
                env["LARP_RDNA1_AMBIENT_SHADE"] = "0.45,0.18";
                env["LARP_RDNA1_AMBIENT_REFLECT"] = "0.80";
                env["LARP_RDNA1_AMBIENT_AIR"] = "1.20";
                env["LARP_RDNA1_AMBIENT_ALPHA"] = "1.0";
            }

            env["LARP_DYN_LOD"] = "28,31,0.35,0.50";
            env["LARP_STREAM_KEEP_SMALL"] = p.KeepSmall.ToString(inv);
            env["LARP_KEPT_MIPS_MB"] = p.KeptMips.ToString(inv);
            // LARP_PIPELINE_WORKERS stays unset: the engine sizes its shader compilers by CPU and free RAM. Two fixed ones
            // left a first start without a shader cache waiting for shaders in the world.
            env["LARP_THIN_THREADS"] = ComputeThinThreads().ToString(inv);
            if (_coresMode != "auto") env["LARP_CORES"] = _coresMode;
            env["LARP_COMPILE_RAM_LOW_MB"] = "1024";
            env["LARP_DSTORAGE_CACHE_GB"] = "20";

            env["LARP_SUN_TILE_PACK"] = "1";
            env["LARP_WATER_TAPS"] = "1";
            env["LARP_OPT_RELEASE_HELD"] = "1";
            env["LARP_OPT_VIEW_MIRROR"] = "1";
            env["LARP_MESH_EXACT"] = "0";
            env["LARP_CARD_OVER_MOST"] = p.CardOver.ToString(inv);

            env["LARP_VIGNETTE"] = "0";
            env["LARP_DARK_EDGES"] = "0";
            env["LARP_HEAT_HAZE"] = "0";
            env["LARP_DEPTH_OF_FIELD"] = "0";
            env["LARP_LAZY_PIPELINES"] = "1";
            env["LARP_REFLEX"] = "off";

            env["LARP_CARD_COPIES_MB"] = p.CardCopiesMb.ToString(inv);
            env["LARP_TEX_BLOCK_MB"] = p.TexBlock.ToString(inv);
            env["LARP_PIPELINE_EVICT"] = "0";
            env["LARP_PLACE_MOVE"] = "0";
            env["LARP_COPY_SLAB_MB"] = p.CopySlabMb.ToString(inv);
            env["LARP_CARD_HEAP_MB"] = p.CardHeapMb.ToString(inv);

            // Long-session VRAM stability
            env["LARP_VRAM_FULL_PCT"] = "86";
            env["LARP_VRAM_GIVE_BACK"] = "1";
            env["LARP_COLD_RESIDENCY"] = "1";
            // Every profile: 4 MiB heaps leave fewer empty holes in the card's memory.
            env["LARP_HEAP_TIGHT"] = "1";

            // Same switches as launch\play.ps1 -Tuned39 / -Ghetto.
            bool ghetto = p.Id == "ghetto";
            bool rtxLaptop = p.Id == "rtxlaptop" || p.Id == "rtxlite";
            if (p.Id == "cleanfast" || ghetto || rtxLaptop)
            {
                foreach (string k in new[] { "LARP_SUN_TILE_PACK", "LARP_WATER_TAPS", "LARP_VRAM_FULL_PCT", "LARP_VRAM_GIVE_BACK", "LARP_COLD_RESIDENCY" })
                    env.Remove(k);
                if (!hardwareRt)
                {
                    env["LARP_SHADER_REPLACE"] = Path.Combine(_engineDir, "shader-replace-gather");
                    env["LARP_RDNA1_AMBIENT_REFLECT"] = "0.60";
                    env["LARP_RDNA1_AMBIENT_AIR"] = "0.80";
                    env["LARP_RDNA1_AMBIENT_ALPHA"] = "0.80";
                    env["LARP_RDNA1_AMBIENT_ROOM"] = "1";
                }
                env["LARP_COMPACT_PACE"] = "1";
                env["LARP_THIN_PRIORITY"] = "1";
            }
            if (p.Id == "cleanfast" || p.Id == "rtxlaptop")
            {
                env["LARP_SHADOW_FAR"] = "2";
                if (!hardwareRt)
                {
                    env["LARP_LIGHT_GRID"] = "1";
                    env["LARP_GLASS_SHADE"] = "0.6";
                    // Lone white dots in the reflections of wet roads and puddles at night.
                    env["LARP_REFLECT_SPARKS"] = "1.5";
                }
            }
            if (ghetto)
            {
                env.Remove("LARP_DYN_LOD");
                env["LARP_GHETTO"] = "1";
                env["LARP_GHETTO_SHADOWS"] = "1";
                env["LARP_GHETTO_FILE"] = Path.Combine(_rootDir, "presets", "ghetto-skip.txt");
            }
        }

        private bool ValidateReadyForRun()
        {
            string engineExe = EngineFor(Preset(_selectedPresetId));
            if (!File.Exists(engineExe))
            {
                if (ShowDialog("Не найден движок",
                    "Рядом с big-aura.exe нет файла engine\\" + Path.GetFileName(engineExe) + ". Если вы скачали только EXE — распакуйте полный архив сборки и запускайте лаунчер из него.",
                    Glyph.Error, T.Danger, "Открыть Releases", "Закрыть"))
                    OpenUrl(ReleasesUrl);
                return false;
            }
            if (!IsGameDir(_gameDir))
            {
                if (ShowDialog("Укажите папку игры", "Лаунчер не знает, где лежит game_scarlett_master.exe. Выберите папку с игрой.",
                    Glyph.Folder, T.Warn, "Выбрать папку", "Отмена"))
                    BrowseGameDir();
                return IsGameDir(_gameDir);
            }
            return true;
        }

        private static void WriteTextTrimmed(string path, string text)
        {
            try { File.WriteAllText(path, text + Environment.NewLine, new UTF8Encoding(false)); } catch { }
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        private static void OpenFolder(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        // ===================== DIALOGS & TOASTS =====================

        private readonly List<DispatcherFrame> _dialogFrames = new List<DispatcherFrame>();

        private void CloseAllDialogs()
        {
            foreach (DispatcherFrame f in _dialogFrames) f.Continue = false;
        }

        /// <summary>In-app modal dialog (no native MessageBox). Blocks like ShowDialog but keeps animations running.</summary>
        private bool ShowDialog(string title, string message, string glyph, Color color, string primary, string secondary)
        {
            bool result = false;
            var frame = new DispatcherFrame();

            var scrim = new Border { Background = T.B(Color.FromArgb(0xB8, 0x05, 0x06, 0x09)) };
            var card = new Border
            {
                Width = 440,
                Background = T.B(T.Panel),
                BorderBrush = T.B(T.BorderHi),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(26, 24, 26, 22),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var st = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            head.Children.Add(Ui.IconTile(glyph, color, 40));
            head.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.Bold, Foreground = T.B(T.Fg), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 320 });
            st.Children.Add(head);
            st.Children.Add(new TextBlock { Text = message, FontSize = 13.5, Foreground = T.B(T.Muted), TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(0, 0, 0, 22) });

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Action<bool> close = r =>
            {
                result = r;
                Anim.Fade(_overlayLayer, 0, 160, 0, () => { frame.Continue = false; });
            };
            if (!string.IsNullOrEmpty(secondary))
            {
                var sb = Ui.Button("Btn.Ghost", null, secondary);
                sb.Margin = new Thickness(0, 0, 8, 0);
                sb.Click += delegate { close(false); };
                btns.Children.Add(sb);
            }
            var pb = Ui.Button("Btn.Secondary", null, primary);
            pb.MinWidth = 110;
            pb.IsDefault = true;
            pb.Click += delegate { close(true); };
            btns.Children.Add(pb);
            st.Children.Add(btns);
            card.Child = st;

            _overlayLayer.Children.Clear();
            _overlayLayer.Children.Add(scrim);
            _overlayLayer.Children.Add(card);
            _overlayLayer.Visibility = Visibility.Visible;
            _overlayLayer.Opacity = 0;
            Anim.Fade(_overlayLayer, 1, 180);
            Anim.In(card, 0, 14, 300);
            Anim.Pop(card, 0.96, 340);
            scrim.MouseLeftButtonUp += delegate { if (!string.IsNullOrEmpty(secondary)) close(false); };
            pb.Focus();

            _dialogFrames.Add(frame);
            Dispatcher.PushFrame(frame);
            _dialogFrames.Remove(frame);

            _overlayLayer.Visibility = Visibility.Collapsed;
            _overlayLayer.Children.Clear();
            return result;
        }

        private void Toast(string glyph, string text, Color color)
        {
            var dp = new DockPanel();
            var ic = Ui.Icon(glyph, 13, color);
            ic.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(ic, Dock.Left);
            dp.Children.Add(ic);
            dp.Children.Add(new TextBlock { Text = text, FontSize = 13, Foreground = T.B(T.Fg), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            var toast = new Border
            {
                Background = T.B(T.SurfaceHi),
                BorderBrush = T.B(T.A(color, 0x66)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 11, 16, 11),
                Margin = new Thickness(0, 0, 0, 8),
                Child = dp,
                IsHitTestVisible = false
            };
            _toastHost.Children.Add(toast);
            Anim.In(toast, 24, 0, 300);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
            timer.Tick += delegate
            {
                timer.Stop();
                Anim.Out_(toast, 24, 0, 260, () => _toastHost.Children.Remove(toast));
            };
            timer.Start();
        }

        // ===================== UPDATES (GITHUB RELEASES) =====================

        private static Version TryParseSemVer(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            Version v;
            return System.Version.TryParse(s, out v) ? v : null;
        }

        private void CheckForUpdatesAsync(bool manual)
        {
            if (_updating) return;
            // A click during the silent check at the start is answered by that check.
            if (manual) { _manualCheck = true; SetUpdateCheckBusy(true); }
            if (_checkingUpdate) return;
            _checkingUpdate = true;

            Task.Run(() => FetchLatestRelease()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                _checkingUpdate = false;
                manual = _manualCheck;
                _manualCheck = false;
                SetUpdateCheckBusy(false);
                UpdateInfo found = null;
                try { found = t.Result; } catch { }

                if (found == null)
                {
                    if (manual) Toast(Glyph.Warning, "Не удалось проверить обновления (проверьте интернет)", T.Warn);
                    return;
                }

                Version current = TryParseSemVer(Version) ?? new Version(1, 0, 0);
                if (found.ParsedVersion != null && found.ParsedVersion > current &&
                    (!string.IsNullOrEmpty(found.ZipUrl) || !string.IsNullOrEmpty(found.ExeUrl)))
                {
                    _availableUpdate = found;
                    if (manual && string.Equals(_dismissedUpdateTag, found.TagName, StringComparison.OrdinalIgnoreCase))
                    {
                        _dismissedUpdateTag = "";
                        SaveLauncherConfig();
                    }
                    OnUpdateAvailableChanged(manual);
                    if (manual) PromptOrDownloadUpdate();
                }
                else
                {
                    _availableUpdate = null;
                    OnUpdateAvailableChanged(false);
                    if (manual) Toast(Glyph.Check, "У вас актуальная версия (v" + Version + ")", T.Accent);
                }
            })));
        }

        private static UpdateInfo FetchLatestRelease()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                req.Method = "GET";
                req.UserAgent = "big-aura-launcher/" + Version;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 7000;
                req.ReadWriteTimeout = 7000;

                string json;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    json = sr.ReadToEnd();
                }

                var ser = new JavaScriptSerializer();
                var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return null;

                object tagObj, htmlObj, bodyObj, assetsObj;
                string tag = root.TryGetValue("tag_name", out tagObj) ? Convert.ToString(tagObj) : "";
                Version parsed = TryParseSemVer(tag);
                if (parsed == null) return null;

                var info = new UpdateInfo
                {
                    TagName = tag,
                    ParsedVersion = parsed,
                    HtmlUrl = root.TryGetValue("html_url", out htmlObj) ? Convert.ToString(htmlObj) : ReleasesUrl,
                    Notes = root.TryGetValue("body", out bodyObj) ? Convert.ToString(bodyObj) : ""
                };

                var assets = root.TryGetValue("assets", out assetsObj) ? assetsObj as object[] : null;
                if (assets != null)
                {
                    foreach (object item in assets)
                    {
                        var map = item as Dictionary<string, object>;
                        if (map == null) continue;
                        object nameObj, urlObj, sizeObj;
                        string name = map.TryGetValue("name", out nameObj) ? Convert.ToString(nameObj) : "";
                        string url = map.TryGetValue("browser_download_url", out urlObj) ? Convert.ToString(urlObj) : "";
                        long size = 0;
                        if (map.TryGetValue("size", out sizeObj) && sizeObj != null) long.TryParse(Convert.ToString(sizeObj), out size);

                        if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(info.ZipUrl))
                        {
                            info.ZipName = name;
                            info.ZipUrl = url;
                            info.ZipSize = size;
                        }
                        else if (string.Equals(name, "big-aura.exe", StringComparison.OrdinalIgnoreCase))
                        {
                            info.ExeUrl = url;
                        }
                    }
                }
                return info;
            }
            catch
            {
                return null;
            }
        }

        private void DismissUpdateBanner(bool neverShowThisVersion)
        {
            if (neverShowThisVersion && _availableUpdate != null)
            {
                _dismissedUpdateTag = _availableUpdate.TagName;
                SaveLauncherConfig();
                Toast(Glyph.Info, "Уведомление для " + _availableUpdate.TagName + " скрыто (иконка загрузки осталась слева)", T.Muted);
            }
            if (_updateBanner != null) _updateBanner.Visibility = Visibility.Collapsed;
        }

        private void PromptOrDownloadUpdate()
        {
            if (_availableUpdate == null || _updating) return;
            if (_isBusy)
            {
                ShowDialog("Игра запущена", "Сначала закройте игру, а потом запускайте обновление.", Glyph.Warning, T.Warn, "Понятно", null);
                return;
            }
            string sizeNote = _availableUpdate.ZipSize > 0
                ? string.Format(CultureInfo.InvariantCulture, " (~{0:0.0} МБ)", _availableUpdate.ZipSize / (1024.0 * 1024.0))
                : "";
            string msg = string.Format(
                "Доступна новая версия {0} (у вас v{1}).\n\nСкачать и установить обновление{2}?\nВаши сохранения, кэш шейдеров и настройки сохранятся.",
                _availableUpdate.TagName, Version, sizeNote);
            if (ShowDialog("Обновление big-aura", msg, Glyph.Refresh, T.Accent, "Скачать и обновить", "Отмена"))
            {
                DownloadAndApplyUpdate(_availableUpdate);
            }
        }

        private void DownloadAndApplyUpdate(UpdateInfo upd)
        {
            if (upd == null || _updating || _isBusy) return;
            bool useZip = !string.IsNullOrEmpty(upd.ZipUrl);
            string url = useZip ? upd.ZipUrl : upd.ExeUrl;
            if (string.IsNullOrEmpty(url)) { OpenUrl(upd.HtmlUrl); return; }

            _updating = true;
            if (_playBtn != null) _playBtn.IsEnabled = false;
            if (_prepBtn != null) _prepBtn.IsEnabled = false;
            if (_updateDownloadBtn != null) _updateDownloadBtn.IsEnabled = false;
            if (_updateBanner != null) _updateBanner.IsEnabled = false;
            SetStatus("Скачивание обновления " + upd.TagName + "… 0%", StatusKind.Busy);

            string tempRoot = Path.Combine(Path.GetTempPath(), "big-aura-upd-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(tempRoot);
            string downloadPath = Path.Combine(tempRoot, useZip ? (upd.ZipName ?? "update.zip") : "big-aura.exe");

            Task.Run(() =>
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                int lastPct = -1;
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "big-aura-launcher/" + Version);
                    wc.DownloadProgressChanged += (s, ev) =>
                    {
                        if (ev.ProgressPercentage != lastPct)
                        {
                            lastPct = ev.ProgressPercentage;
                            double mb = ev.BytesReceived / (1024.0 * 1024.0);
                            double tot = ev.TotalBytesToReceive > 0 ? ev.TotalBytesToReceive / (1024.0 * 1024.0) : 0;
                            string msg = tot > 0
                                ? string.Format(CultureInfo.InvariantCulture, "Скачивание {0}: {1}% ({2:0.1} / {3:0.1} МБ)", upd.TagName, lastPct, mb, tot)
                                : string.Format(CultureInfo.InvariantCulture, "Скачивание {0}: {1:0.1} МБ", upd.TagName, mb);
                            Dispatcher.BeginInvoke(new Action(() => SetStatus(msg, StatusKind.Busy)));
                        }
                    };
                    wc.DownloadFileTaskAsync(new Uri(url), downloadPath).Wait();
                }

                string cmdPath = Path.Combine(tempRoot, "apply.cmd");
                string selfExe = Process.GetCurrentProcess().MainModule.FileName;

                if (useZip)
                {
                    Dispatcher.BeginInvoke(new Action(() => SetStatus("Распаковка обновления " + upd.TagName + "…", StatusKind.Busy)));
                    string unpackDir = Path.Combine(tempRoot, "unpack");
                    ZipFile.ExtractToDirectory(downloadPath, unpackDir);

                    string sourceDir = unpackDir;
                    string[] topDirs = Directory.GetDirectories(unpackDir);
                    if (topDirs.Length == 1 && Directory.GetFiles(unpackDir).Length == 0)
                        sourceDir = topDirs[0];

                    foreach (string keepDir in new[] { "data", "cache", "mods", "logs", "save-backups" })
                    {
                        string p = Path.Combine(sourceDir, keepDir);
                        if (Directory.Exists(p)) Directory.Delete(p, true);
                    }
                    foreach (string keepFile in new[] { "game-dir.txt", "data-dir.txt", "cache-dir.txt", "mods-dir.txt", "launcher-config.ini", "PLAY.cmd" })
                    {
                        string p = Path.Combine(sourceDir, keepFile);
                        if (File.Exists(p)) File.Delete(p);
                    }

                    string script = string.Join("\r\n", new[]
                    {
                        "@echo off",
                        "chcp 65001 >nul",
                        "ping 127.0.0.1 -n 3 >nul",
                        string.Format("robocopy \"{0}\" \"{1}\" /E /IS /IT /R:5 /W:1 >nul", sourceDir.TrimEnd('\\'), _rootDir.TrimEnd('\\')),
                        string.Format("start \"\" \"{0}\"", selfExe),
                        string.Format("rd /s /q \"{0}\" >nul 2>&1", tempRoot)
                    });
                    File.WriteAllText(cmdPath, script, new UTF8Encoding(false));
                }
                else
                {
                    string script = string.Join("\r\n", new[]
                    {
                        "@echo off",
                        "chcp 65001 >nul",
                        "ping 127.0.0.1 -n 3 >nul",
                        string.Format("move /y \"{0}\" \"{1}\" >nul", downloadPath, selfExe),
                        string.Format("start \"\" \"{0}\"", selfExe),
                        string.Format("rd /s /q \"{0}\" >nul 2>&1", tempRoot)
                    });
                    File.WriteAllText(cmdPath, script, new UTF8Encoding(false));
                }
                return cmdPath;
            }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (t.IsFaulted || t.Exception != null)
                {
                    _updating = false;
                    if (_playBtn != null) _playBtn.IsEnabled = true;
                    if (_prepBtn != null) _prepBtn.IsEnabled = true;
                    if (_updateDownloadBtn != null) _updateDownloadBtn.IsEnabled = true;
                    if (_updateBanner != null) _updateBanner.IsEnabled = true;
                    SetStatus("Ошибка загрузки обновления.", StatusKind.Warn);
                    string err = t.Exception != null && t.Exception.InnerException != null ? t.Exception.InnerException.Message : "Сбой сети";
                    if (ShowDialog("Не удалось скачать обновление", err + "\n\nОткрыть страницу релизов на GitHub?", Glyph.Error, T.Danger, "Открыть GitHub", "Закрыть"))
                        OpenUrl(upd.HtmlUrl);
                    return;
                }

                string cmd = t.Result;
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + cmd + "\"",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = true
                });
                Application.Current.Shutdown();
            })));
        }

        // ===================== ENTRY =====================

        [STAThread]
        public static void Main(string[] args)
        {
            bool setup = args.Any(a => string.Equals(a, "--setup", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(a, "/setup", StringComparison.OrdinalIgnoreCase));
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("BigAura.Theme.xaml"))
                {
                    if (s != null) app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(s));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Theme load failed: " + ex.Message, "big-aura");
            }
            app.Run(new MainWindow(setup));
        }
    }
}
