using System;
using System.IO;
using System.Text;
using GangMod.Core;
using GangMod.Integration;
using GangMod.Patches;
using GangMod.Systems;
using GangMod.UI;
using Il2CppScheduleOne.GameTime;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Persistence;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GangMod.Plugin), "Schedule I Gang Mod", GangMod.Plugin.ModVersion, "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace GangMod
{
    public class Plugin : MelonMod
    {
        public const string ModVersion = "0.1.0";

        private readonly GangBoardWindow _board = new GangBoardWindow();
        private readonly System.Random _rng = new System.Random();

        private bool _wasGameLoaded;
        private bool _friendOfferActive;
        private string _friendOfferName;
        private int _lastElapsedDays = -1;

        public static string CurrentSaveId { get; private set; }

        public override void OnInitializeMelon()
        {
            SafeRunner.Run("Plugin.OnInitializeMelon", () =>
            {
                string configPath = Path.Combine("UserData", "gangmod.json");
                if (!File.Exists(configPath)) configPath = Path.Combine("Mods", "GangMod", "gangmod.json");
                if (!File.Exists(configPath)) configPath = Path.Combine("GangMod", "gangmod.json");

                GangConfig config = GangConfig.Load(configPath);
                GangManager.Initialize(config);
                GangKeybinds.Load();

                CrashDump.FolderPath = Path.Combine("GangMod_CrashDumps");
                CrashDump.StateSnapshot = () =>
                {
                    var player = GangManager.GetPlayerGang();
                    var data = GangManager.Data;
                    string baseInfo = "SaveId=" + (CurrentSaveId ?? "(none)") +
                                      " | Unlocked=" + GangManager.IsUnlocked() +
                                      " | Districts=" + (data != null ? data.Districts.Count : 0) +
                                      " | Spots=" + (data != null ? data.Spots.Count : 0) +
                                      " | Truces=" + (data != null ? data.ActiveTruces.Count : 0);
                    if (player == null)
                        return baseInfo + "\nPlayer Gang: (none)";

                    return baseInfo +
                           "\nPlayer Gang: " + player.Name + " (" + player.ColorHex + ")" +
                           "\nMembers: " + player.Members + " (Dealers=" + player.Dealers +
                           ", Enforcers=" + player.Enforcers + ", Lookouts=" + player.Lookouts + ")" +
                           "\nCash: $" + player.Cash.ToString("0.00") +
                           " | Heat: " + player.Heat.ToString("0") + "/100" +
                           " | Rep: " + player.Reputation.ToString("0.0") +
                           " | Safehouse: " + (player.SafehouseId ?? "(none)") +
                           " | Owned Spots: " + player.SpotIds.Count;
                };

                HarmonyInstance.PatchAll(typeof(Plugin).Assembly);
                if (!IntegrityGuard.Verify())
                {
                    MelonLogger.Error("GangMod integrity verification failed. Reinstall via the official installer.");
                    return;
                }
                AutoUpdater.CheckForUpdateAsync(ModVersion);

                MelonLogger.Msg("Schedule I Gang Mod v" + ModVersion + " loaded! Press F8 in-game to open the Gang Board.");
            });
        }

        public override void OnUpdate()
        {
            if (IntegrityGuard.TamperDetected) return;
            SafeRunner.Run("Plugin.OnUpdate", () =>
            {
                if (Input.GetKeyDown(GangKeybinds.GangBoard))
                {
                    _board.Toggle();
                }
                if (Input.GetKeyDown(GangKeybinds.TerritoryMap))
                {
                    _board.ToggleMapOverlay();
                }

                bool isLoaded = false;
                try
                {
                    isLoaded = LoadManager.Instance != null && LoadManager.Instance.IsGameLoaded;
                }
                catch
                {
                    isLoaded = false;
                }

                if (isLoaded && !_wasGameLoaded)
                {
                    OnGameLoaded();
                }
                else if (!isLoaded && _wasGameLoaded)
                {
                    OnGameUnloaded();
                }
                _wasGameLoaded = isLoaded;

                if (!isLoaded) return;

                // Check childhood friend unlock threshold against player's cash balance
                if (!GangManager.IsUnlocked() && MoneyManager.Instance != null)
                {
                    if (!_friendOfferActive)
                    {
                        float cash = MoneyManager.Instance.cashBalance;
                        if (FriendUnlockPatch.CanOfferUnlock(cash))
                        {
                            _friendOfferActive = true;
                            _friendOfferName = GameBridge.TryOfferFriendUnlockInWorld() ?? "Childhood Friend";
                            GangNotifications.Push(
                                _friendOfferName,
                                "Walked up to you! Press [Y] to accept and start a gang (or [N] to decline).",
                                NotificationKind.Good);
                        }
                    }
                    else
                    {
                        if (Input.GetKeyDown(KeyCode.Y))
                        {
                            _friendOfferActive = false;
                            FriendUnlockPatch.OnAccept();
                            GameBridge.ShowFriendAcceptedDialogue();
                            VoicePlayer.PlayCue("friend_accept");
                            GangNotifications.Push(
                                "Gang Board Unlocked!",
                                "Press " + GangKeybinds.GangBoard + " to found your gang.",
                                NotificationKind.Good);
                        }
                        else if (Input.GetKeyDown(KeyCode.N))
                        {
                            _friendOfferActive = false;
                            GangNotifications.Push("Offer Postponed", "Press " + GangKeybinds.GangBoard + " anytime to unlock later.", NotificationKind.Info);
                        }
                    }
                }

                // Watch in-game day progression
                if (TimeManager.Instance != null)
                {
                    int elapsed = TimeManager.Instance.ElapsedDays;
                    if (_lastElapsedDays < 0)
                    {
                        _lastElapsedDays = elapsed;
                    }
                    else if (elapsed > _lastElapsedDays)
                    {
                        int daysPassed = elapsed - _lastElapsedDays;
                        _lastElapsedDays = elapsed;

                        if (GangManager.GetPlayerGang() != null)
                        {
                            for (int i = 0; i < daysPassed; i++)
                            {
                                GangManager.AdvanceFullDay(_rng);
                            }

                            if (elapsed > 0 && elapsed % 7 == 0)
                            {
                                float rent = SafehousePatch.ChargeWeeklyRent();
                                if (rent > 0f)
                                {
                                    GangNotifications.Push("Safehouse Rent", "Weekly rent processed: $" + rent.ToString("0"), NotificationKind.Info);
                                }
                            }

                            MapOverlay.Refresh();
                        }
                    }
                }
            });
        }

        public override void OnGUI()
        {
            _board.Draw();
        }

        private void OnGameLoaded()
        {
            CurrentSaveId = ResolveSaveId();
            SaveLoadPatch.LoadFor(CurrentSaveId);
            _lastElapsedDays = TimeManager.Instance != null ? TimeManager.Instance.ElapsedDays : 0;
            MapOverlay.Refresh();

            if (GangManager.GetPlayerGang() != null)
            {
                GangNotifications.Push("Gang Loaded", GangManager.GetPlayerGang().Name + " ready. Press F8 for Gang Board.", NotificationKind.Info);
            }
        }

        private void OnGameUnloaded()
        {
            CurrentSaveId = null;
            _lastElapsedDays = -1;
            _friendOfferActive = false;
            _friendOfferName = null;
            GangNotifications.Clear();
        }

        private static string ResolveSaveId()
        {
            try
            {
                var info = LoadManager.Instance != null ? LoadManager.Instance.ActiveSaveInfo : null;
                if (info != null)
                {
                    string raw = "slot" + info.SaveSlotNumber + "_" + (info.OrganisationName ?? "save");
                    var sb = new StringBuilder(raw.Length);
                    foreach (char c in raw)
                    {
                        sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
                    }
                    return sb.ToString();
                }
            }
            catch
            {
                // Fall back to default save id
            }
            return "default";
        }
    }
}
