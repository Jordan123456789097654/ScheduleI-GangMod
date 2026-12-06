using System;
using GangMod.Core;
using GangMod.Integration;
using GangMod.Systems;
using HarmonyLib;
using Il2CppScheduleOne.Money;

namespace GangMod.Patches
{
    /// <summary>
    /// Connects every in-game cash sale in Schedule I to your Gang Empire:
    ///  - Routes a 15% street cut to Gang DirtyCash + Reputation
    ///  - Grants a Turf Control bonus when your gang holds spots
    ///  - Adds slight Police Heat and occasional rival pushback when hustling
    /// </summary>
    [HarmonyPatch(typeof(MoneyManager), nameof(MoneyManager.ChangeCashBalance))]
    public static class SalesEmpireHook
    {
        public static bool SuppressHook;
        private static readonly Random _rng = new Random();

        [HarmonyPostfix]
        public static void Postfix(MoneyManager __instance, float change)
        {
            if (SuppressHook || change <= 0f) return;
            if (IntegrityGuard.TamperDetected) return;

            SafeRunner.Run("SalesEmpireHook.Postfix", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player == null) return;

                // 15% street cut into gang dirty cash
                float cut = change * 0.15f;
                player.DirtyCash += cut;
                player.Reputation = Math.Min(100f, player.Reputation + 0.5f);

                // Turf Control Bonus: up to +25% extra cash when holding spots
                if (player.SpotIds.Count > 0)
                {
                    float bonusPct = Math.Min(0.25f, player.SpotIds.Count * 0.03f);
                    float bonus = change * bonusPct;
                    if (bonus >= 1f)
                    {
                        SuppressHook = true;
                        try { __instance.ChangeCashBalance(bonus, false, false); }
                        finally { SuppressHook = false; }
                    }
                }

                // Heat & night/rival pressure
                float heatGain = 1.2f * GangManager.GetRiskMultiplier(player);
                GangManager.AddHeat(player, heatGain);

                double rivalChance = GameBridge.IsNightTime() ? 0.08 : 0.03;
                if (change >= 40f && _rng.NextDouble() < rivalChance)
                {
                    GangNotifications.Push(
                        "Rival Watchers",
                        "Rival lookouts spotted you moving product on the block!",
                        NotificationKind.Warn);
                }
            });
        }
    }
}
