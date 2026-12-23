using System;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BossLiveMapMod.V2.Ui;

namespace BossLiveMapMod.V2
{
    internal sealed class ItemEditor
    {
        private const int PageSize = 6;
        private readonly FastMap map;
        private readonly RectTransform root;
        private readonly SearchBox search;
        private readonly OptionRow enabled, overlay;
        private readonly LevelSlider min, max;
        private readonly Tile[] sources = new Tile[3], tabs = new Tile[3];
        private readonly Tile prev, next;
        private readonly TextMeshProUGUI pager, summary, count, empty;
        private readonly RowView[] rows = new RowView[PageSize];
        private readonly List<Entry> filtered = new List<Entry>();
        private readonly Dictionary<int, Entry> catalog = new Dictionary<int, Entry>();
        private Preferences P => map.Options;
        private int scope = 1, page;
        private string[] terms = ItemRules.NoTerms;
        private bool loaded;

        private sealed class Entry
        {
            internal int Id, Grade, Count, Rank;
            internal string Name, Code, Alias, IdText;
            internal Sprite Icon;
        }
        private sealed class RowView
        {
            internal Entry Entry;
            internal Image Icon;
            internal TextMeshProUGUI Name, Quantity;
            internal Tile[] Modes = new Tile[3];
            internal RectTransform Row;
        }

        internal ItemEditor(RectTransform window, FastMap controller)
        {
            map = controller;
            root = Ui.Rect(window,"BLM_ItemEditor",18,84,1064,450);
            var left = Ui.Rect(root, "ItemSources",0,0,390,450);
            var right = Ui.Rect(root, "ItemCatalog",414,0,650,450);
            right.gameObject.AddComponent<PageWheel>().Turn = Turn;
            enabled = new OptionRow(left,"ItemEnabled",Text("追踪物品","Track items"),0,390,
                () => Edit(P.ToggleTracking));
            overlay = new OptionRow(left,"OverlayItems",Text("怪物地图也显示物品","Also show loot on character map"),50,390,
                () => Edit(() => P.OverlayItems = !P.OverlayItems));
            Label(left,"SourceTitle",Text("物品来源", "Sources"),3,99,380,30,17,Ink,bold:true);
            sources[0] = SourceChip(0,"Ground",Text("地面","Ground"),() => P.GroundItems = !P.GroundItems);
            sources[1] = SourceChip(1,"Carried",Text("怪物","Carried"),() => P.CarriedItems = !P.CarriedItems);
            sources[2] = SourceChip(2,"Boxes",Text("箱子","Containers"),() => P.BoxItems = !P.BoxItems);
            MapControls.Divider(left,0,181,390);
            Label(left,"GradeTitle",Text("品质范围", "Tier range"),3,191,180,34,18,Ink,bold:true);
            summary = Label(left,"Range","",151,191,236,34,17,Green,TextAlignmentOptions.MidlineRight,true);
            min = new LevelSlider(left, "MinGrade", Text("最低", "Min"), 0, 6, 0, 233, 388,
                n => Edit(() => { P.MinGrade = n; P.MaxGrade = Math.Max(n, P.MaxGrade); }),map.Items.Colors);
            max = new LevelSlider(left, "MaxGrade", Text("最高", "Max"), 0, 6, 0, 277, 388,
                n => Edit(() => { P.MaxGrade = n; P.MinGrade = Math.Min(n, P.MinGrade); }),map.Items.Colors);
            MapControls.Divider(left,0,327,390);
            count = Label(left, "ItemTotals", "", 3, 333, 383, 34, 18, Green, bold:true);
            MapControls.Note(left, "ItemHint", Text("“始终”可超出品质范围，“隐藏”始终不标记。两者都遵循来源开关。只显示已生成的物品。",
                "Always ignores the tier range. Hide removes the pin. Both respect sources. Only existing items are shown."),3,365,381,84);

            search = SearchBox.Create(right,"ItemSearch",Text("搜索物品名称、代号或 ID", "Search by item name, key or ID"),0,0,650,
                s => { terms = ItemRules.Terms(s); page = 0; Rebuild(); });
            string[] scopes = {Text("本图","Here"),Text("全部","All"),Text("已调整","Edited")};
            for (int i = 0; i < tabs.Length; ++i)
            {
                int index = i;
                tabs[i] = new Tile(right, "BLM_ItemScope"+i,scopes[i],i*104,51,99,36,
                    () => { scope = index; page = 0; Rebuild(); },16);
            }
            Label(right, "ItemScopeHint", Text("点击名称切换规则", "Click a name to cycle rules"),325,51,320,36,15,Muted,TextAlignmentOptions.MidlineRight);
            var modes = new[] { Text("随品质","Tier"), Text("始终","Always"), Text("隐藏","Hide") };
            var values = new[] {ItemRules.Auto, ItemRules.Always, ItemRules.Hide};
            for (int i = 0; i < rows.Length; ++i)
            {
                var row = rows[i] = new RowView();
                var rt = row.Row = Ui.Rect(right,"ItemRow"+i,0,100+50*i,650,46);
                var name = new Tile(rt,"BLM_ItemType"+i,null,0,0,375,46,() => Cycle(row));
                name.Fill.color = MapControls.Block;
                row.Icon = Icon(name.Rect,"Sample",7,3,40,40);
                row.Name = Label(name.Rect,"ItemName","",54,1,244,26,18,Ink,bold:true);
                row.Quantity = Label(name.Rect,"ItemInfo","",54,23,307,22,14,Muted);
                for (int j = 0; j < 3; ++j)
                {
                    int mode = values[j];
                    row.Modes[j] = new Tile(rt,"BLM_ItemMode"+i+"_"+j,modes[j],380+j*91,0,87,46,
                        () => Set(row,mode),16);
                }
            }
            empty = Label(right,"EmptyItems","",8,177,630,102,20,Muted,TextAlignmentOptions.Center);
            prev = new Tile(right,"BLM_ItemPrev","<",0,407,62,38,()=>Turn(-1));
            next = new Tile(right,"BLM_ItemNext",">",588,407,62,38,()=>Turn(1));
            pager = Label(right,"ItemPages","",70,407,510,38,17,Muted,TextAlignmentOptions.Center);

            Tile SourceChip(int i, string id, string title, Action change) =>
                new Tile(left,"BLM_Source"+id,title,i*132,131,126,39,()=>Edit(change),17);
        }

        internal bool Blur() => search.Blur();
        internal void Close()
        {
            search.Blur();
            root.gameObject.SetActive(false);
        }

        internal void Open()
        {
            root.gameObject.SetActive(true);
            if (!loaded)
            {
                loaded = true;
                var ids = ItemAssetsCollection.GetAllTypeIds(new ItemFilter {minQuality = int.MinValue, maxQuality = int.MaxValue});
                if (ids != null) foreach (int id in ids) Add(id, false);
            }
            foreach (var kv in P.ItemOverrides) Add(kv.Key, true);
            Refresh();
        }

        private void Add(int id, bool saved)
        {
            if (id <= 0 || catalog.ContainsKey(id)) return;
            var item = ItemAssetsCollection.GetPrefab(id);
            if (!saved && (item == null || item.Icon == null || item.IsCharacter)) return;
            var key = item != null ? item.DisplayNameRaw : "";
            string text = item != null ? item.DisplayName : null;
            if (string.IsNullOrWhiteSpace(text) || text == key)
                text = item != null ? item.name : Text("未加载物品", "Unavailable item");
            catalog.Add(id,new Entry {
                Id = id, IdText = id.ToString(CultureInfo.InvariantCulture),
                Name = text, Code = key, Alias = item != null ? item.name : "",
                Grade = map.Items.Colors.Grade(item), Icon = item != null ? item.Icon : null
            });
        }

        private void Edit(Action action)
        {
            action();
            map.Owner.Changed();
            Controls();
        }

        private void Set(RowView row, int value)
        {
            if (row.Entry == null || P.ItemMode(row.Entry.Id) == value) return;
            P.SetItemMode(row.Entry.Id,value);
            map.Owner.Changed();
            Rebuild();
        }
        private void Cycle(RowView row)
        {
            if (row.Entry == null) return;
            int previous = P.ItemMode(row.Entry.Id);
            Set(row,previous == ItemRules.Auto ? ItemRules.Always : previous == ItemRules.Always ? ItemRules.Hide : ItemRules.Auto);
        }

        private void Turn(int delta)
        {
            page = Mathf.Clamp(page + delta,0,Math.Max(0,(filtered.Count-1)/PageSize));
            Draw();
        }
        internal void Refresh()
        {
            Controls();
            foreach (var pair in map.Items.Counts) Add(pair.Key, false);
            Rebuild();
        }

        private void Controls()
        {
            enabled.Set(P.TrackItems);
            overlay.Set(P.OverlayItems);
            sources[0].Select(P.GroundItems);
            sources[1].Select(P.CarriedItems);
            sources[2].Select(P.BoxItems);
            min.Set(P.MinGrade);
            max.Set(P.MaxGrade);
            summary.text = P.MinGrade == P.MaxGrade ? ItemColors.Name(P.MinGrade)
                : ItemColors.Name(P.MinGrade) + " – " + ItemColors.Name(P.MaxGrade);
            count.text = !P.TrackItems ? Text("追踪已关闭","Tracking off")
                : !P.GroundItems && !P.CarriedItems && !P.BoxItems ? Text("请至少选择一个来源","Select a source")
                : Text("本图匹配  ","Matches  ") + map.MatchedItems;
        }

        private void Rebuild()
        {
            for (int i = 0; i < tabs.Length; i++) tabs[i].Select(i == scope);
            filtered.Clear();
            foreach (var e in catalog.Values)
            {
                map.Items.Counts.TryGetValue(e.Id,out e.Count);
                if ((scope == 0 && e.Count == 0) || (scope == 2 && P.ItemMode(e.Id) == ItemRules.Auto)) continue;
                if (!ItemRules.Matches(terms,e.Name,e.Code,e.Alias,e.IdText)) continue;
                e.Rank = ItemRules.Rank(terms,e.Name,e.Code,e.IdText);
                filtered.Add(e);
            }
            filtered.Sort(Compare);
            page = Math.Min(page, Math.Max(0,(filtered.Count-1)/PageSize));
            Draw();
        }

        private static int Compare(Entry a, Entry b)
        {
            if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
            if ((a.Count > 0) != (b.Count > 0)) return a.Count > 0 ? -1 : 1;
            if (a.Grade != b.Grade) return b.Grade.CompareTo(a.Grade);
            return a.Id.CompareTo(b.Id);
        }

        private void Draw()
        {
            int pages = Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
            prev.Button.interactable = page > 0;
            next.Button.interactable = page + 1 < pages;
            pager.text = (page + 1) + " / " + pages + "   ·   " + filtered.Count + Text(" 种物品"," items");
            empty.gameObject.SetActive(filtered.Count == 0);
            empty.text = scope == 2 && terms.Length == 0 ? Text("还没有单独设置的物品","No custom item rules yet")
                : Text("未找到匹配的物品","No matching items");
            for (int i = 0; i < rows.Length; ++i)
            {
                var row = rows[i];
                int index = page * PageSize + i;
                var e = row.Entry = index < filtered.Count ? filtered[index] : null;
                row.Row.gameObject.SetActive(e != null);
                if (e == null) continue;
                int mode = P.ItemMode(e.Id);
                row.Name.text = e.Name;
                row.Name.color = map.Items.Colors.Label(e.Grade);
                row.Quantity.text = "ID " + e.IdText + "   ·   " + ItemColors.Name(e.Grade) +
                    (e.Count > 0 ? Text("   ·   本图 ","   ·   Here ") + e.Count : "");
                Picture(row.Icon,e.Icon,mode == ItemRules.Hide ? Muted : Color.white);
                row.Modes[0].Select(mode == ItemRules.Auto);
                row.Modes[1].Select(mode == ItemRules.Always);
                row.Modes[2].Select(mode == ItemRules.Hide);
                if (mode == ItemRules.Hide)
                {
                    row.Modes[2].Fill.color = new Color32(95,48,53,255);
                    row.Modes[2].Text.color = new Color32(255,179,177,255);
                }
            }
        }
    }
}
