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
            private bool dirty = true;
            private float checkAt;
            private void Changed(Inventory _, int __) => dirty = true;
            private void Child(Item _) => dirty = true;

            internal void Release()
            {
                if (inventory != null) inventory.onContentChanged -= Changed;
                if (loose != null) loose.onChildChanged -= Child;
                inventory = null;
                loose = null;
                Contents.Clear();
                dirty = true;
            }

            internal bool Read(float now, ItemColors colors, bool force)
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
                    if (inventory == null || force || now >= checkAt)
                    {
                        var actual = Existing?.GetValue(Box) as Inventory;
                        if (actual == null) { Release(); return false; }
                        if (actual != inventory)
                        {
                            Release();
                            inventory = actual;
                            inventory.onContentChanged += Changed;
                        }
                    }
                }
                if (dirty || force || now >= checkAt)
                {
                    dirty = false;
                    checkAt = now + 6f + (Id & 15) * .2f;
                    Contents.Clear();
                    if (Source == Source.Ground) Equipment.Collect(Contents, loose, colors);
                    else Equipment.ReadBag(Contents, inventory, colors);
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
                        if (box != null && zone.Includes(box.transform) && !box.TryGetComponent<PlayerStorage>(out _))
                            Add(null, box);
                }
                ground = wantGround;
                boxes = wantBoxes;
            }
        }

        internal void Visit(Transform t)
        {
            if (ground && t.TryGetComponent(out InteractablePickup p)) Add(p, null);
            else if (boxes && t.TryGetComponent(out InteractableLootbox box) && !t.TryGetComponent<PlayerStorage>(out _))
                Add(null, box);
        }

        private void Add(InteractablePickup pickup, InteractableLootbox box)
        {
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
                if (site.Read(now, tracker.Colors, first))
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
