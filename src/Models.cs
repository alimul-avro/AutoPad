using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AutoPad
{
    public static class Logger
    {
        private static readonly object LockObj = new object();
        private static string _logPath;
        private static readonly List<string> _recent = new List<string>();
        private const int MaxRecent = 250;

        public static event Action<string> LineLogged;

        public static void Init(string path, bool truncate)
        {
            _logPath = path;
            lock (LockObj)
            {
                try
                {
                    string dir = Path.GetDirectoryName(_logPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    if (truncate)
                    {
                        File.WriteAllText(_logPath, string.Empty, Encoding.UTF8);
                        _recent.Clear();
                    }
                }
                catch { }
            }
        }

        public static void Log(string level, string msg)
        {
            string line = string.Format("{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}", DateTime.Now, level, msg);
            lock (LockObj)
            {
                try
                {
                    if (!string.IsNullOrEmpty(_logPath))
                    {
                        File.AppendAllText(_logPath, line + Environment.NewLine, Encoding.UTF8);
                    }
                    _recent.Add(line);
                    if (_recent.Count > MaxRecent)
                    {
                        _recent.RemoveAt(0);
                    }
                }
                catch { }
            }
            Action<string> cb = LineLogged;
            if (cb != null)
            {
                try { cb(line); } catch { }
            }
        }

        public static string[] GetRecentLines()
        {
            lock (LockObj)
            {
                return _recent.ToArray();
            }
        }
    }

    public sealed class RumbleActionConfig
    {
        public bool Enabled = true;
        public int Intensity = 255;
        public int DurationMs = 140;

        public RumbleActionConfig() { }
        public RumbleActionConfig(bool enabled, int intensity, int durationMs)
        {
            Enabled = enabled;
            Intensity = intensity;
            DurationMs = durationMs;
        }

        public RumbleActionConfig Clone()
        {
            return new RumbleActionConfig(Enabled, Intensity, DurationMs);
        }
    }

    public sealed class TriggerRumbleConfig
    {
        public bool Enabled = true;
        public int PressIntensity = 255;
        public int PressDurationMs = 160;
        public bool HoldEnabled = true;
        public int HoldIntensity = 255;

        public TriggerRumbleConfig Clone()
        {
            var c = new TriggerRumbleConfig();
            c.Enabled = Enabled;
            c.PressIntensity = PressIntensity;
            c.PressDurationMs = PressDurationMs;
            c.HoldEnabled = HoldEnabled;
            c.HoldIntensity = HoldIntensity;
            return c;
        }
    }

    public sealed class StickActionConfig
    {
        public bool Enabled = true;
        public int Intensity = 255;
        public int DurationMs = 110;
        public double Threshold = 0.88;
        public double ResetThreshold = 0.65;

        public StickActionConfig Clone()
        {
            var c = new StickActionConfig();
            c.Enabled = Enabled;
            c.Intensity = Intensity;
            c.DurationMs = DurationMs;
            c.Threshold = Threshold;
            c.ResetThreshold = ResetThreshold;
            return c;
        }
    }

    public sealed class StickTuningConfig
    {
        public double Deadzone = 0.03;
        public double AntiDeadzone = 0.0;
        public double CurveExponent = 1.0;
        public double Sensitivity = 1.0;
        public bool InvertY = false;
        public bool AutoCalibrateCenter = true;

        public StickTuningConfig Clone()
        {
            var c = new StickTuningConfig();
            c.Deadzone = Deadzone;
            c.AntiDeadzone = AntiDeadzone;
            c.CurveExponent = CurveExponent;
            c.Sensitivity = Sensitivity;
            c.InvertY = InvertY;
            c.AutoCalibrateCenter = AutoCalibrateCenter;
            return c;
        }
    }

    public sealed class ButtonMappingConfig
    {
        public int Y = 0;
        public int B = 1;
        public int A = 2;
        public int X = 3;
        public int LB = 4;
        public int RB = 5;
        public int LT = 6;
        public int RT = 7;
        public int Back = 8;
        public int Start = 9;
        public int L3 = 10;
        public int R3 = 11;

        public ButtonMappingConfig Clone()
        {
            var m = new ButtonMappingConfig();
            m.Y = Y; m.B = B; m.A = A; m.X = X;
            m.LB = LB; m.RB = RB; m.LT = LT; m.RT = RT;
            m.Back = Back; m.Start = Start; m.L3 = L3; m.R3 = R3;
            return m;
        }

        public void SetByName(string name, int bitIndex)
        {
            if (name == "A") A = bitIndex;
            else if (name == "B") B = bitIndex;
            else if (name == "X") X = bitIndex;
            else if (name == "Y") Y = bitIndex;
            else if (name == "LB") LB = bitIndex;
            else if (name == "RB") RB = bitIndex;
            else if (name == "LT") LT = bitIndex;
            else if (name == "RT") RT = bitIndex;
            else if (name == "Back") Back = bitIndex;
            else if (name == "Start") Start = bitIndex;
            else if (name == "L3") L3 = bitIndex;
            else if (name == "R3") R3 = bitIndex;
        }

        public int GetByName(string name)
        {
            if (name == "A") return A;
            if (name == "B") return B;
            if (name == "X") return X;
            if (name == "Y") return Y;
            if (name == "LB") return LB;
            if (name == "RB") return RB;
            if (name == "LT") return LT;
            if (name == "RT") return RT;
            if (name == "Back") return Back;
            if (name == "Start") return Start;
            if (name == "L3") return L3;
            if (name == "R3") return R3;
            return -1;
        }

        public bool SanitizeOrRepairDefaults()
        {
            int[] bits = new int[] { Y, B, A, X, LB, RB, LT, RT, Back, Start, L3, R3 };
            var seen = new HashSet<int>();
            bool corrupt = false;
            for (int i = 0; i < bits.Length; i++)
            {
                if (bits[i] < 0 || bits[i] > 15 || !seen.Add(bits[i]))
                {
                    corrupt = true;
                    break;
                }
            }
            if (!corrupt) return false;

            Logger.Log("WARN", string.Format(
                "Corrupt or duplicate ButtonMapping detected (A={0}, LT={1}); repairing to PS2 defaults (A=2, LT=6).",
                A, LT));
            Y = 0; B = 1; A = 2; X = 3;
            LB = 4; RB = 5; LT = 6; RT = 7;
            Back = 8; Start = 9; L3 = 10; R3 = 11;
            return true;
        }
    }

    public sealed class ButtonRumbleConfig
    {
        public string Mode = "Blink"; // Off, Blink, Continuous, BlinkAndHold
        public int Intensity = 255;
        public int DurationMs = 140;
        public int HoldIntensity = 255;

        public ButtonRumbleConfig() { }
        public ButtonRumbleConfig(string mode, int intensity, int durationMs, int holdIntensity)
        {
            Mode = mode;
            Intensity = intensity;
            DurationMs = durationMs;
            HoldIntensity = holdIntensity;
        }

        public ButtonRumbleConfig Clone()
        {
            return new ButtonRumbleConfig(Mode, Intensity, DurationMs, HoldIntensity);
        }
    }

    public sealed class PerButtonRumbleMap
    {
        public static readonly string[] AllNames = new string[]
        {
            "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "DPAD", "Back", "Start", "L3", "R3"
        };

        public ButtonRumbleConfig A = new ButtonRumbleConfig("Blink", 255, 140, 255);
        public ButtonRumbleConfig B = new ButtonRumbleConfig("Blink", 255, 140, 255);
        public ButtonRumbleConfig X = new ButtonRumbleConfig("Blink", 255, 140, 255);
        public ButtonRumbleConfig Y = new ButtonRumbleConfig("Blink", 255, 140, 255);
        public ButtonRumbleConfig LB = new ButtonRumbleConfig("Blink", 255, 130, 255);
        public ButtonRumbleConfig RB = new ButtonRumbleConfig("Blink", 255, 130, 255);
        public ButtonRumbleConfig LT = new ButtonRumbleConfig("BlinkAndHold", 255, 150, 255);
        public ButtonRumbleConfig RT = new ButtonRumbleConfig("BlinkAndHold", 255, 150, 255);
        public ButtonRumbleConfig DPAD = new ButtonRumbleConfig("Blink", 220, 110, 220);
        public ButtonRumbleConfig Back = new ButtonRumbleConfig("Blink", 240, 130, 240);
        public ButtonRumbleConfig Start = new ButtonRumbleConfig("Blink", 240, 130, 240);
        public ButtonRumbleConfig L3 = new ButtonRumbleConfig("Blink", 240, 130, 240);
        public ButtonRumbleConfig R3 = new ButtonRumbleConfig("Blink", 240, 130, 240);

        public ButtonRumbleConfig Get(string name)
        {
            if (name == "A") return A;
            if (name == "B") return B;
            if (name == "X") return X;
            if (name == "Y") return Y;
            if (name == "LB") return LB;
            if (name == "RB") return RB;
            if (name == "LT") return LT;
            if (name == "RT") return RT;
            if (name == "DPAD") return DPAD;
            if (name == "Back") return Back;
            if (name == "Start") return Start;
            if (name == "L3") return L3;
            if (name == "R3") return R3;
            return A;
        }

        public void SetAllMode(string mode)
        {
            for (int i = 0; i < AllNames.Length; i++) Get(AllNames[i]).Mode = mode;
        }

        public void SetAllIntensity(int inten)
        {
            for (int i = 0; i < AllNames.Length; i++)
            {
                ButtonRumbleConfig b = Get(AllNames[i]);
                b.Intensity = inten;
                b.HoldIntensity = inten;
            }
        }

        public void SetAllDuration(int durMs)
        {
            for (int i = 0; i < AllNames.Length; i++) Get(AllNames[i]).DurationMs = durMs;
        }

        public void EnsureDefaults()
        {
            if (A == null) A = new ButtonRumbleConfig("Blink", 255, 140, 255);
            if (B == null) B = new ButtonRumbleConfig("Blink", 255, 140, 255);
            if (X == null) X = new ButtonRumbleConfig("Blink", 255, 140, 255);
            if (Y == null) Y = new ButtonRumbleConfig("Blink", 255, 140, 255);
            if (LB == null) LB = new ButtonRumbleConfig("Blink", 255, 130, 255);
            if (RB == null) RB = new ButtonRumbleConfig("Blink", 255, 130, 255);
            if (LT == null) LT = new ButtonRumbleConfig("BlinkAndHold", 255, 150, 255);
            if (RT == null) RT = new ButtonRumbleConfig("BlinkAndHold", 255, 150, 255);
            if (DPAD == null) DPAD = new ButtonRumbleConfig("Blink", 220, 110, 220);
            if (Back == null) Back = new ButtonRumbleConfig("Blink", 240, 130, 240);
            if (Start == null) Start = new ButtonRumbleConfig("Blink", 240, 130, 240);
            if (L3 == null) L3 = new ButtonRumbleConfig("Blink", 240, 130, 240);
            if (R3 == null) R3 = new ButtonRumbleConfig("Blink", 240, 130, 240);
        }

        public PerButtonRumbleMap Clone()
        {
            EnsureDefaults();
            var m = new PerButtonRumbleMap();
            m.A = A.Clone(); m.B = B.Clone(); m.X = X.Clone(); m.Y = Y.Clone();
            m.LB = LB.Clone(); m.RB = RB.Clone(); m.LT = LT.Clone(); m.RT = RT.Clone();
            m.DPAD = DPAD.Clone(); m.Back = Back.Clone(); m.Start = Start.Clone();
            m.L3 = L3.Clone(); m.R3 = R3.Clone();
            return m;
        }
    }

    public sealed class ButtonRemapConfig
    {
        public static readonly string[] RemapKeys = new string[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "L3", "R3" };
        public static readonly string[] TargetChoices = new string[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "L3", "R3", "None" };

        public string A = "A";
        public string B = "B";
        public string X = "X";
        public string Y = "Y";
        public string LB = "LB";
        public string RB = "RB";
        public string LT = "LT";
        public string RT = "RT";
        public string Back = "Back";
        public string Start = "Start";
        public string L3 = "L3";
        public string R3 = "R3";
        public bool SwapSticks = false;

        public string GetTarget(string k)
        {
            if (k == "A") return A; if (k == "B") return B; if (k == "X") return X; if (k == "Y") return Y;
            if (k == "LB") return LB; if (k == "RB") return RB; if (k == "LT") return LT; if (k == "RT") return RT;
            if (k == "Back") return Back; if (k == "Start") return Start; if (k == "L3") return L3; if (k == "R3") return R3;
            return k;
        }

        public void SetTarget(string k, string target)
        {
            if (k == "A") A = target; else if (k == "B") B = target; else if (k == "X") X = target; else if (k == "Y") Y = target;
            else if (k == "LB") LB = target; else if (k == "RB") RB = target; else if (k == "LT") LT = target; else if (k == "RT") RT = target;
            else if (k == "Back") Back = target; else if (k == "Start") Start = target; else if (k == "L3") L3 = target; else if (k == "R3") R3 = target;
        }

        public void ResetDefaults()
        {
            A = "A"; B = "B"; X = "X"; Y = "Y";
            LB = "LB"; RB = "RB"; LT = "LT"; RT = "RT";
            Back = "Back"; Start = "Start"; L3 = "L3"; R3 = "R3";
            SwapSticks = false;
        }

        public ButtonRemapConfig Clone()
        {
            var r = new ButtonRemapConfig();
            r.A = A; r.B = B; r.X = X; r.Y = Y;
            r.LB = LB; r.RB = RB; r.LT = LT; r.RT = RT;
            r.Back = Back; r.Start = Start; r.L3 = L3; r.R3 = R3;
            r.SwapSticks = SwapSticks;
            return r;
        }
    }

    public sealed class DualActionBinding
    {
        public bool Enabled = false;
        public string SourceButton = "B";
        public string TapOutput = "B";
        public string HoldOutput = "L3";
        public string DoubleTapOutput = "A";
        public int HoldThresholdMs = 350;
        public int DoubleTapWindowMs = 280;

        public DualActionBinding Clone()
        {
            var d = new DualActionBinding();
            d.Enabled = Enabled;
            d.SourceButton = SourceButton;
            d.TapOutput = TapOutput;
            d.HoldOutput = HoldOutput;
            d.DoubleTapOutput = DoubleTapOutput;
            d.HoldThresholdMs = HoldThresholdMs;
            d.DoubleTapWindowMs = DoubleTapWindowMs;
            return d;
        }
    }

    public sealed class ShiftBinding
    {
        public string Button = "A";
        public string Action = "MediaPlayPause";

        public ShiftBinding() { }
        public ShiftBinding(string button, string action)
        {
            Button = button;
            Action = action;
        }
        public ShiftBinding Clone() { return new ShiftBinding(Button, Action); }
    }

    public sealed class MacroStep
    {
        public string Button = "A";
        public int HoldMs = 60;
        public int DelayAfterMs = 60;

        public MacroStep() { }
        public MacroStep(string button, int holdMs, int delayAfterMs)
        {
            Button = button;
            HoldMs = holdMs;
            DelayAfterMs = delayAfterMs;
        }
        public MacroStep Clone() { return new MacroStep(Button, HoldMs, DelayAfterMs); }
    }

    public sealed class MacroDefinition
    {
        public string Name = "New Macro";
        public bool Enabled = false;
        public string TriggerChord = "LB+RB";
        public List<MacroStep> Steps = new List<MacroStep>();

        public MacroDefinition Clone()
        {
            var m = new MacroDefinition();
            m.Name = Name;
            m.Enabled = Enabled;
            m.TriggerChord = TriggerChord;
            m.Steps = new List<MacroStep>();
            if (Steps != null)
            {
                for (int i = 0; i < Steps.Count; i++)
                {
                    if (Steps[i] != null) m.Steps.Add(Steps[i].Clone());
                }
            }
            return m;
        }
    }

    public sealed class ControllerProfile
    {
        public string Name = "Default";
        public List<string> MatchProcessNames = new List<string>();
        public string EmulationTarget = "Xbox360";
        public int MasterRumblePercent = 100;
        public int LeftMotorPercent = 100;
        public int RightMotorPercent = 100;
        public bool AutoSilenceOnDesktop = false;

        public bool GameRumbleEnabled = true;
        public int GameRumbleFloor = 230;
        public double GameRumbleScale = 2.0;
        public bool GameRumbleMirrorBothMotors = true;

        public bool ClickRumbleEnabled = true;
        public string ClickWaveform = "SharpKick";
        public string HoldWaveform = "Flat";
        public PerButtonRumbleMap PerButtonRumble = new PerButtonRumbleMap();
        public RumbleActionConfig FaceButtons = new RumbleActionConfig(true, 255, 140);
        public RumbleActionConfig ShoulderButtons = new RumbleActionConfig(true, 255, 130);
        public TriggerRumbleConfig Triggers = new TriggerRumbleConfig();
        public RumbleActionConfig Dpad = new RumbleActionConfig(true, 220, 110);
        public RumbleActionConfig SystemButtons = new RumbleActionConfig(true, 240, 130);
        public StickActionConfig StickActions = new StickActionConfig();

        public bool AudioRumbleEnabled = false;
        public double AudioThreshold = 0.08;
        public double AudioGain = 4.0;
        public int AudioBassCutoffHz = 140;

        public StickTuningConfig LeftStick = new StickTuningConfig();
        public StickTuningConfig RightStick = new StickTuningConfig();

        public bool AimDampenerEnabled = false;
        public string AimTrigger = "LT";
        public double AimSensitivityScale = 0.55;
        public double AimCurveBoost = 0.6;

        public bool GyroAssistEnabled = false;
        public double GyroAssistScale = 0.35;
        public double GyroAssistInnerZone = 0.30;

        public int Ds4LightbarR = 59;
        public int Ds4LightbarG = 130;
        public int Ds4LightbarB = 246;

        public ButtonRemapConfig Remap = new ButtonRemapConfig();
        public bool DualActionsEnabled = false;
        public List<DualActionBinding> DualActions = new List<DualActionBinding>();

        public bool TurboEnabled = false;
        public int TurboRateHz = 15;
        public List<string> TurboButtons = new List<string>();
        public bool ChordsEnabled = true;

        public bool ShiftLayerEnabled = true;
        public string ShiftModifier = "Back";
        public List<ShiftBinding> ShiftBindings = new List<ShiftBinding>();

        public bool DesktopMouseEnabled = false;
        public bool DesktopAutoOnApps = false;
        public int DesktopMouseSpeed = 14;
        public bool SuppressGamepadInDesktopMode = true;

        public bool MacrosEnabled = true;
        public List<MacroDefinition> Macros = new List<MacroDefinition>();

        public bool AutoSprintEnabled = false;
        public double AutoSprintThreshold = 0.90;
        public string AutoSprintButton = "L3";

        public long TotalPlaySeconds = 0;
        public long TotalButtonPresses = 0;

        public ControllerProfile()
        {
            TurboButtons.Add("A");
            InitDefaultShiftAndMacros();
        }

        public void InitDefaultShiftAndMacros()
        {
            if (ShiftBindings == null) ShiftBindings = new List<ShiftBinding>();
            if (ShiftBindings.Count == 0)
            {
                ShiftBindings.Add(new ShiftBinding("A", "MediaPlayPause"));
                ShiftBindings.Add(new ShiftBinding("B", "VolumeMute"));
                ShiftBindings.Add(new ShiftBinding("Y", "Screenshot"));
                ShiftBindings.Add(new ShiftBinding("DPAD_RIGHT", "MediaNext"));
                ShiftBindings.Add(new ShiftBinding("DPAD_LEFT", "MediaPrev"));
            }
            if (Macros == null) Macros = new List<MacroDefinition>();
            if (Macros.Count == 0)
            {
                var m1 = new MacroDefinition { Name = "Quick 3-Hit Combo", Enabled = false, TriggerChord = "LB+RB" };
                m1.Steps.Add(new MacroStep("X", 50, 55));
                m1.Steps.Add(new MacroStep("X", 50, 55));
                m1.Steps.Add(new MacroStep("Y", 70, 40));
                Macros.Add(m1);

                var m2 = new MacroDefinition { Name = "Instant Reload Cancel", Enabled = false, TriggerChord = "L3+R3" };
                m2.Steps.Add(new MacroStep("X", 45, 50));
                m2.Steps.Add(new MacroStep("Y", 35, 35));
                m2.Steps.Add(new MacroStep("Y", 35, 20));
                Macros.Add(m2);
            }
            if (DualActions == null) DualActions = new List<DualActionBinding>();
            if (DualActions.Count == 0) DualActions.Add(new DualActionBinding());
        }

        public void ApplyVibrationPreset(string presetName)
        {
            if (PerButtonRumble == null) PerButtonRumble = new PerButtonRumbleMap();
            PerButtonRumble.EnsureDefaults();
            GameRumbleEnabled = true;
            ClickRumbleEnabled = true;

            if (string.Equals(presetName, "FpsShooter", StringComparison.OrdinalIgnoreCase))
            {
                MasterRumblePercent = 100; LeftMotorPercent = 85; RightMotorPercent = 100;
                ClickWaveform = "SharpKick"; HoldWaveform = "Pulse";
                PerButtonRumble.SetAllMode("Blink");
                PerButtonRumble.SetAllIntensity(220);
                PerButtonRumble.SetAllDuration(90);
                PerButtonRumble.RT = new ButtonRumbleConfig("BlinkAndHold", 255, 110, 230);
                PerButtonRumble.LT = new ButtonRumbleConfig("Continuous", 200, 100, 175);
            }
            else if (string.Equals(presetName, "RacingEngine", StringComparison.OrdinalIgnoreCase))
            {
                MasterRumblePercent = 100; LeftMotorPercent = 100; RightMotorPercent = 75;
                ClickWaveform = "RampUp"; HoldWaveform = "Flat";
                PerButtonRumble.SetAllMode("Blink");
                PerButtonRumble.SetAllIntensity(200);
                PerButtonRumble.SetAllDuration(100);
                PerButtonRumble.RT = new ButtonRumbleConfig("Continuous", 255, 120, 255);
                PerButtonRumble.LT = new ButtonRumbleConfig("Continuous", 235, 120, 235);
            }
            else if (string.Equals(presetName, "ActionCombo", StringComparison.OrdinalIgnoreCase))
            {
                MasterRumblePercent = 100; LeftMotorPercent = 95; RightMotorPercent = 95;
                ClickWaveform = "DoubleTap"; HoldWaveform = "Flat";
                PerButtonRumble.SetAllMode("Blink");
                PerButtonRumble.SetAllIntensity(245);
                PerButtonRumble.SetAllDuration(130);
                PerButtonRumble.LB = new ButtonRumbleConfig("BlinkAndHold", 255, 130, 220);
                PerButtonRumble.RB = new ButtonRumbleConfig("BlinkAndHold", 255, 130, 220);
                PerButtonRumble.LT = new ButtonRumbleConfig("BlinkAndHold", 255, 130, 220);
                PerButtonRumble.RT = new ButtonRumbleConfig("BlinkAndHold", 255, 130, 220);
            }
            else if (string.Equals(presetName, "StealthQuiet", StringComparison.OrdinalIgnoreCase))
            {
                MasterRumblePercent = 55; LeftMotorPercent = 45; RightMotorPercent = 65;
                ClickWaveform = "Heartbeat"; HoldWaveform = "Flat";
                PerButtonRumble.SetAllMode("Blink");
                PerButtonRumble.SetAllIntensity(120);
                PerButtonRumble.SetAllDuration(70);
                PerButtonRumble.LT = new ButtonRumbleConfig("Blink", 135, 80, 100);
                PerButtonRumble.RT = new ButtonRumbleConfig("Blink", 135, 80, 100);
            }
            else
            {
                // MaxTactile
                MasterRumblePercent = 100; LeftMotorPercent = 100; RightMotorPercent = 100;
                ClickWaveform = "SharpKick"; HoldWaveform = "Flat";
                PerButtonRumble.SetAllMode("BlinkAndHold");
                PerButtonRumble.SetAllIntensity(255);
                PerButtonRumble.SetAllDuration(145);
            }
        }

        public ControllerProfile Clone()
        {
            var p = new ControllerProfile();
            p.Name = Name;
            p.MatchProcessNames = new List<string>(MatchProcessNames != null ? MatchProcessNames : new List<string>());
            p.EmulationTarget = EmulationTarget;
            p.MasterRumblePercent = MasterRumblePercent;
            p.LeftMotorPercent = LeftMotorPercent;
            p.RightMotorPercent = RightMotorPercent;
            p.AutoSilenceOnDesktop = AutoSilenceOnDesktop;
            p.GameRumbleEnabled = GameRumbleEnabled;
            p.GameRumbleFloor = GameRumbleFloor;
            p.GameRumbleScale = GameRumbleScale;
            p.GameRumbleMirrorBothMotors = GameRumbleMirrorBothMotors;
            p.ClickRumbleEnabled = ClickRumbleEnabled;
            p.ClickWaveform = ClickWaveform;
            p.HoldWaveform = HoldWaveform;
            p.PerButtonRumble = PerButtonRumble != null ? PerButtonRumble.Clone() : new PerButtonRumbleMap();
            p.FaceButtons = FaceButtons != null ? FaceButtons.Clone() : new RumbleActionConfig(true, 255, 140);
            p.ShoulderButtons = ShoulderButtons != null ? ShoulderButtons.Clone() : new RumbleActionConfig(true, 255, 130);
            p.Triggers = Triggers != null ? Triggers.Clone() : new TriggerRumbleConfig();
            p.Dpad = Dpad != null ? Dpad.Clone() : new RumbleActionConfig(true, 220, 110);
            p.SystemButtons = SystemButtons != null ? SystemButtons.Clone() : new RumbleActionConfig(true, 240, 130);
            p.StickActions = StickActions != null ? StickActions.Clone() : new StickActionConfig();
            p.AudioRumbleEnabled = AudioRumbleEnabled;
            p.AudioThreshold = AudioThreshold;
            p.AudioGain = AudioGain;
            p.AudioBassCutoffHz = AudioBassCutoffHz;
            p.LeftStick = LeftStick != null ? LeftStick.Clone() : new StickTuningConfig();
            p.RightStick = RightStick != null ? RightStick.Clone() : new StickTuningConfig();
            p.AimDampenerEnabled = AimDampenerEnabled;
            p.AimTrigger = AimTrigger;
            p.AimSensitivityScale = AimSensitivityScale;
            p.AimCurveBoost = AimCurveBoost;
            p.GyroAssistEnabled = GyroAssistEnabled;
            p.GyroAssistScale = GyroAssistScale;
            p.GyroAssistInnerZone = GyroAssistInnerZone;
            p.Ds4LightbarR = Ds4LightbarR;
            p.Ds4LightbarG = Ds4LightbarG;
            p.Ds4LightbarB = Ds4LightbarB;
            p.Remap = Remap != null ? Remap.Clone() : new ButtonRemapConfig();
            p.DualActionsEnabled = DualActionsEnabled;
            p.DualActions = new List<DualActionBinding>();
            if (DualActions != null)
            {
                for (int i = 0; i < DualActions.Count; i++)
                {
                    if (DualActions[i] != null) p.DualActions.Add(DualActions[i].Clone());
                }
            }
            p.TurboEnabled = TurboEnabled;
            p.TurboRateHz = TurboRateHz;
            p.TurboButtons = new List<string>(TurboButtons != null ? TurboButtons : new List<string>());
            p.ChordsEnabled = ChordsEnabled;
            p.ShiftLayerEnabled = ShiftLayerEnabled;
            p.ShiftModifier = ShiftModifier;
            p.ShiftBindings = new List<ShiftBinding>();
            if (ShiftBindings != null)
            {
                for (int i = 0; i < ShiftBindings.Count; i++)
                {
                    if (ShiftBindings[i] != null) p.ShiftBindings.Add(ShiftBindings[i].Clone());
                }
            }
            p.DesktopMouseEnabled = DesktopMouseEnabled;
            p.DesktopAutoOnApps = DesktopAutoOnApps;
            p.DesktopMouseSpeed = DesktopMouseSpeed;
            p.SuppressGamepadInDesktopMode = SuppressGamepadInDesktopMode;
            p.MacrosEnabled = MacrosEnabled;
            p.AutoSprintEnabled = AutoSprintEnabled;
            p.AutoSprintThreshold = AutoSprintThreshold;
            p.AutoSprintButton = AutoSprintButton;
            p.TotalPlaySeconds = TotalPlaySeconds;
            p.TotalButtonPresses = TotalButtonPresses;
            p.Macros = new List<MacroDefinition>();
            if (Macros != null)
            {
                for (int i = 0; i < Macros.Count; i++)
                {
                    if (Macros[i] != null) p.Macros.Add(Macros[i].Clone());
                }
            }
            return p;
        }
    }

    public sealed class AppConfig
    {
        public string VendorId = "0810";
        public string ProductId = "0001";
        public bool AutoDetectGenericGamepads = false;
        public int MaxControllers = 4;
        public bool TwinUsbDualPort = true;

        public int HardwareRumbleMax = 127;
        public string RumbleTransport = "both";
        public int RumblePacketMode = 0;
        public int RumbleKeepAliveMs = 100;

        public int StuckRumbleTimeoutSec = 8;
        public int IdleTimeoutMinutes = 0;

        public bool AutoSwitchProfiles = true;
        public bool AutoCreateGameProfiles = true;
        public bool AutoPickDs4ForPsGames = true;
        public bool ShowInputOverlay = false;
        public string InputOverlayPosition = "BottomLeft";
        public string PinnedProfileName = "Default";

        public bool HidHideEnabled = false;
        public bool ShowTrayIcon = true;
        public bool StartMinimized = false;
        public bool MinimizeToTrayOnMinimize = true;
        public bool ShowHudOverlay = true;
        public string HudPosition = "TopRight";
        public bool AudioCuesEnabled = true;
        public bool FirstRunSetupDone = false;
        public bool VerboseRumbleLogging = false;
        public List<string> ScanFolders = new List<string>();

        public ButtonMappingConfig Mapping = new ButtonMappingConfig();
        public List<ControllerProfile> Profiles = new List<ControllerProfile>();

        public void EnsureDefaults()
        {
            VendorId = string.IsNullOrEmpty(VendorId) ? "0810" : VendorId.Trim().ToLowerInvariant();
            ProductId = string.IsNullOrEmpty(ProductId) ? "0001" : ProductId.Trim().ToLowerInvariant();
            MaxControllers = ClampI(MaxControllers, 1, 4);
            HardwareRumbleMax = ClampI(HardwareRumbleMax, 1, 255);
            RumbleTransport = string.IsNullOrEmpty(RumbleTransport) ? "both" : RumbleTransport.Trim().ToLowerInvariant();
            if (RumbleTransport != "auto" && RumbleTransport != "setoutputreport" && RumbleTransport != "writefile" && RumbleTransport != "both")
            {
                RumbleTransport = "both";
            }
            RumblePacketMode = ClampI(RumblePacketMode, 0, 3);
            RumbleKeepAliveMs = ClampI(RumbleKeepAliveMs, 30, 1000);
            StuckRumbleTimeoutSec = ClampI(StuckRumbleTimeoutSec, 0, 60);
            IdleTimeoutMinutes = ClampI(IdleTimeoutMinutes, 0, 120);
            if (string.IsNullOrEmpty(HudPosition)) HudPosition = "TopRight";
            if (string.IsNullOrEmpty(InputOverlayPosition)) InputOverlayPosition = "BottomLeft";
            if (ScanFolders == null) ScanFolders = new List<string>();
            string[] defaultGameRoots = new string[] { @"C:\Games", @"D:\Games", @"E:\Games", @"F:\Games" };
            for (int r = 0; r < defaultGameRoots.Length; r++)
            {
                string root = defaultGameRoots[r];
                if (!Directory.Exists(root)) continue;
                bool exists = false;
                for (int j = 0; j < ScanFolders.Count; j++)
                {
                    if (string.Equals(ScanFolders[j], root, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                }
                if (!exists) ScanFolders.Add(root);
            }
            if (ScanFolders.Count == 0)
            {
                DirectoryInfo parent = Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
                if (parent != null && parent.Parent != null) ScanFolders.Add(parent.Parent.FullName);
            }
            if (Mapping == null) Mapping = new ButtonMappingConfig();
            Mapping.SanitizeOrRepairDefaults();
            if (Profiles == null) Profiles = new List<ControllerProfile>();

            ControllerProfile def = FindProfile("Default");
            if (def == null)
            {
                def = new ControllerProfile();
                def.Name = "Default";
                Profiles.Insert(0, def);
            }

            for (int i = 0; i < Profiles.Count; i++)
            {
                ControllerProfile p = Profiles[i];
                if (p == null) continue;
                if (string.IsNullOrEmpty(p.Name)) p.Name = "Profile" + (i + 1);
                if (string.IsNullOrEmpty(p.EmulationTarget) || (p.EmulationTarget != "Xbox360" && p.EmulationTarget != "DualShock4"))
                    p.EmulationTarget = "Xbox360";
                if (string.IsNullOrEmpty(p.ClickWaveform)) p.ClickWaveform = "SharpKick";
                if (string.IsNullOrEmpty(p.HoldWaveform)) p.HoldWaveform = "Flat";
                if (p.MatchProcessNames == null) p.MatchProcessNames = new List<string>();
                if (p.FaceButtons == null) p.FaceButtons = new RumbleActionConfig(true, 255, 140);
                if (p.ShoulderButtons == null) p.ShoulderButtons = new RumbleActionConfig(true, 255, 130);
                if (p.Triggers == null) p.Triggers = new TriggerRumbleConfig();
                if (p.Dpad == null) p.Dpad = new RumbleActionConfig(true, 220, 110);
                if (p.SystemButtons == null) p.SystemButtons = new RumbleActionConfig(true, 240, 130);
                if (p.StickActions == null) p.StickActions = new StickActionConfig();
                if (p.PerButtonRumble == null) p.PerButtonRumble = new PerButtonRumbleMap();
                p.PerButtonRumble.EnsureDefaults();
                if (p.Remap == null) p.Remap = new ButtonRemapConfig();
                if (p.DualActions == null) p.DualActions = new List<DualActionBinding>();
                if (p.LeftStick == null) p.LeftStick = new StickTuningConfig();
                if (p.RightStick == null) p.RightStick = new StickTuningConfig();
                if (p.TurboButtons == null) p.TurboButtons = new List<string>();
                if (p.ShiftBindings == null) p.ShiftBindings = new List<ShiftBinding>();
                if (p.Macros == null) p.Macros = new List<MacroDefinition>();
                if (string.IsNullOrEmpty(p.ShiftModifier)) p.ShiftModifier = "Back";
                if (string.IsNullOrEmpty(p.AimTrigger)) p.AimTrigger = "LT";
                p.MasterRumblePercent = ClampI(p.MasterRumblePercent, 0, 100);
                p.LeftMotorPercent = ClampI(p.LeftMotorPercent, 0, 100);
                p.RightMotorPercent = ClampI(p.RightMotorPercent, 0, 100);
                p.GyroAssistScale = ClampD(p.GyroAssistScale, 0.1, 1.0);
                p.GyroAssistInnerZone = ClampD(p.GyroAssistInnerZone, 0.1, 0.6);
                p.Ds4LightbarR = ClampI(p.Ds4LightbarR, 0, 255);
                p.Ds4LightbarG = ClampI(p.Ds4LightbarG, 0, 255);
                p.Ds4LightbarB = ClampI(p.Ds4LightbarB, 0, 255);
                p.GameRumbleFloor = ClampI(p.GameRumbleFloor, 0, 255);
                p.GameRumbleScale = ClampD(p.GameRumbleScale, 0.0, 16.0);
                p.AudioThreshold = ClampD(p.AudioThreshold, 0.005, 0.8);
                p.AudioGain = ClampD(p.AudioGain, 0.5, 20.0);
                p.AudioBassCutoffHz = ClampI(p.AudioBassCutoffHz, 40, 400);
                p.AimSensitivityScale = ClampD(p.AimSensitivityScale, 0.15, 1.0);
                p.AimCurveBoost = ClampD(p.AimCurveBoost, 0.0, 2.0);
                p.DesktopMouseSpeed = ClampI(p.DesktopMouseSpeed, 3, 40);
                p.TurboRateHz = ClampI(p.TurboRateHz, 2, 30);
                p.LeftStick.Deadzone = ClampD(p.LeftStick.Deadzone, 0.0, 0.9);
                p.LeftStick.AntiDeadzone = ClampD(p.LeftStick.AntiDeadzone, 0.0, 0.5);
                p.LeftStick.CurveExponent = ClampD(p.LeftStick.CurveExponent, 0.3, 3.0);
                p.LeftStick.Sensitivity = ClampD(p.LeftStick.Sensitivity, 0.2, 2.0);
                p.RightStick.Deadzone = ClampD(p.RightStick.Deadzone, 0.0, 0.9);
                p.RightStick.AntiDeadzone = ClampD(p.RightStick.AntiDeadzone, 0.0, 0.5);
                p.RightStick.CurveExponent = ClampD(p.RightStick.CurveExponent, 0.3, 3.0);
                p.RightStick.Sensitivity = ClampD(p.RightStick.Sensitivity, 0.2, 2.0);
                p.StickActions.Threshold = ClampD(p.StickActions.Threshold, 0.1, 1.0);
                p.StickActions.ResetThreshold = ClampD(p.StickActions.ResetThreshold, 0.05, 0.95);
                p.AutoSprintThreshold = ClampD(p.AutoSprintThreshold, 0.65, 0.98);
                if (string.IsNullOrEmpty(p.AutoSprintButton)) p.AutoSprintButton = "L3";
                if (p.TotalPlaySeconds < 0) p.TotalPlaySeconds = 0;
                if (p.TotalButtonPresses < 0) p.TotalButtonPresses = 0;
            }
            if (string.IsNullOrEmpty(PinnedProfileName) || FindProfile(PinnedProfileName) == null)
            {
                PinnedProfileName = "Default";
            }
        }

        public ControllerProfile FindProfile(string name)
        {
            if (Profiles == null || string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < Profiles.Count; i++)
            {
                if (Profiles[i] != null && string.Equals(Profiles[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return Profiles[i];
                }
            }
            return null;
        }

        public AppConfig Clone()
        {
            var c = new AppConfig();
            c.VendorId = VendorId;
            c.ProductId = ProductId;
            c.AutoDetectGenericGamepads = AutoDetectGenericGamepads;
            c.MaxControllers = MaxControllers;
            c.TwinUsbDualPort = TwinUsbDualPort;
            c.HardwareRumbleMax = HardwareRumbleMax;
            c.RumbleTransport = RumbleTransport;
            c.RumblePacketMode = RumblePacketMode;
            c.RumbleKeepAliveMs = RumbleKeepAliveMs;
            c.StuckRumbleTimeoutSec = StuckRumbleTimeoutSec;
            c.IdleTimeoutMinutes = IdleTimeoutMinutes;
            c.AutoSwitchProfiles = AutoSwitchProfiles;
            c.AutoCreateGameProfiles = AutoCreateGameProfiles;
            c.AutoPickDs4ForPsGames = AutoPickDs4ForPsGames;
            c.ShowInputOverlay = ShowInputOverlay;
            c.InputOverlayPosition = InputOverlayPosition;
            c.PinnedProfileName = PinnedProfileName;
            c.HidHideEnabled = HidHideEnabled;
            c.ShowTrayIcon = ShowTrayIcon;
            c.StartMinimized = StartMinimized;
            c.MinimizeToTrayOnMinimize = MinimizeToTrayOnMinimize;
            c.ShowHudOverlay = ShowHudOverlay;
            c.HudPosition = HudPosition;
            c.AudioCuesEnabled = AudioCuesEnabled;
            c.FirstRunSetupDone = FirstRunSetupDone;
            c.VerboseRumbleLogging = VerboseRumbleLogging;
            c.ScanFolders = new List<string>(ScanFolders != null ? ScanFolders : new List<string>());
            c.Mapping = Mapping != null ? Mapping.Clone() : new ButtonMappingConfig();
            c.Profiles = new List<ControllerProfile>();
            if (Profiles != null)
            {
                for (int i = 0; i < Profiles.Count; i++)
                {
                    if (Profiles[i] != null) c.Profiles.Add(Profiles[i].Clone());
                }
            }
            c.EnsureDefaults();
            return c;
        }

        public static AppConfig Load(string path)
        {
            var cfg = new AppConfig();
            try
            {
                if (!File.Exists(path))
                {
                    cfg.EnsureDefaults();
                    return cfg;
                }
                string json = File.ReadAllText(path, Encoding.UTF8);
                var ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 4 * 1024 * 1024;
                var dict = ser.Deserialize<Dictionary<string, object>>(json);
                if (dict == null)
                {
                    cfg.EnsureDefaults();
                    return cfg;
                }

                // v2 format has "Profiles"; v1 does not -> migrate cleanly
                if (dict.ContainsKey("Profiles"))
                {
                    AppConfig loaded = ser.Deserialize<AppConfig>(json);
                    if (loaded != null)
                    {
                        loaded.EnsureDefaults();
                        return loaded;
                    }
                }
                else
                {
                    cfg.EnsureDefaults();
                    ControllerProfile def = cfg.FindProfile("Default");
                    object v;
                    if (dict.TryGetValue("VendorId", out v) && v != null) cfg.VendorId = Convert.ToString(v);
                    if (dict.TryGetValue("ProductId", out v) && v != null) cfg.ProductId = Convert.ToString(v);
                    if (dict.TryGetValue("AutoDetectGenericGamepads", out v) && v != null) cfg.AutoDetectGenericGamepads = Convert.ToBoolean(v);
                    if (dict.TryGetValue("HardwareRumbleMax", out v) && v != null) cfg.HardwareRumbleMax = Convert.ToInt32(v);
                    if (dict.TryGetValue("RumbleTransport", out v) && v != null) cfg.RumbleTransport = Convert.ToString(v);
                    if (dict.TryGetValue("RumblePacketMode", out v) && v != null) cfg.RumblePacketMode = Convert.ToInt32(v);
                    if (dict.TryGetValue("RumbleKeepAliveMs", out v) && v != null) cfg.RumbleKeepAliveMs = Convert.ToInt32(v);
                    if (dict.TryGetValue("DeadzoneLeft", out v) && v != null) def.LeftStick.Deadzone = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (dict.TryGetValue("DeadzoneRight", out v) && v != null) def.RightStick.Deadzone = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (dict.TryGetValue("GameRumbleEnabled", out v) && v != null) def.GameRumbleEnabled = Convert.ToBoolean(v);
                    if (dict.TryGetValue("GameRumbleFloor", out v) && v != null) def.GameRumbleFloor = Convert.ToInt32(v);
                    if (dict.TryGetValue("GameRumbleScale", out v) && v != null) def.GameRumbleScale = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (dict.TryGetValue("GameRumbleMirrorBothMotors", out v) && v != null) def.GameRumbleMirrorBothMotors = Convert.ToBoolean(v);
                    if (dict.TryGetValue("ClickRumbleEnabled", out v) && v != null) def.ClickRumbleEnabled = Convert.ToBoolean(v);
                    if (dict.TryGetValue("ClickRumbleIntensity", out v) && v != null)
                    {
                        int inten = Convert.ToInt32(v);
                        def.FaceButtons.Intensity = inten;
                        def.ShoulderButtons.Intensity = inten;
                        def.Triggers.PressIntensity = inten;
                    }
                    if (dict.TryGetValue("ClickRumbleDurationMs", out v) && v != null)
                    {
                        int dur = Convert.ToInt32(v);
                        def.FaceButtons.DurationMs = dur;
                        def.ShoulderButtons.DurationMs = dur;
                        def.Triggers.PressDurationMs = dur;
                    }
                    if (dict.TryGetValue("ClickRumbleOnDpad", out v) && v != null) def.Dpad.Enabled = Convert.ToBoolean(v);
                    if (dict.TryGetValue("ClickRumbleOnTriggers", out v) && v != null) def.Triggers.Enabled = Convert.ToBoolean(v);
                    if (dict.TryGetValue("TriggerHoldRumbleEnabled", out v) && v != null) def.Triggers.HoldEnabled = Convert.ToBoolean(v);
                    if (dict.TryGetValue("TriggerHoldRumbleIntensity", out v) && v != null) def.Triggers.HoldIntensity = Convert.ToInt32(v);
                    if (dict.TryGetValue("StickActionRumbleEnabled", out v) && v != null) def.StickActions.Enabled = Convert.ToBoolean(v);
                    if (dict.TryGetValue("StickActionThreshold", out v) && v != null) def.StickActions.Threshold = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (dict.TryGetValue("StickActionResetThreshold", out v) && v != null) def.StickActions.ResetThreshold = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (dict.TryGetValue("StickActionDurationMs", out v) && v != null) def.StickActions.DurationMs = Convert.ToInt32(v);
                    cfg.EnsureDefaults();
                    return cfg;
                }
            }
            catch (Exception ex)
            {
                Logger.Log("WARN", "Failed to load config.json, using defaults: " + ex.Message);
            }
            cfg.EnsureDefaults();
            return cfg;
        }

        public void Save(string path)
        {
            EnsureDefaults();
            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 4 * 1024 * 1024;
            string raw = ser.Serialize(this);
            string pretty = PrettyPrintJson(raw);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, pretty, Encoding.UTF8);
        }

        public static string PrettyPrintJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return "{}";
            var sb = new StringBuilder(json.Length * 2);
            int indent = 0;
            bool inQuotes = false;
            bool escape = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escape)
                {
                    sb.Append(ch);
                    escape = false;
                    continue;
                }
                if (ch == '\\' && inQuotes)
                {
                    sb.Append(ch);
                    escape = true;
                    continue;
                }
                if (ch == '"')
                {
                    sb.Append(ch);
                    inQuotes = !inQuotes;
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }
                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    // Keep empty {} or [] on single line
                    int next = i + 1;
                    while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
                    if (next < json.Length && ((ch == '{' && json[next] == '}') || (ch == '[' && json[next] == ']')))
                    {
                        sb.Append(json[next]);
                        i = next;
                        continue;
                    }
                    sb.Append(Environment.NewLine);
                    indent++;
                    sb.Append(' ', indent * 2);
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.Append(Environment.NewLine);
                    indent = Math.Max(0, indent - 1);
                    sb.Append(' ', indent * 2);
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(',');
                    sb.Append(Environment.NewLine);
                    sb.Append(' ', indent * 2);
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            sb.Append(Environment.NewLine);
            return sb.ToString();
        }

        private static int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        private static double ClampD(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }

    public sealed class ControllerTelemetry
    {
        public int SlotIndex;
        public bool Connected;
        public bool Standby;
        public string DevicePath = "";
        public string InstanceId = "";
        public int XInputUserIndex = -1;
        public string ActiveProfileName = "Default";
        public string ForegroundProcess = "";

        public ushort RawButtonsMask;
        public ushort XusbButtons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LX;
        public short LY;
        public short RX;
        public short RY;

        public byte RawLX = 128;
        public byte RawLY = 128;
        public byte RawRX = 128;
        public byte RawRY = 128;
        public int CenterOffsetLX;
        public int CenterOffsetLY;
        public int CenterOffsetRX;
        public int CenterOffsetRY;

        public byte GameLarge;
        public byte GameSmall;
        public byte OutStrong;
        public byte OutWeak;

        public bool ClickRumbleActive = true;
        public bool GameBoostActive = true;
        public bool TurboActive = false;
        public int MasterRumblePercent = 100;
        public int PacketMode = 0;
        public string Transport = "both";
        public string EmulationTarget = "Xbox360";
        public byte AudioBassLevel = 0;
        public bool DesktopModeActive = false;
        public bool AimDampenerActive = false;
        public bool AutoSilenced = false;
        public string ActiveMacroName = "";
        public double PollingRateHz = 0.0;
        public double AvgLatencyMs = 0.0;
        public double JitterMs = 0.0;
        public double[] RecentLatenciesMs = new double[0];
        public double IdleDriftLeft = 0.0;
        public double IdleDriftRight = 0.0;
        public int Ds4ColorR = 59;
        public int Ds4ColorG = 130;
        public int Ds4ColorB = 246;

        public ControllerTelemetry Clone()
        {
            ControllerTelemetry c = (ControllerTelemetry)MemberwiseClone();
            if (RecentLatenciesMs != null)
            {
                c.RecentLatenciesMs = (double[])RecentLatenciesMs.Clone();
            }
            return c;
        }
    }
}
