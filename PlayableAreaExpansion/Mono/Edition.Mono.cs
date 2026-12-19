// Steam build of the mod's edition-specific calls. Il2Cpp/Edition.Il2Cpp.cs has the same names for Game Pass.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PlayableAreaExpansion
{
    internal static class Edition
    {
        /// <summary>Runs <paramref name="handler"/> whenever the game assigns a player a character (GameInstance.onAssignedPlayerCharacter).</summary>
        internal static void OnAssignedPlayerCharacter(Action<PlayerCharacter> handler) => GameInstance.onAssignedPlayerCharacter += c => handler(c);

        /// <summary>A culling scene's baked chunk lists (its private field), or none.</summary>
        internal static IEnumerable<PhysicsCullingSceneChunkData> BakedChunks(PhysicsCullingScene pcs) => pcs.bakedChunks ?? Enumerable.Empty<PhysicsCullingSceneChunkData>();

        /// <summary>Takes <paramref name="drop"/>'s colliders out of a chunk's list; returns how many went.</summary>
        internal static int RemoveColliders(PhysicsCullingSceneChunkData chunk, HashSet<Collider> drop)
        {
            if (chunk?.bakedColliders == null) return 0;
            int before = chunk.bakedColliders.Length;
            chunk.bakedColliders = chunk.bakedColliders.Where(c => !drop.Contains(c)).ToArray();
            return before - chunk.bakedColliders.Length;
        }
    }
}
