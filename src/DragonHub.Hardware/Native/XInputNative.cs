using System;
using System.Runtime.InteropServices;

namespace DragonHub.Hardware.Native
{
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
