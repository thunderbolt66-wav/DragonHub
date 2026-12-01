using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace DragonHub.Hardware.Native
{
    public enum ControllerFamily
    {
        None = 0,
        Xbox = 1,
        PlayStation = 2
    }

    public sealed class DetectedControllerInfo
    {
        public bool IsConnected { get; init; }
        public ControllerFamily Family { get; init; }
        public int XInputSlot { get; init; } = -1;
        public string DisplayName { get; init; } = "No Controller";
        public string FamilyLabel => Family switch
        {
            ControllerFamily.PlayStation => "PlayStation",
            ControllerFamily.Xbox => "Xbox",
            _ => "None"
        };
    }

    public static class XInputNative
    {
        public const int ERROR_SUCCESS = 0;

        [Flags]
        public enum GamepadButtons : ushort
        {
            None = 0,
            DPadUp = 0x0001,
            DPadDown = 0x0002,
            DPadLeft = 0x0004,
            DPadRight = 0x0008,
            Start = 0x0010,
            Back = 0x0020,
            LeftThumb = 0x0040,
            RightThumb = 0x0080,
            LeftShoulder = 0x0100,
            RightShoulder = 0x0200,
            A = 0x1000,
            B = 0x2000,
            X = 0x4000,
            Y = 0x8000
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_VIBRATION
        {
            public ushort wLeftMotorSpeed;
            public ushort wRightMotorSpeed;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XINPUT_BATTERY_INFORMATION
        {
            public byte BatteryType;
            public byte BatteryLevel;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        public static extern int XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);

        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
        public static extern int XInputSetState(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetBatteryInformation")]
        public static extern int XInputGetBatteryInformation(uint dwUserIndex, byte devType, out XINPUT_BATTERY_INFORMATION pBatteryInformation);

        public static DetectedControllerInfo DetectConnectedController(int preferredSlot = 0)
        {
            // 1. Check HID gamepads/joysticks for Sony PlayStation vs Microsoft Xbox
            var hidPads = HidNative.EnumerateHidInterfaces()
                .Where(i => i.UsagePage == 0x0001 && (i.Usage == 0x0005 || i.Usage == 0x0004))
                .ToList();

            var sony = hidPads.FirstOrDefault(i =>
                i.VendorId == 0x054C ||
                i.Product.Contains("DualSense", StringComparison.OrdinalIgnoreCase) ||
                i.Product.Contains("DualShock", StringComparison.OrdinalIgnoreCase));

            int activeSlot = -1;
            if (XInputGetState((uint)Math.Clamp(preferredSlot, 0, 3), out _) == ERROR_SUCCESS)
            {
                activeSlot = Math.Clamp(preferredSlot, 0, 3);
            }
            else
            {
                for (uint s = 0; s < 4; s++)
                {
                    if (XInputGetState(s, out _) == ERROR_SUCCESS)
                    {
                        activeSlot = (int)s;
                        break;
                    }
                }
            }

            if (sony != null)
            {
                string psName = sony.ProductId switch
                {
                    0x0CE6 => "DualSense (PS5)",
                    0x0DF2 => "DualSense Edge (PS5)",
                    0x09CC or 0x05C4 => "DualShock 4 (PS4)",
                    0x0268 => "DualShock 3 (PS3)",
                    _ => string.IsNullOrWhiteSpace(sony.Product) ? "PlayStation Controller" : sony.Product
                };
                return new DetectedControllerInfo
                {
                    IsConnected = true,
                    Family = ControllerFamily.PlayStation,
                    XInputSlot = activeSlot,
                    DisplayName = psName
                };
            }

            var xboxHid = hidPads.FirstOrDefault(i =>
                i.VendorId == 0x045E ||
                i.Product.Contains("Xbox", StringComparison.OrdinalIgnoreCase));

            if (activeSlot >= 0 || xboxHid != null)
            {
                string xbName = xboxHid != null && !string.IsNullOrWhiteSpace(xboxHid.Product)
                    ? xboxHid.Product
                    : $"Xbox Controller (P{Math.Max(1, activeSlot + 1)})";
                return new DetectedControllerInfo
                {
                    IsConnected = true,
                    Family = ControllerFamily.Xbox,
                    XInputSlot = activeSlot,
                    DisplayName = xbName
                };
            }

            if (hidPads.Count > 0)
            {
                var pad = hidPads[0];
                return new DetectedControllerInfo
                {
                    IsConnected = true,
                    Family = ControllerFamily.Xbox,
                    XInputSlot = activeSlot,
                    DisplayName = string.IsNullOrWhiteSpace(pad.Product) ? "Generic HID Gamepad" : pad.Product
                };
            }

            return new DetectedControllerInfo { IsConnected = false, Family = ControllerFamily.None };
        }
    }

    public static class SystemInputNative
    {
        private const uint SPI_GETMOUSESPEED = 0x0070;
        private const uint SPI_SETMOUSESPEED = 0x0071;
        private const uint SPI_GETWHEELSCROLLLINES = 0x0068;
        private const uint SPI_SETWHEELSCROLLLINES = 0x0069;
        private const uint SPI_GETKEYBOARDSPEED = 0x000A;
        private const uint SPI_SETKEYBOARDSPEED = 0x000B;
        private const uint SPI_GETKEYBOARDDELAY = 0x0016;
        private const uint SPI_SETKEYBOARDDELAY = 0x0017;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDCHANGE = 0x02;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref int pvParam, uint fWinIni);

        [DllImport("user32.dll")]
        public static extern uint GetDoubleClickTime();

        [DllImport("user32.dll")]
        public static extern bool SetDoubleClickTime(uint uInterval);

        public static int GetMouseSpeed()
        {
            int val = 10;
            SystemParametersInfo(SPI_GETMOUSESPEED, 0, ref val, 0);
            return Math.Clamp(val, 1, 20);
        }

        public static void SetMouseSpeed(int speed)
        {
            int val = Math.Clamp(speed, 1, 20);
            SystemParametersInfo(SPI_SETMOUSESPEED, 0, (IntPtr)val, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        public static int GetWheelScrollLines()
        {
            int val = 3;
            SystemParametersInfo(SPI_GETWHEELSCROLLLINES, 0, ref val, 0);
            return Math.Clamp(val, 1, 20);
        }

        public static void SetWheelScrollLines(int lines)
        {
            uint val = (uint)Math.Clamp(lines, 1, 20);
            SystemParametersInfo(SPI_SETWHEELSCROLLLINES, val, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        public static int GetKeyboardSpeed()
        {
            int val = 31;
            SystemParametersInfo(SPI_GETKEYBOARDSPEED, 0, ref val, 0);
            return Math.Clamp(val, 0, 31);
        }

        public static void SetKeyboardSpeed(int speed)
        {
            uint val = (uint)Math.Clamp(speed, 0, 31);
            SystemParametersInfo(SPI_SETKEYBOARDSPEED, val, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        public static int GetKeyboardDelay()
        {
            int val = 1;
            SystemParametersInfo(SPI_GETKEYBOARDDELAY, 0, ref val, 0);
            return Math.Clamp(val, 0, 3);
        }

        public static void SetKeyboardDelay(int delay)
        {
            uint val = (uint)Math.Clamp(delay, 0, 3);
            SystemParametersInfo(SPI_SETKEYBOARDDELAY, val, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }
    }
}
