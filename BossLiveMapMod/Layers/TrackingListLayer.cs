using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossLiveMapMod.Layers
{
    /// <summary>
    /// UI-only layer that maintains the list of bosses and special preset units displayed on the map.
    /// Does not create map markers - only maintains text lists for the UI.
    /// </summary>
    public class TrackingListLayer : IMapLayer
    {
        // Boss/special entry used for the UI list
        public sealed class TrackedEntry
        {
            public CharacterMainControl Character;
            public string DisplayName;
            public bool Alive;
            public CharacterRole Role;
            public TeamRelation Relation;
        }

        // Public lists for UI consumption
        public static readonly List<TrackedEntry> BossList = new List<TrackedEntry>();
        public static readonly List<TrackedEntry> SpecialList = new List<TrackedEntry>();

        // Cached formatted names for UI
        private static List<string> _cachedBossNames = new List<string>();
        private static int _cachedBossNamesHash = 0;
        private static List<string> _cachedSpecialNames = new List<string>();
        private static int _cachedSpecialNamesHash = 0;

        // Special preset names loaded from file
        private static readonly HashSet<string> _specialPresetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static FileSystemWatcher _specialPresetsWatcher;
        private static readonly object _specialPresetsWatcherLock = new object();
        private static DateTime _specialPresetsLastWriteUtc = DateTime.MinValue;

        private LayerContext _context;
        private bool _isInitialized;
        private bool _wasEnabled;

        public string LayerName => "Tracking List";
        public bool IsEnabled => ModConfig.ShowBossList;
        public int Priority => 0;

        // UI-facing formatted lists
        public static List<string> BossNames
        {
            get
            {
                try
                {
                    lock (BossList)
                    {
                        int currentHash = ComputeBossListHash();
                        if (currentHash != _cachedBossNamesHash)
                        {
                            _cachedBossNames.Clear();
                            foreach (var entry in BossList)
                            {
                                if (entry == null) continue;
                                _cachedBossNames.Add(FormatListEntry(entry));
                            }
                            _cachedBossNamesHash = currentHash;
                        }
                    }
                }
                catch { }
                return _cachedBossNames;
            }
        }

        public static List<string> SpecialNames
        {
            get
            {
                try
                {
                    lock (SpecialList)
                    {
                        int currentHash = ComputeSpecialListHash();
                        if (currentHash != _cachedSpecialNamesHash)
                        {
                            _cachedSpecialNames.Clear();
                            foreach (var entry in SpecialList)
                            {
                                if (entry == null) continue;
                                _cachedSpecialNames.Add(FormatListEntry(entry));
                            }
                            _cachedSpecialNamesHash = currentHash;
                        }
                    }
                }
                catch { }
                return _cachedSpecialNames;
            }
        }

        public void Initialize(LayerContext context)
        {
            if (_isInitialized)
                return;

            _context = context;

            // Load special presets
            try
            {
                LoadSpecialPresets(ModConfig.DirectoryPath);
            }
            catch { }

            // Subscribe to character lifecycle events
            CharacterLifecycleEvents.OnCharacterSpawned += OnCharacterSpawned;
            CharacterLifecycleEvents.OnCharacterDestroyed += OnCharacterDestroyed;

            _isInitialized = true;
        }

        private float nextStatusCheck;
        private volatile bool specialChanged;

        public void OnMapOpened()
        {
            _wasEnabled = false;
            nextStatusCheck = 0f;
        }

        // Keep the dead entries for this raid. The monitor is paused while closed.
        public void OnMapClosed() => _wasEnabled = false;

        internal static void ClearScene()
        {
            BossList.Clear();
            SpecialList.Clear();
            _cachedBossNames.Clear();
            _cachedSpecialNames.Clear();
            _cachedSpecialNamesHash = _cachedBossNamesHash = 0;
        }

        public void Update(float deltaTime)
        {
            if (!_context.IsMapActive || !IsEnabled)
            {
                _wasEnabled = false;
                return;
            }
            if (specialChanged)
            {
                specialChanged = false;
                SpecialList.Clear();
                _wasEnabled = false;
            }
            if (!_wasEnabled)
            {
                _wasEnabled = true;
                ScanExistingCharacters();
                nextStatusCheck = 0;
            }
            if (Time.unscaledTime < nextStatusCheck) return;
            nextStatusCheck = Time.unscaledTime + 0.3f;
            UpdateEntryStatus(BossList);
            UpdateEntryStatus(SpecialList);
        }

        private void ScanExistingCharacters()
        {
            if (_context?.SpawnMonitor?.TrackedCharacters == null)
                return;

            foreach (var character in _context.SpawnMonitor.TrackedCharacters)
            {
                OnCharacterSpawned(character);
            }
        }

        public void Destroy()
        {
            // Unsubscribe from events
            CharacterLifecycleEvents.OnCharacterSpawned -= OnCharacterSpawned;
            CharacterLifecycleEvents.OnCharacterDestroyed -= OnCharacterDestroyed;

            // Dispose watcher
            try
            {
                lock (_specialPresetsWatcherLock)
                {
                    if (_specialPresetsWatcher != null)
                    {
                        try
                        {
                            _specialPresetsWatcher.EnableRaisingEvents = false;
                            _specialPresetsWatcher.Changed -= OnSpecialPresetsFileChanged;
                            _specialPresetsWatcher.Created -= OnSpecialPresetsFileChanged;
                            _specialPresetsWatcher.Deleted -= OnSpecialPresetsFileChanged;
                            _specialPresetsWatcher.Renamed -= OnSpecialPresetsFileChanged;
                            _specialPresetsWatcher.Dispose();
                        }
                        catch { }
                        _specialPresetsWatcher = null;
                    }
                }
            }
            catch { }

            lock (BossList)
            {
                BossList.Clear();
            }
            lock (SpecialList)
            {
                SpecialList.Clear();
            }

            ClearScene();
            _isInitialized = false;
        }

        private void OnCharacterSpawned(CharacterMainControl character)
        {
            if (!IsEnabled)
                return;

            try
            {
                _context.RefreshPlayerInfo();

                // Check if boss
                var isBoss = LayerContext.IsBoss(character);
                var isSpecial = !isBoss && IsSpecialPreset(character);

                if (isBoss)
                {
                    // Check if already in list to prevent duplicates
                    lock (BossList)
                    {
                        bool alreadyTracked = false;
                        foreach (var existing in BossList)
                        {
                            if (existing.Character == character)
                            {
                                alreadyTracked = true;
                                break;
                            }
                        }

                        if (!alreadyTracked)
                        {
                            var entry = CreateEntry(character, isBoss);
                            BossList.Add(entry);
                        }
                    }
                }

                if (isSpecial)
                {
                    // Check if already in list to prevent duplicates
                    lock (SpecialList)
                    {
                        bool alreadyTracked = false;
                        foreach (var existing in SpecialList)
                        {
                            if (existing.Character == character)
                            {
                                alreadyTracked = true;
                                break;
                            }
                        }

                        if (!alreadyTracked)
                        {
                            var entry = CreateEntry(character, isBoss);
                            SpecialList.Add(entry);
                        }
                    }
                }
            }
            catch { }
        }

        private void OnCharacterDestroyed(CharacterMainControl character)
        {
            if (_context.SpawnMonitor.OutsideZone(character))
            {
                // A live target that changed rooms is not a local kill.
                BossList.RemoveAll(e => ReferenceEquals(e.Character, character));
                SpecialList.RemoveAll(e => ReferenceEquals(e.Character, character));
                return;
            }
            foreach (var entry in BossList)
                if (ReferenceEquals(entry.Character, character)) entry.Alive = false;
            foreach (var entry in SpecialList)
                if (ReferenceEquals(entry.Character, character)) entry.Alive = false;
        }

        private void UpdateEntryStatus(List<TrackedEntry> entries)
        {
            foreach (var entry in entries)
            {
                var character = entry.Character;
                if (character == null || character.Health == null || character.Health.IsDead)
                {
                    entry.Alive = false;
                    continue;
                }
                entry.Alive = true;
                entry.Relation = GetTeamRelation(character);
                entry.DisplayName = GetDisplayName(character);
            }
        }

        private TrackedEntry CreateEntry(CharacterMainControl character, bool isBoss)
        {
            var role = isBoss ? CharacterRole.Boss : CharacterRole.NonBoss;
            var relation = GetTeamRelation(character);
            var displayName = GetDisplayName(character);

            return new TrackedEntry
            {
                Character = character,
                DisplayName = displayName,
                Alive = character.Health != null && !character.Health.IsDead,
                Role = role,
                Relation = relation
            };
        }

        private TeamRelation GetTeamRelation(CharacterMainControl character)
        {
            if (character == null || _context.MainCharacter == null)
                return TeamRelation.Hostile;

            var targetTeam = character.Team;
            var playerTeam = _context.PlayerTeam;

            if (targetTeam == playerTeam)
                return TeamRelation.SameTeam;

            if (IsNeutralTeam(targetTeam) || IsNeutralTeam(playerTeam))
                return TeamRelation.Neutral;

            return TeamRelation.Hostile;
        }

        private static bool IsNeutralTeam(Teams team) =>
            team == Teams.middle || team == Teams.all;

        private string GetDisplayName(CharacterMainControl character)
        {
            if (character == null)
                return string.Empty;

            try
            {
                var preset = character.characterPreset;
                if (preset != null)
                {
                    return string.IsNullOrWhiteSpace(preset.DisplayName) ? preset.name : preset.DisplayName;
                }
            }
            catch { }

            return string.Empty;
        }

        private bool IsSpecialPreset(CharacterMainControl character)
        {
            if (character == null)
                return false;

            try
            {
                var preset = character.characterPreset;
                if (preset == null)
                    return false;

                string presetName = null;
                try { presetName = preset.name; } catch { }
                if (string.IsNullOrEmpty(presetName))
                {
                    try { presetName = preset.nameKey; } catch { }
                }
                if (string.IsNullOrEmpty(presetName))
                {
                    try { presetName = preset.DisplayName; } catch { }
                }

                if (!string.IsNullOrEmpty(presetName))
                {
                    lock (_specialPresetNames)
                    {
                        return _specialPresetNames.Contains(presetName);
                    }
                }
            }
            catch { }

            return false;
        }

        private void LoadSpecialPresets(string modFolder)
        {
            try
            {
                if (string.IsNullOrEmpty(modFolder))
                    return;

                var filePath = Path.Combine(modFolder, "special_presets.txt");
                if (!File.Exists(filePath))
                {
                    lock (_specialPresetNames) _specialPresetNames.Clear();
                }
                else
                {
                    var lines = File.ReadAllLines(filePath);
                    lock (_specialPresetNames)
                    {
                        _specialPresetNames.Clear();
                        foreach (var raw in lines)
                        {
                            if (string.IsNullOrWhiteSpace(raw)) continue;
                            var t = raw.Trim();
                            if (t.StartsWith("#")) continue;
                            _specialPresetNames.Add(t);
                        }
                    }
                    try { _specialPresetsLastWriteUtc = File.GetLastWriteTimeUtc(filePath); } catch { }
                }

                try { EnsureSpecialPresetsWatcher(filePath); } catch { }
            }
            catch { }
        }

        private void EnsureSpecialPresetsWatcher(string filePath)
        {
            try
            {
                if (string.IsNullOrEmpty(filePath))
                    return;

                var dir = Path.GetDirectoryName(filePath);
                var fname = Path.GetFileName(filePath);
                if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(fname))
                    return;

                lock (_specialPresetsWatcherLock)
                {
                    if (_specialPresetsWatcher != null)
                        return;

                    var watcher = new FileSystemWatcher(dir, fname)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                        EnableRaisingEvents = true
                    };
                    watcher.Changed += OnSpecialPresetsFileChanged;
                    watcher.Created += OnSpecialPresetsFileChanged;
                    watcher.Deleted += OnSpecialPresetsFileChanged;
                    watcher.Renamed += OnSpecialPresetsFileChanged;
                    _specialPresetsWatcher = watcher;
                }
            }
            catch { }
        }

        private void OnSpecialPresetsFileChanged(object sender, FileSystemEventArgs e)
        {
            try
            {
                var write = File.GetLastWriteTimeUtc(e.FullPath);
                if (e.ChangeType != WatcherChangeTypes.Deleted && write == _specialPresetsLastWriteUtc)
                    return;
                _specialPresetsLastWriteUtc = write;

                var modFolder = Path.GetDirectoryName(e.FullPath);
                LoadSpecialPresets(modFolder);
                specialChanged = true;
            }
            catch { }
        }

        // Hash and formatting functions
        private static int ComputeBossListHash()
        {
            unchecked
            {
                int hash = 17;
                foreach (var entry in BossList)
                {
                    if (entry == null) continue;
                    hash = hash * 31 + (entry.Character?.GetHashCode() ?? 0);
                    hash = hash * 31 + (entry.DisplayName?.GetHashCode() ?? 0);
                    hash = hash * 31 + (entry.Alive ? 1 : 0);
                    hash = hash * 31 + (int)entry.Role;
                    hash = hash * 31 + (int)entry.Relation;
                }
                return hash;
            }
        }

        private static int ComputeSpecialListHash()
        {
            unchecked
            {
                int hash = 17;
                foreach (var entry in SpecialList)
                {
                    if (entry == null) continue;
                    hash = hash * 31 + (entry.Character?.GetHashCode() ?? 0);
                    hash = hash * 31 + (entry.DisplayName?.GetHashCode() ?? 0);
                    hash = hash * 31 + (entry.Alive ? 1 : 0);
                    hash = hash * 31 + (int)entry.Role;
                    hash = hash * 31 + (int)entry.Relation;
                }
                return hash;
            }
        }

        private static string FormatListEntry(TrackedEntry entry)
        {
            if (entry == null)
                return string.Empty;

            var name = entry.DisplayName ?? string.Empty;
            if (!entry.Alive)
                name = $"<s>{name}</s>";

            var color = GetEntryTextColor(entry);
            var colorHex = ColorUtility.ToHtmlStringRGBA(color);
            return $"<color=#{colorHex}>{name}</color>";
        }

        private static Color GetEntryTextColor(TrackedEntry entry)
        {
            if (entry == null)
                return ModBehaviour.AdjustNonBossColor(Color.white);

            var baseColor = MarkerVisuals.GetMarkerColor(entry.Role, entry.Relation);
            return ModBehaviour.AdjustNonBossColor(baseColor);
        }
    }
}
