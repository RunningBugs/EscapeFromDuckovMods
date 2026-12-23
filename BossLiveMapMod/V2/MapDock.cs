using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static BossLiveMapMod.V2.Ui;
using static BossLiveMapMod.V2.MapShapes;

namespace BossLiveMapMod.V2
{
    internal sealed class MapDock
    {
        internal const float Width = 390;
        private readonly FastMap map;
        private Preferences P => map.Options;
        private readonly RectTransform segment, single, loot;
        private readonly Tile monsters, items, filter;
        private readonly Image monsterMark, itemMark;
        private readonly TextMeshProUGUI normalCount, total, range;
        private readonly Image rangeTint, upperTint;
        private readonly Tile[] types = new Tile[3];
        private readonly Image[] symbols = new Image[3];
        private readonly TextMeshProUGUI[] typeNames = new TextMeshProUGUI[3], counts = new TextMeshProUGUI[3];

        internal MapDock(RectTransform root, FastMap controller, Action openGear, Action openFilter)
        {
            map = controller;
            EdgeCard(root);
            // One capsule with two equal hit regions. Neither region opens a
            // menu or changes the player's character and item filters.
            segment = Ui.Rect(root,"BLM_MapMode",10,10,232,44);
            monsters = new Tile(segment,"BLM_MonsterMap",Text("怪物地图","Actors"),0,0,116,44,() => Choose(false),17);
            items = new Tile(segment,"BLM_ItemMap",Text("物品地图","Items"),116,0,116,44,() => Choose(true),17);
            monsterMark = Face(monsters,false,Shape.Target);
            itemMark = Face(items,true,Shape.Parcel);

            single = Ui.Rect(root,"BLM_Heading",10,10,232,44);
            Stamp(single,Shape.Target,Mint,6,10,24);
            Label(single,"MapHeading",Text("怪物地图","Characters"),41,0,119,44,20,Ink,bold:true);
            normalCount = Label(single,"MarkerCount","",155,0,69,44,18,Mint,TextAlignmentOptions.MidlineRight,true);
            filter = new Tile(root,"BLM_Filter",Text("筛选","Filter"),251,10,78,44,openFilter,17);
            filter.Fill.color = Quiet;
            filter.Text.rectTransform.sizeDelta = new Vector2(49,44);
            filter.Text.rectTransform.anchoredPosition = new Vector2(25,0);
            Stamp(filter.Rect,Shape.Filter,Ink,8,13,18);
            var gear = new Tile(root, "BLM_Settings", null,336,10,44,44,openGear);
            gear.Fill.color = Quiet;
            MapControls.Cog(gear.Rect,Ink);

            loot = Ui.Rect(root,"BLM_LootSummary",0,72,Width,127);
            EdgeCard(loot);
            Label(loot,"Tracking",Text("物品追踪","Tracking"),17,10,105,34,19,Ink,bold:true);
            total = Label(loot,"ItemTotal","",124,10,68,34,20,Honey,bold:true);
            var badge = new Tile(loot,"BLM_EditRange",null,199,9,176,35,openFilter);
            badge.Fill.color = new Color32(43,54,59,255);
            rangeTint = Stamp(badge.Rect,Shape.Disk,Honey,12,10,15);
            upperTint = Stamp(badge.Rect,Shape.Disk,Honey,149,10,15);
            range = Label(badge.Rect,"TierRange","",28,0,120,35,16,Ink,TextAlignmentOptions.Center,true);
            string[] labels = { Text("地面","Ground"),Text("怪物","Carried"),Text("箱子","Boxes") };
            Shape[] marks = { Shape.Floor,Shape.Target,Shape.Parcel };
            for (int i = 0; i < 3; ++i)
            {
                int index = i;
                var tile = types[i] = new Tile(loot,"BLM_QuickSource"+i,null,12+i*124,54,117,61,()=>ToggleSource(index));
                symbols[i] = Stamp(tile.Rect,marks[i],Honey,11,9,17);
                typeNames[i] = Label(tile.Rect,"Source",labels[i],34,3,78,28,16,Ink);
                counts[i] = Label(tile.Rect,"SourceCount","",11,26,94,31,22,Ink,bold:true);
            }
        }

        internal static void EdgeCard(RectTransform rect, bool solid = false)
        {
            Card(rect,Edge,true);
            var inset = Ui.Rect(rect,"PanelSurface",1,1,0,0);
            inset.anchorMin=Vector2.zero;
            inset.anchorMax=Vector2.one;
            inset.offsetMin=Vector2.one;
            inset.offsetMax=-Vector2.one;
            Card(inset,solid ? (Color)new Color32(13,26,40,255) : Night);
        }

        private static Image Face(Tile tile, bool right, Shape symbol)
        {
            Half(tile.Fill,right);
            tile.Text.rectTransform.sizeDelta = new Vector2(77,44);
            tile.Text.rectTransform.anchoredPosition = new Vector2(right ? 30 : 35,0);
            return Stamp(tile.Rect,symbol,Ink,right ? 8 : 13,12,20);
        }

        private static void Highlight(Tile tile,Image icon,bool selected,Color active)
        {
            tile.Fill.color = selected ? active : Quiet;
            tile.Text.color = icon.color = selected ? Deep : Muted;
        }

        private void Choose(bool itemView)
        {
            if (!P.TrackItems || P.ItemMap == itemView) return;
            P.ItemMap = itemView;
            map.Owner.Changed();
        }

        private void ToggleSource(int i)
        {
            if (i == 0) P.GroundItems = !P.GroundItems;
            else if (i == 1) P.CarriedItems = !P.CarriedItems;
            else P.BoxItems = !P.BoxItems;
            map.Owner.Changed();
        }

        internal bool OverLoot(Vector2 position) =>
            loot.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(loot,position);

        internal void Refresh()
        {
            single.gameObject.SetActive(!P.TrackItems);
            segment.gameObject.SetActive(P.TrackItems);
            Highlight(monsters,monsterMark,!P.ItemView,Mint);
            Highlight(items,itemMark,P.ItemView,Honey);
            if (!P.TrackItems) normalCount.text = P.Markers ? map.Markers.ToString() : Text("关闭","Off");
            loot.gameObject.SetActive(P.ItemView);
            if (!P.ItemView) return;
            total.text = map.MatchedItems.ToString();
            range.text = P.MinGrade == P.MaxGrade ? ItemColors.Name(P.MinGrade)
                : ItemColors.Name(P.MinGrade) + " – " + ItemColors.Name(P.MaxGrade);
            rangeTint.color = map.Items.Colors.Get(P.MinGrade);
            upperTint.gameObject.SetActive(P.MinGrade != P.MaxGrade);
            upperTint.color = map.Items.Colors.Get(P.MaxGrade);
            for (int i = 0; i < 3; ++i)
            {
                bool on = i == 0 ? P.GroundItems : i == 1 ? P.CarriedItems : P.BoxItems;
                types[i].Fill.color = on ? (Color)new Color32(35,50,63,255) : Deep;
                typeNames[i].color = on ? Ink : Muted;
                symbols[i].color = on ? Honey : Muted;
                counts[i].color = on ? Honey : Muted;
                counts[i].text = on ? map.MatchedAt((Source)i).ToString() : Text("关","Off");
            }
        }

        internal void SaveStatus(bool failed)
        {
            filter.Text.text = failed ? Text("未存","Save!") : Text("筛选","Filter");
            filter.Text.color = failed ? Amber : Ink;
        }
    }
}
