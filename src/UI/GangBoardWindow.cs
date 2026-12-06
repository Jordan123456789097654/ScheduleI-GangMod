using System;
using System.Collections.Generic;
using GangMod.Core;
using GangMod.Integration;
using GangMod.Patches;
using GangMod.Systems;
using UnityEngine;

namespace GangMod.UI
{
    /// <summary>
    /// On-screen Gang Board & toast overlay drawn with Unity IMGUI (OnGUI).
    /// Press F8 to open/close. Works both for founding a gang and managing all gang systems.
    /// </summary>
    public class GangBoardWindow
    {
        private readonly GangBoardUI _form = new GangBoardUI();
        private readonly System.Random _rng = new System.Random();

        private Rect _windowRect = new Rect(40, 40, 580, 500);
        private const int WindowId = 9001;

        private bool _windowVisible;
        private bool _showMapOverlay;
        private bool _editingName;
        private int _tabIndex;
        private Vector2 _scrollPos;

        private float _safehouseCashAmount = 100f;
        private string _safehouseIdInput = "Safehouse_Main";

        private static readonly string[] NamePresets =
        {
            "Green Syndicate", "Night Owls", "Street Kings", "Iron Ravens"
        };

        private static readonly string[] TabNames =
        {
            "Overview", "Territory", "Ops", "Diplomacy", "Safehouse", "Quests & Log"
        };

        public bool IsOpen => _windowVisible;

        public void Toggle()
        {
            if (_windowVisible)
            {
                _windowVisible = false;
                _form.Close();
                return;
            }

            _windowVisible = true;
            if (GangManager.IsUnlocked() && GangManager.GetPlayerGang() == null)
            {
                _form.Open();
                if (string.IsNullOrWhiteSpace(_form.Name))
                    _form.Name = NamePresets[0];
            }
        }

        public void ToggleMapOverlay()
        {
            _showMapOverlay = !_showMapOverlay;
        }

        public void Draw()
        {
            DrawToasts();
            MapOverlay.DrawLiveOverlay(_showMapOverlay || GameBridge.IsPhoneMapOpen());

            if (!_windowVisible) return;
            SafeRunner.Run("GangBoardWindow.Draw", () =>
            {
                _windowRect = GUI.Window(WindowId, _windowRect, (GUI.WindowFunction)DrawWindow, "Schedule I — Gang Board (F8)");
            });
        }

        private void DrawToasts()
        {
            SafeRunner.Run("GangBoardWindow.DrawToasts", () =>
            {
                var toasts = GangNotifications.GetActiveToasts(Time.realtimeSinceStartup);
                if (toasts.Count == 0) return;

                float width = 340f;
                float x = Screen.width - width - 16f;
                float y = 16f;

                for (int i = 0; i < toasts.Count; i++)
                {
                    var t = toasts[i];
                    Color prev = GUI.backgroundColor;
                    GUI.backgroundColor = KindToColor(t.Kind);

                    Rect boxRect = new Rect(x, y, width, 54f);
                    GUI.Box(boxRect, GUIContent.none);
                    GUILayout.BeginArea(new Rect(x + 8f, y + 4f, width - 16f, 46f));
                    GUILayout.Label("<b>" + t.Title + "</b>", RichLabel());
                    GUILayout.Label(t.Message);
                    GUILayout.EndArea();

                    GUI.backgroundColor = prev;
                    y += 60f;
                }
            });
        }

        private void DrawWindow(int id)
        {
            SafeRunner.Run("GangBoardWindow.DrawWindow", () =>
            {
                GUILayout.BeginVertical();

                if (!GangManager.IsUnlocked())
                {
                    DrawLockedView();
                }
                else if (GangManager.GetPlayerGang() == null)
                {
                    DrawCreateGangView();
                }
                else
                {
                    DrawDashboardView();
                }

                GUILayout.EndVertical();
                GUI.DragWindow(new Rect(0, 0, 10000, 24));
            });
        }

        private void DrawLockedView()
        {
            GUILayout.Space(12);
            GUILayout.Label("<b>Gang Board Locked</b>", RichLabel());
            GUILayout.Space(6);
            GUILayout.Label("Reach $" + GangManager.Config.UnlockCashThreshold.ToString("0") +
                            " cash and accept your childhood friend's offer to unlock the Gang Board.");
            GUILayout.Space(12);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Unlock Now (Manual)"))
            {
                FriendUnlockPatch.OnAccept();
                _form.Open();
            }
            if (GUILayout.Button("Close"))
            {
                Toggle();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawCreateGangView()
        {
            if (_editingName)
            {
                try
                {
                    string typed = Input.inputString;
                    if (!string.IsNullOrEmpty(typed))
                    {
                        foreach (char c in typed)
                        {
                            if (c == '\b')
                            {
                                if (!string.IsNullOrEmpty(_form.Name))
                                    _form.Name = _form.Name.Substring(0, _form.Name.Length - 1);
                            }
                            else if (c == '\n' || c == '\r')
                            {
                                _editingName = false;
                            }
                            else if (!char.IsControl(c) && (_form.Name == null || _form.Name.Length < 24))
                            {
                                _form.Name = (_form.Name ?? "") + c;
                            }
                        }
                    }
                }
                catch
                {
                    _editingName = false;
                }
            }

            GUILayout.Label("<b>Found Your Gang</b>", RichLabel());
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Gang name: <b>" + (string.IsNullOrEmpty(_form.Name) ? "(none)" : _form.Name) + "</b>", RichLabel());
            if (GUILayout.Button(_editingName ? "Done Typing" : "Type Name", GUILayout.Width(100)))
            {
                _editingName = !_editingName;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            foreach (string preset in NamePresets)
            {
                if (GUILayout.Button(preset))
                {
                    _form.Name = preset;
                    _editingName = false;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("Gang color");
            GUILayout.BeginHorizontal();
            foreach (string hex in GangBoardUI.ColorPresets)
            {
                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = ParseHexColor(hex, Color.gray);
                string marker = _form.ColorHex == hex ? "X" : " ";
                if (GUILayout.Button(marker, GUILayout.Width(36), GUILayout.Height(24)))
                {
                    _form.ColorHex = hex;
                }
                GUI.backgroundColor = prev;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Selected: " + _form.ColorHex);

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Starting members: <b>" + _form.StartingMembers + "</b> (1-" + GangManager.Config.MembersCap + ")", RichLabel());
            if (GUILayout.Button("-1", GUILayout.Width(40)))
                _form.StartingMembers = Math.Max(1, _form.StartingMembers - 1);
            if (GUILayout.Button("+1", GUILayout.Width(40)))
                _form.StartingMembers = Math.Min(GangManager.Config.MembersCap, _form.StartingMembers + 1);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Starting cash: <b>$" + _form.StartingCash.ToString("0") + "</b>", RichLabel());
            if (GUILayout.Button("-$50", GUILayout.Width(50)))
                _form.StartingCash = Math.Max(0f, _form.StartingCash - 50f);
            if (GUILayout.Button("+$50", GUILayout.Width(50)))
                _form.StartingCash += 50f;
            if (GUILayout.Button("+$100", GUILayout.Width(55)))
                _form.StartingCash += 100f;
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            foreach (string error in _form.Errors)
            {
                GUILayout.Label("<color=#ff6b6b>" + error + "</color>", RichLabel());
            }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Found Gang"))
            {
                if (_form.Confirm())
                {
                    _tabIndex = 0;
                    MapOverlay.Refresh();
                }
            }
            if (GUILayout.Button("Cancel"))
            {
                Toggle();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawDashboardView()
        {
            _tabIndex = GUILayout.Toolbar(_tabIndex, TabNames);
            GUILayout.Space(6);

            _scrollPos = GUILayout.BeginScrollView(_scrollPos, GUILayout.Height(395));
            switch (_tabIndex)
            {
                case 0: DrawOverviewTab(); break;
                case 1: DrawTerritoryTab(); break;
                case 2: DrawOpsTab(); break;
                case 3: DrawDiplomacyTab(); break;
                case 4: DrawSafehouseTab(); break;
                case 5: DrawQuestsAndLogTab(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Close (F8)")) Toggle();
            GUILayout.EndHorizontal();
        }

        private void DrawOverviewTab()
        {
            GangState player = GangManager.GetPlayerGang();
            if (player == null) return;

            float dailyIncome = 0f;
            foreach (var spot in GangManager.Data.Spots)
                if (spot.OwnerGangId == player.Id) dailyIncome += spot.IncomePerDay;

            GUILayout.BeginHorizontal();
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = ParseHexColor(player.ColorHex, Color.white);
            GUILayout.Button(" ", GUILayout.Width(24), GUILayout.Height(24));
            GUI.backgroundColor = prev;
            GUILayout.Label("<b>" + player.Name + "</b> (" + player.ColorHex + ")", RichLabel());
            GUILayout.EndHorizontal();

            GUILayout.Label("Members: " + player.Members + " / " + GangManager.Config.MembersCap +
                            "  (Combat Power: " + GangManager.GetCombatPower(player).ToString("0.0") + ")");
            GUILayout.Label("Gang Cash: $" + player.Cash.ToString("0.00") +
                            "  |  Player Cash: $" + GameBridge.GetPlayerCash().ToString("0.00") +
                            "  (+$" + dailyIncome.ToString("0") + "/d)");
            GUILayout.Label("Police Heat: <b>" + player.Heat.ToString("0") + "/100</b> | Rep: " +
                            player.Reputation.ToString("0.0") + " | Districts: " + player.DistrictIds.Count, RichLabel());
            GUILayout.Label("Safehouse: " + (string.IsNullOrEmpty(player.SafehouseId) ? "None" : player.SafehouseId + " (+" + (SafehousePatch.DefenseBonus() * 100f).ToString("0") + "% def)"));

            GUILayout.Space(6);
            GUILayout.Label("<b>Crew Roles</b> (Unassigned: " + GangManager.UnassignedMembers(player) + ")", RichLabel());
            DrawRoleRow("Dealers (+$25/d)", ref player.Dealers, player);
            DrawRoleRow("Enforcers (+12% power)", ref player.Enforcers, player);
            DrawRoleRow("Lookouts (-5% risk)", ref player.Lookouts, player);

            GUILayout.Space(6);
            GUILayout.Label("<b>Quick Actions & Cash Sync</b>", RichLabel());
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Recruit ($100)"))
            {
                if (player.Members >= GangManager.Config.MembersCap)
                {
                    GangNotifications.Push("Recruit Failed", "Member cap (" + GangManager.Config.MembersCap + ") reached.", NotificationKind.Warn);
                }
                else if (player.Cash < 100f)
                {
                    GangNotifications.Push("Recruit Failed", "Need $100 gang cash to recruit.", NotificationKind.Warn);
                }
                else
                {
                    player.Cash -= 100f;
                    player.Members += 1;
                    GangNotifications.Push("New Recruit", player.Name + " now has " + player.Members + " members.", NotificationKind.Good);
                }
            }
            if (GUILayout.Button("Bribe Police ($150)"))
            {
                if (GangManager.BribePolice(player, 150f, 30f))
                    GangNotifications.Push("Police Bribed", "Heat dropped by 30 (now " + player.Heat.ToString("0") + ").", NotificationKind.Good);
                else
                    GangNotifications.Push("Bribe Failed", "Need $150 gang cash and Heat > 0.", NotificationKind.Warn);
            }
            if (GUILayout.Button("Advance 1 Day"))
            {
                GangManager.AdvanceFullDay(_rng);
                MapOverlay.Refresh();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Player -> Gang ($100)"))
            {
                if (GameBridge.TryChangePlayerCash(-100f))
                {
                    player.Cash += 100f;
                    GangNotifications.Push("Cash Sync", "Moved $100 from player wallet to gang.", NotificationKind.Good);
                }
                else
                {
                    GangNotifications.Push("Cash Sync", "Not enough cash in player wallet.", NotificationKind.Warn);
                }
            }
            if (GUILayout.Button("Gang -> Player ($100)"))
            {
                if (player.Cash >= 100f && GameBridge.TryChangePlayerCash(100f))
                {
                    player.Cash -= 100f;
                    GangNotifications.Push("Cash Sync", "Moved $100 from gang to player wallet.", NotificationKind.Good);
                }
                else
                {
                    GangNotifications.Push("Cash Sync", "Need $100 gang cash (or MoneyManager inactive).", NotificationKind.Warn);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("<b>Rival Gangs</b>", RichLabel());
            foreach (var g in GangManager.AllGangs())
            {
                if (g.IsPlayerGang) continue;
                float rel = GetRelation(player, g.Id);
                string truce = DiplomacySystem.AreTruced(player.Id, g.Id, GangManager.Data) ? " [TRUCE]" : "";
                GUILayout.Label("- " + g.Name + " | Members: " + g.Members + " | Cash: $" + g.Cash.ToString("0") +
                                " | Spots: " + g.SpotIds.Count + " | Rel: " + rel.ToString("0") + truce);
            }
        }

        private void DrawTerritoryTab()
        {
            GangState player = GangManager.GetPlayerGang();
            if (player == null) return;

            if (GangManager.Data.Districts.Count == 0)
            {
                GUILayout.Label("No districts loaded yet.");
                if (GUILayout.Button("Load Default Districts"))
                {
                    GangManager.EnsureDistrictsFromGameAreas(GangBoardUI.GameAreas());
                    MapOverlay.Refresh();
                }
                return;
            }

            foreach (var d in GangManager.Data.Districts)
            {
                GangState dOwner = d.OwnerGangId != null ? GangManager.GetGang(d.OwnerGangId) : null;
                GUILayout.Label("<b>" + d.DisplayName + "</b> — Owner: " + (dOwner != null ? dOwner.Name : "Unclaimed"), RichLabel());

                foreach (var spotId in d.SpotIds)
                {
                    SpotState spot = GangManager.Data.Spots.Find(s => s.Id == spotId);
                    if (spot == null) continue;
                    GangState sOwner = spot.OwnerGangId != null ? GangManager.GetGang(spot.OwnerGangId) : null;

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("  Spot " + spot.Id + " ($" + spot.IncomePerDay.ToString("0") + "/d) — " +
                                    (sOwner != null ? sOwner.Name : "Unclaimed"));
                    if (spot.OwnerGangId != player.Id)
                    {
                        bool truced = sOwner != null && DiplomacySystem.AreTruced(player.Id, sOwner.Id, GangManager.Data);
                        GUI.enabled = !truced;
                        if (GUILayout.Button(truced ? "Truced" : (sOwner == null ? "Claim" : "Attack"), GUILayout.Width(80)))
                        {
                            string winnerId = TurfWarSystem.ResolveSpotWar(
                                player, sOwner, spot, GangManager.Data, _rng, SafehousePatch.DefenseBonus());
                            GangState winner = GangManager.GetGang(winnerId);
                            GameBridge.TryTriggerLiveAmbushOrFight();
                            VoicePlayer.PlayCue(winnerId == player.Id ? "turf_won" : "turf_lost");
                            GangNotifications.Push(
                                winnerId == player.Id ? "Turf Won!" : "Turf Lost",
                                (winner != null ? winner.Name : winnerId) + " claimed spot " + spot.Id + " in " + d.DisplayName + ".",
                                winnerId == player.Id ? NotificationKind.Good : NotificationKind.Bad);
                            MapOverlay.Refresh();
                        }
                        GUI.enabled = true;
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.Space(4);
            }
        }

        private void DrawOpsTab()
        {
            GangState player = GangManager.GetPlayerGang();
            if (player == null) return;

            GUILayout.Label("<b>Backdoor Deals</b>", RichLabel());
            foreach (var rival in GangManager.AllGangs())
            {
                if (rival.IsPlayerGang) continue;
                GUILayout.BeginHorizontal();
                GUILayout.Label(rival.Name + " (Cash: $" + rival.Cash.ToString("0") + ")");
                if (GUILayout.Button("Deal ($150)", GUILayout.Width(100)))
                {
                    var deal = BackdoorSystem.AttemptDeal(player, rival, 150f, GangManager.Config, _rng);
                    if (deal.Success)
                    {
                        GangNotifications.Push("Backdoor Deal", "Made $150 with " + rival.Name + ".", NotificationKind.Good);
                    }
                    else
                    {
                        var exp = BackdoorSystem.ApplyExposure(player, rival, deal.ExposedBy, GangManager.Data, _rng);
                        GangNotifications.Push(
                            "Deal Exposed!",
                            "Exposed by " + exp.ExposedBy + " during deal with " + rival.Name +
                            (exp.CashLost > 0f ? " (-$" + exp.CashLost.ToString("0") + ")" : ""),
                            NotificationKind.Bad);
                    }
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(10);
            GUILayout.Label("<b>Travel & Risk Checks</b>", RichLabel());
            if (GUILayout.Button("Run Trip Ambush Check"))
            {
                GangState ambusher = null;
                foreach (var g in GangManager.AllGangs())
                {
                    if (!g.IsPlayerGang && !DiplomacySystem.AreTruced(player.Id, g.Id, GangManager.Data))
                    {
                        ambusher = g;
                        break;
                    }
                }
                var res = AmbushSystem.ProcessAmbush(ambusher, player, GangManager.Config, _rng);
                if (res.Outcome == AmbushOutcome.NoAmbush)
                    GangNotifications.Push("Safe Trip", "No ambush on this trip.", NotificationKind.Info);
                else if (res.Outcome == AmbushOutcome.Avoided)
                    GangNotifications.Push("Ambush Avoided", "Dodged an ambush!", NotificationKind.Good);
                else if (res.Outcome == AmbushOutcome.PlayerWon)
                {
                    GameBridge.TryTriggerLiveAmbushOrFight();
                    VoicePlayer.PlayCue("ambush_win");
                    GangNotifications.Push("Ambush Repelled!", "Fought off the ambushers!", NotificationKind.Good);
                }
                else
                {
                    GameBridge.TryTriggerLiveAmbushOrFight();
                    VoicePlayer.PlayCue("ambush_loss");
                    GangNotifications.Push("Ambushed!", "Lost $" + res.PlayerCashLost.ToString("0") + " and " + res.PlayerMembersLost + " member(s).", NotificationKind.Bad);
                }
            }

            if (GUILayout.Button("Simulate Failed Raid (Severity 0.5)"))
            {
                var rf = RaidSystem.ApplyRaidFailure(player, GangManager.Data, GangManager.Config, 0.5f, _rng);
                GangNotifications.Push("Raid Failed",
                    "Lost " + rf.MembersLost + " members, $" + rf.CashLost.ToString("0") + ", " + rf.SpotIdsLost.Count + " spots.",
                    NotificationKind.Bad);
                MapOverlay.Refresh();
            }
        }

        private void DrawDiplomacyTab()
        {
            GangState player = GangManager.GetPlayerGang();
            if (player == null) return;

            foreach (var rival in GangManager.AllGangs())
            {
                if (rival.IsPlayerGang) continue;
                float rel = GetRelation(player, rival.Id);
                bool truced = DiplomacySystem.AreTruced(player.Id, rival.Id, GangManager.Data);

                GUILayout.Label("<b>" + rival.Name + "</b> — Relation: " + rel.ToString("0") + (truced ? " (Truced)" : ""), RichLabel());
                GUILayout.BeginHorizontal();
                if (!truced)
                {
                    if (GUILayout.Button("Propose Truce"))
                    {
                        DiplomacySystem.ProposeTruce(player, rival, GangManager.Data);
                        GangNotifications.Push("Truce Signed", "Truce active with " + rival.Name + ".", NotificationKind.Good);
                    }
                }
                else
                {
                    if (GUILayout.Button("Break Truce"))
                    {
                        DiplomacySystem.BreakTruce(player, rival, GangManager.Data);
                        GangNotifications.Push("Truce Broken", "Truce with " + rival.Name + " ended!", NotificationKind.Warn);
                    }
                }
                if (GUILayout.Button("Form Alliance"))
                {
                    DiplomacySystem.FormAlliance(player, rival, GangManager.Data);
                    GangNotifications.Push("Alliance Formed", "Allied with " + rival.Name + ".", NotificationKind.Good);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }
        }

        private void DrawSafehouseTab()
        {
            GangState player = GangManager.GetPlayerGang();
            if (player == null) return;

            SafehouseState current = null;
            if (!string.IsNullOrEmpty(player.SafehouseId))
                current = GangManager.Data.Safehouses.Find(s => s.Id == player.SafehouseId);

            if (current == null)
            {
                GUILayout.Label("No safehouse designated.");

                try
                {
                    var owned = Il2CppScheduleOne.Property.Property.OwnedProperties;
                    if (owned != null && owned.Count > 0)
                    {
                        GUILayout.Label("<b>Your Owned Properties:</b>", RichLabel());
                        for (int i = 0; i < owned.Count; i++)
                        {
                            var prop = owned[i];
                            if (prop == null) continue;
                            string pCode = string.IsNullOrEmpty(prop.PropertyCode) ? prop.PropertyName : prop.PropertyCode;
                            string pName = string.IsNullOrEmpty(prop.PropertyName) ? pCode : prop.PropertyName;
                            GUILayout.BeginHorizontal();
                            GUILayout.Label("  " + pName);
                            if (GUILayout.Button("Set Safehouse", GUILayout.Width(110)))
                            {
                                if (SafehousePatch.Designate(pCode, false, 0f))
                                {
                                    GangNotifications.Push("Safehouse Set", pName + " is now your gang safehouse.", NotificationKind.Good);
                                }
                            }
                            GUILayout.EndHorizontal();
                        }
                        GUILayout.Space(6);
                    }
                }
                catch
                {
                    // Ignore if Property.OwnedProperties is not available yet
                }

                GUILayout.Label("Or designate manual fallback:");
                if (GUILayout.Button("Designate '" + _safehouseIdInput + "' (Owned)"))
                {
                    if (!string.IsNullOrWhiteSpace(_safehouseIdInput) &&
                        SafehousePatch.Designate(_safehouseIdInput.Trim(), false, 0f))
                    {
                        GangNotifications.Push("Safehouse Set", _safehouseIdInput.Trim() + " is now your gang safehouse.", NotificationKind.Good);
                    }
                }
                return;
            }

            GUILayout.Label("<b>Safehouse: " + current.Id + "</b>", RichLabel());
            GUILayout.Label("Defense Bonus: +" + (SafehousePatch.DefenseBonus() * 100f).ToString("0") + "%");
            GUILayout.Label("Stored Cash: $" + current.StoredCash.ToString("0.00"));
            GUILayout.Label("Stored Product: " + current.StoredProduct + " units");
            if (current.Rented)
                GUILayout.Label("Weekly Rent: $" + current.WeeklyRent.ToString("0.00"));

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Transfer amount: <b>$" + _safehouseCashAmount.ToString("0") + "</b>", RichLabel());
            if (GUILayout.Button("-$50", GUILayout.Width(50)))
                _safehouseCashAmount = Math.Max(50f, _safehouseCashAmount - 50f);
            if (GUILayout.Button("+$50", GUILayout.Width(50)))
                _safehouseCashAmount += 50f;
            if (GUILayout.Button("+$100", GUILayout.Width(55)))
                _safehouseCashAmount += 100f;
            GUILayout.EndHorizontal();

            float amt = _safehouseCashAmount;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Deposit Cash"))
            {
                if (SafehousePatch.StoreCash(amt))
                    GangNotifications.Push("Safehouse", "Deposited $" + amt.ToString("0") + ".", NotificationKind.Info);
                else
                    GangNotifications.Push("Safehouse", "Deposit failed (check gang cash).", NotificationKind.Warn);
            }
            if (GUILayout.Button("Withdraw Cash"))
            {
                if (SafehousePatch.WithdrawCash(amt))
                    GangNotifications.Push("Safehouse", "Withdrew $" + amt.ToString("0") + ".", NotificationKind.Info);
                else
                    GangNotifications.Push("Safehouse", "Withdraw failed (check stored cash).", NotificationKind.Warn);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Store 1 Hotbar Item"))
            {
                if (GameBridge.TryConsumeOneHotbarItem() && SafehousePatch.StoreProduct(1))
                    GangNotifications.Push("Safehouse", "Stored 1 item from hotbar.", NotificationKind.Good);
                else
                    GangNotifications.Push("Safehouse", "No item in hotbar to store.", NotificationKind.Warn);
            }
            if (GUILayout.Button("Withdraw 1 Stored"))
            {
                if (SafehousePatch.WithdrawProduct(1))
                    GangNotifications.Push("Safehouse", "Withdrew 1 stored unit.", NotificationKind.Info);
                else
                    GangNotifications.Push("Safehouse", "No stored product.", NotificationKind.Warn);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawQuestsAndLogTab()
        {
            GangState player = GangManager.GetPlayerGang();

            GUILayout.Label("<b>Side Quests</b>", RichLabel());
            var activeQuests = SideQuestSystem.GetAllActiveQuests();
            if (activeQuests.Count == 0)
            {
                GUILayout.Label("No active side quests.");
            }
            else
            {
                foreach (var q in activeQuests)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("- " + q.ObjectiveText + " ($" + q.RewardCash.ToString("0") + ")");
                    if (GUILayout.Button("Complete", GUILayout.Width(80)))
                    {
                        var reward = SideQuestSystem.CompleteQuest(q.Id);
                        if (reward != null && player != null)
                        {
                            player.Cash += reward.CashReward;
                            player.Reputation = Mathf.Clamp(player.Reputation + reward.ReputationChange, -100f, 100f);
                            GangNotifications.Push("Quest Complete", q.ObjectiveText + " (+$" + reward.CashReward.ToString("0") + ")", NotificationKind.Good);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }

            if (GUILayout.Button("Generate New Side Quest"))
            {
                GangManager.SeedStarterQuestsIfEmpty(_rng);
                if (SideQuestSystem.GetAllActiveQuests().Count == activeQuests.Count)
                {
                    string giver = player != null ? player.Id : "friend";
                    SideQuestSystem.AddQuest(giver, "Run a supply drop without getting spotted", 250f, 8f);
                }
            }

            GUILayout.Space(10);
            GUILayout.Label("<b>Recent Gang Log</b>", RichLabel());
            var history = GangNotifications.History;
            if (history.Count == 0)
            {
                GUILayout.Label("No events yet.");
            }
            else
            {
                int limit = Math.Min(15, history.Count);
                for (int i = 0; i < limit; i++)
                {
                    var h = history[i];
                    GUILayout.Label("[" + h.CreatedAt.ToString("HH:mm") + "] <b>" + h.Title + "</b>: " + h.Message, RichLabel());
                }
            }
        }

        private static void DrawRoleRow(string label, ref int roleCount, GangState player)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("  " + label + ": <b>" + roleCount + "</b>", RichLabel());
            if (GUILayout.Button("-", GUILayout.Width(30)) && roleCount > 0)
                roleCount--;
            if (GUILayout.Button("+", GUILayout.Width(30)) && GangManager.UnassignedMembers(player) > 0)
                roleCount++;
            GUILayout.EndHorizontal();
        }

        private static float GetRelation(GangState from, string otherId)
        {
            if (from != null && from.RelationToGang != null && from.RelationToGang.TryGetValue(otherId, out float val))
                return val;
            return 0f;
        }

        private static GUIStyle RichLabel()
        {
            return new GUIStyle(GUI.skin.label) { richText = true };
        }

        private static Color KindToColor(NotificationKind kind)
        {
            switch (kind)
            {
                case NotificationKind.Good: return new Color(0.18f, 0.55f, 0.28f, 0.92f);
                case NotificationKind.Warn: return new Color(0.75f, 0.55f, 0.12f, 0.92f);
                case NotificationKind.Bad:  return new Color(0.68f, 0.18f, 0.18f, 0.92f);
                default:                    return new Color(0.18f, 0.24f, 0.34f, 0.92f);
            }
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color parsed)) return parsed;
            return fallback;
        }
    }
}
