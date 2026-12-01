using System;
using System.Collections.Generic;
using RedDragon.Core.Models;

namespace DragonHub.Core.Models
{
    public sealed class DpiStageConfig
    {
        public int StageIndex { get; set; }
        public bool Enabled { get; set; } = true;
        public int DpiValue { get; set; } = 800;
        public RgbColor IndicatorColor { get; set; } = new(217, 56, 58);

        public DpiStageConfig Clone() => new()
        {
            StageIndex = StageIndex,
            Enabled = Enabled,
            DpiValue = DpiValue,
            IndicatorColor = IndicatorColor
        };
    }

    public enum MouseButtonActionCategory
    {
        Mouse,
        Multimedia,
        Shortcut,
        ProfileSwitch,
        Macro,
        Disabled
    }

    public sealed class MouseButtonActionDefinition
    {
        public int Code { get; init; }
        public string Name { get; init; } = string.Empty;
        public MouseButtonActionCategory Category { get; init; }
        public override string ToString() => Name;
    }

    public sealed class MouseButtonAssignment
    {
        public int ButtonIndex { get; set; } // 1..8 (K1..K8)
        public string PhysicalLabel { get; set; } = string.Empty;
        public int ActionCode { get; set; }
        public string AssignedMacroId { get; set; } = string.Empty;
        public bool ReactiveLedEnabled { get; set; } = true;

        public MouseButtonAssignment Clone() => new()
        {
            ButtonIndex = ButtonIndex,
            PhysicalLabel = PhysicalLabel,
            ActionCode = ActionCode,
            AssignedMacroId = AssignedMacroId,
            ReactiveLedEnabled = ReactiveLedEnabled
        };
    }

    public sealed class MouseMacroStep
    {
        public string KeyName { get; set; } = "A";
        public ushort VirtualKey { get; set; }
        public bool IsKeyDown { get; set; } = true;
        public int DelayMs { get; set; } = 25;
    }

    public enum MacroRepeatMode
    {
        WhileHeld = 0,
        Toggle = 1,
        FixedCount = 2
    }

    public sealed class MouseMacroDefinition
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "New Macro";
        public MacroRepeatMode RepeatMode { get; set; } = MacroRepeatMode.FixedCount;
        public int RepeatCount { get; set; } = 1;
        public List<MouseMacroStep> Steps { get; set; } = new();
    }

    public sealed class EvoFoxLightingModeInfo
    {
        public byte ModeId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public override string ToString() => Name;
    }

    public sealed class EvoFoxConfiguration
    {
        public int ActiveProfileSlot { get; set; } = 0; // 0=Office, 1=Game I, 2=Game II, 3=Media
        public int ActiveDpiStage { get; set; } = 2; // 0..5
        public int PollingRateIndex { get; set; } = 3; // 0=125Hz, 1=250Hz, 2=500Hz, 3=1000Hz
        public int MouseSensitivity { get; set; } = 6; // 1..11
        public int ScrollSpeed { get; set; } = 3; // 1..11
        public int DoubleClickSpeedMs { get; set; } = 150; // 0..300ms
        public int RapidFireIntervalMs { get; set; } = 50;

        public byte LedModeId { get; set; } = 1; // 1..16
        public int LedBrightness { get; set; } = 4; // 0..4
        public int LedSpeed { get; set; } = 2; // 0..4
        public int LedDirection { get; set; } = 0; // 0=Symmetry, 1=Clockwise, 2=Anti-Clockwise, 3=Two-Way, 4=Overwrite
        public List<RgbColor> CycleColors { get; set; } = CreateDefaultCycleColors();
        public List<bool> CycleColorsEnabled { get; set; } = new() { true, true, true, true, true, true, true };

        public List<DpiStageConfig> DpiStages { get; set; } = CreateDefaultDpiStages();
        public List<MouseButtonAssignment> Buttons { get; set; } = CreateDefaultButtons();
        public List<MouseMacroDefinition> Macros { get; set; } = new();

        public static List<RgbColor> CreateDefaultCycleColors() => new()
        {
            new RgbColor(217, 56, 58),
            new RgbColor(255, 140, 30),
            new RgbColor(250, 204, 21),
            new RgbColor(63, 185, 80),
            new RgbColor(0, 210, 235),
            new RgbColor(59, 130, 246),
            new RgbColor(168, 85, 247)
        };

        public static List<DpiStageConfig> CreateDefaultDpiStages() => new()
        {
            new DpiStageConfig { StageIndex = 0, Enabled = true, DpiValue = 800, IndicatorColor = new(217, 56, 58) },
            new DpiStageConfig { StageIndex = 1, Enabled = true, DpiValue = 1200, IndicatorColor = new(63, 185, 80) },
            new DpiStageConfig { StageIndex = 2, Enabled = true, DpiValue = 1600, IndicatorColor = new(59, 130, 246) },
            new DpiStageConfig { StageIndex = 3, Enabled = true, DpiValue = 2400, IndicatorColor = new(250, 204, 21) },
            new DpiStageConfig { StageIndex = 4, Enabled = true, DpiValue = 3200, IndicatorColor = new(0, 210, 235) },
            new DpiStageConfig { StageIndex = 5, Enabled = true, DpiValue = 4800, IndicatorColor = new(168, 85, 247) },
        };

        public static List<MouseButtonAssignment> CreateDefaultButtons() => new()
        {
            new MouseButtonAssignment { ButtonIndex = 1, PhysicalLabel = "Left Click", ActionCode = 1 },
            new MouseButtonAssignment { ButtonIndex = 2, PhysicalLabel = "Right Click", ActionCode = 3 },
            new MouseButtonAssignment { ButtonIndex = 3, PhysicalLabel = "Middle Click", ActionCode = 2 },
            new MouseButtonAssignment { ButtonIndex = 4, PhysicalLabel = "Forward (Side Upper)", ActionCode = 5 },
            new MouseButtonAssignment { ButtonIndex = 5, PhysicalLabel = "Backward (Side Lower)", ActionCode = 4 },
            new MouseButtonAssignment { ButtonIndex = 6, PhysicalLabel = "DPI +", ActionCode = 16 },
            new MouseButtonAssignment { ButtonIndex = 7, PhysicalLabel = "DPI -", ActionCode = 17 },
            new MouseButtonAssignment { ButtonIndex = 8, PhysicalLabel = "Rapid Fire", ActionCode = 14 },
        };

        public EvoFoxConfiguration Clone()
        {
            var clone = new EvoFoxConfiguration
            {
                ActiveProfileSlot = ActiveProfileSlot,
                ActiveDpiStage = ActiveDpiStage,
                PollingRateIndex = PollingRateIndex,
                MouseSensitivity = MouseSensitivity,
                ScrollSpeed = ScrollSpeed,
                DoubleClickSpeedMs = DoubleClickSpeedMs,
                RapidFireIntervalMs = RapidFireIntervalMs,
                LedModeId = LedModeId,
                LedBrightness = LedBrightness,
                LedSpeed = LedSpeed,
                LedDirection = LedDirection,
                CycleColors = new List<RgbColor>(CycleColors),
                CycleColorsEnabled = new List<bool>(CycleColorsEnabled),
                DpiStages = new List<DpiStageConfig>(),
                Buttons = new List<MouseButtonAssignment>(),
                Macros = new List<MouseMacroDefinition>(Macros)
            };
            foreach (var d in DpiStages) clone.DpiStages.Add(d.Clone());
            foreach (var b in Buttons) clone.Buttons.Add(b.Clone());
            return clone;
        }
    }

    public static class EvoFoxCatalog
    {
        public static IReadOnlyList<int> SupportedDpiSteps { get; } = new[]
        {
            200, 400, 600, 800, 1000, 1200, 1600, 2000, 2400, 3200, 4000, 4800
        };

        public static IReadOnlyList<int> SupportedPollingRatesHz { get; } = new[] { 125, 250, 500, 1000 };

        public static IReadOnlyList<string> ProfileSlotNames { get; } = new[] { "Office", "Game I", "Game II", "Media" };

        public static IReadOnlyList<EvoFoxLightingModeInfo> LightingModes { get; } = new[]
        {
            new EvoFoxLightingModeInfo { ModeId = 1, Name = "DPI Breathing Effect", Description = "Pulses using the active DPI stage color." },
            new EvoFoxLightingModeInfo { ModeId = 2, Name = "Cycle Breathing Effect", Description = "Breathes smoothly through enabled cycle colors." },
            new EvoFoxLightingModeInfo { ModeId = 3, Name = "Light On", Description = "Static solid illumination." },
            new EvoFoxLightingModeInfo { ModeId = 4, Name = "Flowing Water Effect", Description = "Multi-color flowing stream along the mouse zones." },
            new EvoFoxLightingModeInfo { ModeId = 5, Name = "Mono Water Effect", Description = "Single-hue flowing stream." },
            new EvoFoxLightingModeInfo { ModeId = 6, Name = "Comet Streak", Description = "Trailing light pulse." },
            new EvoFoxLightingModeInfo { ModeId = 7, Name = "Neon", Description = "Continuous spectrum transition." },
            new EvoFoxLightingModeInfo { ModeId = 8, Name = "Ambilight", Description = "Smooth ambient spectrum sweep." },
            new EvoFoxLightingModeInfo { ModeId = 9, Name = "Flicker", Description = "Strobe pulse effect." },
            new EvoFoxLightingModeInfo { ModeId = 10, Name = "Star Trek", Description = "Travelling directional light burst." },
            new EvoFoxLightingModeInfo { ModeId = 11, Name = "Ripple", Description = "Wave ripple across mouse LEDs." },
            new EvoFoxLightingModeInfo { ModeId = 12, Name = "Enraptured", Description = "Dynamic alternating accent glow." },
            new EvoFoxLightingModeInfo { ModeId = 13, Name = "Button Response", Description = "Reactive flash on enabled mouse clicks." },
            new EvoFoxLightingModeInfo { ModeId = 14, Name = "LED Off", Description = "Disables mouse RGB illumination." },
            new EvoFoxLightingModeInfo { ModeId = 15, Name = "Single Breath", Description = "Single-color breathing cycle." },
            new EvoFoxLightingModeInfo { ModeId = 16, Name = "Cycle Color", Description = "Cycles through enabled palette colors." }
        };

        public static IReadOnlyList<MouseButtonActionDefinition> ButtonActions { get; } = new[]
        {
            new MouseButtonActionDefinition { Code = 1, Name = "Left Click", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 3, Name = "Right Click", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 2, Name = "Middle Click", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 5, Name = "Forward", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 4, Name = "Backward", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 6, Name = "DPI Loop", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 16, Name = "DPI +", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 17, Name = "DPI -", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 13, Name = "Double Click", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 14, Name = "Rapid Fire", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 15, Name = "LED Loop", Category = MouseButtonActionCategory.Mouse },
            new MouseButtonActionDefinition { Code = 26, Name = "Volume Up", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 27, Name = "Volume Down", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 30, Name = "Mute", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 31, Name = "Play / Pause", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 28, Name = "Previous Track", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 29, Name = "Next Track", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 23, Name = "Browser", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 24, Name = "Media Player", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 32, Name = "Calculator", Category = MouseButtonActionCategory.Multimedia },
            new MouseButtonActionDefinition { Code = 33, Name = "Copy (Ctrl+C)", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 34, Name = "Paste (Ctrl+V)", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 36, Name = "Undo (Ctrl+Z)", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 39, Name = "Select All (Ctrl+A)", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 12, Name = "Show Desktop", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 37, Name = "Lock PC", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 38, Name = "Close Window", Category = MouseButtonActionCategory.Shortcut },
            new MouseButtonActionDefinition { Code = 19, Name = "Profile: Office", Category = MouseButtonActionCategory.ProfileSwitch },
            new MouseButtonActionDefinition { Code = 20, Name = "Profile: Game I", Category = MouseButtonActionCategory.ProfileSwitch },
            new MouseButtonActionDefinition { Code = 21, Name = "Profile: Game II", Category = MouseButtonActionCategory.ProfileSwitch },
            new MouseButtonActionDefinition { Code = 22, Name = "Profile: Media", Category = MouseButtonActionCategory.ProfileSwitch },
            new MouseButtonActionDefinition { Code = 9, Name = "Assigned Macro", Category = MouseButtonActionCategory.Macro },
            new MouseButtonActionDefinition { Code = 0, Name = "Disabled", Category = MouseButtonActionCategory.Disabled }
        };
    }
}
