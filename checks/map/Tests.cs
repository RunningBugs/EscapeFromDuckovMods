using System;
using System.IO;
using BossLiveMapMod.V2;
using ItemStatsSystem;

class Tests
{
    const string Merc = "Cname_Usec";

    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Main()
    {
        var root = Path.Combine(Environment.CurrentDirectory, "map-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Rules();
            ItemFeatures(root);
            Ownership();
            Palette(root);
            Shadows(root);
            Transparency();
            Files(root);
        }
        finally { Directory.Delete(root, true); }
    }

    static void Shadows(string root)
    {
        Check(!new Preferences().IconShadows, "new and reset profiles start without icon shadows");
        var dir = Path.Combine(root, "Shadows");
        var store = new ProfileStore(dir);
        Directory.CreateDirectory(store.DirectoryPath);
        var path = Path.Combine(store.DirectoryPath, "preferences.json");
        const string legacy = "{\"Version\":1,\"Enabled\":true,\"Opacity\":65,\"Names\":false," +
            "\"TrackItems\":true,\"ItemMap\":true,\"Declutter\":true,\"QualityColors\":{\"Red\":\"#00ECAB\"}," +
            "\"Rules\":{\"Cname_Usec\":{\"Icon\":\"face\"}}}";
        File.WriteAllText(path, legacy);
        var p = store.Load();
        Check(p != null && !p.IconShadows && File.ReadAllText(path) == legacy,
            "profiles without the new field stay opt-in and are not rewritten on load");
        p.IconShadows = true;
        Check(store.Save(p) && new ProfileStore(dir).Load().IconShadows, "icon shadows persist across sessions");
        p = store.Load();
        Check(p.Opacity == 65 && p.Declutter && !p.Names && p.ItemView &&
              p.Get(Merc).Icon == Rule.Face && QualityPalette.Read(p, ItemRules.Red) == 0x00ECAB,
            "enabling shadows leaves opacity, labels, view, colours and role choices intact");
        p.ItemMap = false;
        p.Enabled = false;
        Check(store.Save(p) && store.Load().IconShadows, "switching layers or returning to classic keeps the shadow preference");
        p.IconShadows = false;
        Check(store.Save(p) && !store.Load().IconShadows, "turning shadows off persists too");
    }

    static void Ownership()
    {
        Inventory Bag(Item item)
        {
            item.Inventory = new Inventory { AttachedToItem = item };
            return item.Inventory;
        }

        var main = new CharacterMainControl { CharacterItem = new Item() };
        var pet = new CharacterMainControl { CharacterItem = new Item() };
        var playerBag = Bag(main.CharacterItem);
        var petBody = Bag(pet.CharacterItem);
        var safe = PetProxy.PetInventory = new Inventory();
        var storage = PlayerStorage.Inventory = new Inventory();
        var owners = new PersonalInventory(main, pet);
        var box = new Inventory();
        var rifle = new Item { TypeID = 407, PluggedIntoSlot = new Slot { Master = main.CharacterItem } };
        var round = new Item { InInventory = Bag(rifle) };
        Check(owners.Owns(playerBag) && owners.Owns(new Item { InInventory = playerBag }),
            "exclude player inventory when exposed through a container");
        Check(owners.Owns(rifle) && owners.Owns(round) && owners.Owns(rifle.Inventory),
            "exclude equipped weapons, their magazine and rounds");
        Check(owners.Owns(safe) && owners.Owns(petBody) && owners.Owns(storage),
            "recognise the separate pet safe, pet body and base storage");
        var nested = new Item { InInventory = safe };
        var inner = new Item { TypeID = 407, InInventory = Bag(nested) };
        var attachment = new Item { PluggedIntoSlot = new Slot { Master = inner } };
        Check(owners.Owns(inner) && owners.Owns(attachment) && owners.Owns(nested.Inventory),
            "nested pet bag and equipment ancestry");
        var other = new Item { TypeID = 407, InInventory = box };
        Check(!owners.Owns(box) && !owners.Owns(other) && !owners.Owns(new Item { TypeID = inner.TypeID }),
            "keep world and ground copies even when an identical item is owned");
        var enemy = new Item();
        var weapon = new Item { TypeID = 407, PluggedIntoSlot = new Slot { Master = enemy } };
        Check(!owners.Owns(weapon) && !owners.Owns(new Item { InInventory = Bag(weapon) }),
            "enemy weapon and magazine stay trackable");
        nested.InInventory = box;
        Check(!owners.Owns(attachment) && !owners.Owns(inner), "whole bag moved to a world container");
        nested.InInventory = playerBag;
        Check(owners.Owns(attachment), "cached descendant follows a bag picked up by the player");
        nested.InInventory = null;
        Check(!owners.Owns(attachment), "dropped gear is eligible immediately");
        PetProxy.PetInventory = new Inventory();
        var refreshed = new PersonalInventory(main, pet);
        Check(!refreshed.Owns(safe) && refreshed.Owns(PetProxy.PetInventory), "refresh ownership when the pet safe changes");
        PetProxy.PetInventory = null;
        PlayerStorage.Inventory = null;
        Check(!new PersonalInventory(null, null).Owns(other), "missing player and pet do not suppress world loot");
    }

    static void Palette(string root)
    {
        var p = new Preferences();
        int[] expected = { 0xFFFFFF, 0x7CFF7C, 0x7CD5FF, 0xD0ACFF, 0xFFDC24, 0xFF5858, 0xBB0000 };
        bool exact = QualityPalette.Count == expected.Length;
        for (int i=0; i<expected.Length; ++i)
            exact &= QualityPalette.Read(p,i) == expected[i];
        Check(exact && p.QualityColors.Count == 0, "built-in tier colours are exact and need no profile entry");
        Check(QualityPalette.TryRgb(" #39aBff ",out int rgb) && rgb == 0x39ABFF &&
            QualityPalette.Hex(rgb) == "#39ABFF", "RGB accepts mixed case and normalises to #RRGGBB");
        Check(QualityPalette.TryRgb("001100",out rgb) && rgb == 0x1100 && QualityPalette.Hex(rgb)=="#001100",
            "RGB accepts no hash and preserves leading zeroes");
        Check(QualityPalette.TryRgb("#000000",out rgb) && rgb==0, "black is an opaque, valid colour");
        bool invalid = true;
        foreach (string bad in new[] { null,"","123","00000G","#01020304","1234567","-12345","##00000"," #FFFF " })
            invalid &= !QualityPalette.TryRgb(bad,out _);
        Check(invalid,"reject partial colours, non-hex characters and alpha overrides");
        Check(!QualityPalette.Set(p,-1,55) && !QualityPalette.Set(p,7,55) &&
            !QualityPalette.Set(p,0,-1) && !QualityPalette.Set(p,0,0x1000000), "ignore invalid tier and RGB indices");
        p.SetItemMode(63,ItemRules.Always);
        p.Edit(Merc,r=>r.Icon=Rule.Body);
        p.TrackItems = p.ItemMap = true;
        Check(QualityPalette.Set(p,ItemRules.Red,0x00ECAB) &&
            QualityPalette.Read(p,ItemRules.Red)==0x00ECAB && QualityPalette.Read(p,ItemRules.LightRed)==0xFF5858 &&
            !QualityPalette.Set(p,ItemRules.Red,0x00ECAB), "only the edited tier changes and identical edits are a no-op");
        Check(p.ShowsItem(407,ItemRules.Red) && !p.ShowsItem(407,ItemRules.LightRed) &&
            p.ItemMode(63)==ItemRules.Always && p.Get(Merc).Icon==Rule.Body,"colour cannot change item identity, tier filtering or character appearance");
        p.QualityColors["green"]="#00aa33";
        p.QualityColors["Blue"]="#oops";
        p.QualityColors["Gold"]=null;
        p.QualityColors["Obsolete"]="#123456";
        p.Normalize();
        Check(p.QualityColors.Count==2 && p.QualityColors["Green"]=="#00AA33" &&
            QualityPalette.Read(p,ItemRules.Blue)==expected[2] && QualityPalette.Read(p,ItemRules.Red)==0x00ECAB,
            "ignore damaged overrides individually and retain the valid tier colours");
        var dir = Path.Combine(root,"SharedColours");
        var store = new ProfileStore(dir);
        Check(store.Save(p),"write a personalised palette in the existing preferences");
        var q = new ProfileStore(dir).Load();
        Check(q.QualityColors.Count==2 && q.ItemView && q.Get(Merc).Icon==Rule.Body && q.ItemMode(63)==ItemRules.Always &&
            QualityPalette.Read(q,6)==0x00ECAB,"custom colours survive restart alongside prior preferences");
        Check(QualityPalette.Set(q,6,expected[6]) && q.QualityColors.Count==1 &&
            QualityPalette.Read(q,2)==expected[2] && QualityPalette.Read(q,1)==0x00AA33,
            "reset one tier without touching the rest");
        q.QualityColors.Clear();
        Check(store.Save(q) && store.Load().QualityColors.Count==0 && store.Load().ItemMode(63)==ItemRules.Always,
            "reset all colours while preserving item overrides");
        q.QualityColors=null;
        q.Normalize();
        Check(q.QualityColors.Count==0 && QualityPalette.Read(q,6)==expected[6],"handle absent or null palette");
    }

    static void ItemFeatures(string root)
    {
        var options = new Preferences();
        Check(!options.WeaponIcons && !options.TrackItems && options.GroundItems && options.CarriedItems && options.BoxItems,
            "both new layers are opt-in, all sources are selectable");
        Check(options.MinGrade == ItemRules.Red && options.MaxGrade == ItemRules.Red &&
            !options.ShowsItem(100, ItemRules.LightRed) && options.ShowsItem(100, ItemRules.Red), "dark red only at first use");
        Check(!options.ItemView && options.DrawCharacters && !options.DrawItems, "fresh profile only shows monsters");
        options.ToggleTracking();
        Check(options.ItemView && !options.DrawCharacters && options.DrawItems && options.Markers,
            "enable item map without rewriting monster visibility");
        options.ItemMap = false;
        Check(options.DrawCharacters && !options.DrawItems && options.TrackItems, "left segment suspends item pins only");
        options.OverlayItems = true;
        Check(options.DrawCharacters && options.DrawItems, "optional item overlay belongs to monster view");
        options.ItemMap = true;
        Check(!options.DrawCharacters && options.DrawItems, "right segment never leaks character icons");
        options.ToggleTracking();
        Check(!options.ItemView && !options.DrawItems && options.DrawCharacters, "master off hides the switch and returns to monsters");
        options.MinGrade = 2;
        options.MaxGrade = 4;
        Check(!options.ShowsItem(100, 1) && options.ShowsItem(100, 2) && options.ShowsItem(100, 3) &&
            options.ShowsItem(100, 4) && !options.ShowsItem(100, 5), "both tier endpoints included, not a minimum-only filter");
        options.SetItemMode(100, ItemRules.Always);
        options.SetItemMode(102, ItemRules.Hide);
        Check(options.ShowsItem(100, 0) && options.ShowsItem(100, 6) && !options.ShowsItem(102, 4),
            "explicit show and hide override the tier range");
        options.SetItemMode(100, ItemRules.Auto);
        Check(!options.ItemOverrides.ContainsKey(100) && options.ItemOverrides.Count == 1 && !options.ShowsItem(100, 0),
            "returning one item to automatic leaves all others alone");
        options.SetItemMode(101, 52);
        options.SetItemMode(-1, ItemRules.Always);
        options.MinGrade = 9;
        options.MaxGrade = -5;
        options.Normalize();
        Check(options.MinGrade == 0 && options.MaxGrade == 6 && options.ItemOverrides.Count == 1,
            "repair reversed or invalid tiers and discard malformed visibility rules");
        options.MinGrade = options.MaxGrade = 4;
        Check(options.ShowsItem(100, 4) && !options.ShowsItem(100, 3) && !options.ShowsItem(100, 5), "single tier selection");
        string[] terms = ItemRules.Terms("  雇佣兵  usec ");
        Check(ItemRules.Matches(terms, "雇佣兵", "Cname_UsEc") && !ItemRules.Matches(terms, "雇佣兵", "Cname_Scav"),
            "case insensitive multi-term Chinese and preset query");
        Check(ItemRules.Matches(ItemRules.Terms("M107"), "m107", null) &&
            ItemRules.Matches(ItemRules.Terms("407"), "M107", "Item_Barrett", null, "407"), "search names or numeric IDs");
        Check(ItemRules.Matches(ItemRules.Terms(" "), null, null) &&
            !ItemRules.Matches(ItemRules.Terms("[]"), "name", "key"), "blank query and literal search characters");
        Check(ItemRules.Rank(ItemRules.Terms("63"),"uPhone",null,"63") <
            ItemRules.Rank(ItemRules.Terms("63"),"Round",null,"634"), "perfect ID match ranks ahead of a substring");
        Check(ItemRules.Rank(ItemRules.Terms("M107"),"m107",null) <
            ItemRules.Rank(ItemRules.Terms("M107"),"M107 kit",null), "perfect name match ranks ahead of variants");

        int Tier(int value) => ItemRules.Classify(ItemRules.Category.Ordinary,1,999,0,value);
        Check(Tier(399) == 0 && Tier(400) == 1 && Tier(1200) == 2 && Tier(2400) == 3 && Tier(5000) == 4
            && Tier(10000) == 5 && Tier(19999) == 5 && Tier(20000) == 6, "standard seven sale-value tiers and boundaries");
        Check(ItemRules.Classify(ItemRules.Category.Ammo,694,5,5,160) == ItemRules.LightRed &&
            ItemRules.Classify(ItemRules.Category.Ammo,606,3,3,20) == ItemRules.Blue &&
            ItemRules.Classify(ItemRules.Category.Ammo,1,999,0,8000) == ItemRules.Gold, "ammunition rules and capped unknown grades");
        Check(ItemRules.Classify(ItemRules.Category.Equipment,1,7,0,1) == ItemRules.Red &&
            ItemRules.Classify(ItemRules.Category.SpecialGear,1,7,0,1) == ItemRules.LightRed &&
            ItemRules.Classify(ItemRules.Category.Accessory,1,999,3,1) == ItemRules.Blue, "gear, special equipment, attachment rarity");
        Check(ItemRules.Classify(ItemRules.Category.Dynamic,1,6,0,0) == ItemRules.LightRed &&
            ItemRules.Classify(ItemRules.Category.Ordinary,862,9,0,80000) == ItemRules.Gold, "dynamic and explicit item grades");

        var store = new ProfileStore(Path.Combine(root, "ExistingV1"));
        Directory.CreateDirectory(store.DirectoryPath);
        var path = Path.Combine(store.DirectoryPath,"preferences.json");
        var legacy = "{\"Version\":1,\"Enabled\":true,\"Rules\":{\"Cname_Usec\":{\"Icon\":\"face\",\"Role\":\"boss\"}}}";
        File.WriteAllText(path,legacy);
        var p = store.Load();
        Check(p != null && p.Enabled && !p.TrackItems && !p.WeaponIcons && p.MinGrade == 6 && p.MaxGrade == 6 &&
            p.Get(Merc).Icon == Rule.Face && File.ReadAllText(path) == legacy, "existing v1 retains its rules and adds no active overlay");
        p.TrackItems = p.WeaponIcons = p.ItemMap = p.OverlayItems = true;
        p.MinGrade = 2;
        p.MaxGrade = 5;
        p.GroundItems = p.BoxItems = false;
        p.SetItemMode(63,ItemRules.Always);
        p.SetItemMode(309,ItemRules.Hide);
        Check(store.Save(p), "persist independent item and character settings");
        var saved = new ProfileStore(Path.Combine(root, "ExistingV1")).Load();
        Check(saved.Enabled && saved.ItemView && saved.OverlayItems && saved.WeaponIcons && saved.TrackItems && saved.MinGrade == 2 && saved.MaxGrade == 5 &&
            !saved.GroundItems && !saved.BoxItems && saved.CarriedItems && saved.ItemMode(63) == ItemRules.Always &&
            saved.ItemMode(309) == ItemRules.Hide && saved.Get(Merc).Role == Rule.Boss && saved.Get(Merc).Icon == Rule.Face,
            "restart preserves tier range, overrides, sources and portrait");
    }

    static void Transparency()
    {
        // Include black gear, translucent edges and transparent background
        // pixels with a different RGB value from the top-left corner.
        const int width = 16;
        var pixels = new UnityEngine.Color32[width * width];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new UnityEngine.Color32(5, 10, 15, 0);
        for (int y = 4; y < 12; y++)
            for (int x = 4; x < 12; x++)
                pixels[y * width + x] = new UnityEngine.Color32(120, 75, 35, 255);
        pixels[18] = new UnityEngine.Color32(250, 240, 240, 0);
        pixels[86] = new UnityEngine.Color32(5, 10, 15, 255);
        pixels[87] = new UnityEngine.Color32(0, 0, 0, 255);
        pixels[88] = new UnityEngine.Color32(45, 25, 16, 97);
        var before = (UnityEngine.Color32[])pixels.Clone();
        PortraitPixels.ImproveContrast(pixels, width);
        Check(pixels[0].a == 0 && pixels[18].a == 0, "background remains transparent regardless of RGB");
        Check(pixels[86].a == 255 && pixels[87].a == 255, "dark and background-colored gear stays opaque");
        Check(pixels[88].a == 97, "translucent fragments keep their original alpha");
        bool same = true;
        for (int i = 0; i < pixels.Length; i++) same &= pixels[i].a == before[i].a;
        Check(same, "all alpha samples preserved after contrast and edge padding");
        Check(pixels[67].a == 0 && pixels[67].r == pixels[68].r && pixels[67].r > 0 &&
              pixels[66].r == 0, "one transparent texel of edge color prevents black fringes");
        var bad = new UnityEngine.Color32[64];
        bool emptyRejected = false, opaqueRejected = false;
        try { PortraitPixels.ImproveContrast(bad, 8); }
        catch (InvalidOperationException) { emptyRejected = true; }
        for (int i = 0; i < bad.Length; i++) bad[i].a = 255;
        try { PortraitPixels.ImproveContrast(bad, 8); }
        catch (InvalidOperationException) { opaqueRejected = true; }
        Check(emptyRejected && opaqueRejected, "invalid captures fall back to the normal map symbol");
    }

    static void Rules()
    {
        var p = new Preferences();
        Check(!p.Enabled && p.Bosses && p.Markers && p.Names && !p.Live && !p.Mobs,
            "new version is opt-in and factory filters are classic");
        Check(Identity.Key(Merc, "EnemyPreset_USEC_Farm") == Identity.Key(Merc, "EnemyPreset_Boss_ShortEagle_Elete"),
            "mercenary presets share independent-of-language key");
        Check(Identity.Key("", "Pet(Clone)") == Identity.Key(null, "Pet"), "prefab fallback strips runtime suffix");
        Check(Identity.Key(null, null) == null, "anonymous objects do not share an empty override");
        Check(p.Allows(true, true, null, false) && !p.Allows(false, true, null, true) &&
              p.Allows(false, false, null, false), "classic default roles");
        p.Edit(Merc, r => r.Icon = "mark:star");
        var mixed = p.Get(Merc);
        Check(mixed.IsBoss(true) && !mixed.IsBoss(false), "icon alone preserves per-actor native classification");
        p.Edit(Merc, r => r.Role = Rule.Mob);
        Check(!mixed.IsBoss(true) && !p.Allows(false, true, mixed, true), "boss assigned to hidden mob layer");
        Check(!p.Allows(false, false, mixed, true), "explicit nonhostile mob obeys mob filter");
        p.Mobs = true;
        p.Nearby = true;
        Check(p.Allows(false,true,mixed,true) && !p.Allows(false,true,mixed,false), "nearby applies to mobs");
        p.Edit(Merc, r => r.Role = Rule.Boss);
        Check(mixed.IsBoss(false) && p.Allows(true,true,mixed,false), "boss promotion bypasses mob range");
        p.Bosses = false;
        Check(!p.Allows(mixed.IsBoss(false),true,mixed,true), "boss switch applies after promotion");
        p.Bosses = true;
        p.Edit(Merc, r => r.Visible = false);
        Check(!p.Allows(true,true,mixed,true) && !p.Allows(false,false,mixed,true), "local hide overrides global visibility");
        p.Edit(Merc, r => {r.Role = "unknown";r.Visible = true;r.Icon = "";});
        Check(p.Rules.Count == 0, "invalid styles normalize to automatic defaults");
        p.Edit(Merc, r => r.Icon = Rule.Body);
        p.Edit("Cname_Scav", r => r.Icon = Rule.Face);
        Check(p.Get(Merc).Icon == Rule.Body && p.Get("Cname_Scav").Icon == Rule.Face, "distinct portrait selections");
        p.Edit(Merc, r => r.Icon = Rule.Auto);
        Check(p.Get(Merc) == null && p.Get("Cname_Scav").Icon == Rule.Face, "single reset leaves other entries intact");
        p.TextSize = 999;
        p.Opacity = -42;
        p.Normalize();
        Check(p.TextSize == 150 && p.Opacity == 0, "out-of-range appearance values clamped");
        var grid = new LabelGrid();
        grid.ReserveIcon(0, 0, false);
        Check(grid.TryLabel(0, -17, 96, 23), "allow a label under its own pin");
        Check(!grid.TryLabel(0, -18, 72, 24), "lower priority label cannot overlap a reserved one");
        Check(!grid.TryLabel(7, 8, 104, 34), "labels do not cover a pin");
        Check(grid.TryLabel(-150, -30, 72, 24), "negative map space is supported");
        grid.Clear();
        Check(grid.TryLabel(0, -17, 96, 23), "zoom or panning rebuilds free label cells");
    }

    static void Files(string root)
    {
        var legacy = Path.Combine(root, "Workshop");
        Directory.CreateDirectory(legacy);
        var store = new ProfileStore(Path.Combine(root, "Player"));
        Check(store.Load() == null && !Directory.Exists(store.DirectoryPath), "read does not write files");
        File.WriteAllText(Path.Combine(legacy, "config.ini"), "ShowMarkers=False");
        File.WriteAllText(Path.Combine(legacy, "special_presets.txt"), "Custom_Boss");
        store.ImportLegacy(legacy);
        var config = Path.Combine(store.DirectoryPath, "config.ini");
        var special = Path.Combine(store.DirectoryPath, "special_presets.txt");
        Check(File.ReadAllText(config) == "ShowMarkers=False" && File.ReadAllText(special) == "Custom_Boss",
            "preserve both original preference files");
        var p = new Preferences { Enabled = true, Mobs = true, Live = true, Declutter = true };
        p.Edit(Merc, r => {r.Role = Rule.Boss; r.Icon = "mark:star";});
        p.Edit("本地角色", r => r.Visible = false);
        Check(store.Save(p), "save out of workshop");
        Directory.Delete(legacy, true);
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "config.ini"), "ShowMarkers=True");
        var next = new ProfileStore(Path.Combine(root, "Player"));
        next.ImportLegacy(legacy);
        Check(File.ReadAllText(config) == "ShowMarkers=False" && File.ReadAllText(special) == "Custom_Boss",
            "replacement workshop files do not overwrite personal settings");
        var resumed = next.Load();
        Check(resumed.Enabled && resumed.Mobs && resumed.Live && resumed.Declutter && resumed.Get(Merc).Icon == "mark:star" &&
            resumed.Get(Merc).Role == Rule.Boss && !resumed.Get("本地角色").Visible, "restart retains all rules and mode");
        resumed.Enabled = false;
        Check(next.Save(resumed) && !next.Load().Enabled && next.Load().Get(Merc).Role == Rule.Boss,
            "returning to classic preserves new choices");
        var path = Path.Combine(next.DirectoryPath, "preferences.json");
        File.WriteAllText(path, "broken");
        var backup = next.Load();
        Check(backup.Enabled && backup.Get(Merc).Role == Rule.Boss, "damaged profile restored from last good backup");
        Check(next.Save(backup) && Directory.GetFiles(next.DirectoryPath,"*.invalid-*").Length == 1 &&
              File.Exists(path + ".bak"), "recover without replacing good backup with invalid data");
        const string future = "{\"Version\":5,\"AnotherFeature\":true}";
        File.WriteAllText(path, future);
        var older = new ProfileStore(Path.Combine(root, "Player"));
        Check(older.Load() == null && !older.Save(p) && File.ReadAllText(path) == future, "refuse to overwrite newer schema");
        var clean = new ProfileStore(Path.Combine(root,"Clean"));
        clean.ImportLegacy(Path.Combine(root, "Absent"));
        Check(File.ReadAllText(Path.Combine(clean.DirectoryPath,"config.ini")).Contains("ShowAllEnemies=False") &&
              File.ReadAllText(Path.Combine(clean.DirectoryPath,"special_presets.txt")).Contains("SchoolBully"),
              "fresh install has distribution defaults even without INI in mod directory");
        Check(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories).Length == 0, "temporary files removed");
    }
}
