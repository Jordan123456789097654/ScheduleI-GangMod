using System;
using System.IO;

namespace GangMod.Core
{
    // Writes one text file per error into the crash folder, next to the game executable
    // (or the working directory if that is unknown). Each dump includes the location,
    // exception type and message, full stack trace, and a snapshot of gang state if available.
    public static class CrashDump
    {
        public static string FolderPath = "GangMod_CrashDumps";
        public static Func<string> StateSnapshot;   // set by Plugin to describe current gang state
        private static int _counter;

        public static void Write(string where, Exception ex)
        {
            // Never let the crash logger itself throw.
            try
            {
                Directory.CreateDirectory(FolderPath);
                _counter++;
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string file = Path.Combine(FolderPath,
                    "gangmod-crash-" + stamp + "-" + _counter.ToString("000") + ".txt");

                string state = "(no snapshot)";
                try { if (StateSnapshot != null) state = StateSnapshot(); } catch (Exception snapEx) { state = "snapshot failed: " + snapEx.Message; }

                string text =
                    "Schedule I Gang Mod error dump" + Environment.NewLine +
                    "Time: " + DateTime.Now.ToString("u") + Environment.NewLine +
                    "Where: " + where + Environment.NewLine +
                    "Type: " + (ex == null ? "none" : ex.GetType().FullName) + Environment.NewLine +
                    "Message: " + (ex == null ? "" : ex.Message) + Environment.NewLine +
                    Environment.NewLine +
                    "Stack trace:" + Environment.NewLine +
                    (ex == null ? "" : ex.ToString()) + Environment.NewLine +
                    Environment.NewLine +
                    "Gang state:" + Environment.NewLine +
                    state + Environment.NewLine;

                File.WriteAllText(file, text);
            }
            catch
            {
                // Swallow: failing to write a dump must not crash the game.
            }
        }
    }
}
