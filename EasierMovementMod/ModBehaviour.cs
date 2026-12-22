using Duckov.Modding;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace EasierMovementMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private const float TargetAcceleration = 999f;
        private static readonly int WalkKey = "WalkAcc".GetHashCode();
        private static readonly int RunKey = "RunAcc".GetHashCode();
        private Stat walk;
        private Stat run;
        private Modifier walkBoost;
        private Modifier runBoost;
        private float nextCheck;

        private void OnEnable()
        {
            LevelManager.OnAfterLevelInitialized += Refresh;
            Refresh();
        }

        private void Update()
        {
            // A respawn or loadout change can replace the stats without changing levels.
            if (Time.unscaledTime >= nextCheck)
                Refresh();
        }

        private void Refresh()
        {
            nextCheck = Time.unscaledTime + 0.25f;
            var player = LevelManager.LevelInited ? CharacterMainControl.Main : null;
            var item = player != null ? player.CharacterItem : null;
            var currentWalk = item != null ? item.GetStat(WalkKey) : null;
            var currentRun = item != null ? item.GetStat(RunKey) : null;
            if (walk != currentWalk || run != currentRun)
                Detach();
            if (currentWalk == null || currentRun == null)
                return;

            walk = currentWalk;
            run = currentRun;
            Apply(walk, ref walkBoost);
            Apply(run, ref runBoost);
        }

        private void Apply(Stat stat, ref Modifier boost)
        {
            // Do not persist 999 in the player's base stats or erase equipment modifiers.
            float delta = Mathf.Max(0f, TargetAcceleration - stat.BaseValue);
            if (boost == null || !stat.Modifiers.Contains(boost))
            {
                boost = new Modifier(ModifierType.Add, delta, this);
                stat.AddModifier(boost);
            }
            else if (boost.Value != delta)
            {
                boost.Value = delta;
            }
        }

        private void Detach()
        {
            if (walk != null && walkBoost != null) walk.RemoveModifier(walkBoost);
            if (run != null && runBoost != null) run.RemoveModifier(runBoost);
            walk = run = null;
            walkBoost = runBoost = null;
        }

        private void OnDisable()
        {
            LevelManager.OnAfterLevelInitialized -= Refresh;
            Detach();
        }
    }
}
