# Official Redragon K630-RGB Software & Hardware Analysis

**Document Scope:** Phase 1 Technical Analysis for **Red Dragon Command Center**  
**Date:** 2026-11-30  
**Inspection Method:** Shortcut resolution, filesystem/resource/INI inspection, x86 PE disassembly (`pefile` + `capstone`), and safe read-only Windows HID API probing (`SetupAPI` + `hid.dll` + `WriteFile`/`ReadFile`) against the live connected keyboard. No firmware was modified and no proprietary code or assets were copied.

---

## 1. Official Software Identity & Locations

| Property | Observed Value |
| :--- | :--- |
| **Start Menu Shortcut** | `C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Redragon K630-RGB\Redragon K630-RGB.lnk` |
| **Resolved Executable** | `C:\Program Files (x86)\Redragon K630-RGB\Redragon K630-RGB.exe` |
| **Installation Directory** | `C:\Program Files (x86)\Redragon K630-RGB\` |
| **File / Product Version** | FileVersionRaw `1.1.0.0` (`FileVersion`: `1, 0, 0, 0`), `Lang0409.ini` reports `Redragon K630-RGB gaming Keyboard V1.0`, `Copyright (C) 2021` |
| **Build Timestamp** | `2021-06-02 10:18:36` (PE size: `4,018,688` bytes) |
| **Architecture & Framework** | Win32 x86 (`0x014C`, PE32), C++ MFC (`CFwCustomApp`, `CFwCustomDlg`, `FwCustom_DlgComposite`, `CFwCustom_DlgKey`, `CFwCustom_DlgMacro`, `CFwCustom_DlgProfile`, `CFwCustom_DlgUpdate`) + GDI+ |
| **Internal PDB Path** | `K630 8503-F US UK\CODE\Output\FwCustom.pdb` |
| **Execution Privileges** | Embedded `RT_MANIFEST` specifies `requestedExecutionLevel level="requireAdministrator"` (non-elevated `ShellExecute`/`Start-Process` fails without UAC elevation) |
| **User Data Directory** | `C:\Users\ojasp\AppData\Local\Redragon_K630RGB\` |

### Installed Files & Local Data Structure
- **`Redragon K630-RGB.exe`**: Main MFC desktop application. Imports `SETUPAPI.dll`, `HID.DLL`, and `KERNEL32.dll` (`CreateFileW`, `ReadFile`, `WriteFile`).
- **`HidServ.dll`** (`36,352` bytes, x86): Exports `RequestGetFeature`, `RequestSetFeature`, `RequestStatusSetFeature`. Not statically imported by `Redragon K630-RGB.exe` (bundled OEM SDK helper).
- **`Lang0409.ini`** (`20,850` bytes) & **`Skins\language.ini`** (`19,884` bytes): Localization strings including `[MODE]` lighting preset names (`1..18, 20`).
- **`Skins\Main.ini`** (`10,928` bytes, UTF-16LE): Defines the 61-key layout coordinates (`KEY_001`..`KEY_0DD`, `KEY_FN`), UI control rects, and `[Mode]` labels.
- **`Skins\Composite.ini`** (`3,238` bytes): Macro/Key/Media assignment dialog layout.
- **`Skins\peizhi.ini`** (`128` bytes binary): Stores the 3 onboard profile lighting blocks (`3 * 42 = 126` bytes + 2 trailing bytes).
- **`Skins\UserDengColor_0.userd`..`3.userd`** & **`AppData\Local\Redragon_K630RGB\UserDengColor_0.userd`..`2.userd`**: Plain-text INI files storing per-key RGB configurations across 10 slots (`[Mode0]`..`[Mode9]`, named `FPS`, `CUSTOMIZE1`..`CUSTOMIZE9`) with `0..132` matrix indices (`idx = R, G, B, flag`).
- **`AppData\Local\Redragon_K630RGB\$Profile0`** (`65,344` bytes binary): Binary profile dump (header `FD 20 00`, `KH 20 00`, keymap/macro storage).
- **`AppData\Local\Redragon_K630RGB\wskb.ini`**: Stores `[KEYCOLOR] DengCheck=1`.

---

## 2. Physical Hardware Identification (Live Probed)

Probing the connected USB composite keyboard on this machine via Windows `SetupAPI` and `hid.dll`:

| Field | Value |
| :--- | :--- |
| **Vendor ID (VID)** | `0x320F` (Evision / Sonix USB controller) |
| **Product ID (PID)** | `0x5000` |
| **Device Version (`bcdDevice`)** | `0x0105` (Firmware `1.05`) |
| **Manufacturer String** | `Evision` |
| **Product String** | `RGB Keyboard` |
| **Supported Alternate VID/PID in Software** | `VID 0x0C45 / PID 0x5004` (older Sonix/Microdia K630 revision also checked in `Redragon K630-RGB.exe` at `0x436CBB`) |

### USB/HID Interfaces (`VID_320F&PID_5000`)

| Interface / Collection | Usage Page | Usage | In / Out / Feature Bytes | Notes |
| :--- | :---: | :---: | :---: | :--- |
| `MI_00` | `0x0001` | `0x0006` (Keyboard) | `9 / 2 / 65` | Standard boot/HID keyboard (`CreateFile` with R/W blocked by Windows with `ERROR_ACCESS_DENIED = 5`) |
| `MI_01&COL01` | `0x0001` | `0x0006` (Keyboard) | `16 / 0 / 0` | NKRO keyboard input (`ERROR_ACCESS_DENIED = 5` for R/W) |
| `MI_01&COL02` | `0x0001` | `0x0080` (System Ctrl) | `2 / 0 / 0` | Power/sleep keys |
| `MI_01&COL03` | `0x000C` | `0x0001` (Consumer) | `3 / 0 / 0` | Multimedia keys |
| **`MI_01&COL04`** | **`0xFF1C`** | **`0x0092` (Vendor)** | **`64 / 64 / 0`** | **Control/RGB HID channel** — opens cleanly with `GENERIC_READ \| GENERIC_WRITE` (`0xC0000000`) **without administrator privileges** |
| `MI_01&COL05` | `0x0001` | `0x0002` (Mouse) | `8 / 0 / 0` | Mouse/macro emulation (`ERROR_ACCESS_DENIED = 5`) |

---

## 3. Device Communication Protocol

`Redragon K630-RGB.exe` communicates exclusively over the **64-byte Interrupt OUT / IN** vendor interface (`UsagePage = 0xFF1C`, `Usage = 0x0092`) using `CreateFileW`, `WriteFile`, and `ReadFile` (overlapped I/O, up to 3 retries on read timeout).

### Packet Framing (64 Bytes)
Every request and response is a fixed **64-byte** HID report:

| Byte Offset | Size | Field | Description |
| :---: | :---: | :--- | :--- |
| `0` | 1 | `ReportId` | Always `0x04` |
| `1..2` | 2 | `Checksum` | 16-bit unsigned little-endian sum of bytes `3..63` (`sum(pkt[3:64]) & 0xFFFF`) |
| `3` | 1 | `Command` | Command opcode (`0x01`..`0x11`) |
| `4` | 1 | `Length` | Payload length in bytes (max `0x38` = 56 bytes for generic blocks, `0x36` = 54 bytes for RGB triplets) |
| `5..6` | 2 | `Offset` | 16-bit little-endian byte offset |
| `7` | 1 | `Reserved / Status` | `0x00` in requests; in responses: `0xFF` -> error `-102`, `0xFE` -> error `-103`, else success |
| `8..63` | 56 | `Payload` | Command payload (zero-padded to byte 63) |

### Observed Command Opcodes

| Opcode | Direction | Purpose | Verified Behaviour |
| :---: | :--- | :--- | :--- |
| `0x01` | Host -> Kbd | **Begin Transaction** | Sent before any read/write sequence (`len=0, off=0`). Live response echoes `04 01 00 01 ...`. |
| `0x02` | Host -> Kbd | **End / Commit Transaction** | Sent after completing a read/write batch (`len=0, off=0`). |
| `0x03` | Kbd -> Host | **Read Device Info / Capabilities** | `len=0x2C` (44 bytes). Live K630 returned: `55 AA FF 02 0F 32 00 50 05 01 00 50 00 00 00 00 [01 02 03 04 05 06 07 08 09 0A 0B 14] ...` (`55 AA` magic, VID `0x320F`, PID `0x5000`, FW `0x0105`, and **supported firmware lighting mode IDs** at response bytes `16..47`!). |
| `0x04` | Host -> Kbd | **Write Device Info / Block** | `len=0x2C` (44 bytes). |
| `0x05` | Kbd -> Host | **Read Lighting Profile Config** | Reads `0x2A` (42) bytes per profile (`offset = profile * 0x2A`, profiles `0..2`). Live K630 P0 returned: `14 00 01 FF FF 96 96 9A 08 ...`. |
| `0x06` | Host -> Kbd | **Write Lighting Profile Config** | Writes 1..N bytes at `offset = profile * 0x2A + field_offset`. |
| `0x07` / `0x08` | R / W | **Keymap / Macro Data** | Chunked (`0x38` bytes per packet) profile key-remapping / macro memory. |
| `0x09` / `0x0A` | R / W | **Extended Profile / Macro Data** | Chunked (`0x38` bytes per packet) secondary profile/macro memory. |
| `0x0B`..`0x0F` | Ctrl / R | **Reset / Auxiliary Commands** | Factory reset and auxiliary block reads. |
| `0x10` | Kbd -> Host | **Read Per-Key RGB Buffer** | Reads `0x36` (54 bytes = 18 LEDs) per packet at `offset = (profile << 9) + led_idx * 3`. Confirmed live against physical K630. |
| `0x11` | Host -> Kbd | **Write Per-Key RGB Buffer** | Writes `0x03` (single key) or up to `0x36` (18 LEDs) RGB triplets `[R, G, B]` at `offset = (profile << 9) + led_idx * 3`. |

### 42-Byte Lighting Profile Layout (`CMD 0x05 / 0x06`, Stride `0x2A` per Profile)

| Offset | Size | Field | Observed Values / Range |
| :---: | :---: | :--- | :--- |
| `+0x00` | 1 | `LightingMode` | Active mode ID (`1..18, 20`; live firmware supports `1..11, 20`) |
| `+0x01` | 1 | `Brightness` | **5 discrete levels: `0..4`** (`0` = Off/Min, `4` = Max) |
| `+0x02` | 1 | `Speed` | **5 discrete levels: `0..4` (inverted)**: `0` = Fastest, `4` = Slowest (`hw_speed = 4 - ui_slider_pos`) |
| `+0x03` | 1 | `Direction` | `0x00` (Right / Outward) or `0xFF` (Left / Inward) |
| `+0x04` | 1 | `ColorfulFlag` | `0x00` = Solid custom color; `0x01` / `0xFF` = Colorful / Spectrum |
| `+0x05..+0x07` | 3 | `PrimaryColorRGB` | `[R, G, B]` (`0..255` each) |
| `+0x08` | 1 | `AuxParam` | `0x08` observed in all 3 default profiles |
| `+0x0F` | 1 | `UsbReportRate` | `0` = 125 Hz, `1` = 250 Hz, `2` = 500 Hz, `3` = 1000 Hz |
| `+0x11` | 1 | `CustomSlotIndex` | User per-key slot index (`0..9`) |
| `+0x12` | 1 | `RippleSubmode` | `0` / `1` |
| `+0x13` | 1 | `TriggerSubmode` | `0` / `1` (`0xFF` observed on P0) |
| `+0x18` | 1 | `WinLockOrLedToggle` | `0` / `1` |
| `+0x19..+0x1B` | 3 | `SecondaryColorRGB` | `[R, G, B]` |
| `+0x1C` | 1 | `SecondaryFlag` | `0` / `1` |

---

## 4. Supported Lighting Effects & Official Presets

### Crucial Firmware Discovery
`Lang0409.ini` (`[MODE]`) and `Main.ini` (`[Mode]`) define strings for **19 preset IDs** (`1..18`, skipping `19`, plus `20`). However, `Redragon K630-RGB.exe` (`0x426760`) **does not blindly populate all 19 modes** — it populates the dropdown dynamically using the supported mode IDs returned by the keyboard in `CMD 03` bytes `16..47`.

On this physical K630 (`VID_320F`, `PID_5000`, `FW 0105`), `CMD 03` returns **12 hardware-supported mode IDs**:
`[1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 20]`

| Mode ID | Official Name (`Lang0409.ini`) | Firmware `0105` Support (`CMD 03`) | Brightness (`0..4`) | Speed (`0..4`) | Color / Colorful | Direction | Per-Key RGB |
| :---: | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| `1` | **Go with the stream** | **Yes (Hardware)** | Yes | Yes | Colorful / Preset | No | No |
| `2` | **Clouds fly** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes (L/R) | No |
| `3` | **Winding paths** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes (L/R) | No |
| `4` | **The trial of light** | **Yes (Hardware)** | Yes | Yes | Preset | No | No |
| `5` | **Breathing** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes | No |
| `6` | **Normally on** | **Yes (Hardware)** | Yes | No | Color | No | No |
| `7` | **Pass without trace** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes | No |
| `8` | **Ripple graff** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes | No |
| `9` | **Fast run without trace** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes | No |
| `10` | **Snow winter jasmine** | **Yes (Hardware)** | Yes | Yes | Color + Colorful | Yes | No |
| `11` | **Flowers blooming** | **Yes (Hardware)** | Yes | Yes | Preset | No | No |
| `12` | *Swift action* | Not in `FW 0105` `CMD 03` | Yes | Yes | — | Yes | No |
| `13` | *Hurricane* | Not in `FW 0105` `CMD 03` | Yes | Yes | Color + Colorful | Yes | No |
| `14` | *Accumulate* | Not in `FW 0105` `CMD 03` | Yes | Yes | Color + Colorful | Yes | No |
| `15` | *Digital Times* | Not in `FW 0105` `CMD 03` | Yes | Yes | Color + Colorful | Yes | No |
| `16` | *Both ways* | Not in `FW 0105` `CMD 03` | Yes | No | — | No | No |
| `17` | *Surmount* | Not in `FW 0105` `CMD 03` | Yes | No | — | No | No |
| `18` | *Fast and the Furious* | Not in `FW 0105` `CMD 03` | Yes | No | — | Yes | No |
| `20` | **Coastal** *(Per-Key Custom Mode)* | **Yes (Hardware)** | Yes | No | Per-Key RGB (`CMD 0x11`) | No | **Yes** |

> **Important Note on Mode `20` ("Coastal"):** In `Lang0409.ini`, ID `20` (`0x14`) is labeled `Coastal`, but in `Redragon K630-RGB.exe` (`0x41e9b4` -> `0x418930` and `0x4192a0`), mode `0x14` is the **User Per-Key Custom Lighting Mode** that renders the per-key RGB matrix stored via `CMD 0x11` (`UserDengColor`). Live `CMD 05` and `CMD 10` reads from the physical K630 confirmed the keyboard was in Mode `0x14` displaying the exact `UserDengColor_0.userd` per-key colors.

---

## 5. Per-Key RGB Mapping (61-Key Matrix)

The K630 firmware uses a **6-row x 21-column (`126`-slot)** LED matrix (`led_idx` `0..125`, 3 bytes `[R, G, B]` per LED = `378` bytes per profile, stored at `(profile << 9) + led_idx * 3`). Unused matrix slots are ignored by the hardware.

The exact 61 physical K630 keys extracted from `Skins\Main.ini` + `Redragon K630-RGB.exe` (`0x655838` / `0x655550` / `0x650c48` / `0x42a09e`) and verified against live `CMD 10` hardware dump:

- **Row 1 (14 keys, `led_idx` 21..34):** `Esc`(21), `1`(22), `2`(23), `3`(24), `4`(25), `5`(26), `6`(27), `7`(28), `8`(29), `9`(30), `0`(31), `-`(32), `=`(33), `BackSpace`(34)
- **Row 2 (14 keys, `led_idx` 42..55):** `Tab`(42), `Q`(43), `W`(44), `E`(45), `R`(46), `T`(47), `Y`(48), `U`(49), `I`(50), `O`(51), `P`(52), `[`(53), `]`(54), `\`(55)
- **Row 3 (13 keys, `led_idx` 63..74, 76):** `CapsLock`(63), `A`(64), `S`(65), `D`(66), `F`(67), `G`(68), `H`(69), `J`(70), `K`(71), `L`(72), `;`(73), `'`(74), `Enter`(76)
- **Row 4 (12 keys, `led_idx` 84, 86..95, 97):** `LShift`(84), `Z`(86), `X`(87), `C`(88), `V`(89), `B`(90), `N`(91), `M`(92), `,`(93), `.`(94), `/`(95), `RShift`(97)
- **Row 5 (8 keys, `led_idx` 105..107, 111, 115..118):** `LCtrl`(105), `Win`(106), `LAlt`(107), `Space`(111), `RAlt`(115), `Fn`(116), `App`(117), `RCtrl`(118)

Total: `14 + 14 + 13 + 12 + 8 = 61` keys.

---

## 6. Brightness, Speed & Other Features

- **Brightness Control:** Hardware supports **5 discrete levels (`0..4`)** written to profile byte `+0x01`. It is **not** a 0–100% continuous scale (`0` = LEDs off, `1` = 25%, `2` = 50%, `3` = 75%, `4` = 100%).
- **Speed Control:** Hardware supports **5 discrete levels (`0..4`)** written to profile byte `+0x02`, inverted relative to UI speed (`0` = Fastest, `1` = Fast, `2` = Normal, `3` = Slow, `4` = Slowest). Only active on animated hardware modes (disabled on `Normally on` and `Coastal`/Per-Key).
- **Profiles:** 3 onboard hardware profiles (`Profile1`, `Profile2`, `Profile3`, offsets `0x00`, `0x2A`, `0x54` in config space and `0x000`, `0x200`, `0x400` in RGB space).
- **USB Report Rate:** 4 selectable polling rates (`125 / 250 / 500 / 1000 Hz`, values `0..3` at byte `+0x0F`).
- **Key Remapping, Macros, Magic FN:** `Redragon K630-RGB.exe` also includes modal sub-dialogs for single-key remapping, macro recording, multimedia bindings, and Magic FN toggles via `CMD 0x07..0x0A` (out of primary RGB scope, though hardware profile preservation ensures we never overwrite keymap/macro memory).

---

## 7. Confirmed Hardware Limitations

1. **Discrete 5-step Brightness & Speed:** The K630 MCU accepts integer steps `0..4` for brightness and `0..4` for speed — finer steps do not exist in hardware.
2. **Firmware Mode Subset (`FW 0105`):** Only modes `1..11` and `20` are reported in `CMD 03` on this unit; modes `12..18` present in `Lang0409.ini` are for other firmware revisions and are not natively executed by `FW 0105`.
3. **Single-color vs Multi-color Hardware Presets:** Several hardware presets (`1`, `4`, `11`) ignore custom single colors; `6` (`Normally on`) has no speed; `20` (`Coastal`/Per-Key) has no speed or direction.
4. **Software-Driven Effects Bandwidth:** Real-time software animations require switching the keyboard to Mode `0x14` (`Coastal`/Per-Key) and sending `CMD 0x11` RGB frames. Updating all 61 keys spans ~5 packets (at `0x36` = 18 LEDs per packet across contiguous ranges, or 7–8 packets if keeping row-contiguous spans) + `CMD 0x01`/`0x02`, so software-driven frame rates must be capped conservatively (e.g., 15–20 FPS with dirty-span diffing) and clearly marked as **Software-Driven (requires app running)**.
5. **No Hardware Readback of Active Live Animation Frame:** `CMD 0x10` reads the static per-key buffer, not the real-time computed animation frame of modes `1..11`.
6. **Non-Admin Access Works on Vendor Collection:** Although the official software demands `requireAdministrator` via UAC manifest, Windows allows standard-user read/write access directly to `MI_01&COL04` (`UsagePage=0xFF1C, Usage=0x0092`).

---

## 8. Recommended Implementation Architecture

- **Technology Stack:** **C# / WPF (.NET 8.0 Windows Desktop)** — native Windows visual fidelity, hardware-accelerated UI, PerMonitorV2 DPI support, native Win32 `DwmSetWindowAttribute` dark titlebar, P/Invoke direct `hid.dll` / `setupapi.dll` / `kernel32.dll` I/O (`WriteFile`/`ReadFile`) with zero third-party native DLL fragility, plus `WM_DEVICECHANGE` USB hotplug detection.
- **Note on Build Environment:** `.NET 8.0` and `.NET 10.0` WindowsDesktop runtimes are already installed on this machine; installing the `.NET 8 SDK` (`winget` / `dotnet-install`) or publishing self-contained/framework-dependent produces a clean standalone Windows `.exe`.
- **Modular Separation:**
  - `RedDragon.Hardware`: HID enumeration (`0x320F:0x5000` & `0x0C45:0x5004`, `0xFF1C:0x0092`), packet framing/checksums, `K630ProtocolClient`, thread-safe command queue, disconnect/reconnect monitor, and an explicit **Simulation Device** fallback when disconnected/unavailable.
  - `RedDragon.Core`: 61-key K630 layout model (geometry + `led_idx` mapping), hardware vs. software preset definitions, custom preset/profile JSON persistence (`%LocalAppData%\RedDragonCommandCenter\`), software animation engine (`DispatcherTimer`/background loop writing dirty LED spans), undo/redo command stack.
  - `RedDragon.App` (WPF): Deep-graphite/charcoal custom theme (`#0F1114` / `#16191E` / `#1D2128`, restrained Redragon crimson `#D9383A` accent), 4 focused views (**Lighting Studio**, **Presets**, **Profiles**, **Device & Settings**), interactive 61-key canvas with click/drag/marquee/shift/ctrl multi-selection and live RGB glow preview.
