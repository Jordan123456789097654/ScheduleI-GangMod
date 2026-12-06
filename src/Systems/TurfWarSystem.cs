using System;
using System.Collections.Generic;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Handles turf war resolution between gangs.
    /// Turf wars can be scheduled (every N days) or random (daily chance).
    /// Winner is determined by weighted member count + randomness.
    /// </summary>
    public static class TurfWarSystem
    {
        // ----------------------------------------------------------------
        // Scheduling helpers
        // ----------------------------------------------------------------

        /// <summary>Returns true when a scheduled turf war is due.</summary>
        public static bool ShouldTriggerScheduled(int daysSinceLastWar, int scheduledEveryDays)
        {
            return scheduledEveryDays > 0 && daysSinceLastWar >= scheduledEveryDays;
        }

        /// <summary>Returns true when the random daily chance fires.</summary>
        public static bool ShouldTriggerRandom(float chancePerDay, Random rng)
        {
            return rng.NextDouble() < chancePerDay;
        }

        // ----------------------------------------------------------------
        // Core resolution
        // ----------------------------------------------------------------

        /// <summary>
        /// Resolves a turf war over a single spot.
        /// Winner = higher (members * random weight). Winner claims the spot.
        /// Returns the winning gang id.
        /// </summary>
        public static string ResolveSpotWar(
            GangState attacker,
            GangState defender,
            SpotState spot,
            GangSaveData data,
            Random rng,
            float safeehouseDefenseBonus = 0f)
        {
            if (attacker == null) throw new ArgumentNullException("attacker");
            if (spot == null) throw new ArgumentNullException("spot");

            float attackerScore = GangManager.GetCombatPower(attacker) * (float)(0.5 + rng.NextDouble());
            float defenderScore = defender != null
                ? GangManager.GetCombatPower(defender) * (float)(0.5 + rng.NextDouble())
                : 0f;

            // Safehouse defense bonus applies to the spot owner
            if (defender != null && HasSafehouseInDistrict(defender, spot.DistrictId, data))
                defenderScore *= (1f + safeehouseDefenseBonus);

            bool attackerWins = attackerScore > defenderScore;
            string winnerId = attackerWins ? attacker.Id : (defender != null ? defender.Id : attacker.Id);

            GangManager.AddHeat(attacker, 8f);
            AssignSpot(spot, winnerId, data);

            // If winner now controls all spots in a district, hand the district over too
            TryClaimDistrict(spot.DistrictId, winnerId, data);

            return winnerId;
        }

        /// <summary>
        /// Resolves a full district war (fights over every spot in the district).
        /// </summary>
        public static string ResolveDistrictWar(
            GangState attacker,
            GangState defender,
            DistrictState district,
            GangSaveData data,
            Random rng,
            float safehouseDefenseBonus = 0f)
        {
            if (district == null) throw new ArgumentNullException("district");

            int attackerWins = 0;
            int defenderWins = 0;

            foreach (string spotId in district.SpotIds)
            {
                SpotState spot = FindSpot(spotId, data);
                if (spot == null) continue;

                string winner = ResolveSpotWar(attacker, defender, spot, data, rng, safehouseDefenseBonus);
                if (winner == attacker.Id) attackerWins++;
                else defenderWins++;
            }

            string districtWinner = attackerWins >= defenderWins ? attacker.Id
                : (defender != null ? defender.Id : attacker.Id);
            district.OwnerGangId = districtWinner;
            return districtWinner;
        }

        // ----------------------------------------------------------------
        // Daily tick — called once per in-game day
        // ----------------------------------------------------------------

        /// <summary>
        /// Ticks the turf war system for one in-game day.
        /// Uses GangManager's Config and Data via the passed-in references.
        /// Call this from the game's daily update hook.
        /// </summary>
        /// <param name="data">Current save data (mutated in place).</param>
        /// <param name="config">Loaded gang config.</param>
        /// <param name="daysSinceLastWar">Days since the last scheduled war.</param>
        /// <param name="rng">Shared Random instance.</param>
        /// <param name="outDaysSinceLastWar">Updated day counter to store back.</param>
        /// <returns>List of (winnerId, spotId) for each war resolved this tick.</returns>
        public static List<TurfWarResult> TickDay(
            GangSaveData data,
            GangConfig config,
            int daysSinceLastWar,
            Random rng,
            out int outDaysSinceLastWar)
        {
            var results = new List<TurfWarResult>();
            outDaysSinceLastWar = daysSinceLastWar + 1;

            bool scheduledFires = ShouldTriggerScheduled(outDaysSinceLastWar, config.TurfWars.ScheduledEveryDays);
            bool randomFires    = ShouldTriggerRandom(config.TurfWars.RandomChancePerDay, rng);

            if (!scheduledFires && !randomFires) return results;
            if (scheduledFires) outDaysSinceLastWar = 0;

            // Pick two rival gangs at random and have them fight over one contested spot
            var gangs = data.Gangs;
            if (gangs.Count < 2) return results;

            int attackerIdx = rng.Next(gangs.Count);
            int defenderIdx;
            do { defenderIdx = rng.Next(gangs.Count); }
            while (defenderIdx == attackerIdx);

            GangState attacker = gangs[attackerIdx];
            GangState defender = gangs[defenderIdx];

            if (DiplomacySystem.AreTruced(attacker.Id, defender.Id, data))
                return results;

            // Choose a spot owned by the defender (or unclaimed)
            SpotState target = PickContestedSpot(attacker, defender, data, rng);
            if (target == null) return results;

            float defBonus = config.Safehouse != null ? config.Safehouse.DefenseBonus : 0f;
            string winner = ResolveSpotWar(attacker, defender, target, data, rng, defBonus);

            results.Add(new TurfWarResult
            {
                AttackerId  = attacker.Id,
                DefenderId  = defender != null ? defender.Id : null,
                SpotId      = target.Id,
                WinnerId    = winner
            });

            // HOOK: fire a game UI notification with results

            return results;
        }

        // ----------------------------------------------------------------
        // Private helpers
        // ----------------------------------------------------------------

        private static void AssignSpot(SpotState spot, string gangId, GangSaveData data)
        {
            string oldOwner = spot.OwnerGangId;
            spot.OwnerGangId = gangId;

            // Update gang spot lists
            if (oldOwner != null)
            {
                GangState prev = FindGang(oldOwner, data);
                if (prev != null) prev.SpotIds.Remove(spot.Id);
            }
            GangState next = FindGang(gangId, data);
            if (next != null && !next.SpotIds.Contains(spot.Id))
                next.SpotIds.Add(spot.Id);
        }

        public static void TryClaimDistrict(string districtId, string gangId, GangSaveData data)
        {
            DistrictState district = FindDistrict(districtId, data);
            if (district == null) return;

            foreach (string spotId in district.SpotIds)
            {
                SpotState s = FindSpot(spotId, data);
                if (s == null || s.OwnerGangId != gangId) return;
            }
            district.OwnerGangId = gangId;
            GangState g = FindGang(gangId, data);
            if (g != null && !g.DistrictIds.Contains(districtId))
                g.DistrictIds.Add(districtId);
        }

        private static SpotState PickContestedSpot(GangState attacker, GangState defender, GangSaveData data, Random rng)
        {
            var candidates = new List<SpotState>();
            foreach (var spot in data.Spots)
            {
                if (spot.OwnerGangId == defender.Id || spot.OwnerGangId == null)
                    candidates.Add(spot);
            }
            if (candidates.Count == 0) return null;
            return candidates[rng.Next(candidates.Count)];
        }

        private static bool HasSafehouseInDistrict(GangState gang, string districtId, GangSaveData data)
        {
            if (gang.SafehouseId == null) return false;
            SafehouseState sh = data.Safehouses.Find(s => s.Id == gang.SafehouseId);
            if (sh == null) return false;
            // Check if any spot in that district is owned by the gang (proxy for "safehouse is in district")
            foreach (var spot in data.Spots)
            {
                if (spot.DistrictId == districtId && spot.OwnerGangId == gang.Id) return true;
            }
            return false;
        }

        private static GangState FindGang(string id, GangSaveData data) =>
            data.Gangs.Find(g => g.Id == id);

        private static SpotState FindSpot(string id, GangSaveData data) =>
            data.Spots.Find(s => s.Id == id);

        private static DistrictState FindDistrict(string id, GangSaveData data) =>
            data.Districts.Find(d => d.Id == id);
    }

    /// <summary>Outcome of one turf war resolution.</summary>
    public class TurfWarResult
    {
        public string AttackerId;
        public string DefenderId;
        public string SpotId;
        public string WinnerId;
    }
}
