using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using Duckov.Scenes;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BossLiveMapMod.V2
{
    // One group for all presets sharing a localization ID. A single ID can
    // represent both an ordinary enemy and a boss in different encounters.
    internal sealed class Kind
    {
        public readonly string Key;
        public string Name;
        public CharacterRandomPreset Preset;
        public bool HasBoss, HasMob;
        public int BossCount, MobCount;
        public int Count => BossCount + MobCount;
        public Actor Sample;

        public Kind(string key, CharacterRandomPreset preset)
        {
            Key = key;
            Preset = preset;
            Relabel();
        }

        public void Relabel()
        {
            var name = Preset != null ? Preset.DisplayName : null;
            if (Key == "preset:PetPreset_NormalPet") { Name = Ui.Text("宠物", "Pet"); return; }
            Name = !string.IsNullOrWhiteSpace(name) ? name :
                Key.StartsWith("preset:", StringComparison.Ordinal) ? Key.Substring(7) : Key;
        }

        public bool Matches(Rule rule, bool boss, bool local)
        {
            if (rule?.Role == Rule.Boss) return boss;
            if (rule?.Role == Rule.Mob) return !boss;
            return local ? (boss ? BossCount > 0 : MobCount > 0) : (boss ? HasBoss : HasMob || !HasBoss);
        }
    }

    internal sealed class Actor
    {
        public CharacterMainControl Character;
        public Transform Transform;
        public Health Health;
        public Kind Kind;
        public CharacterRandomPreset Preset;
        public string Prefab;
        public int Id;
        public bool NativeBoss, Preexisting, Dead, Special;
        public bool Boss, Awake, Loot;
        public TeamRelation Relation;
        public Rule Override;
        public Sprite Icon;
        public Color Tint;
        public Marker Marker;
        internal Equipment Gear;
        internal void ReleaseGear()
        {
            Gear?.Release();
            Gear = null;
        }
        public Vector3 Position;
        private Inventory inventory;
        private int threshold;
        private bool lootDirty = true, valuable;
        private float refreshLoot;
        private readonly Action<Inventory, int> changed;
        public Actor() { changed = InventoryChanged; }
        private void InventoryChanged(Inventory _, int __) => lootDirty = true;

        internal bool HasValuables(int limit, float now)
        {
            if (limit <= 0) return false;
            var item = Character.CharacterItem;
            var next = item == null ? null : item.Inventory;
            if (next != inventory)
            {
                ReleaseInventory();
                inventory = next;
                if (inventory != null) inventory.onContentChanged += changed;
            }
            if (inventory == null) return false;
            if (threshold == limit && !lootDirty && now < refreshLoot) return valuable;

            // The inventory notifies on add, remove and stack changes. The
            // staggered recheck also handles third-party edits to item values.
            lootDirty = false;
            threshold = limit;
            refreshLoot = now + 6f + (Id & 15) * .25f;
            long total = 0;
            var contents = inventory.Content;
            for (int i = 0; i < contents.Count; i++)
            {
                var entry = contents[i];
                if (entry == null) continue;
                int value = entry.Value;
                if (value <= 0) continue;
                total += (long)value * Math.Max(1, entry.StackCount);
                if (total >= limit) break;
            }
            return valuable = total >= limit;
        }

        internal void ReleaseInventory()
        {
            if (inventory != null) inventory.onContentChanged -= changed;
            inventory = null;
            lootDirty = true;
        }
    }

    internal sealed class Roster : IDisposable
    {
        private readonly Dictionary<int, Actor> byId = new Dictionary<int, Actor>();
        private readonly Dictionary<string, Kind> byKey = new Dictionary<string, Kind>(StringComparer.Ordinal);
        private readonly List<GameObject> roots = new List<GameObject>(128);
        internal readonly List<Actor> Actors = new List<Actor>(128);
        internal readonly List<Kind> Kinds = new List<Kind>(128);
        private readonly HashSet<string> special = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal MapZone Zone { get; private set; }
        internal WorldItems World { get; private set; }
        private Transform sceneRoot => Zone.LocalRoot;
        private Transform sharedRoot => Zone.SharedRoot;
        private Scene scene;
        private Scene? main;
        private bool loadedCatalog;
        private int childCount, sharedChildren, rootCount, mainCount;
        private float rescanAt, rootRefresh;
        internal bool Dirty { get; set; }
        internal bool Listening { get; set; } = true;
        private bool compact;
        internal int Revision { get; private set; }
        internal int Scans { get; private set; }

        internal void Initialize(Scene active)
        {
            scene = active;
            main = MultiSceneCore.MainScene;
            Zone = new MapZone(active);
            World = new WorldItems(Zone);
            Health.OnDead += Died;
            Health.OnRequestHealthBar += Noticed;
            ReadSpecial();
            if (sceneRoot == null)
            {
                // A standalone/custom scene may have no multi-scene grouping.
                foreach (var c in Object.FindObjectsByType<CharacterMainControl>(FindObjectsSortMode.None))
                    Consider(c);
            }
            Scan(true);
        }

        internal void ReadSpecial()
        {
            special.Clear();
            try
            {
                string path = System.IO.Path.Combine(ModConfig.DirectoryPath, "special_presets.txt");
                if (System.IO.File.Exists(path))
                    foreach (string raw in System.IO.File.ReadLines(path))
                    {
                        string s = raw.Trim();
                        if (s.Length > 0 && !s.StartsWith("#", StringComparison.Ordinal)) special.Add(s);
                    }
            }
            catch (Exception e) { Debug.LogWarning("[BossLiveMapMod] Special list: " + e.Message); }
            foreach (var a in Actors) a.Special = special.Contains(a.Prefab);
            Dirty = true;
        }

        private void Noticed(Health health)
        {
            if (!Listening || health == null || health.IsDead) return;
            var c = health.TryGetCharacter();
            if (c != null && c.characterPreset != null && c.gameObject.activeInHierarchy) Consider(c);
        }

        private void Died(Health health, DamageInfo _)
        {
            if (health == null) return;
            var c = health.TryGetCharacter();
            if (c != null && byId.TryGetValue(c.GetInstanceID(), out var actor)) MarkDead(actor);
        }

        // SetRelatedScene parents actors directly under their subscene.
        // Walking descendants here visits every bone, item and effect on a
        // character. Only inspect direct children, including sleeping AI.
        internal void Scan(bool force)
        {
            float now = Time.unscaledTime;
            int children = sceneRoot == null ? 0 : sceneRoot.childCount;
            int common = sharedRoot == null ? 0 : sharedRoot.childCount;
            if (force || children != childCount || common != sharedChildren || now >= rescanAt)
            {
                childCount = children;
                sharedChildren = common;
                rescanAt = now + 3f;
                Scans++;
                VisitChildren(sceneRoot, children);
                VisitChildren(sharedRoot, common);
            }
            if (!force && now < rootRefresh) return;
            rootRefresh = now + 2f;
            int count = scene.isLoaded ? scene.rootCount : 0;
            int shared = main.HasValue && main.Value.isLoaded ? main.Value.rootCount : 0;
            if (force || count != rootCount) ReadRoots(scene);
            if (main.HasValue && main.Value != scene && (force || shared != mainCount)) ReadRoots(main.Value);
            rootCount = count;
            mainCount = shared;
        }

        private void VisitChildren(Transform parent, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var t = parent.GetChild(i);
                if (t.TryGetComponent(out CharacterMainControl c)) Consider(c);
                else if (World.Active) World.Visit(t);
            }
        }

        private void ReadRoots(Scene s)
        {
            if (!s.isLoaded) return;
            s.GetRootGameObjects(roots);
            foreach (var root in roots)
                if (root != null && root.activeInHierarchy && root.TryGetComponent(out CharacterMainControl character))
                    Consider(character);
            // Standalone scenes may not have the game's usual grouping.
            if (World.Active && sceneRoot == null)
                foreach (var root in roots) if (root != null) World.Visit(root.transform);
            roots.Clear();
        }

        private Kind Resolve(CharacterRandomPreset preset, string key)
        {
            if (key == null) return null;
            if (!byKey.TryGetValue(key, out var type))
            {
                type = new Kind(key, preset);
                byKey.Add(key, type);
                Kinds.Add(type);
                Revision++;
            }
            if (preset != null)
            {
                if (type.Preset == null) { type.Preset = preset; type.Relabel(); }
                if (preset.isBoss) type.HasBoss = true;
                else type.HasMob = true;
            }
            return type;
        }

        internal void LoadCatalog(Preferences options)
        {
            if (!loadedCatalog)
            {
                loadedCatalog = true;
                // ScriptableObjects are enumerated only on demand, including
                // types not yet encountered on this map. No assets are exported.
                foreach (var preset in Resources.FindObjectsOfTypeAll<CharacterRandomPreset>())
                {
                    if (preset == null || string.IsNullOrWhiteSpace(preset.nameKey)) continue;
                    Resolve(preset, Identity.Key(preset.nameKey, preset.name));
                }
            }
            foreach (var pair in options.Rules) Resolve(null, pair.Key);
            Revision++;
        }

        private void Consider(CharacterMainControl c)
        {
            if (c == null) return;
            int id = c.GetInstanceID();
            if (byId.TryGetValue(id, out var old) && ReferenceEquals(c, old.Character)) return;
            if (c.IsMainCharacter || c.Health == null || c.Health.IsDead || !c.gameObject.scene.isLoaded) return;
            // Health-bar events and ungrouped actors bypass VisitChildren.
            if (!Zone.Includes(c.transform)) return;
            var preset = c.characterPreset;
            if (preset == null) return; // possible mid-spawn, picked up by the next reconciliation
            string prefab = preset.name;
            var kind = Resolve(preset, Identity.Key(preset.nameKey, prefab));
            if (kind == null) return;
            var a = new Actor {
                Id = id, Character = c, Transform = c.transform, Health = c.Health, Preset = preset,
                NativeBoss = c.isBossCharacter, Prefab = prefab, Kind = kind,
                Special = special.Contains(prefab), Preexisting = c.GetComponent<SimplePointOfInterest>() != null
            };
            Actors.Add(a);
            byId[id] = a;
            Count(a, 1);
            Dirty = true;
        }

        private void Count(Actor a, int delta)
        {
            var k = a.Kind;
            if (a.NativeBoss) k.BossCount += delta;
            else k.MobCount += delta;
            if (delta > 0 && k.Sample == null) k.Sample = a;
            else if (delta < 0 && a == k.Sample)
            {
                k.Sample = null;
                foreach (var candidate in Actors)
                    if (candidate != a && candidate.Kind == k && !candidate.Dead) { k.Sample = candidate; break; }
            }
            Revision++;
        }

        internal void MarkDead(Actor a)
        {
            if (a.Dead) return;
            a.Dead = true;
            compact = true;
            a.ReleaseGear();
            a.ReleaseInventory();
            if (byId.TryGetValue(a.Id, out var current) && a == current) byId.Remove(a.Id);
            Count(a, -1);
            // A crossed-out boss line only needs the immutable display data.
            a.Character = null;
            a.Transform = null;
            a.Health = null;
            a.Icon = null;
            Dirty = true;
        }

        internal void Forget(Actor a)
        {
            // An actor moved to another region is not a dead boss here.
            MarkDead(a);
            a.Boss = a.Special = false;
        }

        internal void TrimDead()
        {
            if (!compact) return;
            // Do this after the pin was returned to the pool, never from
            // the game's damage callback while the roster might be iterating.
            Actors.RemoveAll(a => a.Dead && !a.Boss && !a.Special);
            compact = false;
        }

        internal void UpdateRole(Actor a)
        {
            if (a.NativeBoss == a.Character.isBossCharacter) return;
            Count(a, -1);
            a.NativeBoss = !a.NativeBoss;
            Count(a, 1);
        }

        internal void Relabel()
        {
            foreach (var type in Kinds) type.Relabel();
            Dirty = true;
            Revision++;
        }

        public void Dispose()
        {
            Health.OnDead -= Died;
            Health.OnRequestHealthBar -= Noticed;
            foreach (var a in Actors) { a.ReleaseGear(); a.ReleaseInventory(); }
            World?.Dispose();
            Actors.Clear();
            byKey.Clear();
            byId.Clear();
            Kinds.Clear();
            Zone = null;
        }
    }
}
