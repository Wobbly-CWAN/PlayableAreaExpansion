using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlayableAreaExpansion
{
    // The island is a 30 x 30 grid of 100 m chunks, ±1500 m. Past it, chunks never load, which the game handles
    // badly once the walls are farther out:
    // - an empty vehicle or prop is despawned after 0.2 s (WorldDynamicObject.UpdateDestroyWhenOutOfChunk)
    // - a driven vehicle is pinned in place by a "Physics Holder" (WorldDynamicObject.OnCurrentChunkUnloaded)
    // - there is no seabed: the sand you see at y -19 has no collider, so things fall to y -400
    // - the three ships out there are scenery with no colliders
    // The sea itself (WaterBounds, ±15000) already works out there: boats float and players swim.
    internal static class PastTheGrid
    {
        internal const float GridEdge = 1500f;
        private const float SeabedTop = -19f, SeabedThickness = 20f;   // UpperSandPlane, the visible sand, is at y -19

        internal static bool Active;
        private static WorldManager _world;
        private static GameObject _seabed;

        internal static void Reset()
        {
            Active = false;
            _world = null;
            _seabed = null;
        }

        // Called again each time the walls grow; the seabed is re-laid to the new reach. Fitting the ships again is
        // harmless: the colliders added the first time count as their own, so nothing more is added.
        internal static void Enable(Scene island, float reach)
        {
            if (_world == null)
            {
                _world = UnityEngine.Object.FindObjectOfType<WorldManager>();
                if (_world == null) { Plugin.L.LogWarning("No WorldManager on the island; vehicles past the edge will freeze or vanish."); }
            }
            Active = _world != null;
            LaySeabed(island, reach);
            // The Docks scene normally loads after the island; in case it was first, fit its ships now.
            var docks = SceneManager.GetSceneByName("WobblyIsland_Docks");
            if (Active && docks.IsValid() && docks.isLoaded) FitShips(docks);
        }

        // True for an object whose chunk is past the grid while the walls are out there.
        internal static bool Skip(WorldDynamicObject w)
        {
            if (!Active) return false;
            try { return !_world.IsChunkValid(w.GetCurrentChunkPosition()); }
            catch (Exception) { return false; }
        }

        // A ring of boxes from the grid's edge out to the walls, its top level with the visible sand.
        private static void LaySeabed(Scene island, float reach)
        {
            int layer = LayerMask.NameToLayer("Terrain");
            // It must stop ragdolls and vehicles; the game's own floor at y -400 is on Default.
            if (layer < 0 || Physics.GetIgnoreLayerCollision(layer, 9) || Physics.GetIgnoreLayerCollision(layer, 15)) layer = 0;
            if (_seabed != null) UnityEngine.Object.Destroy(_seabed);
            var go = _seabed = new GameObject("PlayableAreaExpansion_Seabed") { layer = layer };
            SceneManager.MoveGameObjectToScene(go, island);
            float y = SeabedTop - SeabedThickness / 2f, width = reach - GridEdge, mid = (reach + GridEdge) / 2f;
            void Box(Vector3 center, Vector3 size) { var b = go.AddComponent<BoxCollider>(); b.center = center; b.size = size; }
            Box(new Vector3(0f, y, mid), new Vector3(2f * reach, SeabedThickness, width));
            Box(new Vector3(0f, y, -mid), new Vector3(2f * reach, SeabedThickness, width));
            Box(new Vector3(mid, y, 0f), new Vector3(width, SeabedThickness, 2f * GridEdge));
            Box(new Vector3(-mid, y, 0f), new Vector3(width, SeabedThickness, 2f * GridEdge));
            Plugin.L.LogInfo($"Seabed laid past the island's edge at y {SeabedTop}, out to ±{reach:F0} (layer {LayerMask.LayerToName(layer)}).");
        }

        // The ships past the edge (Vehicle_ContainerShip_01, _04 and Vehicle_TankerShip_03 in the Docks scene).
        // In 1.0 to 1.2 they are MeshRenderer + LODGroup only. Their meshes aren't readable, so a MeshCollider can't be
        // built from them, but the same scene has collision-ready twins (the HLODCombine copies' MeshColliders) with
        // the same mesh names and sizes. Fallback: a box around the mesh.
        // In 0.9.6.5 (not supported) each has a MeshCollider of its own, which physics culling switches off; those
        // are taken out of the culling lists, and a switched-off one gets a copy that is on.
        internal static void FitShips(Scene docks)
        {
            var roots = docks.GetRootGameObjects();
            var cooked = new Dictionary<string, Mesh>();
            foreach (var r in roots)
                foreach (var mc in r.GetComponentsInChildren<MeshCollider>(true))
                    if (mc.sharedMesh != null && !cooked.ContainsKey(mc.sharedMesh.name)) cooked[mc.sharedMesh.name] = mc.sharedMesh;

            var ships = new List<Transform>();
            foreach (var r in roots)
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Vehicle_") && t.name.Contains("Ship") && Past(t.position) && !ships.Any(s => t.IsChildOf(s)))
                        ships.Add(t);

            Plugin.L.LogInfo($"Docks: {ships.Count} ship(s) past the island's edge.");
            foreach (var ship in ships)
            {
                var own = ship.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger).ToArray();
                if (own.Length > 0)
                {
                    int listed = Culling.Remove(own, Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray());
                    int copied = 0;
                    foreach (var c in own)
                        if (!c.enabled && c.gameObject.activeInHierarchy) { SwitchedOnCopy(c); copied++; }
                    int solid = ship.GetComponentsInChildren<Collider>(true).Count(c => c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy);
                    Plugin.L.LogInfo($"Ship '{ship.name}' at ({ship.position.x:F0}, {ship.position.z:F0}) has {own.Length} collider(s) of its own: "
                        + $"{copied} switched off and copied, {listed} physics-culling entries removed, {solid} solid now.");
                    if (solid > 0) continue;
                }
                var lod = ship.GetComponentInChildren<LODGroup>(true);
                var lods = lod != null ? lod.GetLODs() : null;
                var renderers = lods != null && lods.Length > 0 ? lods[0].renderers : ship.GetComponentsInChildren<Renderer>(true);
                int twins = 0, boxes = 0;
                foreach (var r in renderers)
                {
                    var mf = r ? r.GetComponent<MeshFilter>() : null;
                    if (mf == null || mf.sharedMesh == null) continue;
                    var m = mf.sharedMesh;
                    if (cooked.TryGetValue(m.name, out var twin) && (twin == m || (twin.bounds.size - m.bounds.size).magnitude < 0.01f * m.bounds.size.magnitude + 0.01f)) { mf.gameObject.AddComponent<MeshCollider>().sharedMesh = twin; twins++; }
                    else if (m.isReadable) { mf.gameObject.AddComponent<MeshCollider>().sharedMesh = m; twins++; }
                    else { var b = mf.gameObject.AddComponent<BoxCollider>(); b.center = m.bounds.center; b.size = m.bounds.size; boxes++; }
                }
                Plugin.L.LogInfo($"Ship '{ship.name}' at ({ship.position.x:F0}, {ship.position.z:F0}): {twins} mesh colliders, {boxes} boxes.");
            }
        }

        private static void SwitchedOnCopy(Collider c)
        {
            switch (c)
            {
                case MeshCollider mc when mc.sharedMesh != null:
                    var m = mc.gameObject.AddComponent<MeshCollider>(); m.sharedMesh = mc.sharedMesh; m.convex = mc.convex; m.sharedMaterial = mc.sharedMaterial;
                    break;
                case BoxCollider bc:
                    var b = bc.gameObject.AddComponent<BoxCollider>(); b.center = bc.center; b.size = bc.size; b.sharedMaterial = bc.sharedMaterial;
                    break;
                default:
                    c.enabled = true;
                    break;
            }
        }

        private static bool Past(Vector3 p) => Mathf.Abs(p.x) > GridEdge || Mathf.Abs(p.z) > GridEdge;
    }

    // Past the grid, a driven vehicle would be pinned in place (it waits for a chunk that never loads).
    [HarmonyPatch(typeof(WorldDynamicObject), "OnCurrentChunkUnloaded")]
    internal static class NoPinPastTheGrid
    {
        private static bool Prefix(WorldDynamicObject __instance) => !PastTheGrid.Skip(__instance);
    }

    // Past the grid, an empty vehicle or prop would be despawned after 0.2 s.
    [HarmonyPatch(typeof(WorldDynamicObject), "UpdateDestroyWhenOutOfChunk")]
    internal static class NoDespawnPastTheGrid
    {
        private static bool Prefix(WorldDynamicObject __instance) => !PastTheGrid.Skip(__instance);
    }
}
