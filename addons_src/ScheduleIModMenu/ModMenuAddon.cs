using System;
using GangMod.Core;
using GangMod.Systems;
using Il2CppScheduleOne.GameTime;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(ScheduleIModMenu.ModMenuAddon), "Schedule I Mod Menu", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace ScheduleIModMenu
{
    public class ModMenuAddon : MelonMod
    {
        private bool _open;
        private int _tab;
        private Rect _rect = new Rect(24, 24, 340, 460);
        private const int WindowId = 9955;

        private bool _godMode;
        private bool _superSpeed;
        private bool _neverWanted;
        private bool _freezeTime;

        private static readonly string[] Tabs = { "Player", "Money", "World", "Police", "Gang" };

        public override void OnInitializeMelon()
        {
            MelonLogger.Msg("Schedule I Mod Menu loaded! Press F5 or Insert to open.");
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("ScheduleIModMenu.OnUpdate", () =>
            {
                if (Input.GetKeyDown(GangKeybinds.ModMenu) || Input.GetKeyDown(KeyCode.Insert))
                {
                    _open = !_open;
                }

                bool loaded = false;
                try { loaded = LoadManager.Instance != null && LoadManager.Instance.IsGameLoaded; }
                catch { loaded = false; }
                if (!loaded) return;

                if (_godMode && Player.Local != null && Player.Local.Health != null)
                {
                    if (Player.Local.Health.CurrentHealth < 100f)
                        Player.Local.Health.SetHealth(100f);
                }

                if (_neverWanted && Player.Local != null && Player.Local.CrimeData != null)
                {
                    Player.Local.CrimeData.SetPursuitLevel(PlayerCrimeData.EPursuitLevel.None);
                }

                if (_freezeTime && TimeManager.Instance != null)
                {
                    TimeManager.Instance.SetTimeSpeedMultiplier(0f);
                }
            });
        }

        public override void OnGUI()
        {
            if (!_open) return;
            SafeRunner.Run("ScheduleIModMenu.OnGUI", () =>
            {
                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.95f);
                _rect = GUI.Window(WindowId, _rect, (GUI.WindowFunction)DrawMenu, "SCHEDULE I — MOD MENU (F5 / INS)");
                GUI.backgroundColor = prev;
            });
        }

        private void DrawMenu(int id)
        {
            SafeRunner.Run("ScheduleIModMenu.DrawMenu", () =>
            {
                GUILayout.BeginVertical();
                _tab = GUILayout.Toolbar(_tab, Tabs);
                GUILayout.Space(8);

                switch (_tab)
                {
                    case 0: DrawPlayerTab(); break;
                    case 1: DrawMoneyTab(); break;
                    case 2: DrawWorldTab(); break;
                    case 3: DrawPoliceTab(); break;
                    case 4: DrawGangTab(); break;
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Close Menu (F5 / Insert)"))
                    _open = false;

                GUILayout.EndVertical();
                GUI.DragWindow(new Rect(0, 0, 10000, 24));
            });
        }

        private void DrawPlayerTab()
        {
            if (GUILayout.Button("God Mode: " + (_godMode ? "ON" : "OFF")))
                _godMode = !_godMode;

            if (GUILayout.Button("Super Speed (2.5x): " + (_superSpeed ? "ON" : "OFF")))
            {
                _superSpeed = !_superSpeed;
                try { PlayerMovement.StaticMoveSpeedMultiplier = _superSpeed ? 2.5f : 1f; }
                catch { }
            }

            if (GUILayout.Button("Heal Player to 100%"))
            {
                try
                {
                    if (Player.Local != null && Player.Local.Health != null)
                        Player.Local.Health.SetHealth(100f);
                }
                catch { }
            }

            if (GUILayout.Button("Teleport +15m Forward"))
            {
                try
                {
                    if (Player.Local != null)
                    {
                        var mv = UnityEngine.Object.FindObjectOfType<PlayerMovement>();
                        Vector3 dest = Player.Local.transform.position + Player.Local.transform.forward * 15f + Vector3.up * 0.5f;
                        if (mv != null) mv.Teleport(dest);
                        else Player.Local.transform.position = dest;
                    }
                }
                catch { }
            }
        }

        private void DrawMoneyTab()
        {
            GUILayout.Label("Cash Wallet:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+$500")) AddCash(500f);
            if (GUILayout.Button("+$5,000")) AddCash(5000f);
            if (GUILayout.Button("+$50,000")) AddCash(50000f);
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("Online Bank Balance:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+$5,000")) AddBank(5000f);
            if (GUILayout.Button("+$50,000")) AddBank(50000f);
            GUILayout.EndHorizontal();
        }

        private void DrawWorldTab()
        {
            if (GUILayout.Button("Freeze Time: " + (_freezeTime ? "ON" : "OFF")))
            {
                _freezeTime = !_freezeTime;
                try
                {
                    if (TimeManager.Instance != null)
                        TimeManager.Instance.SetTimeSpeedMultiplier(_freezeTime ? 0f : 1f);
                }
                catch { }
            }

            GUILayout.Label("Time Speed:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1x")) SetTimeSpeed(1f);
            if (GUILayout.Button("3x")) SetTimeSpeed(3f);
            if (GUILayout.Button("8x")) SetTimeSpeed(8f);
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Skip +1 Hour"))
            {
                try
                {
                    if (TimeManager.Instance != null)
                    {
                        int next = TimeManager.AddMinutesTo24HourTime(TimeManager.Instance.CurrentTime, 60);
                        TimeManager.Instance.SetTime(next);
                    }
                }
                catch { }
            }
        }

        private void DrawPoliceTab()
        {
            if (GUILayout.Button("Never Wanted: " + (_neverWanted ? "ON" : "OFF")))
                _neverWanted = !_neverWanted;

            if (GUILayout.Button("Clear Wanted Level Now"))
            {
                try
                {
                    if (Player.Local != null && Player.Local.CrimeData != null)
                        Player.Local.CrimeData.SetPursuitLevel(PlayerCrimeData.EPursuitLevel.None);
                }
                catch { }
            }
        }

        private void DrawGangTab()
        {
            if (GUILayout.Button("Unlock Gang Board"))
                GangManager.Unlock();

            var player = GangManager.GetPlayerGang();
            if (player == null)
            {
                GUILayout.Label("Create a gang in Gang Board (F8) first.");
                return;
            }

            if (GUILayout.Button("+$1,000 Gang Cash"))
                player.Cash += 1000f;

            if (GUILayout.Button("+5 Gang Members"))
                player.Members = Math.Min(GangManager.Config.MembersCap, player.Members + 5);

            if (GUILayout.Button("Reset Gang Police Heat (0)"))
                player.Heat = 0f;

            if (GUILayout.Button("Advance 1 Gang Day"))
                GangManager.AdvanceFullDay(new System.Random());
        }

        private static void AddCash(float amount)
        {
            try
            {
                if (MoneyManager.Instance != null)
                    MoneyManager.Instance.ChangeCashBalance(amount, true, true);
            }
            catch { }
        }

        private static void AddBank(float amount)
        {
            try
            {
                if (MoneyManager.Instance != null)
                    MoneyManager.Instance.CreateOnlineTransaction("Mod Menu", amount, 1f, "Deposit");
            }
            catch { }
        }

        private static void SetTimeSpeed(float speed)
        {
            try
            {
                if (TimeManager.Instance != null)
                    TimeManager.Instance.SetTimeSpeedMultiplier(speed);
            }
            catch { }
        }
    }
}
