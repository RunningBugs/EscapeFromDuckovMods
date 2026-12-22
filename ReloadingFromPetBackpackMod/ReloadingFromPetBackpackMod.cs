using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace ReloadingFromPetBackpackMod
{
    internal static class InventoryBulletUtility
    {
        private static readonly int Caliber = "Caliber".GetHashCode();
        private static readonly int Gun = "IsGun".GetHashCode();
        private static readonly int Bullet = "IsBullet".GetHashCode();

        // The game enumerates direct player stacks already. Reuse a single
        // per-frame traversal for the HUD, ammo selector and reload checks.
        private static readonly HashSet<Item> seen = new HashSet<Item>();
        private static readonly List<Item> queue = new List<Item>();
        private static readonly List<Item> extra = new List<Item>();
        private static int frame = -1;
        private static Inventory player, pet;

        internal static bool IsPlayerInventory(Inventory inventory)
        {
            if (inventory == null) return false;
            var main = CharacterMainControl.Main;
            return main != null && main.CharacterItem != null && main.CharacterItem.Inventory == inventory;
        }

        internal static void Reset()
        {
            seen.Clear();
            queue.Clear();
            extra.Clear();
            player = pet = null;
            frame = -1;
        }

        private static void Visit(Item item, bool count)
        {
            if (item == null || item.IsBeingDestroyed || !seen.Add(item)) return;
            if (item.GetBool(Bullet) || (item.Tags != null && item.Tags.Contains(GameplayDataSettings.Tags.Bullet)))
            {
                if (count && item.StackCount > 0) extra.Add(item);
                return;
            }

            // A gun's inventory is its loaded magazine, never a loose ammo bag.
            if (item.GetBool(Gun)) return;
            if ((item.Inventory == null || item.Inventory.Content.Count == 0) &&
                (item.Slots == null || item.Slots.Count == 0)) return;
            if (item.GetComponent<ItemSetting_Gun>() == null) queue.Add(item);
        }

        private static void Traverse(Inventory root, bool includeRoot)
        {
            if (root == null) return;
            queue.Clear();
            foreach (var item in root.Content) Visit(item, includeRoot);
            for (int i = 0; i < queue.Count; i++)
            {
                var parent = queue[i];
                if (parent.Inventory != null && parent.Inventory != player && parent.Inventory != pet)
                    foreach (var child in parent.Inventory.Content) Visit(child, true);
                if (parent.Slots == null) continue;
                foreach (var slot in parent.Slots.list)
                    if (slot != null) Visit(slot.Content, true);
            }
        }

        internal static List<Item> Extras(Inventory inventory, bool refresh = false)
        {
            Inventory petNow = PetProxy.PetInventory;
            if (refresh || frame != Time.frameCount || player != inventory || pet != petNow)
            {
                Reset();
                player = inventory;
                pet = petNow;
                Traverse(player, false);
                if (pet != player) Traverse(pet, true);
                frame = Time.frameCount;
            }
            return extra;
        }

        internal static bool Match(ItemSetting_Gun gun, Item item)
        {
            if (gun == null || gun.Item == null || item == null || item.IsBeingDestroyed || item.StackCount < 1)
                return false;
            var caliber = gun.Item.Constants?.GetString(Caliber);
            return !string.IsNullOrEmpty(caliber) && item.Constants?.GetString(Caliber) == caliber;
        }

        internal static bool CanCollect(Inventory inventory, int type)
        {
            if (type < 0 || !IsPlayerInventory(inventory)) return false;
            foreach (var item in Extras(inventory, true))
                if (item != null && item.TypeID == type && item.StackCount > 0) return true;
            return false;
        }

        private static bool BelongsToPlayerOrPet(Item item, Inventory main, Inventory petBag)
        {
            // An asynchronous split can let the user move subsequent candidates.
            for (int depth = 0; item != null && depth < 128; depth++, item = item.ParentItem)
            {
                if (item.InInventory == main || (petBag != null && item.InInventory == petBag)) return true;
                if (item.GetBool(Gun)) return false;
            }
            return false;
        }

        internal static async UniTask<List<Item>> Collect(Inventory inventory, int type, int amount)
        {
            var result = new List<Item>();
            if (amount <= 0) return result;
            var sources = new List<Item>();
            foreach (var item in inventory.Content)
                if (item != null && item.TypeID == type) sources.Add(item);
            foreach (var item in Extras(inventory))
                if (item != null && item.TypeID == type) sources.Add(item);
            var petBag = PetProxy.PetInventory;

            foreach (var item in sources)
            {
                if (amount <= 0 || !IsPlayerInventory(inventory)) break;
                if (item == null || item.IsBeingDestroyed || item.TypeID != type || item.StackCount <= 0) continue;
                if (!BelongsToPlayerOrPet(item, inventory, petBag == PetProxy.PetInventory ? petBag : null)) continue;

                int before = item.StackCount;
                if (before <= amount)
                {
                    item.Detach();
                    if (item.InInventory != null || item.PluggedIntoSlot != null) continue;
                    result.Add(item);
                    amount -= before;
                    frame = -1;
                    continue;
                }

                // Item.Split decrements first, then awaits instantiation. On failure
                // undo only that decrement, never remove the remaining stack.
                Item split = null;
                try { split = await item.Split(amount); }
                catch (Exception ex) { Debug.LogWarning($"[ReloadingFromPetBackpackMod] Split failed: {ex.Message}"); }
                frame = -1;
                if (split == null)
                {
                    if (item != null && !item.IsBeingDestroyed && item.StackCount == before - amount)
                        item.StackCount = before;
                    break;
                }
                result.Add(split);
                amount -= split.StackCount;
            }
            ModBehaviour.RequestHudRefresh();
            return result;
        }
    }

    [HarmonyPatch(typeof(ItemSetting_Gun), nameof(ItemSetting_Gun.GetBulletTypesInInventory))]
    internal static class BulletTypesPatch
    {
        private static void Postfix(ItemSetting_Gun __instance, Inventory inventory, Dictionary<int, BulletTypeInfo> __result)
        {
            if (__result == null || !InventoryBulletUtility.IsPlayerInventory(inventory)) return;
            foreach (var item in InventoryBulletUtility.Extras(inventory))
            {
                if (!InventoryBulletUtility.Match(__instance, item)) continue;
                if (!__result.TryGetValue(item.TypeID, out var info))
                    __result.Add(item.TypeID, info = new BulletTypeInfo { bulletTypeID = item.TypeID });
                info.count += item.StackCount;
            }
        }
    }

    [HarmonyPatch(typeof(ItemSetting_Gun), nameof(ItemSetting_Gun.GetBulletCountofTypeInInventory))]
    internal static class CountPatch
    {
        private static void Postfix(ItemSetting_Gun __instance, int bulletItemTypeID, Inventory inventory, ref int __result)
        {
            if (__instance.TargetBulletID < 0 || bulletItemTypeID < 0 || !InventoryBulletUtility.IsPlayerInventory(inventory)) return;
            foreach (var item in InventoryBulletUtility.Extras(inventory))
                if (item != null && !item.IsBeingDestroyed && item.TypeID == bulletItemTypeID)
                    __result += Math.Max(0, item.StackCount);
        }
    }

    [HarmonyPatch(typeof(ItemSetting_Gun), nameof(ItemSetting_Gun.AutoSetTypeInInventory))]
    internal static class SelectPatch
    {
        private static void Postfix(ItemSetting_Gun __instance, Inventory inventory, ref bool __result)
        {
            if (__result || !InventoryBulletUtility.IsPlayerInventory(inventory) || __instance.GetCurrentLoadedBullet() != null) return;
            foreach (var candidate in InventoryBulletUtility.Extras(inventory))
            {
                if (!InventoryBulletUtility.Match(__instance, candidate)) continue;
                __instance.SetTargetBulletType(candidate);
                __result = true;
                return;
            }
        }
    }

    [HarmonyPatch(typeof(ItemExtensions), nameof(ItemExtensions.GetItemsOfAmount))]
    internal static class CollectionPatch
    {
        private static bool Prefix(Inventory inventory, int itemTypeID, int amount, ref UniTask<List<Item>> __result)
        {
            if (amount <= 0 || !InventoryBulletUtility.CanCollect(inventory, itemTypeID)) return true;
            __result = InventoryBulletUtility.Collect(inventory, itemTypeID, amount);
            return false;
        }
    }

    [HarmonyPatch(typeof(ItemAgent_Gun), "TransToReady")]
    internal static class HudPatch
    {
        private static void Postfix(ItemAgent_Gun __instance)
        {
            if (__instance.Holder != null && __instance.Holder == CharacterMainControl.Main)
                ModBehaviour.RequestHudRefresh();
        }
    }
}
