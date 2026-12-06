using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using MelonLoader;

namespace GangMod.Core
{
    /// <summary>
    /// Checks the GitHub repository's version.json in the background at startup
    /// and notifies the player in-game if a newer GangMod release is available.
    /// </summary>
    public static class AutoUpdater
    {
        public const string VersionJsonUrl =
            "https://raw.githubusercontent.com/Jordan123456789097654/ScheduleI-GangMod/main/version.json";

        private static string _pendingTitle;
        private static string _pendingMessage;

        public static void CheckForUpdateAsync(string currentVersion)
        {
            Task.Run(async () =>
            {
                try
                {
                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("ScheduleI-GangMod/" + currentVersion);
                    string json = await http.GetStringAsync(VersionJsonUrl);

                    using var doc = JsonDocument.Parse(json);
                    if (!doc.RootElement.TryGetProperty("version", out var verProp)) return;
                    string remoteStr = verProp.GetString();

                    if (Version.TryParse(remoteStr, out var remote) &&
                        Version.TryParse(currentVersion, out var current) &&
                        remote > current)
                    {
                        string changelog = doc.RootElement.TryGetProperty("changelog", out var cl) ? cl.GetString() : null;
                        MelonLogger.Msg("[AutoUpdater] New version available: v" + remoteStr + " (current: v" + currentVersion + "). Relaunch via Desktop shortcut to update.");
                        _pendingTitle = "Update Available (v" + remoteStr + ")";
                        _pendingMessage = string.IsNullOrEmpty(changelog) ? "Relaunch via Desktop shortcut to auto-update." : changelog;
                    }
                }
                catch
                {
                    // Silent if offline or repo/version.json is not reachable yet
                }
            });
        }

        public static void FlushMainThreadNotifications()
        {
            if (_pendingTitle != null)
            {
                string t = _pendingTitle;
                string m = _pendingMessage;
                _pendingTitle = null;
                _pendingMessage = null;
                GangNotifications.Push(t, m, NotificationKind.Info);
            }
        }
    }
}
