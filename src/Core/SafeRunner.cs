using System;
using System.IO;

namespace GangMod.Core
{
    // Wraps mod code so an exception in the gang mod is logged and skipped,
    // instead of crashing the game. Every Harmony patch and entry point should
    // run its body through SafeRunner.Run.
    public static class SafeRunner
    {
        public static string CrashFolder = "GangMod_CrashDumps";
        private static int _errorCount;
        private static bool _disabled;

        // True after too many errors in one session: the mod stops running gang logic
        // but the game keeps going. Set MaxErrorsBeforeDisable to 0 to never disable.
        public static int MaxErrorsBeforeDisable = 50;
        public static bool Disabled => _disabled;

        public static void Run(string where, Action action)
        {
            if (_disabled) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Handle(where, ex);
            }
        }

        public static T Run<T>(string where, Func<T> func, T fallback)
        {
            if (_disabled) return fallback;
            try
            {
                return func();
            }
            catch (Exception ex)
            {
                Handle(where, ex);
                return fallback;
            }
        }

        private static void Handle(string where, Exception ex)
        {
            _errorCount++;
            CrashDump.Write(where, ex);
            if (MaxErrorsBeforeDisable > 0 && _errorCount >= MaxErrorsBeforeDisable)
            {
                _disabled = true;
                CrashDump.Write("SafeRunner", new InvalidOperationException(
                    "Gang mod disabled after " + _errorCount + " errors. The game keeps running."));
            }
        }
    }
}
