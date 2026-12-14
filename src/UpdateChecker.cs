using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AutoPad
{
    internal static class UpdateChecker
    {
        public const string CurrentVersion = "1.0.0";
        private const string LatestApiUrl = "https://api.github.com/repos/alimul-avro/AutoPad/releases/latest";

        private static int _checking;

        public static bool IsNewerVersion(string latestTag, string currentVersion)
        {
            int[] l = ParseSemVer(latestTag);
            int[] c = ParseSemVer(currentVersion);
            for (int i = 0; i < 3; i++)
            {
                if (l[i] > c[i]) return true;
                if (l[i] < c[i]) return false;
            }
            return false;
        }

        private static int[] ParseSemVer(string raw)
        {
            int[] parts = new int[3];
            if (string.IsNullOrEmpty(raw)) return parts;
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int idx = 0;
            int cur = 0;
            bool hasDigit = false;
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch >= '0' && ch <= '9')
                {
                    cur = cur * 10 + (ch - '0');
                    hasDigit = true;
                }
                else if (ch == '.' && idx < 2)
                {
                    parts[idx++] = hasDigit ? cur : 0;
                    cur = 0;
                    hasDigit = false;
                }
                else
                {
                    break;
                }
            }
            if (idx < 3 && hasDigit) parts[idx] = cur;
            return parts;
        }

        public static void CheckInBackground(Control uiMarshaler, bool userInitiated, Action<string> onStatus = null)
        {
            if (Interlocked.Exchange(ref _checking, 1) == 1) return;
            var th = new Thread(delegate()
            {
                try
                {
                    if (!userInitiated) Thread.Sleep(4000);
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;

                    var req = (HttpWebRequest)WebRequest.Create(LatestApiUrl);
                    req.UserAgent = "AutoPad-Updater/1.0";
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 8000;

                    string json;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream()))
                    {
                        json = sr.ReadToEnd();
                    }

                    var ser = new JavaScriptSerializer();
                    var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                    if (root == null || !root.ContainsKey("tag_name")) return;

                    string tag = Convert.ToString(root["tag_name"]) ?? "";
                    string htmlUrl = root.ContainsKey("html_url") ? Convert.ToString(root["html_url"]) : "https://github.com/alimul-avro/AutoPad/releases/latest";
                    string exeUrl = "";

                    if (root.ContainsKey("assets") && root["assets"] is object[])
                    {
                        foreach (object obj in (object[])root["assets"])
                        {
                            var a = obj as Dictionary<string, object>;
                            if (a == null) continue;
                            string name = a.ContainsKey("name") ? (Convert.ToString(a["name"]) ?? "") : "";
                            string dl = a.ContainsKey("browser_download_url") ? (Convert.ToString(a["browser_download_url"]) ?? "") : "";
                            if (name.Equals("AutoPad.exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(dl))
                            {
                                exeUrl = dl;
                                break;
                            }
                        }
                    }

                    if (!IsNewerVersion(tag, CurrentVersion))
                    {
                        if (userInitiated && uiMarshaler != null && !uiMarshaler.IsDisposed)
                        {
                            uiMarshaler.BeginInvoke(new Action(delegate
                            {
                                if (onStatus != null) onStatus("AutoPad is up to date (v" + CurrentVersion + ").");
                                MessageBox.Show("AutoPad is already up to date (v" + CurrentVersion + ").", "AutoPad Updater", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }));
                        }
                        return;
                    }

                    if (uiMarshaler != null && !uiMarshaler.IsDisposed)
                    {
                        uiMarshaler.BeginInvoke(new Action(delegate
                        {
                            if (onStatus != null) onStatus("Update available: " + tag);
                            DialogResult ans = MessageBox.Show(
                                "A new version of AutoPad (" + tag + ") is available on GitHub.\n\nDownload and install automatically now?",
                                "AutoPad Update Available",
                                MessageBoxButtons.YesNo,
                                MessageBoxIcon.Information);
                            if (ans == DialogResult.Yes)
                            {
                                DownloadAndApplyAsync(exeUrl, htmlUrl);
                            }
                        }));
                    }
                }
                catch (Exception ex)
                {
                    if (userInitiated && uiMarshaler != null && !uiMarshaler.IsDisposed)
                    {
                        uiMarshaler.BeginInvoke(new Action(delegate
                        {
                            if (onStatus != null) onStatus("Update check failed: " + ex.Message);
                        }));
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _checking, 0);
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        private static void DownloadAndApplyAsync(string exeUrl, string fallbackUrl)
        {
            if (string.IsNullOrEmpty(exeUrl))
            {
                try { Process.Start(fallbackUrl); } catch { }
                return;
            }

            var th = new Thread(delegate()
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls;
                    string tempExe = Path.Combine(Path.GetTempPath(), "AutoPad_update.exe");
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "AutoPad-Updater/1.0");
                        wc.DownloadFile(exeUrl, tempExe);
                    }

                    string currentExe = Process.GetCurrentProcess().MainModule.FileName;
                    string batPath = Path.Combine(Path.GetTempPath(), "autopad_self_update.bat");
                    string batContent =
                        "@echo off\r\n" +
                        "ping 127.0.0.1 -n 3 > nul\r\n" +
                        "move /y \"" + tempExe + "\" \"" + currentExe + "\"\r\n" +
                        "start \"\" \"" + currentExe + "\" --ui\r\n" +
                        "del \"%~f0\"\r\n";
                    File.WriteAllText(batPath, batContent);

                    Process.Start(new ProcessStartInfo
                    {
                        FileName = batPath,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                    Application.Exit();
                }
                catch
                {
                    try { Process.Start(fallbackUrl); } catch { }
                }
            });
            th.IsBackground = true;
            th.Start();
        }
    }
}
