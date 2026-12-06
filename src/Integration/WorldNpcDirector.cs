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
        FriendSplitTalk,
        FriendInfo,
        FriendReconsider,
        RightHandMan,
        RightHandCrewReport,
        RightHandRivalIntel,
        BaseStash,
        RecruitStreetNpc,
        RecruitBackground,
        SitDownBoss,
        SitDownTerms,
        RivalConfrontation,
        PoliceBribeMeet,
        PoliceBribeCheck,
        SnitchConfrontation,
        DarkChirpApplicantMeet,
        CrewBodyguardToggle,
        QuestContact,
        QuestInfo,
        BackdoorContact,
        BackdoorInfo
    }

    /// <summary>
    /// Full roleplay NPC director with branching multi-turn IRL-style dialogue
    /// and multiple player response choices for every encounter.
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
        private static string _recruitCandidateName;
        private static string _sitDownRivalId;
        private static string _sitDownRivalName;
        private static NPC _sitDownBossNpc;
        private static NPC _bribeCopNpc;
        private static NPC _snitchNpc;
        private static CrewMemberState _snitchMember;
        private static NPC _applicantNpc;
        private static DarkChirpPost _applicantPost;
        private static NPC _bodyguardNpc;
        private static NPC _nearbyCrewNpc;
        private static float _nextBodyguardFollowTime;
        private static float _nextBaseRaidTime = 240f;

        // Real-time 30s block capture state
        private static SpotState _captureSpot;
        private static GangState _captureDefender;
        private static Vector3 _captureCenter;
        private static float _captureElapsed;
        private const float CaptureDurationSeconds = 30f;

        private static float _nextConfrontationTime = 90f;
        private static string _confrontRivalId;
        private static string _confrontRivalName;
        public static bool PinBaseToNav = true;

        private static readonly List<(NPC npc, string roleLabel)> _crewNpcs = new List<(NPC, string)>();
        private static float _nextCrewRefreshTime;
        private static bool _basePropsRestored;

        private static readonly System.Random _rng = new System.Random();

        private static readonly string[] StreetBackstories =
        {
            "\"Used to run drops in Westville till my old plug got locked up. I know every alley in town.\"",
            "\"Been posted on corners since last summer. Nobody press me and I don't skim off the top.\"",
            "\"I owe some people bread, so steady $25 a day sounds real good right now. Point me where to stand.\"",
            "\"Tired of working for scraps. Put me on payroll and I'll handle whoever step out of line.\""
        };

        // Dialogue UI state
        public static bool DialogueOpen { get; private set; }
        public static string DialogueSpeaker { get; private set; }
        public static string DialogueText { get; private set; }
        public static NpcInteractionKind CurrentDialogueKind { get; private set; }

        public static string NearbyPromptText { get; private set; }
        private static NpcInteractionKind _nearbyKind;

        public static Action OnOpenGangBoardRequested;

        public static void SendDailyRightHandReport(GangState player)
        {
            if (player == null) return;
            GameBridge.TrySendNpcSms(
                _friendNpc,
                "Daily rundown boss: Clean $" + player.Cash.ToString("0") +
                " | Dirty $" + player.DirtyCash.ToString("0") +
                " | Heat " + player.Heat.ToString("0") + "/100" +
                " | Spots " + player.SpotIds.Count + ".");
        }

        public static void Reset()
        {
            _friendNpc = null;
            _friendTextSent = false;
            _activeContactNpc = null;
            _activeContactKind = NpcInteractionKind.None;
            _recruitCandidateNpc = null;
            _sitDownBossNpc = null;
            _bribeCopNpc = null;
            _snitchNpc = null;
            _snitchMember = null;
            _applicantNpc = null;
            _applicantPost = null;
            _bodyguardNpc = null;
            _nearbyCrewNpc = null;
            _captureSpot = null;
            _captureDefender = null;
            _captureElapsed = 0f;
            _sitDownRivalId = null;
            _crewNpcs.Clear();
            _basePropsRestored = false;
            _waypointBeam = null;
            GameBridge.ResetBaseInteriorProps();
            _nextConfrontationTime = Time.realtimeSinceStartup + 120f;
            _nextBaseRaidTime = Time.realtimeSinceStartup + 240f;
            _nextCrewRefreshTime = 0f;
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

                if (player != null && player.HasCustomBase && !_basePropsRestored)
                {
                    _basePropsRestored = true;
                    GameBridge.SpawnBaseInteriorProps(new Vector3(player.BasePosX, player.BasePosY, player.BasePosZ));
                }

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

                if (player != null && Time.realtimeSinceStartup >= _nextCrewRefreshTime)
                {
                    _nextCrewRefreshTime = Time.realtimeSinceStartup + 20f;
                    RefreshCrewNpcs(pPos);
                }

                // Bodyguard follow loop
                if (_bodyguardNpc != null && _bodyguardNpc.Movement != null && Time.realtimeSinceStartup >= _nextBodyguardFollowTime)
                {
                    _nextBodyguardFollowTime = Time.realtimeSinceStartup + 1.5f;
                    Vector3 followPos = pPos - Player.Local.transform.forward * 2.5f;
                    if (Vector3.Distance(_bodyguardNpc.transform.position, followPos) > 3.0f)
                        _bodyguardNpc.Movement.SetDestination(followPos);
                }

                // Rival Base Raid check when player has a base & active rivals
                if (player != null && player.HasCustomBase && player.SpotIds.Count >= 2 && Time.realtimeSinceStartup >= _nextBaseRaidTime)
                {
                    _nextBaseRaidTime = Time.realtimeSinceStartup + 300f;
                    if (_rng.NextDouble() < 0.25)
                    {
                        GangNotifications.Push("BASE UNDER ATTACK!", "Rival goons are hitting your Base! Defend the block!", NotificationKind.Bad);
                        SpawnHostileEncounter(3);
                    }
                }

                if (player != null && !DialogueOpen && Time.realtimeSinceStartup >= _nextConfrontationTime)
                {
                    bool night = GameBridge.IsNightTime();
                    _nextConfrontationTime = Time.realtimeSinceStartup + (night ? 105f : 200f);
                    TryTriggerRivalConfrontation(pPos);
                }

                // 4. Active 30s Turf Block Capture
                if (_captureSpot != null && player != null)
                {
                    float dist = Vector3.Distance(pPos, _captureCenter);
                    if (dist <= 28f)
                    {
                        _captureElapsed += Time.deltaTime;
                        if (_captureElapsed >= CaptureDurationSeconds)
                        {
                            SpotState wonSpot = _captureSpot;
                            GangState def = _captureDefender;
                            _captureSpot = null;
                            _captureDefender = null;
                            _captureElapsed = 0f;

                            string winnerId = TurfWarSystem.ResolveSpotWar(
                                player, def, wonSpot, GangManager.Data, _rng, SafehousePatch.DefenseBonus());
                            GangState winner = GangManager.GetGang(winnerId);
                            VoicePlayer.PlayCue(winnerId == player.Id ? "turf_won" : "turf_lost");
                            if (winnerId != player.Id && player.Crew.Count > 0)
                            {
                                var injured = player.Crew[_rng.Next(player.Crew.Count)];
                                injured.UnavailableDays = 2;
                                GangNotifications.Push("Crew Injured", injured.Name + " was injured in the turf fight (out 2 days).", NotificationKind.Warn);
                            }
                            GangNotifications.Push(
                                winnerId == player.Id ? "Block Captured!" : "Capture Failed!",
                                (winner != null ? winner.Name : winnerId) + " took spot " + wonSpot.Id + ".",
                                winnerId == player.Id ? NotificationKind.Good : NotificationKind.Bad);
                            if (winnerId == player.Id)
                            {
                                var distObj = GangManager.Data.Districts.Find(d => d.Id == wonSpot.DistrictId);
                                if (distObj != null && distObj.OwnerGangId == player.Id)
                                {
                                    GangNotifications.Push("DISTRICT TAKEOVER!", "Rival Boss & 4 shooters rolling up for a final showdown!", NotificationKind.Bad);
                                    SpawnHostileEncounter(4, def != null ? def.ColorHex : null);
                                }
                            }
                            GangMod.UI.MapOverlay.Refresh();
                        }
                    }
                    else
                    {
                        _captureSpot = null;
                        _captureDefender = null;
                        _captureElapsed = 0f;
                        GangNotifications.Push("Capture Aborted", "You left the contested block before securing it.", NotificationKind.Warn);
                    }
                }

                // 5. Spawn Snitch NPC if a crew member flipped
                if (player != null && _snitchNpc == null)
                {
                    foreach (var c in player.Crew)
                    {
                        if (c.IsSnitch)
                        {
                            _snitchMember = c;
                            _snitchNpc = FindNearestAvailableNpc(pPos, 18f, 95f);
                            if (_snitchNpc != null && _snitchNpc.Movement != null)
                            {
                                Vector3 pos = pPos + Player.Local.transform.right * 20f;
                                _snitchNpc.Movement.Warp(pos);
                                _snitchNpc.ShowWorldSpaceDialogue("Uh oh... you found out.", 8f);
                            }
                            break;
                        }
                    }
                }

                UpdateProximityPrompt(pPos);

                if (!DialogueOpen && _nearbyKind != NpcInteractionKind.None && Input.GetKeyDown(KeyCode.E))
                {
                    OpenInteraction(_nearbyKind);
                }

                if (DialogueOpen)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            catch { }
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

            if (_applicantNpc != null && _applicantPost != null)
            {
                if (Vector3.Distance(pPos, _applicantNpc.transform.position) <= 3.5f)
                {
                    _nearbyKind = NpcInteractionKind.DarkChirpApplicantMeet;
                    NearbyPromptText = "[E] Meet DarkChirp Applicant (" + _applicantPost.ApplicantName + ")";
                    return;
                }
            }

            if (_snitchNpc != null && _snitchMember != null)
            {
                if (Vector3.Distance(pPos, _snitchNpc.transform.position) <= 3.5f)
                {
                    _nearbyKind = NpcInteractionKind.SnitchConfrontation;
                    NearbyPromptText = "[E] Confront Informant (" + _snitchMember.Name + ")";
                    return;
                }
            }

            if (_bribeCopNpc != null)
            {
                if (Vector3.Distance(pPos, _bribeCopNpc.transform.position) <= 3.5f)
                {
                    _nearbyKind = NpcInteractionKind.PoliceBribeMeet;
                    NearbyPromptText = "[E] Meet Crooked Officer (Bribe)";
                    return;
                }
            }

            if (_sitDownBossNpc != null && !string.IsNullOrEmpty(_sitDownRivalId))
            {
                if (Vector3.Distance(pPos, _sitDownBossNpc.transform.position) <= 3.5f)
                {
                    _nearbyKind = NpcInteractionKind.SitDownBoss;
                    NearbyPromptText = "[E] Sit down with " + _sitDownRivalName + " Boss";
                    return;
                }
            }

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
                    NearbyPromptText = "[E] Talk to " + _friendName;
                    return;
                }
            }

            if (player != null)
            {
                foreach (var c in _crewNpcs)
                {
                    if (c.npc != null && Vector3.Distance(pPos, c.npc.transform.position) <= 3.0f)
                    {
                        _nearbyCrewNpc = c.npc;
                        _nearbyKind = NpcInteractionKind.CrewBodyguardToggle;
                        string cName = string.IsNullOrEmpty(c.npc.FirstName) ? "Crew" : c.npc.FirstName;
                        NearbyPromptText = _bodyguardNpc == c.npc
                            ? "[E] Tell " + cName + " to Stand Down"
                            : "[E] " + cName + " [" + c.roleLabel + "] — Follow Me (Bodyguard)";
                        return;
                    }
                }
            }

            if (player != null && player.Members < GangManager.GetEffectiveMembersCap(player))
            {
                NPC candidate = FindNearestRecruitableNpc(pPos, 3.0f);
                if (candidate != null)
                {
                    _recruitCandidateNpc = candidate;
                    _recruitCandidateName = string.IsNullOrEmpty(candidate.FirstName) ? "Street Hustler" : candidate.FirstName;
                    _nearbyKind = NpcInteractionKind.RecruitStreetNpc;
                    NearbyPromptText = "[E] Talk to " + _recruitCandidateName + " (Recruit)";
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
                        "\"Took you long enough bro. Everybody out here hustling solo while the cartel and street crews tax every block. " +
                        "With your bread and my street ties, we can put our own name on this city and lock down real turf.\n\n" +
                        "What you thinking?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.FriendReconsider:
                    DialogueSpeaker = _friendName;
                    DialogueText =
                        "\"Back again? Offer still good if you're ready to stop running solo and build a real crew.\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.RightHandMan:
                    DialogueSpeaker = _friendName + " (Right-Hand Man)";
                    DialogueText =
                        "\"What's the play, boss? Streets moving fast today.\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.BaseStash:
                    OnOpenGangBoardRequested?.Invoke();
                    break;

                case NpcInteractionKind.RecruitStreetNpc:
                    DialogueSpeaker = _recruitCandidateName;
                    DialogueText = DialoguePool.RandomStreetLine() + "\n\n\"What's on your mind?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.SitDownBoss:
                    DialogueSpeaker = _sitDownRivalName + " Boss";
                    DialogueText = DialoguePool.RandomRivalLine();
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.PoliceBribeMeet:
                    DialogueSpeaker = "Crooked Officer";
                    DialogueText = DialoguePool.RandomCopLine();
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.SnitchConfrontation:
                    DialogueSpeaker = _snitchMember != null ? _snitchMember.Name + " (Informant)" : "Informant";
                    DialogueText = "\"Wait—don't shoot! The DEA squeezed me! They threatened to lock me up for 15 years!\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.DarkChirpApplicantMeet:
                    DialogueSpeaker = _applicantPost != null ? _applicantPost.ApplicantName + " (DarkChirp)" : "Applicant";
                    DialogueText = "\"Yo, saw your post on DarkChirp. I'm ready to work " +
                                   (_applicantPost != null ? _applicantPost.ApplicantRole : "the block") +
                                   ". You got the $100 signing cut?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.CrewBodyguardToggle:
                    if (_nearbyCrewNpc != null)
                    {
                        if (_bodyguardNpc == _nearbyCrewNpc)
                        {
                            _bodyguardNpc = null;
                            _nearbyCrewNpc.ShowWorldSpaceDialogue("Aight, holding this spot.", 4f);
                        }
                        else
                        {
                            _bodyguardNpc = _nearbyCrewNpc;
                            _nearbyCrewNpc.ShowWorldSpaceDialogue("Right behind you, boss!", 4f);
                        }
                    }
                    break;

                case NpcInteractionKind.QuestContact:
                    DialogueSpeaker = _activeContactName;
                    DialogueText = "\"Good, you showed up. You got the drop handled?\"";
                    DialogueOpen = true;
                    break;

                case NpcInteractionKind.BackdoorContact:
                    DialogueSpeaker = _activeContactName;
                    DialogueText = "\"Keep your voice down and watch the corner. You ready to move this $" + _activeContactValue.ToString("0") + " backdoor shipment?\"";
                    DialogueOpen = true;
                    break;
            }
        }

        public static bool TryGetActiveNavTarget(out Vector3 targetPos, out string label)
        {
            targetPos = Vector3.zero;
            label = null;

            if (_captureSpot != null)
            {
                targetPos = _captureCenter;
                label = "Hold Turf Block (" + (CaptureDurationSeconds - _captureElapsed).ToString("0") + "s)";
                return true;
            }
            if (_applicantNpc != null && _applicantPost != null)
            {
                targetPos = _applicantNpc.transform.position;
                label = "Meet " + _applicantPost.ApplicantName + " (DarkChirp)";
                return true;
            }
            if (_snitchNpc != null && _snitchMember != null)
            {
                targetPos = _snitchNpc.transform.position;
                label = "Track Informant " + _snitchMember.Name;
                return true;
            }
            if (_bribeCopNpc != null)
            {
                targetPos = _bribeCopNpc.transform.position;
                label = "Meet Crooked Officer";
                return true;
            }
            if (_sitDownBossNpc != null && !string.IsNullOrEmpty(_sitDownRivalId))
            {
                targetPos = _sitDownBossNpc.transform.position;
                label = "Sit-Down with " + _sitDownRivalName + " Boss";
                return true;
            }
            if (_activeContactNpc != null && _activeContactKind != NpcInteractionKind.None)
            {
                targetPos = _activeContactNpc.transform.position;
                label = "Meet " + _activeContactName;
                return true;
            }
            if (!GangManager.IsUnlocked() && !GangManager.Data.FriendOfferDeclined && _friendTextSent && _friendNpc != null)
            {
                targetPos = _friendNpc.transform.position;
                label = "Meet " + _friendName + " at Hangout";
                return true;
            }
            if (PinBaseToNav && GangManager.GetPlayerGang() != null && GangManager.GetPlayerGang().HasCustomBase)
            {
                var pg = GangManager.GetPlayerGang();
                targetPos = new Vector3(pg.BasePosX, pg.BasePosY, pg.BasePosZ);
                label = (pg.Emblem ?? "[BASE]") + " " + pg.Name + " Base";
                return true;
            }
            return false;
        }

        public static bool TryFastTravelTo(Vector3 targetPos, string label)
        {
            try
            {
                if (Player.Local == null) return false;
                Vector3 dest = targetPos + new Vector3(0f, 0.75f, 0f);
                var mv = UnityEngine.Object.FindObjectOfType<PlayerMovement>();
                if (mv != null) mv.Teleport(dest);
                else Player.Local.transform.position = dest;

                GangNotifications.Push("Fast Travel", "Arrived at " + (string.IsNullOrEmpty(label) ? "destination" : label) + ".", NotificationKind.Info);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static GameObject _waypointBeam;

        private static void UpdateWaypointBeacon(Vector3? targetPos)
        {
            try
            {
                if (!targetPos.HasValue)
                {
                    if (_waypointBeam != null) _waypointBeam.SetActive(false);
                    return;
                }

                if (_waypointBeam == null || !_waypointBeam)
                {
                    _waypointBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    _waypointBeam.name = "GangMod_WaypointBeam";
                    foreach (var comp in _waypointBeam.GetComponents<Component>())
                    {
                        if (comp != null && comp.GetIl2CppType().Name.Contains("Collider"))
                            UnityEngine.Object.Destroy(comp);
                    }
                    var rend = _waypointBeam.GetComponent<Renderer>();
                    if (rend != null && rend.material != null)
                        rend.material.color = new Color(0.2f, 0.95f, 0.45f, 0.45f);
                }

                _waypointBeam.SetActive(true);
                _waypointBeam.transform.position = targetPos.Value + new Vector3(0f, 18f, 0f);
                _waypointBeam.transform.localScale = new Vector3(0.35f, 18f, 0.35f);
            }
            catch { }
        }

        private static string FormatNavHeader(Vector3 fromPos, Vector3 toPos, string label)
        {
            Vector3 flat = toPos - fromPos;
            flat.y = 0f;
            float dist = flat.magnitude;

            // Compass direction (N/NE/E/SE/S/SW/W/NW)
            float angle = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            string compass = dirs[(int)((angle + 22.5f) / 45f) % 8];

            // Relative turn arrow from player/camera forward
            string arrow = "↑";
            try
            {
                Transform cam = Camera.main != null ? Camera.main.transform : Player.Local.transform;
                Vector3 fwd = cam.forward;
                fwd.y = 0f;
                float rel = Vector3.SignedAngle(fwd.normalized, flat.normalized, Vector3.up);
                if (rel >= -22.5f && rel <= 22.5f) arrow = "↑";
                else if (rel > 22.5f && rel <= 67.5f) arrow = "↗";
                else if (rel > 67.5f && rel <= 112.5f) arrow = "→";
                else if (rel > 112.5f && rel <= 157.5f) arrow = "↘";
                else if (rel < -22.5f && rel >= -67.5f) arrow = "↖";
                else if (rel < -67.5f && rel >= -112.5f) arrow = "←";
                else if (rel < -112.5f && rel >= -157.5f) arrow = "↙";
                else arrow = "↓";
            }
            catch { }

            return arrow + " " + compass + " (" + dist.ToString("0") + "m) — " + label;
        }

        public static void DrawWorldUI()
        {
            SafeRunner.Run("WorldNpcDirector.DrawWorldUI", () =>
            {
                if (Player.Local == null) return;
                Vector3 pPos = Player.Local.transform.position;

                if (_captureSpot != null)
                {
                    float pct = Mathf.Clamp01(_captureElapsed / CaptureDurationSeconds) * 100f;
                    GUI.Box(new Rect(Screen.width / 2f - 185f, 54f, 370f, 32f),
                        "Holding Block: " + pct.ToString("0") + "% (" + (CaptureDurationSeconds - _captureElapsed).ToString("0") + "s left)");
                }

                Vector3? navTarget = null;
                string navLabel = null;
                if (TryGetActiveNavTarget(out Vector3 foundTarget, out string foundLabel))
                {
                    navTarget = foundTarget;
                    navLabel = foundLabel;
                }

                UpdateWaypointBeacon(navTarget);
                if (navTarget.HasValue)
                {
                    GUI.Box(new Rect(Screen.width / 2f - 220f, 16f, 440f, 34f),
                        FormatNavHeader(pPos, navTarget.Value, navLabel));
                }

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
            Rect box = new Rect(Screen.width / 2f - 300f, Screen.height - 295f, 600f, 255f);
            GUI.Box(box, GUIContent.none);
            GUILayout.BeginArea(new Rect(box.x + 18f, box.y + 14f, box.width - 36f, box.height - 28f));
            GUILayout.Label("<b>" + DialogueSpeaker + "</b>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Space(6);
            GUILayout.Label(DialogueText);
            GUILayout.FlexibleSpace();

            switch (CurrentDialogueKind)
            {
                case NpcInteractionKind.FriendOffer:
                case NpcInteractionKind.FriendReconsider:
                    if (GUILayout.Button("1. \"I'm down. Let's run this city.\""))
                        AcceptFriendOffer();
                    if (GUILayout.Button("2. \"Who calling shots and what's the split?\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.FriendSplitTalk;
                        DialogueText =
                            "\"You the boss. You pick the name, the colors, and where we set up our base. " +
                            "I'll be your right-hand man and line up contacts, corners, and shooters.\"";
                    }
                    if (GUILayout.Button("3. \"Run down how turf, payroll, and heat work.\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.FriendInfo;
                        DialogueText =
                            "\"We take spots for daily dirty cash, launder it at our base, and hire street hustlers as Dealers, Enforcers, or Lookouts. " +
                            "Keep payroll ($25/day each) covered or they'll flip on us, and watch DEA heat.\"";
                    }
                    if (GUILayout.Button("4. \"Nah, I'm staying solo for now.\" (Decline)"))
                        DeclineFriendOffer();
                    break;

                case NpcInteractionKind.FriendSplitTalk:
                case NpcInteractionKind.FriendInfo:
                    if (GUILayout.Button("1. \"Alright, I'm in. Let's start the gang.\""))
                        AcceptFriendOffer();
                    if (GUILayout.Button("2. \"Give me more time. Maybe later.\" (Decline)"))
                        DeclineFriendOffer();
                    break;

                case NpcInteractionKind.RightHandMan:
                    if (GUILayout.Button("1. \"Pull up the Gang Board — let's check ops.\""))
                    {
                        DialogueOpen = false;
                        _friendNpc?.ShowWorldSpaceDialogue("Right here, boss.", 4f);
                        OnOpenGangBoardRequested?.Invoke();
                    }
                    if (GUILayout.Button("2. \"How's our crew, payroll, and heat looking?\""))
                    {
                        var p = GangManager.GetPlayerGang();
                        CurrentDialogueKind = NpcInteractionKind.RightHandCrewReport;
                        DialogueText = p == null
                            ? "\"We haven't locked in a gang name yet, boss.\""
                            : "\"We're sitting at " + p.Members + " members (" + p.Dealers + " dealers, " + p.Enforcers +
                              " enforcers, " + p.Lookouts + " lookouts). Daily payroll is $" + ((p.Members - 1) * 25) +
                              " and Police Heat is at " + p.Heat.ToString("0") + "/100.\"";
                    }
                    if (GUILayout.Button("3. \"What's the word on rival crews?\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.RightHandRivalIntel;
                        var lines = new List<string>();
                        foreach (var g in GangManager.AllGangs())
                            if (!g.IsPlayerGang) lines.Add(g.Name + " (" + g.SpotIds.Count + " spots, " + g.Members + " members)");
                        DialogueText = lines.Count == 0
                            ? "\"Streets are quiet right now.\""
                            : "\"Word on the street: " + string.Join("; ", lines) + ".\"";
                    }
                    if (GUILayout.Button("4. \"Stay sharp. Catch you later.\""))
                        DialogueOpen = false;
                    break;

                case NpcInteractionKind.RightHandCrewReport:
                case NpcInteractionKind.RightHandRivalIntel:
                    if (GUILayout.Button("1. \"Open the Gang Board.\""))
                    {
                        DialogueOpen = false;
                        OnOpenGangBoardRequested?.Invoke();
                    }
                    if (GUILayout.Button("2. \"Got it. Keep watching the block.\""))
                        DialogueOpen = false;
                    break;

                case NpcInteractionKind.RecruitStreetNpc:
                    if (GUILayout.Button("1. \"Ask about their street background first.\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.RecruitBackground;
                        DialogueText = StreetBackstories[_rng.Next(StreetBackstories.Length)] +
                                       "\n\n\"So what role you got for me? ($100 signing cut, $25/day)\"";
                    }
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("2. Hire Dealer ($100)")) RecruitCandidate("Dealer");
                    if (GUILayout.Button("3. Hire Enforcer ($100)")) RecruitCandidate("Enforcer");
                    if (GUILayout.Button("4. Hire Lookout ($100)")) RecruitCandidate("Lookout");
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("5. \"Not hiring right now.\""))
                        DialogueOpen = false;
                    break;

                case NpcInteractionKind.RecruitBackground:
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("1. Hire Dealer ($100)")) RecruitCandidate("Dealer");
                    if (GUILayout.Button("2. Hire Enforcer ($100)")) RecruitCandidate("Enforcer");
                    if (GUILayout.Button("3. Hire Lookout ($100)")) RecruitCandidate("Lookout");
                    if (GUILayout.Button("4. Pass")) DialogueOpen = false;
                    GUILayout.EndHorizontal();
                    break;

                case NpcInteractionKind.SitDownBoss:
                    if (GUILayout.Button("1. [Respectful] \"Let's split territory and stop bleeding cash. (Truce)\""))
                        ResolveSitDown(true, false);
                    if (GUILayout.Button("2. [Power Move] \"Together we own this whole city. (Form Alliance)\""))
                        ResolveSitDown(false, true);
                    if (GUILayout.Button("3. [Press Them] \"Actually, stay off our corners or it's war.\""))
                    {
                        DialogueOpen = false;
                        _sitDownBossNpc?.ShowWorldSpaceDialogue("Wrong answer. Light 'em up!", 5f);
                        SpawnHostileEncounter(3);
                        _sitDownBossNpc = null;
                        _sitDownRivalId = null;
                    }
                    if (GUILayout.Button("4. \"Forget it. We're done talking.\""))
                    {
                        DialogueOpen = false;
                        _sitDownBossNpc = null;
                        _sitDownRivalId = null;
                    }
                    break;

                case NpcInteractionKind.RivalConfrontation:
                    if (GUILayout.Button("1. [Smooth Talk] \"Relax, we're just passing through. Nobody needs heat.\""))
                    {
                        DialogueOpen = false;
                        if (_rng.NextDouble() < 0.55)
                        {
                            GangNotifications.Push("Talked It Out", "You smoothed things over with " + _confrontRivalName + ".", NotificationKind.Good);
                        }
                        else
                        {
                            GangNotifications.Push("They Didn't Buy It!", _confrontRivalName + " isn't backing down!", NotificationKind.Bad);
                            SpawnHostileEncounter(2);
                        }
                    }
                    if (GUILayout.Button("2. [Intimidate] \"Check who you're pressing before you regret it.\""))
                    {
                        DialogueOpen = false;
                        var p = GangManager.GetPlayerGang();
                        float chance = p != null ? Math.Min(0.85f, 0.25f + p.Enforcers * 0.15f) : 0.25f;
                        if (_rng.NextDouble() < chance)
                            GangNotifications.Push("Backed Down!", _confrontRivalName + " backed off after seeing your crew.", NotificationKind.Good);
                        else
                            SpawnHostileEncounter(3);
                    }
                    if (GUILayout.Button("3. [Pay Up] \"Here's $50. Keep the block quiet.\""))
                    {
                        DialogueOpen = false;
                        var p = GangManager.GetPlayerGang();
                        if (GameBridge.TryChangePlayerCash(-50f) || (p != null && p.Cash >= 50f))
                        {
                            if (GameBridge.GetPlayerCash() < 50f && p != null) p.Cash -= 50f;
                            GangNotifications.Push("Paid Street Tax", "Paid $50 to " + _confrontRivalName + ".", NotificationKind.Warn);
                        }
                        else
                        {
                            SpawnHostileEncounter(2);
                        }
                    }
                    if (GUILayout.Button("4. [Draw] \"You ain't getting a dime. Let's go!\""))
                    {
                        DialogueOpen = false;
                        SpawnHostileEncounter(3);
                    }
                    break;

                case NpcInteractionKind.PoliceBribeMeet:
                    double nightMult = GameBridge.IsNightTime() ? 1.5 : 1.0;
                    if (GUILayout.Button("1. [Quiet Hand-off] \"Here's $150. Lose our file (-35 Heat).\""))
                        ResolvePoliceBribe(150f, 35f, 0.10 * nightMult);
                    if (GUILayout.Button("2. [Big Envelope] \"Take $300 and wipe our Heat to 0.\""))
                        ResolvePoliceBribe(300f, 100f, 0.05 * nightMult);
                    if (GUILayout.Button("3. \"You sure the DEA ain't watching this block?\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.PoliceBribeCheck;
                        DialogueText = "\"Relax, feds aren't on this frequency... probably. You handing over the cash or wasting my time?\"";
                    }
                    if (GUILayout.Button("4. \"Forget it—walk away.\""))
                    {
                        DialogueOpen = false;
                        _bribeCopNpc = null;
                    }
                    break;

                case NpcInteractionKind.PoliceBribeCheck:
                    if (GUILayout.Button("1. \"Alright, here's $150.\""))
                        ResolvePoliceBribe(150f, 35f, 0.10);
                    if (GUILayout.Button("2. \"Too sketchy. I'm out.\""))
                    {
                        DialogueOpen = false;
                        _bribeCopNpc = null;
                    }
                    break;

                case NpcInteractionKind.SnitchConfrontation:
                    if (GUILayout.Button("1. \"Take $150 and skip town. Never come back.\""))
                    {
                        DialogueOpen = false;
                        var p = GangManager.GetPlayerGang();
                        if (p != null && _snitchMember != null)
                        {
                            if (p.Cash >= 150f) p.Cash -= 150f;
                            p.Crew.Remove(_snitchMember);
                            p.Members = Math.Max(1, p.Members - 1);
                            GangNotifications.Push("Informant Paid Off", _snitchMember.Name + " left town.", NotificationKind.Good);
                        }
                        _snitchNpc = null;
                        _snitchMember = null;
                    }
                    if (GUILayout.Button("2. \"You're out of the crew. Get off my block.\""))
                    {
                        DialogueOpen = false;
                        var p = GangManager.GetPlayerGang();
                        if (p != null && _snitchMember != null)
                        {
                            p.Crew.Remove(_snitchMember);
                            p.Members = Math.Max(1, p.Members - 1);
                            GangManager.AddHeat(p, 10f);
                            GangNotifications.Push("Informant Cut Loose", _snitchMember.Name + " was kicked out (+10 Heat).", NotificationKind.Warn);
                        }
                        _snitchNpc = null;
                        _snitchMember = null;
                    }
                    break;

                case NpcInteractionKind.DarkChirpApplicantMeet:
                    if (GUILayout.Button("1. \"Welcome to the crew. Here's $100.\""))
                    {
                        DialogueOpen = false;
                        ResolveDarkChirpApplicant(true);
                    }
                    if (GUILayout.Button("2. \"Nah, you look sketchy. Beat it.\""))
                    {
                        DialogueOpen = false;
                        ResolveDarkChirpApplicant(false);
                    }
                    break;

                case NpcInteractionKind.QuestContact:
                    if (GUILayout.Button("1. \"Everything's handled. Pay me my cut.\""))
                    {
                        DialogueOpen = false;
                        CompleteActiveQuestContact();
                    }
                    if (GUILayout.Button("2. \"Any heat watching this drop?\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.QuestInfo;
                        DialogueText = "\"All clear on this block for now—take your cash and move before patrol rolls through.\"";
                    }
                    break;

                case NpcInteractionKind.QuestInfo:
                    if (GUILayout.Button("1. \"Good. Hand over the payout.\""))
                    {
                        DialogueOpen = false;
                        CompleteActiveQuestContact();
                    }
                    break;

                case NpcInteractionKind.BackdoorContact:
                    if (GUILayout.Button("1. \"Let's do it. Move the shipment.\""))
                    {
                        DialogueOpen = false;
                        ExecuteActiveBackdoorContact();
                    }
                    if (GUILayout.Button("2. \"Hold up—is this block hot right now?\""))
                    {
                        CurrentDialogueKind = NpcInteractionKind.BackdoorInfo;
                        var p = GangManager.GetPlayerGang();
                        float heat = p != null ? p.Heat : 0f;
                        DialogueText = heat >= 50f
                            ? "\"Honestly? Streets are hot (" + heat.ToString("0") + " Heat). High chance somebody talks.\""
                            : "\"Quiet so far, but backdoor deals always carry risk. Your call.\"";
                    }
                    if (GUILayout.Button("3. \"Too risky. Call it off.\""))
                    {
                        DialogueOpen = false;
                        _activeContactKind = NpcInteractionKind.None;
                        _activeContactNpc = null;
                    }
                    break;

                case NpcInteractionKind.BackdoorInfo:
                    if (GUILayout.Button("1. \"Do the deal anyway.\""))
                    {
                        DialogueOpen = false;
                        ExecuteActiveBackdoorContact();
                    }
                    if (GUILayout.Button("2. \"Forget it—walk away.\""))
                    {
                        DialogueOpen = false;
                        _activeContactKind = NpcInteractionKind.None;
                        _activeContactNpc = null;
                    }
                    break;
            }

            GUILayout.EndArea();
        }

        private static void AcceptFriendOffer()
        {
            DialogueOpen = false;
            GangManager.Data.FriendOfferDeclined = false;
            FriendUnlockPatch.OnAccept();
            _friendNpc?.ShowWorldSpaceDialogue("Bet! Pick our gang name and colors!", 6f);
            VoicePlayer.PlayCue("friend_accept");
            OnOpenGangBoardRequested?.Invoke();
        }

        private static void DeclineFriendOffer()
        {
            DialogueOpen = false;
            GangManager.Data.FriendOfferDeclined = true;
            _friendNpc?.ShowWorldSpaceDialogue("Alright, I hear you. Hit me up if you change your mind.", 6f);
            GangNotifications.Push("Offer Declined", "You turned down " + _friendName + ". Talk to them anytime if you change your mind.", NotificationKind.Info);
        }

        private static void ResolveSitDown(bool truce, bool alliance)
        {
            DialogueOpen = false;
            var player = GangManager.GetPlayerGang();
            var rival = GangManager.GetGang(_sitDownRivalId);
            if (player != null && rival != null)
            {
                if (truce)
                {
                    DiplomacySystem.ProposeTruce(player, rival, GangManager.Data);
                    _sitDownBossNpc?.ShowWorldSpaceDialogue("Deal. Keep your people off our corners.", 6f);
                    GangNotifications.Push("Truce Agreed", "Sit-down succeeded with " + rival.Name + ".", NotificationKind.Good);
                }
                else if (alliance)
                {
                    DiplomacySystem.FormAlliance(player, rival, GangManager.Data);
                    _sitDownBossNpc?.ShowWorldSpaceDialogue("We're allied now. Watch our backs.", 6f);
                    GangNotifications.Push("Alliance Formed", "Allied with " + rival.Name + " after sit-down.", NotificationKind.Good);
                }
            }
            _sitDownBossNpc = null;
            _sitDownRivalId = null;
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

            string cName = string.IsNullOrEmpty(_recruitCandidateName) ? "Crewmate" : _recruitCandidateName;
            player.Members++;
            if (role == "Dealer") player.Dealers++;
            else if (role == "Enforcer") player.Enforcers++;
            else player.Lookouts++;

            player.Crew.Add(new CrewMemberState { Name = cName, Role = role, Loyalty = 85f, DailyCut = 25f });
            _crewNpcs.Add((_recruitCandidateNpc, role));
            GameBridge.TintNpcToGang(_recruitCandidateNpc, player.ColorHex);
            _recruitCandidateNpc.ShowWorldSpaceDialogue("I'm in. Ready to work as " + role + "!", 6f);
            GameBridge.TrySendNpcSms(_recruitCandidateNpc, "Signed on as your " + role + ". Keep payroll steady and I got your back.");
            GangNotifications.Push("Recruited " + cName, cName + " joined as " + role + ".", NotificationKind.Good);
            _recruitCandidateNpc = null;
        }

        public static bool ScheduleDarkChirpApplicantMeet(DarkChirpPost post)
        {
            if (Player.Local == null || post == null) return false;
            var reg = NPCManager.NPCRegistry;
            if (reg == null || reg.Count == 0) return false;

            // Pick a random active NPC anywhere on the map (can be far away!)
            var candidates = new List<NPC>();
            for (int i = 0; i < reg.Count; i++)
            {
                var n = reg[i];
                if (n != null && n != _friendNpc && n.gameObject.activeInHierarchy)
                    candidates.Add(n);
            }
            if (candidates.Count == 0) return false;

            NPC npc = candidates[_rng.Next(candidates.Count)];
            _applicantNpc = npc;
            _applicantPost = post;
            npc.ShowWorldSpaceDialogue("Yo, I replied on DarkChirp! Follow your nav.", 10f);
            return true;
        }

        private static void ResolveDarkChirpApplicant(bool hire)
        {
            var post = _applicantPost;
            var npc = _applicantNpc;
            _applicantPost = null;
            _applicantNpc = null;
            if (!hire || post == null) return;
            post.Handled = true;

            var player = GangManager.GetPlayerGang();
            if (player == null) return;

            if (post.IsUndercoverCop)
            {
                GangManager.AddHeat(player, 25f);
                npc?.ShowWorldSpaceDialogue("DEA! Freeze! You just tried to hire a federal agent!", 8f);
                try
                {
                    if (Player.Local != null && Player.Local.CrimeData != null)
                        Player.Local.CrimeData.SetPursuitLevel(PlayerCrimeData.EPursuitLevel.Arresting);
                }
                catch { }
                GangNotifications.Push("UNDERCOVER COP!", post.Handle + " was DEA! Units moving in!", NotificationKind.Bad);
                return;
            }

            if (!GameBridge.TryChangePlayerCash(-100f))
            {
                if (player.Cash < 100f)
                {
                    GangNotifications.Push("Cannot Hire", "Need $100 in wallet or gang cash.", NotificationKind.Warn);
                    return;
                }
                player.Cash -= 100f;
            }

            player.Members++;
            if (post.ApplicantRole == "Dealer") player.Dealers++;
            else if (post.ApplicantRole == "Enforcer") player.Enforcers++;
            else player.Lookouts++;

            player.Crew.Add(new CrewMemberState { Name = post.ApplicantName, Role = post.ApplicantRole, Loyalty = 85f, DailyCut = 25f });
            if (npc != null)
            {
                _crewNpcs.Add((npc, post.ApplicantRole));
                GameBridge.TintNpcToGang(npc, player.ColorHex);
                npc.ShowWorldSpaceDialogue("Locked in! Ready to work.", 6f);
            }
            GangNotifications.Push("Hired from DarkChirp", post.ApplicantName + " joined as " + post.ApplicantRole + ".", NotificationKind.Good);
        }

        public static bool SchedulePoliceBribeMeet()
        {
            if (Player.Local == null) return false;
            Vector3 pPos = Player.Local.transform.position;
            NPC cop = FindNearestAvailableNpc(pPos, 20f, 95f);
            if (cop == null) return false;

            _bribeCopNpc = cop;
            Vector3 meetPos = pPos + Player.Local.transform.right * 22f + Player.Local.transform.forward * 8f;
            if (cop.Movement != null)
            {
                cop.Movement.Warp(meetPos);
                cop.Movement.FacePoint(pPos, 0.5f);
            }
            cop.ShowWorldSpaceDialogue("Meet me over here. Keep it quiet.", 10f);
            GameBridge.TrySendNpcSms(cop, "Meet me nearby with $150+ cash if you want those files buried.");
            return true;
        }

        private static void ResolvePoliceBribe(float cost, float heatDrop, double stingChance)
        {
            DialogueOpen = false;
            var player = GangManager.GetPlayerGang();
            if (player == null) { _bribeCopNpc = null; return; }

            if (!GameBridge.TryChangePlayerCash(-cost))
            {
                if (player.Cash < cost)
                {
                    GangNotifications.Push("Bribe Failed", "Need $" + cost.ToString("0") + " in wallet or gang cash.", NotificationKind.Warn);
                    _bribeCopNpc = null;
                    return;
                }
                player.Cash -= cost;
            }

            // Low chance it's an undercover DEA sting and you get busted!
            if (_rng.NextDouble() < stingChance)
            {
                float seized = player.Cash * 0.15f;
                player.Cash = Math.Max(0f, player.Cash - seized);
                GangManager.AddHeat(player, 35f);

                _bribeCopNpc?.ShowWorldSpaceDialogue("DEA! Hands up — you're under arrest for bribery & distribution!", 8f);
                try
                {
                    if (Player.Local != null && Player.Local.CrimeData != null)
                        Player.Local.CrimeData.SetPursuitLevel(PlayerCrimeData.EPursuitLevel.Arresting);
                }
                catch { }
                GangNotifications.Push(
                    "DEA UNDERCOVER STING!",
                    "It was a federal setup! DEA seized $" + seized.ToString("0") + " and units are closing in!",
                    NotificationKind.Bad);
            }
            else
            {
                player.Heat = Math.Max(0f, player.Heat - heatDrop);
                _bribeCopNpc?.ShowWorldSpaceDialogue("Pleasure doing business. Stay off the radar.", 6f);
                GangNotifications.Push("Bribe Paid", "Police Heat dropped to " + player.Heat.ToString("0") + "/100.", NotificationKind.Good);
            }

            _bribeCopNpc = null;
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
            DialogueText = "\"Hold up homie, you walking on " + rival.Name + " turf. Drop $50 street tax or we got a problem right now.\"";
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

        public static void StartSpotCapture(SpotState spot, GangState defender)
        {
            if (Player.Local == null || spot == null) return;
            _captureSpot = spot;
            _captureDefender = defender;
            _captureCenter = Player.Local.transform.position;
            _captureElapsed = 0f;
            SpawnHostileEncounter(3, defender != null ? defender.ColorHex : null);
            GangNotifications.Push("Turf War Started!", "Hold the block for 30s while fighting off rivals!", NotificationKind.Warn);
        }

        public static void SpawnHostileEncounter(int count = 2, string rivalColorHex = null)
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
                        {
                            goon.AttackEntity(Player.Local.Cast<Il2CppScheduleOne.Combat.ICombatTargetable>());
                        }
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
                var deal = BackdoorSystem.AttemptDeal(player, rival, _activeContactValue, GangManager.Config, _rng);
                if (deal.Success)
                {
                    GameBridge.TryChangePlayerCash(_activeContactValue);
                    GangNotifications.Push("Backdoor Deal", "Closed $" + _activeContactValue.ToString("0") + " deal with " + _activeContactName + ".", NotificationKind.Good);
                }
                else
                {
                    var exp = BackdoorSystem.ApplyExposure(player, rival, deal.ExposedBy, GangManager.Data, _rng);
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
