using HarmonyLib;
using UnityEngine;

namespace ReloadingFromPetBackpackMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private static bool refresh;
        private BulletCountHUD hud;
        private float nextLookup;
        private Harmony harmony;

        internal static void RequestHudRefresh() => refresh = true;

        private void OnEnable()
        {
            if (harmony != null) return;
            harmony = new Harmony("ReloadingFromPetBackpackMod");
            try { harmony.PatchAll(typeof(ModBehaviour).Assembly); }
            catch { OnDisable(); throw; }
            LevelManager.OnAfterLevelInitialized += OnLevelReady;
            OnLevelReady();
        }

        private void OnLevelReady()
        {
            InventoryBulletUtility.Reset();
            hud = null;
            nextLookup = 0;
            refresh = true;
        }

        private void LateUpdate()
        {
            if (!refresh || !LevelManager.LevelInited) return;
            if (hud == null || !hud.isActiveAndEnabled)
            {
                if (Time.unscaledTime < nextLookup) return;
                nextLookup = Time.unscaledTime + 1f;
                hud = FindObjectOfType<BulletCountHUD>();
                if (hud == null) return;
            }
            refresh = false;
            hud.ChangeTotalCount();
        }

        private void OnDisable()
        {
            LevelManager.OnAfterLevelInitialized -= OnLevelReady;
            InventoryBulletUtility.Reset();
            hud = null;
            refresh = false;
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
        }
    }
}
