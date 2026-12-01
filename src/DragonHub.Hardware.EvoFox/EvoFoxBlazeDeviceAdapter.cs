using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DragonHub.Core.Interfaces;
using DragonHub.Core.Models;

namespace DragonHub.Hardware.EvoFox
{
    public sealed class EvoFoxBlazeDeviceAdapter : IPeripheralDeviceAdapter
    {
        private readonly RealEvoFoxDeviceService _real = new();
        private readonly object _logLock = new();
        private readonly List<string> _logs = new();
        private bool _forceSimulation;
        private bool _allowSimulationFallback;

        public string DeviceKey => "evofox-blaze";
        public PeripheralKind Kind => PeripheralKind.Mouse;
        public PeripheralStatus CurrentStatus { get; private set; }

        public event Action<PeripheralStatus>? StatusChanged;
        public event Action<string>? LogMessage;

        public EvoFoxBlazeDeviceAdapter()
        {
            _real.LogMessage += AppendLog;
            CurrentStatus = BuildStatus();
        }

        public void ConfigureSimulationPolicy(bool forceSimulation, bool allowFallbackWhenDisconnected)
        {
            _forceSimulation = forceSimulation;
            _allowSimulationFallback = allowFallbackWhenDisconnected;
            EmitStatus();
        }

        public async Task<bool> ConnectAsync(CancellationToken ct = default)
        {
            if (_forceSimulation)
            {
                AppendLog("[EvoFox] Simulation mode selected.");
                EmitStatus();
                return true;
            }

            bool ok = await _real.ConnectAsync(ct).ConfigureAwait(false);
            EmitStatus();
            return ok;
        }

        public Task DisconnectAsync(CancellationToken ct = default)
        {
            EmitStatus();
            return Task.CompletedTask;
        }

        public Task<bool> ReconnectAsync(CancellationToken ct = default) => ConnectAsync(ct);

        public async Task<PeripheralCapabilities> DiscoverCapabilitiesAsync(CancellationToken ct = default)
        {
            await ConnectAsync(ct).ConfigureAwait(false);
            return CurrentStatus.Capabilities;
        }

        public async Task<bool> ApplyRawConfigurationAsync(object configuration, CancellationToken ct = default)
        {
            if (configuration is EvoFoxConfiguration cfg)
                return await ApplyConfigurationAsync(cfg, ct).ConfigureAwait(false);
            return false;
        }

        public async Task<bool> ApplyConfigurationAsync(EvoFoxConfiguration config, CancellationToken ct = default)
        {
            if (_forceSimulation || (!_real.IsConnected && _allowSimulationFallback))
            {
                AppendLog($"[EvoFox-Sim] Applied DPI Stage {config.ActiveDpiStage + 1}, Polling {EvoFoxCatalog.SupportedPollingRatesHz[Math.Clamp(config.PollingRateIndex, 0, 3)]} Hz, LED Mode {config.LedModeId}.");
                return true;
            }
            return await _real.ApplyConfigurationAsync(config, ct).ConfigureAwait(false);
        }

        public async Task<bool> ApplyPollingRateAsync(int rateIndex, CancellationToken ct = default)
        {
            if (_forceSimulation || (!_real.IsConnected && _allowSimulationFallback))
            {
                AppendLog($"[EvoFox-Sim] Polling rate set to {EvoFoxCatalog.SupportedPollingRatesHz[Math.Clamp(rateIndex, 0, 3)]} Hz.");
                return true;
            }
            return await _real.SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildPollingRatePacket(rateIndex),
                $"PollingRate ({EvoFoxCatalog.SupportedPollingRatesHz[Math.Clamp(rateIndex, 0, 3)]} Hz)",
                ct).ConfigureAwait(false);
        }

        public async Task<bool> ApplyLedModeAsync(byte ledModeId, CancellationToken ct = default)
        {
            if (_forceSimulation || (!_real.IsConnected && _allowSimulationFallback))
            {
                AppendLog($"[EvoFox-Sim] LED mode set to {ledModeId}.");
                return true;
            }
            return await _real.SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildLedModePacket(ledModeId),
                $"LED Mode {ledModeId}",
                ct).ConfigureAwait(false);
        }

        public async Task<bool> ApplyDpiAsync(int stageIndex, int enabledCount, int dpiValue, CancellationToken ct = default)
        {
            if (_forceSimulation || (!_real.IsConnected && _allowSimulationFallback))
            {
                AppendLog($"[EvoFox-Sim] Active DPI Stage {stageIndex + 1} ({dpiValue} DPI).");
                return true;
            }
            return await _real.SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildDpiConfigPacket(stageIndex, enabledCount, EvoFoxBlazeProtocol.GetDpiStepIndex(dpiValue)),
                $"DPI Stage {stageIndex + 1} ({dpiValue} DPI)",
                ct).ConfigureAwait(false);
        }

        public async Task<bool> ApplyButtonMappingAsync(int buttonIndex, int actionCode, CancellationToken ct = default)
        {
            if (_forceSimulation || (!_real.IsConnected && _allowSimulationFallback))
            {
                AppendLog($"[EvoFox-Sim] Button K{buttonIndex} mapped to action {actionCode}.");
                return true;
            }
            return await _real.SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildButtonMapPacket(buttonIndex, actionCode),
                $"Button K{buttonIndex} -> Action {actionCode}",
                ct).ConfigureAwait(false);
        }

        public IReadOnlyList<string> GetDiagnosticsLogs()
        {
            lock (_logLock) return _logs.ToArray();
        }

        private void AppendLog(string line)
        {
            string stamped = $"{DateTime.Now:HH:mm:ss.fff} {line}";
            lock (_logLock)
            {
                _logs.Add(stamped);
                if (_logs.Count > 400) _logs.RemoveAt(0);
            }
            LogMessage?.Invoke(stamped);
        }

        private void EmitStatus()
        {
            CurrentStatus = BuildStatus();
            StatusChanged?.Invoke(CurrentStatus);
        }

        private PeripheralStatus BuildStatus()
        {
            bool realConnected = !_forceSimulation && _real.IsConnected;
            bool sim = _forceSimulation || (!realConnected && _allowSimulationFallback);
            var info = _real.DeviceInfo;
            var probe = _real.ProbeInfo;

            string msg = realConnected
                ? $"Connected · {info?.Product ?? "EvoFox Blaze"} (EEPROM {probe?.EepromSizeBytes ?? 4088}B)"
                : (_forceSimulation ? "Simulation Mode (User selected)" : (sim ? "EvoFox Blaze Not Connected · Simulation Fallback" : "EvoFox Blaze Not Connected"));

            return new PeripheralStatus
            {
                IsConnected = realConnected,
                IsSimulated = sim,
                StatusMessage = msg,
                Identity = new PeripheralIdentity
                {
                    DeviceId = "evofox-blaze",
                    DisplayName = "EvoFox Blaze Gaming Mouse",
                    Kind = PeripheralKind.Mouse,
                    VendorId = info != null ? $"0x{info.VendorId:X4}" : "0x30FA",
                    ProductId = info != null ? $"0x{info.ProductId:X4}" : "0x1440",
                    FirmwareVersion = info != null ? $"0x{info.VersionNumber:X4}" : (sim ? "0x0100 (Sim)" : "—"),
                    Manufacturer = info?.Manufacturer ?? "INSTANT",
                    ProductName = info?.Product ?? "USB Gaming Mouse",
                    HidInterfaceSummary = "UsagePage 0xFF01 / Usage 0x0001 (8B Feature)"
                },
                Capabilities = new PeripheralCapabilities
                {
                    SupportedFeatures = new[] { "6-Stage DPI (200-4800)", "Polling Rate (125-1000 Hz)", "8 Programmable Buttons", "16 RGB Lighting Modes", "Macros", "4 Profiles" },
                    OnboardProfileCount = 4,
                    MaxPollingRateHz = 1000,
                    SupportsPerKeyRgb = false,
                    SupportsMacros = true
                }
            };
        }

        public void Dispose() => _real.Dispose();
    }
}
