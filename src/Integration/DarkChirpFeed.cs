using System;
using System.Collections.Generic;
using GangMod.Core;
using GangMod.Systems;

namespace GangMod.Integration
{
    public sealed class DarkChirpPost
    {
        public string Handle;
        public string Text;
        public string TimeLabel;
        public bool IsApplicant;
        public string ApplicantRole;
        public string ApplicantName;
        public bool IsUndercoverCop;
        public bool Handled;
    }

    /// <summary>
    /// "DarkChirp" — Black-market social feed where gangs post hiring ads,
    /// turf callouts, and meet applicants in person (with a slim undercover DEA chance).
    /// </summary>
    public static class DarkChirpFeed
    {
        private static readonly List<DarkChirpPost> _posts = new List<DarkChirpPost>();
        private static readonly Random _rng = new Random();

        private static readonly string[] ApplicantHandles =
        {
            "@WestvilleRunner", "@DocksGhost", "@MidnightPlug", "@AlleyCat99",
            "@NorthtownKid", "@SuburbiaPlug", "@QuietShooter", "@CornerKing"
        };

        private static readonly string[] ApplicantNames =
        {
            "Marcus", "Trey", "Dante", "Rico", "Vince", "Kev", "Malik", "Javi"
        };

        private static readonly string[] ApplicantReplies =
        {
            "Yo I'm down to run {0}. Steady $25/day sounds good. Drop a pin.",
            "Been looking for a real crew. Put me on {0} and I won't disappoint.",
            "I know every alley in town. Let's link up so I can start as {0}.",
            "Say less, I'm ready to work {0} tonight. Tell me where to meet."
        };

        public static IReadOnlyList<DarkChirpPost> Posts
        {
            get
            {
                if (_posts.Count == 0) SeedInitialChatter();
                return _posts.AsReadOnly();
            }
        }

        public static void SeedInitialChatter()
        {
            _posts.Clear();
            _posts.Add(new DarkChirpPost
            {
                Handle = "@StreetWire",
                Text = "DEA task force running unmarked cars near Downtown tonight. Stay sharp.",
                TimeLabel = "12m ago"
            });
            _posts.Add(new DarkChirpPost
            {
                Handle = "@NightPlug",
                Text = "Uptown buyers paying top dollar right now. Looking for reliable runners.",
                TimeLabel = "28m ago"
            });
            foreach (var g in GangManager.AllGangs())
            {
                if (g.IsPlayerGang) continue;
                _posts.Add(new DarkChirpPost
                {
                    Handle = "@" + g.Name.Replace(" ", ""),
                    Text = "Our blocks stay locked. Step on our turf and find out.",
                    TimeLabel = "1h ago"
                });
            }
        }

        public static void PostHiringAd(GangState player, string role)
        {
            if (player == null) return;
            if (_posts.Count == 0) SeedInitialChatter();

            string handle = "@" + player.Name.Replace(" ", "");
            _posts.Insert(0, new DarkChirpPost
            {
                Handle = handle,
                Text = (player.Emblem ?? "[CREW]") + " Hiring solid " + role + "s. $100 signing cut + $25/day. Reply to link up.",
                TimeLabel = "Just now"
            });

            // 1-2 applicants reply; 8% slim chance an applicant is an undercover DEA agent
            int count = _rng.Next(1, 3);
            for (int i = 0; i < count; i++)
            {
                string aHandle = ApplicantHandles[_rng.Next(ApplicantHandles.Length)];
                string aName = ApplicantNames[_rng.Next(ApplicantNames.Length)];
                string reply = string.Format(ApplicantReplies[_rng.Next(ApplicantReplies.Length)], role);
                bool isCop = _rng.NextDouble() < 0.08; // 8% slim undercover cop chance

                _posts.Insert(0, new DarkChirpPost
                {
                    Handle = aHandle,
                    Text = reply,
                    TimeLabel = "Just now",
                    IsApplicant = true,
                    ApplicantRole = role,
                    ApplicantName = aName,
                    IsUndercoverCop = isCop
                });
            }
        }

        public static void PostTurfFlex(GangState player)
        {
            if (player == null) return;
            if (_posts.Count == 0) SeedInitialChatter();

            _posts.Insert(0, new DarkChirpPost
            {
                Handle = "@" + player.Name.Replace(" ", ""),
                Text = (player.Emblem ?? "[CREW]") + " Holding " + player.SpotIds.Count + " spots across town. Everybody else just paying rent.",
                TimeLabel = "Just now"
            });
            player.Reputation = Math.Min(100f, player.Reputation + 1f);
        }
    }
}
