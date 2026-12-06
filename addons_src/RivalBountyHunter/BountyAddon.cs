using GangMod.Core;
using GangMod.Systems;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(RivalBountyHunter.BountyAddon), "GangMod Addon: Rival Bounty Hunter", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace RivalBountyHunter
{
    public class BountyAddon : MelonMod
    {
        public override void OnInitializeMelon()
        {
            HarmonyInstance.PatchAll(typeof(BountyAddon).Assembly);
            MelonLogger.Msg("RivalBountyHunter addon loaded ($100 bounty + -5 Heat per turf war win).");
        }
    }

    [HarmonyPatch(typeof(TurfWarSystem), nameof(TurfWarSystem.ResolveSpotWar))]
    public static class SpotWarBountyPatch
    {
        [HarmonyPostfix]
        public static void Postfix(string __result)
        {
            SafeRunner.Run("RivalBountyHunter.Postfix", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player == null || __result != player.Id) return;

                player.Cash += 100f;
                player.Heat = player.Heat > 5f ? player.Heat - 5f : 0f;
                GangNotifications.Push("Bounty Claimed!", "+$100 bounty & -5 Heat for winning turf.", NotificationKind.Good);
            });
        }
    }
}
