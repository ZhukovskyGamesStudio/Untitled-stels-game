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
        /// Takes loose pieces of a part's mesh out onto holders of their own, to move by themselves (a lever modelled in one mesh with
        /// its leaf): for each of <paramref name="takes"/> the pieces that lie wholly within <paramref name="room"/> of the holder, in
        /// its space. The part keeps the rest (saved as <paramref name="rest"/>); each keeps the part's materials it still wears
        /// (a submesh a material) and where it lies on its baked maps.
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
            var materials = part.sharedMaterials;
            var left = new HashSet<int>(Enumerable.Range(0, at.Length).Select(Of));
            foreach (var (to, name) in takes)
            {
                var m = to.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var inside = new HashSet<int>(left);
                for (int i = 0; i < at.Length; i++)
                    if (!room.Contains(m.MultiplyPoint3x4(at[i]))) inside.Remove(Of(i));
                if (inside.Count == 0) { Debug.LogWarning($"[Builder] {name}: no loose piece of {mesh.name} there"); continue; }
                left.ExceptWith(inside);
                to.gameObject.AddComponent<MeshFilter>().sharedMesh = Some(mesh, i => inside.Contains(Of(i)), m, name, out var wears);
                var r = to.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = wears.Select(s => materials[s]).ToArray();
                r.shadowCastingMode = part.shadowCastingMode;
            }
            filter.sharedMesh = Some(mesh, i => left.Contains(Of(i)), Matrix4x4.identity, rest, out var kept);
            part.sharedMaterials = kept.Select(s => materials[s]).ToArray();
        }

        /// <summary>The triangles of a mesh whose corners are <paramref name="kept"/>, moved by <paramref name="m"/>, as a saved mesh of its own on the same baked maps; <paramref name="submeshes"/>: which of the mesh's it still has.</summary>
        static Mesh Some(Mesh mesh, System.Func<int, bool> kept, Matrix4x4 m, string name, out List<int> submeshes)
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
            var parts = new List<List<int>>();
            submeshes = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = new List<int>();
                var idx = mesh.GetTriangles(s);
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
                if (tris.Count == 0) continue;
                parts.Add(tris);
                submeshes.Add(s);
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
            some.subMeshCount = parts.Count;
            for (int s = 0; s < parts.Count; s++) some.SetTriangles(parts[s], s);
            some.RecalculateBounds();
            EnsureFolder(MergedDir);
            var saved = FeaturesBuilder.SaveMesh(some, $"{MergedDir}/{mapped ?? "none"}@{name}.asset");
            if (saved != some) Object.DestroyImmediate(some); // (copied into the asset that was there)
            if (mapped != null) RegisterMerged(saved, mapped);
            return saved;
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
    }
}
