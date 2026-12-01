using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DragonHub.Core.Interfaces
{
    public enum PeripheralKind
    {
        Keyboard,
        Mouse
    }

    public sealed class PeripheralIdentity
    {
        public string DeviceId { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public PeripheralKind Kind { get; init; }
        public string VendorId { get; init; } = string.Empty;
        public string ProductId { get; init; } = string.Empty;
        public string FirmwareVersion { get; init; } = string.Empty;
        public string Manufacturer { get; init; } = string.Empty;
        public string ProductName { get; init; } = string.Empty;
        public string HidInterfaceSummary { get; init; } = string.Empty;
    }

    public sealed class PeripheralCapabilities
    {
        public IReadOnlyList<string> SupportedFeatures { get; init; } = Array.Empty<string>();
        public IReadOnlyList<byte> SupportedHardwareModes { get; init; } = Array.Empty<byte>();
        public int OnboardProfileCount { get; init; }
        public int MaxPollingRateHz { get; init; }
        public bool SupportsPerKeyRgb { get; init; }
        public bool SupportsMacros { get; init; }
    }

    public sealed class PeripheralStatus
    {
        public bool IsConnected { get; init; }
        public bool IsSimulated { get; init; }
        public string StatusMessage { get; init; } = "Disconnected";
        public PeripheralIdentity Identity { get; init; } = new();
        public PeripheralCapabilities Capabilities { get; init; } = new();
    }

    public interface IPeripheralDevice
    {
        string DeviceKey { get; }
        PeripheralKind Kind { get; }
        PeripheralStatus CurrentStatus { get; }
        event Action<PeripheralStatus>? StatusChanged;
        event Action<string>? LogMessage;
    }

    public interface IPeripheralDeviceAdapter : IPeripheralDevice, IDisposable
    {
        Task<bool> ConnectAsync(CancellationToken ct = default);
        Task DisconnectAsync(CancellationToken ct = default);
        Task<bool> ReconnectAsync(CancellationToken ct = default);
        Task<PeripheralCapabilities> DiscoverCapabilitiesAsync(CancellationToken ct = default);
        Task<bool> ApplyRawConfigurationAsync(object configuration, CancellationToken ct = default);
        IReadOnlyList<string> GetDiagnosticsLogs();
    }

    public interface IDeviceDiscoveryService
    {
        Task RefreshAllAsync(CancellationToken ct = default);
        Task OnUsbTopologyChangedAsync(CancellationToken ct = default);
        IReadOnlyList<IPeripheralDeviceAdapter> Adapters { get; }
    }

    public interface IDeviceCapabilityService
    {
        PeripheralCapabilities GetCapabilities(string deviceKey);
        bool IsFeatureSupported(string deviceKey, string featureName);
    }

    public interface IProfileManagementService
    {
        IReadOnlyList<DragonHub.Core.Models.CombinedProfileData> LoadProfiles();
        void SaveProfile(DragonHub.Core.Models.CombinedProfileData profile);
        void DeleteProfile(string profileId);
        DragonHub.Core.Models.CombinedProfileData DuplicateProfile(DragonHub.Core.Models.CombinedProfileData source, string newName);
        void ExportProfile(DragonHub.Core.Models.CombinedProfileData profile, string filePath);
        DragonHub.Core.Models.CombinedProfileData? ImportProfile(string filePath);
    }
}
