$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot
$root = Split-Path -Parent $src
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$out = Join-Path $root 'big-aura.exe'
$ico = Join-Path $src 'icon.ico'

$args = @(
    '/nologo',
    '/optimize+',
    '/target:winexe',
    "/out:$out",
    "/win32icon:$ico",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Management.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.FileSystem.dll',
    '/r:Microsoft.CSharp.dll',
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    '/r:System.Xaml.dll',
    '/codepage:65001',
    "/resource:$(Join-Path $src 'Theme.xaml'),BigAura.Theme.xaml"
) + (Get-ChildItem -LiteralPath $src -Filter *.cs | ForEach-Object { $_.FullName })

& $csc @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$item = Get-Item $out
Write-Host ("Built {0} ({1:N1} KB)" -f $item.FullName, ($item.Length / 1KB))
