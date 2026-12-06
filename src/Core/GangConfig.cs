using System;
using System.IO;

namespace GangMod.Core
{
    // Sub-config types mirror the nested objects in gangmod.json.
    // Field names are PascalCase (C# convention) but map 1-to-1 to the JSON camelCase keys.

    public class RaidFailureConfig
    {
        public float LoseMembersChance = 0.4f;
        public float LoseCashChance    = 0.4f;
        public float LoseTurfChance    = 0.2f;
    }

    public class TurfWarsConfig
    {
        public int   ScheduledEveryDays = 3;
        public float RandomChancePerDay = 0.15f;
    }

    public class AmbushConfig
    {
        public float ChancePerTrip = 0.05f;
        public float AvoidChance   = 0.3f;
    }

    public class BackdoorDealConfig
    {
        public float  ExposureChance = 0.25f;
        public string ExposedBy      = "rival";
    }

    public class RandomEventsConfig
    {
        public float ChancePerDay = 0.2f;
    }

    public class SafehouseConfig
    {
        public float DefenseBonus = 0.15f;
    }

    /// <summary>
    /// Loaded from config/gangmod.json at mod startup.
    /// All fields fall back to their inline defaults if the file is absent or a key is missing.
    /// </summary>
    public class GangConfig
    {
        // --- top-level ---
        public float UnlockCashThreshold = 200f;
        public int   RivalGangCount      = 3;
        public int   MembersCap          = 30;

        // --- nested sections ---
        public RaidFailureConfig  RaidFailure  = new RaidFailureConfig();
        public TurfWarsConfig     TurfWars     = new TurfWarsConfig();
        public AmbushConfig       Ambush       = new AmbushConfig();
        public BackdoorDealConfig BackdoorDeal = new BackdoorDealConfig();
        public RandomEventsConfig RandomEvents = new RandomEventsConfig();
        public SafehouseConfig    Safehouse    = new SafehouseConfig();

        // --------------------------------------------------------------------- Load

        /// <summary>
        /// Parses gangmod.json at <paramref name="path"/> and returns a populated GangConfig.
        /// Uses a dependency-free minimal JSON reader; returns defaults on any error.
        /// </summary>
        public static GangConfig Load(string path)
        {
            var cfg = new GangConfig(); // start with defaults

            try
            {
                if (!File.Exists(path))
                    return cfg;

                string text = File.ReadAllText(path);

                // --- top-level scalars ---
                cfg.UnlockCashThreshold = ParseFloat(text, "unlockCashThreshold", cfg.UnlockCashThreshold);
                cfg.RivalGangCount      = ParseInt  (text, "rivalGangCount",      cfg.RivalGangCount);
                cfg.MembersCap          = ParseInt  (text, "membersCap",          cfg.MembersCap);

                // --- raidFailure ---
                string raidBlock = ExtractBlock(text, "raidFailure");
                if (raidBlock != null)
                {
                    cfg.RaidFailure.LoseMembersChance = ParseFloat(raidBlock, "loseMembersChance", cfg.RaidFailure.LoseMembersChance);
                    cfg.RaidFailure.LoseCashChance    = ParseFloat(raidBlock, "loseCashChance",    cfg.RaidFailure.LoseCashChance);
                    cfg.RaidFailure.LoseTurfChance    = ParseFloat(raidBlock, "loseTurfChance",    cfg.RaidFailure.LoseTurfChance);
                }

                // --- turfWars ---
                string turfBlock = ExtractBlock(text, "turfWars");
                if (turfBlock != null)
                {
                    cfg.TurfWars.ScheduledEveryDays = ParseInt  (turfBlock, "scheduledEveryDays", cfg.TurfWars.ScheduledEveryDays);
                    cfg.TurfWars.RandomChancePerDay = ParseFloat(turfBlock, "randomChancePerDay", cfg.TurfWars.RandomChancePerDay);
                }

                // --- ambush ---
                string ambushBlock = ExtractBlock(text, "ambush");
                if (ambushBlock != null)
                {
                    cfg.Ambush.ChancePerTrip = ParseFloat(ambushBlock, "chancePerTrip", cfg.Ambush.ChancePerTrip);
                    cfg.Ambush.AvoidChance   = ParseFloat(ambushBlock, "avoidChance",   cfg.Ambush.AvoidChance);
                }

                // --- backdoorDeal ---
                string dealBlock = ExtractBlock(text, "backdoorDeal");
                if (dealBlock != null)
                {
                    cfg.BackdoorDeal.ExposureChance = ParseFloat (dealBlock, "exposureChance", cfg.BackdoorDeal.ExposureChance);
                    cfg.BackdoorDeal.ExposedBy      = ParseString(dealBlock, "exposedBy",      cfg.BackdoorDeal.ExposedBy);
                }

                // --- randomEvents ---
                string eventsBlock = ExtractBlock(text, "randomEvents");
                if (eventsBlock != null)
                    cfg.RandomEvents.ChancePerDay = ParseFloat(eventsBlock, "chancePerDay", cfg.RandomEvents.ChancePerDay);

                // --- safehouse ---
                string safeBlock = ExtractBlock(text, "safehouse");
                if (safeBlock != null)
                    cfg.Safehouse.DefenseBonus = ParseFloat(safeBlock, "defenseBonus", cfg.Safehouse.DefenseBonus);
            }
            catch
            {
                // Any I/O or parse failure: return whatever was parsed so far (defaults for unread fields).
            }

            return cfg;
        }

        // --------------------------------------------------------------------- minimal JSON helpers

        /// <summary>
        /// Finds the { ... } block for the named key inside <paramref name="json"/>.
        /// Returns null if the key or its opening brace is not found.
        /// </summary>
        private static string ExtractBlock(string json, string key)
        {
            string search = "\"" + key + "\"";
            int ki = json.IndexOf(search, StringComparison.Ordinal);
            if (ki < 0) return null;

            int start = json.IndexOf('{', ki + search.Length);
            if (start < 0) return null;

            int depth = 0;
            for (int i = start; i < json.Length; i++)
            {
                if      (json[i] == '{') depth++;
                else if (json[i] == '}') { depth--; if (depth == 0) return json.Substring(start, i - start + 1); }
            }
            return null; // unmatched brace
        }

        /// <summary>
        /// Reads the raw value token (number / boolean) after a JSON key.
        /// Returns null if the key is not found.
        /// </summary>
        private static string ExtractValue(string json, string key)
        {
            string search = "\"" + key + "\"";
            int ki = json.IndexOf(search, StringComparison.Ordinal);
            if (ki < 0) return null;

            int colon = json.IndexOf(':', ki + search.Length);
            if (colon < 0) return null;

            // Skip leading whitespace
            int vi = colon + 1;
            while (vi < json.Length && (json[vi] == ' ' || json[vi] == '\t' || json[vi] == '\r' || json[vi] == '\n')) vi++;
            if (vi >= json.Length) return null;

            // Read token until a JSON terminator
            int end = vi;
            while (end < json.Length && json[end] != ',' && json[end] != '}' &&
                   json[end] != ' ' && json[end] != '\t' && json[end] != '\r' && json[end] != '\n') end++;

            return json.Substring(vi, end - vi).Trim();
        }

        private static float ParseFloat(string json, string key, float fallback)
        {
            string raw = ExtractValue(json, key);
            if (raw != null && float.TryParse(raw,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out float v))
                return v;
            return fallback;
        }

        private static int ParseInt(string json, string key, int fallback)
        {
            string raw = ExtractValue(json, key);
            if (raw != null && int.TryParse(raw, out int v))
                return v;
            return fallback;
        }

        /// <summary>Reads a quoted string value from a JSON key.</summary>
        private static string ParseString(string json, string key, string fallback)
        {
            string search = "\"" + key + "\"";
            int ki = json.IndexOf(search, StringComparison.Ordinal);
            if (ki < 0) return fallback;

            int colon = json.IndexOf(':', ki + search.Length);
            if (colon < 0) return fallback;

            int q1 = json.IndexOf('"', colon + 1);
            if (q1 < 0) return fallback;

            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0) return fallback;

            return json.Substring(q1 + 1, q2 - q1 - 1);
        }
    }
}
