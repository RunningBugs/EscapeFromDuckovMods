using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BossLiveMapMod.V2
{
    // Small, texture-free HSV controls. Only the colour plane needs to
    // rebuild its mesh when the hue changes. No per-frame UI polling.
    internal sealed class ColorField : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private bool strip;
        private float hue;
        private RectTransform cursor;
        private Action<float,float,bool> edit;

        internal static ColorField Create(RectTransform parent, string name, float x, float y, float width,
            float height, bool strip, Action<float,float,bool> edit)
        {
            var rt = Ui.Rect(parent, "BLM_" + name, x, y, width, height);
            var field = rt.gameObject.AddComponent<ColorField>();
            field.strip = strip;
            field.edit = edit;
            field.raycastTarget = true;
            var rim = MapShapes.Stamp(rt,Shape.Disk,new Color32(10,16,26,210),0,0,22);
            field.cursor = rim.rectTransform;
            field.cursor.pivot = Vector2.one * .5f;
            MapShapes.Stamp(rim.transform,Shape.Disk,Color.white,2,2,18);
            MapShapes.Stamp(rim.transform,Shape.Disk,Color.white,5,5,12);
            return field;
        }

        internal void Show(float h, float s, float v)
        {
            if (!strip && hue != h)
            {
                hue = h;
                SetVerticesDirty();
            }
            var r = rectTransform.rect;
            cursor.anchoredPosition = new Vector2((strip ? h : s) * r.width, (strip ? -.5f : v-1)*r.height);
            cursor.GetChild(1).GetComponent<Image>().color = strip ? Color.HSVToRGB(h,1,1) : Color.HSVToRGB(h,s,v);
        }

        private void Read(PointerEventData e, bool commit)
        {
            if (e.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var p))
                return;
            Rect r = rectTransform.rect;
            edit(Mathf.InverseLerp(r.xMin,r.xMax,p.x), Mathf.InverseLerp(r.yMin,r.yMax,p.y),commit);
            e.Use();
        }

        public void OnPointerDown(PointerEventData e) => Read(e,false);
        public void OnDrag(PointerEventData e) => Read(e,false);
        public void OnPointerUp(PointerEventData e) => Read(e,true);

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            int cols = strip ? 6 : 18, rows = strip ? 1 : 14;
            Rect r = rectTransform.rect;
            for (int j = 0; j <= rows; ++j)
                for (int i = 0; i <= cols; ++i)
                {
                    float u = (float)i / cols, v = (float)j / rows;
                    var pos = new Vector3(r.xMin + r.width*u, r.yMin + r.height*v, 0);
                    var rgb = strip ? Color.HSVToRGB(u,1,1) : Color.HSVToRGB(hue,u,v);
                    vertices.AddVert(pos, rgb, Vector2.zero);
                    if (j == 0 || i == 0) continue;
                    int k = j*(cols+1)+i;
                    vertices.AddTriangle(k-cols-2,k-1,k);
                    vertices.AddTriangle(k-cols-2,k,k-cols-1);
                }
        }
    }
}
