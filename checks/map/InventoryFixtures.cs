// The standalone tests link the production ownership classifier. Only the
// inventory relationships it reads are needed here, not the Unity runtime.
namespace ItemStatsSystem
{
    internal sealed class Inventory
    {
        public Item AttachedToItem;
    }

    internal sealed class Item
    {
        public int TypeID;
        public Inventory Inventory;
        public Inventory InInventory;
        public Slot PluggedIntoSlot;
    }

    internal sealed class Slot
    {
        public Item Master;
    }
}

internal sealed class CharacterMainControl
{
    public ItemStatsSystem.Item CharacterItem;
}

internal static class PlayerStorage
{
    public static ItemStatsSystem.Inventory Inventory;
}

internal static class PetProxy
{
    public static ItemStatsSystem.Inventory PetInventory;
}
