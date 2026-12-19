# Sets a fixed-size Windows pagefile for big-aura on PCs with little RAM (16 GB or less).
# The game takes 9-10 GB of RAM; with Windows and a browser that leaves under 1 GB, and a small
# system-managed pagefile makes it stall for 0.3-4 s. A fixed, big pagefile on an SSD removes those stalls.
#   -DryRun  only prints the plan (no admin needed)
#   -Undo    gives the pagefile back to Windows (system managed)
#   -Yes     do not ask for confirmation (the launcher already asked)
# A restart is needed afterwards. Saved log: tools\SETUP-PAGEFILE-result.txt
param(
    [switch]$DryRun,
    [switch]$Undo,
    [switch]$Yes,
    [double]$AssumeRamGb = 0   # for tests with -DryRun
)
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$log = New-Object System.Collections.ArrayList
function Say([string]$s, [string]$color = '') {
    if ($color) { Write-Host $s -ForegroundColor $color } else { Write-Host $s }
    [void]$log.Add($s)
}
function Finish([int]$code) {
    try { $log | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'SETUP-PAGEFILE-result.txt') -Encoding UTF8 } catch { }
    if (-not $Yes) { Read-Host 'Enter to close' | Out-Null } else { Start-Sleep -Seconds 4 }
    exit $code
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $DryRun) {
    # one UAC prompt, same arguments
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    if ($Undo) { $argList += '-Undo' }
    if ($Yes) { $argList += '-Yes' }
    try { Start-Process powershell.exe -ArgumentList $argList -Verb RunAs -Wait } catch { Write-Host 'Administrator rights were declined. Nothing changed.'; exit 1 }
    exit 0
}

$cs = Get-CimInstance Win32_ComputerSystem
$ramGb = [math]::Round($cs.TotalPhysicalMemory / 1GB, 1)
if ($AssumeRamGb -gt 0) { $ramGb = $AssumeRamGb }
Say ("RAM: {0} GB. Pagefile now: {1}" -f $ramGb, $(if ($cs.AutomaticManagedPagefile) { 'managed by Windows' } else { 'set by hand' }))
Get-CimInstance Win32_PageFileSetting | ForEach-Object { Say ("  current setting: {0} initial {1} MB, maximum {2} MB" -f $_.Name, $_.InitialSize, $_.MaximumSize) }

if ($Undo) {
    Say 'Plan: give the pagefile back to Windows (automatic).'
    if ($DryRun) { Finish 0 }
    Get-CimInstance Win32_PageFileSetting -ErrorAction SilentlyContinue | Remove-CimInstance
    Set-CimInstance -InputObject (Get-CimInstance Win32_ComputerSystem) -Property @{ AutomaticManagedPagefile = $true }
    Say 'Done. Restart the PC for it to take effect.' 'Green'
    Finish 0
}

# Size by RAM (initial = maximum, so it never resizes while playing)
if ($ramGb -le 12.5) { $sizeMb = 24576 }
elseif ($ramGb -le 16.5) { $sizeMb = 20480 }
elseif ($ramGb -le 24.5) { $sizeMb = 12288 }
else {
    Say 'There is enough RAM (more than 24 GB). Nothing to change.' 'Green'
    Finish 0
}

# Drive: the system drive if it is an SSD with room, else any SSD with room, else the system drive
$sysLetter = $env:SystemDrive.TrimEnd(':')
$need = ($sizeMb / 1024) + 10   # GB free needed
$best = $null; $bestIsSsd = $false
$disks = Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' | Sort-Object { if ($_.DeviceID -eq $env:SystemDrive) { 0 } else { 1 } }
foreach ($d in $disks) {
    $letter = $d.DeviceID.TrimEnd(':')
    if ($d.FileSystem -ne 'NTFS') { continue }
    if (($d.FreeSpace / 1GB) -lt $need) { continue }
    $ssd = $false
    try {
        $pd = Get-Partition -DriveLetter $letter | Get-Disk | Get-PhysicalDisk
        if ($pd.MediaType -eq 'SSD' -or $pd.BusType -eq 'NVMe') { $ssd = $true }
    } catch { }
    if (-not $best -or ($ssd -and -not $bestIsSsd)) { $best = $d; $bestIsSsd = $ssd }
    if ($best -and $bestIsSsd) { break }
}
if (-not $best) {
    Say ("No NTFS drive with {0} GB free was found. Free up space and run again." -f [math]::Ceiling($need)) 'Yellow'
    Finish 1
}
$target = ('{0}\pagefile.sys' -f $best.DeviceID)
Say ("Plan: pagefile {0} fixed at {1} MB ({2} GB), drive {3}, {4}, {5:N0} GB free." -f $target, $sizeMb, ($sizeMb / 1024), $best.DeviceID, $(if ($bestIsSsd) { 'SSD' } else { 'not recognised as SSD' }), ($best.FreeSpace / 1GB))
if ($DryRun) { Finish 0 }

if (-not $Yes) {
    $a = Read-Host 'Apply? (y/n)'
    if ($a -notin 'y', 'Y', 'yes') { Say 'Cancelled, nothing changed.'; Finish 0 }
}

Set-CimInstance -InputObject $cs -Property @{ AutomaticManagedPagefile = $false }
Get-CimInstance Win32_PageFileSetting -ErrorAction SilentlyContinue | Remove-CimInstance
[void](New-CimInstance -ClassName Win32_PageFileSetting -Property @{ Name = $target; InitialSize = [uint32]$sizeMb; MaximumSize = [uint32]$sizeMb })
Say 'Done. RESTART the PC now: the new pagefile starts after a restart.' 'Green'
Say 'To undo: run SETUP-PAGEFILE.cmd with -Undo (tools\SETUP-PAGEFILE.ps1 -Undo).'
Finish 0
