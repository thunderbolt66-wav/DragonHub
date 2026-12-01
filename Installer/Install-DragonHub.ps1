param(
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\DragonHub"
)

$ErrorActionPreference = "Stop"
$sourceDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$payloadDir = Join-Path $sourceDir "payload"

if (-not (Test-Path (Join-Path $payloadDir "DragonHub.exe"))) {
    throw "Installer payload missing DragonHub.exe at $payloadDir"
}

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Path (Join-Path $payloadDir "*") -Destination $InstallDir -Recurse -Force
Copy-Item -Path (Join-Path $sourceDir "Uninstall-DragonHub.ps1") -Destination (Join-Path $InstallDir "Uninstall-DragonHub.ps1") -Force

$exePath = Join-Path $InstallDir "DragonHub.exe"
$iconPath = Join-Path $InstallDir "dragon-hub-icon.ico"

$shell = New-Object -ComObject WScript.Shell

# Start Menu Shortcut
$startMenuDir = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Dragon Hub"
New-Item -ItemType Directory -Force -Path $startMenuDir | Out-Null
$startLnk = $shell.CreateShortcut((Join-Path $startMenuDir "Dragon Hub.lnk"))
$startLnk.TargetPath = $exePath
$startLnk.WorkingDirectory = $InstallDir
if (Test-Path $iconPath) { $startLnk.IconLocation = "$iconPath,0" }
$startLnk.Description = "Dragon Hub - Unified Peripheral Control Center"
$startLnk.Save()

# Desktop Shortcut
$desktopLnk = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath("Desktop")) "Dragon Hub.lnk"))
$desktopLnk.TargetPath = $exePath
$desktopLnk.WorkingDirectory = $InstallDir
if (Test-Path $iconPath) { $desktopLnk.IconLocation = "$iconPath,0" }
$desktopLnk.Description = "Dragon Hub - Unified Peripheral Control Center"
$desktopLnk.Save()

# Windows Add/Remove Programs Registration (Per-user, no elevation required)
$regPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DragonHub"
New-Item -Path $regPath -Force | Out-Null
Set-ItemProperty -Path $regPath -Name "DisplayName" -Value "Dragon Hub"
Set-ItemProperty -Path $regPath -Name "DisplayVersion" -Value "1.0.0"
Set-ItemProperty -Path $regPath -Name "Publisher" -Value "Dragon Hub Project"
Set-ItemProperty -Path $regPath -Name "InstallLocation" -Value $InstallDir
if (Test-Path $iconPath) { Set-ItemProperty -Path $regPath -Name "DisplayIcon" -Value $iconPath }
Set-ItemProperty -Path $regPath -Name "UninstallString" -Value "powershell.exe -ExecutionPolicy Bypass -File `"$(Join-Path $InstallDir 'Uninstall-DragonHub.ps1')`""
Set-ItemProperty -Path $regPath -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $regPath -Name "NoRepair" -Value 1 -Type DWord

Write-Output "Dragon Hub installed successfully to: $InstallDir"
