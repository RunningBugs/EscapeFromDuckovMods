using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BossLiveMapMod.V2
{
    // Map controls use small shared alpha masks instead of relying on symbol
    // glyphs that are missing in some language fonts.
    internal enum Shape { Left, Right, Card, Disk, Target, Parcel, Floor, Filter, Search, Chevron }
    internal static class MapShapes
    {
        private static readonly Dictionary<Shape, Sprite> sprites = new Dictionary<Shape, Sprite>();
        internal static readonly Color Night = new Color32(11, 23, 34, 251);
        internal static readonly Color Edge = new Color32(116, 150, 168, 85);
        internal static readonly Color Mint = new Color32(113, 233, 202, 255);
        internal static readonly Color Honey = new Color32(255, 205, 117, 255);
        internal static readonly Color Quiet = new Color32(41, 60, 76, 255);
        internal static readonly Color Deep = new Color32(9, 25, 35, 255);

        private static float Length(float x, float y) => Mathf.Sqrt(x*x + y*y);
        private static float Line(float x, float y, float a, float b, float c, float d)
        {
            float u = c - a, v = d - b;
            float k = Mathf.Clamp01(((x-a)*u + (y-b)*v) / (u*u+v*v));
            return Length(x-a-k*u,y-b-k*v) - 1.08f;
        }
        private static float Distance(Shape shape, float x, float y)
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y), r = Length(x,y);
            switch (shape)
            {
                case Shape.Left: return Length(Mathf.Min(0,x),y) - 11.92f;
                case Shape.Right: return Length(Mathf.Max(0,x),y) - 11.92f;
                case Shape.Card: return Length(Mathf.Max(0,ax-3),Mathf.Max(0,ay-3)) - 9;
                case Shape.Disk: return r - 11.86f;
                case Shape.Target:
                    return Mathf.Min(Mathf.Min(Mathf.Abs(r-7.4f)-1.12f,r-2.35f),
                        Mathf.Min(Line(ax,ay,6,0,10.9f,0),Line(ax,ay,0,6,0,10.9f)));
                case Shape.Parcel:
                    float side = Mathf.Min(Line(ax,y,0,10,9,5.3f),Line(ax,y,9,5.3f,9,-5.2f));
                    float baseEdge = Mathf.Min(Line(ax,y,0,-10,9,-5.2f),Line(x,y,0,0,0,-10));
                    return Mathf.Min(Mathf.Min(side,baseEdge),Mathf.Min(Line(ax,y,0,0,9,5.3f),Line(x,y,-4.5f,7.6f,4.5f,2.5f)));
                case Shape.Floor:
                    return Mathf.Min(Mathf.Min(Line(x,y,0,10,0,-3.8f), Line(ax,y,0,-4,5,1)),
                        Mathf.Min(Line(ax,y,0,-8.7f,9,-8.7f),Line(ax,y,9,-8.7f,9,-4.4f)));
                case Shape.Filter:
                    return Mathf.Min(Mathf.Min(Line(ax,y,0,7,9.6f,7),Line(ax,y,0,0,6.3f,0)),Line(ax,y,0,-7,2.4f,-7));
                case Shape.Search:
                    return Mathf.Min(Mathf.Abs(Length(x+2,y-2)-7)-1.1f,Line(x,y,3,-3,9,-9));
                default: return Line(ax,y,0,-3.25f,6.5f,3.25f);
            }
        }

        internal static Sprite Get(Shape shape)
        {
            if (sprites.TryGetValue(shape,out var found) && found != null) return found;
            const int n = 72;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) {
                name = "BLM " + shape, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[n*n];
            for (int y = 0; y < n; ++y)
                for (int x = 0; x < n; ++x)
                {
                    float dist = Distance(shape, (x+.5f)/3 - 12, (y+.5f)/3 - 12);
                    byte a=(byte)(255 * Mathf.Clamp01(.5f - dist*1.25f));
                    pixels[y*n+x] = new Color32(255,255,255,a);
                }
            tex.SetPixels32(pixels);
            tex.Apply(false,true);
            var border = shape == Shape.Card ? Vector4.one*30 :
                (shape == Shape.Left || shape == Shape.Right) ? new Vector4(35,0,35,0) : Vector4.zero;
            var sprite = Sprite.Create(tex, new Rect(0,0,n,n), Vector2.one*.5f, 300,0,SpriteMeshType.FullRect,border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprites[shape] = sprite;
        }

        // For the pill, draw the cap at the actual height, then stretch only
        // the inner edge. Both buttons meet on the same pixel column.
        internal static void Half(Image image, bool right)
        {
            image.sprite = Get(right ? Shape.Right : Shape.Left);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = .55f;
        }
        internal static Image Stamp(Transform parent, Shape shape, Color color, float x, float y, float size)
        {
            var glyph = Ui.Icon(parent,"Glyph_"+shape,x,y,size,size);
            Ui.Picture(glyph,Get(shape),color);
            return glyph;
        }
        internal static Image Card(RectTransform rt, Color fill, bool interactive = false)
        {
            var img = Ui.Surface(rt,fill,interactive);
            img.sprite = Get(Shape.Card);
            img.pixelsPerUnitMultiplier = .75f;
            return img;
        }

        internal static void Release()
        {
            foreach (var sprite in sprites.Values)
                if (sprite != null) { UnityEngine.Object.Destroy(sprite.texture); UnityEngine.Object.Destroy(sprite); }
            sprites.Clear();
        }
    }
}
