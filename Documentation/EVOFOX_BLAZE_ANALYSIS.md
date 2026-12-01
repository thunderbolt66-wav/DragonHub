# Official EvoFox Blaze Gaming Mouse Software & Hardware Analysis

**Document Scope:** Phase 1 Technical Analysis for **Dragon Hub**  
**Date:** 2026-11-30  
**Inspection Method:** Start Menu `.lnk` shortcut resolution, installation directory & INI/resource inspection, PE import/disassembly analysis (`pefile` + `capstone`), and safe read-only Windows HID API probing (`SetupAPI` + `hid.dll` + `HidD_GetFeature`) against the live connected mouse. No firmware was modified and no arbitrary HID write commands were sent.

---

## 1. Official Software Identity & Locations

| Property | Observed Value |
| :--- | :--- |
| **Start Menu Shortcut** | `C:\ProgramData\Microsoft\Windows\Start Menu\Programs\(Default)\EvoFox Blaze Gaming Mouse.lnk` |
| **Resolved Executable** | `C:\Program Files (x86)\EvoFox Blaze Gaming Mouse\Gaming Mouse 3.0.exe` |
| **Installation Directory** | `C:\Program Files (x86)\EvoFox Blaze Gaming Mouse\` |
| **Installer AppId (`setup.ini`)** | `08DD3D1F-5724-4EE5-A917-C54A63F07ADE` |
| **Uninstaller** | `C:\Program Files (x86)\EvoFox Blaze Gaming Mouse\unins000.exe` (Inno Setup) |
| **Executable Size & SHA-256** | `3,059,728` bytes (`9eec736ee629ff9d0684f787a270afe86d064fdcf23e7eb11f921dc7844eee55`) |
| **Architecture & Framework** | Win32 x86 (`PE32`), C++ MFC (`Gaming Mouse 3.0.exe`) with skin/INI-driven UI |
| **Configuration & Skins** | `skins\config\config.ini`, `skins\config\configReset.ini`, `skins\1_INI_EN\LanguageText.ini`, `skin_main.ini`, `skin_advance.ini`, `skin_color.ini`, `skin_mac.ini`, `skin_keyset.ini` |

---

## 2. Physical Hardware Identification (Live Probed)

Probing the connected USB composite mouse on this machine via Windows `SetupAPI` and `hid.dll`:

| Field | Value |
| :--- | :--- |
| **Vendor ID (VID)** | `0x30FA` (Instant Microelectronics) |
| **Product ID (PID)** | `0x1440` |
| **Device Version (`bcdDevice`)** | `0x0100` |
| **Manufacturer String** | `INSTANT` |
| **Product String** | `USB Gaming Mouse` |
| **Live `HidD_GetFeature(0x07)` Response** | `07 00 80 09 34 00 03 0B` |
| **Onboard EEPROM Size** | `0x0FF8` (4 KB; inferred from `byte[6] & 0x02 != 0` at `0x41a500`) |

### USB/HID Interfaces (`VID_30FA&PID_1440`)

| Interface / Collection | Usage Page | Usage | In / Out / Feature Bytes | Notes |
| :--- | :---: | :---: | :---: | :--- |
| `MI_00` | `0x0001` | `0x0002` (Mouse) | `7 / 0 / 0` | Standard HID mouse (`CreateFile` R/W blocked by Windows) |
| `MI_01&COL01` | `0x0001` | `0x0006` (Keyboard) | `8 / 0 / 0` | Macro/key emulation (`CreateFile` R/W blocked by Windows) |
| `MI_01&COL02` | `0x000C` | `0x0001` (Consumer) | `3 / 0 / 0` | Multimedia keys |
| `MI_01&COL03` | `0xFF00` | `0x0001` (Vendor) | `3 / 0 / 0` | Vendor input collection |
| **`MI_01&COL04`** | **`0xFF01`** | **`0x0001` (Vendor)** | **`0 / 0 / 8`** | **Control/Config HID Feature channel** — opens with `GENERIC_READ \| GENERIC_WRITE` |
| `MI_01&COL05` | `0x0001` | `0x0080` (System Ctrl) | `2 / 0 / 0` | System/power shortcuts |

---

## 3. Device Communication Protocol

`Gaming Mouse 3.0.exe` communicates exclusively with `MI_01&COL04` (`UsagePage = 0xFF01`, `Usage = 0x0001`) using **8-byte HID Feature Reports** (`ReportId = 0x07`) via `HidD_SetFeature` and `HidD_GetFeature`.

### Observed Command Opcodes (`buf[0] = 0x07, buf[1] = Opcode`)

| Opcode | Code Location | Purpose | Verified Structure |
| :---: | :--- | :--- | :--- |
| `0x09` | `0x42f3b0` | **DPI Configuration** | `buf[2] = (arg3<<7)\|(arg4<<6)\|arg5`, `buf[3] = (arg0<<4)\|(arg1<<3)\|arg2`, `buf[4] = arg6` |
| `0x0A` | `0x432200` | **USB Polling Rate** | `buf[2] = pollingRateIndex` (`USB_SPEED`: `0..3`), `buf[3..7] = 0` |
| `0x0B` | `0x42feb0` | **Macro / Extended Config** | `buf[2..3] = word0`, `buf[4..5] = word1` |
| `0x10` | `0x437b62` | **Button Mapping / Keyset** | Button assignment updates |
| `0x11` | `0x436370` | **RGB Lighting Mode** | `buf[2] = ledMode`, `buf[3..7] = 0` |
| `0x12` | `0x4326c1` | **RGB Lighting Color / Params** | Color/brightness/speed parameters |
| `0x13`..`0x17` | `0x432050`..`0x42f521` | **Auxiliary / Sensor / Fire Params** | Feature-specific 8-byte packets |
| `0x18` | `0x413910` / `0x413af0` | **Onboard EEPROM Read/Write** | `buf[2] = flags`, `buf[3] = param`, `buf[4..5] = addr16`, `buf[6..7] = data` |

---

## 4. Verified Features & Hardware Capabilities

### Physical Button Layout (`KeyNum=8` in `config.ini` & `skin_main.ini`)
1. **Button 1 (`K1`)**: Left Click (enforced: at least one button must remain Left Click)
2. **Button 2 (`K2`)**: Right Click
3. **Button 3 (`K3`)**: Middle Click (Scroll Wheel)
4. **Button 4 (`K4`)**: Forward (Side Upper)
5. **Button 5 (`K5`)**: Backward (Side Lower)
6. **Button 6 (`K6`)**: DPI +
7. **Button 7 (`K7`)**: DPI -
8. **Button 8 (`K8`)**: Rapid Fire / Sniper Button

### Supported Button Assignments (`LanguageText.ini [FUN_STRING]`)
- **Mouse Functions**: Left Click, Middle Click, Right Click, Backward, Forward, DPI Loop, DPI +, DPI -, Double Click, Rapid Fire, LED Loop, Fn function
- **Multimedia**: Browser, Media Player, Mail, Volume Up, Volume Down, Previous Track, Next Track, Mute, Play/Pause, Calculator
- **Shortcuts**: Copy, Paste, My Computer, Undo, Lock PC, Close Window, Select All, Search, Show Desktop, Mode Loop
- **Profile Switching**: Office, Game I, Game II, Media
- **Macros**: Custom macro assignment (up to 12 macro groups, Press/Release/Delay/XY/DPI/LED events, repeat modes: while held, toggle, fixed count)

### DPI & Performance (`skin_advance.ini` & `config.ini`)
- **6 Configurable DPI Stages** (`DPI_SET0..5`, each individually enable/disable via `DPI_EN0..5`, with per-stage RGB indicator color `DPI0..5_R/G/B` in 4-bit `0..15` channel scale).
- **Verified DPI Table in `Gaming Mouse 3.0.exe` (`0x204b7c`)**: `200, 400, 600, 800, 1000, 1200, 1600, 2000, 2400, 3200, 4000, 4800` (with sensor-indexed steps).
- **Polling Rate (`USB_SPEED0..3`)**: 4 discrete rates (`125 Hz`, `250 Hz`, `500 Hz`, `1000 Hz`).
- **Windows Pointer / Click Tuning**: Mouse Sensitivity (`1..11`), Scroll Speed (`1..11`), Double Click Speed (`0..300 ms`), Rapid Fire Interval (`FIRE_TIME`).

### RGB Backlight (`LanguageText.ini [UniqueName_LED]` & `skin_color.ini`)
- **16 Official Lighting Effects**:
  1. DPI Breathing Effect (`1`)
  2. Cycle Breathing Effect (`2`)
  3. Light On / Static (`3`)
  4. Flowing Water Effect (`4`)
  5. Mono Water Effect (`5`)
  6. Comet Streak (`6`)
  7. Neon (`7`)
  8. Ambilight (`8`)
  9. Flicker (`9`)
  10. Star Trek (`10`)
  11. Ripple (`11`)
  12. Enraptured (`12`)
  13. Button Response (`13`)
  14. LED Off (`14`)
  15. Single Breath (`15`)
  16. Cycle Color (`16`)
- **7-Color Cycle Palette** (`COL0..6` with individual enable toggles), **Brightness**, **Speed**, **Direction** (`Symmetry`, `Clockwise`, `Anti Clockwise`, `Two way`, `Overwrite`), and **Per-Button Reactive Enable** (`K1_REACT_EN..K8_REACT_EN`).

### Profiles
- **4 Profiles**: `Office` (`Config0`), `Game I` (`Config1`), `Game II` (`Config2`), `Media` (`Config3`), with Import/Export/Reset.

---

## 5. Unverified / Excluded Features
- **Lift-Off Distance (LOD)**: Not exposed in `skin_advance.ini` or `config.ini`; excluded from Dragon Hub UI.
- **Angle Snapping / Ripple Control**: Not exposed in `skin_advance.ini`; excluded from Dragon Hub UI.
- **Battery / Wireless Telemetry**: Wired USB mouse (`VID_30FA&PID_1440`); no battery telemetry exists.
- **Direct EEPROM Write Verification**: While `0x07 0x09`, `0x07 0x0A`, `0x07 0x11`, and `0x07 0x18` packet formats were decoded from `Gaming Mouse 3.0.exe`, live `HidD_SetFeature` writes must be tested against the physical mouse with user verification before claiming 100% live-write confirmation.
