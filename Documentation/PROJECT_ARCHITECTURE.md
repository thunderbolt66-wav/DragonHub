# Dragon Hub — Project Architecture

**Product:** Dragon Hub (`DragonHub`)  
**Tagline:** One Hub. Every Peripheral. Complete Control.  
**Framework:** C# / WPF / .NET 9 (`net9.0-windows`)

---

## 1. Solution Structure (`DragonHub.sln`)

| Project | Responsibility |
| :--- | :--- |
| `src/DragonHub.Core` | Unified peripheral interfaces (`IPeripheralDevice`, `IPeripheralDeviceAdapter`, `IDeviceDiscoveryService`, `IDeviceCapabilityService`, `IProfileManagementService`), K630 lighting/layout/effect models (`SoftwareEffectEngine`, `UndoRedoManager`), EvoFox Blaze models (`EvoFoxConfiguration`, `DpiStageConfig`, `MouseButtonAssignment`, `MouseMacroDefinition`), and `CombinedProfileData`. |
| `src/DragonHub.Hardware` | Shared Win32 HID P/Invoke layer (`HidNative`: `SetupAPI`, `hid.dll`, `CreateFile`, `ReadFile`, `WriteFile`, `HidD_GetFeature`, `HidD_SetFeature`, `HidD_GetAttributes`, `HidP_GetCaps`). |
| `src/DragonHub.Hardware.Redragon` | Isolated Redragon K630 protocol (`K630Protocol`: 64-byte Interrupt OUT/IN, Report ID `0x04`, `UsagePage 0xFF1C / Usage 0x0092`), `RealK630DeviceService`, `SimulatedK630DeviceService`, `DeviceCoordinator`, and `K630DeviceAdapter`. |
| `src/DragonHub.Hardware.EvoFox` | Isolated EvoFox Blaze protocol (`EvoFoxBlazeProtocol`: 8-byte HID Feature Reports, Report ID `0x07`, `UsagePage 0xFF01 / Usage 0x0001`), `RealEvoFoxDeviceService`, and `EvoFoxBlazeDeviceAdapter`. |
| `src/DragonHub.Profiles` | `ProfileManagementService`: Atomic JSON persistence in `%LocalAppData%\DragonHub` (completely isolated from `%LocalAppData%\RedDragonCommandCenter`), supporting Combined, Keyboard-only, and Mouse-only profiles, import/export, rename, duplicate, and reset. |
| `src/DragonHub.App` | Native WPF desktop shell (`AssemblyName=DragonHub`, `ApplicationTitle=Dragon Hub`, `ApplicationIcon=Assets\dragon-hub-icon.ico`) with Overview, Keyboard, Mouse, Profiles, and Settings views, plus `KeyboardCanvasControl`, `MouseCanvasControl`, and `HsvColorPicker`. |
| `tests/DragonHub.Tests` | Automated protocol, storage isolation, and live-hardware discovery verification suite. |

---

## 2. Hardware Adapter Isolation

- **K630** uses 64-byte Interrupt OUT/IN reports (`ReportId = 0x04`) with a 16-bit LE checksum over `MI_01&COL04` (`VID_320F / PID_5000` or `VID_0C45 / PID_5004`).
- **EvoFox Blaze** uses 8-byte HID Feature Reports (`ReportId = 0x07`) via `HidD_SetFeature` / `HidD_GetFeature` over `MI_01&COL04` (`VID_30FA / PID_1440`, `INSTANT` controller).
- Neither adapter shares packet builders or report parsers; both implement `IPeripheralDeviceAdapter` so the unified UI and `ProfileManagementService` can control them independently or simultaneously.
