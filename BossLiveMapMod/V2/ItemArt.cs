using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BossLiveMapMod.V2
{
    // A uGUI Outline multiplies a coloured texture by the effect colour.
    // Use a white alpha silhouette behind the untouched inventory sprite
    // so even near-black guns have a clean, correctly coloured contour.
    internal sealed class ItemArt : IDisposable
    {
        private const int Side = 72, Pad = 5;
        private readonly Dictionary<Sprite, Sprite> masks = new Dictionary<Sprite, Sprite>();
        private readonly Dictionary<Sprite, List<ItemGlyph>> waiting = new Dictionary<Sprite, List<ItemGlyph>>();
        private readonly Queue<Sprite> queue = new Queue<Sprite>();
        private Texture2D buffer;
        internal int Count => masks.Count;
        internal int Pending => queue.Count;
        internal void Request(ItemGlyph glyph, Sprite sprite)
        {
            if (masks.TryGetValue(sprite, out var mask))
            {
                glyph.SetMask(sprite, mask);
                return;
            }
            if (!waiting.TryGetValue(sprite, out var batch))
            {
                batch = new List<ItemGlyph>();
                waiting.Add(sprite, batch);
                queue.Enqueue(sprite);
            }
            batch.Add(glyph);
        }

        internal void Process()
        {
            // Bounded work for a newly opened map. Read a tiny thumbnail
            // once per distinct icon, never for movement, panning or zoom.
            for (int n = 0; n < 3 && queue.Count > 0; ++n)
            {
                var sprite = queue.Dequeue();
                var batch = waiting[sprite];
                waiting.Remove(sprite);
                if (sprite == null) continue;
                bool needed = false;
                foreach (var target in batch) if (target.Wants(sprite)) { needed = true; break; }
                if (!needed) continue;
                Sprite mask = null;
                try { mask = Build(sprite); }
                catch (Exception ex) { Debug.LogWarning("[BossLiveMapMod] Item contour: " + ex.Message); }
                masks[sprite] = mask;
                foreach (var target in batch) target.SetMask(sprite, mask);
            }
        }

        private Sprite Build(Sprite source)
        {
            if (source.texture == null || source.rect.width < 1 || source.rect.height < 1) return null;
            var uv = DataUtility.GetOuterUV(source);
            var pad = DataUtility.GetPadding(source);
            float factor = Side / Mathf.Max(source.rect.width, source.rect.height);
            int w = Mathf.Clamp(Mathf.RoundToInt((source.rect.width - pad.x - pad.z) * factor), 1, Side);
            int h = Mathf.Clamp(Mathf.RoundToInt((source.rect.height - pad.y - pad.w) * factor), 1, Side);
            if (buffer == null)
                buffer = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var old = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(source.texture, rt, new Vector2(uv.z - uv.x, uv.w - uv.y), new Vector2(uv.x, uv.y));
                RenderTexture.active = rt;
                buffer.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
            }
            var pixels = buffer.GetPixels32();
            int extent = Side + 2 * Pad;
            var result = new Color32[extent * extent];
            int x0 = Pad + Mathf.RoundToInt((Side - factor * source.rect.width) * .5f + pad.x * factor);
            int y0 = Pad + Mathf.RoundToInt((Side - factor * source.rect.height) * .5f + pad.y * factor);
            // Circular maximum filter with a soft outer pixel.
            for (int y = -3; y < h + 3; ++y)
                for (int x = -3; x < w + 3; ++x)
                {
                    int alpha = 0;
                    for (int j = Mathf.Max(y - 3, 0); j <= y + 3 && j < h && alpha < 255; ++j)
                        for (int i = Mathf.Max(x - 3, 0); i <= x + 3 && i < w && alpha < 255; ++i)
                        {
                            int d2 = (x-i)*(x-i) + (y-j)*(y-j);
                            if (d2 > 12) continue;
                            int a = pixels[i + Side * j].a;
                            if (d2 > 8) a = a * (13 - d2) / 5;
                            if (a > alpha) alpha = a;
                        }
                    result[x0 + x + (y0 + y) * extent] = new Color32(255, 255, 255, (byte)alpha);
                }
            var texture = new Texture2D(extent, extent, TextureFormat.RGBA32, false) {
                name = "BLM outline", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(result);
            texture.Apply(false, true);
            var mask = Sprite.Create(texture, new Rect(0, 0, extent, extent), new Vector2(.5f, .5f),
                100, 0, SpriteMeshType.FullRect);
            mask.hideFlags = HideFlags.HideAndDontSave;
            return mask;
        }

        internal static float Width(float size) => size * ((Side + 2f * Pad) / Side);

        public void Dispose()
        {
            foreach (var mask in masks.Values)
            {
                if (mask == null) continue;
                Object.Destroy(mask.texture);
                Object.Destroy(mask);
            }
            if (buffer != null) Object.Destroy(buffer);
            buffer = null;
            masks.Clear();
            queue.Clear();
            waiting.Clear();
        }
    }

    internal sealed class ItemGlyph
    {
        internal readonly RectTransform Rect;
        internal readonly Image Stroke, Image;
        internal ItemIcon Item;
        private IconShadow shadow;
        private bool shadows;
        internal ItemGlyph(RectTransform parent, string id, float size)
        {
            Rect = Ui.Rect(parent, id, 0, 0, size, size);
            Rect.anchorMax = Rect.anchorMin = Rect.pivot = Vector2.one * .5f;
            float outline = ItemArt.Width(size);
            float pad = (size - outline) / 2;
            Stroke = Ui.Icon(Rect, "Quality", pad, pad, outline, outline);
            Image = Ui.Icon(Rect, "Item", 0, 0, size, size);
        }
        internal void Draw(ItemTracker tracker, ItemIcon item, float opacity, float x, float y, bool showShadow = false)
        {
            if (!Rect.gameObject.activeSelf) Rect.gameObject.SetActive(true);
            Vector2 pos = new Vector2(x,y);
            if (Rect.anchoredPosition != pos) Rect.anchoredPosition = pos;
            bool changed = Item.Sprite != item.Sprite;
            Item = item;
            Ui.Picture(Image, item.Sprite, new Color(1,1,1,opacity));
            var tint = tracker.Colors.Get(item.Grade);
            tint.a = opacity;
            if (Stroke.color != tint) Stroke.color = tint;
            shadows = showShadow;
            if (!changed)
            {
                shadow.Apply(Stroke, shadows);
                return;
            }
            shadow.Hide();
            Ui.Picture(Stroke, null, tint);
            tracker.Art.Request(this, item.Sprite);
        }
        internal bool Wants(Sprite sprite) => Rect != null && Item.Sprite == sprite;
        internal void SetMask(Sprite sprite, Sprite mask)
        {
            if (!Wants(sprite)) return;
            // The outline arrives asynchronously. Use the current toggle and
            // cast from the silhouette behind both the artwork and its rim.
            Ui.Picture(Stroke, mask, Stroke.color);
            shadow.Apply(Stroke, shadows);
        }
        internal void Hide()
        {
            if (!Rect.gameObject.activeSelf) return;
            shadows = false;
            shadow.Hide();
            Rect.gameObject.SetActive(false);
            Item = default;
            Image.sprite = Stroke.sprite = null;
        }
    }
}
