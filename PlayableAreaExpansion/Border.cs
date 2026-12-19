using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlayableAreaExpansion
{
    // The island's border is the scene object WorldBounds: six solid BoxColliders (Left, Right, Forward, Back,
    // Top, Bottom) on layer 2 around the island, plus Mesh, the striped force field drawn on their inner faces.
    // A plane that hits one hard explodes (PlayerPlaneMovement.OnCollisionEnter); that rule stays, only the
    // boxes move.
    internal static class Border
    {
        private static readonly string[] Walls = { "Left", "Right", "Back", "Forward" };

        private static GameObject _root;
        private static Dictionary<string, BoxCollider> _box;
        private static bool _unculled;

        internal static void Reset()
        {
            _root = null;
            _box = null;
            _unculled = false;
        }

        // Finds the border when the island loads, and takes it out of physics culling. That has to happen from
        // sceneLoaded, before this world's settings are known, so it happens in every world: the border stays where
        // it is and is simply solid everywhere, which changes nothing anyone can reach.
        internal static void Prepare(Scene scene)
        {
            Reset();
            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "WorldBounds");
            if (root == null) { Plugin.L.LogWarning("No WorldBounds in the island scene; the border can't be moved."); return; }

            var box = new Dictionary<string, BoxCollider>();
            foreach (var name in Walls.Concat(new[] { "Top", "Bottom" }))
            {
                var t = root.transform.Find(name);
                var b = t ? t.GetComponent<BoxCollider>() : null;
                if (b == null) { Plugin.L.LogWarning($"WorldBounds/{name} not found; the border can't be moved."); return; }
                if (b.transform.rotation != Quaternion.identity) { Plugin.L.LogWarning($"WorldBounds/{name} is rotated; the border can't be moved."); return; }
                box[name] = b;
            }
            _root = root;
            _box = box;
            // Without this, moved walls would be switched off whenever the old edge's chunks aren't loaded. Inside the
            // vanilla walls some chunk is always loaded, so a raised ceiling alone still works if it fails.
            _unculled = Unculled(scene, box.Values);
        }

        internal static float Ceiling => _box != null ? WMin(_box["Top"], 1) : Plugin.VanillaCeiling;
        internal static float WallDistance => _box != null ? WMin(_box["Right"], 0) : Plugin.VanillaWalls;

        // Moves the border out to the given ceiling and walls. It only grows: a value at or inside the current border
        // is left for the next load, so nobody is left outside a wall that moved in.
        internal static void Grow(Scene scene, float ceiling, float walls)
        {
            if (_box == null) return;
            var box = _box;
            bool raise = ceiling > Ceiling + 0.5f, push = walls > WallDistance + 0.5f;
            if (push && !_unculled)
            {
                Plugin.L.LogError("Could not take the border out of physics culling; the walls stay where they are.");
                push = false;
            }
            if (!raise && !push) return;

            if (raise)
            {
                var top = box["Top"];
                top.transform.position += Vector3.up * (ceiling - WMin(top, 1));
                foreach (var name in Walls) SetWorld(box[name], 1, WMin(box[name], 1), ceiling + 50f);
            }
            if (push)
            {
                float reach = walls + 100f;
                Move(box["Left"], 0, -walls - WMax(box["Left"], 0)); SetWorld(box["Left"], 2, -reach, reach);
                Move(box["Right"], 0, walls - WMin(box["Right"], 0)); SetWorld(box["Right"], 2, -reach, reach);
                Move(box["Back"], 2, -walls - WMax(box["Back"], 2)); SetWorld(box["Back"], 0, -reach, reach);
                Move(box["Forward"], 2, walls - WMin(box["Forward"], 2)); SetWorld(box["Forward"], 0, -reach, reach);
                foreach (var name in new[] { "Top", "Bottom" }) { SetWorld(box[name], 0, -reach, reach); SetWorld(box[name], 2, -reach, reach); }
            }
            FitMesh(_root, box);
            Physics.SyncTransforms();
            Plugin.L.LogInfo($"Border moved: ceiling at y {WMin(box["Top"], 1):F0}, walls at ±{WMin(box["Right"], 0):F0} (x) and ±{WMin(box["Forward"], 2):F0} (z).");

            // Past the chunk grid (±1500) the island has no ground, and the game freezes or despawns vehicles.
            if (push && walls > PastTheGrid.GridEdge) PastTheGrid.Enable(scene, walls + 100f);
        }

        // Each wall is in 82 physics-culling lists, the ceiling and floor in every one. Out of the lists and switched
        // on, the border is solid everywhere. This runs from sceneLoaded: after the culling's Awake, before its Start
        // sweeps the unloaded chunks.
        private static bool Unculled(Scene scene, ICollection<BoxCollider> border)
        {
            try
            {
                int removed = Culling.Remove(border.Cast<Collider>(), scene);
                foreach (var b in border) b.enabled = true;
                Plugin.L.LogInfo($"Border taken out of physics culling ({removed} chunk entries).");
                return true;
            }
            catch (Exception e)
            {
                Plugin.L.LogError("Physics culling: " + e);
                return false;
            }
        }

        // World extent of an unrotated box from its transform, center and size. Not Collider.bounds: that is
        // empty while physics culling has the collider switched off.
        private static float WMin(BoxCollider b, int axis) => b.transform.position[axis] + (b.center[axis] - b.size[axis] / 2f) * b.transform.lossyScale[axis];
        private static float WMax(BoxCollider b, int axis) => b.transform.position[axis] + (b.center[axis] + b.size[axis] / 2f) * b.transform.lossyScale[axis];

        private static void Move(BoxCollider b, int axis, float delta)
        {
            var p = b.transform.position; p[axis] += delta; b.transform.position = p;
        }

        // Sets a box's world extent on one axis.
        private static void SetWorld(BoxCollider b, int axis, float min, float max)
        {
            float scale = b.transform.lossyScale[axis];
            var size = b.size; var center = b.center;
            size[axis] = (max - min) / scale;
            center[axis] = ((max + min) / 2f - b.transform.position[axis]) / scale;
            b.size = size; b.center = center;
        }

        // Refits the force field (WorldBounds/Mesh) to the walls' inner faces and the ceiling's underside, keeping
        // its floor. Assumes the root sits at the origin, unrotated and unscaled, as on the island.
        private static void FitMesh(GameObject root, Dictionary<string, BoxCollider> box)
        {
            var t = root.transform.Find("Mesh");
            var mf = t ? t.GetComponent<MeshFilter>() : null;
            var mr = t ? t.GetComponent<MeshRenderer>() : null;
            if (mf == null || mf.sharedMesh == null || mr == null) { Plugin.L.LogWarning("WorldBounds/Mesh not found; the force field stays where it was."); return; }
            if (mr.isPartOfStaticBatch)
            {
                t = Unbatched(root, t, mf, mr);
                if (t == null) return;
                mf = t.GetComponent<MeshFilter>();
            }
            var lb = mf.sharedMesh.bounds;
            float minY = t.localPosition.y + (lb.center.y - lb.extents.y) * t.localScale.y;
            float dx = WMin(box["Right"], 0), dz = WMin(box["Forward"], 2), maxY = WMin(box["Top"], 1);
            var scale = new Vector3(dx / lb.extents.x, (maxY - minY) / (2f * lb.extents.y), dz / lb.extents.z);
            t.localScale = scale;
            t.localPosition = new Vector3(-lb.center.x * scale.x, (maxY + minY) / 2f - lb.center.y * scale.y, -lb.center.z * scale.z);
        }

        private const string CopyName = "PlayableAreaExpansion_ForceField";

        // A static batch draws its renderers from a combined mesh and ignores their transforms. Game Pass batches the
        // force field, but its MeshFilter still holds the original box ('WorldBounds', 24 vertices), so a renderer
        // outside the batch can draw it: the copy made here is the one refitted, and the batched one is switched off.
        // 0.9.6.5's filter holds the combined mesh itself, with no original left, so there it can't be redrawn.
        private static Transform Unbatched(GameObject root, Transform orig, MeshFilter mf, MeshRenderer mr)
        {
            var made = root.transform.Find(CopyName);
            if (made != null) return made;
            var mesh = mf.sharedMesh;
            if (mesh.name.StartsWith("Combined Mesh", StringComparison.Ordinal))
            {
                Plugin.L.LogWarning("The force field is baked into a static batch on this game build and can't be moved; it stays drawn at the old border.");
                return null;
            }
            var go = new GameObject(CopyName) { layer = orig.gameObject.layer };
            var t = go.transform;
            t.SetParent(root.transform, false);
            t.localPosition = orig.localPosition; t.localRotation = orig.localRotation; t.localScale = orig.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mr.sharedMaterials;
            r.shadowCastingMode = mr.shadowCastingMode;
            r.receiveShadows = mr.receiveShadows;
            r.lightProbeUsage = mr.lightProbeUsage;
            r.reflectionProbeUsage = mr.reflectionProbeUsage;
            r.sortingLayerID = mr.sortingLayerID;
            r.sortingOrder = mr.sortingOrder;
            r.renderingLayerMask = mr.renderingLayerMask;
            mr.enabled = false;
            Plugin.L.LogInfo($"The force field is in a static batch; drawing a copy of its mesh '{mesh.name}' ({mesh.vertexCount} vertices) instead.");
            return t;
        }
    }
}
