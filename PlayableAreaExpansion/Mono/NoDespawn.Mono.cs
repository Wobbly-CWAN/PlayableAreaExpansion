// Steam: the out-of-chunk despawn is its own method. Il2Cpp/NoDespawn.Il2Cpp.cs is the Game Pass way.
using HarmonyLib;

namespace PlayableAreaExpansion
{
    // Past the grid, an empty vehicle or prop would be despawned after 0.2 s.
    [HarmonyPatch(typeof(WorldDynamicObject), "UpdateDestroyWhenOutOfChunk")]
    internal static class NoDespawnPastTheGrid
    {
        private static bool Prefix(WorldDynamicObject __instance) => !PastTheGrid.Skip(__instance);
    }
}
