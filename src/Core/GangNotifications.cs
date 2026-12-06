using System;
using System.Collections.Generic;

namespace GangMod.Core
{
    public enum NotificationKind
    {
        Info,
        Good,
        Warn,
        Bad
    }

    public sealed class GangNotification
    {
        public string Title;
        public string Message;
        public NotificationKind Kind;
        public DateTime CreatedAt;
        public float ExpiresAtRealtime;
    }

    /// <summary>
    /// Central event feed and on-screen toast queue for gang events.
    /// Keeps the last 50 events for the Gang Board log and surfaces recent ones as toasts.
    /// </summary>
    public static class GangNotifications
    {
        private const int MaxHistory = 50;
        private const float ToastDurationSeconds = 6f;

        private static readonly List<GangNotification> _history = new List<GangNotification>();
        private static readonly List<GangNotification> _toasts = new List<GangNotification>();

        public static Action<string, string> OnPushed;
        public static IReadOnlyList<GangNotification> History => _history.AsReadOnly();

        public static void Push(string title, string message, NotificationKind kind = NotificationKind.Info, float currentRealtime = -1f)
        {
            try { OnPushed?.Invoke(title ?? "Gang Update", message ?? ""); } catch { }
            var item = new GangNotification
            {
                Title = title ?? "Gang Update",
                Message = message ?? "",
                Kind = kind,
                CreatedAt = DateTime.Now,
                ExpiresAtRealtime = currentRealtime >= 0f ? currentRealtime + ToastDurationSeconds : -1f
            };

            _history.Insert(0, item);
            if (_history.Count > MaxHistory)
                _history.RemoveAt(_history.Count - 1);

            _toasts.Add(item);
            if (_toasts.Count > 4)
                _toasts.RemoveAt(0);
        }

        public static List<GangNotification> GetActiveToasts(float currentRealtime)
        {
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                if (_toasts[i].ExpiresAtRealtime < 0f)
                    _toasts[i].ExpiresAtRealtime = currentRealtime + ToastDurationSeconds;
                else if (currentRealtime >= _toasts[i].ExpiresAtRealtime)
                    _toasts.RemoveAt(i);
            }
            return new List<GangNotification>(_toasts);
        }

        public static void Clear()
        {
            _history.Clear();
            _toasts.Clear();
        }
    }
}
