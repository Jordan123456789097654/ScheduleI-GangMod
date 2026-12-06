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
        public string Category; // "Hiring", "Rival", "Intel", "Player"
        public string TimeLabel;
        public int Likes;
        public bool LikedByMe;
        public bool IsApplicant;
        public string ApplicantRole;
        public string ApplicantName;
        public bool IsUndercoverCop;
        public bool Handled;
    }

    /// <summary>
    /// "DarkChirp" — Advanced black-market social feed with 100+ procedural handles,
    /// names, and replies, post filters, likes, rival clapbacks, and undercover DEA risk.
    /// </summary>
    public static class DarkChirpFeed
    {
        private static readonly List<DarkChirpPost> _posts = new List<DarkChirpPost>();
        private static readonly Random _rng = new Random();

        // 12 * 12 = 144 unique handles
        private static readonly string[] HandlePrefixes =
        {
            "Westville", "Docks", "Midnight", "Alley", "Northtown", "Suburbia",
            "Uptown", "Downtown", "Shadow", "Iron", "Ghost", "Street"
        };
        private static readonly string[] HandleSuffixes =
        {
            "Runner", "Plug", "Ghost", "Shooter", "King", "Hustler",
            "Watch", "Scout", "Connect", "Phantom", "Drifter", "99"
        };

        // 10 * 10 = 100+ unique first/street names
        private static readonly string[] FirstNames =
        {
            "Marcus", "Trey", "Dante", "Rico", "Vince", "Kev", "Malik", "Javi", "Andre", "Devon",
            "Ty", "Carlos", "Dre", "Nico", "Shawn", "Tariq", "Lamar", "Cruz", "Darius", "Gabe"
        };
        private static readonly string[] LastAliases =
        {
            "Jr", "B", "K", "V", "Slick", "Slim", "Ace", "TwoTime", "Stacks", "Lowkey"
        };

        // 10 * 10 = 100 unique reply combinations
        private static readonly string[] ReplyStarts =
        {
            "Yo I'm down to run {0}.",
            "Been looking for a solid crew to work {0}.",
            "Say less, put me on {0} tonight.",
            "I know every alley across town and can handle {0}.",
            "Steady $25/day for {0}? Count me in.",
            "Tired of running solo, I'm ready for {0}.",
            "My old plug got locked up so I need {0} work.",
            "I got my own wheels and I'm ready for {0}.",
            "You pay on time and I'll lock down {0} for you.",
            "Heard your crew actually holds turf. I want {0}."
        };
        private static readonly string[] ReplyEnds =
        {
            "Drop a pin and I'll pull up.",
            "Tell me where to meet across town.",
            "I'm posted up already, send the location.",
            "Got the $100 cut ready? Let's link.",
            "DM me the spot and I'm on the way.",
            "Don't flake, I'm ready right now.",
            "Just say when and where boss.",
            "I'll wait near the corner till you pull up.",
            "Let's talk face to face and lock it in.",
            "Send the waypoint, I'm moving."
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
                Category = "Intel",
                Text = "DEA task force running unmarked vans near Downtown tonight. Keep eyes open.",
                TimeLabel = "8m ago",
                Likes = 14
            });
            _posts.Add(new DarkChirpPost
            {
                Handle = "@UptownConnect",
                Category = "Intel",
                Text = "Rich buyers in Uptown paying crazy margins this week. Stay off rival corners.",
                TimeLabel = "22m ago",
                Likes = 9
            });
            foreach (var g in GangManager.AllGangs())
            {
                if (g.IsPlayerGang) continue;
                _posts.Add(new DarkChirpPost
                {
                    Handle = "@" + g.Name.Replace(" ", ""),
                    Category = "Rival",
                    Text = "Our blocks stay locked. Step on our turf and find out.",
                    TimeLabel = "45m ago",
                    Likes = _rng.Next(3, 18)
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
                Category = "Hiring",
                Text = (player.Emblem ?? "[CROWN]") + " Hiring solid " + role + "s. $100 signing cut + $25/day. Pull up.",
                TimeLabel = "Just now",
                Likes = _rng.Next(1, 5)
            });

            int count = _rng.Next(2, 4);
            for (int i = 0; i < count; i++)
            {
                string aHandle = "@" + HandlePrefixes[_rng.Next(HandlePrefixes.Length)] +
                                 HandleSuffixes[_rng.Next(HandleSuffixes.Length)] + _rng.Next(10, 99);
                string aName = FirstNames[_rng.Next(FirstNames.Length)] + " \"" +
                               LastAliases[_rng.Next(LastAliases.Length)] + "\"";
                string reply = string.Format(ReplyStarts[_rng.Next(ReplyStarts.Length)], role) + " " +
                               ReplyEnds[_rng.Next(ReplyEnds.Length)];
                bool isCop = _rng.NextDouble() < 0.08;

                _posts.Insert(0, new DarkChirpPost
                {
                    Handle = aHandle,
                    Category = "Hiring",
                    Text = reply,
                    TimeLabel = "Just now",
                    Likes = _rng.Next(0, 3),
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
                Category = "Player",
                Text = (player.Emblem ?? "[CROWN]") + " Holding " + player.SpotIds.Count + " spots across town. Everybody else just paying rent.",
                TimeLabel = "Just now",
                Likes = _rng.Next(4, 15)
            });
            player.Reputation = Math.Min(100f, player.Reputation + 1f);
        }

        public static void PostRivalCallout(GangState player)
        {
            if (player == null) return;
            if (_posts.Count == 0) SeedInitialChatter();

            _posts.Insert(0, new DarkChirpPost
            {
                Handle = "@" + player.Name.Replace(" ", ""),
                Category = "Player",
                Text = "To every rival crew in town: stay off our blocks or come see us.",
                TimeLabel = "Just now",
                Likes = _rng.Next(6, 20)
            });

            foreach (var g in GangManager.AllGangs())
            {
                if (g.IsPlayerGang) continue;
                _posts.Insert(0, new DarkChirpPost
                {
                    Handle = "@" + g.Name.Replace(" ", ""),
                    Category = "Rival",
                    Text = "Keep talking on DarkChirp. We'll see how tough you are when we pull up.",
                    TimeLabel = "Just now",
                    Likes = _rng.Next(2, 12)
                });
                break;
            }
        }
    }
}
