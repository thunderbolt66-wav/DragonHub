# Dragon Hub — Testing & Visual Quality Report

**Date:** 2026-11-30  
**Build Configuration:** `Release` (`.NET 9.0.321`, `net9.0-windows`, `0` warnings, `0` errors)

---

## 1. Automated Verification Suite (`tests/DragonHub.Tests`)

Executed against the Release build with both physical peripherals connected:

| Test Case | Result | Observed Evidence |
| :--- | :---: | :--- |
| `K630 packet framing (64B, ReportId 0x04)` | PASS | 64-byte Interrupt report, opcode `0x03`, length `0x2C` |
| `K630 16-bit LE checksum` | PASS | Sum of bytes `3..63` matches bytes `1..2` |
| `K630 supports VID 0x320F / PID 0x5000` | PASS | Verified |
| `EvoFox Blaze supports VID 0x30FA / PID 0x1440` | PASS | Verified |
| `EvoFox polling rate packet (1000 Hz)` | PASS | `07 0A 03 00 00 00 00 00` |
| `EvoFox LED mode packet (Neon)` | PASS | `07 11 07 00 00 00 00 00` |
| `EvoFox DPI config packet` | PASS | `07 09 02 60 ...` |
| `EvoFox probe response parser (4 KB EEPROM)` | PASS | Parsed `SensorId = 0x80`, `EepromSizeBytes = 4088` |
| `Storage isolated from RedDragonCommandCenter` | PASS | Path does not contain `RedDragonCommandCenter` |
| `Combined profile save/load` | PASS | Atomic JSON round-trip verified |
| `Combined profile duplicate` | PASS | Unique ID & name verified |
| `Live physical K630 detected and probed` | PASS | `Connected · FW 0105` |
| `Live physical EvoFox Blaze detected and probed` | PASS | `Connected · USB Gaming Mouse (EEPROM 4088B)` |

**Total:** `13 passed, 0 failed.`

---

## 2. Packaging, Installer & Branding Validation

- **Standalone Publish:** `Installer/payload/DragonHub.exe` (`win-x64`) built cleanly.
- **Installer (`Installer/Install-DragonHub.ps1`):** Installed to `%LocalAppData%\Programs\DragonHub\`, registered in Windows Uninstall registry (`HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DragonHub`), created Start Menu and Desktop shortcuts with `dragon-hub-icon.ico`.
- **Application Launch:** Verified `DragonHub.exe` launches cleanly (`ProcessRunning: True`) without XAML or runtime errors.
- **Logo & Visual Quality:** `dragon-hub-logo.svg`, `dragon-hub-logo.png` (512×512), `dragon-hub-icon-{16,32,48,64,128,256}.png`, `dragon-hub-icon.ico`, and `dragon-hub-splash.png` generated at 4× supersampling with crisp geometric edges and transparent backgrounds.

---

## 3. Items Requiring Interactive User Hardware Confirmation

- Live `HidD_SetFeature` writes to the EvoFox Blaze (`VID_30FA / PID_1440`) for DPI switching, polling rate changes, button remapping, and RGB mode changes were decoded from `Gaming Mouse 3.0.exe` and verified structurally, but were **not** written to the physical mouse during automated testing to avoid altering your active mouse configuration. Please test these interactively in Dragon Hub's **MOUSE** tab.
