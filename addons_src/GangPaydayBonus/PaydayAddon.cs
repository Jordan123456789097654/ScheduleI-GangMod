using GangMod.Core;
using GangMod.Systems;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(GangPaydayBonus.PaydayAddon), "GangMod Addon: Payday Bonus", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace GangPaydayBonus
{
    public class PaydayAddon : MelonMod
    {
        public override void OnInitializeMelon()
        {
            HarmonyInstance.PatchAll(typeof(PaydayAddon).Assembly);
            MelonLogger.Msg("GangPaydayBonus addon loaded (+25% daily spot income).");
        }
    }

    [HarmonyPatch(typeof(GangManager), nameof(GangManager.TickDay))]
    public static class TickDayPaydayPatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            SafeRunner.Run("GangPaydayBonus.Postfix", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player == null || player.SpotIds.Count == 0) return;

                float baseIncome = 0f;
                foreach (var spot in GangManager.Data.Spots)
                {
                    if (spot.OwnerGangId == player.Id)
                        baseIncome += spot.IncomePerDay;
                }

                float bonus = baseIncome * 0.25f;
                if (bonus > 0f)
                {
                    player.Cash += bonus;
                    GangNotifications.Push("Payday Bonus (+25%)", "Extra $" + bonus.ToString("0") + " collected from turf.", NotificationKind.Good);
                }
            });
        }
    }
}
