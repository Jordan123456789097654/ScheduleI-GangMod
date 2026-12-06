using System;
using System.Collections.Generic;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Rolls and applies random daily events that shake up the gang map or economy.
    /// Events: police raid, rival tip-off, supply shortage, windfall.
    /// </summary>
    public static class RandomEventSystem
    {
        // ----------------------------------------------------------------
        // Event catalogue
        // ----------------------------------------------------------------

        public enum EventType
        {
            PoliceRaid,
            RivalTipOff,
            SupplyShortage,
            Windfall,
            MemberDesertion
        }

        // ----------------------------------------------------------------
        // Public API
        // ----------------------------------------------------------------

        /// <summary>
        /// Ticks random events for one in-game day for a single gang.
        /// Call once per gang per day.
        /// </summary>
        /// <returns>The event that fired, or null if nothing happened.</returns>
        public static RandomEventResult TickDay(
            GangState gang,
            GangSaveData data,
            GangConfig config,
            Random rng)
        {
            if (gang == null) throw new ArgumentNullException("gang");

            // Roll whether any event fires today
            if (rng.NextDouble() >= config.RandomEvents.ChancePerDay)
                return null;

            // Pick a random event type (weighted: police/rival most common)
            EventType evt = PickEvent(rng);
            return ApplyEvent(evt, gang, data, rng);
        }

        /// <summary>
        /// Applies a specific event to a gang. Useful for scripted story triggers.
        /// </summary>
        public static RandomEventResult ApplyEvent(
            EventType eventType,
            GangState gang,
            GangSaveData data,
            Random rng)
        {
            switch (eventType)
            {
                case EventType.PoliceRaid:      return ApplyPoliceRaid(gang, data, rng);
                case EventType.RivalTipOff:     return ApplyRivalTipOff(gang, data, rng);
                case EventType.SupplyShortage:  return ApplySupplyShortage(gang, rng);
                case EventType.Windfall:        return ApplyWindfall(gang, rng);
                case EventType.MemberDesertion: return ApplyMemberDesertion(gang, rng);
                default: return new RandomEventResult { EventType = eventType, GangId = gang.Id };
            }
        }

        // ----------------------------------------------------------------
        // Individual events
        // ----------------------------------------------------------------

        private static RandomEventResult ApplyPoliceRaid(GangState gang, GangSaveData data, Random rng)
        {
            // Police raid: seize cash from safehouse or the gang directly
            float seized = gang.Cash * (float)(0.05 + rng.NextDouble() * 0.15);
            gang.Cash = Math.Max(0f, gang.Cash - seized);

            // Check safehouse: confiscate stored cash
            SafehouseState sh = gang.SafehouseId != null
                ? data.Safehouses.Find(s => s.Id == gang.SafehouseId)
                : null;

            float shCashSeized = 0f;
            if (sh != null && sh.StoredCash > 0f)
            {
                shCashSeized = sh.StoredCash * (float)(0.1 + rng.NextDouble() * 0.3);
                sh.StoredCash = Math.Max(0f, sh.StoredCash - shCashSeized);
            }

            gang.Reputation -= 5f;
            if (gang.Reputation < -100f) gang.Reputation = -100f;

            // HOOK: show police raid dialogue / scene

            return new RandomEventResult
            {
                EventType    = EventType.PoliceRaid,
                GangId       = gang.Id,
                CashDelta    = -(seized + shCashSeized),
                Description  = $"Police raided {gang.Name}. Seized ${seized + shCashSeized:F0}."
            };
        }

        private static RandomEventResult ApplyRivalTipOff(GangState gang, GangSaveData data, Random rng)
        {
            // A rival tips off authorities about one of the gang's spots
            if (gang.SpotIds.Count == 0)
                return new RandomEventResult { EventType = EventType.RivalTipOff, GangId = gang.Id, Description = "Tip-off had no effect (no spots)." };

            int idx = rng.Next(gang.SpotIds.Count);
            string spotId = gang.SpotIds[idx];

            // Spot loses income temporarily — model as removing ownership (the tip burned the spot)
            SpotState spot = data.Spots.Find(s => s.Id == spotId);
            if (spot != null) spot.OwnerGangId = null;
            gang.SpotIds.RemoveAt(idx);

            gang.Reputation -= 3f;

            // HOOK: announce burned spot to player UI

            return new RandomEventResult
            {
                EventType   = EventType.RivalTipOff,
                GangId      = gang.Id,
                SpotId      = spotId,
                Description = $"A rival tipped off police — spot {spotId} was burned."
            };
        }

        private static RandomEventResult ApplySupplyShortage(GangState gang, Random rng)
        {
            // Supply shortage: income drops, represented as a one-off cash penalty
            float loss = gang.Cash * (float)(0.03 + rng.NextDouble() * 0.07);
            gang.Cash = Math.Max(0f, gang.Cash - loss);

            // HOOK: flag spots as low-supply in game UI for N days

            return new RandomEventResult
            {
                EventType   = EventType.SupplyShortage,
                GangId      = gang.Id,
                CashDelta   = -loss,
                Description = $"Supply shortage hit {gang.Name}. Lost ${loss:F0} in potential earnings."
            };
        }

        private static RandomEventResult ApplyWindfall(GangState gang, Random rng)
        {
            // Lucky event: unexpected cash gain (stolen shipment, protection windfall, etc.)
            float gain = (float)(50 + rng.NextDouble() * 150);
            gang.Cash += gain;

            // HOOK: show windfall notification

            return new RandomEventResult
            {
                EventType   = EventType.Windfall,
                GangId      = gang.Id,
                CashDelta   = gain,
                Description = $"{gang.Name} scored a windfall — gained ${gain:F0}."
            };
        }

        private static RandomEventResult ApplyMemberDesertion(GangState gang, Random rng)
        {
            if (gang.Members <= 1)
                return new RandomEventResult { EventType = EventType.MemberDesertion, GangId = gang.Id, Description = "No members to desert." };

            int deserted = rng.Next(1, Math.Max(2, gang.Members / 5));
            gang.Members = Math.Max(1, gang.Members - deserted);

            // HOOK: show desertion dialogue

            return new RandomEventResult
            {
                EventType    = EventType.MemberDesertion,
                GangId       = gang.Id,
                MembersDelta = -deserted,
                Description  = $"{deserted} member(s) deserted from {gang.Name}."
            };
        }

        // ----------------------------------------------------------------
        // Event selection
        // ----------------------------------------------------------------

        private static readonly EventType[] WeightedPool = new[]
        {
            EventType.PoliceRaid,
            EventType.PoliceRaid,
            EventType.RivalTipOff,
            EventType.RivalTipOff,
            EventType.SupplyShortage,
            EventType.SupplyShortage,
            EventType.MemberDesertion,
            EventType.Windfall
        };

        private static EventType PickEvent(Random rng) =>
            WeightedPool[rng.Next(WeightedPool.Length)];
    }

    // ----------------------------------------------------------------
    // Result type
    // ----------------------------------------------------------------

    public class RandomEventResult
    {
        public RandomEventSystem.EventType EventType;
        public string GangId;
        public string SpotId;
        public float CashDelta;
        public int MembersDelta;
        public string Description;
    }
}
