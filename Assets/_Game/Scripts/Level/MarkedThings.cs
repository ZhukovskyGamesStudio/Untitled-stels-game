using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Things a player marks for the team (not robots — those are <see cref="Detector.ShowMarks"/>): loot and tools,
    /// crates, safes, terminals, lock panels, the cage, levers, the car's parts. The mark travels as a position (a "thing"
    /// ping); every peer finds the thing there and draws it through walls while the ping lasts, in yellow-green
    /// (<see cref="XrayLook.Thing"/>), as marked robots are in red.
    /// </summary>
    public static class MarkedThings
    {
        /// <summary>A thing is found within this distance of a mark's position.</summary>
        public const float FindRadius = 0.8f;

        static readonly HashSet<Component> s_Marked = new();
        static readonly HashSet<Component> s_Wanted = new();
        static readonly List<Component> s_Drop = new();

        /// <summary>Whether this is a thing to mark, and the point that stands for it.</summary>
        static bool Markable(Component c, out Vector3 point)
        {
            point = default;
            if (c is not Behaviour { isActiveAndEnabled: true }) return false;
            switch (c)
            {
                case WorldItem i when !i.Taking: point = i.Collider != null ? i.Collider.bounds.center : i.transform.position; return true;
                case Interactable i when i.Index >= 0: point = i.Point; return true;
                case SafeBox s: point = s.transform.position + Vector3.up * 0.5f; return true;
                case SecurityTerminal t: point = t.transform.position + Vector3.up * 0.9f; return true;
                default: return false;
            }
        }

        static readonly List<MonoBehaviour> s_On = new();
        static readonly List<(Component thing, Vector3 point)> s_Found = new();
        static readonly HashSet<Component> s_Seen = new();
        static Collider[] s_Met = new Collider[512];
        /// <summary>A thing's point may lie this far off its body and its zone, metres.</summary>
        const float OffBody = 0.5f;
        /// <summary>A thing this close to the view is meant without its body being hit, degrees.</summary>
        const float AimCone = 4f;

        /// <summary>The thing a body belongs to (the nearest up its parents), or null.</summary>
        static Component OwnerOf(Transform body, out Vector3 point)
        {
            for (var t = body; t != null; t = t.parent)
            {
                t.GetComponents(s_On);
                foreach (var c in s_On) if (Markable(c, out point)) return c;
            }
            point = default;
            return null;
        }

        /// <summary>
        /// The things with a body or a zone (<see cref="AimShape"/>) within <paramref name="radius"/> of a line, asked of the
        /// physics, each once. Shared: read it at once.
        /// </summary>
        static List<(Component thing, Vector3 point)> Along(Vector3 from, Vector3 to, float radius)
        {
            int n;
            while ((n = Physics.OverlapCapsuleNonAlloc(from, to, radius, s_Met, Perception.SightMask, QueryTriggerInteraction.Collide)) == s_Met.Length)
                s_Met = new Collider[n * 2];
            s_Seen.Clear();
            s_Found.Clear();
            for (int i = 0; i < n; i++)
            {
                var thing = s_Met[i].TryGetComponent<AimShape>(out var zone) ? zone.Of : s_Met[i].GetComponentInParent<WorldItem>();
                if (thing != null && s_Seen.Add(thing) && Markable(thing, out var point)) s_Found.Add((thing, point));
            }
            return s_Found;
        }

        /// <summary>
        /// The thing under the crosshair: its collider is the first thing the view ray hits, or it is within a few degrees
        /// of the view and in plain sight (small things are hard to hit exactly). Null if none.
        /// </summary>
        public static Component Target(Vector3 eye, Vector3 forward, float range, out Vector3 point)
        {
            point = default;
            Component best = null;
            if (Physics.Raycast(eye, forward, out var hit, range, Perception.SightMask & ~LevelMetrics.AimMask, QueryTriggerInteraction.Collide))
            {
                best = OwnerOf(hit.collider.transform, out point);
                if (best == null) best = Nearest(hit.point, FindRadius * 1.5f, out point);
                if (best != null) return best;
            }
            float bestAngle = AimCone;
            foreach (var (thing, at) in Along(eye, eye + forward * range, Mathf.Tan(AimCone * Mathf.Deg2Rad) * range + OffBody))
            {
                var to = at - eye;
                float dist = to.magnitude;
                if (dist > range || dist < 0.05f) continue;
                float angle = Vector3.Angle(forward, to);
                if (angle >= bestAngle) continue;
                if (Physics.Raycast(eye, to / dist, out var block, dist - 0.3f, Perception.SightMask, QueryTriggerInteraction.Ignore)
                    && !block.collider.transform.IsChildOf(thing.transform)) continue;
                best = thing;
                point = at;
                bestAngle = angle;
            }
            return best;
        }

        /// <summary>The thing a mark at <paramref name="position"/> stands for (the nearest within <see cref="FindRadius"/>), or null.</summary>
        static Component Find(Vector3 position) => Nearest(position, FindRadius, out _);

        static Component Nearest(Vector3 position, float near, out Vector3 point)
        {
            Component best = null;
            point = default;
            foreach (var (thing, at) in Along(position, position, near + OffBody))
            {
                float d = (at - position).magnitude;
                if (d < near) { near = d; best = thing; point = at; }
            }
            return best;
        }

        /// <summary>As the marks change: exactly the things at these are drawn through walls (the rest no longer).</summary>
        public static void Show(IEnumerable<Vector3> marks)
        {
            s_Wanted.Clear();
            foreach (var m in marks)
            {
                var thing = Find(m);
                if (thing != null) s_Wanted.Add(thing);
            }
            s_Drop.Clear();
            foreach (var k in s_Marked) if (k == null || !s_Wanted.Contains(k)) s_Drop.Add(k);
            foreach (var k in s_Drop) Unmark(k);
            foreach (var t in s_Wanted) if (!s_Marked.Contains(t)) Mark(t);
        }

        /// <summary>The renderers that show a thing: its own; a thing with none of its own (a seat of the car) — what it belongs to.</summary>
        static Renderer[] RenderersOf(Component thing)
        {
            var own = thing.GetComponentsInChildren<Renderer>();
            if (own.Length > 0 || thing is not Interactable i || i.ReachRoot == null) return own;
            return i.ReachRoot.GetComponentsInChildren<Renderer>();
        }

        static void Mark(Component thing)
        {
            s_Marked.Add(thing);
            XrayPasses.Show(thing, XrayLook.Thing, RenderersOf(thing));
            RoomCulling.Remark();
        }

        static void Unmark(Component thing)
        {
            if (s_Marked.Remove(thing)) XrayPasses.Hide(thing);
        }

        /// <summary>A new house: nothing is marked any more (its things are gone with the old one).</summary>
        public static void Clear()
        {
            foreach (var k in new List<Component>(s_Marked)) Unmark(k);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Marked.Clear();
            s_Wanted.Clear();
            s_Drop.Clear();
            s_On.Clear();
            s_Found.Clear();
            s_Seen.Clear();
            s_Met = new Collider[512];
        }
    }
}
