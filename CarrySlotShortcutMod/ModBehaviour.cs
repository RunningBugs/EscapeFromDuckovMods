using Duckov;
using HarmonyLib;
using Saves;
using UnityEngine;

namespace CarrySlotShortcutMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private Harmony harmony;
        private int retries;
        private float nextTry;
        private bool loadPending;

        private void OnEnable()
        {
            if (harmony != null) return;
            harmony = new Harmony("CarrySlotShortcutMod");
            try { harmony.PatchAll(typeof(ModBehaviour).Assembly); }
            catch { OnDisable(); throw; }
            ItemShortcut.OnSetItem += ShortcutPersistence.OnSetItem;
            SavesSystem.OnSetFile += SlotChanged;
            SavesSystem.OnSaveDeleted += Clear;
            SavesSystem.OnCollectSaveData += ShortcutPersistence.Save;
            LevelManager.OnLevelInitialized += Schedule;
            SlotChanged();
        }

        private void Clear()
        {
            retries = 0;
            loadPending = false;
            ShortcutPersistence.ClearAll();
        }

        private void SlotChanged()
        {
            Clear();
            loadPending = true;
            Schedule();
        }

        private void Schedule()
        {
            nextTry = 0f;
            retries = 16;
        }

        // Wait until the game's own shortcut restore and delayed pet construction.
        private void LateUpdate()
        {
            if (retries <= 0 || !LevelManager.LevelInited || Time.unscaledTime < nextTry) return;
            nextTry = Time.unscaledTime + .5f;
            if (loadPending)
            {
                loadPending = false;
                ShortcutPersistence.Load();
            }
            retries--;
            if (ShortcutPersistence.TryRestore()) retries = 0;
        }

        private void OnDisable()
        {
            ItemShortcut.OnSetItem -= ShortcutPersistence.OnSetItem;
            SavesSystem.OnSetFile -= SlotChanged;
            SavesSystem.OnSaveDeleted -= Clear;
            SavesSystem.OnCollectSaveData -= ShortcutPersistence.Save;
            LevelManager.OnLevelInitialized -= Schedule;
            Clear();
            UseItemPatches.ReleasePending();
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
        }
    }
}
