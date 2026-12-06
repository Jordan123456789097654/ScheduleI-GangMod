using System;
using System.Diagnostics;
using System.IO;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GangMod.Plugin), "Schedule I Gang Mod", GangMod.Plugin.ModVersion, "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace GangMod
{
    public class Plugin : MelonMod
    {
        public const string ModVersion = "0.2.3";
        public static bool IsShutdown => true;

        private bool _shutdownNoticeDismissed;
        private bool _cleanupScheduled;
        private Rect _shutdownRect = new Rect(Screen.width / 2f - 220f, Screen.height / 2f - 95f, 440f, 190f);
        private const int ShutdownWindowId = 9990;

        public static string CurrentSaveId { get; private set; }

        public override void OnInitializeMelon()
        {
            MelonLogger.Warning("====================================================");
            MelonLogger.Warning("Schedule I Gang Mod has been shut down.");
            MelonLogger.Warning("All mod files will be removed automatically.");
            MelonLogger.Warning("====================================================");

            DeleteUnlockedModFiles();
            SchedulePostExitCleanup();
        }

        public override void OnUpdate()
        {
        }

        public override void OnGUI()
        {
            if (_shutdownNoticeDismissed) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _shutdownRect = GUI.Window(ShutdownWindowId, _shutdownRect, (GUI.WindowFunction)DrawShutdownNotice, "Schedule I Gang Mod");
        }

        private void DrawShutdownNotice(int id)
        {
            GUILayout.BeginVertical();
            GUILayout.Space(8);
            GUILayout.Label("The Schedule I Gang Mod has been shut down.");
            GUILayout.Label("All mod features are disabled in this version (v" + ModVersion + ").");
            GUILayout.Label("All mod files will be deleted automatically when you close the game.");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("OK"))
            {
                _shutdownNoticeDismissed = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            GUILayout.EndVertical();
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

                // Wait until this Schedule I process exits, then delete all mod DLLs and folders
                string script =
                    "$p = " + pid + "; " +
                    "while (Get-Process -Id $p -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 500 }; " +
                    "Start-Sleep -Milliseconds 500; ";

                foreach (string f in targetFiles)
                {
                    script += "Remove-Item -LiteralPath '" + f.Replace("'", "''") + "' -Force -ErrorAction SilentlyContinue; ";
                }
                foreach (string d in targetDirs)
                {
                    script += "Remove-Item -LiteralPath '" + d.Replace("'", "''") + "' -Recurse -Force -ErrorAction SilentlyContinue; ";
                }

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
