# Echo for Windows 11 — Release build + distribution (run on Windows 11)
# Prereqs: .NET 8 SDK, Windows 11 SDK, Visual Studio 2022 WinUI workload.
# Optional: Inno Setup 6 (ISCC.exe) for installer\Echo-Setup.exe.
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root

Write-Host "== dotnet restore =="
dotnet restore Echo.Windows.sln

Write-Host "== unit tests (Echo.Core) =="
dotnet test tests\Echo.Core.Tests\Echo.Core.Tests.csproj -c Release

Write-Host "== build Release x64 =="
dotnet build src\Echo.Windows\Echo.Windows.csproj -c Release -p:Platform=x64

Write-Host "== publish self-contained x64 (folder publish; WinUI 3 is NOT a reliable single-file exe) =="
dotnet publish src\Echo.Windows\Echo.Windows.csproj -c Release -p:Platform=x64 `
  -r win-x64 --self-contained true -o publish `
  -p:WindowsPackageType=None

Write-Host "Published: $Root\publish\Echo.Windows.exe"

# Installer (Inno Setup), if available
$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if ($iscc) {
    New-Item -ItemType Directory -Force installer | Out-Null
    & $iscc.Source packaging\Echo.iss
    Write-Host "Installer: $Root\installer\Echo-Setup.exe"
} else {
    Write-Host "Inno Setup not found: install it, then run: ISCC packaging\Echo.iss"
    Write-Host "Fallback: distribute the whole publish\ folder as a zip."
}

Write-Host "== MSIX (optional) =="
Write-Host "Visual Studio: right-click Echo.Windows -> Publish -> Create App Packages (sideload/MSIX),"
Write-Host "or: dotnet publish src\Echo.Windows\Echo.Windows.csproj -c Release -p:Platform=x64 -r win-x64 -p:PublishReadyToRun=true -p:WindowsPackageType=MSIX"
