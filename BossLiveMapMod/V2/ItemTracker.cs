using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace BossLiveMapMod.V2
{
    internal sealed class ItemTracker : IDisposable
    {
        internal readonly ItemArt Art = new ItemArt();
        internal readonly ItemColors Colors = new ItemColors();
        internal Dictionary<int, int> Counts { get; private set; } = new Dictionary<int, int>();
        private Dictionary<int, int> previousCounts = new Dictionary<int, int>();
        private readonly Dictionary<int, ItemGroup> active = new Dictionary<int, ItemGroup>();
        private readonly List<int> retired = new List<int>();
        private readonly Stack<ItemGroup> pool = new Stack<ItemGroup>();
        private readonly List<ItemIcon> matches = new List<ItemIcon>(16);
        private readonly HashSet<int> distinct = new HashSet<int>();
        private readonly MarkerLayer layer;
        private Preferences p;
        private int tick;
        private int previous;
        private bool editing, moved, first;
        internal int Matched { get; private set; }
        internal readonly int[] BySource = new int[3];
        private readonly int[] lastSource = new int[3];
        internal bool Carriers { get; private set; }
        internal PersonalInventory Personal { get; private set; }

        private readonly ItemHint hint;
        private float nextHover;
        private ItemGroup expanded;
        internal ItemTracker(MarkerLayer layer, RectTransform view, Preferences options)
        {
            this.layer = layer;
            Colors.Load(options);
            hint = new ItemHint(view);
        }

        internal void Begin(Preferences options, bool inspect, bool reset,
            CharacterMainControl player, CharacterMainControl pet)
        {
            previous = Matched;
            p = options;
            first = reset;
            editing = inspect;
            Carriers = inspect || (p.DrawItems && p.CarriedItems);
            Personal = inspect || p.DrawItems ? new PersonalInventory(player, pet) : default;
            ++tick;
            Matched = 0;
            Array.Copy(BySource,lastSource,3);
            Array.Clear(BySource,0,3);
            if (inspect)
            {
                var old = previousCounts;
                previousCounts = Counts;
                Counts = old;
            }
            Counts.Clear();
        }

        internal void Register(int id, Transform transform, Source source, List<ItemIcon> contents, Actor actor)
        {
            if (contents.Count == 0) return;
            bool allowed = p.TrackItems && (source == Source.Box ? p.BoxItems :
                source == Source.Ground ? p.GroundItems : p.CarriedItems);
            if (!allowed && !editing) return;
            var marker = actor?.Marker;
            bool armed = marker != null && marker.HasWeapon;
            matches.Clear();
            distinct.Clear();
            foreach (var item in contents)
            {
                bool show = allowed && p.ShowsItem(item.Type, item.Grade);
                if (!editing && !show) continue;
                // Do this before deduplication, catalogue counts and Always.
                // A different instance of the same type may still be loot.
                if (item.Instance == null || item.Sprite == null || Personal.Owns(item.Instance) ||
                    !distinct.Add(item.Type)) continue;
                if (editing)
                {
                    Counts.TryGetValue(item.Type, out var count);
                    Counts[item.Type] = count + 1;
                }
                if (!show) continue;
                ++Matched;
                ++BySource[(int)source];
                if (!p.DrawItems || !layer.Ready) continue;
                // The weapon and loaded round already have their exact icons
                // at this position. Never draw a second copy on top of them.
                if (armed && (item.Type == actor.Gear.Weapon.Type || item.Type == actor.Gear.Ammo.Type)) continue;
                int at = matches.Count;
                while (at > 0 && matches[at - 1].Grade < item.Grade) --at;
                matches.Insert(at, item);
            }
            if (matches.Count == 0) return;
            if (!active.TryGetValue(id, out var group))
            {
                group = pool.Count == 0 ? new ItemGroup(layer.Parent) : pool.Pop();
                active.Add(id, group);
                moved = true;
            }
            group.Tick = tick;
            group.Source = source;
            group.Target = transform;
            group.Actor = actor;
            if (group.Set(this, matches, marker != null, p.Opacity, p.IconShadows)) moved = true;
            if (first || !group.Placed || source != Source.Carrier || p.Live)
            {
                var pos = marker != null ? actor.Position : transform.position;
                if (group.Place(layer, pos)) moved = true;
            }
        }

        internal bool End()
        {
            retired.Clear();
            foreach (var pair in active)
                if (pair.Value.Tick != tick) retired.Add(pair.Key);
            foreach (var id in retired)
            {
                var group = active[id];
                if (expanded == group) HideHint();
                group.Hide();
                active.Remove(id);
                pool.Push(group);
                moved = true;
            }
            // Movement should only reproject pins. Do not sort the entire
            // item catalogue again unless its on-map counts actually changed.
            if (Matched != previous) return true;
            for (int n = 0; n < 3; ++n) if (lastSource[n] != BySource[n]) return true;
            if (!editing) return false;
            if (Counts.Count != previousCounts.Count) return true;
            foreach (var pair in Counts)
                if (!previousCounts.TryGetValue(pair.Key, out var count) || pair.Value != count) return true;
            return false;
        }

        internal bool UpdatePositions(bool project, bool live)
        {
            if (active.Count == 0 || (!project && !live)) { bool result = moved; moved = false; return result; }
            foreach (var group in active.Values)
            {
                if ((!project && group.Actor == null) || group.Target == null) continue;
                var a = group.Actor;
                var position = group.World;
                if (live && a != null)
                    position = a.Marker != null ? a.Position : a.Awake ? group.Target.position : position;
                if (project || (position - group.World).sqrMagnitude > .0004f)
                    moved |= group.Place(layer, position);
            }
            bool dirty = moved;
            moved = false;
            return dirty;
        }

        internal void HideHint()
        {
            hint.Hide();
            if (expanded == null) return;
            expanded.Expand(this, false);
            expanded = null;
        }

        internal void Point(float now, List<Actor> visible, Panel panel)
        {
            if (now < nextHover) return;
            nextHover = now + .08f;
            if (p.Opacity == 0 || Mouse.current == null || (!p.WeaponIcons && active.Count == 0))
                { HideHint(); return; }
            Vector2 screen = Mouse.current.position.ReadValue();
            if (panel.Blocks(screen) || !layer.Ready) { HideHint(); return; }
            var pointer = layer.Parent.InverseTransformPoint(new Vector3(screen.x, screen.y, layer.Parent.position.z));
            // Test in the same unrotated UI coordinates used to position icons.
            float best = float.MaxValue;
            string label = null;
            ItemIcon hit = default;
            ItemGroup owner = null;
            if (expanded != null && (!expanded.Expanded || !expanded.InBounds(pointer))) HideHint();
            foreach (var group in active.Values)
            {
                if (expanded != null && group != expanded) continue;
                if (!group.InBounds(pointer)) continue;
                if (group.Expand(this, true))
                {
                    expanded = group;
                    moved = true;
                }
                if (group.Hit(pointer, ref best, ref hit)) owner = group;
            }
            if (owner != null)
                label = owner.Source == Source.Ground ? Ui.Text("地面", "Ground")
                    : owner.Source == Source.Box ? Ui.Text("箱子", "Container")
                    : owner.Actor?.Kind.Name ?? Ui.Text("怪物", "Carried");
            else if (p.WeaponIcons)
            {
                foreach (var actor in visible)
                {
                    var gear = actor.Gear;
                    if (gear == null || gear.Weapon.Sprite == null) continue;
                    var delta = pointer - actor.Marker.LocalPoint;
                    float d = delta.sqrMagnitude;
                    if (d < 27f * 27f && d < best)
                    {
                        best = d;
                        hit = gear.Weapon;
                        label = Ui.Text("武器", "Weapon");
                    }
                    if (gear.Ammo.Sprite == null) continue;
                    delta.x -= 37;
                    delta.y += 4;
                    d = delta.sqrMagnitude;
                    if (d < 16f * 16f && d < best)
                    {
                        best = d;
                        hit = gear.Ammo;
                        label = Ui.Text("子弹", "Ammo");
                    }
                }
            }
            hint.Show(this, now, screen, hit, label);
        }

        internal void Reserve(LabelGrid labels)
        {
            foreach (var group in active.Values) group.Reserve(labels);
        }

        public void Dispose()
        {
            hint.Dispose();
            Art.Dispose();
            active.Clear();
            pool.Clear();
            Counts.Clear();
        }
    }

    // One anchor per owner or pickup. Extra items grow upwards from the
    // owner; the first row is enough for most sources. A large pile expands
    // on hover without taking clicks or wheel events from the map.
    internal sealed class ItemGroup
    {
        internal readonly RectTransform Rect;
        internal Transform Target;
        internal Source Source;
        internal Actor Actor;
        internal int Tick;
        internal bool Placed;
        internal Vector3 World;
        private Vector3 local;
        private readonly List<ItemGlyph> icons = new List<ItemGlyph>(3);
        private readonly List<ItemIcon> entries = new List<ItemIcon>(4);
        private TextMeshProUGUI more;
        private RectTransform badge;
        private int alpha, paletteRevision;
        private bool raised, expanded, shadows;
        internal bool Expanded => expanded;
        private int rows, columns;
        private const float Pitch = 39f;
        private float Offset => raised ? 48f : 0f;

        internal ItemGroup(RectTransform parent)
        {
            Rect = Ui.Rect(parent, "BLM_TrackedItems", 0, 0, 0, 0);
            Rect.anchorMax = Rect.anchorMin = Rect.pivot = Vector2.one * .5f;
        }

        internal bool Set(ItemTracker tracker, List<ItemIcon> items, bool above, int opacity, bool showShadows)
        {
            bool update = items.Count != entries.Count || above != raised || opacity != alpha ||
                shadows != showShadows || paletteRevision != tracker.Colors.Revision;
            for (int i = 0; !update && i < items.Count; ++i) update = !items[i].Same(entries[i]);
            if (!update) return false;
            raised = above;
            shadows = showShadows;
            alpha = opacity;
            paletteRevision = tracker.Colors.Revision;
            entries.Clear();
            entries.AddRange(items);
            if (entries.Count <= 3) expanded = false;
            if (!Rect.gameObject.activeSelf) Rect.gameObject.SetActive(true);
            Layout(tracker);
            return true;
        }

        private void Layout(ItemTracker tracker)
        {
            int shown = expanded ? entries.Count : Math.Min(3, entries.Count);
            columns = Math.Min(5, shown);
            rows = (shown + columns - 1) / columns;
            float opacity = alpha * .01f;
            for (int i = 0; i < shown; ++i)
            {
                if (i >= icons.Count) icons.Add(new ItemGlyph(Rect, "BLM_Loot", 38));
                int row = i / columns;
                int inRow = Math.Min(columns, shown - row * columns);
                icons[i].Draw(tracker, entries[i], opacity, (i % columns - (inRow - 1) * .5f) * Pitch, Offset + row * Pitch, shadows);
            }
            for (int i = shown; i < icons.Count; ++i) icons[i].Hide();
            bool overflow = entries.Count > shown;
            if (overflow)
            {
                if (badge == null)
                {
                    badge = Ui.Rect(Rect, "MoreItems", 0, 0, 42, 23);
                    Ui.Surface(badge, Ui.Dark);
                    more = Ui.Label(badge, "Extra", "", 0, 0, 42, 23, 15, Ui.Ink, TextAlignmentOptions.Center, true);
                }
                badge.anchoredPosition = new Vector2(54, Offset + 12);
                more.text = "+" + (entries.Count - shown);
                more.color = new Color(1,1,1,opacity);
                var dark = Ui.Dark;
                dark.a *= opacity;
                badge.GetComponent<UnityEngine.UI.Image>().color = dark;
            }
            if (badge != null && badge.gameObject.activeSelf != overflow) badge.gameObject.SetActive(overflow);
        }

        internal bool InBounds(Vector3 point)
        {
            if (!Placed) return false;
            Vector3 delta = point - local;
            return Mathf.Abs(delta.x) <= (entries.Count > 3 ? Mathf.Max(97, columns * 20 + 3) : columns * 20) &&
                delta.y >= Offset - 22 && delta.y <= Offset + (rows - 1) * Pitch + 22;
        }

        internal bool Expand(ItemTracker tracker, bool show)
        {
            if (!Placed || entries.Count <= 3 || show == expanded) return false;
            expanded = show;
            Layout(tracker);
            if (expanded) Rect.SetAsLastSibling();
            return true;
        }

        internal bool Hit(Vector3 pointer, ref float best, ref ItemIcon result)
        {
            bool hit = false;
            Vector2 at = pointer - local;
            int n = expanded ? entries.Count : Math.Min(3,entries.Count);
            for (int i = 0; i < n; ++i)
            {
                float distance = (at - icons[i].Rect.anchoredPosition).sqrMagnitude;
                if (distance >= best || distance > 21f * 21f) continue;
                result = entries[i];
                best = distance;
                hit = true;
            }
            return hit;
        }

        internal void Reserve(LabelGrid grid)
        {
            var p = local;
            float h = (rows - 1) * Pitch * .5f;
            grid.Reserve(p.x, p.y + Offset + h, columns * Pitch * .5f, 18 + h);
        }

        internal bool Place(MarkerLayer layer, Vector3 position)
        {
            World = position;
            var point = layer.ProjectPoint(position);
            if (Placed && (point - local).sqrMagnitude < .04f) return false;
            Placed = true;
            Rect.localPosition = local = point;
            return true;
        }

        internal void Hide()
        {
            Target = null;
            Actor = null;
            entries.Clear();
            expanded = Placed = false;
            foreach (var icon in icons) icon.Hide();
            Rect.gameObject.SetActive(false);
        }
    }
}
