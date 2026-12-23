using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static BossLiveMapMod.V2.Ui;

namespace BossLiveMapMod.V2
{
    internal static class MapControls
    {
        internal static readonly Color Sheet = new Color32(13, 26, 40, 253);
        internal static readonly Color Block = new Color32(23, 40, 55, 255);
        internal static readonly Color Line = new Color32(49, 72, 88, 255);
        internal static readonly Color Picked = new Color32(29, 86, 87, 255);
        private static Sprite gear;
        internal static void Cog(RectTransform parent, Color tint)
        {
            if (gear == null)
            {
                const int size = 80;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                    name = "BLM settings", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; ++y)
                    for (int x = 0; x < size; ++x)
                    {
                        float dx = x - 39.5f, dy = y - 39.5f;
                        float radius = Mathf.Sqrt(dx * dx + dy * dy);
                        float tooth = Mathf.Clamp01((Mathf.Cos(Mathf.Atan2(dy,dx) * 8) - .32f) * 2.65f);
                        float alpha = Mathf.Clamp01(radius - 12) * Mathf.Clamp01(29 + 9 * tooth - radius);
                        pixels[y * size + x] = new Color32(255,255,255,(byte)(255 * alpha));
                    }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                gear = Sprite.Create(texture, new Rect(0,0,size,size), Vector2.one * .5f);
                gear.hideFlags = HideFlags.HideAndDontSave;
            }
            var rt = Ui.Icon(parent, "Cog", 0, 0, 25, 25);
            rt.rectTransform.anchorMin = rt.rectTransform.anchorMax = rt.rectTransform.pivot = Vector2.one * .5f;
            rt.rectTransform.anchoredPosition = Vector2.zero;
            Ui.Picture(rt, gear, tint);
        }

        internal static void Release()
        {
            if (gear != null)
            {
                UnityEngine.Object.Destroy(gear.texture);
                UnityEngine.Object.Destroy(gear);
                gear = null;
            }
        }

        internal static void Divider(RectTransform root, float x, float y, float w)
        {
            var line = Ui.Rect(root, "Divider", x, y, w, 1).gameObject.AddComponent<Image>();
            line.raycastTarget = false;
            line.color = Line;
        }

        internal static TextMeshProUGUI Note(RectTransform parent, string id, string text, float x, float y, float width, float height)
        {
            var label = Label(parent, id, text, x, y, width, height, 16, Muted);
            label.enableWordWrapping = true;
            return label;
        }
    }

    internal sealed class OptionRow
    {
        private readonly Tile tile;
        private readonly RectTransform thumb;
        private readonly Image track;
        internal OptionRow(RectTransform parent, string key, string title, float y, float width,
            Action action, string hint = null, float left = 0)
        {
            float height = hint == null ? 42 : 68;
            tile = new Tile(parent, "BLM_" + key, null, left, y, width, height, action);
            tile.Fill.color = MapControls.Block;
            var rt = tile.Rect;
            Label(rt, key + "Title", title, 14, hint == null ? 0 : 3, width - 90, hint == null ? 42 : 32, 19, Ink,
                TextAlignmentOptions.MidlineLeft, true);
            if (hint != null)
                MapControls.Note(rt, key + "Hint", hint, 14, 29, width - 90, 35);
            track = Surface(Ui.Rect(rt, "Track", width - 60, (height - 24) / 2, 46, 24), Dull);
            thumb = Ui.Rect(track.transform, "Knob", 3, 3, 18, 18);
            Surface(thumb, Ink);
        }
        internal void Set(bool value)
        {
            thumb.anchoredPosition = new Vector2(value ? 25 : 3, -3);
            track.color = value ? (Color)new Color32(34, 170, 133, 255) : Dull;
        }
    }

    internal sealed class LevelSlider
    {
        private readonly TextMeshProUGUI label;
        private readonly Slider slider;
        private readonly Image fill, knob;
        private readonly ItemColors palette;
        private readonly Image[] notches;
        internal LevelSlider(RectTransform parent, string key, string title, int low, int high, float x,
            float y, float width, Action<int> changed, ItemColors colors = null)
        {
            palette = colors;
            Label(parent,key + "Title", title,x,y,97,40,17,Ink);
            label = Label(parent,key + "Value","",x + width - 86,y,86,40,17,Green,TextAlignmentOptions.MidlineRight,true);
            float w = width - 196;
            var rt = Ui.Rect(parent,"BLM_"+key,x+100,y,w,40);
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            Surface(Ui.Rect(rt,"Track",10,17,w-20,6), Dull);
            var path = Ui.Rect(rt,"Path",10,17,w-20,6);
            var bar = Ui.Rect(path,"Value",0,0,0,0);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.one;
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            fill = Surface(bar, Green);
            if (colors != null)
            {
                notches = new Image[QualityPalette.Count];
                for (int i = 0; i < notches.Length; i++)
                    notches[i] = Surface(Ui.Rect(rt,"Notch",6 + (w-20)*i/(notches.Length-1),15,9,10),colors.Get(i));
            }
            var handles = Ui.Rect(rt,"Handles",10,9,w-20,22);
            var handle = Ui.Rect(handles,"Thumb",0,0,18,0);
            handle.pivot = Vector2.one*.5f;
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.up;
            handle.anchoredPosition = Vector2.zero;
            knob = Surface(handle,Ink);
            var core = Ui.Rect(handle,"Core",3,3,12,16);
            Surface(core, Green);
            slider = rt.gameObject.AddComponent<Slider>();
            slider.navigation = NoNav;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            slider.minValue = low;
            slider.maxValue = high;
            slider.fillRect = bar;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.onValueChanged.AddListener(value => changed(Mathf.RoundToInt(value)));
        }

        internal void Set(int value)
        {
            slider.SetValueWithoutNotify(value);
            if (notches != null)
                for (int i = 0; i < notches.Length; ++i) notches[i].color = palette.Get(i);
            var color = palette == null ? Green : palette.Get(value);
            fill.color = color;
            knob.transform.GetChild(0).GetComponent<Image>().color = color;
            label.text = palette == null ? value + "%" : ItemColors.Name(value);
            label.color = palette == null ? Green : palette.Label(value);
        }
    }
}
