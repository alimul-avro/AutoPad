using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace AutoPad
{
    public sealed class DiscoveredGame
    {
        public string FriendlyName;
        public string ExeName;
        public string FullPath;
    }

    internal static class GameDetector
    {
        private static readonly HashSet<string> NonGameProcessBlocklist = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer.exe", "shellexperiencehost.exe", "searchhost.exe", "startmenuexperiencehost.exe",
            "applicationframehost.exe", "taskmgr.exe", "cmd.exe", "powershell.exe", "pwsh.exe",
            "windowsterminal.exe", "conhost.exe", "dwm.exe", "lockapp.exe", "mmc.exe",
            "regedit.exe", "control.exe", "systemsettings.exe", "mstsc.exe",
            "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe",
            "code.exe", "devenv.exe", "notepad.exe", "notepad++.exe", "antigravity.exe",
            "steam.exe", "steamwebhelper.exe", "epicgameslauncher.exe", "epicwebhelper.exe",
            "galaxyclient.exe", "upc.exe", "ubisoftconnect.exe", "eadesktop.exe", "battle.net.exe",
            "discord.exe", "obs64.exe", "spotify.exe", "vlc.exe", "mpv.exe",
            "autopad.exe", "xoutput.exe", "hidhideclient.exe", "hidhidecli.exe",
            "rtss.exe", "msiafterburner.exe", "x360ce.exe", "x360ce_x64.exe",
            "playgtav.exe", "gta5_enhanced_be.exe", "launcher.exe", "launcherpatcher.exe",
            "brotherslauncher.exe", "eac.exe", "beservice.exe", "beclient_x64.exe",
            "easyanticheat.exe", "easyanticheat_eos.exe", "easyanticheat_setup.exe",
            "crs-handler.exe", "crs-uploader.exe", "crs-video.exe",
            "unitycrashhandler64.exe", "unitycrashhandler32.exe",
            "unins000.exe", "unins001.exe", "uninstall.exe", "dxwebsetup.exe",
            "oalinst.exe", "dotnetfx40_full_setup.exe", "vc_redist.x64.exe", "vc_redist.x86.exe",
            "splashscreen.exe", "crashreportclient.exe", "ue4prereqsetup_x64.exe", "totk-setup.exe",
            "python.exe", "pythonw.exe", "ninja.exe", "hactool.exe", "totk_xlate.exe",
            "cmake.exe", "msbuild.exe", "azimuthmapper.exe"
        };

        private static readonly string[] ExcludedPathFragments = new string[]
        {
            @"\windows\",
            @"\programdata\",
            @"\xoutput\",
            @"\autopad\",
            @"\_commonredist\",
            @"\_redist\",
            @"\redist\",
            @"\easyanticheat\",
            @"\battleye\",
            @"\rtss",
            @"\2klauncher\",
            @"\llvm\",
            @"\python\",
            @"\embeddedxvd\"
        };

        private static readonly HashSet<string> GameModuleMarkers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "d3d9.dll", "d3d11.dll", "d3d12.dll", "vulkan-1.dll",
            "xinput1_3.dll", "xinput1_4.dll", "xinput9_1_0.dll", "xinputuap.dll",
            "steam_api64.dll", "steam_api.dll", "eossdk-win64-shipping.dll",
            "unityplayer.dll", "physx3_x64.dll"
        };

        private static readonly HashSet<string> GenericProductNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "unreal engine", "unity", "bootstrappackagedgame", "microsoft", "application", "game", "launcher", "p13"
        };

        private static readonly HashSet<string> GenericSubfolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bin", "binaries", "win64", "win32", "x64", "x86", "shipping", "retail", "game", "games"
        };

        public static bool IsBlockedOrHelperExe(string procName, string fullPath)
        {
            if (string.IsNullOrWhiteSpace(procName)) return true;
            string p = procName.Trim();
            if (NonGameProcessBlocklist.Contains(p)) return true;

            string lowName = p.ToLowerInvariant();
            if (lowName.StartsWith("unins") || lowName.Contains("setup") || lowName.Contains("redist")
                || lowName.Contains("crashhandler") || lowName.Contains("crashreport")
                || lowName.EndsWith("launcher.exe") || lowName.StartsWith("llvm-") || lowName.Contains("clang"))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(fullPath))
            {
                string lowPath = fullPath.ToLowerInvariant();
                for (int i = 0; i < ExcludedPathFragments.Length; i++)
                {
                    if (lowPath.IndexOf(ExcludedPathFragments[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        public static List<string> BuildEffectiveGameRoots(List<string> scanFolders)
        {
            var roots = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Action<string> tryAdd = delegate(string dir)
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                string d = dir.Trim();
                if (Directory.Exists(d) && seen.Add(d)) roots.Add(d);
            };

            if (scanFolders != null)
            {
                for (int i = 0; i < scanFolders.Count; i++) tryAdd(scanFolders[i]);
            }

            string[] std = new string[]
            {
                @"C:\Games", @"D:\Games", @"E:\Games", @"F:\Games",
                @"C:\Program Files (x86)\Steam\steamapps\common",
                @"C:\Program Files\Epic Games",
                @"C:\XboxGames"
            };
            for (int i = 0; i < std.Length; i++) tryAdd(std[i]);
            return roots;
        }

        public static bool IsLikelyGame(string procName, string fullPath, uint pid, IntPtr hwnd, List<string> scanFolders)
        {
            if (IsBlockedOrHelperExe(procName, fullPath)) return false;

            // 1. Inside any configured or standard game root
            if (!string.IsNullOrEmpty(fullPath))
            {
                List<string> roots = BuildEffectiveGameRoots(scanFolders);
                for (int i = 0; i < roots.Count; i++)
                {
                    string r = roots[i].TrimEnd('\\') + "\\";
                    if (fullPath.StartsWith(r, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            // 2. Loaded 3D/XInput/Engine DLLs with a substantial window
            if (pid > 0 && hwnd != IntPtr.Zero)
            {
                int w, h;
                Native.GetWindowDimensions(hwnd, out w, out h);
                bool bigWin = (w >= 640 && h >= 480) || Native.IsWindowFullscreen(hwnd);
                if (bigWin && Native.ProcessHasAnyModule(pid, GameModuleMarkers))
                    return true;
            }

            // 3. Fullscreen borderless non-Windows application
            if (hwnd != IntPtr.Zero && Native.IsWindowFullscreen(hwnd))
            {
                if (string.IsNullOrEmpty(fullPath) || fullPath.IndexOf(@"\Windows\", StringComparison.OrdinalIgnoreCase) < 0)
                    return true;
            }

            return false;
        }

        public static string BuildFriendlyProfileName(string procName, string fullPath)
        {
            string exeBase = string.IsNullOrEmpty(procName) ? "Game" : Path.GetFileNameWithoutExtension(procName);
            try
            {
                if (!string.IsNullOrEmpty(fullPath) && File.Exists(fullPath))
                {
                    FileVersionInfo vi = FileVersionInfo.GetVersionInfo(fullPath);
                    string prod = vi != null ? (vi.ProductName ?? string.Empty).Trim() : string.Empty;
                    if (!string.IsNullOrEmpty(prod) && prod.Length >= 4 && !GenericProductNames.Contains(prod))
                    {
                        if (prod.StartsWith("Grand Theft Auto V", StringComparison.OrdinalIgnoreCase)) return "GTA V Enhanced";
                        return prod;
                    }
                }
            }
            catch { }

            if (!string.IsNullOrEmpty(fullPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(fullPath);
                    for (int up = 0; up < 4 && !string.IsNullOrEmpty(dir); up++)
                    {
                        string folder = Path.GetFileName(dir);
                        if (!string.IsNullOrEmpty(folder) && !GenericSubfolderNames.Contains(folder))
                        {
                            string cleaned = CleanReleaseSuffix(folder);
                            if (!string.IsNullOrEmpty(cleaned)) return cleaned;
                        }
                        dir = Path.GetDirectoryName(dir);
                    }
                }
                catch { }
            }

            return exeBase;
        }

        public static string RecommendEmulationTarget(string procName, string fullPath)
        {
            string exe = (procName ?? string.Empty).Trim().ToLowerInvariant();
            string pathLow = (fullPath ?? string.Empty).ToLowerInvariant();
            string[] psPorts = new string[]
            {
                "gow.exe", "gowr.exe", "spider-man2.exe", "spider-man.exe", "milesmorales.exe",
                "tlou-i.exe", "tlou-ii.exe", "horizonzerodawn.exe", "horizonforbiddenwest.exe",
                "ghostoftsushima.exe", "daysgone.exe", "returnal", "riftapart.exe",
                "u4.exe", "tll.exe", "ds.exe", "detroitbecomehuman.exe",
                "ff7remake", "ff7rebirth"
            };
            for (int i = 0; i < psPorts.Length; i++)
            {
                if (exe == psPorts[i] || exe.Contains(psPorts[i]) || pathLow.Contains(psPorts[i]))
                    return "DualShock4";
            }
            return "Xbox360";
        }

        private static string CleanReleaseSuffix(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            string s = name;
            int idx = s.IndexOf("-SteamRIP", StringComparison.OrdinalIgnoreCase);
            if (idx > 0) s = s.Substring(0, idx);
            idx = s.IndexOf(".SteamRIP", StringComparison.OrdinalIgnoreCase);
            if (idx > 0) s = s.Substring(0, idx);
            s = s.Replace(" - ", " ").Replace('-', ' ').Trim();
            return s;
        }

        public static List<DiscoveredGame> ScanInstalledGames(List<string> scanFolders)
        {
            var found = new List<DiscoveredGame>();
            var seenExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> roots = BuildEffectiveGameRoots(scanFolders);

            for (int r = 0; r < roots.Count; r++)
            {
                ScanGameFolder(roots[r], 0, 3, seenExes, found);
            }
            return found;
        }

        private static void ScanGameFolder(string dir, int depth, int maxDepth, HashSet<string> seenExes, List<DiscoveredGame> found)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string lowDir = (dir.TrimEnd('\\') + "\\").ToLowerInvariant();
            for (int i = 0; i < ExcludedPathFragments.Length; i++)
            {
                if (lowDir.IndexOf(ExcludedPathFragments[i], StringComparison.OrdinalIgnoreCase) >= 0) return;
            }

            try
            {
                string[] exes = Directory.GetFiles(dir, "*.exe");
                if (exes.Length > 0)
                {
                    var valid = new List<FileInfo>();
                    long maxLen = 0;
                    for (int i = 0; i < exes.Length; i++)
                    {
                        string exeName = Path.GetFileName(exes[i]);
                        if (IsBlockedOrHelperExe(exeName, exes[i])) continue;
                        var fi = new FileInfo(exes[i]);
                        if (fi.Length > maxLen) maxLen = fi.Length;
                        valid.Add(fi);
                    }

                    for (int i = 0; i < valid.Count; i++)
                    {
                        FileInfo fi = valid[i];
                        // Skip tiny stub launchers (< 200 KB) if a main game binary exists in the folder
                        if (fi.Length < 200 * 1024 && maxLen >= 200 * 1024) continue;
                        // Skip VR variant if desktop executable exists in same folder
                        if (fi.Name.IndexOf(" VR.exe", StringComparison.OrdinalIgnoreCase) >= 0 && valid.Count > 1) continue;

                        if (seenExes.Add(fi.Name))
                        {
                            found.Add(new DiscoveredGame
                            {
                                FriendlyName = BuildFriendlyProfileName(fi.Name, fi.FullName),
                                ExeName = fi.Name,
                                FullPath = fi.FullName
                            });
                        }
                    }
                }

                if (depth < maxDepth)
                {
                    string[] subDirs = Directory.GetDirectories(dir);
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        ScanGameFolder(subDirs[i], depth + 1, maxDepth, seenExes, found);
                    }
                }
            }
            catch { }
        }
    }
}
