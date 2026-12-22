using System.Collections.Generic;
using Duckov;
using Duckov.UI;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine.EventSystems;

namespace CarrySlotShortcutMod
{
    [HarmonyPatch]
    internal static class ItemShortcutPatches
    {
        // NOTE: Use-item handling (clone/refund logic) is implemented in UseItemPatches.cs.
        [HarmonyPatch(typeof(ItemShortcut), nameof(ItemShortcut.IsItemValid))]
        [HarmonyPostfix]
        private static void AllowExtendedInventories(Item item, ref bool __result)
        {
            if (__result)
            {
                return;
            }

            if (item == null)
            {
                return;
            }

            if (item.IsBeingDestroyed || item.Tags.Contains("Weapon"))
            {
                return;
            }

            if (CarrySlotShortcutHelper.BelongsToAllowedInventories(item))
            {
                __result = true;
            }
        }

        [HarmonyPatch(typeof(ItemShortcut), "Get_Local")]
        [HarmonyPostfix]
        private static void ResolveFromExtendedInventories(ItemShortcut __instance, int index, ref Item __result)
        {
            if (__result != null || __instance == null || index < 0)
            {
                return;
            }

            List<int> typeList = __instance.itemTypes;
            if (typeList == null || index >= typeList.Count)
            {
                return;
            }

            int typeId = typeList[index];
            if (typeId < 0)
            {
                return;
            }

            Item candidate = CarrySlotShortcutHelper.FindAllowedItemByType(__instance, index, typeId, ShortcutPersistence.PreferPet(index, typeId));
            if (candidate == null)
            {
                return;
            }

            List<Item> shortcutItems = __instance.items;
            while (shortcutItems.Count <= index)
            {
                shortcutItems.Add(null);
            }

            shortcutItems[index] = candidate;
            __result = candidate;
            ShortcutPersistence.Remember(index, candidate);
        }

        [HarmonyPatch(typeof(ItemShortcutEditorEntry), nameof(ItemShortcutEditorEntry.OnDrop))]
        [HarmonyPrefix]
        private static bool RelaxDropRequirements(ItemShortcutEditorEntry __instance, PointerEventData eventData)
        {
            if (__instance == null || eventData == null)
            {
                return false;
            }

            if (eventData.pointerDrag == null) return false;
            var source = eventData.pointerDrag.GetComponent<IItemDragSource>();
            if (source == null || !source.IsEditable()) return true;
            var item = source.GetItem();
            // Let the game handle ordinary drops, including moving storage items.
            if (!CarrySlotShortcutHelper.IsInPetInventory(item)) return true;
            eventData.Use();
            var old = ItemShortcut.Get(__instance.index);
            if (ItemShortcut.Set(__instance.index, item))
            {
                if (source is ItemShortcutEditorEntry other && other != __instance && old != null)
                    ItemShortcut.Set(other.index, old);
                __instance.Refresh();
                AudioManager.Post("UI/click");
            }
            return false;
        }
    }
}
