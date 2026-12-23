using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossLiveMapMod
{
    // The game moves spawners (and many actors) to the persistent level
    // scene. Their physical Unity scene alone is not their map location.
    internal sealed class MapZone
    {
        internal readonly string Id;
        internal readonly Transform LocalRoot;
        internal readonly Transform SharedRoot;
        private readonly Transform levelRoot;
        private readonly int local;
        private readonly int shared;
        internal readonly bool Subdivided;

        internal MapZone(Scene active)
        {
            local = active.buildIndex;
            var core = MultiSceneCore.Instance;
            var main = MultiSceneCore.MainScene;
            if (core == null || !main.HasValue || !MultiSceneCore.ActiveSubScene.HasValue) return;
            shared = main.Value.buildIndex;
            Id = MultiSceneCore.ActiveSubSceneID;
            levelRoot = core.transform;
            LocalRoot = core.GetSetActiveWithSceneParent(local);
            if (shared != local) SharedRoot = core.GetSetActiveWithSceneParent(shared);
            Subdivided = core.SubScenes != null && core.SubScenes.Count > 1;
        }

        internal bool IncludesSpawner(int relatedScene) =>
            !Subdivided || relatedScene < 0 || relatedScene == local || relatedScene == shared;

        internal bool Includes(Transform actor)
        {
            if (!Subdivided) return true;
            var parent = actor.parent;
            if (parent != null)
            {
                // The fast path includes inactive enemies sleeping at range.
                if (parent == LocalRoot || parent == SharedRoot) return true;
                if (parent.parent == levelRoot) return false;
                if (LocalRoot != null && actor.IsChildOf(LocalRoot)) return true;
                if (SharedRoot != null && actor.IsChildOf(SharedRoot)) return true;
                if (levelRoot != null && actor.IsChildOf(levelRoot)) return false;
            }
            // Ungrouped actors added directly by a level or another mod.
            int physical = actor.gameObject.scene.buildIndex;
            return physical == local || physical == shared;
        }
    }
}
