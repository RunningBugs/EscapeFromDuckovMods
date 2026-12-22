using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Saves;
using Newtonsoft.Json;
using UnityEngine;

namespace DailyQuestMod.Framework
{
    public class DailyQuestManagerInternal : MonoBehaviour
    {
        public int MaxDailyQuests = -1;
        public float DayCrossingCheckInterval = 60f;
        private const string SaveKey = "DailyQuestMod_State_v1";
        // Unity JsonUtility drops the list of user-defined DTOs in a dynamically
        // loaded mod. Duckov ships Json.NET. Preserve the original JSON field names.
        private static readonly JsonSerializerSettings Json = new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.None,
            DateParseHandling = DateParseHandling.None,
            MaxDepth = 32,
            Culture = CultureInfo.InvariantCulture
        };
        private readonly List<IDailyQuestPool> pools = new List<IDailyQuestPool>();
        private readonly List<Entry> entries = new List<Entry>();
        private DateTime day;
        private float nextCheck;
        private int slot = -1;
        private bool paused = true;
        private bool loading;
        private bool stopped;

        public event Action OnQuestsRefreshed;
        public event Action<IDailyQuest> OnQuestCompleted;
        public event Action<IDailyQuest> OnQuestExpired;
        public DateTime LastRefreshTime => day;
        public TimeSpan TimeUntilNextRefresh
        {
            get { var now = DateTime.UtcNow; return now.Date.AddDays(1) - now; }
        }

        private sealed class Entry
        {
            public IDailyQuest Quest;
            public string Pool;
            public bool Completed;
            public float NextCheck;
        }

        // Retain the legacy JSON field names for the existing per-slot PlayerPrefs data.
        [Serializable]
        private sealed class SaveData
        {
            public string lastRefreshDate;
            public List<SavedEntry> activeQuests = new List<SavedEntry>();
            public List<string> completedQuestIds = new List<string>();
        }

        [Serializable]
        private sealed class SavedEntry
        {
            public string poolId;
            public string questId;
            public string questDataJson;
            public bool completed;
        }

        private void Awake()
        {
            LevelManager.OnAfterLevelInitialized += Enter;
            LevelManager.OnEvacuated += Exit;
            LevelManager.OnMainCharacterDead += Died;
            SavesSystem.OnSetFile += SwitchSlot;
            SavesSystem.OnSaveDeleted += SwitchSlot;
            SavesSystem.OnCollectSaveData += SaveState;
            paused = !LevelManager.LevelInited;
        }

        private void Enter() => paused = false;
        private void Exit(EvacuationInfo _) => paused = true;
        private void Died(DamageInfo _) => paused = true;

        private void SwitchSlot()
        {
            paused = true;
            slot = -1;
            Release(false);
        }

        internal void Shutdown()
        {
            if (stopped) return;
            stopped = true;
            LevelManager.OnAfterLevelInitialized -= Enter;
            LevelManager.OnEvacuated -= Exit;
            LevelManager.OnMainCharacterDead -= Died;
            SavesSystem.OnSetFile -= SwitchSlot;
            SavesSystem.OnSaveDeleted -= SwitchSlot;
            SavesSystem.OnCollectSaveData -= SaveState;
            Release(false);
            pools.Clear();
        }

        private void OnDestroy() => Shutdown();

        private static void Log(Exception e) => Debug.LogError("[DailyQuestMod] " + e);

        private void Release(bool expire)
        {
            foreach (var entry in entries.ToArray())
            {
                if (entry.Completed) continue;
                try { entry.Quest.OnExpired(); }
                catch (Exception e) { Log(e); }
                if (expire)
                {
                    try { OnQuestExpired?.Invoke(entry.Quest); }
                    catch (Exception e) { Log(e); }
                }
            }
            entries.Clear();
        }

        private void Update()
        {
            if (stopped || paused || loading || !LevelManager.LevelInited || pools.Count == 0) return;
            if (slot != SavesSystem.CurrentSlot) Refresh(ReadState());
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + Mathf.Max(1f, DayCrossingCheckInterval);
                if (DateTime.UtcNow.Date > day) Refresh(null);
            }
            // Keep the collection stable while callbacks move quests to completed.
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.Completed || entry.Quest.CheckMode != QuestCheckMode.Scanning || entry.NextCheck > Time.time) continue;
                entry.NextCheck = Time.time + Mathf.Max(0.1f, entry.Quest.ScanInterval);
                TryComplete(entry);
            }
        }

        public void ForceRefresh()
        {
            if (!paused && !stopped && !loading) Refresh(null);
        }

        private void Refresh(SaveData state)
        {
            if (loading || stopped) return;
            loading = true;
            try
            {
                Release(true);
                slot = SavesSystem.CurrentSlot;
                day = DateTime.UtcNow.Date;
                if (state?.lastRefreshDate != day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) state = null;
                var choices = new List<Entry>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var pool in pools.ToArray())
                {
                    try
                    {
                        var selection = pool.SelectQuestsForToday(day);
                        if (selection == null) continue;
                        foreach (var quest in selection)
                        {
                            if (quest == null || string.IsNullOrWhiteSpace(quest.QuestId) || !seen.Add(quest.QuestId)) continue;
                            choices.Add(new Entry { Quest = quest, Pool = pool.PoolId });
                        }
                    }
                    catch (Exception e) { Log(e); }
                }
                if (MaxDailyQuests >= 0 && choices.Count > MaxDailyQuests)
                {
                    // Repeat a day's selection for the same save without perturbing Unity's game RNG.
                    var rng = new System.Random(day.Year * 10000 + day.DayOfYear * 10 + slot);
                    var savedIds = new HashSet<string>(state?.completedQuestIds ?? new List<string>());
                    if (state?.activeQuests != null)
                        foreach (var e in state.activeQuests) if (e != null) savedIds.Add(e.questId);
                    choices = choices.OrderByDescending(e => savedIds.Contains(e.Quest.QuestId))
                        .ThenBy(e => rng.Next()).Take(MaxDailyQuests).ToList();
                }

                foreach (var entry in choices)
                {
                    var quest = entry.Quest;
                    var saved = state?.activeQuests?.FirstOrDefault(e => e != null && e.questId == quest.QuestId);
                    entry.Completed = saved?.completed == true || state?.completedQuestIds?.Contains(quest.QuestId) == true;
                    if (!entry.Completed)
                    {
                        try { quest.OnActivated(); }
                        catch (Exception ex)
                        {
                            Log(ex);
                            try { quest.OnExpired(); } catch (Exception cleanup) { Log(cleanup); }
                            continue;
                        }
                        // Activation resets counters. Restore progress only afterwards.
                        if (!string.IsNullOrEmpty(saved?.questDataJson) && saved.questDataJson != "{}")
                        {
                            try
                            {
                                object sample = quest.GetSaveData();
                                if (sample != null)
                                    quest.LoadSaveData(Decode(saved.questDataJson, sample.GetType()));
                            }
                            catch (Exception ex) { Log(ex); }
                        }
                        entry.NextCheck = Time.time + Mathf.Max(0.1f, quest.ScanInterval);
                    }
                    entries.Add(entry);
                }
            }
            finally { loading = false; }
            OnQuestsRefreshed?.Invoke();
        }

        private static string Encode(object value)
        {
            if (value == null) return null;
            Type t = value.GetType();
            return t.IsPrimitive || t == typeof(string) || t == typeof(decimal)
                ? Convert.ToString(value, CultureInfo.InvariantCulture)
                : JsonConvert.SerializeObject(value, Json);
        }

        private static object Decode(string value, Type t) =>
            t.IsPrimitive || t == typeof(string) || t == typeof(decimal)
                ? Convert.ChangeType(value, t, CultureInfo.InvariantCulture)
                : JsonConvert.DeserializeObject(value, t, Json);

        private SaveData ReadState()
        {
            try
            {
                string json = SavesSystem.Load<string>(SaveKey);
                if (string.IsNullOrEmpty(json) && SavesSystem.IsOldGame())
                    json = PlayerPrefs.GetString("DailyQuests_SaveData_Slot" + SavesSystem.CurrentSlot, "");
                return string.IsNullOrEmpty(json) ? null : JsonConvert.DeserializeObject<SaveData>(json, Json);
            }
            catch (Exception e) { Log(e); return null; }
        }

        private void SaveState()
        {
            if (slot < 0 || slot != SavesSystem.CurrentSlot || stopped || loading) return;
            try
            {
                var data = new SaveData { lastRefreshDate = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
                foreach (var entry in entries)
                {
                    if (entry.Completed)
                    {
                        data.completedQuestIds.Add(entry.Quest.QuestId);
                        continue;
                    }
                    try
                    {
                        data.activeQuests.Add(new SavedEntry { questId = entry.Quest.QuestId,
                            poolId = entry.Pool, completed = false, questDataJson = Encode(entry.Quest.GetSaveData()) });
                    }
                    catch (Exception e) { Log(e); }
                }
                SavesSystem.Save(SaveKey, JsonConvert.SerializeObject(data, Json));
            }
            catch (Exception e) { Log(e); }
        }

        public void CompleteQuest(string questId)
        {
            var entry = entries.Find(e => e.Quest.QuestId == questId);
            if (entry != null) TryComplete(entry);
        }

        private void TryComplete(Entry entry)
        {
            if (paused || stopped || loading || entry.Completed || slot != SavesSystem.CurrentSlot) return;
            try
            {
                if (!entry.Quest.IsCompleted()) return;
                entry.Completed = true;
                entry.Quest.OnCompleted();
                OnQuestCompleted?.Invoke(entry.Quest);
            }
            catch (Exception e) { Log(e); }
        }

        public void RegisterQuestPool(IDailyQuestPool pool)
        {
            if (pool == null || string.IsNullOrEmpty(pool.PoolId) || pools.Any(p => p.PoolId == pool.PoolId)) return;
            try { pool.Initialize(); pools.Add(pool); }
            catch (Exception e) { Log(e); }
        }

        public void UnregisterQuestPool(string id) => pools.RemoveAll(p => p.PoolId == id);
        public List<IDailyQuest> GetActiveQuests() => entries.Where(e => !e.Completed).Select(e => e.Quest).ToList();
        public List<IDailyQuest> GetCompletedQuests() => entries.Where(e => e.Completed).Select(e => e.Quest).ToList();
        public IDailyQuest GetQuest(string id) => entries.Find(e => e.Quest.QuestId == id)?.Quest;
        public bool IsQuestActive(string id) => entries.Exists(e => !e.Completed && e.Quest.QuestId == id);
        public bool IsQuestCompleted(string id) => entries.Exists(e => e.Completed && e.Quest.QuestId == id);
    }
}
