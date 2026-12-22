using System;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace CarrySlotShortcutMod
{
    [HarmonyPatch]
    internal static class UseItemPatches
    {
        private sealed class Origin
        {
            internal CharacterMainControl Owner;
            internal CA_UseItem Action;
            internal Item Item;
            internal Inventory Inventory;
            internal int Index;
            internal Slot Slot;
        }

        private static Origin pending;
        private static readonly AccessTools.FieldRef<CA_UseItem, Item> Held =
            AccessTools.FieldRefAccess<CA_UseItem, Item>("item");

        [HarmonyPatch(typeof(CharacterMainControl), nameof(CharacterMainControl.UseItem))]
        [HarmonyPrefix]
        private static bool BeforeUse(CharacterMainControl __instance, Item item, out Origin __state)
        {
            __state = null;
            if (__instance == null || __instance != CharacterMainControl.Main || item == null) return true;
            var action = __instance.useItemAction;
            if (action == null) return true;
            // A second key press would overwrite the action's private item before
            // StartAction has a chance to reject the second request.
            if (action.Running && pending?.Action == action) return false;
            if (!CarrySlotShortcutHelper.IsInPetInventory(item)) return true;
            if (action.Running || item.IsBeingDestroyed || item.UsageUtilities == null) return false;
            var origin = item.InInventory;
            __state = pending = new Origin
            {
                Owner = __instance,
                Action = action,
                Item = item,
                Slot = item.PluggedIntoSlot,
                Inventory = origin,
                Index = origin != null ? origin.GetIndex(item) : -1
            };
            // Let CA_UseItem consume exactly one use on the real stack. Never create
            // a temporary duplicate, which could be used twice or lost on cancel.
            return true;
        }

        [HarmonyPatch(typeof(CharacterMainControl), nameof(CharacterMainControl.UseItem))]
        [HarmonyFinalizer]
        private static Exception AfterUse(Origin __state, Exception __exception)
        {
            if (__state != null && ReferenceEquals(__state, pending) &&
                (__state.Action == null || !__state.Action.Running))
                Finish(__state, false);
            return __exception;
        }

        [HarmonyPatch(typeof(CA_UseItem), "OnStop")]
        private static class StopPatch
        {
            private static void Prefix(CA_UseItem __instance)
            {
                if (pending != null && pending.Action == __instance)
                    Finish(pending, true);
            }
        }

        internal static void ReleasePending()
        {
            var origin = pending;
            if (origin == null) return;
            if (origin.Action != null && origin.Action.Running) origin.Action.StopAction();
            if (ReferenceEquals(pending, origin)) Finish(origin, false);
        }

        private static void Finish(Origin origin, bool vanillaWillReturn)
        {
            pending = null;
            var item = origin.Item;
            if (item == null || item.IsBeingDestroyed) return;
            try
            {
                // Vanilla may have refused the action without detaching the item.
                bool returned = item.ParentObject != null || TryRestore(origin);
                if (returned && origin.Action != null && Held(origin.Action) == item)
                    Held(origin.Action) = null; // Prevent a second pickup in vanilla OnStop.
                if (!returned && !vanillaWillReturn && item.ParentObject == null)
                {
                    if (origin.Owner == null || !origin.Owner.PickupItem(item))
                        ItemUtilities.SendToPlayerStorage(item);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CarrySlotShortcutMod] Could not return item: {ex}");
                // Leave the native OnStop fallback intact if the original destination disappeared.
            }
        }

        private static bool TryRestore(Origin origin)
        {
            var slot = origin.Slot;
            if (slot != null && slot.Master != null && slot.Content == null &&
                CarrySlotShortcutHelper.BelongsToAllowedInventories(slot.Master) &&
                slot.Plug(origin.Item, out _)) return true;

            var bag = origin.Inventory;
            if (bag == null || bag.Loading) return false;
            if (bag != PetProxy.PetInventory &&
                !CarrySlotShortcutHelper.BelongsToAllowedInventories(bag.AttachedToItem)) return false;
            int index = origin.Index;
            if (index >= 0 && index < bag.Capacity && bag.GetItemAt(index) == null)
                return bag.AddAt(origin.Item, index);
            return bag.AddItem(origin.Item);
        }
    }
}
