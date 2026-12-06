using System;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Backdoor deals: secret arrangements between the player's gang and
    /// a rival gang or NPC dealer. Each deal risks exposure.
    /// exposedBy "rival" → rival gang retaliates.
    /// exposedBy "police" → police crackdown.
    /// </summary>
    public static class BackdoorSystem
    {
        // ----------------------------------------------------------------
        // Public API
        // ----------------------------------------------------------------

        /// <summary>
        /// Attempts to execute a backdoor deal.
        /// </summary>
        /// <param name="playerGang">The player's gang.</param>
        /// <param name="partner">The partner gang or NPC gang entity.</param>
        /// <param name="dealCashValue">Cash value that changes hands on success.</param>
        /// <param name="config">Loaded gang config.</param>
        /// <param name="rng">Shared Random instance.</param>
        /// <returns>Result describing success or how the deal was exposed.</returns>
        public static DealResult AttemptDeal(
            GangState playerGang,
            GangState partner,
            float dealCashValue,
            GangConfig config,
            Random rng)
        {
            if (playerGang == null) throw new ArgumentNullException("playerGang");

            bool exposed = rng.NextDouble() < config.BackdoorDeal.ExposureChance;

            if (!exposed)
            {
                // Deal succeeds: transfer cash, improve relation
                playerGang.Cash += dealCashValue;
                if (partner != null)
                {
                    partner.Cash -= dealCashValue;
                    if (partner.Cash < 0f) partner.Cash = 0f;
                    SetRelation(playerGang, partner, 10f);
                }

                return new DealResult
                {
                    Success    = true,
                    CashGained = dealCashValue,
                    PartnerId  = partner?.Id
                };
            }

            // Deal is exposed
            string exposedBy = config.BackdoorDeal.ExposedBy ?? "rival";
            return new DealResult
            {
                Success   = false,
                PartnerId = partner?.Id,
                ExposedBy = exposedBy
            };
        }

        /// <summary>
        /// Applies consequences when a deal is exposed.
        /// Call only when AttemptDeal returns Success == false.
        /// </summary>
        /// <param name="playerGang">The player's gang.</param>
        /// <param name="partner">The deal partner (may be null for NPC dealer).</param>
        /// <param name="exposedBy">"rival" or "police".</param>
        /// <param name="data">Save data (needed to find other gangs).</param>
        /// <param name="rng">Shared Random instance.</param>
        /// <returns>Details of the retaliation.</returns>
        public static ExposureResult ApplyExposure(
            GangState playerGang,
            GangState partner,
            string exposedBy,
            GangSaveData data,
            Random rng)
        {
            if (playerGang == null) throw new ArgumentNullException("playerGang");

            var result = new ExposureResult { ExposedBy = exposedBy };

            if (exposedBy == "police")
            {
                // Police crackdown: lose cash and members
                float cashFine = playerGang.Cash * 0.15f;
                playerGang.Cash = Math.Max(0f, playerGang.Cash - cashFine);

                int membersArrested = Math.Max(1, (int)(playerGang.Members * 0.1f));
                playerGang.Members = Math.Max(1, playerGang.Members - membersArrested);

                result.CashLost       = cashFine;
                result.MembersLost    = membersArrested;
                result.RetaliatorId   = "police";

                // HOOK: trigger police raid scene
            }
            else // "rival"
            {
                // A rival learns of the deal and retaliates
                GangState retaliator = PickRetaliator(playerGang, partner, data, rng);
                if (retaliator != null)
                {
                    // Worsen relations
                    SetRelation(playerGang, retaliator, -20f);
                    SetRelation(retaliator, playerGang, -20f);

                    // Rival immediately attacks a random spot
                    if (playerGang.SpotIds.Count > 0)
                    {
                        int idx = rng.Next(playerGang.SpotIds.Count);
                        result.SpotUnderAttack = playerGang.SpotIds[idx];
                    }

                    result.RetaliatorId = retaliator.Id;
                }

                // If the partner found out the player leaked to a rival, relation also drops
                if (partner != null) SetRelation(playerGang, partner, -15f);

                // HOOK: trigger rival retaliation event
            }

            // General reputation hit
            playerGang.Reputation -= 10f;
            if (playerGang.Reputation < -100f) playerGang.Reputation = -100f;

            return result;
        }

        // ----------------------------------------------------------------
        // Private helpers
        // ----------------------------------------------------------------

        /// <summary>Returns a rival gang that is not the partner (or any rival if no other choice).</summary>
        private static GangState PickRetaliator(GangState playerGang, GangState partner, GangSaveData data, Random rng)
        {
            var rivals = data.Gangs.FindAll(g =>
                g.Id != playerGang.Id &&
                (partner == null || g.Id != partner.Id) &&
                !g.IsPlayerGang);

            if (rivals.Count == 0)
                rivals = data.Gangs.FindAll(g => g.Id != playerGang.Id && !g.IsPlayerGang);

            if (rivals.Count == 0) return null;
            return rivals[rng.Next(rivals.Count)];
        }

        /// <summary>Adjusts relation delta (clamped to -100..100).</summary>
        private static void SetRelation(GangState from, GangState to, float delta)
        {
            if (from == null || to == null) return;
            if (!from.RelationToGang.ContainsKey(to.Id))
                from.RelationToGang[to.Id] = 0f;
            from.RelationToGang[to.Id] = Math.Max(-100f, Math.Min(100f, from.RelationToGang[to.Id] + delta));
        }
    }

    // ----------------------------------------------------------------
    // Result types
    // ----------------------------------------------------------------

    public class DealResult
    {
        public bool Success;
        public string PartnerId;
        public float CashGained;
        /// <summary>"rival" or "police" — only set when Success is false.</summary>
        public string ExposedBy;
    }

    public class ExposureResult
    {
        public string ExposedBy;
        public string RetaliatorId;
        public float CashLost;
        public int MembersLost;
        /// <summary>Id of the spot the retaliating gang is now targeting (if any).</summary>
        public string SpotUnderAttack;
    }
}
