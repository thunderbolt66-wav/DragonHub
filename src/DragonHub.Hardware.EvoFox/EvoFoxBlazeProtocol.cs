using System;
using DragonHub.Core.Models;

namespace DragonHub.Hardware.EvoFox
{
    public sealed class EvoFoxProbeInfo
    {
        public byte SensorId { get; init; }
        public int EepromSizeBytes { get; init; }
        public string RawHex { get; init; } = string.Empty;
    }

    public static class EvoFoxBlazeProtocol
    {
        public const int FeatureReportSize = 8;
        public const byte ReportId = 0x07;

        public const ushort VendorId = 0x30FA;
        public const ushort ProductId = 0x1440;
        public const ushort ControlUsagePage = 0xFF01;
        public const ushort ControlUsage = 0x0001;

        public const byte CmdDpiConfig = 0x09;
        public const byte CmdPollingRate = 0x0A;
        public const byte CmdMacroConfig = 0x0B;
        public const byte CmdButtonMap = 0x10;
        public const byte CmdLedMode = 0x11;
        public const byte CmdLedColor = 0x12;
        public const byte CmdEepromRw = 0x18;

        public static bool IsSupportedVidPid(ushort vid, ushort pid) =>
            vid == VendorId && pid == ProductId;

        public static EvoFoxProbeInfo ParseProbeResponse(ReadOnlySpan<byte> report)
        {
            if (report.Length < FeatureReportSize)
                return new EvoFoxProbeInfo();

            int eepromBytes = (report[6] & 0x02) != 0 ? 0x0FF8 : 0x07F8;
            return new EvoFoxProbeInfo
            {
                SensorId = report[2],
                EepromSizeBytes = eepromBytes,
                RawHex = BitConverter.ToString(report.ToArray()).Replace("-", " ")
            };
        }

        public static byte[] BuildPollingRatePacket(int rateIndex)
        {
            byte clamped = (byte)Math.Clamp(rateIndex, 0, 3);
            return new byte[] { ReportId, CmdPollingRate, clamped, 0x00, 0x00, 0x00, 0x00, 0x00 };
        }

        public static byte[] BuildLedModePacket(byte ledModeId)
        {
            byte mode = (byte)Math.Clamp((int)ledModeId, 1, 16);
            return new byte[] { ReportId, CmdLedMode, mode, 0x00, 0x00, 0x00, 0x00, 0x00 };
        }

        public static byte[] BuildDpiConfigPacket(int activeStageIndex, int stageCount, int dpiStepIndex)
        {
            // Mirrors Gaming Mouse 3.0.exe @ 0x42f3b0 (Cmd 0x09)
            byte b2 = (byte)((Math.Clamp(activeStageIndex, 0, 5) & 0x0F));
            byte b3 = (byte)((Math.Clamp(stageCount, 1, 6) & 0x07) << 4);
            byte b4 = (byte)Math.Clamp(dpiStepIndex, 0, 31);
            return new byte[] { ReportId, CmdDpiConfig, b2, b3, b4, 0x00, 0x00, 0x00 };
        }

        public static byte[] BuildButtonMapPacket(int buttonIndex, int actionCode)
        {
            byte btn = (byte)Math.Clamp(buttonIndex - 1, 0, 7);
            byte code = (byte)Math.Clamp(actionCode, 0, 255);
            return new byte[] { ReportId, CmdButtonMap, btn, code, 0x00, 0x00, 0x00, 0x00 };
        }

        public static int GetDpiStepIndex(int dpiValue)
        {
            for (int i = 0; i < EvoFoxCatalog.SupportedDpiSteps.Count; i++)
            {
                if (EvoFoxCatalog.SupportedDpiSteps[i] == dpiValue)
                    return i;
            }
            return 3; // 800 DPI default
        }
    }
}
