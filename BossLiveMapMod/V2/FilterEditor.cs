using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BossLiveMapMod.V2.Ui;

namespace BossLiveMapMod.V2
{
    internal sealed class FilterEditor
    {
        private const int PageSize = 6;
        private readonly FastMap map;
        private readonly ModBehaviour owner;
        private Preferences P => owner.Options;
        private readonly RectTransform root, details;
        private readonly TextMeshProUGUI footer, pager, selectedName, empty, note;
        private readonly SearchBox search;
        private string[] terms = ItemRules.NoTerms;
        private readonly Tile[] scopes = new Tile[3], classes = new Tile[3], assignment = new Tile[3];
        private readonly Tile prev, next, resetOne;
        private readonly List<Kind> filtered = new List<Kind>(160);
        private readonly RowView[] rows = new RowView[PageSize];
        private readonly List<IconChoice> choices = new List<IconChoice>(16);
        private int scope, category, page;
        private Kind chosen;

        private sealed class RowView
        {
            public Tile Row, Eye;
            public Image Symbol;
            public TextMeshProUGUI Name, Role, Count;
            public Kind Kind;
        }

        private sealed class IconChoice
        {
            public Tile Tile;
            public Image Image;
            public TextMeshProUGUI Placeholder;
            public string Key;
        }

        internal FilterEditor(RectTransform parent, FastMap map)
        {
            this.map = map;
            owner = map.Owner;
            root = Ui.Rect(parent, "BLM_Filters", 18, 84, 1064, 450);
            root.gameObject.AddComponent<PageWheel>().Turn = Turn;
            search = SearchBox.Create(root, "CharacterSearch", Text("搜索怪物名称或代号", "Search by name or character key"), 0, 0, 470,
                text => { terms = ItemRules.Terms(text); page = 0; Pick(null); });
            string[] where = { Text("本图", "Here"), Text("全部", "All"), Text("已调整", "Edited") };
            string[] what = { Text("全部类型", "Any role"), "Boss", Text("小怪", "Mob") };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                scopes[i] = new Tile(root, "BLM_Scope" + i, where[i], i * 77, 51, 73, 36, () => Search(index, category), 16);
                classes[i] = new Tile(root, "BLM_Class" + i, what[i], 242 + i * 77, 51, 73, 36, () => Search(scope, index), 16);
            }
            Label(root, "Unit", Text("怪物", "Character"), 8, 92, 192, 30, 15, Muted);
            Label(root, "Count", Text("本图", "Here"), 202, 92, 66, 30, 15, Muted, TextAlignmentOptions.Center);
            Label(root, "Kind", Text("分类", "Role"), 272, 92, 92, 30, 15, Muted, TextAlignmentOptions.Center);
            Label(root, "Visible", Text("标记", "Pin"), 376, 92, 94, 30, 15, Muted, TextAlignmentOptions.Center);

            for (int i = 0; i < PageSize; i++)
            {
                int index = i;
                float y = 123 + 46 * i;
                var row = rows[i] = new RowView();
                row.Row = new Tile(root, "BLM_Type" + i, null, 0, y, 369, 42, () => Pick(rows[index].Kind));
                var rt = row.Row.Rect;
                row.Symbol = Icon(rt, "Symbol", 8, 5, 32, 32);
                row.Name = Label(rt, "TypeName", "", 46, 1, 156, 40, 18, Ink);
                row.Count = Label(rt, "ActiveCount", "", 202, 1, 66, 40, 17, Muted, TextAlignmentOptions.Center);
                row.Role = Label(rt, "Effective", "", 272, 1, 92, 40, 17, Amber, TextAlignmentOptions.Center, true);
                row.Eye = new Tile(root, "BLM_Visible" + i, "", 376, y, 94, 42, () => Flip(rows[index].Kind));
            }

            empty = Label(root, "Empty", "", 8, 199, 452, 84, 20, Muted, TextAlignmentOptions.Center);
            prev = new Tile(root, "BLM_Prev", "<", 0, 407, 57, 38, () => Turn(-1));
            pager = Label(root, "Pages", "", 62, 407, 346, 38, 17, Muted, TextAlignmentOptions.Center);
            next = new Tile(root, "BLM_Next", ">", 413, 407, 57, 38, () => Turn(1));

            Label(root, "StyleTitle", Text("标记样式", "Marker style"), 497, 0, 550, 42, 22, Ink, bold:true);
            note = MapControls.Note(root, "StyleNote", "", 499, 373, 557, 62);
            details = Ui.Rect(root, "BLM_Detail", 488, 51, 576, 310);
            Surface(details, new Color32(23, 40, 55, 255));
            selectedName = Label(details, "SelectedType", "", 14, 9, 383, 36, 22, Ink,
                TextAlignmentOptions.MidlineLeft, true);
            resetOne = new Tile(details, "BLM_ResetOne", Text("恢复此项", "Reset type"), 412, 9, 150, 35, Restore, 16);
            Label(details, "RoleLabel", Text("分类", "Role"), 14, 55, 73, 40, 17, Muted);
            string[] roles = { Rule.Auto, Rule.Boss, Rule.Mob };
            string[] labels = { Text("自动", "Auto"), "Boss", Text("小怪", "Mob") };
            for (int i = 0; i < 3; i++)
            {
                string role = roles[i];
                assignment[i] = new Tile(details, "BLM_Role" + i, labels[i], 93 + 158 * i, 54, 153, 40, () => Edit(r => r.Role = role));
            }
            string[] icons = { Rule.Auto, Rule.Badge, Rule.Face, Rule.Body };
            string[] titles = { Text("自动", "Auto"), Text("徽章", "Badge"), Text("头像", "Face"), Text("全身", "Body") };
            for (int i = 0; i < icons.Length; i++)
            {
                var choice = Make(icons[i], 14 + 138 * i, 107, 134, 61);
                choice.Image = Icon(choice.Tile.Rect, "Preview", 6, 5, 51, 51);
                choice.Placeholder = Label(choice.Tile.Rect, "Unavailable", "–", 6, 5, 51, 51, 24, Muted, TextAlignmentOptions.Center);
                Label(choice.Tile.Rect, "IconLabel", titles[i], 59, 1, 69, 59, 18, Ink, TextAlignmentOptions.Center, true);
            }
            Label(details, "SymbolsTitle", Text("地图图标", "Map symbols"), 14, 175, 542, 27, 16, Muted);
            int columns = Math.Max(1, map.Icons.Count);
            float step = 552f / columns;
            for (int i = 0; i < columns && i < map.Icons.Count; i++)
            {
                var symbol = map.Icons[i];
                var choice = Make(Rule.Mark + symbol.name, 14 + i * step, 207, step - 4, 43);
                choice.Image = Icon(choice.Tile.Rect, "Symbol", 5, 6, step - 14, 31);
                Picture(choice.Image, symbol, Ink);
            }
            footer = Label(details, "Tip", "", 14, 257, 548, 44, 16, Muted);
            footer.enableWordWrapping = true;
            root.gameObject.SetActive(false);
        }

        internal bool Blur() => search.Blur();

        private IconChoice Make(string key, float x, float y, float w, float h)
        {
            var button = new Tile(details, "BLM_Icon_" + key, null, x, y, w, h, () => Edit(r => r.Icon = key));
            var c = new IconChoice { Key = key, Tile = button };
            choices.Add(c);
            return c;
        }

        public void Open()
        {
            if (scope != 0) map.Index.LoadCatalog(P);
            root.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            search.Blur();
            if (root != null) root.gameObject.SetActive(false);
        }

        private void Pick(Kind k)
        {
            chosen = k;
            Refresh();
        }

        private void Search(int area, int role)
        {
            if (area != 0 && area != scope) map.Index.LoadCatalog(P);
            scope = area;
            category = role;
            page = 0;
            Pick(null);
        }

        private void Turn(int delta)
        {
            int target = Mathf.Clamp(page + delta, 0, Math.Max(0, (filtered.Count - 1) / PageSize));
            if (page == target) return;
            page = target;
            Pick(null);
        }

        private void Flip(Kind k)
        {
            chosen = k;
            Edit(r => r.Visible = !r.Visible);
        }

        private void Edit(Action<Rule> change)
        {
            if (chosen == null) return;
            P.Edit(chosen.Key, change);
            owner.Changed();
        }

        private void Restore()
        {
            if (chosen != null) P.Rules.Remove(chosen.Key);
            owner.Changed();
        }

        private int Compare(Kind a, Kind b)
        {
            int order = ItemRules.Rank(terms,a.Name,a.Key).CompareTo(ItemRules.Rank(terms,b.Name,b.Key));
            if (order != 0) return order;
            if (scope != 0 && (a.Count > 0) != (b.Count > 0)) return a.Count > 0 ? -1 : 1;
            bool first = a.Matches(P.Get(a.Key), true, scope == 0);
            bool second = b.Matches(P.Get(b.Key), true, scope == 0);
            if (first != second) return first ? -1 : 1;
            int label = string.Compare(a.Name, b.Name, StringComparison.Ordinal);
            return label != 0 ? label : string.Compare(a.Key, b.Key, StringComparison.Ordinal);
        }

        public void Refresh()
        {
            for (int i = 0; i < 3; i++)
            {
                scopes[i].Select(i == scope);
                classes[i].Select(i == category);
            }
            filtered.Clear();
            foreach (var k in map.Index.Kinds)
            {
                Rule rule = P.Get(k.Key);
                if (scope == 0 && k.Count == 0 || scope == 2 && rule == null) continue;
                if (category != 0 && !k.Matches(rule, category == 1, scope == 0)) continue;
                if (!ItemRules.Matches(terms, k.Name, k.Key, k.Sample?.Prefab ?? k.Preset?.name)) continue;
                filtered.Add(k);
            }
            filtered.Sort(Compare);
            int pages = Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
            int active = chosen == null ? -1 : filtered.IndexOf(chosen);
            page = active >= 0 ? active / PageSize : Math.Min(page, pages - 1);
            if (active < 0) chosen = filtered.Count == 0 ? null : filtered[page * PageSize];
            prev.Button.interactable = page > 0;
            next.Button.interactable = page + 1 < pages;
            pager.text = (page + 1) + " / " + pages + "   ·   " + filtered.Count + Text(" 种", filtered.Count == 1 ? " type" : " types");
            empty.gameObject.SetActive(chosen == null);
            if (chosen == null) empty.text = scope == 2 && terms.Length == 0 ? Text("还没有自定义标记", "No custom markers yet")
                : Text("没有符合条件的角色", "No matching characters");

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                int index = i + page * PageSize;
                row.Kind = index < filtered.Count ? filtered[index] : null;
                var k = row.Kind;
                row.Row.Visible(k != null);
                row.Eye.Visible(k != null);
                if (k == null) continue;
                var rule = P.Get(k.Key);
                bool boss = k.Matches(rule, true, scope == 0);
                bool mob = k.Matches(rule, false, scope == 0);
                bool visible = rule?.Visible != false;
                row.Row.Select(k == chosen);
                row.Name.text = k.Name;
                row.Name.color = visible ? Ink : Muted;
                row.Count.text = k.Count.ToString();
                row.Role.text = boss && mob ? Text("混合", "Mixed") : boss ? "Boss" : Text("小怪", "Mob");
                row.Role.color = boss ? Amber : Muted;
                row.Eye.Select(visible);
                row.Eye.Text.text = visible ? Text("显示", "Shown") : Text("隐藏", "Hidden");
                Picture(row.Symbol, map.Example(k, rule?.Icon), visible ? Ink : Muted);
            }
            details.gameObject.SetActive(chosen != null);
            if (chosen != null) RefreshDetails();
            note.text = P.WeaponIcons
                ? Text("武器模式已开启。持武器的怪物会优先显示武器，关闭后恢复这里的选择。",
                    "Weapon icons take priority. Turn them off to use your saved character icons.")
                : Text("本图只列出已生成的角色。切到“全部”可搜索其他类型，设置跨地图和存档生效。",
                    "Here lists spawned characters. Search All to configure other types across maps and saves.");
        }

        private void RefreshDetails()
        {
            var rule = P.Get(chosen.Key);
            selectedName.text = chosen.Name;
            resetOne.Button.interactable = rule != null;
            assignment[0].Select(rule == null || rule.Role == Rule.Auto);
            assignment[1].Select(rule?.Role == Rule.Boss);
            assignment[2].Select(rule?.Role == Rule.Mob);
            string icon = rule?.Icon ?? Rule.Auto;
            foreach (var c in choices)
            {
                bool selected = c.Key == icon;
                c.Tile.Fill.color = selected ? Selected : Row;
                if (c.Key.StartsWith(Rule.Mark, StringComparison.Ordinal))
                    c.Image.color = selected ? Green : Ink;
                else
                {
                    Sprite s = c.Key == Rule.Auto ? map.Example(chosen, Rule.Auto) : map.Choice(chosen, c.Key);
                    Picture(c.Image, s, Ink);
                    c.Placeholder.gameObject.SetActive(s == null);
                    if (s == null) c.Tile.Fill.color = selected ? Selected : (Color)new Color32(26, 44, 57, 255);
                }
            }
            footer.color = Muted;
            if (rule?.Visible == false) footer.text = Text("此类已隐藏。点右侧“隐藏”可重新显示。", "Hidden for this type. Click Hidden to show it again.");
            else if (!P.Markers) footer.text = Text("怪物标记已关闭，可在地图设置中打开。", "Enable character pins in Settings.");
            else if (!P.Bosses && rule?.Role == Rule.Boss) footer.text = Text("已归为 Boss。请在地图设置中打开 Boss。", "Classed as a boss. Enable Boss in Settings.");
            else if ((rule == null || rule.Role == Rule.Auto) && chosen.BossCount > 0 && chosen.MobCount > 0)
                footer.text = Text($"本图含 {chosen.BossCount} 个 Boss、{chosen.MobCount} 个小怪。手选分类可统一所有地图的同类角色。",
                    $"{chosen.BossCount} bosses and {chosen.MobCount} mobs. A role override applies on every map.");
            else if (!P.Mobs && (rule?.Role == Rule.Mob || chosen.Sample?.Relation == TeamRelation.Hostile && chosen.Sample?.Boss == false))
                footer.text = Text("小怪图层已关闭，可在地图设置中打开。", "Mob pins are off. Enable Mobs in Settings.");
            else if (chosen.Count == 0)
                footer.text = Text("本图暂无该角色。头像与全身将在遇到角色时生成。", "Face and body previews are generated when this type is encountered.");
            else if (icon != Rule.Auto && map.Choice(chosen, icon) == null)
                footer.text = Text("外观暂不可用，先显示自动图标。", "Preview unavailable. Showing the automatic symbol.");
            else footer.text = Text("偏好在本机所有地图和存档间共享。自动分类遵循每个角色的游戏设定。",
                "Shared across maps and saves on this device. Auto follows the role of each actor.");
        }
    }
}
