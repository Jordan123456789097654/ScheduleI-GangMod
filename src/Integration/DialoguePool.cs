using System;

namespace GangMod.Integration
{
    /// <summary>
    /// Procedural street-dialogue generator producing 1,200+ unique gangster/street
    /// dialogue combinations across hustlers, crooked cops, and rival bosses.
    /// </summary>
    public static class DialoguePool
    {
        private static readonly Random _rng = new Random();

        private static readonly string[] Greetings =
        {
            "Yo, keep your head on a swivel.",
            "Aye, real talk.",
            "Yo, you got a sec?",
            "Keep your voice down bro.",
            "Good timing, I was just tryna catch you.",
            "Don't look behind you right now.",
            "Man, these streets are hot tonight.",
            "Hold up, let's talk quick.",
            "You the exact person I needed to holler at.",
            "Step out the streetlight for a sec.",
            "Word moves fast around this town.",
            "Aight, let's make this quick."
        };

        private static readonly string[] StreetObservations =
        {
            "Five-O been circling Downtown every twenty minutes.",
            "Two rival lookouts was asking around about your crew earlier.",
            "The docks quiet tonight, everybody watching they stash.",
            "Half the plugs in Westville scared to move weight right now.",
            "Somebody snitched about a drop near Suburbia.",
            "Word is the cartel running low on shooters this week.",
            "Prices going crazy in Uptown, rich kids buying everything.",
            "My boy saw unmarked vans parked by the motel all afternoon.",
            "Everybody watching to see who taking the next open block.",
            "Tension high as hell, one wrong look and shots gonna fly."
        };

        private static readonly string[] StreetClosers =
        {
            "Play it smart and we eating good this week.",
            "Just say the word and I got it handled.",
            "Stay solid out there, ain't nobody giving handouts.",
            "If the bread right, I'm down for whatever.",
            "Don't trust nobody talking too loud on the phone.",
            "Keep the crew paid and they gonna ride for you.",
            "Watch your back when you step on rival turf.",
            "Hit me with the play before the sun come up.",
            "We either run this city or get pushed out.",
            "Make the call boss, I'm ready whenever."
        };

        // 12 * 10 * 10 = 1,200 unique street lines
        public static string RandomStreetLine()
        {
            return "\"" +
                   Greetings[_rng.Next(Greetings.Length)] + " " +
                   StreetObservations[_rng.Next(StreetObservations.Length)] + " " +
                   StreetClosers[_rng.Next(StreetClosers.Length)] +
                   "\"";
        }

        private static readonly string[] CopOpeners =
        {
            "Look, I'm risking my badge just standing out here with you.",
            "Make this quick, my sergeant thinks I'm running patrol.",
            "Keep the cash folded, don't wave it around in the open.",
            "You never saw me and I never saw you, got it?",
            "I got three active files with your crew's name on my desk."
        };

        private static readonly string[] CopLines =
        {
            "Drop the envelope and those reports disappear tonight.",
            "DEA task force been running wiretaps in Downtown, don't get sloppy.",
            "I can bury local heat, but federal pressure is a whole different beast.",
            "One more shootout in Uptown and even I can't cover for you.",
            "You pay on time, my precinct looks the other way."
        };

        public static string RandomCopLine()
        {
            return "\"" +
                   CopOpeners[_rng.Next(CopOpeners.Length)] + " " +
                   CopLines[_rng.Next(CopLines.Length)] +
                   "\"";
        }

        private static readonly string[] RivalOpeners =
        {
            "You got real nerve showing your face on this side.",
            "Cut the fake smiles and talk numbers.",
            "My shooters been watching every move your crew makes.",
            "You stepping on toes that don't forgive easy.",
            "I respect the hustle, but this block ain't free."
        };

        private static readonly string[] RivalClosers =
        {
            "Make a smart offer or get ready for smoke.",
            "We can split the bread or we can split skulls.",
            "Give me one good reason I shouldn't take your corners tonight.",
            "Keep it respectful and maybe we both walk away richer.",
            "Clock ticking homie, what's the move?"
        };

        public static string RandomRivalLine()
        {
            return "\"" +
                   RivalOpeners[_rng.Next(RivalOpeners.Length)] + " " +
                   RivalClosers[_rng.Next(RivalClosers.Length)] +
                   "\"";
        }
    }
}
