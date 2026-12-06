using GangMod.Core;
using Il2CppScheduleOne.ObjectScripts;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(InstantMixAddon.InstantGrowMix), "Schedule I Instant Grow & Mix", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace InstantMixAddon
{
    public class InstantGrowMix : MelonMod
    {
        private bool _open;
        private Rect _rect = new Rect(705, 24, 280, 210);
        private const int WindowId = 9957;

        public override void OnInitializeMelon()
        {
            MelonLogger.Msg("InstantMixAddon loaded! Press F7 to open Instant Grow & Mix.");
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("InstantMixAddon.OnUpdate", () =>
            {
                if (Input.GetKeyDown(KeyCode.F7))
                    _open = !_open;
            });
        }

        public override void OnGUI()
        {
            if (!_open) return;
            SafeRunner.Run("InstantMixAddon.OnGUI", () =>
            {
                _rect = GUI.Window(WindowId, _rect, (GUI.WindowFunction)DrawWindow, "Instant Grow & Mix (F7)");
            });
        }

        private void DrawWindow(int id)
        {
            SafeRunner.Run("InstantMixAddon.DrawWindow", () =>
            {
                GUILayout.BeginVertical();

                if (GUILayout.Button("Instant Grow All Pots"))
                {
                    int count = 0;
                    var pots = UnityEngine.Object.FindObjectsOfType<Pot>();
                    if (pots != null)
                    {
                        foreach (var p in pots)
                        {
                            if (p == null) continue;
                            p.OnTimeSkipped(1440);
                            count++;
                        }
                    }
                    GangNotifications.Push("Instant Grow", "Fast-forwarded " + count + " pot(s).", NotificationKind.Good);
                }

                if (GUILayout.Button("Instant Dry All Racks"))
                {
                    int count = 0;
                    var racks = UnityEngine.Object.FindObjectsOfType<DryingRack>();
                    if (racks != null)
                    {
                        foreach (var r in racks)
                        {
                            if (r == null) continue;
                            r.OnTimePass(1440);
                            count++;
                        }
                    }
                    GangNotifications.Push("Instant Dry", "Fast-forwarded " + count + " drying rack(s).", NotificationKind.Good);
                }

                if (GUILayout.Button("Instant Finish All Mixing"))
                {
                    int count = 0;
                    var mixers = UnityEngine.Object.FindObjectsOfType<MixingStation>();
                    if (mixers != null)
                    {
                        foreach (var m in mixers)
                        {
                            if (m == null) continue;
                            m.OnTimePass(1440);
                            count++;
                        }
                    }
                    GangNotifications.Push("Instant Mix", "Fast-forwarded " + count + " mixing station(s).", NotificationKind.Good);
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Close (F7)")) _open = false;

                GUILayout.EndVertical();
                GUI.DragWindow(new Rect(0, 0, 10000, 24));
            });
        }
    }
}
