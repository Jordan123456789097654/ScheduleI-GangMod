using System.Collections.Generic;
using System.IO;
using GangMod.Core;
using GangMod.Systems;
using System.Text.Json;
using MelonLoader.Utils;

namespace GangMod.Patches
{
    // Per-save gang data. Each save gets its own file so gangs never leak between saves.
    // HOOK: call SaveFor/LoadFor from the game's save and load events, passing the current save's id.
    public static class SaveLoadPatch
    {
        public static string Folder => Path.Combine(MelonEnvironment.UserDataDirectory, "GangMod_Saves");
        private const string LegacyFolder = "GangMod_Saves";

        private static readonly JsonSerializerOptions _jsonOpts = new JsonSerializerOptions
        {
            IncludeFields = true,
            WriteIndented = true
        };

        private static string PathFor(string saveId)
        {
            return Path.Combine(Folder, "gangs-" + saveId + ".json");
        }

        private static string LegacyPathFor(string saveId)
        {
            return Path.Combine(LegacyFolder, "gangs-" + saveId + ".json");
        }

        public static void LoadFor(string saveId)
        {
            SafeRunner.Run("SaveLoadPatch.LoadFor", () =>
            {
                GangSaveData data = null;
                string path = PathFor(saveId);
                if (!File.Exists(path))
                {
                    string legacy = LegacyPathFor(saveId);
                    if (File.Exists(legacy)) path = legacy;
                }
                if (File.Exists(path))
                {
                    data = JsonSerializer.Deserialize<GangSaveData>(File.ReadAllText(path), _jsonOpts);
                    if (data != null)
                    {
                        data.Gangs ??= new List<GangState>();
                        data.Districts ??= new List<DistrictState>();
                        data.Spots ??= new List<SpotState>();
                        data.Safehouses ??= new List<SafehouseState>();
                        data.ActiveTruces ??= new List<string>();
                        data.StoryFlags ??= new List<string>();
                    }
                }
                // Missing or unreadable data falls back to a fresh state, so old saves still load.
                GangManager.LoadForSave(data);
                // Restore side quests from the save (empty list if the save had none).
                SideQuestSystem.DeserializeQuests(data == null ? null : data.QuestsJson);
            });
        }

        public static void SaveFor(string saveId)
        {
            if (string.IsNullOrEmpty(saveId)) return;
            SafeRunner.Run("SaveLoadPatch.SaveFor", () =>
            {
                Directory.CreateDirectory(Folder);
                GangSaveData data = GangManager.SaveState();
                data.QuestsJson = SideQuestSystem.SerializeQuests();
                string path = PathFor(saveId);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(data, _jsonOpts));
                File.Move(tmp, path, true);
            });
        }

        public static void SaveCurrent()
        {
            string saveId = Plugin.CurrentSaveId;
            if (string.IsNullOrEmpty(saveId)) return;
            if (GangManager.Data == null) return;
            bool hasProgress = GangManager.GetPlayerGang() != null
                || GangManager.Data.GangBoardUnlocked
                || GangManager.Data.FriendOfferDeclined
                || GangManager.Data.TutorialCompleted;
            if (hasProgress)
            {
                SaveFor(saveId);
            }
        }
    }
}
