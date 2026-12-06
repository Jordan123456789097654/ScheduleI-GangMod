using System;
using System.IO;
using System.Text.Json;
using UnityEngine;

namespace GangMod.Core
{
    /// <summary>
    /// Configurable keybinds loaded from UserData/gangmod_keys.json.
    /// Falls back to F8 (Gang Board), F9 (Territory Map), F5 (Mod Menu), F10 (Lay Low).
    /// </summary>
    public static class GangKeybinds
    {
        public static KeyCode GangBoard = KeyCode.F8;
        public static KeyCode TerritoryMap = KeyCode.F9;
        public static KeyCode ModMenu = KeyCode.F5;
        public static KeyCode LayLow = KeyCode.F10;

        public static string ConfigPath => Path.Combine("UserData", "gangmod_keys.json");

        public static void Load()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return;
                string json = File.ReadAllText(ConfigPath);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                GangBoard = ParseKey(root, "gangBoard", GangBoard);
                TerritoryMap = ParseKey(root, "territoryMap", TerritoryMap);
                ModMenu = ParseKey(root, "modMenu", ModMenu);
                LayLow = ParseKey(root, "layLow", LayLow);
            }
            catch
            {
                // Keep defaults if config is unreadable
            }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory("UserData");
                string json = JsonSerializer.Serialize(new
                {
                    gangBoard = GangBoard.ToString(),
                    territoryMap = TerritoryMap.ToString(),
                    modMenu = ModMenu.ToString(),
                    layLow = LayLow.ToString()
                }, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json);
            }
            catch { }
        }

        private static KeyCode ParseKey(JsonElement root, string prop, KeyCode fallback)
        {
            if (root.TryGetProperty(prop, out var val))
            {
                string s = val.GetString();
                if (!string.IsNullOrEmpty(s) && Enum.TryParse(s, true, out KeyCode parsed))
                    return parsed;
            }
            return fallback;
        }
    }
}
