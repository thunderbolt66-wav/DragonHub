using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DragonHub.Core.Interfaces;
using RedDragon.Core.Models;
using RedDragon.Hardware;

namespace DragonHub.Hardware.Redragon
{
    public sealed class K630DeviceAdapter : IPeripheralDeviceAdapter
    {
        public DeviceCoordinator Coordinator { get; } = new();

        public string DeviceKey => "redragon-k630";
        public PeripheralKind Kind => PeripheralKind.Keyboard;
        public PeripheralStatus CurrentStatus { get; private set; } = new();

        public event Action<PeripheralStatus>? StatusChanged;
        public event Action<string>? LogMessage;

        public K630DeviceAdapter()
        {
            Coordinator.DiagnosticsChanged += diag =>
            {
                CurrentStatus = MapDiagnostics(diag);
                StatusChanged?.Invoke(CurrentStatus);
            };
            Coordinator.LogAdded += msg => LogMessage?.Invoke(msg);
            CurrentStatus = MapDiagnostics(Coordinator.CurrentDiagnostics);
        }

        public void ConfigureSimulationPolicy(bool forceSimulation, bool allowFallbackWhenDisconnected) =>
            Coordinator.ConfigureSimulationPolicy(forceSimulation, allowFallbackWhenDisconnected);

        public Task<bool> ConnectAsync(CancellationToken ct = default) =>
            Coordinator.RefreshConnectionAsync(ct);

        public Task DisconnectAsync(CancellationToken ct = default)
        {
            CurrentStatus = MapDiagnostics(new DeviceDiagnostics
            {
                IsConnected = false,
                IsSimulated = false,
                StatusMessage = "Disconnected"
            });
            StatusChanged?.Invoke(CurrentStatus);
            return Task.CompletedTask;
        }

        public Task<bool> ReconnectAsync(CancellationToken ct = default) =>
            Coordinator.RefreshConnectionAsync(ct);

        public async Task<PeripheralCapabilities> DiscoverCapabilitiesAsync(CancellationToken ct = default)
        {
            await Coordinator.RefreshConnectionAsync(ct).ConfigureAwait(false);
            return CurrentStatus.Capabilities;
        }

        public async Task<bool> ApplyRawConfigurationAsync(object configuration, CancellationToken ct = default)
        {
            if (configuration is LightingConfiguration cfg)
                return await Coordinator.ApplyConfigurationAsync(cfg, writePerKeyBuffer: cfg.HardwareModeId == 20, ct).ConfigureAwait(false);
            return false;
        }

        public IReadOnlyList<string> GetDiagnosticsLogs() => Coordinator.GetLogsSnapshot();

        private static PeripheralStatus MapDiagnostics(DeviceDiagnostics diag)
        {
            return new PeripheralStatus
            {
                IsConnected = diag.IsConnected,
                IsSimulated = diag.IsSimulated,
                StatusMessage = diag.StatusMessage,
                Identity = new PeripheralIdentity
                {
                    DeviceId = "redragon-k630",
                    DisplayName = "Redragon K630 RGB",
                    Kind = PeripheralKind.Keyboard,
                    VendorId = $"0x{diag.VendorId:X4}",
                    ProductId = $"0x{diag.ProductId:X4}",
                    FirmwareVersion = $"0x{diag.FirmwareVersion:X4}",
                    Manufacturer = diag.Manufacturer,
                    ProductName = diag.ProductName,
                    HidInterfaceSummary = $"UsagePage 0x{diag.UsagePage:X4} / Usage 0x{diag.Usage:X4}"
                },
                Capabilities = new PeripheralCapabilities
                {
                    SupportedFeatures = new[] { "Per-Key RGB", "Hardware Presets", "Software Effects", "Brightness (0-4)", "Speed (0-4)", "Polling Rate (125-1000 Hz)", "3 Onboard Profiles" },
                    SupportedHardwareModes = diag.SupportedFirmwareModes,
                    OnboardProfileCount = 3,
                    MaxPollingRateHz = 1000,
                    SupportsPerKeyRgb = true,
                    SupportsMacros = false
                }
            };
        }

        public void Dispose() => Coordinator.Dispose();
    }
}
