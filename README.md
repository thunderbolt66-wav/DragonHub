# Red Dragon Command Center

[![Release](https://img.shields.io/badge/release-v1.2.13-red.svg)](https://github.com/thunderbolt66-wav/RedDragonCommandCenter/releases/tag/v1.2.13)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-blue.svg)]()
[![Hardware](https://img.shields.io/badge/hardware-Redragon%20K630%20RGB-critical.svg)]()
[![Tests](https://img.shields.io/badge/tests-30%20passed%20%2F%200%20failed-success.svg)]()

> A modern, high-performance, dark-themed Windows control application engineered specifically for the **Redragon K630-RGB (61-key mechanical keyboard)** over native USB HID.

---

## 🎬 Promotional Video

https://github.com/user-attachments/assets/promo_video.mp4

*(Watch the full 1080p promotional video included in `docs/promo_video.mp4` showcasing real hardware features and lighting modes)*

---

## 📸 Real Application Screenshots

### 1. 61-Key Per-Key RGB Lighting Studio
Interactive click-and-drag key painting, zone selectors, full Undo/Redo history, and real-time canvas preview.
![Lighting Studio](docs/screenshots/01_lighting_studio.png)

### 2. Expanded RGB Effect Catalog
All 19 official hardware presets alongside 40 dynamic software-driven animations (Aurora, Wave Sweep, Digital Rain, WASD Highlight, and Reactive typing effects).
![RGB Presets](docs/screenshots/02_rgb_presets.png)

### 3. Profile & Preset Manager
Save custom lighting profiles, switch active onboard slots (P1, P2, P3), duplicate, and export/import clean JSON configs.
![Profiles Manager](docs/screenshots/03_profiles_manager.png)

### 4. Device Diagnostics & Hardware Telemetry
Live USB topology detection, hardware firmware mode validation, polling rate switching (125Hz–1000Hz), and live HID packet log stream.
![Device Diagnostics](docs/screenshots/04_device_diagnostics.png)

---

## ✨ Features & Architecture

- **True 61-Key ANSI Layout & Matrix Mapping**
  - Accurate physical key sizing (1.0U–6.25U), key IDs, and LED indices mapped to the K630's actual internal matrix.
  - Interactive multi-key selection (`Ctrl+Click`, `Shift+Click`, marquee drag selection), Paint Brush, and Turn Off Key tools.
  - Quick zone selectors (`All`, `WASD`, `Numbers`, `Modifiers`, `Alphas`).
  - Precision HSV Color Studio with 2D Saturation/Value plane, Hue bar, `#RRGGBB` HEX input, R/G/B inputs, and 16-swatch hardware palette.
- **Authentic Hardware Controls**
  - Exposes the K630's **5 discrete hardware brightness steps (`0..4`: Off, 25%, 50%, 75%, 100%)** and **5 discrete lighting speed steps (`0..4`: Slowest..Fastest)** without misleading 0–100% sliders.
  - Direction toggling (Left / Right) and dynamic Colorful mode switching.
- **Complete Preset Library**
  - **19 Official Redragon Presets** (`1..18, 20`) with exact names and firmware mode verification via `CMD 0x03`.
  - **40 Extended Presets** across Ambient, Dynamic, Gaming, Minimal, and Experimental categories.
  - Low-latency reactive typing effects responding to physical key strokes via low-level hooks.
- **Direct USB HID Communication (No Admin Rights Needed)**
  - Native Win32 `SetupAPI` + `hid.dll` + overlapped asynchronous `WriteFile`/`ReadFile` over vendor interface `UsagePage 0xFF1C / Usage 0x0092` (`VID_320F&PID_5000` and `VID_0C45&PID_5004`).
  - Automatic USB hotplug detection (`WM_DEVICECHANGE`) and graceful disconnect recovery.
  - Fully functional Simulation Mode when hardware is disconnected.
  - Leaves the official Redragon K630-RGB installation completely untouched.

---

## 🚀 Quick Download

Direct standalone single-file Windows executable:
👉 **[Download RedDragonCommandCenter.exe (v1.2.13)](https://github.com/thunderbolt66-wav/RedDragonCommandCenter/releases/tag/v1.2.13)**

*No installation required. Just run `RedDragonCommandCenter.exe` with your Redragon K630 keyboard plugged in.*

---

## 🛠️ Build from Source

### Prerequisites
- Windows 10 / Windows 11 (x64)
- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

```powershell
# Clone the repository
git clone https://github.com/thunderbolt66-wav/RedDragonCommandCenter.git
cd RedDragonCommandCenter

# Build Release
dotnet build RedDragonCommandCenter.sln -c Release

# Run automated tests
dotnet test tests/RedDragon.Tests/RedDragon.Tests.csproj

# Publish single-file executable
dotnet publish src/RedDragon.App/RedDragon.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

---

## 📄 License & Safety
Built for research, hardware interoperability, and personal customization. Safe, non-invasive USB HID communication with no firmware flashing or unauthorized writes.
