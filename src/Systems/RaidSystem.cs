using System;
using System.Collections.Generic;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Applies consequences of a failed raid.
    /// Severity 0 = minor failure, 1 = catastrophic failure.
    /// Each loss category fires independently based on config chances,
    /// then the amount lost scales with severity.
    /// </summary>
    public static class RaidSystem
    {
        // ----------------------------------------------------------------
        // Public API
        // ----------------------------------------------------------------

        /// <summary>
        /// Applies raid failure penalties to <paramref name="gang"/>.
        /// </summary>
        /// <param name="gang">The gang that failed the raid.</param>
        /// <param name="data">Save data (needed to find / remove turf).</param>
        /// <param name="config">Loaded gang config.</param>
        /// <param name="severity">0..1 — how badly the raid failed.</param>
        /// <param name="rng">Shared Random instance.</param>
        /// <returns>Summary of what was lost.</returns>
        public static RaidFailureResult ApplyRaidFailure(
            GangState gang,
            GangSaveData data,
            GangConfig config,
            float severity,
            Random rng)
        {
            if (gang == null) throw new ArgumentNullException("gang");
            severity = Math.Max(0f, Math.Min(1f, severity));

            var result = new RaidFailureResult { GangId = gang.Id, Severity = severity };

            var rf = config.RaidFailure;

            // --- Members lost ---
            if (rng.NextDouble() < rf.LoseMembersChance)
            {
                // Lose up to 40% of members at max severity
                int maxLoss = Math.Max(1, (int)(gang.Members * 0.4f * severity));
                int lost = rng.Next(1, maxLoss + 1);
                lost = Math.Min(lost, gang.Members - 1); // always keep at least 1
                if (lost > 0)
                {
                    gang.Members -= lost;
                    result.MembersLost = lost;
                }
            }

            // --- Cash lost ---
            if (rng.NextDouble() < rf.LoseCashChance)
            {
                // Lose up to 50% of cash at max severity
                float maxLoss = gang.Cash * 0.5f * severity;
                float lost = (float)(rng.NextDouble() * maxLoss);
                if (lost > 0f)
                {
                    gang.Cash -= lost;
                    if (gang.Cash < 0f) gang.Cash = 0f;
                    result.CashLost = lost;
                }
            }

            // --- Turf lost ---
            if (rng.NextDouble() < rf.LoseTurfChance && gang.SpotIds.Count > 0)
            {
                // Lose one spot at low severity; up to all spots at max (capped at 3)
                int maxSpotsToLose = Math.Max(1, (int)(gang.SpotIds.Count * severity));
                maxSpotsToLose = Math.Min(maxSpotsToLose, 3);
                int spotsToLose = rng.Next(1, maxSpotsToLose + 1);

                for (int i = 0; i < spotsToLose && gang.SpotIds.Count > 0; i++)
                {
                    int idx = rng.Next(gang.SpotIds.Count);
                    string spotId = gang.SpotIds[idx];

                    // Remove ownership
                    SpotState spot = data.Spots.Find(s => s.Id == spotId);
                    if (spot != null) spot.OwnerGangId = null;
                    gang.SpotIds.RemoveAt(idx);
                    result.SpotIdsLost.Add(spotId);
                }

                // Revoke district ownership if the gang no longer holds all its spots
                ReevaluateDistricts(gang, data);
            }

            // Reputation hit scales with severity
            gang.Reputation -= severity * 10f;
            if (gang.Reputation < -100f) gang.Reputation = -100f;
            result.ReputationLost = severity * 10f;

            // HOOK: show in-game notification for raid failure consequences

            return result;
        }

        // ----------------------------------------------------------------
        // Private helpers
        // ----------------------------------------------------------------

        private static void ReevaluateDistricts(GangState gang, GangSaveData data)
        {
            var districtsToRevoke = new List<string>();
            foreach (string districtId in gang.DistrictIds)
            {
                DistrictState district = data.Districts.Find(d => d.Id == districtId);
                if (district == null) { districtsToRevoke.Add(districtId); continue; }

                // If the gang no longer holds every spot in the district, lose the district
                foreach (string spotId in district.SpotIds)
                {
                    SpotState s = data.Spots.Find(sp => sp.Id == spotId);
                    if (s == null || s.OwnerGangId != gang.Id)
                    {
                        districtsToRevoke.Add(districtId);
                        break;
                    }
                }
            }
            foreach (string id in districtsToRevoke)
            {
                gang.DistrictIds.Remove(id);
                DistrictState d = data.Districts.Find(dd => dd.Id == id);
                if (d != null && d.OwnerGangId == gang.Id) d.OwnerGangId = null;
            }
        }
    }

    /// <summary>What the failing gang actually lost.</summary>
    public class RaidFailureResult
    {
        public string GangId;
        public float Severity;
        public int MembersLost;
        public float CashLost;
        public List<string> SpotIdsLost = new List<string>();
        public float ReputationLost;
    }
}
