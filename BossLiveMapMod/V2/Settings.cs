using System;
using UnityEngine;
using static BossLiveMapMod.V2.Ui;

namespace BossLiveMapMod.V2
{
    internal sealed class Settings
    {
        private readonly RectTransform root;
        private readonly FastMap map;
        private Preferences P => map.Options;
        private readonly OptionRow pins, list, weapons, items, live, names, avoid, shadows;
        private readonly Tile bosses, mobs, nearby, reset;
        private readonly LevelSlider opacity, text;
        private bool confirm;

        internal Settings(RectTransform parent, FastMap controller, Action editItems)
        {
            map = controller;
            root = Ui.Rect(parent, "BLM_General", 18, 82, 1064, 450);
            var l = Ui.Rect(root, "Layers", 0, 0, 522, 450);
            var r = Ui.Rect(root, "Style", 542, 0, 522, 450);
            Label(l, "LayersTitle", Text("显示内容", "Layers"), 3, 0, 510, 32, 21, Ink, bold:true);
            pins = Row(l, "Markers", Text("怪物标记", "Character pins"), 40, () => P.Markers = !P.Markers);
            bosses = Chip("Boss", "Boss", 0, () => P.Bosses = !P.Bosses);
            mobs = Chip("Mobs", Text("小怪", "Mobs"), 176, () => P.Mobs = !P.Mobs);
            nearby = Chip("Nearby", Text("附近 100 米", "Within 100 m"), 352, () => P.Nearby = !P.Nearby);
            list = Row(l, "List", Text("Boss 名单", "Boss list"), 139, () => P.BossList = !P.BossList);
            weapons = Row(l, "WeaponIcons", Text("显示武器与子弹", "Weapons and ammo"), 189,
                () => P.WeaponIcons = !P.WeaponIcons,
                Text("临时替换怪物图标，武器和子弹各按自身品质描边。", "Replace character pins. Weapon and ammo use their own outlines."));
            items = Row(l, "Tracking", Text("物品地图", "Item map"), 266, () => P.ToggleTracking(),
                Text("开启后，在地图左上角切换怪物地图和物品地图。", "Switch between characters and items at the top left of the map."));
            var edit = new Tile(l, "BLM_EditItems", Text("选择品质范围和物品  ›", "Choose tiers and items  ›"), 0, 344, 522, 43, editItems);
            edit.Select(true);
            MapControls.Note(l, "ListNote", Text("“附近”仅限制小怪。关闭怪物标记仍可追踪物品。",
                "Nearby affects mobs only. Item tracking also works with character pins off."), 4, 392, 510, 54);

            Label(r, "StyleTitle", Text("地图样式", "Appearance"), 3, 0, 510, 32, 21, Ink, bold:true);
            live = Row(r, "Live", Text("实时位置", "Live positions"), 40, () => P.Live = !P.Live);
            names = Row(r, "Names", Text("显示怪物名称", "Character names"), 90, () => P.Names = !P.Names);
            avoid = Row(r, "Declutter", Text("名称避让", "Avoid overlapping labels"), 140, () => P.Declutter = !P.Declutter);
            shadows = Row(r, "IconShadows", Text("图标阴影", "Icon shadows"), 190, () => P.IconShadows = !P.IconShadows);
            opacity = new LevelSlider(r, "Opacity", Text("不透明度", "Opacity"), 0, 100, 4, 241, 510,
                n => Change(() => P.Opacity = n));
            text = new LevelSlider(r, "TextSize", Text("字号", "Text size"), 10, 150, 4, 286, 510,
                n => Change(() => P.TextSize = n));
            MapControls.Divider(r, 4, 339, 510);
            MapControls.Note(r,"ResetNote",Text("恢复经典版默认值会清除新版的怪物和物品规则。", "Resetting clears all custom character and item rules."),4,345,510,42);
            reset = new Tile(r, "BLM_Reset", "", 0, 396, 522, 44, Reset);

            OptionRow Row(RectTransform box, string id, string title, float y, Action action, string help = null) =>
                new OptionRow(box,id,title,y,522,() => Change(action), help);
            Tile Chip(string id, string title, float x, Action action) =>
                new Tile(l, "BLM_" + id, title, x, 90, 170, 41, () => Change(action));
        }
        private void Change(Action edit)
        {
            confirm = false;
            edit();
            map.Owner.Changed();
            Refresh();
        }
        internal void Show() { root.gameObject.SetActive(true); confirm = false; Refresh(); }
        internal void Hide() { confirm = false; root.gameObject.SetActive(false); }
        private void Reset()
        {
            if (confirm)
            {
                confirm = false;
                var savedColors = P.QualityColors;
                map.Owner.ResetToClassic();
                P.QualityColors = savedColors;
            }
            else confirm = true;
            Refresh();
        }
        internal void Refresh()
        {
            pins.Set(P.Markers);
            bosses.Select(P.Bosses);
            mobs.Select(P.Mobs);
            nearby.Select(P.Nearby);
            list.Set(P.BossList);
            weapons.Set(P.WeaponIcons);
            items.Set(P.TrackItems);
            live.Set(P.Live);
            names.Set(P.Names);
            avoid.Set(P.Declutter);
            shadows.Set(P.IconShadows);
            opacity.Set(P.Opacity);
            text.Set(P.TextSize);
            reset.Text.text = confirm ? Text("再次点击确认重置", "Confirm reset") : Text("恢复经典版默认值", "Restore classic defaults");
            reset.Text.color = confirm ? Amber : Muted;
        }
    }
}
