# DRAGON HUB

**One Hub. Every Peripheral. Complete Control.**

![Dragon Hub Launch Promo](docs/promo_preview.gif)

> Watch the full 120 BPM launch film with audio: [dragon-hub-launch.mp4](docs/dragon-hub-launch.mp4)

Dragon Hub is a native Windows desktop peripheral control center built with C#, WPF, and .NET 9 (`net9.0-windows`). It unifies control of:

1. **Redragon K630 RGB Mechanical Keyboard** (`VID_320F / PID_5000` & `VID_0C45 / PID_5004`)
2. **EvoFox Blaze Gaming Mouse** (`VID_30FA / PID_1440`)
3. **Inbuilt System Keyboard, Pointer & XInput Game Controller** (`xinput1_4.dll`)

---

## Key Features

- **Unified Overview**: Live hardware connection status, VID/PID/firmware telemetry, and one-click combined profile switching.
- **Redragon K630 Studio**: 61-key ANSI interactive RGB canvas, HSV/RGB/HEX color picker, Undo/Redo, runtime-verified hardware lighting modes (`1..11, 20`), 30+ software effects, brightness/speed/direction, 3 onboard profile slots, and 125–1000 Hz polling rate.
- **EvoFox Blaze Studio**: Interactive 8-button physical mouse layout (`K1..K8`), 6-stage DPI control (`200–4800 DPI`), 125–1000 Hz polling rate, button remapping, 16 official RGB lighting modes, macro manager, and pointer/click tuning.
- **Unified Profile Manager**: Combined, Keyboard-only, and Mouse-only profiles stored in `%LocalAppData%\DragonHub\`, with import/export JSON, rename, duplicate, and delete.
- **Original Repository Protection**: Built in an isolated copy; never modifies `RedDragonCommandCenter` or `%LocalAppData%\RedDragonCommandCenter\`.

---

## Installation

1. Ensure the **.NET 9 Desktop Runtime (x64)** is installed on Windows.
2. Run PowerShell and execute:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Installer\Install-DragonHub.ps1
   ```
3. Launch **Dragon Hub** from the Start Menu or Desktop shortcut.

---

## Uninstallation

Run the uninstaller from Windows **Installed Apps / Settings**, or execute:
```powershell
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\DragonHub\Uninstall-DragonHub.ps1"
```

---

## Screenshots

| Device Overview | Redragon K630 RGB Studio |
| :---: | :---: |
| ![Device Overview](docs/screenshots/01_overview.png) | ![Keyboard Studio](docs/screenshots/02_keyboard_studio.png) |

| EvoFox Blaze Mouse Studio | System & XInput Controller |
| :---: | :---: |
| ![Mouse Studio](docs/screenshots/03_mouse_studio.png) | ![System & Controller](docs/screenshots/04_system_controller.png) |

| Settings & Theme Switcher |
| :---: |
| ![Settings & Theme](docs/screenshots/05_settings_theme.png) |

---

## Documentation

- [Project Architecture](Documentation/PROJECT_ARCHITECTURE.md)
- [K630 Device Analysis](Documentation/K630_DEVICE_ANALYSIS.md)
- [EvoFox Blaze Analysis](Documentation/EVOFOX_BLAZE_ANALYSIS.md)
- [Supported Features](Documentation/SUPPORTED_FEATURES.md)
- [Testing Report](Documentation/TESTING_REPORT.md)
- [Original Project Preservation Report](Documentation/ORIGINAL_PROJECT_PRESERVATION_REPORT.md)
