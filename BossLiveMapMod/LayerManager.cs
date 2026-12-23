using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BossLiveMapMod.Layers;
using Duckov.MiniMaps.UI;
using Duckov.Scenes;
using Duckov.UI;
using UnityEngine;

namespace BossLiveMapMod
{
    /// <summary>
    /// Manages the lifecycle of all map layers.
    /// Discovers layers via reflection, initializes them, and coordinates their updates.
    /// </summary>
    public class LayerManager
    {
        private readonly List<IMapLayer> _layers = new List<IMapLayer>();
        private readonly LayerContext _context = new LayerContext();
        private CharacterSpawnMonitor _spawnMonitor;
        private bool _initialized;
        private bool _mapActive;

        /// <summary>
        /// Initialize the layer manager and discover all layers.
        /// </summary>
        public void Initialize()
        {
            if (_initialized)
                return;

            try
            {
                // Refresh player context
                _context.RefreshPlayerInfo();

                // Create and initialize the spawn monitor
                _spawnMonitor = new CharacterSpawnMonitor();
                _spawnMonitor.Initialize();

                // Share monitor with layers
                _context.SpawnMonitor = _spawnMonitor;

                // Discover and initialize all layer implementations
                DiscoverAndInitializeLayers();

                // Subscribe to map view changes
                View.OnActiveViewChanged += OnActiveViewChanged;
                SceneLoader.onStartedLoadingScene += OnSceneStartedLoading;

                _initialized = true;
                OnActiveViewChanged();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] LayerManager initialization failed: {ex}");
            }
        }

        /// <summary>
        /// Update all layers and the spawn monitor.
        /// </summary>
        public void Update(float deltaTime)
        {
            if (!_initialized) return;
            // Run outside the view transition callback. Scene and UI events may
            // otherwise modify the POI collection while the game is iterating it.
            if (_mapActive != IsMapOpen()) OnActiveViewChanged();
            if (!_mapActive || SceneLoader.IsSceneLoading) return;

            try
            {
                _context.RefreshPlayerInfo();
                _context.InvalidateLoot();
                _spawnMonitor?.Update(deltaTime);

                // Update all enabled layers
                foreach (var layer in _layers)
                {
                    if (layer != null)
                    {
                        try
                        {
                            layer.Update(deltaTime);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[BossLiveMapMod] Error updating layer '{layer.LayerName}': {ex}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] LayerManager update failed: {ex}");
            }
        }

        /// <summary>
        /// Destroy the layer manager and all layers.
        /// </summary>
        public void Destroy()
        {
            if (!_initialized)
                return;

            try
            {
                // Unsubscribe from events
                View.OnActiveViewChanged -= OnActiveViewChanged;
                SceneLoader.onStartedLoadingScene -= OnSceneStartedLoading;

                // Destroy spawn monitor
                _spawnMonitor?.Destroy();
                _spawnMonitor = null;

                // Destroy all layers
                foreach (var layer in _layers)
                {
                    if (layer != null)
                    {
                        try
                        {
                            layer.Destroy();
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[BossLiveMapMod] Error destroying layer '{layer.LayerName}': {ex}");
                        }
                    }
                }

                _layers.Clear();

                // Clear all event subscriptions
                CharacterLifecycleEvents.ClearAllSubscriptions();

                _initialized = false;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] LayerManager destruction failed: {ex}");
            }
        }

        /// <summary>
        /// Discover all IMapLayer implementations via reflection and initialize them.
        /// </summary>
        private void DiscoverAndInitializeLayers()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var layerTypes = assembly.GetTypes()
                    .Where(t => typeof(IMapLayer).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

                var instances = new List<IMapLayer>();

                foreach (var layerType in layerTypes)
                {
                    try
                    {
                        // Create instance (parameterless constructor required)
                        var layer = (IMapLayer)Activator.CreateInstance(layerType);
                        instances.Add(layer);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[BossLiveMapMod] Failed to instantiate layer '{layerType.Name}': {ex}");
                    }
                }

                // Sort by priority descending (higher priority first)
                instances.Sort((a, b) => b.Priority.CompareTo(a.Priority));

                foreach (var layer in instances)
                {
                    try
                    {
                        layer.Initialize(_context);
                        _layers.Add(layer);

                        Debug.Log($"[BossLiveMapMod] Initialized layer: {layer.LayerName} (Priority: {layer.Priority})");
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[BossLiveMapMod] Failed to initialize layer '{layer.GetType().Name}': {ex}");
                    }
                }

                Debug.Log($"[BossLiveMapMod] Discovered and initialized {_layers.Count} layers");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] Layer discovery failed: {ex}");
            }
        }

        /// <summary>
        /// Handle map view changes (map opened/closed).
        /// </summary>
        private void OnActiveViewChanged()
        {
            bool mapNowActive = IsMapOpen();

            if (mapNowActive && !_mapActive)
            {
                _mapActive = true;
                OnMapOpened();
            }
            else if (!mapNowActive && _mapActive)
            {
                _mapActive = false;
                OnMapClosed();
            }
        }

        /// <summary>
        /// Notify all layers that the map has been opened.
        /// </summary>
        private void OnMapOpened()
        {
            _context.IsMapActive = true;
            _context.RefreshPlayerInfo();
            _spawnMonitor?.Invalidate();

            foreach (var layer in _layers)
            {
                if (layer != null)
                {
                    try
                    {
                        layer.OnMapOpened();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[BossLiveMapMod] Error in layer '{layer.LayerName}' OnMapOpened: {ex}");
                    }
                }
            }
        }

        /// <summary>
        /// Notify all layers that the map has been closed.
        /// </summary>
        private void OnMapClosed()
        {
            _context.IsMapActive = false;

            foreach (var layer in _layers)
            {
                if (layer != null)
                {
                    try
                    {
                        layer.OnMapClosed();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[BossLiveMapMod] Error in layer '{layer.LayerName}' OnMapClosed: {ex}");
                    }
                }
            }
        }

        /// <summary>
        /// Handle scene loading - refresh spawner cache.
        /// </summary>
        private void OnSceneStartedLoading(SceneLoadingContext context) => ClearMap();

        // A subscene teleport does not raise SceneLoader.onStartedLoadingScene.
        // Remove pins, live and struck-out list entries, and the spawner cache
        // as one operation. Update will reopen the layers only when ready.
        internal void ClearMap()
        {
            _mapActive = false;
            OnMapClosed();
            _spawnMonitor?.Clear();
            _context.InvalidateLoot();
            TrackingListLayer.ClearScene();
            MapViewUI.ClearRoster();
        }

        /// <summary>
        /// Check if the map is currently open.
        /// </summary>
        private static bool IsMapOpen()
        {
            return View.ActiveView is MiniMapView map && map != null;
        }
    }
}
