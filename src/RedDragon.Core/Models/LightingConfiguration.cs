using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace RedDragon.Core.Models
{
    public sealed class LightingConfiguration
    {
        public string ActivePresetId { get; set; } = "hw_20";
        public byte HardwareModeId { get; set; } = 20;

        /// <summary>Hardware discrete brightness: 0..4 (0=Off, 4=100%)</summary>
        public int Brightness { get; set; } = 4;

        /// <summary>Hardware discrete speed: 0..4 (UI scale: 0=Slowest .. 4=Fastest; hw_speed = 4 - Speed)</summary>
        public int Speed { get; set; } = 2;

        public bool DirectionLeft { get; set; } = false;
        public bool Colorful { get; set; } = false;
        public RgbColor PrimaryColor { get; set; } = RgbColor.RedragonRed;
        public RgbColor SecondaryColor { get; set; } = new(0, 180, 255);

        /// <summary>Active hardware profile slot: 0..2 (Profile 1..3)</summary>
        public int ActiveProfileSlot { get; set; } = 0;

        /// <summary>USB polling rate index: 0=125Hz, 1=250Hz, 2=500Hz, 3=1000Hz</summary>
        public int UsbReportRateIndex { get; set; } = 3;

        /// <summary>61-key color map keyed by KeyDefinition.Id (e.g. "KEY_011")</summary>
        public Dictionary<string, RgbColor> PerKeyColors { get; set; } = CreateDefaultPerKeyMap();

        public static Dictionary<string, RgbColor> CreateDefaultPerKeyMap()
        {
            var map = new Dictionary<string, RgbColor>();
            foreach (var key in K630Layout.Keys)
            {
                map[key.Id] = key.Zone == "WASD"
                    ? RgbColor.RedragonRed
                    : new RgbColor(235, 238, 244);
            }
            return map;
        }

        public LightingConfiguration Clone()
        {
            return new LightingConfiguration
            {
                ActivePresetId = ActivePresetId,
                HardwareModeId = HardwareModeId,
                Brightness = Brightness,
                Speed = Speed,
                DirectionLeft = DirectionLeft,
                Colorful = Colorful,
                PrimaryColor = PrimaryColor,
                SecondaryColor = SecondaryColor,
                ActiveProfileSlot = ActiveProfileSlot,
                UsbReportRateIndex = UsbReportRateIndex,
                PerKeyColors = new Dictionary<string, RgbColor>(PerKeyColors)
            };
        }
    }

    public sealed class CustomPresetData
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Custom Preset";
        public string Description { get; set; } = string.Empty;
        public string BasePresetId { get; set; } = "hw_20";
        public byte HardwareModeId { get; set; } = 20;
        public SoftwareAnimationKind SoftwareKind { get; set; } = SoftwareAnimationKind.None;
        public int Brightness { get; set; } = 4;
        public int Speed { get; set; } = 2;
        public bool DirectionLeft { get; set; }
        public bool Colorful { get; set; }
        public string PrimaryColorHex { get; set; } = "#D9383A";
        public string SecondaryColorHex { get; set; } = "#00B4FF";
        public Dictionary<string, string> KeyColorsHex { get; set; } = new();
        public bool IsFavorite { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class UserProfileData
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Default Profile";
        public string Notes { get; set; } = string.Empty;
        public int LinkedHardwareSlot { get; set; } = 0;
        public string ActivePresetId { get; set; } = "hw_20";
        public byte HardwareModeId { get; set; } = 20;
        public int Brightness { get; set; } = 4;
        public int Speed { get; set; } = 2;
        public bool DirectionLeft { get; set; }
        public bool Colorful { get; set; }
        public string PrimaryColorHex { get; set; } = "#D9383A";
        public string SecondaryColorHex { get; set; } = "#00B4FF";
        public int UsbReportRateIndex { get; set; } = 3;
        public Dictionary<string, string> KeyColorsHex { get; set; } = new();
        public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    }

    public sealed class AppSettings
    {
        public bool AutoApplyChanges { get; set; } = true;
        public bool UseSimulationWhenDisconnected { get; set; } = true;
        public bool ForceSimulationMode { get; set; } = false;
        public bool AutoReconnect { get; set; } = true;
        public bool ShowFnLegends { get; set; } = true;
        public int SoftwareEffectFps { get; set; } = 15;
        public string ActiveProfileId { get; set; } = string.Empty;
        public HashSet<string> FavoritePresetIds { get; set; } = new();
        public List<string> RecentColorsHex { get; set; } = new()
        {
            "#D9383A", "#FFFFFF", "#00D2EB", "#FF8C1E", "#3FB950", "#3B82F6", "#A855F7", "#FACC15"
        };
    }

    public sealed class DeviceDiagnostics
    {
        public bool IsConnected { get; init; }
        public bool IsSimulated { get; init; }
        public ushort VendorId { get; init; }
        public ushort ProductId { get; init; }
        public ushort FirmwareVersion { get; init; }
        public string Manufacturer { get; init; } = string.Empty;
        public string ProductName { get; init; } = string.Empty;
        public string DevicePath { get; init; } = string.Empty;
        public ushort UsagePage { get; init; }
        public ushort Usage { get; init; }
        public IReadOnlyList<byte> SupportedFirmwareModes { get; init; } = Array.Empty<byte>();
        public string StatusMessage { get; init; } = "Disconnected";
        public DateTime Timestamp { get; init; } = DateTime.Now;
    }

    public sealed class HardwareProfileState
    {
        public int SlotIndex { get; init; }
        public byte ModeId { get; init; }
        public int Brightness { get; init; }
        public int SpeedUi { get; init; }
        public bool DirectionLeft { get; init; }
        public bool Colorful { get; init; }
        public RgbColor PrimaryColor { get; init; }
        public int UsbReportRateIndex { get; init; }
        public Dictionary<int, RgbColor> MatrixRgb { get; init; } = new();
    }
}
