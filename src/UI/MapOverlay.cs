using System.Collections.Generic;
using GangMod.Core;
using GangMod.Systems;
using UnityEngine;

namespace GangMod.UI
{
    /// <summary>
    /// Builds and caches the list of map markers for all districts and spots.
    /// No UnityEngine calls live here; all rendering is done through HOOK comments.
    /// Call Refresh() after any ownership change (turf war, claim, save load).
    /// </summary>
    public static class MapOverlay
    {
        /// <summary>The last marker list built by Refresh. Null until the first call.</summary>
        public static List<MapMarker> Current { get; private set; }

        private const string UnownedColor = "#808080";

        /// <summary>
        /// Returns one MapMarker per district and one MapMarker per spot.
        /// Colors come from the owning gang's ColorHex; grey (#808080) is used when unclaimed.
        /// World/minimap positions are not set here — fill them in at the HOOK inside each loop.
        /// </summary>
        public static List<MapMarker> BuildMarkers()
        {
            var markers = new List<MapMarker>();
            GangSaveData data = GangManager.Data;

            // ---- District markers ------------------------------------------------
            foreach (DistrictState district in data.Districts)
            {
                GangState owner = district.OwnerGangId != null
                    ? GangManager.GetGang(district.OwnerGangId)
                    : null;

                var marker = new MapMarker
                {
                    Id        = district.Id,
                    Kind      = "district",
                    OwnerName = owner != null ? owner.Name : string.Empty,
                    ColorHex  = owner != null ? owner.ColorHex : UnownedColor,
                    Label     = district.DisplayName,
                };

                // HOOK: resolve the world-space or minimap position for this district
                // and store it on the marker before it is used for rendering, e.g.:
                //   marker.WorldPosition = GameMapApi.GetAreaCenter(district.Id);

                markers.Add(marker);
            }

            // ---- Spot markers ----------------------------------------------------
            foreach (SpotState spot in data.Spots)
            {
                GangState owner = spot.OwnerGangId != null
                    ? GangManager.GetGang(spot.OwnerGangId)
                    : null;

                // Build a readable label from the parent district name when available.
                string label = spot.Id;
                foreach (DistrictState d in data.Districts)
                {
                    if (d.Id == spot.DistrictId)
                    {
                        label = d.DisplayName + " – Spot";
                        break;
                    }
                }

                var marker = new MapMarker
                {
                    Id        = spot.Id,
                    Kind      = "spot",
                    OwnerName = owner != null ? owner.Name : string.Empty,
                    ColorHex  = owner != null ? owner.ColorHex : UnownedColor,
                    Label     = label,
                };

                // HOOK: resolve the world-space or minimap position for this spot
                // and store it on the marker before it is used for rendering, e.g.:
                //   marker.WorldPosition = GameMapApi.GetSpotPosition(spot.Id);

                markers.Add(marker);
            }

            return markers;
        }

        /// <summary>
        /// Rebuilds the marker list and stores it in <see cref="Current"/>.
        /// Wrapped in SafeRunner so an exception here does not crash the game.
        /// </summary>
        public static void Refresh()
        {
            SafeRunner.Run("MapOverlay.Refresh", () =>
            {
                Current = BuildMarkers();
            });
        }

        /// <summary>
        /// Draws a color-coded territory control legend/overlay when the in-game Phone Map
        /// is open or the player toggles the Territory Map overlay (F9).
        /// </summary>
        public static void DrawLiveOverlay(bool visible)
        {
            if (!visible) return;
            SafeRunner.Run("MapOverlay.DrawLiveOverlay", () =>
            {
                if (Current == null) Current = BuildMarkers();
                GangSaveData data = GangManager.Data;
                if (data == null || data.Districts.Count == 0) return;

                float width = 270f;
                float height = 46f + data.Districts.Count * 28f;
                Rect rect = new Rect(16f, 80f, width, height);

                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.08f, 0.11f, 0.16f, 0.92f);
                GUI.Box(rect, GUIContent.none);
                GUI.backgroundColor = prevBg;

                GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, rect.height - 16f));
                GUILayout.Label("<b>Territory Control (F9)</b>", new GUIStyle(GUI.skin.label) { richText = true });

                foreach (DistrictState d in data.Districts)
                {
                    GangState owner = d.OwnerGangId != null ? GangManager.GetGang(d.OwnerGangId) : null;
                    string hex = owner != null ? owner.ColorHex : UnownedColor;

                    int ownedByPlayer = 0;
                    GangState player = GangManager.GetPlayerGang();
                    if (player != null)
                    {
                        foreach (string sid in d.SpotIds)
                        {
                            SpotState s = data.Spots.Find(x => x.Id == sid);
                            if (s != null && s.OwnerGangId == player.Id) ownedByPlayer++;
                        }
                    }

                    GUILayout.BeginHorizontal();
                    Color prev = GUI.backgroundColor;
                    if (ColorUtility.TryParseHtmlString(hex, out Color c)) GUI.backgroundColor = c;
                    else GUI.backgroundColor = Color.gray;
                    GUILayout.Button(" ", GUILayout.Width(18), GUILayout.Height(18));
                    GUI.backgroundColor = prev;

                    GUILayout.Label(d.DisplayName + ": " + (owner != null ? owner.Name : "Contested") +
                                    " (" + ownedByPlayer + "/" + d.SpotIds.Count + ")");
                    GUILayout.EndHorizontal();
                }

                GUILayout.EndArea();
            });
        }
    }

    /// <summary>
    /// Lightweight descriptor for one map icon (one district or one spot).
    /// </summary>
    public sealed class MapMarker
    {
        /// <summary>Matches the DistrictState.Id or SpotState.Id this marker represents.</summary>
        public string Id;

        /// <summary>"district" or "spot".</summary>
        public string Kind;

        /// <summary>Display name of the owning gang, or empty string if unclaimed.</summary>
        public string OwnerName;

        /// <summary>
        /// Hex color string (e.g. "#C0392B") from the owning gang's ColorHex,
        /// or "#808080" when the district/spot is unclaimed.
        /// </summary>
        public string ColorHex;

        /// <summary>Human-readable label to show on the map icon.</summary>
        public string Label;

        // HOOK: add a position field once the game's coordinate API is known, e.g.:
        //   public UnityEngine.Vector3 WorldPosition;
        // Keep this field outside the class declaration until UnityEngine is available
        // so this file stays free of engine dependencies.
    }
}
