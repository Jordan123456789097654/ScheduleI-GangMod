using System;
using System.Collections.Generic;
using GangMod.Core;
using GangMod.Systems;

namespace GangMod.UI
{
    // Gang board creation flow. Logic is kept separate from drawing so it can be tested.
    // The drawing part is a HOOK: connect Show/Draw to the game's own UI system.
    public class GangBoardUI
    {
        public bool IsOpen { get; private set; }

        // Form fields
        public string Name = "";
        public string ColorHex = "#C0392B";
        public int StartingMembers = 3;
        public float StartingCash = 200f;

        public static readonly string[] ColorPresets =
        {
            "#C0392B", "#2E86C1", "#28B463", "#D4AC0D", "#8E44AD", "#E67E22", "#1ABC9C", "#2C3E50"
        };

        public List<string> Errors { get; } = new List<string>();

        public void Open()
        {
            SafeRunner.Run("GangBoardUI.Open", () =>
            {
                if (!GangManager.IsUnlocked())
                {
                    Errors.Clear();
                    Errors.Add("The gang board is locked. Reach $200 and meet your childhood friend first.");
                    return;
                }
                IsOpen = true;
                Errors.Clear();
                // HOOK: open the game's menu/panel here
            });
        }

        public void Close()
        {
            IsOpen = false;
            // HOOK: close the game's menu/panel here
        }

        public bool Validate()
        {
            Errors.Clear();
            if (string.IsNullOrWhiteSpace(Name))
                Errors.Add("Gang name is required.");
            else if (Name.Length > 24)
                Errors.Add("Gang name must be 24 characters or fewer.");

            if (!IsValidHex(ColorHex))
                Errors.Add("Color must be a hex value like #C0392B.");

            int cap = GangManager.Config.MembersCap;
            if (StartingMembers < 1 || StartingMembers > cap)
                Errors.Add("Starting members must be between 1 and " + cap + ".");

            if (StartingCash < 0f)
                Errors.Add("Starting cash can't be negative.");

            if (GangManager.GetPlayerGang() != null)
                Errors.Add("You already have a gang in this save.");

            return Errors.Count == 0;
        }

        // Called when the player presses Confirm.
        public bool Confirm()
        {
            bool created = false;
            SafeRunner.Run("GangBoardUI.Confirm", () =>
            {
                if (!Validate()) return;
                GangManager.CreateGang(Name.Trim(), ColorHex, StartingMembers, StartingCash);
                GangManager.SeedRivals();
                GangManager.EnsureDistrictsFromGameAreas(GameAreas());
                GangManager.SeedStarterQuestsIfEmpty(new System.Random());
                IsOpen = false;
                created = true;
                GangNotifications.Push("Gang Founded", Name.Trim() + " is now active!", NotificationKind.Good);
                // HOOK: show a "gang founded" notification via the game's UI
            });
            return created;
        }

        public static IEnumerable<(string id, string displayName)> GameAreas()
        {
            var list = new List<(string id, string displayName)>();
            try
            {
                foreach (Il2CppScheduleOne.Map.EMapRegion region in Enum.GetValues(typeof(Il2CppScheduleOne.Map.EMapRegion)))
                {
                    string name = region.ToString();
                    list.Add((name.ToLowerInvariant(), name));
                }
            }
            catch
            {
                // Fallback if called outside game runtime
            }

            if (list.Count == 0)
            {
                list.Add(("northtown", "Northtown"));
                list.Add(("westville", "Westville"));
                list.Add(("downtown", "Downtown"));
                list.Add(("docks", "Docks"));
                list.Add(("suburbia", "Suburbia"));
                list.Add(("uptown", "Uptown"));
            }

            return list;
        }

        public static bool IsValidHex(string hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#') return false;
            for (int i = 1; i < 7; i++)
            {
                char c = hex[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }
    }
}
