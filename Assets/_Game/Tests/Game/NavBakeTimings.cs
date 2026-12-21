using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Level;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Tests
{
    /// <summary>
    /// Where the drive's navmesh frame goes (2026-12-21 play: 1.3–2.1 s in an office): what one start of the bake copies —
    /// sources by shape, meshes, their vertices —; and how long the style's architecture takes to plan — and how long starting it takes with the job workers capped and not (the start only: an editor test runs no frames)
    /// → Logs/navbake_timings.txt.
    /// </summary>
    [Explicit("writes a report: Logs/navbake_timings.txt"), Category("Report")]
    public class NavBakeTimings
    {
        [Test]
        public void WriteReport()
        {
            var sb = new StringBuilder();
            foreach (var kind in new[] { HouseKind.Office, HouseKind.Apartments })
            {
                var layout = TestHouses.OfKind(kind, 2);
                var surface = ActiveLevel.Load(layout, TestAssets.LevelArt).GetComponent<NavMeshSurface>();
                var sources = new List<NavMeshBuildSource>();
                var watch = Stopwatch.StartNew();
                foreach (var _ in NavBake.Gather(surface, sources)) { }
                long gather = watch.ElapsedMilliseconds;
                var meshes = sources.Where(s => s.shape == NavMeshBuildSourceShape.Mesh && s.sourceObject is Mesh).Select(s => (Mesh)s.sourceObject).ToList();
                long verts = meshes.Sum(m => (long)m.vertexCount);
                var unique = meshes.Distinct().ToList();
                long uniqueVerts = unique.Sum(m => (long)m.vertexCount);
                sb.AppendLine($"=== {kind}: seed {layout.Seed}, {layout.Plan.Rooms.Count} rooms, {layout.FloorArea:0} m²; gathered in {gather} ms");
                sb.AppendLine($"  sources {sources.Count}: " + string.Join(", ", sources.GroupBy(s => s.shape).Select(g => $"{g.Key} {g.Count()}")));
                sb.AppendLine($"  mesh sources {meshes.Count} ({verts} vertices), different meshes {unique.Count} ({uniqueVerts} vertices), readable {unique.Count(m => m.isReadable)}");
                foreach (var g in meshes.GroupBy(m => m.name).OrderByDescending(g => g.Sum(m => (long)m.vertexCount)).Take(12))
                    sb.AppendLine($"    {g.Key}: {g.Count()} × {g.First().vertexCount} vertices");
                var settings = surface.GetBuildSettings();
                sb.AppendLine($"  voxel {(settings.overrideVoxelSize ? settings.voxelSize : settings.agentRadius / 3f):0.000} m, tile {(settings.overrideTileSize ? settings.tileSize : 256)}, workers {settings.maxJobWorkers}");
                foreach (uint workers in new uint[] { 0, 2, 1 })
                {
                    var data = new NavMeshData(surface.agentTypeID) { position = surface.transform.position, rotation = surface.transform.rotation };
                    var s = settings;
                    s.maxJobWorkers = workers;
                    var bounds = new Bounds();
                    foreach (var r in surface.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                    watch.Restart();
                    var op = NavMeshBuilder.UpdateNavMeshDataAsync(data, s, sources, bounds);
                    long start = watch.ElapsedMilliseconds;
                    NavMeshBuilder.Cancel(data); // (an editor test runs no frames: the bake would never be told it is done)
                    sb.AppendLine($"  workers {(workers == 0 ? "all" : workers.ToString())}: the start {start} ms on the calling thread");
                    Object.DestroyImmediate(data);
                }
                // one bake of the colliders as they are, and one with every mesh collider not of the stairs as
                // its box: the time, and how much of the floor each lets robots walk
                var all = NavBake.Whole(surface, sources);
                var boxes = sources.Select(Boxed).ToList();
                int boxed = boxes.Count(s => s.shape == NavMeshBuildSourceShape.Box) - sources.Count(s => s.shape == NavMeshBuildSourceShape.Box);
                watch.Restart();
                var asIs = new NavMeshData(surface.agentTypeID) { position = surface.transform.position, rotation = surface.transform.rotation };
                NavMeshBuilder.UpdateNavMeshData(asIs, settings, sources, all);
                long asIsMs = watch.ElapsedMilliseconds;
                watch.Restart();
                var asBoxes = new NavMeshData(surface.agentTypeID) { position = surface.transform.position, rotation = surface.transform.rotation };
                NavMeshBuilder.UpdateNavMeshData(asBoxes, settings, boxes, all);
                long boxesMs = watch.ElapsedMilliseconds;
                var (inA, inB, inBoth) = Compare(asIs, asBoxes, all);
                sb.AppendLine($"  one synchronous bake: as it is {asIsMs} ms; with {boxed} furniture meshes as boxes {boxesMs} ms");
                sb.AppendLine($"  walkable points every 0.25 m: as it is {inA}, as boxes {inB}, in both {inBoth} (only as it is {inA - inBoth}, only as boxes {inB - inBoth})");
                Object.DestroyImmediate(asIs);
                Object.DestroyImmediate(asBoxes);
                // the style's architecture over the shell: worked out in one call on the drive (a long step of "style: dressing")
                var geometry = Stealth.Configs.GameConfig.Load().Styles.Default.Geometry;
                watch.Restart();
                int pieces = ArchitecturePlanner.Plan(ActiveLevel.Shell, layout, geometry).Count;
                sb.AppendLine($"  the style's architecture planned: {pieces} pieces in {watch.ElapsedMilliseconds} ms");
                ActiveLevel.Clear();
            }
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "navbake_timings.txt"), sb.ToString());
            UnityEngine.Debug.Log(sb.ToString());
        }

        /// <summary>A part's mesh collider (not of stairs) as the box of its mesh; anything else as it is.</summary>
        static NavMeshBuildSource Boxed(NavMeshBuildSource s)
        {
            if (s.shape != NavMeshBuildSourceShape.Mesh || s.sourceObject is not Mesh mesh || s.component is not MeshCollider) return s;
            if (s.area != 0) return s; // (stairs, ladders: an area of their own)
            for (var up = s.component.transform; up != null; up = up.parent)
                if (up.name.Contains("Stair") || up.name.Contains("Ramp")) return s;
            var b = mesh.bounds;
            return new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = b.size, area = s.area, component = s.component,
                transform = s.transform * Matrix4x4.Translate(b.center), generateLinks = s.generateLinks,
            };
        }

        /// <summary>Points on a 0.25 m grid over the house, one per floor: on the first navmesh, on the second, on both.</summary>
        static (int a, int b, int both) Compare(NavMeshData first, NavMeshData second, Bounds over)
        {
            var points = new List<Vector3>();
            for (float y = over.min.y; y < over.max.y; y += LevelMetrics.FloorHeight)
                for (float x = over.min.x; x < over.max.x; x += 0.25f)
                    for (float z = over.min.z; z < over.max.z; z += 0.25f)
                        points.Add(new Vector3(x, y + 0.1f, z));
            bool[] On(NavMeshData d)
            {
                var instance = NavMesh.AddNavMeshData(d);
                var on = points.Select(p => NavMesh.SamplePosition(p, out var hit, 0.3f, NavMesh.AllAreas) && Mathf.Abs(hit.position.x - p.x) < 0.05f && Mathf.Abs(hit.position.z - p.z) < 0.05f).ToArray();
                NavMesh.RemoveNavMeshData(instance);
                return on;
            }
            var a = On(first);
            var b = On(second);
            return (a.Count(x => x), b.Count(x => x), a.Where((x, i) => x && b[i]).Count());
        }
    }
}
