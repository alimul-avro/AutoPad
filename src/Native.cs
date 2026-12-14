using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AutoPad
{
    internal static class Native
    {
        public const uint GENERIC_READ = 0x80000000u;
        public const uint GENERIC_WRITE = 0x40000000u;
        public const uint FILE_SHARE_READ = 0x00000001u;
        public const uint FILE_SHARE_WRITE = 0x00000002u;
        public const uint OPEN_EXISTING = 3u;
        public const uint FILE_ATTRIBUTE_NORMAL = 0x00000080u;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000u;

        public const uint DIGCF_PRESENT = 0x00000002u;
        public const uint DIGCF_DEVICEINTERFACE = 0x00000010u;

        public const int ERROR_IO_PENDING = 997;
        public const int ERROR_OPERATION_ABORTED = 995;

        public const int WM_DESTROY = 0x0002;
        public const int WM_ENDSESSION = 0x0016;
        public const int WM_TIMER = 0x0113;
        public const int WM_DEVICECHANGE = 0x0219;
        public const int WM_POWERBROADCAST = 0x0218;
        public const int WM_USER_STOP = 0x0401;
        public const int WM_USER_SHOWUI = 0x0402;

        public const int DBT_DEVICEARRIVAL = 0x8000;
        public const int DBT_DEVICEREMOVECOMPLETE = 0x8004;
        public const int DBT_DEVNODES_CHANGED = 0x0007;
        public const int DBT_DEVTYP_DEVICEINTERFACE = 5;
        public const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;

        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000u;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const uint TH32CS_SNAPMODULE = 0x00000008u;
        public const uint TH32CS_SNAPMODULE32 = 0x00000010u;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MODULEENTRY32
        {
            public uint dwSize;
            public uint th32ModuleID;
            public uint th32ProcessID;
            public uint GlblcntUsage;
            public uint ProccntUsage;
            public IntPtr modBaseAddr;
            public uint modBaseSize;
            public IntPtr hModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExePath;
        }

        public static readonly Guid GUID_DEVINTERFACE_HID = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");
        public static readonly Guid GUID_DEVINTERFACE_VIGEMBUS = new Guid("96E42B22-F5E9-42F8-B043-ED0F932F014F");

        public sealed class HidInterfaceEntry
        {
            public string DevicePath;
            public string InstanceId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVINFO_DATA
        {
            public int cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEV_BROADCAST_DEVICEINTERFACE
        {
            public int dbcc_size;
            public int dbcc_devicetype;
            public int dbcc_reserved;
            public Guid dbcc_classguid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1)]
            public string dbcc_name;
        }

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetAttributes(SafeFileHandle handle, ref HIDD_ATTRIBUTES attributes);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsedData);

        [DllImport("hid.dll")]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS caps);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetOutputReport(SafeFileHandle hidDeviceObject, byte[] reportBuffer, int reportBufferLength);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr detailData, uint detailDataSize, out uint requiredSize, ref SP_DEVINFO_DATA deviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr detailData, uint detailDataSize, out uint requiredSize, IntPtr deviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool SetupDiGetDeviceInstanceId(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, StringBuilder deviceInstanceId, int deviceInstanceIdSize, out int requiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle hFile, [Out] byte[] lpBuffer, uint nNumberOfBytesToRead, out uint lpNumberOfBytesRead, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle hFile, IntPtr lpBuffer, uint nNumberOfBytesToRead, out uint lpNumberOfBytesRead, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle hFile, [In] byte[] lpBuffer, uint nNumberOfBytesToWrite, out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool DeviceIoControl(SafeFileHandle hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize, IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle hFile, IntPtr lpOverlapped, out uint lpNumberOfBytesTransferred, bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle hFile, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint uPeriod);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr RegisterDeviceNotification(IntPtr hRecipient, ref DEV_BROADCAST_DEVICEINTERFACE notificationFilter, int flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterDeviceNotification(IntPtr handle);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool Module32First(IntPtr hSnapshot, ref MODULEENTRY32 lpme);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool Module32Next(IntPtr hSnapshot, ref MODULEENTRY32 lpme);

        [DllImport("user32.dll")]
        public static extern IntPtr GetThreadDesktop(uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool GetUserObjectInformation(IntPtr hObj, int nIndex, StringBuilder pvInfo, uint nLen, out uint lpnLengthNeeded);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static string GetCurrentDesktopName()
        {
            try
            {
                IntPtr desk = GetThreadDesktop(GetCurrentThreadId());
                if (desk == IntPtr.Zero) return "Unknown";
                var sb = new StringBuilder(256);
                uint needed;
                if (GetUserObjectInformation(desk, 2, sb, (uint)(sb.Capacity * 2), out needed))
                {
                    return sb.ToString();
                }
            }
            catch { }
            return "Unknown";
        }

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int val = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
            }
            catch { }
        }

        public static string GetForegroundProcessName()
        {
            string procName, fullPath;
            uint pid;
            IntPtr hwnd;
            GetForegroundProcessInfo(out procName, out fullPath, out pid, out hwnd);
            return procName;
        }

        public static void GetForegroundProcessInfo(out string procName, out string fullPath, out uint pid, out IntPtr hwnd)
        {
            procName = string.Empty;
            fullPath = string.Empty;
            pid = 0;
            hwnd = IntPtr.Zero;
            try
            {
                hwnd = GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return;
                IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc == IntPtr.Zero) return;
                try
                {
                    var sb = new StringBuilder(512);
                    uint sz = (uint)sb.Capacity;
                    if (QueryFullProcessImageName(hProc, 0, sb, ref sz))
                    {
                        fullPath = sb.ToString();
                        procName = System.IO.Path.GetFileName(fullPath);
                    }
                }
                finally
                {
                    CloseHandle(hProc);
                }
            }
            catch { }
        }

        public static void GetWindowDimensions(IntPtr hwnd, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (hwnd == IntPtr.Zero) return;
            try
            {
                RECT r;
                if (GetWindowRect(hwnd, out r))
                {
                    width = Math.Max(0, r.Right - r.Left);
                    height = Math.Max(0, r.Bottom - r.Top);
                }
            }
            catch { }
        }

        public static bool IsWindowFullscreen(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                int w, h;
                GetWindowDimensions(hwnd, out w, out h);
                System.Drawing.Rectangle bounds = System.Windows.Forms.Screen.FromHandle(hwnd).Bounds;
                if (bounds.Width <= 0 || bounds.Height <= 0) return false;
                return w >= (int)(bounds.Width * 0.95) && h >= (int)(bounds.Height * 0.95);
            }
            catch { return false; }
        }

        public static bool ProcessHasAnyModule(uint pid, HashSet<string> dllNames)
        {
            if (pid == 0 || dllNames == null || dllNames.Count == 0) return false;
            IntPtr snap = new IntPtr(-1);
            try
            {
                snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, pid);
                if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return false;
                var me = new MODULEENTRY32();
                me.dwSize = (uint)Marshal.SizeOf(typeof(MODULEENTRY32));
                if (!Module32First(snap, ref me)) return false;
                do
                {
                    if (!string.IsNullOrEmpty(me.szModule) && dllNames.Contains(me.szModule)) return true;
                }
                while (Module32Next(snap, ref me));
            }
            catch { }
            finally
            {
                if (snap != IntPtr.Zero && snap != new IntPtr(-1)) CloseHandle(snap);
            }
            return false;
        }

        public static List<HidInterfaceEntry> EnumerateInterfaceEntries(Guid interfaceGuid)
        {
            var result = new List<HidInterfaceEntry>();
            IntPtr set = SetupDiGetClassDevs(ref interfaceGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1)) return result;
            try
            {
                uint idx = 0;
                var ifData = new SP_DEVICE_INTERFACE_DATA();
                ifData.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                while (SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref interfaceGuid, idx++, ref ifData))
                {
                    uint req = 0;
                    SetupDiGetDeviceInterfaceDetail(set, ref ifData, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req == 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal((int)req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        var devInfo = new SP_DEVINFO_DATA();
                        devInfo.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                        if (SetupDiGetDeviceInterfaceDetail(set, ref ifData, buf, req, out req, ref devInfo))
                        {
                            string path = Marshal.PtrToStringAuto(IntPtr.Add(buf, 4));
                            string instId = string.Empty;
                            var idSb = new StringBuilder(512);
                            int idReq;
                            if (SetupDiGetDeviceInstanceId(set, ref devInfo, idSb, idSb.Capacity, out idReq))
                            {
                                instId = idSb.ToString();
                            }
                            if (!string.IsNullOrEmpty(path))
                            {
                                result.Add(new HidInterfaceEntry { DevicePath = path, InstanceId = instId });
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return result;
        }

        public static bool OverlappedIoControl(SafeFileHandle handle, uint ioctl, IntPtr inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint bytesReturned, out int win32Error)
        {
            bytesReturned = 0;
            win32Error = 0;
            using (var evt = new ManualResetEvent(false))
            {
                IntPtr ovPtr = Marshal.AllocHGlobal(32);
                try
                {
                    for (int i = 0; i < 32; i++) Marshal.WriteByte(ovPtr, i, 0);
                    int eventOffset = IntPtr.Size == 8 ? 24 : 16;
                    Marshal.WriteIntPtr(ovPtr, eventOffset, evt.SafeWaitHandle.DangerousGetHandle());

                    bool ok = DeviceIoControl(handle, ioctl, inBuf, inSize, outBuf, outSize, out bytesReturned, ovPtr);
                    if (!ok)
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != ERROR_IO_PENDING)
                        {
                            win32Error = err;
                            return false;
                        }
                        if (!GetOverlappedResult(handle, ovPtr, out bytesReturned, true))
                        {
                            win32Error = Marshal.GetLastWin32Error();
                            return false;
                        }
                    }
                    return true;
                }
                finally
                {
                    Marshal.FreeHGlobal(ovPtr);
                }
            }
        }
    }
}
