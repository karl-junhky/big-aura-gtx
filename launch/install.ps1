[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
[Console]::InputEncoding = [System.Text.Encoding]::UTF8
$Host.UI.RawUI.WindowTitle = 'big-aura | Установщик'
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$engine = Join-Path $root 'engine'

Write-Host ''
Write-Host '============================================================' -ForegroundColor Cyan
Write-Host '   big-aura — Оптимизированная сборка (RT OFF / GTX & RTX)  ' -ForegroundColor White
Write-Host '============================================================' -ForegroundColor Cyan
Write-Host ''

# 1. Проверка файлов движка
$exe = Join-Path $engine 'aura.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    Write-Host "[ОШИБКА] Не найден $exe" -ForegroundColor Red
    Write-Host 'Убедитесь, что архив/репозиторий распакован полностью.' -ForegroundColor Yellow
    exit 1
}

# 2. Поиск папки с игрой (game_scarlett_master.exe)
Write-Host '[1/4] Поиск папки с игрой (game_scarlett_master.exe)...' -ForegroundColor Yellow
$detectedGame = $null

$savedGameCfg = Join-Path $root 'game-dir.txt'
$candidates = @()
if (Test-Path -LiteralPath $savedGameCfg) {
    $candidates += (Get-Content -LiteralPath $savedGameCfg -TotalCount 1).Trim().Trim('"')
}
$parent = Split-Path -Parent $root
$candidates += @(
    (Join-Path $root 'game'),
    (Join-Path $root 'Game'),
    (Join-Path $parent 'game\Game'),
    (Join-Path $parent 'Game')
)

foreach ($drive in @('C:', 'D:', 'E:', 'F:')) {
    if (Test-Path $drive) {
        $candidates += @(
            "$drive\Games\AURA\Game",
            "$drive\Games\AURA",
            "$drive\Games\GTA6\Game",
            "$drive\AURA\Game",
            "$drive\game\Game"
        )
    }
}

foreach ($c in $candidates | Select-Object -Unique) {
    if ($c -and (Test-Path -LiteralPath (Join-Path $c 'game_scarlett_master.exe'))) {
        $detectedGame = (Resolve-Path -LiteralPath $c).Path
        break
    }
}

while ($true) {
    if ($detectedGame) {
        Write-Host "  Найдена игра: $detectedGame" -ForegroundColor Green
        $ans = Read-Host '  Нажмите Enter чтобы подтвердить, или вставьте другой путь к папке с игрой'
        if ([string]::IsNullOrWhiteSpace($ans)) {
            $gameDir = $detectedGame
            break
        }
        $candidate = $ans.Trim().Trim('"')
    } else {
        Write-Host '  Автопоиск не нашёл game_scarlett_master.exe.' -ForegroundColor DarkYellow
        $ans = Read-Host '  Перетащите сюда папку с игрой (где лежит game_scarlett_master.exe) и нажмите Enter'
        $candidate = $ans.Trim().Trim('"')
    }

    if ($candidate -and (Test-Path -LiteralPath (Join-Path $candidate 'game_scarlett_master.exe'))) {
        $gameDir = (Resolve-Path -LiteralPath $candidate).Path
        break
    }
    if ($candidate -and (Test-Path -LiteralPath (Join-Path $candidate 'Game\game_scarlett_master.exe'))) {
        $gameDir = (Resolve-Path -LiteralPath (Join-Path $candidate 'Game')).Path
        break
    }
    Write-Host '  [!] В этой папке нет game_scarlett_master.exe. Попробуйте ещё раз.' -ForegroundColor Red
    $detectedGame = $null
}

Set-Content -LiteralPath $savedGameCfg -Value $gameDir -Encoding UTF8

# Проверка TrueKeys (только информирование, ничего не меняем)
if (Test-Path -LiteralPath (Join-Path $gameDir 'amd_fidelityfx_loader_xbox.dll')) {
    Write-Host '  TrueKeys / loader DLL обнаружен (не трогаем).' -ForegroundColor DarkGray
}

# 3. Проверка существующих сохранений/кэша поблизости (опционально)
$siblingAura = Join-Path $parent 'AURA'
if (Test-Path -LiteralPath (Join-Path $siblingAura 'data')) {
    Write-Host ''
    Write-Host "[Доп.] Найдены существующие сохранения в $siblingAura\data" -ForegroundColor Cyan
    $shareData = Read-Host '  Использовать их вместо создания новой папки data/? [Y/n]'
    if ([string]::IsNullOrWhiteSpace($shareData) -or $shareData -match '^[yYдД]') {
        Set-Content -LiteralPath (Join-Path $root 'data-dir.txt') -Value (Join-Path $siblingAura 'data') -Encoding UTF8
        if (Test-Path -LiteralPath (Join-Path $siblingAura 'mods')) {
            Set-Content -LiteralPath (Join-Path $root 'mods-dir.txt') -Value (Join-Path $siblingAura 'mods') -Encoding UTF8
        }
        Write-Host '  Подключены существующие data/ и mods/.' -ForegroundColor Green
    }
}

# 4. Определение видеокарты и выбор пресета
Write-Host ''
Write-Host '[2/4] Определение видеокарты и выбор пресета...' -ForegroundColor Yellow
$gpus = @()
try {
    $gpus = Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Where-Object { $_.Name -notmatch 'Microsoft Basic|Parsec|Virtual' }
} catch { }

$recChoice = '1'
if ($gpus) {
    foreach ($g in $gpus) {
        $vramGb = if ($g.AdapterRAM -gt 0) { [math]::Round($g.AdapterRAM / 1GB, 1) } else { '?' }
        Write-Host ("  GPU: {0} (~{1} GB в реестре WMI)" -f $g.Name, $vramGb) -ForegroundColor Cyan
        if ($g.Name -match '4070|4080|4090|3070|3080|3090|3060 Ti|6700|6800|6900|7700|7800|7900|2080|1080 Ti|12GB|16GB|24GB') {
            $recChoice = '3'
        } elseif ($g.Name -match '1650|1050|1060 3GB|RX 570|RX 580 4GB|3050 4GB') {
            $recChoice = '2'
        }
    }
}

Write-Host ''
Write-Host '  Выберите основной профиль запуска:' -ForegroundColor White
Write-Host '    [1] 6 GB GPU — CleanFast (GTX 1660 / RTX 2060, 720p->1080p FSR, лучший баланс) [Рекомендуется]' -ForegroundColor Green
Write-Host '    [2] 4-6 GB GPU — Turbo Max FPS (слабые карты, минимум толпы и трафика)' -ForegroundColor White
Write-Host '    [3] 8+ GB GPU — Native 1080p Quality (больше VRAM и дальность прорисовки)' -ForegroundColor White
Write-Host '    [4] Гетто 60 — слабый ПК, FPS любой ценой (367p, без теней, толпа 10%)' -ForegroundColor White
$choice = Read-Host "  Ваш выбор [по умолчанию $recChoice]"
if ([string]::IsNullOrWhiteSpace($choice)) { $choice = $recChoice }

$targetCmd = switch ($choice.Trim()) {
    '2' { 'PLAY-4-6GB-TURBO.cmd' }
    '3' { 'PLAY-8GB-1080P.cmd' }
    '4' { 'PLAY-GHETTO-60FPS.cmd' }
    default { 'PLAY-6GB-CLEANFAST.cmd' }
}

$targetCmdPath = Join-Path $root $targetCmd
$recCmd = Join-Path $root 'PLAY.cmd'
"@echo off`r`ncall `"%~dp0$targetCmd`"`r`n" | Set-Content -LiteralPath $recCmd -Encoding Ascii

# 5. Ярлык на Рабочем столе
Write-Host ''
Write-Host '[3/4] Создание ярлыка на Рабочем столе...' -ForegroundColor Yellow
$makeShortcut = Read-Host '  Создать ярлык "AURA (big-aura)" на Рабочем столе? [Y/n]'
if ([string]::IsNullOrWhiteSpace($makeShortcut) -or $makeShortcut -match '^[yYдД]') {
    try {
        $desktop = [Environment]::GetFolderPath('Desktop')
        $lnkPath = Join-Path $desktop 'AURA (big-aura).lnk'
        $ws = New-Object -ComObject WScript.Shell
        $sc = $ws.CreateShortcut($lnkPath)
        $sc.TargetPath = $recCmd
        $sc.WorkingDirectory = $root
        $sc.Description = "Launch AURA via big-aura ($targetCmd)"
        $titleExe = Join-Path $gameDir 'game_scarlett_master.exe'
        if (Test-Path -LiteralPath $titleExe) { $sc.IconLocation = "$titleExe,0" }
        $sc.Save()
        Write-Host "  Ярлык создан: $lnkPath" -ForegroundColor Green
    } catch {
        Write-Host "  [!] Не удалось создать ярлык: $($_.Exception.Message)" -ForegroundColor DarkYellow
    }
}

# 6. Прогрев шейдеров
Write-Host ''
Write-Host '[4/4] Готово!' -ForegroundColor Green
Write-Host "  Основной лаунчер: $recCmd -> $targetCmd" -ForegroundColor Cyan
Write-Host '  Горячие клавиши в игре: F9 = FPS-оверлей, F10 = меню настроек, F11 = скрыть баннер' -ForegroundColor DarkGray
Write-Host ''
$prep = Read-Host '  Прогреть шейдеры сейчас перед первым запуском (~2-5 мин, меньше фризов)? [y/N]'
if ($prep -match '^[yYдД]') {
    & (Join-Path $root 'launch\play.ps1') -Prepare
} else {
    Write-Host ''
    Write-Host "  Запускайте игру через $targetCmd или PLAY.cmd!" -ForegroundColor White
}
