using System;
using System.Collections.Generic;
using System.Globalization;

namespace BossLiveMapMod.V2
{
    // Keys are independent of the UI language. The profile stores only
    // user overrides, so a new tier can get its default without migration.
    internal static class QualityPalette
    {
        internal const int Count = ItemRules.Red + 1;
        private static readonly string[] Keys = { "White","Green","Blue","Purple","Gold","LightRed","Red" };
        private static readonly int[] Defaults = {
            0xFFFFFF, 0x7CFF7C, 0x7CD5FF, 0xD0ACFF, 0xFFDC24, 0xFF5858, 0xBB0000
        };

        internal static string Key(int grade) => Keys[grade];
        internal static int Original(int grade) => Defaults[grade];
        internal static string Hex(int rgb) => "#" + rgb.ToString("X6", CultureInfo.InvariantCulture);

        internal static bool TryRgb(string text, out int rgb)
        {
            rgb = 0;
            if (string.IsNullOrEmpty(text)) return false;
            var s = text.Trim();
            int start = s.Length == 7 && s[0] == '#' ? 1 : 0;
            if (s.Length - start != 6) return false;
            int value = 0;
            for (int i = start; i < s.Length; ++i)
            {
                char c = s[i];
                int n = c >= '0' && c <= '9' ? c - '0' :
                    c >= 'A' && c <= 'F' ? c - 'A' + 10 : c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1;
                if (n < 0) return false;
                value = (value << 4) | n;
            }
            rgb = value;
            return true;
        }

        internal static int Read(Preferences p, int grade)
        {
            if (p?.QualityColors != null && p.QualityColors.TryGetValue(Keys[grade], out string s)
                && TryRgb(s, out int value)) return value;
            return Defaults[grade];
        }

        internal static bool Set(Preferences p, int grade, int rgb)
        {
            if ((uint)grade >= Count || (uint)rgb > 0xFFFFFF || Read(p,grade) == rgb) return false;
            if (rgb == Defaults[grade]) p.QualityColors.Remove(Keys[grade]);
            else p.QualityColors[Keys[grade]] = Hex(rgb);
            return true;
        }

        internal static void Normalize(Preferences p)
        {
            var raw = p.QualityColors;
            p.QualityColors = new SortedDictionary<string,string>(StringComparer.Ordinal);
            if (raw == null) return;
            foreach (var kv in raw)
            {
                if (!TryRgb(kv.Value,out int value)) continue;
                for (int grade = 0; grade < Count; ++grade)
                    if (string.Equals(kv.Key,Keys[grade],StringComparison.OrdinalIgnoreCase))
                    {
                        Set(p,grade,value);
                        break;
                    }
            }
        }
    }
}
