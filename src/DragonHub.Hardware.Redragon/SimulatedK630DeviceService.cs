using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RedDragon.Core.Models;

namespace RedDragon.Hardware
{
    public sealed class SimulatedK630DeviceService : IK630DeviceService
    {
        private readonly LightingConfiguration[] _slots =
        {
            new() { ActiveProfileSlot = 0, HardwareModeId = 20, Brightness = 4, Speed = 2, Colorful = false },
            new() { ActiveProfileSlot = 1, HardwareModeId = 1, Brightness = 4, Speed = 2, Colorful = true },
            new() { ActiveProfileSlot = 2, HardwareModeId = 8, Brightness = 4, Speed = 2, Colorful = true }
        };

        public DeviceDiagnostics CurrentDiagnostics { get; private set; } = new()
        {
            IsConnected = false,
            IsSimulated = true,
            VendorId = K630Protocol.VendorIdEvision,
            ProductId = K630Protocol.ProductIdEvision,
            FirmwareVersion = 0x0105,
            Manufacturer = "Evision (Simulated)",
            ProductName = "Redragon K630 RGB (Simulation)",
            UsagePage = K630Protocol.TargetUsagePage,
            Usage = K630Protocol.TargetUsage,
            SupportedFirmwareModes = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 20 },
            StatusMessage = "Simulation Mode (No physical HID writes)"
        };

        public event Action<DeviceDiagnostics>? DiagnosticsChanged;
        public event Action<string>? LogMessage;

        public Task<bool> ConnectAsync(CancellationToken ct = default)
        {
            Log("Simulation device active.");
            DiagnosticsChanged?.Invoke(CurrentDiagnostics);
            return Task.FromResult(true);
        }

        public Task DisconnectAsync()
        {
            Log("Simulation device stopped.");
            return Task.CompletedTask;
        }

        public Task<HardwareProfileState?> ReadProfileStateAsync(int slotIndex, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            var cfg = _slots[slotIndex];
            var matrix = new Dictionary<int, RgbColor>();
            foreach (var k in K630Layout.Keys)
            {
                matrix[k.LedIndex] = cfg.PerKeyColors.TryGetValue(k.Id, out var c) ? c : RgbColor.RedragonRed;
            }
            return Task.FromResult<HardwareProfileState?>(new HardwareProfileState
            {
                SlotIndex = slotIndex,
                ModeId = cfg.HardwareModeId,
                Brightness = cfg.Brightness,
                SpeedUi = cfg.Speed,
                DirectionLeft = cfg.DirectionLeft,
                Colorful = cfg.Colorful,
                PrimaryColor = cfg.PrimaryColor,
                UsbReportRateIndex = cfg.UsbReportRateIndex,
                MatrixRgb = matrix
            });
        }

        public Task<bool> ApplyConfigurationAsync(LightingConfiguration config, bool writePerKeyBuffer, CancellationToken ct = default)
        {
            int slot = Math.Clamp(config.ActiveProfileSlot, 0, 2);
            _slots[slot] = config.Clone();
            Log($"[SIM] Applied Mode {config.HardwareModeId}, Brightness {config.Brightness}/4, Speed {config.Speed}/4 to P{slot + 1}.");
            return Task.FromResult(true);
        }

        public Task<bool> StreamPerKeyFrameAsync(int slotIndex, IReadOnlyDictionary<string, RgbColor> keyColors, CancellationToken ct = default)
        {
            return Task.FromResult(true);
        }

        public Task<bool> SetBrightnessAsync(int slotIndex, int brightness, CancellationToken ct = default)
        {
            _slots[Math.Clamp(slotIndex, 0, 2)].Brightness = Math.Clamp(brightness, 0, 4);
            return Task.FromResult(true);
        }

        public Task<bool> SetSpeedAsync(int slotIndex, int speedUi, CancellationToken ct = default)
        {
            _slots[Math.Clamp(slotIndex, 0, 2)].Speed = Math.Clamp(speedUi, 0, 4);
            return Task.FromResult(true);
        }

        public Task<bool> SetReportRateAsync(int slotIndex, int rateIndex, CancellationToken ct = default)
        {
            _slots[Math.Clamp(slotIndex, 0, 2)].UsbReportRateIndex = Math.Clamp(rateIndex, 0, 3);
            return Task.FromResult(true);
        }

        public Task<bool> RestoreDefaultLightingAsync(int slotIndex, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            _slots[slotIndex] = new LightingConfiguration
            {
                ActiveProfileSlot = slotIndex,
                HardwareModeId = 1,
                Brightness = 4,
                Speed = 2,
                Colorful = true
            };
            Log($"[SIM] Restored factory lighting on P{slotIndex + 1}.");
            return Task.FromResult(true);
        }

        public void ResetFrameCache() { }
        public void Dispose() { }
        private void Log(string msg) => LogMessage?.Invoke($"[{DateTime.Now:HH:mm:ss}] {msg}");
    }
}
