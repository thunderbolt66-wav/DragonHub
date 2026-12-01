using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using RedDragon.Core.Models;

namespace RedDragon.Hardware
{
    public sealed class DeviceCoordinator : IDisposable
    {
        private readonly RealK630DeviceService _real = new();
        private readonly SimulatedK630DeviceService _sim = new();
        private readonly object _logLock = new();
        private readonly List<string> _logs = new();
        private bool _forceSimulation;
        private bool _allowSimulationFallback = true;

        public DeviceDiagnostics CurrentDiagnostics { get; private set; }
        public bool IsUsingRealHardware => _real.CurrentDiagnostics.IsConnected && !_forceSimulation;
        public bool IsSimulated => !IsUsingRealHardware && (_forceSimulation || _allowSimulationFallback);

        public event Action<DeviceDiagnostics>? DiagnosticsChanged;
        public event Action<string>? LogAdded;

        public DeviceCoordinator()
        {
            _real.DiagnosticsChanged += OnChildDiagnostics;
            _sim.DiagnosticsChanged += OnChildDiagnostics;
            _real.LogMessage += AppendLog;
            _sim.LogMessage += AppendLog;
            CurrentDiagnostics = _real.CurrentDiagnostics;
        }

        public IReadOnlyList<string> GetLogsSnapshot()
        {
            lock (_logLock) return _logs.ToArray();
        }

        public void ConfigureSimulationPolicy(bool forceSimulation, bool allowFallbackWhenDisconnected)
        {
            _forceSimulation = forceSimulation;
            _allowSimulationFallback = allowFallbackWhenDisconnected;
            EmitActiveDiagnostics();
        }

        public async Task<bool> RefreshConnectionAsync(CancellationToken ct = default)
        {
            if (_forceSimulation)
            {
                await _sim.ConnectAsync(ct).ConfigureAwait(false);
                EmitActiveDiagnostics();
                return true;
            }

            bool ok = await _real.ConnectAsync(ct).ConfigureAwait(false);
            if (!ok && _allowSimulationFallback)
            {
                await _sim.ConnectAsync(ct).ConfigureAwait(false);
            }
            EmitActiveDiagnostics();
            return ok;
        }

        public async Task OnUsbTopologyChangedAsync()
        {
            if (_forceSimulation) return;
            await Task.Delay(350).ConfigureAwait(false); // let Windows finish HID enumeration
            await RefreshConnectionAsync().ConfigureAwait(false);
        }

        private IK630DeviceService ActiveService =>
            (!_forceSimulation && _real.CurrentDiagnostics.IsConnected)
                ? _real
                : (_forceSimulation || _allowSimulationFallback ? _sim : _real);

        public Task<HardwareProfileState?> ReadProfileStateAsync(int slotIndex, CancellationToken ct = default) =>
            ActiveService.ReadProfileStateAsync(slotIndex, ct);

        public Task<bool> ApplyConfigurationAsync(LightingConfiguration config, bool writePerKeyBuffer, CancellationToken ct = default) =>
            ActiveService.ApplyConfigurationAsync(config, writePerKeyBuffer, ct);

        public Task<bool> StreamPerKeyFrameAsync(int slotIndex, IReadOnlyDictionary<string, RgbColor> keyColors, CancellationToken ct = default) =>
            ActiveService.StreamPerKeyFrameAsync(slotIndex, keyColors, ct);

        public Task<bool> SetBrightnessAsync(int slotIndex, int brightness, CancellationToken ct = default) =>
            ActiveService.SetBrightnessAsync(slotIndex, brightness, ct);

        public Task<bool> SetSpeedAsync(int slotIndex, int speedUi, CancellationToken ct = default) =>
            ActiveService.SetSpeedAsync(slotIndex, speedUi, ct);

        public Task<bool> SetReportRateAsync(int slotIndex, int rateIndex, CancellationToken ct = default) =>
            ActiveService.SetReportRateAsync(slotIndex, rateIndex, ct);

        public Task<bool> RestoreDefaultLightingAsync(int slotIndex, CancellationToken ct = default) =>
            ActiveService.RestoreDefaultLightingAsync(slotIndex, ct);

        public void ResetFrameCache() => ActiveService.ResetFrameCache();

        private void OnChildDiagnostics(DeviceDiagnostics _) => EmitActiveDiagnostics();

        private void EmitActiveDiagnostics()
        {
            DeviceDiagnostics diag;
            if (!_forceSimulation && _real.CurrentDiagnostics.IsConnected)
            {
                diag = _real.CurrentDiagnostics;
            }
            else if (_forceSimulation)
            {
                diag = new DeviceDiagnostics
                {
                    IsConnected = false,
                    IsSimulated = true,
                    VendorId = _sim.CurrentDiagnostics.VendorId,
                    ProductId = _sim.CurrentDiagnostics.ProductId,
                    FirmwareVersion = _sim.CurrentDiagnostics.FirmwareVersion,
                    Manufacturer = _sim.CurrentDiagnostics.Manufacturer,
                    ProductName = _sim.CurrentDiagnostics.ProductName,
                    UsagePage = _sim.CurrentDiagnostics.UsagePage,
                    Usage = _sim.CurrentDiagnostics.Usage,
                    SupportedFirmwareModes = _sim.CurrentDiagnostics.SupportedFirmwareModes,
                    StatusMessage = "Simulation Mode (User selected)"
                };
            }
            else if (_allowSimulationFallback)
            {
                diag = new DeviceDiagnostics
                {
                    IsConnected = false,
                    IsSimulated = true,
                    VendorId = _sim.CurrentDiagnostics.VendorId,
                    ProductId = _sim.CurrentDiagnostics.ProductId,
                    FirmwareVersion = _sim.CurrentDiagnostics.FirmwareVersion,
                    Manufacturer = _sim.CurrentDiagnostics.Manufacturer,
                    ProductName = _sim.CurrentDiagnostics.ProductName,
                    UsagePage = _sim.CurrentDiagnostics.UsagePage,
                    Usage = _sim.CurrentDiagnostics.Usage,
                    SupportedFirmwareModes = _sim.CurrentDiagnostics.SupportedFirmwareModes,
                    StatusMessage = "K630 Not Connected · Simulation Fallback Active"
                };
            }
            else
            {
                diag = _real.CurrentDiagnostics;
            }

            CurrentDiagnostics = diag;
            DiagnosticsChanged?.Invoke(diag);
        }

        private void AppendLog(string msg)
        {
            lock (_logLock)
            {
                _logs.Add(msg);
                if (_logs.Count > 250) _logs.RemoveAt(0);
            }
            LogAdded?.Invoke(msg);
        }

        public void Dispose()
        {
            _real.Dispose();
            _sim.Dispose();
        }
    }
}
