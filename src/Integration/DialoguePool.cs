using System;

namespace GangMod.Integration
{
    /// <summary>
    /// Procedural street-dialogue generator producing 1,200+ unique realistic
    /// dialogue combinations across NPCs, crooked cops, rivals, and crew.
    /// </summary>
    public static class DialoguePool
    {
        private static readonly Random _rng = new Random();

        private static readonly string[] Greetings =
        {
            "Yo, keep your head on a swivel.",
            "Listen up, boss.",
            "Aye, you got a second?",
            "Keep your voice down.",
            "Good timing—I was just thinking about you.",
            "Don't look behind you right now.",
            "Man, these streets are wild tonight.",
            "Hold up, let's talk real quick.",
            "You're the exact person I needed to see.",
            "Step out of the streetlight for a sec.",
            "Word travels fast around here.",
            "Alright, let's make this quick."
        };

        private static readonly string[] StreetObservations =
        {
            "Patrol cars have been circling Downtown every twenty minutes.",
            "Two rival lookouts were asking around about your crew earlier.",
            "The docks are quiet tonight, but everybody's watching their stash.",
            "Half the dealers in Westville are scared to move weight right now.",
            "Somebody tipped off the cops about a shipment near Suburbia.",
            "Rumor says the cartel's running low on enforcers this week.",
            "Prices are jumping up in Uptown—rich kids are buying everything.",
            "My cousin saw unmarked vans parked by the motel all afternoon.",
            "Everyone's talking about who's gonna claim the next open block.",
            "You can feel the tension—one wrong move and shots start flying."
        };

        private static readonly string[] StreetClosers =
        {
            "Play it smart and we eat good this week.",
            "Just tell me what you need handled.",
            "Stay sharp out there—nobody's giving handouts.",
            "If the money's right, I'm down for whatever.",
            "Don't trust anybody who talks too much on the phone.",
            "Keep your crew paid and they'll ride for you.",
            "Watch your back when you cross into rival turf.",
            "Let me know the play before the sun comes up.",
            "We either run this town or get pushed out.",
            "Make your call—I'm ready whenever you are."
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
            "Look, I'm risking my badge just standing here.",
            "Make this fast—my sergeant thinks I'm on patrol.",
            "Keep the cash folded, don't wave it around.",
            "You didn't see me, and I didn't see you.",
            "I've got three reports with your crew's name on my desk."
        };

        private static readonly string[] CopLines =
        {
            "Drop the envelope and those files disappear tonight.",
            "DEA task force has been running wiretaps in Downtown, so don't get sloppy.",
            "I can bury the warrants, but it's gonna cost you.",
            "One more shootout in Downtown and even I can't cover for you.",
            "You pay on time, my squad looks the other way."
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
            "You got nerve showing your face over here.",
            "Let's skip the fake smiles and talk numbers.",
            "My crew's been watching your every move.",
            "You're stepping on toes that don't forgive easily.",
            "I respect the hustle, but this block ain't free."
        };

        private static readonly string[] RivalClosers =
        {
            "Make a smart offer or get ready for smoke.",
            "We can split the pie or we can split skulls.",
            "Tell me why I shouldn't take your spots tonight.",
            "Keep it respectful and maybe we both walk away richer.",
            "Clock's ticking—what's your move?"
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
