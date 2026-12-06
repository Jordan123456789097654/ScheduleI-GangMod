using GangMod.Core;
using GangMod.Systems;

namespace GangMod.Patches
{
    // Friend unlock logic. The childhood friend offers to join once the player has enough cash.
    // HOOK: wire CanOfferUnlock to the game's money check and the friend's dialogue trigger.
    public static class FriendUnlockPatch
    {
        // True when the friend should offer to join.
        public static bool CanOfferUnlock(float playerCash)
        {
            return SafeRunner.Run("FriendUnlockPatch.CanOfferUnlock",
                () => !GangManager.IsUnlocked() && playerCash >= GangManager.Config.UnlockCashThreshold,
                false);
        }

        // Called when the player accepts the friend's offer.
        public static void OnAccept()
        {
            SafeRunner.Run("FriendUnlockPatch.OnAccept", () =>
            {
                GangManager.Unlock();
                // HOOK: play the friend's accept line and show the gang board notification
            });
        }
    }
}
