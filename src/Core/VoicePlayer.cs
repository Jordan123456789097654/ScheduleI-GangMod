using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace GangMod.Core
{
    /// <summary>
    /// Plays optional .wav voice/alert clips from Mods/GangMod/voice/&lt;cue&gt;.wav
    /// using Windows winmm.dll PlaySound (no extra assemblies or stripped Unity APIs).
    /// </summary>
    public static class VoicePlayer
    {
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_FILENAME = 0x00020000;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

        public static void PlayCue(string cueName)
        {
            if (string.IsNullOrWhiteSpace(cueName)) return;
            Task.Run(() =>
            {
                try
                {
                    string[] candidates =
                    {
                        Path.Combine("Mods", "GangMod", "voice", cueName + ".wav"),
                        Path.Combine("GangMod", "voice", cueName + ".wav"),
                        Path.Combine("voice", cueName + ".wav")
                    };

                    foreach (string path in candidates)
                    {
                        if (File.Exists(path))
                        {
                            PlaySound(Path.GetFullPath(path), IntPtr.Zero, SND_FILENAME | SND_ASYNC);
                            return;
                        }
                    }
                }
                catch
                {
                    // Never fail gameplay if audio device or clip is unavailable
                }
            });
        }
    }
}
