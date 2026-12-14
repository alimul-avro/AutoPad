using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AutoPad
{
    public sealed class ConflictItem
    {
        public string Status = "INFO"; // CONFLICT, SAFE, DISABLED, ADVISORY
        public string Kind = "";
        public string FilePath = "";
        public string Detail = "";
    }

    internal static class ConflictScanner
    {
        private static readonly string[] TargetFiles = new string[]
        {
            "xinput1_3.dll",
            "xinput1_4.dll",
            "xinput9_1_0.dll",
            "x360ce.ini",
            "x360ce_x64.exe",
            "x360ce.exe"
        };

        public static List<ConflictItem> Scan(List<string> roots)
        {
            var results = new List<ConflictItem>();
            var searchDirs = new List<string>();
            if (roots != null)
            {
                for (int i = 0; i < roots.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(roots[i]) && Directory.Exists(roots[i]))
                    {
                        searchDirs.Add(roots[i].Trim());
                    }
                }
            }

            string steamCommon = @"C:\Program Files (x86)\Steam\steamapps\common";
            if (Directory.Exists(steamCommon)) searchDirs.Add(steamCommon);

            // Check running processes (Steam / XOutput)
            Process[] procs = Process.GetProcesses();
            bool steamSeen = false;
            bool xoutSeen = false;
            for (int i = 0; i < procs.Length; i++)
            {
                string pn = procs[i].ProcessName;
                if (!steamSeen && string.Equals(pn, "steam", StringComparison.OrdinalIgnoreCase))
                {
                    steamSeen = true;
                    results.Add(new ConflictItem
                    {
                        Status = "ADVISORY",
                        Kind = "Steam Running",
                        FilePath = "steam.exe",
                        Detail = "Disable Steam Input for Generic Controllers if double-inputs occur."
                    });
                }
                if (!xoutSeen && string.Equals(pn, "XOutput", StringComparison.OrdinalIgnoreCase))
                {
                    xoutSeen = true;
                    results.Add(new ConflictItem
                    {
                        Status = "CONFLICT",
                        Kind = "Duplicate Wrapper",
                        FilePath = "XOutput.exe",
                        Detail = "XOutput is running alongside AutoPad and may create duplicate virtual pads."
                    });
                }
            }

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < searchDirs.Count; i++)
            {
                ScanDirectoryDepth(searchDirs[i], 0, 3, visited, results);
            }
            return results;
        }

        private static void ScanDirectoryDepth(string dir, int depth, int maxDepth, HashSet<string> visited, List<ConflictItem> results)
        {
            if (depth > maxDepth) return;
            try
            {
                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string f = files[i];
                    if (!visited.Add(f)) continue;
                    string name = Path.GetFileName(f).ToLowerInvariant();

                    if (name.EndsWith(".autopad_bak"))
                    {
                        results.Add(new ConflictItem
                        {
                            Status = "DISABLED",
                            Kind = "Disabled Backup",
                            FilePath = f,
                            Detail = "Previously disabled by AutoPad; click Restore to re-enable."
                        });
                        continue;
                    }

                    bool isX360ceName = name.StartsWith("x360ce");
                    bool match = isX360ceName;
                    if (!match)
                    {
                        for (int t = 0; t < TargetFiles.Length; t++)
                        {
                            if (name == TargetFiles[t]) { match = true; break; }
                        }
                    }
                    if (!match) continue;

                    if (isX360ceName)
                    {
                        results.Add(new ConflictItem
                        {
                            Status = "CONFLICT",
                            Kind = "x360ce File",
                            FilePath = f,
                            Detail = "Legacy x360ce wrapper file can override AutoPad XInput/rumble."
                        });
                    }
                    else
                    {
                        string prod = string.Empty;
                        string comp = string.Empty;
                        try
                        {
                            FileVersionInfo vi = FileVersionInfo.GetVersionInfo(f);
                            prod = vi.ProductName ?? string.Empty;
                            comp = vi.CompanyName ?? string.Empty;
                        }
                        catch { }

                        bool isX360ce = prod.IndexOf("x360ce", StringComparison.OrdinalIgnoreCase) >= 0
                            || prod.IndexOf("XBOX 360 Controller Emulator", StringComparison.OrdinalIgnoreCase) >= 0
                            || comp.IndexOf("x360ce", StringComparison.OrdinalIgnoreCase) >= 0;

                        if (isX360ce)
                        {
                            results.Add(new ConflictItem
                            {
                                Status = "CONFLICT",
                                Kind = "x360ce DLL",
                                FilePath = f,
                                Detail = string.Format("'{0}' intercepts XInput & blocks AutoPad rumble.", prod)
                            });
                        }
                        else
                        {
                            results.Add(new ConflictItem
                            {
                                Status = "SAFE",
                                Kind = "Game / Mod DLL",
                                FilePath = f,
                                Detail = string.IsNullOrEmpty(prod) ? "Custom/mod DLL (not x360ce)." : prod
                            });
                        }
                    }
                }

                if (depth < maxDepth)
                {
                    string[] subDirs = Directory.GetDirectories(dir);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        ScanDirectoryDepth(subDirs[i], depth + 1, maxDepth, visited, results);
                    }
                }
            }
            catch { }
        }

        public static bool DisableConflict(string filePath, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(filePath)) { error = "File not found."; return false; }
                string dest = filePath + ".autopad_bak";
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(filePath, dest);
                Logger.Log("INFO", "Conflict disabled: " + filePath + " -> " + dest);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool RestoreConflict(string bakPath, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(bakPath) || !bakPath.EndsWith(".autopad_bak", StringComparison.OrdinalIgnoreCase))
                {
                    error = "Invalid backup file.";
                    return false;
                }
                string orig = bakPath.Substring(0, bakPath.Length - ".autopad_bak".Length);
                if (File.Exists(orig)) { error = "Target file already exists."; return false; }
                File.Move(bakPath, orig);
                Logger.Log("INFO", "Conflict restored: " + orig);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static int DisableAllConflicts(List<ConflictItem> items, out string lastError)
        {
            lastError = null;
            int count = 0;
            if (items == null) return 0;
            for (int i = 0; i < items.Count; i++)
            {
                ConflictItem it = items[i];
                if (it != null && it.Status == "CONFLICT" && !string.IsNullOrEmpty(it.FilePath) && File.Exists(it.FilePath))
                {
                    string err;
                    if (DisableConflict(it.FilePath, out err)) count++;
                    else lastError = err;
                }
            }
            return count;
        }
    }

    internal static class BackupManager
    {
        public static string GetBackupDir(string baseDir)
        {
            return Path.Combine(baseDir, "backups");
        }

        public static string CreateRollingBackup(string baseDir, string configPath, int maxKeep)
        {
            try
            {
                if (!File.Exists(configPath)) return null;
                string bDir = GetBackupDir(baseDir);
                if (!Directory.Exists(bDir)) Directory.CreateDirectory(bDir);

                string name = string.Format("config_{0:yyyyMMdd_HHmmss_fff}.json", DateTime.Now);
                string dest = Path.Combine(bDir, name);
                File.Copy(configPath, dest, true);

                string[] existing = Directory.GetFiles(bDir, "config_*.json");
                Array.Sort(existing, StringComparer.OrdinalIgnoreCase);
                if (existing.Length > maxKeep)
                {
                    for (int i = 0; i < existing.Length - maxKeep; i++)
                    {
                        try { File.Delete(existing[i]); } catch { }
                    }
                }
                return dest;
            }
            catch
            {
                return null;
            }
        }

        public static string[] ListBackups(string baseDir)
        {
            string bDir = GetBackupDir(baseDir);
            if (!Directory.Exists(bDir)) return new string[0];
            string[] files = Directory.GetFiles(bDir, "config_*.json");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            Array.Reverse(files);
            return files;
        }

        public static bool ExportProfile(ControllerProfile prof, string destPath, out string error)
        {
            error = null;
            try
            {
                var ser = new JavaScriptSerializer();
                string json = AppConfig.PrettyPrintJson(ser.Serialize(prof));
                File.WriteAllText(destPath, json, Encoding.UTF8);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static ControllerProfile ImportProfile(string srcPath, out string error)
        {
            error = null;
            try
            {
                string json = File.ReadAllText(srcPath, Encoding.UTF8);
                var ser = new JavaScriptSerializer();
                ControllerProfile p = ser.Deserialize<ControllerProfile>(json);
                if (p == null) { error = "Empty profile JSON."; return null; }
                if (string.IsNullOrWhiteSpace(p.Name)) p.Name = Path.GetFileNameWithoutExtension(srcPath);
                return p;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }
    }
}
