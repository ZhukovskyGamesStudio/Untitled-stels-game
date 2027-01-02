using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A way up by the arms as it stands in the scene: an open grate in the ceiling (<see cref="VentGrate"/>) or a crawl way up
    /// in a wall with its grille off (<see cref="VentGrille"/>). Found round a player, with the spot inside it to get to
    /// (<see cref="PullUp"/> decides when).
    /// </summary>
    public readonly struct PullUpSpot
    {
        /// <summary>The middle of the hole, on the floor one gets to; half its width.</summary>
        public Vector3 Rim { get; private init; }
        public float Half { get; private init; }
        /// <summary>Where the feet end up, and the way there from the hole (flat).</summary>
        public Vector3 Into { get; private init; }
        public Vector3 Way { get; private init; }
        /// <summary>The edge the hands hold, its middle.</summary>
        public Vector3 Edge { get; private init; }

        /// <summary>Where the hand holds the edge.</summary>
        public Vector3 Hand(bool left) => Edge + Vector3.Cross(Vector3.up, Way) * (left ? -HandsApart : HandsApart);

        const float HandsApart = 0.21f;
        /// <summary>The body that must fit at the end: its half width, and how far off its floor it is set down, metres.</summary>
        const float Wide = 0.3f, Off = 0.03f;
        /// <summary>How far round a player's hands a way up is looked for, metres.</summary>
        const float Round = 1.9f;
        /// <summary>A hole in a wall is climbed into facing it, from this close to the wall's middle, metres.</summary>
        const float WallReach = 1.0f;

        static readonly List<VentGrate> s_Grates = new();
        static readonly List<VentGrille> s_Grilles = new();
        static readonly Vector3[] s_Ways = new Vector3[4];

        /// <summary>The way up at <paramref name="feet"/> for a body looking along <paramref name="facing"/> (flat), and what E does there now.</summary>
        public static PullUpOffer At(Vector3 feet, Vector3 facing, float height, out PullUpSpot spot)
        {
            spot = default;
            ReachSearch.Near(feet + Vector3.up * height, Round, s_Grates);
            foreach (var g in s_Grates)
            {
                if (!g.Open) continue;
                var rim = g.transform.position + Vector3.up * LevelMetrics.CeilingBoard;
                var offer = PullUp.Offer(feet, height, rim, VentPlan.Res / 2f);
                if (offer != PullUpOffer.None && Aside(rim, facing, out spot)) return offer;
            }
            ReachSearch.Near(feet + Vector3.up, Round, s_Grilles);
            foreach (var g in s_Grilles)
            {
                if (!g.Off || !g.High) continue;
                var t = g.transform;
                var rim = t.position + Vector3.up * LevelMetrics.HighVentSill;
                var to = feet - t.position;
                float before = Vector3.Dot(to, t.forward), aside = Mathf.Abs(Vector3.Dot(to, t.right));
                var way = before > 0f ? -t.forward : t.forward;
                if (Mathf.Abs(before) > WallReach || aside > LevelMetrics.VentWidth / 2f || Vector3.Dot(facing, way) < 0.5f) continue;
                var offer = PullUp.Offer(new Vector3(rim.x, feet.y, rim.z), height, rim, LevelMetrics.VentWidth / 2f);
                if (offer == PullUpOffer.None || !Fits(rim)) continue;
                spot = new PullUpSpot { Rim = rim, Half = LevelMetrics.VentWidth / 2f, Into = rim + Vector3.up * Off, Way = way, Edge = rim - way * (LevelMetrics.WallThickness / 2f) };
                return offer;
            }
            return PullUpOffer.None;
        }

        /// <summary>The duct's floor beside the hole, the way one looks first: room for a crouched body on something to stand on.</summary>
        static bool Aside(Vector3 rim, Vector3 facing, out PullUpSpot spot)
        {
            (s_Ways[0], s_Ways[1], s_Ways[2], s_Ways[3]) = (Vector3.right, Vector3.left, Vector3.forward, Vector3.back);
            System.Array.Sort(s_Ways, (a, b) => Vector3.Dot(b, facing).CompareTo(Vector3.Dot(a, facing)));
            float half = VentPlan.Res / 2f;
            for (float far = half + 0.45f; far > half + 0.2f; far -= 0.1f)
                foreach (var way in s_Ways)
                {
                    var into = rim + way * far;
                    if (!Fits(into) || !Physics.Raycast(into + Vector3.up * 0.4f, Vector3.down, 0.6f, LevelMetrics.BodyMask & ~LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore)) continue;
                    spot = new PullUpSpot { Rim = rim, Half = half, Into = into + Vector3.up * Off, Way = way, Edge = rim + way * half };
                    return true;
                }
            spot = default;
            return false;
        }

        static bool Fits(Vector3 floor) =>
            !Physics.CheckCapsule(floor + Vector3.up * (Wide + 0.08f), floor + Vector3.up * (PlayerController.CrouchHeight - Wide), Wide,
                LevelMetrics.BodyMask & ~LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore);

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Grates.Clear();
            s_Grilles.Clear();
        }
    }
}
