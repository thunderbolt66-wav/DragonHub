using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DragonHub.App.Services
{
    public sealed class MouseHookService : IDisposable
    {
        private const int WH_MOUSE_LL = 14;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_XBUTTONDOWN = 0x020B;
        private const int WM_XBUTTONUP = 0x020C;

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public int x;
            public int y;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private IntPtr _hookId = IntPtr.Zero;
        private readonly LowLevelMouseProc _proc;

        public event Action<int, bool>? MouseButtonChanged;

        public MouseHookService()
        {
            _proc = HookCallback;
        }

        public void SetEnabled(bool enabled)
        {
            if (enabled && _hookId == IntPtr.Zero)
            {
                using var curProc = Process.GetCurrentProcess();
                using var curMod = curProc.MainModule;
                IntPtr hMod = curMod != null ? GetModuleHandle(curMod.ModuleName) : IntPtr.Zero;
                _hookId = SetWindowsHookEx(WH_MOUSE_LL, _proc, hMod, 0);
            }
            else if (!enabled && _hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                switch (msg)
                {
                    case WM_LBUTTONDOWN: MouseButtonChanged?.Invoke(1, true); break;
                    case WM_LBUTTONUP: MouseButtonChanged?.Invoke(1, false); break;
                    case WM_RBUTTONDOWN: MouseButtonChanged?.Invoke(2, true); break;
                    case WM_RBUTTONUP: MouseButtonChanged?.Invoke(2, false); break;
                    case WM_MBUTTONDOWN: MouseButtonChanged?.Invoke(3, true); break;
                    case WM_MBUTTONUP: MouseButtonChanged?.Invoke(3, false); break;
                    case WM_XBUTTONDOWN:
                    case WM_XBUTTONUP:
                        var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                        int xBtn = (int)((data.mouseData >> 16) & 0xFFFF);
                        bool down = msg == WM_XBUTTONDOWN;
                        if (xBtn == 1) MouseButtonChanged?.Invoke(5, down); // Backward (K5)
                        else if (xBtn == 2) MouseButtonChanged?.Invoke(4, down); // Forward (K4)
                        break;
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        public void Dispose() => SetEnabled(false);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);
    }
}
