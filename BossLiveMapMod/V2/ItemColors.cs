using ItemStatsSystem;
using UnityEngine;

namespace BossLiveMapMod.V2
{
    // Grade assignment is always local. Visual choices change only RGB.
    internal sealed class ItemColors
    {
        private static readonly string[] English = { "White", "Green", "Blue", "Purple", "Gold", "Light red", "Red" };
        private static readonly string[] Chinese = { "白", "绿", "蓝", "紫", "金", "浅红", "大红" };
        private readonly Color[] colors = new Color[QualityPalette.Count];
        internal int Revision { get; private set; }
        internal static string Name(int grade) => Ui.Text(Chinese[grade], English[grade]);
        internal Color Get(int grade) => colors[ItemRules.Grade(grade)];

        internal static Color ColorOf(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        internal void Load(Preferences options)
        {
            for (int i = 0; i < colors.Length; ++i)
                colors[i] = ColorOf(QualityPalette.Read(options,i));
            ++Revision;
        }

        // Preserve the exact RGB on contours and chips. Only text against
        // the dark panels needs a lightness floor for dark user colours.
        internal Color Label(int grade)
        {
            Color c = Get(grade);
            float luma = .2126f * c.r + .7152f * c.g + .0722f * c.b;
            return luma >= .64f ? c : Color.Lerp(c, Color.white, (.64f - luma) / (1 - luma));
        }

        internal int Grade(Item item)
        {
            if (item == null) return ItemRules.White;
            var tags = item.Tags;
            ItemRules.Category type;
            if (ItemAssetsCollection.TryGetDynamicEntry(item.TypeID, out _)) type = ItemRules.Category.Dynamic;
            else if (tags.Contains("Bullet")) type = ItemRules.Category.Ammo;
            else if (tags.Contains("Equipment"))
                type = tags.Contains("Special") && !item.name.Contains("StormProtection")
                    ? ItemRules.Category.SpecialGear : ItemRules.Category.Equipment;
            else if (tags.Contains("Accessory")) type = ItemRules.Category.Accessory;
            else type = ItemRules.Category.Ordinary;
            return ItemRules.Classify(type, item.TypeID, item.Quality, (int)item.DisplayQuality, item.Value);
        }
    }
}
