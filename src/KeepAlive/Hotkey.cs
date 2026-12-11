using System;
using System.Windows.Interop;

namespace KeepAlive.Tray
{
    /// <summary>A system-wide shortcut, received through a hidden message-only window.</summary>
    sealed class Hotkey : IDisposable
    {
        const int Id = 1;
        readonly HwndSource _window;

        public string Text { get; }
        public bool Registered { get; }
        public event Action? Pressed;

        public Hotkey(uint modifiers, uint key, string text)
        {
            Text = text;
            _window = new HwndSource(new HwndSourceParameters("KeepAliveHotkey") { ParentWindow = Native.HWND_MESSAGE });
            _window.AddHook(WndProc);
            Registered = Native.RegisterHotKey(_window.Handle, Id, modifiers | Native.MOD_NOREPEAT, key);
            if (!Registered) Log.Write($"{text} is used by another app, so it can't turn KeepAlive on or off.");
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY && wParam == Id)
            {
                handled = true;
                Pressed?.Invoke();
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (Registered) Native.UnregisterHotKey(_window.Handle, Id);
            _window.Dispose();
        }
    }
}
