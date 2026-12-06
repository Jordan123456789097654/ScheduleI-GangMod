using System;
using System.Collections.Generic;
using GangMod.Core;
using GangMod.Integration;
using GangMod.Systems;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.GameTime;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Vehicles;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GangModAddonsHub.AddonsHubMod), "GangMod Addons Hub (All-in-One)", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace GangModAddonsHub
{
    public class AddonsHubMod : MelonMod
    {
        private bool _open;
        private int _tab;
        private Rect _rect = new Rect(30, 30, 440, 520);
        private const int WindowId = 9955;

        // Player & World toggles
        private bool _godMode;
        private bool _superSpeed;
        private bool _neverWanted;
        private bool _freezeTime;

        // Vehicle, Travel & Items state
        private bool _vehicleBoost;
        private Vector2 _vehicleScroll;
        private Vector2 _travelScroll;
        private Vector2 _itemsScroll;
        private int _itemQty = 1;
        private int _itemCatFilter; // 0=All, 1=Product, 2=Consumable, 3=Equipment, 4=Other
        private readonly List<(string name, Vector3 pos)> _savedPins = new List<(string, Vector3)>();

        // War & Lay Low state
        private int _wavesRemaining;
        private float _nextWaveTime;
        private float _nextLayLowTime;

        // Keybind rebinding state
        private int _listeningSlot = -1; // 0=Board, 1=Map, 2=ModHub, 3=LayLow

        // Passive perk toggles (all ON by default)
        public static bool PerkPaydayBonus = true;
        public static bool PerkEventsPack = true;
        public static bool PerkRivalBounty = true;
        public static bool PerkFastHeatCooldown = true;

        private static readonly string[] Tabs =
        {
            "Player", "Money", "World", "Travel", "Items",
            "Police", "Vehicles", "Grow/Mix", "War/Gang", "Perks/Keys"
        };

        private static readonly KeyCode[] RebindCandidates =
        {
            KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5, KeyCode.F6,
            KeyCode.F7, KeyCode.F8, KeyCode.F9, KeyCode.F10, KeyCode.F11, KeyCode.F12,
            KeyCode.Insert, KeyCode.Home, KeyCode.End, KeyCode.PageUp, KeyCode.PageDown,
            KeyCode.G, KeyCode.H, KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.M, KeyCode.N, KeyCode.P
        };

        public override void OnInitializeMelon()
        {
            if (!System.IO.File.Exists(GangKeybinds.ConfigPath))
                GangKeybinds.Save();
            else
                GangKeybinds.Load();

            PhoneAppInjector.OnOpenAddonsHub = () => ToggleHub(true);
            HarmonyInstance.PatchAll(typeof(AddonsHubMod).Assembly);
            MelonLogger.Msg("GangMod Addons Hub loaded! Press F5 / Insert or open 'Mod Hub' on your Phone.");
        }

        private void ToggleHub(bool? forceOpen = null)
        {
            bool next = forceOpen ?? !_open;
            if (next == _open) return;
            _open = next;
            if (!_open)
            {
                _listeningSlot = -1;
                if (!GameBridge.IsPhoneOpen() && !WorldNpcDirector.DialogueOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("AddonsHub.OnUpdate", () =>
            {
                if (_listeningSlot >= 0)
                {
                    foreach (KeyCode k in RebindCandidates)
                    {
                        if (Input.GetKeyDown(k))
                        {
                            AssignKey(_listeningSlot, k);
                            _listeningSlot = -1;
                            GangKeybinds.Save();
                            GangNotifications.Push("Keybind Saved", "Updated keybind to " + k + ".", NotificationKind.Good);
                            return;
                        }
                    }
                    return;
                }

                if (Input.GetKeyDown(GangKeybinds.ModMenu) || Input.GetKeyDown(KeyCode.Insert))
                {
                    ToggleHub();
                }

                if (Input.GetKeyDown(GangKeybinds.LayLow))
                {
                    TriggerLayLow();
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

                if (_wavesRemaining > 0 && Time.realtimeSinceStartup >= _nextWaveTime)
                {
                    _wavesRemaining--;
                    _nextWaveTime = Time.realtimeSinceStartup + 20f;
                    GameBridge.TryTriggerLiveAmbushOrFight();

                    var player = GangManager.GetPlayerGang();
                    if (player != null)
                    {
                        GangManager.AddHeat(player, 10f);
                        GangNotifications.Push("War Wave!", "Wave triggered (" + _wavesRemaining + " remaining).", NotificationKind.Warn);
                    }
                }
            });
        }

        public override void OnGUI()
        {
            if (!_open) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SafeRunner.Run("AddonsHub.OnGUI", () =>
            {
                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 0.96f);
                _rect = GUI.Window(WindowId, _rect, (GUI.WindowFunction)DrawMenu, "GANGMOD ADDONS HUB (" + GangKeybinds.ModMenu + " / Phone)");
                GUI.backgroundColor = prev;
            });
        }

        private void DrawMenu(int id)
        {
            SafeRunner.Run("AddonsHub.DrawMenu", () =>
            {
                GUILayout.BeginVertical();

                // 2 rows of 5 tabs for clean readability
                for (int row = 0; row < 2; row++)
                {
                    GUILayout.BeginHorizontal();
                    for (int col = 0; col < 5; col++)
                    {
                        int idx = row * 5 + col;
                        if (GUILayout.Toggle(_tab == idx, Tabs[idx], "Button")) _tab = idx;
                    }
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(8);

                switch (_tab)
                {
                    case 0: DrawPlayerTab(); break;
                    case 1: DrawMoneyTab(); break;
                    case 2: DrawWorldTab(); break;
                    case 3: DrawFastTravelTab(); break;
                    case 4: DrawItemsTab(); break;
                    case 5: DrawPoliceTab(); break;
                    case 6: DrawVehiclesTab(); break;
                    case 7: DrawProductionTab(); break;
                    case 8: DrawWarGangTab(); break;
                    case 9: DrawPerksAndKeysTab(); break;
                }

                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Close Hub (" + GangKeybinds.ModMenu + " / Insert)"))
                    ToggleHub(false);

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

        private void DrawFastTravelTab()
        {
            if (WorldNpcDirector.TryGetActiveNavTarget(out Vector3 navPos, out string navLabel))
            {
                if (GUILayout.Button("Fast Travel -> " + navLabel))
                    WorldNpcDirector.TryFastTravelTo(navPos, navLabel);
            }

            var pg = GangManager.GetPlayerGang();
            if (pg != null && pg.HasCustomBase)
            {
                if (GUILayout.Button("Fast Travel -> Gang Base"))
                    WorldNpcDirector.TryFastTravelTo(new Vector3(pg.BasePosX, pg.BasePosY, pg.BasePosZ), pg.Name + " Base");
            }

            GUILayout.Space(6);
            if (GUILayout.Button("Save Current Location as Fast Travel Pin"))
            {
                if (Player.Local != null)
                {
                    if (_savedPins.Count >= 6) _savedPins.RemoveAt(0);
                    string pinName = "Pin #" + (_savedPins.Count + 1);
                    _savedPins.Add((pinName, Player.Local.transform.position));
                    GangNotifications.Push("Pin Saved", "Saved " + pinName + " for Fast Travel.", NotificationKind.Good);
                }
            }

            for (int i = 0; i < _savedPins.Count; i++)
            {
                var pin = _savedPins[i];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("TP -> " + pin.name))
                    WorldNpcDirector.TryFastTravelTo(pin.pos, pin.name);
                if (GUILayout.Button("X", GUILayout.Width(28)))
                {
                    _savedPins.RemoveAt(i);
                    break;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("Properties & Landmarks:");
            _travelScroll = GUILayout.BeginScrollView(_travelScroll, GUILayout.Height(190));
            try
            {
                var props = Property.Properties;
                Vector3 pPos = Player.Local != null ? Player.Local.transform.position : Vector3.zero;
                if (props != null && props.Count > 0)
                {
                    for (int i = 0; i < props.Count; i++)
                    {
                        var prop = props[i];
                        if (prop == null) continue;
                        string pName = string.IsNullOrEmpty(prop.PropertyName) ? prop.PropertyCode : prop.PropertyName;
                        float dist = Vector3.Distance(pPos, prop.transform.position);
                        if (GUILayout.Button(pName + " (" + dist.ToString("0") + "m)"))
                        {
                            WorldNpcDirector.TryFastTravelTo(prop.transform.position, pName);
                        }
                    }
                }
                else
                {
                    GUILayout.Label("Load a save to see properties.");
                }
            }
            catch
            {
                GUILayout.Label("Properties unavailable.");
            }
            GUILayout.EndScrollView();
        }

        private void DrawItemsTab()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Qty: " + _itemQty, GUILayout.Width(58));
            if (GUILayout.Button("1x")) _itemQty = 1;
            if (GUILayout.Button("5x")) _itemQty = 5;
            if (GUILayout.Button("10x")) _itemQty = 10;
            if (GUILayout.Button("20x")) _itemQty = 20;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string[] cats = { "All", "Product", "Consumable", "Equipment", "Other" };
            for (int c = 0; c < cats.Length; c++)
            {
                if (GUILayout.Toggle(_itemCatFilter == c, cats[c], "Button")) _itemCatFilter = c;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            _itemsScroll = GUILayout.BeginScrollView(_itemsScroll, GUILayout.Height(300));
            try
            {
                var items = Registry.Instance != null ? Registry.Instance.GetAllItems() : null;
                if (items != null && items.Count > 0)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        var def = items[i];
                        if (def == null) continue;

                        if (_itemCatFilter != 0)
                        {
                            string catName = def.Category.ToString();
                            bool match = _itemCatFilter switch
                            {
                                1 => catName.Contains("Product", StringComparison.OrdinalIgnoreCase),
                                2 => catName.Contains("Consumable", StringComparison.OrdinalIgnoreCase),
                                3 => catName.Contains("Equipment", StringComparison.OrdinalIgnoreCase) || catName.Contains("Tool", StringComparison.OrdinalIgnoreCase),
                                _ => !catName.Contains("Product", StringComparison.OrdinalIgnoreCase) &&
                                     !catName.Contains("Consumable", StringComparison.OrdinalIgnoreCase) &&
                                     !catName.Contains("Equipment", StringComparison.OrdinalIgnoreCase) &&
                                     !catName.Contains("Tool", StringComparison.OrdinalIgnoreCase)
                            };
                            if (!match) continue;
                        }

                        string label = string.IsNullOrEmpty(def.Name) ? def.ID : def.Name;
                        if (GUILayout.Button("+ " + _itemQty + "x " + label))
                        {
                            GiveItemToPlayer(def, _itemQty);
                        }
                    }
                }
                else
                {
                    GUILayout.Label("Load a save to browse items.");
                }
            }
            catch
            {
                GUILayout.Label("Item Registry unavailable.");
            }
            GUILayout.EndScrollView();
        }

        private static void GiveItemToPlayer(ItemDefinition def, int qty)
        {
            try
            {
                if (PlayerInventory.Instance == null || def == null) return;
                var inst = def.GetDefaultInstance(qty);
                if (inst == null) return;
                PlayerInventory.Instance.AddItemToInventory(inst);
                string label = string.IsNullOrEmpty(def.Name) ? def.ID : def.Name;
                GangNotifications.Push("Item Given", "Added " + qty + "x " + label + " to inventory.", NotificationKind.Good);
            }
            catch { }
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

            GUILayout.Space(6);
            if (GUILayout.Button("Lay Low (-15 Gang Heat | " + GangKeybinds.LayLow + ")"))
            {
                TriggerLayLow();
            }
        }

        private void DrawVehiclesTab()
        {
            if (GUILayout.Button("Speed Boost (2x): " + (_vehicleBoost ? "ON" : "OFF")))
            {
                _vehicleBoost = !_vehicleBoost;
                ApplySpeedBoost(_vehicleBoost ? 2f : 0.5f);
            }

            if (GUILayout.Button("Flip Nearest Vehicle Upright"))
            {
                FlipNearestVehicle();
            }

            GUILayout.Space(8);
            GUILayout.Label("Spawn Vehicle Near Player:");

            _vehicleScroll = GUILayout.BeginScrollView(_vehicleScroll, GUILayout.Height(240));
            try
            {
                var vm = VehicleManager.Instance;
                if (vm != null && vm.VehiclePrefabs != null)
                {
                    for (int i = 0; i < vm.VehiclePrefabs.Count; i++)
                    {
                        var prefab = vm.VehiclePrefabs[i];
                        if (prefab == null) continue;
                        string label = string.IsNullOrEmpty(prefab.vehicleName) ? prefab.vehicleCode : prefab.vehicleName;
                        if (GUILayout.Button("Spawn " + label))
                        {
                            SpawnNearPlayer(vm, prefab.vehicleCode);
                        }
                    }
                }
                else
                {
                    GUILayout.Label("Load a save to spawn vehicles.");
                }
            }
            catch
            {
                GUILayout.Label("VehicleManager unavailable.");
            }
            GUILayout.EndScrollView();
        }

        private void DrawProductionTab()
        {
            if (GUILayout.Button("Instant Finish ALL (Pots + Racks + Mixers)"))
            {
                int pots = InstantGrowPots();
                int racks = InstantDryRacks();
                int mixers = InstantFinishMixers();
                GangNotifications.Push("Instant Production", "Done: " + pots + " pots, " + racks + " racks, " + mixers + " mixers.", NotificationKind.Good);
            }

            GUILayout.Space(6);
            if (GUILayout.Button("Instant Grow All Pots"))
            {
                int count = InstantGrowPots();
                GangNotifications.Push("Instant Grow", "Fast-forwarded " + count + " pot(s).", NotificationKind.Good);
            }

            if (GUILayout.Button("Instant Dry All Racks"))
            {
                int count = InstantDryRacks();
                GangNotifications.Push("Instant Dry", "Fast-forwarded " + count + " drying rack(s).", NotificationKind.Good);
            }

            if (GUILayout.Button("Instant Finish All Mixing"))
            {
                int count = InstantFinishMixers();
                GangNotifications.Push("Instant Mix", "Fast-forwarded " + count + " mixing station(s).", NotificationKind.Good);
            }
        }

        private void DrawWarGangTab()
        {
            if (GUILayout.Button("Trigger 3-Wave Cartel & Gang War"))
            {
                _wavesRemaining = 3;
                _nextWaveTime = 0f;
                GangNotifications.Push("ALL-OUT GANG WAR!", "3 waves of rival goons incoming!", NotificationKind.Bad);
            }

            GUILayout.Space(6);
            if (GUILayout.Button("Unlock Gang Board"))
                GangManager.Unlock();

            var player = GangManager.GetPlayerGang();
            if (player == null)
            {
                GUILayout.Label("Create a gang in Gang Board (" + GangKeybinds.GangBoard + ") first.");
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

        private void DrawPerksAndKeysTab()
        {
            GUILayout.Label("Passive Gang Perks:");
            PerkPaydayBonus = GUILayout.Toggle(PerkPaydayBonus, " +25% Daily Turf Payday Bonus");
            PerkEventsPack = GUILayout.Toggle(PerkEventsPack, " Rich Gang Events & Heist Quests");
            PerkRivalBounty = GUILayout.Toggle(PerkRivalBounty, " Rival Bounty Hunter (+$100 & -5 Heat/win)");
            PerkFastHeatCooldown = GUILayout.Toggle(PerkFastHeatCooldown, " Fast Heat Cooldown (-10 Heat/day)");

            GUILayout.Space(10);
            GUILayout.Label("Custom Keybinds (UserData\\gangmod_keys.json):");
            DrawBindRow("Gang Board", GangKeybinds.GangBoard, 0);
            DrawBindRow("Territory Map", GangKeybinds.TerritoryMap, 1);
            DrawBindRow("Addons Hub", GangKeybinds.ModMenu, 2);
            DrawBindRow("Lay Low", GangKeybinds.LayLow, 3);

            GUILayout.Space(6);
            if (GUILayout.Button("Reset Default Keybinds (F8/F9/F5/F10)"))
            {
                GangKeybinds.GangBoard = KeyCode.F8;
                GangKeybinds.TerritoryMap = KeyCode.F9;
                GangKeybinds.ModMenu = KeyCode.F5;
                GangKeybinds.LayLow = KeyCode.F10;
                GangKeybinds.Save();
                _listeningSlot = -1;
            }
        }

        private void DrawBindRow(string label, KeyCode current, int slot)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label + ": " + current);
            string btnText = _listeningSlot == slot ? "Press Key..." : "Rebind";
            if (GUILayout.Button(btnText, GUILayout.Width(95)))
                _listeningSlot = slot;
            GUILayout.EndHorizontal();
        }

        private static void AssignKey(int slot, KeyCode k)
        {
            switch (slot)
            {
                case 0: GangKeybinds.GangBoard = k; break;
                case 1: GangKeybinds.TerritoryMap = k; break;
                case 2: GangKeybinds.ModMenu = k; break;
                case 3: GangKeybinds.LayLow = k; break;
            }
        }

        private void TriggerLayLow()
        {
            var player = GangManager.GetPlayerGang();
            if (player == null) return;
            if (Time.realtimeSinceStartup < _nextLayLowTime)
            {
                GangNotifications.Push("Lay Low", "Cooldown active. Wait a bit before laying low again.", NotificationKind.Warn);
                return;
            }
            _nextLayLowTime = Time.realtimeSinceStartup + 60f;
            player.Heat = Mathf.Max(0f, player.Heat - 15f);
            GangNotifications.Push("Laying Low", "Police Heat dropped by 15 (now " + player.Heat.ToString("0") + ").", NotificationKind.Good);
        }

        private static int InstantGrowPots()
        {
            int count = 0;
            var pots = UnityEngine.Object.FindObjectsOfType<Pot>();
            if (pots != null)
            {
                foreach (var p in pots)
                {
                    if (p == null) continue;
                    p.OnTimeSkipped(1440);
                    count++;
                }
            }
            return count;
        }

        private static int InstantDryRacks()
        {
            int count = 0;
            var racks = UnityEngine.Object.FindObjectsOfType<DryingRack>();
            if (racks != null)
            {
                foreach (var r in racks)
                {
                    if (r == null) continue;
                    r.OnTimePass(1440);
                    count++;
                }
            }
            return count;
        }

        private static int InstantFinishMixers()
        {
            int count = 0;
            var mixers = UnityEngine.Object.FindObjectsOfType<MixingStation>();
            if (mixers != null)
            {
                foreach (var m in mixers)
                {
                    if (m == null) continue;
                    m.OnTimePass(1440);
                    count++;
                }
            }
            return count;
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
                    MoneyManager.Instance.CreateOnlineTransaction("Addons Hub", amount, 1f, "Deposit");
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

        private static void SpawnNearPlayer(VehicleManager vm, string code)
        {
            try
            {
                if (Player.Local == null || string.IsNullOrEmpty(code)) return;
                Vector3 pos = Player.Local.transform.position + Player.Local.transform.forward * 6f + Vector3.up * 0.5f;
                vm.SpawnAndReturnVehicle(code, pos, Player.Local.transform.rotation, true);
                GangNotifications.Push("Vehicle Spawned", "Spawned " + code + " nearby.", NotificationKind.Good);
            }
            catch { }
        }

        private static void FlipNearestVehicle()
        {
            try
            {
                if (Player.Local == null || VehicleManager.Instance == null) return;
                var list = VehicleManager.Instance.AllVehicles;
                if (list == null) return;
                LandVehicle nearest = null;
                float bestDist = float.MaxValue;
                Vector3 pPos = Player.Local.transform.position;
                for (int i = 0; i < list.Count; i++)
                {
                    var v = list[i];
                    if (v == null) continue;
                    float d = Vector3.Distance(pPos, v.transform.position);
                    if (d < bestDist) { bestDist = d; nearest = v; }
                }
                if (nearest != null)
                {
                    nearest.transform.position += Vector3.up * 1.5f;
                    nearest.transform.rotation = Quaternion.Euler(0f, nearest.transform.eulerAngles.y, 0f);
                }
            }
            catch { }
        }

        private static void ApplySpeedBoost(float mult)
        {
            try
            {
                if (VehicleManager.Instance == null || VehicleManager.Instance.AllVehicles == null) return;
                for (int i = 0; i < VehicleManager.Instance.AllVehicles.Count; i++)
                {
                    var v = VehicleManager.Instance.AllVehicles[i];
                    if (v == null) continue;
                    v.TopSpeed *= mult;
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(GangManager), nameof(GangManager.TickDay))]
    public static class HubTickDayPatch
    {
        private static readonly string[] HeistObjectives =
        {
            "Hit the rival warehouse convoy in Docks",
            "Intercept cash courier in Downtown",
            "Steal precursor shipment from Uptown",
            "Clear out rival stash house in Westville"
        };

        [HarmonyPostfix]
        public static void Postfix(System.Random rng)
        {
            SafeRunner.Run("AddonsHub.TickDay", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player == null) return;
                if (rng == null) rng = new System.Random();

                if (AddonsHubMod.PerkFastHeatCooldown && player.Heat > 0f)
                {
                    player.Heat = player.Heat > 10f ? player.Heat - 10f : 0f;
                }

                if (AddonsHubMod.PerkPaydayBonus && player.SpotIds.Count > 0)
                {
                    float baseIncome = 0f;
                    foreach (var spot in GangManager.Data.Spots)
                    {
                        if (spot.OwnerGangId == player.Id)
                            baseIncome += spot.IncomePerDay;
                    }
                    float bonus = baseIncome * 0.25f;
                    if (bonus > 0f)
                    {
                        player.Cash += bonus;
                        GangNotifications.Push("Payday Bonus (+25%)", "Extra $" + bonus.ToString("0") + " collected from turf.", NotificationKind.Good);
                    }
                }

                if (AddonsHubMod.PerkEventsPack)
                {
                    if (SideQuestSystem.GetAllActiveQuests().Count < 4 && rng.NextDouble() < 0.30)
                    {
                        string obj = HeistObjectives[rng.Next(HeistObjectives.Length)];
                        float reward = rng.Next(500, 1201);
                        SideQuestSystem.AddQuest(player.Id, "[HEIST] " + obj, reward, 15f);
                        GangNotifications.Push("New Heist Quest!", obj + " ($" + reward + ")", NotificationKind.Good);
                    }

                    if (player.Cash > 300f && rng.NextDouble() < 0.20)
                    {
                        float demand = Math.Min(150f, player.Cash * 0.10f);
                        player.Cash -= demand;
                        GangNotifications.Push("Rival Extortion", "Rival crew shook down a corner for $" + demand.ToString("0") + ".", NotificationKind.Bad);
                    }
                }
            });
        }
    }

    [HarmonyPatch(typeof(TurfWarSystem), nameof(TurfWarSystem.ResolveSpotWar))]
    public static class HubSpotWarBountyPatch
    {
        [HarmonyPostfix]
        public static void Postfix(string __result)
        {
            if (!AddonsHubMod.PerkRivalBounty) return;
            SafeRunner.Run("AddonsHub.SpotWarBounty", () =>
            {
                var player = GangManager.GetPlayerGang();
                if (player == null || __result != player.Id) return;

                player.Cash += 100f;
                player.Heat = player.Heat > 5f ? player.Heat - 5f : 0f;
                GangNotifications.Push("Bounty Claimed!", "+$100 bounty & -5 Heat for winning turf.", NotificationKind.Good);
            });
        }
    }
}
