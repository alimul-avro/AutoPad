using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace AutoPad
{
    internal static class WinInputSender
    {
        public static readonly string[] AvailableActions = new string[]
        {
            "VolumeUp",
            "VolumeDown",
            "VolumeMute",
            "MediaPlayPause",
            "MediaNext",
            "MediaPrev",
            "QuickSave_F5",
            "QuickLoad_F9",
            "Screenshot",
            "F12_SteamShot",
            "DiscordMute",
            "AltTab",
            "Esc",
            "Enter",
            "Space",
            "Tab",
            "Key_E",
            "Key_F",
            "Key_M",
            "Key_I",
            "Ctrl_S",
            "WinG"
        };

        private const int INPUT_MOUSE = 0;
        private const int INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public int type;
            public INPUTUNION u;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        public static void ExecuteAction(string actionName)
        {
            if (string.IsNullOrEmpty(actionName)) return;
            if (actionName == "VolumeUp") TapKey(0xAF);
            else if (actionName == "VolumeDown") TapKey(0xAE);
            else if (actionName == "VolumeMute") TapKey(0xAD);
            else if (actionName == "MediaPlayPause") TapKey(0xB3);
            else if (actionName == "MediaNext") TapKey(0xB0);
            else if (actionName == "MediaPrev") TapKey(0xB1);
            else if (actionName == "QuickSave_F5") TapKey(0x74);
            else if (actionName == "QuickLoad_F9") TapKey(0x78);
            else if (actionName == "Screenshot") TapChord(0x5B, 0x2C); // Win + PrintScreen
            else if (actionName == "F12_SteamShot") TapKey(0x7B);    // F12
            else if (actionName == "DiscordMute") TapTripleChord(0x11, 0x10, 0x4D); // Ctrl + Shift + M
            else if (actionName == "AltTab") TapChord(0x12, 0x09);     // Alt + Tab
            else if (actionName == "Esc") TapKey(0x1B);
            else if (actionName == "Enter") TapKey(0x0D);
            else if (actionName == "Space") TapKey(0x20);
            else if (actionName == "Tab") TapKey(0x09);
            else if (actionName == "Key_E") TapKey(0x45);
            else if (actionName == "Key_F") TapKey(0x46);
            else if (actionName == "Key_M") TapKey(0x4D);
            else if (actionName == "Key_I") TapKey(0x49);
            else if (actionName == "Ctrl_S") TapChord(0x11, 0x53);     // Ctrl + S
            else if (actionName == "WinG") TapChord(0x5B, 0x47);       // Win + G
        }

        private static void TapTripleChord(ushort mod1Vk, ushort mod2Vk, ushort keyVk)
        {
            var inputs = new INPUT[6];
            inputs[0].type = INPUT_KEYBOARD; inputs[0].u.ki.wVk = mod1Vk;
            inputs[1].type = INPUT_KEYBOARD; inputs[1].u.ki.wVk = mod2Vk;
            inputs[2].type = INPUT_KEYBOARD; inputs[2].u.ki.wVk = keyVk;
            inputs[3].type = INPUT_KEYBOARD; inputs[3].u.ki.wVk = keyVk; inputs[3].u.ki.dwFlags = KEYEVENTF_KEYUP;
            inputs[4].type = INPUT_KEYBOARD; inputs[4].u.ki.wVk = mod2Vk; inputs[4].u.ki.dwFlags = KEYEVENTF_KEYUP;
            inputs[5].type = INPUT_KEYBOARD; inputs[5].u.ki.wVk = mod1Vk; inputs[5].u.ki.dwFlags = KEYEVENTF_KEYUP;
            SendInput(6, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void TapKey(ushort vk)
        {
            var inputs = new INPUT[2];
            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].u.ki.wVk = vk;
            inputs[1].type = INPUT_KEYBOARD;
            inputs[1].u.ki.wVk = vk;
            inputs[1].u.ki.dwFlags = KEYEVENTF_KEYUP;
            SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static void TapChord(ushort modVk, ushort keyVk)
        {
            var inputs = new INPUT[4];
            inputs[0].type = INPUT_KEYBOARD; inputs[0].u.ki.wVk = modVk;
            inputs[1].type = INPUT_KEYBOARD; inputs[1].u.ki.wVk = keyVk;
            inputs[2].type = INPUT_KEYBOARD; inputs[2].u.ki.wVk = keyVk; inputs[2].u.ki.dwFlags = KEYEVENTF_KEYUP;
            inputs[3].type = INPUT_KEYBOARD; inputs[3].u.ki.wVk = modVk; inputs[3].u.ki.dwFlags = KEYEVENTF_KEYUP;
            SendInput(4, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void MoveMouseRelative(int dx, int dy)
        {
            if (dx == 0 && dy == 0) return;
            var inp = new INPUT[1];
            inp[0].type = INPUT_MOUSE;
            inp[0].u.mi.dx = dx;
            inp[0].u.mi.dy = dy;
            inp[0].u.mi.dwFlags = MOUSEEVENTF_MOVE;
            SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void SendMouseButton(int which, bool down)
        {
            uint flag = 0;
            if (which == 0) flag = down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP;
            else if (which == 1) flag = down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP;
            else if (which == 2) flag = down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP;
            if (flag == 0) return;

            var inp = new INPUT[1];
            inp[0].type = INPUT_MOUSE;
            inp[0].u.mi.dwFlags = flag;
            SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void SendMouseWheel(int delta)
        {
            if (delta == 0) return;
            var inp = new INPUT[1];
            inp[0].type = INPUT_MOUSE;
            inp[0].u.mi.mouseData = unchecked((uint)delta);
            inp[0].u.mi.dwFlags = MOUSEEVENTF_WHEEL;
            SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
        }
    }

    internal sealed class ShiftLayerProcessor
    {
        private ushort _prevButtons;

        public ushort Process(ControllerProfile prof, ushort currentButtons, bool dryRun, out bool firedAction, out string lastActionName)
        {
            firedAction = false;
            lastActionName = string.Empty;

            if (prof == null || !prof.ShiftLayerEnabled || prof.ShiftBindings == null || prof.ShiftBindings.Count == 0)
            {
                _prevButtons = currentButtons;
                return 0;
            }

            ushort modMask = ButtonNameToXusbMask(prof.ShiftModifier);
            if (modMask == 0 || (currentButtons & modMask) == 0)
            {
                _prevButtons = currentButtons;
                return 0;
            }

            ushort rising = (ushort)(currentButtons & ~_prevButtons);
            _prevButtons = currentButtons;

            ushort suppressMask = 0;
            for (int i = 0; i < prof.ShiftBindings.Count; i++)
            {
                ShiftBinding b = prof.ShiftBindings[i];
                if (b == null) continue;
                ushort bMask = ButtonNameToXusbMask(b.Button);
                if (bMask == 0) continue;
                if ((currentButtons & bMask) != 0)
                {
                    suppressMask |= bMask;
                }
                if ((rising & bMask) != 0)
                {
                    firedAction = true;
                    lastActionName = b.Action;
                    if (!dryRun)
                    {
                        WinInputSender.ExecuteAction(b.Action);
                    }
                    Logger.Log("INFO", string.Format("ShiftLayer executed {0}+{1} -> {2}", prof.ShiftModifier, b.Button, b.Action));
                }
            }
            return suppressMask;
        }

        public static ushort ButtonNameToXusbMask(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name == "A") return 0x1000;
            if (name == "B") return 0x2000;
            if (name == "X") return 0x4000;
            if (name == "Y") return 0x8000;
            if (name == "LB") return 0x0100;
            if (name == "RB") return 0x0200;
            if (name == "Back") return 0x0020;
            if (name == "Start") return 0x0010;
            if (name == "L3") return 0x0040;
            if (name == "R3") return 0x0080;
            if (name == "DPAD_UP" || name == "UP") return 0x0001;
            if (name == "DPAD_DOWN" || name == "DOWN") return 0x0002;
            if (name == "DPAD_LEFT" || name == "LEFT") return 0x0004;
            if (name == "DPAD_RIGHT" || name == "RIGHT") return 0x0008;
            return 0;
        }
    }

    internal sealed class DesktopMouseProcessor
    {
        private static readonly HashSet<string> DesktopApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer.exe", "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe",
            "notepad.exe", "code.exe", "devenv.exe", "taskmgr.exe", "windowsterminal.exe"
        };

        private bool _prevL, _prevR, _prevM;
        private double _remX, _remY, _remScroll;
        private long _lastTickTicks;

        public static bool IsDesktopForeground(string procName)
        {
            return !string.IsNullOrEmpty(procName) && DesktopApps.Contains(procName);
        }

        public void Tick(ViGEmX360Target.XUSB_REPORT rep, int baseSpeed, bool dryRun, out int outDx, out int outDy)
        {
            outDx = 0;
            outDy = 0;

            long now = Stopwatch.GetTimestamp();
            double dtSec = _lastTickTicks == 0 ? 0.016 : (now - _lastTickTicks) / (double)Stopwatch.Frequency;
            if (dtSec > 0.08) dtSec = 0.08;
            _lastTickTicks = now;

            double speedMult = 1.0;
            if (rep.bLeftTrigger > 0) speedMult = 0.35;
            else if (rep.bRightTrigger > 0) speedMult = 1.8;

            double lx = rep.sThumbLX / 32768.0;
            double ly = rep.sThumbLY / 32768.0;
            if (Math.Abs(lx) < 0.08) lx = 0;
            if (Math.Abs(ly) < 0.08) ly = 0;

            double vx = lx * baseSpeed * 60.0 * speedMult * dtSec;
            double vy = -ly * baseSpeed * 60.0 * speedMult * dtSec;
            _remX += vx;
            _remY += vy;
            outDx = (int)Math.Truncate(_remX);
            outDy = (int)Math.Truncate(_remY);
            _remX -= outDx;
            _remY -= outDy;

            if (!dryRun && (outDx != 0 || outDy != 0))
            {
                WinInputSender.MoveMouseRelative(outDx, outDy);
            }

            // Right stick Y -> scroll wheel
            double ry = rep.sThumbRY / 32768.0;
            if (Math.Abs(ry) > 0.15)
            {
                _remScroll += ry * 320.0 * dtSec;
                int wheel = (int)Math.Truncate(_remScroll);
                _remScroll -= wheel;
                if (!dryRun && wheel != 0) WinInputSender.SendMouseWheel(wheel);
            }
            else
            {
                _remScroll = 0;
            }

            bool curL = (rep.wButtons & 0x1000) != 0; // A -> Left Click
            bool curR = (rep.wButtons & 0x2000) != 0; // B -> Right Click
            bool curM = (rep.wButtons & 0x4000) != 0; // X -> Middle Click

            if (!dryRun)
            {
                if (curL != _prevL) WinInputSender.SendMouseButton(0, curL);
                if (curR != _prevR) WinInputSender.SendMouseButton(1, curR);
                if (curM != _prevM) WinInputSender.SendMouseButton(2, curM);
            }
            _prevL = curL;
            _prevR = curR;
            _prevM = curM;
        }

        public void ReleaseAll(bool dryRun)
        {
            if (!dryRun)
            {
                if (_prevL) WinInputSender.SendMouseButton(0, false);
                if (_prevR) WinInputSender.SendMouseButton(1, false);
                if (_prevM) WinInputSender.SendMouseButton(2, false);
            }
            _prevL = false; _prevR = false; _prevM = false;
        }
    }

    internal sealed class MacroRunner : IDisposable
    {
        private readonly object _lock = new object();
        private volatile bool _running;
        private Thread _thread;
        private string _activeMacroName = string.Empty;
        private ushort _overlayButtons;
        private byte _overlayLT;
        private byte _overlayRT;

        public event Action OverlayChanged;

        public bool IsRunning { get { return _running; } }
        public string ActiveMacroName { get { lock (_lock) { return _activeMacroName; } } }

        public void ApplyOverlay(ref ViGEmX360Target.XUSB_REPORT rep)
        {
            lock (_lock)
            {
                rep.wButtons = (ushort)(rep.wButtons | _overlayButtons);
                if (_overlayLT > rep.bLeftTrigger) rep.bLeftTrigger = _overlayLT;
                if (_overlayRT > rep.bRightTrigger) rep.bRightTrigger = _overlayRT;
            }
        }

        public void Trigger(MacroDefinition macro)
        {
            if (macro == null || macro.Steps == null || macro.Steps.Count == 0) return;
            if (_running) return;

            MacroDefinition copy = macro.Clone();
            _running = true;
            lock (_lock) { _activeMacroName = copy.Name; }

            _thread = new Thread(delegate()
            {
                try
                {
                    Logger.Log("INFO", "Macro started: " + copy.Name);
                    for (int i = 0; i < copy.Steps.Count && _running; i++)
                    {
                        MacroStep st = copy.Steps[i];
                        SetButtonOverlay(st.Button, true);
                        Thread.Sleep(Math.Max(15, st.HoldMs));
                        SetButtonOverlay(st.Button, false);
                        if (st.DelayAfterMs > 0 && _running)
                        {
                            Thread.Sleep(st.DelayAfterMs);
                        }
                    }
                }
                catch { }
                finally
                {
                    lock (_lock)
                    {
                        _overlayButtons = 0;
                        _overlayLT = 0;
                        _overlayRT = 0;
                        _activeMacroName = string.Empty;
                    }
                    _running = false;
                    Action cb = OverlayChanged;
                    if (cb != null) cb();
                }
            });
            _thread.IsBackground = true;
            _thread.Name = "MacroRunnerThread";
            _thread.Start();
        }

        private void SetButtonOverlay(string btn, bool down)
        {
            ushort mask = ShiftLayerProcessor.ButtonNameToXusbMask(btn);
            lock (_lock)
            {
                if (btn == "LT") _overlayLT = (byte)(down ? 255 : 0);
                else if (btn == "RT") _overlayRT = (byte)(down ? 255 : 0);
                else if (mask != 0)
                {
                    if (down) _overlayButtons = (ushort)(_overlayButtons | mask);
                    else _overlayButtons = (ushort)(_overlayButtons & ~mask);
                }
            }
            Action cb = OverlayChanged;
            if (cb != null) cb();
        }

        public static bool MatchesChord(string chord, ushort wButtons, byte lt, byte rt)
        {
            if (string.IsNullOrEmpty(chord)) return false;
            string[] parts = chord.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (p == "LT") { if (lt == 0) return false; }
                else if (p == "RT") { if (rt == 0) return false; }
                else
                {
                    ushort m = ShiftLayerProcessor.ButtonNameToXusbMask(p);
                    if (m == 0 || (wButtons & m) == 0) return false;
                }
            }
            return true;
        }

        public void Dispose()
        {
            _running = false;
            if (_thread != null && _thread.IsAlive) _thread.Join(300);
        }
    }

    internal static class RemapProcessor
    {
        public static ViGEmX360Target.XUSB_REPORT Apply(ViGEmX360Target.XUSB_REPORT src, ButtonRemapConfig remap)
        {
            if (remap == null) return src;
            var dst = new ViGEmX360Target.XUSB_REPORT();
            // Keep D-Pad as-is (bits 0..3)
            dst.wButtons = (ushort)(src.wButtons & 0x000F);

            if (remap.SwapSticks)
            {
                dst.sThumbLX = src.sThumbRX;
                dst.sThumbLY = src.sThumbRY;
                dst.sThumbRX = src.sThumbLX;
                dst.sThumbRY = src.sThumbLY;
            }
            else
            {
                dst.sThumbLX = src.sThumbLX;
                dst.sThumbLY = src.sThumbLY;
                dst.sThumbRX = src.sThumbRX;
                dst.sThumbRY = src.sThumbRY;
            }

            string[] keys = ButtonRemapConfig.RemapKeys;
            for (int i = 0; i < keys.Length; i++)
            {
                string srcName = keys[i];
                if (!IsButtonActive(src, srcName)) continue;
                string tgtName = remap.GetTarget(srcName);
                if (!string.IsNullOrEmpty(tgtName) && tgtName != "None")
                {
                    SetButtonActive(ref dst, tgtName);
                }
            }
            return dst;
        }

        public static bool IsButtonActive(ViGEmX360Target.XUSB_REPORT r, string name)
        {
            if (name == "LT") return r.bLeftTrigger > 0;
            if (name == "RT") return r.bRightTrigger > 0;
            ushort m = ShiftLayerProcessor.ButtonNameToXusbMask(name);
            return m != 0 && (r.wButtons & m) != 0;
        }

        public static void SetButtonActive(ref ViGEmX360Target.XUSB_REPORT r, string name)
        {
            if (name == "LT") r.bLeftTrigger = 255;
            else if (name == "RT") r.bRightTrigger = 255;
            else
            {
                ushort m = ShiftLayerProcessor.ButtonNameToXusbMask(name);
                if (m != 0) r.wButtons = (ushort)(r.wButtons | m);
            }
        }

        public static void ClearButtonActive(ref ViGEmX360Target.XUSB_REPORT r, string name)
        {
            if (name == "LT") r.bLeftTrigger = 0;
            else if (name == "RT") r.bRightTrigger = 0;
            else
            {
                ushort m = ShiftLayerProcessor.ButtonNameToXusbMask(name);
                if (m != 0) r.wButtons = (ushort)(r.wButtons & ~m);
            }
        }
    }

    internal sealed class DualActionProcessor
    {
        private sealed class State
        {
            public int Phase; // 0=Idle, 1=Pressed1, 2=WaitSecondTap, 3=Holding, 4=DoubleTapWaitRelease
            public long DownMs;
            public long ReleaseMs;
            public string ActivePulseBtn;
            public long PulseUntilMs;
        }

        private readonly Dictionary<string, State> _states = new Dictionary<string, State>(StringComparer.OrdinalIgnoreCase);

        public bool HasPendingTimers()
        {
            foreach (KeyValuePair<string, State> kv in _states)
            {
                if (kv.Value.Phase != 0 || kv.Value.ActivePulseBtn != null) return true;
            }
            return false;
        }

        public void Process(ControllerProfile prof, long nowMs, ref ViGEmX360Target.XUSB_REPORT rep)
        {
            if (prof == null || !prof.DualActionsEnabled || prof.DualActions == null) return;

            for (int i = 0; i < prof.DualActions.Count; i++)
            {
                DualActionBinding b = prof.DualActions[i];
                if (b == null || !b.Enabled || string.IsNullOrEmpty(b.SourceButton)) continue;

                State st;
                if (!_states.TryGetValue(b.SourceButton, out st))
                {
                    st = new State();
                    _states[b.SourceButton] = st;
                }

                bool physDown = RemapProcessor.IsButtonActive(rep, b.SourceButton);
                // Suppress raw source so Tap/Hold/DoubleTap controls output cleanly
                RemapProcessor.ClearButtonActive(ref rep, b.SourceButton);

                if (st.Phase == 0)
                {
                    if (physDown)
                    {
                        st.Phase = 1;
                        st.DownMs = nowMs;
                    }
                }
                else if (st.Phase == 1)
                {
                    if (!physDown)
                    {
                        if (string.IsNullOrEmpty(b.DoubleTapOutput) || b.DoubleTapOutput == "None")
                        {
                            FirePulse(st, b.TapOutput, nowMs, 90);
                            st.Phase = 0;
                        }
                        else
                        {
                            st.Phase = 2;
                            st.ReleaseMs = nowMs;
                        }
                    }
                    else if ((nowMs - st.DownMs) >= b.HoldThresholdMs)
                    {
                        st.Phase = 3;
                        if (!string.IsNullOrEmpty(b.HoldOutput) && b.HoldOutput != "None")
                            RemapProcessor.SetButtonActive(ref rep, b.HoldOutput);
                    }
                }
                else if (st.Phase == 2)
                {
                    if (physDown)
                    {
                        FirePulse(st, b.DoubleTapOutput, nowMs, 95);
                        st.Phase = 4; // stay suppressed without firing Hold until released
                    }
                    else if ((nowMs - st.ReleaseMs) >= b.DoubleTapWindowMs)
                    {
                        FirePulse(st, b.TapOutput, nowMs, 90);
                        st.Phase = 0;
                    }
                }
                else if (st.Phase == 3)
                {
                    if (!physDown)
                    {
                        st.Phase = 0;
                    }
                    else if (!string.IsNullOrEmpty(b.HoldOutput) && b.HoldOutput != "None")
                    {
                        RemapProcessor.SetButtonActive(ref rep, b.HoldOutput);
                    }
                }
                else if (st.Phase == 4)
                {
                    if (!physDown) st.Phase = 0;
                }

                if (st.ActivePulseBtn != null)
                {
                    if (nowMs < st.PulseUntilMs)
                    {
                        RemapProcessor.SetButtonActive(ref rep, st.ActivePulseBtn);
                    }
                    else
                    {
                        st.ActivePulseBtn = null;
                    }
                }
            }
        }

        private static void FirePulse(State st, string output, long nowMs, int durMs)
        {
            if (string.IsNullOrEmpty(output) || output == "None") return;
            st.ActivePulseBtn = output;
            st.PulseUntilMs = nowMs + durMs;
        }
    }
}
