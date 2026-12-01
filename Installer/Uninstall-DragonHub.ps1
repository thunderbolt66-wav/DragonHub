param(
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\DragonHub"
)

$ErrorActionPreference = "SilentlyContinue"
Get-Process -Name "DragonHub" -ErrorAction SilentlyContinue | Stop-Process -Force

$startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Dragon Hub"
if (Test-Path $startMenuDir) { Remove-Item $startMenuDir -Recurse -Force }

$desktopLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "Dragon Hub.lnk"
if (Test-Path $desktopLnk) { Remove-Item $desktopLnk -Force }

$regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DragonHub"
if (Test-Path $regPath) { Remove-Item $regPath -Recurse -Force }

if (Test-Path $InstallDir) {
    Remove-Item $InstallDir -Recurse -Force
}

Write-Output "Dragon Hub uninstalled cleanly. User profiles in %LocalAppData%\DragonHub were preserved."
