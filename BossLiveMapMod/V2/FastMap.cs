using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossLiveMapMod.V2
{
    internal sealed class FastMap : IDisposable
    {
        internal readonly ModBehaviour Owner;
        internal Preferences Options => Owner.Options;
        internal Roster Index { get; private set; }
        internal readonly Portraits Photos = new Portraits();
        internal readonly List<Actor> List = new List<Actor>();
        private readonly List<Actor> visible = new List<Actor>(128);
        private readonly Dictionary<string, Sprite> symbols = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        internal readonly List<Sprite> Icons = new List<Sprite>();
        internal int Markers => layer?.Active ?? 0;
        internal int Created => layer?.Created ?? 0;
        private MiniMapView view;
        private bool open, first, sceneDirty, redraw;
        private MarkerLayer layer;
        private Panel panel;
        private ItemTracker tracker;
        internal ItemTracker Items => tracker ?? (tracker = new ItemTracker(layer, (RectTransform)view.transform, Options));
        internal int MatchedItems => tracker?.Matched ?? 0;
        internal int MatchedAt(Source source) => tracker?.BySource[(int)source] ?? 0;
        internal void RequestRefresh() => redraw = true;
        private int lastGeneration = -1, lastRoster = -1;
        private float nextCheck, nextMove, nextGeometry, nextLabelPass;
        private readonly LabelGrid labels = new LabelGrid();
        private bool labelsDirty;
        private string activeId;


        internal FastMap(ModBehaviour owner)
        {
            Owner = owner;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnSceneChanged(Scene from, Scene to) => sceneDirty = true;

        public void Open(MiniMapView map)
        {
            if (view != map)
            {
                ResetLevel();
                view = map;
            }
            open = true;
            first = true;
            if (Index != null) { Index.Listening = true; Index.ReadSpecial(); }
            UIInputManager.OnCancelEarly -= Cancel;
            UIInputManager.OnCancelEarly += Cancel;
        }

        private void Cancel(UIInputEventData data)
        {
            if (data.Used || panel == null || !panel.Editing) return;
            data.Use();
            panel.Back();
        }

        public void Close()
        {
            UIInputManager.OnCancelEarly -= Cancel;
            open = false;
            if (Index != null) Index.Listening = false;
            panel?.Hide();
            tracker?.HideHint();
            layer?.Suspend();
        }

        public void ResetLevel()
        {
            panel?.Dispose();
            panel = null;
            tracker?.Dispose();
            tracker = null;
            layer?.Dispose();
            layer = null;
            Index?.Dispose();
            Index = null;
            Photos.Dispose();
            visible.Clear();
            List.Clear();
            symbols.Clear();
            Icons.Clear();
            sceneDirty = false;
            lastGeneration = lastRoster = -1;
            activeId = null;
        }

        public void Dispose()
        {
            Close();
            SceneManager.activeSceneChanged -= OnSceneChanged;
            ResetLevel();
            view = null;
        }

        internal void SetLanguage()
        {
            Index?.Relabel();
            tracker?.HideHint();
            panel?.Dispose();
            panel = null;
            redraw = true;
        }

        internal void RefreshSaveStatus() => panel?.UpdateStatus();

        private bool Prepare()
        {
            if (sceneDirty || Index == null)
            {
                Scene active = MultiSceneCore.ActiveSubScene ?? SceneManager.GetActiveScene();
                if (!active.isLoaded) return false;
                ResetLevel();
                Index = new Roster();
                Index.Initialize(active);
                activeId = Index.Zone.Id ?? SceneInfoCollection.GetSceneID(active.buildIndex);
                layer = new MarkerLayer(view);
                var icons = MapMarkerManager.Icons;
                if (icons != null)
                    foreach (var icon in icons)
                        if (icon != null)
                        {
                            Icons.Add(icon);
                            symbols[Rule.Mark + icon.name] = icon;
                        }
                first = true;
            }

            if (panel == null) { panel = new Panel(this, view); first = true; }
            if (first)
            {
                layer.Bind(activeId);
                panel.Show();
                nextMove = nextCheck = nextGeometry = 0;
                redraw = true;
            }
            return true;
        }

        public void Tick()
        {
            if (!open || view == null || !LevelManager.LevelInited) return;
            if (MultiSceneCore.Instance != null && MultiSceneCore.Instance.IsLoading) return;
            if (!Prepare()) return;
            float now = Time.unscaledTime;
            if (now >= nextGeometry)
            {
                nextGeometry = now + .25f;
                if (!layer.Ready) layer.Bind(activeId);
                layer.Resized();
                panel.Fit();
            }
            if (Photos.Pending != 0 && Photos.Process(now)) redraw = true;
            bool changed = first || redraw || lastGeneration != Owner.Generation || Index.Dirty;
            bool heartbeat = now >= nextCheck;
            if (changed || heartbeat)
            {
                if (now >= nextCheck)
                {
                    nextCheck = now + .35f;
                    Index.Scan(false);
                }
                Refresh(now, changed || Index.Dirty);
            }

            bool project = layer.Project();
            bool move = Options.Live && now >= nextMove;
            if (project || move || first || heartbeat && Options.Live)
            {
                if (move) nextMove = now + .05f;
                for (int i = 0; i < visible.Count; i++)
                {
                    var a = visible[i];
                    if (!project && !first && !heartbeat && !a.Awake) continue;
                    if (move || first || heartbeat && Options.Live)
                    {
                        if (a.Transform == null) continue;
                        var p = a.Transform.position;
                        if (!first && !project && (p - a.Position).sqrMagnitude < .0004f) continue;
                        a.Position = p;
                    }
                    if (layer.Place(a)) labelsDirty = true;
                }
            }
            if (tracker != null)
            {
                if (tracker.Art.Pending > 0) tracker.Art.Process();
                if (tracker.UpdatePositions(project || first, move || heartbeat && Options.Live)) labelsDirty = true;
                tracker.Point(now, visible, panel);
            }
            if (Options.Names && Options.Declutter && labelsDirty && (changed || project || now >= nextLabelPass))
            {
                nextLabelPass = now + .15f;
                labelsDirty = false;
                labels.Clear();
                tracker?.Reserve(labels);
                foreach (var a in visible) a.Marker.Reserve(labels);
                // Prefer a boss caption if two names compete for the same space.
                foreach (var a in visible) if (a.Boss) a.Marker.Arrange(labels);
                foreach (var a in visible) if (!a.Boss) a.Marker.Arrange(labels);
            }
            panel.Distances(now);
            first = false;
        }

        private static TeamRelation Relation(Teams team, Teams player)
        {
            if (team == player) return TeamRelation.SameTeam;
            if (team == Teams.middle || team == Teams.all || player == Teams.middle || player == Teams.all)
                return TeamRelation.Neutral;
            return TeamRelation.Hostile;
        }

        private void Refresh(float now, bool changed)
        {
            var p = Options;
            var player = CharacterMainControl.Main;
            var level = LevelManager.Instance;
            var pet = level != null ? level.PetCharacter : null;
            var team = player == null ? Teams.player : player.Team;
            var playerPos = player == null ? Vector3.zero : player.transform.position;
            bool listDirty = changed;
            var actors = Index.Actors;
            int previous = visible.Count;
            visible.Clear();
            List.Clear();
            int threshold = ModConfig.HighValueLootThreshold;
            bool inspect = panel.InspectingItems;
            bool itemPins = p.DrawItems && layer.Ready;
            bool gears = p.DrawCharacters && p.WeaponIcons && layer.Ready;
            bool needItems = inspect || itemPins;
            if (needItems || gears || tracker != null) Items.Begin(p, inspect, first, player, pet);
            Index.World.Bind(needItems && (inspect || p.GroundItems), needItems && (inspect || p.BoxItems), first);

            for (int i = 0; i < actors.Count; i++)
            {
                Actor a = actors[i];
                bool style = changed;
                if (!a.Dead)
                {
                    if (a.Character == null || a.Health == null || a.Health.IsDead)
                        Index.MarkDead(a);
                    else if (Index.Zone.Subdivided && !Index.Zone.Includes(a.Transform))
                    {
                        layer.Hide(a);
                        Index.Forget(a);
                        continue;
                    }
                    else
                    {
                        a.Awake = a.Character.gameObject.activeInHierarchy;
                        if (a.NativeBoss != a.Character.isBossCharacter) { Index.UpdateRole(a); listDirty = true; }
                        var relation = Relation(a.Character.Team, team);
                        if (relation != a.Relation) { a.Relation = relation; listDirty = style = true; }
                    }
                }
                if (changed || lastRoster != Index.Revision) a.Override = p.Get(a.Kind.Key);
                bool boss = a.Override?.IsBoss(a.NativeBoss) ?? a.NativeBoss;
                if (a.Boss != boss) { a.Boss = boss; listDirty = style = true; }
                bool hostile = a.Relation == TeamRelation.Hostile;
                bool near = !p.Nearby || boss || a.Dead ||
                    (player != null && (a.Transform.position - playerPos).sqrMagnitude <= 10000f);
                bool eligible = p.Allows(boss, hostile, a.Override, near);
                if (!p.ItemView && p.BossList && eligible && (boss || a.Special && a.Override?.Role != Rule.Mob)) List.Add(a);

                bool pin = p.DrawCharacters && eligible && layer.Ready && !a.Preexisting && !a.Dead && a.Character != player;
                // Keep the pet's normal character pin, but never substitute
                // personal weapons or register the pet as a source of loot.
                bool personal = a.Character == player || a.Character == pet;
                bool carrier = !a.Dead && !a.Preexisting && !personal &&
                    (a.NativeBoss || a.Relation != TeamRelation.SameTeam);
                bool bag = carrier && tracker != null && tracker.Carriers;
                bool hands = gears && pin && !personal;
                if (bag || hands)
                {
                    if (a.Gear == null) a.Gear = new Equipment(a.Character);
                    if (a.Gear.Read(hands, bag, tracker.Colors, now, first)) style = labelsDirty = true;
                }
                else if (a.Gear != null)
                {
                    a.ReleaseGear();
                    style = true;
                }
                if (!pin)
                {
                    if (a.Marker != null) layer.Hide(a);
                    if (bag) tracker.Register(a.Id, a.Transform, Source.Carrier, a.Gear.Contents, a);
                    continue;
                }

                bool armed = gears && a.Gear?.Weapon.Sprite != null;
                bool loot = !personal && !armed && hostile && !boss && a.HasValuables(threshold, now);
                if (style || a.Marker == null || a.Loot != loot)
                {
                    a.Loot = loot;
                    var role = boss ? CharacterRole.Boss : CharacterRole.NonBoss;
                    var tint = loot ? new Color(1f, .84f, 0) : MarkerVisuals.GetMarkerColor(role, a.Relation);
                    tint.a = p.Opacity / 100f;
                    bool photo = false;
                    var icon = armed ? a.Gear.Weapon.Sprite : IconFor(a, loot, out photo);
                    a.Icon = icon;
                    a.Tint = tint;
                    layer.Show(a, icon, tint, photo, p, tracker);
                }
                if (a.Marker != null) visible.Add(a);
                if (bag) tracker.Register(a.Id, a.Transform, Source.Carrier, a.Gear.Contents, a);
            }

            if (tracker != null)
            {
                if (Index.World.Active) Index.World.Read(tracker, now, first);
                if (tracker.End()) listDirty = true;
            }
            if (listDirty || Index.Dirty || previous != visible.Count || lastRoster != Index.Revision)
            {
                labelsDirty = true;
                panel.Refresh();
            }
            Index.TrimDead();
            lastRoster = Index.Revision;
            lastGeneration = Owner.Generation;
            Index.Dirty = false;
            redraw = false;
        }

        public Sprite Choice(Kind kind, string key)
        {
            if (kind == null || key == null) return null;
            if (key == Rule.Face || key == Rule.Body) return Photos.Request(kind, key == Rule.Face);
            if (key == Rule.Badge)
            {
                var preset = kind.Sample?.Preset ?? kind.Preset;
                if (preset != null)
                    try { return preset.GetCharacterIcon(); }
                    catch (ArgumentOutOfRangeException) { return null; }
                return null;
            }
            return symbols.TryGetValue(key, out var icon) ? icon : null;
        }

        internal Sprite Example(Kind kind, string icon)
        {
            var custom = Choice(kind, icon);
            if (custom != null) return custom;
            bool boss = Options.Get(kind.Key)?.IsBoss(kind.Sample?.NativeBoss ?? kind.HasBoss)
                ?? kind.Sample?.NativeBoss ?? kind.HasBoss;
            return MarkerVisuals.GetMarkerIcon(boss ? CharacterRole.Boss : CharacterRole.NonBoss,
                kind.Sample?.Relation ?? TeamRelation.Hostile);
        }

        private Sprite IconFor(Actor a, bool loot, out bool photo)
        {
            photo = false;
            var key = a.Override?.Icon;
            if (key != null && key != Rule.Auto)
            {
                var custom = Choice(a.Kind, key);
                if (custom != null)
                {
                    photo = key == Rule.Face || key == Rule.Body;
                    return custom;
                }
            }
            var icons = MapMarkerManager.Icons;
            if (loot && icons != null && icons.Count > 7 && icons[7] != null) return icons[7];
            return MarkerVisuals.GetMarkerIcon(a.Boss ? CharacterRole.Boss : CharacterRole.NonBoss, a.Relation);
        }
    }
}
