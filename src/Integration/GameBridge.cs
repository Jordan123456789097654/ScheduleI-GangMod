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
        public static bool IsNightTime()
        {
            try
            {
                return Il2CppScheduleOne.GameTime.TimeManager.Instance != null &&
                       Il2CppScheduleOne.GameTime.TimeManager.Instance.IsNight;
            }
            catch
            {
                return false;
            }
        }

        public static void TintNpcToGang(NPC npc, string colorHex)
        {
            try
            {
                if (npc == null || string.IsNullOrEmpty(colorHex)) return;
                if (!ColorUtility.TryParseHtmlString(colorHex, out Color gangColor)) return;

                var renderers = npc.GetComponentsInChildren<Renderer>(true);
                if (renderers == null) return;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || r.material == null) continue;
                    // Tint torso/clothing renderers slightly toward gang color while preserving skin/eyes
                    string n = r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("shirt") || n.Contains("jacket") || n.Contains("hoodie") || n.Contains("torso") || n.Contains("top"))
                    {
                        r.material.color = Color.Lerp(r.material.color, gangColor, 0.75f);
                    }
                }
            }
            catch { }
        }

        public static bool IsPhoneOpen()
        {
            try
            {
                if (Il2CppScheduleOne.UI.GameplayMenu.Instance != null &&
                    Il2CppScheduleOne.UI.GameplayMenu.Instance.IsOpen)
                    return true;
                if (Il2CppScheduleOne.UI.Phone.HomeScreen.Instance != null &&
                    Il2CppScheduleOne.UI.Phone.HomeScreen.Instance.isOpen)
                    return true;
                var p = Il2CppScheduleOne.UI.Phone.Phone.Instance;
                if (p != null && (p.IsOpen || (p.phoneModel != null && p.phoneModel.activeInHierarchy)))
                    return true;
                return false;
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

        public static void TrySendNpcSms(NPC npc, string text)
        {
            try
            {
                if (npc != null && npc.MSGConversation != null)
                {
                    var msg = new Il2CppScheduleOne.Messaging.Message(
                        text, Il2CppScheduleOne.Messaging.Message.ESenderType.Other, true, -1);
                    npc.MSGConversation.SendMessage(msg, true, false);
                    return;
                }
            }
            catch { }

            string sender = npc != null && !string.IsNullOrEmpty(npc.FirstName) ? npc.FirstName : "Gang Contact";
            SendNativeNotification("SMS: " + sender, text);
        }

        private static GameObject _baseInteriorRoot;

        public static void ResetBaseInteriorProps()
        {
            _baseInteriorRoot = null;
        }

        public static void SpawnBaseInteriorProps(Vector3 pos)
        {
            try
            {
                if (_baseInteriorRoot != null)
                    UnityEngine.Object.Destroy(_baseInteriorRoot);

                _baseInteriorRoot = new GameObject("GangMod_BaseInterior");
                _baseInteriorRoot.transform.position = pos;

                // Ops / Ledger Table
                CreateProp(_baseInteriorRoot.transform, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.9f, 0.9f), new Color(0.28f, 0.18f, 0.11f));
                // Cash Safe / Stash Box on table
                CreateProp(_baseInteriorRoot.transform, PrimitiveType.Cube, new Vector3(-0.45f, 1.05f, 0f), new Vector3(0.45f, 0.32f, 0.35f), new Color(0.16f, 0.20f, 0.24f));
                // Supply Crate next to table
                CreateProp(_baseInteriorRoot.transform, PrimitiveType.Cube, new Vector3(1.35f, 0.35f, 0.2f), new Vector3(0.7f, 0.7f, 0.7f), new Color(0.36f, 0.26f, 0.14f));
                // Warm overhead/desk Light
                var lightObj = new GameObject("BaseLamp");
                lightObj.transform.SetParent(_baseInteriorRoot.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                var l = lightObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 7f;
                l.intensity = 1.6f;
                l.color = new Color(1f, 0.85f, 0.62f);
            }
            catch { }
        }

        private static void CreateProp(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var rend = go.GetComponent<Renderer>();
            if (rend != null && rend.material != null)
                rend.material.color = color;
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
                GangMod.Patches.SalesEmpireHook.SuppressHook = true;
                try
                {
                    MoneyManager.Instance.ChangeCashBalance(delta, true, true);
                }
                finally
                {
                    GangMod.Patches.SalesEmpireHook.SuppressHook = false;
                }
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
