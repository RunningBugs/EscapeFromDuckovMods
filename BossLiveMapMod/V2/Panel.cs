using System;
using System.Collections.Generic;
using Duckov.MiniMaps.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BossLiveMapMod.V2.Ui;
using Object = UnityEngine.Object;

namespace BossLiveMapMod.V2
{
    internal sealed class Panel : IDisposable
    {
        private const int Closed = -1, General = 0, Characters = 1, Items = 2, Colours = 3;
        private readonly ModBehaviour owner;
        private readonly FastMap map;
        private readonly RectTransform parent, root, summary, listRoot;
        private readonly MapDock dock;
        private readonly Tile listButton, listPrev, listNext;
        private readonly Image foldIcon;
        private readonly TextMeshProUGUI listTitle;
        private readonly List<Image> marks = new List<Image>();
        private readonly List<TextMeshProUGUI> ranges = new List<TextMeshProUGUI>();
        private readonly List<int> metres = new List<int>();
        private float nextDistance;
        private readonly List<TextMeshProUGUI> lines = new List<TextMeshProUGUI>();
        private readonly Tile[] tabs = new Tile[4];
        private RectTransform window;
        private TextMeshProUGUI saved;
        private Settings settings;
        private FilterEditor editor;
        private ItemEditor itemEditor;
        private PaletteEditor palette;
        private int current = Closed, pageSize = 10, page;
        private bool folded;
        private Vector2 lastRect;
        private Preferences P => owner.Options;
        internal bool Editing => current != Closed;
        internal bool InspectingItems => current == Items;
        internal bool Blocks(Vector2 mouse) => Editing || dock.OverLoot(mouse) ||
            RectTransformUtility.RectangleContainsScreenPoint(summary,mouse) ||
            (listRoot.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(listRoot,mouse));

        internal Panel(FastMap controller, MiniMapView view)
        {
            map = controller;
            owner = map.Owner;
            parent = (RectTransform)view.transform;
            root = Ui.Rect(parent, "BLM_Dashboard", 0, 0, 0, 0);
            summary = Ui.Rect(root, "BLM_Summary", 0, 0, MapDock.Width, 64);
            dock = new MapDock(summary, map, () => Select(General), () => Select(P.ItemView ? Items : Characters));
            listRoot = Ui.Rect(summary, "BossRoster", 0, 72, MapDock.Width, 0);
            MapDock.EdgeCard(listRoot);
            listRoot.gameObject.AddComponent<PageWheel>().Turn = Flip;
            listButton = new Tile(listRoot, "BLM_FoldList", null, 9, 8, 280, 34,
                () => { folded = !folded; UpdateList(); });
            listButton.Fill.color = Color.clear;
            foldIcon = MapShapes.Stamp(listButton.Rect,Shape.Chevron,Muted,3,6,22);
            listTitle = Label(listButton.Rect,"BossTitle","",34,0,240,34,18,Ink,bold:true);
            listPrev = new Tile(listRoot, "BLM_ListPrev", "<", 298, 8, 37, 34, () => Flip(-1), 18);
            listNext = new Tile(listRoot, "BLM_ListNext", ">", 341, 8, 37, 34, () => Flip(1), 18);
            Fit();
        }

        private void MakeWindow()
        {
            window = Ui.Rect(root, "BLM_Window", 0, 0, 1100, 548);
            MapDock.EdgeCard(window, true);
            window.gameObject.AddComponent<PageWheel>();
            tabs[General] = new Tile(window, "BLM_TabSettings", Text("地图设置", "Settings"), 16, 14, 138, 42, () => Select(General), 19);
            tabs[Characters] = new Tile(window, "BLM_TabCharacters", Text("怪物筛选", "Characters"), 160, 14, 150, 42, () => Select(Characters), 19);
            tabs[Items] = new Tile(window, "BLM_TabItems", Text("物品追踪", "Item tracking"), 316, 14, 150, 42, () => Select(Items), 19);
            tabs[Colours] = new Tile(window, "BLM_TabPalette", Text("品质配色", "Tier colours"), 472, 14, 150, 42, () => Select(Colours), 19);
            saved = Label(window, "SaveStatus", "", 634, 14, 320, 42, 16, Green, TextAlignmentOptions.MidlineRight);
            new Tile(window, "BLM_Done", Text("完成", "Done"), 974, 14, 108, 42, () => Select(Closed), 19).Accent();
            MapControls.Divider(window, 16, 69, 1068);
            Frame();
        }

        private void Select(int pageId)
        {
            if (pageId == current) return;
            settings?.Hide();
            editor?.Close();
            itemEditor?.Close();
            palette?.Close();
            current = pageId;
            summary.gameObject.SetActive(!Editing);
            if (Editing && window == null) MakeWindow();
            if (window != null) window.gameObject.SetActive(Editing);
            if (Editing)
            {
                for (int i = 0; i < tabs.Length; i++)
                {
                    var accent = i == Items ? MapShapes.Honey : MapShapes.Mint;
                    tabs[i].Fill.color = i == pageId ? accent : MapShapes.Quiet;
                    tabs[i].Text.color = i == pageId ? MapShapes.Deep : Muted;
                }
                if (pageId == General)
                {
                    if (settings == null) settings = new Settings(window, map, () => Select(Items));
                    settings.Show();
                }
                else if (pageId == Characters)
                {
                    if (editor == null) editor = new FilterEditor(window, map);
                    editor.Open();
                }
                else if (pageId == Colours)
                {
                    if (palette == null) palette = new PaletteEditor(window, map);
                    palette.Open();
                }
                else
                {
                    if (itemEditor == null) itemEditor = new ItemEditor(window, map);
                    itemEditor.Open();
                }
            }
            map.RequestRefresh();
            Refresh();
        }

        internal void Back()
        {
            if (current == Characters && editor.Blur()) return;
            if (current == Items && itemEditor.Blur()) return;
            if (current == Colours && palette.Blur()) return;
            Select(Closed);
        }

        private void Frame()
        {
            if (window == null) return;
            var size = parent.rect.size;
            float scale = Ui.Scale(parent);
            float fit = Mathf.Min(scale, Mathf.Max(scale * .8f, (size.y - 392f) / 548f));
            float y = Mathf.Clamp((size.y - 548 * fit - 69) / 2, 8, size.y - 548 * fit - 8);
            window.localScale = new Vector3(fit / scale, fit / scale, 1);
            window.anchoredPosition = new Vector2((size.x - 1100 * fit) * .5f / scale, -y / scale);
        }

        internal void Fit()
        {
            if (root == null || lastRect == parent.rect.size) return;
            lastRect = parent.rect.size;
            float scale = Ui.Scale(parent);
            root.localScale = new Vector3(scale, scale, 1);
            // The native tab hit area extends beyond the visible icons.
            // Reserve its full half-width plus a gap so a 200% HUD cannot
            // intercept clicks on the gear, including its right edge.
            const float tabClearance = 408f;
            float top = lastRect.x * .5f - tabClearance < (MapDock.Width + 18) * scale ? 156 : 18 * scale;
            summary.anchoredPosition = new Vector2(18, -top / scale);
            int limit = Mathf.Clamp(Mathf.FloorToInt(((lastRect.y - 236 - top) / scale - 132) / 49), 2, 12);
            if (pageSize != limit) { pageSize = limit; UpdateList(); }
            Frame();
        }

        internal void Show()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            page = 0;
            Fit();
        }

        internal void Hide()
        {
            if (root == null) return;
            Select(Closed);
            root.gameObject.SetActive(false);
        }

        private void Flip(int direction)
        {
            if (folded) return;
            page = Mathf.Clamp(page + direction, 0, Mathf.Max(0, (map.List.Count - 1) / pageSize));
            UpdateList();
        }

        public void Refresh()
        {
            if (!Editing)
            {
                dock.Refresh();
                UpdateList();
            }
            else if (current == General) settings.Refresh();
            else if (current == Characters) editor.Refresh();
            else if (current == Items) itemEditor.Refresh();
            UpdateStatus();
        }

        internal void UpdateStatus()
        {
            if (saved != null && Editing)
            {
                saved.text = owner.SaveFailed ? Text("保存失败，仅本次有效", "Could not save changes")
                    : owner.Saving ? Text("正在保存", "Saving…") : Text("自动保存", "Auto-save");
                saved.color = owner.SaveFailed ? Amber : Muted;
            }
            if (!Editing) dock.SaveStatus(owner.SaveFailed);
        }

        private void UpdateList()
        {
            int total = map.List.Count;
            bool visible = !P.ItemView && P.BossList && total > 0;
            listRoot.gameObject.SetActive(visible);
            if (!visible) return;
            int pages = Mathf.Max(1, (total + pageSize - 1) / pageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            bool turns = pages > 1 && !folded;
            listPrev.Visible(turns);
            listNext.Visible(turns);
            listPrev.Button.interactable = page > 0;
            listNext.Button.interactable = page + 1 < pages;
            listButton.Rect.sizeDelta = new Vector2(turns ? 280 : 370, 34);
            foldIcon.rectTransform.localRotation = Quaternion.Euler(0,0, folded ? 90 : 0);
            listTitle.text = Text("Boss 名单   ", "Boss list   ") + total +
                (turns ? "    ·    " + (page+1) + "/" + pages : "");
            int shown = folded ? 0 : Math.Min(pageSize, total - pageSize * page);
            float size = Mathf.Clamp(P.TextSize * .2f, 15, 31);
            float pitch = size * 1.38f + 4;
            listRoot.sizeDelta = new Vector2(MapDock.Width, Mathf.Ceil(shown * pitch + (folded ? 50 : 60)));
            while (lines.Count < shown)
            {
                marks.Add(Ui.Icon(listRoot,"RosterIcon",17,0,20,20));
                lines.Add(Label(listRoot, "BLM_ListLine", "", 50, 0, 245, 40, size, Ink, TextAlignmentOptions.MidlineLeft, true));
                ranges.Add(Label(listRoot,"BossDistance","",296,0,76,40,16,Muted,TextAlignmentOptions.MidlineRight));
                metres.Add(-2);
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var label = lines[i];
                label.gameObject.SetActive(i < shown);
                marks[i].gameObject.SetActive(i < shown);
                ranges[i].gameObject.SetActive(i < shown);
                if (i >= shown) continue;
                var a = map.List[page * pageSize + i];
                label.fontSizeMax = size;
                label.fontSizeMin = 14;
                label.rectTransform.anchoredPosition = new Vector2(50, -47 - pitch * i);
                marks[i].rectTransform.anchoredPosition = new Vector2(17, -47 - pitch*i - (pitch-20)*.5f);
                ranges[i].rectTransform.anchoredPosition = new Vector2(296,-47 - pitch*i);
                ranges[i].rectTransform.sizeDelta = new Vector2(76, pitch);
                label.rectTransform.sizeDelta = new Vector2(240, pitch);
                label.fontStyle = a.Dead ? FontStyles.Strikethrough : FontStyles.Bold;
                label.text = a.Kind.Name;
                var tint = MarkerVisuals.GetMarkerColor(a.Boss ? CharacterRole.Boss : CharacterRole.NonBoss, a.Relation);
                label.color = a.Dead ? Muted : Ink;
                Ui.Picture(marks[i],MarkerVisuals.GetMarkerIcon(a.Boss ? CharacterRole.Boss : CharacterRole.NonBoss,a.Relation),
                    a.Dead ? Muted : ModBehaviour.AdjustNonBossColor(tint));
            }
            nextDistance = 0;
            Distances(Time.unscaledTime);
        }

        internal void Distances(float now)
        {
            if (now < nextDistance || Editing || folded || !listRoot.gameObject.activeSelf) return;
            nextDistance = now + .6f;
            var player = CharacterMainControl.Main;
            for (int i = 0; i < ranges.Count && i < pageSize && page * pageSize + i < map.List.Count; i++)
            {
                var a = map.List[page * pageSize + i];
                int value = !P.Live || a.Dead || player == null || a.Transform == null ? -1
                    : Mathf.RoundToInt(Vector3.Distance(player.transform.position,a.Transform.position));
                if (metres[i] == value) continue;
                metres[i] = value;
                ranges[i].text = value < 0 ? "" : value + " m";
            }
        }

        public void Dispose()
        {
            if (root == null) return;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
