using System;
using Duckov.MiniMaps.UI;
using SodaCraft.Localizations;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BossLiveMapMod.V2
{
    internal static class Ui
    {
        public static readonly Color Ink = new Color32(242, 247, 250, 255);
        public static readonly Color Muted = new Color32(169, 195, 210, 255);
        public static readonly Color Dark = new Color32(12, 25, 37, 246);
        public static readonly Color Row = new Color32(34, 53, 69, 248);
        public static readonly Color Selected = new Color32(35, 82, 86, 255);
        public static readonly Color Green = new Color32(108, 232, 196, 255);
        public static readonly Color Amber = new Color32(255, 203, 107, 255);
        public static readonly Color Dull = new Color32(69, 88, 104, 240);
        private static Sprite rounded;
        private static Texture2D corners;

        public static string Text(string zh, string en)
        {
            var language = LocalizationManager.CurrentLanguage;
            return language == SystemLanguage.Chinese || language == SystemLanguage.ChineseSimplified ||
                   language == SystemLanguage.ChineseTraditional ? zh : en;
        }

        // All controls use a common coordinate system based on the map's
        // usable rectangle. Do not multiply Canvas.scaleFactor by DPI again.
        public static float Scale(RectTransform view) =>
            Mathf.Max(.01f, Mathf.Min(view.rect.height / 1080f, view.rect.width / 1380f));

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.pivot = rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static Sprite Rounded()
        {
            if (rounded != null) return rounded;
            const int size = 24;
            corners = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                name = "BLM shape", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x - 11.5f) - 4);
                    float dy = Mathf.Max(0, Mathf.Abs(y - 11.5f) - 4);
                    corners.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(8 - Mathf.Sqrt(dx * dx + dy * dy))));
                }
            corners.Apply(false, true);
            rounded = Sprite.Create(corners, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
                100, 0, SpriteMeshType.FullRect, new Vector4(9, 9, 9, 9));
            rounded.hideFlags = HideFlags.HideAndDontSave;
            return rounded;
        }

        public static void Release()
        {
            MapControls.Release();
            MapShapes.Release();
            if (rounded != null) UnityEngine.Object.Destroy(rounded);
            if (corners != null) UnityEngine.Object.Destroy(corners);
            rounded = null;
            corners = null;
        }

        public static Image Surface(RectTransform rt, Color color, bool interactive = false)
        {
            var fill = rt.gameObject.AddComponent<Image>();
            fill.sprite = Rounded();
            fill.type = Image.Type.Sliced;
            fill.color = color;
            fill.raycastTarget = interactive;
            return fill;
        }

        public static Image Icon(Transform parent, string name, float x, float y, float w, float h)
        {
            var im = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            im.raycastTarget = false;
            im.preserveAspect = true;
            im.enabled = false;
            return im;
        }

        public static void Picture(Image image, Sprite sprite, Color tint)
        {
            if (image.sprite != sprite) image.sprite = sprite;
            if (image.color != tint) image.color = tint;
            bool visible = sprite != null;
            if (image.enabled != visible) image.enabled = visible;
        }

        public static TextMeshProUGUI Label(Transform parent, string id, string text, float x,
            float y, float w, float h, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool bold = false)
        {
            var label = Rect(parent, id, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.richText = false;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontSize = size;
            label.fontSizeMin = Mathf.Min(size, Mathf.Max(13f, size * .7f));
            label.fontSizeMax = size;
            label.enableAutoSizing = true;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = align;
            label.color = color;
            label.text = text;
            return label;
        }

        internal static Navigation NoNav => new Navigation { mode = Navigation.Mode.None };
    }

    internal sealed class Tile
    {
        public readonly RectTransform Rect;
        public readonly Image Fill;
        public readonly TextMeshProUGUI Text;
        public readonly Button Button;
        public Tile(Transform parent, string id, string text, float x, float y, float w, float h, Action click, float size = 18)
        {
            Rect = Ui.Rect(parent, id, x, y, w, h);
            Fill = Ui.Surface(Rect, Ui.Row, true);
            Button = Rect.gameObject.AddComponent<Button>();
            Button.targetGraphic = Fill;
            Button.navigation = Ui.NoNav;
            var colors = Button.colors;
            colors.highlightedColor = new Color(1.24f, 1.24f, 1.24f);
            colors.pressedColor = new Color(.78f, .78f, .78f);
            colors.disabledColor = new Color(.7f, .7f, .7f, .65f);
            colors.fadeDuration = .07f;
            Button.colors = colors;
            Button.onClick.AddListener(() => click());
            if (text != null) Text = Ui.Label(Rect, id + "_Label", text, 5, 1, w - 10, h - 2,
                size, Ui.Ink, TextAlignmentOptions.Center, true);
        }

        public void Select(bool on)
        {
            Fill.color = on ? Ui.Selected : Ui.Row;
            if (Text != null) Text.color = on ? Ui.Green : Ui.Muted;
        }

        public void Accent()
        {
            Fill.color = Ui.Amber;
            Text.color = Ui.Dark;
        }

        public void Visible(bool show)
        {
            if (Rect.gameObject.activeSelf != show) Rect.gameObject.SetActive(show);
        }
    }

    internal sealed class PageWheel : MonoBehaviour, IScrollHandler
    {
        public Action<int> Turn;
        private float next;
        public void OnScroll(PointerEventData data)
        {
            if (Time.unscaledTime >= next && Mathf.Abs(data.scrollDelta.y) > 0)
            {
                Turn?.Invoke(data.scrollDelta.y > 0 ? -1 : 1);
                next = Time.unscaledTime + .12f;
            }
            data.Use();
        }
    }

    internal sealed class ModeSwitch : IDisposable
    {
        private readonly RectTransform root, parent, thumb;
        private readonly Image track;
        private readonly TextMeshProUGUI label;
        private readonly Toggle toggle;
        private int width, height;
        private Vector2 lastRect;
        private float recheck;

        public ModeSwitch(MiniMapView view, bool enabled, Action<bool> request)
        {
            parent = (RectTransform)view.transform;
            root = Ui.Rect(parent, "BLM_Version", 0, 0, 164, 44);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
            root.anchoredPosition = new Vector2(-18, -16);
            var background = Ui.Surface(root, Ui.Dark, true);
            label = Ui.Label(root, "ModeLabel", "", 9, 0, 94, 44, 19, Ui.Ink, TextAlignmentOptions.Center, true);
            track = Ui.Surface(Ui.Rect(root, "Track", 108, 10, 44, 24), Ui.Dull);
            thumb = Ui.Rect(track.transform, "Knob", 3, 3, 18, 18);
            Ui.Surface(thumb, Ui.Ink);
            toggle = root.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.navigation = Ui.NoNav;
            toggle.SetIsOnWithoutNotify(enabled);
            toggle.onValueChanged.AddListener(v => { Refresh(); request(v); });
            Refresh();
        }

        internal bool BelongsTo(MiniMapView view) => root != null && parent == view.transform;
        internal void CheckResolution()
        {
            if (Time.unscaledTime < recheck) return;
            recheck = Time.unscaledTime + .25f;
            if (width == Screen.width && height == Screen.height && parent.rect.size == lastRect) return;
            Fit();
        }

        private void Fit()
        {
            lastRect = parent.rect.size;
            width = Screen.width;
            height = Screen.height;
            float scale = Ui.Scale(parent);
            root.localScale = new Vector3(scale, scale, 1);
            root.anchoredPosition = new Vector2(-18, -16) * scale;
        }

        internal void Refresh()
        {
            if (root == null) return;
            label.text = Ui.Text("新版地图", "New map");
            track.color = toggle.isOn ? (Color)new Color32(32, 166, 132, 255) : Ui.Dull;
            thumb.anchoredPosition = new Vector2(toggle.isOn ? 23 : 3, -3);
        }

        internal void Show()
        {
            Fit();
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }

        internal void Hide() { if (root != null) root.gameObject.SetActive(false); }
        public void Dispose()
        {
            if (root == null) return;
            Hide();
            UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
