using System.Collections.Generic;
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
    /// Starting the bake still copies every source's mesh on the main thread (a 0.3–0.45 s frame, 2026-12-21): baked a tile
    /// at a time it would not, but the tiles' edges came out other than one bake makes them (3507 triangles against 3540).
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
            yield return true;
            started?.Invoke(NavMeshBuilder.UpdateNavMeshDataAsync(surface.navMeshData, surface.GetBuildSettings(), sources, Whole(surface, sources)));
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
