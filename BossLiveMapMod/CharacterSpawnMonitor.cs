using System.Collections.Generic;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossLiveMapMod
{
    public class CharacterSpawnMonitor
    {
        private readonly HashSet<CharacterMainControl> tracked = new HashSet<CharacterMainControl>();
        private readonly HashSet<CharacterMainControl> visible = new HashSet<CharacterMainControl>();
        private readonly List<CharacterMainControl> removed = new List<CharacterMainControl>();
        private CharacterSpawnerRoot[] roots;
        private CharacterMainControl[] sceneCharacters;
        private float nextScan;
        private float nextRootRefresh;
        private bool subscribed;
        private MapZone zone;
        internal string MarkerSceneId => zone != null && zone.Subdivided ? zone.Id : null;

        internal bool OutsideZone(CharacterMainControl character) =>
            zone != null && character != null && !zone.Includes(character.transform);

        public IEnumerable<CharacterMainControl> TrackedCharacters => tracked;

        public void Initialize()
        {
            if (subscribed) return;
            Health.OnDead += OnCharacterDead;
            SceneManager.sceneLoaded += SceneAdded;
            SceneManager.sceneUnloaded += SceneRemoved;
            subscribed = true;
        }

        private void SceneAdded(Scene scene, LoadSceneMode mode) => Invalidate();
        private void SceneRemoved(Scene scene) => Invalidate();

        public void Invalidate()
        {
            zone = null;
            roots = null;
            sceneCharacters = null;
            nextScan = nextRootRefresh = 0;
        }

        public void Update(float deltaTime)
        {
            if (Time.unscaledTime < nextScan) return;
            if (MultiSceneCore.Instance != null && MultiSceneCore.Instance.IsLoading) return;
            if (zone == null)
                zone = new MapZone(MultiSceneCore.ActiveSubScene ?? SceneManager.GetActiveScene());
            nextScan = Time.unscaledTime + 0.5f;
            if (roots == null || Time.unscaledTime >= nextRootRefresh)
            {
                roots = Object.FindObjectsOfType<CharacterSpawnerRoot>();
                // Some encounters spawn outside CharacterSpawnerRoot.
                sceneCharacters = Object.FindObjectsOfType<CharacterMainControl>();
                nextRootRefresh = Time.unscaledTime + 4f;
            }

            visible.Clear();
            foreach (var root in roots)
            {
                if (root == null || root.CreatedCharacters == null || !zone.IncludesSpawner(root.RelatedScene))
                    continue;
                foreach (var c in root.CreatedCharacters) Consider(c);
            }
            foreach (var c in sceneCharacters) Consider(c);

            removed.Clear();
            foreach (var c in tracked)
                if (!visible.Contains(c)) removed.Add(c);
            foreach (var c in removed) Remove(c);
            removed.Clear();
            foreach (var c in visible)
                if (tracked.Add(c)) CharacterLifecycleEvents.NotifyCharacterSpawned(c);
        }

        private void Consider(CharacterMainControl c)
        {
            if (c == null || c.IsMainCharacter || c.Health == null || c.Health.IsDead) return;
            // Distant actors can be inactive but still belong to a live spawner.
            if (c.gameObject.scene.isLoaded && zone.Includes(c.transform)) visible.Add(c);
        }

        private void Remove(CharacterMainControl c)
        {
            if (tracked.Remove(c)) CharacterLifecycleEvents.NotifyCharacterDestroyed(c);
        }

        private void OnCharacterDead(Health health, DamageInfo damageInfo)
        {
            if (health == null) return;
            var character = health.TryGetCharacter();
            if (character != null) Remove(character);
        }

        public void Clear()
        {
            foreach (var c in tracked) CharacterLifecycleEvents.NotifyCharacterDestroyed(c);
            tracked.Clear();
            removed.Clear();
            visible.Clear();
            Invalidate();
        }

        public void Destroy()
        {
            if (subscribed)
            {
                Health.OnDead -= OnCharacterDead;
                SceneManager.sceneLoaded -= SceneAdded;
                SceneManager.sceneUnloaded -= SceneRemoved;
                subscribed = false;
            }
            Clear();
        }
    }
}
