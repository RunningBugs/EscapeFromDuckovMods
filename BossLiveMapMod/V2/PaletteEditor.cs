using System;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BossLiveMapMod.V2.Ui;
using static BossLiveMapMod.V2.MapShapes;

namespace BossLiveMapMod.V2
{
    internal sealed class PaletteEditor
    {
        private readonly FastMap map;
        private Preferences P => map.Options;
        private readonly RectTransform root;
        private readonly Tile[] grades = new Tile[QualityPalette.Count];
        private readonly Image[] dots = new Image[QualityPalette.Count];
        private readonly TextMeshProUGUI[] codes = new TextMeshProUGUI[QualityPalette.Count];
        private readonly ColorField plane, hue;
        private readonly SearchBox hex;
        private readonly TextMeshProUGUI channels, status, currentTitle;
        private readonly Image currentSwatch, originalSwatch;
        private readonly Tile reset, resetAll;
        private readonly ItemGlyph[] samples = new ItemGlyph[3];
        private readonly Sprite[] icons = new Sprite[3];
        private static readonly int[] Types = { 407, 694, 328 };
        private static readonly int[] Picks = {
            0xFFFFFF, 0xA4F068, 0x38E2B4, 0x28C8FA, 0x407FFF,
            0xA085FF, 0xF070D5, 0xFF5363, 0xFF9548, 0xFFDB44
        };
        private int selected = ItemRules.Red;
        private int rgb;
        private float h,s,v;
        private bool confirm;

        internal PaletteEditor(RectTransform parent, FastMap controller)
        {
            map = controller;
            root = Ui.Rect(parent,"BLM_Palette",18,84,1064,450);
            Label(root,"TiersTitle",Text("品质等级","Item tiers"),3,0,255,32,20,Ink,bold:true);
            for (int i = 0; i < grades.Length; ++i)
            {
                int grade = i;
                var button = grades[i] = new Tile(root,"BLM_Grade"+i,null,0,45+49*i,252,43,()=>Select(grade));
                var ring = Stamp(button.Rect,Shape.Disk,Muted,11,9,25);
                dots[i] = Stamp(ring.transform,Shape.Disk,Ink,1.5f,1.5f,22);
                Label(button.Rect,"GradeName",ItemColors.Name(i),49,0,99,43,18,Ink,bold:true);
                codes[i] = Label(button.Rect,"GradeHex","",145,0,94,43,16,Muted,TextAlignmentOptions.MidlineRight);
            }
            resetAll = new Tile(root,"BLM_ResetPalette","",0,400,252,42,RestoreAll,17);

            var center = Ui.Rect(root,"Picker",280,0,378,450);
            Label(center,"PickerTitle",Text("选择颜色","Choose a colour"),0,0,370,32,20,Ink,bold:true);
            plane = ColorField.Create(center,"ColourPlane",0,46,378,205,false,(x,y,end) =>
            {
                s = x; v = y; Pick(end);
            });
            hue = ColorField.Create(center,"Hue",0,273,378,22,true,(x,y,end) => { h = x; Pick(end); });
            hex = SearchBox.Create(center,"Hex", "#RRGGBB",0,313,184,EditHex,true);
            channels = Label(center,"RGB","",189,314,189,42,16,Ink,TextAlignmentOptions.MidlineRight);
            Label(center,"QuickTitle",Text("常用颜色","Quick colours"),0,367,378,30,16,Muted);
            for (int i=0; i<Picks.Length; i++)
            {
                int value = Picks[i];
                var pick = new Tile(center,"BLM_Swatch"+i,null,i*38.5f,403,31,33,()=>SetValue(value));
                pick.Fill.color = ItemColors.ColorOf(value);
                pick.Button.transition = Selectable.Transition.None;
            }

            var preview = Ui.Rect(root,"Preview",686,0,378,450);
            currentTitle = Label(preview,"PreviewTitle","",0,0,378,32,20,Ink,bold:true);
            var cards = Ui.Rect(preview,"ExampleCard",0,45,378,157);
            Card(cards,MapControls.Block);
            string[] labels = { Text("武器","Weapon"), Text("子弹","Ammo"), Text("物品","Item") };
            for (int i=0;i<Types.Length;++i)
            {
                var item = ItemAssetsCollection.GetPrefab(Types[i]);
                if (item != null) icons[i] = item.Icon;
                if (icons[i] != null)
                    samples[i] = new ItemGlyph(cards,"BLM_Preview"+i,86);
                else Stamp(cards,Shape.Parcel,Muted,39+126*i,38,48);
                Label(cards,"PreviewKind",labels[i],126*i,109,126,37,17,Muted,TextAlignmentOptions.Center);
            }
            Label(preview,"DefaultLabel",Text("内置颜色","Built-in"),0,215,182,28,16,Muted);
            Label(preview,"CurrentLabel",Text("当前颜色","Current"),196,215,182,28,16,Muted);
            originalSwatch = Surface(Ui.Rect(preview,"Original",0,249,182,35),Ink);
            currentSwatch = Surface(Ui.Rect(preview,"Current",196,249,182,35),Ink);
            reset = new Tile(preview,"BLM_ResetColour",Text("恢复此档默认色","Restore this tier"),0,300,378,42,
                ()=>SetValue(QualityPalette.Original(selected)),17);
            status = MapControls.Note(preview,"ColourStatus","",2,351,372,89);
            root.gameObject.SetActive(false);
        }

        internal void Open()
        {
            root.gameObject.SetActive(true);
            Select(selected);
        }

        internal void Close()
        {
            hex.Blur();
            root.gameObject.SetActive(false);
            confirm = false;
        }
        internal bool Blur() => hex.Blur();

        private void Select(int grade)
        {
            selected = grade;
            confirm = false;
            SetValue(QualityPalette.Read(P,grade),false);
        }

        private void Pick(bool commit)
        {
            confirm = false;
            Color32 c = Color.HSVToRGB(h,s,v);
            rgb = (c.r << 16) | (c.g << 8) | c.b;
            Draw(true);
            // Preview during dragging. Recolour the live map only on release.
            if (commit) Store();
        }

        private void EditHex(string code)
        {
            confirm = false;
            ResetLabel();
            if (QualityPalette.TryRgb(code,out int value)) SetValue(value,true,false);
            else
            {
                status.color = Amber;
                status.text = Text("请输入六位十六进制色值，例如 #38E2B4。未完成的输入不会保存。",
                    "Enter six hex digits, for example #38E2B4. Incomplete entries are not saved.");
            }
        }

        private void SetValue(int value, bool save = true, bool updateField = true)
        {
            rgb = value;
            confirm = false;
            Color.RGBToHSV(ItemColors.ColorOf(value),out h,out s,out v);
            Draw(updateField);
            if (save) Store();
        }

        private void Store()
        {
            if (!QualityPalette.Set(P,selected,rgb)) return;
            Changed();
        }

        private void Changed()
        {
            map.Items.Colors.Load(P);
            map.Owner.Changed();
        }

        private void RestoreAll()
        {
            if (!confirm) { confirm = true; ResetLabel(); return; }
            P.QualityColors.Clear();
            Changed();
            Select(selected);
        }

        private void ResetLabel()
        {
            resetAll.Text.text = confirm ? Text("再次点击确认恢复","Click again to confirm")
                : Text("恢复全部默认色","Restore all colours");
            resetAll.Text.color = confirm ? Amber : Muted;
        }

        private void Draw(bool updateField)
        {
            Color colour = ItemColors.ColorOf(rgb);
            for (int i=0; i<grades.Length; ++i)
            {
                int value = i == selected ? rgb : QualityPalette.Read(P,i);
                dots[i].color = ItemColors.ColorOf(value);
                grades[i].Fill.color = i == selected ? MapControls.Picked : MapControls.Block;
                codes[i].text = QualityPalette.Hex(value);
                codes[i].color = i == selected ? Ink : Muted;
            }
            if (updateField) hex.SetValue(QualityPalette.Hex(rgb));
            hue.Show(h,s,v);
            plane.Show(h,s,v);
            channels.text = $"R {rgb >> 16}   G {(rgb >> 8) & 255}   B {rgb & 255}";
            currentSwatch.color = colour;
            originalSwatch.color = ItemColors.ColorOf(QualityPalette.Original(selected));
            currentTitle.text = ItemColors.Name(selected) + Text("  ·  描边预览","  ·  Outline preview");
            for (int i=0; i<samples.Length; ++i)
            {
                if (samples[i] == null) continue;
                samples[i].Draw(map.Items,new ItemIcon(icons[i],Types[i],selected),1f,(i-1)*126,14);
                samples[i].Stroke.color = colour;
            }
            reset.Button.interactable = rgb != QualityPalette.Original(selected);
            ResetLabel();
            status.color = Muted;
            status.text = Text("配色只影响新版地图的显示。物品等级和筛选范围保持不变。设置会在本机所有地图和存档间共享。",
                "Colours affect only the new map. Tiers and filters stay the same. Choices are shared across maps and save slots on this device.");
        }
    }
}
