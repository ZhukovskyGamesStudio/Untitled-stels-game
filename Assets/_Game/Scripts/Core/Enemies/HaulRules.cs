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
        /// the put-down has taken its time. None: it gives up (the body is gone, freed or taken).
        /// </summary>
        public static HaulStep Next(HaulStep step, bool liftable, bool held, bool near, bool timeUp) => step switch
        {
            HaulStep.Fetch => !liftable ? HaulStep.None : near ? HaulStep.Lift : HaulStep.Fetch,
            HaulStep.Lift => !liftable ? HaulStep.None : timeUp ? HaulStep.Carry : HaulStep.Lift,
            HaulStep.Carry => !held ? HaulStep.None : near ? HaulStep.Put : HaulStep.Carry,
            HaulStep.Put => !held ? HaulStep.None : timeUp ? HaulStep.None : HaulStep.Put,
            _ => HaulStep.None,
        };

        /// <summary>Where a kind takes its bodies: the nurse to a hospital bed, a renegade to its lair, the servants to the prison.</summary>
        public static CaptiveKind PlaceOf(RobotKind kind) =>
            kind == RobotKind.Nurse ? CaptiveKind.Ward : RobotRoster.FactionOf(kind) == Faction.Renegade ? CaptiveKind.Lair : CaptiveKind.Prison;

        /// <summary>How high over a hospital bed's pivot a sleeper lies, metres.</summary>
        public const float BedHeight = 0.6f;

        /// <summary>The nearest hospital bed to <paramref name="from"/> (where a sleeper lies on it) — in a dental or eye clinic, which keeps no
        /// overnight beds, its recovery recliner —, or null in a house without either.</summary>
        public static Vector3? NearestBed(LevelLayout l, Vector3 from)
        {
            Vector3? best = null;
            float bestDistance = float.MaxValue;
            foreach (var p in l.Props)
            {
                if (p.Kind is not (PropKind.HospitalBed or PropKind.RecoveryRecliner)) continue;
                float d = (p.Position - from).sqrMagnitude + (LevelLayout.FloorOf(p.Position.y) != LevelLayout.FloorOf(from.y) ? 10000f : 0f);
                if (d < bestDistance) { bestDistance = d; best = p.Position + Vector3.up * BedHeight; }
            }
            return best;
        }
    }
}
