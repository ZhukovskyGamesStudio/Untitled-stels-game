using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's merge (see <see cref="AssetBuilder"/>).
    /// </summary>
    public static class MergeBuilder
    {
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
            var library = ShapesBuilder.Shapes();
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
            var saved = FeaturesBuilder.SaveMesh(merged, $"{MergedDir}/{(anyMaps ? mapped : "none")}@{name}.asset");
            if (saved != merged) Object.DestroyImmediate(merged); // (copied into the asset that was there)
            if (anyMaps) RegisterMerged(saved, mapped);
            return (saved, materials.ToArray());
        }

        /// <summary>
        /// Takes loose pieces of a part's mesh out onto holders of their own, to move by themselves (a lever modelled in one mesh with
        /// its leaf): for each of <paramref name="takes"/> the pieces that lie wholly within <paramref name="room"/> of the holder, in
        /// its space. The part keeps the rest (saved as <paramref name="rest"/>); all of them keep the part's material and where they
        /// lie on its baked maps.
        /// </summary>
        internal static void TakeOut(MeshRenderer part, string rest, Bounds room, params (Transform to, string name)[] takes)
        {
            var filter = part.GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh;
            var at = mesh.vertices;
            var idx = mesh.triangles;
            // the pieces: a triangle's corners, and vertices at one place, belong together
            var piece = Enumerable.Range(0, at.Length).ToArray();
            int Of(int i)
            {
                while (piece[i] != i) i = piece[i] = piece[piece[i]];
                return i;
            }
            var there = new Dictionary<Vector3, int>();
            for (int i = 0; i < at.Length; i++)
                if (there.TryGetValue(at[i], out int same)) piece[Of(i)] = Of(same);
                else there.Add(at[i], i);
            for (int i = 0; i < idx.Length; i += 3)
            {
                piece[Of(idx[i + 1])] = Of(idx[i]);
                piece[Of(idx[i + 2])] = Of(idx[i]);
            }
            var left = new HashSet<int>(Enumerable.Range(0, at.Length).Select(Of));
            foreach (var (to, name) in takes)
            {
                var m = to.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var inside = new HashSet<int>(left);
                for (int i = 0; i < at.Length; i++)
                    if (!room.Contains(m.MultiplyPoint3x4(at[i]))) inside.Remove(Of(i));
                if (inside.Count == 0) { Debug.LogWarning($"[Builder] {name}: no loose piece of {mesh.name} there"); continue; }
                left.ExceptWith(inside);
                to.gameObject.AddComponent<MeshFilter>().sharedMesh = Some(mesh, i => inside.Contains(Of(i)), m, name);
                var r = to.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = part.sharedMaterials;
                r.shadowCastingMode = part.shadowCastingMode;
            }
            filter.sharedMesh = Some(mesh, i => left.Contains(Of(i)), Matrix4x4.identity, rest);
        }

        /// <summary>The triangles of a one-material mesh whose corners are <paramref name="kept"/>, moved by <paramref name="m"/>, as a saved mesh of its own on the same baked maps.</summary>
        static Mesh Some(Mesh mesh, System.Func<int, bool> kept, Matrix4x4 m, string name)
        {
            var library = ShapesBuilder.Shapes();
            var (slice, channel) = library.Of(mesh);
            string mapped = slice >= 0 ? library.Models[slice] : null;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var t = mesh.tangents;
            var uv = mesh.uv;
            var maps = new List<Vector2>();
            if (mapped != null) mesh.GetUVs(channel, maps);
            bool flip = m.determinant < 0f;
            var turn = m.inverse.transpose;
            var now = new Dictionary<int, int>();
            var from = new List<int>();
            var tris = new List<int>();
            var idx = mesh.triangles;
            for (int i = 0; i < idx.Length; i += 3)
            {
                if (!kept(idx[i])) continue;
                foreach (int c in flip ? new[] { idx[i], idx[i + 2], idx[i + 1] } : new[] { idx[i], idx[i + 1], idx[i + 2] })
                {
                    if (!now.TryGetValue(c, out int k))
                    {
                        now.Add(c, k = from.Count);
                        from.Add(c);
                    }
                    tris.Add(k);
                }
            }
            var some = new Mesh { name = name };
            some.SetVertices(from.Select(i => m.MultiplyPoint3x4(v[i])).ToList());
            some.SetNormals(from.Select(i => turn.MultiplyVector(n[i]).normalized).ToList());
            if (t.Length == v.Length)
                some.SetTangents(from.Select(i =>
                {
                    var way = m.MultiplyVector(t[i]).normalized;
                    return new Vector4(way.x, way.y, way.z, flip ? -t[i].w : t[i].w);
                }).ToList());
            if (uv.Length == v.Length) some.SetUVs(0, from.Select(i => uv[i]).ToList());
            if (mapped != null) some.SetUVs(1, from.Select(i => maps[i]).ToList());
            some.SetTriangles(tris, 0);
            some.RecalculateBounds();
            EnsureFolder(MergedDir);
            var saved = FeaturesBuilder.SaveMesh(some, $"{MergedDir}/{mapped ?? "none"}@{name}.asset");
            if (saved != some) Object.DestroyImmediate(some); // (copied into the asset that was there)
            if (mapped != null) RegisterMerged(saved, mapped);
            return saved;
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
            var lib = ShapesBuilder.Shapes();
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
        internal static MeshRenderer MergeInto(Transform parent, Transform space, IReadOnlyList<MeshRenderer> parts, string name, string asset,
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
