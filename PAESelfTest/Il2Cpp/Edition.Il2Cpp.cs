// Game Pass build of the self-test's edition-specific parts. Mono/Edition.Mono.cs has the same names for Steam.
// The Game Pass build has WorldDynamicObject.UpdateDestroyWhenOutOfChunk compiled into UpdateChunkPosition (no native call to
// it), so the mod patches UpdateChunkPosition there. OnPreDestroy is still a real call (its CallerCount(0) is wrong), but
// the control check looks for the vehicle being gone instead.
using UnityEngine;

namespace PAESelfTest
{
    internal static class Edition
    {
        /// <summary>The game methods the mod patches on this edition.</summary>
        internal static readonly string[] PatchedByMod = { "WorldDynamicObject.OnCurrentChunkUnloaded", "WorldDynamicObject.UpdateChunkPosition" };

        /// <summary>Whether the tracked vehicle is gone (on Game Pass the despawn itself can't be watched).</summary>
        internal static bool Despawned(PlayerVehicle veh) => Watch.Despawned || !veh;

        internal const string DespawnNote = " (Game Pass: judged by the vehicle being gone; OnPreDestroy is inlined there)";
    }
}
