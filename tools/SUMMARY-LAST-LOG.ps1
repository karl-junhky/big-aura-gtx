param(
    [string]$LogErr = ''
)
# Summarises the newest logs\*\log.err of big-aura: frame time in the world, CPU prep, RAM and VRAM pressure.
# Output is plain ASCII on purpose, so it can be pasted into a chat.
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$root = Split-Path -Parent $PSScriptRoot
if (-not $LogErr) {
    $newest = Get-ChildItem -LiteralPath (Join-Path $root 'logs') -Recurse -Filter log.err -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $newest) { Write-Host 'No logs\*\log.err found. Play once first.'; exit 1 }
    $LogErr = $newest.FullName
}
Write-Host "Log: $LogErr"

$ansi = [regex]'\x1b\[[0-9;]*m'
$rePres = [regex]'^(\S+)\s+INFO larp_gpu::host: times between presents over (\d+) frames: shortest ([\d.]+) ms, median ([\d.]+), 95th percentile ([\d.]+), 99th ([\d.]+), longest ([\d.]+);.*total interval (\d+) us'
$reHitch = [regex]'^(\S+)\s+WARN larp_gpu::host: hitch: frame interval exceeded threshold dt_ms=([\d.]+).*? prep_ms=([\d.]+).*? thin_wait_ms=([\d.]+).*? draws=(\d+)'
$reMem = [regex]'^(\S+)\s+INFO larp_gpu::cardmem: card memory summary .*? ram_mb=(\d+) .*? pc_ram_free_mb=(-?\d+) .*? card_mb=(\d+) budget_mb=(\d+) .*? level=(\d+)'

$pres = New-Object System.Collections.ArrayList
$hitch = New-Object System.Collections.ArrayList
$mem = New-Object System.Collections.ArrayList
$cap = ''
foreach ($raw in [IO.File]::ReadLines($LogErr)) {
    if ($raw.IndexOf('times between presents', [StringComparison]::Ordinal) -lt 0 -and
        $raw.IndexOf('hitch: frame interval', [StringComparison]::Ordinal) -lt 0 -and
        $raw.IndexOf('card memory summary', [StringComparison]::Ordinal) -lt 0 -and
        $raw.IndexOf('frame interval: asked', [StringComparison]::Ordinal) -lt 0) { continue }
    $l = $ansi.Replace($raw, '').TrimStart([char]0xFEFF)
    $m = $rePres.Match($l)
    if ($m.Success) { [void]$pres.Add([pscustomobject]@{ T = $m.Groups[1].Value; N = [int]$m.Groups[2].Value; Med = [double]$m.Groups[4].Value; P95 = [double]$m.Groups[5].Value; Us = [double]$m.Groups[8].Value }); continue }
    $m = $reHitch.Match($l)
    if ($m.Success) { [void]$hitch.Add([pscustomobject]@{ T = $m.Groups[1].Value; Dt = [double]$m.Groups[2].Value; Prep = [double]$m.Groups[3].Value; Thin = [double]$m.Groups[4].Value; Draws = [int]$m.Groups[5].Value }); continue }
    $m = $reMem.Match($l)
    if ($m.Success) { [void]$mem.Add([pscustomobject]@{ T = $m.Groups[1].Value; Ram = [int]$m.Groups[2].Value; Free = [int]$m.Groups[3].Value; Card = [int]$m.Groups[4].Value; Budget = [int]$m.Groups[5].Value; Level = [int]$m.Groups[6].Value }); continue }
    if (-not $cap -and $l -match 'frame interval: asked by the title interval=([\d.]+)ms') { $cap = $Matches[1] }
}

function Med([double[]]$a) { if (-not $a -or $a.Count -eq 0) { return 0 } $s = $a | Sort-Object; return $s[[int][math]::Floor(($s.Count - 1) / 2)] }

# "World" starts at the first hitch line that drew 1000+ calls (menus and loading draw a handful)
$worldHitch = $hitch | Where-Object { $_.Draws -ge 1000 }
if (-not $worldHitch) {
    Write-Host 'The game never reached the world in this log (no frame with 1000+ draws and a hitch).'
    Write-Host 'Windows with frames:' $pres.Count
    exit 0
}
$start = ($worldHitch | Select-Object -First 1).T
$w = @($pres | Where-Object { $_.T -ge $start -and $_.N -ge 20 })
$frames = ($w | Measure-Object N -Sum).Sum
$sec = (($w | Measure-Object Us -Sum).Sum) / 1e6
$hw = @($hitch | Where-Object { $_.T -ge $start -and $_.Draws -ge 1000 })
$mw = @($mem | Where-Object { $_.T -ge $start })

"{0,-34}{1}" -f 'Frame limit asked by the title (ms):', $cap
"{0,-34}{1:N1} min, {2} windows of 5 s" -f 'Time in the world:', ($sec / 60), $w.Count
if ($sec -gt 0) { "{0,-34}{1:N1}" -f 'Average FPS in the world:', ($frames / $sec) }
"{0,-34}{1:N1} ms (best window {2:N1}, worst {3:N1})" -f 'Frame time, median of windows:', (Med ($w | ForEach-Object { $_.Med })), (($w | Measure-Object Med -Minimum).Minimum), (($w | Measure-Object Med -Maximum).Maximum)
"{0,-34}{1:N1} ms" -f 'Frame time, 95th percentile:', (Med ($w | ForEach-Object { $_.P95 }))
if ($sec -gt 0) { "{0,-34}{1:N1} per minute" -f 'Slow frames (hitch lines):', ($hw.Count / ($sec / 60)) }
if ($hw.Count -gt 0) {
    "{0,-34}{1:N1} ms  (a 5600X reaches about 6.6)" -f 'CPU prep per slow frame, median:', (Med ($hw | ForEach-Object { $_.Prep }))
    "{0,-34}{1:N1} ms" -f 'Waiting for list translators:', (Med ($hw | ForEach-Object { $_.Thin }))
    "{0,-34}{1}" -f 'Draw calls per slow frame, median:', (Med ($hw | ForEach-Object { [double]$_.Draws }))
}
if ($mw.Count -gt 0) {
    "{0,-34}{1} MB" -f 'Game RAM, max:', (($mw | Measure-Object Ram -Maximum).Maximum)
    "{0,-34}{1} MB   <- under 1000 means Windows is paging" -f 'Free PC RAM, minimum:', (($mw | Measure-Object Free -Minimum).Minimum)
    "{0,-34}{1} MB of budget {2}" -f 'VRAM used by the game, max:', (($mw | Measure-Object Card -Maximum).Maximum), ($mw | Select-Object -Last 1).Budget
    "{0,-34}{1}" -f 'Streaming pressure level, max (0-3):', (($mw | Measure-Object Level -Maximum).Maximum)
}
Write-Host ''
Write-Host 'How to read it: prep 20+ ms with a free GPU means the CPU side is slow (power mode, throttling, RAM).'
