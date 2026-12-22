using Duckov.Buffs;
using HarmonyLib;

namespace PaperBoxLegacyMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private Harmony harmony;

        private void OnEnable()
        {
            if (harmony != null) return;
            harmony = new Harmony("PaperBoxLegacyMod");
            try { harmony.PatchAll(typeof(ModBehaviour).Assembly); }
            catch { OnDisable(); throw; }
        }

        private void OnDisable()
        {
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
        }

        internal static bool IsPaperBox(int buffId) => buffId == 1202 || buffId == 1204;

        [HarmonyPatch(typeof(ItemStatsSystem.OnShootAttackTrigger), "OnShootAttack")]
        private static class ProtectMelee
        {
            private static bool Prefix(ItemStatsSystem.OnShootAttackTrigger __instance, DuckovItemAgent agent)
            {
                // Both prefabs subscribe to shooting and melee. Do not suppress
                // shots, environmental damage, or unrelated on-attack effects.
                if (!(agent is ItemAgent_MeleeWeapon) || __instance == null) return true;
                var buff = __instance.GetComponentInParent<Buff>();
                return buff == null || !IsPaperBox(buff.ID);
            }
        }
    }
}
