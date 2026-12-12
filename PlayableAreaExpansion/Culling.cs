using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlayableAreaExpansion
{
    // PhysicsCullingScene (server only) keeps baked per-chunk collider lists and switches each collider on only
    // while one of its chunks is loaded. Taking a collider out of the lists keeps it as it is everywhere, without
    // it ever being toggled (a re-enabled collider fires OnCollisionEnter again on whatever touches it).
    internal static class Culling
    {
        // A private field. The game's Mono runtime checks access when it compiles a method, even against the
        // publicized references, so it's read through reflection.
        private static readonly AccessTools.FieldRef<PhysicsCullingScene, PhysicsCullingSceneChunkData[]> BakedChunks =
            AccessTools.FieldRefAccess<PhysicsCullingScene, PhysicsCullingSceneChunkData[]>("bakedChunks");

        // Removes the colliders from the culling lists of the given scenes; returns how many entries went.
        internal static int Remove(IEnumerable<Collider> colliders, params Scene[] scenes)
        {
            var set = new HashSet<Collider>(colliders);
            int removed = 0;
            foreach (var scene in scenes)
            {
                if (!scene.IsValid()) continue;
                foreach (var r in scene.GetRootGameObjects())
                    foreach (var pcs in r.GetComponentsInChildren<PhysicsCullingScene>(true))
                        foreach (var chunk in BakedChunks(pcs) ?? new PhysicsCullingSceneChunkData[0])
                        {
                            if (chunk?.bakedColliders == null) continue;
                            int before = chunk.bakedColliders.Length;
                            chunk.bakedColliders = chunk.bakedColliders.Where(c => !set.Contains(c)).ToArray();
                            removed += before - chunk.bakedColliders.Length;
                        }
            }
            return removed;
        }
    }
}
