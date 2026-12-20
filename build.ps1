$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$outExe = Join-Path $PSScriptRoot "BatteryWidget.exe"

$sources = @(
    "Models.cs",
    "ThemePalette.cs",
    "HistoryStore.cs",
    "SettingsStore.cs",
    "BatteryScanner.cs",
    "IconFactory.cs",
    "RingControl.cs",
    "HistoryPopupWindow.cs",
    "SetupWindow.cs",
    "MainWindow.cs",
    "Program.cs"
) | ForEach-Object { Join-Path $PSScriptRoot $_ }

$refs = @(
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:System.Xaml.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll"
)

$icoPath = Join-Path $PSScriptRoot "assets\app.ico"
$iconArg = @()
if (Test-Path $icoPath) {
    $iconArg = @("/win32icon:$icoPath")
}

& $csc /nologo /target:winexe /optimize+ /platform:x64 /out:$outExe $iconArg $refs $sources

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built successfully: $outExe" -ForegroundColor Green
Get-Item $outExe | Select-Object Name, Length, LastWriteTime
