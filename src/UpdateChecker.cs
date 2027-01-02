using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AutoPad
{
    internal enum UpdateStep { Idle, Checking, Current, Downloading, Ready, Failed }

    /// <summary>
    /// Checks GitHub once a day, downloads a new version and installs it when AutoPad closes, or
    /// when it starts again after Windows was shut down. A download counts only when its
    /// SHA256SUMS.txt is signed with the project's own key. Nothing goes online before the person
    /// allows it. Everything here runs on the UI thread, except the download itself.
    /// </summary>
    internal static class UpdateChecker
    {
        public const string CurrentVersion = "1.1.1";
        public const string ReleasesPage = "https://github.com/alimul-avro/AutoPad/releases/latest";

        // tool/update-test.ps1 replaces these three in its test builds.
        private const string LatestApiUrl = "https://api.github.com/repos/alimul-avro/AutoPad/releases/latest";
        private const string PublicKey = "Ugtt1oFlJWZ/U8vLyrVUET4dC5CyaEzMbMRYBycFP1GQEi5tjryYgiPuvRxP8KVL6wFOi/n+rUmdGkyc5E05dg==";
        private const int FirstCheckSeconds = 10;

        private const string ExeName = "AutoPad.exe";
        private const string SumsName = "SHA256SUMS.txt";
        private const string ApplyFlag = "--apply-update";
        private const string NoStart = "--no-start";
        private const string Title = "AutoPad Updates";

        public static event Action Changed;
        public static UpdateStep Step { get; private set; }
        public static string Version { get; private set; }
        public static string Problem { get; private set; }

        private static Control _ui;
        private static Action<string, string> _tell;
        private static Action _exit;
        private static System.Windows.Forms.Timer _timer;
        private static Dictionary<string, object> _state;
        private static bool _leaving;

        // ---- Settings. They are kept apart from config.json, so a restored backup or an imported
        // config never turns internet access on.

        private static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoPad", "updates"); }
        }
        private static string Downloads { get { return Path.Combine(Folder, "download"); } }

        private static Dictionary<string, object> State
        {
            get
            {
                if (_state == null)
                {
                    try { _state = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(Folder, "state.json"))) as Dictionary<string, object>; }
                    catch (Exception) { }
                    if (_state == null) _state = new Dictionary<string, object>();
                }
                return _state;
            }
        }

        private static object Get(string key)
        {
            object value;
            return State.TryGetValue(key, out value) ? value : null;
        }

        private static void Set(string key, object value)
        {
            State[key] = value;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Path.Combine(Folder, "state.json"), new JavaScriptSerializer().Serialize(State));
            }
            catch (Exception ex) { Logger.Log("WARN", "Update settings could not be saved: " + ex.Message); }
        }

        /// <summary>Whether the person was asked about internet access before.</summary>
        public static bool Asked { get { return Get("internet") is bool; } }

        public static bool Internet
        {
            get { return (Get("internet") as bool?) ?? false; }
            set { Set("internet", value); Tell(); if (value) Round(); }
        }

        public static bool Auto
        {
            get { return (Get("auto") as bool?) ?? true; }
            set { Set("auto", value); Tell(); if (value) Round(); }
        }

        /// <summary>The one question about internet access, asked the first time the window opens.</summary>
        public static void AskOnce(IWin32Window owner)
        {
            if (Asked) return;
            Internet = MessageBox.Show(owner,
                "May AutoPad go online for updates?\n\n" +
                "It contacts only GitHub and never sends your data. You can change this in Setup & System at any time.",
                Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        /// <summary>True when AutoPad may go online, after asking when internet access is off.</summary>
        public static bool AllowOnline(string why)
        {
            if (Internet) return true;
            if (MessageBox.Show(why + "\n\nInternet access is off. Turn it on?", "AutoPad", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            Internet = true;
            return true;
        }

        // ---- Checking

        public static void Start(Control ui, Action<string, string> tell, Action exit)
        {
            _ui = ui; _tell = tell; _exit = exit;
            if (!IsNewerVersion(Get("ready") as string, CurrentVersion)) Forget();
            else { Version = (string)Get("ready"); Step = UpdateStep.Ready; }
            _timer = new System.Windows.Forms.Timer { Interval = FirstCheckSeconds * 1000 };
            _timer.Tick += delegate { _timer.Interval = 3600 * 1000; Round(); };
            _timer.Start();
        }

        private static void Forget()
        {
            if (Get("ready") != null) Set("ready", null);
            try { if (Directory.Exists(Downloads)) Directory.Delete(Downloads, true); }
            catch (Exception) { }  // The next start tries again.
        }

        private static void Round()
        {
            if (_ui == null || !Internet || !Auto || Step == UpdateStep.Ready) return;
            DateTime last;
            // A clock that was set back must not stop the checks.
            if (DateTime.TryParse(Get("checked") as string, null, System.Globalization.DateTimeStyles.RoundtripKind, out last) &&
                Math.Abs((DateTime.UtcNow - last).TotalHours) < 23) return;
            Check(false);
        }

        private static void Tell()
        {
            Action changed = Changed;
            if (changed != null) changed();
        }

        private static void Go(UpdateStep step, string problem)
        {
            Step = step; Problem = problem; Tell();
        }

        /// <summary>The button and the tray menu. Also installs a version that is ready.</summary>
        public static void CheckByHand()
        {
            if (Step == UpdateStep.Ready) { Offer(); return; }
            if (AllowOnline("AutoPad asks GitHub for a new version.")) Check(true);
        }

        private static void Check(bool byHand)
        {
            if (_ui == null || Step == UpdateStep.Checking || Step == UpdateStep.Downloading) return;
            Go(UpdateStep.Checking, null);
            var worker = new Thread(delegate()
            {
                string version = null, notes = "", problem = null;
                try
                {
                    version = Download(out notes);
                }
                catch (InvalidDataException ex) { problem = ex.Message; }
                catch (WebException) { problem = "The update can't be downloaded now."; }
                catch (Exception ex)
                {
                    Logger.Log("WARN", "Update check: " + ex);
                    problem = "The update can't be saved on this PC.";
                }
                OnUi(delegate { Done(byHand, version, notes, problem); });
            });
            worker.IsBackground = true;
            worker.Name = "Updates";
            worker.Start();
        }

        private static void Done(bool byHand, string version, string notes, string problem)
        {
            if (problem != null)
            {
                Logger.Log("INFO", "Update check: " + problem);
                Go(byHand ? UpdateStep.Failed : UpdateStep.Idle, problem);
                if (byHand) MessageBox.Show(problem, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Set("checked", DateTime.UtcNow.ToString("o"));
            if (version == null)
            {
                Forget();
                Go(UpdateStep.Current, null);
                if (byHand) MessageBox.Show("AutoPad " + CurrentVersion + " is the newest version.", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Version = version;
            Set("notes", notes);
            Set("ready", version);
            Go(UpdateStep.Ready, null);
            if (byHand) Offer();
            else if (_tell != null) _tell("AutoPad " + version + " is ready", Auto ? "It installs when you exit AutoPad." : "Install it from Setup & System.");
        }

        private static void Offer()
        {
            string notes = (Get("notes") as string ?? "").Trim();
            if (notes.Length > 1500) notes = notes.Substring(0, 1500) + "...";
            if (MessageBox.Show("AutoPad " + Version + " is ready. Restart AutoPad to update now?" + (notes == "" ? "" : "\n\nWhat's new:\n" + notes),
                Title, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            if (!Launch("--ui"))
            {
                MessageBox.Show("The update can't be installed here. Download it from:\n" + ReleasesPage, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Forget();
                Go(UpdateStep.Idle, null);
                return;
            }
            _exit();
        }

        private static void OnUi(Action action)
        {
            try { if (!_ui.IsDisposed) _ui.BeginInvoke(action); }
            catch (InvalidOperationException) { }  // AutoPad is closing.
        }

        // ---- Downloading

        private static HttpWebResponse Open(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;  // TLS 1.2
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "AutoPad-Updater";
            request.Accept = "application/json, */*";
            request.Timeout = request.ReadWriteTimeout = 30000;
            return (HttpWebResponse)request.GetResponse();
        }

        private static string Read(string url)
        {
            using (HttpWebResponse response = Open(url))
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) return reader.ReadToEnd();
        }

        /// <summary>Downloads a newer version and returns its number, or null when there is none.</summary>
        private static string Download(out string notes)
        {
            notes = "";
            string json;
            try { json = Read(LatestApiUrl); }
            catch (WebException ex)
            {
                var answer = ex.Response as HttpWebResponse;
                if (answer != null && answer.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
            var root = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("tag_name") || !root.ContainsKey("assets")) throw new InvalidDataException("GitHub gave an answer that AutoPad can't read.");
            string version = Convert.ToString(root["tag_name"]).TrimStart('v');
            if (!IsNewerVersion(version, CurrentVersion)) return null;
            if (root.ContainsKey("body")) notes = Convert.ToString(root["body"]);

            var files = new Dictionary<string, string>();
            foreach (object item in (object[])root["assets"])
            {
                var file = (Dictionary<string, object>)item;
                files[Convert.ToString(file["name"])] = Convert.ToString(file["browser_download_url"]);
            }
            if (!files.ContainsKey(ExeName) || !files.ContainsKey(SumsName)) throw new InvalidDataException("The new version is not complete yet. Try again later.");

            string sums = Read(files[SumsName]);
            string hash = SignedHash(sums, version);
            OnUi(delegate { Version = version; Go(UpdateStep.Downloading, null); });
            if (Directory.Exists(Downloads)) Directory.Delete(Downloads, true);
            Directory.CreateDirectory(Downloads);
            string exe = Path.Combine(Downloads, ExeName);
            using (HttpWebResponse response = Open(files[ExeName]))
            using (Stream from = response.GetResponseStream())
            using (Stream to = File.Create(exe)) from.CopyTo(to);
            if (Hash(exe) != hash)
            {
                File.Delete(exe);
                throw new InvalidDataException("The download is damaged, so it isn't installed.");
            }
            File.WriteAllText(Path.Combine(Downloads, SumsName), sums);
            return version;
        }

        private static string Hash(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (Stream stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>The hash of AutoPad.exe from a list whose last line is a valid signature.</summary>
        internal static string SignedHash(string sums, string version)
        {
            const string mark = "signature ";
            string text = sums.Replace("\r\n", "\n");
            int at = text.LastIndexOf("\n" + mark, StringComparison.Ordinal) + 1;
            bool good = false;
            try
            {
                if (at > 0)
                {
                    // CNG wants "ECS1", the length of a number, and then the two numbers of the key.
                    var blob = new byte[72];
                    Encoding.ASCII.GetBytes("ECS1").CopyTo(blob, 0);
                    blob[4] = 32;
                    Convert.FromBase64String(PublicKey).CopyTo(blob, 8);
                    using (CngKey key = CngKey.Import(blob, CngKeyBlobFormat.EccPublicBlob))
                    using (var ecdsa = new ECDsaCng(key))
                    {
                        ecdsa.HashAlgorithm = CngAlgorithm.Sha256;
                        good = ecdsa.VerifyData(Encoding.UTF8.GetBytes(text.Substring(0, at)), Convert.FromBase64String(text.Substring(at + mark.Length).Trim()));
                    }
                }
            }
            catch (FormatException) { }
            catch (CryptographicException) { }
            if (!good) throw new InvalidDataException("The new version isn't signed by the AutoPad project, so it isn't installed.");

            string hash = null;
            bool rightVersion = false;  // So that an old signed list can't pass for a new version.
            foreach (string line in text.Substring(0, at).Split('\n'))
            {
                Match m = Regex.Match(line, "^([0-9a-f]{64})  (.+)$");
                if (!m.Success) continue;
                if (m.Groups[2].Value == ExeName) hash = m.Groups[1].Value;
                if (m.Groups[2].Value == "AutoPad-v" + version + "-win64-portable.zip") rightVersion = true;
            }
            if (hash == null || !rightVersion) throw new InvalidDataException("The new version is not complete yet. Try again later.");
            return hash;
        }

        /// <summary>Whether version a comes after b. Anything that isn't three numbers is never newer.</summary>
        public static bool IsNewerVersion(string a, string b)
        {
            Match left = Regex.Match(a ?? "", @"^(\d{1,6})\.(\d{1,6})\.(\d{1,6})$"), right = Regex.Match(b ?? "", @"^(\d{1,6})\.(\d{1,6})\.(\d{1,6})$");
            if (!left.Success || !right.Success) return false;
            for (int i = 1; i <= 3; i++)
            {
                int d = int.Parse(left.Groups[i].Value) - int.Parse(right.Groups[i].Value);
                if (d != 0) return d > 0;
            }
            return false;
        }

        // ---- Installing

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        /// <summary>Called when AutoPad closes. While Windows shuts down, the next start installs it.</summary>
        public static void InstallAtExit()
        {
            const int shuttingDown = 0x2000;
            if (Auto && !_leaving && Step == UpdateStep.Ready && Get("tried") as string != Version && GetSystemMetrics(shuttingDown) == 0) Launch(NoStart);
        }

        /// <summary>Called first when AutoPad starts. True when the new version takes over.</summary>
        public static bool InstallAtStart(string mode)
        {
            string ready = Get("ready") as string;
            if (!Auto || Get("tried") as string == ready || !IsNewerVersion(ready, CurrentVersion)) return false;
            Version = ready;
            return Launch(mode);
        }

        /// <summary>Starts the new version, which waits for this one to end and then takes its place.</summary>
        private static bool Launch(string mode)
        {
            try
            {
                string own = Process.GetCurrentProcess().MainModule.FileName, next = Path.Combine(Downloads, ExeName);
                if (Hash(next) != SignedHash(File.ReadAllText(Path.Combine(Downloads, SumsName)), Version)) return false;
                string probe = own + ".probe";
                File.WriteAllText(probe, "");
                File.Delete(probe);
                // Each version is tried once by itself, so that a problem can't come back every time.
                Set("tried", Version);
                Process.Start(new ProcessStartInfo(next, string.Format("{0} \"{1}\" {2} {3}", ApplyFlag, own, Process.GetCurrentProcess().Id, mode))
                {
                    UseShellExecute = false,
                    WorkingDirectory = Downloads
                });
                return _leaving = true;
            }
            catch (Exception ex)
            {
                Logger.Log("WARN", "The update could not start: " + ex.Message);
                return false;
            }
        }

        /// <summary>Runs in the new version, from the download folder. True when it was asked to.</summary>
        public static bool Apply(string[] args)
        {
            if (args.Length < 3 || args[0] != ApplyFlag) return false;
            string target = args[1], mode = args.Length > 3 ? args[3] : "";
            try
            {
                using (Process old = Process.GetProcessById(int.Parse(args[2])))
                {
                    if (!old.WaitForExit(60000)) return true;  // Still running, so nothing changes.
                }
            }
            catch (ArgumentException) { }  // It has ended.

            string fresh = target + ".new", backup = target + ".old";
            // A virus scanner may hold a new file for a moment.
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    File.Copy(Process.GetCurrentProcess().MainModule.FileName, fresh, true);
                    File.Replace(fresh, target, backup, true);
                    break;
                }
                catch (IOException) { Thread.Sleep(250); }
                catch (UnauthorizedAccessException) { Thread.Sleep(250); }
            }
            try { if (!File.Exists(target) && File.Exists(backup)) File.Move(backup, target); } catch (Exception) { }
            try { File.Delete(fresh); File.Delete(backup); } catch (Exception) { }
            if (mode != NoStart)
            {
                Process.Start(new ProcessStartInfo(target, mode) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target) });
            }
            return true;
        }
    }
}
