using ItemStatsSystem;

namespace BossLiveMapMod.V2
{
    // The pet has both a character and a separate PetProxy safe. The safe
    // also implements InteractableLootbox, just like a real map container.
    // Capture the roots per scan so changing levels or pets cannot retain them.
    internal readonly struct PersonalInventory
    {
        private readonly Item player, pet;
        private readonly Inventory bag, petBag, safe, storage;

        internal PersonalInventory(CharacterMainControl main, CharacterMainControl companion)
        {
            player = main != null ? main.CharacterItem : null;
            pet = companion != null ? companion.CharacterItem : null;
            bag = player != null ? player.Inventory : null;
            petBag = pet != null ? pet.Inventory : null;
            safe = PetProxy.PetInventory;
            storage = PlayerStorage.Inventory;
        }

        private bool IsRoot(Inventory inventory) =>
            !ReferenceEquals(inventory, null) &&
            (ReferenceEquals(inventory, bag) || ReferenceEquals(inventory, petBag) ||
             ReferenceEquals(inventory, safe) || ReferenceEquals(inventory, storage));

        internal bool Owns(Inventory inventory) =>
            IsRoot(inventory) || (inventory != null && Owns(inventory.AttachedToItem));

        // Follow actual ownership, never proximity, type ID or a preset name.
        // This also covers an equipped gun's magazine and nested backpack slots.
        internal bool Owns(Item item)
        {
            for (int depth = 0; item != null && depth < 128; ++depth)
            {
                if (ReferenceEquals(item, player) || ReferenceEquals(item, pet)) return true;
                Inventory parent = item.InInventory;
                if (IsRoot(parent)) return true;
                item = parent != null ? parent.AttachedToItem : item.PluggedIntoSlot?.Master;
            }
            return false;
        }
    }
}
