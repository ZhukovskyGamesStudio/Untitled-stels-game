using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// The merged house's shadow meshes (<see cref="MeshBatcher.BakeShadows"/>, 2026-12-01): one mesh a group of every
    /// solid casting submesh, so a lamp's shadow view draws a group once, not once a material; what is cut out by its
    /// texture or casts nothing stays out, and a batch is "absorbed" only when all it cast went in.
    /// </summary>
    public class ShadowProxyTests
    {
        readonly List<Object> m_Made = new();

        [TearDown]
        public void Clean()
        {
            foreach (var o in m_Made) if (o != null) Object.DestroyImmediate(o);
            m_Made.Clear();
        }

        Material Mat(bool clip)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (clip) { m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); }
            m_Made.Add(m);
            return m;
        }

        /// <summary>A mesh of <paramref name="subs"/> submeshes, one quad each, offset by <paramref name="at"/>.</summary>
        Mesh Quads(int subs, Vector3 at)
        {
            var v = new List<Vector3>();
            var mesh = new Mesh();
            for (int s = 0; s < subs; s++)
            {
                var o = at + Vector3.right * s * 2f;
                v.Add(o); v.Add(o + Vector3.up); v.Add(o + Vector3.up + Vector3.right); v.Add(o + Vector3.right);
            }
            mesh.SetVertices(v);
            var n = new List<Vector3>();
            for (int i = 0; i < v.Count; i++) n.Add(Vector3.back);
            mesh.SetNormals(n);
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(new[] { 4 * s, 4 * s + 1, 4 * s + 2, 4 * s, 4 * s + 2, 4 * s + 3 }, s);
            m_Made.Add(mesh);
            return mesh;
        }

        static BakedBatch Batch(Mesh mesh, Material[] mats, Vector3Int chunk, ShadowCastingMode shadows) =>
            new() { Mesh = mesh, Materials = mats, Chunk = chunk, Look = new BatchLook { Shadows = shadows, ReceiveShadows = true } };

        [Test]
        public void AGroupCastsAsOneMeshOfItsSolidParts()
        {
            var solid = Mat(false);
            var leaves = Mat(true);
            var a = new Vector3Int(0, 0, 0);
            var b = new Vector3Int(1, 0, 0);
            var baked = new List<BakedBatch>
            {
                Batch(Quads(2, Vector3.zero), new[] { solid, solid }, a, ShadowCastingMode.On),       // two materials of one room
                Batch(Quads(1, Vector3.forward), new[] { solid }, a, ShadowCastingMode.TwoSided),     // casts both faces: on its own
                Batch(Quads(2, Vector3.up * 3), new[] { solid, leaves }, a, ShadowCastingMode.On),    // a plant: its leaves cut out
                Batch(Quads(1, Vector3.zero), new[] { solid }, a, ShadowCastingMode.Off),             // casts nothing
                Batch(Quads(1, Vector3.zero), new[] { solid }, b, ShadowCastingMode.On),              // another room
            };
            var absorbed = new bool[baked.Count];
            var shadows = MeshBatcher.BakeShadows(baked, absorbed);
            foreach (var (_, m, _) in shadows) m_Made.Add(m);
            Assert.AreEqual(3, shadows.Count, "one mesh a group (and one of what casts by both faces)");
            var (chunk, mesh, both) = shadows[0];
            Assert.IsFalse(both);
            Assert.AreEqual(a, chunk);
            Assert.AreEqual(1, mesh.subMeshCount, "one draw");
            Assert.AreEqual((2 + 1) * 2 * 3, mesh.GetTriangles(0).Length, "every solid one-sided casting quad of the room: not the leaves, not what casts nothing");
            Assert.AreEqual(mesh.vertexCount, mesh.normals.Length, "normals for the shadow's bias");
            CollectionAssert.AreEqual(new[] { true, true, false, false, true }, absorbed,
                "the plant's leaves still cast themselves; the batch that casts nothing is left as it is");
            var two = shadows.Find(x => x.twoSided);
            Assert.AreEqual(a, two.chunk, "what casts by both faces: a mesh of its own in its room");
            Assert.AreEqual(1 * 2 * 3, two.mesh.GetTriangles(0).Length);
            Assert.IsTrue(shadows.Exists(x => x.chunk == b));
        }

        [Test]
        public void CutOutMaterialsAreNotSolid()
        {
            Assert.IsTrue(MeshBatcher.CastsSolid(Mat(false)));
            Assert.IsFalse(MeshBatcher.CastsSolid(Mat(true)));
            Assert.IsFalse(MeshBatcher.CastsSolid(null));
        }
    }
}
