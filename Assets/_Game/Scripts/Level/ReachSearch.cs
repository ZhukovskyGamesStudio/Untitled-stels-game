using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The one rule a hand target is found by: on the player's floor, in reach (flat), looked at, no wall between.</summary>
    public static class ReachSearch
    {
        /// <summary>How far above or below a standing player's middle (<see cref="Middle"/> over the feet) such a thing may be.</summary>
        public const float Band = 1.7f;
        /// <summary>A standing player's middle over the feet.</summary>
        public const float Middle = 0.9f;

        /// <summary>
        /// The nearest of <paramref name="all"/> a player standing at <paramref name="player"/> (the feet) can work at with
        /// hands at <paramref name="hands"/>, within <paramref name="reach"/> and the thing's own reach, and — with
        /// <paramref name="aim"/> — under the crosshair, passing <paramref name="also"/> if given; null if none.
        /// </summary>
        public static T Nearest<T>(IReadOnlyList<T> all, Vector3 player, Vector3 hands, float reach, Aim? aim, System.Func<T, bool> also = null) where T : Component, IReachTarget
        {
            T best = null;
            float bestD = reach;
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i];
                if (t == null) continue;
                var p = t.ReachPoint;
                if (Mathf.Abs(player.y + Middle - p.y) > Band) continue;
                var to = p - player;
                to.y = 0f;
                float d = to.magnitude;
                // (the distance first: most of a house's targets are far, and asking them whether they can be used costs more)
                if (d > bestD || d > t.MaxReach || !t.CanReach(player) || (also != null && !also(t))) continue;
                if (aim.HasValue)
                {
                    var (a, b, r) = t.AimSpan;
                    if (!aim.Value.At(a, b, r)) continue;
                }
                var into = t.HandsTo;
                if (into.HasValue && !Perception.ReachClear(hands, into.Value, t.ReachRoot)) continue;
                best = t;
                bestD = d;
            }
            return best;
        }
    }
}
