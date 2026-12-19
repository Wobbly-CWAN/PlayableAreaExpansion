// Steam build of the self-test's edition-specific parts. Il2Cpp/Edition.Il2Cpp.cs has the same names for Game Pass.
using HarmonyLib;
using UnityEngine;

namespace PAESelfTest
{
    internal static class Edition
    {
        /// <summary>The game methods the mod patches on this edition.</summary>
        internal static readonly string[] PatchedByMod = { "WorldDynamicObject.OnCurrentChunkUnloaded", "WorldDynamicObject.UpdateDestroyWhenOutOfChunk" };

        /// <summary>Whether the game's out-of-chunk despawn removed the tracked vehicle.</summary>
        internal static bool Despawned(PlayerVehicle veh) => Watch.Despawned;

        internal const string DespawnNote = "";
    }

    // Logs the out-of-chunk despawn of the tracked vehicle.
    [HarmonyPatch(typeof(WorldDynamicObject), "OnPreDestroy")]
    internal static class DestroyWatch
    {
        private static void Prefix(WorldDynamicObject __instance)
        {
            var tracked = Watch.Tracked;
            if (tracked != null && (__instance.gameObject == tracked || __instance.transform.IsChildOf(tracked.transform)))
            {
                Watch.Despawned = true;
                SelfTest.TestLog.LogWarning($"[selftest] out-of-chunk despawn of '{tracked.name}' at {tracked.transform.position}, chunk {__instance.GetCurrentChunkPosition()}");
            }
        }
    }
}
