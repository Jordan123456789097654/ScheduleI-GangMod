using System;
using GangMod.Core;
using HarmonyLib;
using Il2CppScheduleOne.Persistence;

namespace GangMod.Patches
{
    /// <summary>
    /// Hooks Schedule I's SaveManager.Save() so gang data is persisted alongside the game save.
    /// </summary>
    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.Save), new Type[0])]
    public static class SaveManagerHook
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            SafeRunner.Run("SaveManagerHook.Postfix", () =>
            {
                string saveId = Plugin.CurrentSaveId;
                if (!string.IsNullOrEmpty(saveId))
                {
                    SaveLoadPatch.SaveFor(saveId);
                }
            });
        }
    }
}
