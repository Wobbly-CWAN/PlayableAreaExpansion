using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlayableAreaExpansion
{
    // PhysicsCullingScene (server only) keeps baked per-chunk collider lists and switches each collider on only
    // while one of its chunks is loaded. Taking a collider out of the lists keeps it as it is everywhere, without
    // it ever being toggled (a re-enabled collider fires OnCollisionEnter again on whatever touches it).
    internal static class Culling
    {
        // Removes the colliders from the culling lists of the given scenes; returns how many entries went. The lists are
        // private fields, read as plain C# (the SDK makes them accessible); the callers catch a build without them.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Remove(IEnumerable<Collider> colliders, params Scene[] scenes)
        {
            var set = new HashSet<Collider>(colliders);
            int removed = 0;
            foreach (var scene in scenes)
            {
                if (!scene.IsValid()) continue;
                foreach (var r in scene.GetRootGameObjects())
                    foreach (var pcs in r.GetComponentsInChildren<PhysicsCullingScene>(true))
                        foreach (var chunk in Edition.BakedChunks(pcs))
                            removed += Edition.RemoveColliders(chunk, set);
            }
            return removed;
        }
    }
}
