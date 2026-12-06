using System;
using System.Collections.Generic;
using GangMod.Core;

namespace GangMod.Systems
{
    /// <summary>
    /// Central registry for all gang data in the current save.
    /// Other agents code against the public API here — do NOT change signatures.
    /// No UnityEngine usage; callers supply System.Random where randomness is needed.
    /// </summary>
    public static class GangManager
    {
        // --------------------------------------------------------------------- state

        /// <summary>Loaded config (set once via Initialize).</summary>
        public static GangConfig Config { get; private set; }

        /// <summary>Current save's gang data (replaced on each LoadForSave call).</summary>
        public static GangSaveData Data { get; private set; }

        // --------------------------------------------------------------------- life-cycle

        /// <summary>
        /// Must be called once at mod startup, before any save is loaded.
        /// Null config falls back to defaults.
        /// </summary>
        public static void Initialize(GangConfig config)
        {
            Config = config ?? new GangConfig();
            Data   = new GangSaveData(); // empty until a save is loaded
        }

        /// <summary>
        /// Called when a save file is loaded.
        /// Null or missing data produces a fresh, empty GangSaveData.
        /// </summary>
        public static void LoadForSave(GangSaveData data)
        {
            Data = data ?? new GangSaveData();
        }

        /// <summary>
        /// Called when the game saves.  Returns the live data object (not a copy).
        /// </summary>
        public static GangSaveData SaveState()
        {
            return Data;
        }

        // --------------------------------------------------------------------- gang access

        /// <summary>Returns the gang whose Id matches, or null if not found.</summary>
        public static GangState GetGang(string id)
        {
            foreach (var g in Data.Gangs)
                if (g.Id == id) return g;
            return null;
        }

        /// <summary>Returns the player's gang, or null if one has not been created yet.</summary>
        public static GangState GetPlayerGang()
        {
            foreach (var g in Data.Gangs)
                if (g.IsPlayerGang) return g;
            return null;
        }

        /// <summary>All gangs in the current save (player + rivals).</summary>
        public static IEnumerable<GangState> AllGangs()
        {
            return Data.Gangs;
        }

        // --------------------------------------------------------------------- creation

        /// <summary>
        /// Creates the player gang with the supplied attributes, registers it, and returns it.
        /// IsPlayerGang is forced to true.  Call only once per save.
        /// </summary>
        public static GangState CreateGang(string name, string colorHex, int startingMembers, float startingCash)
        {
            var gang = new GangState
            {
                Id           = GangIds.NewId(),
                Name         = name,
                ColorHex     = colorHex,
                IsPlayerGang = true,
                Members      = startingMembers,
                Cash         = startingCash,
                Reputation   = 0f,
                Aggression   = 0f,
            };
            Data.Gangs.Add(gang);
            return gang;
        }

        // Built-in name and color pools used by SeedRivals.
        private static readonly string[] RivalNamePool = new[]
        {
            "Iron Ravens",    "Neon Wolves",    "Red Vipers",
            "Shadow Fist",    "Dusty Kings",    "The Reclaimers",
            "Cobalt Crew",    "Street Ghosts",  "Hollow Saints",
            "Rust Riders",    "Grave Shift",    "Night Axes",
            "Broken Spokes",  "Copper Foxes",   "East End Reapers",
        };

        private static readonly string[] RivalColorPool = new[]
        {
            "#C0392B","#2980B9","#27AE60","#8E44AD","#E67E22",
            "#16A085","#F39C12","#2C3E50","#D35400","#1ABC9C",
        };

        /// <summary>
        /// Seeds Config.RivalGangCount rival gangs using random names from the built-in pool.
        /// Does nothing if any non-player gang already exists in Data.
        /// </summary>
        public static void SeedRivals()
        {
            // Check if rivals already exist
            foreach (var g in Data.Gangs)
                if (!g.IsPlayerGang) return; // already seeded

            int count = Config != null ? Config.RivalGangCount : 3;
            var rng   = new System.Random();

            // Build shuffleable copies of the pools
            var names  = new List<string>(RivalNamePool);
            var colors = new List<string>(RivalColorPool);

            for (int i = 0; i < count; i++)
            {
                if (names.Count == 0) break; // pool exhausted

                int ni = rng.Next(names.Count);
                int ci = rng.Next(colors.Count);

                var rival = new GangState
                {
                    Id           = GangIds.NewId(),
                    Name         = names[ni],
                    ColorHex     = colors[ci],
                    IsPlayerGang = false,
                    Members      = rng.Next(3, 10),                       // 3..9 starting members
                    Cash         = rng.Next(100, 501),                    // 100..500 starting cash
                    Reputation   = 0f,
                    Aggression   = (float)(rng.NextDouble() * 0.6 + 0.2), // 0.2..0.8
                };
                Data.Gangs.Add(rival);

                names.RemoveAt(ni);
                if (colors.Count > 1) colors.RemoveAt(ci); // keep at least one color
            }
        }

        // --------------------------------------------------------------------- unlock

        /// <summary>True when the gang board has been unlocked for this save.</summary>
        public static bool IsUnlocked()
        {
            return Data.GangBoardUnlocked;
        }

        /// <summary>Sets the gang board as unlocked for this save.</summary>
        public static void Unlock()
        {
            Data.GangBoardUnlocked = true;
        }

        // --------------------------------------------------------------------- districts

        /// <summary>
        /// For each (id, displayName) area supplied, ensures a DistrictState exists.
        /// New districts are created with 2-4 SpotStates whose IncomePerDay is in [50, 150].
        /// Existing districts (matched by id) are left untouched.
        /// </summary>
        public static void EnsureDistrictsFromGameAreas(IEnumerable<(string id, string displayName)> areas)
        {
            var rng = new System.Random();

            foreach (var area in areas)
            {
                // Skip if this district already exists
                bool found = false;
                foreach (var d in Data.Districts)
                    if (d.Id == area.id) { found = true; break; }

                if (found) continue;

                var district = new DistrictState
                {
                    Id          = area.id,
                    DisplayName = area.displayName,
                    OwnerGangId = null,
                };

                // Create 2..4 spots (rng.Next upper bound is exclusive, so Next(2,5) gives [2,4])
                int spotCount = rng.Next(2, 5);
                for (int s = 0; s < spotCount; s++)
                {
                    var spot = new SpotState
                    {
                        Id           = GangIds.NewId(),
                        DistrictId   = district.Id,
                        OwnerGangId  = null,
                        IncomePerDay = rng.Next(50, 151), // [50, 150]
                    };
                    Data.Spots.Add(spot);
                    district.SpotIds.Add(spot.Id);
                }

                Data.Districts.Add(district);
            }
        }

        // --------------------------------------------------------------------- daily tick

        /// <summary>
        /// Processes one game day:
        ///   - Each owned spot adds its IncomePerDay to the owning gang's Cash.
        ///   - Each gang's Members is capped at Config.MembersCap.
        /// The caller supplies the System.Random so this method has no side-effects beyond Data.
        /// </summary>
        public static void TickDay(System.Random rng)
        {
            int cap = Config != null ? Config.MembersCap : 30;

            // Income pass: iterate all spots once + dealer bonus
            foreach (var spot in Data.Spots)
            {
                if (spot.OwnerGangId == null) continue;

                GangState owner = GetGang(spot.OwnerGangId);
                if (owner != null)
                {
                    float dealerBonus = owner.Dealers * 25f;
                    float earned = spot.IncomePerDay + (owner.SpotIds.Count > 0 ? dealerBonus / owner.SpotIds.Count : 0f);
                    if (owner.IsPlayerGang)
                        owner.DirtyCash += earned; // Street earnings arrive as dirty cash
                    else
                        owner.Cash += earned;
                }
            }

            // Members cap, role clamp, payroll & loyalty, & daily heat decay pass
            foreach (var gang in Data.Gangs)
            {
                if (gang.Members > cap)
                    gang.Members = cap;
                ClampRoles(gang);

                // Payroll, loyalty, dealer stash sales & injury/jail recovery for player gang
                if (gang.IsPlayerGang)
                {
                    if (gang.Dealers > 0 && !string.IsNullOrEmpty(gang.SafehouseId))
                    {
                        var sh = Data.Safehouses.Find(s => s.Id == gang.SafehouseId);
                        if (sh != null && sh.StoredProduct > 0)
                        {
                            int moved = Math.Min(sh.StoredProduct, gang.Dealers * 2);
                            sh.StoredProduct -= moved;
                            float earned = moved * 65f;
                            gang.DirtyCash += earned;
                            GangNotifications.Push("Crew Sales", "Your dealers moved " + moved + " stash units for $" + earned.ToString("0") + " dirty cash.", NotificationKind.Good);
                        }
                    }

                    foreach (var c in gang.Crew)
                    {
                        if (c.UnavailableDays > 0) c.UnavailableDays--;
                    }

                    if (gang.Members > 1)
                    {
                        float payroll = (gang.Members - 1) * 25f;
                        if (gang.Cash >= payroll)
                        {
                            gang.Cash -= payroll;
                            foreach (var c in gang.Crew)
                                c.Loyalty = Math.Min(100f, c.Loyalty + 3f);
                        }
                        else
                        {
                            gang.Cash = 0f;
                            for (int i = gang.Crew.Count - 1; i >= 0; i--)
                            {
                                gang.Crew[i].Loyalty = Math.Max(0f, gang.Crew[i].Loyalty - 20f);
                                if (gang.Crew[i].Loyalty <= 40f && !gang.Crew[i].IsSnitch && rng.NextDouble() < 0.35)
                                {
                                    gang.Crew[i].IsSnitch = true;
                                    GangNotifications.Push("Informant Alert!", "Word is " + gang.Crew[i].Name + " might be talking to the DEA!", NotificationKind.Bad);
                                }
                                if (gang.Crew[i].Loyalty <= 15f && gang.Members > 1)
                                {
                                    string name = gang.Crew[i].Name;
                                    gang.Crew.RemoveAt(i);
                                    gang.Members--;
                                    AddHeat(gang, 12f);
                                    GangNotifications.Push("Crew Desertion!", name + " walked out over missed payroll and tipped off the cops!", NotificationKind.Bad);
                                }
                            }
                            GangNotifications.Push("Missed Payroll", "Could not cover $" + payroll.ToString("0") + " crew cut — loyalty dropped!", NotificationKind.Warn);
                        }
                    }

                    // High heat can also flip a random crew member into a snitch
                    if (gang.Heat >= 65f && gang.Crew.Count > 0 && rng.NextDouble() < 0.25)
                    {
                        var pick = gang.Crew[rng.Next(gang.Crew.Count)];
                        if (!pick.IsSnitch)
                        {
                            pick.IsSnitch = true;
                            GangNotifications.Push("Rat in the Crew!", pick.Name + " flipped to the DEA under pressure! Deal with them fast.", NotificationKind.Bad);
                        }
                    }
                }

                float decay = string.IsNullOrEmpty(gang.SafehouseId) ? 5f : 10f;
                gang.Heat = Math.Max(0f, gang.Heat - decay);
            }
        }

        public static int UnassignedMembers(GangState gang)
        {
            if (gang == null) return 0;
            return Math.Max(0, gang.Members - (gang.Dealers + gang.Enforcers + gang.Lookouts));
        }

        public static void ClampRoles(GangState gang)
        {
            if (gang == null) return;
            gang.Dealers = Math.Max(0, gang.Dealers);
            gang.Enforcers = Math.Max(0, gang.Enforcers);
            gang.Lookouts = Math.Max(0, gang.Lookouts);
            while (gang.Dealers + gang.Enforcers + gang.Lookouts > gang.Members)
            {
                if (gang.Lookouts > 0) gang.Lookouts--;
                else if (gang.Enforcers > 0) gang.Enforcers--;
                else if (gang.Dealers > 0) gang.Dealers--;
                else break;
            }
        }

        public static float GetCombatPower(GangState gang)
        {
            if (gang == null) return 0f;
            return gang.Members * (1f + gang.Enforcers * 0.12f);
        }

        public static float GetRiskMultiplier(GangState gang)
        {
            if (gang == null) return 1f;
            float reduction = Math.Min(0.5f, gang.Lookouts * 0.05f);
            float heatMult = gang.Heat >= 70f ? 1.5f : (gang.Heat >= 40f ? 1.2f : 1f);
            return (1f - reduction) * heatMult;
        }

        public static void AddHeat(GangState gang, float amount)
        {
            if (gang == null) return;
            gang.Heat = Math.Max(0f, Math.Min(100f, gang.Heat + amount));
        }

        public static bool BribePolice(GangState gang, float cost = 150f, float heatReduction = 30f)
        {
            if (gang == null || gang.Cash < cost || gang.Heat <= 0f) return false;
            gang.Cash -= cost;
            gang.Heat = Math.Max(0f, gang.Heat - heatReduction);
            return true;
        }

        public static float LaunderDirtyCash(GangState gang, float amount)
        {
            if (gang == null || gang.DirtyCash <= 0f || amount <= 0f) return 0f;
            float toLaunder = Math.Min(amount, gang.DirtyCash);
            float fee = GetLaunderFee(gang);
            float clean = toLaunder * (1f - fee);
            gang.DirtyCash -= toLaunder;
            gang.Cash += clean;
            AddHeat(gang, 4f);
            return clean;
        }

        public static int GetGangRankIndex(GangState gang)
        {
            if (gang == null) return 0;
            float score = gang.SpotIds.Count * 15f + gang.Reputation;
            if (score >= 120f) return 3; // Kingpins
            if (score >= 70f) return 2;  // Cartel
            if (score >= 30f) return 1;  // Syndicate
            return 0;                    // Street Crew
        }

        public static string GetGangRankName(GangState gang)
        {
            switch (GetGangRankIndex(gang))
            {
                case 3: return "Kingpins";
                case 2: return "Cartel";
                case 1: return "Syndicate";
                default: return "Street Crew";
            }
        }

        public static int GetEffectiveMembersCap(GangState gang)
        {
            int baseCap = Config != null ? Config.MembersCap : 30;
            return baseCap + GetGangRankIndex(gang) * 5;
        }

        public static float GetLaunderFee(GangState gang)
        {
            switch (GetGangRankIndex(gang))
            {
                case 3: return 0.05f;
                case 2: return 0.08f;
                case 1: return 0.12f;
                default: return 0.15f;
            }
        }

        public static float GetBribeCost(GangState gang)
        {
            switch (GetGangRankIndex(gang))
            {
                case 3: return 75f;
                case 2: return 100f;
                case 1: return 125f;
                default: return 150f;
            }
        }

        public static bool BailOutCrewMember(GangState gang, CrewMemberState member, float cost = 100f)
        {
            if (gang == null || member == null || member.UnavailableDays <= 0 || gang.Cash < cost) return false;
            gang.Cash -= cost;
            member.UnavailableDays = 0;
            member.Loyalty = Math.Min(100f, member.Loyalty + 5f);
            return true;
        }

        public static void RunRivalAI(System.Random rng)
        {
            int cap = Config != null ? Config.MembersCap : 30;
            var unclaimed = new List<SpotState>();
            foreach (var s in Data.Spots)
                if (s.OwnerGangId == null) unclaimed.Add(s);

            foreach (var rival in Data.Gangs)
            {
                if (rival.IsPlayerGang) continue;

                // Recruit if rival has spare cash
                if (rival.Cash >= 150f && rival.Members < cap && rng.NextDouble() < 0.4)
                {
                    rival.Cash -= 100f;
                    rival.Members++;
                }

                // Claim an unclaimed spot
                if (unclaimed.Count > 0 && rng.NextDouble() < 0.35)
                {
                    int idx = rng.Next(unclaimed.Count);
                    SpotState spot = unclaimed[idx];
                    unclaimed.RemoveAt(idx);
                    spot.OwnerGangId = rival.Id;
                    if (!rival.SpotIds.Contains(spot.Id)) rival.SpotIds.Add(spot.Id);
                    TurfWarSystem.TryClaimDistrict(spot.DistrictId, rival.Id, Data);
                    GangNotifications.Push("Rival Expansion", rival.Name + " claimed an unclaimed spot!", NotificationKind.Warn);
                }
            }
        }

        private static int _daysSinceLastTurfWar;

        /// <summary>
        /// Runs a complete daily simulation step: spot income, turf wars, and random events,
        /// posting readable updates to GangNotifications.
        /// </summary>
        public static void AdvanceFullDay(System.Random rng)
        {
            if (rng == null) rng = new System.Random();
            TickDay(rng);
            RunRivalAI(rng);

            var warResults = TurfWarSystem.TickDay(Data, Config, _daysSinceLastTurfWar, rng, out _daysSinceLastTurfWar);
            foreach (var w in warResults)
            {
                GangState atk = GetGang(w.AttackerId);
                GangState def = w.DefenderId != null ? GetGang(w.DefenderId) : null;
                GangState win = GetGang(w.WinnerId);
                GangNotifications.Push(
                    "Turf War",
                    (atk != null ? atk.Name : "Rival") + " vs " + (def != null ? def.Name : "Unclaimed") +
                    " — Winner: " + (win != null ? win.Name : w.WinnerId),
                    win != null && win.IsPlayerGang ? NotificationKind.Good : NotificationKind.Warn);
            }

            GangState player = GetPlayerGang();
            if (player != null)
            {
                var evt = RandomEventSystem.TickDay(player, Data, Config, rng);
                if (evt != null)
                {
                    GangNotifications.Push(
                        "Daily Event: " + evt.EventType,
                        string.IsNullOrEmpty(evt.Description) ? evt.EventType.ToString() : evt.Description,
                        evt.EventType == RandomEventSystem.EventType.Windfall ? NotificationKind.Good : NotificationKind.Warn);
                }
            }
        }

        /// <summary>
        /// Seeds starter side quests if none are currently registered.
        /// </summary>
        public static void SeedStarterQuestsIfEmpty(System.Random rng)
        {
            if (SideQuestSystem.AllQuests.Count > 0) return;

            GangState player = GetPlayerGang();
            string giverId = player != null ? player.Id : "friend";
            foreach (var g in Data.Gangs)
            {
                if (!g.IsPlayerGang) { giverId = g.Id; break; }
            }

            SideQuestSystem.AddQuest(giverId, "Claim your first turf spot", 200f, 10f);
            SideQuestSystem.AddQuest(giverId, "Designate a gang safehouse", 150f, 5f);
            SideQuestSystem.AddQuest(giverId, "Complete a backdoor deal with a rival", 300f, 10f);
        }
    }
}
