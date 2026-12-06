using System;
using GangMod.Core;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vehicles;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(VehicleMenuAddon.VehicleMenu), "Schedule I Vehicle Menu", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace VehicleMenuAddon
{
    public class VehicleMenu : MelonMod
    {
        private bool _open;
        private bool _speedBoost;
        private Rect _rect = new Rect(380, 24, 310, 380);
        private const int WindowId = 9956;

        public override void OnInitializeMelon()
        {
            MelonLogger.Msg("VehicleMenuAddon loaded! Press F6 to open Vehicle Spawner & Boost.");
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("VehicleMenuAddon.OnUpdate", () =>
            {
                if (Input.GetKeyDown(KeyCode.F6))
                    _open = !_open;
            });
        }

        public override void OnGUI()
        {
            if (!_open) return;
            SafeRunner.Run("VehicleMenuAddon.OnGUI", () =>
            {
                _rect = GUI.Window(WindowId, _rect, (GUI.WindowFunction)DrawWindow, "Vehicle Menu (F6)");
            });
        }

        private void DrawWindow(int id)
        {
            SafeRunner.Run("VehicleMenuAddon.DrawWindow", () =>
            {
                GUILayout.BeginVertical();

                if (GUILayout.Button("Speed Boost (2x): " + (_speedBoost ? "ON" : "OFF")))
                {
                    _speedBoost = !_speedBoost;
                    ApplySpeedBoost(_speedBoost ? 2f : 0.5f);
                }

                if (GUILayout.Button("Flip Nearest Vehicle Upright"))
                {
                    FlipNearestVehicle();
                }

                GUILayout.Space(8);
                GUILayout.Label("Spawn Vehicle Near Player:");

                try
                {
                    var vm = VehicleManager.Instance;
                    if (vm != null && vm.VehiclePrefabs != null)
                    {
                        for (int i = 0; i < vm.VehiclePrefabs.Count; i++)
                        {
                            var prefab = vm.VehiclePrefabs[i];
                            if (prefab == null) continue;
                            string label = string.IsNullOrEmpty(prefab.vehicleName) ? prefab.vehicleCode : prefab.vehicleName;
                            if (GUILayout.Button("Spawn " + label))
                            {
                                SpawnNearPlayer(vm, prefab.vehicleCode);
                            }
                        }
                    }
                    else
                    {
                        GUILayout.Label("Load a save to spawn vehicles.");
                    }
                }
                catch
                {
                    GUILayout.Label("VehicleManager unavailable.");
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Close (F6)")) _open = false;

                GUILayout.EndVertical();
                GUI.DragWindow(new Rect(0, 0, 10000, 24));
            });
        }

        private static void SpawnNearPlayer(VehicleManager vm, string code)
        {
            try
            {
                if (Player.Local == null || string.IsNullOrEmpty(code)) return;
                Vector3 pos = Player.Local.transform.position + Player.Local.transform.forward * 6f + Vector3.up * 0.5f;
                vm.SpawnAndReturnVehicle(code, pos, Player.Local.transform.rotation, true);
                GangNotifications.Push("Vehicle Spawned", "Spawned " + code + " nearby.", NotificationKind.Good);
            }
            catch { }
        }

        private static void FlipNearestVehicle()
        {
            try
            {
                if (Player.Local == null || VehicleManager.Instance == null) return;
                var list = VehicleManager.Instance.AllVehicles;
                if (list == null) return;
                LandVehicle nearest = null;
                float bestDist = float.MaxValue;
                Vector3 pPos = Player.Local.transform.position;
                for (int i = 0; i < list.Count; i++)
                {
                    var v = list[i];
                    if (v == null) continue;
                    float d = Vector3.Distance(pPos, v.transform.position);
                    if (d < bestDist) { bestDist = d; nearest = v; }
                }
                if (nearest != null)
                {
                    nearest.transform.position += Vector3.up * 1.5f;
                    nearest.transform.rotation = Quaternion.Euler(0f, nearest.transform.eulerAngles.y, 0f);
                }
            }
            catch { }
        }

        private static void ApplySpeedBoost(float mult)
        {
            try
            {
                if (VehicleManager.Instance == null || VehicleManager.Instance.AllVehicles == null) return;
                for (int i = 0; i < VehicleManager.Instance.AllVehicles.Count; i++)
                {
                    var v = VehicleManager.Instance.AllVehicles[i];
                    if (v == null) continue;
                    v.TopSpeed *= mult;
                }
            }
            catch { }
        }
    }
}
