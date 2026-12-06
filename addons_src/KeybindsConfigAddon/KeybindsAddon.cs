using System;
using GangMod.Core;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(KeybindsConfigAddon.KeybindsAddon), "GangMod Addon: Custom Keybinds", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace KeybindsConfigAddon
{
    public class KeybindsAddon : MelonMod
    {
        private bool _open;
        private int _listeningSlot = -1; // 0=Board, 1=Map, 2=ModMenu, 3=LayLow
        private Rect _rect = new Rect(420, 120, 320, 260);
        private const int WindowId = 9958;

        private static readonly KeyCode[] RebindCandidates =
        {
            KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6,
            KeyCode.F7, KeyCode.F8, KeyCode.F9, KeyCode.F10, KeyCode.F11, KeyCode.F12,
            KeyCode.Insert, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
            KeyCode.G, KeyCode.H, KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.M, KeyCode.N, KeyCode.P
        };

        public override void OnInitializeMelon()
        {
            if (!System.IO.File.Exists(GangKeybinds.ConfigPath))
                GangKeybinds.Save();
            else
                GangKeybinds.Load();

            MelonLogger.Msg("KeybindsConfigAddon loaded! Press F11 to customize hotkeys (UserData\\gangmod_keys.json).");
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("KeybindsConfigAddon.OnUpdate", () =>
            {
                if (_listeningSlot >= 0)
                {
                    foreach (KeyCode k in RebindCandidates)
                    {
                        if (Input.GetKeyDown(k))
                        {
                            AssignKey(_listeningSlot, k);
                            _listeningSlot = -1;
                            GangKeybinds.Save();
                            GangNotifications.Push("Keybind Saved", "Updated keybind to " + k + ".", NotificationKind.Good);
                            return;
                        }
                    }
                    return;
                }

                if (Input.GetKeyDown(KeyCode.F11))
                    _open = !_open;
            });
        }

        public override void OnGUI()
        {
            if (!_open) return;
            SafeRunner.Run("KeybindsConfigAddon.OnGUI", () =>
            {
                _rect = GUI.Window(WindowId, _rect, (GUI.WindowFunction)DrawWindow, "Custom Keybinds (F11)");
            });
        }

        private void DrawWindow(int id)
        {
            SafeRunner.Run("KeybindsConfigAddon.DrawWindow", () =>
            {
                GUILayout.BeginVertical();
                GUILayout.Label("Saved to UserData\\gangmod_keys.json");
                GUILayout.Space(6);

                DrawBindRow("Gang Board", GangKeybinds.GangBoard, 0);
                DrawBindRow("Territory Map", GangKeybinds.TerritoryMap, 1);
                DrawBindRow("Mod Menu", GangKeybinds.ModMenu, 2);
                DrawBindRow("Lay Low", GangKeybinds.LayLow, 3);

                GUILayout.Space(8);
                if (GUILayout.Button("Reset Defaults (F8/F9/F5/F10)"))
                {
                    GangKeybinds.GangBoard = KeyCode.F8;
                    GangKeybinds.TerritoryMap = KeyCode.F9;
                    GangKeybinds.ModMenu = KeyCode.F5;
                    GangKeybinds.LayLow = KeyCode.F10;
                    GangKeybinds.Save();
                    _listeningSlot = -1;
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Close (F11)")) _open = false;

                GUILayout.EndVertical();
                GUI.DragWindow(new Rect(0, 0, 10000, 24));
            });
        }

        private void DrawBindRow(string label, KeyCode current, int slot)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label + ": " + current);
            string btnText = _listeningSlot == slot ? "Press Key..." : "Rebind";
            if (GUILayout.Button(btnText, GUILayout.Width(95)))
                _listeningSlot = slot;
            GUILayout.EndHorizontal();
        }

        private static void AssignKey(int slot, KeyCode k)
        {
            switch (slot)
            {
                case 0: GangKeybinds.GangBoard = k; break;
                case 1: GangKeybinds.TerritoryMap = k; break;
                case 2: GangKeybinds.ModMenu = k; break;
                case 3: GangKeybinds.LayLow = k; break;
            }
        }
    }
}
