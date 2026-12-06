using System.IO;
using GangMod.Core;
using GangMod.Systems;
using System.Text.Json;

namespace GangMod.Patches
{
    // Per-save gang data. Each save gets its own file so gangs never leak between saves.
    // HOOK: call SaveFor/LoadFor from the game's save and load events, passing the current save's id.
    public static class SaveLoadPatch
    {
        public static string Folder = "GangMod_Saves";

        private static string PathFor(string saveId)
        {
            return Path.Combine(Folder, "gangs-" + saveId + ".json");
        }

        public static void LoadFor(string saveId)
        {
            SafeRunner.Run("SaveLoadPatch.LoadFor", () =>
            {
                GangSaveData data = null;
                string path = PathFor(saveId);
                if (File.Exists(path))
                {
                    data = JsonSerializer.Deserialize<GangSaveData>(File.ReadAllText(path));
                }
                // Missing or unreadable data falls back to a fresh state, so old saves still load.
                GangManager.LoadForSave(data);
                // Restore side quests from the save (empty list if the save had none).
                SideQuestSystem.DeserializeQuests(data == null ? null : data.QuestsJson);
            });
        }

        public static void SaveFor(string saveId)
        {
            SafeRunner.Run("SaveLoadPatch.SaveFor", () =>
            {
                Directory.CreateDirectory(Folder);
                GangSaveData data = GangManager.SaveState();
                data.QuestsJson = SideQuestSystem.SerializeQuests();
                File.WriteAllText(PathFor(saveId), JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            });
        }
    }
}
