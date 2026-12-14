using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32.SafeHandles;

namespace AutoPad
{
    internal static class HidHideHelper
    {
        private static readonly string[] CandidateCliPaths = new string[]
        {
            @"C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe",
            @"C:\Program Files\Nefarius Software Solutions\HidHide\HidHideCLI.exe"
        };

        public static string FindCliPath()
        {
            for (int i = 0; i < CandidateCliPaths.Length; i++)
            {
                if (File.Exists(CandidateCliPaths[i])) return CandidateCliPaths[i];
            }
            return null;
        }

        public static bool IsDriverPresent()
        {
            try
            {
                using (SafeFileHandle h = Native.CreateFile(
                    @"\\.\HidHide",
                    0,
                    Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    Native.OPEN_EXISTING,
                    0,
                    IntPtr.Zero))
                {
                    if (!h.IsInvalid) return true;
                }
            }
            catch { }
            return FindCliPath() != null;
        }

        public static string GetStatusText(bool configEnabled)
        {
            if (!IsDriverPresent())
            {
                return "Not Installed (Optional)";
            }
            string cli = FindCliPath();
            if (cli == null)
            {
                return configEnabled ? "Driver Present (CLI missing)" : "Installed (Disabled)";
            }
            string stdout;
            int code = RunCli(cli, "--cloak-state", out stdout);
            if (code == 0 && !string.IsNullOrEmpty(stdout))
            {
                string s = stdout.Trim();
                if (s.IndexOf("on", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("true", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Active (Raw HID Hidden)";
                }
            }
            return configEnabled ? "Installed (Standby)" : "Installed (Disabled)";
        }

        public static void Sync(string selfExePath, IEnumerable<string> instanceIds, bool enable)
        {
            string cli = FindCliPath();
            if (cli == null) return;

            try
            {
                string stdout;
                if (enable)
                {
                    int regCode = RunCli(cli, string.Format("--app-reg \"{0}\"", selfExePath), out stdout);
                    if (regCode != 0)
                    {
                        Logger.Log("WARN", "HidHide --app-reg requires Administrator rights (code=" + regCode + "); skipping cloak to stay safe. Use 'Enable HidHide Anti-Double-Input' button in Setup & System.");
                        return;
                    }
                    if (instanceIds != null)
                    {
                        foreach (string id in instanceIds)
                        {
                            if (!string.IsNullOrEmpty(id))
                            {
                                RunCli(cli, string.Format("--dev-hide \"{0}\"", id), out stdout);
                            }
                        }
                    }
                    RunCli(cli, "--cloak-on", out stdout);
                    Logger.Log("INFO", "HidHide cloaking enabled for AutoPad.");
                }
                else
                {
                    RunCli(cli, "--cloak-off", out stdout);
                    if (instanceIds != null)
                    {
                        foreach (string id in instanceIds)
                        {
                            if (!string.IsNullOrEmpty(id))
                            {
                                RunCli(cli, string.Format("--dev-unhide \"{0}\"", id), out stdout);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Log("WARN", "HidHide sync warning: " + ex.Message);
            }
        }

        public static bool EnableCloakingElevated(string selfExePath, IEnumerable<string> instanceIds, out string statusMsg)
        {
            string cli = FindCliPath();
            if (cli == null)
            {
                statusMsg = "HidHideCLI.exe not found.";
                return false;
            }
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendFormat("\"{0}\" --app-reg \"{1}\"", cli, selfExePath);
                if (instanceIds != null)
                {
                    foreach (string id in instanceIds)
                    {
                        if (!string.IsNullOrEmpty(id))
                        {
                            sb.AppendFormat(" && \"{0}\" --dev-hide \"{1}\"", cli, id);
                        }
                    }
                }
                sb.AppendFormat(" && \"{0}\" --cloak-on", cli);

                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + sb.ToString() + "\"",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        p.WaitForExit(15000);
                        if (p.HasExited && p.ExitCode == 0)
                        {
                            statusMsg = "HidHide cloaking enabled! Physical pad hidden from games so only virtual Xbox/PS4 pad is visible.";
                            Logger.Log("INFO", statusMsg);
                            return true;
                        }
                        statusMsg = "HidHide CLI returned code " + (p.HasExited ? p.ExitCode : -1) + ".";
                        return false;
                    }
                }
                statusMsg = "Could not launch elevated HidHide command.";
                return false;
            }
            catch (Exception ex)
            {
                statusMsg = "HidHide elevation cancelled or failed: " + ex.Message;
                return false;
            }
        }

        private static int RunCli(string cliPath, string args, out string output)
        {
            output = string.Empty;
            try
            {
                var sb = new System.Text.StringBuilder();
                var psi = new ProcessStartInfo();
                psi.FileName = cliPath;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    try { p.StandardInput.Close(); } catch { }
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) lock (sb) { sb.AppendLine(e.Data); }
                    };
                    p.BeginOutputReadLine();
                    if (!p.WaitForExit(2500))
                    {
                        try { p.Kill(); } catch { }
                        output = sb.ToString();
                        return -1;
                    }
                    output = sb.ToString();
                    return p.ExitCode;
                }
            }
            catch
            {
                return -1;
            }
        }
    }
}
