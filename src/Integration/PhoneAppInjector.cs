using System;
using GangMod.Core;
using HarmonyLib;
using Il2CppScheduleOne.UI.Phone;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GangMod.Integration
{
    /// <summary>
    /// Injects native "Gang Board" and "DarkChirp" app icons directly into
    /// Schedule I's Phone HomeScreen grid alongside Messages, Map, and Deliveries.
    /// </summary>
    [HarmonyPatch(typeof(HomeScreen), "Start")]
    public static class PhoneAppInjector
    {
        public static bool Injected { get; private set; }
        public static Action OnOpenGangBoard;
        public static Action OnOpenDarkChirp;
        public static Action OnOpenAddonsHub;

        public static void Reset() => Injected = false;

        [HarmonyPostfix]
        public static void Postfix(HomeScreen __instance)
        {
            SafeRunner.Run("PhoneAppInjector.Postfix", () =>
            {
                if (__instance == null || __instance.appIconContainer == null) return;
                if (__instance.appIcons == null || __instance.appIcons.Count == 0) return;
                if (__instance.appIconContainer.Find("GangModApp_GangBoard") != null)
                {
                    Injected = true;
                    return;
                }

                Button templateBtn = __instance.appIcons[0];
                if (templateBtn == null) return;

                InjectApp(__instance, templateBtn, "Gang Board", new Color(0.16f, 0.58f, 0.28f), () =>
                {
                    OnOpenGangBoard?.Invoke();
                });

                InjectApp(__instance, templateBtn, "DarkChirp", new Color(0.14f, 0.38f, 0.65f), () =>
                {
                    OnOpenDarkChirp?.Invoke();
                });

                if (OnOpenAddonsHub != null)
                {
                    InjectApp(__instance, templateBtn, "Mod Hub", new Color(0.55f, 0.24f, 0.62f), () =>
                    {
                        OnOpenAddonsHub?.Invoke();
                    });
                }

                Injected = true;
            });
        }

        private static void InjectApp(HomeScreen home, Button templateBtn, string label, Color tint, Action onClick)
        {
            GameObject clone = UnityEngine.Object.Instantiate(templateBtn.gameObject, home.appIconContainer);
            clone.name = "GangModApp_" + label.Replace(" ", "");

            // Update label text (TextMeshProUGUI or UnityEngine.UI.Text)
            var tmp = clone.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = label;
            var uiText = clone.GetComponentInChildren<Text>(true);
            if (uiText != null) uiText.text = label;

            // Tint app icon background
            var img = clone.GetComponentInChildren<Image>(true);
            if (img != null) img.color = tint;

            // Replace onClick listener
            var btn = clone.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick = new Button.ButtonClickedEvent();
                btn.onClick.AddListener((UnityAction)onClick);
                home.appIcons.Add(btn);
            }
        }
    }
}
