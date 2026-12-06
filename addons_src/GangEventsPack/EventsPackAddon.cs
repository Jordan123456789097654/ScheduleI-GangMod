using System;
using GangMod.Core;
using GangMod.Systems;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(GangEventsPack.EventsPackAddon), "GangMod Addon: Rich Gang Events", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace GangEventsPack
{
    public class EventsPackAddon : MelonMod
    {
        public override void OnInitializeMelon()
        {
            HarmonyInstance.PatchAll(typeof(EventsPackAddon).Assembly);
            MelonLogger.Msg("GangEventsPack addon loaded (custom events, extortion & heist side quests).");
        }
    }

    [HarmonyPatch(typeof(GangManager), nameof(GangManager.TickDay))]
    public static class TickDayEventsPackPatch
    {
        private static readonly string[] HeistObjectives =
        {
            "Hit the rival warehouse convoy in Docks",
            "Intercept cash courier in Downtown",
            "Steal precursor shipment from Uptown",
            "Clear out rival stash house in Westville"
        };

        [HarmonyPostfix]
        public static void Postfix(Random rng)
        {
            SafeRunner.Run("GangEventsPack.Postfix", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player == null) return;
                if (rng == null) rng = new Random();

                // 30% chance per day to add a high-payout heist side quest if fewer than 4 active
                if (SideQuestSystem.GetAllActiveQuests().Count < 4 && rng.NextDouble() < 0.30)
                {
                    string obj = HeistObjectives[rng.Next(HeistObjectives.Length)];
                    float reward = rng.Next(500, 1201);
                    SideQuestSystem.AddQuest(player.Id, "[HEIST] " + obj, reward, 15f);
                    GangNotifications.Push("New Heist Quest!", obj + " ($" + reward + ")", NotificationKind.Good);
                }

                // 20% chance per day for a rival extortion demand if player has > $300
                if (player.Cash > 300f && rng.NextDouble() < 0.20)
                {
                    float demand = Math.Min(150f, player.Cash * 0.10f);
                    player.Cash -= demand;
                    GangNotifications.Push("Rival Extortion", "Rival crew shook down a corner for $" + demand.ToString("0") + ".", NotificationKind.Bad);
                }
            });
        }
    }
}
