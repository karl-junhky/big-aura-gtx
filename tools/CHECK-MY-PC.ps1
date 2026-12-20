# Collects what limits a laptop in big-aura: power mode, RAM channels and free memory, CPU clocks, GPU driver.
# Run it while the game is running (alt-tab out, or from a second screen) for the CPU clock numbers to mean anything.
# Output is plain ASCII on purpose, so it can be pasted into a chat. It is also saved next to this script.
$ErrorActionPreference = 'SilentlyContinue'
$out = New-Object System.Collections.ArrayList
function Say([string]$s) { Write-Host $s; [void]$out.Add($s) }

$cs = Get-CimInstance Win32_ComputerSystem
$os = Get-CimInstance Win32_OperatingSystem
Say ('PC:        {0} {1}' -f $cs.Manufacturer, $cs.Model)
Say ('Windows:   {0} build {1}' -f $os.Caption, $os.BuildNumber)

$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
Say ('CPU:       {0}, {1} cores / {2} threads, base {3} MHz' -f $cpu.Name.Trim(), $cpu.NumberOfCores, $cpu.NumberOfLogicalProcessors, $cpu.MaxClockSpeed)

Say ''
Say '--- Power ---'
$scheme = (powercfg /getactivescheme) 2>$null
Say ('Power plan: ' + ($scheme -join ' '))
$bat = Get-CimInstance Win32_Battery
if ($bat) {
    $onAc = ($bat.BatteryStatus -in 2, 6, 7, 8, 9)
    Say ('Battery:    status {0} ({1})' -f $bat.BatteryStatus, $(if ($onAc) { 'on AC power' } else { 'RUNNING ON BATTERY: the CPU is capped, plug in the charger' }))
} else { Say 'Battery:    none found' }
# Frequency while the machine is busy: % of maximum frequency near 100 is healthy, 40-60 is a power cap or heat
$f = Get-Counter '\Processor Information(_Total)\% of Maximum Frequency', '\Processor Information(_Total)\% Processor Performance', '\Processor Information(_Total)\% Processor Utility' -SampleInterval 1 -MaxSamples 5
if ($f) {
    $vals = @{}
    foreach ($s in $f) { foreach ($c in $s.CounterSamples) { $n = ($c.Path -split '\\')[-1]; if (-not $vals.ContainsKey($n)) { $vals[$n] = @() }; $vals[$n] += $c.CookedValue } }
    foreach ($k in $vals.Keys) { Say ('{0}: avg {1:N0}  (max {2:N0})' -f $k, ($vals[$k] | Measure-Object -Average).Average, ($vals[$k] | Measure-Object -Maximum).Maximum) }
}

Say ''
Say '--- Memory ---'
$mods = Get-CimInstance Win32_PhysicalMemory
$i = 0
foreach ($m in $mods) { $i++; Say ('Stick {0}: {1} GB, {2} MT/s, {3}' -f $i, [math]::Round($m.Capacity / 1GB), $m.ConfiguredClockSpeed, $m.PartNumber.Trim()) }
if ($i -eq 1) { Say 'ONE memory stick = single channel. Dual channel (two sticks) makes the CPU side of the game noticeably faster.' }
Say ('Total {0:N1} GB, free now {1:N1} GB' -f ($os.TotalVisibleMemorySize / 1MB), ($os.FreePhysicalMemory / 1MB))
$pf = Get-CimInstance Win32_PageFileUsage
if ($pf) { foreach ($p in $pf) { Say ('Pagefile {0}: size {1} MB, used {2} MB, peak {3} MB' -f $p.Name, $p.AllocatedBaseSize, $p.CurrentUsage, $p.PeakUsage) } } else { Say 'Pagefile: none found' }
Say 'Biggest memory users:'
Get-Process | Sort-Object WorkingSet64 -Descending | Select-Object -First 8 | ForEach-Object { Say ('  {0,-28} {1,6:N0} MB' -f $_.ProcessName, ($_.WorkingSet64 / 1MB)) }

Say ''
Say '--- Graphics ---'
Get-CimInstance Win32_VideoController | ForEach-Object { Say ('{0}, driver {1}' -f $_.Name, $_.DriverVersion) }
$nv = Get-Command nvidia-smi -ErrorAction SilentlyContinue
if (-not $nv -and (Test-Path 'C:\Windows\System32\nvidia-smi.exe')) { $nv = 'C:\Windows\System32\nvidia-smi.exe' }
if ($nv) {
    $q = & $nv --query-gpu=name,clocks.gr,clocks.max.gr,clocks.mem,power.draw,power.limit,temperature.gpu,utilization.gpu,clocks_throttle_reasons.active --format=csv 2>$null
    Say ('nvidia-smi: ' + ($q -join ' | '))
}

Say ''
Say '--- Defender exclusions (scanning the game cache slows streaming) ---'
$mp = Get-MpPreference
if ($mp) { Say ('Excluded paths: ' + $(if ($mp.ExclusionPath) { $mp.ExclusionPath -join '; ' } else { 'none' })) } else { Say 'Could not read (needs Administrator).' }

$aura = Get-Process aura, aura-ghetto -ErrorAction SilentlyContinue
Say ''
Say ('aura.exe running: ' + $(if ($aura) { 'yes' } else { 'NO - run this again while the game is in the world' }))

$file = Join-Path $PSScriptRoot 'CHECK-MY-PC-result.txt'
$out | Set-Content -LiteralPath $file -Encoding UTF8
Write-Host ''
Write-Host "Saved to $file - send that file."
