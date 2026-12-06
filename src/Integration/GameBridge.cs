using System;
using GangMod.Core;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone.Map;

namespace GangMod.Integration
{
    /// <summary>
    /// Safe bridge between GangMod systems and Schedule I's runtime singletons
    /// (MoneyManager, PlayerInventory, MapApp, CartelActivities).
    /// </summary>
    public static class GameBridge
    {
        public static bool IsPhoneMapOpen()
        {
            try
            {
                return MapApp.Instance != null && MapApp.Instance.isOpen;
            }
            catch
            {
                return false;
            }
        }

        public static float GetPlayerCash()
        {
            try
            {
                return MoneyManager.Instance != null ? MoneyManager.Instance.cashBalance : 0f;
            }
            catch
            {
                return 0f;
            }
        }

        public static bool TryChangePlayerCash(float delta)
        {
            try
            {
                if (MoneyManager.Instance == null) return false;
                if (delta < 0f && MoneyManager.Instance.cashBalance < -delta) return false;
                MoneyManager.Instance.ChangeCashBalance(delta, true, true);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static int GetInventoryItemCount()
        {
            try
            {
                if (PlayerInventory.Instance == null) return 0;
                int total = 0;
                var slots = PlayerInventory.Instance.hotbarSlots;
                if (slots == null) return 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    var slot = slots[i];
                    if (slot != null && slot.ItemInstance != null)
                        total += slot.Quantity;
                }
                return total;
            }
            catch
            {
                return 0;
            }
        }

        public static bool TryConsumeOneHotbarItem()
        {
            try
            {
                if (PlayerInventory.Instance == null) return false;
                var slots = PlayerInventory.Instance.hotbarSlots;
                if (slots == null) return false;
                for (int i = 0; i < slots.Count; i++)
                {
                    var slot = slots[i];
                    if (slot != null && slot.ItemInstance != null && slot.Quantity > 0)
                    {
                        slot.ChangeQuantity(-1, false);
                        return true;
                    }
                }
            }
            catch
            {
                // Fall back silently if slot API differs
            }
            return false;
        }

        public static bool TryTriggerLiveAmbushOrFight()
        {
            try
            {
                var acts = UnityEngine.Object.FindObjectOfType<CartelActivities>();
                if (acts == null) return false;
                acts.TryStartActivity();
                GangNotifications.Push("Live Encounter", "Rival crew activity triggered in the world!", NotificationKind.Bad);
                return true;
            }
            catch
            {
                // Cartel system not active or unavailable in current scene
            }
            return false;
        }
    }
}
