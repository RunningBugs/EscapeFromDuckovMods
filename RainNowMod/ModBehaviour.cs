using System;
using Duckov.UI;
using Duckov.Weathers;
using Saves;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainNowMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private const string EndKey = "RainNowMod_EndTicks";
        private const float Rain = -0.1f;
        private long endTicks;
        private int loadedSlot = -1;
        private WeatherManager manager;
        private Precipitation target;
        private float original;

        private void OnEnable()
        {
            LevelManager.OnLevelInitialized += Load;
            SavesSystem.OnSetFile += Reset;
            SavesSystem.OnSaveDeleted += Reset;
            if (LevelManager.LevelInited) Load();
        }

        private void OnDisable()
        {
            LevelManager.OnLevelInitialized -= Load;
            SavesSystem.OnSetFile -= Reset;
            SavesSystem.OnSaveDeleted -= Reset;
            Reset();
        }

        private void Reset()
        {
            Restore();
            endTicks = 0;
            loadedSlot = -1;
        }

        private void Load()
        {
            Reset();
            loadedSlot = SavesSystem.CurrentSlot;
            try { endTicks = SavesSystem.Load<long>(EndKey); }
            catch (Exception ex) { Debug.LogWarning($"[RainNowMod] Ignoring invalid timer: {ex.Message}"); }
        }

        private void Update()
        {
            if (!LevelManager.LevelInited || GameClock.Instance == null || SceneLoader.IsSceneLoading) return;
            if (loadedSlot != SavesSystem.CurrentSlot) Load();
            var keyboard = Keyboard.current;
            long now = GameClock.Now.Ticks;
            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
            {
                if (endTicks > 0 || target != null) EndRain();
                return;
            }
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame && WeatherManager.Instance != null)
            {
                endTicks = now + TimeSpan.TicksPerHour * 12;
                StoreTimer();
                var end = TimeSpan.FromTicks(endTicks);
                NotificationText.Push($"Rain Now (12h)  {end.Hours:00}:{end.Minutes:00}");
            }
            if (endTicks <= 0) return;
            if (now >= endTicks) { EndRain(); return; }

            // Only override the rain threshold. The game's storm, snow and script
            // overrides retain priority. Capture each scene's own original value once.
            WeatherManager current = WeatherManager.Instance;
            if (current == null || current.precipitation == null) { Restore(); return; }
            if (manager == current && target == current.precipitation) return;
            Restore();
            manager = current;
            target = current.precipitation;
            original = target.rainyThreshold;
            target.rainyThreshold = Rain;
            manager._weatherDirty = true;
        }

        private void StoreTimer()
        {
            // A normal slot save persists this timer. No shared global state.
            try { SavesSystem.Save(EndKey, endTicks); }
            catch (Exception ex) { Debug.LogWarning($"[RainNowMod] Timer was not saved: {ex.Message}"); }
        }

        private void EndRain()
        {
            endTicks = 0;
            Restore();
            StoreTimer();
            NotificationText.Push("Rain Now: OFF");
        }

        private void Restore()
        {
            if (target != null && target.rainyThreshold == Rain)
            {
                target.rainyThreshold = original;
                if (manager != null) manager._weatherDirty = true;
            }
            manager = null;
            target = null;
        }
    }
}
