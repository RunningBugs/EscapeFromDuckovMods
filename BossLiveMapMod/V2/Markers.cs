using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BossLiveMapMod.V2
{
    internal sealed class Marker
    {
        internal readonly RectTransform Rect;
        private readonly Image icon;
        private IconShadow shadow;
        private TextMeshProUGUI caption;
        private Image band;
        private bool portrait;
        internal ItemGlyph Weapon, Ammo;
        internal bool HasWeapon => Weapon != null && Weapon.Rect.gameObject.activeSelf;
        private float lastSize;
        private Vector3 last;
        private bool placed;
        internal Vector3 LocalPoint => last;
        private bool named;
        private Vector2 labelExtent;

        internal Marker(RectTransform parent)
        {
            Rect = Ui.Rect(parent, "BLM_Pin", 0, 0, 0, 0);
            Rect.anchorMax = Rect.anchorMin = Rect.pivot = Vector2.one * .5f;
            icon = Ui.Icon(Rect, "Symbol", -17, -17, 34, 34);
        }

        internal void Style(Sprite sprite, Color tint, bool picture, string name, int textScale,
            ItemTracker tracker, Equipment gear, bool shadows)
        {
            bool armed = gear != null && gear.Weapon.Sprite != null;
            if (armed)
            {
                if (Weapon == null) Weapon = new ItemGlyph(Rect, "BLM_Weapon", 54);
                Weapon.Draw(tracker, gear.Weapon, tint.a, 0, 0, shadows);
                if (gear.Ammo.Sprite != null)
                {
                    if (Ammo == null) Ammo = new ItemGlyph(Rect, "BLM_Ammo", 29);
                    Ammo.Draw(tracker, gear.Ammo, tint.a, 37, -4, shadows);
                }
                else Ammo?.Hide();
            }
            else { Weapon?.Hide(); Ammo?.Hide(); }
            if (portrait != picture)
            {
                portrait = picture;
                float width = picture ? 46 : 34;
                icon.rectTransform.anchoredPosition = new Vector2(-width, width) * .5f;
                icon.rectTransform.sizeDelta = new Vector2(width, width);
            }
            // Model silhouettes sit directly on the map. Keep their own colors
            // and only apply the user's marker opacity.
            Ui.Picture(icon, armed ? null : sprite, picture ? new Color(1, 1, 1, tint.a) : tint);

            shadow.Apply(icon, shadows);
            named = !string.IsNullOrEmpty(name);
            if (!named)
            {
                if (band != null && band.gameObject.activeSelf) band.gameObject.SetActive(false);
                return;
            }
            if (caption == null)
            {
                band = Ui.Surface(Ui.Rect(Rect, "NamePlate", 0, 17, 120, 26), Ui.Dark);
                caption = Ui.Label(band.transform, "PinName", name, 3, 0, 114, 26, 18,
                    Ui.Ink, TextAlignmentOptions.Center, true);
            }
            float size = Mathf.Clamp(textScale * .12f, 13f, 18f);
            if (lastSize != size || caption.text != name)
            {
                lastSize = size;
                caption.fontSizeMax = size;
                caption.fontSizeMin = 12f;
                caption.fontSize = size;
                caption.text = name;
                float w = Mathf.Clamp(Mathf.Ceil(caption.GetPreferredValues(name).x) + 14, 42, 164);
                labelExtent = new Vector2(w, size + 8);
                band.rectTransform.sizeDelta = labelExtent;
                caption.rectTransform.sizeDelta = new Vector2(w - 6, size + 8);
            }
            if (!band.gameObject.activeSelf) band.gameObject.SetActive(true);
            band.rectTransform.anchoredPosition = new Vector2(-band.rectTransform.sizeDelta.x / 2, armed ? -30 : picture ? -26 : -17);
            band.color = new Color(.025f, .055f, .08f, .78f * tint.a);
            caption.color = new Color(1, 1, 1, tint.a);
        }

        internal void Reserve(LabelGrid grid)
        {
            if (HasWeapon)
            {
                grid.Reserve(last.x, last.y, 24, 21);
                if (Ammo != null && Ammo.Rect.gameObject.activeSelf) grid.Reserve(last.x + 37, last.y - 4, 14, 14);
            }
            else grid.ReserveIcon(last.x, last.y, portrait);
        }

        internal void Arrange(LabelGrid grid)
        {
            if (!named || band == null) return;
            bool show = grid == null || grid.TryLabel(last.x, last.y - (HasWeapon ? 30 : portrait ? 26 : 17), labelExtent.x, labelExtent.y);
            if (band.gameObject.activeSelf != show) band.gameObject.SetActive(show);
        }

        public bool Place(Vector3 point)
        {
            if (placed && (point - last).sqrMagnitude < .04f) return false;
            Rect.localPosition = point;
            last = point;
            placed = true;
            return true;
        }

        public void Park()
        {
            shadow.Hide();
            Rect.gameObject.SetActive(false);
            Weapon?.Hide();
            Ammo?.Hide();
            icon.sprite = null;
            placed = false;
        }
    }

    // An isolated, non-interactive child of the real map. Pan is inherited.
    // Cancel the map's rotation and zoom once on this container so the icons
    // stay upright and readable. No SimplePointOfInterest is registered.
    internal sealed class MarkerLayer : IDisposable
    {
        private readonly Stack<Marker> free = new Stack<Marker>();
        private readonly List<MiniMapDisplayEntry> maps = new List<MiniMapDisplayEntry>();
        private readonly RectTransform view;
        private readonly Transform display;
        private readonly RectTransform root;
        internal RectTransform Parent => root;
        private Transform entry;
        private Vector3 center;
        private Matrix4x4 projection;
        private float zoom, scale;
        private Quaternion rotation;
        public int Active { get; private set; }
        public int Created { get; private set; }
        internal bool Ready => entry != null && root != null;

        internal MarkerLayer(MiniMapView map)
        {
            view = (RectTransform)map.transform;
            display = map.GetComponentInChildren<MiniMapDisplay>(true).transform;
            root = Ui.Rect(display, "BLM_Pins", 0, 0, 0, 0);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.localPosition = Vector3.zero;
            root.gameObject.AddComponent<Canvas>();
            root.gameObject.SetActive(false);
        }

        internal void Bind(string sceneId)
        {
            entry = null;
            center = Vector3.zero;
            if (root == null) return;
            display.GetComponentsInChildren(false, maps);
            foreach (var map in maps)
                if (map.SceneID == sceneId && !map.Hide) { entry = map.transform; break; }
            maps.Clear();
            if (entry == null) { root.gameObject.SetActive(false); return; }
            var settings = MiniMapSettings.Instance;
            if (settings != null)
            {
                center = settings.combinedCenter;
                foreach (var part in settings.maps)
                    if (part != null && part.sceneID == sceneId) { center = part.mapWorldCenter; break; }
            }
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            zoom = -1;
            Project();
        }

        public bool Project()
        {
            if (!Ready) return false;
            float factor = display.localScale.x;
            Quaternion angle = display.localRotation;
            if (factor <= .001f || (Mathf.Approximately(zoom, factor) && rotation == angle)) return false;
            zoom = factor;
            rotation = angle;
            scale = Ui.Scale(view);
            root.localScale = Vector3.one * (scale / zoom);
            root.localRotation = Quaternion.Inverse(angle);
            projection = root.worldToLocalMatrix * entry.localToWorldMatrix;
            return true;
        }

        public void Resized()
        {
            if (!Mathf.Approximately(scale, Ui.Scale(view))) zoom = -1;
        }

        public void Show(Actor actor, Sprite sprite, Color tint, bool picture, Preferences options, ItemTracker tracker)
        {
            if (!Ready || sprite == null) { Hide(actor); return; }
            if (actor.Marker == null)
            {
                if (free.Count > 0)
                {
                    actor.Marker = free.Pop();
                    actor.Marker.Rect.gameObject.SetActive(true);
                }
                else
                {
                    actor.Marker = new Marker(root);
                    Created++;
                }
                Active++;
                actor.Position = actor.Transform.position;
                Place(actor);
            }
            actor.Marker.Style(sprite, tint, picture, options.Names && !string.IsNullOrWhiteSpace(actor.Preset.nameKey) ? actor.Kind.Name : null, options.TextSize, tracker, options.WeaponIcons ? actor.Gear : null, options.IconShadows);
        }

        public void Hide(Actor actor)
        {
            var marker = actor.Marker;
            if (marker == null) return;
            if (marker.Rect != null)
            {
                marker.Park();
                free.Push(marker);
            }
            actor.Marker = null;
            Active--;
        }

        public bool Place(Actor actor) => actor.Marker.Place(ProjectPoint(actor.Position));

        internal Vector3 ProjectPoint(Vector3 position)
        {
            Vector3 p = position - center;
            var local = projection.MultiplyPoint3x4(new Vector3(p.x, p.z, 0));
            local.z = 0;
            return local;
        }

        public void Suspend()
        {
            if (root != null) root.gameObject.SetActive(false);
            entry = null;
        }

        public void Dispose()
        {
            Suspend();
            if (root != null) Object.Destroy(root.gameObject);
            free.Clear();
        }
    }
}
