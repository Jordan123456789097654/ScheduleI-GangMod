using System;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Handles gang diplomacy: truces, alliances, and territory splits.
    /// All changes are written into GangSaveData and GangState.RelationToGang.
    /// Truce pairs are stored as "smallerId|largerId" (lexicographic) in ActiveTruces.
    /// </summary>
    public static class DiplomacySystem
    {
        // ----------------------------------------------------------------
        // Truce management
        // ----------------------------------------------------------------

        /// <summary>
        /// Proposes a truce between two gangs.
        /// Truces prevent both gangs from attacking each other.
        /// Returns false if a truce already exists.
        /// </summary>
        public static bool ProposeTruce(GangState gangA, GangState gangB, GangSaveData data)
        {
            if (gangA == null) throw new ArgumentNullException("gangA");
            if (gangB == null) throw new ArgumentNullException("gangB");

            string key = TruceKey(gangA.Id, gangB.Id);
            if (data.ActiveTruces.Contains(key)) return false;

            data.ActiveTruces.Add(key);
            AdjustRelation(gangA, gangB,  15f);
            AdjustRelation(gangB, gangA,  15f);

            // HOOK: notify both gangs / show UI banner

            return true;
        }

        /// <summary>
        /// Breaks an existing truce. Both gangs take a reputation hit.
        /// Returns false if no truce exists.
        /// </summary>
        public static bool BreakTruce(GangState gangA, GangState gangB, GangSaveData data)
        {
            if (gangA == null) throw new ArgumentNullException("gangA");
            if (gangB == null) throw new ArgumentNullException("gangB");

            string key = TruceKey(gangA.Id, gangB.Id);
            if (!data.ActiveTruces.Contains(key)) return false;

            data.ActiveTruces.Remove(key);
            AdjustRelation(gangA, gangB, -20f);
            AdjustRelation(gangB, gangA, -20f);

            // HOOK: trigger rival hostility event

            return true;
        }

        /// <summary>Returns true if the two gangs are currently in a truce.</summary>
        public static bool AreTruced(string gangAId, string gangBId, GangSaveData data)
        {
            return data.ActiveTruces.Contains(TruceKey(gangAId, gangBId));
        }

        // ----------------------------------------------------------------
        // Alliance
        // ----------------------------------------------------------------

        /// <summary>
        /// Forms an alliance: significantly improves relations on both sides.
        /// Does not remove existing truces (an alliance is stronger than a truce).
        /// </summary>
        public static void FormAlliance(GangState gangA, GangState gangB, GangSaveData data)
        {
            if (gangA == null) throw new ArgumentNullException("gangA");
            if (gangB == null) throw new ArgumentNullException("gangB");

            // Ensure a truce is in place too
            ProposeTruce(gangA, gangB, data);

            // Set relations to a high value
            SetRelation(gangA, gangB,  60f);
            SetRelation(gangB, gangA,  60f);

            // HOOK: announce alliance in-game, unlock shared patrol routes

        }

        /// <summary>
        /// Dissolves an alliance (reduces relations, keeps gangs neutral).
        /// </summary>
        public static void DissolveAlliance(GangState gangA, GangState gangB, GangSaveData data)
        {
            SetRelation(gangA, gangB,  0f);
            SetRelation(gangB, gangA,  0f);
            BreakTruce(gangA, gangB, data);

            // HOOK: trigger rival tension event
        }

        // ----------------------------------------------------------------
        // Territory split
        // ----------------------------------------------------------------

        /// <summary>
        /// Negotiates a territory split: gangA gives a spot to gangB in exchange for
        /// a reputation boost and a cash payment from gangB.
        /// </summary>
        /// <param name="spotId">Spot gangA currently owns to give away.</param>
        /// <param name="cashPayment">Amount gangB pays gangA for the spot.</param>
        /// <returns>True if the transfer succeeded.</returns>
        public static bool NegotiateTerritorySplit(
            GangState gangA,
            GangState gangB,
            string spotId,
            float cashPayment,
            GangSaveData data)
        {
            if (gangA == null) throw new ArgumentNullException("gangA");
            if (gangB == null) throw new ArgumentNullException("gangB");

            // Verify gangA owns the spot
            SpotState spot = data.Spots.Find(s => s.Id == spotId);
            if (spot == null || spot.OwnerGangId != gangA.Id) return false;

            // Can gangB afford it?
            if (gangB.Cash < cashPayment) return false;

            // Transfer spot
            spot.OwnerGangId = gangB.Id;
            gangA.SpotIds.Remove(spotId);
            if (!gangB.SpotIds.Contains(spotId))
                gangB.SpotIds.Add(spotId);

            // Cash exchange
            gangB.Cash -= cashPayment;
            gangA.Cash += cashPayment;

            // Relation improvement
            AdjustRelation(gangA, gangB,  10f);
            AdjustRelation(gangB, gangA,   8f);

            // HOOK: show territory deal notification on map

            return true;
        }

        // ----------------------------------------------------------------
        // Helpers
        // ----------------------------------------------------------------

        /// <summary>
        /// Canonical truce key: smaller id first (lexicographic) → "a|b".
        /// Matches the format described in GangSaveData.ActiveTruces.
        /// </summary>
        public static string TruceKey(string idA, string idB) =>
            string.Compare(idA, idB, StringComparison.Ordinal) <= 0
                ? $"{idA}|{idB}"
                : $"{idB}|{idA}";

        private static void AdjustRelation(GangState from, GangState to, float delta)
        {
            if (from == null || to == null) return;
            if (!from.RelationToGang.ContainsKey(to.Id))
                from.RelationToGang[to.Id] = 0f;
            from.RelationToGang[to.Id] = Math.Max(-100f, Math.Min(100f, from.RelationToGang[to.Id] + delta));
        }

        private static void SetRelation(GangState from, GangState to, float value)
        {
            if (from == null || to == null) return;
            from.RelationToGang[to.Id] = Math.Max(-100f, Math.Min(100f, value));
        }
    }
}
