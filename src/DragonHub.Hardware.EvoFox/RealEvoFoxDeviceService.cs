using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DragonHub.Core.Models;
using DragonHub.Hardware.Native;
using Microsoft.Win32.SafeHandles;

namespace DragonHub.Hardware.EvoFox
{
    public sealed class RealEvoFoxDeviceService : IDisposable
    {
        private readonly SemaphoreSlim _ioLock = new(1, 1);
        private string? _controlDevicePath;
        private HidNative.HidInterfaceInfo? _deviceInfo;
        private EvoFoxProbeInfo? _probeInfo;

        public bool IsConnected { get; private set; }
        public HidNative.HidInterfaceInfo? DeviceInfo => _deviceInfo;
        public EvoFoxProbeInfo? ProbeInfo => _probeInfo;

        public event Action<string>? LogMessage;

        public async Task<bool> ConnectAsync(CancellationToken ct = default)
        {
            await _ioLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var interfaces = HidNative.EnumerateHidInterfaces();
                var ctrl = interfaces.FirstOrDefault(i =>
                    EvoFoxBlazeProtocol.IsSupportedVidPid(i.VendorId, i.ProductId) &&
                    i.UsagePage == EvoFoxBlazeProtocol.ControlUsagePage &&
                    i.Usage == EvoFoxBlazeProtocol.ControlUsage &&
                    i.FeatureReportLength >= EvoFoxBlazeProtocol.FeatureReportSize);

                if (ctrl == null)
                {
                    IsConnected = false;
                    _controlDevicePath = null;
                    _deviceInfo = null;
                    _probeInfo = null;
                    Log("EvoFox Blaze HID control interface (VID_30FA / PID_1440 / UP 0xFF01) not found.");
                    return false;
                }

                using var handle = OpenControlHandle(ctrl.DevicePath);
                if (handle.IsInvalid)
                {
                    IsConnected = false;
                    Log("Found EvoFox Blaze interface, but CreateFile failed.");
                    return false;
                }

                var report = new byte[EvoFoxBlazeProtocol.FeatureReportSize];
                report[0] = EvoFoxBlazeProtocol.ReportId;
                bool ok = HidNative.HidD_GetFeature(handle, report, (uint)report.Length);
                if (!ok)
                {
                    IsConnected = false;
                    Log("EvoFox Blaze HidD_GetFeature(0x07) probe failed.");
                    return false;
                }

                _controlDevicePath = ctrl.DevicePath;
                _deviceInfo = ctrl;
                _probeInfo = EvoFoxBlazeProtocol.ParseProbeResponse(report);
                IsConnected = true;

                Log($"Connected EvoFox Blaze ({ctrl.Manufacturer} {ctrl.Product}) VID=0x{ctrl.VendorId:X4} PID=0x{ctrl.ProductId:X4} VER=0x{ctrl.VersionNumber:X4} Probe=[{_probeInfo.RawHex}] EEPROM={_probeInfo.EepromSizeBytes}B.");
                return true;
            }
            catch (Exception ex)
            {
                IsConnected = false;
                Log($"EvoFox Blaze connect error: {ex.Message}");
                return false;
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task<bool> SendFeaturePacketAsync(byte[] packet, string description, CancellationToken ct = default)
        {
            if (packet.Length != EvoFoxBlazeProtocol.FeatureReportSize)
                throw new ArgumentException("EvoFox feature packet must be 8 bytes.", nameof(packet));

            await _ioLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (!IsConnected || string.IsNullOrEmpty(_controlDevicePath))
                {
                    Log($"Cannot send '{description}': EvoFox Blaze is disconnected.");
                    return false;
                }

                using var handle = OpenControlHandle(_controlDevicePath);
                if (handle.IsInvalid)
                {
                    IsConnected = false;
                    Log($"Lost EvoFox Blaze handle during '{description}'.");
                    return false;
                }

                bool ok = HidNative.HidD_SetFeature(handle, packet, (uint)packet.Length);
                if (!ok)
                {
                    Log($"HidD_SetFeature failed for '{description}' [{BitConverter.ToString(packet)}].");
                    return false;
                }

                Log($"Sent '{description}': [{BitConverter.ToString(packet)}]");
                return true;
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task<bool> ApplyConfigurationAsync(EvoFoxConfiguration config, CancellationToken ct = default)
        {
            bool ok1 = await SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildPollingRatePacket(config.PollingRateIndex),
                $"PollingRate ({EvoFoxCatalog.SupportedPollingRatesHz[Math.Clamp(config.PollingRateIndex, 0, 3)]} Hz)",
                ct).ConfigureAwait(false);

            int activeIdx = Math.Clamp(config.ActiveDpiStage, 0, config.DpiStages.Count - 1);
            int dpiVal = config.DpiStages[activeIdx].DpiValue;
            int enabledCount = config.DpiStages.Count(d => d.Enabled);
            bool ok2 = await SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildDpiConfigPacket(activeIdx, Math.Max(1, enabledCount), EvoFoxBlazeProtocol.GetDpiStepIndex(dpiVal)),
                $"DPI Stage {activeIdx + 1} ({dpiVal} DPI)",
                ct).ConfigureAwait(false);

            bool ok3 = await SendFeaturePacketAsync(
                EvoFoxBlazeProtocol.BuildLedModePacket(config.LedModeId),
                $"LED Mode {config.LedModeId}",
                ct).ConfigureAwait(false);

            return ok1 && ok2 && ok3;
        }

        private static SafeFileHandle OpenControlHandle(string path) =>
            HidNative.CreateFile(
                path,
                HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE,
                IntPtr.Zero,
                HidNative.OPEN_EXISTING,
                0,
                IntPtr.Zero);

        private void Log(string message) => LogMessage?.Invoke($"[EvoFox] {message}");

        public void Dispose() => _ioLock.Dispose();
    }
}
