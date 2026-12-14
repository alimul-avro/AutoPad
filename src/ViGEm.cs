using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AutoPad
{
    internal interface IViGEmTarget : IDisposable
    {
        uint SerialNo { get; }
        int LedNumber { get; }
        bool IsConnected { get; }
        string TargetKind { get; }
        event Action<byte, byte, byte> FeedbackReceived;
        bool Connect(out string error);
        bool SubmitXboxState(ViGEmX360Target.XUSB_REPORT report, out int err);
    }

    internal static class ViGEmIoctl
    {
        public const uint IOCTL_VIGEM_PLUGIN_TARGET        = 0x002AA004u;
        public const uint IOCTL_VIGEM_UNPLUG_TARGET        = 0x002AA008u;
        public const uint IOCTL_VIGEM_CHECK_VERSION        = 0x002AA00Cu;
        public const uint IOCTL_VIGEM_WAIT_DEVICE_READY    = 0x002AA010u;
        public const uint IOCTL_XUSB_REQUEST_NOTIFICATION  = 0x002AE804u;
        public const uint IOCTL_XUSB_SUBMIT_REPORT         = 0x002AA808u;
        public const uint IOCTL_DS4_SUBMIT_REPORT          = 0x002AA80Cu;
        public const uint IOCTL_DS4_REQUEST_NOTIFICATION   = 0x002AE810u;

        [StructLayout(LayoutKind.Sequential)]
        public struct VIGEM_CHECK_VERSION
        {
            public uint Size;
            public uint Version;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct VIGEM_PLUGIN_TARGET
        {
            public uint Size;
            public uint SerialNo;
            public uint TargetType;
            public ushort VendorId;
            public ushort ProductId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct VIGEM_WAIT_DEVICE_READY
        {
            public uint Size;
            public uint SerialNo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct VIGEM_UNPLUG_TARGET
        {
            public uint Size;
            public uint SerialNo;
        }

        public static bool SendStruct<T>(SafeFileHandle h, uint ioctl, T data, out int err) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(data, buf, false);
                uint bytes;
                return Native.OverlappedIoControl(h, ioctl, buf, (uint)size, IntPtr.Zero, 0, out bytes, out err);
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
    }

    internal sealed class ViGEmX360Target : IViGEmTarget
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct XUSB_REPORT
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XUSB_SUBMIT_REPORT
        {
            public uint Size;
            public uint SerialNo;
            public XUSB_REPORT Report;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XUSB_REQUEST_NOTIFICATION
        {
            public uint Size;
            public uint SerialNo;
            public byte LargeMotor;
            public byte SmallMotor;
            public byte LedNumber;
            public byte Pad;
        }

        private readonly uint _serialNo;
        private SafeFileHandle _busHandle;
        private bool _pluggedIn;
        private volatile bool _disposing;
        private Thread _notifyThread;

        private readonly IntPtr _submitBuf;
        private readonly object _submitLock = new object();

        public uint SerialNo { get { return _serialNo; } }
        public int LedNumber { get; private set; }
        public bool IsConnected { get { return !_disposing && _pluggedIn && _busHandle != null && !_busHandle.IsInvalid; } }
        public string TargetKind { get { return "Xbox360"; } }

        public event Action<byte, byte, byte> FeedbackReceived;

        public ViGEmX360Target(uint serialNo)
        {
            _serialNo = serialNo;
            LedNumber = -1;
            _submitBuf = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(XUSB_SUBMIT_REPORT)));
        }

        public bool Connect(out string error)
        {
            error = null;
            List<Native.HidInterfaceEntry> entries = Native.EnumerateInterfaceEntries(Native.GUID_DEVINTERFACE_VIGEMBUS);
            if (entries.Count == 0)
            {
                error = "ViGEmBus device interface not found.";
                return false;
            }

            _busHandle = Native.CreateFile(
                entries[0].DevicePath,
                Native.GENERIC_READ | Native.GENERIC_WRITE,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero,
                Native.OPEN_EXISTING,
                Native.FILE_ATTRIBUTE_NORMAL | Native.FILE_FLAG_OVERLAPPED,
                IntPtr.Zero);

            if (_busHandle.IsInvalid)
            {
                error = "CreateFile on ViGEmBus failed: win32=" + Marshal.GetLastWin32Error();
                return false;
            }

            var ver = new ViGEmIoctl.VIGEM_CHECK_VERSION { Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_CHECK_VERSION)), Version = 0x0001u };
            int err;
            if (!ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_CHECK_VERSION, ver, out err))
            {
                error = "IOCTL_VIGEM_CHECK_VERSION failed: win32=" + err;
                return false;
            }

            var plug = new ViGEmIoctl.VIGEM_PLUGIN_TARGET
            {
                Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_PLUGIN_TARGET)),
                SerialNo = _serialNo,
                TargetType = 0,
                VendorId = 0x045E,
                ProductId = 0x028E
            };
            if (!ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_PLUGIN_TARGET, plug, out err))
            {
                error = "IOCTL_VIGEM_PLUGIN_TARGET failed: win32=" + err;
                return false;
            }
            _pluggedIn = true;
            Logger.Log("INFO", "ViGEmBus virtual Xbox 360 target plugged in (serial=" + _serialNo + ").");

            var ready = new ViGEmIoctl.VIGEM_WAIT_DEVICE_READY { Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_WAIT_DEVICE_READY)), SerialNo = _serialNo };
            ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_WAIT_DEVICE_READY, ready, out err);

            _notifyThread = new Thread(NotificationLoop);
            _notifyThread.IsBackground = true;
            _notifyThread.Name = "ViGEmX360Feedback_" + _serialNo;
            _notifyThread.Priority = ThreadPriority.AboveNormal;
            _notifyThread.Start();

            return true;
        }

        public bool SubmitXboxState(XUSB_REPORT report, out int err)
        {
            err = 0;
            if (_disposing || _busHandle == null || _busHandle.IsInvalid || !_pluggedIn) return false;

            var payload = new XUSB_SUBMIT_REPORT
            {
                Size = (uint)Marshal.SizeOf(typeof(XUSB_SUBMIT_REPORT)),
                SerialNo = _serialNo,
                Report = report
            };

            lock (_submitLock)
            {
                Marshal.StructureToPtr(payload, _submitBuf, false);
                uint bytes;
                return Native.OverlappedIoControl(_busHandle, ViGEmIoctl.IOCTL_XUSB_SUBMIT_REPORT, _submitBuf, payload.Size, IntPtr.Zero, 0, out bytes, out err);
            }
        }

        private void NotificationLoop()
        {
            int size = Marshal.SizeOf(typeof(XUSB_REQUEST_NOTIFICATION));
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                while (!_disposing && _busHandle != null && !_busHandle.IsInvalid && _pluggedIn)
                {
                    var req = new XUSB_REQUEST_NOTIFICATION { Size = (uint)size, SerialNo = _serialNo };
                    Marshal.StructureToPtr(req, buf, false);

                    uint bytes;
                    int err;
                    bool ok = Native.OverlappedIoControl(_busHandle, ViGEmIoctl.IOCTL_XUSB_REQUEST_NOTIFICATION, buf, (uint)size, buf, (uint)size, out bytes, out err);
                    if (!ok)
                    {
                        if (_disposing || err == Native.ERROR_OPERATION_ABORTED) break;
                        Thread.Sleep(50);
                        continue;
                    }

                    var res = (XUSB_REQUEST_NOTIFICATION)Marshal.PtrToStructure(buf, typeof(XUSB_REQUEST_NOTIFICATION));
                    LedNumber = res.LedNumber;
                    Action<byte, byte, byte> handler = FeedbackReceived;
                    if (handler != null) handler(res.LargeMotor, res.SmallMotor, res.LedNumber);
                }
            }
            catch { }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        public void Dispose()
        {
            if (_disposing) return;
            _disposing = true;
            try
            {
                if (_busHandle != null && !_busHandle.IsInvalid)
                {
                    Native.CancelIoEx(_busHandle, IntPtr.Zero);
                    if (_pluggedIn)
                    {
                        var unplug = new ViGEmIoctl.VIGEM_UNPLUG_TARGET { Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_UNPLUG_TARGET)), SerialNo = _serialNo };
                        int err;
                        ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_UNPLUG_TARGET, unplug, out err);
                        _pluggedIn = false;
                        Logger.Log("INFO", "ViGEmBus Xbox 360 target unplugged (serial=" + _serialNo + ").");
                    }
                }
            }
            catch { }

            if (_notifyThread != null && _notifyThread.IsAlive) _notifyThread.Join(500);
            if (_busHandle != null) { _busHandle.Dispose(); _busHandle = null; }
            Marshal.FreeHGlobal(_submitBuf);
        }
    }

    internal sealed class ViGEmDs4Target : IViGEmTarget
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct DS4_REPORT
        {
            public byte bThumbLX;
            public byte bThumbLY;
            public byte bThumbRX;
            public byte bThumbRY;
            public ushort wButtons;
            public byte bSpecial;
            public byte bTriggerL;
            public byte bTriggerR;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DS4_SUBMIT_REPORT
        {
            public uint Size;
            public uint SerialNo;
            public DS4_REPORT Report;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DS4_REQUEST_NOTIFICATION
        {
            public uint Size;
            public uint SerialNo;
            public byte Reserved;
            public byte LargeMotor;
            public byte SmallMotor;
            public byte LightbarR;
            public byte LightbarG;
            public byte LightbarB;
            public byte FlashOn;
            public byte FlashOff;
        }

        private readonly uint _serialNo;
        private SafeFileHandle _busHandle;
        private bool _pluggedIn;
        private volatile bool _disposing;
        private Thread _notifyThread;
        private readonly IntPtr _submitBuf;
        private readonly object _submitLock = new object();
        private uint _submitSize = (uint)Marshal.SizeOf(typeof(DS4_SUBMIT_REPORT));

        public uint SerialNo { get { return _serialNo; } }
        public int LedNumber { get { return 0; } }
        public bool IsConnected { get { return !_disposing && _pluggedIn && _busHandle != null && !_busHandle.IsInvalid; } }
        public string TargetKind { get { return "DualShock4"; } }

        public event Action<byte, byte, byte> FeedbackReceived;

        public ViGEmDs4Target(uint serialNo)
        {
            _serialNo = serialNo;
            _submitBuf = Marshal.AllocHGlobal(32);
        }

        public bool Connect(out string error)
        {
            error = null;
            List<Native.HidInterfaceEntry> entries = Native.EnumerateInterfaceEntries(Native.GUID_DEVINTERFACE_VIGEMBUS);
            if (entries.Count == 0)
            {
                error = "ViGEmBus device interface not found.";
                return false;
            }

            _busHandle = Native.CreateFile(
                entries[0].DevicePath,
                Native.GENERIC_READ | Native.GENERIC_WRITE,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero,
                Native.OPEN_EXISTING,
                Native.FILE_ATTRIBUTE_NORMAL | Native.FILE_FLAG_OVERLAPPED,
                IntPtr.Zero);

            if (_busHandle.IsInvalid)
            {
                error = "CreateFile on ViGEmBus failed: win32=" + Marshal.GetLastWin32Error();
                return false;
            }

            var ver = new ViGEmIoctl.VIGEM_CHECK_VERSION { Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_CHECK_VERSION)), Version = 0x0001u };
            int err;
            if (!ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_CHECK_VERSION, ver, out err))
            {
                error = "IOCTL_VIGEM_CHECK_VERSION failed: win32=" + err;
                return false;
            }

            var plug = new ViGEmIoctl.VIGEM_PLUGIN_TARGET
            {
                Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_PLUGIN_TARGET)),
                SerialNo = _serialNo,
                TargetType = 2, // DualShock4Wired
                VendorId = 0x054C,
                ProductId = 0x05C4
            };
            if (!ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_PLUGIN_TARGET, plug, out err))
            {
                error = "IOCTL_VIGEM_PLUGIN_TARGET(DS4) failed: win32=" + err;
                return false;
            }
            _pluggedIn = true;
            Logger.Log("INFO", "ViGEmBus virtual DualShock 4 target plugged in (serial=" + _serialNo + ").");

            var ready = new ViGEmIoctl.VIGEM_WAIT_DEVICE_READY { Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_WAIT_DEVICE_READY)), SerialNo = _serialNo };
            ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_WAIT_DEVICE_READY, ready, out err);

            _notifyThread = new Thread(NotificationLoop);
            _notifyThread.IsBackground = true;
            _notifyThread.Name = "ViGEmDs4Feedback_" + _serialNo;
            _notifyThread.Priority = ThreadPriority.AboveNormal;
            _notifyThread.Start();

            return true;
        }

        public bool SubmitXboxState(ViGEmX360Target.XUSB_REPORT x, out int err)
        {
            err = 0;
            if (_disposing || _busHandle == null || _busHandle.IsInvalid || !_pluggedIn) return false;

            DS4_REPORT ds4 = TranslateFromXbox(x);

            lock (_submitLock)
            {
                var payload = new DS4_SUBMIT_REPORT { Size = _submitSize, SerialNo = _serialNo, Report = ds4 };
                Marshal.StructureToPtr(payload, _submitBuf, false);
                uint bytes;
                bool ok = Native.OverlappedIoControl(_busHandle, ViGEmIoctl.IOCTL_DS4_SUBMIT_REPORT, _submitBuf, _submitSize, IntPtr.Zero, 0, out bytes, out err);
                if (!ok && (err == 87 || err == 122) && _submitSize != 18)
                {
                    _submitSize = 18;
                    payload.Size = 18;
                    Marshal.StructureToPtr(payload, _submitBuf, false);
                    ok = Native.OverlappedIoControl(_busHandle, ViGEmIoctl.IOCTL_DS4_SUBMIT_REPORT, _submitBuf, 18, IntPtr.Zero, 0, out bytes, out err);
                }
                return ok;
            }
        }

        public static DS4_REPORT TranslateFromXbox(ViGEmX360Target.XUSB_REPORT x)
        {
            ushort xb = x.wButtons;
            // DPad low nibble: 0=N, 1=NE, 2=E, 3=SE, 4=S, 5=SW, 6=W, 7=NW, 8=None
            bool u = (xb & 0x0001) != 0;
            bool d = (xb & 0x0002) != 0;
            bool l = (xb & 0x0004) != 0;
            bool r = (xb & 0x0008) != 0;
            ushort dpad = 8;
            if (u && r) dpad = 1;
            else if (d && r) dpad = 3;
            else if (d && l) dpad = 5;
            else if (u && l) dpad = 7;
            else if (u) dpad = 0;
            else if (r) dpad = 2;
            else if (d) dpad = 4;
            else if (l) dpad = 6;

            ushort w = dpad;
            if ((xb & 0x4000) != 0) w |= (1 << 4);  // X -> Square
            if ((xb & 0x1000) != 0) w |= (1 << 5);  // A -> Cross
            if ((xb & 0x2000) != 0) w |= (1 << 6);  // B -> Circle
            if ((xb & 0x8000) != 0) w |= (1 << 7);  // Y -> Triangle
            if ((xb & 0x0100) != 0) w |= (1 << 8);  // LB -> L1
            if ((xb & 0x0200) != 0) w |= (1 << 9);  // RB -> R1
            if (x.bLeftTrigger > 0)  w |= (1 << 10); // LT -> L2 digital
            if (x.bRightTrigger > 0) w |= (1 << 11); // RT -> R2 digital
            if ((xb & 0x0020) != 0) w |= (1 << 12); // Back -> Share
            if ((xb & 0x0010) != 0) w |= (1 << 13); // Start -> Options
            if ((xb & 0x0040) != 0) w |= (1 << 14); // L3
            if ((xb & 0x0080) != 0) w |= (1 << 15); // R3

            return new DS4_REPORT
            {
                bThumbLX = AxisToByteX(x.sThumbLX),
                bThumbLY = AxisToByteY(x.sThumbLY),
                bThumbRX = AxisToByteX(x.sThumbRX),
                bThumbRY = AxisToByteY(x.sThumbRY),
                wButtons = w,
                bSpecial = (byte)((xb & 0x0400) != 0 ? 1 : 0),
                bTriggerL = x.bLeftTrigger,
                bTriggerR = x.bRightTrigger
            };
        }

        private static byte AxisToByteX(short v)
        {
            int b = (v + 32768) >> 8;
            return (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
        }

        private static byte AxisToByteY(short v)
        {
            int inv = -v;
            int b = (inv + 32768) >> 8;
            return (byte)(b < 0 ? 0 : (b > 255 ? 255 : b));
        }

        private void NotificationLoop()
        {
            int size = Marshal.SizeOf(typeof(DS4_REQUEST_NOTIFICATION));
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                while (!_disposing && _busHandle != null && !_busHandle.IsInvalid && _pluggedIn)
                {
                    var req = new DS4_REQUEST_NOTIFICATION { Size = (uint)size, SerialNo = _serialNo };
                    Marshal.StructureToPtr(req, buf, false);

                    uint bytes;
                    int err;
                    bool ok = Native.OverlappedIoControl(_busHandle, ViGEmIoctl.IOCTL_DS4_REQUEST_NOTIFICATION, buf, (uint)size, buf, (uint)size, out bytes, out err);
                    if (!ok)
                    {
                        if (_disposing || err == Native.ERROR_OPERATION_ABORTED) break;
                        Thread.Sleep(50);
                        continue;
                    }

                    var res = (DS4_REQUEST_NOTIFICATION)Marshal.PtrToStructure(buf, typeof(DS4_REQUEST_NOTIFICATION));
                    Action<byte, byte, byte> handler = FeedbackReceived;
                    if (handler != null) handler(res.LargeMotor, res.SmallMotor, 0);
                }
            }
            catch { }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        public void Dispose()
        {
            if (_disposing) return;
            _disposing = true;
            try
            {
                if (_busHandle != null && !_busHandle.IsInvalid)
                {
                    Native.CancelIoEx(_busHandle, IntPtr.Zero);
                    if (_pluggedIn)
                    {
                        var unplug = new ViGEmIoctl.VIGEM_UNPLUG_TARGET { Size = (uint)Marshal.SizeOf(typeof(ViGEmIoctl.VIGEM_UNPLUG_TARGET)), SerialNo = _serialNo };
                        int err;
                        ViGEmIoctl.SendStruct(_busHandle, ViGEmIoctl.IOCTL_VIGEM_UNPLUG_TARGET, unplug, out err);
                        _pluggedIn = false;
                        Logger.Log("INFO", "ViGEmBus DualShock 4 target unplugged (serial=" + _serialNo + ").");
                    }
                }
            }
            catch { }

            if (_notifyThread != null && _notifyThread.IsAlive) _notifyThread.Join(500);
            if (_busHandle != null) { _busHandle.Dispose(); _busHandle = null; }
            Marshal.FreeHGlobal(_submitBuf);
        }
    }
}
