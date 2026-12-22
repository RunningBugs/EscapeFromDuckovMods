using System;
using System.Collections.Generic;

namespace BetterSortingMod;

// Sort a snapshot before changing any slot. No RemoveAt/AddAt calls, stack
// merges, reparenting, or inventory callbacks are allowed during the commit.
internal static class SlotOrdering
{
    internal static bool Apply<T>(List<T> slots, int capacity, List<int> locked, Func<T, bool> empty,
        Func<T, double> metric, bool descending) where T : class
    {
        int count = Math.Min(capacity, slots.Count);
        if (count < 2) return false;
        var fixedSlots = locked == null ? null : new HashSet<int>(locked);
        var positions = new List<int>(count);
        var entries = new List<(T item, int index, bool blank, double key)>(count);
        for (int i = 0; i < count; i++)
        {
            if (fixedSlots != null && fixedSlots.Contains(i)) continue;
            T item = slots[i];
            bool blank = empty(item);
            double key = blank ? 0d : metric(item);
            positions.Add(i);
            entries.Add((item, i, blank, double.IsNaN(key) ? 0 : key));
        }
        entries.Sort((x, y) =>
        {
            if (x.blank != y.blank) return x.blank ? 1 : -1;
            int result = descending ? y.key.CompareTo(x.key) : x.key.CompareTo(y.key);
            return result != 0 ? result : x.index.CompareTo(y.index);
        });
        bool changed = false;
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            // A custom metric must never allow a stale snapshot to overwrite a new item.
            if (entry.index >= slots.Count || !ReferenceEquals(slots[entry.index], entry.item)) return false;
            if (entry.index != positions[i]) changed = true;
        }
        if (changed)
            for (int i = 0; i < entries.Count; i++) slots[positions[i]] = entries[i].item;
        return changed;
    }
}
