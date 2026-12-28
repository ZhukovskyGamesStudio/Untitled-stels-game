using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What a robot that carries players is doing with a body (pure, unit tested).</summary>
    public enum HaulStep : byte { None, Fetch, Lift, Carry, Put }

    /// <summary>The steps of carrying a knocked-out player away (pure): walk to the body, take it by an ankle, drag it away, let it go.</summary>
    public static class HaulRules
    {
        /// <summary>How close to the body it stops to lift it, metres.</summary>
        public const float Reach = 1.4f;
        /// <summary>How close to the place it puts the body down, metres.</summary>
        public const float PutReach = 1.3f;

        /// <summary>
        /// The next step. <paramref name="liftable"/>: the body lies free; <paramref name="held"/>: this robot drags it;
        /// <paramref name="near"/>: at the body (fetching) or at the place (carrying); <paramref name="timeUp"/>: the lift or
        /// the put-down has taken its time; <paramref name="stalled"/>: walking to the body or to the place it has got no
        /// nearer for a while (<see cref="HaulProgress"/>). None: it gives up (the body is gone, freed or taken — or its way
        /// is blocked: a body it drags it lets fall where it stands, see the 2026-12-18 co-op playtest, where a guard stood
        /// for good half way with a player on its back, deaf to everything else).
        /// </summary>
        public static HaulStep Next(HaulStep step, bool liftable, bool held, bool near, bool timeUp, bool stalled = false) => step switch
        {
            HaulStep.Fetch => !liftable || stalled ? HaulStep.None : near ? HaulStep.Lift : HaulStep.Fetch,
            HaulStep.Lift => !liftable ? HaulStep.None : timeUp ? HaulStep.Carry : HaulStep.Lift,
            HaulStep.Carry => !held || stalled ? HaulStep.None : near ? HaulStep.Put : HaulStep.Carry,
            HaulStep.Put => !held ? HaulStep.None : timeUp ? HaulStep.None : HaulStep.Put,
            _ => HaulStep.None,
        };

        /// <summary>Where a kind takes its bodies: the nurse to a bed of her bay, another renegade to its lair, the servants to the prison.</summary>
        public static CaptiveKind PlaceOf(RobotKind kind) =>
            RobotRoster.KeepsBay(kind) ? CaptiveKind.Ward : RobotRoster.FactionOf(kind) == Faction.Renegade ? CaptiveKind.Lair : CaptiveKind.Prison;

        /// <summary>A bed counts as taken when a sleeper lies this near it, metres.</summary>
        public const float BedTaken = 0.8f;
        /// <summary>A taken bed is as good as a free one this much farther (squared metres: 50 m) — less than a bed on another floor.</summary>
        const float TakenPenalty = 2500f;

        /// <summary>How high over a hospital bed's pivot a sleeper lies, metres.</summary>
        public const float BedHeight = 0.6f;

        /// <summary>A bed a nurse works by: a hospital's, or a clinic's recovery recliner.</summary>
        public static bool IsBed(PropKind kind) => kind is PropKind.HospitalBed or PropKind.RecoveryRecliner;

        /// <summary>
        /// The nearest hospital bed to <paramref name="from"/> (where a sleeper lies on it) — in a dental or eye clinic,
        /// which keeps no overnight beds, its recovery recliner —, or null in a house without either;
        /// a bed one of <paramref name="sleepers"/> already lies on only when no other is left. The bed of the cheat's
        /// ward (<see cref="NurseWard"/>), once it stands, is one of them.
        /// </summary>
        public static Vector3? NearestBed(LevelLayout l, Vector3 from, IReadOnlyList<Vector3> sleepers = null)
        {
            Vector3? best = null;
            float bestDistance = float.MaxValue;
            foreach (var p in l.Props)
                if (IsBed(p.Kind)) Weigh(p.Position);
            if (l.Ward.width > 0f) Weigh(NurseWard.Bed(l.Ward, l.WardY));
            return best;

            void Weigh(Vector3 bed)
            {
                float d = (bed - from).sqrMagnitude + (LevelLayout.FloorOf(bed.y) != LevelLayout.FloorOf(from.y) ? 10000f : 0f);
                var lies = bed + Vector3.up * BedHeight;
                if (sleepers != null)
                    foreach (var s in sleepers)
                        if ((s - lies).sqrMagnitude < BedTaken * BedTaken) { d += TakenPenalty; break; }
                if (d < bestDistance) { bestDistance = d; best = lies; }
            }
        }
    }

    /// <summary>
    /// Whether a carrier walking to a body or to its place is getting anywhere (pure): it has to come
    /// <see cref="Gain"/> metres nearer than ever before within the give-up time, or it is stalled (a locked door, a crowd,
    /// a way the navmesh cannot finish).
    /// </summary>
    public sealed class HaulProgress
    {
        /// <summary>How much nearer counts as progress, metres.</summary>
        public const float Gain = 0.5f;

        float m_Best = float.MaxValue, m_Since;

        /// <summary>A new leg of the haul starts now.</summary>
        public void Restart(float now)
        {
            m_Best = float.MaxValue;
            m_Since = now;
        }

        /// <summary>It goes another way now, this long: progress is measured on that one, and the time it has stood goes on.</summary>
        public void Reroute(float distance) => m_Best = distance;

        /// <summary>One frame <paramref name="distance"/> from the goal; true once it has got no nearer for <paramref name="after"/> seconds (0: never).</summary>
        public bool Stalled(float distance, float now, float after)
        {
            if (distance < m_Best - Gain)
            {
                m_Best = distance;
                m_Since = now;
                return false;
            }
            return after > 0f && now - m_Since >= after;
        }
    }
}
