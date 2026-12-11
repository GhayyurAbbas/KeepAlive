using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace KeepAlive.Tray
{
    /// <summary>
    /// Tray icons drawn as presence dots: green with a tick when on, a green ring while paused by a rule,
    /// a grey ring when off, amber on a problem.
    /// </summary>
    static class Icons
    {
        public static readonly Color Green = Color.FromArgb(0x13, 0xA1, 0x0E);
        public static readonly Color Grey = Color.FromArgb(0x8A, 0x8F, 0x98);
        public static readonly Color Amber = Color.FromArgb(0xE3, 0x9B, 0x0B);

        static Icon? _on, _paused, _off, _problem;

        public static Icon On => _on ??= Make(Green, filled: true);
        public static Icon Paused => _paused ??= Make(Green, filled: false);
        public static Icon Off => _off ??= Make(Grey, filled: false);
        public static Icon Problem => _problem ??= Make(Amber, filled: true);

        static Icon Make(Color color, bool filled)
        {
            const int s = 32;
            using var bmp = new Bitmap(s, s);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var circle = new RectangleF(3, 3, s - 6, s - 6);
                if (filled)
                {
                    using var brush = new SolidBrush(color);
                    g.FillEllipse(brush, circle);
                    using var tick = new Pen(Color.White, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                    g.DrawLines(tick, new[] { new PointF(10, 16.5f), new PointF(14.5f, 21), new PointF(22, 11.5f) });
                }
                else
                {
                    using var ring = new Pen(color, 3.5f);
                    g.DrawEllipse(ring, RectangleF.Inflate(circle, -1.75f, -1.75f));
                }
            }
            var handle = bmp.GetHicon();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { DestroyIcon(handle); }
        }

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr handle);
    }
}
