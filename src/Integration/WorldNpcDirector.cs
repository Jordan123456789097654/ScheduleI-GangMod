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
        RightHandMan,
        QuestContact,
        BackdoorContact
    }

    /// <summary>
    /// Drives all in-world NPCs for the mod:
    ///  - Childhood Friend at hangout spot (texts player at $200, E to talk & auto-open Gang Board)
    ///  - Right-Hand Man & Crew NPCs (Dealers/Enforcers/Lookouts) at Safehouse & Spots
    ///  - Rival Goons / Cartel spawns during Turf Wars & Ambushes
    ///  - In-person NPC Contacts for Backdoor Deals & Side Quests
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

        private static readonly List<(NPC npc, string roleLabel)> _crewNpcs = new List<(NPC, string)>();
        private static float _nextCrewRefreshTime;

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
            _crewNpcs.Clear();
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

                // 1. Childhood Friend text & hangout spawn when cash >= threshold
                if (!GangManager.IsUnlocked() && !_friendTextSent && FriendUnlockPatch.CanOfferUnlock(playerCash))
                {
                    _friendTextSent = true;
                    SetupFriendAtHangout(pPos);
                    GameBridge.SendNativeNotification(
                        "Text from " + _friendName,
                        "You're sitting on $" + GangManager.Config.UnlockCashThreshold.ToString("0") + "+. Meet me nearby — got a real play for us.");
                }

                // 2. Refresh crew & rival presence periodically
                if (GangManager.GetPlayerGang() != null && Time.realtimeSinceStartup >= _nextCrewRefreshTime)
                {
                    _nextCrewRefreshTime = Time.realtimeSinceStartup + 20f;
                    RefreshCrewNpcs(pPos);
                }

                // 3. Check proximity for [E] world interaction
                UpdateProximityPrompt(pPos);

                if (!DialogueOpen && _nearbyKind != NpcInteractionKind.None && Input.GetKeyDown(KeyCode.E))
                {
                    OpenInteraction(_nearbyKind);
                }
            }
            catch
            {
                // Never crash game loop if scene/NPCs are transitioning
            }
        }

        private static void SetupFriendAtHangout(Vector3 playerPos)
        {
            _friendNpc = FindNpcByHint("Benji") ?? FindNearestAvailableNpc(playerPos, 15f, 80f);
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

            if (_activeContactNpc != null && _activeContactKind != NpcInteractionKind.None)
            {
                float d = Vector3.Distance(pPos, _activeContactNpc.transform.position);
                if (d <= 3.5f)
                {
                    _nearbyKind = _activeContactKind;
                    NearbyPromptText = "[E] Meet " + _activeContactName +
                        (_activeContactKind == NpcInteractionKind.BackdoorContact ? " (Backdoor Deal)" : " (Heist / Quest)");
                    return;
                }
            }

            if (_friendNpc != null)
            {
                float d = Vector3.Distance(pPos, _friendNpc.transform.position);
                if (d <= 3.5f)
                {
                    if (!GangManager.IsUnlocked())
                    {
                        _nearbyKind = NpcInteractionKind.FriendOffer;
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
                        "\"Look around—everyone's hustling solo while the cartel taxes the whole city. " +
                        "With your cash and my street contacts, we can build our own crew and take over.\n\nYou ready to start a gang?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.RightHandMan:
                    if (_friendNpc != null)
                        _friendNpc.ShowWorldSpaceDialogue("Let's check the board.", 4f);
                    OnOpenGangBoardRequested?.Invoke();
                    break;

                case NpcInteractionKind.QuestContact:
                    DialogueSpeaker = _activeContactName;
                    DialogueText = "\"Good, you made the drop. Here's your cut for the job.\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.BackdoorContact:
                    DialogueSpeaker = _activeContactName;
                    DialogueText = "\"Keep it quiet. Ready to move this $" + _activeContactValue.ToString("0") + " backdoor deal?\"";
                    DialogueOpen = true;
                    break;
            }
        }

        public static void DrawWorldUI()
        {
            SafeRunner.Run("WorldNpcDirector.DrawWorldUI", () =>
            {
                // Distance tracker to active mission/deal contact
                if (_activeContactNpc != null && _activeContactKind != NpcInteractionKind.None && Player.Local != null)
                {
                    float dist = Vector3.Distance(Player.Local.transform.position, _activeContactNpc.transform.position);
                    GUI.Box(new Rect(Screen.width / 2f - 170f, 16f, 340f, 32f),
                        "Meet " + _activeContactName + " (" + dist.ToString("0") + "m away)");
                }
                else if (!GangManager.IsUnlocked() && _friendTextSent && _friendNpc != null && Player.Local != null)
                {
                    float dist = Vector3.Distance(Player.Local.transform.position, _friendNpc.transform.position);
                    GUI.Box(new Rect(Screen.width / 2f - 170f, 16f, 340f, 32f),
                        "Meet " + _friendName + " at the hangout (" + dist.ToString("0") + "m away)");
                }

                // Bottom-center [E] prompt
                if (!DialogueOpen && !string.IsNullOrEmpty(NearbyPromptText))
                {
                    GUI.Box(new Rect(Screen.width / 2f - 160f, Screen.height - 110f, 320f, 34f), NearbyPromptText);
                }

                // NPC Dialogue Box
                if (DialogueOpen)
                {
                    Rect box = new Rect(Screen.width / 2f - 250f, Screen.height - 230f, 500f, 185f);
                    GUI.Box(box, GUIContent.none);
                    GUILayout.BeginArea(new Rect(box.x + 14f, box.y + 12f, box.width - 28f, box.height - 24f));
                    GUILayout.Label("<b>" + DialogueSpeaker + "</b>", new GUIStyle(GUI.skin.label) { richText = true });
                    GUILayout.Space(6);
                    GUILayout.Label(DialogueText);
                    GUILayout.FlexibleSpace();

                    GUILayout.BeginHorizontal();
                    if (CurrentDialogueKind == NpcInteractionKind.FriendOffer)
                    {
                        if (GUILayout.Button("1. I'm in — let's start a gang"))
                        {
                            DialogueOpen = false;
                            FriendUnlockPatch.OnAccept();
                            if (_friendNpc != null)
                                _friendNpc.ShowWorldSpaceDialogue("Bet. Pick our name and colors!", 6f);
                            VoicePlayer.PlayCue("friend_accept");
                            OnOpenGangBoardRequested?.Invoke();
                        }
                        if (GUILayout.Button("2. Not right now"))
                        {
                            DialogueOpen = false;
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
                    GUILayout.EndHorizontal();
                    GUILayout.EndArea();
                }
            });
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
            GameBridge.SendNativeNotification("Contact Waiting", "Meet " + _activeContactName + " for: " + objectiveText);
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
            GameBridge.SendNativeNotification("Backdoor Meet Set", "Meet " + _activeContactName + " nearby.");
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
            catch
            {
                // Fallback already handled by CartelActivities
            }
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

            int desired = Math.Min(4, player.Members);
            if (_crewNpcs.Count >= desired) return;

            var reg = NPCManager.NPCRegistry;
            for (int i = 0; i < reg.Count && _crewNpcs.Count < desired; i++)
            {
                var npc = reg[i];
                if (npc == null || npc == _friendNpc || npc == _activeContactNpc) continue;
                bool already = false;
                foreach (var c in _crewNpcs) if (c.npc == npc) { already = true; break; }
                if (already) continue;

                string role = _crewNpcs.Count < player.Dealers ? "Dealer" :
                              (_crewNpcs.Count < player.Dealers + player.Enforcers ? "Enforcer" : "Lookout");
                _crewNpcs.Add((npc, role));

                if (npc.Movement != null)
                {
                    Vector3 post = playerPos + new Vector3((_crewNpcs.Count - 1) * 3f, 0f, 8f);
                    npc.Movement.SetDestination(post);
                }
            }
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
