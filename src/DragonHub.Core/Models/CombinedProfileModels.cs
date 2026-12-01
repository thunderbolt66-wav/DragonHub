using System;
using System.Collections.Generic;
using RedDragon.Core.Models;

namespace DragonHub.Core.Models
{
    public enum ProfileScope
    {
        Combined,
        KeyboardOnly,
        MouseOnly
    }

    public sealed class CombinedProfileData
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Default Profile";
        public string Notes { get; set; } = string.Empty;
        public ProfileScope Scope { get; set; } = ProfileScope.Combined;
        public UserProfileData? KeyboardConfig { get; set; }
        public EvoFoxConfiguration? MouseConfig { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class DragonHubSettings
    {
        public bool AutoApplyChanges { get; set; } = true;
        public bool UseSimulationWhenDisconnected { get; set; } = false;
        public bool ForceSimulationMode { get; set; } = false;
        public bool AutoReconnect { get; set; } = true;
        public bool ShowFnLegends { get; set; } = true;
        public int SoftwareEffectFps { get; set; } = 15;
        public bool LaunchAtStartup { get; set; } = false;
        public bool MinimizeToTrayOnClose { get; set; } = false;
        public string ThemeMode { get; set; } = "System"; // System, Dark, Light
        public string AccentTheme { get; set; } = "Cobalt"; // Cobalt, Emerald, Amber, Slate, Crimson
        public string ActiveCombinedProfileId { get; set; } = string.Empty;
        public HashSet<string> FavoritePresetIds { get; set; } = new();
        public List<string> RecentColorsHex { get; set; } = new()
        {
            "#D9383A", "#FFFFFF", "#00D2EB", "#FF8C1E", "#3FB950", "#3B82F6", "#A855F7", "#FACC15"
        };
    }
}
