using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AutoPad
{
    internal static class Theme
    {
        public static readonly Color BgRoot = Color.FromArgb(15, 18, 25);
        public static readonly Color BgSidebar = Color.FromArgb(20, 24, 34);
        public static readonly Color BgCard = Color.FromArgb(26, 31, 44);
        public static readonly Color BgInput = Color.FromArgb(35, 42, 58);
        public static readonly Color Border = Color.FromArgb(46, 56, 78);
        public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        public static readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        public static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        public static readonly Color AccentRed = Color.FromArgb(239, 68, 68);
        public static readonly Font FontMain = new Font("Segoe UI", 9.5f);
        public static readonly Font FontBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontTitle = new Font("Segoe UI", 13f, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Segoe UI", 8.5f);
    }

    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
    }

    internal sealed class ToggleSwitch : Control
    {
        private bool _checked;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    EventHandler h = CheckedChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public ToggleSwitch()
        {
            Size = new Size(44, 22);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCard);

            Rectangle track = new Rectangle(1, 1, Width - 3, Height - 3);
            Color fill = _checked ? Theme.AccentBlue : Color.FromArgb(51, 65, 85);
            using (GraphicsPath path = RoundedRect(track, track.Height / 2))
            using (Brush b = new SolidBrush(fill))
            {
                g.FillPath(b, path);
            }

            int knobSize = Height - 6;
            int kx = _checked ? (Width - knobSize - 4) : 3;
            using (Brush kb = new SolidBrush(Color.White))
            {
                g.FillEllipse(kb, kx, 3, knobSize, knobSize);
            }
        }

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class FlatSlider : Control
    {
        private int _min = 0;
        private int _max = 100;
        private int _val = 50;
        private bool _dragging;

        public event EventHandler ValueChanged;

        public int Minimum { get { return _min; } set { _min = value; if (_val < _min) Value = _min; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = value; if (_val > _max) Value = _max; Invalidate(); } }
        public int Value
        {
            get { return _val; }
            set
            {
                int v = value < _min ? _min : (value > _max ? _max : value);
                if (_val != v)
                {
                    _val = v;
                    Invalidate();
                    EventHandler h = ValueChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public FlatSlider()
        {
            Size = new Size(180, 22);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); }
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_dragging) UpdateFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = false; }

        private void UpdateFromX(int x)
        {
            int pad = 8;
            int span = Math.Max(1, Width - pad * 2);
            double ratio = Math.Max(0.0, Math.Min(1.0, (double)(x - pad) / span));
            Value = _min + (int)Math.Round(ratio * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.BgCard);

            int pad = 8;
            int cy = Height / 2;
            int span = Math.Max(1, Width - pad * 2);
            double ratio = (_max > _min) ? (double)(_val - _min) / (_max - _min) : 0.0;
            int fillW = (int)Math.Round(ratio * span);

            using (Pen trackPen = new Pen(Color.FromArgb(51, 65, 85), 4))
            using (Pen fillPen = new Pen(Theme.AccentBlue, 4))
            {
                trackPen.StartCap = LineCap.Round; trackPen.EndCap = LineCap.Round;
                fillPen.StartCap = LineCap.Round; fillPen.EndCap = LineCap.Round;
                g.DrawLine(trackPen, pad, cy, Width - pad, cy);
                if (fillW > 0) g.DrawLine(fillPen, pad, cy, pad + fillW, cy);
            }
            int kx = pad + fillW;
            using (Brush b = new SolidBrush(Color.White))
            using (Pen p = new Pen(Theme.AccentBlue, 2))
            {
                g.FillEllipse(b, kx - 6, cy - 6, 12, 12);
                g.DrawEllipse(p, kx - 6, cy - 6, 12, 12);
            }
        }
    }

    internal sealed class GamepadVisualizer : BufferedPanel
    {
        private ControllerTelemetry _tel = new ControllerTelemetry();
        private ControllerProfile _prof = new ControllerProfile();

        public void SetState(ControllerTelemetry tel, ControllerProfile prof)
        {
            _tel = tel ?? new ControllerTelemetry();
            _prof = prof ?? new ControllerProfile();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BgCard);

            int w = Width, h = Height;
            Rectangle body = new Rectangle(16, 10, w - 32, h - 66);
            bool ds4 = string.Equals(_tel.EmulationTarget, "DualShock4", StringComparison.OrdinalIgnoreCase);
            Color bodyBorder = ds4 ? Color.FromArgb(_tel.Ds4ColorR, _tel.Ds4ColorG, _tel.Ds4ColorB) : Theme.Border;

            using (GraphicsPath bp = ToggleSwitch.RoundedRect(body, 20))
            using (Brush bb = new SolidBrush(Color.FromArgb(20, 24, 34)))
            using (Pen bpen = new Pen(bodyBorder, ds4 ? 2f : 1.5f))
            {
                g.FillPath(bb, bp); g.DrawPath(bpen, bp);
            }

            DrawPill(g, 38, 20, 68, 22, "LB", (_tel.XusbButtons & 0x0100) != 0);
            DrawPill(g, 114, 20, 68, 22, "LT", _tel.LeftTrigger > 0);
            DrawPill(g, w - 182, 20, 68, 22, "RT", _tel.RightTrigger > 0);
            DrawPill(g, w - 106, 20, 68, 22, "RB", (_tel.XusbButtons & 0x0200) != 0);

            int dcx = 98, dcy = 90;
            DrawPill(g, dcx - 15, dcy - 38, 30, 22, "U", (_tel.XusbButtons & 0x0001) != 0);
            DrawPill(g, dcx - 15, dcy + 16, 30, 22, "D", (_tel.XusbButtons & 0x0002) != 0);
            DrawPill(g, dcx - 44, dcy - 11, 28, 22, "L", (_tel.XusbButtons & 0x0004) != 0);
            DrawPill(g, dcx + 16, dcy - 11, 28, 22, "R", (_tel.XusbButtons & 0x0008) != 0);

            int midX = w / 2;
            DrawPill(g, midX - 62, 72, 52, 22, "BACK", (_tel.XusbButtons & 0x0020) != 0);
            DrawPill(g, midX + 10, 72, 52, 22, "START", (_tel.XusbButtons & 0x0010) != 0);

            string modeBadge = string.Format("{0}{1}{2}{3}",
                _tel.EmulationTarget,
                _tel.DesktopModeActive ? " | MOUSE" : "",
                _tel.AimDampenerActive ? " | AIM" : "",
                _tel.AutoSilenced ? " | MUTED" : "");
            TextRenderer.DrawText(g, modeBadge, Theme.FontSmall, new Rectangle(midX - 105, 102, 210, 18), Theme.AccentBlue, TextFormatFlags.HorizontalCenter);

            int fcx = w - 98, fcy = 90;
            DrawCircleBtn(g, fcx, fcy - 26, 24, ds4 ? "△" : "Y", (_tel.XusbButtons & 0x8000) != 0, Theme.AccentAmber);
            DrawCircleBtn(g, fcx + 26, fcy, 24, ds4 ? "○" : "B", (_tel.XusbButtons & 0x2000) != 0, Theme.AccentRed);
            DrawCircleBtn(g, fcx, fcy + 26, 24, ds4 ? "×" : "A", (_tel.XusbButtons & 0x1000) != 0, Theme.AccentGreen);
            DrawCircleBtn(g, fcx - 26, fcy, 24, ds4 ? "□" : "X", (_tel.XusbButtons & 0x4000) != 0, Theme.AccentBlue);

            DrawStick(g, midX - 78, 158, 34, _tel.LX, _tel.LY, _prof.LeftStick.Deadzone, (_tel.XusbButtons & 0x0040) != 0, "L3");
            DrawStick(g, midX + 78, 158, 34, _tel.RX, _tel.RY, _prof.RightStick.Deadzone, (_tel.XusbButtons & 0x0080) != 0, "R3");

            int barY = h - 38;
            int barW = (w - 84) / 3;
            DrawMotorBar(g, 16, barY, barW, 18, "LEFT MOTOR", _tel.OutStrong, 127, Theme.AccentBlue);
            DrawMotorBar(g, 16 + barW + 26, barY, barW, 18, "RIGHT MOTOR", _tel.OutWeak, 127, Theme.AccentGreen);
            DrawMotorBar(g, 16 + (barW + 26) * 2, barY, barW, 18, "AUDIO BASS", _tel.AudioBassLevel, 255, Theme.AccentAmber);
        }

        private static void DrawPill(Graphics g, int x, int y, int w, int h, string text, bool active)
        {
            Rectangle r = new Rectangle(x, y, w, h);
            using (GraphicsPath p = ToggleSwitch.RoundedRect(r, 6))
            using (Brush b = new SolidBrush(active ? Theme.AccentBlue : Theme.BgInput))
            using (Pen pen = new Pen(active ? Color.White : Theme.Border, 1f))
            {
                g.FillPath(b, p); g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, text, Theme.FontSmall, r, active ? Color.White : Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static void DrawCircleBtn(Graphics g, int cx, int cy, int size, string text, bool active, Color accent)
        {
            Rectangle r = new Rectangle(cx - size / 2, cy - size / 2, size, size);
            using (Brush b = new SolidBrush(active ? accent : Theme.BgInput))
            using (Pen pen = new Pen(active ? Color.White : accent, 1.5f))
            {
                g.FillEllipse(b, r); g.DrawEllipse(pen, r);
            }
            TextRenderer.DrawText(g, text, Theme.FontBold, r, active ? Color.White : Theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private static void DrawStick(Graphics g, int cx, int cy, int radius, short sx, short sy, double dz, bool click, string label)
        {
            Rectangle outer = new Rectangle(cx - radius, cy - radius, radius * 2, radius * 2);
            using (Brush b = new SolidBrush(Theme.BgInput))
            using (Pen p = new Pen(click ? Theme.AccentBlue : Theme.Border, click ? 2f : 1.5f))
            {
                g.FillEllipse(b, outer); g.DrawEllipse(p, outer);
            }
            if (dz > 0.01)
            {
                int dzr = (int)Math.Round(radius * dz);
                using (Pen dzp = new Pen(Color.FromArgb(90, Theme.AccentAmber), 1f)) { dzp.DashStyle = DashStyle.Dash; g.DrawEllipse(dzp, cx - dzr, cy - dzr, dzr * 2, dzr * 2); }
            }
            int dx = cx + (int)Math.Round((sx / 32768f) * (radius - 7));
            int dy = cy + (int)Math.Round((-sy / 32768f) * (radius - 7));
            using (Brush dot = new SolidBrush(click ? Theme.AccentGreen : Theme.AccentBlue)) g.FillEllipse(dot, dx - 5, dy - 5, 10, 10);
            TextRenderer.DrawText(g, label, Theme.FontSmall, new Rectangle(cx - 18, cy + radius + 2, 36, 15), Theme.TextMuted, TextFormatFlags.HorizontalCenter);
        }

        private static void DrawMotorBar(Graphics g, int x, int y, int w, int h, string label, byte val, int maxVal, Color color)
        {
            TextRenderer.DrawText(g, label, Theme.FontSmall, new Rectangle(x, y - 15, w, 14), Theme.TextMuted, TextFormatFlags.Left);
            Rectangle bg = new Rectangle(x, y, w, h);
            using (GraphicsPath bp = ToggleSwitch.RoundedRect(bg, 4))
            using (Brush b = new SolidBrush(Theme.BgInput)) g.FillPath(b, bp);
            int pct = maxVal > 0 ? Math.Min(100, (int)Math.Round(val * 100.0 / maxVal)) : 0;
            int fw = (int)Math.Round((w - 2) * (pct / 100.0));
            if (fw > 2)
            {
                Rectangle fr = new Rectangle(x + 1, y + 1, fw, h - 2);
                using (GraphicsPath fp = ToggleSwitch.RoundedRect(fr, 4))
                using (Brush fb = new SolidBrush(color)) g.FillPath(fb, fp);
            }
            TextRenderer.DrawText(g, pct + "%", Theme.FontSmall, bg, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class LatencySparkline : BufferedPanel
    {
        private double[] _samples = new double[0];
        private double _hz;
        private double _avgMs;
        private double _jitterMs;

        public void SetMetrics(double hz, double avgMs, double jitterMs, double[] samples)
        {
            _hz = hz;
            _avgMs = avgMs;
            _jitterMs = jitterMs;
            _samples = samples ?? new double[0];
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BgInput);

            TextRenderer.DrawText(g, string.Format("Speed: {0:0} Hz", _hz), Theme.FontBold, new Rectangle(10, 8, Width - 20, 20), Theme.AccentGreen, TextFormatFlags.Left);
            TextRenderer.DrawText(g, string.Format("Avg Delay: {0:0.00} ms  |  Jitter: {1:0.00} ms", _avgMs, _jitterMs), Theme.FontSmall, new Rectangle(10, 30, Width - 20, 18), Theme.TextMuted, TextFormatFlags.Left);

            Rectangle plot = new Rectangle(10, 56, Width - 20, Height - 68);
            using (Pen gp = new Pen(Theme.Border, 1f)) g.DrawRectangle(gp, plot);

            if (_samples.Length >= 2)
            {
                double maxV = 1.0;
                for (int i = 0; i < _samples.Length; i++) if (_samples[i] > maxV) maxV = _samples[i];

                var pts = new PointF[_samples.Length];
                for (int i = 0; i < _samples.Length; i++)
                {
                    float x = plot.X + (float)(i * plot.Width / Math.Max(1.0, _samples.Length - 1));
                    float y = plot.Bottom - (float)((_samples[i] / maxV) * (plot.Height - 6)) - 3;
                    pts[i] = new PointF(x, y);
                }
                using (Pen lp = new Pen(Theme.AccentBlue, 2f)) g.DrawLines(lp, pts);
            }
            else
            {
                TextRenderer.DrawText(g, "Move sticks or press buttons to measure live speed", Theme.FontSmall, plot, Theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    internal sealed class StickCurvePreview : BufferedPanel
    {
        private StickTuningConfig _left = new StickTuningConfig();
        private StickTuningConfig _right = new StickTuningConfig();
        private bool _showLeft = true;

        public void SetTuning(StickTuningConfig left, StickTuningConfig right, bool showLeft)
        {
            _left = left ?? new StickTuningConfig();
            _right = right ?? new StickTuningConfig();
            _showLeft = showLeft;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BgInput);

            int pad = 26;
            int size = Math.Min(Width - pad * 2, Height - pad * 2);
            if (size < 40) return;
            Rectangle plot = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);

            using (Pen grid = new Pen(Theme.Border, 1f))
            {
                g.DrawRectangle(grid, plot);
                for (int i = 1; i < 4; i++)
                {
                    int gx = plot.X + (size * i) / 4;
                    int gy = plot.Y + (size * i) / 4;
                    g.DrawLine(grid, gx, plot.Y, gx, plot.Bottom);
                    g.DrawLine(grid, plot.X, gy, plot.Right, gy);
                }
                grid.DashStyle = DashStyle.Dash;
                g.DrawLine(grid, plot.X, plot.Bottom, plot.Right, plot.Y);
            }

            StickTuningConfig cfg = _showLeft ? _left : _right;
            int dzW = (int)Math.Round(size * cfg.Deadzone);
            if (dzW > 0) using (Brush dzb = new SolidBrush(Color.FromArgb(40, Theme.AccentAmber))) g.FillRectangle(dzb, plot.X, plot.Y, dzW, size);

            PointF[] pts = new PointF[101];
            for (int i = 0; i <= 100; i++)
            {
                double x = i / 100.0;
                double y = StickMath.EvaluateCurvePreview(x, cfg);
                pts[i] = new PointF((float)(plot.X + x * size), (float)(plot.Bottom - y * size));
            }
            using (Pen cp = new Pen(_showLeft ? Theme.AccentBlue : Theme.AccentGreen, 2.5f)) g.DrawLines(cp, pts);
            TextRenderer.DrawText(g, (_showLeft ? "Left Stick" : "Right Stick") + " Response Curve", Theme.FontSmall, new Rectangle(plot.X, plot.Y - 20, size, 18), Theme.TextMuted, TextFormatFlags.HorizontalCenter);
        }
    }

    public sealed class MainForm : Form
    {
        private readonly ControllerEngine _engine;
        private readonly Action _exitCallback;
        private readonly Action<string, string, Color> _hudPreviewCallback;
        private readonly Timer _uiTimer;
        private readonly Timer _saveDebounce;
        private AppConfig _editCfg;
        private bool _loadingUi;

        // Nav
        private readonly List<Button> _navButtons = new List<Button>();
        private readonly List<Panel> _pages = new List<Panel>();
        private Label _lblSidebarStatus, _lblSidebarProfile;

        // 1. Home
        private Label _cardConnVal, _cardSlotVal, _cardProfVal, _cardReqVal;
        private GamepadVisualizer _visualizer;
        private LatencySparkline _sparkline;
        private ToggleSwitch _dashClickToggle, _dashGameToggle, _dashAudioToggle, _dashDesktopToggle, _dashStartupToggle, _dashOverlayToggle;

        // 2. Vibration & Haptics
        private FlatSlider _slMaster, _slLeftMotor, _slRightMotor, _slGameFloor, _slGameScale, _slAudioThresh, _slAudioGain, _slAudioCutoff;
        private Label _lblMasterVal, _lblLeftMotorVal, _lblRightMotorVal, _lblGameFloorVal, _lblGameScaleVal, _lblAudioThreshVal, _lblAudioGainVal, _lblAudioCutVal, _lblAudioStatus;
        private ComboBox _cmbHwMax, _cmbPacketMode, _cmbTransport, _cmbClickWave, _cmbHoldWave;
        private ToggleSwitch _swGameRumble, _swMirrorMotors, _swClickMaster, _swAudioRumble, _swAutoSilence;
        private readonly Dictionary<string, Button> _rumbleBtnPills = new Dictionary<string, Button>();
        private string _selectedRumbleBtn = "A";
        private ComboBox _cmbBtnRumbleMode;
        private FlatSlider _slBtnBlinkInt, _slBtnBlinkDur, _slBtnHoldInt, _slStickActInt, _slStickActDur, _slStickActThresh;
        private Label _lblBtnEditorTitle, _lblBtnBlinkIntVal, _lblBtnBlinkDurVal, _lblBtnHoldIntVal, _lblStickActVal, _lblStickActThreshVal;
        private ToggleSwitch _swStickAct;

        // 3. Sticks & Aiming
        private RadioButton _rbLeftStick, _rbRightStick;
        private StickCurvePreview _curvePreview;
        private FlatSlider _slDz, _slAntiDz, _slExp, _slSens, _slAimScale, _slAimCurve, _slGyroScale, _slGyroZone, _slSprintThresh;
        private Label _lblDzVal, _lblAntiDzVal, _lblExpVal, _lblSensVal, _lblAimScaleVal, _lblAimCurveVal, _lblGyroScaleVal, _lblGyroZoneVal, _lblSprintThreshVal, _lblDriftStatus;
        private ToggleSwitch _swInvertY, _swAutoCal, _swAimDamp, _swGyroAssist, _swSwapSticks, _swAutoSprint;
        private ComboBox _cmbAimTrigger, _cmbSprintBtn;

        // 4. Buttons & Remap
        private readonly Dictionary<string, ComboBox> _remapCombos = new Dictionary<string, ComboBox>();
        private ToggleSwitch _swDualEnabled, _swDualRuleEnabled, _swTurbo, _swChords;
        private ComboBox _cmbDualSrc, _cmbDualTap, _cmbDualHold, _cmbDualDouble;
        private TextBox _txtDualHoldMs;
        private FlatSlider _slTurboHz;
        private Label _lblTurboHz;
        private readonly Dictionary<string, Button> _turboPills = new Dictionary<string, Button>();

        // 5. Shortcuts & Macros
        private ToggleSwitch _swShiftEnabled, _swDesktopManual, _swDesktopAuto, _swDesktopSuppress;
        private ComboBox _cmbShiftMod, _cmbShiftBtn, _cmbShiftAct;
        private ListBox _lstShiftBindings;
        private FlatSlider _slDesktopSpeed;
        private Label _lblDesktopSpeed;
        private ToggleSwitch _swMacrosMaster, _swMacroEnabled;
        private ListBox _lstMacros, _lstMacroSteps;
        private ComboBox _cmbMacroChord, _cmbStepBtn;
        private TextBox _txtMacroName, _txtStepHold, _txtStepDelay;
        private Button _btnRecordMacro;
        private int _selectedMacroIdx;
        private bool _recordingMacro;
        private readonly List<MacroStep> _recordedSteps = new List<MacroStep>();
        private ushort _recPrevButtons;
        private byte _recPrevLT, _recPrevRT;
        private long _recPressTicks;
        private string _recPendingBtn;

        // 6. Games & Profiles
        private ListBox _lstProfiles;
        private ToggleSwitch _swAutoSwitch, _swAutoCreateProfiles, _swAutoPickDs4;
        private TextBox _txtProfName, _txtMatchExes;
        private ComboBox _cmbRunningApps, _cmbEmulationTarget, _cmbBackups;
        private FlatSlider _slDs4R, _slDs4G, _slDs4B;
        private Panel _pnlDs4Preview;
        private Label _lblProfileStats;
        private string _selectedProfileName = "Default";

        // 7. Setup & System
        private Label _lblReqVigem, _lblReqHidHide, _lblReqPad, _lblInstallStatus;
        private Button _btnInstallVigem, _btnInstallHidHide;
        private ListBox _lstConflicts;
        private List<ConflictItem> _scannedItems = new List<ConflictItem>();
        private ToggleSwitch _swHudOverlay, _swInputOverlay, _swAudioCues;
        private ComboBox _cmbHudPos, _cmbOverlayPos;
        private Label _lblWizardStatus, _lblMapStatus, _lblWatchdogVal, _lblIdleVal, _lblSysHidHide;
        private Button _btnStartMapWizard;
        private bool _mapWizardRunning;
        private int _mapWizardStep;
        private ButtonMappingConfig _wizardDraft;
        private HashSet<int> _wizardUsedBits;
        private readonly string[] _mapOrder = new string[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "L3", "R3" };
        private ComboBox _cmbMaxControllers;
        private ToggleSwitch _swTwinPort, _swStartup, _swStartMin, _swMinToTray, _swTrayIcon, _swHidHide, _swVerboseLog;
        private FlatSlider _slWatchdogSec, _slIdleMin;

        public MainForm(ControllerEngine engine, Action exitCallback, Action<string, string, Color> hudPreviewCallback)
        {
            _engine = engine;
            _exitCallback = exitCallback;
            _hudPreviewCallback = hudPreviewCallback;
            _editCfg = _engine.GetConfigSnapshot();

            Text = "AutoPad Studio v" + UpdateChecker.CurrentVersion;
            Size = new Size(1120, 725);
            MinimumSize = new Size(1000, 650);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.BgRoot;
            ForeColor = Theme.TextPrimary;
            Font = Theme.FontMain;
            Icon = LoadAppIcon();

            BuildLayout();
            LoadConfigIntoUi();

            _saveDebounce = new Timer { Interval = 220 };
            _saveDebounce.Tick += delegate { _saveDebounce.Stop(); _engine.ApplyConfigAndSave(_editCfg, true); };

            _uiTimer = new Timer { Interval = 45 };
            _uiTimer.Tick += delegate { RefreshLiveTelemetry(); };

            _engine.StateChanged += OnEngineStateChanged;
            _engine.RawButtonsObserved += OnRawButtonsForWizard;
            _engine.LogicalInputObserved += OnLogicalInputForMacroRecorder;

            Shown += delegate
            {
                Logger.Log("INFO", "MainForm.Shown fired.");
                Native.EnableDarkTitleBar(Handle);
                _uiTimer.Start();
                RefreshLiveTelemetry();
                RefreshRequirementStatus();
            };
            HandleDestroyed += delegate { Logger.Log("INFO", "MainForm.HandleDestroyed fired."); };
            Resize += delegate
            {
                if (WindowState == FormWindowState.Minimized && _editCfg != null && _editCfg.MinimizeToTrayOnMinimize && _editCfg.ShowTrayIcon)
                {
                    _uiTimer.Stop();
                    Hide();
                }
            };
            FormClosing += OnFormClosing;
            FormClosed += delegate { Logger.Log("INFO", "MainForm.FormClosed fired."); };
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && _engine.GetConfigSnapshot().ShowTrayIcon)
            {
                e.Cancel = true;
                _uiTimer.Stop();
                Hide();
            }
            else _uiTimer.Stop();
        }

        public void ShowAndFocus()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Native.ShowWindow(Handle, 9);
            Native.EnableDarkTitleBar(Handle);
            _uiTimer.Start();
            Native.SetForegroundWindow(Handle);
            Activate();
            BringToFront();
            LoadConfigIntoUi();
            RefreshLiveTelemetry();
            RefreshRequirementStatus();
        }

        private void OnEngineStateChanged()
        {
            if (!IsHandleCreated || IsDisposed) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (!_saveDebounce.Enabled)
                    {
                        _editCfg = _engine.GetConfigSnapshot();
                        LoadConfigIntoUi();
                    }
                    RefreshLiveTelemetry();
                }));
            }
            catch { }
        }

        private void OnRawButtonsForWizard(ushort newlyPressed)
        {
            if (!_mapWizardRunning || !IsHandleCreated || IsDisposed) return;
            int bit = -1;
            for (int i = 0; i < 12; i++) { if ((newlyPressed & (1 << i)) != 0) { bit = i; break; } }
            if (bit < 0) return;

            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (!_mapWizardRunning || _wizardDraft == null || _wizardUsedBits == null) return;
                    string btnName = _mapOrder[_mapWizardStep];
                    if (!_wizardUsedBits.Add(bit))
                    {
                        _lblMapStatus.Text = string.Format("Button bit {0} is already used! Press a different physical button for [{1}]...", bit, btnName);
                        return;
                    }
                    _wizardDraft.SetByName(btnName, bit);
                    _mapWizardStep++;
                    if (_mapWizardStep >= _mapOrder.Length)
                    {
                        _wizardDraft.SanitizeOrRepairDefaults();
                        _editCfg.Mapping = _wizardDraft;
                        _wizardDraft = null;
                        _wizardUsedBits = null;
                        _mapWizardRunning = false;
                        _btnStartMapWizard.Text = "Start Button Wizard";
                        _lblMapStatus.Text = "Button mapping verified & saved cleanly!";
                        QueueSave();
                    }
                    else _lblMapStatus.Text = string.Format("Mapped {0} -> bit {1}. Now press physical button for [{2}]...", btnName, bit, _mapOrder[_mapWizardStep]);
                }));
            }
            catch { }
        }

        private void OnLogicalInputForMacroRecorder(ushort wButtons, byte lt, byte rt)
        {
            if (!_recordingMacro) return;
            long now = Stopwatch.GetTimestamp();
            ushort rising = (ushort)(wButtons & ~_recPrevButtons);
            bool ltRise = (lt > 0 && _recPrevLT == 0);
            bool rtRise = (rt > 0 && _recPrevRT == 0);
            _recPrevButtons = wButtons; _recPrevLT = lt; _recPrevRT = rt;

            string pressed = null;
            if ((rising & 0x1000) != 0) pressed = "A";
            else if ((rising & 0x2000) != 0) pressed = "B";
            else if ((rising & 0x4000) != 0) pressed = "X";
            else if ((rising & 0x8000) != 0) pressed = "Y";
            else if ((rising & 0x0100) != 0) pressed = "LB";
            else if ((rising & 0x0200) != 0) pressed = "RB";
            else if (ltRise) pressed = "LT";
            else if (rtRise) pressed = "RT";
            else if ((rising & 0x0001) != 0) pressed = "DPAD_UP";
            else if ((rising & 0x0002) != 0) pressed = "DPAD_DOWN";
            else if ((rising & 0x0004) != 0) pressed = "DPAD_LEFT";
            else if ((rising & 0x0008) != 0) pressed = "DPAD_RIGHT";

            if (pressed != null)
            {
                if (_recPendingBtn != null)
                {
                    int gap = (int)Math.Max(20, Math.Min(1000, (now - _recPressTicks) / (Stopwatch.Frequency / 1000.0)));
                    _recordedSteps.Add(new MacroStep(_recPendingBtn, 55, gap));
                }
                _recPendingBtn = pressed;
                _recPressTicks = now;
            }
        }

        private void QueueSave()
        {
            if (_loadingUi) return;
            _saveDebounce.Stop();
            _saveDebounce.Start();
        }

        private ControllerProfile GetEditingProfile()
        {
            string name = _engine.GetActiveProfileName();
            ControllerProfile p = _editCfg.FindProfile(name);
            return p != null ? p : _editCfg.FindProfile("Default");
        }

        private void BuildLayout()
        {
            var sidebar = new Panel { Dock = DockStyle.Left, Width = 222, BackColor = Theme.BgSidebar };
            Controls.Add(sidebar);

            sidebar.Controls.Add(new Label { Text = "AutoPad Studio", Font = Theme.FontTitle, ForeColor = Theme.TextPrimary, Location = new Point(18, 16), AutoSize = true });
            sidebar.Controls.Add(new Label { Text = "v" + UpdateChecker.CurrentVersion + "  |  Smart Controller Hub", Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(19, 42), AutoSize = true });

            string[] tabs = new string[]
            {
                "Home & Live View",
                "Vibration & Haptics",
                "Sticks & Aiming",
                "Buttons & Remap",
                "Shortcuts & Macros",
                "Games & Profiles",
                "Setup & System"
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                var btn = new Button
                {
                    Text = "  " + tabs[i],
                    TextAlign = ContentAlignment.MiddleLeft,
                    FlatStyle = FlatStyle.Flat,
                    Font = Theme.FontMain,
                    Size = new Size(198, 38),
                    Location = new Point(12, 80 + i * 44),
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderSize = 0;
                btn.Click += delegate { SwitchPage(idx); };
                sidebar.Controls.Add(btn);
                _navButtons.Add(btn);
            }

            var sbFooter = new Panel { Dock = DockStyle.Bottom, Height = 104, BackColor = Color.FromArgb(16, 20, 29) };
            sidebar.Controls.Add(sbFooter);
            _lblSidebarStatus = new Label { Text = "Checking...", Font = Theme.FontBold, ForeColor = Theme.AccentAmber, Location = new Point(14, 10), Size = new Size(194, 20) };
            _lblSidebarProfile = new Label { Text = "Profile: Default", Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(14, 32), Size = new Size(194, 20) };
            Button btnHideTray = CreateActionButton("Minimize to Tray", 14, 58, 194, 32, Theme.BgInput);
            btnHideTray.Click += delegate
            {
                if (_editCfg.ShowTrayIcon) { _uiTimer.Stop(); Hide(); }
                else WindowState = FormWindowState.Minimized;
            };
            sbFooter.Controls.Add(_lblSidebarStatus);
            sbFooter.Controls.Add(_lblSidebarProfile);
            sbFooter.Controls.Add(btnHideTray);

            var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgRoot, Padding = new Padding(16) };
            Controls.Add(contentHost);
            contentHost.BringToFront();

            _pages.Add(BuildHomePage());
            _pages.Add(BuildVibrationPage());
            _pages.Add(BuildSticksPage());
            _pages.Add(BuildButtonsRemapPage());
            _pages.Add(BuildShortcutsMacrosPage());
            _pages.Add(BuildProfilesPage());
            _pages.Add(BuildSetupSystemPage());

            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Dock = DockStyle.Fill;
                _pages[i].Visible = (i == 0);
                contentHost.Controls.Add(_pages[i]);
            }
            SwitchPage(0);
        }

        public void SwitchPage(int idx)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = (i == idx);
                bool sel = (i == idx);
                _navButtons[i].BackColor = sel ? Theme.AccentBlue : Theme.BgSidebar;
                _navButtons[i].ForeColor = sel ? Color.White : Theme.TextMuted;
                _navButtons[i].Font = sel ? Theme.FontBold : Theme.FontMain;
            }
        }

        private Panel CreateCard(int x, int y, int w, int h, string title, string subtitle)
        {
            var p = new BufferedPanel { Location = new Point(x, y), Size = new Size(w, h), BackColor = Theme.BgCard };
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Border, 1f)) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            if (!string.IsNullOrEmpty(title))
            {
                p.Controls.Add(new Label { Text = title, Font = Theme.FontBold, ForeColor = Theme.TextPrimary, Location = new Point(14, 10), AutoSize = true });
            }
            if (!string.IsNullOrEmpty(subtitle))
            {
                p.Controls.Add(new Label { Text = subtitle, Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(14, 30), Size = new Size(w - 80, 18) });
            }
            return p;
        }

        private Button CreateActionButton(string text, int x, int y, int w, int h, Color bg)
        {
            var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = bg, ForeColor = Color.White, Font = Theme.FontBold, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Theme.Border;
            return b;
        }

        private Label AddStatCard(Panel parent, int x, int y, int w, int h, string caption, string initial)
        {
            Panel c = CreateCard(x, y, w, h, null, null);
            c.Controls.Add(new Label { Text = caption, Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(12, 10), AutoSize = true });
            var val = new Label { Text = initial, Font = Theme.FontBold, ForeColor = Theme.TextPrimary, Location = new Point(12, 34), Size = new Size(w - 24, 28) };
            c.Controls.Add(val);
            parent.Controls.Add(c);
            return val;
        }

        // ==================== 1. HOME & LIVE VIEW ====================
        private Panel BuildHomePage()
        {
            var page = new Panel { AutoScroll = true };
            _cardConnVal = AddStatCard(page, 0, 0, 200, 72, "CONTROLLER", "Waiting...");
            _cardSlotVal = AddStatCard(page, 212, 0, 200, 72, "VIRTUAL PAD", "-");
            _cardProfVal = AddStatCard(page, 424, 0, 210, 72, "ACTIVE PROFILE", "Default");
            _cardReqVal = AddStatCard(page, 646, 0, 200, 72, "DRIVERS", "Checking...");

            var visCard = CreateCard(0, 84, 540, 360, "Live Controller & Motor Activity", "Press buttons or move sticks to see instant feedback and motor strength.");
            page.Controls.Add(visCard);
            _visualizer = new GamepadVisualizer { Location = new Point(10, 52), Size = new Size(520, 298) };
            visCard.Controls.Add(_visualizer);

            var latCard = CreateCard(554, 84, 292, 360, "Input Speed & Latency", "Shows how fast your controller updates per second (Hz) and delay (ms).");
            page.Controls.Add(latCard);
            _sparkline = new LatencySparkline { Location = new Point(12, 54), Size = new Size(268, 294) };
            latCard.Controls.Add(_sparkline);

            var actionCard = CreateCard(0, 456, 846, 174, "Quick Actions & Switches", "One-click controls to test rumble, swap co-op players, or enable Windows startup.");
            page.Controls.Add(actionCard);

            Button btnTest = CreateActionButton("Test Rumble", 14, 58, 124, 34, Theme.AccentBlue);
            btnTest.Click += delegate { _engine.TestRumbleAll(); };
            Button btnSilence = CreateActionButton("Silence Motors", 146, 58, 128, 34, Theme.BgInput);
            btnSilence.Click += delegate { _engine.SilenceAll(); };
            Button btnCal = CreateActionButton("Recalibrate Sticks", 282, 58, 146, 34, Theme.BgInput);
            btnCal.Click += delegate { _engine.RecalibrateAll(); };
            Button btnSwap = CreateActionButton("Swap P1 <-> P2", 14, 106, 124, 34, Theme.BgInput);
            btnSwap.Click += delegate { _engine.SwapPlayerSlots(); };
            Button btnToast = CreateActionButton("Test HUD Popup", 146, 106, 128, 34, Theme.BgInput);
            btnToast.Click += delegate { if (_hudPreviewCallback != null) _hudPreviewCallback("AutoPad Studio", "HUD Popup Works!", Theme.AccentGreen); };
            actionCard.Controls.Add(btnTest); actionCard.Controls.Add(btnSilence); actionCard.Controls.Add(btnCal);
            actionCard.Controls.Add(btnSwap); actionCard.Controls.Add(btnToast);

            actionCard.Controls.Add(new Label { Text = "Button Vibration", Location = new Point(454, 62), AutoSize = true });
            _dashClickToggle = new ToggleSwitch { Location = new Point(604, 60) };
            _dashClickToggle.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().ClickRumbleEnabled = _dashClickToggle.Checked; _swClickMaster.Checked = _dashClickToggle.Checked; QueueSave(); } };

            actionCard.Controls.Add(new Label { Text = "Game Boost", Location = new Point(454, 94), AutoSize = true });
            _dashGameToggle = new ToggleSwitch { Location = new Point(604, 92) };
            _dashGameToggle.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().GameRumbleEnabled = _dashGameToggle.Checked; _swGameRumble.Checked = _dashGameToggle.Checked; QueueSave(); } };

            actionCard.Controls.Add(new Label { Text = "Audio Bass Rumble", Location = new Point(454, 126), AutoSize = true });
            _dashAudioToggle = new ToggleSwitch { Location = new Point(604, 124) };
            _dashAudioToggle.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().AudioRumbleEnabled = _dashAudioToggle.Checked; _swAudioRumble.Checked = _dashAudioToggle.Checked; QueueSave(); } };

            actionCard.Controls.Add(new Label { Text = "Desktop Mouse", Location = new Point(672, 62), AutoSize = true });
            _dashDesktopToggle = new ToggleSwitch { Location = new Point(786, 60) };
            _dashDesktopToggle.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().DesktopMouseEnabled = _dashDesktopToggle.Checked; _swDesktopManual.Checked = _dashDesktopToggle.Checked; QueueSave(); } };

            actionCard.Controls.Add(new Label { Text = "Win Autostart", Location = new Point(672, 94), AutoSize = true });
            _dashStartupToggle = new ToggleSwitch { Location = new Point(786, 92) };
            _dashStartupToggle.CheckedChanged += delegate
            {
                if (_loadingUi) return;
                SetStartupEnabled(_dashStartupToggle.Checked);
                _loadingUi = true; if (_swStartup != null) _swStartup.Checked = _dashStartupToggle.Checked; _loadingUi = false;
            };

            actionCard.Controls.Add(new Label { Text = "Live Overlay", Location = new Point(672, 126), AutoSize = true });
            _dashOverlayToggle = new ToggleSwitch { Location = new Point(786, 124) };
            _dashOverlayToggle.CheckedChanged += delegate
            {
                if (_loadingUi) return;
                _editCfg.ShowInputOverlay = _dashOverlayToggle.Checked;
                if (_swInputOverlay != null) { _loadingUi = true; _swInputOverlay.Checked = _dashOverlayToggle.Checked; _loadingUi = false; }
                QueueSave();
            };

            actionCard.Controls.Add(_dashClickToggle); actionCard.Controls.Add(_dashGameToggle); actionCard.Controls.Add(_dashAudioToggle);
            actionCard.Controls.Add(_dashDesktopToggle); actionCard.Controls.Add(_dashStartupToggle); actionCard.Controls.Add(_dashOverlayToggle);
            return page;
        }

        // ==================== 2. VIBRATION & HAPTICS ====================
        private Panel BuildVibrationPage()
        {
            var page = new Panel { AutoScroll = true };

            // Card 1: Master & Motor Equalizer
            var top = CreateCard(0, 0, 846, 198, "Master Strength & Left/Right Motor Equalizer", "Control overall power and balance heavy vs light motors independently.");
            page.Controls.Add(top);

            top.Controls.Add(new Label { Text = "Master Strength", Location = new Point(14, 56), AutoSize = true, ForeColor = Theme.TextMuted });
            _slMaster = new FlatSlider { Location = new Point(136, 54), Width = 200, Minimum = 0, Maximum = 100 };
            _lblMasterVal = new Label { Location = new Point(342, 56), AutoSize = true };
            _slMaster.ValueChanged += delegate { _lblMasterVal.Text = _slMaster.Value + "%"; if (!_loadingUi) { GetEditingProfile().MasterRumblePercent = _slMaster.Value; QueueSave(); } };
            top.Controls.Add(_slMaster); top.Controls.Add(_lblMasterVal);

            top.Controls.Add(new Label { Text = "Left Heavy Motor", Location = new Point(14, 88), AutoSize = true, ForeColor = Theme.TextMuted });
            _slLeftMotor = new FlatSlider { Location = new Point(136, 86), Width = 200, Minimum = 0, Maximum = 100 };
            _lblLeftMotorVal = new Label { Location = new Point(342, 88), AutoSize = true };
            _slLeftMotor.ValueChanged += delegate { _lblLeftMotorVal.Text = _slLeftMotor.Value + "%"; if (!_loadingUi) { GetEditingProfile().LeftMotorPercent = _slLeftMotor.Value; QueueSave(); } };
            top.Controls.Add(_slLeftMotor); top.Controls.Add(_lblLeftMotorVal);

            top.Controls.Add(new Label { Text = "Right Light Motor", Location = new Point(14, 120), AutoSize = true, ForeColor = Theme.TextMuted });
            _slRightMotor = new FlatSlider { Location = new Point(136, 118), Width = 200, Minimum = 0, Maximum = 100 };
            _lblRightMotorVal = new Label { Location = new Point(342, 120), AutoSize = true };
            _slRightMotor.ValueChanged += delegate { _lblRightMotorVal.Text = _slRightMotor.Value + "%"; if (!_loadingUi) { GetEditingProfile().RightMotorPercent = _slRightMotor.Value; QueueSave(); } };
            top.Controls.Add(_slRightMotor); top.Controls.Add(_lblRightMotorVal);

            top.Controls.Add(new Label { Text = "Button Vibration", Location = new Point(14, 156), AutoSize = true });
            _swClickMaster = new ToggleSwitch { Location = new Point(136, 154) };
            _swClickMaster.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().ClickRumbleEnabled = _swClickMaster.Checked; QueueSave(); } };
            top.Controls.Add(_swClickMaster);

            top.Controls.Add(new Label { Text = "Silence on Alt-Tab", Location = new Point(210, 156), AutoSize = true });
            _swAutoSilence = new ToggleSwitch { Location = new Point(340, 154) };
            _swAutoSilence.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().AutoSilenceOnDesktop = _swAutoSilence.Checked; QueueSave(); } };
            top.Controls.Add(_swAutoSilence);

            top.Controls.Add(new Label { Text = "HW Cap / Mode", Location = new Point(430, 56), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbHwMax = new ComboBox { Location = new Point(544, 52), Width = 128, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbHwMax.Items.AddRange(new object[] { "127 (0x7F)", "255 (0xFF)" });
            _cmbHwMax.SelectedIndexChanged += delegate { if (!_loadingUi) { _editCfg.HardwareRumbleMax = _cmbHwMax.SelectedIndex == 1 ? 255 : 127; QueueSave(); } };
            _cmbPacketMode = new ComboBox { Location = new Point(680, 52), Width = 152, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbPacketMode.Items.AddRange(new object[] { "Mode 0: 01-00-00", "Mode 1: 01-00-S-W", "Mode 2: 01-01-00", "Mode 3: 01-51-00" });
            _cmbPacketMode.SelectedIndexChanged += delegate { if (!_loadingUi) { _editCfg.RumblePacketMode = Math.Max(0, _cmbPacketMode.SelectedIndex); QueueSave(); } };
            top.Controls.Add(_cmbHwMax); top.Controls.Add(_cmbPacketMode);

            top.Controls.Add(new Label { Text = "USB Transport", Location = new Point(430, 88), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbTransport = new ComboBox { Location = new Point(544, 84), Width = 288, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbTransport.Items.AddRange(new object[] { "both", "setoutputreport", "writefile", "auto" });
            _cmbTransport.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbTransport.SelectedItem != null) { _editCfg.RumbleTransport = _cmbTransport.SelectedItem.ToString(); QueueSave(); } };
            top.Controls.Add(_cmbTransport);

            top.Controls.Add(new Label { Text = "Click / Hold Feel", Location = new Point(430, 120), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbClickWave = new ComboBox { Location = new Point(544, 116), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbClickWave.Items.AddRange(WaveformEvaluator.AvailableWaveforms);
            _cmbClickWave.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbClickWave.SelectedItem != null) { GetEditingProfile().ClickWaveform = _cmbClickWave.SelectedItem.ToString(); QueueSave(); } };
            _cmbHoldWave = new ComboBox { Location = new Point(692, 116), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbHoldWave.Items.AddRange(WaveformEvaluator.AvailableWaveforms);
            _cmbHoldWave.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbHoldWave.SelectedItem != null) { GetEditingProfile().HoldWaveform = _cmbHoldWave.SelectedItem.ToString(); QueueSave(); } };
            top.Controls.Add(_cmbClickWave); top.Controls.Add(_cmbHoldWave);

            Button btnPrevWave = CreateActionButton("Preview Feel", 544, 152, 140, 30, Theme.AccentBlue);
            btnPrevWave.Click += delegate { _engine.TestRumbleAll(); };
            top.Controls.Add(btnPrevWave);

            // Card 1b: 1-Click Vibration Presets
            var presetCard = CreateCard(0, 208, 846, 66, "1-Click Vibration Presets", "Apply instant feel packs tailored to your game genre.");
            page.Controls.Add(presetCard);
            string[] pLabels = new string[] { "Max Tactile", "FPS Shooter", "Racing Engine", "Action Combo", "Stealth Quiet" };
            string[] pKeys = new string[] { "MaxTactile", "FpsShooter", "RacingEngine", "ActionCombo", "StealthQuiet" };
            for (int pi = 0; pi < pLabels.Length; pi++)
            {
                string pk = pKeys[pi];
                Color pCol = pi == 0 ? Theme.AccentBlue : Theme.BgInput;
                Button bp = CreateActionButton(pLabels[pi], 14 + pi * 164, 30, 152, 28, pCol);
                bp.Click += delegate
                {
                    GetEditingProfile().ApplyVibrationPreset(pk);
                    LoadConfigIntoUi();
                    QueueSave();
                };
                presetCard.Controls.Add(bp);
            }

            // Card 2: Per-Button Blink / Continuous / Blink+Hold Manual Control
            var btnCard = CreateCard(0, 284, 846, 266, "Per-Button Vibration Control (Blink vs Continuous)",
                "Choose for each button: Off, Blink (short tap pulse), Continuous (vibrates while held), or Blink + Continuous.");
            page.Controls.Add(btnCard);

            Button btnAllBlink = CreateActionButton("Set All: Blink", 14, 54, 132, 28, Theme.AccentBlue);
            btnAllBlink.Click += delegate { GetEditingProfile().PerButtonRumble.SetAllMode("Blink"); LoadSelectedButtonRumbleUi(); RefreshPerButtonPills(); QueueSave(); };
            Button btnAllCont = CreateActionButton("Set All: Continuous", 154, 54, 154, 28, Theme.AccentGreen);
            btnAllCont.Click += delegate { GetEditingProfile().PerButtonRumble.SetAllMode("Continuous"); LoadSelectedButtonRumbleUi(); RefreshPerButtonPills(); QueueSave(); };
            Button btnAllBoth = CreateActionButton("Set All: Blink + Hold", 316, 54, 162, 28, Theme.AccentAmber);
            btnAllBoth.Click += delegate { GetEditingProfile().PerButtonRumble.SetAllMode("BlinkAndHold"); LoadSelectedButtonRumbleUi(); RefreshPerButtonPills(); QueueSave(); };
            Button btnAllOff = CreateActionButton("Set All: Off", 486, 54, 116, 28, Theme.BgInput);
            btnAllOff.Click += delegate { GetEditingProfile().PerButtonRumble.SetAllMode("Off"); LoadSelectedButtonRumbleUi(); RefreshPerButtonPills(); QueueSave(); };
            btnCard.Controls.Add(btnAllBlink); btnCard.Controls.Add(btnAllCont); btnCard.Controls.Add(btnAllBoth); btnCard.Controls.Add(btnAllOff);

            string[] bNames = PerButtonRumbleMap.AllNames;
            for (int i = 0; i < bNames.Length; i++)
            {
                string bn = bNames[i];
                int row = i / 7;
                int col = i % 7;
                Button pb = CreateActionButton(bn, 14 + col * 116, 94 + row * 34, 108, 28, Theme.BgInput);
                pb.Click += delegate { _selectedRumbleBtn = bn; LoadSelectedButtonRumbleUi(); RefreshPerButtonPills(); };
                btnCard.Controls.Add(pb);
                _rumbleBtnPills[bn] = pb;
            }

            _lblBtnEditorTitle = new Label { Text = "Editing Button: A", Font = Theme.FontBold, ForeColor = Theme.AccentBlue, Location = new Point(14, 170), AutoSize = true };
            btnCard.Controls.Add(_lblBtnEditorTitle);

            btnCard.Controls.Add(new Label { Text = "Mode", Location = new Point(14, 198), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbBtnRumbleMode = new ComboBox { Location = new Point(74, 194), Width = 240, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbBtnRumbleMode.Items.AddRange(new object[] { "Off (No Vibration)", "Blink (Short Pulse)", "Continuous (While Held)", "Blink + Continuous" });
            _cmbBtnRumbleMode.SelectedIndexChanged += delegate
            {
                if (_loadingUi) return;
                string[] modes = new string[] { "Off", "Blink", "Continuous", "BlinkAndHold" };
                int idx = Math.Max(0, Math.Min(3, _cmbBtnRumbleMode.SelectedIndex));
                GetEditingProfile().PerButtonRumble.Get(_selectedRumbleBtn).Mode = modes[idx];
                RefreshPerButtonPills();
                QueueSave();
            };
            btnCard.Controls.Add(_cmbBtnRumbleMode);

            Button btnTestThis = CreateActionButton("Test This Button", 330, 192, 150, 30, Theme.AccentBlue);
            btnTestThis.Click += delegate { _engine.TestButtonRumbleAll(GetEditingProfile().PerButtonRumble.Get(_selectedRumbleBtn)); };
            btnCard.Controls.Add(btnTestThis);

            btnCard.Controls.Add(new Label { Text = "Blink Strength", Location = new Point(14, 234), AutoSize = true, ForeColor = Theme.TextMuted });
            _slBtnBlinkInt = new FlatSlider { Location = new Point(112, 232), Width = 140, Minimum = 0, Maximum = 255 };
            _lblBtnBlinkIntVal = new Label { Location = new Point(256, 234), AutoSize = true };
            btnCard.Controls.Add(_slBtnBlinkInt); btnCard.Controls.Add(_lblBtnBlinkIntVal);

            btnCard.Controls.Add(new Label { Text = "Blink Length", Location = new Point(316, 234), AutoSize = true, ForeColor = Theme.TextMuted });
            _slBtnBlinkDur = new FlatSlider { Location = new Point(404, 232), Width = 130, Minimum = 20, Maximum = 500 };
            _lblBtnBlinkDurVal = new Label { Location = new Point(538, 234), AutoSize = true };
            btnCard.Controls.Add(_slBtnBlinkDur); btnCard.Controls.Add(_lblBtnBlinkDurVal);

            btnCard.Controls.Add(new Label { Text = "Hold Strength", Location = new Point(596, 234), AutoSize = true, ForeColor = Theme.TextMuted });
            _slBtnHoldInt = new FlatSlider { Location = new Point(688, 232), Width = 104, Minimum = 0, Maximum = 255 };
            _lblBtnHoldIntVal = new Label { Location = new Point(796, 234), AutoSize = true };
            btnCard.Controls.Add(_slBtnHoldInt); btnCard.Controls.Add(_lblBtnHoldIntVal);

            EventHandler btnRumbleSync = delegate
            {
                _lblBtnBlinkIntVal.Text = ((int)Math.Round(_slBtnBlinkInt.Value * 100.0 / 255.0)) + "%";
                _lblBtnBlinkDurVal.Text = _slBtnBlinkDur.Value + "ms";
                _lblBtnHoldIntVal.Text = ((int)Math.Round(_slBtnHoldInt.Value * 100.0 / 255.0)) + "%";
                if (_loadingUi) return;
                ButtonRumbleConfig bc = GetEditingProfile().PerButtonRumble.Get(_selectedRumbleBtn);
                bc.Intensity = _slBtnBlinkInt.Value;
                bc.DurationMs = _slBtnBlinkDur.Value;
                bc.HoldIntensity = _slBtnHoldInt.Value;
                QueueSave();
            };
            _slBtnBlinkInt.ValueChanged += btnRumbleSync; _slBtnBlinkDur.ValueChanged += btnRumbleSync; _slBtnHoldInt.ValueChanged += btnRumbleSync;

            // Card 3: Game Boost + Stick Flicks
            var gameCard = CreateCard(0, 562, 415, 168, "Game Vibration Boost", "Makes weak in-game rumbles feel strong and punchy.");
            page.Controls.Add(gameCard);
            _swGameRumble = new ToggleSwitch { Location = new Point(355, 10) };
            _swGameRumble.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().GameRumbleEnabled = _swGameRumble.Checked; QueueSave(); } };
            gameCard.Controls.Add(_swGameRumble);

            gameCard.Controls.Add(new Label { Text = "Minimum Boost", Location = new Point(14, 58), AutoSize = true, ForeColor = Theme.TextMuted });
            _slGameFloor = new FlatSlider { Location = new Point(126, 56), Width = 190, Minimum = 0, Maximum = 255 };
            _lblGameFloorVal = new Label { Location = new Point(322, 58), AutoSize = true };
            _slGameFloor.ValueChanged += delegate { _lblGameFloorVal.Text = _slGameFloor.Value.ToString(); if (!_loadingUi) { GetEditingProfile().GameRumbleFloor = _slGameFloor.Value; QueueSave(); } };
            gameCard.Controls.Add(_slGameFloor); gameCard.Controls.Add(_lblGameFloorVal);

            gameCard.Controls.Add(new Label { Text = "Multiplier", Location = new Point(14, 92), AutoSize = true, ForeColor = Theme.TextMuted });
            _slGameScale = new FlatSlider { Location = new Point(126, 90), Width = 190, Minimum = 5, Maximum = 50 };
            _lblGameScaleVal = new Label { Location = new Point(322, 92), AutoSize = true };
            _slGameScale.ValueChanged += delegate { double sc = _slGameScale.Value / 10.0; _lblGameScaleVal.Text = sc.ToString("0.0") + "x"; if (!_loadingUi) { GetEditingProfile().GameRumbleScale = sc; QueueSave(); } };
            gameCard.Controls.Add(_slGameScale); gameCard.Controls.Add(_lblGameScaleVal);

            gameCard.Controls.Add(new Label { Text = "Mirror Both Motors", Location = new Point(14, 128), AutoSize = true });
            _swMirrorMotors = new ToggleSwitch { Location = new Point(160, 126) };
            _swMirrorMotors.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().GameRumbleMirrorBothMotors = _swMirrorMotors.Checked; QueueSave(); } };
            gameCard.Controls.Add(_swMirrorMotors);

            // Card 4: Stick Throw Rumble
            var stickCard = CreateCard(430, 562, 416, 168, "Stick Flick Vibration", "Pulses briefly when you push either analog stick all the way to the edge.");
            page.Controls.Add(stickCard);
            _swStickAct = new ToggleSwitch { Location = new Point(356, 10) };
            stickCard.Controls.Add(_swStickAct);
            stickCard.Controls.Add(new Label { Text = "Strength", Location = new Point(14, 58), AutoSize = true, ForeColor = Theme.TextMuted });
            _slStickActInt = new FlatSlider { Location = new Point(106, 56), Width = 190, Minimum = 0, Maximum = 255 };
            _lblStickActVal = new Label { Location = new Point(304, 58), AutoSize = true };
            stickCard.Controls.Add(_slStickActInt); stickCard.Controls.Add(_lblStickActVal);

            stickCard.Controls.Add(new Label { Text = "Length (ms)", Location = new Point(14, 92), AutoSize = true, ForeColor = Theme.TextMuted });
            _slStickActDur = new FlatSlider { Location = new Point(106, 90), Width = 190, Minimum = 20, Maximum = 400 };
            stickCard.Controls.Add(_slStickActDur);

            stickCard.Controls.Add(new Label { Text = "Edge Trigger", Location = new Point(14, 126), AutoSize = true, ForeColor = Theme.TextMuted });
            _slStickActThresh = new FlatSlider { Location = new Point(106, 124), Width = 190, Minimum = 40, Maximum = 98 };
            _lblStickActThreshVal = new Label { Location = new Point(304, 126), AutoSize = true };
            stickCard.Controls.Add(_slStickActThresh); stickCard.Controls.Add(_lblStickActThreshVal);

            EventHandler saSync = delegate
            {
                _lblStickActVal.Text = string.Format("{0} / {1}ms", _slStickActInt.Value, _slStickActDur.Value);
                _lblStickActThreshVal.Text = (_slStickActThresh.Value / 100.0).ToString("0.00");
                if (_loadingUi) return;
                StickActionConfig sa = GetEditingProfile().StickActions;
                sa.Enabled = _swStickAct.Checked; sa.Intensity = _slStickActInt.Value; sa.DurationMs = _slStickActDur.Value;
                sa.Threshold = _slStickActThresh.Value / 100.0; sa.ResetThreshold = Math.Max(0.2, sa.Threshold - 0.22);
                QueueSave();
            };
            _swStickAct.CheckedChanged += saSync; _slStickActInt.ValueChanged += saSync; _slStickActDur.ValueChanged += saSync; _slStickActThresh.ValueChanged += saSync;

            // Card 5: Audio-to-Rumble
            var audioCard = CreateCard(0, 742, 846, 128, "Audio-to-Rumble (Bass Reactive)", "Vibrates in sync with explosions, music bass, and low audio from any game.");
            page.Controls.Add(audioCard);
            _swAudioRumble = new ToggleSwitch { Location = new Point(786, 10) };
            _swAudioRumble.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().AudioRumbleEnabled = _swAudioRumble.Checked; QueueSave(); } };
            audioCard.Controls.Add(_swAudioRumble);

            audioCard.Controls.Add(new Label { Text = "Min Bass Level", Location = new Point(14, 58), AutoSize = true, ForeColor = Theme.TextMuted });
            _slAudioThresh = new FlatSlider { Location = new Point(120, 56), Width = 160, Minimum = 1, Maximum = 50 };
            _lblAudioThreshVal = new Label { Location = new Point(286, 58), AutoSize = true };
            audioCard.Controls.Add(_slAudioThresh); audioCard.Controls.Add(_lblAudioThreshVal);

            audioCard.Controls.Add(new Label { Text = "Bass Boost", Location = new Point(350, 58), AutoSize = true, ForeColor = Theme.TextMuted });
            _slAudioGain = new FlatSlider { Location = new Point(430, 56), Width = 160, Minimum = 5, Maximum = 150 };
            _lblAudioGainVal = new Label { Location = new Point(596, 58), AutoSize = true };
            audioCard.Controls.Add(_slAudioGain); audioCard.Controls.Add(_lblAudioGainVal);

            audioCard.Controls.Add(new Label { Text = "Bass Cutoff", Location = new Point(14, 92), AutoSize = true, ForeColor = Theme.TextMuted });
            _slAudioCutoff = new FlatSlider { Location = new Point(120, 90), Width = 160, Minimum = 60, Maximum = 300 };
            _lblAudioCutVal = new Label { Location = new Point(286, 92), AutoSize = true };
            audioCard.Controls.Add(_slAudioCutoff); audioCard.Controls.Add(_lblAudioCutVal);

            _lblAudioStatus = new Label { Text = "Status: Off", Location = new Point(350, 92), Size = new Size(460, 20), ForeColor = Theme.TextMuted };
            audioCard.Controls.Add(_lblAudioStatus);

            EventHandler audioSync = delegate
            {
                _lblAudioThreshVal.Text = (_slAudioThresh.Value / 100.0).ToString("0.00");
                _lblAudioGainVal.Text = (_slAudioGain.Value / 10.0).ToString("0.0") + "x";
                _lblAudioCutVal.Text = _slAudioCutoff.Value + " Hz";
                if (_loadingUi) return;
                ControllerProfile prof = GetEditingProfile();
                prof.AudioThreshold = _slAudioThresh.Value / 100.0; prof.AudioGain = _slAudioGain.Value / 10.0; prof.AudioBassCutoffHz = _slAudioCutoff.Value;
                QueueSave();
            };
            _slAudioThresh.ValueChanged += audioSync; _slAudioGain.ValueChanged += audioSync; _slAudioCutoff.ValueChanged += audioSync;

            return page;
        }

        // ==================== 3. STICKS & AIMING ====================
        private Panel BuildSticksPage()
        {
            var page = new Panel { AutoScroll = true };
            var previewCard = CreateCard(0, 0, 340, 412, "Stick Curve Preview", "Shows how far the game stick moves vs your thumb.");
            page.Controls.Add(previewCard);
            _curvePreview = new StickCurvePreview { Location = new Point(14, 54), Size = new Size(312, 290) };
            previewCard.Controls.Add(_curvePreview);
            Button btnCal = CreateActionButton("Recalibrate Stick Center", 14, 358, 312, 36, Theme.AccentBlue);
            btnCal.Click += delegate { _engine.RecalibrateAll(); };
            previewCard.Controls.Add(btnCal);

            var tuneCard = CreateCard(356, 0, 490, 412, "Deadzone, Response Curve & Sensitivity", "Fix stick drift with Deadzone, or boost slow games with Anti-Deadzone.");
            page.Controls.Add(tuneCard);
            _rbLeftStick = new RadioButton { Text = "Left Stick (Move)", Checked = true, Location = new Point(18, 56), AutoSize = true, ForeColor = Theme.TextPrimary };
            _rbRightStick = new RadioButton { Text = "Right Stick (Aim)", Location = new Point(170, 56), AutoSize = true, ForeColor = Theme.TextPrimary };
            _rbLeftStick.CheckedChanged += delegate { LoadStickSubUi(); };
            tuneCard.Controls.Add(_rbLeftStick); tuneCard.Controls.Add(_rbRightStick);

            Button pLin = CreateActionButton("Linear", 18, 88, 140, 28, Theme.BgInput); pLin.Click += delegate { _slExp.Value = 10; };
            Button pAgg = CreateActionButton("Fast Snap", 168, 88, 140, 28, Theme.BgInput); pAgg.Click += delegate { _slExp.Value = 6; };
            Button pPre = CreateActionButton("Smooth Aim", 318, 88, 150, 28, Theme.BgInput); pPre.Click += delegate { _slExp.Value = 17; };
            tuneCard.Controls.Add(pLin); tuneCard.Controls.Add(pAgg); tuneCard.Controls.Add(pPre);

            tuneCard.Controls.Add(new Label { Text = "Deadzone (stops drift)", Location = new Point(18, 134), AutoSize = true, ForeColor = Theme.TextMuted });
            _slDz = new FlatSlider { Location = new Point(186, 132), Width = 220, Minimum = 0, Maximum = 40 };
            _lblDzVal = new Label { Location = new Point(414, 134), AutoSize = true };
            tuneCard.Controls.Add(_slDz); tuneCard.Controls.Add(_lblDzVal);

            tuneCard.Controls.Add(new Label { Text = "Anti-Deadzone", Location = new Point(18, 172), AutoSize = true, ForeColor = Theme.TextMuted });
            _slAntiDz = new FlatSlider { Location = new Point(186, 170), Width = 220, Minimum = 0, Maximum = 35 };
            _lblAntiDzVal = new Label { Location = new Point(414, 172), AutoSize = true };
            tuneCard.Controls.Add(_slAntiDz); tuneCard.Controls.Add(_lblAntiDzVal);

            tuneCard.Controls.Add(new Label { Text = "Curve Shape", Location = new Point(18, 210), AutoSize = true, ForeColor = Theme.TextMuted });
            _slExp = new FlatSlider { Location = new Point(186, 208), Width = 220, Minimum = 4, Maximum = 25 };
            _lblExpVal = new Label { Location = new Point(414, 210), AutoSize = true };
            tuneCard.Controls.Add(_slExp); tuneCard.Controls.Add(_lblExpVal);

            tuneCard.Controls.Add(new Label { Text = "Sensitivity", Location = new Point(18, 248), AutoSize = true, ForeColor = Theme.TextMuted });
            _slSens = new FlatSlider { Location = new Point(186, 246), Width = 220, Minimum = 50, Maximum = 150 };
            _lblSensVal = new Label { Location = new Point(414, 248), AutoSize = true };
            tuneCard.Controls.Add(_slSens); tuneCard.Controls.Add(_lblSensVal);

            tuneCard.Controls.Add(new Label { Text = "Invert Up/Down (Y)", Location = new Point(18, 294), AutoSize = true });
            _swInvertY = new ToggleSwitch { Location = new Point(186, 292) }; tuneCard.Controls.Add(_swInvertY);
            tuneCard.Controls.Add(new Label { Text = "Auto-Center on Plug", Location = new Point(256, 294), AutoSize = true });
            _swAutoCal = new ToggleSwitch { Location = new Point(410, 292) }; tuneCard.Controls.Add(_swAutoCal);

            tuneCard.Controls.Add(new Label { Text = "Southpaw (Swap LS <-> RS)", Location = new Point(18, 336), AutoSize = true });
            _swSwapSticks = new ToggleSwitch { Location = new Point(220, 334) };
            _swSwapSticks.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().Remap.SwapSticks = _swSwapSticks.Checked; QueueSave(); } };
            tuneCard.Controls.Add(_swSwapSticks);

            EventHandler stickSync = delegate
            {
                _lblDzVal.Text = _slDz.Value + "%";
                _lblAntiDzVal.Text = _slAntiDz.Value + "%";
                _lblExpVal.Text = (_slExp.Value / 10.0).ToString("0.0");
                _lblSensVal.Text = (_slSens.Value / 100.0).ToString("0.00") + "x";
                if (_loadingUi) return;
                ControllerProfile prof = GetEditingProfile();
                StickTuningConfig st = _rbLeftStick.Checked ? prof.LeftStick : prof.RightStick;
                st.Deadzone = _slDz.Value / 100.0; st.AntiDeadzone = _slAntiDz.Value / 100.0;
                st.CurveExponent = _slExp.Value / 10.0; st.Sensitivity = _slSens.Value / 100.0;
                st.InvertY = _swInvertY.Checked; st.AutoCalibrateCenter = _swAutoCal.Checked;
                _curvePreview.SetTuning(prof.LeftStick, prof.RightStick, _rbLeftStick.Checked);
                QueueSave();
            };
            _slDz.ValueChanged += stickSync; _slAntiDz.ValueChanged += stickSync; _slExp.ValueChanged += stickSync;
            _slSens.ValueChanged += stickSync; _swInvertY.CheckedChanged += stickSync; _swAutoCal.CheckedChanged += stickSync;

            // Aim Slowdown Card
            var aimCard = CreateCard(0, 426, 415, 178, "Aim Slowdown (While Aiming)", "Slows Right Stick when holding LT/RT/LB for steadier aim.");
            page.Controls.Add(aimCard);
            _swAimDamp = new ToggleSwitch { Location = new Point(355, 10) };
            _swAimDamp.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().AimDampenerEnabled = _swAimDamp.Checked; QueueSave(); } };
            aimCard.Controls.Add(_swAimDamp);

            aimCard.Controls.Add(new Label { Text = "Trigger", Location = new Point(14, 60), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbAimTrigger = new ComboBox { Location = new Point(120, 56), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbAimTrigger.Items.AddRange(new object[] { "LT", "RT", "LB" });
            _cmbAimTrigger.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbAimTrigger.SelectedItem != null) { GetEditingProfile().AimTrigger = _cmbAimTrigger.SelectedItem.ToString(); QueueSave(); } };
            aimCard.Controls.Add(_cmbAimTrigger);

            aimCard.Controls.Add(new Label { Text = "Slow Speed", Location = new Point(14, 98), AutoSize = true, ForeColor = Theme.TextMuted });
            _slAimScale = new FlatSlider { Location = new Point(120, 96), Width = 200, Minimum = 20, Maximum = 95 };
            _lblAimScaleVal = new Label { Location = new Point(328, 98), AutoSize = true };
            aimCard.Controls.Add(_slAimScale); aimCard.Controls.Add(_lblAimScaleVal);

            aimCard.Controls.Add(new Label { Text = "Extra Smooth", Location = new Point(14, 134), AutoSize = true, ForeColor = Theme.TextMuted });
            _slAimCurve = new FlatSlider { Location = new Point(120, 132), Width = 200, Minimum = 0, Maximum = 15 };
            _lblAimCurveVal = new Label { Location = new Point(328, 134), AutoSize = true };
            aimCard.Controls.Add(_slAimCurve); aimCard.Controls.Add(_lblAimCurveVal);

            EventHandler aimSync = delegate
            {
                _lblAimScaleVal.Text = (_slAimScale.Value / 100.0).ToString("0.00") + "x";
                _lblAimCurveVal.Text = "+" + (_slAimCurve.Value / 10.0).ToString("0.0");
                if (_loadingUi) return;
                ControllerProfile prof = GetEditingProfile();
                prof.AimSensitivityScale = _slAimScale.Value / 100.0; prof.AimCurveBoost = _slAimCurve.Value / 10.0;
                QueueSave();
            };
            _slAimScale.ValueChanged += aimSync; _slAimCurve.ValueChanged += aimSync;

            // Gyro / Fine-Aim Inner Assist
            var gyroCard = CreateCard(430, 426, 416, 178, "Micro-Aim Assist (Inner Stick Zone)", "Makes tiny stick adjustments extra gentle for fine aiming.");
            page.Controls.Add(gyroCard);
            _swGyroAssist = new ToggleSwitch { Location = new Point(356, 10) };
            _swGyroAssist.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().GyroAssistEnabled = _swGyroAssist.Checked; QueueSave(); } };
            gyroCard.Controls.Add(_swGyroAssist);

            gyroCard.Controls.Add(new Label { Text = "Micro Speed", Location = new Point(14, 68), AutoSize = true, ForeColor = Theme.TextMuted });
            _slGyroScale = new FlatSlider { Location = new Point(120, 66), Width = 200, Minimum = 10, Maximum = 100 };
            _lblGyroScaleVal = new Label { Location = new Point(328, 68), AutoSize = true };
            gyroCard.Controls.Add(_slGyroScale); gyroCard.Controls.Add(_lblGyroScaleVal);

            gyroCard.Controls.Add(new Label { Text = "Inner Zone", Location = new Point(14, 114), AutoSize = true, ForeColor = Theme.TextMuted });
            _slGyroZone = new FlatSlider { Location = new Point(120, 112), Width = 200, Minimum = 10, Maximum = 60 };
            _lblGyroZoneVal = new Label { Location = new Point(328, 114), AutoSize = true };
            gyroCard.Controls.Add(_slGyroZone); gyroCard.Controls.Add(_lblGyroZoneVal);

            EventHandler gyroSync = delegate
            {
                _lblGyroScaleVal.Text = (_slGyroScale.Value / 100.0).ToString("0.00") + "x";
                _lblGyroZoneVal.Text = _slGyroZone.Value + "%";
                if (_loadingUi) return;
                ControllerProfile prof = GetEditingProfile();
                prof.GyroAssistScale = _slGyroScale.Value / 100.0; prof.GyroAssistInnerZone = _slGyroZone.Value / 100.0;
                QueueSave();
            };
            _slGyroScale.ValueChanged += gyroSync; _slGyroZone.ValueChanged += gyroSync;

            // Outer-Ring Auto-Sprint Card
            var sprintCard = CreateCard(0, 616, 415, 150, "Outer-Ring Auto-Sprint", "Holds Sprint (L3) automatically when tilting the Left Stick past the edge.");
            page.Controls.Add(sprintCard);
            _swAutoSprint = new ToggleSwitch { Location = new Point(355, 10) };
            _swAutoSprint.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().AutoSprintEnabled = _swAutoSprint.Checked; QueueSave(); } };
            sprintCard.Controls.Add(_swAutoSprint);

            sprintCard.Controls.Add(new Label { Text = "Sprint Button", Location = new Point(14, 58), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbSprintBtn = new ComboBox { Location = new Point(120, 54), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbSprintBtn.Items.AddRange(new object[] { "L3", "A", "LB", "RB" });
            _cmbSprintBtn.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbSprintBtn.SelectedItem != null) { GetEditingProfile().AutoSprintButton = _cmbSprintBtn.SelectedItem.ToString(); QueueSave(); } };
            sprintCard.Controls.Add(_cmbSprintBtn);

            sprintCard.Controls.Add(new Label { Text = "Tilt Trigger", Location = new Point(14, 100), AutoSize = true, ForeColor = Theme.TextMuted });
            _slSprintThresh = new FlatSlider { Location = new Point(120, 98), Width = 210, Minimum = 65, Maximum = 98 };
            _lblSprintThreshVal = new Label { Location = new Point(338, 100), AutoSize = true };
            _slSprintThresh.ValueChanged += delegate { _lblSprintThreshVal.Text = _slSprintThresh.Value + "%"; if (!_loadingUi) { GetEditingProfile().AutoSprintThreshold = _slSprintThresh.Value / 100.0; QueueSave(); } };
            sprintCard.Controls.Add(_slSprintThresh); sprintCard.Controls.Add(_lblSprintThreshVal);

            // Stick Drift Health & Auto-Fix Card
            var driftCard = CreateCard(430, 616, 416, 150, "Stick Drift Health & Auto-Fix", "Tracks idle wobble and sets the lowest clean deadzone automatically.");
            page.Controls.Add(driftCard);
            _lblDriftStatus = new Label { Text = "Idle Drift: LS 0.0%  |  RS 0.0% (Move & release sticks)", Location = new Point(14, 56), Size = new Size(388, 32), ForeColor = Theme.TextPrimary };
            driftCard.Controls.Add(_lblDriftStatus);
            Button btnAutoFixDrift = CreateActionButton("Auto-Fix Stick Drift", 14, 98, 220, 34, Theme.AccentBlue);
            btnAutoFixDrift.Click += delegate
            {
                List<ControllerTelemetry> list = _engine.GetTelemetrySnapshots();
                ControllerProfile prof = GetEditingProfile();
                if (list.Count > 0 && list[0].Connected)
                {
                    prof.LeftStick.Deadzone = ControllerSession.ComputeRecommendedDeadzone(list[0].IdleDriftLeft);
                    prof.RightStick.Deadzone = ControllerSession.ComputeRecommendedDeadzone(list[0].IdleDriftRight);
                    _engine.RecalibrateAll();
                }
                else
                {
                    prof.LeftStick.Deadzone = Math.Max(prof.LeftStick.Deadzone, 0.05);
                    prof.RightStick.Deadzone = Math.Max(prof.RightStick.Deadzone, 0.05);
                }
                LoadStickSubUi();
                QueueSave();
            };
            driftCard.Controls.Add(btnAutoFixDrift);

            return page;
        }

        // ==================== 4. BUTTONS & REMAP ====================
        private Panel BuildButtonsRemapPage()
        {
            var page = new Panel { AutoScroll = true };

            var remapCard = CreateCard(0, 0, 846, 226, "Button Remapper (Swap or Unbind Any Button)", "Change what any physical button outputs in games—great for Nintendo or custom layouts.");
            page.Controls.Add(remapCard);

            Button btnNint = CreateActionButton("Nintendo Swap (A<->B, X<->Y)", 14, 54, 210, 28, Theme.BgInput);
            btnNint.Click += delegate { var r = GetEditingProfile().Remap; r.A = "B"; r.B = "A"; r.X = "Y"; r.Y = "X"; LoadRemapCombos(); QueueSave(); };
            Button btnTriggers = CreateActionButton("Swap Bumpers & Triggers", 232, 54, 194, 28, Theme.BgInput);
            btnTriggers.Click += delegate { var r = GetEditingProfile().Remap; r.LB = "LT"; r.LT = "LB"; r.RB = "RT"; r.RT = "RB"; LoadRemapCombos(); QueueSave(); };
            Button btnResetR = CreateActionButton("Reset All to Normal", 434, 54, 160, 28, Theme.AccentBlue);
            btnResetR.Click += delegate { GetEditingProfile().Remap.ResetDefaults(); LoadRemapCombos(); QueueSave(); };
            remapCard.Controls.Add(btnNint); remapCard.Controls.Add(btnTriggers); remapCard.Controls.Add(btnResetR);

            string[] keys = ButtonRemapConfig.RemapKeys;
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                int col = i % 4;
                int row = i / 4;
                int bx = 14 + col * 208;
                int by = 96 + row * 40;
                remapCard.Controls.Add(new Label { Text = key + " ->", Location = new Point(bx, by + 4), AutoSize = true, ForeColor = Theme.TextMuted });
                var cmb = new ComboBox { Location = new Point(bx + 54, by), Width = 132, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
                cmb.Items.AddRange(ButtonRemapConfig.TargetChoices);
                cmb.SelectedIndexChanged += delegate { if (!_loadingUi && cmb.SelectedItem != null) { GetEditingProfile().Remap.SetTarget(key, cmb.SelectedItem.ToString()); QueueSave(); } };
                remapCard.Controls.Add(cmb);
                _remapCombos[key] = cmb;
            }

            // Tap / Hold / Double-Tap Dual Actions
            var dualCard = CreateCard(0, 238, 846, 154, "Tap / Hold / Double-Tap Dual Actions", "One button can perform 3 actions: quick tap, long hold, or fast double-tap.");
            page.Controls.Add(dualCard);
            _swDualEnabled = new ToggleSwitch { Location = new Point(786, 10) };
            _swDualEnabled.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().DualActionsEnabled = _swDualEnabled.Checked; QueueSave(); } };
            dualCard.Controls.Add(_swDualEnabled);

            dualCard.Controls.Add(new Label { Text = "Rule Active", Location = new Point(14, 62), AutoSize = true });
            _swDualRuleEnabled = new ToggleSwitch { Location = new Point(100, 60) };
            _swDualRuleEnabled.CheckedChanged += delegate { if (!_loadingUi) { GetFirstDual().Enabled = _swDualRuleEnabled.Checked; QueueSave(); } };
            dualCard.Controls.Add(_swDualRuleEnabled);

            dualCard.Controls.Add(new Label { Text = "Button", Location = new Point(168, 62), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbDualSrc = new ComboBox { Location = new Point(222, 58), Width = 84, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbDualSrc.Items.AddRange(ButtonRemapConfig.RemapKeys);
            _cmbDualSrc.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbDualSrc.SelectedItem != null) { GetFirstDual().SourceButton = _cmbDualSrc.SelectedItem.ToString(); QueueSave(); } };
            dualCard.Controls.Add(_cmbDualSrc);

            dualCard.Controls.Add(new Label { Text = "Hold ms", Location = new Point(324, 62), AutoSize = true, ForeColor = Theme.TextMuted });
            _txtDualHoldMs = new TextBox { Text = "350", Location = new Point(386, 58), Width = 58, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            _txtDualHoldMs.TextChanged += delegate { int v; if (!_loadingUi && int.TryParse(_txtDualHoldMs.Text, out v)) { GetFirstDual().HoldThresholdMs = Math.Max(150, Math.Min(1200, v)); QueueSave(); } };
            dualCard.Controls.Add(_txtDualHoldMs);

            dualCard.Controls.Add(new Label { Text = "Quick Tap ->", Location = new Point(14, 108), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbDualTap = new ComboBox { Location = new Point(102, 104), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbDualTap.Items.AddRange(ButtonRemapConfig.TargetChoices);
            _cmbDualTap.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbDualTap.SelectedItem != null) { GetFirstDual().TapOutput = _cmbDualTap.SelectedItem.ToString(); QueueSave(); } };
            dualCard.Controls.Add(_cmbDualTap);

            dualCard.Controls.Add(new Label { Text = "Long Hold ->", Location = new Point(242, 108), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbDualHold = new ComboBox { Location = new Point(334, 104), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbDualHold.Items.AddRange(ButtonRemapConfig.TargetChoices);
            _cmbDualHold.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbDualHold.SelectedItem != null) { GetFirstDual().HoldOutput = _cmbDualHold.SelectedItem.ToString(); QueueSave(); } };
            dualCard.Controls.Add(_cmbDualHold);

            dualCard.Controls.Add(new Label { Text = "Double-Tap ->", Location = new Point(474, 108), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbDualDouble = new ComboBox { Location = new Point(574, 104), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbDualDouble.Items.AddRange(ButtonRemapConfig.TargetChoices);
            _cmbDualDouble.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbDualDouble.SelectedItem != null) { GetFirstDual().DoubleTapOutput = _cmbDualDouble.SelectedItem.ToString(); QueueSave(); } };
            dualCard.Controls.Add(_cmbDualDouble);

            // Turbo Rapid-Fire + Chords
            var turboCard = CreateCard(0, 404, 846, 174, "Turbo Rapid-Fire & Controller Shortcuts", "Hold selected buttons to auto-tap rapidly at up to 30 times per second.");
            page.Controls.Add(turboCard);
            _swTurbo = new ToggleSwitch { Location = new Point(786, 10) };
            _swTurbo.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().TurboEnabled = _swTurbo.Checked; QueueSave(); } };
            turboCard.Controls.Add(_swTurbo);

            turboCard.Controls.Add(new Label { Text = "Tap Speed", Location = new Point(14, 60), AutoSize = true, ForeColor = Theme.TextMuted });
            _slTurboHz = new FlatSlider { Location = new Point(98, 58), Width = 220, Minimum = 2, Maximum = 30 };
            _lblTurboHz = new Label { Location = new Point(326, 60), AutoSize = true };
            _slTurboHz.ValueChanged += delegate { _lblTurboHz.Text = _slTurboHz.Value + " Hz"; if (!_loadingUi) { GetEditingProfile().TurboRateHz = _slTurboHz.Value; QueueSave(); } };
            turboCard.Controls.Add(_slTurboHz); turboCard.Controls.Add(_lblTurboHz);

            turboCard.Controls.Add(new Label { Text = "Live Chords Enabled", Location = new Point(450, 60), AutoSize = true });
            _swChords = new ToggleSwitch { Location = new Point(604, 58) };
            _swChords.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().ChordsEnabled = _swChords.Checked; QueueSave(); } };
            turboCard.Controls.Add(_swChords);

            string[] btns = new string[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT" };
            for (int i = 0; i < btns.Length; i++)
            {
                string name = btns[i];
                Button pill = CreateActionButton(name, 14 + i * 102, 102, 92, 34, Theme.BgInput);
                pill.Click += delegate
                {
                    ControllerProfile prof = GetEditingProfile();
                    if (prof.TurboButtons.Contains(name)) prof.TurboButtons.Remove(name); else prof.TurboButtons.Add(name);
                    RefreshTurboPills(prof);
                    QueueSave();
                };
                turboCard.Controls.Add(pill);
                _turboPills[name] = pill;
            }
            turboCard.Controls.Add(new Label { Text = "Chords: Back+Start+L3 (Vibration) | Back+Start+R3 (Mouse) | Back+Start+D-Pad L/R (Swap P1/P2) | Back+D-Pad Up/Down (Master %)", Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(14, 146), AutoSize = true });

            return page;
        }

        private DualActionBinding GetFirstDual()
        {
            ControllerProfile prof = GetEditingProfile();
            if (prof.DualActions == null) prof.DualActions = new List<DualActionBinding>();
            if (prof.DualActions.Count == 0) prof.DualActions.Add(new DualActionBinding());
            return prof.DualActions[0];
        }

        // ==================== 5. SHORTCUTS & MACROS ====================
        private Panel BuildShortcutsMacrosPage()
        {
            var page = new Panel { AutoScroll = true };

            var shiftCard = CreateCard(0, 0, 846, 232, "Windows Media & System Shortcuts (Shift-Layer)", "Hold the Modifier button + another button to trigger Windows volume, media, or screenshots.");
            page.Controls.Add(shiftCard);
            _swShiftEnabled = new ToggleSwitch { Location = new Point(786, 10) };
            _swShiftEnabled.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().ShiftLayerEnabled = _swShiftEnabled.Checked; QueueSave(); } };
            shiftCard.Controls.Add(_swShiftEnabled);

            shiftCard.Controls.Add(new Label { Text = "Hold Modifier", Location = new Point(14, 58), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbShiftMod = new ComboBox { Location = new Point(112, 54), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbShiftMod.Items.AddRange(new object[] { "Back", "LB", "RB" });
            _cmbShiftMod.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbShiftMod.SelectedItem != null) { GetEditingProfile().ShiftModifier = _cmbShiftMod.SelectedItem.ToString(); QueueSave(); } };
            shiftCard.Controls.Add(_cmbShiftMod);

            _lstShiftBindings = new ListBox { Location = new Point(14, 90), Size = new Size(440, 126), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            shiftCard.Controls.Add(_lstShiftBindings);

            _cmbShiftBtn = new ComboBox { Location = new Point(472, 90), Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbShiftBtn.Items.AddRange(new object[] { "A", "B", "X", "Y", "LB", "RB", "DPAD_UP", "DPAD_DOWN", "DPAD_LEFT", "DPAD_RIGHT" });
            _cmbShiftBtn.SelectedIndex = 0;
            _cmbShiftAct = new ComboBox { Location = new Point(642, 90), Width = 190, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbShiftAct.Items.AddRange(WinInputSender.AvailableActions);
            _cmbShiftAct.SelectedIndex = 0;
            shiftCard.Controls.Add(_cmbShiftBtn); shiftCard.Controls.Add(_cmbShiftAct);

            Button btnAddShift = CreateActionButton("Add / Update", 472, 134, 175, 34, Theme.AccentBlue);
            btnAddShift.Click += delegate
            {
                if (_cmbShiftBtn.SelectedItem == null || _cmbShiftAct.SelectedItem == null) return;
                string btn = _cmbShiftBtn.SelectedItem.ToString(), act = _cmbShiftAct.SelectedItem.ToString();
                ControllerProfile prof = GetEditingProfile();
                ShiftBinding existing = null;
                for (int i = 0; i < prof.ShiftBindings.Count; i++) if (prof.ShiftBindings[i].Button == btn) { existing = prof.ShiftBindings[i]; break; }
                if (existing != null) existing.Action = act; else prof.ShiftBindings.Add(new ShiftBinding(btn, act));
                RefreshShiftList(prof); QueueSave();
            };
            Button btnRemShift = CreateActionButton("Remove Selected", 658, 134, 174, 34, Theme.AccentRed);
            btnRemShift.Click += delegate { int idx = _lstShiftBindings.SelectedIndex; ControllerProfile prof = GetEditingProfile(); if (idx >= 0 && idx < prof.ShiftBindings.Count) { prof.ShiftBindings.RemoveAt(idx); RefreshShiftList(prof); QueueSave(); } };
            shiftCard.Controls.Add(btnAddShift); shiftCard.Controls.Add(btnRemShift);

            // Desktop Mouse Mode
            var deskCard = CreateCard(0, 244, 846, 132, "Desktop Mouse Mode", "Use Left Stick as mouse cursor, Right Stick Y to scroll, A=Left Click, B=Right Click.");
            page.Controls.Add(deskCard);
            deskCard.Controls.Add(new Label { Text = "Enable Mouse Mode", Location = new Point(14, 58), AutoSize = true });
            _swDesktopManual = new ToggleSwitch { Location = new Point(160, 56) };
            _swDesktopManual.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().DesktopMouseEnabled = _swDesktopManual.Checked; QueueSave(); } };
            deskCard.Controls.Add(_swDesktopManual);

            deskCard.Controls.Add(new Label { Text = "Auto on Desktop/Browsers", Location = new Point(230, 58), AutoSize = true });
            _swDesktopAuto = new ToggleSwitch { Location = new Point(420, 56) };
            _swDesktopAuto.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().DesktopAutoOnApps = _swDesktopAuto.Checked; QueueSave(); } };
            deskCard.Controls.Add(_swDesktopAuto);

            deskCard.Controls.Add(new Label { Text = "Mute Gamepad in Mouse Mode", Location = new Point(490, 58), AutoSize = true });
            _swDesktopSuppress = new ToggleSwitch { Location = new Point(710, 56) };
            _swDesktopSuppress.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().SuppressGamepadInDesktopMode = _swDesktopSuppress.Checked; QueueSave(); } };
            deskCard.Controls.Add(_swDesktopSuppress);

            deskCard.Controls.Add(new Label { Text = "Cursor Speed", Location = new Point(14, 96), AutoSize = true, ForeColor = Theme.TextMuted });
            _slDesktopSpeed = new FlatSlider { Location = new Point(120, 94), Width = 240, Minimum = 3, Maximum = 40 };
            _lblDesktopSpeed = new Label { Location = new Point(370, 96), AutoSize = true };
            _slDesktopSpeed.ValueChanged += delegate { _lblDesktopSpeed.Text = _slDesktopSpeed.Value.ToString(); if (!_loadingUi) { GetEditingProfile().DesktopMouseSpeed = _slDesktopSpeed.Value; QueueSave(); } };
            deskCard.Controls.Add(_slDesktopSpeed); deskCard.Controls.Add(_lblDesktopSpeed);

            // Macro Sequencer
            var macroCard = CreateCard(0, 388, 846, 310, "Multi-Step Macro Sequencer & Live Recorder", "Trigger timed button combos automatically with a shortcut, or record your presses live.");
            page.Controls.Add(macroCard);
            _swMacrosMaster = new ToggleSwitch { Location = new Point(786, 10) };
            _swMacrosMaster.CheckedChanged += delegate { if (!_loadingUi) { GetEditingProfile().MacrosEnabled = _swMacrosMaster.Checked; QueueSave(); } };
            macroCard.Controls.Add(_swMacrosMaster);

            _lstMacros = new ListBox { Location = new Point(14, 56), Size = new Size(230, 198), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            _lstMacros.SelectedIndexChanged += delegate { if (!_loadingUi) { _selectedMacroIdx = Math.Max(0, _lstMacros.SelectedIndex); LoadSelectedMacroUi(); } };
            macroCard.Controls.Add(_lstMacros);

            Button btnNewM = CreateActionButton("New", 14, 264, 110, 30, Theme.AccentBlue);
            btnNewM.Click += delegate { ControllerProfile prof = GetEditingProfile(); var m = new MacroDefinition { Name = "Macro " + (prof.Macros.Count + 1), Enabled = true, TriggerChord = "LB+RB" }; m.Steps.Add(new MacroStep("A", 50, 50)); prof.Macros.Add(m); _selectedMacroIdx = prof.Macros.Count - 1; RefreshMacroList(prof); QueueSave(); };
            Button btnDelM = CreateActionButton("Delete", 134, 264, 110, 30, Theme.AccentRed);
            btnDelM.Click += delegate { ControllerProfile prof = GetEditingProfile(); if (_selectedMacroIdx >= 0 && _selectedMacroIdx < prof.Macros.Count) { prof.Macros.RemoveAt(_selectedMacroIdx); _selectedMacroIdx = 0; RefreshMacroList(prof); QueueSave(); } };
            macroCard.Controls.Add(btnNewM); macroCard.Controls.Add(btnDelM);

            macroCard.Controls.Add(new Label { Text = "On", Location = new Point(260, 58), AutoSize = true });
            _swMacroEnabled = new ToggleSwitch { Location = new Point(290, 56) };
            _swMacroEnabled.CheckedChanged += delegate { var m = GetSelectedMacro(); if (!_loadingUi && m != null) { m.Enabled = _swMacroEnabled.Checked; RefreshMacroList(GetEditingProfile()); QueueSave(); } };
            macroCard.Controls.Add(_swMacroEnabled);

            _cmbMacroChord = new ComboBox { Location = new Point(350, 54), Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbMacroChord.Items.AddRange(new object[] { "LB+RB", "L3+R3", "Back+X", "Back+Y", "Start+LB", "Start+RB", "LT+RT" });
            _cmbMacroChord.SelectedIndexChanged += delegate { var m = GetSelectedMacro(); if (!_loadingUi && m != null && _cmbMacroChord.SelectedItem != null) { m.TriggerChord = _cmbMacroChord.SelectedItem.ToString(); QueueSave(); } };
            macroCard.Controls.Add(_cmbMacroChord);

            _txtMacroName = new TextBox { Location = new Point(470, 54), Width = 170, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            Button btnRenM = CreateActionButton("Rename", 648, 52, 82, 26, Theme.BgInput);
            btnRenM.Click += delegate { var m = GetSelectedMacro(); if (m != null && !string.IsNullOrWhiteSpace(_txtMacroName.Text)) { m.Name = _txtMacroName.Text.Trim(); RefreshMacroList(GetEditingProfile()); QueueSave(); } };
            Button btnRunM = CreateActionButton("Test Run", 738, 52, 94, 26, Theme.AccentGreen);
            btnRunM.Click += delegate { var m = GetSelectedMacro(); if (m != null) _engine.TestRunMacroOnFirst(m); };
            macroCard.Controls.Add(_txtMacroName); macroCard.Controls.Add(btnRenM); macroCard.Controls.Add(btnRunM);

            _lstMacroSteps = new ListBox { Location = new Point(260, 90), Size = new Size(572, 128), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            macroCard.Controls.Add(_lstMacroSteps);

            _cmbStepBtn = new ComboBox { Location = new Point(260, 226), Width = 96, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbStepBtn.Items.AddRange(new object[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "DPAD_UP", "DPAD_DOWN", "DPAD_LEFT", "DPAD_RIGHT" });
            _cmbStepBtn.SelectedIndex = 0;
            _txtStepHold = new TextBox { Text = "50", Location = new Point(366, 226), Width = 50, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            _txtStepDelay = new TextBox { Text = "50", Location = new Point(424, 226), Width = 50, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            Button btnAddStep = CreateActionButton("Add Step", 484, 224, 90, 28, Theme.AccentBlue);
            btnAddStep.Click += delegate { var m = GetSelectedMacro(); int h, d; if (m == null || _cmbStepBtn.SelectedItem == null) return; if (!int.TryParse(_txtStepHold.Text, out h)) h = 50; if (!int.TryParse(_txtStepDelay.Text, out d)) d = 50; m.Steps.Add(new MacroStep(_cmbStepBtn.SelectedItem.ToString(), Math.Max(15, h), Math.Max(0, d))); LoadSelectedMacroUi(); QueueSave(); };
            Button btnRemStep = CreateActionButton("Remove Step", 582, 224, 108, 28, Theme.BgInput);
            btnRemStep.Click += delegate { var m = GetSelectedMacro(); int idx = _lstMacroSteps.SelectedIndex; if (m != null && idx >= 0 && idx < m.Steps.Count) { m.Steps.RemoveAt(idx); LoadSelectedMacroUi(); QueueSave(); } };
            _btnRecordMacro = CreateActionButton("Record Live", 698, 224, 134, 28, Theme.AccentAmber);
            _btnRecordMacro.Click += delegate
            {
                var m = GetSelectedMacro(); if (m == null) return;
                if (!_recordingMacro) { _recordedSteps.Clear(); _recPendingBtn = null; _recPrevButtons = 0; _recPrevLT = 0; _recPrevRT = 0; _recordingMacro = true; _btnRecordMacro.Text = "Stop Recording"; _btnRecordMacro.BackColor = Theme.AccentRed; }
                else { _recordingMacro = false; if (_recPendingBtn != null) _recordedSteps.Add(new MacroStep(_recPendingBtn, 55, 30)); if (_recordedSteps.Count > 0) { m.Steps.Clear(); m.Steps.AddRange(_recordedSteps); } _btnRecordMacro.Text = "Record Live"; _btnRecordMacro.BackColor = Theme.AccentAmber; LoadSelectedMacroUi(); QueueSave(); }
            };
            macroCard.Controls.Add(_cmbStepBtn); macroCard.Controls.Add(_txtStepHold); macroCard.Controls.Add(_txtStepDelay);
            macroCard.Controls.Add(btnAddStep); macroCard.Controls.Add(btnRemStep); macroCard.Controls.Add(_btnRecordMacro);
            macroCard.Controls.Add(new Label { Text = "Tip: Choose Button, Hold(ms), Wait(ms) or press Record Live and press buttons on your controller.", Font = Theme.FontSmall, ForeColor = Theme.TextMuted, Location = new Point(260, 268), AutoSize = true });

            return page;
        }

        private MacroDefinition GetSelectedMacro()
        {
            ControllerProfile prof = GetEditingProfile();
            if (prof.Macros == null || prof.Macros.Count == 0) return null;
            if (_selectedMacroIdx < 0 || _selectedMacroIdx >= prof.Macros.Count) _selectedMacroIdx = 0;
            return prof.Macros[_selectedMacroIdx];
        }

        // ==================== 6. GAMES & PROFILES ====================
        private Panel BuildProfilesPage()
        {
            var page = new Panel { AutoScroll = true };
            var left = CreateCard(0, 0, 270, 590, "Game Profiles", "Auto-creates & switches settings when any game opens.");
            page.Controls.Add(left);

            _lstProfiles = new ListBox { Location = new Point(14, 56), Size = new Size(242, 310), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            _lstProfiles.SelectedIndexChanged += delegate { if (!_loadingUi && _lstProfiles.SelectedItem != null) { _selectedProfileName = _lstProfiles.SelectedItem.ToString(); LoadProfileEditorFields(); } };
            left.Controls.Add(_lstProfiles);

            Button btnNew = CreateActionButton("New", 14, 378, 74, 32, Theme.AccentBlue);
            btnNew.Click += delegate { string baseName = "GameProfile"; int idx = 1; while (_editCfg.FindProfile(baseName + idx) != null) idx++; ControllerProfile np = GetEditingProfile().Clone(); np.Name = baseName + idx; np.MatchProcessNames.Clear(); _editCfg.Profiles.Add(np); _selectedProfileName = np.Name; RefreshProfileList(); QueueSave(); };
            Button btnDup = CreateActionButton("Duplicate", 94, 378, 84, 32, Theme.BgInput);
            btnDup.Click += delegate { ControllerProfile cur = _editCfg.FindProfile(_selectedProfileName); if (cur == null) return; ControllerProfile np = cur.Clone(); np.Name = cur.Name + "_Copy"; _editCfg.Profiles.Add(np); _selectedProfileName = np.Name; RefreshProfileList(); QueueSave(); };
            Button btnDel = CreateActionButton("Delete", 184, 378, 72, 32, Theme.AccentRed);
            btnDel.Click += delegate { if (string.Equals(_selectedProfileName, "Default", StringComparison.OrdinalIgnoreCase)) return; ControllerProfile cur = _editCfg.FindProfile(_selectedProfileName); if (cur != null) _editCfg.Profiles.Remove(cur); _selectedProfileName = "Default"; RefreshProfileList(); QueueSave(); };
            left.Controls.Add(btnNew); left.Controls.Add(btnDup); left.Controls.Add(btnDel);

            Button btnScanGames = CreateActionButton("Scan PC Games & Auto-Add", 14, 420, 242, 34, Theme.AccentGreen);
            btnScanGames.Click += delegate
            {
                int added = _engine.ScanAndCreateInstalledGameProfiles();
                _editCfg = _engine.GetConfigSnapshot();
                RefreshProfileList();
                MessageBox.Show(added > 0
                    ? string.Format("Discovered and added {0} new PC game profile(s)!", added)
                    : "All installed PC games in your scan folders already have profiles.",
                    "AutoPad PC Game Scanner");
            };
            left.Controls.Add(btnScanGames);

            left.Controls.Add(new Label { Text = "Auto-Switch by Game", Location = new Point(14, 472), AutoSize = true });
            _swAutoSwitch = new ToggleSwitch { Location = new Point(210, 470) };
            _swAutoSwitch.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.AutoSwitchProfiles = _swAutoSwitch.Checked; if (!_editCfg.AutoSwitchProfiles) _editCfg.PinnedProfileName = _selectedProfileName; QueueSave(); } };
            left.Controls.Add(_swAutoSwitch);

            left.Controls.Add(new Label { Text = "Auto-Create Game Profile", Location = new Point(14, 510), AutoSize = true });
            _swAutoCreateProfiles = new ToggleSwitch { Location = new Point(210, 508) };
            _swAutoCreateProfiles.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.AutoCreateGameProfiles = _swAutoCreateProfiles.Checked; QueueSave(); } };
            left.Controls.Add(_swAutoCreateProfiles);

            left.Controls.Add(new Label { Text = "Auto-Pick PS4 (Sony)", Location = new Point(14, 548), AutoSize = true });
            _swAutoPickDs4 = new ToggleSwitch { Location = new Point(210, 546) };
            _swAutoPickDs4.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.AutoPickDs4ForPsGames = _swAutoPickDs4.Checked; QueueSave(); } };
            left.Controls.Add(_swAutoPickDs4);

            var right = CreateCard(286, 0, 560, 418, "Profile Rules, Virtual Pad Type & DS4 Lightbar", "Pick Xbox 360 (works everywhere) or DualShock 4 (shows PlayStation icons).");
            page.Controls.Add(right);

            right.Controls.Add(new Label { Text = "Profile Name", Location = new Point(16, 56), AutoSize = true, ForeColor = Theme.TextMuted });
            _txtProfName = new TextBox { Location = new Point(16, 78), Size = new Size(300, 26), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            right.Controls.Add(_txtProfName);

            right.Controls.Add(new Label { Text = "Virtual Pad Type", Location = new Point(332, 56), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbEmulationTarget = new ComboBox { Location = new Point(332, 78), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbEmulationTarget.Items.AddRange(new object[] { "Xbox360", "DualShock4" });
            right.Controls.Add(_cmbEmulationTarget);

            right.Controls.Add(new Label { Text = "Game .exe Names (e.g. GTA5_Enhanced.exe)", Location = new Point(16, 116), AutoSize = true, ForeColor = Theme.TextMuted });
            _txtMatchExes = new TextBox { Location = new Point(16, 138), Size = new Size(526, 26), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            right.Controls.Add(_txtMatchExes);

            right.Controls.Add(new Label { Text = "Pick Open App:", Location = new Point(16, 176), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbRunningApps = new ComboBox { Location = new Point(16, 198), Width = 380, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            Button btnRefApps = CreateActionButton("Refresh", 404, 196, 68, 28, Theme.BgInput); btnRefApps.Click += delegate { PopulateRunningApps(); };
            Button btnAddApp = CreateActionButton("Add", 478, 196, 64, 28, Theme.AccentBlue);
            btnAddApp.Click += delegate { if (_cmbRunningApps.SelectedItem == null) return; string exe = _cmbRunningApps.SelectedItem.ToString(); string cur = _txtMatchExes.Text.Trim(); if (string.IsNullOrEmpty(cur)) _txtMatchExes.Text = exe; else if (cur.IndexOf(exe, StringComparison.OrdinalIgnoreCase) < 0) _txtMatchExes.Text = cur + ", " + exe; };
            right.Controls.Add(_cmbRunningApps); right.Controls.Add(btnRefApps); right.Controls.Add(btnAddApp);

            // DS4 Lightbar RGB
            right.Controls.Add(new Label { Text = "DS4 Lightbar Color (RGB):", Location = new Point(16, 240), AutoSize = true, ForeColor = Theme.TextMuted });
            _pnlDs4Preview = new Panel { Location = new Point(190, 238), Size = new Size(34, 22), BackColor = Theme.AccentBlue };
            right.Controls.Add(_pnlDs4Preview);
            _slDs4R = new FlatSlider { Location = new Point(16, 270), Width = 160, Minimum = 0, Maximum = 255 };
            _slDs4G = new FlatSlider { Location = new Point(192, 270), Width = 160, Minimum = 0, Maximum = 255 };
            _slDs4B = new FlatSlider { Location = new Point(368, 270), Width = 160, Minimum = 0, Maximum = 255 };
            EventHandler ds4ColorSync = delegate
            {
                _pnlDs4Preview.BackColor = Color.FromArgb(_slDs4R.Value, _slDs4G.Value, _slDs4B.Value);
                if (_loadingUi) return;
                ControllerProfile p = _editCfg.FindProfile(_selectedProfileName);
                if (p != null) { p.Ds4LightbarR = _slDs4R.Value; p.Ds4LightbarG = _slDs4G.Value; p.Ds4LightbarB = _slDs4B.Value; QueueSave(); }
            };
            _slDs4R.ValueChanged += ds4ColorSync; _slDs4G.ValueChanged += ds4ColorSync; _slDs4B.ValueChanged += ds4ColorSync;
            right.Controls.Add(_slDs4R); right.Controls.Add(_slDs4G); right.Controls.Add(_slDs4B);

            Button btnApplyProf = CreateActionButton("Save Profile", 16, 322, 132, 34, Theme.AccentGreen);
            btnApplyProf.Click += delegate
            {
                ControllerProfile p = _editCfg.FindProfile(_selectedProfileName); if (p == null) return;
                if (!string.Equals(p.Name, "Default", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(_txtProfName.Text)) { p.Name = _txtProfName.Text.Trim(); _selectedProfileName = p.Name; }
                if (_cmbEmulationTarget.SelectedItem != null) p.EmulationTarget = _cmbEmulationTarget.SelectedItem.ToString();
                p.MatchProcessNames.Clear();
                string[] parts = _txtMatchExes.Text.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++) { string s = parts[i].Trim(); if (!string.IsNullOrEmpty(s)) p.MatchProcessNames.Add(s); }
                if (!_editCfg.AutoSwitchProfiles) _editCfg.PinnedProfileName = p.Name;
                RefreshProfileList(); QueueSave();
            };
            Button btnSmartTargets = CreateActionButton("Auto-Pick Xbox/PS4", 156, 322, 162, 34, Theme.AccentBlue);
            btnSmartTargets.Click += delegate
            {
                int changed = _engine.ApplySmartTargetsToExistingProfiles();
                _editCfg = _engine.GetConfigSnapshot();
                RefreshProfileList();
                MessageBox.Show(changed > 0
                    ? string.Format("Updated {0} PlayStation/Xbox game profile target(s) automatically!", changed)
                    : "All game profile targets already match their recommended controller type.",
                    "Smart Target Picker");
            };
            Button btnExport = CreateActionButton("Export", 326, 322, 102, 34, Theme.BgInput);
            btnExport.Click += delegate { ControllerProfile p = _editCfg.FindProfile(_selectedProfileName); if (p == null) return; using (var sfd = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = p.Name + ".autopad.json" }) { if (sfd.ShowDialog() == DialogResult.OK) { string err; if (BackupManager.ExportProfile(p, sfd.FileName, out err)) MessageBox.Show("Profile exported.", "AutoPad Studio"); else MessageBox.Show("Export failed: " + err); } } };
            Button btnImport = CreateActionButton("Import", 436, 322, 106, 34, Theme.BgInput);
            btnImport.Click += delegate { using (var ofd = new OpenFileDialog { Filter = "JSON (*.json)|*.json" }) { if (ofd.ShowDialog() == DialogResult.OK) { string err; ControllerProfile imp = BackupManager.ImportProfile(ofd.FileName, out err); if (imp != null) { ControllerProfile ex = _editCfg.FindProfile(imp.Name); if (ex != null) _editCfg.Profiles.Remove(ex); _editCfg.Profiles.Add(imp); _selectedProfileName = imp.Name; RefreshProfileList(); QueueSave(); } else MessageBox.Show("Import failed: " + err); } } };
            right.Controls.Add(btnApplyProf); right.Controls.Add(btnSmartTargets); right.Controls.Add(btnExport); right.Controls.Add(btnImport);

            _lblProfileStats = new Label { Text = "Playtime: 0h 0m  |  Button Presses: 0", Location = new Point(16, 372), Size = new Size(526, 24), ForeColor = Theme.AccentGreen, Font = Theme.FontBold };
            right.Controls.Add(_lblProfileStats);

            var bakCard = CreateCard(286, 430, 560, 160, "Automatic Config Backups", "Restore an earlier config snapshot if you ever want to undo changes.");
            page.Controls.Add(bakCard);
            _cmbBackups = new ComboBox { Location = new Point(16, 56), Width = 526, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            bakCard.Controls.Add(_cmbBackups);
            Button btnBakNow = CreateActionButton("Backup Now", 16, 102, 160, 34, Theme.AccentBlue);
            btnBakNow.Click += delegate { BackupManager.CreateRollingBackup(_engine.BaseDir, _engine.ConfigPath, 10); RefreshBackupList(); };
            Button btnRestoreBak = CreateActionButton("Restore Selected Backup", 188, 102, 220, 34, Theme.AccentAmber);
            btnRestoreBak.Click += delegate { if (_cmbBackups.SelectedItem == null) return; string path = Path.Combine(BackupManager.GetBackupDir(_engine.BaseDir), _cmbBackups.SelectedItem.ToString()); if (File.Exists(path)) { _editCfg = AppConfig.Load(path); _engine.ApplyConfigAndSave(_editCfg, true); LoadConfigIntoUi(); } };
            bakCard.Controls.Add(btnBakNow); bakCard.Controls.Add(btnRestoreBak);

            PopulateRunningApps(); RefreshBackupList();
            return page;
        }

        private void PopulateRunningApps()
        {
            _cmbRunningApps.Items.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Process[] procs = Process.GetProcesses();
            for (int i = 0; i < procs.Length; i++)
            {
                try { if (procs[i].MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(procs[i].MainWindowTitle)) { string name = procs[i].ProcessName + ".exe"; if (seen.Add(name)) _cmbRunningApps.Items.Add(name); } }
                catch { }
            }
            if (_cmbRunningApps.Items.Count > 0) _cmbRunningApps.SelectedIndex = 0;
        }

        private void RefreshBackupList()
        {
            _cmbBackups.Items.Clear();
            string[] files = BackupManager.ListBackups(_engine.BaseDir);
            for (int i = 0; i < files.Length; i++) _cmbBackups.Items.Add(Path.GetFileName(files[i]));
            if (_cmbBackups.Items.Count > 0) _cmbBackups.SelectedIndex = 0;
        }

        // ==================== 7. SETUP & SYSTEM ====================
        private Panel BuildSetupSystemPage()
        {
            var page = new Panel { AutoScroll = true };

            // First-Time Requirements & Auto-Installer Card
            var reqCard = CreateCard(0, 0, 846, 148, "Required Drivers & First-Time Setup", "AutoPad needs ViGEmBus so games see an Xbox/PS4 controller. HidHide is optional.");
            page.Controls.Add(reqCard);

            _lblReqVigem = new Label { Text = "ViGEmBus: Checking...", Location = new Point(16, 56), Size = new Size(250, 22), Font = Theme.FontBold };
            _lblReqHidHide = new Label { Text = "HidHide: Checking...", Location = new Point(280, 56), Size = new Size(250, 22), Font = Theme.FontBold };
            _lblReqPad = new Label { Text = "Gamepad: Checking...", Location = new Point(544, 56), Size = new Size(280, 22), Font = Theme.FontBold };
            reqCard.Controls.Add(_lblReqVigem); reqCard.Controls.Add(_lblReqHidHide); reqCard.Controls.Add(_lblReqPad);

            _btnInstallVigem = CreateActionButton("Auto-Install / Repair ViGEmBus", 16, 92, 240, 34, Theme.AccentBlue);
            _btnInstallVigem.Click += delegate
            {
                _btnInstallVigem.Enabled = false;
                SetupHelper.InstallViGEmBusAsync(
                    delegate(string msg) { SafeSetLabel(_lblInstallStatus, msg); },
                    delegate(bool ok, string msg)
                    {
                        try { BeginInvoke(new Action(delegate { _btnInstallVigem.Enabled = true; _lblInstallStatus.Text = msg; RefreshRequirementStatus(); _engine.ReconcileAll(); })); }
                        catch { }
                    });
            };
            _btnInstallHidHide = CreateActionButton("Install / Enable HidHide", 268, 92, 235, 34, Theme.BgInput);
            _btnInstallHidHide.Click += delegate
            {
                RequirementStatus stNow = SetupHelper.CheckRequirements(_editCfg);
                if (stNow.HidHideInstalled)
                {
                    var ids = new List<string>();
                    List<Native.HidInterfaceEntry> foundDevs = DeviceFinder.FindMatchingControllers(_editCfg);
                    for (int d = 0; d < foundDevs.Count; d++)
                    {
                        if (!string.IsNullOrEmpty(foundDevs[d].InstanceId)) ids.Add(foundDevs[d].InstanceId);
                    }
                    string selfExe = Process.GetCurrentProcess().MainModule.FileName;
                    string statusMsg;
                    bool ok = HidHideHelper.EnableCloakingElevated(selfExe, ids, out statusMsg);
                    _lblInstallStatus.Text = statusMsg;
                    if (ok) { _editCfg.HidHideEnabled = true; QueueSave(); }
                    RefreshRequirementStatus();
                }
                else
                {
                    _btnInstallHidHide.Enabled = false;
                    SetupHelper.InstallHidHideAsync(
                        delegate(string msg) { SafeSetLabel(_lblInstallStatus, msg); },
                        delegate(bool ok, string msg)
                        {
                            try { BeginInvoke(new Action(delegate { _btnInstallHidHide.Enabled = true; _lblInstallStatus.Text = msg; RefreshRequirementStatus(); })); }
                            catch { }
                        });
                }
            };
            _lblInstallStatus = new Label { Text = "", Location = new Point(512, 98), Size = new Size(320, 22), ForeColor = Theme.TextMuted };
            reqCard.Controls.Add(_btnInstallVigem); reqCard.Controls.Add(_btnInstallHidHide); reqCard.Controls.Add(_lblInstallStatus);

            // Conflict Scanner
            var scanCard = CreateCard(0, 160, 846, 194, "Game Conflict Scanner (x360ce / Steam)", "Finds old x360ce files in your game folders that can block vibration or double inputs.");
            page.Controls.Add(scanCard);
            _lstConflicts = new ListBox { Location = new Point(16, 54), Size = new Size(814, 88), BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
            scanCard.Controls.Add(_lstConflicts);

            Button btnScan = CreateActionButton("Scan Game Folders", 16, 150, 152, 32, Theme.AccentBlue); btnScan.Click += delegate { RunConflictScan(); };
            Button btnDisableConf = CreateActionButton("Disable Selected", 176, 150, 155, 32, Theme.AccentAmber);
            btnDisableConf.Click += delegate { int idx = _lstConflicts.SelectedIndex; if (idx < 0 || idx >= _scannedItems.Count) return; ConflictItem item = _scannedItems[idx]; if (item.Status != "CONFLICT" || !File.Exists(item.FilePath)) return; string err; if (ConflictScanner.DisableConflict(item.FilePath, out err)) RunConflictScan(); else MessageBox.Show("Failed: " + err); };
            Button btnFixAllConf = CreateActionButton("Fix All Conflicts (1-Click)", 339, 150, 185, 32, Theme.AccentRed);
            btnFixAllConf.Click += delegate
            {
                if (_scannedItems == null || _scannedItems.Count == 0) RunConflictScan();
                string err;
                int fixedCnt = ConflictScanner.DisableAllConflicts(_scannedItems, out err);
                RunConflictScan();
                MessageBox.Show(fixedCnt > 0
                    ? string.Format("Disabled {0} conflicting x360ce file(s) (safely renamed to .autopad_bak).", fixedCnt)
                    : (err != null ? "Error: " + err : "No conflicting files found to disable."),
                    "Conflict Scanner");
            };
            Button btnRestoreConf = CreateActionButton("Restore Disabled", 532, 150, 148, 32, Theme.BgInput);
            btnRestoreConf.Click += delegate { int idx = _lstConflicts.SelectedIndex; if (idx < 0 || idx >= _scannedItems.Count) return; ConflictItem item = _scannedItems[idx]; if (item.Status != "DISABLED") return; string err; if (ConflictScanner.RestoreConflict(item.FilePath, out err)) RunConflictScan(); else MessageBox.Show("Failed: " + err); };
            scanCard.Controls.Add(btnScan); scanCard.Controls.Add(btnDisableConf); scanCard.Controls.Add(btnFixAllConf); scanCard.Controls.Add(btnRestoreConf);

            // Calibration Wizards
            var wiz = CreateCard(0, 366, 846, 178, "Hardware Rumble Probe & Button Mapping Wizard", "If vibration ever feels missing, test Modes 0-3 or remap a non-standard controller.");
            page.Controls.Add(wiz);
            _lblWizardStatus = new Label { Text = "Click a mode to test which rumble packet your hardware uses:", Location = new Point(16, 52), Size = new Size(810, 20), ForeColor = Theme.TextMuted };
            wiz.Controls.Add(_lblWizardStatus);
            for (int m = 0; m < 4; m++)
            {
                int mode = m;
                Button b = CreateActionButton("Test Mode " + mode, 16 + m * 130, 76, 120, 28, Theme.BgInput);
                b.Click += delegate { _lblWizardStatus.Text = "Testing Mode " + mode + "..."; System.Threading.ThreadPool.QueueUserWorkItem(delegate { _engine.ProbeModeOnFirst(mode); try { BeginInvoke(new Action(delegate { _editCfg.RumblePacketMode = mode; _cmbPacketMode.SelectedIndex = mode; _lblWizardStatus.Text = "Mode " + mode + " tested and saved."; QueueSave(); })); } catch { } }); };
                wiz.Controls.Add(b);
            }
            _btnStartMapWizard = CreateActionButton("Start Button Wizard", 16, 114, 175, 32, Theme.AccentBlue);
            _btnStartMapWizard.Click += delegate
            {
                if (_mapWizardRunning)
                {
                    _mapWizardRunning = false;
                    _wizardDraft = null;
                    _wizardUsedBits = null;
                    _btnStartMapWizard.Text = "Start Button Wizard";
                    _lblMapStatus.Text = "Wizard cancelled (previous mapping preserved).";
                }
                else
                {
                    _wizardDraft = new ButtonMappingConfig();
                    _wizardUsedBits = new HashSet<int>();
                    _mapWizardRunning = true;
                    _mapWizardStep = 0;
                    _btnStartMapWizard.Text = "Cancel Wizard";
                    _lblMapStatus.Text = "Press physical button for [" + _mapOrder[0] + "]...";
                }
            };
            Button btnResetMap = CreateActionButton("Reset PS2 Defaults", 202, 114, 165, 32, Theme.BgInput);
            btnResetMap.Click += delegate { _mapWizardRunning = false; _btnStartMapWizard.Text = "Start Button Wizard"; _editCfg.Mapping = new ButtonMappingConfig(); _lblMapStatus.Text = "Reset to 0810:0001 PS2 defaults."; QueueSave(); };
            _lblMapStatus = new Label { Text = "Remap raw hardware buttons step-by-step.", Location = new Point(16, 150), Size = new Size(810, 20), ForeColor = Theme.TextPrimary };
            wiz.Controls.Add(_btnStartMapWizard); wiz.Controls.Add(btnResetMap); wiz.Controls.Add(_lblMapStatus);

            // System Preferences
            var sys = CreateCard(0, 556, 846, 324, "System Preferences & Tray Behavior", "Configure Windows startup, live in-game monitor overlay, tray minimizing, and safety timers.");
            page.Controls.Add(sys);

            sys.Controls.Add(new Label { Text = "Max Controllers", Location = new Point(16, 60), AutoSize = true, ForeColor = Theme.TextMuted });
            _cmbMaxControllers = new ComboBox { Location = new Point(136, 56), Width = 84, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbMaxControllers.Items.AddRange(new object[] { "1", "2", "3", "4" });
            _cmbMaxControllers.SelectedIndexChanged += delegate { if (!_loadingUi) { _editCfg.MaxControllers = _cmbMaxControllers.SelectedIndex + 1; QueueSave(); } };
            sys.Controls.Add(_cmbMaxControllers);

            sys.Controls.Add(new Label { Text = "Twin USB Dual-Port", Location = new Point(242, 60), AutoSize = true });
            _swTwinPort = new ToggleSwitch { Location = new Point(386, 58) };
            _swTwinPort.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.TwinUsbDualPort = _swTwinPort.Checked; QueueSave(); } };
            sys.Controls.Add(_swTwinPort);

            sys.Controls.Add(new Label { Text = "HUD Popup", Location = new Point(468, 60), AutoSize = true });
            _swHudOverlay = new ToggleSwitch { Location = new Point(560, 58) };
            _swHudOverlay.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.ShowHudOverlay = _swHudOverlay.Checked; QueueSave(); } };
            _cmbHudPos = new ComboBox { Location = new Point(618, 56), Width = 114, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbHudPos.Items.AddRange(new object[] { "TopRight", "TopLeft", "BottomRight", "BottomLeft" });
            _cmbHudPos.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbHudPos.SelectedItem != null) { _editCfg.HudPosition = _cmbHudPos.SelectedItem.ToString(); QueueSave(); } };
            sys.Controls.Add(_swHudOverlay); sys.Controls.Add(_cmbHudPos);

            sys.Controls.Add(new Label { Text = "Start with Windows", Location = new Point(16, 100), AutoSize = true });
            _swStartup = new ToggleSwitch { Location = new Point(166, 98) };
            _swStartup.CheckedChanged += delegate { if (!_loadingUi) { SetStartupEnabled(_swStartup.Checked); _loadingUi = true; if (_dashStartupToggle != null) _dashStartupToggle.Checked = _swStartup.Checked; _loadingUi = false; } };
            sys.Controls.Add(_swStartup);

            sys.Controls.Add(new Label { Text = "Min to Tray", Location = new Point(242, 100), AutoSize = true });
            _swMinToTray = new ToggleSwitch { Location = new Point(332, 98) };
            _swMinToTray.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.MinimizeToTrayOnMinimize = _swMinToTray.Checked; QueueSave(); } };
            sys.Controls.Add(_swMinToTray);

            sys.Controls.Add(new Label { Text = "Start Silent", Location = new Point(402, 100), AutoSize = true });
            _swStartMin = new ToggleSwitch { Location = new Point(488, 98) };
            _swStartMin.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.StartMinimized = _swStartMin.Checked; QueueSave(); } };
            sys.Controls.Add(_swStartMin);

            sys.Controls.Add(new Label { Text = "Tray Icon", Location = new Point(558, 100), AutoSize = true });
            _swTrayIcon = new ToggleSwitch { Location = new Point(636, 98) };
            _swTrayIcon.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.ShowTrayIcon = _swTrayIcon.Checked; QueueSave(); } };
            sys.Controls.Add(_swTrayIcon);

            sys.Controls.Add(new Label { Text = "Audio Beeps", Location = new Point(700, 100), AutoSize = true });
            _swAudioCues = new ToggleSwitch { Location = new Point(788, 98) };
            _swAudioCues.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.AudioCuesEnabled = _swAudioCues.Checked; QueueSave(); } };
            sys.Controls.Add(_swAudioCues);

            sys.Controls.Add(new Label { Text = "HidHide Cloak", Location = new Point(16, 140), AutoSize = true });
            _swHidHide = new ToggleSwitch { Location = new Point(166, 138) };
            _swHidHide.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.HidHideEnabled = _swHidHide.Checked; QueueSave(); } };
            _lblSysHidHide = new Label { Location = new Point(226, 140), Size = new Size(220, 22), ForeColor = Theme.TextMuted };
            sys.Controls.Add(_swHidHide); sys.Controls.Add(_lblSysHidHide);

            sys.Controls.Add(new Label { Text = "Detailed Rumble Log", Location = new Point(468, 140), AutoSize = true });
            _swVerboseLog = new ToggleSwitch { Location = new Point(620, 138) };
            _swVerboseLog.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.VerboseRumbleLogging = _swVerboseLog.Checked; QueueSave(); } };
            sys.Controls.Add(_swVerboseLog);

            sys.Controls.Add(new Label { Text = "Stuck-Rumble Safety", Location = new Point(16, 182), AutoSize = true, ForeColor = Theme.TextMuted });
            _slWatchdogSec = new FlatSlider { Location = new Point(166, 180), Width = 190, Minimum = 0, Maximum = 30 };
            _lblWatchdogVal = new Label { Location = new Point(362, 182), AutoSize = true };
            _slWatchdogSec.ValueChanged += delegate { _lblWatchdogVal.Text = _slWatchdogSec.Value == 0 ? "Off" : (_slWatchdogSec.Value + "s"); if (!_loadingUi) { _editCfg.StuckRumbleTimeoutSec = _slWatchdogSec.Value; QueueSave(); } };
            sys.Controls.Add(_slWatchdogSec); sys.Controls.Add(_lblWatchdogVal);

            sys.Controls.Add(new Label { Text = "Idle Sleep (min)", Location = new Point(468, 182), AutoSize = true, ForeColor = Theme.TextMuted });
            _slIdleMin = new FlatSlider { Location = new Point(590, 180), Width = 170, Minimum = 0, Maximum = 60 };
            _lblIdleVal = new Label { Location = new Point(768, 182), AutoSize = true };
            _slIdleMin.ValueChanged += delegate { _lblIdleVal.Text = _slIdleMin.Value == 0 ? "Off" : (_slIdleMin.Value + "m"); if (!_loadingUi) { _editCfg.IdleTimeoutMinutes = _slIdleMin.Value; QueueSave(); } };
            sys.Controls.Add(_slIdleMin); sys.Controls.Add(_lblIdleVal);

            sys.Controls.Add(new Label { Text = "Live Input Overlay", Location = new Point(16, 224), AutoSize = true });
            _swInputOverlay = new ToggleSwitch { Location = new Point(166, 222) };
            _swInputOverlay.CheckedChanged += delegate { if (!_loadingUi) { _editCfg.ShowInputOverlay = _swInputOverlay.Checked; if (_dashOverlayToggle != null) { _loadingUi = true; _dashOverlayToggle.Checked = _swInputOverlay.Checked; _loadingUi = false; } QueueSave(); } };
            _cmbOverlayPos = new ComboBox { Location = new Point(226, 220), Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.BgInput, ForeColor = Theme.TextPrimary };
            _cmbOverlayPos.Items.AddRange(new object[] { "BottomLeft", "BottomRight", "TopLeft", "TopRight" });
            _cmbOverlayPos.SelectedIndexChanged += delegate { if (!_loadingUi && _cmbOverlayPos.SelectedItem != null) { _editCfg.InputOverlayPosition = _cmbOverlayPos.SelectedItem.ToString(); QueueSave(); } };
            sys.Controls.Add(_swInputOverlay); sys.Controls.Add(_cmbOverlayPos);

            Button btnOpenCfg = CreateActionButton("Open config.json", 16, 268, 150, 34, Theme.BgInput);
            btnOpenCfg.Click += delegate { Process.Start("notepad.exe", _engine.ConfigPath); };
            Button btnOpenLog = CreateActionButton("Open autopad.log", 178, 268, 150, 34, Theme.BgInput);
            btnOpenLog.Click += delegate { Process.Start("notepad.exe", Path.Combine(_engine.BaseDir, "autopad.log")); };
            Button btnReload = CreateActionButton("Reload Config", 340, 268, 140, 34, Theme.AccentBlue);
            btnReload.Click += delegate { _engine.ReloadConfigFromDisk(); };
            sys.Controls.Add(btnOpenCfg); sys.Controls.Add(btnOpenLog); sys.Controls.Add(btnReload);

            page.Controls.Add(BuildUpdateCard());
            return page;
        }

        private Panel BuildUpdateCard()
        {
            var card = CreateCard(0, 892, 846, 150, "Internet Access & Updates", "Off: AutoPad never goes online. On: it contacts only GitHub, for updates and for drivers you install here.");
            card.Controls.Add(new Label { Text = "Internet Access", Location = new Point(16, 60), AutoSize = true });
            var internet = new ToggleSwitch { Location = new Point(136, 58) };
            card.Controls.Add(internet);
            card.Controls.Add(new Label { Text = "Update Automatically", Location = new Point(210, 60), AutoSize = true });
            var auto = new ToggleSwitch { Location = new Point(366, 58) };
            card.Controls.Add(auto);
            Button check = CreateActionButton("Check for Updates", 646, 52, 184, 34, Theme.AccentBlue);
            check.Click += delegate { UpdateChecker.CheckByHand(); };
            card.Controls.Add(check);
            var status = new Label { Location = new Point(16, 104), Size = new Size(814, 22), ForeColor = Theme.TextMuted };
            card.Controls.Add(status);

            bool showing = false;
            Action show = delegate
            {
                showing = true;
                internet.Checked = UpdateChecker.Internet;
                auto.Checked = UpdateChecker.Internet && UpdateChecker.Auto;
                auto.Enabled = UpdateChecker.Internet;
                showing = false;
                UpdateStep step = UpdateChecker.Step;
                check.Text = step == UpdateStep.Ready ? "Restart to Update" : "Check for Updates";
                check.Enabled = step != UpdateStep.Checking && step != UpdateStep.Downloading;
                string now = "Version " + UpdateChecker.CurrentVersion + ".  ";
                if (step == UpdateStep.Ready) status.Text = now + "Version " + UpdateChecker.Version + " is ready" + (UpdateChecker.Auto ? " and installs when you exit AutoPad." : ".");
                else if (step == UpdateStep.Checking) status.Text = now + "Looking for a new version...";
                else if (step == UpdateStep.Downloading) status.Text = now + "Downloading version " + UpdateChecker.Version + "...";
                else if (step == UpdateStep.Failed) status.Text = now + UpdateChecker.Problem;
                else if (!UpdateChecker.Internet) status.Text = now + "AutoPad stays offline.";
                else if (step == UpdateStep.Current) status.Text = now + "This is the newest version.";
                else status.Text = now + (UpdateChecker.Auto ? "AutoPad asks GitHub for a new version once a day." : "AutoPad looks for a new version only when you ask.");
            };
            internet.CheckedChanged += delegate { if (!showing) UpdateChecker.Internet = internet.Checked; };
            auto.CheckedChanged += delegate { if (!showing) UpdateChecker.Auto = auto.Checked; };
            UpdateChecker.Changed += show;
            card.Disposed += delegate { UpdateChecker.Changed -= show; };
            show();
            return card;
        }

        private void SafeSetLabel(Label lbl, string text)
        {
            if (lbl == null || !IsHandleCreated || IsDisposed) return;
            try { BeginInvoke(new Action(delegate { lbl.Text = text; })); }
            catch { }
        }

        private void RefreshRequirementStatus()
        {
            RequirementStatus req = SetupHelper.CheckRequirements(_editCfg);
            _lblReqVigem.Text = req.ViGEmBusInstalled ? "● ViGEmBus: Installed" : "● ViGEmBus: MISSING (Required)";
            _lblReqVigem.ForeColor = req.ViGEmBusInstalled ? Theme.AccentGreen : Theme.AccentRed;

            _lblReqHidHide.Text = req.HidHideInstalled ? "● HidHide: Installed" : "○ HidHide: Not Installed (Optional)";
            _lblReqHidHide.ForeColor = req.HidHideInstalled ? Theme.AccentGreen : Theme.TextMuted;
            if (_btnInstallHidHide != null)
                _btnInstallHidHide.Text = req.HidHideInstalled ? "Enable HidHide Anti-Double-Input" : "Install HidHide (Optional)";

            _lblReqPad.Text = req.ControllerConnected ? "● Gamepad: Detected" : "○ Gamepad: Not Connected";
            _lblReqPad.ForeColor = req.ControllerConnected ? Theme.AccentGreen : Theme.AccentAmber;

            _cardReqVal.Text = req.ViGEmBusInstalled ? "All Ready" : "Install ViGEmBus";
            _cardReqVal.ForeColor = req.ViGEmBusInstalled ? Theme.AccentGreen : Theme.AccentRed;
        }

        private void RunConflictScan()
        {
            _lstConflicts.Items.Clear();
            _scannedItems = ConflictScanner.Scan(_editCfg.ScanFolders);
            if (_scannedItems.Count == 0) { _lstConflicts.Items.Add("No conflict files or wrappers found."); return; }
            for (int i = 0; i < _scannedItems.Count; i++)
            {
                ConflictItem it = _scannedItems[i];
                _lstConflicts.Items.Add(string.Format("[{0}] {1} | {2} ({3})", it.Status, it.Kind, it.FilePath, it.Detail));
            }
        }

        private void LoadConfigIntoUi()
        {
            _loadingUi = true;
            try
            {
                ControllerProfile prof = GetEditingProfile();
                _dashClickToggle.Checked = prof.ClickRumbleEnabled;
                _dashGameToggle.Checked = prof.GameRumbleEnabled;
                _dashAudioToggle.Checked = prof.AudioRumbleEnabled;
                _dashDesktopToggle.Checked = prof.DesktopMouseEnabled;
                bool startupOn = IsStartupEnabled();
                _dashStartupToggle.Checked = startupOn;
                if (_dashOverlayToggle != null) _dashOverlayToggle.Checked = _editCfg.ShowInputOverlay;

                _slMaster.Value = prof.MasterRumblePercent;
                _slLeftMotor.Value = prof.LeftMotorPercent;
                _slRightMotor.Value = prof.RightMotorPercent;
                _swAutoSilence.Checked = prof.AutoSilenceOnDesktop;

                _slGameFloor.Value = prof.GameRumbleFloor;
                _slGameScale.Value = Math.Max(5, Math.Min(50, (int)Math.Round(prof.GameRumbleScale * 10.0)));
                _swGameRumble.Checked = prof.GameRumbleEnabled;
                _swMirrorMotors.Checked = prof.GameRumbleMirrorBothMotors;
                _swClickMaster.Checked = prof.ClickRumbleEnabled;

                _cmbHwMax.SelectedIndex = _editCfg.HardwareRumbleMax >= 255 ? 1 : 0;
                _cmbPacketMode.SelectedIndex = Math.Max(0, Math.Min(3, _editCfg.RumblePacketMode));
                int tIdx = _cmbTransport.Items.IndexOf(_editCfg.RumbleTransport);
                _cmbTransport.SelectedIndex = tIdx >= 0 ? tIdx : 0;

                int cwIdx = _cmbClickWave.Items.IndexOf(prof.ClickWaveform);
                _cmbClickWave.SelectedIndex = cwIdx >= 0 ? cwIdx : 1;
                int hwIdx = _cmbHoldWave.Items.IndexOf(prof.HoldWaveform);
                _cmbHoldWave.SelectedIndex = hwIdx >= 0 ? hwIdx : 0;

                _swAudioRumble.Checked = prof.AudioRumbleEnabled;
                _slAudioThresh.Value = Math.Max(1, Math.Min(50, (int)Math.Round(prof.AudioThreshold * 100.0)));
                _slAudioGain.Value = Math.Max(5, Math.Min(150, (int)Math.Round(prof.AudioGain * 10.0)));
                _slAudioCutoff.Value = Math.Max(60, Math.Min(300, prof.AudioBassCutoffHz));

                _swStickAct.Checked = prof.StickActions.Enabled;
                _slStickActInt.Value = prof.StickActions.Intensity;
                _slStickActDur.Value = prof.StickActions.DurationMs;
                _slStickActThresh.Value = (int)Math.Round(prof.StickActions.Threshold * 100.0);

                LoadSelectedButtonRumbleUi();
                RefreshPerButtonPills();

                _swSwapSticks.Checked = prof.Remap.SwapSticks;
                _swAimDamp.Checked = prof.AimDampenerEnabled;
                int atIdx = _cmbAimTrigger.Items.IndexOf(prof.AimTrigger);
                _cmbAimTrigger.SelectedIndex = atIdx >= 0 ? atIdx : 0;
                _slAimScale.Value = Math.Max(20, Math.Min(95, (int)Math.Round(prof.AimSensitivityScale * 100.0)));
                _slAimCurve.Value = Math.Max(0, Math.Min(15, (int)Math.Round(prof.AimCurveBoost * 10.0)));

                _swGyroAssist.Checked = prof.GyroAssistEnabled;
                _slGyroScale.Value = Math.Max(10, Math.Min(100, (int)Math.Round(prof.GyroAssistScale * 100.0)));
                _slGyroZone.Value = Math.Max(10, Math.Min(60, (int)Math.Round(prof.GyroAssistInnerZone * 100.0)));

                _swAutoSprint.Checked = prof.AutoSprintEnabled;
                _cmbSprintBtn.SelectedIndex = Math.Max(0, _cmbSprintBtn.Items.IndexOf(prof.AutoSprintButton));
                _slSprintThresh.Value = Math.Max(65, Math.Min(98, (int)Math.Round(prof.AutoSprintThreshold * 100.0)));

                LoadRemapCombos();
                _swDualEnabled.Checked = prof.DualActionsEnabled;
                DualActionBinding d = GetFirstDual();
                _swDualRuleEnabled.Checked = d.Enabled;
                _cmbDualSrc.SelectedIndex = Math.Max(0, _cmbDualSrc.Items.IndexOf(d.SourceButton));
                _cmbDualTap.SelectedIndex = Math.Max(0, _cmbDualTap.Items.IndexOf(d.TapOutput));
                _cmbDualHold.SelectedIndex = Math.Max(0, _cmbDualHold.Items.IndexOf(d.HoldOutput));
                _cmbDualDouble.SelectedIndex = Math.Max(0, _cmbDualDouble.Items.IndexOf(d.DoubleTapOutput));
                _txtDualHoldMs.Text = d.HoldThresholdMs.ToString();

                _swTurbo.Checked = prof.TurboEnabled;
                _slTurboHz.Value = prof.TurboRateHz;
                _swChords.Checked = prof.ChordsEnabled;
                RefreshTurboPills(prof);

                _swShiftEnabled.Checked = prof.ShiftLayerEnabled;
                _cmbShiftMod.SelectedIndex = Math.Max(0, _cmbShiftMod.Items.IndexOf(prof.ShiftModifier));
                RefreshShiftList(prof);

                _swDesktopManual.Checked = prof.DesktopMouseEnabled;
                _swDesktopAuto.Checked = prof.DesktopAutoOnApps;
                _swDesktopSuppress.Checked = prof.SuppressGamepadInDesktopMode;
                _slDesktopSpeed.Value = Math.Max(3, Math.Min(40, prof.DesktopMouseSpeed));

                _swMacrosMaster.Checked = prof.MacrosEnabled;
                RefreshMacroList(prof);

                _cmbMaxControllers.SelectedIndex = Math.Max(0, Math.Min(3, _editCfg.MaxControllers - 1));
                _swTwinPort.Checked = _editCfg.TwinUsbDualPort;
                _swHudOverlay.Checked = _editCfg.ShowHudOverlay;
                _cmbHudPos.SelectedIndex = Math.Max(0, _cmbHudPos.Items.IndexOf(_editCfg.HudPosition));
                _swInputOverlay.Checked = _editCfg.ShowInputOverlay;
                _cmbOverlayPos.SelectedIndex = Math.Max(0, _cmbOverlayPos.Items.IndexOf(_editCfg.InputOverlayPosition));
                _swStartup.Checked = startupOn;
                _swMinToTray.Checked = _editCfg.MinimizeToTrayOnMinimize;
                _swStartMin.Checked = _editCfg.StartMinimized;
                _swTrayIcon.Checked = _editCfg.ShowTrayIcon;
                _swAudioCues.Checked = _editCfg.AudioCuesEnabled;
                _swHidHide.Checked = _editCfg.HidHideEnabled;
                _swVerboseLog.Checked = _editCfg.VerboseRumbleLogging;
                _slWatchdogSec.Value = _editCfg.StuckRumbleTimeoutSec;
                _slIdleMin.Value = _editCfg.IdleTimeoutMinutes;
                _swAutoSwitch.Checked = _editCfg.AutoSwitchProfiles;
                _swAutoCreateProfiles.Checked = _editCfg.AutoCreateGameProfiles;
                _swAutoPickDs4.Checked = _editCfg.AutoPickDs4ForPsGames;

                LoadStickSubUi();
                RefreshProfileList();
                RefreshBackupList();
            }
            finally { _loadingUi = false; }
        }

        private void LoadSelectedButtonRumbleUi()
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                ButtonRumbleConfig bc = GetEditingProfile().PerButtonRumble.Get(_selectedRumbleBtn);
                _lblBtnEditorTitle.Text = "Editing Button: " + _selectedRumbleBtn;
                int mIdx = 1;
                if (bc.Mode == "Off") mIdx = 0;
                else if (bc.Mode == "Blink") mIdx = 1;
                else if (bc.Mode == "Continuous") mIdx = 2;
                else if (bc.Mode == "BlinkAndHold") mIdx = 3;
                _cmbBtnRumbleMode.SelectedIndex = mIdx;
                _slBtnBlinkInt.Value = Math.Max(0, Math.Min(255, bc.Intensity));
                _slBtnBlinkDur.Value = Math.Max(20, Math.Min(500, bc.DurationMs));
                _slBtnHoldInt.Value = Math.Max(0, Math.Min(255, bc.HoldIntensity));
            }
            finally { _loadingUi = prev; }
        }

        private void RefreshPerButtonPills()
        {
            PerButtonRumbleMap map = GetEditingProfile().PerButtonRumble;
            foreach (KeyValuePair<string, Button> kv in _rumbleBtnPills)
            {
                ButtonRumbleConfig bc = map.Get(kv.Key);
                Color bg = Theme.BgInput;
                if (bc.Mode == "Blink") bg = Theme.AccentBlue;
                else if (bc.Mode == "Continuous") bg = Theme.AccentGreen;
                else if (bc.Mode == "BlinkAndHold") bg = Theme.AccentAmber;
                kv.Value.BackColor = bg;
                kv.Value.FlatAppearance.BorderColor = (kv.Key == _selectedRumbleBtn) ? Color.White : Theme.Border;
                kv.Value.FlatAppearance.BorderSize = (kv.Key == _selectedRumbleBtn) ? 2 : 1;
            }
        }

        private void LoadRemapCombos()
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                ButtonRemapConfig r = GetEditingProfile().Remap;
                foreach (KeyValuePair<string, ComboBox> kv in _remapCombos)
                {
                    int idx = kv.Value.Items.IndexOf(r.GetTarget(kv.Key));
                    kv.Value.SelectedIndex = idx >= 0 ? idx : 0;
                }
            }
            finally { _loadingUi = prev; }
        }

        private void LoadStickSubUi()
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                ControllerProfile prof = GetEditingProfile();
                StickTuningConfig st = _rbLeftStick.Checked ? prof.LeftStick : prof.RightStick;
                _slDz.Value = Math.Min(40, (int)Math.Round(st.Deadzone * 100.0));
                _slAntiDz.Value = Math.Min(35, (int)Math.Round(st.AntiDeadzone * 100.0));
                _slExp.Value = Math.Max(4, Math.Min(25, (int)Math.Round(st.CurveExponent * 10.0)));
                _slSens.Value = Math.Max(50, Math.Min(150, (int)Math.Round(st.Sensitivity * 100.0)));
                _swInvertY.Checked = st.InvertY;
                _swAutoCal.Checked = st.AutoCalibrateCenter;
                _curvePreview.SetTuning(prof.LeftStick, prof.RightStick, _rbLeftStick.Checked);
            }
            finally { _loadingUi = prev; }
        }

        private void RefreshTurboPills(ControllerProfile prof)
        {
            foreach (KeyValuePair<string, Button> kv in _turboPills) kv.Value.BackColor = prof.TurboButtons.Contains(kv.Key) ? Theme.AccentBlue : Theme.BgInput;
        }

        private void RefreshShiftList(ControllerProfile prof)
        {
            _lstShiftBindings.Items.Clear();
            if (prof.ShiftBindings == null) return;
            for (int i = 0; i < prof.ShiftBindings.Count; i++) _lstShiftBindings.Items.Add(string.Format("{0} + {1}  ->  {2}", prof.ShiftModifier, prof.ShiftBindings[i].Button, prof.ShiftBindings[i].Action));
        }

        private void RefreshMacroList(ControllerProfile prof)
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                _lstMacros.Items.Clear();
                if (prof.Macros != null)
                {
                    for (int i = 0; i < prof.Macros.Count; i++) _lstMacros.Items.Add(string.Format("[{0}] {1} ({2})", prof.Macros[i].Enabled ? "ON" : "OFF", prof.Macros[i].Name, prof.Macros[i].TriggerChord));
                    if (_lstMacros.Items.Count > 0) { if (_selectedMacroIdx >= _lstMacros.Items.Count) _selectedMacroIdx = 0; _lstMacros.SelectedIndex = _selectedMacroIdx; }
                }
                LoadSelectedMacroUi();
            }
            finally { _loadingUi = prev; }
        }

        private void LoadSelectedMacroUi()
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                MacroDefinition m = GetSelectedMacro();
                _lstMacroSteps.Items.Clear();
                if (m == null) return;
                _swMacroEnabled.Checked = m.Enabled;
                _txtMacroName.Text = m.Name;
                _cmbMacroChord.SelectedIndex = Math.Max(0, _cmbMacroChord.Items.IndexOf(m.TriggerChord));
                for (int i = 0; i < m.Steps.Count; i++) _lstMacroSteps.Items.Add(string.Format("{0}. Press {1} for {2}ms, wait {3}ms", i + 1, m.Steps[i].Button, m.Steps[i].HoldMs, m.Steps[i].DelayAfterMs));
            }
            finally { _loadingUi = prev; }
        }

        private void RefreshProfileList()
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                _lstProfiles.Items.Clear();
                for (int i = 0; i < _editCfg.Profiles.Count; i++) _lstProfiles.Items.Add(_editCfg.Profiles[i].Name);
                int idx = _lstProfiles.Items.IndexOf(_selectedProfileName);
                _lstProfiles.SelectedIndex = idx >= 0 ? idx : 0;
                LoadProfileEditorFields();
            }
            finally { _loadingUi = prev; }
        }

        private void LoadProfileEditorFields()
        {
            bool prev = _loadingUi; _loadingUi = true;
            try
            {
                ControllerProfile p = _editCfg.FindProfile(_selectedProfileName);
                if (p == null) return;
                _txtProfName.Text = p.Name;
                _txtProfName.ReadOnly = string.Equals(p.Name, "Default", StringComparison.OrdinalIgnoreCase);
                _txtMatchExes.Text = string.Join(", ", p.MatchProcessNames.ToArray());
                _cmbEmulationTarget.SelectedIndex = Math.Max(0, _cmbEmulationTarget.Items.IndexOf(p.EmulationTarget));
                _slDs4R.Value = p.Ds4LightbarR; _slDs4G.Value = p.Ds4LightbarG; _slDs4B.Value = p.Ds4LightbarB;
                _pnlDs4Preview.BackColor = Color.FromArgb(p.Ds4LightbarR, p.Ds4LightbarG, p.Ds4LightbarB);
                if (_lblProfileStats != null)
                {
                    long hrs = p.TotalPlaySeconds / 3600;
                    long mins = (p.TotalPlaySeconds % 3600) / 60;
                    _lblProfileStats.Text = string.Format("Playtime: {0}h {1}m  |  Button Presses: {2:N0}", hrs, mins, p.TotalButtonPresses);
                }
            }
            finally { _loadingUi = prev; }
        }

        public void RunTelemetryRefreshNow() { RefreshLiveTelemetry(); }

        private void RefreshLiveTelemetry()
        {
            List<ControllerTelemetry> list = _engine.GetTelemetrySnapshots();
            string profName = _engine.GetActiveProfileName();
            string fg = _engine.GetForegroundProcess();
            string hh = _engine.GetHidHideStatus();

            _lblSidebarProfile.Text = "Profile: " + profName;
            _cardProfVal.Text = string.IsNullOrEmpty(fg) ? profName : string.Format("{0} ({1})", profName, fg);
            _lblSysHidHide.Text = hh;
            _lblAudioStatus.Text = "Status: " + _engine.GetAudioStatus();

            if (list.Count > 0 && list[0].Connected)
            {
                ControllerTelemetry t = list[0];
                _lblSidebarStatus.Text = string.Format("● {0} Pad{1} Connected", list.Count, list.Count > 1 ? "s" : "");
                _lblSidebarStatus.ForeColor = t.Standby ? Theme.AccentAmber : Theme.AccentGreen;
                _cardConnVal.Text = t.Standby ? "Standby (Idle)" : string.Format("Connected ({0})", list.Count);
                _cardConnVal.ForeColor = t.Standby ? Theme.AccentAmber : Theme.AccentGreen;
                _cardSlotVal.Text = string.Format("{0} ({1})", t.EmulationTarget, t.XInputUserIndex >= 0 ? ("P" + (t.XInputUserIndex + 1)) : "Ready");
                _visualizer.SetState(t, _engine.GetActiveProfileSnapshot());
                _sparkline.SetMetrics(t.PollingRateHz, t.AvgLatencyMs, t.JitterMs, t.RecentLatenciesMs);
                if (_lblDriftStatus != null)
                {
                    double lPct = t.IdleDriftLeft * 100.0;
                    double rPct = t.IdleDriftRight * 100.0;
                    _lblDriftStatus.Text = string.Format("Idle Drift: LS {0:0.0}%  |  RS {1:0.0}%  (Rec. DZ: {2:0}%)",
                        lPct, rPct, ControllerSession.ComputeRecommendedDeadzone(Math.Max(t.IdleDriftLeft, t.IdleDriftRight)) * 100.0);
                    _lblDriftStatus.ForeColor = (lPct > 8.0 || rPct > 8.0) ? Theme.AccentAmber : Theme.AccentGreen;
                }
            }
            else
            {
                _lblSidebarStatus.Text = "○ Waiting for Pad";
                _lblSidebarStatus.ForeColor = Theme.AccentAmber;
                _cardConnVal.Text = "Disconnected";
                _cardConnVal.ForeColor = Theme.AccentAmber;
                _cardSlotVal.Text = "-";
                _visualizer.SetState(new ControllerTelemetry(), _engine.GetActiveProfileSnapshot());
                _sparkline.SetMetrics(0, 0, 0, new double[0]);
                if (_lblDriftStatus != null)
                {
                    _lblDriftStatus.Text = "Idle Drift: Waiting for controller connection";
                    _lblDriftStatus.ForeColor = Theme.TextMuted;
                }
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return false;
                    object v = key.GetValue("AutoPad");
                    return v != null && !string.IsNullOrEmpty(v.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exe = Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue("AutoPad", "\"" + exe + "\" --silent", RegistryValueKind.String);
                    }
                    else key.DeleteValue("AutoPad", false);
                }
            }
            catch { }
        }

        public static void SyncStartupPathIfEnabled()
        {
            if (IsStartupEnabled()) SetStartupEnabled(true);
        }

        public static Icon LoadAppIcon()
        {
            try
            {
                string exe = Application.ExecutablePath;
                if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                {
                    Icon assoc = Icon.ExtractAssociatedIcon(exe);
                    if (assoc != null) return assoc;
                }
            }
            catch { }
            return CreateGamepadIcon(true);
        }

        public static Icon CreateGamepadIcon(bool connected)
        {
            using (var bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (GraphicsPath body = ToggleSwitch.RoundedRect(new Rectangle(2, 6, 28, 20), 8))
                using (Brush bg = new SolidBrush(Color.FromArgb(30, 41, 59)))
                using (Pen border = new Pen(Theme.AccentBlue, 2f))
                {
                    g.FillPath(bg, body); g.DrawPath(border, body);
                }
                using (Brush b = new SolidBrush(Color.White))
                {
                    g.FillRectangle(b, 8, 12, 2, 8); g.FillRectangle(b, 5, 15, 8, 2);
                    g.FillEllipse(b, 20, 11, 3, 3); g.FillEllipse(b, 23, 14, 3, 3);
                    g.FillEllipse(b, 20, 17, 3, 3); g.FillEllipse(b, 17, 14, 3, 3);
                }
                using (Brush dot = new SolidBrush(connected ? Theme.AccentGreen : Theme.AccentAmber))
                {
                    g.FillEllipse(dot, 22, 2, 8, 8);
                }
                IntPtr hIcon = bmp.GetHicon();
                using (Icon tmp = Icon.FromHandle(hIcon))
                {
                    Icon clone = (Icon)tmp.Clone();
                    Native.DestroyIcon(hIcon);
                    return clone;
                }
            }
        }
    }
}
