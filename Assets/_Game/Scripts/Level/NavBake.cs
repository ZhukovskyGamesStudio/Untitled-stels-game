using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Level
{
    /// <summary>
    /// A house's navmesh baked on the drive without a stall: what NavMeshSurface.UpdateNavMesh does — gather the build
    /// sources of the surface's children (with its modifiers as markups, its modifier volumes), then bake on worker threads —
    /// but the gathering a piece of the frame at a time, part by part (<see cref="FrameBudget"/>). Gathered in one call it
    /// was a half-second frame (the [Perf] log's "navmesh" step); gathered child by child of the surface, the house's own root
    /// was still one 0.4 s step (2026-12-21 play log): a bare container is opened and its children gathered one by one.
    /// Starting the bake copies every source's mesh on the main thread, thousands of them (a 0.3–0.45 s frame, 2026-12-21), so
    /// they are joined first, a worker thread putting each stretch of the house into one mesh (<see cref="Join"/>). Baking a
    /// tile at a time does not serve: the tiles' edges came out other than one bake makes them (3507 triangles against 3540).
    /// </summary>
    public static class NavBake
    {
        /// <summary>The steps; the bake goes to <paramref name="started"/> once it is under way.</summary>
        public static IEnumerable<bool> Steps(NavMeshSurface surface, System.Action<AsyncOperation> started)
        {
            if (surface == null) yield break;
            if (surface.navMeshData == null)
            {
                surface.navMeshData = new NavMeshData(surface.agentTypeID) { position = surface.transform.position, rotation = surface.transform.rotation };
                surface.AddData();
            }
            var sources = new List<NavMeshBuildSource>();
            foreach (bool step in Gather(surface, sources)) yield return step;
            var whole = Whole(surface, sources);
            Drop(s_Waiting); // (a bake given up before it began)
            var joined = s_Waiting = new List<Mesh>();
            foreach (bool step in Join(sources, joined)) yield return step;
            FrameBudget.EndFrame(); // (the bake's start gets a frame of its own)
            yield return true;
            var bake = NavMeshBuilder.UpdateNavMeshDataAsync(surface.navMeshData, surface.GetBuildSettings(), sources, whole);
            s_Waiting = null;
            bake.completed += _ => Drop(joined);
            started?.Invoke(bake);
        }

        static List<Mesh> s_Waiting; // the meshes joined for a bake that has not begun

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Waiting = null;

        static void Drop(List<Mesh> joined)
        {
            if (joined == null) return;
            foreach (var mesh in joined)
                if (Application.isPlaying) Object.Destroy(mesh); else Object.DestroyImmediate(mesh);
            joined.Clear();
        }

        /// <summary>A stretch of the house whose meshes are joined into one, metres.</summary>
        const float Stretch = 12f;

        /// <summary>What a mesh is made of, read once for all its copies.</summary>
        sealed class Shape
        {
            internal readonly List<Vector3> Vertices = new();
            internal int[] Triangles;
        }

        /// <summary>
        /// The mesh sources of one stretch of one storey and one area joined into one mesh in the world's frame: the same
        /// triangles, for the baker to copy in a hundred pieces instead of thousands. The other shapes stay as they are. The
        /// meshes made go to <paramref name="joined"/>, to be let go of when the bake is over.
        /// </summary>
        internal static IEnumerable<bool> Join(List<NavMeshBuildSource> sources, List<Mesh> joined)
        {
            var kept = new List<NavMeshBuildSource>();
            var groups = new Dictionary<(int, bool, int, int, int), List<(Shape shape, Matrix4x4 at)>>();
            var shapes = new Dictionary<Mesh, Shape>();
            foreach (var src in sources)
            {
                if (FrameBudget.Over) yield return true;
                if (src.shape != NavMeshBuildSourceShape.Mesh || src.sourceObject is not Mesh mesh || mesh == null) { kept.Add(src); continue; }
                if (!shapes.TryGetValue(mesh, out var shape)) shapes[mesh] = shape = Read(mesh);
                if (shape == null) { kept.Add(src); continue; }
                var at = src.transform.MultiplyPoint(mesh.bounds.center);
                var key = (src.area, src.generateLinks, Mathf.FloorToInt(at.x / Stretch), Mathf.FloorToInt(at.y / LevelMetrics.FloorHeight), Mathf.FloorToInt(at.z / Stretch));
                if (!groups.TryGetValue(key, out var group)) groups[key] = group = new List<(Shape, Matrix4x4)>();
                group.Add((shape, src.transform));
            }
            var fills = new List<(int area, bool links, MeshFill fill)>();
            foreach (var step in FrameBudget.Await(Task.Run(() =>
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                foreach (var (key, group) in groups)
                {
                    vertices.Clear();
                    triangles.Clear();
                    foreach (var (shape, at) in group)
                    {
                        int first = vertices.Count;
                        foreach (var v in shape.Vertices) vertices.Add(at.MultiplyPoint3x4(v));
                        bool mirrored = at.determinant < 0f; // (its triangles would face the other way)
                        for (int i = 0; i + 2 < shape.Triangles.Length; i += 3)
                        {
                            triangles.Add(first + shape.Triangles[i]);
                            triangles.Add(first + shape.Triangles[mirrored ? i + 2 : i + 1]);
                            triangles.Add(first + shape.Triangles[mirrored ? i + 1 : i + 2]);
                        }
                    }
                    if (triangles.Count > 0) fills.Add((key.Item1, key.Item2, MeshFill.Of(vertices, null, null, null, null, null, new[] { triangles })));
                }
            }))) yield return step;
            foreach (var (area, links, fill) in fills)
            {
                if (FrameBudget.Over) yield return true;
                var mesh = fill.ToMesh("Navmesh source");
                joined.Add(mesh);
                kept.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mesh, transform = Matrix4x4.identity, area = area, generateLinks = links });
            }
            sources.Clear();
            sources.AddRange(kept);
        }

        /// <summary>A mesh's vertices and triangles; null for one that cannot be read or is not all triangles (it stays a source of its own).</summary>
        static Shape Read(Mesh mesh)
        {
            if (!mesh.isReadable) return null;
            for (int s = 0; s < mesh.subMeshCount; s++)
                if (mesh.GetTopology(s) != MeshTopology.Triangles) return null;
            var shape = new Shape { Triangles = mesh.triangles };
            mesh.GetVertices(shape.Vertices);
            return shape;
        }

        /// <summary>The surface's build sources into <paramref name="sources"/>, yielding whenever the frame's budget is spent.</summary>
        internal static IEnumerable<bool> Gather(NavMeshSurface surface, List<NavMeshBuildSource> sources)
        {
            int mask = surface.layerMask;
            var markups = new List<NavMeshBuildMarkup>();
            foreach (var m in surface.GetComponentsInChildren<NavMeshModifier>())
            {
                if (!m.isActiveAndEnabled || (mask & (1 << m.gameObject.layer)) == 0 || !m.AffectsAgentType(surface.agentTypeID)) continue;
                markups.Add(new NavMeshBuildMarkup
                {
                    root = m.transform, overrideArea = m.overrideArea, area = m.area, ignoreFromBuild = m.ignoreFromBuild,
                    applyToChildren = m.applyToChildren, overrideGenerateLinks = m.overrideGenerateLinks, generateLinks = m.generateLinks,
                });
            }
            var part = new List<NavMeshBuildSource>();
            var pending = new Stack<Transform>();
            Open(surface.transform, pending);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                if (!node.gameObject.activeInHierarchy) continue;
                if (Container(node)) { Open(node, pending); continue; }
                if (FrameBudget.Over) yield return true;
                NavMeshBuilder.CollectSources(node, mask, surface.useGeometry, surface.defaultArea, false, markups, false, part);
                sources.AddRange(part);
                part.Clear();
            }
            if (surface.ignoreNavMeshAgent) sources.RemoveAll(x => x.component != null && x.component.gameObject.GetComponent<NavMeshAgent>() != null);
            if (surface.ignoreNavMeshObstacle) sources.RemoveAll(x => x.component != null && x.component.gameObject.GetComponent<NavMeshObstacle>() != null);
            foreach (var m in surface.GetComponentsInChildren<NavMeshModifierVolume>())
            {
                if (!m.isActiveAndEnabled || (mask & (1 << m.gameObject.layer)) == 0 || !m.AffectsAgentType(surface.agentTypeID)) continue;
                var scale = m.transform.lossyScale;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.TRS(m.transform.TransformPoint(m.center), m.transform.rotation, Vector3.one),
                    size = new Vector3(m.size.x * Mathf.Abs(scale.x), m.size.y * Mathf.Abs(scale.y), m.size.z * Mathf.Abs(scale.z)),
                    area = m.area,
                });
            }
        }

        /// <summary>A node's children onto the stack, the first on top (gathered in the hierarchy's order).</summary>
        static void Open(Transform node, Stack<Transform> pending)
        {
            for (int i = node.childCount - 1; i >= 0; i--) pending.Push(node.GetChild(i));
        }

        /// <summary>
        /// A node that only holds others: its children may be gathered apart. Not one with a collider of its own (gathering its
        /// children alone would leave it out), nor a modifier (what it marks is gathered whole, under it).
        /// </summary>
        static bool Container(Transform node) =>
            node.childCount > 0 && !node.TryGetComponent<Collider>(out _) && !node.TryGetComponent<NavMeshModifier>(out _);

        /// <summary>A source's box in the surface's unscaled frame; null for a shape of no known size (it goes to every tile).</summary>
        static Bounds? LocalBox(Matrix4x4 toLocal, NavMeshBuildSource src)
        {
            var local = src.shape switch
            {
                NavMeshBuildSourceShape.Mesh when src.sourceObject is Mesh mesh => mesh.bounds,
                NavMeshBuildSourceShape.Box or NavMeshBuildSourceShape.Sphere or NavMeshBuildSourceShape.Capsule or NavMeshBuildSourceShape.ModifierBox
                    => new Bounds(Vector3.zero, src.size),
                _ => (Bounds?)null,
            };
            return local is Bounds b ? World(toLocal * src.transform, b) : null;
        }

        /// <summary>Everything the sources cover and the surface's origin, a little inflated (as NavMeshSurface works it out).</summary>
        static Bounds Whole(List<Bounds?> boxes)
        {
            var whole = new Bounds();
            foreach (var box in boxes) if (box is Bounds b) whole.Encapsulate(b);
            whole.Expand(0.1f);
            return whole;
        }

        /// <summary>The bake's box for these sources.</summary>
        internal static Bounds Whole(NavMeshSurface surface, List<NavMeshBuildSource> sources)
        {
            var toLocal = Matrix4x4.TRS(surface.transform.position, surface.transform.rotation, Vector3.one).inverse;
            var boxes = new List<Bounds?>(sources.Count);
            foreach (var src in sources) boxes.Add(LocalBox(toLocal, src));
            return Whole(boxes);
        }

        static Bounds World(Matrix4x4 m, Bounds b)
        {
            var ax = new Vector3(Mathf.Abs(m.m00), Mathf.Abs(m.m10), Mathf.Abs(m.m20));
            var ay = new Vector3(Mathf.Abs(m.m01), Mathf.Abs(m.m11), Mathf.Abs(m.m21));
            var az = new Vector3(Mathf.Abs(m.m02), Mathf.Abs(m.m12), Mathf.Abs(m.m22));
            var c = m.MultiplyPoint(b.center);
            var e = ax * b.extents.x + ay * b.extents.y + az * b.extents.z;
            return new Bounds(c, 2f * e);
        }
    }
}
