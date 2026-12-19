// Game Pass build of the mod's edition-specific calls (IL2CPP: game delegates are IL2CPP delegates, game arrays are
// Il2CppReferenceArray). Mono/Edition.Mono.cs has the same names for Steam.
using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace PlayableAreaExpansion
{
    internal static class Edition
    {
        /// <summary>Runs <paramref name="handler"/> whenever the game assigns a player a character (GameInstance.onAssignedPlayerCharacter).</summary>
        internal static void OnAssignedPlayerCharacter(Action<PlayerCharacter> handler) =>
            GameInstance.add_onAssignedPlayerCharacter(DelegateSupport.ConvertDelegate<GameInstance.OnAssignedPlayerCharacter>(handler));

        /// <summary>A culling scene's baked chunk lists (its private field), or none.</summary>
        internal static IEnumerable<PhysicsCullingSceneChunkData> BakedChunks(PhysicsCullingScene pcs) =>
            (IEnumerable<PhysicsCullingSceneChunkData>)pcs.bakedChunks ?? Enumerable.Empty<PhysicsCullingSceneChunkData>();

        /// <summary>Takes <paramref name="drop"/>'s colliders out of a chunk's list; returns how many went.</summary>
        internal static int RemoveColliders(PhysicsCullingSceneChunkData chunk, HashSet<Collider> drop)
        {
            var list = chunk?.bakedColliders;
            if (list == null) return 0;
            var keep = list.Where(c => !drop.Contains(c)).ToArray();
            int removed = list.Length - keep.Length;
            if (removed > 0) chunk.bakedColliders = new Il2CppReferenceArray<Collider>(keep);
            return removed;
        }
    }
}
