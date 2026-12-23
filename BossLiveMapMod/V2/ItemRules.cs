using System;

namespace BossLiveMapMod.V2
{
    internal static class ItemRules
    {
        public const int White = 0, Green = 1, Blue = 2, Purple = 3, Gold = 4, LightRed = 5, Red = 6;
        public const int Auto = 0, Always = 1, Hide = -1;

        public static int Grade(int grade) => Math.Max(White, Math.Min(Red, grade));
        public static bool Includes(int grade, int low, int high, int rule) =>
            rule == Always || (rule == Auto && grade >= low && grade <= high);

        // The map has seven built-in tiers. DisplayQuality, drop
        // table quality and sale value are three different quantities.
        private static int Price(long sale)
        {
            if (sale >= 10000) return Red;
            if (sale >= 5000) return LightRed;
            if (sale >= 2500) return Gold;
            if (sale >= 1200) return Purple;
            if (sale >= 600) return Blue;
            return sale >= 200 ? Green : White;
        }

        public enum Category { Ordinary, Ammo, Equipment, SpecialGear, Accessory, Dynamic }

        public static int Classify(Category category, int id, int quality, int display, int value)
        {
            int shown = display <= 5 ? Grade(display - 1)
                : display == 6 && quality == 6 ? LightRed : Red;
            switch (category)
            {
                case Category.Dynamic: return display > 0 ? shown : Grade(quality - 1);
                case Category.Ammo:
                    if (display > 0) return display == 5 ? LightRed : shown;
                    if (quality == 1 || quality == 2) return quality - 1;
                    return Math.Min(Gold, Price((long)value * 15));
                case Category.SpecialGear: return Grade(quality - 2);
                case Category.Equipment: return quality <= 7 ? Grade(quality - 1) : Price(value / 2);
                case Category.Accessory: return quality <= 7 ? Grade(quality - 1) : shown;
                default: return id == 862 || id == 1238 ? Gold : Math.Max(shown, Price(value / 2));
            }
        }

        // Normalise the query once per edit. A space means "and"; individual
        // terms may match different fields, including an item's numeric ID.
        internal static readonly string[] NoTerms = Array.Empty<string>();
        internal static string[] Terms(string query) => string.IsNullOrWhiteSpace(query)
            ? NoTerms : query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        internal static bool Matches(string[] terms, string label, string key, string other = null, string id = null)
        {
            foreach (string term in terms)
                if (!Contains(label, term) && !Contains(key, term) && !Contains(other, term) && !Contains(id, term))
                    return false;
            return true;
        }
        internal static int Rank(string[] terms, string name, string key, string id = null)
        {
            if (terms.Length != 1) return 0;
            string term = terms[0];
            if (term == id) return 0;
            if (string.Equals(term, name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(term, key, StringComparison.OrdinalIgnoreCase)) return 1;
            if (name != null && name.StartsWith(term, StringComparison.OrdinalIgnoreCase)) return 2;
            return 3;
        }
        private static bool Contains(string value, string term) =>
            value != null && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
