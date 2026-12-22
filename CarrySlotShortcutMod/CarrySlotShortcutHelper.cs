using Duckov;
using ItemStatsSystem;

namespace CarrySlotShortcutMod
{
    internal static class CarrySlotShortcutHelper
    {
        internal static bool BelongsToAllowedInventories(Item item)
        {
            var main = CharacterMainControl.Main;
            if (main == null || main.CharacterItem == null || item == null || item.IsBeingDestroyed) return false;
            return (item != main.CharacterItem && item.GetRoot() == main.CharacterItem) || IsInPetInventory(item);
        }

        internal static bool IsInPetInventory(Item item)
        {
            var inventory = PetProxy.PetInventory;
            if (inventory == null) return false;
            for (int depth = 0; item != null && depth < 64; depth++, item = item.ParentItem)
                if (item.InInventory == inventory) return true;
            return false;
        }

        internal static Item FindAllowedItemByType(ItemShortcut shortcut, int index, int type, bool preferPet = false)
        {
            if (shortcut == null || type < 0 || CharacterMainControl.Main == null) return null;

            bool Available(Item item)
            {
                if (item == null || item.IsBeingDestroyed || item.TypeID != type || item.Tags.Contains("Weapon"))
                    return false;
                for (int i = 0; i < shortcut.items.Count; i++)
                    if (i != index && shortcut.items[i] == item) return false;
                return true;
            }

            Item InPlayer()
            {
                var root = CharacterMainControl.Main.CharacterItem;
                if (root == null) return null;
                foreach (var item in root.GetAllChildren(true, true))
                    if (Available(item)) return item;
                return null;
            }

            Item InPet()
            {
                var pet = PetProxy.PetInventory;
                if (pet == null) return null;
                foreach (var item in pet)
                {
                    if (Available(item)) return item;
                    if (item == null || (item.Inventory == null && (item.Slots == null || item.Slots.Count == 0))) continue;
                    foreach (var child in item.GetAllChildren(true, true))
                        if (Available(child)) return child;
                }
                return null;
            }
            return preferPet ? InPet() ?? InPlayer() : InPlayer() ?? InPet();
        }
    }
}
