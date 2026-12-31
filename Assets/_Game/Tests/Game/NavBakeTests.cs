using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Tests
{
    /// <summary>The drive's navmesh sources, gathered a part of the house at a time (<see cref="NavBake"/>), are those one gathering of it takes.</summary>
    public class NavBakeTests
    {
        [TearDown]
        public void Clear() => ActiveLevel.Clear();

        [TestCase(12, 2)] // an apartment block: the stacked stairwell, the flats' furniture, the city round it
        public void GatheringAPartAtATimeTakesWhatOneGatheringTakes(int seed, int level)
        {
            var surface = ActiveLevel.Load(TestHouses.Get(seed, level), TestAssets.LevelArt).GetComponent<NavMeshSurface>();
            var parts = new List<NavMeshBuildSource>();
            foreach (var _ in NavBake.Gather(surface, parts)) { }
            var whole = new List<NavMeshBuildSource>();
            var markups = surface.GetComponentsInChildren<NavMeshModifier>()
                .Where(m => m.isActiveAndEnabled && (surface.layerMask & (1 << m.gameObject.layer)) != 0 && m.AffectsAgentType(surface.agentTypeID))
                .Select(m => new NavMeshBuildMarkup
                {
                    root = m.transform, overrideArea = m.overrideArea, area = m.area, ignoreFromBuild = m.ignoreFromBuild,
                    applyToChildren = m.applyToChildren, overrideGenerateLinks = m.overrideGenerateLinks, generateLinks = m.generateLinks,
                }).ToList();
            for (int i = 0; i < surface.transform.childCount; i++)
            {
                var part = new List<NavMeshBuildSource>();
                NavMeshBuilder.CollectSources(surface.transform.GetChild(i), surface.layerMask, surface.useGeometry, surface.defaultArea, false, markups, false, part);
                whole.AddRange(part);
            }
            var volumes = parts.Count(s => s.shape == NavMeshBuildSourceShape.ModifierBox && s.component == null);
            Assert.AreEqual(whole.Count, parts.Count - volumes, "the same number of sources");
            Assert.That(parts.Where(s => s.component != null).Select(Key), Is.EquivalentTo(whole.Select(Key)), "the same sources, the same areas");
        }

        [TestCase(12, 2)]
        [TestCase(8, 1)]
        public void JoinedSourcesBakeTheSameNavmesh(int seed, int level)
        {
            var surface = ActiveLevel.Load(TestHouses.Get(seed, level), TestAssets.LevelArt).GetComponent<NavMeshSurface>();
            var sources = new List<NavMeshBuildSource>();
            foreach (var _ in NavBake.Gather(surface, sources)) { }
            var whole = NavBake.Whole(surface, sources);
            var (apart, apartMs) = Baked(surface, sources, whole);
            int before = sources.Count, meshes = sources.Count(s => s.shape == NavMeshBuildSourceShape.Mesh);
            var made = new List<Mesh>();
            foreach (var _ in NavBake.Join(sources, made)) { }
            var (joined, joinedMs) = Baked(surface, sources, whole);
            foreach (var mesh in made) Object.DestroyImmediate(mesh);
            TestContext.WriteLine($"{before} sources: {apart.triangles} triangles, {apart.area:0.0} m2, started in {apartMs:0} ms; joined {sources.Count}: {joined.triangles}, {joined.area:0.0} m2, {joinedMs:0} ms");
            Assert.Less(sources.Count, before, "the meshes are joined");
            Assert.Less(sources.Count(s => s.shape == NavMeshBuildSourceShape.Mesh), meshes / 4, "a mesh a stretch, not a mesh a thing");
            Assert.AreEqual(apart.area, joined.area, apart.area * 0.002f, "the same floor to walk on");
            Assert.AreEqual(apart.triangles, joined.triangles, apart.triangles * 0.01f, "cut the same way");
        }

        static ((int triangles, float area), double ms) Baked(NavMeshSurface surface, List<NavMeshBuildSource> sources, Bounds whole)
        {
            NavMesh.RemoveAllNavMeshData();
            // (how long the drive's bake holds the frame it starts in; it ends only between the editor's frames, so it is given up)
            var begun = new NavMeshData(surface.agentTypeID);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            NavMeshBuilder.UpdateNavMeshDataAsync(begun, surface.GetBuildSettings(), sources, whole);
            double ms = watch.Elapsed.TotalMilliseconds;
            NavMeshBuilder.Cancel(begun);
            Object.DestroyImmediate(begun);
            var data = NavMeshBuilder.BuildNavMeshData(surface.GetBuildSettings(), sources, whole, Vector3.zero, Quaternion.identity);
            var held = NavMesh.AddNavMeshData(data);
            var mesh = NavMesh.CalculateTriangulation();
            float area = 0f;
            for (int i = 0; i < mesh.indices.Length; i += 3)
                area += Vector3.Cross(mesh.vertices[mesh.indices[i + 1]] - mesh.vertices[mesh.indices[i]], mesh.vertices[mesh.indices[i + 2]] - mesh.vertices[mesh.indices[i]]).magnitude / 2f;
            held.Remove();
            Object.DestroyImmediate(data);
            return ((mesh.indices.Length / 3, area), ms);
        }

        static (Component, int, NavMeshBuildSourceShape, Matrix4x4) Key(NavMeshBuildSource s) => (s.component, s.area, s.shape, s.transform);
    }
}
