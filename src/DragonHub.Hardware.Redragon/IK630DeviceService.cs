using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RedDragon.Core.Models;

namespace RedDragon.Hardware
{
    public sealed class HidDeviceCandidate
    {
        public string DevicePath { get; init; } = string.Empty;
        public ushort VendorId { get; init; }
        public ushort ProductId { get; init; }
        public ushort VersionNumber { get; init; }
        public ushort UsagePage { get; init; }
        public ushort Usage { get; init; }
        public ushort InputReportLength { get; init; }
        public ushort OutputReportLength { get; init; }
        public string Manufacturer { get; init; } = string.Empty;
        public string ProductName { get; init; } = string.Empty;
    }

    public interface IK630DeviceService : IDisposable
    {
        DeviceDiagnostics CurrentDiagnostics { get; }
        event Action<DeviceDiagnostics>? DiagnosticsChanged;
        event Action<string>? LogMessage;

        Task<bool> ConnectAsync(CancellationToken ct = default);
        Task DisconnectAsync();
        Task<HardwareProfileState?> ReadProfileStateAsync(int slotIndex, CancellationToken ct = default);
        Task<bool> ApplyConfigurationAsync(LightingConfiguration config, bool writePerKeyBuffer, CancellationToken ct = default);
        Task<bool> StreamPerKeyFrameAsync(int slotIndex, IReadOnlyDictionary<string, RgbColor> keyColors, CancellationToken ct = default);
        Task<bool> SetBrightnessAsync(int slotIndex, int brightness, CancellationToken ct = default);
        Task<bool> SetSpeedAsync(int slotIndex, int speedUi, CancellationToken ct = default);
        Task<bool> SetReportRateAsync(int slotIndex, int rateIndex, CancellationToken ct = default);
        Task<bool> RestoreDefaultLightingAsync(int slotIndex, CancellationToken ct = default);
        void ResetFrameCache();
    }
}
