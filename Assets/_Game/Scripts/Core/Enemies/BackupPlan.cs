using System;
using System.Collections.Generic;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Enemies
{
    /// <summary>Where robots called to a spot go (Level → Security → Backup).</summary>
    [Serializable]
    public class BackupSettings
    {
        [Tooltip("The radio tells where the intruder was heading: the called robots go where they will be in so many seconds.")]
        public float LeadTime = 1.2f;
        [Tooltip("…but never further ahead of where they were seen than this, metres.")]
        public float MaxLead = 4f;
        [Tooltip("The robots that do not take the spot or a doorway stand round the spot this far from it, each on its own side.")]
        public float Spread = 2.5f;
        [Tooltip("A robot sent to a doorway of the spot's room stands this far inside the room (never in the doorway).")]
        public float PostInset = 1.2f;
        [Tooltip("Robots chasing the same player tell each other where they are while this near each other, metres: none gives up while another still sees them.")]
        public float ChaseShare = 25f;
        [Tooltip("Doorways further from the spot than this are not covered, metres.")]
        public float PostReach = 12f;
    }

    /// <summary>
    /// Robots called to the same spot (by radio or an alarm) do not all walk into it and jam there (pure rules): the
    /// nearest takes the spot, the next ones the doorways of its room, the rest stand round it, each on the side it
    /// comes from. The radio passes where the intruder was heading: the spot is a little ahead of where they were seen.
    /// </summary>
    public static class BackupPlan
    {
        /// <summary>Angles off a robot's own side for the second, third… robot standing round the spot (degrees).</summary>
        static readonly float[] Offsets = { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 160f, -160f };

        /// <summary>The spot ahead of where the intruder was seen: their flat velocity for <paramref name="time"/> s, at most <paramref name="max"/> m.</summary>
        public static Vector3 Lead(Vector3 seen, Vector3 velocity, float time, float max)
        {
            velocity.y = 0f;
            var ahead = velocity * Mathf.Max(0f, time);
            if (ahead.magnitude > max) ahead = ahead.normalized * Mathf.Max(0f, max);
            return seen + ahead;
        }

        /// <summary>
        /// Where each robot goes (one per responder, in their order): the nearest to the spot — the spot; the next ones
        /// in order of distance — each the free post nearest to it; the rest — <paramref name="spread"/> m from the spot
        /// towards where they come from, turned a little more for each (two from one side do not meet).
        /// </summary>
        public static Vector3[] Assign(Vector3 spot, IReadOnlyList<Vector3> responders, IReadOnlyList<Vector3> posts, float spread)
        {
            int n = responders.Count;
            var result = new Vector3[n];
            if (n == 0) return result;
            var order = new List<int>(n);
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => FlatMath.SqrLength(responders[a] - spot).CompareTo(FlatMath.SqrLength(responders[b] - spot)));
            var free = new List<Vector3>(posts ?? Array.Empty<Vector3>());
            int round = 0;
            for (int k = 0; k < n; k++)
            {
                int i = order[k];
                if (k == 0) { result[i] = spot; continue; }
                if (free.Count > 0)
                {
                    int best = 0;
                    for (int j = 1; j < free.Count; j++)
                        if (FlatMath.SqrLength(free[j] - responders[i]) < FlatMath.SqrLength(free[best] - responders[i])) best = j;
                    result[i] = free[best];
                    free.RemoveAt(best);
                    continue;
                }
                var from = responders[i] - spot;
                from.y = 0f;
                if (from.sqrMagnitude < 1e-4f) from = Vector3.forward;
                var dir = Quaternion.Euler(0f, Offsets[round++ % Offsets.Length], 0f) * from.normalized;
                result[i] = spot + dir * spread;
            }
            return result;
        }
    }
}
