using GangMod.Core;
using GangMod.Systems;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(FastHeatCooldown.HeatCooldownAddon), "GangMod Addon: Fast Heat Cooldown", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace FastHeatCooldown
{
    public class HeatCooldownAddon : MelonMod
    {
        private float _nextLayLowTime;

        public override void OnInitializeMelon()
        {
            HarmonyInstance.PatchAll(typeof(HeatCooldownAddon).Assembly);
            MelonLogger.Msg("FastHeatCooldown addon loaded (-10 extra Heat/day + F10 to Lay Low).");
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("FastHeatCooldown.OnUpdate", () =>
            {
                if (Input.GetKeyDown(GangKeybinds.LayLow))
                {
                    var player = GangManager.GetPlayerGang();
                    if (player == null) return;
                    if (Time.realtimeSinceStartup < _nextLayLowTime)
                    {
                        GangNotifications.Push("Lay Low", "Cooldown active. Wait a bit before laying low again.", NotificationKind.Warn);
                        return;
                    }
                    _nextLayLowTime = Time.realtimeSinceStartup + 60f;
                    player.Heat = Mathf.Max(0f, player.Heat - 15f);
                    GangNotifications.Push("Laying Low (F10)", "Police Heat dropped by 15 (now " + player.Heat.ToString("0") + ").", NotificationKind.Good);
                }
            });
        }
    }

    [HarmonyPatch(typeof(GangManager), nameof(GangManager.TickDay))]
    public static class TickDayHeatPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            SafeRunner.Run("FastHeatCooldown.Postfix", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player != null && player.Heat > 0f)
                {
                    player.Heat = player.Heat > 10f ? player.Heat - 10f : 0f;
                }
            });
        }
    }
}
