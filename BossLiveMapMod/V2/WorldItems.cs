using System;
using System.Collections.Generic;
using System.Reflection;
using ItemStatsSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossLiveMapMod.V2
{
    internal enum Source { Ground, Carrier, Box }

    // ItemExtensions.Drop parents a pickup agent under the active partition.
    // Static boxes are nested in scenery; dropped gear and corpses normally
    // appear as new direct children of that partition.
    internal sealed class WorldItems : IDisposable
    {
        // InteractableLootbox.Inventory, Looted and IsInteractable may create
        // inventory, start a loader or mark a container as searched. Read only
        // the reference populated by the game itself. No key-based guessing.
        private static readonly FieldInfo Existing = typeof(InteractableLootbox).GetField(
            "inventoryReference", BindingFlags.Instance | BindingFlags.NonPublic);

        internal sealed class Site
        {
            internal Transform Transform;
            internal int Id;
            internal InteractableLootbox Box;
            internal InteractablePickup Pickup;
            internal Source Source;
            internal readonly List<ItemIcon> Contents = new List<ItemIcon>();
            private Item loose;
            private Inventory inventory;
            private List<Item> containers;
            private Action<Item> childChanged;
            private bool dirty = true;
            private float checkAt;
            private void Changed(Inventory _, int __) => dirty = true;
            private void Child(Item _) => dirty = true;

            private void Unwatch()
            {
                if (containers == null) return;
                foreach (var item in containers)
                    if (item != null) item.onChildChanged -= childChanged;
                containers.Clear();
            }

            // The box itself fires no content event when, for example, a
            // round moves out of a gun inside it. Child changes propagate to
            // the top-level item, so one listener per container is enough.
            private void ReadBox(ItemColors colors)
            {
                Unwatch();
                var entries = inventory.Content;
                for (int i = 0; i < entries.Count; ++i)
                {
                    Item item = entries[i];
                    if (item == null) continue;
                    if (item.Slots != null || item.Inventory != null)
                    {
                        if (containers == null)
                        {
                            containers = new List<Item>(2);
                            childChanged = Child;
                        }
                        item.onChildChanged += childChanged;
                        containers.Add(item);
                    }
                    Equipment.Collect(Contents, item, colors);
                }
            }

            internal void Release()
            {
                Unwatch();
                if (inventory != null) inventory.onContentChanged -= Changed;
                if (loose != null) loose.onChildChanged -= Child;
                inventory = null;
                loose = null;
                Contents.Clear();
                dirty = true;
            }

            internal bool Read(float now, ItemColors colors, bool force, in PersonalInventory personal)
            {
                if (Source == Source.Ground)
                {
                    var agent = Pickup.ItemAgent;
                    Item item = agent != null ? agent.Item : null;
                    if (item == null || item.ActiveAgent != agent || item.InInventory != null || item.PluggedIntoSlot != null)
                    {
                        Release();
                        return false;
                    }
                    if (item != loose)
                    {
                        Release();
                        loose = item;
                        loose.onChildChanged += Child;
                    }
                }
                else
                {
                    // A container can proxy an inventory, or change its
                    // reference without raising a content event on the old one.
                    var actual = Existing?.GetValue(Box) as Inventory;
                    if (actual == null || personal.Owns(actual)) { Release(); return false; }
                    if (actual != inventory)
                    {
                        Release();
                        inventory = actual;
                        inventory.onContentChanged += Changed;
                    }
                }
                if (dirty || force || now >= checkAt)
                {
                    dirty = false;
                    checkAt = now + 6f + (Id & 15) * .2f;
                    Contents.Clear();
                    if (Source == Source.Ground) Equipment.Collect(Contents, loose, colors);
                    else ReadBox(colors);
                }
                return Contents.Count > 0;
            }
        }

        private readonly MapZone zone;
        private readonly List<Site> sites = new List<Site>();
        private readonly Dictionary<int, Site> known = new Dictionary<int, Site>();
        private bool ground, boxes;
        internal int Scans { get; private set; }
        internal WorldItems(MapZone zone) { this.zone = zone; }

        internal bool Active => ground || boxes;

        internal void Bind(bool wantGround, bool wantBoxes, bool first)
        {
            if (first || ground != wantGround || boxes != wantBoxes)
            {
                if (!wantGround || !wantBoxes)
                    for (int i = sites.Count - 1; i >= 0; --i)
                        if (sites[i].Source == Source.Box ? !wantBoxes : !wantGround) Remove(i);
                if (wantGround && (first || !ground))
                {
                    ++Scans;
                    foreach (var p in Object.FindObjectsByType<InteractablePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (p != null && zone.Includes(p.transform)) Add(p, null);
                }
                if (wantBoxes && (first || !boxes) && Existing != null)
                {
                    ++Scans;
                    foreach (var box in Object.FindObjectsByType<InteractableLootbox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (box != null && zone.Includes(box.transform))
                            Add(null, box);
                }
                ground = wantGround;
                boxes = wantBoxes;
            }
        }

        internal void Visit(Transform t)
        {
            if (ground && t.TryGetComponent(out InteractablePickup p)) Add(p, null);
            else if (boxes && t.TryGetComponent(out InteractableLootbox box))
                Add(null, box);
        }

        private void Add(InteractablePickup pickup, InteractableLootbox box)
        {
            if (box != null && (box.TryGetComponent<PetProxy>(out _) || box.TryGetComponent<PlayerStorage>(out _)))
                return;
            Component component = pickup != null ? (Component)pickup : box;
            int id = component.GetInstanceID();
            if (known.ContainsKey(id)) return;
            var site = new Site {
                Transform = component.transform, Pickup = pickup, Box = box, Id = id,
                Source = pickup == null ? Source.Box : Source.Ground
            };
            known.Add(id, site);
            sites.Add(site);
        }

        private void Remove(int i)
        {
            var site = sites[i];
            site.Release();
            known.Remove(site.Id);
            int end = sites.Count - 1;
            sites[i] = sites[end];
            sites.RemoveAt(end);
        }

        internal void Read(ItemTracker tracker, float now, bool first)
        {
            for (int i = sites.Count - 1; i >= 0; --i)
            {
                var site = sites[i];
                if (site.Transform == null || (site.Source == Source.Box ? site.Box == null : site.Pickup == null)
                    || (zone.Subdivided && !zone.Includes(site.Transform)))
                {
                    Remove(i);
                    continue;
                }
                // Disabled random containers do not participate in this area.
                if (!site.Transform.gameObject.activeInHierarchy) continue;
                if (site.Read(now, tracker.Colors, first, tracker.Personal))
                    tracker.Register(site.Id, site.Transform, site.Source, site.Contents, null);
            }
        }

        public void Dispose()
        {
            foreach (var site in sites) site.Release();
            sites.Clear();
            known.Clear();
            boxes = ground = false;
        }
    }
}
