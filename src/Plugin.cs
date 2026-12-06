using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using MelonLoader;

[assembly: MelonInfo(typeof(GangMod.Plugin), "Schedule I Gang Mod", GangMod.Plugin.ModVersion, "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace GangMod
{
    public class Plugin : MelonMod
    {
        public const string ModVersion = "0.2.3";
        public static bool IsShutdown => true;

        private bool _cleanupScheduled;

        public static string CurrentSaveId { get; private set; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        public override void OnInitializeMelon()
        {
            MelonLogger.Warning("====================================================");
            MelonLogger.Warning("Schedule I Gang Mod has been shut down.");
            MelonLogger.Warning("Closing game and removing all mod files...");
            MelonLogger.Warning("====================================================");

            DeleteUnlockedModFiles();
            SchedulePostExitCleanup();

            try
            {
                MessageBoxW(
                    IntPtr.Zero,
                    "The Schedule I Gang Mod has been shut down.\n\nAll mod files will now be removed and the game will close. Relaunch Schedule I to play without the mod.",
                    "Schedule I Gang Mod",
                    0x00000030 // MB_OK | MB_ICONWARNING
                );
            }
            catch { }

            try
            {
                Process.GetCurrentProcess().Kill();
            }
            catch
            {
                Environment.Exit(0);
            }
        }

        private static void DeleteUnlockedModFiles()
        {
            string[] dirs =
            {
                Path.Combine("Mods", "GangMod"),
                Path.Combine("UserData", "GangMod_Saves"),
                "GangMod_Saves",
                "GangMod_CrashDumps"
            };
            foreach (string d in dirs)
            {
                try { if (Directory.Exists(d)) Directory.Delete(d, true); }
                catch { }
            }

            string[] files =
            {
                Path.Combine("UserData", "gangmod.json"),
                Path.Combine("UserData", "gangmod_keys.json")
            };
            foreach (string f in files)
            {
                try { if (File.Exists(f)) File.Delete(f); }
                catch { }
            }

            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                foreach (string name in new[] { "Play Schedule I (Gang Mod).lnk", "Play Schedule I (Gang Mod).url" })
                {
                    string p = Path.Combine(desktop, name);
                    if (File.Exists(p)) File.Delete(p);
                }

                string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                foreach (string dir in new[] { downloads, desktop })
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (string exe in Directory.GetFiles(dir, "ScheduleI-GangMod-Installer*.exe"))
                    {
                        try { File.Delete(exe); } catch { }
                    }
                }
            }
            catch { }
        }

        private void SchedulePostExitCleanup()
        {
            if (_cleanupScheduled) return;
            _cleanupScheduled = true;
            try
            {
                int pid = Process.GetCurrentProcess().Id;
                string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
                string modsDir = Path.Combine(baseDir, "Mods");
                string userDataDir = Path.Combine(baseDir, "UserData");

                string[] targetFiles =
                {
                    Path.Combine(modsDir, "GangMod.dll"),
                    Path.Combine(modsDir, "GangModAddonsHub.dll"),
                    Path.Combine(modsDir, "FastHeatCooldown.dll"),
                    Path.Combine(modsDir, "GangEventsPack.dll"),
                    Path.Combine(modsDir, "GangPaydayBonus.dll"),
                    Path.Combine(modsDir, "InstantMixAddon.dll"),
                    Path.Combine(modsDir, "KeybindsConfigAddon.dll"),
                    Path.Combine(modsDir, "RivalBountyHunter.dll"),
                    Path.Combine(modsDir, "ScheduleIModMenu.dll"),
                    Path.Combine(modsDir, "VehicleMenuAddon.dll"),
                    Path.Combine(modsDir, "WarEventsAddon.dll"),
                    Path.Combine(userDataDir, "gangmod.json"),
                    Path.Combine(userDataDir, "gangmod_keys.json")
                };

                string[] targetDirs =
                {
                    Path.Combine(modsDir, "GangMod"),
                    Path.Combine(userDataDir, "GangMod_Saves"),
                    Path.Combine(baseDir, "GangMod_Saves"),
                    Path.Combine(baseDir, "GangMod_CrashDumps")
                };

                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

                string script =
                    "$p = " + pid + "; " +
                    "while (Get-Process -Id $p -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }; " +
                    "Stop-Process -Name 'GangModLauncher' -Force -ErrorAction SilentlyContinue; " +
                    "Start-Sleep -Milliseconds 500; ";

                foreach (string f in targetFiles)
                {
                    script += "Remove-Item -LiteralPath '" + f.Replace("'", "''") + "' -Force -ErrorAction SilentlyContinue; ";
                }
                foreach (string d in targetDirs)
                {
                    script += "Remove-Item -LiteralPath '" + d.Replace("'", "''") + "' -Recurse -Force -ErrorAction SilentlyContinue; ";
                }
                script += "Remove-Item -LiteralPath '" + Path.Combine(desktop, "Play Schedule I (Gang Mod).lnk").Replace("'", "''") + "' -Force -ErrorAction SilentlyContinue; ";
                script += "Remove-Item -LiteralPath '" + Path.Combine(desktop, "Play Schedule I (Gang Mod).url").Replace("'", "''") + "' -Force -ErrorAction SilentlyContinue; ";
                script += "Remove-Item -Path '" + Path.Combine(downloads, "ScheduleI-GangMod-Installer*.exe").Replace("'", "''") + "' -Force -ErrorAction SilentlyContinue; ";
                script += "Remove-Item -Path '" + Path.Combine(desktop, "ScheduleI-GangMod-Installer*.exe").Replace("'", "''") + "' -Force -ErrorAction SilentlyContinue; ";

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -Command \"" + script + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("Cleanup scheduler error: " + ex.Message);
            }
        }
    }
}
