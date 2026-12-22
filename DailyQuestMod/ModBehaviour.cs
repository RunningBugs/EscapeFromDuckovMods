using DailyQuestMod.Examples.Pools;
using DailyQuestMod.Framework;
using DailyQuestMod.Integration;
using DailyQuestMod.Integration.UI;
using Duckov.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DailyQuestMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private float nextAttempt;
        private bool initialized;

        protected override void OnAfterSetup()
        {
            if (initialized) return;
            initialized = true;
            DailyQuestGiverView.CreateInstance();
            DailyQuestManager.RegisterQuestPool(new TestQuestPool());
            BuildingManager.OnBuildingBuilt += OnBuildingBuilt;
            LevelManager.OnAfterLevelInitialized += OnLevelReady;
            if (LevelManager.LevelInited) OnLevelReady();
        }

        private void OnLevelReady()
        {
            nextAttempt = 0;
            var view = DailyQuestGiverView.Instance;
            if (view != null && view.open) view.Close();
        }

        private void OnBuildingBuilt(int _) => nextAttempt = 0f;

        private void Update()
        {
            if (!initialized || !LevelManager.LevelInited || SceneLoader.IsSceneLoading) return;
            if (LevelManager.Instance.IsBaseLevel && !TrophyIntegration.IsIntegrated() && Time.unscaledTime >= nextAttempt)
            {
                nextAttempt = Time.unscaledTime + 5f;
                TrophyIntegration.IntegrateWithTrophy();
            }
            var kb = Keyboard.current;
            if (kb == null || GameManager.Paused) return;
            var view = DailyQuestGiverView.Instance;
            if (view == null) return;
            if (view.open && (kb.escapeKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame))
            {
                view.Close();
                return;
            }
            // Never use ordinary reload or debug keys to clear quest progress.
            if (kb.kKey.wasPressedThisFrame && Duckov.UI.View.ActiveView == null)
            {
                view.Setup(TrophyIntegration.GetDailyQuestGiver());
                view.Open();
            }
        }

        protected override void OnBeforeDeactivate() => Cleanup();
        private void OnDestroy() => Cleanup();

        private void Cleanup()
        {
            if (!initialized) return;
            initialized = false;
            BuildingManager.OnBuildingBuilt -= OnBuildingBuilt;
            LevelManager.OnAfterLevelInitialized -= OnLevelReady;
            TrophyIntegration.ResetIntegration();
            var view = DailyQuestGiverView.Instance;
            if (view != null)
            {
                view.Close();
                Destroy(view.gameObject);
            }
            DailyQuestManager.Shutdown();
        }
    }
}
