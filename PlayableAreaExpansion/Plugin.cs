using System;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx;
using ModdingToolkit;
using UnityEngine.SceneManagement;

namespace PlayableAreaExpansion
{
    // Moves Wobbly Life's play-area border far out: a higher ceiling and walls out over the open sea.
    // Applies when the island loads; change the config and reload the world to apply new values.
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency("cwan.moddingtoolkit")]
    [TestedGameVersions("1.0.0.3", "1.1.0.0", "1.2.0.0")]
    public class Plugin : ToolkitMod
    {
        internal static ManualLogSource L;

        // Vanilla: the ceiling's underside is at y 495 and the walls' inner faces at ±1495.
        internal const float VanillaCeiling = 495f, VanillaWalls = 1495f;

        private ConfigEntry<bool> _enabled;
        private bool _patched;
        private ConfigEntry<float> _ceiling, _walls;

        private void Awake()
        {
            L = Log;
            _enabled = BindConfig("General", "Enabled", true,
                "Turn the mod on or off. Off leaves the island's border as in the vanilla game. Applies the next time the island loads.");
            _ceiling = BindConfig("Border", "CeilingHeight", 1500f,
                "Height of the ceiling in metres (world y of its underside). Vanilla: 495. Applies the next time the island loads.",
                new AcceptableValueRange<float>(VanillaCeiling, 5000f));
            _walls = BindConfig("Border", "WallDistance", 3000f,
                "Distance of the four walls from the island's centre in metres. Vanilla: 1495. Past the island's edge (1500) the mod also adds a seabed, gives the ships out there colliders, and stops vehicles freezing or vanishing. Applies the next time the island loads.",
                new AcceptableValueRange<float>(VanillaWalls, 12000f));
        }

        protected override void OnModLoaded()
        {
            // HarmonyX stops at the first patch whose target is missing. Moved walls without both patches would
            // freeze or despawn vehicles past the old edge, so after a game update that renames them, do nothing.
            var patched = Harmony?.GetPatchedMethods().Select(m => m.DeclaringType?.Name + "." + m.Name).ToList();
            _patched = patched != null && patched.Contains("WorldDynamicObject.OnCurrentChunkUnloaded") && patched.Contains("WorldDynamicObject.UpdateDestroyWhenOutOfChunk");
            if (!_patched) L.LogError("This game version changed code the mod needs; the border stays vanilla. Patched: " + (patched == null ? "none" : string.Join(", ", patched)));
        }

        protected override void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                // A new world (island, space, arcade, menu) starts from vanilla; only the island is changed.
                if (mode == LoadSceneMode.Single) PastTheGrid.Reset();
                if (!_enabled.Value || !_patched) return;

                if (scene.name == "WobblyIsland") Border.Apply(scene, _ceiling.Value, _walls.Value);
                else if (scene.name == "WobblyIsland_Docks" && PastTheGrid.Active) PastTheGrid.FitShips(scene);
            }
            catch (Exception e)
            {
                L.LogError($"Could not apply to scene '{scene.name}': {e}");
            }
        }
    }
}
