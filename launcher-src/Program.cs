using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace BigAuraLauncher
{
    public class PresetProfile
    {
        public string Id;
        public string Title;
        public string Subtitle;
        public string Badge;
        public string IniFile;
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
        public int PipelineWorkers;
        public string WhySummary;
        public string SpecsText;
        public string TipText;
    }

    public class SaveCandidate
    {
        public string SourceName;
        public string DataRootDir;
        public string SavesDir;
        public int SlotCount;
        public DateTime LastWrite;

        public string DisplayText
        {
            get
            {
                return string.Format("{0} ({1} сл., изм. {2:dd.MM.yyyy HH:mm}) — {3}",
                    SourceName, SlotCount, LastWrite, DataRootDir);
            }
        }
    }

    public static class AppTheme
    {
        public static readonly SolidColorBrush Bg = BrushFrom("#0A0C0A");
        public static readonly SolidColorBrush BgElevated = BrushFrom("#101410");
        public static readonly SolidColorBrush Surface = BrushFrom("#161C17");
        public static readonly SolidColorBrush SurfaceHover = BrushFrom("#1E261F");
        public static readonly SolidColorBrush Border = BrushFrom("#232B24");
        public static readonly SolidColorBrush BorderStrong = BrushFrom("#35443A");
        public static readonly SolidColorBrush Fg = BrushFrom("#EEF5F0");
        public static readonly SolidColorBrush FgMuted = BrushFrom("#96A89B");
        public static readonly SolidColorBrush FgSubtle = BrushFrom("#627366");
        public static readonly SolidColorBrush Accent = BrushFrom("#22C55E");
        public static readonly SolidColorBrush AccentHover = BrushFrom("#16A34A");
        public static readonly SolidColorBrush AccentFg = BrushFrom("#04140A");
        public static readonly SolidColorBrush Warn = BrushFrom("#FBBF24");
        public static readonly SolidColorBrush Danger = BrushFrom("#F87171");
        public static readonly SolidColorBrush CardSelectedBg = BrushFrom("#132016");

        private static SolidColorBrush BrushFrom(string hex)
        {
            var b = (SolidColorBrush)(new BrushConverter().ConvertFrom(hex));
            b.Freeze();
            return b;
        }
    }

    public class MainWindow : Window
    {
        private readonly string _rootDir;
        private readonly string _engineDir;
        private readonly string _auraExe;
        private readonly string _configIniPath;

        private string _gameDir;
        private string _dataDir;
        private string _cacheDir;
        private string _modsDir;
        private string _selectedPresetId = "cleanfast";
        private string _recommendedPresetId = "cleanfast";
        private string _gpuSummary = "Определение видеокарты...";
        private string _cpuSummary = "";

        private List<PresetProfile> _presets;
        private List<SaveCandidate> _foundSaves = new List<SaveCandidate>();
        private Dictionary<string, Border> _presetCards = new Dictionary<string, Border>();

        private TextBlock _hwText;
        private TextBox _gamePathBox;
        private TextBlock _gameStatusText;
        private ComboBox _savesCombo;
        private TextBlock _savesStatusText;
        private CheckBox _autoPullSavesCheck;
        private Button _copySavesBtn;
        private Button _linkSavesBtn;

        private TextBlock _detailTitle;
        private TextBlock _detailWhy;
        private TextBlock _detailSpecs;
        private TextBlock _detailTip;

        private ComboBox _fpsCombo;
        private CheckBox _keepF10Check;
        private CheckBox _detailedLogsCheck;
        private Button _playButton;
        private Button _prepareButton;
        private TextBlock _footerStatus;

        private bool _isBusy = false;

        public MainWindow()
        {
            _rootDir = ResolveRootDir();
            _engineDir = Path.Combine(_rootDir, "engine");
            _auraExe = Path.Combine(_engineDir, "aura.exe");
            _configIniPath = Path.Combine(_rootDir, "launcher-config.ini");

            _presets = BuildPresets();
            BuildWindowChrome();
            LoadHardwareInfo();
            LoadPathsAndConfig();
            BuildUi();
            RefreshGameStatus();
            RefreshSavesAsync();
            SelectPreset(_selectedPresetId);
        }

        private string ResolveRootDir()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (File.Exists(Path.Combine(exeDir, "engine", "aura.exe"))) return exeDir;
            string parent = Directory.GetParent(exeDir) != null ? Directory.GetParent(exeDir).FullName : exeDir;
            if (File.Exists(Path.Combine(parent, "engine", "aura.exe"))) return parent;
            return exeDir;
        }

        private List<PresetProfile> BuildPresets()
        {
            int cores = Environment.ProcessorCount;
            int defaultWorkers = cores >= 12 ? 2 : 2;
            return new List<PresetProfile>
            {
                new PresetProfile
                {
                    Id = "cleanfast",
                    Title = "CleanFast 6 GB",
                    Subtitle = "GTX 1660 / 1660S / RTX 2060",
                    Badge = "РЕКОМЕНДУЕТСЯ",
                    IniFile = "settings-fps-30-cleanfast.ini",
                    Scale = 0.667,
                    CardBudget = 4850,
                    StreamBudget = 1050,
                    CardOver = 3,
                    KeepSmall = 64,
                    KeptMips = 32,
                    CardCopiesMb = 192,
                    TexBlock = 16,
                    CopySlabMb = 2,
                    CardHeapMb = 32,
                    PipelineWorkers = defaultWorkers,
                    WhySummary = "Оптимальный баланс между чёткой картинкой и стабильными 30–40+ FPS на 6 GB картах. Без мыла VRS, без багов SoftRT и с защитой от падения FPS в долгих сессиях.",
                    SpecsText = "• Рендер: 1280×720 → 1080p (FSR Balanced)\n• Память: CardBudget 4850 MB / Stream 1050 MB\n• Город: толпа 25%, трафик 25%, GI medium\n• Оптимизации: -ReflexOff, BindShape, ColdResidency",
                    TipText = "Совет для GTX 1660 SUPER: лёгкий разгон GPU (+120 Core / +600 Mem / PL 108%) вытягивает город с 23–26 до 30–40 FPS. Встроенный FrameGen на 6 GB лучше не включать (съедает VRAM)."
                },
                new PresetProfile
                {
                    Id = "turbo",
                    Title = "Turbo 4–6 GB",
                    Subtitle = "GTX 1650 / RX 570–580 / 4 GB VRAM",
                    Badge = "МАКС. FPS",
                    IniFile = "settings-fps-4gb-turbo.ini",
                    Scale = 0.667,
                    CardBudget = 3800,
                    StreamBudget = 900,
                    CardOver = 4,
                    KeepSmall = 48,
                    KeptMips = 24,
                    CardCopiesMb = 128,
                    TexBlock = 16,
                    CopySlabMb = 2,
                    CardHeapMb = 32,
                    PipelineWorkers = defaultWorkers,
                    WhySummary = "Создан для видеокарт с 4 GB VRAM или слабых 6 GB систем, где игра упирается в нехватку видеопамяти и процессора в плотном городе.",
                    SpecsText = "• Рендер: 1280×720 → 1080p (FSR Balanced)\n• Память: CardBudget 3800 MB / Stream 900 MB\n• Город: толпа 15%, трафик 15%, lod_scale 0.4\n• Агрессивная выгрузка холодных текстур (CardOver 4)",
                    TipText = "Выбирайте этот режим, если на экране мигает предупреждение VRAM FULL или в городе не хватает памяти. Картинка остаётся чистой (720p, без VRS), но машин и пешеходов меньше."
                },
                new PresetProfile
                {
                    Id = "quality",
                    Title = "Quality 8+ GB",
                    Subtitle = "RTX 3060 Ti / 3070 / 4060+ / RX 6700+",
                    Badge = "1080P НАТИВ",
                    IniFile = "settings-fps-8gb-1080p.ini",
                    Scale = 1.0,
                    CardBudget = 6800,
                    StreamBudget = 1400,
                    CardOver = 2,
                    KeepSmall = 128,
                    KeptMips = 64,
                    CardCopiesMb = 256,
                    TexBlock = 16,
                    CopySlabMb = 4,
                    CardHeapMb = 64,
                    PipelineWorkers = 4,
                    WhySummary = "Нативное разрешение 1080p без даунскейла и повышенная дальность прорисовки для видеокарт с запасом видеопамяти от 8 GB и выше.",
                    SpecsText = "• Рендер: нативные 1920×1080 (Scale 1.0, FSR Quality)\n• Память: CardBudget 6800 MB / Stream 1400 MB\n• Город: толпа 50%, трафик 50%, текстуры medium\n• Выше дальность прорисовки (lod_scale 0.75)",
                    TipText = "Не включайте этот режим на 6 GB карте — нативный 1080p + medium текстуры переполнят видеопамять и вызовут фризы по шине PCIe."
                }
            };
        }

        private void BuildWindowChrome()
        {
            Title = "big-aura — Launcher (RT OFF)";
            Width = 960;
            Height = 670;
            MinWidth = 880;
            MinHeight = 610;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = AppTheme.Bg;
            Foreground = AppTheme.Fg;
            FontFamily = new FontFamily("Segoe UI");

            string ico = Path.Combine(_rootDir, "launcher-src", "icon.ico");
            if (File.Exists(ico))
            {
                try { Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(ico)); } catch { }
            }
        }

        private void LoadHardwareInfo()
        {
            try
            {
                var gpus = new List<string>();
                using (var s = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController"))
                {
                    foreach (ManagementObject obj in s.Get())
                    {
                        string name = (obj["Name"] ?? "").ToString();
                        if (string.IsNullOrEmpty(name) || name.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Parsec", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                        gpus.Add(name);
                        string upper = name.ToUpperInvariant();
                        if (upper.Contains("4070") || upper.Contains("4080") || upper.Contains("4090") ||
                            upper.Contains("3070") || upper.Contains("3080") || upper.Contains("3090") ||
                            upper.Contains("3060 TI") || upper.Contains("6700") || upper.Contains("6800") ||
                            upper.Contains("6900") || upper.Contains("7700") || upper.Contains("7800") ||
                            upper.Contains("7900") || upper.Contains("2080") || upper.Contains("1080 TI") ||
                            upper.Contains("4060") || upper.Contains("3060 12"))
                        {
                            _recommendedPresetId = "quality";
                        }
                        else if (upper.Contains("1650") || upper.Contains("1050") || upper.Contains("1060 3") ||
                                 upper.Contains("RX 570") || upper.Contains("RX 580") || upper.Contains("3050 4"))
                        {
                            _recommendedPresetId = "turbo";
                        }
                    }
                }
                _gpuSummary = gpus.Count > 0 ? string.Join(" / ", gpus.ToArray()) : "GPU не определён";
            }
            catch
            {
                _gpuSummary = "GPU не определён";
            }

            _cpuSummary = string.Format("{0} потоков CPU (ThinThreads: {1})", Environment.ProcessorCount, ComputeThinThreads());
            _selectedPresetId = _recommendedPresetId;
        }

        private int ComputeThinThreads()
        {
            return Math.Max(2, Math.Min(6, Environment.ProcessorCount / 2));
        }

        private void LoadPathsAndConfig()
        {
            _gameDir = ReadConfiguredPath("game-dir.txt");
            if (string.IsNullOrEmpty(_gameDir) || !File.Exists(Path.Combine(_gameDir, "game_scarlett_master.exe")))
            {
                _gameDir = AutoDetectGameDir();
                if (!string.IsNullOrEmpty(_gameDir))
                {
                    WriteTextTrimmed(Path.Combine(_rootDir, "game-dir.txt"), _gameDir);
                }
            }

            _dataDir = ReadConfiguredPath("data-dir.txt");
            if (string.IsNullOrEmpty(_dataDir)) _dataDir = Path.Combine(_rootDir, "data");

            _cacheDir = ReadConfiguredPath("cache-dir.txt");
            if (string.IsNullOrEmpty(_cacheDir)) _cacheDir = Path.Combine(_rootDir, "cache");

            _modsDir = ReadConfiguredPath("mods-dir.txt");
            if (string.IsNullOrEmpty(_modsDir)) _modsDir = Path.Combine(_rootDir, "mods");

            if (File.Exists(_configIniPath))
            {
                foreach (string line in File.ReadAllLines(_configIniPath, Encoding.UTF8))
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = line.Substring(0, idx).Trim();
                    string v = line.Substring(idx + 1).Trim();
                    if (k == "preset" && _presets.Any(p => p.Id == v)) _selectedPresetId = v;
                }
            }
        }

        private string ReadConfiguredPath(string fileName)
        {
            string f = Path.Combine(_rootDir, fileName);
            if (!File.Exists(f)) return null;
            string line = File.ReadAllLines(f, Encoding.UTF8).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(line)) return null;
            return line.Trim().Trim('"');
        }

        private string AutoDetectGameDir()
        {
            var probes = new List<string>
            {
                Path.Combine(_rootDir, "game"),
                Path.Combine(_rootDir, "Game")
            };
            DirectoryInfo parent = Directory.GetParent(_rootDir);
            if (parent != null)
            {
                probes.Add(Path.Combine(parent.FullName, "game", "Game"));
                probes.Add(Path.Combine(parent.FullName, "Game"));
                probes.Add(Path.Combine(parent.FullName, "game"));
            }
            foreach (string drv in new[] { "C:", "D:", "E:", "F:" })
            {
                if (!Directory.Exists(drv + "\\")) continue;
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
                try
                {
                    if (File.Exists(Path.Combine(p, "game_scarlett_master.exe")))
                        return Path.GetFullPath(p);
                }
                catch { }
            }
            return "";
        }

        private void BuildUi()
        {
            var rootGrid = new Grid { Margin = new Thickness(18) };
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Game + Saves
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Presets + Hints
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom action bar

            // === HEADER ===
            var header = new Border
            {
                Background = AppTheme.BgElevated,
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var hGrid = new Grid();
            hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = "big-aura",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = AppTheme.Fg
            });
            var tagBorder = new Border
            {
                Background = AppTheme.CardSelectedBg,
                BorderBrush = AppTheme.Accent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(10, 4, 0, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            tagBorder.Child = new TextBlock
            {
                Text = "RT OFF · v0.7.6 + BindShape + ColdResidency",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = AppTheme.Accent
            };
            titleRow.Children.Add(tagBorder);
            titleStack.Children.Add(titleRow);

            _hwText = new TextBlock
            {
                Text = string.Format("ПК: {0}  •  {1}", _gpuSummary, _cpuSummary),
                FontSize = 12,
                Foreground = AppTheme.FgMuted,
                Margin = new Thickness(0, 4, 0, 0)
            };
            titleStack.Children.Add(_hwText);
            hGrid.Children.Add(titleStack);

            var donateBtn = CreateSecondaryButton("☕ На чай / Кастом под ПК", AppTheme.Warn);
            donateBtn.Click += delegate { OpenUrl("https://www.donationalerts.com/r/shhriff"); };
            donateBtn.ToolTip = "Открыть DonationAlerts (можно заказать настройку или промпт под ваш ПК)";
            Grid.SetColumn(donateBtn, 1);
            hGrid.Children.Add(donateBtn);

            header.Child = hGrid;
            Grid.SetRow(header, 0);
            rootGrid.Children.Add(header);

            // === SETUP ROW: GAME DIR & AUTO-SAVES ===
            var setupGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            setupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            setupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            setupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left: Game folder
            var gameCard = CreatePanel("1. Папка с игрой (game_scarlett_master.exe)");
            var gameStack = (StackPanel)gameCard.Child;
            var pathRow = new Grid { Margin = new Thickness(0, 6, 0, 4) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _gamePathBox = new TextBox
            {
                Text = _gameDir ?? "",
                Background = AppTheme.Surface,
                Foreground = AppTheme.Fg,
                BorderBrush = AppTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                FontSize = 12,
                IsReadOnly = true
            };
            pathRow.Children.Add(_gamePathBox);

            var browseBtn = CreateSecondaryButton("Обзор...", AppTheme.Fg);
            browseBtn.Click += BrowseGameDir_Click;
            Grid.SetColumn(browseBtn, 2);
            pathRow.Children.Add(browseBtn);
            gameStack.Children.Add(pathRow);

            _gameStatusText = new TextBlock { FontSize = 11.5, Foreground = AppTheme.FgMuted, TextWrapping = TextWrapping.Wrap };
            gameStack.Children.Add(_gameStatusText);
            Grid.SetColumn(gameCard, 0);
            setupGrid.Children.Add(gameCard);

            // Right: Saves auto-pull
            var savesCard = CreatePanel("2. Сохранения игры (автопоиск и перенос)");
            var savesStack = (StackPanel)savesCard.Child;
            _savesCombo = new ComboBox
            {
                Margin = new Thickness(0, 6, 0, 4),
                Height = 28,
                FontSize = 11.5
            };
            savesStack.Children.Add(_savesCombo);

            var saveBtnRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            _copySavesBtn = CreateSecondaryButton("Скопировать в сборку", AppTheme.Accent);
            _copySavesBtn.Margin = new Thickness(0, 0, 6, 0);
            _copySavesBtn.Click += CopySaves_Click;
            _linkSavesBtn = CreateSecondaryButton("Сделать общими", AppTheme.Fg);
            _linkSavesBtn.Margin = new Thickness(0, 0, 6, 0);
            _linkSavesBtn.Click += LinkSaves_Click;
            var rescanBtn = CreateSecondaryButton("↻", AppTheme.FgMuted);
            rescanBtn.ToolTip = "Пересканировать сохранения на ПК";
            rescanBtn.Click += delegate { RefreshSavesAsync(); };
            saveBtnRow.Children.Add(_copySavesBtn);
            saveBtnRow.Children.Add(_linkSavesBtn);
            saveBtnRow.Children.Add(rescanBtn);
            savesStack.Children.Add(saveBtnRow);

            _autoPullSavesCheck = new CheckBox
            {
                Content = "Автоматически подтянуть свежие сейвы перед стартом, если у сборки пусто",
                IsChecked = true,
                Foreground = AppTheme.FgMuted,
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 2)
            };
            savesStack.Children.Add(_autoPullSavesCheck);

            _savesStatusText = new TextBlock { FontSize = 11.5, Foreground = AppTheme.FgMuted, TextWrapping = TextWrapping.Wrap };
            savesStack.Children.Add(_savesStatusText);

            Grid.SetColumn(savesCard, 2);
            setupGrid.Children.Add(savesCard);

            Grid.SetRow(setupGrid, 1);
            rootGrid.Children.Add(setupGrid);

            // === MIDDLE: PRESETS + DETAILED HINTS ("ЧТО ВЫБРАТЬ И ЗАЧЕМ") ===
            var midGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

            // Left: Version selector cards
            var leftPanel = CreatePanel("3. Выберите версию / профиль запуска");
            var cardsList = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (PresetProfile p in _presets)
            {
                cardsList.Children.Add(BuildPresetCard(p));
            }
            ((StackPanel)leftPanel.Child).Children.Add(cardsList);
            Grid.SetColumn(leftPanel, 0);
            midGrid.Children.Add(leftPanel);

            // Right: Contextual explanation ("Что выбрать и зачем") + tweak controls
            var rightPanel = CreatePanel("Что выбрать и зачем (описание режима)");
            var rightStack = (StackPanel)rightPanel.Child;

            _detailTitle = new TextBlock
            {
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = AppTheme.Accent,
                Margin = new Thickness(0, 6, 0, 4)
            };
            _detailWhy = new TextBlock
            {
                FontSize = 12.5,
                Foreground = AppTheme.Fg,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            var specsBox = new Border
            {
                Background = AppTheme.Surface,
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _detailSpecs = new TextBlock
            {
                FontSize = 12,
                Foreground = AppTheme.FgMuted,
                TextWrapping = TextWrapping.Wrap
            };
            specsBox.Child = _detailSpecs;

            var tipBox = new Border
            {
                Background = AppTheme.Bg,
                BorderBrush = AppTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 10)
            };
            _detailTip = new TextBlock
            {
                FontSize = 11.5,
                Foreground = AppTheme.Warn,
                TextWrapping = TextWrapping.Wrap
            };
            tipBox.Child = _detailTip;

            rightStack.Children.Add(_detailTitle);
            rightStack.Children.Add(_detailWhy);
            rightStack.Children.Add(specsBox);
            rightStack.Children.Add(tipBox);

            // Extra tuning controls
            var optRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
            optRow.Children.Add(new TextBlock
            {
                Text = "Лимит FPS:",
                Foreground = AppTheme.FgMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
                FontSize = 12
            });
            _fpsCombo = new ComboBox { Width = 120, Height = 26, FontSize = 12 };
            _fpsCombo.Items.Add("40 FPS (реком.)");
            _fpsCombo.Items.Add("30 FPS");
            _fpsCombo.Items.Add("60 FPS");
            _fpsCombo.Items.Add("Без лока (0)");
            _fpsCombo.SelectedIndex = 0;
            optRow.Children.Add(_fpsCombo);
            rightStack.Children.Add(optRow);

            _keepF10Check = new CheckBox
            {
                Content = "Не сбрасывать мои изменения из F10 (оставить текущий settings.ini)",
                Foreground = AppTheme.FgMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 3)
            };
            _detailedLogsCheck = new CheckBox
            {
                Content = "Подробный тайминг-лог (для диагностики/анализа в ИИ; чуть тяжелее CPU)",
                Foreground = AppTheme.FgMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            };
            rightStack.Children.Add(_keepF10Check);
            rightStack.Children.Add(_detailedLogsCheck);

            var utilRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            var shortcutBtn = CreateSecondaryButton("Ярлык на Рабочий стол", AppTheme.Fg);
            shortcutBtn.Margin = new Thickness(0, 0, 6, 0);
            shortcutBtn.Click += CreateShortcut_Click;
            var logsBtn = CreateSecondaryButton("Папка логов", AppTheme.FgMuted);
            logsBtn.Margin = new Thickness(0, 0, 6, 0);
            logsBtn.Click += delegate { OpenFolder(Path.Combine(_rootDir, "logs")); };
            var savesDirBtn = CreateSecondaryButton("Папка сейвов", AppTheme.FgMuted);
            savesDirBtn.Click += delegate { OpenFolder(Path.Combine(_dataDir, "7952987A", "saves")); };
            utilRow.Children.Add(shortcutBtn);
            utilRow.Children.Add(logsBtn);
            utilRow.Children.Add(savesDirBtn);
            rightStack.Children.Add(utilRow);

            Grid.SetColumn(rightPanel, 2);
            midGrid.Children.Add(rightPanel);

            Grid.SetRow(midGrid, 2);
            rootGrid.Children.Add(midGrid);

            // === BOTTOM BAR: PREPARE SHADERS + PLAY BUTTON + STATUS ===
            var footer = new Border
            {
                Background = AppTheme.BgElevated,
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10)
            };
            var fGrid = new Grid();
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            fGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _footerStatus = new TextBlock
            {
                Text = "Готово к запуску. В игре: F9 — FPS/VRAM оверлей, F10 — настройки, F11 — скрыть баннер.",
                Foreground = AppTheme.FgMuted,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            fGrid.Children.Add(_footerStatus);

            _prepareButton = CreateSecondaryButton("Прогреть шейдеры", AppTheme.Fg);
            _prepareButton.Padding = new Thickness(14, 8, 14, 8);
            _prepareButton.Click += PrepareShaders_Click;
            Grid.SetColumn(_prepareButton, 1);
            fGrid.Children.Add(_prepareButton);

            _playButton = new Button
            {
                Content = "▶  ИГРАТЬ",
                Background = AppTheme.Accent,
                Foreground = AppTheme.AccentFg,
                BorderThickness = new Thickness(0),
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(28, 9, 28, 9),
                Cursor = Cursors.Hand
            };
            _playButton.Click += Play_Click;
            Grid.SetColumn(_playButton, 3);
            fGrid.Children.Add(_playButton);

            footer.Child = fGrid;
            Grid.SetRow(footer, 3);
            rootGrid.Children.Add(footer);

            LoadCheckboxConfig();
            Content = rootGrid;
        }

        private void LoadCheckboxConfig()
        {
            if (!File.Exists(_configIniPath)) return;
            foreach (string line in File.ReadAllLines(_configIniPath, Encoding.UTF8))
            {
                int idx = line.IndexOf('=');
                if (idx <= 0) continue;
                string k = line.Substring(0, idx).Trim();
                string v = line.Substring(idx + 1).Trim();
                if (k == "fps_limit")
                {
                    if (v == "30") _fpsCombo.SelectedIndex = 1;
                    else if (v == "60") _fpsCombo.SelectedIndex = 2;
                    else if (v == "0") _fpsCombo.SelectedIndex = 3;
                    else _fpsCombo.SelectedIndex = 0;
                }
                else if (k == "keep_settings") _keepF10Check.IsChecked = (v == "1");
                else if (k == "detailed_logs") _detailedLogsCheck.IsChecked = (v == "1");
                else if (k == "auto_pull_saves") _autoPullSavesCheck.IsChecked = (v != "0");
            }
        }

        private void SaveLauncherConfig()
        {
            int fps = SelectedFpsLimit();
            var sb = new StringBuilder();
            sb.AppendLine("preset = " + _selectedPresetId);
            sb.AppendLine("fps_limit = " + fps.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("keep_settings = " + (_keepF10Check.IsChecked == true ? "1" : "0"));
            sb.AppendLine("detailed_logs = " + (_detailedLogsCheck.IsChecked == true ? "1" : "0"));
            sb.AppendLine("auto_pull_saves = " + (_autoPullSavesCheck.IsChecked == true ? "1" : "0"));
            File.WriteAllText(_configIniPath, sb.ToString(), Encoding.UTF8);
        }

        private int SelectedFpsLimit()
        {
            if (_fpsCombo.SelectedIndex == 1) return 30;
            if (_fpsCombo.SelectedIndex == 2) return 60;
            if (_fpsCombo.SelectedIndex == 3) return 0;
            return 40;
        }

        private Border CreatePanel(string title)
        {
            var b = new Border
            {
                Background = AppTheme.BgElevated,
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 12)
            };
            var st = new StackPanel();
            st.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = AppTheme.Fg
            });
            b.Child = st;
            return b;
        }

        private Button CreateSecondaryButton(string text, SolidColorBrush fg)
        {
            return new Button
            {
                Content = text,
                Background = AppTheme.Surface,
                Foreground = fg,
                BorderBrush = AppTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 11.5,
                Cursor = Cursors.Hand
            };
        }

        private Border BuildPresetCard(PresetProfile p)
        {
            var card = new Border
            {
                Background = AppTheme.Surface,
                BorderBrush = AppTheme.Border,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };
            var st = new StackPanel();
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            top.Children.Add(new TextBlock
            {
                Text = p.Title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = AppTheme.Fg
            });

            string badgeText = p.Id == _recommendedPresetId ? "★ " + p.Badge : p.Badge;
            var badge = new Border
            {
                Background = AppTheme.Bg,
                BorderBrush = p.Id == _recommendedPresetId ? AppTheme.Accent : AppTheme.BorderStrong,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2)
            };
            badge.Child = new TextBlock
            {
                Text = badgeText,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = p.Id == _recommendedPresetId ? AppTheme.Accent : AppTheme.FgMuted
            };
            Grid.SetColumn(badge, 1);
            top.Children.Add(badge);

            st.Children.Add(top);
            st.Children.Add(new TextBlock
            {
                Text = p.Subtitle,
                FontSize = 11.5,
                Foreground = AppTheme.FgMuted,
                Margin = new Thickness(0, 3, 0, 0)
            });

            card.Child = st;
            string id = p.Id;
            card.MouseLeftButtonUp += delegate { SelectPreset(id); };
            _presetCards[id] = card;
            return card;
        }

        private void SelectPreset(string id)
        {
            PresetProfile selected = _presets.FirstOrDefault(x => x.Id == id) ?? _presets[0];
            _selectedPresetId = selected.Id;

            foreach (var kv in _presetCards)
            {
                bool active = (kv.Key == _selectedPresetId);
                kv.Value.Background = active ? AppTheme.CardSelectedBg : AppTheme.Surface;
                kv.Value.BorderBrush = active ? AppTheme.Accent : AppTheme.Border;
            }

            _detailTitle.Text = selected.Title + " — " + selected.Subtitle;
            _detailWhy.Text = selected.WhySummary;
            _detailSpecs.Text = selected.SpecsText;
            _detailTip.Text = selected.TipText;
        }

        private void RefreshGameStatus()
        {
            if (!File.Exists(_auraExe))
            {
                _gameStatusText.Text = "⚠ Не найдена папка движка engine\\aura.exe! Скачайте полный архив сборки из Releases.";
                _gameStatusText.Foreground = AppTheme.Danger;
                return;
            }

            if (string.IsNullOrEmpty(_gameDir) || !File.Exists(Path.Combine(_gameDir, "game_scarlett_master.exe")))
            {
                _gameStatusText.Text = "⚠ Папка игры не выбрана. Нажмите «Обзор...» и укажите папку, где лежит game_scarlett_master.exe.";
                _gameStatusText.Foreground = AppTheme.Warn;
                return;
            }

            bool hasTrueKeys = File.Exists(Path.Combine(_gameDir, "amd_fidelityfx_loader_xbox.dll"));
            _gameStatusText.Text = hasTrueKeys
                ? "✓ Игра найдена, TrueKeys / loader DLL на месте (файлы игры не трогаем)."
                : "✓ Игра найдена (game_scarlett_master.exe готов к запуску).";
            _gameStatusText.Foreground = AppTheme.Accent;
        }

        private void BrowseGameDir_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new Forms.FolderBrowserDialog())
            {
                dlg.Description = "Выберите папку с игрой (где лежит game_scarlett_master.exe)";
                if (!string.IsNullOrEmpty(_gameDir) && Directory.Exists(_gameDir))
                    dlg.SelectedPath = _gameDir;

                if (dlg.ShowDialog() == Forms.DialogResult.OK)
                {
                    string picked = dlg.SelectedPath;
                    if (File.Exists(Path.Combine(picked, "Game", "game_scarlett_master.exe")))
                        picked = Path.Combine(picked, "Game");

                    if (!File.Exists(Path.Combine(picked, "game_scarlett_master.exe")))
                    {
                        MessageBox.Show("В выбранной папке не найден файл game_scarlett_master.exe.",
                            "big-aura", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    _gameDir = picked;
                    _gamePathBox.Text = _gameDir;
                    WriteTextTrimmed(Path.Combine(_rootDir, "game-dir.txt"), _gameDir);
                    RefreshGameStatus();
                    RefreshSavesAsync();
                }
            }
        }

        private void RefreshSavesAsync()
        {
            _savesStatusText.Text = "Поиск сохранений игры на ПК...";
            _savesStatusText.Foreground = AppTheme.FgMuted;

            Task.Run(() => FindAllSaveCandidates()).ContinueWith(t =>
            {
                Dispatcher.Invoke(() =>
                {
                    _foundSaves = t.Result ?? new List<SaveCandidate>();
                    _savesCombo.Items.Clear();
                    foreach (SaveCandidate c in _foundSaves)
                    {
                        _savesCombo.Items.Add(c.DisplayText);
                    }
                    if (_foundSaves.Count > 0) _savesCombo.SelectedIndex = 0;

                    int localCount = CountSaveFiles(Path.Combine(_dataDir, "7952987A", "saves"));
                    if (localCount > 0)
                    {
                        _savesStatusText.Text = string.Format("✓ В активной папке уже есть сохранения ({0} файл.). Найдено источников: {1}.",
                            localCount, _foundSaves.Count);
                        _savesStatusText.Foreground = AppTheme.Accent;
                    }
                    else if (_foundSaves.Count > 0)
                    {
                        _savesStatusText.Text = string.Format("★ Найдено сохранений: {0}! При старте подтянутся автоматически (или нажмите «Скопировать»).",
                            _foundSaves.Count);
                        _savesStatusText.Foreground = AppTheme.Warn;
                    }
                    else
                    {
                        _savesStatusText.Text = "Сторонние сохранения не найдены — при запуске начнётся новая игра (data\\).";
                        _savesStatusText.Foreground = AppTheme.FgMuted;
                    }
                });
            });
        }

        private List<SaveCandidate> FindAllSaveCandidates()
        {
            var roots = new List<Tuple<string, string>>();
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localApp))
            {
                roots.Add(Tuple.Create("VODKA / LARP (AppData)", Path.Combine(localApp, "larp", "data")));
                roots.Add(Tuple.Create("VODKA (AppData)", Path.Combine(localApp, "vodka", "data")));
                roots.Add(Tuple.Create("AURA (AppData)", Path.Combine(localApp, "aura", "data")));
                roots.Add(Tuple.Create("Kelvaroq (AppData)", Path.Combine(localApp, "kelvaroq", "data")));
            }

            if (!string.IsNullOrEmpty(_gameDir))
            {
                roots.Add(Tuple.Create("Папка игры", Path.Combine(_gameDir, "data")));
                DirectoryInfo gp = Directory.GetParent(_gameDir);
                if (gp != null) roots.Add(Tuple.Create("Рядом с игрой", Path.Combine(gp.FullName, "data")));
            }

            DirectoryInfo parent = Directory.GetParent(_rootDir);
            if (parent != null)
            {
                try
                {
                    foreach (string sub in Directory.GetDirectories(parent.FullName))
                    {
                        string name = Path.GetFileName(sub);
                        if (string.Equals(sub, _rootDir, StringComparison.OrdinalIgnoreCase)) continue;
                        roots.Add(Tuple.Create("Сборка " + name, Path.Combine(sub, "data")));
                    }
                }
                catch { }
            }

            foreach (string drv in new[] { "C:", "D:", "E:", "F:" })
            {
                if (!Directory.Exists(drv + "\\")) continue;
                foreach (string folder in new[] { "Games", "AURA", "VODKA", "Kelvaroq" })
                {
                    string baseDir = Path.Combine(drv + "\\", folder);
                    if (!Directory.Exists(baseDir)) continue;
                    roots.Add(Tuple.Create(folder + " (" + drv + ")", Path.Combine(baseDir, "data")));
                    try
                    {
                        foreach (string sub in Directory.GetDirectories(baseDir))
                        {
                            roots.Add(Tuple.Create(Path.GetFileName(sub) + " (" + drv + ")", Path.Combine(sub, "data")));
                        }
                    }
                    catch { }
                }
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var results = new List<SaveCandidate>();
            string currentSavesDir = NormalizePath(Path.Combine(_dataDir, "7952987A", "saves"));

            foreach (var item in roots)
            {
                try
                {
                    string dataRoot = item.Item2;
                    string savesDir = Path.Combine(dataRoot, "7952987A", "saves");
                    if (!Directory.Exists(savesDir)) continue;
                    string norm = NormalizePath(savesDir);
                    if (norm == currentSavesDir || !seen.Add(norm)) continue;

                    int filesCount = CountSaveFiles(savesDir);
                    if (filesCount == 0) continue;

                    DateTime newest = GetNewestWriteTime(savesDir);
                    results.Add(new SaveCandidate
                    {
                        SourceName = item.Item1,
                        DataRootDir = Path.GetFullPath(dataRoot),
                        SavesDir = savesDir,
                        SlotCount = filesCount,
                        LastWrite = newest
                    });
                }
                catch { }
            }

            return results.OrderByDescending(x => x.LastWrite).ThenByDescending(x => x.SlotCount).ToList();
        }

        private static string NormalizePath(string p)
        {
            try { return Path.GetFullPath(p).TrimEnd('\\').ToUpperInvariant(); }
            catch { return (p ?? "").TrimEnd('\\').ToUpperInvariant(); }
        }

        private static int CountSaveFiles(string savesDir)
        {
            if (!Directory.Exists(savesDir)) return 0;
            try
            {
                return Directory.GetFiles(savesDir, "*", SearchOption.AllDirectories)
                    .Count(f => new FileInfo(f).Length > 0);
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
            int idx = _savesCombo.SelectedIndex;
            if (idx < 0 || idx >= _foundSaves.Count) return null;
            return _foundSaves[idx];
        }

        private void CopySaves_Click(object sender, RoutedEventArgs e)
        {
            SaveCandidate c = SelectedSaveCandidate();
            if (c == null)
            {
                MessageBox.Show("Сначала выберите найденное сохранение в списке.", "big-aura", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            ImportSavesFromCandidate(c, true);
        }

        private void LinkSaves_Click(object sender, RoutedEventArgs e)
        {
            SaveCandidate c = SelectedSaveCandidate();
            if (c == null)
            {
                MessageBox.Show("Сначала выберите найденное сохранение в списке.", "big-aura", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            _dataDir = c.DataRootDir;
            WriteTextTrimmed(Path.Combine(_rootDir, "data-dir.txt"), _dataDir);
            string modsNearby = Path.Combine(Directory.GetParent(c.DataRootDir).FullName, "mods");
            if (Directory.Exists(modsNearby))
            {
                _modsDir = modsNearby;
                WriteTextTrimmed(Path.Combine(_rootDir, "mods-dir.txt"), _modsDir);
            }
            _savesStatusText.Text = "✓ Подключена общая папка data: " + _dataDir;
            _savesStatusText.Foreground = AppTheme.Accent;
        }

        private bool ImportSavesFromCandidate(SaveCandidate c, bool showFeedback)
        {
            try
            {
                string targetTitle = Path.Combine(_dataDir, "7952987A");
                string targetSaves = Path.Combine(targetTitle, "saves");
                BackupCurrentSaves(targetSaves);

                CopyDirectory(c.SavesDir, targetSaves);
                string srcStorage = Path.Combine(c.DataRootDir, "7952987A", "storage");
                if (Directory.Exists(srcStorage))
                {
                    CopyDirectory(srcStorage, Path.Combine(targetTitle, "storage"));
                }

                _savesStatusText.Text = "✓ Сейвы скопированы из: " + c.SourceName;
                _savesStatusText.Foreground = AppTheme.Accent;
                if (showFeedback)
                {
                    MessageBox.Show("Сохранения успешно перенесены в " + targetSaves,
                        "big-aura", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось скопировать сохранения: " + ex.Message,
                    "big-aura", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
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
            {
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            }
            foreach (string sub in Directory.GetDirectories(sourceDir))
            {
                CopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)));
            }
        }

        private void CreateShortcut_Click(object sender, RoutedEventArgs e)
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

                _footerStatus.Text = "✓ Ярлык «AURA (big-aura)» создан на Рабочем столе.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка создания ярлыка: " + ex.Message, "big-aura", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void PrepareShaders_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateReadyForRun()) return;
            SaveLauncherConfig();

            SetBusy(true, "Запущен прогрев шейдеров (отдельное окно консоли)...");
            PresetProfile p = _presets.First(x => x.Id == _selectedPresetId);

            Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = _auraExe,
                        Arguments = "prepare-shaders --prepare-mode balanced",
                        WorkingDirectory = _engineDir,
                        UseShellExecute = false
                    };
                    ApplyEnvironment(psi, p, 40, false);
                    using (Process proc = Process.Start(psi))
                    {
                        proc.WaitForExit();
                        int code = proc.ExitCode;
                        Dispatcher.Invoke(() =>
                        {
                            SetBusy(false, code == 0
                                ? "✓ Прогрев шейдеров завершён! Можно жать ИГРАТЬ."
                                : string.Format("⚠ Прогрев завершился с кодом {0}.", code));
                        });
                    }
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() => SetBusy(false, "Ошибка прогрева: " + ex.Message));
                }
            });
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateReadyForRun()) return;

            if (Process.GetProcessesByName("aura").Length > 0 ||
                Process.GetProcessesByName("vodka").Length > 0 ||
                Process.GetProcessesByName("pivo").Length > 0)
            {
                MessageBox.Show("Игра уже запущена! Сначала закройте её.", "big-aura", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Auto-pull saves if active data has none and user left auto-pull enabled
            string activeSaves = Path.Combine(_dataDir, "7952987A", "saves");
            if (_autoPullSavesCheck.IsChecked == true && CountSaveFiles(activeSaves) == 0 && _foundSaves.Count > 0)
            {
                SaveCandidate best = SelectedSaveCandidate() ?? _foundSaves[0];
                ImportSavesFromCandidate(best, false);
            }

            SaveLauncherConfig();
            PresetProfile p = _presets.First(x => x.Id == _selectedPresetId);
            int fpsLimit = SelectedFpsLimit();
            bool detailedLogs = (_detailedLogsCheck.IsChecked == true);
            bool keepSettings = (_keepF10Check.IsChecked == true);

            try
            {
                Directory.CreateDirectory(_cacheDir);
                Directory.CreateDirectory(_dataDir);
                Directory.CreateDirectory(_modsDir);
                BackupCurrentSaves(activeSaves);

                // Apply preset settings.ini unless user opted to keep F10 edits
                string titleData = Path.Combine(_dataDir, "7952987A");
                Directory.CreateDirectory(titleData);
                string settingsPath = Path.Combine(titleData, "settings.ini");
                string presetIni = Path.Combine(_rootDir, "presets", p.IniFile);
                if (!keepSettings && File.Exists(presetIni))
                {
                    string firstBak = settingsPath + ".before-big-aura.bak";
                    if (File.Exists(settingsPath) && !File.Exists(firstBak))
                        File.Copy(settingsPath, firstBak, true);
                    File.Copy(presetIni, settingsPath, true);
                }

                string logDir = Path.Combine(_rootDir, "logs",
                    string.Format("{0}-{1}p-card{2}", DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                    (int)Math.Round(1920 * p.Scale), p.CardBudget));
                Directory.CreateDirectory(logDir);

                string titleExe = Path.Combine(_gameDir, "game_scarlett_master.exe");
                string args = string.Format(
                    "run \"{0}\" --execute --console series-s --stream-budget {1} --card-budget {2} -- -skipToIIS",
                    titleExe, p.StreamBudget, p.CardBudget);

                var psi = new ProcessStartInfo
                {
                    FileName = _auraExe,
                    Arguments = args,
                    WorkingDirectory = _engineDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                ApplyEnvironment(psi, p, fpsLimit, detailedLogs);

                SetBusy(true, string.Format("Игра запущена ({0})! Логи: {1}", p.Title, logDir));

                Task.Run(() => RunGameProcess(psi, logDir));
            }
            catch (Exception ex)
            {
                SetBusy(false, "Ошибка запуска: " + ex.Message);
                MessageBox.Show("Не удалось запустить игру:\n" + ex.Message, "big-aura", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RunGameProcess(ProcessStartInfo psi, string logDir)
        {
            int exitCode = -1;
            try
            {
                using (var proc = new Process { StartInfo = psi })
                {
                    string outPath = Path.Combine(logDir, "log.txt");
                    string errPath = Path.Combine(logDir, "log.err");
                    using (var outWriter = new StreamWriter(outPath, false, Encoding.UTF8) { AutoFlush = true })
                    using (var errWriter = new StreamWriter(errPath, false, Encoding.UTF8) { AutoFlush = true })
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
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() => SetBusy(false, "Ошибка процесса: " + ex.Message));
                return;
            }

            Dispatcher.Invoke(() =>
            {
                string msg = exitCode == 0
                    ? "✓ Сессия завершена. Лог сохранён в " + logDir
                    : string.Format("⚠ Игра завершилась с кодом {0}. Проверьте лог: {1}", exitCode, Path.Combine(logDir, "log.err"));
                SetBusy(false, msg);
            });
        }

        private void ApplyEnvironment(ProcessStartInfo psi, PresetProfile p, int fpsLimit, bool detailedLogs)
        {
            var keysToClear = psi.EnvironmentVariables.Keys.Cast<string>()
                .Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (string k in keysToClear) psi.EnvironmentVariables.Remove(k);

            psi.EnvironmentVariables["LARP_GAME_DIR"] = _gameDir;
            psi.EnvironmentVariables["LARP_CACHE_DIR"] = _cacheDir;
            psi.EnvironmentVariables["LARP_DATA_DIR"] = _dataDir;
            psi.EnvironmentVariables["LARP_MODS_DIR"] = _modsDir;
            psi.EnvironmentVariables["LARP_FRAME_RATE"] = fpsLimit.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_UPSCALER_SCALE"] = p.Scale.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_MEM_LOG"] = detailedLogs ? "1" : "0";
            psi.EnvironmentVariables["LARP_CARD_TIMES"] = detailedLogs ? "1" : "0";
            psi.EnvironmentVariables["LARP_FP16_FULL"] = "0";

            psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(_engineDir, "dlss");
            psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(_engineDir, "fsr");
            psi.EnvironmentVariables["LARP_XESS_PATH"] = Path.Combine(_engineDir, "xess");
            psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = Path.Combine(_engineDir, "streamline");
            psi.EnvironmentVariables["LARP_SHADER_REPLACE"] = Path.Combine(_engineDir, "shader-replace");
            psi.EnvironmentVariables["LARP_SHADER_OFF"] = "adc5c689b0552cc2,89a622617919c92a,a6a6702e5c2a8ba9,b7a81f5b96f4ca93";

            // Strictly RT OFF (clean GTX / RTX without SoftRT bugs)
            psi.EnvironmentVariables["LARP_SOFT_RT"] = "0";
            psi.EnvironmentVariables["LARP_RT"] = "off";
            psi.EnvironmentVariables["LARP_DROP_UNBUILT_RT"] = "0";

            psi.EnvironmentVariables["LARP_DYN_LOD"] = "28,31,0.35,0.50";
            psi.EnvironmentVariables["LARP_STREAM_KEEP_SMALL"] = p.KeepSmall.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_KEPT_MIPS_MB"] = p.KeptMips.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_PIPELINE_WORKERS"] = p.PipelineWorkers.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_THIN_THREADS"] = ComputeThinThreads().ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_COMPILE_RAM_LOW_MB"] = "1024";
            psi.EnvironmentVariables["LARP_DSTORAGE_CACHE_GB"] = "20";

            psi.EnvironmentVariables["LARP_SUN_TILE_PACK"] = "1";
            psi.EnvironmentVariables["LARP_WATER_TAPS"] = "1";
            psi.EnvironmentVariables["LARP_OPT_RELEASE_HELD"] = "1";
            psi.EnvironmentVariables["LARP_OPT_VIEW_MIRROR"] = "1";
            psi.EnvironmentVariables["LARP_MESH_EXACT"] = "0";
            psi.EnvironmentVariables["LARP_CARD_OVER_MOST"] = p.CardOver.ToString(CultureInfo.InvariantCulture);

            psi.EnvironmentVariables["LARP_VIGNETTE"] = "0";
            psi.EnvironmentVariables["LARP_DARK_EDGES"] = "0";
            psi.EnvironmentVariables["LARP_HEAT_HAZE"] = "0";
            psi.EnvironmentVariables["LARP_DEPTH_OF_FIELD"] = "0";
            psi.EnvironmentVariables["LARP_LAZY_PIPELINES"] = "1";
            psi.EnvironmentVariables["LARP_REFLEX"] = "off";

            psi.EnvironmentVariables["LARP_CARD_COPIES_MB"] = p.CardCopiesMb.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_TEX_BLOCK_MB"] = p.TexBlock.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_PIPELINE_EVICT"] = "0";
            psi.EnvironmentVariables["LARP_PLACE_MOVE"] = "0";
            psi.EnvironmentVariables["LARP_COPY_SLAB_MB"] = p.CopySlabMb.ToString(CultureInfo.InvariantCulture);
            psi.EnvironmentVariables["LARP_CARD_HEAP_MB"] = p.CardHeapMb.ToString(CultureInfo.InvariantCulture);

            // Long-session VRAM stability
            psi.EnvironmentVariables["LARP_VRAM_FULL_PCT"] = "86";
            psi.EnvironmentVariables["LARP_VRAM_GIVE_BACK"] = "1";
            psi.EnvironmentVariables["LARP_COLD_RESIDENCY"] = "1";
        }

        private bool ValidateReadyForRun()
        {
            if (!File.Exists(_auraExe))
            {
                var r = MessageBox.Show(
                    "Рядом с big-aura.exe не найдена папка движка (engine\\aura.exe).\n\n" +
                    "Если вы скачали только один EXE-файл, распакуйте полный архив big-aura-v1.0.0-win64.zip и запускайте лаунчер из него.\n\nОткрыть страницу GitHub Releases?",
                    "big-aura", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r == MessageBoxResult.Yes) OpenUrl("https://github.com/karl-junhky/big-aura/releases");
                return false;
            }
            if (string.IsNullOrEmpty(_gameDir) || !File.Exists(Path.Combine(_gameDir, "game_scarlett_master.exe")))
            {
                MessageBox.Show("Сначала укажите папку с игрой (где лежит game_scarlett_master.exe).",
                    "big-aura", MessageBoxButton.OK, MessageBoxImage.Warning);
                BrowseGameDir_Click(null, null);
                return !string.IsNullOrEmpty(_gameDir) && File.Exists(Path.Combine(_gameDir, "game_scarlett_master.exe"));
            }
            return true;
        }

        private void SetBusy(bool busy, string status)
        {
            _isBusy = busy;
            _playButton.IsEnabled = !busy;
            _prepareButton.IsEnabled = !busy;
            _playButton.Content = busy ? "В ИГРЕ..." : "▶  ИГРАТЬ";
            _footerStatus.Text = status;
        }

        private static void WriteTextTrimmed(string path, string text)
        {
            File.WriteAllText(path, text + Environment.NewLine, Encoding.UTF8);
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
                Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            }
            catch { }
        }

        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new MainWindow());
        }
    }
}
