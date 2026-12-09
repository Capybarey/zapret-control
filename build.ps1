param(
    [switch]$Test
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root "src"
$dist = Join-Path $root "dist"
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $framework "csc.exe"

if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc"
}
if (-not (Test-Path $dist)) {
    New-Item -ItemType Directory -Path $dist | Out-Null
}

$icon = Join-Path $root "app.ico"
$out = Join-Path $dist "ZAPRETControl.exe"

$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/win32manifest:$root\app.manifest",
    "/out:$out",
    "/r:$framework\WPF\PresentationFramework.dll",
    "/r:$framework\WPF\PresentationCore.dll",
    "/r:$framework\WPF\WindowsBase.dll",
    "/r:$framework\System.Xaml.dll",
    "/r:$framework\System.ServiceProcess.dll",
    "/r:$framework\System.Net.Http.dll",
    "/r:$framework\System.IO.Compression.dll",
    "/r:$framework\System.IO.Compression.FileSystem.dll",
    "/r:$framework\System.Drawing.dll",
    "/r:$framework\System.Windows.Forms.dll",
    "/r:$framework\System.Core.dll",
    "/resource:$src\theme.xaml,theme.xaml",
    "/resource:$src\MainWindow.xaml,main.xaml"
)

if (Test-Path $icon) {
    $cscArgs += "/win32icon:$icon"
}

$assets = Join-Path $src "assets"
if (Test-Path $assets) {
    Get-ChildItem -Path $assets -Filter "*.png" | Sort-Object Name | ForEach-Object {
        $cscArgs += "/resource:$($_.FullName),assets/$($_.Name)"
    }
}

Get-ChildItem -Path $src -Filter "*.cs" | Sort-Object Name | ForEach-Object {
    $cscArgs += $_.FullName
}

& $csc $cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built: $out"
