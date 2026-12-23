using System;
using System.IO;
using BossLiveMapMod.V2;
using SodaCraft.Localizations;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using Duckov.UI;
using Duckov.Scenes;
using UnityEngine.SceneManagement;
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
        // Only one engine owns markers at a time. Switching is deferred until
        // Update, outside both the map opening and Toggle callbacks.
        private ProfileStore store;
        private FastMap modern;
        private ModeSwitch switcher;
        private MiniMapView openView;
        private MiniMapView centerAfterTeleport;
        private bool regionChanged;
        private bool switchRequested;
        private bool requestedMode;
        private bool needsSave;
        private bool running;
        private float saveAt;
        private int generation;
        internal Preferences Options { get; private set; }
        internal bool Saving => needsSave;
        internal bool SaveFailed => store?.Error != null;
        internal int Generation => generation;

        private LayerManager _layerManager;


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
            if (running) return;
            try
            {
                store = new ProfileStore(Application.persistentDataPath);
                try { store.ImportLegacy(Path.GetDirectoryName(typeof(ModBehaviour).Assembly.Location)); }
                catch (Exception ex) { Debug.LogWarning("[BossLiveMapMod] Config migration: " + ex.Message); }
                ModConfig.Load(store.DirectoryPath);
                ShowNearbyEnemies = ModConfig.ShowNearbyEnemies;
                Options = store.Load();
                if (SaveFailed) Debug.LogWarning("[BossLiveMapMod] Settings: " + store.Error);
                running = true;
                LocalizationManager.OnSetLanguage += LanguageChanged;
                SceneLoader.onStartedLoadingScene += BeforeLoad;
                MultiSceneCore.OnSubSceneWillBeUnloaded += OnRegionChanged;
                MultiSceneCore.OnSubSceneLoaded += OnRegionChanged;
                StartMode(Options?.Enabled == true);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BossLiveMapMod] Initialization failed: " + ex);
                OnDisable();
            }
        }

        private static Preferences ClassicDefaults() => new Preferences {
            BossList = ModConfig.ShowBossList, Markers = ModConfig.ShowMarkers,
            Names = ModConfig.ShowMarkerNames, Live = ModConfig.ShowLivePositions,
            Mobs = ModConfig.ShowAllEnemies, Nearby = ModConfig.ShowNearbyOnly,
            Opacity = Mathf.RoundToInt(ModConfig.Transparency * 100),
            TextSize = Mathf.RoundToInt(ModConfig.BossFontScale * 100)
        };

        internal void ResetToClassic()
        {
            Options = ClassicDefaults();
            Options.Enabled = true;
            Changed();
        }

        internal void Changed()
        {
            generation++;
            needsSave = true;
            saveAt = Time.unscaledTime + .35f;
        }

        private void Flush()
        {
            if (!needsSave || Options == null) return;
            needsSave = false;
            if (!store.Save(Options))
                Debug.LogWarning("[BossLiveMapMod] Changes are in memory only: " + store.Error);
            modern?.RefreshSaveStatus();
        }

        private void OnApplicationQuit() => Flush();

        private void OnDisable()
        {
            running = false;
            switchRequested = false;
            LocalizationManager.OnSetLanguage -= LanguageChanged;
            SceneLoader.onStartedLoadingScene -= BeforeLoad;
            MultiSceneCore.OnSubSceneWillBeUnloaded -= OnRegionChanged;
            MultiSceneCore.OnSubSceneLoaded -= OnRegionChanged;
            regionChanged = false;
            Flush();
            StopMode();
            ModConfig.StopWatching();
            Ui.Release();
        }

        private void StartMode(bool enabled)
        {
            if (enabled) modern = new FastMap(this);
            else
            {
                _layerManager = new LayerManager();
                _layerManager.Initialize();
            }
        }

        private void StopMode()
        {
            CloseView();
            switcher?.Dispose();
            switcher = null;
            MapViewUI.Remove();
            _layerManager?.Destroy();
            _layerManager = null;
            modern?.Dispose();
            modern = null;
        }

        private void CloseView()
        {
            openView = null;
            centerAfterTeleport = null;
            switcher?.Hide();
            modern?.Close();
            Flush();
        }

        private void BeforeLoad(SceneLoadingContext _)
        {
            CloseView();
            modern?.ResetLevel();
        }

        private void OnRegionChanged(MultiSceneCore core, Scene _)
        {
            if (core != MultiSceneCore.Instance) return;
            // Never unregister POIs while native scene callbacks enumerate them.
            regionChanged = true;
            if (openView != null && View.ActiveView == openView) centerAfterTeleport = openView;
        }

        private void LanguageChanged(SystemLanguage _)
        {
            switcher?.Refresh();
            modern?.SetLanguage();
        }

        private void RequestSwitch(bool value)
        {
            requestedMode = value;
            switchRequested = true;
        }

        private void Update()
        {
            if (!running) return;
            try
            {
                if (ModConfig.HasPendingUpdate)
                {
                    ModConfig.ApplyPendingChanges();
                    ShowNearbyEnemies = ModConfig.ShowNearbyEnemies;
                    generation++;
                }
                if (switchRequested)
                {
                    switchRequested = false;
                    if (requestedMode != (modern != null))
                    {
                        StopMode();
                        if (Options == null) Options = ClassicDefaults();
                        Options.Enabled = requestedMode;
                        Changed();
                        Flush();
                        StartMode(requestedMode);
                    }
                }

                if (needsSave && Time.unscaledTime >= saveAt) Flush();
                if (regionChanged)
                {
                    regionChanged = false;
                    _layerManager?.ClearMap();
                    modern?.ResetLevel();
                }
                var map = View.ActiveView as MiniMapView;
                if (map == null || SceneLoader.IsSceneLoading)
                {
                    if (!ReferenceEquals(openView, null)) CloseView();
                    _layerManager?.Update(Time.unscaledDeltaTime);
                    return;
                }
                if (MultiSceneCore.Instance != null && MultiSceneCore.Instance.IsLoading) return;
                if (centerAfterTeleport != null)
                {
                    // LoadAndTeleport places the player after the loaded event.
                    // Recenter only a view that remained open across this transfer.
                    var previousView = centerAfterTeleport;
                    centerAfterTeleport = null;
                    if (map == previousView)
                    {
                        // Use the same map and POI refresh as a normal map open.
                        // This also replaces the old floor's native exit pins.
                        map.LoadCurrent();
                        map.CeneterPlayer();
                    }
                }
                if (map != openView)
                {
                    if (!ReferenceEquals(openView, null)) CloseView();
                    openView = map;
                    if (modern == null) MapViewUI.Ensure();
                    else modern.Open(map);
                    if (switcher == null || !switcher.BelongsTo(map))
                    {
                        switcher?.Dispose();
                        switcher = new ModeSwitch(map, modern != null, RequestSwitch);
                    }
                    switcher.Show();
                }
                switcher?.CheckResolution();
                if (modern != null) modern.Tick();
                else _layerManager.Update(Time.unscaledDeltaTime);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BossLiveMapMod] Map update failed: " + ex);
                if (modern != null) RequestSwitch(false);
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
