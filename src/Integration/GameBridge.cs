using System;
using GangMod.Core;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone.Map;
using UnityEngine;

namespace GangMod.Integration
{
    /// <summary>
    /// Safe bridge between GangMod systems and Schedule I's runtime singletons
    /// (MoneyManager, PlayerInventory, MapApp, CartelActivities).
    /// </summary>
    public static class GameBridge
    {
        public static bool IsPhoneOpen()
        {
            try
            {
                return Il2CppScheduleOne.UI.Phone.Phone.Instance != null &&
                       Il2CppScheduleOne.UI.Phone.Phone.Instance.IsOpen;
            }
            catch
            {
                return false;
            }
        }

        public static void SendNativeNotification(string title, string subtitle)
        {
            try
            {
                if (Il2CppScheduleOne.UI.NotificationsManager.Instance != null)
                {
                    Il2CppScheduleOne.UI.NotificationsManager.Instance.SendNotification(
                        title, subtitle, null, 6f, true);
                }
            }
            catch { }
        }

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

        private static NPC _friendNpc;

        public static string TryOfferFriendUnlockInWorld()
        {
            try
            {
                if (Player.Local == null) return null;
                Vector3 pPos = Player.Local.transform.position;

                NPC best = null;
                float bestDist = float.MaxValue;
                var registry = NPCManager.NPCRegistry;
                if (registry != null)
                {
                    for (int i = 0; i < registry.Count; i++)
                    {
                        var npc = registry[i];
                        if (npc == null || !npc.gameObject.activeInHierarchy) continue;
                        float d = Vector3.Distance(pPos, npc.transform.position);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            best = npc;
                        }
                    }
                }

                if (best == null) return null;
                _friendNpc = best;

                Vector3 approachPos = pPos + Player.Local.transform.forward * 2.5f;
                if (best.Movement != null)
                {
                    if (bestDist > 35f)
                        best.Movement.Warp(pPos + Player.Local.transform.forward * 6f);
                    best.Movement.SetDestination(approachPos);
                    best.Movement.FacePoint(pPos, 0.5f);
                }

                best.ShowWorldSpaceDialogue(
                    "Yo! You're stacking cash now. Wanna start a gang? Press [Y]!", 12f);

                return string.IsNullOrEmpty(best.FullName) ? best.FirstName : best.FullName;
            }
            catch
            {
                return null;
            }
        }

        public static void ShowFriendAcceptedDialogue()
        {
            try
            {
                if (_friendNpc != null)
                {
                    _friendNpc.ShowWorldSpaceDialogue(
                        "Bet! Let's take over this city. Press F8 for the Gang Board!", 8f);
                }
            }
            catch { }
        }
    }
}
