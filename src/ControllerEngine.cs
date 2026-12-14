using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AutoPad
{
    public static class StickMath
    {
        public static void ProcessStick(byte rawX, byte rawY, int offsetX, int offsetY, StickTuningConfig cfg, out short outX, out short outY)
        {
            double cx = ((int)rawX - 128 - offsetX);
            double cy = ((int)rawY - 128 - offsetY);

            double nx = cx >= 0 ? cx / 127.0 : cx / 128.0;
            double ny = cy >= 0 ? cy / 127.0 : cy / 128.0;
            nx = Clamp(nx, -1.0, 1.0);
            ny = Clamp(ny, -1.0, 1.0);

            if (!cfg.InvertY) ny = -ny;

            double r = Math.Sqrt(nx * nx + ny * ny);
            if (r <= cfg.Deadzone || r < 1e-6)
            {
                outX = 0;
                outY = 0;
                return;
            }

            double dz = cfg.Deadzone;
            double norm = (r - dz) / (1.0 - dz);
            if (norm > 1.0) norm = 1.0;

            double curved = Math.Pow(norm, cfg.CurveExponent);
            double anti = cfg.AntiDeadzone;
            double mag = anti + (1.0 - anti) * curved;
            mag *= cfg.Sensitivity;
            if (mag > 1.0) mag = 1.0;

            double scale = mag / r;
            double fx = Clamp(nx * scale, -1.0, 1.0);
            double fy = Clamp(ny * scale, -1.0, 1.0);

            outX = fx >= 0 ? (short)Math.Round(fx * 32767.0) : (short)Math.Round(fx * 32768.0);
            outY = fy >= 0 ? (short)Math.Round(fy * 32767.0) : (short)Math.Round(fy * 32768.0);
        }

        public static double EvaluateCurvePreview(double inputNorm, StickTuningConfig cfg)
        {
            if (inputNorm <= cfg.Deadzone) return 0.0;
            double norm = (inputNorm - cfg.Deadzone) / (1.0 - cfg.Deadzone);
            if (norm > 1.0) norm = 1.0;
            double curved = Math.Pow(norm, cfg.CurveExponent);
            double mag = cfg.AntiDeadzone + (1.0 - cfg.AntiDeadzone) * curved;
            mag *= cfg.Sensitivity;
            return mag > 1.0 ? 1.0 : mag;
        }

        private static double Clamp(double v, double lo, double hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }
    }

    internal static class DeviceFinder
    {
        public static List<Native.HidInterfaceEntry> FindMatchingControllers(AppConfig cfg)
        {
            var matches = new List<Native.HidInterfaceEntry>();
            Guid hidGuid;
            Native.HidD_GetHidGuid(out hidGuid);
            List<Native.HidInterfaceEntry> entries = Native.EnumerateInterfaceEntries(hidGuid);
            string targetTag = string.Format("vid_{0}&pid_{1}", cfg.VendorId, cfg.ProductId);

            for (int i = 0; i < entries.Count; i++)
            {
                string low = entries[i].DevicePath.ToLowerInvariant();
                if (low.Contains(targetTag)) matches.Add(entries[i]);
            }

            if (matches.Count == 0 && cfg.AutoDetectGenericGamepads)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    string low = entries[i].DevicePath.ToLowerInvariant();
                    if (low.Contains("vid_045e")) continue;
                    using (SafeFileHandle h = Native.CreateFile(entries[i].DevicePath, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                    {
                        if (h.IsInvalid) continue;
                        IntPtr ppd;
                        if (Native.HidD_GetPreparsedData(h, out ppd))
                        {
                            try
                            {
                                Native.HIDP_CAPS caps;
                                Native.HidP_GetCaps(ppd, out caps);
                                if (caps.UsagePage == 0x0001 && (caps.Usage == 0x0004 || caps.Usage == 0x0005)
                                    && caps.InputReportByteLength == 8 && caps.OutputReportByteLength == 5)
                                {
                                    matches.Add(entries[i]);
                                }
                            }
                            finally
                            {
                                Native.HidD_FreePreparsedData(ppd);
                            }
                        }
                    }
                }
            }

            if (matches.Count > cfg.MaxControllers)
            {
                matches.RemoveRange(cfg.MaxControllers, matches.Count - cfg.MaxControllers);
            }
            return matches;
        }
    }

    internal sealed class ControllerSession : IDisposable
    {
        private readonly Native.HidInterfaceEntry _entry;
        private uint _serialNo;
        private int _slotIndex;
        private readonly byte _reportIdFilter;
        private readonly Action<byte[]> _twinPortPacketForwarder;
        private readonly AudioRumbleEngine _audioEngine;

        private AppConfig _cfg;
        private ControllerProfile _profile;
        private readonly object _cfgLock = new object();

        private SafeFileHandle _readHandle;
        private SafeFileHandle _writeHandle;
        private IViGEmTarget _vigem;
        private readonly object _vigemLock = new object();

        private Thread _readThread;
        private Thread _rumbleThread;
        private Thread _turboThread;
        private Thread _desktopThread;
        private readonly AutoResetEvent _rumbleWake = new AutoResetEvent(false);
        private readonly AutoResetEvent _turboWake = new AutoResetEvent(false);

        private volatile bool _stopRequested;
        private bool _disposed;
        private int _outputMode;

        // Calibration
        private int _calSampleCount;
        private int _calSumLX, _calSumLY, _calSumRX, _calSumRY;
        private int _offLX, _offLY, _offRX, _offRY;
        private volatile bool _recalibrateRequested;

        // Rumble mixer state
        private readonly object _rumbleLock = new object();
        private byte _gameLarge;
        private byte _gameSmall;
        private long _lastGameFeedbackTicks;
        private long _clickStartTicks;
        private long _clickUntilTicks;
        private byte _clickStrong;
        private byte _clickWeak;
        private byte _heldContinuousIntensity;
        private long _heldStartTicks;
        private int _overridePulseRemaining;
        private byte _overrideStrong;
        private byte _overrideWeak;
        private byte _lastOutStrong;
        private byte _lastOutWeak;

        // Live state overrides
        private bool _clickRumbleActive;
        private bool _gameBoostActive = true;
        private bool _turboActive;
        private bool _desktopModeManual;
        private bool _desktopModeEffective;
        private bool _autoSilenced;
        private int _masterRumblePercent = 100;

        // Input / Automation / Macro / Latency state
        private readonly object _inputLock = new object();
        private ViGEmX360Target.XUSB_REPORT _latestBaseReport;
        private bool _hasLatestBaseReport;
        private ushort _turboHeldXusbMask;
        private bool _turboPhaseOn = true;
        private bool _standby;
        private long _lastActivityTicks;
        private int _consecutiveSubmitErrors;
        private bool _twinPort2Spawned;
        private string _foregroundProc = string.Empty;

        private long _lastPacketTicks;
        private double _pollingHz;
        private readonly double[] _latRing = new double[40];
        private int _latIdx;
        private int _latCount;
        private double _idleDriftLeft;
        private double _idleDriftRight;
        private long _pendingButtonPresses;

        private readonly ShiftLayerProcessor _shiftProc = new ShiftLayerProcessor();
        private readonly DesktopMouseProcessor _desktopProc = new DesktopMouseProcessor();
        private readonly MacroRunner _macroRunner = new MacroRunner();
        private readonly DualActionProcessor _dualProc = new DualActionProcessor();
        private readonly ControllerTelemetry _telemetry = new ControllerTelemetry();

        private static readonly double TicksPerMs = Stopwatch.Frequency / 1000.0;
        private static readonly double TicksPerSec = Stopwatch.Frequency;

        public string DevicePath { get { return _entry.DevicePath; } }
        public string InstanceId { get { return _entry.InstanceId; } }
        public uint SerialNo { get { return _serialNo; } }
        public int SlotIndex { get { return _slotIndex; } }
        public bool IsAlive { get { return !_stopRequested && (_readThread == null || _readThread.IsAlive); } }

        public event Action<ControllerSession> Disconnected;
        public event Action<ushort> RawButtonsObserved;
        public event Action<ushort, byte, byte> LogicalInputObserved;
        public event Action<string, string, Color> HudMessageRequested;
        public event Action SwapPlayersRequested;

        public ControllerSession(Native.HidInterfaceEntry entry, uint serialNo, int slotIndex, byte reportIdFilter, AppConfig cfg, ControllerProfile profile, AudioRumbleEngine audioEngine, Action<byte[]> twinPortForwarder)
        {
            _entry = entry;
            _serialNo = serialNo;
            _slotIndex = slotIndex;
            _reportIdFilter = reportIdFilter;
            _audioEngine = audioEngine;
            _twinPortPacketForwarder = twinPortForwarder;

            _cfg = cfg.Clone();
            _profile = profile.Clone();
            _clickRumbleActive = _profile.ClickRumbleEnabled;
            _turboActive = _profile.TurboEnabled;
            _desktopModeManual = _profile.DesktopMouseEnabled;
            _masterRumblePercent = _profile.MasterRumblePercent;
            _lastActivityTicks = Stopwatch.GetTimestamp();

            _macroRunner.OverlayChanged += delegate { SubmitCurrentReport(); };

            _telemetry.SlotIndex = slotIndex;
            _telemetry.DevicePath = entry.DevicePath;
            _telemetry.InstanceId = entry.InstanceId;
            _telemetry.ActiveProfileName = _profile.Name;
            _telemetry.EmulationTarget = _profile.EmulationTarget;
            _telemetry.ClickRumbleActive = _clickRumbleActive;
            _telemetry.GameBoostActive = _gameBoostActive;
            _telemetry.TurboActive = _turboActive;
            _telemetry.MasterRumblePercent = _masterRumblePercent;
            _telemetry.PacketMode = _cfg.RumblePacketMode;
            _telemetry.Transport = _cfg.RumbleTransport;
            _telemetry.Ds4ColorR = _profile.Ds4LightbarR;
            _telemetry.Ds4ColorG = _profile.Ds4LightbarG;
            _telemetry.Ds4ColorB = _profile.Ds4LightbarB;
        }

        public void UpdateConfig(AppConfig cfg, ControllerProfile profile, string foregroundProc)
        {
            string oldTarget;
            string newTarget = profile.EmulationTarget;
            lock (_cfgLock)
            {
                oldTarget = _profile.EmulationTarget;
                _cfg = cfg.Clone();
                _profile = profile.Clone();
                _clickRumbleActive = _profile.ClickRumbleEnabled;
                _turboActive = _profile.TurboEnabled;
                _desktopModeManual = _profile.DesktopMouseEnabled;
                _masterRumblePercent = _profile.MasterRumblePercent;
                _foregroundProc = foregroundProc ?? string.Empty;
                _desktopModeEffective = _desktopModeManual || (_profile.DesktopAutoOnApps && DesktopMouseProcessor.IsDesktopForeground(_foregroundProc));
                _autoSilenced = _profile.AutoSilenceOnDesktop && !_desktopModeEffective && DesktopMouseProcessor.IsDesktopForeground(_foregroundProc);
            }
            lock (_rumbleLock)
            {
                _telemetry.ActiveProfileName = profile.Name;
                _telemetry.ForegroundProcess = _foregroundProc;
                _telemetry.EmulationTarget = profile.EmulationTarget;
                _telemetry.ClickRumbleActive = _clickRumbleActive;
                _telemetry.TurboActive = _turboActive;
                _telemetry.DesktopModeActive = _desktopModeEffective;
                _telemetry.AutoSilenced = _autoSilenced;
                _telemetry.MasterRumblePercent = _masterRumblePercent;
                _telemetry.PacketMode = cfg.RumblePacketMode;
                _telemetry.Transport = cfg.RumbleTransport;
                _telemetry.Ds4ColorR = profile.Ds4LightbarR;
                _telemetry.Ds4ColorG = profile.Ds4LightbarG;
                _telemetry.Ds4ColorB = profile.Ds4LightbarB;
            }
            if (!string.Equals(oldTarget, newTarget, StringComparison.OrdinalIgnoreCase))
            {
                string err;
                SwitchViGEmTarget(newTarget, out err);
            }
            _rumbleWake.Set();
            _turboWake.Set();
        }

        public bool ReassignSerial(uint newSerial)
        {
            _serialNo = newSerial;
            _slotIndex = (int)newSerial;
            lock (_rumbleLock) { _telemetry.SlotIndex = _slotIndex; }
            string kind;
            lock (_cfgLock) { kind = _profile.EmulationTarget; }
            string err;
            return SwitchViGEmTarget(kind, out err);
        }

        public bool Start(out string error)
        {
            error = null;
            if (_reportIdFilter == 1)
            {
                _readHandle = Native.CreateFile(
                    _entry.DevicePath, Native.GENERIC_READ,
                    Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                    IntPtr.Zero, Native.OPEN_EXISTING,
                    Native.FILE_ATTRIBUTE_NORMAL | Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
                if (_readHandle.IsInvalid)
                {
                    error = "Failed to open HID read handle: win32=" + Marshal.GetLastWin32Error();
                    return false;
                }
            }

            _writeHandle = Native.CreateFile(
                _entry.DevicePath, Native.GENERIC_WRITE,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING,
                Native.FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
            if (_writeHandle.IsInvalid)
            {
                error = "Failed to open HID write handle: win32=" + Marshal.GetLastWin32Error();
                Dispose();
                return false;
            }

            string targetKind;
            lock (_cfgLock) { targetKind = _profile.EmulationTarget; }
            if (!SwitchViGEmTarget(targetKind, out error))
            {
                Dispose();
                return false;
            }

            _telemetry.Connected = true;

            byte[] initPkt; byte initS, initW;
            SendHardwareRumble(0, 0, out initS, out initW, out initPkt);

            _rumbleThread = new Thread(RumbleLoop) { IsBackground = true, Name = "RumbleMixer_" + _serialNo, Priority = ThreadPriority.Highest };
            _rumbleThread.Start();

            _turboThread = new Thread(TurboLoop) { IsBackground = true, Name = "TurboLoop_" + _serialNo, Priority = ThreadPriority.AboveNormal };
            _turboThread.Start();

            _desktopThread = new Thread(DesktopLoop) { IsBackground = true, Name = "DesktopMouse_" + _serialNo };
            _desktopThread.Start();

            if (_reportIdFilter == 1)
            {
                _readThread = new Thread(HidReadLoop) { IsBackground = true, Name = "HidRead_" + _serialNo, Priority = ThreadPriority.Highest };
                _readThread.Start();
            }

            return true;
        }

        private bool SwitchViGEmTarget(string kind, out string error)
        {
            error = null;
            lock (_vigemLock)
            {
                if (_vigem != null)
                {
                    _vigem.FeedbackReceived -= OnViGEmFeedback;
                    _vigem.Dispose();
                    _vigem = null;
                }

                IViGEmTarget next = string.Equals(kind, "DualShock4", StringComparison.OrdinalIgnoreCase)
                    ? (IViGEmTarget)new ViGEmDs4Target(_serialNo)
                    : (IViGEmTarget)new ViGEmX360Target(_serialNo);

                if (!next.Connect(out error))
                {
                    next.Dispose();
                    return false;
                }
                next.FeedbackReceived += OnViGEmFeedback;
                _vigem = next;
                int initErr;
                _vigem.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT(), out initErr);
                return true;
            }
        }

        public void ProcessExternalPacket(byte[] buf, int length)
        {
            if (!_stopRequested && length >= 7) HandleInputPacket(buf, length);
        }

        public void RecalibrateCenter()
        {
            _calSampleCount = 0;
            _calSumLX = 0; _calSumLY = 0; _calSumRX = 0; _calSumRY = 0;
            _offLX = 0; _offLY = 0; _offRX = 0; _offRY = 0;
            _recalibrateRequested = true;
            ResetDriftStats();
            Logger.Log("INFO", "Stick center recalibration queued for slot " + _slotIndex);
        }

        public void ResetDriftStats()
        {
            lock (_rumbleLock)
            {
                _idleDriftLeft = 0.0;
                _idleDriftRight = 0.0;
            }
        }

        public long TakePendingButtonPresses()
        {
            return Interlocked.Exchange(ref _pendingButtonPresses, 0);
        }

        public static double ComputeRecommendedDeadzone(double measuredDrift)
        {
            double val = Math.Ceiling((measuredDrift + 0.03 - 1e-9) * 100.0) / 100.0;
            if (val < 0.03) val = 0.03;
            if (val > 0.25) val = 0.25;
            return val;
        }

        public void SilenceMotors()
        {
            lock (_rumbleLock)
            {
                _gameLarge = 0;
                _gameSmall = 0;
                _clickUntilTicks = 0;
                _heldContinuousIntensity = 0;
                _overridePulseRemaining = 0;
            }
            _rumbleWake.Set();
        }

        public void TriggerTestPulse(int intensity, int durationMs)
        {
            lock (_rumbleLock)
            {
                _clickStrong = (byte)Math.Max(0, Math.Min(255, intensity));
                _clickWeak = _clickStrong;
                _clickStartTicks = Stopwatch.GetTimestamp();
                _clickUntilTicks = _clickStartTicks + (long)(durationMs * TicksPerMs);
            }
            _rumbleWake.Set();
        }

        public void TestButtonRumble(ButtonRumbleConfig bc)
        {
            if (bc == null || bc.Mode == "Off") return;
            if (bc.Mode == "Continuous")
            {
                TriggerTestPulse(bc.HoldIntensity, 420);
            }
            else if (bc.Mode == "BlinkAndHold")
            {
                TriggerTestPulse(Math.Max(bc.Intensity, bc.HoldIntensity), Math.Max(bc.DurationMs, 360));
            }
            else
            {
                TriggerTestPulse(bc.Intensity, bc.DurationMs);
            }
        }

        public void RunMacro(MacroDefinition macro)
        {
            _macroRunner.Trigger(macro);
            RaiseHud("Macro Triggered", macro.Name, Theme.AccentBlue);
        }

        public void WakeRumble() { _rumbleWake.Set(); }

        public void CheckHealth(long nowTicks)
        {
            if (_stopRequested) return;
            AppConfig cfg;
            lock (_cfgLock) { cfg = _cfg; }

            if (cfg.StuckRumbleTimeoutSec > 0)
            {
                bool timedOut = false;
                lock (_rumbleLock)
                {
                    if ((_gameLarge > 0 || _gameSmall > 0) &&
                        _lastGameFeedbackTicks > 0 &&
                        (nowTicks - _lastGameFeedbackTicks) > (long)(cfg.StuckRumbleTimeoutSec * TicksPerSec))
                    {
                        _gameLarge = 0;
                        _gameSmall = 0;
                        timedOut = true;
                    }
                }
                if (timedOut)
                {
                    Logger.Log("WARN", "Stuck-rumble watchdog silenced motors after " + cfg.StuckRumbleTimeoutSec + "s timeout.");
                    _rumbleWake.Set();
                }
            }

            if (cfg.IdleTimeoutMinutes > 0 && !_standby)
            {
                double idleSec = (nowTicks - _lastActivityTicks) / TicksPerSec;
                if (idleSec >= cfg.IdleTimeoutMinutes * 60.0)
                {
                    _standby = true;
                    SilenceMotors();
                    lock (_vigemLock)
                    {
                        if (_vigem != null)
                        {
                            int err;
                            _vigem.SubmitXboxState(new ViGEmX360Target.XUSB_REPORT(), out err);
                        }
                    }
                    Logger.Log("INFO", "Controller slot " + _slotIndex + " entered idle standby.");
                }
            }
        }

        public ControllerTelemetry GetTelemetrySnapshot()
        {
            lock (_rumbleLock)
            {
                _telemetry.Standby = _standby;
                lock (_vigemLock) { _telemetry.XInputUserIndex = _vigem != null ? _vigem.LedNumber : -1; }
                _telemetry.GameLarge = _gameLarge;
                _telemetry.GameSmall = _gameSmall;
                _telemetry.OutStrong = _lastOutStrong;
                _telemetry.OutWeak = _lastOutWeak;
                _telemetry.AudioBassLevel = _audioEngine != null ? _audioEngine.CurrentLevel : (byte)0;
                _telemetry.DesktopModeActive = _desktopModeEffective;
                _telemetry.AutoSilenced = _autoSilenced;
                _telemetry.ActiveMacroName = _macroRunner.ActiveMacroName;
                _telemetry.CenterOffsetLX = _offLX;
                _telemetry.CenterOffsetLY = _offLY;
                _telemetry.CenterOffsetRX = _offRX;
                _telemetry.CenterOffsetRY = _offRY;

                _telemetry.PollingRateHz = _pollingHz;
                _telemetry.IdleDriftLeft = _idleDriftLeft;
                _telemetry.IdleDriftRight = _idleDriftRight;
                int count = _latCount;
                var samples = new double[count];
                double sum = 0.0, minL = double.MaxValue, maxL = 0.0;
                for (int i = 0; i < count; i++)
                {
                    int idx = (_latIdx - count + i + _latRing.Length) % _latRing.Length;
                    double v = _latRing[idx];
                    samples[i] = v;
                    sum += v;
                    if (v < minL) minL = v;
                    if (v > maxL) maxL = v;
                }
                _telemetry.RecentLatenciesMs = samples;
                _telemetry.AvgLatencyMs = count > 0 ? (sum / count) : 0.0;
                _telemetry.JitterMs = count > 1 ? (maxL - minL) : 0.0;

                return _telemetry.Clone();
            }
        }

        private void OnViGEmFeedback(byte largeMotor, byte smallMotor, byte ledNumber)
        {
            lock (_rumbleLock)
            {
                _gameLarge = largeMotor;
                _gameSmall = smallMotor;
                _lastGameFeedbackTicks = Stopwatch.GetTimestamp();
            }
            _rumbleWake.Set();
        }

        public static byte ScaleToHardware(byte val, int hwMax)
        {
            if (val == 0) return 0;
            int scaled = (val * hwMax + 127) / 255;
            if (scaled < 1) scaled = 1;
            if (scaled > hwMax) scaled = hwMax;
            return (byte)scaled;
        }

        public static byte[] BuildRumblePacket(byte reportId, int mode, byte hwStrong, byte hwWeak)
        {
            switch (mode)
            {
                case 1:  return new byte[5] { reportId, 0x00, hwStrong, hwWeak, 0x00 };
                case 2:  return new byte[5] { reportId, 0x01, 0x00, hwStrong, hwWeak };
                case 3:  return new byte[5] { reportId, 0x51, 0x00, hwStrong, hwWeak };
                default: return new byte[5] { reportId, 0x00, 0x00, hwStrong, hwWeak };
            }
        }

        private bool SendHardwareRumble(byte strong, byte weak, out byte hwStrong, out byte hwWeak, out byte[] pkt)
        {
            AppConfig cfg;
            lock (_cfgLock) { cfg = _cfg; }

            hwStrong = ScaleToHardware(strong, cfg.HardwareRumbleMax);
            hwWeak = ScaleToHardware(weak, cfg.HardwareRumbleMax);
            pkt = BuildRumblePacket(_reportIdFilter, cfg.RumblePacketMode, hwStrong, hwWeak);

            if (_writeHandle == null || _writeHandle.IsInvalid) return false;

            string transport = cfg.RumbleTransport;
            if (transport == "setoutputreport") return Native.HidD_SetOutputReport(_writeHandle, pkt, pkt.Length);
            if (transport == "writefile") { uint w; return Native.WriteFile(_writeHandle, pkt, (uint)pkt.Length, out w, IntPtr.Zero); }
            if (transport == "both")
            {
                bool okSet = Native.HidD_SetOutputReport(_writeHandle, pkt, pkt.Length);
                uint w;
                bool okWf = Native.WriteFile(_writeHandle, pkt, (uint)pkt.Length, out w, IntPtr.Zero);
                return okSet || okWf;
            }

            if (_outputMode == 0 || _outputMode == 1)
            {
                if (Native.HidD_SetOutputReport(_writeHandle, pkt, pkt.Length)) { _outputMode = 1; return true; }
            }
            if (_outputMode == 0 || _outputMode == 2)
            {
                uint w;
                if (Native.WriteFile(_writeHandle, pkt, (uint)pkt.Length, out w, IntPtr.Zero)) { _outputMode = 2; return true; }
            }
            return false;
        }

        private void RumbleLoop()
        {
            byte lastStrong = 0;
            byte lastWeak = 0;
            long lastSentTicks = 0;

            while (!_stopRequested)
            {
                long now = Stopwatch.GetTimestamp();
                byte outStrong = 0;
                byte outWeak = 0;
                int waitMs = Timeout.Infinite;

                AppConfig cfg;
                ControllerProfile prof;
                bool silenced;
                lock (_cfgLock)
                {
                    cfg = _cfg;
                    prof = _profile;
                    silenced = _autoSilenced;
                }

                byte audioLvl = (!silenced && prof.AudioRumbleEnabled && _audioEngine != null) ? _audioEngine.CurrentLevel : (byte)0;

                lock (_rumbleLock)
                {
                    byte gameStrong = 0;
                    byte gameWeak = 0;
                    if (!silenced && prof.GameRumbleEnabled && (_gameLarge > 0 || _gameSmall > 0))
                    {
                        if (_gameBoostActive)
                        {
                            byte bL = BoostMotor(_gameLarge, prof);
                            byte bS = BoostMotor(_gameSmall, prof);
                            if (prof.GameRumbleMirrorBothMotors) { byte m = Math.Max(bL, bS); gameStrong = m; gameWeak = m; }
                            else { gameStrong = bL; gameWeak = bS; }
                        }
                        else { gameStrong = _gameLarge; gameWeak = _gameSmall; }
                    }

                    byte cStrong = 0;
                    byte cWeak = 0;
                    if (!silenced && _clickUntilTicks > now)
                    {
                        double totalMs = Math.Max(1.0, (_clickUntilTicks - _clickStartTicks) / TicksPerMs);
                        double elapsedMs = Math.Max(0.0, (now - _clickStartTicks) / TicksPerMs);
                        double mul = WaveformEvaluator.Evaluate(prof.ClickWaveform, elapsedMs / totalMs, elapsedMs);
                        cStrong = (byte)Math.Round(_clickStrong * mul);
                        cWeak = (byte)Math.Round(_clickWeak * mul);
                        int remMs = (int)Math.Ceiling((_clickUntilTicks - now) / TicksPerMs);
                        int stepMs = string.Equals(prof.ClickWaveform, "Flat", StringComparison.OrdinalIgnoreCase) ? remMs : Math.Min(16, Math.Max(1, remMs));
                        waitMs = stepMs;
                    }

                    byte hStrong = 0;
                    byte hWeak = 0;
                    if (!silenced && _clickRumbleActive && _heldContinuousIntensity > 0)
                    {
                        double holdElapsed = Math.Max(0.0, (now - _heldStartTicks) / TicksPerMs);
                        double mul = WaveformEvaluator.Evaluate(prof.HoldWaveform, 0.5, holdElapsed);
                        hStrong = (byte)Math.Round(_heldContinuousIntensity * mul);
                        hWeak = hStrong;
                        if (!string.Equals(prof.HoldWaveform, "Flat", StringComparison.OrdinalIgnoreCase))
                        {
                            if (waitMs == Timeout.Infinite || 16 < waitMs) waitMs = 16;
                        }
                    }

                    if (_overridePulseRemaining > 0)
                    {
                        outStrong = _overrideStrong;
                        outWeak = _overrideWeak;
                        _overridePulseRemaining--;
                        waitMs = 55;
                    }
                    else
                    {
                        outStrong = Math.Max(Math.Max(gameStrong, audioLvl), Math.Max(cStrong, hStrong));
                        outWeak = Math.Max(Math.Max(gameWeak, audioLvl), Math.Max(cWeak, hWeak));
                        double master = _masterRumblePercent / 100.0;
                        outStrong = (byte)Math.Round(outStrong * master * (prof.LeftMotorPercent / 100.0));
                        outWeak = (byte)Math.Round(outWeak * master * (prof.RightMotorPercent / 100.0));
                    }
                }

                bool nonZero = (outStrong > 0 || outWeak > 0);
                bool changed = (outStrong != lastStrong || outWeak != lastWeak);
                bool keepAliveDue = nonZero && ((now - lastSentTicks) >= (long)(cfg.RumbleKeepAliveMs * TicksPerMs));

                if (changed || keepAliveDue)
                {
                    byte hwS, hwW;
                    byte[] pkt;
                    if (SendHardwareRumble(outStrong, outWeak, out hwS, out hwW, out pkt))
                    {
                        lock (_rumbleLock) { _lastOutStrong = hwS; _lastOutWeak = hwW; }
                        if (changed && cfg.VerboseRumbleLogging)
                        {
                            Logger.Log("INFO", string.Format("HID rumble -> Strong=0x{0:X2}, Weak=0x{1:X2} (pkt={2})", hwS, hwW, BitConverter.ToString(pkt)));
                        }
                        lastStrong = outStrong;
                        lastWeak = outWeak;
                        lastSentTicks = now;
                    }
                }

                if (nonZero)
                {
                    int ka = cfg.RumbleKeepAliveMs;
                    if (waitMs == Timeout.Infinite || ka < waitMs) waitMs = ka;
                }
                else if (prof.AudioRumbleEnabled && !silenced)
                {
                    if (waitMs == Timeout.Infinite || 25 < waitMs) waitMs = 25;
                }

                _rumbleWake.WaitOne(waitMs);
            }

            byte[] stopPkt; byte stopS, stopW;
            SendHardwareRumble(0, 0, out stopS, out stopW, out stopPkt);
        }

        private static byte BoostMotor(byte raw, ControllerProfile prof)
        {
            if (raw == 0) return 0;
            int scaled = (int)Math.Round(raw * prof.GameRumbleScale);
            if (scaled < prof.GameRumbleFloor) scaled = prof.GameRumbleFloor;
            if (scaled > 255) scaled = 255;
            return (byte)scaled;
        }

        private void TriggerPulse(int intensity, int durationMs)
        {
            if (intensity <= 0 || durationMs <= 0) return;
            lock (_rumbleLock)
            {
                if (!_clickRumbleActive) return;
                long now = Stopwatch.GetTimestamp();
                long until = now + (long)(durationMs * TicksPerMs);
                byte inten = (byte)Math.Max(0, Math.Min(255, intensity));
                if (_clickUntilTicks > now)
                {
                    _clickStrong = Math.Max(_clickStrong, inten);
                    _clickWeak = Math.Max(_clickWeak, inten);
                    if (until > _clickUntilTicks) _clickUntilTicks = until;
                }
                else
                {
                    _clickStrong = inten;
                    _clickWeak = inten;
                    _clickStartTicks = now;
                    _clickUntilTicks = until;
                }
            }
            _rumbleWake.Set();
        }

        private void DesktopLoop()
        {
            bool wasDesktop = false;
            while (!_stopRequested)
            {
                bool active;
                int speed;
                ViGEmX360Target.XUSB_REPORT rep;
                lock (_cfgLock)
                {
                    active = _desktopModeEffective;
                    speed = _profile.DesktopMouseSpeed;
                }

                if (!active || _standby)
                {
                    if (wasDesktop) { _desktopProc.ReleaseAll(false); wasDesktop = false; }
                    if (_dualProc.HasPendingTimers()) SubmitCurrentReport();
                    Thread.Sleep(45);
                    continue;
                }

                wasDesktop = true;
                lock (_inputLock) { rep = _latestBaseReport; }
                int dx, dy;
                _desktopProc.Tick(rep, speed, false, out dx, out dy);
                Thread.Sleep(16);
            }
            _desktopProc.ReleaseAll(false);
        }

        private void TurboLoop()
        {
            while (!_stopRequested)
            {
                ushort heldMask;
                bool active;
                int hz;
                lock (_cfgLock) { active = _turboActive; hz = _profile.TurboRateHz; }
                lock (_inputLock) { heldMask = _turboHeldXusbMask; }

                if (!active || heldMask == 0 || _standby)
                {
                    _turboPhaseOn = true;
                    _turboWake.WaitOne(Timeout.Infinite);
                    continue;
                }

                int halfPeriodMs = Math.Max(15, 500 / Math.Max(2, hz));
                _turboWake.WaitOne(halfPeriodMs);
                if (_stopRequested) break;

                _turboPhaseOn = !_turboPhaseOn;
                SubmitCurrentReport();
            }
        }

        private void SubmitCurrentReport()
        {
            ViGEmX360Target.XUSB_REPORT rep;
            ushort turboMask;
            bool turboOn;
            bool suppressForDesktop;
            ControllerProfile prof;

            lock (_cfgLock)
            {
                prof = _profile;
                turboOn = _turboActive;
                suppressForDesktop = _desktopModeEffective && _profile.SuppressGamepadInDesktopMode;
            }
            lock (_inputLock)
            {
                if (!_hasLatestBaseReport || _standby) return;
                rep = _latestBaseReport;
                turboMask = _turboHeldXusbMask;
            }

            if (suppressForDesktop)
            {
                rep = new ViGEmX360Target.XUSB_REPORT();
            }
            else
            {
                long nowMs = (long)(Stopwatch.GetTimestamp() / TicksPerMs);
                _dualProc.Process(prof, nowMs, ref rep);
                _macroRunner.ApplyOverlay(ref rep);
                if (turboOn && turboMask != 0 && !_turboPhaseOn)
                {
                    rep.wButtons = (ushort)(rep.wButtons & ~turboMask);
                    if ((turboMask & 0x0400) != 0) rep.bLeftTrigger = 0;
                    if ((turboMask & 0x0800) != 0) rep.bRightTrigger = 0;
                }
            }

            int err;
            long t0 = Stopwatch.GetTimestamp();
            bool ok = false;
            lock (_vigemLock)
            {
                if (_vigem != null)
                {
                    ok = _vigem.SubmitXboxState(rep, out err);
                    if (ok) _consecutiveSubmitErrors = 0;
                    else if (err != 259)
                    {
                        _consecutiveSubmitErrors++;
                        if (_consecutiveSubmitErrors >= 10)
                        {
                            Logger.Log("WARN", "ViGEm Submit failed 10 times; triggering reconnect.");
                            _stopRequested = true;
                        }
                    }
                }
            }
            if (ok)
            {
                double latMs = (Stopwatch.GetTimestamp() - t0) / TicksPerMs;
                lock (_rumbleLock)
                {
                    _latRing[_latIdx] = latMs;
                    _latIdx = (_latIdx + 1) % _latRing.Length;
                    if (_latCount < _latRing.Length) _latCount++;
                }
            }
        }

        private ushort _prevRawMask;
        private ushort _prevClickXusbMask;
        private byte _prevHeldContinuous;
        private bool _prevComboClick, _prevComboDesktop, _prevComboBoost, _prevComboTurbo, _prevComboSwap, _prevComboUp, _prevComboDown;
        private readonly Dictionary<string, bool> _prevMacroHeld = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private bool _leftStickArmed = true;
        private bool _rightStickArmed = true;
        private ViGEmX360Target.XUSB_REPORT _prevSubmittedBase;
        private bool _hasPrevSubmittedBase;

        private void HidReadLoop()
        {
            byte[] buf = new byte[8];
            IntPtr readBufPtr = Marshal.AllocHGlobal(8);
            IntPtr ovPtr = Marshal.AllocHGlobal(32);
            using (var evt = new ManualResetEvent(false))
            {
                try
                {
                    while (!_stopRequested)
                    {
                        for (int i = 0; i < 32; i++) Marshal.WriteByte(ovPtr, i, 0);
                        int eventOffset = IntPtr.Size == 8 ? 24 : 16;
                        Marshal.WriteIntPtr(ovPtr, eventOffset, evt.SafeWaitHandle.DangerousGetHandle());
                        evt.Reset();

                        uint readBytes = 0;
                        bool ok = Native.ReadFile(_readHandle, readBufPtr, 8, out readBytes, ovPtr);
                        if (!ok)
                        {
                            int err = Marshal.GetLastWin32Error();
                            if (err != Native.ERROR_IO_PENDING)
                            {
                                if (!_stopRequested && err != Native.ERROR_OPERATION_ABORTED)
                                    Logger.Log("WARN", "HID ReadFile failed (win32=" + err + "), device disconnected.");
                                break;
                            }
                            if (!Native.GetOverlappedResult(_readHandle, ovPtr, out readBytes, true))
                            {
                                err = Marshal.GetLastWin32Error();
                                if (!_stopRequested && err != Native.ERROR_OPERATION_ABORTED)
                                    Logger.Log("WARN", "HID GetOverlappedResult failed (win32=" + err + "), device disconnected.");
                                break;
                            }
                        }

                        if (_stopRequested) break;
                        if (readBytes < 7) continue;
                        int copyLen = (int)Math.Min(8, readBytes);
                        Marshal.Copy(readBufPtr, buf, 0, copyLen);

                        if (buf[0] == 2 && _reportIdFilter == 1 && _twinPortPacketForwarder != null)
                        {
                            if (!_twinPort2Spawned)
                            {
                                _twinPort2Spawned = true;
                                Logger.Log("INFO", "Twin USB Port 2 packet detected (ReportID=2).");
                            }
                            byte[] copy = new byte[copyLen];
                            Buffer.BlockCopy(buf, 0, copy, 0, copyLen);
                            _twinPortPacketForwarder(copy);
                            continue;
                        }

                        if (buf[0] != _reportIdFilter) continue;
                        HandleInputPacket(buf, copyLen);
                    }
                }
                catch (Exception ex)
                {
                    if (!_stopRequested) Logger.Log("WARN", "HidReadLoop exception: " + ex.Message);
                }
                finally
                {
                    Marshal.FreeHGlobal(readBufPtr);
                    Marshal.FreeHGlobal(ovPtr);
                }
            }

            if (!_stopRequested)
            {
                Action<ControllerSession> cb = Disconnected;
                if (cb != null) cb(this);
            }
        }

        private void HandleInputPacket(byte[] pkt, int len)
        {
            long nowTicks = Stopwatch.GetTimestamp();
            if (_lastPacketTicks > 0)
            {
                double dtMs = (nowTicks - _lastPacketTicks) / TicksPerMs;
                if (dtMs > 0.2 && dtMs < 500.0)
                {
                    double instHz = 1000.0 / dtMs;
                    _pollingHz = _pollingHz <= 1.0 ? instHz : (_pollingHz * 0.85 + instHz * 0.15);
                }
            }
            _lastPacketTicks = nowTicks;

            AppConfig cfg;
            ControllerProfile prof;
            lock (_cfgLock) { cfg = _cfg; prof = _profile; }

            byte rawRX = pkt[1], rawRY = pkt[2], rawLX = pkt[3], rawLY = pkt[4];

            if ((prof.LeftStick.AutoCalibrateCenter || prof.RightStick.AutoCalibrateCenter || _recalibrateRequested) && _calSampleCount < 8)
            {
                int dLX = rawLX - 128, dLY = rawLY - 128, dRX = rawRX - 128, dRY = rawRY - 128;
                if (Math.Abs(dLX) <= 24 && Math.Abs(dLY) <= 24 && Math.Abs(dRX) <= 24 && Math.Abs(dRY) <= 24)
                {
                    _calSumLX += dLX; _calSumLY += dLY; _calSumRX += dRX; _calSumRY += dRY;
                    _calSampleCount++;
                    if (_calSampleCount == 8)
                    {
                        _offLX = prof.LeftStick.AutoCalibrateCenter ? (_calSumLX / 8) : 0;
                        _offLY = prof.LeftStick.AutoCalibrateCenter ? (_calSumLY / 8) : 0;
                        _offRX = prof.RightStick.AutoCalibrateCenter ? (_calSumRX / 8) : 0;
                        _offRY = prof.RightStick.AutoCalibrateCenter ? (_calSumRY / 8) : 0;
                        _recalibrateRequested = false;
                        Logger.Log("INFO", string.Format("Stick center calibrated (slot {0}): L=({1},{2}) R=({3},{4})", _slotIndex, _offLX, _offLY, _offRX, _offRY));
                    }
                }
            }

            if (_calSampleCount >= 8)
            {
                double rawLMag = Math.Sqrt(Math.Pow((rawLX - 128 - _offLX) / 128.0, 2) + Math.Pow((rawLY - 128 - _offLY) / 128.0, 2));
                double rawRMag = Math.Sqrt(Math.Pow((rawRX - 128 - _offRX) / 128.0, 2) + Math.Pow((rawRY - 128 - _offRY) / 128.0, 2));
                lock (_rumbleLock)
                {
                    if (rawLMag < 0.25 && rawLMag > _idleDriftLeft) _idleDriftLeft = rawLMag;
                    if (rawRMag < 0.25 && rawRMag > _idleDriftRight) _idleDriftRight = rawRMag;
                }
            }

            ushort rawMask = (ushort)(((pkt[5] >> 4) & 0x0F) | (pkt[6] << 4));
            if (rawMask != _prevRawMask)
            {
                ushort newlyPressed = (ushort)(rawMask & ~_prevRawMask);
                if (newlyPressed != 0)
                {
                    int pressedBits = 0;
                    for (int b = 0; b < 16; b++) { if ((newlyPressed & (1 << b)) != 0) pressedBits++; }
                    Interlocked.Add(ref _pendingButtonPresses, pressedBits);
                    Action<ushort> obs = RawButtonsObserved;
                    if (obs != null) obs(newlyPressed);
                }
                _prevRawMask = rawMask;
            }

            bool aimDampActive;
            ViGEmX360Target.XUSB_REPORT report = TranslateReport(pkt, rawMask, cfg, prof, out aimDampActive);

            Action<ushort, byte, byte> logObs = LogicalInputObserved;
            if (logObs != null) logObs(report.wButtons, report.bLeftTrigger, report.bRightTrigger);

            bool shiftFired; string shiftAction;
            ushort shiftSuppress = _shiftProc.Process(prof, report.wButtons, false, out shiftFired, out shiftAction);
            if (shiftFired) RaiseHud("Shift Shortcut", shiftAction, Theme.AccentBlue);
            report.wButtons = (ushort)(report.wButtons & ~shiftSuppress);

            if (prof.MacrosEnabled && prof.Macros != null)
            {
                for (int i = 0; i < prof.Macros.Count; i++)
                {
                    MacroDefinition m = prof.Macros[i];
                    if (m == null || !m.Enabled || string.IsNullOrEmpty(m.TriggerChord)) continue;
                    bool held = MacroRunner.MatchesChord(m.TriggerChord, report.wButtons, report.bLeftTrigger, report.bRightTrigger);
                    bool prevHeld;
                    _prevMacroHeld.TryGetValue(m.Name, out prevHeld);
                    if (held && !prevHeld) RunMacro(m);
                    _prevMacroHeld[m.Name] = held;
                }
            }

            bool changed = !_hasPrevSubmittedBase || !ReportsEqual(ref _prevSubmittedBase, ref report);
            if (changed)
            {
                _lastActivityTicks = nowTicks;
                if (_standby) { _standby = false; Logger.Log("INFO", "Controller slot " + _slotIndex + " woke from idle standby."); }
            }

            ushort turboConfigMask = BuildTurboButtonMask(prof.TurboButtons);
            ushort heldButtonsWithMarkers = report.wButtons;
            if (report.bLeftTrigger > 0) heldButtonsWithMarkers |= 0x0400;
            if (report.bRightTrigger > 0) heldButtonsWithMarkers |= 0x0800;
            ushort heldTurbo = (ushort)(heldButtonsWithMarkers & turboConfigMask);

            lock (_inputLock)
            {
                _latestBaseReport = report;
                _hasLatestBaseReport = true;
                bool turboStart = (_turboHeldXusbMask == 0 && heldTurbo != 0);
                _turboHeldXusbMask = heldTurbo;
                if (turboStart && _turboActive) _turboWake.Set();
            }

            if (changed || prof.DualActionsEnabled)
            {
                _prevSubmittedBase = report;
                _hasPrevSubmittedBase = true;
                SubmitCurrentReport();
            }

            lock (_rumbleLock)
            {
                _telemetry.RawButtonsMask = rawMask;
                _telemetry.XusbButtons = report.wButtons;
                _telemetry.LeftTrigger = report.bLeftTrigger;
                _telemetry.RightTrigger = report.bRightTrigger;
                _telemetry.LX = report.sThumbLX;
                _telemetry.LY = report.sThumbLY;
                _telemetry.RX = report.sThumbRX;
                _telemetry.RY = report.sThumbRY;
                _telemetry.RawLX = rawLX;
                _telemetry.RawLY = rawLY;
                _telemetry.RawRX = rawRX;
                _telemetry.RawRY = rawRY;
                _telemetry.AimDampenerActive = aimDampActive;
            }

            // Live Chords
            bool chordHandled = false;
            if (prof.ChordsEnabled)
            {
                bool back = (report.wButtons & 0x0020) != 0;
                bool start = (report.wButtons & 0x0010) != 0;
                bool l3 = (report.wButtons & 0x0040) != 0;
                bool r3 = (report.wButtons & 0x0080) != 0;
                bool dUp = (report.wButtons & 0x0001) != 0;
                bool dDown = (report.wButtons & 0x0002) != 0;
                bool dLR = (report.wButtons & (0x0004 | 0x0008)) != 0;

                bool cClick = back && start && l3;
                bool cDesktop = back && start && r3;
                bool cSwap = back && start && dLR;
                bool cBoost = back && r3 && !start;
                bool cTurbo = back && l3 && !start;
                bool cUp = back && dUp && !start;
                bool cDown = back && dDown && !start;

                if (cClick && !_prevComboClick)
                {
                    _clickRumbleActive = !_clickRumbleActive;
                    lock (_cfgLock) { _profile.ClickRumbleEnabled = _clickRumbleActive; }
                    lock (_rumbleLock) { _telemetry.ClickRumbleActive = _clickRumbleActive; }
                    TriggerOverridePulse(255, _clickRumbleActive ? 3 : 1);
                    AudioCueHelper.PlayToggle(cfg.AudioCuesEnabled, _clickRumbleActive);
                    RaiseHud("Button Vibration", _clickRumbleActive ? "Enabled" : "Disabled", _clickRumbleActive ? Theme.AccentGreen : Theme.AccentAmber);
                    chordHandled = true;
                }
                else if (cDesktop && !_prevComboDesktop)
                {
                    _desktopModeManual = !_desktopModeManual;
                    lock (_cfgLock)
                    {
                        _profile.DesktopMouseEnabled = _desktopModeManual;
                        _desktopModeEffective = _desktopModeManual || (_profile.DesktopAutoOnApps && DesktopMouseProcessor.IsDesktopForeground(_foregroundProc));
                    }
                    lock (_rumbleLock) { _telemetry.DesktopModeActive = _desktopModeEffective; }
                    TriggerOverridePulse(200, _desktopModeEffective ? 2 : 1);
                    AudioCueHelper.PlayToggle(cfg.AudioCuesEnabled, _desktopModeEffective);
                    RaiseHud("Desktop Mouse Mode", _desktopModeEffective ? "Active (LS=Cursor, A=Click)" : "Disabled", _desktopModeEffective ? Theme.AccentBlue : Theme.TextMuted);
                    chordHandled = true;
                }
                else if (cSwap && !_prevComboSwap)
                {
                    Action sw = SwapPlayersRequested;
                    if (sw != null) sw();
                    chordHandled = true;
                }
                else if (cBoost && !_prevComboBoost)
                {
                    _gameBoostActive = !_gameBoostActive;
                    lock (_rumbleLock) { _telemetry.GameBoostActive = _gameBoostActive; }
                    TriggerOverridePulse(255, _gameBoostActive ? 2 : 1);
                    AudioCueHelper.PlayToggle(cfg.AudioCuesEnabled, _gameBoostActive);
                    RaiseHud("Game Rumble Mode", _gameBoostActive ? "Max Intensity Boost" : "Standard 1:1", Theme.AccentBlue);
                    chordHandled = true;
                }
                else if (cTurbo && !_prevComboTurbo)
                {
                    _turboActive = !_turboActive;
                    lock (_cfgLock) { _profile.TurboEnabled = _turboActive; }
                    lock (_rumbleLock) { _telemetry.TurboActive = _turboActive; }
                    _turboWake.Set();
                    TriggerOverridePulse(220, _turboActive ? 2 : 1);
                    AudioCueHelper.PlayToggle(cfg.AudioCuesEnabled, _turboActive);
                    RaiseHud("Turbo Rapid-Fire", _turboActive ? ("Enabled (" + prof.TurboRateHz + " Hz)") : "Disabled", _turboActive ? Theme.AccentGreen : Theme.TextMuted);
                    chordHandled = true;
                }
                else if (cUp && !_prevComboUp)
                {
                    _masterRumblePercent = Math.Min(100, _masterRumblePercent + 10);
                    lock (_cfgLock) { _profile.MasterRumblePercent = _masterRumblePercent; }
                    lock (_rumbleLock) { _telemetry.MasterRumblePercent = _masterRumblePercent; }
                    TriggerOverridePulse((byte)(255 * _masterRumblePercent / 100), 1);
                    RaiseHud("Master Rumble", _masterRumblePercent + "%", Theme.AccentBlue);
                    chordHandled = true;
                }
                else if (cDown && !_prevComboDown)
                {
                    _masterRumblePercent = Math.Max(0, _masterRumblePercent - 10);
                    lock (_cfgLock) { _profile.MasterRumblePercent = _masterRumblePercent; }
                    lock (_rumbleLock) { _telemetry.MasterRumblePercent = _masterRumblePercent; }
                    TriggerOverridePulse((byte)Math.Max(60, 255 * _masterRumblePercent / 100), 1);
                    RaiseHud("Master Rumble", _masterRumblePercent + "%", Theme.AccentBlue);
                    chordHandled = true;
                }

                _prevComboClick = cClick;
                _prevComboDesktop = cDesktop;
                _prevComboSwap = cSwap;
                _prevComboBoost = cBoost;
                _prevComboTurbo = cTurbo;
                _prevComboUp = cUp;
                _prevComboDown = cDown;
            }

            if (chordHandled) return;

            // Per-button Blink / Continuous / BlinkAndHold evaluation
            ushort curMask = (ushort)(report.wButtons & 0xF3FF);
            if (report.bLeftTrigger > 0) curMask |= 0x0400;
            if (report.bRightTrigger > 0) curMask |= 0x0800;

            int blinkInten, blinkDur, holdInten;
            EvaluatePerButtonRumble(prof.PerButtonRumble, curMask, _prevClickXusbMask, out blinkInten, out blinkDur, out holdInten);
            _prevClickXusbMask = curMask;

            if (blinkInten > 0 && blinkDur > 0)
            {
                TriggerPulse(blinkInten, blinkDur);
            }

            byte newHeld = (byte)Math.Max(0, Math.Min(255, holdInten));
            if (newHeld != _prevHeldContinuous)
            {
                _prevHeldContinuous = newHeld;
                lock (_rumbleLock)
                {
                    _heldContinuousIntensity = newHeld;
                    if (newHeld > 0) _heldStartTicks = nowTicks;
                }
                _rumbleWake.Set();
            }

            // Stick throw action rumble
            if (prof.StickActions.Enabled)
            {
                double lMag = Math.Sqrt(Math.Pow(report.sThumbLX / 32768.0, 2) + Math.Pow(report.sThumbLY / 32768.0, 2));
                if (_leftStickArmed && lMag >= prof.StickActions.Threshold)
                {
                    _leftStickArmed = false;
                    TriggerPulse(prof.StickActions.Intensity, prof.StickActions.DurationMs);
                }
                else if (!_leftStickArmed && lMag < prof.StickActions.ResetThreshold) _leftStickArmed = true;

                double rMag = Math.Sqrt(Math.Pow(report.sThumbRX / 32768.0, 2) + Math.Pow(report.sThumbRY / 32768.0, 2));
                if (_rightStickArmed && rMag >= prof.StickActions.Threshold)
                {
                    _rightStickArmed = false;
                    TriggerPulse(prof.StickActions.Intensity, prof.StickActions.DurationMs);
                }
                else if (!_rightStickArmed && rMag < prof.StickActions.ResetThreshold) _rightStickArmed = true;
            }
        }

        public static void EvaluatePerButtonRumble(PerButtonRumbleMap map, ushort curMask, ushort prevMask, out int blinkInten, out int blinkDur, out int holdInten)
        {
            blinkInten = 0;
            blinkDur = 0;
            holdInten = 0;
            if (map == null) return;

            for (int i = 0; i < PerButtonRumbleMap.AllNames.Length; i++)
            {
                string name = PerButtonRumbleMap.AllNames[i];
                ushort bit = ButtonNameToTrackingBit(name);
                bool isDown = (curMask & bit) != 0;
                if (!isDown) continue;

                bool wasDown = (prevMask & bit) != 0;
                bool rising = !wasDown;

                ButtonRumbleConfig bc = map.Get(name);
                if (bc == null || bc.Mode == "Off") continue;

                if (rising && (bc.Mode == "Blink" || bc.Mode == "BlinkAndHold"))
                {
                    if (bc.Intensity > blinkInten) blinkInten = bc.Intensity;
                    if (bc.DurationMs > blinkDur) blinkDur = bc.DurationMs;
                }
                if (bc.Mode == "Continuous" || bc.Mode == "BlinkAndHold")
                {
                    if (bc.HoldIntensity > holdInten) holdInten = bc.HoldIntensity;
                }
            }
        }

        private static ushort ButtonNameToTrackingBit(string name)
        {
            if (name == "A") return 0x1000;
            if (name == "B") return 0x2000;
            if (name == "X") return 0x4000;
            if (name == "Y") return 0x8000;
            if (name == "LB") return 0x0100;
            if (name == "RB") return 0x0200;
            if (name == "LT") return 0x0400;
            if (name == "RT") return 0x0800;
            if (name == "DPAD") return 0x000F;
            if (name == "Back") return 0x0020;
            if (name == "Start") return 0x0010;
            if (name == "L3") return 0x0040;
            if (name == "R3") return 0x0080;
            return 0;
        }

        private void TriggerOverridePulse(byte strength, int count)
        {
            lock (_rumbleLock)
            {
                _overrideStrong = strength;
                _overrideWeak = strength;
                _overridePulseRemaining = count;
            }
            _rumbleWake.Set();
        }

        private void RaiseHud(string title, string sub, Color accent)
        {
            Action<string, string, Color> cb = HudMessageRequested;
            if (cb != null) cb(title, sub, accent);
        }

        private static ushort BuildTurboButtonMask(List<string> names)
        {
            if (names == null) return 0;
            ushort mask = 0;
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i];
                if (n == "A") mask |= 0x1000;
                else if (n == "B") mask |= 0x2000;
                else if (n == "X") mask |= 0x4000;
                else if (n == "Y") mask |= 0x8000;
                else if (n == "LB") mask |= 0x0100;
                else if (n == "RB") mask |= 0x0200;
                else if (n == "LT") mask |= 0x0400;
                else if (n == "RT") mask |= 0x0800;
            }
            return mask;
        }

        public static ViGEmX360Target.XUSB_REPORT TranslateReportForTest(byte[] pkt, AppConfig cfg, ControllerProfile prof)
        {
            ushort rawMask = (ushort)(((pkt[5] >> 4) & 0x0F) | (pkt[6] << 4));
            bool dummy;
            return TranslatePacket(pkt, rawMask, 0, 0, 0, 0, cfg, prof, out dummy);
        }

        private ViGEmX360Target.XUSB_REPORT TranslateReport(byte[] pkt, ushort rawMask, AppConfig cfg, ControllerProfile prof, out bool aimDampActive)
        {
            return TranslatePacket(pkt, rawMask, _offLX, _offLY, _offRX, _offRY, cfg, prof, out aimDampActive);
        }

        public static ViGEmX360Target.XUSB_REPORT TranslatePacket(byte[] pkt, ushort rawMask, int offLX, int offLY, int offRX, int offRY, AppConfig cfg, ControllerProfile prof, out bool aimDampActive)
        {
            ushort buttons = 0;
            int hat = pkt[5] & 0x0F;
            switch (hat)
            {
                case 0: buttons |= 0x0001; break;
                case 1: buttons |= 0x0001 | 0x0008; break;
                case 2: buttons |= 0x0008; break;
                case 3: buttons |= 0x0002 | 0x0008; break;
                case 4: buttons |= 0x0002; break;
                case 5: buttons |= 0x0002 | 0x0004; break;
                case 6: buttons |= 0x0004; break;
                case 7: buttons |= 0x0001 | 0x0004; break;
            }

            ButtonMappingConfig map = cfg.Mapping;
            if (IsBitSet(rawMask, map.Y)) buttons |= 0x8000;
            if (IsBitSet(rawMask, map.B)) buttons |= 0x2000;
            if (IsBitSet(rawMask, map.A)) buttons |= 0x1000;
            if (IsBitSet(rawMask, map.X)) buttons |= 0x4000;
            if (IsBitSet(rawMask, map.LB)) buttons |= 0x0100;
            if (IsBitSet(rawMask, map.RB)) buttons |= 0x0200;
            byte lt = (byte)(IsBitSet(rawMask, map.LT) ? 255 : 0);
            byte rt = (byte)(IsBitSet(rawMask, map.RT) ? 255 : 0);
            if (IsBitSet(rawMask, map.Back)) buttons |= 0x0020;
            if (IsBitSet(rawMask, map.Start)) buttons |= 0x0010;
            if (IsBitSet(rawMask, map.L3)) buttons |= 0x0040;
            if (IsBitSet(rawMask, map.R3)) buttons |= 0x0080;

            aimDampActive = false;
            StickTuningConfig rightCfg = prof.RightStick;
            if (prof.AimDampenerEnabled)
            {
                bool aimHeld = (prof.AimTrigger == "LT" && lt > 0)
                    || (prof.AimTrigger == "RT" && rt > 0)
                    || (prof.AimTrigger == "LB" && (buttons & 0x0100) != 0);
                if (aimHeld)
                {
                    aimDampActive = true;
                    rightCfg = prof.RightStick.Clone();
                    rightCfg.Sensitivity = Math.Max(0.15, rightCfg.Sensitivity * prof.AimSensitivityScale);
                    rightCfg.CurveExponent = Math.Min(3.0, rightCfg.CurveExponent + prof.AimCurveBoost);
                }
            }

            short lx, ly, rx, ry;
            StickMath.ProcessStick(pkt[3], pkt[4], offLX, offLY, prof.LeftStick, out lx, out ly);
            StickMath.ProcessStick(pkt[1], pkt[2], offRX, offRY, rightCfg, out rx, out ry);

            // Gyro / Fine-Aim Inner-Zone Assist
            if (prof.GyroAssistEnabled)
            {
                ApplyGyroInnerAssist(prof.GyroAssistInnerZone, prof.GyroAssistScale, ref rx, ref ry);
            }

            var rawXusb = new ViGEmX360Target.XUSB_REPORT
            {
                wButtons = buttons,
                bLeftTrigger = lt,
                bRightTrigger = rt,
                sThumbLX = lx,
                sThumbLY = ly,
                sThumbRX = rx,
                sThumbRY = ry
            };

            if (prof.AutoSprintEnabled)
            {
                double lMag = Math.Sqrt(Math.Pow(lx / 32768.0, 2) + Math.Pow(ly / 32768.0, 2));
                if (lMag >= prof.AutoSprintThreshold)
                {
                    RemapProcessor.SetButtonActive(ref rawXusb, string.IsNullOrEmpty(prof.AutoSprintButton) ? "L3" : prof.AutoSprintButton);
                }
            }

            return RemapProcessor.Apply(rawXusb, prof.Remap);
        }

        public static void ApplyGyroInnerAssist(double innerZone, double scale, ref short rx, ref short ry)
        {
            double nx = rx / 32768.0;
            double ny = ry / 32768.0;
            double mag = Math.Sqrt(nx * nx + ny * ny);
            if (mag > 1e-6 && mag < innerZone)
            {
                rx = (short)Math.Round(rx * scale);
                ry = (short)Math.Round(ry * scale);
            }
        }

        private static bool IsBitSet(ushort mask, int bitIdx)
        {
            return bitIdx >= 0 && bitIdx < 16 && ((mask & (1 << bitIdx)) != 0);
        }

        private static bool ReportsEqual(ref ViGEmX360Target.XUSB_REPORT a, ref ViGEmX360Target.XUSB_REPORT b)
        {
            return a.wButtons == b.wButtons && a.bLeftTrigger == b.bLeftTrigger && a.bRightTrigger == b.bRightTrigger
                && a.sThumbLX == b.sThumbLX && a.sThumbLY == b.sThumbLY && a.sThumbRX == b.sThumbRX && a.sThumbRY == b.sThumbRY;
        }

        public static bool TestHardwareRumble(string hidPath, AppConfig cfg)
        {
            using (SafeFileHandle wh = Native.CreateFile(hidPath, Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_ATTRIBUTE_NORMAL, IntPtr.Zero))
            {
                if (wh.IsInvalid)
                {
                    Logger.Log("ERROR", "TestRumble CreateFile failed: win32=" + Marshal.GetLastWin32Error());
                    return false;
                }
                byte hwMax = (byte)cfg.HardwareRumbleMax;
                byte[] on = BuildRumblePacket(1, cfg.RumblePacketMode, hwMax, hwMax);
                byte[] off = BuildRumblePacket(1, cfg.RumblePacketMode, 0, 0);

                bool okSet = Native.HidD_SetOutputReport(wh, on, on.Length);
                int errSet = okSet ? 0 : Marshal.GetLastWin32Error();
                Logger.Log("INFO", string.Format("TestRumble HidD_SetOutputReport({0}) -> ok={1} err={2}", BitConverter.ToString(on), okSet, errSet));
                if (okSet) { Thread.Sleep(450); Native.HidD_SetOutputReport(wh, off, off.Length); }

                Thread.Sleep(200);
                uint written;
                bool okWf = Native.WriteFile(wh, on, (uint)on.Length, out written, IntPtr.Zero);
                int errWf = okWf ? 0 : Marshal.GetLastWin32Error();
                Logger.Log("INFO", string.Format("TestRumble WriteFile({0}) -> ok={1} written={2} err={3}", BitConverter.ToString(on), okWf, written, errWf));
                if (okWf) { Thread.Sleep(450); uint wOff; Native.WriteFile(wh, off, (uint)off.Length, out wOff, IntPtr.Zero); }
                return okSet || okWf;
            }
        }

        public static bool ProbeHardwareRumbleMode(string hidPath, int mode, int hwMax, int durationMs)
        {
            using (SafeFileHandle wh = Native.CreateFile(hidPath, Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_ATTRIBUTE_NORMAL, IntPtr.Zero))
            {
                if (wh.IsInvalid) return false;
                byte[] on = BuildRumblePacket(1, mode, (byte)hwMax, (byte)hwMax);
                byte[] off = BuildRumblePacket(1, mode, 0, 0);
                bool okSet = Native.HidD_SetOutputReport(wh, on, on.Length);
                uint wOn;
                bool okWf = Native.WriteFile(wh, on, (uint)on.Length, out wOn, IntPtr.Zero);
                Logger.Log("INFO", string.Format("ProbeMode {0} ON ({1}): SetOutputReport={2} WriteFile={3}", mode, BitConverter.ToString(on), okSet, okWf));
                Thread.Sleep(durationMs);
                Native.HidD_SetOutputReport(wh, off, off.Length);
                uint wOff;
                Native.WriteFile(wh, off, (uint)off.Length, out wOff, IntPtr.Zero);
                return okSet || okWf;
            }
        }

        public static bool ProbeHardwareRumbleAll(string hidPath, AppConfig cfg)
        {
            bool anyOk = false;
            for (int mode = 0; mode <= 3; mode++)
            {
                if (ProbeHardwareRumbleMode(hidPath, mode, cfg.HardwareRumbleMax, 800)) anyOk = true;
                Thread.Sleep(650);
            }
            return anyOk;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _stopRequested = true;

            try { if (_readHandle != null && !_readHandle.IsInvalid) Native.CancelIoEx(_readHandle, IntPtr.Zero); } catch { }
            try { _rumbleWake.Set(); } catch { }
            try { _turboWake.Set(); } catch { }

            if (_readThread != null && _readThread.IsAlive && Thread.CurrentThread != _readThread) _readThread.Join(500);
            if (_rumbleThread != null && _rumbleThread.IsAlive && Thread.CurrentThread != _rumbleThread) _rumbleThread.Join(500);
            if (_turboThread != null && _turboThread.IsAlive && Thread.CurrentThread != _turboThread) _turboThread.Join(500);
            if (_desktopThread != null && _desktopThread.IsAlive && Thread.CurrentThread != _desktopThread) _desktopThread.Join(300);

            _macroRunner.Dispose();
            _desktopProc.ReleaseAll(false);

            byte[] stopPkt; byte stopS, stopW;
            SendHardwareRumble(0, 0, out stopS, out stopW, out stopPkt);

            lock (_vigemLock) { if (_vigem != null) { _vigem.Dispose(); _vigem = null; } }
            if (_readHandle != null) { _readHandle.Dispose(); _readHandle = null; }
            if (_writeHandle != null) { _writeHandle.Dispose(); _writeHandle = null; }
            _rumbleWake.Dispose();
            _turboWake.Dispose();
        }
    }

    public sealed class ControllerEngine : IDisposable
    {
        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly object _lock = new object();

        private AppConfig _config;
        private string _activeProfileName = "Default";
        private string _foregroundProc = string.Empty;
        private string _hidHideStatus = "Unknown";

        private readonly AudioRumbleEngine _audioEngine = new AudioRumbleEngine();
        private readonly Dictionary<string, ControllerSession> _sessions = new Dictionary<string, ControllerSession>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _checkedNonGameExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private FileSystemWatcher _watcher;
        private long _suppressReloadUntilTicks;
        private long _pendingReloadTicks;
        private long _lastStatsTicks = Stopwatch.GetTimestamp();
        private double _playSecAccum;
        private bool _statsDirty;
        private System.Threading.Timer _bgTimer;
        private volatile bool _disposed;

        public event Action StateChanged;
        public event Action<ushort> RawButtonsObserved;
        public event Action<ushort, byte, byte> LogicalInputObserved;
        public event Action<string, string, Color> HudNotification;

        public string BaseDir { get { return _baseDir; } }
        public string ConfigPath { get { return _configPath; } }

        public ControllerEngine(string baseDir, AppConfig initialConfig)
        {
            _baseDir = baseDir;
            _configPath = Path.Combine(baseDir, "config.json");
            _config = initialConfig.Clone();
            _activeProfileName = _config.PinnedProfileName;
            _audioEngine.LevelChanged += delegate(byte lvl)
            {
                if (lvl > 0)
                {
                    lock (_lock)
                    {
                        foreach (KeyValuePair<string, ControllerSession> kv in _sessions) kv.Value.WakeRumble();
                    }
                }
            };
        }

        public void Start()
        {
            SetupFileWatcher();
            _hidHideStatus = HidHideHelper.GetStatusText(_config.HidHideEnabled);
            SyncAudioEngine();
            ReconcileAll();
            _bgTimer = new System.Threading.Timer(BackgroundTick, null, 500, 500);
        }

        public AppConfig GetConfigSnapshot() { lock (_lock) { return _config.Clone(); } }

        public ControllerProfile GetActiveProfileSnapshot()
        {
            lock (_lock)
            {
                ControllerProfile p = _config.FindProfile(_activeProfileName);
                if (p == null) p = _config.FindProfile("Default");
                return p.Clone();
            }
        }

        public string GetActiveProfileName() { lock (_lock) { return _activeProfileName; } }
        public string GetForegroundProcess() { lock (_lock) { return _foregroundProc; } }
        public string GetHidHideStatus() { lock (_lock) { return _hidHideStatus; } }
        public string GetAudioStatus() { return _audioEngine.StatusText; }
        public byte GetAudioBassLevel() { return _audioEngine.CurrentLevel; }

        public List<ControllerTelemetry> GetTelemetrySnapshots()
        {
            var list = new List<ControllerTelemetry>();
            lock (_lock)
            {
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions) list.Add(kv.Value.GetTelemetrySnapshot());
            }
            list.Sort(delegate(ControllerTelemetry a, ControllerTelemetry b) { return a.SlotIndex.CompareTo(b.SlotIndex); });
            return list;
        }

        public void ApplyConfigAndSave(AppConfig newConfig, bool saveToDisk)
        {
            bool hidHideChanged;
            lock (_lock)
            {
                hidHideChanged = (_config.HidHideEnabled != newConfig.HidHideEnabled);
                _config = newConfig.Clone();
                _config.EnsureDefaults();
                _activeProfileName = _config.AutoSwitchProfiles ? ResolveProfileForProcess(_config, _foregroundProc) : _config.PinnedProfileName;

                if (saveToDisk)
                {
                    _suppressReloadUntilTicks = Stopwatch.GetTimestamp() + (long)(0.8 * Stopwatch.Frequency);
                    _config.Save(_configPath);
                    BackupManager.CreateRollingBackup(_baseDir, _configPath, 10);
                }

                PushConfigToSessionsLocked();
            }

            SyncAudioEngine();
            if (hidHideChanged) SyncHidHide();
            ReconcileAll();
            NotifyStateChanged();
        }

        public void ReloadConfigFromDisk()
        {
            try
            {
                AppConfig loaded = AppConfig.Load(_configPath);
                ApplyConfigAndSave(loaded, false);
                Logger.Log("INFO", "config.json hot-reloaded.");
            }
            catch (Exception ex)
            {
                Logger.Log("WARN", "Hot-reload failed: " + ex.Message);
            }
        }

        public void RecalibrateAll()
        {
            lock (_lock) { foreach (KeyValuePair<string, ControllerSession> kv in _sessions) kv.Value.RecalibrateCenter(); }
        }

        public void SilenceAll()
        {
            lock (_lock) { foreach (KeyValuePair<string, ControllerSession> kv in _sessions) kv.Value.SilenceMotors(); }
        }

        public void TestRumbleAll()
        {
            bool fired = false;
            lock (_lock)
            {
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    kv.Value.TriggerTestPulse(255, 450);
                    fired = true;
                }
            }
            if (!fired)
            {
                AppConfig cfg = GetConfigSnapshot();
                List<Native.HidInterfaceEntry> found = DeviceFinder.FindMatchingControllers(cfg);
                if (found.Count > 0) ControllerSession.TestHardwareRumble(found[0].DevicePath, cfg);
            }
        }

        public void TestButtonRumbleAll(ButtonRumbleConfig bc)
        {
            lock (_lock)
            {
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    kv.Value.TestButtonRumble(bc);
                }
            }
        }

        public void SwapPlayerSlots()
        {
            bool swapped = false;
            bool audioCue = false;
            lock (_lock)
            {
                audioCue = _config.AudioCuesEnabled;
                var list = new List<ControllerSession>(_sessions.Values);
                list.Sort(delegate(ControllerSession a, ControllerSession b) { return a.SerialNo.CompareTo(b.SerialNo); });
                if (list.Count >= 2)
                {
                    uint s1 = list[0].SerialNo;
                    uint s2 = list[1].SerialNo;
                    list[0].ReassignSerial(99);
                    list[1].ReassignSerial(s1);
                    list[0].ReassignSerial(s2);
                    swapped = true;
                }
            }
            if (swapped)
            {
                AudioCueHelper.PlaySwap(audioCue);
                Logger.Log("INFO", "Swapped Player 1 <-> Player 2 slots.");
                Action<string, string, Color> hud = HudNotification;
                if (hud != null) hud("Players Swapped", "P1 <-> P2", Theme.AccentBlue);
                NotifyStateChanged();
            }
        }

        public void TestRunMacroOnFirst(MacroDefinition m)
        {
            lock (_lock)
            {
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    kv.Value.RunMacro(m);
                    break;
                }
            }
        }

        public void ProbeModeOnFirst(int mode)
        {
            AppConfig cfg = GetConfigSnapshot();
            List<Native.HidInterfaceEntry> found = DeviceFinder.FindMatchingControllers(cfg);
            if (found.Count > 0) ControllerSession.ProbeHardwareRumbleMode(found[0].DevicePath, mode, cfg.HardwareRumbleMax, 700);
        }

        public ControllerProfile TryAutoCreateProfileForGame(string procName, string fullPath, uint pid, IntPtr hwnd, bool saveToDisk)
        {
            if (string.IsNullOrEmpty(procName)) return null;
            ControllerProfile created = null;
            lock (_lock)
            {
                if (!_config.AutoCreateGameProfiles) return null;
                if (HasMatchingProfileLocked(procName)) return null;
                if (!GameDetector.IsLikelyGame(procName, fullPath, pid, hwnd, _config.ScanFolders)) return null;
                created = CreateUniqueGameProfileLocked(GameDetector.BuildFriendlyProfileName(procName, fullPath), procName, fullPath);
                if (saveToDisk)
                {
                    _suppressReloadUntilTicks = Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency);
                    _config.Save(_configPath);
                }
            }
            if (created != null)
            {
                Logger.Log("INFO", string.Format("Auto-created game profile '{0}' ({1}) for {2}.", created.Name, created.EmulationTarget, procName));
                if (saveToDisk) NotifyStateChanged();
            }
            return created;
        }

        public int ScanAndCreateInstalledGameProfiles()
        {
            List<string> scanFolders;
            lock (_lock) { scanFolders = new List<string>(_config.ScanFolders); }
            List<DiscoveredGame> games = GameDetector.ScanInstalledGames(scanFolders);
            int added = 0;
            lock (_lock)
            {
                for (int i = 0; i < games.Count; i++)
                {
                    DiscoveredGame g = games[i];
                    if (string.IsNullOrEmpty(g.ExeName) || HasMatchingProfileLocked(g.ExeName)) continue;
                    CreateUniqueGameProfileLocked(g.FriendlyName, g.ExeName, g.FullPath);
                    added++;
                }
                if (added > 0)
                {
                    _suppressReloadUntilTicks = Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency);
                    _config.Save(_configPath);
                }
            }
            if (added > 0)
            {
                Logger.Log("INFO", string.Format("PC game scan auto-created {0} game profile(s).", added));
                NotifyStateChanged();
            }
            return added;
        }

        private bool HasMatchingProfileLocked(string procName)
        {
            if (string.IsNullOrEmpty(procName) || _config.Profiles == null) return false;
            string target = procName.Trim();
            string targetNoExt = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? target.Substring(0, target.Length - 4) : target;
            for (int i = 0; i < _config.Profiles.Count; i++)
            {
                ControllerProfile p = _config.Profiles[i];
                if (p == null || string.Equals(p.Name, "Default", StringComparison.OrdinalIgnoreCase) || p.MatchProcessNames == null) continue;
                for (int j = 0; j < p.MatchProcessNames.Count; j++)
                {
                    string m = (p.MatchProcessNames[j] ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(m)) continue;
                    string mNoExt = m.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? m.Substring(0, m.Length - 4) : m;
                    if (string.Equals(target, m, StringComparison.OrdinalIgnoreCase) || string.Equals(targetNoExt, mNoExt, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        public int ApplySmartTargetsToExistingProfiles()
        {
            int changed = 0;
            lock (_lock)
            {
                if (_config.Profiles == null) return 0;
                for (int i = 0; i < _config.Profiles.Count; i++)
                {
                    ControllerProfile p = _config.Profiles[i];
                    if (p == null || string.Equals(p.Name, "Default", StringComparison.OrdinalIgnoreCase) || p.MatchProcessNames == null || p.MatchProcessNames.Count == 0)
                        continue;
                    string rec = "Xbox360";
                    for (int j = 0; j < p.MatchProcessNames.Count; j++)
                    {
                        string r = GameDetector.RecommendEmulationTarget(p.MatchProcessNames[j], string.Empty);
                        if (r == "DualShock4") { rec = "DualShock4"; break; }
                    }
                    if (!string.Equals(p.EmulationTarget, rec, StringComparison.OrdinalIgnoreCase))
                    {
                        p.EmulationTarget = rec;
                        changed++;
                    }
                }
                if (changed > 0)
                {
                    _suppressReloadUntilTicks = Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency);
                    _config.Save(_configPath);
                    PushConfigToSessionsLocked();
                }
            }
            if (changed > 0) NotifyStateChanged();
            return changed;
        }

        private ControllerProfile CreateUniqueGameProfileLocked(string friendlyName, string exeName, string fullPath)
        {
            ControllerProfile baseProf = _config.FindProfile("Default") ?? new ControllerProfile();
            ControllerProfile np = baseProf.Clone();
            np.TotalPlaySeconds = 0;
            np.TotalButtonPresses = 0;
            string baseName = string.IsNullOrWhiteSpace(friendlyName) ? Path.GetFileNameWithoutExtension(exeName) : friendlyName.Trim();
            string candidate = baseName;
            int n = 2;
            while (_config.FindProfile(candidate) != null)
            {
                candidate = baseName + " (" + n + ")";
                n++;
            }
            np.Name = candidate;
            np.EmulationTarget = _config.AutoPickDs4ForPsGames ? GameDetector.RecommendEmulationTarget(exeName, fullPath) : "Xbox360";
            np.MatchProcessNames = new List<string> { exeName };
            _config.Profiles.Add(np);
            return np;
        }

        public static string ResolveProfileForProcess(AppConfig cfg, string procName)
        {
            if (!cfg.AutoSwitchProfiles) return cfg.PinnedProfileName;
            if (!string.IsNullOrEmpty(procName) && cfg.Profiles != null)
            {
                string target = procName.Trim();
                string targetNoExt = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? target.Substring(0, target.Length - 4) : target;

                for (int i = 0; i < cfg.Profiles.Count; i++)
                {
                    ControllerProfile p = cfg.Profiles[i];
                    if (p == null || string.Equals(p.Name, "Default", StringComparison.OrdinalIgnoreCase) || p.MatchProcessNames == null) continue;
                    for (int j = 0; j < p.MatchProcessNames.Count; j++)
                    {
                        string m = (p.MatchProcessNames[j] ?? string.Empty).Trim();
                        if (string.IsNullOrEmpty(m)) continue;
                        string mNoExt = m.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? m.Substring(0, m.Length - 4) : m;
                        if (string.Equals(target, m, StringComparison.OrdinalIgnoreCase) || string.Equals(targetNoExt, mNoExt, StringComparison.OrdinalIgnoreCase))
                            return p.Name;
                    }
                }
            }
            return "Default";
        }

        public void OnPowerResume()
        {
            Logger.Log("INFO", "Power resume detected; resetting ViGEm sessions cleanly.");
            lock (_lock)
            {
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions) kv.Value.Dispose();
                _sessions.Clear();
            }
            ReconcileAll();
        }

        public void ReconcileAll()
        {
            if (_disposed) return;
            AppConfig cfg = GetConfigSnapshot();
            List<Native.HidInterfaceEntry> detected = DeviceFinder.FindMatchingControllers(cfg);
            var detectedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < detected.Count; i++) detectedPaths.Add(detected[i].DevicePath);

            bool changed = false;
            bool anyAdded = false;
            bool anyRemoved = false;
            var newInstanceIds = new List<string>();

            lock (_lock)
            {
                var toRemove = new List<string>();
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    if (!detectedPaths.Contains(kv.Value.DevicePath) || !kv.Value.IsAlive) toRemove.Add(kv.Key);
                }
                for (int i = 0; i < toRemove.Count; i++)
                {
                    string k = toRemove[i];
                    _sessions[k].Dispose();
                    _sessions.Remove(k);
                    changed = true;
                    anyRemoved = true;
                }

                for (int i = 0; i < detected.Count; i++)
                {
                    Native.HidInterfaceEntry entry = detected[i];
                    string key = entry.DevicePath + "#1";
                    if (!_sessions.ContainsKey(key) && _sessions.Count < cfg.MaxControllers)
                    {
                        uint serial = AllocateSerialLocked();
                        ControllerProfile prof = GetProfileLocked(_activeProfileName);
                        var s = new ControllerSession(entry, serial, (int)serial, 1, cfg, prof, _audioEngine,
                            delegate(byte[] pkt) { ForwardTwinPort2Packet(entry, pkt); });

                        s.Disconnected += OnSessionDisconnected;
                        s.RawButtonsObserved += OnSessionRawButtons;
                        s.LogicalInputObserved += OnSessionLogicalInput;
                        s.HudMessageRequested += OnSessionHudMessage;
                        s.SwapPlayersRequested += SwapPlayerSlots;

                        string err;
                        if (s.Start(out err))
                        {
                            _sessions[key] = s;
                            newInstanceIds.Add(entry.InstanceId);
                            changed = true;
                            anyAdded = true;
                            Logger.Log("INFO", string.Format("Controller slot {0} active ({1}): {2}", serial, prof.EmulationTarget, entry.DevicePath));
                        }
                        else
                        {
                            Logger.Log("ERROR", "Failed to start controller slot " + serial + ": " + err);
                            s.Dispose();
                        }
                    }
                }
            }

            if (anyAdded) AudioCueHelper.PlayConnect(cfg.AudioCuesEnabled);
            else if (anyRemoved) AudioCueHelper.PlayDisconnect(cfg.AudioCuesEnabled);

            if (newInstanceIds.Count > 0 && cfg.HidHideEnabled) SyncHidHide();
            if (changed) NotifyStateChanged();
        }

        private void ForwardTwinPort2Packet(Native.HidInterfaceEntry entry, byte[] pkt)
        {
            if (_disposed) return;
            ControllerSession port2 = null;
            string key = entry.DevicePath + "#2";

            lock (_lock)
            {
                if (!_config.TwinUsbDualPort) return;
                if (!_sessions.TryGetValue(key, out port2))
                {
                    if (_sessions.Count >= _config.MaxControllers) return;
                    uint serial = AllocateSerialLocked();
                    ControllerProfile prof = GetProfileLocked(_activeProfileName);
                    port2 = new ControllerSession(entry, serial, (int)serial, 2, _config, prof, _audioEngine, null);
                    port2.Disconnected += OnSessionDisconnected;
                    port2.RawButtonsObserved += OnSessionRawButtons;
                    port2.LogicalInputObserved += OnSessionLogicalInput;
                    port2.HudMessageRequested += OnSessionHudMessage;
                    port2.SwapPlayersRequested += SwapPlayerSlots;
                    string err;
                    if (port2.Start(out err))
                    {
                        _sessions[key] = port2;
                        Logger.Log("INFO", "Twin USB Port 2 virtual controller spawned at slot " + serial);
                        NotifyStateChanged();
                    }
                    else { port2.Dispose(); return; }
                }
            }
            if (port2 != null) port2.ProcessExternalPacket(pkt, pkt.Length);
        }

        private uint AllocateSerialLocked()
        {
            for (uint s = 1; s <= 4; s++)
            {
                bool used = false;
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    if (kv.Value.SerialNo == s) { used = true; break; }
                }
                if (!used) return s;
            }
            return (uint)(_sessions.Count + 1);
        }

        private ControllerProfile GetProfileLocked(string name)
        {
            ControllerProfile p = _config.FindProfile(name);
            return p != null ? p : _config.FindProfile("Default");
        }

        private void PushConfigToSessionsLocked()
        {
            ControllerProfile prof = GetProfileLocked(_activeProfileName);
            foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
            {
                kv.Value.UpdateConfig(_config, prof, _foregroundProc);
            }
        }

        private void SyncAudioEngine()
        {
            ControllerProfile prof = GetActiveProfileSnapshot();
            _audioEngine.Configure(prof.AudioRumbleEnabled, prof.AudioThreshold, prof.AudioGain, prof.AudioBassCutoffHz);
        }

        private void OnSessionDisconnected(ControllerSession sender) { ReconcileAll(); }
        private void OnSessionRawButtons(ushort newlyPressed) { Action<ushort> cb = RawButtonsObserved; if (cb != null) cb(newlyPressed); }
        private void OnSessionLogicalInput(ushort wb, byte lt, byte rt) { Action<ushort, byte, byte> cb = LogicalInputObserved; if (cb != null) cb(wb, lt, rt); }
        private void OnSessionHudMessage(string title, string sub, Color accent)
        {
            Action<string, string, Color> cb = HudNotification;
            if (cb != null) cb(title, sub, accent);
            NotifyStateChanged();
        }

        private void BackgroundTick(object state)
        {
            if (_disposed) return;
            long now = Stopwatch.GetTimestamp();

            long pending = Interlocked.Read(ref _pendingReloadTicks);
            if (pending > 0 && now >= pending)
            {
                Interlocked.Exchange(ref _pendingReloadTicks, 0);
                if (now >= _suppressReloadUntilTicks) ReloadConfigFromDisk();
            }

            string fg, fgPath;
            uint fgPid;
            IntPtr fgHwnd;
            Native.GetForegroundProcessInfo(out fg, out fgPath, out fgPid, out fgHwnd);
            bool profileChanged = false;
            bool profileCreated = false;
            string switchedTo = null;

            lock (_lock)
            {
                bool fgChanged = !string.Equals(fg, _foregroundProc, StringComparison.OrdinalIgnoreCase);
                string resolved = ResolveProfileForProcess(_config, fg);

                if (_config.AutoSwitchProfiles && _config.AutoCreateGameProfiles &&
                    string.Equals(resolved, "Default", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(fg) && !HasMatchingProfileLocked(fg) &&
                    !_checkedNonGameExes.Contains(fg))
                {
                    if (GameDetector.IsLikelyGame(fg, fgPath, fgPid, fgHwnd, _config.ScanFolders))
                    {
                        ControllerProfile np = CreateUniqueGameProfileLocked(GameDetector.BuildFriendlyProfileName(fg, fgPath), fg, fgPath);
                        _suppressReloadUntilTicks = Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency);
                        _config.Save(_configPath);
                        resolved = np.Name;
                        profileCreated = true;
                        Logger.Log("INFO", string.Format("Auto-detected launching game '{0}' -> created profile '{1}'.", fg, np.Name));
                    }
                    else if (!Native.IsWindowFullscreen(fgHwnd))
                    {
                        _checkedNonGameExes.Add(fg);
                    }
                }

                if (fgChanged || profileCreated)
                {
                    _foregroundProc = fg;
                    if (!string.Equals(resolved, _activeProfileName, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeProfileName = resolved;
                        switchedTo = resolved;
                        Logger.Log("INFO", string.Format("Auto-switched profile -> '{0}' (foreground={1})", resolved, string.IsNullOrEmpty(fg) ? "<none>" : fg));
                        PushConfigToSessionsLocked();
                        profileChanged = true;
                    }
                    else
                    {
                        PushConfigToSessionsLocked();
                    }
                }
                double dtSec = Math.Max(0.0, (now - _lastStatsTicks) / (double)Stopwatch.Frequency);
                _lastStatsTicks = now;
                long presses = 0;
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    kv.Value.CheckHealth(now);
                    presses += kv.Value.TakePendingButtonPresses();
                }
                ControllerProfile activeProf = GetProfileLocked(_activeProfileName);
                if (activeProf != null)
                {
                    if (presses > 0)
                    {
                        activeProf.TotalButtonPresses += presses;
                        _statsDirty = true;
                    }
                    if (_sessions.Count > 0 && dtSec < 5.0)
                    {
                        _playSecAccum += dtSec;
                        long wholeSec = (long)_playSecAccum;
                        if (wholeSec > 0)
                        {
                            _playSecAccum -= wholeSec;
                            activeProf.TotalPlaySeconds += wholeSec;
                            _statsDirty = true;
                        }
                    }
                }
                if (profileChanged && _statsDirty)
                {
                    _statsDirty = false;
                    _suppressReloadUntilTicks = Stopwatch.GetTimestamp() + (long)(1.5 * Stopwatch.Frequency);
                    _config.Save(_configPath);
                }
            }

            if (profileChanged)
            {
                SyncAudioEngine();
                Action<string, string, Color> hud = HudNotification;
                if (hud != null) hud(profileCreated ? "New Game Profile" : ("Profile: " + switchedTo), profileCreated ? (switchedTo + " (" + fg + ")") : (string.IsNullOrEmpty(fg) ? "Manual" : fg), Theme.AccentGreen);
                NotifyStateChanged();
            }
        }

        private void SetupFileWatcher()
        {
            try
            {
                _watcher = new FileSystemWatcher(_baseDir, "config.json");
                _watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime;
                _watcher.Changed += delegate(object s, FileSystemEventArgs e)
                {
                    long now = Stopwatch.GetTimestamp();
                    if (now < _suppressReloadUntilTicks) return;
                    Interlocked.Exchange(ref _pendingReloadTicks, now + (long)(0.25 * Stopwatch.Frequency));
                };
                _watcher.EnableRaisingEvents = true;
            }
            catch { }
        }

        private void SyncHidHide()
        {
            AppConfig cfg = GetConfigSnapshot();
            var ids = new List<string>();
            lock (_lock)
            {
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions)
                {
                    if (!string.IsNullOrEmpty(kv.Value.InstanceId)) ids.Add(kv.Value.InstanceId);
                }
            }
            string exePath = Process.GetCurrentProcess().MainModule.FileName;
            HidHideHelper.Sync(exePath, ids, cfg.HidHideEnabled);
            string st = HidHideHelper.GetStatusText(cfg.HidHideEnabled);
            lock (_lock) { _hidHideStatus = st; }
        }

        private void NotifyStateChanged()
        {
            Action cb = StateChanged;
            if (cb != null) { try { cb(); } catch { } }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_bgTimer != null) { _bgTimer.Dispose(); _bgTimer = null; }
            if (_watcher != null) { _watcher.Dispose(); _watcher = null; }
            _audioEngine.Dispose();
            lock (_lock)
            {
                if (_statsDirty)
                {
                    _statsDirty = false;
                    try { _config.Save(_configPath); } catch { }
                }
                foreach (KeyValuePair<string, ControllerSession> kv in _sessions) kv.Value.Dispose();
                _sessions.Clear();
            }
        }
    }
}
