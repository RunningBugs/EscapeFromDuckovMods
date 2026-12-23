using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// Abstract base class for layers that create map markers for characters.
    /// Provides common marker management functionality.
    /// </summary>
    public abstract class BaseMapLayer : IMapLayer
    {
        protected readonly Dictionary<CharacterMainControl, MarkerData> _markers = new Dictionary<CharacterMainControl, MarkerData>();
        protected LayerContext _context;
        protected bool _isInitialized;
        protected bool _wasEnabled;

        public abstract string LayerName { get; }
        public abstract bool IsEnabled { get; }
        public abstract int Priority { get; }

        public virtual void Initialize(LayerContext context)
        {
            if (_isInitialized)
                return;

            _context = context;

            // Subscribe to character lifecycle events
            CharacterLifecycleEvents.OnCharacterSpawned += OnCharacterSpawned;
            CharacterLifecycleEvents.OnCharacterDestroyed += OnCharacterDestroyed;

            _isInitialized = true;
        }

        private float nextRefresh;
        private readonly List<CharacterMainControl> stale = new List<CharacterMainControl>();

        public virtual void OnMapOpened()
        {
            _wasEnabled = false;
            nextRefresh = 0;
        }

        public virtual void OnMapClosed()
        {
            foreach (var marker in _markers.Values) DestroyMarker(marker);
            _markers.Clear();
            stale.Clear();
            _wasEnabled = false;
        }

        public virtual void Update(float deltaTime)
        {
            if (!_context.IsMapActive || !IsEnabled)
            {
                if (_wasEnabled || _markers.Count != 0) OnMapClosed();
                return;
            }

            // Eligibility can change without a spawn event (team changes, walking
            // into range, loot changes, a newly enabled filter or a dead actor).
            if (!_wasEnabled || Time.unscaledTime >= nextRefresh)
            {
                _wasEnabled = true;
                nextRefresh = Time.unscaledTime + 0.4f;
                ScanExistingCharacters();
            }
            UpdateMarkerPositions();
        }

        protected virtual void ScanExistingCharacters()
        {
            stale.Clear();
            foreach (var pair in _markers)
            {
                var character = pair.Key;
                var marker = pair.Value;
                if (character == null || marker.MarkerObject == null || marker.Poi == null ||
                    character.Health == null || character.Health.IsDead || !ShouldTrackCharacter(character))
                {
                    stale.Add(character);
                    continue;
                }
                string label = GetDisplayName(character);
                bool renamed = marker.DisplayName != label;
                marker.DisplayName = label;
                UpdateMarkerVisuals(marker, renamed);
            }
            foreach (var character in stale) OnCharacterDestroyed(character);
            stale.Clear();
            foreach (var character in _context.SpawnMonitor.TrackedCharacters)
                if (character != null && !_markers.ContainsKey(character) && ShouldTrackCharacter(character))
                    CreateMarker(character);
        }

        public virtual void Destroy()
        {
            // Unsubscribe from events
            CharacterLifecycleEvents.OnCharacterSpawned -= OnCharacterSpawned;
            CharacterLifecycleEvents.OnCharacterDestroyed -= OnCharacterDestroyed;

            // Destroy all markers
            foreach (var marker in _markers.Values)
            {
                DestroyMarker(marker);
            }

            _markers.Clear();
            _isInitialized = false;
        }

        /// <summary>
        /// Determines if a character should be tracked by this layer.
        /// Override this in derived classes to implement filtering logic.
        /// </summary>
        protected abstract bool ShouldTrackCharacter(CharacterMainControl character);

        /// <summary>
        /// Get the marker color for a character. Override in derived classes.
        /// </summary>
        protected abstract Color GetMarkerColor(CharacterMainControl character);

        /// <summary>
        /// Get the marker icon for a character. Override in derived classes.
        /// </summary>
        protected abstract Sprite GetMarkerIcon(CharacterMainControl character);

        /// <summary>
        /// Get the display name for a character. Can be overridden.
        /// </summary>
        protected virtual string GetDisplayName(CharacterMainControl character)
        {
            if (!ModConfig.ShowMarkerNames)
                return string.Empty;

            if (character == null)
                return string.Empty;

            try
            {
                var preset = character.characterPreset;
                if (preset != null)
                {
                    return preset.DisplayName ?? string.Empty;
                }
            }
            catch { }

            return string.Empty;
        }

        /// <summary>
        /// Called when a character spawns. Creates a marker if appropriate.
        /// </summary>
        private void OnCharacterSpawned(CharacterMainControl character)
        {
            if (!IsEnabled || !_context.IsMapActive)
                return;

            if (!ShouldTrackCharacter(character))
                return;

            CreateMarker(character);
        }

        /// <summary>
        /// Called when a character is destroyed. Removes the marker.
        /// </summary>
        private void OnCharacterDestroyed(CharacterMainControl character)
        {
            if (!ReferenceEquals(character, null) && _markers.TryGetValue(character, out var marker))
            {
                DestroyMarker(marker);
                _markers.Remove(character);
            }
        }

        /// <summary>
        /// Create a marker for a character.
        /// </summary>
        protected virtual void CreateMarker(CharacterMainControl character)
        {
            if (character == null)
                return;

            // Don't create if marker already exists
            if (_markers.ContainsKey(character))
                return;

            // Don't create markers for characters that already have a POI
            if (character.GetComponent<SimplePointOfInterest>() != null)
                return;

            // Check if character is still valid
            if (character.Health == null || character.Health.IsDead)
                return;

            GameObject markerObject = null;
            try
            {
                var displayName = GetDisplayName(character);
                markerObject = new GameObject($"Marker_{LayerName}:{displayName}");
                markerObject.transform.position = character.transform.position;

                // Move to main scene if multi-scene
                if (MultiSceneCore.MainScene.HasValue && MultiSceneCore.MainScene.Value.isLoaded)
                {
                    SceneManager.MoveGameObjectToScene(markerObject, MultiSceneCore.MainScene.Value);
                }

                var poi = markerObject.AddComponent<SimplePointOfInterest>();

                var marker = new MarkerData
                {
                    Character = character,
                    ZoneId = _context.SpawnMonitor.MarkerSceneId,
                    MarkerObject = markerObject,
                    Poi = poi,
                    DisplayName = displayName,
                    IsActive = true,
                    LastKnownTeam = character.Team
                };

                _markers[character] = marker;

                // Subscribe to team changes
                SubscribeToTeamChanges(marker);

                // Update marker visuals
                UpdateMarkerVisuals(marker, forceUpdate: true);
            }
            catch (Exception ex)
            {
                OnCharacterDestroyed(character);
                if (markerObject != null) UnityEngine.Object.Destroy(markerObject);
                Debug.LogError($"[BossLiveMapMod] {LayerName} failed to create marker: {ex}");
            }
        }

        /// <summary>
        /// Destroy a marker.
        /// </summary>
        protected virtual void DestroyMarker(MarkerData marker)
        {
            if (marker == null)
                return;

            UnsubscribeFromTeamChanges(marker);

            if (marker.Poi != null)
            {
                try
                {
                    PointsOfInterests.Unregister(marker.Poi);
                }
                catch { }
            }

            if (marker.MarkerObject != null)
            {
                try
                {
                    UnityEngine.Object.Destroy(marker.MarkerObject);
                }
                catch { }
            }
        }

        /// <summary>
        /// Update marker positions (when Live is enabled).
        /// </summary>
        protected virtual void UpdateMarkerPositions()
        {
            if (!ModConfig.ShowLivePositions)
                return;

            foreach (var kv in _markers)
            {
                var marker = kv.Value;
                var character = kv.Key;

                if (marker?.MarkerObject == null || character == null)
                    continue;

                try
                {
                    marker.MarkerObject.transform.position = character.transform.position;
                }
                catch { }
            }
        }

        /// <summary>
        /// Update marker visuals (color, icon, name).
        /// </summary>
        protected virtual void UpdateMarkerVisuals(MarkerData marker, bool forceUpdate = false)
        {
            if (marker?.Poi == null || marker.Character == null)
                return;

            try
            {
                var color = GetMarkerColor(marker.Character);
                color.a = ModConfig.Transparency;

                bool colorChanged = forceUpdate || !ColorsApproximatelyEqual(marker.LastAppliedColor, color);

                if (colorChanged || forceUpdate)
                {
                    marker.Poi.Color = color;
                    marker.Poi.ShadowColor = Color.clear;
                    marker.Poi.ShadowDistance = 0f;
                    marker.Poi.Setup(GetMarkerIcon(marker.Character), marker.DisplayName,
                        followActiveScene: string.IsNullOrEmpty(marker.ZoneId), overrideSceneID: marker.ZoneId);
                    marker.Poi.HideIcon = false;
                    marker.LastAppliedColor = color;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BossLiveMapMod] {LayerName} failed to update marker visuals: {ex}");
            }
        }

        /// <summary>
        /// Subscribe to team change events for a character.
        /// </summary>
        protected virtual void SubscribeToTeamChanges(MarkerData marker)
        {
            if (marker?.Character == null)
                return;

            UnsubscribeFromTeamChanges(marker);

            Action<Teams> handler = newTeam => OnTrackedCharacterTeamChanged(marker, newTeam);
            marker.TeamChangedHandler = handler;

            try
            {
                marker.Character.OnTeamChanged += handler;
            }
            catch
            {
                marker.TeamChangedHandler = null;
            }
        }

        /// <summary>
        /// Unsubscribe from team change events.
        /// </summary>
        protected virtual void UnsubscribeFromTeamChanges(MarkerData marker)
        {
            if (marker == null)
                return;

            if (marker.TeamChangedHandler != null && marker.Character != null)
            {
                try
                {
                    marker.Character.OnTeamChanged -= marker.TeamChangedHandler;
                }
                catch { }
            }

            marker.TeamChangedHandler = null;
        }

        /// <summary>
        /// Handle team changes for tracked characters.
        /// </summary>
        protected virtual void OnTrackedCharacterTeamChanged(MarkerData marker, Teams newTeam)
        {
            if (marker?.Character == null)
                return;

            marker.LastKnownTeam = newTeam;

            // Check if we should still track this character after team change
            if (!ShouldTrackCharacter(marker.Character))
            {
                if (_markers.ContainsKey(marker.Character))
                {
                    DestroyMarker(marker);
                    _markers.Remove(marker.Character);
                }
                return;
            }

            // Update marker visuals
            UpdateMarkerVisuals(marker, forceUpdate: true);
        }

        /// <summary>
        /// Helper: Check if two colors are approximately equal.
        /// </summary>
        protected static bool ColorsApproximatelyEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.01f &&
                   Mathf.Abs(a.g - b.g) < 0.01f &&
                   Mathf.Abs(a.b - b.b) < 0.01f &&
                   Mathf.Abs(a.a - b.a) < 0.01f;
        }

        /// <summary>
        /// Get team relation between character and player.
        /// </summary>
        protected virtual TeamRelation GetTeamRelation(CharacterMainControl character)
        {
            if (character == null)
                return TeamRelation.Unknown;

            if (_context.MainCharacter == null)
                return TeamRelation.Hostile;

            var targetTeam = character.Team;
            var playerTeam = _context.PlayerTeam;

            if (targetTeam == playerTeam)
                return TeamRelation.SameTeam;

            if (IsNeutralTeam(targetTeam) || IsNeutralTeam(playerTeam))
                return TeamRelation.Neutral;

            return TeamRelation.Hostile;
        }

        private static bool IsNeutralTeam(Teams team) =>
            team == Teams.middle || team == Teams.all;
    }
}
