using System;
using System.Collections.Generic;
using Duckov;
using ItemStatsSystem;
using Saves;

namespace CarrySlotShortcutMod
{
    // Vanilla saves only direct inventory indices. Persist the preferred origin
    // and type of nested bindings alongside that data, not live Unity objects.
    internal static class ShortcutPersistence
    {
        private const string SaveKey = "CarrySlotShortcutMod_Bindings_v1";
        private static readonly Dictionary<int, (int type, bool pet)> records =
            new Dictionary<int, (int type, bool pet)>();

        internal static void ClearAll() => records.Clear();

        internal static void Load()
        {
            ClearAll();
            try
            {
                string saved = SavesSystem.Load<string>(SaveKey);
                if (string.IsNullOrEmpty(saved)) return;
                foreach (var entry in saved.Split(';'))
                {
                    var cols = entry.Split(':');
                    if (cols.Length != 3 || !int.TryParse(cols[0], out var index) || index < 0 ||
                        !int.TryParse(cols[1], out var type) || type < 0 || (cols[2] != "p" && cols[2] != "c")) continue;
                    records[index] = (type, cols[2] == "p");
                }
            }
            catch (Exception ex) { UnityEngine.Debug.LogWarning($"[CarrySlotShortcutMod] Load: {ex.Message}"); }
        }

        internal static void Save()
        {
            var shortcut = ItemShortcut.Instance;
            if (!LevelConfig.SaveCharacter || shortcut == null) return;
            try
            {
                for (int i = 0; i < shortcut.items.Count; i++) OnSetItem(i);
                var data = new List<string>();
                foreach (var pair in records)
                    if (pair.Key <= ItemShortcut.MaxIndex)
                        data.Add($"{pair.Key}:{pair.Value.type}:{(pair.Value.pet ? "p" : "c")}");
                SavesSystem.Save(SaveKey, string.Join(";", data));
            }
            catch (Exception ex) { UnityEngine.Debug.LogWarning($"[CarrySlotShortcutMod] Save: {ex.Message}"); }
        }

        internal static void OnSetItem(int index)
        {
            var shortcut = ItemShortcut.Instance;
            if (shortcut == null || index < 0 || index >= shortcut.items.Count) return;
            var item = shortcut.items[index];
            if (item == null || item.IsBeingDestroyed)
            {
                if (index >= shortcut.itemTypes.Count || shortcut.itemTypes[index] < 0) records.Remove(index);
                return;
            }
            Remember(index, item);
        }

        internal static void Remember(int index, Item item)
        {
            var main = CharacterMainControl.Main;
            if (main == null || main.CharacterItem == null || item == null) return;
            if (item.InInventory == main.CharacterItem.Inventory && item.InInventory != null)
            {
                records.Remove(index);
                return;
            }
            if (CarrySlotShortcutHelper.BelongsToAllowedInventories(item))
                records[index] = (item.TypeID, CarrySlotShortcutHelper.IsInPetInventory(item));
        }

        internal static bool PreferPet(int index, int type) =>
            records.TryGetValue(index, out var binding) && binding.type == type && binding.pet;

        internal static bool TryRestore()
        {
            if (records.Count == 0) return true;
            var shortcut = ItemShortcut.Instance;
            if (shortcut == null || CharacterMainControl.Main == null || CharacterMainControl.Main.CharacterItem == null)
                return false;

            bool ready = true;
            for (int index = 0; index <= ItemShortcut.MaxIndex; index++)
            {
                if (!records.TryGetValue(index, out var binding)) continue;
                if (index < shortcut.items.Count && ItemShortcut.IsItemValid(shortcut.items[index])) continue;
                if (binding.pet && PetProxy.PetInventory == null) { ready = false; continue; }
                var item = CarrySlotShortcutHelper.FindAllowedItemByType(shortcut, index, binding.type, binding.pet);
                if (item == null || !ItemShortcut.Set(index, item)) ready = false;
            }
            return ready;
        }
    }
}
