using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;

namespace AutoPad
{
    public sealed class RequirementStatus
    {
        public bool ViGEmBusInstalled;
        public bool HidHideInstalled;
        public bool ControllerConnected;
        public string DotNetVersion = Environment.Version.ToString();
    }

    internal static class SetupHelper
    {
        public const string ViGEmInstallerUrl = "https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe";
        public const string ViGEmReleasePage = "https://github.com/nefarius/ViGEmBus/releases/latest";
        public const string HidHideInstallerUrl = "https://github.com/nefarius/HidHide/releases/download/v1.5.230.0/HidHide_1.5.230_x64.exe";
        public const string HidHideReleasePage = "https://github.com/nefarius/HidHide/releases/latest";

        public static RequirementStatus CheckRequirements(AppConfig cfg)
        {
            var st = new RequirementStatus();
            try
            {
                List<Native.HidInterfaceEntry> vigem = Native.EnumerateInterfaceEntries(Native.GUID_DEVINTERFACE_VIGEMBUS);
                st.ViGEmBusInstalled = vigem.Count > 0;
            }
            catch { st.ViGEmBusInstalled = false; }

            st.HidHideInstalled = HidHideHelper.IsDriverPresent();

            try
            {
                if (cfg != null)
                {
                    List<Native.HidInterfaceEntry> pads = DeviceFinder.FindMatchingControllers(cfg);
                    st.ControllerConnected = pads.Count > 0;
                }
            }
            catch { st.ControllerConnected = false; }

            return st;
        }

        public static bool EnsureFirstRunRequirements(AppConfig cfg, string configPath)
        {
            RequirementStatus st = CheckRequirements(cfg);
            if (st.ViGEmBusInstalled)
            {
                if (!cfg.FirstRunSetupDone)
                {
                    cfg.FirstRunSetupDone = true;
                    try { cfg.Save(configPath); } catch { }
                }
                return false; // ready, no setup needed
            }
            return true; // ViGEmBus missing -> prompt setup
        }

        public static void InstallViGEmBusAsync(Action<string> progress, Action<bool, string> done)
        {
            DownloadAndRunElevatedAsync(
                "ViGEmBus Driver",
                ViGEmInstallerUrl,
                ViGEmReleasePage,
                "ViGEmBus_Setup.exe",
                "/passive /norestart",
                delegate()
                {
                    return Native.EnumerateInterfaceEntries(Native.GUID_DEVINTERFACE_VIGEMBUS).Count > 0;
                },
                progress,
                done);
        }

        public static void InstallHidHideAsync(Action<string> progress, Action<bool, string> done)
        {
            DownloadAndRunElevatedAsync(
                "HidHide Driver",
                HidHideInstallerUrl,
                HidHideReleasePage,
                "HidHide_Setup.exe",
                "/passive /norestart",
                delegate()
                {
                    return HidHideHelper.IsDriverPresent();
                },
                progress,
                done);
        }

        private static void DownloadAndRunElevatedAsync(
            string label,
            string downloadUrl,
            string fallbackPage,
            string fileName,
            string silentArgs,
            Func<bool> verifyInstalled,
            Action<string> progress,
            Action<bool, string> done)
        {
            if (!UpdateChecker.AllowOnline("AutoPad downloads the " + label + " from its official GitHub page."))
            {
                if (done != null) done(false, "Internet access is off, so nothing was downloaded.");
                return;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                string tempExe = Path.Combine(Path.GetTempPath(), fileName);
                try
                {
                    if (progress != null) progress("Downloading " + label + "...");
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;

                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "AutoPadStudio/4.0");
                        wc.DownloadFile(downloadUrl, tempExe);
                    }

                    if (!File.Exists(tempExe) || new FileInfo(tempExe).Length < 50000)
                    {
                        throw new Exception("Downloaded installer was incomplete.");
                    }

                    if (progress != null) progress("Launching elevated installer (accept UAC prompt)...");
                    var psi = new ProcessStartInfo();
                    psi.FileName = tempExe;
                    psi.Arguments = silentArgs;
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";

                    using (Process p = Process.Start(psi))
                    {
                        if (p != null) p.WaitForExit(180000);
                    }

                    Thread.Sleep(1000);
                    bool ok = verifyInstalled();
                    if (done != null)
                    {
                        done(ok, ok ? (label + " installed and active!") : (label + " installer finished; a reboot or manual install may be required."));
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log("WARN", label + " auto-install fallback (" + ex.Message + "), opening release page.");
                    try { Process.Start(fallbackPage); } catch { }
                    if (done != null) done(false, "Could not auto-install (" + ex.Message + "). Opened official download page.");
                }
                finally
                {
                    try { if (File.Exists(tempExe)) File.Delete(tempExe); } catch { }
                }
            });
        }
    }

    internal static class AudioCueHelper
    {
        public static void PlayConnect(bool enabled)
        {
            if (!enabled) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Console.Beep(660, 55); Console.Beep(880, 75); } catch { }
            });
        }

        public static void PlayDisconnect(bool enabled)
        {
            if (!enabled) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Console.Beep(660, 55); Console.Beep(440, 90); } catch { }
            });
        }

        public static void PlayToggle(bool enabled, bool turnedOn)
        {
            if (!enabled) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Console.Beep(turnedOn ? 920 : 520, 55); } catch { }
            });
        }

        public static void PlaySwap(bool enabled)
        {
            if (!enabled) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Console.Beep(740, 45); Console.Beep(980, 55); } catch { }
            });
        }
    }
}
