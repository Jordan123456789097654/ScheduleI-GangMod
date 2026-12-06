using System;
using System.Collections.Generic;
using GangMod.Core;
using GangMod.Patches;
using GangMod.Systems;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using UnityEngine;

namespace GangMod.Integration
{
    public enum NpcInteractionKind
    {
        None,
        FriendOffer,
        FriendInfo,
        FriendReconsider,
        RightHandMan,
        BaseStash,
        RecruitStreetNpc,
        SitDownBoss,
        RivalConfrontation,
        QuestContact,
        BackdoorContact
    }

    /// <summary>
    /// Full roleplay NPC director:
    ///  - Childhood Friend SMS + hangout dialogue (with info & decline options)
    ///  - Physical Gang Base / Stash Ledger interaction
    ///  - Street NPC recruitment into named CrewMemberState roles
    ///  - Physical Sit-Down diplomacy meetings with Rival Bosses
    ///  - Rival territory street-tax confrontations
    ///  - In-person Backdoor Deal & Side Quest contacts
    /// </summary>
    public static class WorldNpcDirector
    {
        private static NPC _friendNpc;
        private static string _friendName = "Benji";
        private static Vector3 _hangoutPos;
        private static bool _friendTextSent;

        private static NPC _activeContactNpc;
        private static string _activeContactName;
        private static string _activeContactQuestId;
        private static string _activeContactRivalId;
        private static float _activeContactValue;
        private static NpcInteractionKind _activeContactKind;

        private static NPC _recruitCandidateNpc;
        private static string _sitDownRivalId;
        private static string _sitDownRivalName;
        private static NPC _sitDownBossNpc;

        private static float _nextConfrontationTime = 90f;
        private static string _confrontRivalId;
        private static string _confrontRivalName;

        private static readonly List<(NPC npc, string roleLabel)> _crewNpcs = new List<(NPC, string)>();
        private static float _nextCrewRefreshTime;
        private static bool _basePropsRestored;

        // Dialogue UI state
        public static bool DialogueOpen { get; private set; }
        public static string DialogueSpeaker { get; private set; }
        public static string DialogueText { get; private set; }
        public static NpcInteractionKind CurrentDialogueKind { get; private set; }

        public static string NearbyPromptText { get; private set; }
        private static NpcInteractionKind _nearbyKind;

        public static Action OnOpenGangBoardRequested;

        public static void Reset()
        {
            _friendNpc = null;
            _friendTextSent = false;
            _activeContactNpc = null;
            _activeContactKind = NpcInteractionKind.None;
            _recruitCandidateNpc = null;
            _sitDownBossNpc = null;
            _sitDownRivalId = null;
            _crewNpcs.Clear();
            _basePropsRestored = false;
            DialogueOpen = false;
            NearbyPromptText = null;
            _nearbyKind = NpcInteractionKind.None;
        }

        public static void Tick(float playerCash)
        {
            try
            {
                if (Player.Local == null) return;
                Vector3 pPos = Player.Local.transform.position;
                GangState player = GangManager.GetPlayerGang();

                // Restore custom base interior props once after save load
                if (player != null && player.HasCustomBase && !_basePropsRestored)
                {
                    _basePropsRestored = true;
                    GameBridge.SpawnBaseInteriorProps(new Vector3(player.BasePosX, player.BasePosY, player.BasePosZ));
                }

                // 1. Childhood Friend SMS & hangout spawn when cash >= threshold (unless declined)
                if (!GangManager.IsUnlocked() &&
                    !GangManager.Data.FriendOfferDeclined &&
                    !_friendTextSent &&
                    FriendUnlockPatch.CanOfferUnlock(playerCash))
                {
                    _friendTextSent = true;
                    SetupFriendAtHangout(pPos);
                    GameBridge.TrySendNpcSms(
                        _friendNpc,
                        "Yo, you're sitting on $" + GangManager.Config.UnlockCashThreshold.ToString("0") +
                        "+ now. Come meet me nearby — I've got a real play for us.");
                }

                // 2. Refresh crew NPCs periodically
                if (player != null && Time.realtimeSinceStartup >= _nextCrewRefreshTime)
                {
                    _nextCrewRefreshTime = Time.realtimeSinceStartup + 20f;
                    RefreshCrewNpcs(pPos);
                }

                // 3. Occasional rival street confrontation when player has spots & un-truced rivals
                if (player != null && !DialogueOpen && Time.realtimeSinceStartup >= _nextConfrontationTime)
                {
                    _nextConfrontationTime = Time.realtimeSinceStartup + 180f;
                    TryTriggerRivalConfrontation(pPos);
                }

                // 4. Proximity [E] prompt
                UpdateProximityPrompt(pPos);

                if (!DialogueOpen && _nearbyKind != NpcInteractionKind.None && Input.GetKeyDown(KeyCode.E))
                {
                    OpenInteraction(_nearbyKind);
                }
            }
            catch
            {
                // Keep game loop safe during scene transitions
            }
        }

        private static void SetupFriendAtHangout(Vector3 playerPos)
        {
            _friendNpc = FindNpcByHint("Benji") ?? FindNearestAvailableNpc(playerPos, 12f, 80f);
            if (_friendNpc != null)
            {
                _friendName = string.IsNullOrEmpty(_friendNpc.FirstName) ? "Childhood Friend" : _friendNpc.FirstName;
                _hangoutPos = playerPos + Player.Local.transform.forward * 14f + Player.Local.transform.right * 4f;

                if (_friendNpc.Movement != null)
                {
                    _friendNpc.Movement.Warp(_hangoutPos);
                    _friendNpc.Movement.FacePoint(playerPos, 0.5f);
                }
                _friendNpc.ShowWorldSpaceDialogue("Yo! Over here — we need to talk!", 10f);
            }
        }

        private static void UpdateProximityPrompt(Vector3 pPos)
        {
            NearbyPromptText = null;
            _nearbyKind = NpcInteractionKind.None;
            _recruitCandidateNpc = null;

            GangState player = GangManager.GetPlayerGang();

            // Base Stash & Ledger interaction
            if (player != null && player.HasCustomBase)
            {
                Vector3 basePos = new Vector3(player.BasePosX, player.BasePosY, player.BasePosZ);
                if (Vector3.Distance(pPos, basePos) <= 3.0f)
                {
                    _nearbyKind = NpcInteractionKind.BaseStash;
                    NearbyPromptText = "[E] Open Gang Stash & Ledger";
                    return;
                }
            }

            // Sit-down Boss
            if (_sitDownBossNpc != null && !string.IsNullOrEmpty(_sitDownRivalId))
            {
                if (Vector3.Distance(pPos, _sitDownBossNpc.transform.position) <= 3.5f)
                {
                    _nearbyKind = NpcInteractionKind.SitDownBoss;
                    NearbyPromptText = "[E] Sit down with " + _sitDownRivalName + " Boss";
                    return;
                }
            }

            // Quest / Backdoor Contact
            if (_activeContactNpc != null && _activeContactKind != NpcInteractionKind.None)
            {
                if (Vector3.Distance(pPos, _activeContactNpc.transform.position) <= 3.5f)
                {
                    _nearbyKind = _activeContactKind;
                    NearbyPromptText = "[E] Meet " + _activeContactName +
                        (_activeContactKind == NpcInteractionKind.BackdoorContact ? " (Backdoor Deal)" : " (Job Contact)");
                    return;
                }
            }

            // Childhood Friend / Right-Hand Man
            if (_friendNpc != null && Vector3.Distance(pPos, _friendNpc.transform.position) <= 3.5f)
            {
                if (!GangManager.IsUnlocked())
                {
                    _nearbyKind = GangManager.Data.FriendOfferDeclined
                        ? NpcInteractionKind.FriendReconsider
                        : NpcInteractionKind.FriendOffer;
                    NearbyPromptText = "[E] Talk to " + _friendName;
                    return;
                }
                else
                {
                    _nearbyKind = NpcInteractionKind.RightHandMan;
                    NearbyPromptText = "[E] Talk to " + _friendName + " (Gang Board)";
                    return;
                }
            }

            // Street NPC Recruitment
            if (player != null && player.Members < GangManager.Config.MembersCap)
            {
                NPC candidate = FindNearestRecruitableNpc(pPos, 3.0f);
                if (candidate != null)
                {
                    _recruitCandidateNpc = candidate;
                    _nearbyKind = NpcInteractionKind.RecruitStreetNpc;
                    string cName = string.IsNullOrEmpty(candidate.FirstName) ? "Street Hustler" : candidate.FirstName;
                    NearbyPromptText = "[E] Recruit " + cName + " ($100)";
                }
            }
        }

        private static void OpenInteraction(NpcInteractionKind kind)
        {
            CurrentDialogueKind = kind;
            switch (kind)
            {
                case NpcInteractionKind.FriendOffer:
                    DialogueSpeaker = _friendName;
                    DialogueText =
                        "\"Look around—everyone out here is hustling solo while the big crews tax every block. " +
                        "With your cash and my street connections, we can put our own name on this city.\n\n" +
                        "What do you say—wanna start a real gang together?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.FriendReconsider:
                    DialogueSpeaker = _friendName;
                    DialogueText =
                        "\"Back again? Offer's still on the table if you're ready to run the streets together.\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.RightHandMan:
                    if (_friendNpc != null)
                        _friendNpc.ShowWorldSpaceDialogue("Let's look over the Gang Board.", 4f);
                    OnOpenGangBoardRequested?.Invoke();
                    break;

                case NpcInteractionKind.BaseStash:
                    OnOpenGangBoardRequested?.Invoke();
                    break;

                case NpcInteractionKind.RecruitStreetNpc:
                    if (_recruitCandidateNpc != null)
                    {
                        string cName = string.IsNullOrEmpty(_recruitCandidateNpc.FirstName) ? "Hustler" : _recruitCandidateNpc.FirstName;
                        DialogueSpeaker = cName;
                        DialogueText =
                            "\"I've heard your name around town. If the pay's steady ($25/day) and you got $100 up front, " +
                            "I'm down to run with your crew. What role do you need me on?\"";
                        DialogueOpen = true;
                    }
                    break;

                case NpcInteractionKind.SitDownBoss:
                    DialogueSpeaker = _sitDownRivalName + " Boss";
                    DialogueText =
                        "\"You asked for a sit-down, so talk. Keep it respectful—what are we agreeing on?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.QuestContact:
                    DialogueSpeaker = _activeContactName;
                    DialogueText = "\"Right on time. Here's your cut for handling business.\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.BackdoorContact:
                    DialogueSpeaker = _activeContactName;
                    DialogueText = "\"Keep your voice down. Ready to move this $" + _activeContactValue.ToString("0") + " backdoor shipment?\"";
                    DialogueOpen = true;
                    break;
            }
        }

        public static void DrawWorldUI()
        {
            SafeRunner.Run("WorldNpcDirector.DrawWorldUI", () =>
            {
                if (Player.Local == null) return;
                Vector3 pPos = Player.Local.transform.position;

                // Top-center objective / meet tracker
                if (_sitDownBossNpc != null && !string.IsNullOrEmpty(_sitDownRivalId))
                {
                    float dist = Vector3.Distance(pPos, _sitDownBossNpc.transform.position);
                    GUI.Box(new Rect(Screen.width / 2f - 185f, 16f, 370f, 32f),
                        "Sit-Down with " + _sitDownRivalName + " Boss (" + dist.ToString("0") + "m)");
                }
                else if (_activeContactNpc != null && _activeContactKind != NpcInteractionKind.None)
                {
                    float dist = Vector3.Distance(pPos, _activeContactNpc.transform.position);
                    GUI.Box(new Rect(Screen.width / 2f - 185f, 16f, 370f, 32f),
                        "Meet " + _activeContactName + " (" + dist.ToString("0") + "m away)");
                }
                else if (!GangManager.IsUnlocked() && !GangManager.Data.FriendOfferDeclined && _friendTextSent && _friendNpc != null)
                {
                    float dist = Vector3.Distance(pPos, _friendNpc.transform.position);
                    GUI.Box(new Rect(Screen.width / 2f - 185f, 16f, 370f, 32f),
                        "Meet " + _friendName + " at the hangout (" + dist.ToString("0") + "m away)");
                }

                // Bottom-center [E] prompt
                if (!DialogueOpen && !string.IsNullOrEmpty(NearbyPromptText))
                {
                    GUI.Box(new Rect(Screen.width / 2f - 175f, Screen.height - 110f, 350f, 34f), NearbyPromptText);
                }

                if (DialogueOpen)
                    DrawDialogueBox();
            });
        }

        private static void DrawDialogueBox()
        {
            Rect box = new Rect(Screen.width / 2f - 280f, Screen.height - 255f, 560f, 210f);
            GUI.Box(box, GUIContent.none);
            GUILayout.BeginArea(new Rect(box.x + 16f, box.y + 12f, box.width - 32f, box.height - 24f));
            GUILayout.Label("<b>" + DialogueSpeaker + "</b>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Space(6);
            GUILayout.Label(DialogueText);
            GUILayout.FlexibleSpace();

            if (CurrentDialogueKind == NpcInteractionKind.FriendOffer || CurrentDialogueKind == NpcInteractionKind.FriendReconsider)
            {
                if (GUILayout.Button("1. I'm in — let's build our crew"))
                {
                    DialogueOpen = false;
                    GangManager.Data.FriendOfferDeclined = false;
                    FriendUnlockPatch.OnAccept();
                    if (_friendNpc != null)
                        _friendNpc.ShowWorldSpaceDialogue("Bet! Pick our gang name and colors!", 6f);
                    VoicePlayer.PlayCue("friend_accept");
                    OnOpenGangBoardRequested?.Invoke();
                }
                if (GUILayout.Button("2. Tell me how running a gang works first"))
                {
                    CurrentDialogueKind = NpcInteractionKind.FriendInfo;
                    DialogueText =
                        "\"We claim spots across town for daily cash, recruit street hustlers as Dealers, Enforcers, or Lookouts, " +
                        "set up a Base anywhere we want, and deal with rival crews—either through sit-downs or turf wars.\n" +
                        "Just make sure we make payroll each day, or the crew won't stay loyal.\"";
                }
                if (GUILayout.Button("3. No thanks — I'm staying solo (Decline)"))
                {
                    DialogueOpen = false;
                    GangManager.Data.FriendOfferDeclined = true;
                    if (_friendNpc != null)
                        _friendNpc.ShowWorldSpaceDialogue("Alright, I hear you. Hit me up if you change your mind.", 6f);
                    GangNotifications.Push("Offer Declined", "You turned down " + _friendName + ". Talk to them anytime if you change your mind.", NotificationKind.Info);
                }
            }
            else if (CurrentDialogueKind == NpcInteractionKind.FriendInfo)
            {
                if (GUILayout.Button("1. Sounds good — let's start the gang!"))
                {
                    DialogueOpen = false;
                    GangManager.Data.FriendOfferDeclined = false;
                    FriendUnlockPatch.OnAccept();
                    OnOpenGangBoardRequested?.Invoke();
                }
                if (GUILayout.Button("2. Maybe later (Decline)"))
                {
                    DialogueOpen = false;
                    GangManager.Data.FriendOfferDeclined = true;
                }
            }
            else if (CurrentDialogueKind == NpcInteractionKind.RecruitStreetNpc)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Dealer ($100)")) RecruitCandidate("Dealer");
                if (GUILayout.Button("Enforcer ($100)")) RecruitCandidate("Enforcer");
                if (GUILayout.Button("Lookout ($100)")) RecruitCandidate("Lookout");
                if (GUILayout.Button("Cancel")) DialogueOpen = false;
                GUILayout.EndHorizontal();
            }
            else if (CurrentDialogueKind == NpcInteractionKind.SitDownBoss)
            {
                var player = GangManager.GetPlayerGang();
                var rival = GangManager.GetGang(_sitDownRivalId);
                if (GUILayout.Button("1. Propose Truce (Ceasefire)"))
                {
                    DialogueOpen = false;
                    if (player != null && rival != null)
                    {
                        DiplomacySystem.ProposeTruce(player, rival, GangManager.Data);
                        _sitDownBossNpc?.ShowWorldSpaceDialogue("Deal. Keep your people off our corners.", 6f);
                        GangNotifications.Push("Truce Agreed", "Sit-down succeeded with " + rival.Name + ".", NotificationKind.Good);
                    }
                    _sitDownBossNpc = null;
                    _sitDownRivalId = null;
                }
                if (GUILayout.Button("2. Form Alliance"))
                {
                    DialogueOpen = false;
                    if (player != null && rival != null)
                    {
                        DiplomacySystem.FormAlliance(player, rival, GangManager.Data);
                        _sitDownBossNpc?.ShowWorldSpaceDialogue("We're allied now. Watch our backs.", 6f);
                        GangNotifications.Push("Alliance Formed", "Allied with " + rival.Name + " after sit-down.", NotificationKind.Good);
                    }
                    _sitDownBossNpc = null;
                    _sitDownRivalId = null;
                }
                if (GUILayout.Button("3. Walk Away"))
                {
                    DialogueOpen = false;
                    _sitDownBossNpc = null;
                    _sitDownRivalId = null;
                }
            }
            else if (CurrentDialogueKind == NpcInteractionKind.RivalConfrontation)
            {
                if (GUILayout.Button("1. Pay $50 Street Tax"))
                {
                    DialogueOpen = false;
                    var player = GangManager.GetPlayerGang();
                    if (GameBridge.TryChangePlayerCash(-50f) || (player != null && player.Cash >= 50f))
                    {
                        if (GameBridge.GetPlayerCash() < 50f && player != null) player.Cash -= 50f;
                        GangNotifications.Push("Paid Street Tax", "Paid $50 to " + _confrontRivalName + " to avoid a shootout.", NotificationKind.Warn);
                    }
                    else
                    {
                        SpawnHostileEncounter(2);
                    }
                }
                if (GUILayout.Button("2. Refuse & Fight!"))
                {
                    DialogueOpen = false;
                    SpawnHostileEncounter(3);
                }
            }
            else if (CurrentDialogueKind == NpcInteractionKind.QuestContact)
            {
                if (GUILayout.Button("1. Collect Payout & Finish Job"))
                {
                    DialogueOpen = false;
                    CompleteActiveQuestContact();
                }
            }
            else if (CurrentDialogueKind == NpcInteractionKind.BackdoorContact)
            {
                if (GUILayout.Button("1. Make the Deal"))
                {
                    DialogueOpen = false;
                    ExecuteActiveBackdoorContact();
                }
                if (GUILayout.Button("2. Call it off"))
                {
                    DialogueOpen = false;
                    _activeContactKind = NpcInteractionKind.None;
                    _activeContactNpc = null;
                }
            }

            GUILayout.EndArea();
        }

        private static void RecruitCandidate(string role)
        {
            DialogueOpen = false;
            var player = GangManager.GetPlayerGang();
            if (player == null || _recruitCandidateNpc == null) return;

            if (!GameBridge.TryChangePlayerCash(-100f))
            {
                if (player.Cash < 100f)
                {
                    GangNotifications.Push("Cannot Recruit", "Need $100 in wallet or gang cash.", NotificationKind.Warn);
                    return;
                }
                player.Cash -= 100f;
            }

            string cName = string.IsNullOrEmpty(_recruitCandidateNpc.FirstName) ? "Crewmate" : _recruitCandidateNpc.FirstName;
            player.Members++;
            if (role == "Dealer") player.Dealers++;
            else if (role == "Enforcer") player.Enforcers++;
            else player.Lookouts++;

            player.Crew.Add(new CrewMemberState { Name = cName, Role = role, Loyalty = 85f, DailyCut = 25f });
            _crewNpcs.Add((_recruitCandidateNpc, role));
            _recruitCandidateNpc.ShowWorldSpaceDialogue("I'm in. Ready to work as " + role + "!", 6f);
            GameBridge.TrySendNpcSms(_recruitCandidateNpc, "Signed on as your " + role + ". Keep payroll steady and I got your back.");
            GangNotifications.Push("Recruited " + cName, cName + " joined as " + role + ".", NotificationKind.Good);
            _recruitCandidateNpc = null;
        }

        public static bool ScheduleSitDown(string rivalId, string rivalName)
        {
            if (Player.Local == null) return false;
            Vector3 pPos = Player.Local.transform.position;
            NPC boss = FindNearestAvailableNpc(pPos, 20f, 95f);
            if (boss == null) return false;

            _sitDownRivalId = rivalId;
            _sitDownRivalName = rivalName;
            _sitDownBossNpc = boss;

            Vector3 meetPos = pPos + Player.Local.transform.forward * 24f;
            if (boss.Movement != null)
            {
                boss.Movement.Warp(meetPos);
                boss.Movement.FacePoint(pPos, 0.5f);
            }
            boss.ShowWorldSpaceDialogue("You wanted a sit-down? Come talk.", 10f);
            GameBridge.TrySendNpcSms(boss, "Meet me nearby if you want to talk business. Come alone.");
            return true;
        }

        private static void TryTriggerRivalConfrontation(Vector3 pPos)
        {
            var player = GangManager.GetPlayerGang();
            if (player == null) return;
            GangState rival = null;
            foreach (var g in GangManager.AllGangs())
            {
                if (!g.IsPlayerGang && !DiplomacySystem.AreTruced(player.Id, g.Id, GangManager.Data))
                {
                    rival = g;
                    break;
                }
            }
            if (rival == null) return;

            _confrontRivalId = rival.Id;
            _confrontRivalName = rival.Name;
            DialogueSpeaker = rival.Name + " Enforcer";
            DialogueText = "\"Hold up—you're walking on " + rival.Name + " turf. Pay $50 street tax or we handle this right now.\"";
            CurrentDialogueKind = NpcInteractionKind.RivalConfrontation;
            DialogueOpen = true;
        }

        public static bool ScheduleQuestContact(string questId, string objectiveText)
        {
            if (Player.Local == null) return false;
            Vector3 pPos = Player.Local.transform.position;
            NPC npc = FindNearestAvailableNpc(pPos, 18f, 90f);
            if (npc == null) return false;

            _activeContactNpc = npc;
            _activeContactName = string.IsNullOrEmpty(npc.FirstName) ? "Contact" : npc.FirstName;
            _activeContactQuestId = questId;
            _activeContactKind = NpcInteractionKind.QuestContact;

            Vector3 dropPos = pPos + Player.Local.transform.forward * 22f + Player.Local.transform.right * 8f;
            if (npc.Movement != null)
            {
                npc.Movement.Warp(dropPos);
                npc.Movement.FacePoint(pPos, 0.5f);
            }
            npc.ShowWorldSpaceDialogue("Got a job for your crew. Come talk!", 10f);
            GameBridge.TrySendNpcSms(npc, "Meet me at the drop for: " + objectiveText);
            return true;
        }

        public static bool ScheduleBackdoorContact(string rivalId, string rivalName, float cashValue)
        {
            if (Player.Local == null) return false;
            Vector3 pPos = Player.Local.transform.position;
            NPC npc = FindNearestAvailableNpc(pPos, 18f, 90f);
            if (npc == null) return false;

            _activeContactNpc = npc;
            _activeContactName = rivalName + " Courier";
            _activeContactRivalId = rivalId;
            _activeContactValue = cashValue;
            _activeContactKind = NpcInteractionKind.BackdoorContact;

            Vector3 dropPos = pPos - Player.Local.transform.forward * 18f + Player.Local.transform.right * 12f;
            if (npc.Movement != null)
            {
                npc.Movement.Warp(dropPos);
                npc.Movement.FacePoint(pPos, 0.5f);
            }
            npc.ShowWorldSpaceDialogue("Psst — over here for the backdoor deal.", 10f);
            GameBridge.TrySendNpcSms(npc, "I'm waiting nearby with the $" + cashValue.ToString("0") + " backdoor shipment.");
            return true;
        }

        public static void SpawnHostileEncounter(int count = 2)
        {
            try
            {
                GameBridge.TryTriggerLiveAmbushOrFight();
                var pool = UnityEngine.Object.FindObjectOfType<GoonPool>();
                if (pool != null && Player.Local != null)
                {
                    Vector3 pPos = Player.Local.transform.position;
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 spawnPos = pPos + Player.Local.transform.forward * 14f + new Vector3(i * 2.5f - 1.5f, 0f, 0f);
                        var goon = pool.SpawnGoon(spawnPos);
                        if (goon != null)
                            goon.AttackEntity(Player.Local.Cast<Il2CppScheduleOne.Combat.ICombatTargetable>());
                    }
                }
            }
            catch { }
        }

        private static void CompleteActiveQuestContact()
        {
            var player = GangManager.GetPlayerGang();
            var reward = SideQuestSystem.CompleteQuest(_activeContactQuestId);
            if (reward != null && player != null)
            {
                player.Cash += reward.CashReward;
                player.Reputation = Mathf.Clamp(player.Reputation + reward.ReputationChange, -100f, 100f);
                GameBridge.TryChangePlayerCash(reward.CashReward);
                GangNotifications.Push("Job Complete", "Earned $" + reward.CashReward.ToString("0") + " from " + _activeContactName + ".", NotificationKind.Good);
            }
            _activeContactKind = NpcInteractionKind.None;
            _activeContactNpc = null;
        }

        private static void ExecuteActiveBackdoorContact()
        {
            var player = GangManager.GetPlayerGang();
            var rival = GangManager.GetGang(_activeContactRivalId);
            if (player != null)
            {
                var rng = new System.Random();
                var deal = BackdoorSystem.AttemptDeal(player, rival, _activeContactValue, GangManager.Config, rng);
                if (deal.Success)
                {
                    GameBridge.TryChangePlayerCash(_activeContactValue);
                    GangNotifications.Push("Backdoor Deal", "Closed $" + _activeContactValue.ToString("0") + " deal with " + _activeContactName + ".", NotificationKind.Good);
                }
                else
                {
                    var exp = BackdoorSystem.ApplyExposure(player, rival, deal.ExposedBy, GangManager.Data, rng);
                    SpawnHostileEncounter(2);
                    GangNotifications.Push("Deal Exposed!", "Exposed by " + exp.ExposedBy + "! Watch out!", NotificationKind.Bad);
                }
            }
            _activeContactKind = NpcInteractionKind.None;
            _activeContactNpc = null;
        }

        private static void RefreshCrewNpcs(Vector3 playerPos)
        {
            var player = GangManager.GetPlayerGang();
            if (player == null || NPCManager.NPCRegistry == null) return;

            Vector3 anchor = player.HasCustomBase
                ? new Vector3(player.BasePosX, player.BasePosY, player.BasePosZ)
                : playerPos;

            int desired = Math.Min(4, player.Members);
            if (_crewNpcs.Count >= desired) return;

            var reg = NPCManager.NPCRegistry;
            for (int i = 0; i < reg.Count && _crewNpcs.Count < desired; i++)
            {
                var npc = reg[i];
                if (npc == null || npc == _friendNpc || npc == _activeContactNpc || npc == _sitDownBossNpc) continue;
                bool already = false;
                foreach (var c in _crewNpcs) if (c.npc == npc) { already = true; break; }
                if (already) continue;

                string role = _crewNpcs.Count < player.Dealers ? "Dealer" :
                              (_crewNpcs.Count < player.Dealers + player.Enforcers ? "Enforcer" : "Lookout");
                _crewNpcs.Add((npc, role));

                if (npc.Movement != null)
                {
                    Vector3 post = anchor + new Vector3((_crewNpcs.Count - 1) * 2.5f, 0f, 3f);
                    npc.Movement.SetDestination(post);
                }
            }
        }

        private static NPC FindNearestRecruitableNpc(Vector3 pos, float maxDist)
        {
            var reg = NPCManager.NPCRegistry;
            if (reg == null) return null;
            NPC best = null;
            float bestDist = maxDist;
            for (int i = 0; i < reg.Count; i++)
            {
                var n = reg[i];
                if (n == null || n == _friendNpc || n == _activeContactNpc || n == _sitDownBossNpc || !n.gameObject.activeInHierarchy) continue;
                bool inCrew = false;
                foreach (var c in _crewNpcs) if (c.npc == n) { inCrew = true; break; }
                if (inCrew) continue;

                float d = Vector3.Distance(pos, n.transform.position);
                if (d < bestDist) { bestDist = d; best = n; }
            }
            return best;
        }

        private static NPC FindNpcByHint(string firstName)
        {
            var reg = NPCManager.NPCRegistry;
            if (reg == null) return null;
            for (int i = 0; i < reg.Count; i++)
            {
                var n = reg[i];
                if (n != null && !string.IsNullOrEmpty(n.FirstName) &&
                    n.FirstName.Equals(firstName, StringComparison.OrdinalIgnoreCase))
                    return n;
            }
            return null;
        }

        private static NPC FindNearestAvailableNpc(Vector3 pos, float minDist, float maxDist)
        {
            var reg = NPCManager.NPCRegistry;
            if (reg == null) return null;
            NPC best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < reg.Count; i++)
            {
                var n = reg[i];
                if (n == null || n == _friendNpc || !n.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(pos, n.transform.position);
                if (d >= minDist && d <= maxDist && d < bestDist)
                {
                    bestDist = d;
                    best = n;
                }
            }
            if (best == null && reg.Count > 0)
            {
                for (int i = 0; i < reg.Count; i++)
                {
                    if (reg[i] != null && reg[i] != _friendNpc) return reg[i];
                }
            }
            return best;
        }
    }
}
