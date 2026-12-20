param(
    [double]$Scale = 0.667,
    [switch]$Prepare,
    [switch]$Async,
    [switch]$Fp16,
    [switch]$SkipShadow,
    [int]$CardBudget = 4850,
    [int]$StreamBudget = 1050,
    [int]$WindowCard = 0,
    [switch]$Cvv,
    [int]$DrawScale = 0,
    [switch]$ScratchCard,
    [switch]$NoPairedShadows,
    [switch]$NoTimes,
    [int]$KeepSmall = 64,
    [int]$KeptMips = 32,
    [switch]$SubmitAhead,
    [switch]$SmallCardOff,
    [switch]$Cbv16,
    [switch]$WaveSkip,
    [switch]$MeshOpt,
    [string]$IniName = 'settings-fps-30-cleanfast.ini',
    [switch]$KeepSettings,
    [switch]$HostFloat,
    [switch]$StripPost,
    [switch]$LazyPipelines,
    [switch]$OneQueue,
    [switch]$ReflexOff,
    [switch]$NoSendPrep,
    [int]$CardOver = 3,
    [int]$CardCopiesMb = 192,
    [int]$TexBlock = 16,
    [switch]$NoPipelineEvict,
    [switch]$NoPlaceMove,
    [switch]$NoCopySlab,
    [int]$CopySlabMb = 2,
    [int]$CardHeapMb = 32,
    [int]$ThinThreads = 0,
    [int]$PipelineWorkers = 0,
    [switch]$NoDynLod,
    [int]$FrameRate = 40,
    [int]$VramFullPct = 86,
    [switch]$NoVramGiveBack,
    [switch]$NoColdResidency,
    [switch]$HardwareRt,
    [switch]$Tuned39,
    [switch]$Ghetto,
    [string]$Upscaler = '',
    [string]$Cores = '',
    [ValidateSet('series-s', 'series-x')][string]$Console = 'series-s',
    [switch]$NoGrid,
    [switch]$NoBgEcores
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$engine = Join-Path $root 'engine'
# Ghetto has an engine of its own: the draws it leaves out are not in aura.exe
$exe = Join-Path $engine $(if ($Ghetto) { 'aura-ghetto.exe' } else { 'aura.exe' })
if (-not (Test-Path -LiteralPath $exe)) {
    throw "Engine binary not found: $exe"
}
if (Get-Process aura, aura-ghetto, vodka, pivo -ErrorAction SilentlyContinue) {
    throw 'Game is already running. Close it before launching.'
}

function Resolve-ConfiguredDir {
    param([string]$FileName, [string]$DefaultPath)
    $cfg = Join-Path $root $FileName
    if (Test-Path -LiteralPath $cfg) {
        $val = (Get-Content -LiteralPath $cfg -TotalCount 1).Trim().Trim('"')
        if ($val -and (Test-Path -LiteralPath $val)) {
            return $val
        }
    }
    return $DefaultPath
}

$gameDir = $null
$gameDirFile = Join-Path $root 'game-dir.txt'
if (Test-Path -LiteralPath $gameDirFile) {
    $candidate = (Get-Content -LiteralPath $gameDirFile -TotalCount 1).Trim().Trim('"')
    if ($candidate -and (Test-Path -LiteralPath (Join-Path $candidate 'game_scarlett_master.exe'))) {
        $gameDir = $candidate
    }
}
if (-not $gameDir) {
    $probePaths = @(
        (Join-Path $root 'game'),
        (Join-Path $root 'Game'),
        (Join-Path (Split-Path -Parent $root) 'game\Game'),
        (Join-Path (Split-Path -Parent $root) 'Game')
    )
    foreach ($p in $probePaths) {
        if ($p -and (Test-Path -LiteralPath (Join-Path $p 'game_scarlett_master.exe'))) {
            $gameDir = $p
            Set-Content -LiteralPath $gameDirFile -Value $gameDir -Encoding UTF8
            break
        }
    }
}
if (-not $gameDir) {
    throw "Game directory not configured. Run install.cmd first (could not find game_scarlett_master.exe)."
}

$cache = Resolve-ConfiguredDir -FileName 'cache-dir.txt' -DefaultPath (Join-Path $root 'cache')
$dataDir = Resolve-ConfiguredDir -FileName 'data-dir.txt' -DefaultPath (Join-Path $root 'data')
$modsDir = Resolve-ConfiguredDir -FileName 'mods-dir.txt' -DefaultPath (Join-Path $root 'mods')
New-Item -ItemType Directory -Force -Path $cache, $dataDir, $modsDir | Out-Null

# Clear inherited LARP_* environment variables for a deterministic launch
Get-ChildItem env:LARP_* -ErrorAction SilentlyContinue | ForEach-Object { Remove-Item "env:$($_.Name)" }

$env:LARP_GAME_DIR = $gameDir
$env:LARP_CACHE_DIR = $cache
$env:LARP_DATA_DIR = $dataDir
$env:LARP_MODS_DIR = $modsDir
$env:LARP_FRAME_RATE = "$FrameRate"
$env:LARP_UPSCALER_SCALE = $Scale.ToString([Globalization.CultureInfo]::InvariantCulture)
$env:LARP_MEM_LOG = $(if ($NoTimes) { '0' } else { '1' })
$env:LARP_CARD_TIMES = $(if ($NoTimes) { '0' } else { '1' })
$env:LARP_FP16_FULL = $(if ($Fp16) { '1' } else { '0' })

$env:LARP_DLSS_PATH = Join-Path $engine 'dlss'
$env:LARP_FSR_PATH = Join-Path $engine 'fsr'
$env:LARP_XESS_PATH = Join-Path $engine 'xess'
$env:LARP_STREAMLINE_DIR = Join-Path $engine 'streamline'
$env:LARP_SHADER_REPLACE = Join-Path $engine 'shader-replace'
$env:LARP_SHADER_OFF = 'adc5c689b0552cc2,89a622617919c92a,a6a6702e5c2a8ba9,b7a81f5b96f4ca93'

# Proven SoftRT + RDNA1 ambient for GTX 16xx / 4-6 GB (avoids white haze caused by LARP_RT=off)
if (-not $HardwareRt) {
    $env:LARP_SOFT_RT = '1'
    $env:LARP_SOFT_RT_MISS = '1'
    $env:LARP_RDNA1_AMBIENT = '0.85'
    $env:LARP_RDNA1_AMBIENT_SHADE = '0.45,0.18'
    $env:LARP_RDNA1_AMBIENT_REFLECT = '0.80'
    $env:LARP_RDNA1_AMBIENT_AIR = '1.20'
    $env:LARP_RDNA1_AMBIENT_ALPHA = '1.0'
}

if (-not $NoDynLod) { $env:LARP_DYN_LOD = '28,31,0.35,0.50' }
$env:LARP_STREAM_KEEP_SMALL = "$KeepSmall"
$env:LARP_KEPT_MIPS_MB = "$KeptMips"
# 0: the engine sizes its shader compilers by CPU and free RAM
if ($PipelineWorkers -gt 0) { $env:LARP_PIPELINE_WORKERS = "$PipelineWorkers" } else { Remove-Item Env:LARP_PIPELINE_WORKERS -ErrorAction SilentlyContinue }

$effectiveThin = if ($ThinThreads -gt 0) {
    $ThinThreads
} else {
    [Math]::Max(2, [Math]::Min(6, [int][Math]::Floor([Environment]::ProcessorCount / 2)))
}
$env:LARP_THIN_THREADS = "$effectiveThin"
$env:LARP_COMPILE_RAM_LOW_MB = '1024'
$env:LARP_DSTORAGE_CACHE_GB = '20'

if ($Async) { $env:LARP_SUBRENDER_WORKERS = '5' }
if ($SkipShadow) { $env:LARP_SKIP_SHADOW_MESH = 'far' }
if ($WindowCard -gt 0) { $env:LARP_WINDOW_CARD = "$WindowCard" }
if ($Cvv) { $env:LARP_CVV = '1' }
if ($DrawScale -gt 0) { $env:LARP_DRAW_SCALE = "$DrawScale%" }
if ($ScratchCard) { $env:LARP_SCRATCH_CARD = '1' }
if ($NoPairedShadows) { $env:LARP_PAIRED_SHADOWS = '0' }
if ($SubmitAhead) { $env:LARP_SUBMIT_AHEAD = '1' }
if ($SmallCardOff) {
    $env:LARP_SMALL_CARD = '0'
    if ($WindowCard -eq 0) { $env:LARP_WINDOW_CARD = '512' }
}
if ($Cbv16) {
    $env:LARP_CBV_INPLACE16 = '1'
    $env:LARP_OPT_RELEASE_HELD = '1'
}
$env:LARP_SUN_TILE_PACK = '1'
$env:LARP_WATER_TAPS = '1'
$env:LARP_OPT_RELEASE_HELD = '1'
$env:LARP_OPT_VIEW_MIRROR = '1'
if ($WaveSkip) { $env:LARP_PIXEL_WAVE_SKIP = '1' }
if ($MeshOpt) { $env:LARP_MESH_EXACT = '0' }
if ($CardOver -ge 2) { $env:LARP_CARD_OVER_MOST = "$CardOver" }
if ($HostFloat) { $env:LARP_HOST_FLOAT = '1' }
if ($StripPost) {
    $env:LARP_VIGNETTE = '0'
    $env:LARP_DARK_EDGES = '0'
    $env:LARP_HEAT_HAZE = '0'
    $env:LARP_DEPTH_OF_FIELD = '0'
}
if ($LazyPipelines) { $env:LARP_LAZY_PIPELINES = '1' }
if ($OneQueue) { $env:LARP_ONE_QUEUE = '1' }
if ($ReflexOff) { $env:LARP_REFLEX = 'off' }
if ($NoSendPrep) { $env:LARP_SEND_AS_PREPARED = '0' }
if ($CardCopiesMb -ge 0) { $env:LARP_CARD_COPIES_MB = "$CardCopiesMb" }
if ($TexBlock -gt 0) { $env:LARP_TEX_BLOCK_MB = "$TexBlock" }
if ($NoPipelineEvict) { $env:LARP_PIPELINE_EVICT = '0' }
if ($NoPlaceMove) { $env:LARP_PLACE_MOVE = '0' }
if ($NoCopySlab) {
    $env:LARP_COPY_SLAB = '0'
    $env:LARP_SHADOW_SLABS = '0'
}
if ($CopySlabMb -gt 0) { $env:LARP_COPY_SLAB_MB = "$CopySlabMb" }
if ($CardHeapMb -gt 0) { $env:LARP_CARD_HEAP_MB = "$CardHeapMb" }

# Long-session VRAM stability (give-back + cold D3D12 SetResidencyPriority demotion)
$env:LARP_VRAM_FULL_PCT = "$VramFullPct"
$env:LARP_VRAM_GIVE_BACK = $(if ($NoVramGiveBack) { '0' } else { '1' })
$env:LARP_COLD_RESIDENCY = $(if ($NoColdResidency) { '0' } else { '1' })
# Every profile: 4 MiB heaps leave fewer empty holes in the card's memory
$env:LARP_HEAP_TIGHT = '1'

# -Tuned39: the tuned 6 GB profile (scene-grid light, far sun shadows, tight VRAM heaps). -Ghetto: everything cut for FPS.
if ($Tuned39 -or $Ghetto) {
    foreach ($k in 'LARP_SUN_TILE_PACK', 'LARP_WATER_TAPS', 'LARP_VRAM_FULL_PCT', 'LARP_VRAM_GIVE_BACK', 'LARP_COLD_RESIDENCY') { Remove-Item "env:$k" -ErrorAction SilentlyContinue }
    $env:LARP_SHADER_REPLACE = Join-Path $engine 'shader-replace-gather'
    $env:LARP_RDNA1_AMBIENT_REFLECT = '0.60'
    $env:LARP_RDNA1_AMBIENT_AIR = '0.80'
    $env:LARP_RDNA1_AMBIENT_ALPHA = '0.80'
    $env:LARP_RDNA1_AMBIENT_ROOM = '1'
    $env:LARP_COMPACT_PACE = '1'
    $env:LARP_THIN_PRIORITY = '1'
}
if ($Tuned39) {
    $env:LARP_LIGHT_GRID = '1'
    $env:LARP_SHADOW_FAR = '2'
    $env:LARP_GLASS_SHADE = '0.6'
    $env:LARP_REFLECT_SPARKS = '1.5'   # lone white dots in the reflections of wet roads and puddles at night
}
if ($NoGrid) {
    # RTX Laptop Lite: the scene-grid light costs CPU threads, the CPU is the limit there
    foreach ($k in 'LARP_LIGHT_GRID', 'LARP_SHADOW_FAR', 'LARP_GLASS_SHADE', 'LARP_REFLECT_SPARKS') { Remove-Item "env:$k" -ErrorAction SilentlyContinue }
}
# Optional: -Upscaler dlss|xess|fsr, -Cores fast|primary|title|free, -NoBgEcores (hybrid Intel CPUs)
if ($Upscaler) { $env:LARP_UPSCALER = $Upscaler }
if ($Cores) { $env:LARP_CORES = $Cores }
if ($NoBgEcores) { $env:LARP_BG_ECORES = '0' }
if ($Ghetto) {
    $env:LARP_GHETTO = '1'
    $env:LARP_GHETTO_SHADOWS = '1'
    $env:LARP_GHETTO_FILE = Join-Path $root 'presets\ghetto-skip.txt'
}

if ($Prepare) {
    Write-Host "Preparing shaders into $cache ..."
    & $exe prepare-shaders --prepare-mode balanced
    exit $LASTEXITCODE
}

$titleExe = Join-Path $gameDir 'game_scarlett_master.exe'
$logsDir = Join-Path $root ("logs\{0}-{1}p-card{2}{3}" -f (Get-Date -Format 'yyyyMMdd-HHmmss'), [int][math]::Round(1920 * $Scale), $CardBudget, $(if ($Console -eq 'series-x') { '-seriesx' } else { '' }))
New-Item -ItemType Directory -Force -Path $logsDir | Out-Null

# Automatic save backup before each launch
$titleDataDir = Join-Path $dataDir '7952987A'
$savesDir = Join-Path $titleDataDir 'saves'
if (Test-Path -LiteralPath $savesDir) {
    $backupDir = Join-Path $root ("save-backups\{0}" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $backupDir) | Out-Null
    Copy-Item -LiteralPath $savesDir -Destination $backupDir -Recurse -Force
}

# Apply graphics preset cleanly
$settingsPath = Join-Path $titleDataDir 'settings.ini'
$presetPath = Join-Path $root "presets\$IniName"
if (-not $KeepSettings -and (Test-Path -LiteralPath $presetPath)) {
    New-Item -ItemType Directory -Force -Path $titleDataDir | Out-Null
    if ((Test-Path -LiteralPath $settingsPath) -and -not (Test-Path -LiteralPath "$settingsPath.before-big-aura.bak")) {
        Copy-Item -LiteralPath $settingsPath -Destination "$settingsPath.before-big-aura.bak" -Force
    }
    Copy-Item -LiteralPath $presetPath -Destination $settingsPath -Force
}

# Without a size given, Series X starts at 3840x2160. A size picked in F10 stays.
if ($Console -eq 'series-x' -and -not ((Test-Path -LiteralPath $settingsPath) -and (Select-String -LiteralPath $settingsPath -Pattern '^\s*resolution\s*=\s*\d' -Quiet))) {
    $env:LARP_RESOLUTION = '1920x1080'
}

$argList = @(
    'run', "`"$titleExe`"",
    '--execute', '--console', $Console,
    '--stream-budget', "$StreamBudget",
    '--card-budget', "$CardBudget",
    '--', '-skipToIIS'
)

Write-Host ("big-aura | {0}p -> 1080p | Card {1} MB | Stream {2} MB | Preset: {3} | {4}" -f [int][math]::Round(1920 * $Scale), $CardBudget, $StreamBudget, $IniName, $Console)
Write-Host ("Hotkeys: F9 = FPS overlay | F10 = Settings | F11 = Dismiss banner | Logs: {0}" -f $logsDir)

$p = Start-Process -FilePath $exe -ArgumentList $argList -WorkingDirectory $engine -NoNewWindow -PassThru `
    -RedirectStandardOutput (Join-Path $logsDir 'log.txt') `
    -RedirectStandardError (Join-Path $logsDir 'log.err')
$null = $p.Handle
try { $p.PriorityClass = 'AboveNormal' } catch { }
Wait-Process -Id $p.Id
exit $p.ExitCode
