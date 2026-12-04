using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NppDB.Comm
{
    // Draw the entire tab surface. DrawItem alone only covers the two labels.
    public sealed class ResultTabs : TabControl
    {
        internal void UseDarkSurface(bool enabled)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer, enabled);
            Invalidate();
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!PluginTheme.IsDark) { base.OnPaint(e); return; }
            e.Graphics.Clear(PluginTheme.PanelColor);
            for (int i = 0; i < TabCount; i++)
            {
                Rectangle bounds = GetTabRect(i);
                using (var brush = new SolidBrush(i == SelectedIndex ? PluginTheme.HotColor : PluginTheme.PanelColor))
                    e.Graphics.FillRectangle(brush, bounds);
                TextRenderer.DrawText(e.Graphics, TabPages[i].Text, Font, bounds, ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                if (i == SelectedIndex && Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -2, -2), ForeColor, BackColor);
            }
        }
    }

    // Preserve Windows' scrollbar input, accessibility, hit testing and thumb geometry.
    internal sealed class ScrollBarPaint : NativeWindow
    {
        private readonly ScrollBar bar;
        private const int WM_PAINT = 0x000F, WM_PRINTCLIENT = 0x0318;
        internal ScrollBarPaint(ScrollBar bar)
        {
            this.bar = bar;
            bar.HandleCreated += Created;
            if (bar.IsHandleCreated) Created(null, EventArgs.Empty);
        }

        private void Created(object sender, EventArgs e) { AssignHandle(bar.Handle); }

        internal void Detach()
        {
            bar.HandleCreated -= Created;
            if (Handle != IntPtr.Zero) ReleaseHandle();
            bar.Invalidate();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BarInfo
        {
            public uint size;
            public int left, top, right, bottom, arrow, thumbStart, thumbEnd, reserved;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public uint[] state;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaintInfo
        {
            public IntPtr dc;
            public int erase, left, top, right, bottom, restore, update;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] reserved;
        }

        [DllImport("user32.dll")] private static extern bool GetScrollBarInfo(IntPtr hwnd, int obj, ref BarInfo info);
        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PaintInfo paint);
        [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PaintInfo paint);

        protected override void WndProc(ref Message m)
        {
            if (m.Msg != WM_PAINT && m.Msg != WM_PRINTCLIENT) { base.WndProc(ref m); return; }
            var info = new BarInfo { size = (uint)Marshal.SizeOf(typeof(BarInfo)), state = new uint[6] };
            if (!GetScrollBarInfo(Handle, -4, ref info)) { base.WndProc(ref m); return; }
            PaintInfo paint = new PaintInfo();
            bool painting = m.Msg == WM_PAINT;
            IntPtr dc = painting ? BeginPaint(Handle, out paint) : m.WParam;
            try
            {
                if (dc != IntPtr.Zero)
                    using (Graphics g = Graphics.FromHdc(dc)) Draw(g, info);
            }
            finally { if (painting) EndPaint(Handle, ref paint); }
            m.Result = IntPtr.Zero;
        }

        private void Draw(Graphics g, BarInfo info)
        {
            bool vertical = bar is VScrollBar;
            int length = vertical ? bar.Height : bar.Width;
            int width = vertical ? bar.Width : bar.Height;
            using (var track = new SolidBrush(PluginTheme.PanelColor)) g.FillRectangle(track, bar.ClientRectangle);
            if (width < 4 || length < 4) return;
            int inset = Math.Max(1, width / 5);
            int span = info.thumbEnd - info.thumbStart;
            if (span > 0 && (info.state[3] & 0x8000) == 0)
            {
                Rectangle thumb = vertical ? new Rectangle(inset, info.thumbStart, width - 2 * inset, span)
                    : new Rectangle(info.thumbStart, inset, span, width - 2 * inset);
                using (var brush = new SolidBrush((info.state[3] & 8) != 0 ? bar.ForeColor : PluginTheme.EdgeColor))
                    g.FillRectangle(brush, thumb);
            }
            int arrow = Math.Min(info.arrow, length / 2);
            if (arrow < 4) return;
            using (var pen = new Pen(bar.ForeColor))
            {
                for (int end = 0; end < 2; end++)
                {
                    int center = end == 0 ? arrow / 2 : length - arrow / 2;
                    int sign = end == 0 ? -1 : 1;
                    int r = Math.Max(1, Math.Min(arrow, width) / 5);
                    Point a = new Point(width / 2 - r, center - sign * r / 2);
                    Point b = new Point(width / 2, center + sign * r / 2);
                    Point c = new Point(width / 2 + r, a.Y);
                    if (!vertical) { a = new Point(a.Y,a.X); b = new Point(b.Y,b.X); c = new Point(c.Y,c.X); }
                    g.DrawLines(pen, new Point[] { a, b, c });
                }
            }
        }
    }
}
