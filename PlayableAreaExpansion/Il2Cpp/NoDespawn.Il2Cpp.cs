// Game Pass: the Game Pass build has WorldDynamicObject.UpdateDestroyWhenOutOfChunk compiled into UpdateChunkPosition, its
// only caller (the interop lists no caller for it), so a patch on it never runs. UpdateChunkPosition ends with that code,
// which starts a 0.2 s countdown and despawns the object once the countdown has started on an earlier frame. Clearing the
// countdown before each call keeps it from ever finishing, as skipping the method does on Steam.
// Mono/NoDespawn.Mono.cs is the Steam way.
using HarmonyLib;

namespace PlayableAreaExpansion
{
    // Past the grid, an empty vehicle or prop would be despawned after 0.2 s.
    [HarmonyPatch(typeof(WorldDynamicObject), "UpdateChunkPosition")]
    internal static class NoDespawnPastTheGrid
    {
        private static void Prefix(WorldDynamicObject __instance)
        {
            if (PastTheGrid.Skip(__instance)) __instance.bTriggerPendDestroy = false;
        }
    }
}
