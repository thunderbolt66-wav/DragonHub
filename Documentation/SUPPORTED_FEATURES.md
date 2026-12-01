# Dragon Hub — Supported Features Matrix

## 1. Redragon K630 RGB Mechanical Keyboard (`VID_320F / PID_5000`)

| Feature | Support Status | Notes |
| :--- | :--- | :--- |
| 61-Key ANSI Visual Layout | Supported | Interactive click, drag-paint, multi-select, zone select |
| Per-Key RGB Customization | Supported | HSV / RGB / HEX input, Undo/Redo, real-time preview |
| Official Hardware Lighting Modes | Supported (Runtime-Filtered) | Queries `CMD 0x03` (`1..11, 20` on live FW `1.05`) |
| Extended Software Lighting Effects | Supported | 30+ software animations streamed at configurable FPS |
| Brightness & Speed | Supported | 5 discrete hardware levels (`0..4`) |
| Direction & Colorful Toggle | Supported | Left/Right direction + Spectrum vs Solid color |
| USB Polling Rate | Supported | `125 / 250 / 500 / 1000 Hz` |
| Onboard Profile Slots | Supported | 3 hardware slots (`Profile 1..3`) |

---

## 2. EvoFox Blaze Gaming Mouse (`VID_30FA / PID_1440`)

| Feature | Support Status | Notes |
| :--- | :--- | :--- |
| 8-Button Interactive Visual Layout | Supported | Accurate physical layout (`K1..K8`) |
| 6-Stage DPI Control | Supported | `200..4800 DPI` steps, per-stage enable & indicator color |
| USB Polling Rate | Supported | `125 / 250 / 500 / 1000 Hz` |
| Button Remapping | Supported | Mouse, Multimedia, Shortcuts, Profile Switch, Macro (enforces `Left Click` safety) |
| RGB Lighting Studio | Supported | 16 official modes, brightness (`0..4`), speed (`0..4`), flow direction |
| Macro Manager | Supported | Create, edit steps, delete, assign to mouse buttons |
| Performance Tuning | Supported | Mouse sensitivity (`1..11`), scroll speed (`1..11`), double-click speed, rapid fire interval |
| Lift-Off Distance (LOD) / Angle Snapping | Not Supported | Excluded (not exposed by official EvoFox Blaze software/hardware) |

---

## 3. Unified Dragon Hub Features

- **Overview Dashboard**: Live connection status, VID/PID/FW, active modes, and one-click profile switcher.
- **Unified Profile Manager**: Combined, Keyboard-only, and Mouse-only profiles; create, rename, duplicate, delete, import/export JSON.
- **Isolated Storage**: `%LocalAppData%\DragonHub\` (never modifies `%LocalAppData%\RedDragonCommandCenter\`).
