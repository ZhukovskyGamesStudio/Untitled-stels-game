using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Many rigid parts on moving pivots as one skinned mesh (2026-12-17): each vertex follows one bone — the pivot its part
    /// hung on — with weight 1, so the picture is what the separate parts gave, in one draw per material instead of one per
    /// part in every pass (the ceiling motion sensor was some 136 draws in each of five passes).
    /// </summary>
    static class RigidSkinBuilder
    {
        /// <summary>
        /// Merges <paramref name="parts"/> under <paramref name="root"/> into the mesh asset at <paramref name="meshPath"/> and a
        /// renderer on a child of the root; the parts' own objects are removed. A part's bone is the nearest of
        /// <paramref name="bones"/> over it, or the root. <paramref name="reach"/>: how far the pivots carry the parts past the
        /// rest pose, metres (the renderer's bounds). The parts must cast shadows alike.
        /// </summary>
        internal static SkinnedMeshRenderer Merge(GameObject root, string name, IReadOnlyList<MeshRenderer> parts, IReadOnlyList<Transform> bones, string meshPath, float reach)
        {
            var casts = parts[0].shadowCastingMode;
            var receives = parts[0].receiveShadows;
            if (parts.Any(p => p.shadowCastingMode != casts || p.receiveShadows != receives)) throw new Exception($"{name}: its parts do not cast and take shadows alike");
            var all = new List<Transform> { root.transform };
            all.AddRange(bones);

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var materials = new List<Material>();
            var triangles = new List<List<int>>();
            foreach (var part in parts)
            {
                var source = part.GetComponent<MeshFilter>().sharedMesh;
                var toRoot = root.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var toRootNormals = toRoot.inverse.transpose;
                bool mirrored = toRoot.determinant < 0f;
                int bone = BoneOf(part.transform, all), first = vertices.Count;
                var n = source.normals;
                var t = source.tangents;
                var u = source.uv;
                var v = source.vertices;
                if (n.Length != v.Length) throw new Exception($"{name}: part {part.name} has no normals");
                for (int i = 0; i < v.Length; i++)
                {
                    vertices.Add(toRoot.MultiplyPoint3x4(v[i]));
                    normals.Add(toRootNormals.MultiplyVector(n[i]).normalized);
                    // (a channel the part has not: zeros, as its own draw would have read)
                    var along = t.Length == v.Length ? toRoot.MultiplyVector(t[i]).normalized : Vector3.zero;
                    tangents.Add(new Vector4(along.x, along.y, along.z, t.Length == v.Length ? (mirrored ? -t[i].w : t[i].w) : 0f));
                    uv.Add(u.Length == v.Length ? u[i] : Vector2.zero);
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                }
                var own = part.sharedMaterials;
                for (int s = 0; s < source.subMeshCount; s++)
                {
                    var material = own[Mathf.Min(s, own.Length - 1)];
                    int slot = materials.IndexOf(material);
                    if (slot < 0) { slot = materials.Count; materials.Add(material); triangles.Add(new List<int>()); }
                    var list = source.GetTriangles(s);
                    for (int i = 0; i < list.Length; i += 3)
                    {
                        triangles[slot].Add(first + list[i]);
                        triangles[slot].Add(first + list[mirrored ? i + 2 : i + 1]);
                        triangles[slot].Add(first + list[mirrored ? i + 1 : i + 2]);
                    }
                }
            }

            // (the asset keeps its file and id: written into, not made anew)
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                EnsureFolder(System.IO.Path.GetDirectoryName(meshPath).Replace('\\', '/'));
                mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(meshPath) };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = triangles.Count;
            for (int s = 0; s < triangles.Count; s++) mesh.SetTriangles(triangles[s], s);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = all.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var skin = Child(root.transform, name).AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.sharedMaterials = materials.ToArray();
            skin.bones = all.ToArray();
            skin.rootBone = root.transform;
            var bounds = mesh.bounds;
            bounds.Expand(2f * reach);
            skin.localBounds = bounds;
            skin.shadowCastingMode = casts;
            skin.receiveShadows = receives;
            foreach (var part in parts)
            {
                if (part.transform.childCount == 0) { UnityEngine.Object.DestroyImmediate(part.gameObject); continue; }
                UnityEngine.Object.DestroyImmediate(part.GetComponent<MeshFilter>());
                UnityEngine.Object.DestroyImmediate(part);
            }
            return skin;
        }

        static int BoneOf(Transform part, List<Transform> bones)
        {
            for (var t = part; t != null; t = t.parent)
            {
                int i = bones.IndexOf(t);
                if (i >= 0) return i;
            }
            return 0;
        }
    }
}
