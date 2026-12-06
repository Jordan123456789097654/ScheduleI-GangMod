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
        private bool _showTutorial;
        private int _tutorialStep;
        private bool _showMapOverlay;
        private bool _editingName;
        private int _tabIndex;
        private Vector2 _scrollPos;

        private float _safehouseCashAmount = 100f;

        private static readonly string[] NamePresets =
        {
            "Green Syndicate", "Night Owls", "Street Kings", "Iron Ravens"
        };

        private static readonly string[] EmblemPresets =
        {
            "[CROWN]", "[SKULL]", "[VIPER]", "[RAVEN]", "[DOLLAR]", "[FLAME]"
        };
        private string _selectedEmblem = "[CROWN]";

        private static readonly string[] TabNames =
        {
            "Overview", "DarkChirp", "Territory", "Ops", "Diplomacy", "Safehouse", "Quests & Log"
        };

        public bool IsOpen => _windowVisible;

        public void OpenDarkChirp()
        {
            _tabIndex = 1;
            Open();
        }

        public void Open()
        {
            _windowVisible = true;
            if (GangManager.IsUnlocked() && GangManager.GetPlayerGang() == null)
            {
                _form.Open();
                _form.StartingMembers = 2;
                _form.StartingCash = 200f;
                if (string.IsNullOrWhiteSpace(_form.Name))
                    _form.Name = NamePresets[0];
            }
        }

        public void Toggle()
        {
            if (_windowVisible)
            {
                _windowVisible = false;
                _form.Close();
                if (!GameBridge.IsPhoneOpen() && !WorldNpcDirector.DialogueOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                return;
            }
            Open();
        }

        public void ToggleMapOverlay()
        {
            _showMapOverlay = !_showMapOverlay;
        }

        public void Draw()
        {
            DrawToasts();
            MapOverlay.DrawLiveOverlay(_showMapOverlay || GameBridge.IsPhoneMapOpen());

            if (!_windowVisible && !PhoneAppInjector.Injected && GameBridge.IsPhoneOpen())
            {
                SafeRunner.Run("GangBoardWindow.PhoneButton", () =>
                {
                    float x = Screen.width / 2f + 185f;
                    float y = Screen.height / 2f - 60f;
                    Color prev = GUI.backgroundColor;

                    GUI.backgroundColor = new Color(0.14f, 0.48f, 0.24f, 0.96f);
                    string label = GangManager.IsUnlocked() ? "Gang Board App" : "Gang App (Locked)";
                    if (GUI.Button(new Rect(x, y, 175f, 44f), label))
                    {
                        Open();
                    }

                    if (GangManager.GetPlayerGang() != null)
                    {
                        GUI.backgroundColor = new Color(0.12f, 0.28f, 0.48f, 0.96f);
                        if (GUI.Button(new Rect(x, y + 54f, 175f, 44f), "DarkChirp App"))
                        {
                            _tabIndex = 1;
                            Open();
                        }
                    }

                    if (PhoneAppInjector.OnOpenAddonsHub != null)
                    {
                        float hubY = GangManager.GetPlayerGang() != null ? y + 108f : y + 54f;
                        GUI.backgroundColor = new Color(0.48f, 0.20f, 0.56f, 0.96f);
                        if (GUI.Button(new Rect(x, hubY, 175f, 44f), "Mod Hub App"))
                        {
                            PhoneAppInjector.OnOpenAddonsHub?.Invoke();
                        }
                    }

                    GUI.backgroundColor = prev;
                });
            }

            if (!_windowVisible) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SafeRunner.Run("GangBoardWindow.Draw", () =>
            {
                if (_showTutorial)
                {
                    _windowRect = GUI.Window(WindowId, _windowRect, (GUI.WindowFunction)DrawTutorialWindow, "Gang Guide — Quick Tutorial");
                }
                else
                {
                    _windowRect = GUI.Window(WindowId, _windowRect, (GUI.WindowFunction)DrawWindow, "Gang Board");
                }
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
                            " cash and meet your childhood friend at the hangout spot to start your gang.");
            GUILayout.Space(12);

            if (GUILayout.Button("Close"))
            {
                Toggle();
            }
        }

        private void DrawCreateGangView()
        {
            if (_editingName && Event.current != null && Event.current.type == EventType.KeyDown)
            {
                try
                {
                    KeyCode kc = Event.current.keyCode;
                    char c = Event.current.character;
                    if (kc == KeyCode.Backspace || c == '\b')
                    {
                        if (!string.IsNullOrEmpty(_form.Name))
                            _form.Name = _form.Name.Substring(0, _form.Name.Length - 1);
                        Event.current.Use();
                    }
                    else if (kc == KeyCode.Return || kc == KeyCode.KeypadEnter || c == '\n' || c == '\r')
                    {
                        _editingName = false;
                        Event.current.Use();
                    }
                    else if (c != '\0' && !char.IsControl(c) && (_form.Name == null || _form.Name.Length < 24))
                    {
                        _form.Name = (_form.Name ?? "") + c;
                        Event.current.Use();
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
            GUILayout.Label("Gang emblem: <b>" + _selectedEmblem + "</b>", RichLabel());
            GUILayout.BeginHorizontal();
            foreach (string emb in EmblemPresets)
            {
                if (GUILayout.Button(emb))
                    _selectedEmblem = emb;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("Starting crew: <b>2 members</b> (You + Childhood Friend) | Buy-in: <b>$200</b>", RichLabel());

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
                    var pg = GangManager.GetPlayerGang();
                    if (pg != null) pg.Emblem = _selectedEmblem;
                    _tabIndex = 0;
                    MapOverlay.Refresh();
                    if (!GangManager.Data.TutorialCompleted)
                    {
                        _tutorialStep = 0;
                        _showTutorial = true;
                        _windowVisible = true;
                    }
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
                case 1: DrawDarkChirpTab(); break;
                case 2: DrawTerritoryTab(); break;
                case 3: DrawOpsTab(); break;
                case 4: DrawDiplomacyTab(); break;
                case 5: DrawSafehouseTab(); break;
                case 6: DrawQuestsAndLogTab(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Tutorial / Guide", GUILayout.Width(130)))
            {
                _tutorialStep = 0;
                _showTutorial = true;
            }
            if (GUILayout.Button("Close")) Toggle();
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
            GUILayout.Label("<b>" + (player.Emblem ?? "[CROWN]") + " " + player.Name + "</b> (" + player.ColorHex + ") — Rank: <b>" + GangManager.GetGangRankName(player) + "</b>", RichLabel());
            GUILayout.EndHorizontal();

            GUILayout.Label("Members: " + player.Members + " / " + GangManager.GetEffectiveMembersCap(player) +
                            "  (Combat Power: " + GangManager.GetCombatPower(player).ToString("0.0") + ")");
            GUILayout.Label("Clean Cash: $" + player.Cash.ToString("0.00") +
                            "  |  Dirty Cash: $" + player.DirtyCash.ToString("0.00") +
                            "  |  Wallet: $" + GameBridge.GetPlayerCash().ToString("0.00") +
                            "  (+$" + dailyIncome.ToString("0") + "/d)");
            GUILayout.Label("Police Heat: <b>" + player.Heat.ToString("0") + "/100</b> | Rep: " +
                            player.Reputation.ToString("0.0") + " | Districts: " + player.DistrictIds.Count, RichLabel());
            GUILayout.Label("Safehouse: " + (string.IsNullOrEmpty(player.SafehouseId) ? "None" : player.SafehouseId + " (+" + (SafehousePatch.DefenseBonus() * 100f).ToString("0") + "% def)"));

            GUILayout.Space(6);
            GUILayout.Label("<b>Crew Roster & Payroll</b> ($" + ((player.Members - 1) * 25) + "/day)", RichLabel());
            if (player.Crew.Count == 0)
            {
                GUILayout.Label("  Walk up to street NPCs and press [E] to recruit named crew members.");
            }
            else
            {
                foreach (var c in player.Crew)
                {
                    if (c.UnavailableDays > 0)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("  • " + c.Name + " [" + c.Role + "] — INJURED/JAILED (" + c.UnavailableDays + "d left)");
                        if (GUILayout.Button("Bail ($100)", GUILayout.Width(85)))
                        {
                            if (GangManager.BailOutCrewMember(player, c, 100f))
                                GangNotifications.Push("Crew Bailed Out", c.Name + " is back on the street.", NotificationKind.Good);
                            else
                                GangNotifications.Push("Bail Failed", "Need $100 clean gang cash.", NotificationKind.Warn);
                        }
                        GUILayout.EndHorizontal();
                    }
                    else
                    {
                        GUILayout.Label("  • " + c.Name + " [" + c.Role + "] — Loyalty: " + c.Loyalty.ToString("0") + "%" +
                                        (c.IsSnitch ? " [SUSPECTED RAT]" : ""));
                    }
                }
            }
            DrawRoleRow("Dealers (+$25/d)", ref player.Dealers, player);
            DrawRoleRow("Enforcers (+12% power)", ref player.Enforcers, player);
            DrawRoleRow("Lookouts (-5% risk)", ref player.Lookouts, player);

            GUILayout.Space(6);
            GUILayout.Label("<b>Actions & Cash Sync</b>", RichLabel());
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
            if (GUILayout.Button("Meet Cop to Bribe ($" + GangManager.GetBribeCost(player).ToString("0") + ")"))
            {
                if (player.Heat <= 0f)
                {
                    GangNotifications.Push("No Heat", "Police aren't looking for your crew right now.", NotificationKind.Info);
                }
                else if (WorldNpcDirector.SchedulePoliceBribeMeet())
                {
                    _windowVisible = false;
                    GangNotifications.Push("Bribe Meet Set", "Meet the Crooked Officer in person.", NotificationKind.Info);
                }
                else
                {
                    GangNotifications.Push("Unavailable", "No contact available right now.", NotificationKind.Warn);
                }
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

            GUILayout.Space(8);
            GUILayout.Label("<b>Fast Travel</b>", RichLabel());
            GUILayout.BeginHorizontal();
            if (WorldNpcDirector.TryGetActiveNavTarget(out Vector3 navPos, out string navLabel))
            {
                if (GUILayout.Button("Fast Travel: " + navLabel))
                {
                    WorldNpcDirector.TryFastTravelTo(navPos, navLabel);
                }
            }
            if (player.HasCustomBase)
            {
                if (GUILayout.Button("Fast Travel: Gang Base"))
                {
                    WorldNpcDirector.TryFastTravelTo(new Vector3(player.BasePosX, player.BasePosY, player.BasePosZ), player.Name + " Base");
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

        private int _darkChirpFilter;
        private static readonly string[] DarkChirpFilters = { "All", "Hiring", "Rival", "Intel" };

        private void DrawDarkChirpTab()
        {
            GangState player = GangManager.GetPlayerGang();
            if (player == null) return;

            GUILayout.Label("<b>DarkChirp — Black-Market Social Feed</b>", RichLabel());
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Hire Dealers")) DarkChirpFeed.PostHiringAd(player, "Dealer");
            if (GUILayout.Button("Hire Enforcers")) DarkChirpFeed.PostHiringAd(player, "Enforcer");
            if (GUILayout.Button("Hire Lookouts")) DarkChirpFeed.PostHiringAd(player, "Lookout");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Flex Turf")) DarkChirpFeed.PostTurfFlex(player);
            if (GUILayout.Button("Call Out Rivals")) DarkChirpFeed.PostRivalCallout(player);
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            _darkChirpFilter = GUILayout.Toolbar(_darkChirpFilter, DarkChirpFilters);
            GUILayout.Space(6);

            string filterCat = DarkChirpFilters[_darkChirpFilter];
            var posts = DarkChirpFeed.Posts;
            int shown = 0;
            for (int i = 0; i < posts.Count && shown < 20; i++)
            {
                var p = posts[i];
                if (filterCat != "All" && p.Category != filterCat) continue;
                shown++;

                GUILayout.BeginVertical();
                GUILayout.Label("<b>" + p.Handle + "</b> <color=#aaaaaa>[" + p.Category + " • " + p.TimeLabel + "]</color>", RichLabel());
                GUILayout.Label("  " + p.Text);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button((p.LikedByMe ? "Liked (" : "Like (") + p.Likes + ")", GUILayout.Width(80)))
                {
                    p.LikedByMe = !p.LikedByMe;
                    p.Likes += p.LikedByMe ? 1 : -1;
                }
                if (p.IsApplicant && !p.Handled)
                {
                    if (GUILayout.Button("Set Nav to " + p.ApplicantName + " (" + p.ApplicantRole + ")", GUILayout.Width(250)))
                    {
                        if (WorldNpcDirector.ScheduleDarkChirpApplicantMeet(p))
                        {
                            _windowVisible = false;
                            GangNotifications.Push("Nav Set!", "Follow the compass arrow & green beam to meet " + p.ApplicantName + ".", NotificationKind.Info);
                        }
                        else
                        {
                            GangNotifications.Push("Unavailable", "No NPC available right now.", NotificationKind.Warn);
                        }
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
                GUILayout.EndVertical();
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
                            WorldNpcDirector.StartSpotCapture(spot, sOwner);
                            _windowVisible = false;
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
                if (GUILayout.Button("Meet Courier ($150)", GUILayout.Width(135)))
                {
                    if (WorldNpcDirector.ScheduleBackdoorContact(rival.Id, rival.Name, 150f))
                    {
                        _windowVisible = false;
                        GangNotifications.Push("Backdoor Meet", "Go meet " + rival.Name + " Courier in person.", NotificationKind.Info);
                    }
                    else
                    {
                        GangNotifications.Push("Unavailable", "No NPC contact available nearby right now.", NotificationKind.Warn);
                    }
                }
                GUILayout.EndHorizontal();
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
                    if (GUILayout.Button("Request Sit-Down (Meet Boss)"))
                    {
                        if (WorldNpcDirector.ScheduleSitDown(rival.Id, rival.Name))
                        {
                            _windowVisible = false;
                            GangNotifications.Push("Sit-Down Set", "Meet " + rival.Name + " Boss in person to negotiate.", NotificationKind.Info);
                        }
                        else
                        {
                            GangNotifications.Push("Unavailable", "No NPC available for sit-down right now.", NotificationKind.Warn);
                        }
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

                if (GUILayout.Button("Set Current Location as Gang Base (Spawns Interior)"))
                {
                    if (Il2CppScheduleOne.PlayerScripts.Player.Local != null)
                    {
                        Vector3 pos = Il2CppScheduleOne.PlayerScripts.Player.Local.transform.position;
                        player.HasCustomBase = true;
                        player.BasePosX = pos.x;
                        player.BasePosY = pos.y;
                        player.BasePosZ = pos.z;
                        SafehousePatch.Designate("Custom_Base", false, 0f);
                        GameBridge.SpawnBaseInteriorProps(pos);
                        GangNotifications.Push("Gang Base Set!", "Ops Table, Stash & Lamp placed at your location ([E] to open).", NotificationKind.Good);
                    }
                }

                GUILayout.Label("Or buy a property in Schedule I to designate it as your Safehouse.");
                return;
            }

            GUILayout.Label("<b>Safehouse: " + current.Id + "</b>", RichLabel());
            GUILayout.Label("Defense Bonus: +" + (SafehousePatch.DefenseBonus() * 100f).ToString("0") + "%");
            GUILayout.Label("Stored Cash: $" + current.StoredCash.ToString("0.00"));
            GUILayout.Label("Stored Product: " + current.StoredProduct + " units");
            if (current.Rented)
                GUILayout.Label("Weekly Rent: $" + current.WeeklyRent.ToString("0.00"));

            if (GUILayout.Button("Nav Waypoint to Base: " + (WorldNpcDirector.PinBaseToNav ? "ON" : "OFF")))
            {
                WorldNpcDirector.PinBaseToNav = !WorldNpcDirector.PinBaseToNav;
            }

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
            if (GUILayout.Button("Launder $200 Dirty Cash (-15% fee)"))
            {
                float clean = GangManager.LaunderDirtyCash(player, 200f);
                if (clean > 0f)
                    GangNotifications.Push("Cash Laundered", "Laundered into $" + clean.ToString("0") + " clean cash (+4 Heat).", NotificationKind.Good);
                else
                    GangNotifications.Push("No Dirty Cash", "You have no dirty cash to launder.", NotificationKind.Warn);
            }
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

            GUILayout.Space(8);
            GUILayout.Label("<b>Fast Travel</b>", RichLabel());
            GUILayout.BeginHorizontal();
            if (player.HasCustomBase && GUILayout.Button("Teleport to Gang Base"))
            {
                WorldNpcDirector.TryFastTravelTo(new Vector3(player.BasePosX, player.BasePosY, player.BasePosZ), player.Name + " Base");
            }
            if (WorldNpcDirector.TryGetActiveNavTarget(out Vector3 activePos, out string activeLabel) &&
                GUILayout.Button("Teleport to: " + activeLabel))
            {
                WorldNpcDirector.TryFastTravelTo(activePos, activeLabel);
            }
            GUILayout.EndHorizontal();

            try
            {
                var ownedProps = Il2CppScheduleOne.Property.Property.OwnedProperties;
                if (ownedProps != null && ownedProps.Count > 0)
                {
                    GUILayout.BeginHorizontal();
                    for (int i = 0; i < ownedProps.Count; i++)
                    {
                        var prop = ownedProps[i];
                        if (prop == null) continue;
                        string pName = string.IsNullOrEmpty(prop.PropertyName) ? prop.PropertyCode : prop.PropertyName;
                        if (GUILayout.Button("TP: " + pName))
                        {
                            WorldNpcDirector.TryFastTravelTo(prop.transform.position, pName);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }
            catch { }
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
                    if (GUILayout.Button("Meet Contact", GUILayout.Width(105)))
                    {
                        if (WorldNpcDirector.ScheduleQuestContact(q.Id, q.ObjectiveText))
                        {
                            _windowVisible = false;
                        }
                        else
                        {
                            GangNotifications.Push("Unavailable", "No contact nearby right now.", NotificationKind.Warn);
                        }
                    }
                    GUILayout.EndHorizontal();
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

        private void DrawTutorialWindow(int id)
        {
            SafeRunner.Run("GangBoardWindow.DrawTutorialWindow", () =>
            {
                GUILayout.BeginVertical();
                GUILayout.Label("<b>Step " + (_tutorialStep + 1) + " of 4</b>", RichLabel());
                GUILayout.Space(8);

                switch (_tutorialStep)
                {
                    case 0:
                        GUILayout.Label("<b>1. Opening Your Gang Board & Map</b>", RichLabel());
                        GUILayout.Space(6);
                        GUILayout.Label(
                            "• Open your in-game Phone anytime and click <b>Gang App (Open)</b>, or walk up to your Right-Hand Man and press <b>[E]</b>.\n\n" +
                            "• Open your <b>Phone Map</b> (or press F9) to see color-coded Territory Control for every district in town.",
                            RichLabel());
                        break;
                    case 1:
                        GUILayout.Label("<b>2. Selling, Dirty Cash & Your Base</b>", RichLabel());
                        GUILayout.Space(6);
                        GUILayout.Label(
                            "• Keep selling product like normal! <b>15%</b> of every sale goes to your gang's Dirty Cash, and owning spots gives up to <b>+25% bonus cash</b>.\n\n" +
                            "• Go to the <b>Safehouse</b> tab and click <b>Set Current Location as Gang Base</b> to spawn your Ops Table & Stash ([E] to open) and <b>Launder Dirty Cash</b>.",
                            RichLabel());
                        break;
                    case 2:
                        GUILayout.Label("<b>3. DarkChirp, Recruiting & Bodyguards</b>", RichLabel());
                        GUILayout.Space(6);
                        GUILayout.Label(
                            "• Use the <b>DarkChirp</b> tab to post hiring ads, flex turf, or call out rivals. Click <b>Set Nav</b> on an applicant anywhere on the map (watch out for undercover DEA!).\n" +
                            "• Follow the <b>top compass arrow + green beacon beam</b> to any meet-up.\n" +
                            "• Press <b>[E]</b> on recruited crew NPCs to toggle <b>Bodyguard Follow Mode</b>.",
                            RichLabel());
                        break;
                    case 3:
                        GUILayout.Label("<b>4. Ranks, Turf Wars, Sit-Downs & DEA Heat</b>", RichLabel());
                        GUILayout.Space(6);
                        GUILayout.Label(
                            "• Grow from <b>Street Crew → Syndicate → Cartel → Kingpins</b> for higher member caps, lower laundering fees, and cheaper bribes.\n" +
                            "• Attack spots for a <b>30s live block capture</b> (claiming a full district triggers a Rival Boss showdown!).\n" +
                            "• Meet <b>Rival Bosses</b> for Sit-Downs or <b>Crooked Officers</b> to lower Heat (watch for DEA stings & informants).",
                            RichLabel());
                        break;
                }

                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                GUI.enabled = _tutorialStep > 0;
                if (GUILayout.Button("< Back", GUILayout.Width(90)))
                    _tutorialStep--;
                GUI.enabled = true;

                if (_tutorialStep < 3)
                {
                    if (GUILayout.Button("Next >", GUILayout.Width(90)))
                        _tutorialStep++;
                }
                else
                {
                    if (GUILayout.Button("Finish Guide", GUILayout.Width(110)))
                    {
                        _showTutorial = false;
                        GangManager.Data.TutorialCompleted = true;
                    }
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Skip", GUILayout.Width(70)))
                {
                    _showTutorial = false;
                    GangManager.Data.TutorialCompleted = true;
                }
                GUILayout.EndHorizontal();

                GUILayout.EndVertical();
                GUI.DragWindow(new Rect(0, 0, 10000, 24));
            });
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
