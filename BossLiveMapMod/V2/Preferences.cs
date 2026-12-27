using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace BossLiveMapMod.V2
{
    // Store the game's stable localization key, never a localized name,
    // scene, slot, object ID or order in a drop-down.
    internal static class Identity
    {
        public static string Key(string nameKey, string prefab)
        {
            if (!string.IsNullOrWhiteSpace(nameKey)) return nameKey.Trim();
            if (string.IsNullOrWhiteSpace(prefab)) return null;
            var name = prefab.Trim();
            if (name.EndsWith("(Clone)", StringComparison.Ordinal))
                name = name.Substring(0, name.Length - 7).TrimEnd();
            return name.Length == 0 ? null : "preset:" + name;
        }
    }

    internal sealed class Rule
    {
        public const string Auto = "auto", Boss = "boss", Mob = "mob";
        public const string Face = "face", Body = "body", Badge = "badge", Mark = "mark:";
        public string Role = Auto;
        public string Icon = Auto;
        public bool Visible = true;

        public bool IsBoss(bool native) => Role == Boss || (Role != Mob && native);
        [JsonIgnore] public bool IsDefault => Role == Auto && Icon == Auto && Visible;

        internal void Normalize()
        {
            if (Role != Boss && Role != Mob) Role = Auto;
            if (Icon != Face && Icon != Body && Icon != Badge &&
                (string.IsNullOrEmpty(Icon) || !Icon.StartsWith(Mark, StringComparison.Ordinal) ||
                 Icon.Length <= Mark.Length || Icon.Length > 160)) Icon = Auto;
        }
    }

    internal sealed class Preferences
    {
        public int Version = 1;
        public bool Enabled;
        public bool Markers = true, Names = true, BossList = true, Live;
        public bool Bosses = true, Mobs, Nearby, Declutter;
        public bool IconShadows = false;
        public int Opacity = 100, TextSize = 150;
        // Additive v1 fields. Existing profiles and classic imports start with
        // both overlays off. Item visibility is independent of character filters.
        public bool WeaponIcons, TrackItems, ItemMap, OverlayItems;
        internal bool ItemView => TrackItems && ItemMap;
        internal bool DrawItems => TrackItems && (ItemMap || OverlayItems);
        internal bool DrawCharacters => Markers && !ItemView;

        internal void ToggleTracking()
        {
            TrackItems = !TrackItems;
            // Make the first result immediately visible on enabling. The
            // segmented control never changes filters or either master toggle.
            ItemMap = TrackItems;
        }
        public bool GroundItems = true, CarriedItems = true, BoxItems = true;
        public int MinGrade = ItemRules.Red, MaxGrade = ItemRules.Red;
        public SortedDictionary<string,string> QualityColors = new SortedDictionary<string,string>(StringComparer.Ordinal);
        public SortedDictionary<int, int> ItemOverrides = new SortedDictionary<int, int>();

        internal int ItemMode(int type) => ItemOverrides.TryGetValue(type, out var mode) ? mode : ItemRules.Auto;
        internal bool ShowsItem(int type, int grade) =>
            ItemRules.Includes(grade, MinGrade, MaxGrade, ItemMode(type));

        internal void SetItemMode(int type, int mode)
        {
            if (type <= 0) return;
            if (mode == ItemRules.Always || mode == ItemRules.Hide) ItemOverrides[type] = mode;
            else ItemOverrides.Remove(type);
        }

        public SortedDictionary<string, Rule> Rules = new SortedDictionary<string, Rule>(StringComparer.Ordinal);

        public Rule Get(string key)
        {
            if (key != null && Rules.TryGetValue(key, out var r)) return r;
            return null;
        }

        public void Edit(string key, Action<Rule> change)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            var rule = Get(key) ?? new Rule();
            change(rule);
            rule.Normalize();
            if (rule.IsDefault) Rules.Remove(key);
            else Rules[key] = rule;
        }

        internal void Normalize()
        {
            if (Version != 1) throw new NotSupportedException("Unknown BossLiveMapMod settings version");
            Opacity = Math.Max(0, Math.Min(100, Opacity));
            TextSize = Math.Max(10, Math.Min(150, TextSize));
            int lower = ItemRules.Grade(MinGrade), upper = ItemRules.Grade(MaxGrade);
            MinGrade = Math.Min(lower, upper);
            MaxGrade = Math.Max(lower, upper);
            QualityPalette.Normalize(this);
            var items = ItemOverrides;
            ItemOverrides = new SortedDictionary<int, int>();
            if (items != null)
                foreach (var pair in items) SetItemMode(pair.Key, pair.Value);
            var cleaned = new SortedDictionary<string, Rule>(StringComparer.Ordinal);
            if (Rules != null)
                foreach (var pair in Rules)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value == null) continue;
                    pair.Value.Normalize();
                    if (!pair.Value.IsDefault) cleaned[pair.Key] = pair.Value;
                }
            Rules = cleaned;
        }

        // As in the classic layers, range and the ordinary enemy toggle
        // do not hide allies, neutrals, or bosses. Explicit classification
        // as a mob opts a friendly/neutral preset into the mob filter too.
        public bool Allows(bool boss, bool hostile, Rule rule, bool near)
        {
            if (rule?.Visible == false) return false;
            if (boss) return Bosses;
            if (!hostile && rule?.Role != Rule.Mob) return true;
            return Mobs && (!Nearby || near);
        }
    }

    internal sealed class ProfileStore
    {
        private readonly string path;
        internal readonly string DirectoryPath;
        internal string Error { get; private set; }
        private bool readOnly;
        private bool recovered;
        private static readonly JsonSerializerSettings Json = new JsonSerializerSettings {
            TypeNameHandling = TypeNameHandling.None, MaxDepth = 16,
            Formatting = Formatting.Indented, CheckAdditionalContent = true
        };

        internal ProfileStore(string persistentDataPath)
        {
            if (string.IsNullOrWhiteSpace(persistentDataPath)) throw new InvalidOperationException("Missing persistentDataPath");
            DirectoryPath = Path.Combine(persistentDataPath, "ModConfigs", "BossLiveMapMod");
            path = Path.Combine(DirectoryPath, "preferences.json");
        }

        internal void ImportLegacy(string oldDirectory)
        {
            Directory.CreateDirectory(DirectoryPath);
            Import("config.ini", oldDirectory,
                "# BossLiveMapMod configuration\nShowNearbyEnemies=False\nShowAllEnemies=False\n" +
                "ShowLivePositions=False\nShowMarkers=True\nShowBossList=True\nShowNearbyOnly=False\n" +
                "ShowMarkerNames=True\nTransparency=1.00\nUiScale=1.00\nUiScaleAuto=True\n" +
                "BossFontScale=1.50\nHighValueLootThreshold=1000\n");
            Import("special_presets.txt", oldDirectory, "EnemyPreset_BossMelee_SchoolBully\n");
        }

        private void Import(string name, string sourceDir, string defaults)
        {
            string target = Path.Combine(DirectoryPath, name);
            if (File.Exists(target)) return;
            string source = Path.Combine(sourceDir ?? "", name);
            string temp = UniqueTemp(target);
            try
            {
                if (File.Exists(source)) File.Copy(source, temp);
                else File.WriteAllText(temp, defaults, new UTF8Encoding(false));
                if (!File.Exists(target)) File.Move(temp, target);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static string UniqueTemp(string name) => name + "." + Guid.NewGuid().ToString("N") + ".tmp";

        private Preferences Read(string file)
        {
            var info = new FileInfo(file);
            if (info.Length == 0 || info.Length > 2 * 1024 * 1024) throw new InvalidDataException("Invalid settings length");
            var p = JsonConvert.DeserializeObject<Preferences>(File.ReadAllText(file), Json);
            if (p == null) throw new InvalidDataException("Invalid settings");
            p.Normalize();
            return p;
        }

        public Preferences Load()
        {
            string backup = path + ".bak";
            try
            {
                if (File.Exists(path)) return Read(path);
                if (File.Exists(backup)) return Read(backup);
                return null;
            }
            catch (NotSupportedException ex) { readOnly = true; Error = ex.Message; return null; }
            catch (Exception ex)
            {
                Error = ex.Message;
                try
                {
                    if (File.Exists(backup))
                    {
                        var p = Read(backup);
                        recovered = true;
                        return p;
                    }
                }
                catch (Exception backupError) { Error += " / " + backupError.Message; }
                recovered = true;
                return null;
            }
        }

        public bool Save(Preferences preferences)
        {
            if (readOnly) return false;
            string temp = UniqueTemp(path);
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(preferences, Json));
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                var parsed = Read(temp);
                if (preferences.Version != parsed.Version || preferences.Rules.Count != parsed.Rules.Count ||
                    preferences.QualityColors.Count != parsed.QualityColors.Count)
                    throw new InvalidDataException("Incomplete settings");
                if (File.Exists(path))
                {
                    string backup = recovered ? path + ".invalid-" + Guid.NewGuid().ToString("N") : path + ".bak";
                    File.Replace(temp, path, backup);
                }
                else File.Move(temp, path);
                recovered = false;
                Error = null;
                return true;
            }
            catch (Exception ex) { Error = ex.Message; return false; }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
