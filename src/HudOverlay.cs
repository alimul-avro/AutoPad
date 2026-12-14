using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AutoPad
{
    public sealed class HudToastForm : Form
    {
        private readonly Timer _animTimer;
        private string _title = string.Empty;
        private string _subtitle = string.Empty;
        private Color _accent = Theme.AccentBlue;
        private string _position = "TopRight";
        private long _shownTicks;
        private static readonly double TicksPerMs = Stopwatch.Frequency / 1000.0;

        public HudToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(310, 64);
            BackColor = Color.FromArgb(18, 22, 31);
            DoubleBuffered = true;
            Opacity = 0.0;

            _animTimer = new Timer();
            _animTimer.Interval = 30;
            _animTimer.Tick += OnAnimTick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_TOOLWINDOW (0x80) | WS_EX_TOPMOST (0x8) | WS_EX_TRANSPARENT (0x20) | WS_EX_NOACTIVATE (0x08000000)
                cp.ExStyle |= 0x080000A8;
                return cp;
            }
        }

        public void ShowToast(string title, string subtitle, string position, Color accent)
        {
            _title = title ?? string.Empty;
            _subtitle = subtitle ?? string.Empty;
            _position = string.IsNullOrEmpty(position) ? "TopRight" : position;
            _accent = accent;
            _shownTicks = Stopwatch.GetTimestamp();

            Rectangle wa = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
            int m = 22;
            int x = wa.Right - Width - m;
            int y = wa.Top + m;
            if (_position == "TopLeft") { x = wa.Left + m; y = wa.Top + m; }
            else if (_position == "BottomRight") { x = wa.Right - Width - m; y = wa.Bottom - Height - m; }
            else if (_position == "BottomLeft") { x = wa.Left + m; y = wa.Bottom - Height - m; }
            Location = new Point(x, y);

            Opacity = 0.94;
            if (!Visible) Show();
            Invalidate();
            _animTimer.Start();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            double elapsedMs = (Stopwatch.GetTimestamp() - _shownTicks) / TicksPerMs;
            if (elapsedMs < 1350.0)
            {
                Opacity = 0.94;
            }
            else if (elapsedMs < 1850.0)
            {
                double t = (elapsedMs - 1350.0) / 500.0;
                Opacity = Math.Max(0.0, 0.94 * (1.0 - t));
            }
            else
            {
                _animTimer.Stop();
                Hide();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            using (Pen border = new Pen(Theme.Border, 1.5f))
            {
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }
            using (Brush bar = new SolidBrush(_accent))
            {
                g.FillRectangle(bar, 0, 0, 5, Height);
            }

            TextRenderer.DrawText(g, _title, Theme.FontBold, new Rectangle(16, 10, Width - 26, 22), Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _subtitle, Theme.FontSmall, new Rectangle(16, 34, Width - 26, 20), Theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _animTimer != null) _animTimer.Dispose();
            base.Dispose(disposing);
        }
    }

    public sealed class InputOverlayForm : Form
    {
        private ControllerTelemetry _tel;
        private string _position = "BottomLeft";

        public InputOverlayForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(276, 102);
            BackColor = Color.FromArgb(14, 18, 26);
            DoubleBuffered = true;
            Opacity = 0.88;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE
                cp.ExStyle |= 0x080000A8;
                return cp;
            }
        }

        public void PositionOverlay(string position)
        {
            _position = string.IsNullOrEmpty(position) ? "BottomLeft" : position;
            Rectangle wa = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.WorkingArea : new Rectangle(0, 0, 1920, 1080);
            int m = 18;
            int x = wa.Left + m;
            int y = wa.Bottom - Height - m;
            if (_position == "BottomRight") { x = wa.Right - Width - m; y = wa.Bottom - Height - m; }
            else if (_position == "TopLeft") { x = wa.Left + m; y = wa.Top + m; }
            else if (_position == "TopRight") { x = wa.Right - Width - m; y = wa.Top + m; }
            if (Location.X != x || Location.Y != y) Location = new Point(x, y);
        }

        public void UpdateTelemetry(ControllerTelemetry tel, string position)
        {
            _tel = tel != null ? tel.Clone() : null;
            PositionOverlay(position);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            using (Pen border = new Pen(Theme.AccentBlue, 1.5f))
            {
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            }

            ControllerTelemetry t = _tel;
            string prof = t != null && !string.IsNullOrEmpty(t.ActiveProfileName) ? t.ActiveProfileName : "Waiting";
            string target = t != null && !string.IsNullOrEmpty(t.EmulationTarget) ? t.EmulationTarget : "Xbox360";
            string hz = t != null ? string.Format("{0:0} Hz", t.PollingRateHz) : "-- Hz";
            TextRenderer.DrawText(g, string.Format("{0} ({1})  |  {2}", prof, target, hz), Theme.FontSmall, new Rectangle(8, 5, Width - 16, 16), Theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            short lx = t != null ? t.LX : (short)0;
            short ly = t != null ? t.LY : (short)0;
            short rx = t != null ? t.RX : (short)0;
            short ry = t != null ? t.RY : (short)0;
            DrawMiniStick(g, 14, 28, 42, lx, ly, "LS");
            DrawMiniStick(g, 64, 28, 42, rx, ry, "RS");

            ushort wb = t != null ? t.XusbButtons : (ushort)0;
            byte lt = t != null ? t.LeftTrigger : (byte)0;
            byte rt = t != null ? t.RightTrigger : (byte)0;
            DrawPill(g, 116, 26, 26, 16, "LT", lt > 0, Theme.AccentAmber);
            DrawPill(g, 146, 26, 26, 16, "LB", (wb & 0x0100) != 0, Theme.AccentBlue);
            DrawPill(g, 176, 26, 26, 16, "RB", (wb & 0x0200) != 0, Theme.AccentBlue);
            DrawPill(g, 206, 26, 26, 16, "RT", rt > 0, Theme.AccentAmber);
            DrawPill(g, 236, 26, 30, 16, "DP", (wb & 0x000F) != 0, Theme.AccentBlue);

            DrawPill(g, 116, 46, 26, 16, "A", (wb & 0x1000) != 0, Theme.AccentGreen);
            DrawPill(g, 146, 46, 26, 16, "B", (wb & 0x2000) != 0, Theme.AccentRed);
            DrawPill(g, 176, 46, 26, 16, "X", (wb & 0x4000) != 0, Theme.AccentBlue);
            DrawPill(g, 206, 46, 26, 16, "Y", (wb & 0x8000) != 0, Theme.AccentAmber);
            DrawPill(g, 236, 46, 30, 16, "ST", (wb & 0x0010) != 0, Theme.TextPrimary);

            // Rumble bars
            int strongW = t != null ? (int)(136 * (t.OutStrong / 255.0)) : 0;
            int weakW = t != null ? (int)(136 * (t.OutWeak / 255.0)) : 0;
            using (Brush bg = new SolidBrush(Color.FromArgb(30, 41, 59)))
            {
                g.FillRectangle(bg, 116, 70, 150, 8);
                g.FillRectangle(bg, 116, 84, 150, 8);
            }
            using (Brush bs = new SolidBrush(Theme.AccentAmber))
            using (Brush bw = new SolidBrush(Theme.AccentBlue))
            {
                if (strongW > 0) g.FillRectangle(bs, 116, 70, strongW, 8);
                if (weakW > 0) g.FillRectangle(bw, 116, 84, weakW, 8);
            }
            TextRenderer.DrawText(g, "L", Theme.FontSmall, new Rectangle(14, 72, 20, 16), Theme.TextMuted);
            TextRenderer.DrawText(g, "R", Theme.FontSmall, new Rectangle(64, 72, 20, 16), Theme.TextMuted);
        }

        private static void DrawMiniStick(Graphics g, int x, int y, int sz, short sx, short sy, string tag)
        {
            using (Brush bg = new SolidBrush(Color.FromArgb(24, 30, 44)))
            using (Pen p = new Pen(Theme.Border, 1f))
            {
                g.FillEllipse(bg, x, y, sz, sz);
                g.DrawEllipse(p, x, y, sz, sz);
            }
            double nx = sx / 32768.0;
            double ny = sy / 32768.0;
            int cx = x + sz / 2 + (int)(nx * (sz / 2 - 5));
            int cy = y + sz / 2 - (int)(ny * (sz / 2 - 5));
            using (Brush dot = new SolidBrush(Theme.AccentBlue))
            {
                g.FillEllipse(dot, cx - 4, cy - 4, 8, 8);
            }
        }

        private static void DrawPill(Graphics g, int x, int y, int w, int h, string txt, bool on, Color accent)
        {
            using (Brush bg = new SolidBrush(on ? accent : Color.FromArgb(30, 41, 59)))
            {
                g.FillRectangle(bg, x, y, w, h);
            }
            TextRenderer.DrawText(g, txt, Theme.FontSmall, new Rectangle(x, y, w, h), on ? Color.Black : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
