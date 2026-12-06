using System;
using GangMod.Core;
using GangMod.Integration;
using GangMod.Systems;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(WarEventsAddon.WarEvents), "GangMod Addon: Cartel & Gang War Spawner", "1.0.0", "Jordan")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace WarEventsAddon
{
    public class WarEvents : MelonMod
    {
        private int _wavesRemaining;
        private float _nextWaveTime;

        public override void OnInitializeMelon()
        {
            MelonLogger.Msg("WarEventsAddon loaded! Press F12 to trigger a multi-wave Cartel & Gang War shootout.");
        }

        public override void OnUpdate()
        {
            SafeRunner.Run("WarEventsAddon.OnUpdate", () =>
            {
                if (Input.GetKeyDown(KeyCode.F12))
                {
                    _wavesRemaining = 3;
                    _nextWaveTime = 0f;
                    GangNotifications.Push("ALL-OUT GANG WAR!", "3 waves of rival goons incoming!", NotificationKind.Bad);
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
    }
}
