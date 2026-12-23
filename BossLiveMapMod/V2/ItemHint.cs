using ItemStatsSystem;
using TMPro;
using UnityEngine;
using static BossLiveMapMod.V2.Ui;

namespace BossLiveMapMod.V2
{
    // Several ammunition variants share their inventory image. Give the
    // pointer a delayed, non-interactive readout without adding map labels.
    internal sealed class ItemHint
    {
        private readonly RectTransform parent;
        private RectTransform box;
        private TextMeshProUGUI title, detail;
        private ItemIcon current;
        private string source;
        private float since;

        internal ItemHint(RectTransform view) { parent = view; }
        internal void Hide()
        {
            if (box != null && box.gameObject.activeSelf) box.gameObject.SetActive(false);
            current = default;
            source = null;
        }

        internal void Show(ItemTracker tracker, float now, Vector2 mouse, ItemIcon item, string from)
        {
            if (item.Sprite == null) { Hide(); return; }
            if (!item.Same(current) || from != source)
            {
                Hide();
                current = item;
                source = from;
                since = now;
                return;
            }
            if (now - since < .22f) return;
            if (box == null)
            {
                box = Ui.Rect(parent, "BLM_ItemHint", 0, 0, 284, 66);
                Surface(box, MapControls.Sheet);
                title = Label(box, "HintName", "", 12, 3, 260, 32, 18, Ink, bold:true);
                detail = Label(box, "HintSource", "", 12, 34, 260, 26, 16, Muted);
                box.gameObject.SetActive(false);
            }
            if (!box.gameObject.activeSelf)
            {
                box.gameObject.SetActive(true);
                box.SetAsLastSibling();
                string name = ItemAssetsCollection.GetMetaData(item.Type).DisplayName;
                title.text = string.IsNullOrWhiteSpace(name) ? "ID " + item.Type : name;
                title.color = tracker.Colors.Label(item.Grade);
                detail.text = from + "  ·  " + ItemColors.Name(item.Grade) + "  ·  ID " + item.Type;
            }
            var screen = parent.rect.size;
            float scale = Ui.Scale(parent);
            box.localScale = new Vector3(scale,scale,1);
            float x = screen.x * (mouse.x / Screen.width);
            float y = screen.y * (1 - mouse.y / Screen.height);
            // The game's top tabs and legend render above the map canvas.
            // Stay inside their real canvas extents, even at twice HUD scale.
            float width = 284 * scale, height = 66 * scale;
            float right = screen.x - Mathf.Min(230,screen.x * .16f);
            float left = x + 22 * scale;
            if (left + width > right) left = x - width - 22 * scale;
            left = Mathf.Clamp(left, 8 * scale, right - width);
            float floor = screen.y - (left < 955 ? 236 : 10 * scale);
            float ceiling = Mathf.Min(156, floor - height);
            float top = y - height - 24 * scale;
            if (top < ceiling) top = y + 24 * scale;
            box.anchoredPosition = new Vector2(left, -Mathf.Clamp(top,ceiling,floor - height));
        }

        internal void Dispose()
        {
            if (box != null) { Hide(); UnityEngine.Object.Destroy(box.gameObject); }
        }
    }
}
