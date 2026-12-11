using System;
using System.Runtime.InteropServices;

namespace KeepAlive.Tray
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        // INPUT is a type tag followed by a union of mouse, keyboard and hardware input; only the mouse member is used.
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public MOUSEINPUT mi; }

        const uint INPUT_MOUSE = 0;
        const uint MOUSEEVENTF_MOVE = 0x0001;

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("kernel32.dll")]
        static extern uint GetTickCount();

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        /// <summary>Time since the last keyboard or mouse input in this session: what Teams and the lock screen go by.</summary>
        public static TimeSpan IdleTime()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked(GetTickCount() - info.dwTime)); // both wrap after 49.7 days
        }

        /// <summary>
        /// Sends a mouse movement of zero pixels. Windows counts it as input, which resets the idle time,
        /// but the cursor doesn't move and no key is pressed. Returns false if Windows refused it.
        /// </summary>
        public static bool NudgeInput()
        {
            var input = new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_MOVE } };
            return SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) == 1;
        }

        [Flags]
        enum ExecutionState : uint
        {
            SystemRequired = 0x00000001,
            DisplayRequired = 0x00000002,
            Continuous = 0x80000000,
        }

        [DllImport("kernel32.dll")]
        static extern ExecutionState SetThreadExecutionState(ExecutionState flags);

        /// <summary>
        /// Keeps the PC awake and the display on (true), or lets Windows apply its power settings again (false).
        /// Applies to the calling thread until changed, so always call it from the same, long-lived thread.
        /// </summary>
        public static void StayAwake(bool on) =>
            SetThreadExecutionState(on
                ? ExecutionState.Continuous | ExecutionState.SystemRequired | ExecutionState.DisplayRequired
                : ExecutionState.Continuous);

        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001, MOD_CONTROL = 0x0002, MOD_NOREPEAT = 0x4000;
        public static readonly IntPtr HWND_MESSAGE = new(-3);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
