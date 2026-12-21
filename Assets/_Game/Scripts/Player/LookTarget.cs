using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// What the player is looking at: a thin ray from the eyes along the view, the first solid thing it meets within reach
    /// (the player's own colliders and triggers are skipped). Interactive objects are used only this way — looking right
    /// at them — instead of anything within a radius.
    /// </summary>
    public static class LookTarget
    {
        static readonly List<RaycastHit> s_Hits = new();
        static RaycastHit[] s_Buffer = new RaycastHit[32];
        static (int frame, Vector3 from, Vector3 along, float reach, float radius) s_Cast = (-1, default, default, 0f, 0f);
        static readonly System.Comparison<RaycastHit> s_ByDistance = (a, b) => a.distance.CompareTo(b.distance);

        /// <summary>The component <typeparamref name="T"/> on (or above) the first solid thing under the crosshair, or null.</summary>
        public static T At<T>(Transform eye, Transform self, float reach, float radius) where T : Component =>
            At<T>(eye, self, reach, radius, out _);

        /// <summary>As <see cref="At{T}(Transform,Transform,float,float)"/>, with the hit (which collider, where).</summary>
        public static T At<T>(Transform eye, Transform self, float reach, float radius, out RaycastHit hit) where T : Component
        {
            hit = default;
            if (eye == null) return null;
            var ray = new Ray(eye.position, eye.forward);
            // one cast a frame for the same view: the hack target and the drawer under the crosshair ask the same question
            var key = (Time.frameCount, ray.origin, ray.direction, reach, radius);
            if (key != s_Cast || !Application.isPlaying) // (tests move things within one "frame")
            {
                s_Cast = key;
                int n;
                // a full buffer may have missed some: cast again into a bigger one (reading the new, empty one lost them all)
                while ((n = Physics.SphereCastNonAlloc(ray, radius, s_Buffer, reach, LevelMetrics.SightMask, QueryTriggerInteraction.Ignore)) == s_Buffer.Length)
                    s_Buffer = new RaycastHit[n * 2];
                s_Hits.Clear();
                for (int i = 0; i < n; i++) s_Hits.Add(s_Buffer[i]);
                s_Hits.Sort(s_ByDistance);
            }
            foreach (var h in s_Hits)
            {
                if (h.collider == null) continue; // (destroyed since the cast, earlier this frame)
                if (self != null && h.collider.transform.IsChildOf(self)) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue; // overlapping at the start: not something in view
                hit = h;
                return h.collider.GetComponentInParent<T>();               // the first solid thing decides: it or nothing
            }
            return null;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Hits.Clear();
            s_Buffer = new RaycastHit[32];
        }
    }
}
