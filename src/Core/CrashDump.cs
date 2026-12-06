using System;
using System.IO;
using System.Reflection;
using System.Text;

namespace GangMod.Core
{
    /// <summary>
    /// Writes human-readable crash diagnostics into GangMod_CrashDumps/ without crashing the game.
    /// Produces both a timestamped report and a "latest-crash.txt" for easy sharing.
    /// </summary>
    public static class CrashDump
    {
        public static string FolderPath = "GangMod_CrashDumps";
        public static Func<string> StateSnapshot;
        private static int _counter;

        public static void Write(string where, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                _counter++;
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string file = Path.Combine(FolderPath,
                    "gangmod-crash-" + stamp + "-" + _counter.ToString("000") + ".txt");
                string latestFile = Path.Combine(FolderPath, "latest-crash.txt");

                string report = BuildReport(where, ex);
                File.WriteAllText(file, report, Encoding.UTF8);
                File.WriteAllText(latestFile, report, Encoding.UTF8);
            }
            catch
            {
                // Never let crash logging itself throw.
            }
        }

        private static string BuildReport(string where, Exception ex)
        {
            var sb = new StringBuilder();
            sb.AppendLine("======================================================================");
            sb.AppendLine("   SCHEDULE I GANG MOD — DIAGNOSTIC ERROR REPORT");
            sb.AppendLine("======================================================================");
            sb.AppendLine("Time       : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
            sb.AppendLine("Location   : " + (where ?? "(unknown)"));
            sb.AppendLine("Mod Version: " + GetModVersion());
            sb.AppendLine("OS / CLR   : " + Environment.OSVersion + " | .NET " + Environment.Version);
            sb.AppendLine();

            if (ex != null)
            {
                sb.AppendLine("WHAT HAPPENED (PLAIN ENGLISH)");
                sb.AppendLine("----------------------------------------------------------------------");
                sb.AppendLine(ExplainException(ex));
                sb.AppendLine();

                sb.AppendLine("EXCEPTION DETAILS");
                sb.AppendLine("----------------------------------------------------------------------");
                Exception cur = ex;
                int depth = 0;
                while (cur != null && depth < 5)
                {
                    string prefix = depth == 0 ? "Exception" : "Inner[" + depth + "]";
                    sb.AppendLine(prefix + " Type   : " + cur.GetType().FullName);
                    sb.AppendLine(prefix + " Message: " + cur.Message);
                    sb.AppendLine(prefix + " Stack  :");
                    sb.AppendLine(string.IsNullOrWhiteSpace(cur.StackTrace) ? "  (no stack trace)" : cur.StackTrace);
                    sb.AppendLine();
                    cur = cur.InnerException;
                    depth++;
                }
            }

            sb.AppendLine("GANG STATE SNAPSHOT");
            sb.AppendLine("----------------------------------------------------------------------");
            try
            {
                sb.AppendLine(StateSnapshot != null ? StateSnapshot() : "(no snapshot provider)");
            }
            catch (Exception snapEx)
            {
                sb.AppendLine("(snapshot failed: " + snapEx.Message + ")");
            }
            sb.AppendLine();

            sb.AppendLine("RECENT MOD EVENTS (LATEST 8)");
            sb.AppendLine("----------------------------------------------------------------------");
            try
            {
                var history = GangNotifications.History;
                if (history.Count == 0)
                {
                    sb.AppendLine("  (no recent events)");
                }
                else
                {
                    int limit = Math.Min(8, history.Count);
                    for (int i = 0; i < limit; i++)
                    {
                        var h = history[i];
                        sb.AppendLine("  [" + h.CreatedAt.ToString("HH:mm:ss") + "] " + h.Title + " — " + h.Message);
                    }
                }
            }
            catch
            {
                sb.AppendLine("  (unavailable)");
            }

            sb.AppendLine("======================================================================");
            return sb.ToString();
        }

        private static string ExplainException(Exception ex)
        {
            string typeName = ex.GetType().Name;
            string msg = ex.Message ?? "";

            if (msg.IndexOf("Method unstripping failed", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Unity's IL2CPP build stripped a method that the mod tried to call. Update GangMod to the latest version.";
            if (ex is NullReferenceException)
                return "A game object or manager wasn't ready yet (for example, accessed while loading or in the main menu).";
            if (ex is UnauthorizedAccessException || ex is IOException)
                return "Could not read or write a mod file (check file permissions or whether another process locked the file).";
            if (typeName.IndexOf("Json", StringComparison.OrdinalIgnoreCase) >= 0)
                return "A save file or gangmod.json config had invalid JSON formatting.";
            return "Unexpected error (" + typeName + "): " + msg;
        }

        private static string GetModVersion()
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.1.0";
            }
            catch
            {
                return "0.1.0";
            }
        }
    }
}
