using System.Collections.Generic;
using System.Linq;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.EditorTools
{
    public static partial class AssetBuilder
    {
        /// <summary>Where the meshes merged of a prefab's parts are kept (<see cref="MergeParts"/>): &lt;model&gt;@&lt;prefab part&gt;.asset.</summary>
        public const string MergedDir = ModelsDir + "/Merged";

        /// <summary>
        /// One mesh of many parts (2026-12-02, the user: "a door of 15 parts is a wrong asset"): every renderer of
        /// <paramref name="parts"/> turned into the space of <paramref name="space"/>, one submesh per material (the part's
        /// own submeshes keep theirs), in the order the materials first come. A renderer draws once per submesh in every pass,
        /// and every renderer costs the engine its culling, sorting and setup: a door's leaf with its kick plates, levers and
        /// hinges is one renderer of two materials instead of seven renderers. Parts shown in a mirror (a lever on the far face)
        /// keep their faces outwards. The parts of a model with baked maps (<see cref="ShapeLibrary"/>, <paramref name="mapped"/>)
        /// keep where they lie on its maps in the second UV set; every other part takes one point of a plain stretch of them
        /// (<paramref name="plainAt"/>, in the mapped model's own space) — the maps read flat there, as a part without maps does.
        /// Returns the mesh (saved under <see cref="MergedDir"/> by its name, registered with the library) and its materials.
        /// </summary>
        static (Mesh mesh, Material[] materials) MergeParts(Transform space, IReadOnlyList<MeshRenderer> parts, string name, string mapped = null, Vector3 plainAt = default)
        {
            var library = Shapes();
            var materials = new List<Material>();
            var tris = new List<List<int>>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var maps = new List<Vector2>();
            bool anyMaps = false;
            Vector2? plain = null;
            var pv = new List<Vector3>();
            var pn = new List<Vector3>();
            var pt = new List<Vector4>();
            var pu = new List<Vector2>();
            var pm = new List<Vector2>();
            var toSpace = space.worldToLocalMatrix;
            foreach (var r in parts)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var m = toSpace * r.transform.localToWorldMatrix;
                var normalM = m.inverse.transpose;
                bool flip = m.determinant < 0f;
                int start = vertices.Count;
                mesh.GetVertices(pv);
                mesh.GetNormals(pn);
                mesh.GetTangents(pt);
                mesh.GetUVs(0, pu);
                var (slice, channel) = library.Of(mesh);
                bool own = slice >= 0 && mapped != null && library.Models[slice] == mapped;
                if (own)
                {
                    mesh.GetUVs(channel, pm);
                    anyMaps = true;
                    if (r.name.StartsWith("Body")) plain ??= PlainPoint(mesh, pm, plainAt); // (the model's body: its plain face, not a plate's edge)
                }
                for (int i = 0; i < pv.Count; i++)
                {
                    vertices.Add(m.MultiplyPoint3x4(pv[i]));
                    normals.Add(i < pn.Count ? normalM.MultiplyVector(pn[i]).normalized : Vector3.up);
                    if (i < pt.Count)
                    {
                        var t = m.MultiplyVector(new Vector3(pt[i].x, pt[i].y, pt[i].z)).normalized;
                        tangents.Add(new Vector4(t.x, t.y, t.z, flip ? -pt[i].w : pt[i].w));
                    }
                    else tangents.Add(new Vector4(1f, 0f, 0f, 1f));
                    uv.Add(i < pu.Count ? pu[i] : Vector2.zero);
                    maps.Add(own && i < pm.Count ? pm[i] : new Vector2(float.NaN, float.NaN)); // (the plain point: filled in below)
                }
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                    int k = materials.IndexOf(mat);
                    if (k < 0)
                    {
                        materials.Add(mat);
                        tris.Add(new List<int>());
                        k = materials.Count - 1;
                    }
                    var idx = mesh.GetTriangles(s);
                    for (int i = 0; i < idx.Length; i += 3)
                    {
                        tris[k].Add(start + idx[i]);
                        tris[k].Add(start + (flip ? idx[i + 2] : idx[i + 1]));
                        tris[k].Add(start + (flip ? idx[i + 1] : idx[i + 2]));
                    }
                }
            }
            var merged = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            merged.SetVertices(vertices);
            merged.SetNormals(normals);
            merged.SetTangents(tangents);
            merged.SetUVs(0, uv);
            if (anyMaps)
            {
                if (plain == null) Debug.LogWarning($"[Builder] {name}: no Body part of {mapped} to take a plain point of its maps from");
                var p = plain ?? Vector2.zero;
                for (int i = 0; i < maps.Count; i++) if (float.IsNaN(maps[i].x)) maps[i] = p;
                merged.SetUVs(1, maps);
            }
            merged.subMeshCount = tris.Count;
            for (int s = 0; s < tris.Count; s++) merged.SetTriangles(tris[s], s, false);
            merged.RecalculateBounds();
            EnsureFolder(MergedDir);
            var saved = SaveMesh(merged, $"{MergedDir}/{(anyMaps ? mapped : "none")}@{name}.asset");
            if (saved != merged) Object.DestroyImmediate(merged); // (copied into the asset that was there)
            if (anyMaps) RegisterMerged(saved, mapped);
            return (saved, materials.ToArray());
        }

        /// <summary>Where on its maps the point of a model's surface nearest <paramref name="at"/> lies (its own space).</summary>
        static Vector2 PlainPoint(Mesh mesh, List<Vector2> maps, Vector3 at)
        {
            var v = mesh.vertices;
            var idx = mesh.triangles;
            float best = float.MaxValue;
            var result = Vector2.zero;
            for (int i = 0; i < idx.Length; i += 3)
            {
                Vector3 a = v[idx[i]], b = v[idx[i + 1]], c = v[idx[i + 2]];
                var q = ClosestOnTriangle(at, a, b, c, out var w);
                float d = (q - at).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                result = maps[idx[i]] * w.x + maps[idx[i + 1]] * w.y + maps[idx[i + 2]] * w.z;
            }
            return result;
        }

        /// <summary>The point of triangle abc nearest p, and its barycentric weights.</summary>
        static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 w)
        {
            // (Ericson, Real-Time Collision Detection 5.1.5)
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { w = new Vector3(1, 0, 0); return a; }
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { w = new Vector3(0, 1, 0); return b; }
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) { float t = d1 / (d1 - d3); w = new Vector3(1 - t, t, 0); return a + t * ab; }
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { w = new Vector3(0, 0, 1); return c; }
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) { float t = d2 / (d2 - d6); w = new Vector3(1 - t, 0, t); return a + t * ac; }
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) { float t = (d4 - d3) / (d4 - d3 + (d5 - d6)); w = new Vector3(0, 1 - t, t); return b + t * (c - b); }
            float den = 1f / (va + vb + vc), v2 = vb * den, w2 = vc * den;
            w = new Vector3(1 - v2 - w2, v2, w2);
            return a + ab * v2 + ac * w2;
        }

        /// <summary>A merged mesh shows its model's maps: the library learns it now (a fresh build finds it in <see cref="MergedDir"/>).</summary>
        static void RegisterMerged(Mesh mesh, string model)
        {
            var lib = Shapes();
            if (lib.Meshes.Contains(mesh)) return;
            int slice = System.Array.IndexOf(lib.Models, model);
            if (slice < 0) return;
            lib.Meshes = lib.Meshes.Append(mesh).ToArray();
            lib.Slices = lib.Slices.Append(slice).ToArray();
            lib.Channels = lib.Channels.Append(1).ToArray();
            lib.Forget(); // (its lookup was filled before this mesh came)
            EditorUtility.SetDirty(lib);
        }

        /// <summary>
        /// Turns the given renderers of a prefab into one (<see cref="MergeParts"/>): a new <paramref name="name"/> under
        /// <paramref name="parent"/> placed as <paramref name="space"/>, its shadows <paramref name="shadows"/>; the parts lose their
        /// renderers, and what is left empty goes (not <paramref name="keep"/>: anchors the code finds by name).
        /// </summary>
        static MeshRenderer MergeInto(Transform parent, Transform space, IReadOnlyList<MeshRenderer> parts, string name, string asset,
            ShadowCastingMode shadows, string mapped = null, Vector3 plainAt = default, System.Func<Transform, bool> keep = null)
        {
            var (mesh, mats) = MergeParts(space, parts, asset, mapped, plainAt);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(space.position, space.rotation);
            // (the parent may be stretched: the new part is set back to the space's own scale)
            var ps = parent.lossyScale;
            var ss = space.lossyScale;
            go.transform.localScale = new Vector3(ss.x / ps.x, ss.y / ps.y, ss.z / ps.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadows;
            foreach (var part in parts)
            {
                var t = part.transform;
                Object.DestroyImmediate(part);
                if (t.TryGetComponent<MeshFilter>(out var f)) Object.DestroyImmediate(f);
                while (t != null && t != parent && t != space && t.childCount == 0 && t.GetComponents<Component>().Length == 1 && (keep == null || !keep(t)))
                {
                    var up = t.parent;
                    Object.DestroyImmediate(t.gameObject);
                    t = up;
                }
            }
            return r;
        }
    }
}
