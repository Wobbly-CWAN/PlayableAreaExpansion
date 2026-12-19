// PAESelfTest: in-game check of Playable Area Expansion on the testing kit (ModdingToolkit.Testing), for both editions.
// From the main menu it loads a save slot by itself (solo, offline; on Game Pass after the Xbox sign-in), checks the mod's
// changes with physics queries and a teleported player and vehicle, logs one PASS/FAIL line per check, then quits.
// Run it with ModdingToolkit/tools/selftest/run. Never released.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PAESelfTest
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency(ModdingToolkitPlugin.PluginGuid, MyPluginInfo.TOOLKIT_MIN)]
    [BepInDependency(PaeGuid)]
    public class SelfTest : SelfTestPlugin
    {
        private const string PaeGuid = "cwan.playableareaexpansion";
        internal static ManualLogSource TestLog => L;

        // The island settles 20 s before the checks, as before the kit.
        protected override float SettleSeconds => 20f;

        // The mod's own (managed) types, by name: it isn't referenced, so a build of the mod with other internals still loads.
        private static object Pae => PluginInstance(PaeGuid);
        private static Type PaeType(string name) => Pae?.GetType().Assembly.GetType(name);

        // Live checks in the world, then back to the main menu and into the same world: the path players take, with the
        // settings already saved, then the checks of the grown border.
        protected override IEnumerator WorldChecks()
        {
            yield return Guard("live checks", LiveChecks());
            Info("back to the main menu, then the same world again");
            var again = new Outcome();
            yield return ReloadWorld(again);
            if (!again.Ok) yield break;
            yield return Guard("checks", Checks());
        }

        private IEnumerator LiveChecks()
        {
            // 1.1.0: per-world settings on the This world page (toolkit 0.3.0), off until turned on.
            string rows; bool pageOk = false;
            try
            {
                var sf = typeof(ToolkitMod).Assembly.GetType("ModdingToolkit.SettingsFeature");
                if (sf == null) rows = "toolkit has no settings feature";
                else
                {
                    object mine = null;
                    foreach (var e in (IEnumerable)AccessTools.Method(sf, "ThisWorldEntries").Invoke(null, null))
                    {
                        var owner = AccessTools.Field(e.GetType(), "Owner").GetValue(e);
                        if (owner != null && ReferenceEquals(owner, Pae)) mine = e;
                    }
                    if (mine == null) rows = "no This world page registered";
                    else
                    {
                        var page = AccessTools.Method(sf, "BuildPage").Invoke(null, new[] { mine });
                        var parts = new System.Collections.Generic.List<string>();
                        foreach (var r in (IList)AccessTools.Field(page.GetType(), "Rows").GetValue(page))
                        {
                            var t = r.GetType();
                            var ws = AccessTools.Field(t, "World").GetValue(r);
                            string key = ws == null ? "" : AccessTools.Property(ws.GetType(), "Section").GetValue(ws, null) + "." + AccessTools.Property(ws.GetType(), "Key").GetValue(ws, null);
                            var values = AccessTools.Field(t, "Values").GetValue(r) as IList;
                            parts.Add($"{AccessTools.Field(t, "Kind").GetValue(r)} '{AccessTools.Field(t, "Label").GetValue(r)}' {key}{(values != null ? " [" + string.Join(",", values.Cast<object>()) + "]" : "")}");
                        }
                        rows = string.Join("; ", parts);
                        pageOk = parts.Count == 6 && parts[0].StartsWith("Note") && parts[5].StartsWith("Note")
                            && parts[1].StartsWith("Toggle") && parts[1].Contains("Ceiling.Raise")
                            && parts[2].StartsWith("Choice") && parts[2].Contains("Ceiling.Height") && parts[2].Contains("[1000,1500,2000,3000,5000]")
                            && parts[3].StartsWith("Toggle") && parts[3].Contains("Walls.PushOut")
                            && parts[4].StartsWith("Choice") && parts[4].Contains("Walls.Distance") && parts[4].Contains("[2000,3000,4000,6000,12000]");
                    }
                }
            }
            catch (Exception e) { rows = e.GetBaseException().ToString(); }
            Check("This world page: 2 notes, 2 checkboxes, 2 step lists on the right settings", pageOk, rows);

            // Off in a world until turned on; turning on grows the border at once; turning off waits for the next load.
            var mod = Pae;
            object F(string name) => AccessTools.Field(mod.GetType(), name).GetValue(mod);
            var world = F("_world");
            var borderType = PaeType("PlayableAreaExpansion.Border");
            float Ceil() => (float)AccessTools.Property(borderType, "Ceiling").GetValue(null, null);
            float Wall() => (float)AccessTools.Property(borderType, "WallDistance").GetValue(null, null);
            void Set(string name, bool v) { var ws = F(name); AccessTools.Property(ws.GetType(), "Value").SetValue(ws, v, null); }
            bool On(string name) { var ws = F(name); return (bool)AccessTools.Property(ws.GetType(), "Value").GetValue(ws, null); }
            float tw = Time.realtimeSinceStartup;
            while (!(bool)AccessTools.Property(world.GetType(), "IsLoaded").GetValue(world, null) && Time.realtimeSinceStartup - tw < 15f) yield return null;
            Check("this world's settings loaded", (bool)AccessTools.Property(world.GetType(), "IsLoaded").GetValue(world, null));
            Check("off in this world until turned on: border vanilla", !On("_raise") && !On("_push") && Mathf.Abs(Ceil() - 495f) < 1f && Mathf.Abs(Wall() - 1495f) < 1f, $"raise {On("_raise")}, push {On("_push")}, ceiling {Ceil():F0}, walls {Wall():F0}");
            Set("_raise", true);
            Set("_push", true);
            yield return null;
            Check("turning both on grows the border at once", Mathf.Abs(Ceil() - 1500f) < 1f && Mathf.Abs(Wall() - 3000f) < 1f, $"ceiling {Ceil():F0}, walls {Wall():F0}");
            Set("_push", false);
            Set("_raise", false);
            yield return null;
            Check("turning both off keeps the border until the next load", Mathf.Abs(Ceil() - 1500f) < 1f && Mathf.Abs(Wall() - 3000f) < 1f, $"ceiling {Ceil():F0}, walls {Wall():F0}");
            Set("_raise", true);
            Set("_push", true);
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator Checks()
        {
            // After a reload: this world's saved settings (both on, from LiveChecks) grow the border with no test writes.
            var bt = PaeType("PlayableAreaExpansion.Border");
            float c0 = (float)AccessTools.Property(bt, "Ceiling").GetValue(null, null), w0 = (float)AccessTools.Property(bt, "WallDistance").GetValue(null, null);
            Check("after a reload, the saved settings grow the border", Mathf.Abs(c0 - 1500f) < 1f && Mathf.Abs(w0 - 3000f) < 1f, $"ceiling {c0:F0}, walls {w0:F0}");


            var patched = Harmony.GetAllPatchedMethods().Where(m => Harmony.GetPatchInfo(m).Owners.Any(o => o.IndexOf("playableareaexpansion", StringComparison.OrdinalIgnoreCase) >= 0)).Select(m => m.DeclaringType.Name + "." + m.Name).ToList();
            var expected = Edition.PatchedByMod;
            Check("2 methods patched by the mod", patched.Count == 2 && expected.All(patched.Contains), string.Join(", ", patched) + " (expected " + string.Join(", ", expected) + ")");

            var island = SceneManager.GetSceneByName("WobblyIsland");
            var wb = island.GetRootGameObjects().FirstOrDefault(r => r.name == "WorldBounds");
            Check("WorldBounds exists", wb != null);
            if (wb == null) yield break;
            BoxCollider B(string n) => wb.transform.Find(n).GetComponent<BoxCollider>();

            Near("ceiling underside y", WMin(B("Top"), 1), 1500f);
            Near("Right wall inner face x", WMin(B("Right"), 0), 3000f);
            Near("Left wall inner face x", WMax(B("Left"), 0), -3000f);
            Near("Forward wall inner face z", WMin(B("Forward"), 2), 3000f);
            Near("Back wall inner face z", WMax(B("Back"), 2), -3000f);
            Near("walls reach up to y", WMax(B("Forward"), 1), 1550f);
            Near("walls reach down to y", WMin(B("Forward"), 1), -500f);
            foreach (var n in new[] { "Left", "Right", "Forward", "Back", "Top", "Bottom" }) Check($"{n} collider on (player in the middle)", B(n).enabled);
            var borderSet = new[] { "Left", "Right", "Forward", "Back", "Top", "Bottom" }.Select(n => (Collider)B(n)).ToList();
            int inLists = island.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PhysicsCullingScene>(true))
                .SelectMany(pcs => (IEnumerable<PhysicsCullingSceneChunkData>)pcs.bakedChunks ?? Enumerable.Empty<PhysicsCullingSceneChunkData>())
                .Sum(c => ((IEnumerable<Collider>)c?.bakedColliders)?.Count(x => borderSet.Contains(x)) ?? 0);
            Check("border out of the physics-culling lists", inLists == 0, $"{inLists} entries left");

            var baked = wb.transform.Find("Mesh").GetComponent<MeshRenderer>();
            var bmf = baked.GetComponent<MeshFilter>();
            L.LogInfo($"[selftest] original force field: staticBatch {baked.isPartOfStaticBatch}, enabled {baked.enabled}, mesh '{(bmf && bmf.sharedMesh ? bmf.sharedMesh.name : "none")}' readable {(bmf && bmf.sharedMesh ? bmf.sharedMesh.isReadable.ToString() : "-")}, "
                + $"subMeshStart {baked.subMeshStartIndex}, materials {baked.sharedMaterials.Length}");
            if (bmf && bmf.sharedMesh && !baked.isPartOfStaticBatch)
            {
                var fm = bmf.sharedMesh;
                L.LogInfo($"[selftest] force field mesh '{fm.name}': {fm.vertexCount} vertices, {fm.subMeshCount} submesh(es), readable {fm.isReadable}"
                    + (fm.isReadable ? ", uv: " + string.Join(" ", fm.uv.Take(24).Select(u => $"({u.x:F2},{u.y:F2})")) + ", verts: " + string.Join(" ", fm.vertices.Take(24).Select(V)) : ""));
            }
            var copyT = wb.transform.Find("PlayableAreaExpansion_ForceField");
            var mesh = copyT != null ? copyT.GetComponent<MeshRenderer>() : baked;
            int drawn = wb.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.enabled && r.gameObject.activeInHierarchy);
            Check("exactly one force field drawn", drawn == 1, $"{drawn} enabled renderers under WorldBounds{(copyT != null ? ", using the mod's copy" : "")}");
            var mft = mesh.transform; var mmf = mesh.GetComponent<MeshFilter>();
            L.LogInfo($"[selftest] force field: mesh '{(mmf && mmf.sharedMesh ? mmf.sharedMesh.name : "none")}' local bounds {(mmf && mmf.sharedMesh ? mmf.sharedMesh.bounds.ToString() : "-")}, "
                + $"staticBatch {mesh.isPartOfStaticBatch}, isStatic {mesh.gameObject.isStatic}, enabled {mesh.enabled}, localScale {V(mft.localScale)}, localPos {V(mft.localPosition)}, "
                + $"root pos {V(wb.transform.position)} scale {V(wb.transform.lossyScale)}, renderer bounds {mesh.bounds.min}..{mesh.bounds.max}");
            Near("force field reaches x", mesh.bounds.max.x, 3000f, 5f);
            Near("force field reaches y", mesh.bounds.max.y, 1500f, 5f);
            // As drawn: a camera that sees only the force field's layer looks at each edge from 20 m inside it. A renderer
            // in a static batch is drawn where it was baked, whatever its transform and bounds say.
            int atNew = Lit(new Vector3(0, 300, 2980), Vector3.forward, mesh.gameObject.layer);
            int atOld = Lit(new Vector3(0, 300, 1475), Vector3.forward, mesh.gameObject.layer);
            Check("force field drawn at the new wall", atNew > 0, $"{atNew} of 4096 pixels lit 20 m inside the new wall, {atOld} 20 m inside the old one");
            Check("no force field drawn at the old wall", atOld == 0, $"{atOld} of 4096 pixels lit");

            const int border = 1 << 2;
            Ray("ceiling, from below", new Vector3(0, 1400, 0), Vector3.up, 200, border, h => Mathf.Abs(h.point.y - 1500) < 1 && h.collider.name == "Top");
            Ray("Forward wall, from inside", new Vector3(0, 300, 1400), Vector3.forward, 1700, border, h => Mathf.Abs(h.point.z - 3000) < 1 && h.collider.name == "Forward");
            Ray("Back wall, from inside", new Vector3(0, 300, -1400), Vector3.back, 1700, border, h => Mathf.Abs(h.point.z + 3000) < 1 && h.collider.name == "Back");
            Ray("Right wall, from inside", new Vector3(1400, 300, 0), Vector3.right, 1700, border, h => Mathf.Abs(h.point.x - 3000) < 1 && h.collider.name == "Right");
            Ray("Left wall, from inside", new Vector3(-1400, 300, 0), Vector3.left, 1700, border, h => Mathf.Abs(h.point.x + 3000) < 1 && h.collider.name == "Left");
            Ray("Forward wall above the old ceiling", new Vector3(0, 1200, 2800), Vector3.forward, 300, border, h => Mathf.Abs(h.point.z - 3000) < 1);
            Ray("nothing solid at the old ceiling", new Vector3(100, 450, 100), Vector3.up, 1100, ~0, h => h.point.y > 1499);

            foreach (var p in new[] { new Vector2(0, 2000), new Vector2(2000, 0), new Vector2(-2500, -2500), new Vector2(1600, -100), new Vector2(-100, -1600), new Vector2(2950, 2950), new Vector2(-1501, 1400) })
                Ray($"seabed at ({p.x}, {p.y})", new Vector3(p.x, 50, p.y), Vector3.down, 200, ~0, h => Mathf.Abs(h.point.y + 19) < 0.5f && h.collider.gameObject.name == "PlayableAreaExpansion_Seabed");
            var seabed = island.GetRootGameObjects().FirstOrDefault(r => r.name == "PlayableAreaExpansion_Seabed");
            Check("seabed object in the island scene", seabed != null);
            if (seabed != null)
            {
                var boxes = seabed.GetComponents<BoxCollider>();
                bool inside = boxes.Any(b => b.bounds.min.x < 1499.9f && b.bounds.max.x > -1499.9f && b.bounds.min.z < 1499.9f && b.bounds.max.z > -1499.9f);
                Check("seabed stays outside the island's grid", boxes.Length == 4 && !inside, string.Join("; ", boxes.Select(b => $"{V(b.bounds.min)}..{V(b.bounds.max)}")));
            }

            var docks = SceneManager.GetSceneByName("WobblyIsland_Docks");
            foreach (var shipName in new[] { "Vehicle_ContainerShip_01", "Vehicle_ContainerShip_04", "Vehicle_TankerShip_03" })
            {
                var ship = docks.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .FirstOrDefault(t => t.name == shipName && (Mathf.Abs(t.position.x) > 1500 || Mathf.Abs(t.position.z) > 1500));
                if (ship == null) { Check($"ship {shipName} found", false); continue; }
                var c = ship.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).center;
                var cols = ship.GetComponentsInChildren<Collider>(true);
                L.LogInfo($"[selftest] ship {shipName} at {V(ship.position)} renderer centre {V(c)}, active {ship.gameObject.activeInHierarchy}, {cols.Length} collider(s): "
                    + string.Join("; ", cols.Take(8).Select(k => $"{k.GetType().Name} on '{k.name}' enabled {k.enabled} trigger {k.isTrigger} layer {k.gameObject.layer} active {k.gameObject.activeInHierarchy} bounds {k.bounds.min}..{k.bounds.max}")));
                Ray($"ship {shipName} is solid", new Vector3(c.x, 150, c.z), Vector3.down, 300, ~0, h => h.collider.transform.IsChildOf(ship));
            }

            // A player dropped past the grid must stay on the seabed or in the water, not fall to y -400. An empty
            // vehicle out there would be despawned in the vanilla game. It's parked on ContainerShip_01's deck: in
            // the water a land vehicle is destroyed anyway once it's 3 m under for 2 s. It's picked and moved
            // first: once the player leaves, the vehicles near the spawn unload with their chunks.
            var pc = UnityEngine.Object.FindObjectsOfType<PlayerCharacter>().FirstOrDefault();
            Check("player found", pc != null);
            if (pc == null) yield break;
            var start = pc.GetPlayerPosition();
            var all = UnityEngine.Object.FindObjectsOfType<PlayerVehicle>();
            L.LogInfo($"[selftest] vehicles: " + string.Join("; ", all.Take(12).Select(v => $"{v.name} rb {(v.GetComponent<Rigidbody>() ? (v.GetComponent<Rigidbody>().isKinematic ? "kinematic" : "dynamic") : "none")} {Vector3.Distance(v.transform.position, start):F0} m")));
            var veh = all
                .Where(v => v.GetComponent<Rigidbody>() != null && !v.name.Contains("Train") && Vector3.Distance(v.transform.position, start) > 3)
                .OrderByDescending(v => v.name.Contains("Boat")).FirstOrDefault();
            Check("vehicle found", veh != null);
            // Set down just above the deck where it is, so it doesn't bounce off into the sea.
            var spot = new Vector3(2239, 47, -1745);
            float deck = Physics.Raycast(new Vector3(2239, 100, -1745), Vector3.down, out var deckHit, 200, ~0, QueryTriggerInteraction.Ignore) ? deckHit.point.y : 15f;
            spot.y = deck + 1.5f;
            L.LogInfo($"[selftest] ship deck at y {deck:F1}{(deckHit.collider ? $" ('{deckHit.collider.name}')" : "")}");
            Watch.Tracked = veh ? veh.gameObject : null;
            if (veh != null)
            {
                var rb = veh.GetComponent<Rigidbody>();
                L.LogInfo($"[selftest] moving '{veh.name}' from {V(veh.transform.position)} to {V(spot)}");
                rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                rb.position = spot; veh.transform.position = spot;
            }
            var drop = new Vector3(300, 40, 2200);
            pc.SetPlayerPositionAndRotation(drop, Quaternion.identity, true);   // the game's own teleport call (resets the ragdoll's velocity)
            L.LogInfo($"[selftest] player moved to {V(drop)}");
            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                L.LogInfo($"[selftest] player at {V(pc.GetPlayerPosition())}{(veh ? $", '{veh.name}' at {V(veh.transform.position)}" : veh is null ? "" : ", vehicle destroyed")}");
            }
            var pp = pc.GetPlayerPosition();
            Check("player past the grid didn't fall through the world", pp.y > -25 && pp.y < 15 && Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(drop.x, drop.z)) < 150, V(pp));
            foreach (var n in new[] { "Left", "Right", "Forward", "Back", "Top", "Bottom" }) Check($"{n} collider on (player past the grid)", B(n).enabled);
            if (veh is null) yield break;
            for (int i = 0; i < 6; i++) { yield return new WaitForSecondsRealtime(1f); L.LogInfo($"[selftest] {(veh ? $"'{veh.name}' at {V(veh.transform.position)}" : "vehicle destroyed")}"); }
            Check("empty vehicle past the grid still there", veh != null && veh.gameObject.activeInHierarchy, veh ? V(veh.transform.position) : "destroyed");
            if (veh) Check("empty vehicle past the grid is on the ship's deck", veh.transform.position.y > deck - 3f, V(veh.transform.position));
            if (veh) Check("empty vehicle stayed past the grid", Vector2.Distance(new Vector2(veh.transform.position.x, veh.transform.position.z), new Vector2(spot.x, spot.z)) < 150, V(veh.transform.position));

            // Control: with the mod's past-the-grid switch off, the game's own despawn must remove the same vehicle,
            // or the checks above prove nothing.
            if (!veh) yield break;
            var active = AccessTools.Field(PaeType("PlayableAreaExpansion.PastTheGrid"), "Active");
            Check("control: found the mod's past-the-grid switch", active != null);
            if (active == null) yield break;
            Watch.Despawned = false;
            active.SetValue(null, false);
            L.LogInfo("[selftest] control: past-the-grid switch off");
            for (int i = 0; i < 15 && veh; i++) yield return new WaitForSecondsRealtime(1f);
            Check("control: the game despawns the vehicle once the switch is off", Edition.Despawned(veh), (veh ? $"still at {V(veh.transform.position)}" : "despawned") + Edition.DespawnNote);
            active.SetValue(null, true);
        }

        private static void Near(string what, float actual, float expected, float tolerance = 0.5f) =>
            Check(what, Mathf.Abs(actual - expected) <= tolerance, $"{actual:F1} (expected {expected:F1})");

        private static void Ray(string what, Vector3 from, Vector3 dir, float dist, int mask, Func<RaycastHit, bool> ok)
        {
            if (Physics.Raycast(from, dir, out var hit, dist, mask, QueryTriggerInteraction.Ignore))
                Check(what, ok(hit), $"hit '{Path(hit.collider.transform)}' layer {hit.collider.gameObject.layer} at {V(hit.point)}");
            else
                Check(what, false, "no hit");
        }

        // Renders one 64x64 frame of a single layer, 40 m deep, onto black; returns how many pixels aren't black.
        private static int Lit(Vector3 from, Vector3 dir, int layer)
        {
            var go = new GameObject("PAESelfTest_Probe");
            var rt = new RenderTexture(64, 64, 24);
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            try
            {
                go.transform.position = from;
                go.transform.rotation = Quaternion.LookRotation(dir);
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.cullingMask = 1 << layer;
                cam.nearClipPlane = 0.3f; cam.farClipPlane = 40f; cam.fieldOfView = 60f;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                tex.Apply();
                var px = tex.GetPixels32();
                int lit = 0;
                for (int i = 0; i < px.Length; i++) if (px[i].r > 4 || px[i].g > 4 || px[i].b > 4) lit++;
                return lit;
            }
            finally
            {
                RenderTexture.active = prev;
                UnityEngine.Object.Destroy(go);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
            }
        }

        private static float WMin(BoxCollider b, int axis) => b.transform.position[axis] + (b.center[axis] - b.size[axis] / 2f) * b.transform.lossyScale[axis];
        private static float WMax(BoxCollider b, int axis) => b.transform.position[axis] + (b.center[axis] + b.size[axis] / 2f) * b.transform.lossyScale[axis];
        private static string V(Vector3 v) => $"({v.x:F1}, {v.y:F1}, {v.z:F1})";
        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }

    // What removes the tracked vehicle: the out-of-chunk despawn (DestroyWatch, Steam only: Mono/Edition.Mono.cs), and these
    // two (a direct destroy: water, crash).
    internal static class Watch
    {
        internal static GameObject Tracked;
        internal static bool Despawned;
    }

    [HarmonyPatch(typeof(VanishComponent), nameof(VanishComponent.VanishAndDestroy), new[] { typeof(GameObject) })]
    internal static class VanishWatch
    {
        private static void Prefix(GameObject gameObject)
        {
            if (Watch.Tracked != null && gameObject == Watch.Tracked)
                SelfTest.TestLog.LogWarning($"[selftest] VanishAndDestroy on '{gameObject.name}' at {gameObject.transform.position} (the deep-water rule, among others)");
        }
    }

    [HarmonyPatch(typeof(PlayerVehicle), nameof(PlayerVehicle.DestroyGameObject))]
    internal static class VehicleDestroyWatch
    {
        private static void Prefix(PlayerVehicle __instance)
        {
            if (Watch.Tracked != null && __instance.gameObject == Watch.Tracked)
                SelfTest.TestLog.LogWarning($"[selftest] DestroyGameObject on '{__instance.name}' at {__instance.transform.position}: {new System.Diagnostics.StackTrace(1, false).ToString().Replace(System.Environment.NewLine, " | ")}");
        }
    }
}
