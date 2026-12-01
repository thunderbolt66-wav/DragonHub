using System;
using System.Collections.Generic;
using System.Linq;

namespace RedDragon.Core.Models
{
    public enum EffectExecutionMode
    {
        Hardware,
        Software
    }

    public enum PresetCategory
    {
        Official,
        Ambient,
        Dynamic,
        Gaming,
        Minimal,
        Experimental,
        Custom
    }

    public enum SoftwareAnimationKind
    {
        None = 0,
        StaticPerKey,
        Aurora,
        OceanWaves,
        NorthernLights,
        Breathing,
        SoftGlow,
        Sunset,
        Midnight,
        Ember,
        IceBlue,
        RainbowWave,
        SpectrumCycle,
        ColorFlow,
        ColorGradient,
        Ripple,
        ReactiveTyping,
        BreathingRainbow,
        WaveSweep,
        DigitalRain,
        FireEffect,
        CompetitiveRed,
        ReactiveKeys,
        MonochromePulse,
        CustomGradient,
        MeteorShower,
        Starfield,
        Matrix,
        Pulse,
        RadarSweep,
        Lightning,
        RandomColor,
        TypingParticle
    }

    public sealed class PresetDefinition
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public PresetCategory Category { get; init; }
        public EffectExecutionMode ExecutionMode { get; init; }

        /// <summary>
        /// Hardware mode opcode (1..18, 20). For Software effects, hardware is switched to 20 (0x14 Per-Key Custom).
        /// </summary>
        public byte HardwareModeId { get; init; }

        public int? OfficialOrder { get; init; }
        public SoftwareAnimationKind SoftwareKind { get; init; } = SoftwareAnimationKind.None;

        public bool SupportsBrightness { get; init; } = true;
        public bool SupportsSpeed { get; init; } = true;
        public bool SupportsPrimaryColor { get; init; } = false;
        public bool SupportsColorfulToggle { get; init; } = false;
        public bool SupportsDirection { get; init; } = false;
        public bool SupportsPerKeyEditing { get; init; } = false;
        public bool IsReactive { get; init; } = false;

        public RgbColor DefaultColor { get; init; } = RgbColor.RedragonRed;
        public RgbColor SecondaryColor { get; init; } = new(0, 180, 255);
        public bool DefaultColorful { get; init; } = false;
        public bool DefaultDirectionLeft { get; init; } = false;
        public Dictionary<string, RgbColor>? StaticKeyMap { get; init; }

        public bool IsHardwareSupportedOnFirmware(IReadOnlyCollection<byte>? supportedFirmwareModes)
        {
            if (ExecutionMode == EffectExecutionMode.Software)
                return supportedFirmwareModes == null || supportedFirmwareModes.Count == 0 || Enumerable.Contains(supportedFirmwareModes, (byte)0x14);
            if (supportedFirmwareModes == null || supportedFirmwareModes.Count == 0)
                return true;
            return Enumerable.Contains(supportedFirmwareModes, HardwareModeId);
        }
    }

    public static class PresetCatalog
    {
        public static IReadOnlyList<PresetDefinition> OfficialPresets { get; } = BuildOfficialPresets();
        public static IReadOnlyList<PresetDefinition> AdditionalPresets { get; } = BuildAdditionalPresets();
        public static IReadOnlyList<PresetDefinition> AllFactoryPresets { get; } =
            OfficialPresets.Concat(AdditionalPresets).ToList().AsReadOnly();

        private static IReadOnlyList<PresetDefinition> BuildOfficialPresets()
        {
            // Exact preset IDs and names from Redragon K630-RGB Lang0409.ini [MODE] & Main.ini [Mode]
            return new List<PresetDefinition>
            {
                new() { Id = "hw_1", OfficialOrder = 1, HardwareModeId = 1, Name = "Go with the stream", Description = "Official hardware diagonal rainbow stream across all 61 keys.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsDirection = true, SupportsColorfulToggle = false, SupportsPrimaryColor = false, DefaultColorful = true },
                new() { Id = "hw_2", OfficialOrder = 2, HardwareModeId = 2, Name = "Clouds fly", Description = "Official hardware drifting color wave.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, SupportsDirection = true, DefaultColorful = true },
                new() { Id = "hw_3", OfficialOrder = 3, HardwareModeId = 3, Name = "Winding paths", Description = "Official hardware serpentine marquee trace.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, SupportsDirection = true, DefaultColorful = true },
                new() { Id = "hw_4", OfficialOrder = 4, HardwareModeId = 4, Name = "The trial of light", Description = "Official hardware sweeping spectrum beam.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsDirection = false, SupportsColorfulToggle = false, SupportsPrimaryColor = false, DefaultColorful = true },
                new() { Id = "hw_5", OfficialOrder = 5, HardwareModeId = 5, Name = "Breathing", Description = "Official hardware smooth breathing pulse.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, DefaultColor = RgbColor.RedragonRed, DefaultColorful = false },
                new() { Id = "hw_6", OfficialOrder = 6, HardwareModeId = 6, Name = "Normally on", Description = "Official hardware solid single-color illumination.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = false, SupportsPrimaryColor = true, SupportsColorfulToggle = false, DefaultColor = RgbColor.RedragonRed },
                new() { Id = "hw_7", OfficialOrder = 7, HardwareModeId = 7, Name = "Pass without trace", Description = "Official hardware reactive single-key fade on press.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, SupportsDirection = true, DefaultColorful = true },
                new() { Id = "hw_8", OfficialOrder = 8, HardwareModeId = 8, Name = "Ripple graff", Description = "Official hardware shockwave ripple on keystroke.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, SupportsDirection = true, DefaultColorful = true },
                new() { Id = "hw_9", OfficialOrder = 9, HardwareModeId = 9, Name = "Fast run without trace", Description = "Official hardware row-sweep streak triggered on press.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, DefaultColorful = true },
                new() { Id = "hw_10", OfficialOrder = 10, HardwareModeId = 10, Name = "Snow winter jasmine", Description = "Official hardware sparkling randomized scatter.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true, DefaultColorful = true },
                new() { Id = "hw_11", OfficialOrder = 11, HardwareModeId = 11, Name = "Flowers blooming", Description = "Official hardware blooming multi-color petal burst.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, DefaultColorful = true },
                new() { Id = "hw_12", OfficialOrder = 12, HardwareModeId = 12, Name = "Swift action", Description = "Official mode ID 12 (available on firmware revisions that advertise mode 12).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsDirection = true },
                new() { Id = "hw_13", OfficialOrder = 13, HardwareModeId = 13, Name = "Hurricane", Description = "Official mode ID 13 (available on firmware revisions that advertise mode 13).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true },
                new() { Id = "hw_14", OfficialOrder = 14, HardwareModeId = 14, Name = "Accumulate", Description = "Official mode ID 14 (available on firmware revisions that advertise mode 14).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true },
                new() { Id = "hw_15", OfficialOrder = 15, HardwareModeId = 15, Name = "Digital Times", Description = "Official mode ID 15 (available on firmware revisions that advertise mode 15).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = true, SupportsPrimaryColor = true, SupportsColorfulToggle = true },
                new() { Id = "hw_16", OfficialOrder = 16, HardwareModeId = 16, Name = "Both ways", Description = "Official mode ID 16 (available on firmware revisions that advertise mode 16).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = false },
                new() { Id = "hw_17", OfficialOrder = 17, HardwareModeId = 17, Name = "Surmount", Description = "Official mode ID 17 (available on firmware revisions that advertise mode 17).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = false },
                new() { Id = "hw_18", OfficialOrder = 18, HardwareModeId = 18, Name = "Fast and the Furious", Description = "Official mode ID 18 (available on firmware revisions that advertise mode 18).", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = false, SupportsDirection = true },
                new() { Id = "hw_20", OfficialOrder = 20, HardwareModeId = 20, Name = "Coastal (Per-Key Custom)", Description = "Official hardware Per-Key RGB mode (Lang0409 ID 20 'Coastal'). Displays your custom 61-key color map directly from keyboard memory.", Category = PresetCategory.Official, ExecutionMode = EffectExecutionMode.Hardware, SupportsBrightness = true, SupportsSpeed = false, SupportsPrimaryColor = false, SupportsPerKeyEditing = true }
            }.AsReadOnly();
        }

        private static IReadOnlyList<PresetDefinition> BuildAdditionalPresets()
        {
            return new List<PresetDefinition>
            {
                // Ambient (Software-Driven via Mode 20 Per-Key RGB)
                Sw("sw_aurora", "Aurora", "Flowing emerald, teal, and violet curtains across the deck.", PresetCategory.Ambient, SoftwareAnimationKind.Aurora, true, new(0, 230, 150), new(120, 70, 255)),
                Sw("sw_ocean", "Ocean Waves", "Deep marine swells and seafoam crests rolling horizontally.", PresetCategory.Ambient, SoftwareAnimationKind.OceanWaves, true, new(0, 120, 255), new(0, 235, 220)),
                Sw("sw_northern", "Northern Lights", "Slow polar ribbons shifting between cyan, lime, and indigo.", PresetCategory.Ambient, SoftwareAnimationKind.NorthernLights, true, new(40, 255, 160), new(80, 110, 255)),
                Sw("sw_breathing_soft", "Breathing", "Software-synchronized smooth sine breathing with custom color.", PresetCategory.Ambient, SoftwareAnimationKind.Breathing, true, RgbColor.RedragonRed, new(255, 100, 80), supportsColor: true),
                Sw("sw_soft_glow", "Soft Glow", "Gentle warm ambient shimmer across rows.", PresetCategory.Ambient, SoftwareAnimationKind.SoftGlow, true, new(255, 175, 110), new(255, 110, 70), supportsColor: true),
                Sw("sw_sunset", "Sunset", "Warm amber, coral, and dusk crimson gradient drift.", PresetCategory.Ambient, SoftwareAnimationKind.Sunset, true, new(255, 140, 30), new(200, 30, 80)),
                Sw("sw_midnight", "Midnight", "Subtle deep cobalt base with faint silver star glints.", PresetCategory.Ambient, SoftwareAnimationKind.Midnight, true, new(22, 48, 125), new(130, 170, 255)),
                Sw("sw_ember", "Ember", "Smoldering charcoal-red coals pulsing softly across keys.", PresetCategory.Ambient, SoftwareAnimationKind.Ember, true, new(220, 40, 15), new(255, 125, 20)),
                Sw("sw_ice_blue", "Ice Blue", "Crisp glacier cyan and frost white shimmer.", PresetCategory.Ambient, SoftwareAnimationKind.IceBlue, true, new(90, 210, 255), new(220, 245, 255)),

                // Dynamic (Software-Driven)
                Sw("sw_rainbow_wave", "Rainbow Wave", "Smooth full-spectrum horizontal wave.", PresetCategory.Dynamic, SoftwareAnimationKind.RainbowWave, true, RgbColor.RedragonRed, RgbColor.White, supportsDir: true),
                Sw("sw_spectrum_cycle", "Spectrum Cycle", "Unified smooth hue rotation across all 61 keys.", PresetCategory.Dynamic, SoftwareAnimationKind.SpectrumCycle, true, RgbColor.RedragonRed, RgbColor.White),
                Sw("sw_color_flow", "Colour Flow", "Multi-band diagonal color river.", PresetCategory.Dynamic, SoftwareAnimationKind.ColorFlow, true, new(255, 50, 90), new(0, 200, 255), supportsDir: true),
                Sw("sw_color_gradient", "Colour Gradient", "Animated two-tone blend sweeping across the keyboard.", PresetCategory.Dynamic, SoftwareAnimationKind.ColorGradient, true, new(217, 56, 58), new(255, 180, 40), supportsColor: true),
                Sw("sw_ripple", "Ripple", "Expanding circular wave originating from every key you press.", PresetCategory.Dynamic, SoftwareAnimationKind.Ripple, true, new(0, 220, 255), new(217, 56, 58), supportsColor: true, isReactive: true),
                Sw("sw_reactive_typing", "Reactive Typing", "Keys ignite brightly when pressed and smoothly decay.", PresetCategory.Dynamic, SoftwareAnimationKind.ReactiveTyping, true, RgbColor.RedragonRed, new(255, 220, 180), supportsColor: true, isReactive: true),
                Sw("sw_breathing_rainbow", "Breathing Rainbow", "Spectrum cycle modulated by a slow breathing envelope.", PresetCategory.Dynamic, SoftwareAnimationKind.BreathingRainbow, true, RgbColor.RedragonRed, RgbColor.White),
                Sw("sw_wave_sweep", "Wave Sweep", "High-contrast scanner beam sweeping left and right.", PresetCategory.Dynamic, SoftwareAnimationKind.WaveSweep, true, RgbColor.RedragonRed, new(255, 255, 255), supportsColor: true, supportsDir: true),
                Sw("sw_digital_rain", "Digital Rain", "Cascading vertical droplets falling down the 5 key rows.", PresetCategory.Dynamic, SoftwareAnimationKind.DigitalRain, true, new(0, 255, 110), new(180, 255, 210), supportsColor: true),
                Sw("sw_fire", "Fire Effect", "Rising flame turbulence from bottom row to number row.", PresetCategory.Dynamic, SoftwareAnimationKind.FireEffect, true, new(255, 60, 0), new(255, 210, 40)),

                // Gaming (Static Per-Key Hardware Maps + Software Reactive)
                StaticGame("gm_fps", "FPS Mode", "Hardware per-key layout: WASD crimson, numbers cyan, modifiers crisp white.", PresetCategory.Gaming, BuildFpsMap()),
                StaticGame("gm_wasd", "WASD Highlight", "Hardware per-key layout: bright red WASD cluster on subdued graphite backlight.", PresetCategory.Gaming, BuildWasdMap()),
                StaticGame("gm_zone", "Gaming Zone", "Hardware per-key layout: movement, Q/E/R/F abilities, Space, and Shift zoned by role.", PresetCategory.Gaming, BuildGamingZoneMap()),
                StaticGame("gm_focus", "Focus Keys", "Hardware per-key layout: essential FPS/MOBA combat keys lit, distracting keys off.", PresetCategory.Gaming, BuildFocusMap()),
                Sw("gm_comp_red", "Competitive Red", "High-visibility crimson deck with pulsing WASD and Spacebar focus.", PresetCategory.Gaming, SoftwareAnimationKind.CompetitiveRed, true, RgbColor.RedragonRed, new(255, 230, 230)),
                Sw("gm_reactive_keys", "Reactive Keys", "Subtle red standby glow with white flash on keystroke.", PresetCategory.Gaming, SoftwareAnimationKind.ReactiveKeys, true, new(255, 255, 255), new(140, 18, 20), supportsColor: true, isReactive: true),

                // Minimal (Hardware Mode 6 / Mode 20 Per-Key)
                new() { Id = "min_static", Name = "Static Colour", Description = "Hardware solid illumination using your selected color.", Category = PresetCategory.Minimal, ExecutionMode = EffectExecutionMode.Hardware, HardwareModeId = 6, SupportsBrightness = true, SupportsSpeed = false, SupportsPrimaryColor = true, DefaultColor = new(235, 240, 245) },
                new() { Id = "min_white", Name = "White Backlight", Description = "Clean neutral-white backlight via hardware solid mode.", Category = PresetCategory.Minimal, ExecutionMode = EffectExecutionMode.Hardware, HardwareModeId = 6, SupportsBrightness = true, SupportsSpeed = false, SupportsPrimaryColor = false, DefaultColor = new(255, 250, 244) },
                new() { Id = "min_red", Name = "Red Backlight", Description = "Signature Redragon crimson backlight via hardware solid mode.", Category = PresetCategory.Minimal, ExecutionMode = EffectExecutionMode.Hardware, HardwareModeId = 6, SupportsBrightness = true, SupportsSpeed = false, SupportsPrimaryColor = false, DefaultColor = RgbColor.RedragonRed },
                new() { Id = "min_blue", Name = "Blue Backlight", Description = "Clean cobalt blue backlight via hardware solid mode.", Category = PresetCategory.Minimal, ExecutionMode = EffectExecutionMode.Hardware, HardwareModeId = 6, SupportsBrightness = true, SupportsSpeed = false, SupportsPrimaryColor = false, DefaultColor = new(30, 120, 255) },
                Sw("min_monochrome", "Monochrome", "Subtle monochrome breathing around crisp silver-white.", PresetCategory.Minimal, SoftwareAnimationKind.MonochromePulse, true, new(220, 226, 235), new(90, 96, 108), supportsColor: true),
                new() { Id = "min_custom", Name = "Custom Colour", Description = "Hardware per-key custom map ready for studio editing.", Category = PresetCategory.Minimal, ExecutionMode = EffectExecutionMode.Hardware, HardwareModeId = 20, SupportsBrightness = true, SupportsSpeed = false, SupportsPerKeyEditing = true, StaticKeyMap = BuildUniformMap(new(217, 56, 58)) },
                Sw("min_custom_grad", "Custom Gradient", "Smooth horizontal gradient built from your chosen color.", PresetCategory.Minimal, SoftwareAnimationKind.CustomGradient, true, new(217, 56, 58), new(40, 140, 255), supportsColor: true),

                // Experimental (Software-Driven)
                Sw("exp_meteor", "Meteor Shower", "Diagonal shooting trails streaking across key rows.", PresetCategory.Experimental, SoftwareAnimationKind.MeteorShower, true, new(120, 210, 255), new(255, 255, 255), supportsColor: true),
                Sw("exp_starfield", "Starfield", "Twinkling cold-white and cyan stars against dark keys.", PresetCategory.Experimental, SoftwareAnimationKind.Starfield, true, new(210, 235, 255), new(60, 130, 255)),
                Sw("exp_matrix", "Matrix", "Classic phosphor-green code streams cascading vertically.", PresetCategory.Experimental, SoftwareAnimationKind.Matrix, true, new(0, 255, 70), new(180, 255, 190)),
                Sw("exp_pulse", "Pulse", "Radial heartbeat shockwave expanding from center (G/H).", PresetCategory.Experimental, SoftwareAnimationKind.Pulse, true, RgbColor.RedragonRed, new(255, 140, 60), supportsColor: true),
                Sw("exp_radar", "Radar Sweep", "Rotating angular sweep around the center of the keyboard.", PresetCategory.Experimental, SoftwareAnimationKind.RadarSweep, true, new(0, 230, 130), new(0, 90, 50), supportsColor: true),
                Sw("exp_lightning", "Lightning", "Dark storm backdrop with sharp randomized electric arcs.", PresetCategory.Experimental, SoftwareAnimationKind.Lightning, true, new(160, 210, 255), new(255, 255, 255)),
                Sw("exp_random", "Random Colour", "Smoothly cross-fading per-key kaleidoscope tiles.", PresetCategory.Experimental, SoftwareAnimationKind.RandomColor, true, RgbColor.RedragonRed, RgbColor.White),
                Sw("exp_particle", "Typing Particle Effect", "Sparks burst horizontally outward from each keystroke.", PresetCategory.Experimental, SoftwareAnimationKind.TypingParticle, true, new(255, 160, 40), RgbColor.RedragonRed, supportsColor: true, isReactive: true)
            }.AsReadOnly();
        }

        private static PresetDefinition Sw(
            string id, string name, string desc, PresetCategory cat,
            SoftwareAnimationKind kind, bool supportsSpeed,
            RgbColor primary, RgbColor secondary,
            bool supportsColor = false, bool supportsDir = false, bool isReactive = false)
        {
            return new PresetDefinition
            {
                Id = id,
                Name = name,
                Description = desc,
                Category = cat,
                ExecutionMode = EffectExecutionMode.Software,
                HardwareModeId = 20,
                SoftwareKind = kind,
                SupportsBrightness = true,
                SupportsSpeed = supportsSpeed,
                SupportsPrimaryColor = supportsColor,
                SupportsDirection = supportsDir,
                IsReactive = isReactive,
                DefaultColor = primary,
                SecondaryColor = secondary
            };
        }

        private static PresetDefinition StaticGame(
            string id, string name, string desc, PresetCategory cat,
            Dictionary<string, RgbColor> map)
        {
            return new PresetDefinition
            {
                Id = id,
                Name = name,
                Description = desc,
                Category = cat,
                ExecutionMode = EffectExecutionMode.Hardware,
                HardwareModeId = 20,
                SupportsBrightness = true,
                SupportsSpeed = false,
                SupportsPerKeyEditing = true,
                StaticKeyMap = map
            };
        }

        private static Dictionary<string, RgbColor> BuildUniformMap(RgbColor c)
        {
            var dict = new Dictionary<string, RgbColor>();
            foreach (var k in K630Layout.Keys) dict[k.Id] = c;
            return dict;
        }

        private static Dictionary<string, RgbColor> BuildFpsMap()
        {
            var dict = BuildUniformMap(new RgbColor(24, 28, 36));
            var cyan = new RgbColor(0, 210, 235);
            var red = new RgbColor(235, 35, 40);
            var amber = new RgbColor(235, 160, 30);
            foreach (var id in new[] { "KEY_002", "KEY_003", "KEY_004", "KEY_005", "KEY_006" }) dict[id] = cyan;
            foreach (var id in new[] { "KEY_010", "KEY_012", "KEY_013", "KEY_021", "KEY_02D", "KEY_02E" }) dict[id] = amber;
            foreach (var id in new[] { "KEY_011", "KEY_01E", "KEY_01F", "KEY_020", "KEY_039", "KEY_02A", "KEY_01D" }) dict[id] = red;
            return dict;
        }

        private static Dictionary<string, RgbColor> BuildWasdMap()
        {
            var dict = BuildUniformMap(new RgbColor(28, 30, 36));
            var red = new RgbColor(235, 30, 35);
            foreach (var id in new[] { "KEY_011", "KEY_01E", "KEY_01F", "KEY_020" }) dict[id] = red;
            return dict;
        }

        private static Dictionary<string, RgbColor> BuildGamingZoneMap()
        {
            var dict = BuildUniformMap(RgbColor.Black);
            var red = new RgbColor(225, 35, 40);
            var blue = new RgbColor(30, 145, 255);
            var white = new RgbColor(220, 225, 235);
            foreach (var id in new[] { "KEY_011", "KEY_01E", "KEY_01F", "KEY_020" }) dict[id] = red;
            foreach (var id in new[] { "KEY_002", "KEY_003", "KEY_004", "KEY_005", "KEY_010", "KEY_012", "KEY_013", "KEY_021", "KEY_022" }) dict[id] = blue;
            foreach (var id in new[] { "KEY_001", "KEY_00F", "KEY_02A", "KEY_01D", "KEY_038", "KEY_039" }) dict[id] = white;
            return dict;
        }

        private static Dictionary<string, RgbColor> BuildFocusMap()
        {
            var dict = BuildUniformMap(RgbColor.Black);
            var red = new RgbColor(217, 56, 58);
            var dim = new RgbColor(70, 76, 88);
            foreach (var id in new[] { "KEY_011", "KEY_01E", "KEY_01F", "KEY_020" }) dict[id] = red;
            foreach (var id in new[] { "KEY_001", "KEY_002", "KEY_003", "KEY_004", "KEY_010", "KEY_012", "KEY_013", "KEY_021", "KEY_02A", "KEY_01D", "KEY_039" }) dict[id] = dim;
            return dict;
        }
    }
}
