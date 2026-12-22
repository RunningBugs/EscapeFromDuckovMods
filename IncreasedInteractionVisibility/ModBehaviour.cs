using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace IncreasedInteractionVisibility
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private const string HarmonyId = "com.duckov.increasedinteractionvisibility";
        private static ModBehaviour instance;
        private Harmony harmony;
        private readonly Dictionary<Material, Material> replacements = new Dictionary<Material, Material>();
        private readonly Dictionary<Material, Material> originals = new Dictionary<Material, Material>();
        private readonly HashSet<Renderer> modified = new HashSet<Renderer>();
        private readonly HashSet<InteractablePickup> forced = new HashSet<InteractablePickup>();

        private void OnEnable()
        {
            if (harmony != null) return;
            instance = this;
            harmony = new Harmony(HarmonyId);
            try
            {
                harmony.PatchAll(typeof(ModBehaviour).Assembly);
                foreach (var pickup in FindObjectsOfType<InteractablePickup>()) ShowPickup(pickup);
                foreach (var marker in FindObjectsOfType<InteractMarker>()) Process(marker);
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded += AfterUnload;
            }
            catch
            {
                OnDisable();
                throw;
            }
        }

        private void AfterUnload(UnityEngine.SceneManagement.Scene _)
        {
            modified.RemoveWhere(r => r == null);
            forced.RemoveWhere(p => p == null);
        }

        private void OnDisable()
        {
            if (instance == this) instance = null;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= AfterUnload;
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
            foreach (var pickup in forced)
                if (pickup != null && pickup.MarkerActive) pickup.MarkerActive = false;
            forced.Clear();

            foreach (var renderer in modified)
            {
                if (renderer == null) continue;
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !originals.TryGetValue(materials[i], out var original)) continue;
                    materials[i] = original;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
            modified.Clear();
            foreach (var copy in replacements.Values)
                if (copy != null) Destroy(copy);
            originals.Clear();
            replacements.Clear();
        }

        private void ShowPickup(InteractablePickup pickup)
        {
            if (pickup == null || !pickup.isActiveAndEnabled || pickup.MarkerActive) return;
            if (pickup.ItemAgent == null || pickup.ItemAgent.Item == null) return;
            pickup.MarkerActive = true;
            forced.Add(pickup);
        }

        private void Process(InteractMarker marker)
        {
            if (marker == null) return;
            foreach (var renderer in marker.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || originals.ContainsKey(source)) continue;
                    if (!source.HasProperty("_Near") && !source.HasProperty("_Far")) continue;
                    if (!replacements.TryGetValue(source, out var copy) || copy == null)
                    {
                        // One private copy per source, with a non-zero fade interval.
                        copy = new Material(source) { hideFlags = HideFlags.DontSave };
                        if (copy.HasProperty("_Near")) copy.SetFloat("_Near", 29f);
                        if (copy.HasProperty("_Far")) copy.SetFloat("_Far", 30f);
                        if (copy.HasProperty("_ZTest")) copy.SetInt("_ZTest", (int)CompareFunction.Always);
                        copy.renderQueue = 4000 + Mathf.Clamp(source.renderQueue - 3000, 0, 16);
                        replacements[source] = copy;
                        originals[copy] = source;
                    }
                    materials[i] = copy;
                    changed = true;
                }
                if (changed)
                {
                    renderer.sharedMaterials = materials;
                    modified.Add(renderer);
                }
            }
        }

        [HarmonyPatch(typeof(InteractableBase), "Start")]
        private static class PickupPatch
        {
            private static void Postfix(InteractableBase __instance)
            {
                if (instance == null || !(__instance is InteractablePickup pickup)) return;
                try { instance.ShowPickup(pickup); }
                catch (System.Exception e) { Debug.LogWarning($"[IncreasedInteractionVisibility] Pickup: {e.Message}"); }
            }
        }

        [HarmonyPatch(typeof(InteractableBase), "ActiveMarker")]
        private static class MarkerPatch
        {
            private static void Postfix(InteractableBase __instance)
            {
                if (instance == null || __instance == null) return;
                try { instance.Process(__instance.markerObject); }
                catch (System.Exception e) { Debug.LogWarning($"[IncreasedInteractionVisibility] Marker: {e.Message}"); }
            }
        }
    }
}
