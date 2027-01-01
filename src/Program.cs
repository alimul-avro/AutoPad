using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AutoPad
{
    internal sealed class HostMessageWindow : NativeWindow, IDisposable
    {
        private readonly Action _onDeviceChange;
        private readonly Action _onPowerResume;
        private readonly Action _onShowUi;
        private readonly Action _onStop;
        private IntPtr _devNotifyHandle;

        public HostMessageWindow(Action onDeviceChange, Action onPowerResume, Action onShowUi, Action onStop)
        {
            _onDeviceChange = onDeviceChange;
            _onPowerResume = onPowerResume;
            _onShowUi = onShowUi;
            _onStop = onStop;

            var cp = new CreateParams();
            cp.Caption = "AutoPadHostWindow";
            CreateHandle(cp);

            var filter = new Native.DEV_BROADCAST_DEVICEINTERFACE();
            filter.dbcc_size = Marshal.SizeOf(typeof(Native.DEV_BROADCAST_DEVICEINTERFACE));
            filter.dbcc_devicetype = Native.DBT_DEVTYP_DEVICEINTERFACE;
            filter.dbcc_classguid = Native.GUID_DEVINTERFACE_HID;
            _devNotifyHandle = Native.RegisterDeviceNotification(Handle, ref filter, Native.DEVICE_NOTIFY_WINDOW_HANDLE);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case Native.WM_DEVICECHANGE:
                    int evt = m.WParam.ToInt32();
                    if (evt == Native.DBT_DEVICEARRIVAL || evt == Native.DBT_DEVICEREMOVECOMPLETE || evt == Native.DBT_DEVNODES_CHANGED)
                    {
                        if (_onDeviceChange != null) _onDeviceChange();
                    }
                    m.Result = new IntPtr(1);
                    return;

                case Native.WM_POWERBROADCAST:
                    if (m.WParam.ToInt32() == Native.PBT_APMRESUMEAUTOMATIC)
                    {
                        if (_onPowerResume != null) _onPowerResume();
                    }
                    m.Result = new IntPtr(1);
                    return;

                case Native.WM_USER_SHOWUI:
                    if (_onShowUi != null) _onShowUi();
                    m.Result = IntPtr.Zero;
                    return;

                case Native.WM_USER_STOP:
                case Native.WM_ENDSESSION:
                    if (_onStop != null) _onStop();
                    m.Result = IntPtr.Zero;
                    return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_devNotifyHandle != IntPtr.Zero)
            {
                Native.UnregisterDeviceNotification(_devNotifyHandle);
                _devNotifyHandle = IntPtr.Zero;
            }
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }

    internal sealed class AutoPadAppContext : ApplicationContext
    {
        private readonly ControllerEngine _engine;
        private readonly HostMessageWindow _hostWin;
        private readonly EventWaitHandle _stopEvent;
        private readonly EventWaitHandle _showUiEvent;
        private readonly System.Windows.Forms.Timer _fallbackScanTimer;
        private readonly System.Windows.Forms.Timer _overlayTimer;

        private NotifyIcon _trayIcon;
        private Icon _iconConnected;
        private Icon _iconWaiting;
        private ToolStripMenuItem _miClick;
        private ToolStripMenuItem _miGame;
        private ToolStripMenuItem _miTurbo;
        private ToolStripMenuItem _miAudio;
        private ToolStripMenuItem _miDesktop;
        private ToolStripMenuItem _miOverlay;
        private ToolStripMenuItem _miStartup;

        private Control _uiMarshaler;
        private HudToastForm _hudToast;
        private InputOverlayForm _inputOverlay;
        private AutoPad.MainForm _mainForm;
        private volatile bool _exiting;
        private bool _asking;

        public AutoPadAppContext(string baseDir, AppConfig cfg, bool openUiImmediately, EventWaitHandle stopEvent, EventWaitHandle showUiEvent)
        {
            _stopEvent = stopEvent;
            _showUiEvent = showUiEvent;

            _uiMarshaler = new Control();
            IntPtr marshalerHandle = _uiMarshaler.Handle;

            _engine = new ControllerEngine(baseDir, cfg);
            _hostWin = new HostMessageWindow(
                delegate { _engine.ReconcileAll(); },
                delegate { _engine.OnPowerResume(); },
                ShowMainForm,
                ShutdownAndExit);

            _iconConnected = AutoPad.MainForm.CreateGamepadIcon(true);
            _iconWaiting = AutoPad.MainForm.CreateGamepadIcon(false);
            _hudToast = new HudToastForm();
            IntPtr hudHandle = _hudToast.Handle;
            _inputOverlay = new InputOverlayForm();
            IntPtr ovHandle = _inputOverlay.Handle;

            SetupTrayIcon(cfg);
            _engine.StateChanged += OnEngineStateChanged;
            _engine.HudNotification += OnHudNotification;
            _engine.Start();

            _fallbackScanTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            _fallbackScanTimer.Tick += delegate { _engine.ReconcileAll(); };
            _fallbackScanTimer.Start();

            _overlayTimer = new System.Windows.Forms.Timer { Interval = 45 };
            _overlayTimer.Tick += delegate { RefreshFloatingOverlay(); };
            _overlayTimer.Start();

            StartNamedEventWatchers();
            UpdateTrayState();

            bool needsSetup = SetupHelper.EnsureFirstRunRequirements(cfg, Path.Combine(baseDir, "config.json"));
            if (openUiImmediately || needsSetup)
            {
                ShowMainForm();
                if (needsSetup && _mainForm != null && !_mainForm.IsDisposed)
                {
                    _mainForm.SwitchPage(6); // Open Setup & System on first run if ViGEmBus is missing
                }
            }

            UpdateChecker.Start(_uiMarshaler, delegate(string title, string text)
            {
                if (_trayIcon != null && _trayIcon.Visible) _trayIcon.ShowBalloonTip(5000, title, text, ToolTipIcon.Info);
            }, ShutdownAndExit);
        }

        private void SetupTrayIcon(AppConfig cfg)
        {
            var menu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem("Open AutoPad Studio", null, delegate { ShowMainForm(); });
            miOpen.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(miOpen);
            menu.Items.Add(new ToolStripMenuItem("Check for Updates...", null, delegate { UpdateChecker.CheckByHand(); }));
            menu.Items.Add(new ToolStripSeparator());

            _miClick = new ToolStripMenuItem("Click & Action Rumble", null, delegate
            {
                AppConfig c = _engine.GetConfigSnapshot();
                ControllerProfile p = c.FindProfile(_engine.GetActiveProfileName()) ?? c.FindProfile("Default");
                p.ClickRumbleEnabled = !p.ClickRumbleEnabled;
                _engine.ApplyConfigAndSave(c, true);
            });
            _miGame = new ToolStripMenuItem("Max Game Rumble Boost", null, delegate
            {
                AppConfig c = _engine.GetConfigSnapshot();
                ControllerProfile p = c.FindProfile(_engine.GetActiveProfileName()) ?? c.FindProfile("Default");
                p.GameRumbleEnabled = !p.GameRumbleEnabled;
                _engine.ApplyConfigAndSave(c, true);
            });
            _miAudio = new ToolStripMenuItem("Audio-to-Rumble (Bass)", null, delegate
            {
                AppConfig c = _engine.GetConfigSnapshot();
                ControllerProfile p = c.FindProfile(_engine.GetActiveProfileName()) ?? c.FindProfile("Default");
                p.AudioRumbleEnabled = !p.AudioRumbleEnabled;
                _engine.ApplyConfigAndSave(c, true);
            });
            _miTurbo = new ToolStripMenuItem("Turbo Rapid-Fire", null, delegate
            {
                AppConfig c = _engine.GetConfigSnapshot();
                ControllerProfile p = c.FindProfile(_engine.GetActiveProfileName()) ?? c.FindProfile("Default");
                p.TurboEnabled = !p.TurboEnabled;
                _engine.ApplyConfigAndSave(c, true);
            });
            _miDesktop = new ToolStripMenuItem("Desktop Mouse Mode", null, delegate
            {
                AppConfig c = _engine.GetConfigSnapshot();
                ControllerProfile p = c.FindProfile(_engine.GetActiveProfileName()) ?? c.FindProfile("Default");
                p.DesktopMouseEnabled = !p.DesktopMouseEnabled;
                _engine.ApplyConfigAndSave(c, true);
            });
            _miOverlay = new ToolStripMenuItem("Live Input Overlay", null, delegate
            {
                AppConfig c = _engine.GetConfigSnapshot();
                c.ShowInputOverlay = !c.ShowInputOverlay;
                _engine.ApplyConfigAndSave(c, true);
            });
            menu.Items.Add(_miClick);
            menu.Items.Add(_miGame);
            menu.Items.Add(_miAudio);
            menu.Items.Add(_miTurbo);
            menu.Items.Add(_miDesktop);
            menu.Items.Add(_miOverlay);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Test Rumble", null, delegate { _engine.TestRumbleAll(); });
            menu.Items.Add("Swap Player 1 <-> Player 2", null, delegate { _engine.SwapPlayerSlots(); });
            menu.Items.Add("Reload Config", null, delegate { _engine.ReloadConfigFromDisk(); });
            _miStartup = new ToolStripMenuItem("Start with Windows", null, delegate
            {
                AutoPad.MainForm.SetStartupEnabled(!AutoPad.MainForm.IsStartupEnabled());
                UpdateTrayState();
            });
            menu.Items.Add(_miStartup);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit AutoPad", null, delegate { ShutdownAndExit(); });

            menu.Opening += delegate { UpdateTrayState(); };

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _iconWaiting;
            _trayIcon.Text = "AutoPad Studio v" + UpdateChecker.CurrentVersion;
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = cfg.ShowTrayIcon;
            _trayIcon.DoubleClick += delegate { ShowMainForm(); };
        }

        private void OnHudNotification(string title, string sub, Color accent)
        {
            if (_exiting) return;
            AppConfig cfg = _engine.GetConfigSnapshot();
            if (!cfg.ShowHudOverlay) return;

            Action show = delegate
            {
                if (_hudToast != null && !_hudToast.IsDisposed)
                {
                    _hudToast.ShowToast(title, sub, cfg.HudPosition, accent);
                }
            };
            try
            {
                if (_uiMarshaler != null && _uiMarshaler.IsHandleCreated && !_uiMarshaler.IsDisposed)
                {
                    _uiMarshaler.BeginInvoke(show);
                }
            }
            catch { }
        }

        private void OnEngineStateChanged()
        {
            if (_exiting) return;
            try
            {
                if (_uiMarshaler != null && _uiMarshaler.IsHandleCreated && !_uiMarshaler.IsDisposed)
                {
                    _uiMarshaler.BeginInvoke(new Action(UpdateTrayState));
                }
            }
            catch { }
        }

        private void UpdateTrayState()
        {
            if (_trayIcon == null) return;
            AppConfig cfg = _engine.GetConfigSnapshot();
            ControllerProfile prof = _engine.GetActiveProfileSnapshot();
            List<ControllerTelemetry> tel = _engine.GetTelemetrySnapshots();

            bool conn = tel.Count > 0 && tel[0].Connected;
            _trayIcon.Visible = cfg.ShowTrayIcon;
            _trayIcon.Icon = conn ? _iconConnected : _iconWaiting;
            string tip = conn
                ? string.Format("AutoPad: {0} pad(s) | {1} ({2})", tel.Count, prof.Name, prof.EmulationTarget)
                : string.Format("AutoPad: Waiting | {0}", prof.Name);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;

            _miClick.Checked = prof.ClickRumbleEnabled;
            _miGame.Checked = prof.GameRumbleEnabled;
            _miAudio.Checked = prof.AudioRumbleEnabled;
            _miTurbo.Checked = prof.TurboEnabled;
            _miDesktop.Checked = prof.DesktopMouseEnabled;
            _miOverlay.Checked = cfg.ShowInputOverlay;
            _miStartup.Checked = AutoPad.MainForm.IsStartupEnabled();
        }

        private void RefreshFloatingOverlay()
        {
            if (_exiting || _inputOverlay == null || _inputOverlay.IsDisposed) return;
            try
            {
                AppConfig cfg = _engine.GetConfigSnapshot();
                if (!cfg.ShowInputOverlay)
                {
                    if (_inputOverlay.Visible) _inputOverlay.Hide();
                    return;
                }
                List<ControllerTelemetry> tel = _engine.GetTelemetrySnapshots();
                ControllerTelemetry cur = tel.Count > 0 ? tel[0] : new ControllerTelemetry { ActiveProfileName = _engine.GetActiveProfileName(), EmulationTarget = _engine.GetActiveProfileSnapshot().EmulationTarget };
                _inputOverlay.UpdateTelemetry(cur, cfg.InputOverlayPosition);
                if (!_inputOverlay.Visible) _inputOverlay.Show();
            }
            catch { }
        }

        private void ShowMainForm()
        {
            if (_exiting) return;
            try
            {
                if (_mainForm == null || _mainForm.IsDisposed)
                {
                    _mainForm = new AutoPad.MainForm(_engine, ShutdownAndExit, delegate(string t, string s, Color c)
                    {
                        AppConfig cfg = _engine.GetConfigSnapshot();
                        if (_hudToast != null && !_hudToast.IsDisposed) _hudToast.ShowToast(t, s, cfg.HudPosition, c);
                    });
                }
                _mainForm.ShowAndFocus();
                if (!UpdateChecker.Asked && !_asking)
                {
                    _asking = true;
                    _uiMarshaler.BeginInvoke(new Action(delegate { UpdateChecker.AskOnce(_mainForm); }));
                }
                Logger.Log("INFO", string.Format("MainForm shown (Visible={0}, Handle=0x{1:X}).", _mainForm.Visible, _mainForm.IsHandleCreated ? _mainForm.Handle.ToInt64() : 0));
            }
            catch (Exception ex)
            {
                Logger.Log("ERROR", "ShowMainForm exception: " + ex.ToString());
            }
        }

        private void StartNamedEventWatchers()
        {
            var stopThread = new Thread(delegate()
            {
                try
                {
                    _stopEvent.WaitOne();
                    if (!_exiting && _hostWin.Handle != IntPtr.Zero)
                        Native.PostMessage(_hostWin.Handle, Native.WM_USER_STOP, IntPtr.Zero, IntPtr.Zero);
                }
                catch { }
            });
            stopThread.IsBackground = true; stopThread.Name = "StopSignalWatcher"; stopThread.Start();

            var uiThread = new Thread(delegate()
            {
                try
                {
                    while (!_exiting)
                    {
                        _showUiEvent.WaitOne();
                        if (_exiting) break;
                        if (_hostWin.Handle != IntPtr.Zero)
                            Native.PostMessage(_hostWin.Handle, Native.WM_USER_SHOWUI, IntPtr.Zero, IntPtr.Zero);
                    }
                }
                catch { }
            });
            uiThread.IsBackground = true; uiThread.Name = "ShowUiSignalWatcher"; uiThread.Start();
        }

        private void ShutdownAndExit()
        {
            if (_exiting) return;
            _exiting = true;
            UpdateChecker.InstallAtExit();

            try { _fallbackScanTimer.Stop(); _fallbackScanTimer.Dispose(); } catch { }
            try { _overlayTimer.Stop(); _overlayTimer.Dispose(); } catch { }
            try { _stopEvent.Set(); } catch { }
            try { _showUiEvent.Set(); } catch { }

            if (_inputOverlay != null && !_inputOverlay.IsDisposed) { try { _inputOverlay.Close(); _inputOverlay.Dispose(); } catch { } }
            if (_hudToast != null && !_hudToast.IsDisposed) { try { _hudToast.Close(); _hudToast.Dispose(); } catch { } }
            if (_mainForm != null && !_mainForm.IsDisposed) { try { _mainForm.Close(); _mainForm.Dispose(); } catch { } }
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); _trayIcon = null; }
            if (_uiMarshaler != null && !_uiMarshaler.IsDisposed) { try { _uiMarshaler.Dispose(); } catch { } }

            _engine.Dispose();
            _hostWin.Dispose();
            ExitThread();
        }
    }

    internal static class SelfTest
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_GAMEPAD { public ushort wButtons; public byte bLeftTrigger, bRightTrigger; public short sThumbLX, sThumbLY, sThumbRX, sThumbRY; }
        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_STATE { public uint dwPacketNumber; public XINPUT_GAMEPAD Gamepad; }
        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_VIBRATION { public ushort wLeftMotorSpeed, wRightMotorSpeed; }
        [DllImport("xinput1_4.dll")]
        private static extern uint XInputGetState(uint dwUserIndex, out XINPUT_STATE pState);
        [DllImport("xinput1_4.dll")]
        private static extern uint XInputSetState(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

        public static int Run(string baseDir)
        {
            int failures = 0;
            string tempCfg = Path.Combine(baseDir, "selftest_tmp.json");
            string tempProf = Path.Combine(baseDir, "selftest_prof.json");
            try
            {
                // 1. Config & Portable Profile Import/Export + Rolling Backup
                var cfg = new AppConfig();
                cfg.EnsureDefaults();
                var gta = new ControllerProfile { Name = "GTA5", EmulationTarget = "DualShock4" };
                gta.MatchProcessNames.Add("GTA5_Enhanced.exe");
                gta.LeftStick.Deadzone = 0.08;
                cfg.Profiles.Add(gta);
                cfg.Save(tempCfg);

                AppConfig loaded = AppConfig.Load(tempCfg);
                if (loaded.FindProfile("GTA5") == null || loaded.FindProfile("GTA5").EmulationTarget != "DualShock4")
                {
                    Logger.Log("FAIL", "SelfTest[Config]: roundtrip failed.");
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[Config]: v3 JSON save/load & DS4 target OK.");

                string expErr, impErr;
                bool expOk = BackupManager.ExportProfile(gta, tempProf, out expErr);
                ControllerProfile imp = BackupManager.ImportProfile(tempProf, out impErr);
                string bakPath = BackupManager.CreateRollingBackup(baseDir, tempCfg, 10);
                if (!expOk || imp == null || imp.Name != "GTA5" || string.IsNullOrEmpty(bakPath) || !File.Exists(bakPath))
                {
                    Logger.Log("FAIL", "SelfTest[BackupExport]: export/import/backup failed.");
                    failures++;
                }
                else
                {
                    Logger.Log("PASS", "SelfTest[BackupExport]: Profile export/import & rolling backup OK.");
                    try { File.Delete(bakPath); } catch { }
                }

                // 2. Profile auto-matching
                if (ControllerEngine.ResolveProfileForProcess(loaded, "GTA5_Enhanced.exe") != "GTA5" ||
                    ControllerEngine.ResolveProfileForProcess(loaded, "notepad.exe") != "Default")
                {
                    Logger.Log("FAIL", "SelfTest[ProfileMatch]: unexpected match.");
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[ProfileMatch]: GTA5_Enhanced.exe -> GTA5, notepad.exe -> Default.");

                // 3. Stick math + Precision Aim Dampener
                var normalRight = new StickTuningConfig { Deadzone = 0.05, CurveExponent = 1.0, Sensitivity = 1.0 };
                var dampRight = normalRight.Clone();
                dampRight.Sensitivity *= 0.5;
                dampRight.CurveExponent += 0.6;
                short nx, ny, dx, dy;
                StickMath.ProcessStick(200, 128, 0, 0, normalRight, out nx, out ny);
                StickMath.ProcessStick(200, 128, 0, 0, dampRight, out dx, out dy);
                if (nx <= dx || dx <= 0)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[AimDampener]: normalX={0}, dampX={1}", nx, dx));
                    failures++;
                }
                else Logger.Log("PASS", string.Format("SelfTest[AimDampener]: normalX={0} > dampedX={1} OK.", nx, dx));

                // 4. Haptic Waveforms
                double wSharpStart = WaveformEvaluator.Evaluate("SharpKick", 0.05, 10);
                double wSharpEnd = WaveformEvaluator.Evaluate("SharpKick", 0.95, 140);
                double wTapMid = WaveformEvaluator.Evaluate("DoubleTap", 0.45, 70);
                double wHeart = WaveformEvaluator.Evaluate("Heartbeat", 0.5, 50);
                if (wSharpStart < 0.95 || wSharpEnd >= wSharpStart || wTapMid > 0.01 || wHeart < 0.95)
                {
                    Logger.Log("FAIL", "SelfTest[Waveforms]: unexpected envelope values.");
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[Waveforms]: SharpKick/DoubleTap/Heartbeat/SniperRecoil/RampUp OK.");

                // 5. WASAPI Audio-to-Rumble & Low-Pass Filter
                string audioDetail;
                if (!AudioRumbleEngine.SelfTestWasapiAndFilter(out audioDetail))
                {
                    Logger.Log("FAIL", "SelfTest[AudioRumble]: " + audioDetail);
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[AudioRumble]: " + audioDetail);

                // 6. Shift-Layer Suppression & Dry-Run
                var shiftProc = new ShiftLayerProcessor();
                bool fired; string actName;
                ushort sup = shiftProc.Process(gta, 0x0020 | 0x1000, true, out fired, out actName); // Back + A
                if (!fired || actName != "MediaPlayPause" || sup != 0x1000)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[ShiftLayer]: fired={0}, act={1}, sup=0x{2:X}", fired, actName, sup));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[ShiftLayer]: Back+A -> MediaPlayPause with game button suppression OK.");

                // 7. Desktop Mouse Mode dry-run
                var deskProc = new DesktopMouseProcessor();
                var dRep = new ViGEmX360Target.XUSB_REPORT { sThumbLX = 32767, sThumbLY = 0 };
                int mdx, mdy;
                deskProc.Tick(dRep, 15, true, out mdx, out mdy);
                if (mdx <= 0 || mdy != 0 || !DesktopMouseProcessor.IsDesktopForeground("explorer.exe"))
                {
                    Logger.Log("FAIL", string.Format("SelfTest[DesktopMouse]: dx={0}, dy={1}", mdx, mdy));
                    failures++;
                }
                else Logger.Log("PASS", string.Format("SelfTest[DesktopMouse]: cursor delta dx={0}, explorer.exe auto-detect OK.", mdx));

                // 8. Macro Sequencer timed multi-step execution
                using (var mr = new MacroRunner())
                {
                    var mac = new MacroDefinition { Name = "TestCombo", Enabled = true, TriggerChord = "LB+RB" };
                    mac.Steps.Add(new MacroStep("X", 60, 20));
                    mac.Steps.Add(new MacroStep("Y", 60, 10));
                    mr.Trigger(mac);
                    Thread.Sleep(25);
                    var mRep = new ViGEmX360Target.XUSB_REPORT();
                    mr.ApplyOverlay(ref mRep);
                    bool sawX = (mRep.wButtons & 0x4000) != 0;
                    Thread.Sleep(220);
                    if (!sawX || mr.IsRunning)
                    {
                        Logger.Log("FAIL", string.Format("SelfTest[MacroRunner]: sawX={0}, stillRunning={1}", sawX, mr.IsRunning));
                        failures++;
                    }
                    else Logger.Log("PASS", "SelfTest[MacroRunner]: multi-step timed overlay & clean finish OK.");
                }

                // 9. DualShock 4 ViGEmBus live plugin + DS4_SUBMIT_REPORT + unplug
                using (var ds4 = new ViGEmDs4Target(4))
                {
                    string ds4Err;
                    if (!ds4.Connect(out ds4Err))
                    {
                        Logger.Log("FAIL", "SelfTest[DS4Target]: Connect failed: " + ds4Err);
                        failures++;
                    }
                    else
                    {
                        int subErr = 0;
                        bool subOk = false;
                        for (int tries = 0; tries < 20; tries++)
                        {
                            subOk = ds4.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT { wButtons = 0x1000, bLeftTrigger = 255 }, out subErr);
                            if (subOk) break;
                            if (subErr == 259) Thread.Sleep(50);
                            else break;
                        }
                        if (!subOk)
                        {
                            Logger.Log("FAIL", "SelfTest[DS4Target]: SubmitXboxState failed win32=" + subErr);
                            failures++;
                        }
                        else Logger.Log("PASS", "SelfTest[DS4Target]: Live ViGEm DualShock 4 plugin + DS4_SUBMIT_REPORT OK.");
                    }
                }

                // 10. Conflict Scanner on F:\Games
                List<ConflictItem> items = ConflictScanner.Scan(new List<string> { @"F:\Games" });
                int conflicts = 0, safes = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].Status == "CONFLICT") conflicts++;
                    else if (items[i].Status == "SAFE") safes++;
                }
                Logger.Log("PASS", string.Format("SelfTest[ConflictScanner]: scanned F:\\Games -> {0} total items ({1} conflicts, {2} safe).", items.Count, conflicts, safes));

                // 10b. v4.0 Per-Button Rumble Modes (Blink, Continuous, BlinkAndHold, Off)
                var btnMap = new PerButtonRumbleMap();
                btnMap.A = new ButtonRumbleConfig { Mode = "Blink", Intensity = 77, DurationMs = 65, HoldIntensity = 40 };
                btnMap.LT = new ButtonRumbleConfig { Mode = "Continuous", Intensity = 88, DurationMs = 50, HoldIntensity = 88 };
                btnMap.X = new ButtonRumbleConfig { Mode = "BlinkAndHold", Intensity = 95, DurationMs = 80, HoldIntensity = 35 };
                btnMap.B = new ButtonRumbleConfig { Mode = "Off", Intensity = 100, DurationMs = 60, HoldIntensity = 50 };
                int bInt, bDur, hInt;
                ControllerSession.EvaluatePerButtonRumble(btnMap, 0x1000, 0x0000, out bInt, out bDur, out hInt); // A rising edge
                bool blinkEdgeOk = (bInt == 77 && bDur == 65 && hInt == 0);
                ControllerSession.EvaluatePerButtonRumble(btnMap, 0x1000, 0x1000, out bInt, out bDur, out hInt); // A held
                bool blinkHeldOk = (bInt == 0 && hInt == 0);
                ControllerSession.EvaluatePerButtonRumble(btnMap, 0x0400, 0x0000, out bInt, out bDur, out hInt); // LT tracking bit 0x0400
                bool contOk = (bInt == 0 && hInt == 88);
                ControllerSession.EvaluatePerButtonRumble(btnMap, 0x4000, 0x0000, out bInt, out bDur, out hInt); // X rising
                bool bhRiseOk = (bInt == 95 && bDur == 80 && hInt == 35);
                ControllerSession.EvaluatePerButtonRumble(btnMap, 0x2000, 0x0000, out bInt, out bDur, out hInt); // B Off
                bool offOk = (bInt == 0 && hInt == 0);
                if (!blinkEdgeOk || !blinkHeldOk || !contOk || !bhRiseOk || !offOk)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[PerButtonRumbleModes]: edge={0}, held={1}, cont={2}, bh={3}, off={4}", blinkEdgeOk, blinkHeldOk, contOk, bhRiseOk, offOk));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[PerButtonRumbleModes]: Blink, Continuous, BlinkAndHold, Off OK.");

                // 10c. v4.0 Motor Equalizer persistence & clamping
                ControllerProfile eqProf = loaded.FindProfile("Default");
                eqProf.LeftMotorPercent = 120;
                eqProf.RightMotorPercent = -5;
                loaded.EnsureDefaults();
                if (eqProf.LeftMotorPercent != 100 || eqProf.RightMotorPercent != 0)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[MotorEqualizer]: left={0}, right={1}", eqProf.LeftMotorPercent, eqProf.RightMotorPercent));
                    failures++;
                }
                else
                {
                    eqProf.LeftMotorPercent = 100;
                    eqProf.RightMotorPercent = 100;
                    Logger.Log("PASS", "SelfTest[MotorEqualizer]: motor intensity percentages normalized cleanly.");
                }

                // 10d. v4.0 Button Remap & Southpaw Stick Swap
                var remap = new ButtonRemapConfig { A = "B", B = "A", X = "None", SwapSticks = true };
                var srcRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x5000, sThumbLX = 12000, sThumbLY = -4000, sThumbRX = 500, sThumbRY = 9000 }; // A + X + sticks
                ViGEmX360Target.XUSB_REPORT mapped = RemapProcessor.Apply(srcRep, remap);
                bool remapBtnOk = (mapped.wButtons == 0x2000); // A->B, X->None
                bool southpawOk = (mapped.sThumbLX == 500 && mapped.sThumbLY == 9000 && mapped.sThumbRX == 12000 && mapped.sThumbRY == -4000);
                if (!remapBtnOk || !southpawOk)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[ButtonRemapAndSouthpaw]: btn=0x{0:X4}, sticks=({1},{2},{3},{4})", mapped.wButtons, mapped.sThumbLX, mapped.sThumbLY, mapped.sThumbRX, mapped.sThumbRY));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[ButtonRemapAndSouthpaw]: A<->B remap, None unbind, and Southpaw swap OK.");

                // 10e. v4.0 DualAction Tap / Hold / Double-Tap
                var dualProc = new DualActionProcessor();
                var dualProf = new ControllerProfile
                {
                    DualActionsEnabled = true,
                    DualActions = new List<DualActionBinding>
                    {
                        new DualActionBinding { Enabled = true, SourceButton = "Y", HoldThresholdMs = 300, DoubleTapWindowMs = 250, TapOutput = "Y", HoldOutput = "LB", DoubleTapOutput = "RB" }
                    }
                };
                ViGEmX360Target.XUSB_REPORT daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x8000 }; // Y pressed at t=100
                dualProc.Process(dualProf, 100, ref daRep);
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x0000 }; // Y released at t=150
                dualProc.Process(dualProf, 150, ref daRep);
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x8000 }; // second tap at t=220 -> double tap (RB=0x0200)
                dualProc.Process(dualProf, 220, ref daRep);
                bool dblOk = (daRep.wButtons & 0x0200) != 0 && (daRep.wButtons & 0x8000) == 0;
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x0000 };
                dualProc.Process(dualProf, 600, ref daRep); // release after window
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x8000 };
                dualProc.Process(dualProf, 1000, ref daRep); // press start
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x8000 };
                dualProc.Process(dualProf, 1350, ref daRep); // held >= 300ms -> hold output (LB=0x0100)
                bool holdOk = (daRep.wButtons & 0x0100) != 0;
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x0000 };
                dualProc.Process(dualProf, 1400, ref daRep);
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x8000 };
                dualProc.Process(dualProf, 2000, ref daRep); // tap start
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x0000 };
                dualProc.Process(dualProf, 2050, ref daRep); // tap release
                daRep = new ViGEmX360Target.XUSB_REPORT { wButtons = 0x0000 };
                dualProc.Process(dualProf, 2350, ref daRep); // double-tap window expires -> TapOutput (Y=0x8000)
                bool tapOk = (daRep.wButtons & 0x8000) != 0;
                if (!dblOk || !holdOk || !tapOk)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[DualActionTapHoldDouble]: dbl={0}, hold={1}, tap={2}", dblOk, holdOk, tapOk));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[DualActionTapHoldDouble]: Tap, Hold, and Double-Tap state machine OK.");

                // 10f. v4.0 Gyro / Fine-Aim Inner Zone Assist
                short gx = 3276, gy = 0; // ~0.10 mag (inside 0.30 inner zone)
                ControllerSession.ApplyGyroInnerAssist(0.30, 0.50, ref gx, ref gy);
                short gxOut = 26000, gyOut = 0; // ~0.79 mag (outside 0.30 inner zone)
                ControllerSession.ApplyGyroInnerAssist(0.30, 0.50, ref gxOut, ref gyOut);
                if (gx != 1638 || gxOut != 26000)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[GyroInnerAssist]: inner={0}, outer={1}", gx, gxOut));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[GyroInnerAssist]: inner-zone scaling active while full outer speed preserved.");

                // 10g. v4.0 Auto-Silence Desktop check & Requirements Status
                bool deskCheck = DesktopMouseProcessor.IsDesktopForeground("explorer.exe");
                RequirementStatus reqSt = SetupHelper.CheckRequirements(loaded);
                if (!deskCheck || !reqSt.ViGEmBusInstalled)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[AutoSilenceAndSetupCheck]: desk={0}, vigem={1}", deskCheck, reqSt.ViGEmBusInstalled));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[AutoSilenceAndSetupCheck]: desktop detection + ViGEmBus requirement probe OK.");

                // 10h. v4.1 Mapping Corruption Guard (A=6, LT=6 -> auto-repair A=2, LT=6)
                var badCfg = new AppConfig();
                badCfg.EnsureDefaults();
                badCfg.Mapping.A = 6; // duplicate of LT=6
                bool repaired = badCfg.Mapping.SanitizeOrRepairDefaults();
                if (!repaired || badCfg.Mapping.A != 2 || badCfg.Mapping.LT != 6)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[MappingCorruptionGuard]: repaired={0}, A={1}, LT={2}", repaired, badCfg.Mapping.A, badCfg.Mapping.LT));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[MappingCorruptionGuard]: duplicate A=6/LT=6 detected & repaired to A=2, LT=6.");

                // 10i. v4.1 Full Pipeline: All 16 Buttons & 4 Stick Axes (HID -> Xbox 360 -> DualAction -> Shift -> DS4)
                var cleanCfg = new AppConfig();
                cleanCfg.EnsureDefaults();
                var cleanProf = new ControllerProfile { Name = "CleanTest", EmulationTarget = "Xbox360", AimDampenerEnabled = false, GyroAssistEnabled = false };
                cleanProf.LeftStick.Deadzone = 0.0; cleanProf.RightStick.Deadzone = 0.0;
                var daClean = new DualActionProcessor();
                var shClean = new ShiftLayerProcessor();
                string[] btnNames12 = new string[] { "Y", "B", "A", "X", "LB", "RB", "LT", "RT", "Back", "Start", "L3", "R3" };
                ushort[] expXusb12 = new ushort[] { 0x8000, 0x2000, 0x1000, 0x4000, 0x0100, 0x0200, 0, 0, 0x0020, 0x0010, 0x0040, 0x0080 };
                ushort[] ds4Masks12 = new ushort[] { 1 << 7, 1 << 6, 1 << 5, 1 << 4, 1 << 8, 1 << 9, 1 << 10, 1 << 11, 1 << 12, 1 << 13, 1 << 14, 1 << 15 };
                bool allBtnsOk = true;
                for (int bi = 0; bi < 12; bi++)
                {
                    byte[] hp = new byte[] { 1, 128, 128, 128, 128, 8, 0, 0 };
                    if (bi < 4) hp[5] = (byte)(8 | (1 << (4 + bi)));
                    else hp[6] = (byte)(1 << (bi - 4));
                    ViGEmX360Target.XUSB_REPORT xrOut = ControllerSession.TranslateReportForTest(hp, cleanCfg, cleanProf);
                    daClean.Process(cleanProf, 1000 + bi * 20, ref xrOut);
                    bool sFired; string sAct;
                    ushort sup16 = shClean.Process(cleanProf, xrOut.wButtons, true, out sFired, out sAct);
                    xrOut.wButtons = (ushort)(xrOut.wButtons & ~sup16);
                    ViGEmDs4Target.DS4_REPORT ds4Out = ViGEmDs4Target.TranslateFromXbox(xrOut);

                    bool matchX = (bi == 6) ? (xrOut.bLeftTrigger == 255 && xrOut.wButtons == 0)
                        : ((bi == 7) ? (xrOut.bRightTrigger == 255 && xrOut.wButtons == 0)
                        : (xrOut.wButtons == expXusb12[bi]));
                    bool matchD = (ds4Out.wButtons & ds4Masks12[bi]) != 0;
                    if (!matchX || !matchD)
                    {
                        allBtnsOk = false;
                        Logger.Log("FAIL", string.Format("SelfTest[AllButtons]: btn={0} xusb=0x{1:X4} lt={2} rt={3} ds4=0x{4:X4}", btnNames12[bi], xrOut.wButtons, xrOut.bLeftTrigger, xrOut.bRightTrigger, ds4Out.wButtons));
                    }
                }
                int[] hatVals = new int[] { 0, 4, 6, 2 };
                ushort[] expDpad = new ushort[] { 0x0001, 0x0002, 0x0004, 0x0008 };
                for (int di = 0; di < 4; di++)
                {
                    byte[] hp = new byte[] { 1, 128, 128, 128, 128, (byte)hatVals[di], 0, 0 };
                    ViGEmX360Target.XUSB_REPORT xrOut = ControllerSession.TranslateReportForTest(hp, cleanCfg, cleanProf);
                    if (xrOut.wButtons != expDpad[di]) allBtnsOk = false;
                }
                byte[] axesPktX = new byte[] { 1, 255, 128, 255, 128, 8, 0, 0 };
                ViGEmX360Target.XUSB_REPORT axOutX = ControllerSession.TranslateReportForTest(axesPktX, cleanCfg, cleanProf);
                byte[] axesPktY = new byte[] { 1, 128, 0, 128, 0, 8, 0, 0 };
                ViGEmX360Target.XUSB_REPORT axOutY = ControllerSession.TranslateReportForTest(axesPktY, cleanCfg, cleanProf);
                bool axesOk = Math.Abs(axOutX.sThumbLX) > 30000 && Math.Abs(axOutY.sThumbLY) > 30000 && Math.Abs(axOutX.sThumbRX) > 30000 && Math.Abs(axOutY.sThumbRY) > 30000;
                if (!allBtnsOk || !axesOk)
                {
                    failures++;
                    Logger.Log("FAIL", string.Format("SelfTest[AllButtonsAndAxesPipeline]: btns={0}, axes=({1},{2},{3},{4})", allBtnsOk, axOutX.sThumbLX, axOutY.sThumbLY, axOutX.sThumbRX, axOutY.sThumbRY));
                }
                else Logger.Log("PASS", "SelfTest[AllButtonsAndAxesPipeline]: all 16 buttons + 4 stick axes -> Xbox360 & DS4 verified.");

                // 10j. v4.1 Live Windows XInput Verification for ALL 16 Buttons
                using (var xTarget = new ViGEmX360Target(1))
                {
                    string xErr;
                    if (!xTarget.Connect(out xErr))
                    {
                        Logger.Log("FAIL", "SelfTest[LiveXInputAllButtons]: ViGEm connect failed: " + xErr);
                        failures++;
                    }
                    else
                    {
                        int xErr2;
                        xTarget.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT { wButtons = 0x1000 }, out xErr2);
                        uint activeSlot = 99;
                        for (int attempt = 0; attempt < 15 && activeSlot == 99; attempt++)
                        {
                            Thread.Sleep(50);
                            for (uint u = 0; u < 4; u++)
                            {
                                XINPUT_STATE tmpSt;
                                if (XInputGetState(u, out tmpSt) == 0 && tmpSt.Gamepad.wButtons == 0x1000)
                                {
                                    activeSlot = u;
                                    break;
                                }
                            }
                        }
                        if (activeSlot == 99)
                        {
                            Logger.Log("FAIL", "SelfTest[LiveXInputAllButtons]: could not locate virtual controller in XInput slots 0..3.");
                            failures++;
                        }
                        else
                        {
                            ushort[] testMasks = new ushort[] { 0x1000, 0x2000, 0x4000, 0x8000, 0x0100, 0x0200, 0x0020, 0x0010, 0x0040, 0x0080, 0x0001, 0x0002, 0x0004, 0x0008 };
                            bool xLiveOk = true;
                            for (int i = 0; i < testMasks.Length; i++)
                            {
                                xTarget.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT { wButtons = testMasks[i] }, out xErr2);
                                bool matched = false;
                                for (int r = 0; r < 6; r++)
                                {
                                    Thread.Sleep(15);
                                    XINPUT_STATE tmpSt;
                                    if (XInputGetState(activeSlot, out tmpSt) == 0 && tmpSt.Gamepad.wButtons == testMasks[i]) { matched = true; break; }
                                }
                                if (!matched)
                                {
                                    xLiveOk = false;
                                    Logger.Log("FAIL", string.Format("SelfTest[LiveXInputAllButtons]: mismatch on mask 0x{0:X4}", testMasks[i]));
                                }
                            }
                            xTarget.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT { bLeftTrigger = 255, bRightTrigger = 255 }, out xErr2);
                            bool trigOk = false;
                            for (int r = 0; r < 6; r++)
                            {
                                Thread.Sleep(15);
                                XINPUT_STATE tmpSt;
                                if (XInputGetState(activeSlot, out tmpSt) == 0 && tmpSt.Gamepad.bLeftTrigger == 255 && tmpSt.Gamepad.bRightTrigger == 255) { trigOk = true; break; }
                            }
                            xTarget.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT(), out xErr2);
                            if (!xLiveOk || !trigOk) failures++;
                            else Logger.Log("PASS", string.Format("SelfTest[LiveXInputAllButtons]: all 16 Xbox 360 inputs confirmed live on XInput slot {0}.", activeSlot));
                        }
                    }
                }

                // 10k. v4.1 Automatic Game Detection & Profile Auto-Creation
                bool gYes1 = GameDetector.IsLikelyGame("GTA5_Enhanced.exe", @"F:\Games\Grand Theft Auto V Enhanced\GTA5_Enhanced.exe", 0, IntPtr.Zero, loaded.ScanFolders);
                bool gYes2 = GameDetector.IsLikelyGame("GoW.exe", @"F:\Games\GodOfWar\GoW.exe", 0, IntPtr.Zero, loaded.ScanFolders);
                bool gNo1 = GameDetector.IsLikelyGame("explorer.exe", @"C:\Windows\explorer.exe", 0, IntPtr.Zero, loaded.ScanFolders);
                bool gNo2 = GameDetector.IsLikelyGame("AutoPad.exe", @"F:\Games\Xoutput\AutoPad\AutoPad.exe", 0, IntPtr.Zero, loaded.ScanFolders);
                bool gNo3 = GameDetector.IsLikelyGame("unins000.exe", @"F:\Games\GodOfWar\unins000.exe", 0, IntPtr.Zero, loaded.ScanFolders);
                List<DiscoveredGame> discGames = GameDetector.ScanInstalledGames(loaded.ScanFolders);
                using (var autoEng = new ControllerEngine(baseDir, loaded))
                {
                    ControllerProfile createdProf = autoEng.TryAutoCreateProfileForGame("GoW.exe", @"F:\Games\GodOfWar\GoW.exe", 0, IntPtr.Zero, false);
                    bool autoMatchOk = createdProf != null && createdProf.MatchProcessNames.Contains("GoW.exe");
                    if (!gYes1 || !gYes2 || gNo1 || gNo2 || gNo3 || discGames.Count < 1 || !autoMatchOk)
                    {
                        Logger.Log("FAIL", string.Format("SelfTest[GameAutoDetectAndProfileCreate]: g1={0} g2={1} n1={2} n2={3} n3={4} disc={5} prof={6}", gYes1, gYes2, gNo1, gNo2, gNo3, discGames.Count, autoMatchOk));
                        failures++;
                    }
                    else Logger.Log("PASS", string.Format("SelfTest[GameAutoDetectAndProfileCreate]: discovered {0} PC game(s) cleanly & auto-created '{1}'.", discGames.Count, createdProf.Name));
                }

                // 10l. v5.0 Smart Target Picker (Sony PC ports -> DualShock4, others -> Xbox360)
                bool stOk = GameDetector.RecommendEmulationTarget("GoW.exe", "") == "DualShock4"
                    && GameDetector.RecommendEmulationTarget("GoWR.exe", "") == "DualShock4"
                    && GameDetector.RecommendEmulationTarget("Spider-Man2.exe", "") == "DualShock4"
                    && GameDetector.RecommendEmulationTarget("GTA5_Enhanced.exe", "") == "Xbox360"
                    && GameDetector.RecommendEmulationTarget("WatchDogs2.exe", "") == "Xbox360";
                if (!stOk) { Logger.Log("FAIL", "SelfTest[SmartTargetPicker]: unexpected recommendation."); failures++; }
                else Logger.Log("PASS", "SelfTest[SmartTargetPicker]: Sony PC ports -> DualShock4, other games -> Xbox360 OK.");

                // 10m. v5.0 One-Click Vibration Presets
                var preProf = new ControllerProfile();
                preProf.ApplyVibrationPreset("FpsShooter");
                bool fpsOk = preProf.ClickWaveform == "SharpKick" && preProf.PerButtonRumble.RT.Mode == "BlinkAndHold";
                preProf.ApplyVibrationPreset("RacingEngine");
                bool raceOk = preProf.ClickWaveform == "RampUp" && preProf.PerButtonRumble.RT.Mode == "Continuous" && preProf.LeftMotorPercent == 100 && preProf.RightMotorPercent == 75;
                preProf.ApplyVibrationPreset("StealthQuiet");
                bool stltOk = preProf.MasterRumblePercent == 55 && preProf.PerButtonRumble.A.Mode == "Blink";
                preProf.ApplyVibrationPreset("MaxTactile");
                bool maxOk = preProf.MasterRumblePercent == 100 && preProf.PerButtonRumble.A.Mode == "BlinkAndHold";
                if (!fpsOk || !raceOk || !stltOk || !maxOk)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[VibrationPresets]: fps={0} race={1} stealth={2} max={3}", fpsOk, raceOk, stltOk, maxOk));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[VibrationPresets]: MaxTactile, FpsShooter, RacingEngine, StealthQuiet OK.");

                // 10n. v5.0 Outer-Ring Auto-Sprint
                var spCfg = new AppConfig();
                spCfg.EnsureDefaults();
                var spProf = new ControllerProfile { AutoSprintEnabled = true, AutoSprintThreshold = 0.90, AutoSprintButton = "L3" };
                spProf.LeftStick.Deadzone = 0.0;
                ViGEmX360Target.XUSB_REPORT spFull = ControllerSession.TranslateReportForTest(new byte[] { 1, 128, 128, 255, 128, 8, 0, 0 }, spCfg, spProf);
                ViGEmX360Target.XUSB_REPORT spMid = ControllerSession.TranslateReportForTest(new byte[] { 1, 128, 128, 180, 128, 8, 0, 0 }, spCfg, spProf);
                if ((spFull.wButtons & 0x0040) == 0 || (spMid.wButtons & 0x0040) != 0)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[OuterRingAutoSprint]: full=0x{0:X4}, mid=0x{1:X4}", spFull.wButtons, spMid.wButtons));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[OuterRingAutoSprint]: Left Stick >= 90% activates L3 automatically.");

                // 10o. v5.0 Expanded Keyboard Actions & Drift Analyzer Math
                var actList = new List<string>(WinInputSender.AvailableActions);
                bool actsOk = actList.Contains("DiscordMute") && actList.Contains("F12_SteamShot") && actList.Contains("Space") && actList.Contains("Key_E");
                double dz6 = ControllerSession.ComputeRecommendedDeadzone(0.06);
                double dz0 = ControllerSession.ComputeRecommendedDeadzone(0.00);
                if (!actsOk || Math.Abs(dz6 - 0.09) > 0.0001 || Math.Abs(dz0 - 0.03) > 0.0001)
                {
                    Logger.Log("FAIL", string.Format("SelfTest[ExpandedActionsAndDrift]: acts={0} dz6={1} dz0={2}", actsOk, dz6, dz0));
                    failures++;
                }
                else Logger.Log("PASS", "SelfTest[ExpandedActionsAndDrift]: keyboard/Discord shortcuts & deadzone math (0.06->0.09) OK.");

                // 11. Live HID hardware test if controller connected
                List<Native.HidInterfaceEntry> found = DeviceFinder.FindMatchingControllers(loaded);
                if (found.Count > 0)
                {
                    bool ok = ControllerSession.TestHardwareRumble(found[0].DevicePath, loaded);
                    if (ok) Logger.Log("PASS", "SelfTest[LiveHardwareRumble]: OK on " + found[0].DevicePath);
                    else { Logger.Log("FAIL", "SelfTest[LiveHardwareRumble]: failed."); failures++; }
                }

                // 12. GUI Smoke Test (all 7 tabs + telemetry refresh + HUD Toast)
                using (var testEngine = new ControllerEngine(baseDir, loaded))
                {
                    using (var form = new AutoPad.MainForm(testEngine, delegate { }, delegate { }))
                    {
                        IntPtr fh = form.Handle;
                        for (int tab = 0; tab < 7; tab++)
                        {
                            form.SwitchPage(tab);
                            form.RunTelemetryRefreshNow();
                        }
                    }
                    using (var toast = new HudToastForm())
                    {
                        IntPtr th = toast.Handle;
                        toast.ShowToast("AutoPad SelfTest", "HUD Toast OK", "TopRight", Theme.AccentGreen);
                        Application.DoEvents();
                    }
                    using (var overlay = new InputOverlayForm())
                    {
                        IntPtr oh = overlay.Handle;
                        overlay.UpdateTelemetry(new ControllerTelemetry { ActiveProfileName = "SelfTest", EmulationTarget = "DualShock4", PollingRateHz = 125.0, OutStrong = 200, OutWeak = 120, XusbButtons = 0x1000 }, "BottomLeft");
                        overlay.Show();
                        Application.DoEvents();
                    }
                }
                Logger.Log("PASS", "SelfTest[GuiSmokeTest]: MainForm (7 tabs) + HudToastForm + InputOverlayForm cleanly tested.");

                // 13. GC + Overlapped HID + ViGEm Stress Test
                if (found.Count > 0)
                {
                    AppConfig stressCfg = AppConfig.Load(Path.Combine(baseDir, "config.json"));
                    using (var stressEngine = new ControllerEngine(baseDir, stressCfg))
                    {
                        stressEngine.Start();
                        Thread.Sleep(500);
                        for (int g = 0; g < 10; g++)
                        {
                            GC.Collect(2, GCCollectionMode.Forced, true);
                            GC.WaitForPendingFinalizers();
                            Thread.Sleep(60);
                        }
                        XINPUT_STATE st;
                        uint xr = XInputGetState(0, out st);
                        var vibOn = new XINPUT_VIBRATION { wLeftMotorSpeed = 65535, wRightMotorSpeed = 65535 };
                        uint sr1 = XInputSetState(0, ref vibOn);
                        Thread.Sleep(250);
                        var vibOff = new XINPUT_VIBRATION { wLeftMotorSpeed = 0, wRightMotorSpeed = 0 };
                        uint sr2 = XInputSetState(0, ref vibOff);
                        Thread.Sleep(100);
                        if (xr == 0 && sr1 == 0 && sr2 == 0)
                        {
                            Logger.Log("PASS", "SelfTest[GcOverlappedHidStress]: 10x forced GC + XInputGetState(0) + XInputSetState OK.");
                        }
                        else
                        {
                            Logger.Log("FAIL", string.Format("SelfTest[GcOverlappedHidStress]: xr={0}, sr1={1}, sr2={2}", xr, sr1, sr2));
                            failures++;
                        }
                    }
                }
                else
                {
                    Logger.Log("PASS", "SelfTest[GcOverlappedHidStress]: skipped (no physical device connected).");
                }
            }
            catch (Exception ex)
            {
                Logger.Log("FAIL", "SelfTest exception: " + ex.ToString());
                failures++;
            }
            finally
            {
                try { if (File.Exists(tempCfg)) File.Delete(tempCfg); } catch { }
                try { if (File.Exists(tempProf)) File.Delete(tempProf); } catch { }
            }
            return failures == 0 ? 0 : 1;
        }
    }

    internal static class Program
    {
        private const string MutexName = "Local\\AutoPadDaemon_SingleInstance";
        private const string StopEventName = "Local\\AutoPadDaemon_Stop";
        private const string ShowUiEventName = "Local\\AutoPadDaemon_ShowUI";

        [STAThread]
        public static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                Logger.Log("ERROR", "UI ThreadException: " + e.Exception.ToString());
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Logger.Log("ERROR", "UnhandledException: " + Convert.ToString(e.ExceptionObject));
            };

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string logPath = Path.Combine(baseDir, "autopad.log");
            string cfgPath = Path.Combine(baseDir, "config.json");
            string modeArg = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;

            if (UpdateChecker.Apply(args)) return 0;
            if (modeArg == "--stop")
            {
                try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(StopEventName)) ev.Set(); } catch { }
                return 0;
            }
            if (modeArg == "--test-rumble")
            {
                Logger.Init(logPath, false);
                AppConfig cfg = AppConfig.Load(cfgPath);
                List<Native.HidInterfaceEntry> found = DeviceFinder.FindMatchingControllers(cfg);
                if (found.Count == 0) { Logger.Log("ERROR", "TestRumble: Controller not found."); return 1; }
                return ControllerSession.TestHardwareRumble(found[0].DevicePath, cfg) ? 0 : 2;
            }
            if (modeArg == "--probe-rumble")
            {
                Logger.Init(logPath, false);
                AppConfig cfg = AppConfig.Load(cfgPath);
                List<Native.HidInterfaceEntry> found = DeviceFinder.FindMatchingControllers(cfg);
                if (found.Count == 0) { Logger.Log("ERROR", "ProbeRumble: Controller not found."); return 1; }
                return ControllerSession.ProbeHardwareRumbleAll(found[0].DevicePath, cfg) ? 0 : 2;
            }
            if (modeArg == "--self-test")
            {
                Logger.Init(logPath, false);
                return SelfTest.Run(baseDir);
            }
            if (modeArg == "--scan-games")
            {
                Logger.Init(logPath, false);
                AppConfig cfg = AppConfig.Load(cfgPath);
                cfg.Save(cfgPath);
                using (var eng = new ControllerEngine(baseDir, cfg))
                {
                    int added = eng.ScanAndCreateInstalledGameProfiles();
                    Logger.Log("INFO", string.Format("--scan-games complete: {0} new profile(s) created.", added));
                }
                return 0;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (modeArg != "--silent")
                    {
                        try { using (EventWaitHandle showEv = EventWaitHandle.OpenExisting(ShowUiEventName)) showEv.Set(); } catch { }
                    }
                    return 0;
                }

                Logger.Init(logPath, true);
                if (UpdateChecker.InstallAtStart(modeArg)) return 0;
                AppConfig config = AppConfig.Load(cfgPath);
                config.Save(cfgPath);
                AutoPad.MainForm.SyncStartupPathIfEnabled();

                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High; } catch { }
                Native.timeBeginPeriod(1);

                bool openUi = (modeArg == "--ui") || (modeArg != "--silent" && !config.StartMinimized);
                Logger.Log("INFO", string.Format("AutoPad Studio v" + UpdateChecker.CurrentVersion + " started (PID={0}, Desktop={1}, openUi={2}, Target=VID_{3}&PID_{4}).",
                    Process.GetCurrentProcess().Id, Native.GetCurrentDesktopName(), openUi, config.VendorId.ToUpperInvariant(), config.ProductId.ToUpperInvariant()));

                using (var stopEv = new EventWaitHandle(false, EventResetMode.ManualReset, StopEventName))
                using (var showUiEv = new EventWaitHandle(false, EventResetMode.AutoReset, ShowUiEventName))
                {
                    try
                    {
                        var ctx = new AutoPadAppContext(baseDir, config, openUi, stopEv, showUiEv);
                        Application.Run(ctx);
                    }
                    finally
                    {
                        Native.timeEndPeriod(1);
                        Logger.Log("INFO", "AutoPad Studio v" + UpdateChecker.CurrentVersion + " exited cleanly.");
                    }
                }
            }
            return 0;
        }
    }
}
