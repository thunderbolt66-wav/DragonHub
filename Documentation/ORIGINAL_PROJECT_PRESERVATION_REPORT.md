# Original Project Preservation Report

**Upstream Reference Repository:** `https://github.com/thunderbolt66-wav/RedDragonCommandCenter.git`  
**Default Branch:** `main`  
**Inspected Source Commit:** `99ead363008850d186116eb1b96359b76fe68567`  
**Isolated Working Copy:** `C:\Users\ojasp\.gemini\antigravity\scratch\DragonHub`

---

## 1. Repository & Remote Protection

- Cloned into a completely separate directory (`DragonHub`).
- Renamed `origin` remote to `upstream-readonly`.
- Disabled push URL (`git remote set-url --push upstream-readonly DISABLED_READ_ONLY`) so no commits or branch updates can ever be pushed to `RedDragonCommandCenter`.
- No files, branches, tags, or settings in the original GitHub repository were modified.

---

## 2. Application & Storage Isolation

| Aspect | Red Dragon Command Center (Original) | Dragon Hub (New) |
| :--- | :--- | :--- |
| **Solution** | `RedDragonCommandCenter.sln` | `DragonHub.sln` |
| **Assembly Name** | `RedDragonCommandCenter` | `DragonHub` |
| **Application Title** | `Red Dragon Command Center` | `Dragon Hub` |
| **Publisher** | Original Author | `Dragon Hub Project` |
| **Storage Path** | `%LocalAppData%\RedDragonCommandCenter\` | `%LocalAppData%\DragonHub\` |
| **Executable Icon** | `src/RedDragon.App/Assets/app.ico` | `Assets/Branding/dragon-hub-icon.ico` |

---

## 3. Original Source File SHA-256 Baseline (Commit `99ead36`)

- `RedDragonCommandCenter.sln`: `6B0924B7C955813B8426DE4E670A7CFC9118C30E8BEC9F99FB33297705182CDE`
- `OFFICIAL_SOFTWARE_ANALYSIS.md`: `C1F12E15BB998C502BB5EC743DB37D08E19FAA1FDF9FE98D5AB5C2517BE07636`
- `src/RedDragon.Hardware/K630Protocol.cs`: `1132EFDB69FC7B363639DF30356C6D0027021EEA2F5D79A16DAE88875C9DB357`
- `src/RedDragon.Hardware/RealK630DeviceService.cs`: `98495C200D1DBE80998EC7A544213D0E242E66772628FCF97423B5030298026E`
- `src/RedDragon.Hardware/DeviceCoordinator.cs`: `B250D14259A22B1C7AF1731339A9681A664392EB276BBAA2A46B01EC3AC3545D`
- `src/RedDragon.Core/Services/SoftwareEffectEngine.cs`: `2C61A1486CCD3DEE0DA9948964200AE0F3EDE89667CE6DDADA027AF0F5EFE03E`
- `src/RedDragon.App/Controls/KeyboardCanvasControl.cs`: `EAA68124563F8B6162DA1DCF6C69FBCBC01DD8A761BA2FD9CC1399CE1A0F3943`

All `src/RedDragon.*` files in the isolated copy remain intact alongside the new `src/DragonHub.*` projects, and the upstream repository remains completely untouched.
