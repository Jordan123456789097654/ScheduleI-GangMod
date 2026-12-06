using System;
using System.Collections.Generic;
using System.Text.Json;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Data model and logic for gang side quests.
    /// Quests are stored in a static in-memory list; no save wiring here.
    /// Callers are responsible for persisting quest state if needed.
    /// </summary>
    public static class SideQuestSystem
    {
        // ----------------------------------------------------------------
        // Static quest registry
        // ----------------------------------------------------------------

        private static readonly List<SideQuest> _quests = new List<SideQuest>();

        /// <summary>All registered quests (do not modify the returned list directly).</summary>
        public static IReadOnlyList<SideQuest> AllQuests => _quests.AsReadOnly();

        // ----------------------------------------------------------------
        // Registration
        // ----------------------------------------------------------------

        /// <summary>
        /// Registers a new side quest. Use this at startup or when quests unlock.
        /// </summary>
        public static SideQuest AddQuest(
            string giverGangId,
            string objectiveText,
            float rewardCash,
            float reputationChange)
        {
            var quest = new SideQuest
            {
                Id               = GenerateId(),
                GiverGangId      = giverGangId,
                ObjectiveText    = objectiveText,
                RewardCash       = rewardCash,
                ReputationChange = reputationChange,
                Completed        = false
            };
            _quests.Add(quest);
            return quest;
        }

        /// <summary>Adds a pre-built SideQuest (useful for loading saved data).</summary>
        public static void RegisterQuest(SideQuest quest)
        {
            if (quest == null) throw new ArgumentNullException("quest");
            if (_quests.Exists(q => q.Id == quest.Id)) return; // idempotent
            _quests.Add(quest);
        }

        // ----------------------------------------------------------------
        // Lookup
        // ----------------------------------------------------------------

        /// <summary>Returns the quest with the given id, or null.</summary>
        public static SideQuest GetQuest(string id) =>
            _quests.Find(q => q.Id == id);

        /// <summary>Returns all incomplete quests for a specific giver gang.</summary>
        public static List<SideQuest> GetActiveQuestsForGang(string giverGangId) =>
            _quests.FindAll(q => q.GiverGangId == giverGangId && !q.Completed);

        /// <summary>Returns all incomplete quests across all gangs.</summary>
        public static List<SideQuest> GetAllActiveQuests() =>
            _quests.FindAll(q => !q.Completed);

        // ----------------------------------------------------------------
        // Completion
        // ----------------------------------------------------------------

        /// <summary>
        /// Marks a quest as completed and returns its rewards.
        /// Does NOT apply rewards to any GangState — the caller must do that.
        /// Returns null if the quest does not exist or is already completed.
        /// </summary>
        public static QuestReward CompleteQuest(string questId)
        {
            SideQuest quest = GetQuest(questId);
            if (quest == null || quest.Completed) return null;

            quest.Completed = true;

            // HOOK: fire in-game quest completion notification / dialogue

            return new QuestReward
            {
                QuestId          = questId,
                CashReward       = quest.RewardCash,
                ReputationChange = quest.ReputationChange
            };
        }

        /// <summary>Removes a quest from the registry (e.g. on fail or expiry).</summary>
        public static bool RemoveQuest(string questId)
        {
            int idx = _quests.FindIndex(q => q.Id == questId);
            if (idx < 0) return false;
            _quests.RemoveAt(idx);
            return true;
        }

        // ----------------------------------------------------------------
        // Utility
        // ----------------------------------------------------------------

        /// <summary>Clears all quests. Call between save-file loads.</summary>
        public static void ClearAll() => _quests.Clear();

        // JSON options that include public fields (SideQuest uses fields, not properties).
        private static readonly JsonSerializerOptions _jsonOpts =
            new JsonSerializerOptions { IncludeFields = true };

        /// <summary>
        /// Serialises the current quest list to a JSON string.
        /// Returns null if serialisation fails.
        /// </summary>
        public static string SerializeQuests() =>
            SafeRunner.Run("SideQuestSystem.SerializeQuests", () => JsonSerializer.Serialize(_quests, _jsonOpts), (string)null);

        /// <summary>
        /// Clears all quests then re-registers each quest from <paramref name="json"/>.
        /// Tolerates null, empty, or invalid JSON: calls ClearAll and treats as empty.
        /// </summary>
        public static void DeserializeQuests(string json)
        {
            SafeRunner.Run("SideQuestSystem.DeserializeQuests", () =>
            {
                ClearAll();
                if (string.IsNullOrWhiteSpace(json)) return;
                List<SideQuest> quests = JsonSerializer.Deserialize<List<SideQuest>>(json, _jsonOpts);
                if (quests == null) return;
                foreach (SideQuest q in quests)
                    RegisterQuest(q);
            });
        }

        private static string GenerateId() =>
            "sq_" + Guid.NewGuid().ToString("N").Substring(0, 8);
    }

    // ----------------------------------------------------------------
    // Data types
    // ----------------------------------------------------------------

    /// <summary>A single gang side quest.</summary>
    [Serializable]
    public class SideQuest
    {
        /// <summary>Unique identifier (e.g. "sq_1a2b3c4d").</summary>
        public string Id;

        /// <summary>Id of the gang or friend NPC that gives this quest.</summary>
        public string GiverGangId;

        /// <summary>Human-readable objective shown in the quest log.</summary>
        public string ObjectiveText;

        /// <summary>Cash rewarded on completion.</summary>
        public float RewardCash;

        /// <summary>Reputation delta with the giver gang on completion (+/-).</summary>
        public float ReputationChange;

        /// <summary>True after CompleteQuest has been called.</summary>
        public bool Completed;
    }

    /// <summary>Reward payload returned from CompleteQuest.</summary>
    public class QuestReward
    {
        public string QuestId;
        public float CashReward;
        public float ReputationChange;
    }
}
