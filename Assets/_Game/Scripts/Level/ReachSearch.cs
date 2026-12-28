using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What the player's hands are at: the things whose <see cref="AimShape"/> the look from the eyes crosses — one cast a
    /// frame, whoever asks (a lock, a safe, a terminal, everything used with E) — and of them the nearest one on the
    /// player's floor, in reach (flat), with no wall between.
    /// </summary>
    public static class ReachSearch
    {
        /// <summary>How far above or below a standing player's middle (<see cref="Middle"/> over the feet) such a thing may be.</summary>
        public const float Band = 1.7f;
        /// <summary>A standing player's middle over the feet.</summary>
        public const float Middle = 0.9f;
        /// <summary>How far the look goes, metres: past the longest reach (the van's seats from inside, 3) to the top of <see cref="Band"/>.</summary>
        const float Look = 4.5f;
        /// <summary>The look's own thickness, metres: a cast of no thickness does not meet a zone the eyes are already inside of.</summary>
        const float Thin = 0.001f;
        /// <summary>With no crosshair (the autopilot) everything this near the player's middle is looked at, metres.</summary>
        const float About = 3.3f;

        static readonly RaycastHit[] s_Hits = new RaycastHit[64];
        static Collider[] s_Near = new Collider[256];
        static readonly List<AimShape> s_Under = new(), s_About = new();
        static (int frame, Vector3 eye, Vector3 forward) s_Cast = (-1, default, default);

        /// <summary>The zones the look crosses, in no order (shared: read it at once).</summary>
        public static List<AimShape> Under(Aim aim)
        {
            var key = (Time.frameCount, aim.Eye, aim.Forward);
            if (key == s_Cast && Application.isPlaying) return s_Under; // (tests move things within one "frame")
            s_Cast = key;
            s_Under.Clear();
            int n = Physics.SphereCastNonAlloc(aim.Eye, Thin, aim.Forward, s_Hits, Look, LevelMetrics.AimMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (!s_Hits[i].collider.TryGetComponent<AimShape>(out var shape) || shape.Of == null) continue;
                // the eyes inside the zone: looked at only if the look goes towards its middle, not away from it
                if (s_Hits[i].distance <= 0f)
                {
                    var (a, b, r) = shape.Span;
                    if (!aim.At(a, b, r)) continue;
                }
                s_Under.Add(shape);
            }
            return s_Under;
        }

        /// <summary>The zones round a player standing at <paramref name="player"/> (the feet), in no order (shared: read it at once).</summary>
        public static List<AimShape> Round(Vector3 player)
        {
            s_About.Clear();
            int n = Meet(player + Vector3.up * Middle, About);
            for (int i = 0; i < n; i++)
                if (s_Near[i].TryGetComponent<AimShape>(out var shape) && shape.Of != null) s_About.Add(shape);
            return s_About;
        }

        static int Meet(Vector3 at, float radius)
        {
            int n;
            while ((n = Physics.OverlapSphereNonAlloc(at, radius, s_Near, LevelMetrics.AimMask, QueryTriggerInteraction.Collide)) == s_Near.Length)
                s_Near = new Collider[n * 2]; // (as many as it holds: some may be missing)
            return n;
        }

        /// <summary>The things of this sort (a door, a grate) whose zones come within <paramref name="radius"/> of a point, in no order.</summary>
        internal static void Near<T>(Vector3 at, float radius, List<T> into) where T : Component
        {
            into.Clear();
            int n = Meet(at, radius);
            for (int i = 0; i < n; i++)
                if (s_Near[i].TryGetComponent<AimShape>(out var shape) && shape.Of is T t && t != null && !into.Contains(t)) into.Add(t);
        }

        /// <summary>
        /// The thing of this sort a player standing at <paramref name="player"/> (the feet) can work at with hands at
        /// <paramref name="hands"/>, within <paramref name="reach"/> and the thing's own reach, under the crosshair
        /// (<paramref name="aim"/>; null: anywhere round the player), passing <paramref name="also"/> if given; null if none.
        /// </summary>
        public static T Nearest<T>(Vector3 player, Vector3 hands, float reach, Aim? aim, System.Func<T, bool> also = null) where T : Component, IReachTarget
        {
            T best = null;
            float bestD = reach;
            foreach (var shape in aim.HasValue ? Under(aim.Value) : Round(player))
            {
                if (shape.Of is not T t || t == null || t == best) continue;
                var p = t.ReachPoint;
                if (Mathf.Abs(player.y + Middle - p.y) > Band) continue;
                var to = p - player;
                to.y = 0f;
                float d = to.magnitude;
                if (d > bestD || d > t.MaxReach || !t.CanReach(player) || (also != null && !also(t))) continue;
                var into = t.HandsTo;
                if (into.HasValue && !Perception.ReachClear(hands, into.Value, t.ReachRoot)) continue;
                best = t;
                bestD = d;
            }
            return best;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Under.Clear();
            s_About.Clear();
            s_Near = new Collider[256];
            s_Cast = (-1, default, default);
        }
    }
}
