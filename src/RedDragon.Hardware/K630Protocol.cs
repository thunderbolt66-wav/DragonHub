using System;
using System.Collections.Generic;
using RedDragon.Core.Models;

namespace RedDragon.Hardware
{
    public static class K630Protocol
    {
        public const int ReportSize = 64;
        public const byte ReportId = 0x04;

        public const ushort VendorIdEvision = 0x320F;
        public const ushort ProductIdEvision = 0x5000;

        public const ushort VendorIdSonixLegacy = 0x0C45;
        public const ushort ProductIdSonixLegacy = 0x5004;

        public const ushort TargetUsagePage = 0xFF1C;
        public const ushort TargetUsage = 0x0092;

        public const int ProfileConfigStride = 0x2A; // 42 bytes
        public const int ProfileRgbStride = 0x200;   // 512 bytes per profile slot
        public const int MaxRgbBytesPerPacket = 0x36; // 54 bytes = 18 LEDs

        // Profile field offsets inside the 42-byte profile block
        public const int OffsetMode = 0x00;
        public const int OffsetBrightness = 0x01;
        public const int OffsetSpeed = 0x02;
        public const int OffsetDirection = 0x03;
        public const int OffsetColorful = 0x04;
        public const int OffsetColorR = 0x05;
        public const int OffsetColorG = 0x06;
        public const int OffsetColorB = 0x07;
        public const int OffsetAux = 0x08;
        public const int OffsetReportRate = 0x0F;

        public const byte CmdBeginTransaction = 0x01;
        public const byte CmdEndTransaction = 0x02;
        public const byte CmdReadDeviceInfo = 0x03;
        public const byte CmdReadProfileConfig = 0x05;
        public const byte CmdWriteProfileConfig = 0x06;
        public const byte CmdReadPerKeyRgb = 0x10;
        public const byte CmdWritePerKeyRgb = 0x11;

        public static bool IsSupportedVidPid(ushort vid, ushort pid) =>
            (vid == VendorIdEvision && pid == ProductIdEvision) ||
            (vid == VendorIdSonixLegacy && pid == ProductIdSonixLegacy);

        public static byte[] BuildPacket(byte command, byte length, ushort offset, ReadOnlySpan<byte> payload = default)
        {
            var pkt = new byte[ReportSize];
            pkt[0] = ReportId;
            pkt[3] = command;
            pkt[4] = length;
            pkt[5] = (byte)(offset & 0xFF);
            pkt[6] = (byte)((offset >> 8) & 0xFF);
            pkt[7] = 0x00;

            if (!payload.IsEmpty)
            {
                int copyLen = Math.Min(payload.Length, ReportSize - 8);
                payload[..copyLen].CopyTo(pkt.AsSpan(8));
            }

            int sum = 0;
            for (int i = 3; i < ReportSize; i++)
                sum += pkt[i];

            pkt[1] = (byte)(sum & 0xFF);
            pkt[2] = (byte)((sum >> 8) & 0xFF);
            return pkt;
        }

        public static bool IsSuccessResponse(ReadOnlySpan<byte> resp, out string error)
        {
            if (resp.Length < ReportSize)
            {
                error = "Short HID response.";
                return false;
            }
            if (resp[0] != ReportId)
            {
                error = $"Unexpected report ID 0x{resp[0]:X2}.";
                return false;
            }
            byte status = resp[7];
            if (status == 0xFF)
            {
                error = "Device returned busy/rejected status (0xFF).";
                return false;
            }
            if (status == 0xFE)
            {
                error = "Device returned protocol error status (0xFE).";
                return false;
            }
            error = string.Empty;
            return true;
        }

        public static IReadOnlyList<byte> ParseSupportedModes(ReadOnlySpan<byte> cmd03Response)
        {
            var modes = new List<byte>();
            // Supported modes list starts at payload offset +16 (response byte 24) up to byte 51
            for (int i = 24; i < 52 && i < cmd03Response.Length; i++)
            {
                byte m = cmd03Response[i];
                if (m != 0 && !modes.Contains(m))
                    modes.Add(m);
            }
            return modes.AsReadOnly();
        }

        public static HardwareProfileState ParseProfileConfig(int slotIndex, ReadOnlySpan<byte> payload42, Dictionary<int, RgbColor> matrixRgb)
        {
            byte mode = payload42[OffsetMode];
            int brightness = Math.Clamp((int)payload42[OffsetBrightness], 0, 4);
            int hwSpeed = Math.Clamp((int)payload42[OffsetSpeed], 0, 4);
            int uiSpeed = 4 - hwSpeed;
            bool dirLeft = payload42[OffsetDirection] != 0;
            bool colorful = payload42[OffsetColorful] != 0;
            var color = new RgbColor(payload42[OffsetColorR], payload42[OffsetColorG], payload42[OffsetColorB]);
            int reportRate = Math.Clamp((int)payload42[OffsetReportRate], 0, 3);

            return new HardwareProfileState
            {
                SlotIndex = slotIndex,
                ModeId = mode,
                Brightness = brightness,
                SpeedUi = uiSpeed,
                DirectionLeft = dirLeft,
                Colorful = colorful,
                PrimaryColor = color,
                UsbReportRateIndex = reportRate,
                MatrixRgb = matrixRgb
            };
        }

        public static byte[] BuildProfileLightingPatch(LightingConfiguration config)
        {
            // Bytes +0x00 .. +0x07 of the 42-byte profile block:
            // [Mode, Brightness, HwSpeed, Direction, Colorful, R, G, B]
            byte hwSpeed = (byte)(4 - Math.Clamp(config.Speed, 0, 4));
            return new byte[]
            {
                config.HardwareModeId,
                (byte)Math.Clamp(config.Brightness, 0, 4),
                hwSpeed,
                config.DirectionLeft ? (byte)0xFF : (byte)0x00,
                config.Colorful ? (byte)0x01 : (byte)0x00,
                config.PrimaryColor.R,
                config.PrimaryColor.G,
                config.PrimaryColor.B
            };
        }

        /// <summary>
        /// Groups changed LED indices into contiguous packets of up to 18 LEDs (54 bytes) each.
        /// </summary>
        public static List<(ushort Offset, byte[] Payload)> BuildRgbWriteBatches(
            int profileSlot,
            ReadOnlySpan<RgbColor> newMatrix,
            RgbColor[]? previousMatrix)
        {
            var batches = new List<(ushort, byte[])>();
            var dirtyIndices = new List<int>(64);

            for (int i = 0; i < K630Layout.MatrixLedCount; i++)
            {
                if (previousMatrix == null || !newMatrix[i].Equals(previousMatrix[i]))
                    dirtyIndices.Add(i);
            }

            if (dirtyIndices.Count == 0) return batches;

            int idx = 0;
            while (idx < dirtyIndices.Count)
            {
                int startLed = dirtyIndices[idx];
                int endLed = startLed;
                int cursor = idx + 1;

                // Merge small gaps <= 2 LEDs inside the same 18-LED window to minimize USB roundtrips
                while (cursor < dirtyIndices.Count && (dirtyIndices[cursor] - startLed) < 18)
                {
                    endLed = dirtyIndices[cursor];
                    cursor++;
                }

                int count = endLed - startLed + 1;
                var payload = new byte[count * 3];
                for (int k = 0; k < count; k++)
                {
                    var c = newMatrix[startLed + k];
                    payload[k * 3] = c.R;
                    payload[k * 3 + 1] = c.G;
                    payload[k * 3 + 2] = c.B;
                }

                ushort offset = (ushort)((profileSlot << 9) + startLed * 3);
                batches.Add((offset, payload));
                idx = cursor;
            }

            return batches;
        }
    }
}
