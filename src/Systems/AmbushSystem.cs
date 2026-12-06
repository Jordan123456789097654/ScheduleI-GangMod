using System;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Handles ambush encounters on player trips.
    /// Flow: roll ambush chance → roll avoid chance → resolve fight.
    /// </summary>
    public static class AmbushSystem
    {
        // ----------------------------------------------------------------
        // Public API
        // ----------------------------------------------------------------

        /// <summary>
        /// Rolls whether an ambush occurs on this trip.
        /// Call once per player travel action.
        /// </summary>
        /// <returns>True if an ambush was set up.</returns>
        public static bool RollAmbushOccurs(GangConfig config, Random rng)
        {
            return rng.NextDouble() < config.Ambush.ChancePerTrip;
        }

        /// <summary>
        /// Rolls whether the player avoids the ambush.
        /// </summary>
        /// <returns>True if the player successfully avoids.</returns>
        public static bool RollAvoid(GangConfig config, Random rng)
        {
            return rng.NextDouble() < config.Ambush.AvoidChance;
        }

        /// <summary>
        /// Full ambush check: occurs? avoided? result.
        /// </summary>
        /// <param name="ambushingGang">The gang laying the ambush (may be null for unknown).</param>
        /// <param name="playerGang">Player's gang.</param>
        /// <param name="config">Loaded gang config.</param>
        /// <param name="rng">Shared Random instance.</param>
        /// <returns>An AmbushResult describing what happened.</returns>
        public static AmbushResult ProcessAmbush(
            GangState ambushingGang,
            GangState playerGang,
            GangConfig config,
            Random rng)
        {
            // Step 1: does an ambush happen?
            if (!RollAmbushOccurs(config, rng))
                return new AmbushResult { Outcome = AmbushOutcome.NoAmbush };

            // Step 2: can the player avoid it?
            if (RollAvoid(config, rng))
            {
                // Avoiding an ambush costs some reputation but no fight
                if (playerGang != null) playerGang.Reputation -= 2f;
                return new AmbushResult
                {
                    Outcome = AmbushOutcome.Avoided,
                    AmbushingGangId = ambushingGang?.Id
                };
            }

            // Step 3: fight
            return ResolveFight(ambushingGang, playerGang, config, rng);
        }

        /// <summary>
        /// Resolves the fight portion of an ambush.
        /// Winner determined by member counts weighted by randomness.
        /// Safehouse defense bonus is NOT applied here (player is away from safehouse).
        /// </summary>
        public static AmbushResult ResolveFight(
            GangState ambushingGang,
            GangState playerGang,
            GangConfig config,
            Random rng)
        {
            int ambushMembers = ambushingGang?.Members ?? 2; // default threat if gang unknown
            int playerMembers = playerGang?.Members ?? 1;

            float ambushScore  = ambushMembers  * (float)(0.4 + rng.NextDouble() * 0.6);
            float playerScore  = playerMembers  * (float)(0.4 + rng.NextDouble() * 0.6);

            bool playerWins = playerScore > ambushScore;

            var result = new AmbushResult
            {
                Outcome         = playerWins ? AmbushOutcome.PlayerWon : AmbushOutcome.PlayerLost,
                AmbushingGangId = ambushingGang?.Id
            };

            // Apply consequences to both sides
            if (playerWins)
            {
                // Player loses a small number of members; reputation with others rises
                result.PlayerMembersLost = rng.Next(0, 2);
                if (playerGang != null)
                {
                    playerGang.Members = Math.Max(1, playerGang.Members - result.PlayerMembersLost);
                    playerGang.Reputation += 5f;
                }

                // Ambushing gang loses more members and reputation
                result.EnemyMembersLost = Math.Max(1, (int)(ambushMembers * 0.2f));
                if (ambushingGang != null)
                {
                    ambushingGang.Members = Math.Max(0, ambushingGang.Members - result.EnemyMembersLost);
                    ambushingGang.Reputation -= 5f;
                    // Worsen relation toward player
                    if (!ambushingGang.RelationToGang.ContainsKey(playerGang?.Id ?? ""))
                        ambushingGang.RelationToGang[playerGang?.Id ?? "player"] = 0f;
                    ambushingGang.RelationToGang[playerGang?.Id ?? "player"] -= 10f;
                }
            }
            else
            {
                // Player loses, pays a heavier price
                result.PlayerMembersLost = Math.Max(1, (int)(playerMembers * 0.25f));
                if (playerGang != null)
                {
                    playerGang.Members = Math.Max(1, playerGang.Members - result.PlayerMembersLost);
                    playerGang.Reputation -= 8f;
                    // Lose some cash (ambushed = mugged)
                    float cashLost = playerGang.Cash * 0.1f;
                    playerGang.Cash = Math.Max(0f, playerGang.Cash - cashLost);
                    result.PlayerCashLost = cashLost;
                }

                result.EnemyMembersLost = rng.Next(0, 2);
                if (ambushingGang != null)
                {
                    ambushingGang.Members = Math.Max(0, ambushingGang.Members - result.EnemyMembersLost);
                    ambushingGang.Reputation += 5f;
                }
            }

            // HOOK: trigger in-game fight scene or notification

            return result;
        }
    }

    // ----------------------------------------------------------------
    // Result types
    // ----------------------------------------------------------------

    public enum AmbushOutcome
    {
        NoAmbush,
        Avoided,
        PlayerWon,
        PlayerLost
    }

    public class AmbushResult
    {
        public AmbushOutcome Outcome;
        public string AmbushingGangId;
        public int PlayerMembersLost;
        public float PlayerCashLost;
        public int EnemyMembersLost;
    }
}
