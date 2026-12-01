using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;
using RedDragon.Core.Models;
using DragonHub.Hardware.Native;

namespace RedDragon.Hardware
{
    public sealed class RealK630DeviceService : IK630DeviceService
    {
        private readonly SemaphoreSlim _ioLock = new(1, 1);
        private SafeFileHandle? _handle;
        private string _activePath = string.Empty;
        private RgbColor[]? _lastSentMatrix;
        private int _lastSentSlot = -1;
        private bool _disposed;

        public DeviceDiagnostics CurrentDiagnostics { get; private set; } = new()
        {
            IsConnected = false,
            IsSimulated = false,
            StatusMessage = "Searching for Redragon K630..."
        };

        public event Action<DeviceDiagnostics>? DiagnosticsChanged;
        public event Action<string>? LogMessage;

        public static List<HidDeviceCandidate> EnumerateSupportedDevices()
        {
            var results = new List<HidDeviceCandidate>();
            HidNative.HidD_GetHidGuid(out var hidGuid);
            IntPtr infoSet = HidNative.SetupDiGetClassDevs(
                ref hidGuid, null, IntPtr.Zero,
                HidNative.DIGCF_PRESENT | HidNative.DIGCF_DEVICEINTERFACE);

            if (infoSet == IntPtr.Zero || infoSet == new IntPtr(-1))
                return results;

            try
            {
                var ifData = new HidNative.SP_DEVICE_INTERFACE_DATA
                {
                    cbSize = (uint)Marshal.SizeOf<HidNative.SP_DEVICE_INTERFACE_DATA>()
                };

                uint index = 0;
                while (HidNative.SetupDiEnumDeviceInterfaces(infoSet, IntPtr.Zero, ref hidGuid, index++, ref ifData))
                {
                    uint reqSize = 0;
                    HidNative.SetupDiGetDeviceInterfaceDetail(infoSet, ref ifData, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
                    if (reqSize == 0) continue;

                    IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                        if (!HidNative.SetupDiGetDeviceInterfaceDetail(infoSet, ref ifData, detailBuf, reqSize, out _, IntPtr.Zero))
                            continue;

                        string path = Marshal.PtrToStringUni(IntPtr.Add(detailBuf, 4)) ?? string.Empty;
                        if (string.IsNullOrEmpty(path)) continue;

                        using var probe = HidNative.CreateFile(
                            path, 0,
                            HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE,
                            IntPtr.Zero, HidNative.OPEN_EXISTING, 0, IntPtr.Zero);

                        if (probe.IsInvalid) continue;

                        var attr = new HidNative.HIDD_ATTRIBUTES
                        {
                            Size = (uint)Marshal.SizeOf<HidNative.HIDD_ATTRIBUTES>()
                        };
                        if (!HidNative.HidD_GetAttributes(probe, ref attr)) continue;
                        if (!K630Protocol.IsSupportedVidPid(attr.VendorID, attr.ProductID)) continue;

                        if (!HidNative.HidD_GetPreparsedData(probe, out var ppData)) continue;
                        HidNative.HIDP_CAPS caps;
                        int status;
                        try
                        {
                            status = HidNative.HidP_GetCaps(ppData, out caps);
                        }
                        finally
                        {
                            HidNative.HidD_FreePreparsedData(ppData);
                        }

                        if (status <= 0) continue;
                        if (caps.UsagePage != K630Protocol.TargetUsagePage || caps.Usage != K630Protocol.TargetUsage)
                            continue;

                        var mfg = new StringBuilder(256);
                        var prod = new StringBuilder(256);
                        HidNative.HidD_GetManufacturerString(probe, mfg, 512);
                        HidNative.HidD_GetProductString(probe, prod, 512);

                        results.Add(new HidDeviceCandidate
                        {
                            DevicePath = path,
                            VendorId = attr.VendorID,
                            ProductId = attr.ProductID,
                            VersionNumber = attr.VersionNumber,
                            UsagePage = caps.UsagePage,
                            Usage = caps.Usage,
                            InputReportLength = caps.InputReportByteLength,
                            OutputReportLength = caps.OutputReportByteLength,
                            Manufacturer = mfg.ToString(),
                            ProductName = prod.ToString()
                        });
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }
            }
            finally
            {
                HidNative.SetupDiDestroyDeviceInfoList(infoSet);
            }

            return results;
        }

        public async Task<bool> ConnectAsync(CancellationToken ct = default)
        {
            await _ioLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                CloseHandleInternal();
                var candidates = EnumerateSupportedDevices();
                if (candidates.Count == 0)
                {
                    UpdateDiagnostics(new DeviceDiagnostics
                    {
                        IsConnected = false,
                        IsSimulated = false,
                        StatusMessage = "Redragon K630 not detected on USB."
                    });
                    return false;
                }

                var dev = candidates[0];
                var handle = HidNative.CreateFile(
                    dev.DevicePath,
                    HidNative.GENERIC_READ | HidNative.GENERIC_WRITE,
                    HidNative.FILE_SHARE_READ | HidNative.FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    HidNative.OPEN_EXISTING,
                    HidNative.FILE_FLAG_OVERLAPPED,
                    IntPtr.Zero);

                if (handle.IsInvalid)
                {
                    int err = Marshal.GetLastWin32Error();
                    Log($"Failed to open HID interface ({dev.DevicePath}): Win32 error {err}");
                    UpdateDiagnostics(new DeviceDiagnostics
                    {
                        IsConnected = false,
                        IsSimulated = false,
                        VendorId = dev.VendorId,
                        ProductId = dev.ProductId,
                        StatusMessage = $"Device found but could not open HID handle (Win32 {err})."
                    });
                    return false;
                }

                _handle = handle;
                _activePath = dev.DevicePath;
                _lastSentMatrix = null;
                _lastSentSlot = -1;

                // Query CMD 03 (Device Info & Supported Firmware Modes) inside transaction
                IReadOnlyList<byte> supportedModes = Array.Empty<byte>();
                ushort fwVersion = dev.VersionNumber;

                if (SendTransactionStep(K630Protocol.CmdBeginTransaction, 0, 0, default, out _))
                {
                    if (SendTransactionStep(K630Protocol.CmdReadDeviceInfo, 0x2C, 0, default, out var infoResp))
                    {
                        supportedModes = K630Protocol.ParseSupportedModes(infoResp);
                        if (infoResp.Length >= 18)
                        {
                            fwVersion = (ushort)(infoResp[16] | (infoResp[17] << 8));
                        }
                    }
                    SendTransactionStep(K630Protocol.CmdEndTransaction, 0, 0, default, out _);
                }

                Log($"Connected K630 VID=0x{dev.VendorId:X4} PID=0x{dev.ProductId:X4} FW=0x{fwVersion:X4}, modes=[{string.Join(",", supportedModes)}]");

                UpdateDiagnostics(new DeviceDiagnostics
                {
                    IsConnected = true,
                    IsSimulated = false,
                    VendorId = dev.VendorId,
                    ProductId = dev.ProductId,
                    FirmwareVersion = fwVersion,
                    Manufacturer = string.IsNullOrWhiteSpace(dev.Manufacturer) ? "Evision" : dev.Manufacturer,
                    ProductName = string.IsNullOrWhiteSpace(dev.ProductName) ? "Redragon K630 RGB" : dev.ProductName,
                    DevicePath = dev.DevicePath,
                    UsagePage = dev.UsagePage,
                    Usage = dev.Usage,
                    SupportedFirmwareModes = supportedModes,
                    StatusMessage = $"Connected Â· FW {fwVersion:X4}"
                });

                return true;
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task DisconnectAsync()
        {
            await _ioLock.WaitAsync().ConfigureAwait(false);
            try
            {
                CloseHandleInternal();
                UpdateDiagnostics(new DeviceDiagnostics
                {
                    IsConnected = false,
                    IsSimulated = false,
                    StatusMessage = "Disconnected"
                });
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task<HardwareProfileState?> ReadProfileStateAsync(int slotIndex, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            await _ioLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (!EnsureOpen()) return null;

                if (!SendTransactionStep(K630Protocol.CmdBeginTransaction, 0, 0, default, out _))
                    return HandleIoDisconnect<HardwareProfileState>();

                try
                {
                    ushort cfgOffset = (ushort)(slotIndex * K630Protocol.ProfileConfigStride);
                    if (!SendTransactionStep(K630Protocol.CmdReadProfileConfig, K630Protocol.ProfileConfigStride, cfgOffset, default, out var cfgResp))
                        return HandleIoDisconnect<HardwareProfileState>();

                    var matrixRgb = new Dictionary<int, RgbColor>(K630Layout.Keys.Count);
                    var matrixCache = new RgbColor[K630Layout.MatrixLedCount];
                    int totalBytes = K630Layout.MatrixLedCount * 3;

                    for (int byteOff = 0; byteOff < totalBytes; byteOff += K630Protocol.MaxRgbBytesPerPacket)
                    {
                        int chunkLen = Math.Min(K630Protocol.MaxRgbBytesPerPacket, totalBytes - byteOff);
                        ushort rgbOffset = (ushort)((slotIndex << 9) + byteOff);
                        if (!SendTransactionStep(K630Protocol.CmdReadPerKeyRgb, (byte)chunkLen, rgbOffset, default, out var rgbResp))
                            return HandleIoDisconnect<HardwareProfileState>();

                        for (int k = 0; k < chunkLen; k += 3)
                        {
                            int ledIdx = (byteOff + k) / 3;
                            if (ledIdx < K630Layout.MatrixLedCount)
                            {
                                var c = new RgbColor(rgbResp[8 + k], rgbResp[8 + k + 1], rgbResp[8 + k + 2]);
                                matrixCache[ledIdx] = c;
                                matrixRgb[ledIdx] = c;
                            }
                        }
                    }

                    _lastSentMatrix = matrixCache;
                    _lastSentSlot = slotIndex;

                    return K630Protocol.ParseProfileConfig(slotIndex, cfgResp.AsSpan(8, K630Protocol.ProfileConfigStride), matrixRgb);
                }
                finally
                {
                    SendTransactionStep(K630Protocol.CmdEndTransaction, 0, 0, default, out _);
                }
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task<bool> ApplyConfigurationAsync(LightingConfiguration config, bool writePerKeyBuffer, CancellationToken ct = default)
        {
            int slot = Math.Clamp(config.ActiveProfileSlot, 0, 2);
            await _ioLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (!EnsureOpen()) return false;

                if (!SendTransactionStep(K630Protocol.CmdBeginTransaction, 0, 0, default, out _))
                    return HandleIoDisconnect();

                try
                {
                    var patch = K630Protocol.BuildProfileLightingPatch(config);
                    ushort cfgOffset = (ushort)(slot * K630Protocol.ProfileConfigStride);
                    if (!SendTransactionStep(K630Protocol.CmdWriteProfileConfig, (byte)patch.Length, cfgOffset, patch, out _))
                        return HandleIoDisconnect();

                    // Also write USB report rate byte (+0x0F)
                    byte rateByte = (byte)Math.Clamp(config.UsbReportRateIndex, 0, 3);
                    if (!SendTransactionStep(K630Protocol.CmdWriteProfileConfig, 1, (ushort)(cfgOffset + K630Protocol.OffsetReportRate), new[] { rateByte }, out _))
                        return HandleIoDisconnect();

                    if (writePerKeyBuffer)
                    {
                        var fullMatrix = BuildMatrixFromKeyColors(config.PerKeyColors);
                        var prev = (_lastSentSlot == slot) ? _lastSentMatrix : null;
                        var batches = K630Protocol.BuildRgbWriteBatches(slot, fullMatrix, prev);
                        foreach (var (offset, payload) in batches)
                        {
                            if (!SendTransactionStep(K630Protocol.CmdWritePerKeyRgb, (byte)payload.Length, offset, payload, out _))
                                return HandleIoDisconnect();
                        }
                        _lastSentMatrix = fullMatrix;
                        _lastSentSlot = slot;
                    }

                    return true;
                }
                finally
                {
                    SendTransactionStep(K630Protocol.CmdEndTransaction, 0, 0, default, out _);
                }
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task<bool> StreamPerKeyFrameAsync(int slotIndex, IReadOnlyDictionary<string, RgbColor> keyColors, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            if (!await _ioLock.WaitAsync(15, ct).ConfigureAwait(false))
                return false; // Drop frame gracefully if bus is busy

            try
            {
                if (!EnsureOpen()) return false;

                var fullMatrix = BuildMatrixFromKeyColors(keyColors);
                var prev = (_lastSentSlot == slotIndex) ? _lastSentMatrix : null;
                var batches = K630Protocol.BuildRgbWriteBatches(slotIndex, fullMatrix, prev);
                if (batches.Count == 0) return true;

                if (!SendTransactionStep(K630Protocol.CmdBeginTransaction, 0, 0, default, out _))
                    return HandleIoDisconnect();

                try
                {
                    foreach (var (offset, payload) in batches)
                    {
                        if (!SendTransactionStep(K630Protocol.CmdWritePerKeyRgb, (byte)payload.Length, offset, payload, out _))
                            return HandleIoDisconnect();
                    }
                    _lastSentMatrix = fullMatrix;
                    _lastSentSlot = slotIndex;
                    return true;
                }
                finally
                {
                    SendTransactionStep(K630Protocol.CmdEndTransaction, 0, 0, default, out _);
                }
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async Task<bool> SetBrightnessAsync(int slotIndex, int brightness, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            byte val = (byte)Math.Clamp(brightness, 0, 4);
            return await WriteSingleProfileByteAsync(slotIndex, K630Protocol.OffsetBrightness, val, ct).ConfigureAwait(false);
        }

        public async Task<bool> SetSpeedAsync(int slotIndex, int speedUi, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            byte hwVal = (byte)(4 - Math.Clamp(speedUi, 0, 4));
            return await WriteSingleProfileByteAsync(slotIndex, K630Protocol.OffsetSpeed, hwVal, ct).ConfigureAwait(false);
        }

        public async Task<bool> SetReportRateAsync(int slotIndex, int rateIndex, CancellationToken ct = default)
        {
            slotIndex = Math.Clamp(slotIndex, 0, 2);
            byte val = (byte)Math.Clamp(rateIndex, 0, 3);
            return await WriteSingleProfileByteAsync(slotIndex, K630Protocol.OffsetReportRate, val, ct).ConfigureAwait(false);
        }

        public async Task<bool> RestoreDefaultLightingAsync(int slotIndex, CancellationToken ct = default)
        {
            var def = new LightingConfiguration
            {
                ActiveProfileSlot = Math.Clamp(slotIndex, 0, 2),
                HardwareModeId = 1,
                Brightness = 4,
                Speed = 2,
                DirectionLeft = false,
                Colorful = true,
                PrimaryColor = RgbColor.RedragonRed,
                UsbReportRateIndex = 3
            };
            _lastSentMatrix = null;
            return await ApplyConfigurationAsync(def, writePerKeyBuffer: true, ct).ConfigureAwait(false);
        }

        public void ResetFrameCache()
        {
            _lastSentMatrix = null;
            _lastSentSlot = -1;
        }

        private async Task<bool> WriteSingleProfileByteAsync(int slotIndex, int fieldOffset, byte value, CancellationToken ct)
        {
            await _ioLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (!EnsureOpen()) return false;
                if (!SendTransactionStep(K630Protocol.CmdBeginTransaction, 0, 0, default, out _))
                    return HandleIoDisconnect();

                try
                {
                    ushort offset = (ushort)(slotIndex * K630Protocol.ProfileConfigStride + fieldOffset);
                    if (!SendTransactionStep(K630Protocol.CmdWriteProfileConfig, 1, offset, new[] { value }, out _))
                        return HandleIoDisconnect();
                    return true;
                }
                finally
                {
                    SendTransactionStep(K630Protocol.CmdEndTransaction, 0, 0, default, out _);
                }
            }
            finally
            {
                _ioLock.Release();
            }
        }

        private static RgbColor[] BuildMatrixFromKeyColors(IReadOnlyDictionary<string, RgbColor> keyColors)
        {
            var matrix = new RgbColor[K630Layout.MatrixLedCount];
            foreach (var key in K630Layout.Keys)
            {
                if (keyColors.TryGetValue(key.Id, out var c))
                    matrix[key.LedIndex] = c;
            }
            return matrix;
        }

        private bool EnsureOpen() => !_disposed && _handle != null && !_handle.IsInvalid && !_handle.IsClosed;

        private bool SendTransactionStep(byte cmd, byte len, ushort offset, ReadOnlySpan<byte> payload, out byte[] response)
        {
            response = new byte[K630Protocol.ReportSize];
            if (!EnsureOpen()) return false;

            var pkt = K630Protocol.BuildPacket(cmd, len, offset, payload);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (!EnsureOpen()) return false;
                if (!WriteReportOverlapped(pkt, 500)) continue;
                if (!ReadReportOverlapped(response, 500)) continue;
                if (K630Protocol.IsSuccessResponse(response, out var err))
                    return true;
                Log($"HID cmd 0x{cmd:X2} attempt {attempt + 1}: {err}");
            }
            return false;
        }

        private unsafe bool WriteReportOverlapped(byte[] buffer, int timeoutMs)
        {
            if (!EnsureOpen()) return false;
            try
            {
                using var evt = new ManualResetEvent(false);
                var ov = new NativeOverlapped { EventHandle = evt.SafeWaitHandle.DangerousGetHandle() };

                fixed (byte* pBuf = buffer)
                {
                    if (!HidNative.WriteFile(_handle!, pBuf, (uint)buffer.Length, out _, &ov))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != HidNative.ERROR_IO_PENDING) return false;
                        if (!evt.WaitOne(timeoutMs))
                        {
                            HidNative.CancelIoEx(_handle!, IntPtr.Zero);
                            HidNative.GetOverlappedResult(_handle!, &ov, out _, true);
                            return false;
                        }
                        return HidNative.GetOverlappedResult(_handle!, &ov, out uint written, false) && written == buffer.Length;
                    }
                    return true;
                }
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        private unsafe bool ReadReportOverlapped(byte[] buffer, int timeoutMs)
        {
            if (!EnsureOpen()) return false;
            try
            {
                using var evt = new ManualResetEvent(false);
                var ov = new NativeOverlapped { EventHandle = evt.SafeWaitHandle.DangerousGetHandle() };

                fixed (byte* pBuf = buffer)
                {
                    if (!HidNative.ReadFile(_handle!, pBuf, (uint)buffer.Length, out uint read, &ov))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != HidNative.ERROR_IO_PENDING) return false;
                        if (!evt.WaitOne(timeoutMs))
                        {
                            HidNative.CancelIoEx(_handle!, IntPtr.Zero);
                            HidNative.GetOverlappedResult(_handle!, &ov, out _, true);
                            return false;
                        }
                        return HidNative.GetOverlappedResult(_handle!, &ov, out read, false) && read == buffer.Length;
                    }
                    return read == buffer.Length;
                }
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }

        private T? HandleIoDisconnect<T>() where T : class
        {
            HandleIoDisconnect();
            return null;
        }

        private bool HandleIoDisconnect()
        {
            Log("USB HID I/O failed; marking device disconnected.");
            CloseHandleInternal();
            UpdateDiagnostics(new DeviceDiagnostics
            {
                IsConnected = false,
                IsSimulated = false,
                StatusMessage = "Disconnected (USB I/O interrupted)"
            });
            return false;
        }

        private void CloseHandleInternal()
        {
            if (_handle != null)
            {
                _handle.Dispose();
                _handle = null;
            }
            _activePath = string.Empty;
        }

        private void UpdateDiagnostics(DeviceDiagnostics diag)
        {
            CurrentDiagnostics = diag;
            DiagnosticsChanged?.Invoke(diag);
        }

        private void Log(string msg) => LogMessage?.Invoke($"[{DateTime.Now:HH:mm:ss}] {msg}");

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CloseHandleInternal();
            _ioLock.Dispose();
        }
    }
}

