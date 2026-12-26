using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossLiveMapMod.V2
{
    internal readonly struct ItemIcon
    {
        internal readonly Sprite Sprite;
        // A cached item can be picked up while a map or filter is open.
        internal readonly Item Instance;
        internal readonly int Type, Grade;
        internal ItemIcon(Sprite sprite, int type, int grade)
        {
            Instance = null;
            Sprite = sprite;
            Type = type;
            Grade = grade;
        }

        internal ItemIcon(Item item, ItemColors colors)
        {
            Instance = item;
            Sprite = item.Icon;
            Type = item.TypeID;
            Grade = colors.Grade(item);
        }
        public bool Same(ItemIcon other) => Type == other.Type && Grade == other.Grade && Sprite == other.Sprite;
    }

    // A source owns actual items, never a drop table or a generated preview.
    // Inventory notifications propagate to the character, including slot and
    // magazine changes. The infrequent retry handles late or modded loadouts.
    internal sealed class Equipment
    {
        private readonly CharacterMainControl character;
        private Item body;
        private bool dirty = true, hadWeapons, hadItems;
        private float nextRead;
        internal ItemIcon Weapon, Ammo;
        internal readonly List<ItemIcon> Contents = new List<ItemIcon>(8);
        internal Equipment(CharacterMainControl c)
        {
            character = c;
            c.OnHoldAgentChanged += Held;
        }

        private void Held(DuckovItemAgent _) => dirty = true;
        private void Child(Item _) => dirty = true;
        internal void Release()
        {
            if (character != null) character.OnHoldAgentChanged -= Held;
            if (body != null) body.onChildChanged -= Child;
            body = null;
            Contents.Clear();
        }

        internal bool Read(bool weapons, bool items, ItemColors colors, float now, bool force)
        {
            var root = character.CharacterItem;
            if (body != root)
            {
                if (body != null) body.onChildChanged -= Child;
                body = root;
                if (body != null) body.onChildChanged += Child;
                dirty = true;
            }
            if (!dirty && !force && weapons == hadWeapons && items == hadItems && now < nextRead) return false;
            dirty = false;
            hadWeapons = weapons;
            hadItems = items;
            nextRead = now + 5f + (character.GetInstanceID() & 15) * .2f;
            var oldWeapon = Weapon;
            var oldAmmo = Ammo;
            Weapon = Ammo = default;
            Contents.Clear();
            if (body != null)
            {
                if (weapons && body.Slots != null) ReadHands(colors);
                if (items) Children(Contents, body, colors, 0);
            }
            return !Weapon.Same(oldWeapon) || !Ammo.Same(oldAmmo);
        }

        private void ReadHands(ItemColors colors)
        {
            var primary = character.PrimWeaponSlot()?.Content;
            var secondary = character.SecWeaponSlot()?.Content;
            var melee = character.MeleeWeaponSlot()?.Content;
            var held = character.CurrentHoldItemAgent;
            var selected = held != null ? held.Item : null;
            // A sleeping NPC may have no handheld agent yet. Also handle
            // momentary use of a medicine, grenade or other non-weapon item.
            if (selected == null || (selected != primary && selected != secondary && selected != melee &&
                !(held is ItemAgent_Gun) && !(held is ItemAgent_MeleeWeapon)))
                selected = primary != null ? primary : secondary != null ? secondary : melee;
            if (selected == null || selected.Icon == null) return;
            Weapon = new ItemIcon(selected, colors);
            if (selected == melee || !selected.TryGetComponent(out ItemSetting_Gun gun)) return;
            var bullet = Ammunition(selected, gun, body.Inventory);
            if (bullet != null && bullet.Icon != null) Ammo = new ItemIcon(bullet, colors);
        }

        private static readonly int Caliber = "Caliber".GetHashCode();
        private static Item Ammunition(Item weapon, ItemSetting_Gun gun, Inventory bag)
        {
            // The gun's inventory is the actual magazine. TargetBulletID alone
            // can outlive the last round. Never synthesise a bullet by ID.
            var magazine = weapon.Inventory;
            if (magazine != null)
            {
                var loaded = magazine.Content;
                for (int i = 0; i < loaded.Count; ++i)
                {
                    Item round = loaded[i];
                    if (round != null && round.StackCount > 0 && round.Tags.Contains("Bullet")) return round;
                }
            }
            if (bag == null) return null;
            string caliber = weapon.Constants.GetString(Caliber);
            if (string.IsNullOrEmpty(caliber)) return null;
            Item reserve = null;
            var contents = bag.Content;
            for (int i = 0; i < contents.Count; ++i)
            {
                var candidate = contents[i];
                if (candidate == null || candidate.StackCount < 1 || !candidate.Tags.Contains("Bullet") ||
                    candidate.Constants.GetString(Caliber) != caliber) continue;
                if (candidate.TypeID == gun.TargetBulletID) return candidate;
                if (reserve == null) reserve = candidate;
            }
            return reserve;
        }

        internal static void Children(List<ItemIcon> target, Item item, ItemColors colors, int depth)
        {
            if (depth > 12) return; // malformed custom inventory
            var slots = item.Slots;
            if (slots != null)
                for (int i = 0; i < slots.Count; i++)
                    Collect(target, slots[i]?.Content, colors, depth);
            ReadBag(target, item.Inventory, colors, depth);
        }

        internal static void ReadBag(List<ItemIcon> target, Inventory bag, ItemColors colors, int depth = 0)
        {
            if (bag == null) return;
            var slots = bag.Content;
            for (int i = 0; i < slots.Count; i++) Collect(target, slots[i], colors, depth);
        }

        internal static void Collect(List<ItemIcon> target, Item item, ItemColors colors, int depth = 0)
        {
            if (item == null || item.TypeID <= 0 || item.StackCount < 1) return;
            if (item.Icon != null) target.Add(new ItemIcon(item, colors));
            if (item.Slots != null || item.Inventory != null) Children(target, item, colors, depth + 1);
        }
    }
}
