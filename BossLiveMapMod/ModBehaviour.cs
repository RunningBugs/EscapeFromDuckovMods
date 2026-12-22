using System;
using System.IO;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using Duckov.UI;
using UnityEngine;

namespace BossLiveMapMod
{
    public enum CharacterRole
    {
        Boss,
        NonBoss,
        None
    }

    public enum TeamRelation
    {
        SameTeam,
        Neutral,
        Hostile,
        Unknown
    }

    public static class MarkerVisuals
    {
        public static Sprite GetMarkerIcon(CharacterRole role, TeamRelation relation)
        {
            var icons = MapMarkerManager.Icons;
            if (icons == null)
                return TryGetSelectedIcon();

            var targetIndex = GetIconIndex(role, relation);
            if (targetIndex.HasValue)
            {
                var index = targetIndex.Value;
                if (index >= 0 && index < icons.Count)
                {
                    var icon = icons[index];
                    if (icon != null)
                        return icon;
                }
            }

            foreach (var icon in icons)
            {
                if (icon != null)
                    return icon;
            }

            return TryGetSelectedIcon();
        }

        public static Color GetMarkerColor(CharacterRole role, TeamRelation relation)
        {
            switch (relation)
            {
                case TeamRelation.SameTeam:
                    return ApplyRoleTint(role, new Color(0.3f, 0.85f, 0.3f));
                case TeamRelation.Neutral:
                    return ApplyRoleTint(role, new Color(1f, 0.9f, 0.3f));
                case TeamRelation.Hostile:
                    return ApplyRoleTint(role, new Color(1f, 0.3f, 0.3f));
                default:
                    return ApplyRoleTint(role, Color.red);
            }
        }

        private static Color ApplyRoleTint(CharacterRole role, Color baseColor)
        {
            return role == CharacterRole.Boss ? baseColor : ModBehaviour.AdjustNonBossColor(baseColor);
        }

        private static int? GetIconIndex(CharacterRole role, TeamRelation relation)
        {
            if (role == CharacterRole.Boss)
                return 3;

            return relation switch
            {
                TeamRelation.SameTeam => 1,
                TeamRelation.Neutral => 6,
                TeamRelation.Hostile => 2,
                _ => 2
            };
        }

        private static Sprite TryGetSelectedIcon()
        {
            try { return MapMarkerManager.SelectedIcon; }
            catch { return null; }
        }
    }

    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        // Layer manager handles all marker tracking
        private LayerManager _layerManager;
        private bool _showUiNextFrame;

        // Legacy field kept for compatibility
        public static bool ShowNearbyEnemies = false;

        private void Awake()
        {
            InitializeLocalization();
        }

        private void InitializeLocalization()
        {
            try
            {
                var assemblyLocation = typeof(ModBehaviour).Assembly.Location;
                var modFolder = Path.GetDirectoryName(assemblyLocation);
                ModLocalization.Initialize(modFolder);
            }
            catch
            {
                // Localization initialization failed
            }
        }

        private void OnEnable()
        {
            try
            {
                ModConfig.Load();
                ShowNearbyEnemies = ModConfig.ShowNearbyEnemies;
                // Subscribe to map view changes for UI initialization
                View.OnActiveViewChanged += OnActiveViewChanged;

                // Initialize layer manager
                _layerManager = new LayerManager();
                _layerManager.Initialize();
                OnActiveViewChanged();

                Debug.Log("[BossLiveMapMod] LayerManager initialized successfully");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] Failed to initialize LayerManager: {ex}");
            }
        }

        private void OnDisable()
        {
            try
            {
                // Unsubscribe from view changes
                View.OnActiveViewChanged -= OnActiveViewChanged;
                MapViewUI.Remove();
                ModConfig.StopWatching();

                // Destroy layer manager
                _layerManager?.Destroy();
                _layerManager = null;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] Error during LayerManager destruction: {ex}");
            }
        }

        private void OnActiveViewChanged()
        {
            // Do not create child UI in the middle of the game's View.Open().
            _showUiNextFrame = IsMapOpen();
        }

        private static bool IsMapOpen()
        {
            return View.ActiveView is MiniMapView map && map != null;
        }

        private void Update()
        {
            try
            {
                if (_showUiNextFrame && IsMapOpen() && !SceneLoader.IsSceneLoading)
                {
                    _showUiNextFrame = false;
                    MapViewUI.Ensure();
                }

                // Apply pending config changes
                if (ModConfig.HasPendingUpdate)
                {
                    ModConfig.ApplyPendingChanges();
                    ShowNearbyEnemies = ModConfig.ShowNearbyEnemies;
                }

                // Update layer manager
                if (_layerManager != null)
                {
                    _layerManager.Update(Time.unscaledDeltaTime);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] Error in Update: {ex}");
            }
        }

        /// <summary>
        /// Adjust non-boss marker colors (make them slightly whiter).
        /// Public for use by MarkerVisuals and TrackingListLayer.
        /// </summary>
        public static Color AdjustNonBossColor(Color baseColor) =>
            Color.Lerp(baseColor, Color.white, 0.35f);
    }
}
