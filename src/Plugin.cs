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
        private Rect _shutdownRect = new Rect(Screen.width / 2f - 210f, Screen.height / 2f - 85f, 420f, 170f);
        private const int ShutdownWindowId = 9990;

        public static string CurrentSaveId { get; private set; }

        public override void OnInitializeMelon()
        {
            MelonLogger.Warning("====================================================");
            MelonLogger.Warning("Schedule I Gang Mod has been shut down.");
            MelonLogger.Warning("====================================================");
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
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("OK"))
            {
                _shutdownNoticeDismissed = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            GUILayout.EndVertical();
        }
    }
}
