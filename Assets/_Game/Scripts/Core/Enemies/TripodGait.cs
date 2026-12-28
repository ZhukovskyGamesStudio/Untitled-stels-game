using System;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Enemies
{
    /// <summary>What a tripod robot's walk is doing (<see cref="TripodWalk"/>).</summary>
    public enum TripodPhase : byte { Standing, Folding, Turning, Spreading }

    /// <summary>
    /// The geometry of a robot that is a tripod (the listener: a tape recorder on a tripod, a microphone on a boom over it; pure). Its three feet stand
    /// on a circle round its centre, at 120° to one another; one of them is planted (the pivot). The whole pose follows from
    /// two points — the centre and the planted foot: the nearer the centre is to that foot, the closer the legs are drawn
    /// together and the higher the head stands (the legs do not change their length), like a tripod being folded to be put
    /// into its case. The model's sizes and the boom's limits are Tools/Blender/listeners/recorder.py's (LEG, HINGE, CROWN, JOINT, BACK,
    /// DOWN, SPREADS), which checks that nothing goes into anything within them: keep them equal.
    /// </summary>
    public static class TripodGait
    {
        /// <summary>A leg from its hinge under the head to its foot, metres.</summary>
        public const float LegLength = 1f;
        /// <summary>The hinges sit this far from the head's axis.</summary>
        public const float HingeRadius = 0.05f;
        /// <summary>The head (the hub the legs hinge on) in the model: over the origin with the legs hanging straight down.</summary>
        public static readonly Vector3 Crown = new(0f, LegLength, 0f);
        /// <summary>The joint the microphone's boom swings on, over the head.</summary>
        public static readonly Vector3 BoomJoint = new(0f, LegLength + 0.42f, 0f);

        /// <summary>How high the head stands when the feet are <paramref name="spread"/> from the centre.</summary>
        public static float CrownHeight(float spread)
        {
            float out_ = Mathf.Clamp(spread - HingeRadius, 0f, LegLength * 0.98f);
            return Mathf.Sqrt(LegLength * LegLength - out_ * out_);
        }

        /// <summary>The unit vector of the ground plane at <paramref name="degrees"/> (0 = +Z, clockwise seen from above, like a yaw).</summary>
        public static Vector3 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>The yaw of a flat direction, degrees.</summary>
        public static float AngleOf(Vector3 flat) => Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;

        /// <summary>
        /// The three feet for a centre and its planted foot: the planted one first, the two others the same distance from
        /// the centre at ±120° to it. With the centre on the planted foot (legs drawn together) they all meet there;
        /// <paramref name="heading"/> then says which way the planted foot lies (a flat direction).
        /// </summary>
        public static void Feet(Vector3 centre, Vector3 planted, Vector3 heading, Vector3[] feet)
        {
            var to = planted - centre;
            to.y = 0f;
            float spread = to.magnitude;
            var dir = spread > 1e-4f ? to / spread : heading.sqrMagnitude > 1e-6f ? heading.normalized : Vector3.forward;
            float a = AngleOf(dir);
            feet[0] = centre + dir * spread;
            feet[1] = centre + Dir(a + 120f) * spread;
            feet[2] = centre + Dir(a - 120f) * spread;
        }

        /// <summary>The foot nearest to <paramref name="goal"/> among those <paramref name="allowed"/> lets through (−1: none).</summary>
        public static int NearestFoot(Vector3[] feet, Vector3 goal, Func<Vector3, bool> allowed = null)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < feet.Length; i++)
            {
                var d = feet[i] - goal;
                d.y = 0f;
                if (d.sqrMagnitude >= bestD || allowed != null && !allowed(feet[i])) continue;
                bestD = d.sqrMagnitude;
                best = i;
            }
            return best;
        }

        /// <summary>
        /// Which leg goes to which foot so that no leg jumps: the order of <paramref name="feet"/> (a permutation written
        /// into <paramref name="order"/>: leg i stands on feet[order[i]]) that moves the legs least from where they stand
        /// (<paramref name="legs"/>). The planted foot changes from one foot of the triangle to another: the legs stay.
        /// </summary>
        public static void Assign(Vector3[] legs, Vector3[] feet, int[] order)
        {
            float best = float.MaxValue;
            for (int p = 0; p < 6; p++)
            {
                var (a, b, c) = Orders[p];
                float d = FlatMath.SqrDistance(legs[0], feet[a]) + FlatMath.SqrDistance(legs[1], feet[b]) + FlatMath.SqrDistance(legs[2], feet[c]);
                if (d >= best) continue;
                best = d;
                order[0] = a; order[1] = b; order[2] = c;
            }
        }

        static readonly (int, int, int)[] Orders = { (0, 1, 2), (0, 2, 1), (1, 0, 2), (1, 2, 0), (2, 0, 1), (2, 1, 0) };

        /// <summary>
        /// The microphone's boom during a strike, <paramref name="t"/> 0..1: it winds back, whips forward and down, and
        /// comes back up. Degrees of pitch from its rest (positive: forward and down).
        /// </summary>
        public static float StrikePitch(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < WindUp) return -StrikeBack * Mathf.SmoothStep(0f, 1f, t / WindUp);
            if (t < StrikeHit) return Mathf.Lerp(-StrikeBack, StrikeDown, Mathf.SmoothStep(0f, 1f, (t - WindUp) / (StrikeHit - WindUp)));
            return StrikeDown * (1f - Mathf.SmoothStep(0f, 1f, (t - StrikeHit) / (1f - StrikeHit)));
        }

        /// <summary>The boom's holder spins about the stand as it strikes: degrees of yaw at <paramref name="t"/> (a full turn by the hit, then on to rest).</summary>
        public static float StrikeSpin(float t)
        {
            t = Mathf.Clamp01(t);
            return t < StrikeHit ? 360f * Mathf.SmoothStep(0f, 1f, t / StrikeHit) : 360f;
        }

        /// <summary>Switched off: the feet slide out to this share of a leg's length, the boom hangs this many degrees down from its rest (within <see cref="StrikeDown"/>).</summary>
        public const float SlumpSpread = 0.86f, Droop = 70f;

        /// <summary>
        /// Which way the crown is turned for its hinges (at <paramref name="hinges"/> degrees round it) to lie over the feet, so
        /// that every leg hangs straight out; <paramref name="was"/> if the feet say nothing.
        /// </summary>
        public static float CrownYaw(Vector3 centre, Vector3[] feet, float[] hinges, float was)
        {
            var sum = Vector3.zero;
            for (int i = 0; i < feet.Length; i++)
            {
                var to = feet[i] - centre;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) sum += Dir(AngleOf(to) - hinges[i]);
            }
            return sum.sqrMagnitude > 0.25f ? AngleOf(sum) : was;
        }

        /// <summary>The strike: wound back by here, lands here (shares of its time); how far back and down it swings, degrees.</summary>
        public const float WindUp = 0.3f, StrikeHit = 0.55f, StrikeBack = 35f, StrikeDown = 75f;
    }

    /// <summary>
    /// The weight of the listener's boom (pure: a state stepped by time): it nods as the head rises and sinks with a step,
    /// carries the blow (<see cref="TripodGait.StrikePitch"/>), and switched off falls from wherever it was onto its stop,
    /// where it jumps and lies.
    /// </summary>
    public sealed class TripodBoom
    {
        /// <summary>The most it nods, degrees.</summary>
        public const float MaxNod = 5f;
        const float Falls = 270f, Bounces = 0.32f, Lifts = 140f, Swings = 9f, Settles = 0.16f, Lags = 40f, LongestStep = 1f / 60f;

        float m_Hang, m_HangRate, m_Nod, m_NodRate, m_Rise, m_Blow;

        /// <summary>Degrees down from its rest, within <see cref="TripodGait.StrikeBack"/> up and <see cref="TripodGait.StrikeDown"/> down.</summary>
        public float Pitch { get; private set; }
        /// <summary>It lies on its stop, switched off.</summary>
        public bool Lies { get; private set; }

        /// <summary><paramref name="rise"/>: how fast the head goes up, m/s; <paramref name="blow"/>: the strike's pitch now, degrees.</summary>
        public void Step(bool off, float rise, float blow, float dt)
        {
            if (dt <= 0f) return;
            if (off)
            {
                m_Hang += m_Blow; // (a blow cut short: it falls from there)
                blow = 0f;
            }
            m_Blow = blow;
            m_NodRate += Mathf.Clamp(rise - m_Rise, -1f, 1f) * Lags;
            m_Rise = rise;
            for (float left = dt; left > 0f; left -= LongestStep) Live(off, Mathf.Min(left, LongestStep));
            Lies = off && m_HangRate == 0f && m_Hang == TripodGait.Droop && m_Nod == 0f;
            Pitch = Mathf.Clamp(m_Hang + m_Nod + m_Blow, -TripodGait.StrikeBack, TripodGait.StrikeDown);
        }

        void Live(bool off, float dt)
        {
            m_NodRate -= (m_Nod * Swings * Swings + m_NodRate * 2f * Settles * Swings) * dt;
            m_Nod = Mathf.Clamp(m_Nod + m_NodRate * dt, -MaxNod, MaxNod);
            if (Mathf.Abs(m_Nod) < 0.02f && Mathf.Abs(m_NodRate) < 0.2f) m_Nod = m_NodRate = 0f;
            if (!off)
            {
                // lifted: slowly at first, slower again as it comes to its place
                m_HangRate = Mathf.MoveTowards(m_HangRate, Mathf.Clamp(-m_Hang * 5f, -Lifts, Lifts), 500f * dt);
                m_Hang += m_HangRate * dt;
                if (Mathf.Abs(m_Hang) < 0.02f && Mathf.Abs(m_HangRate) < 0.5f) m_Hang = m_HangRate = 0f;
                return;
            }
            if (m_Hang > TripodGait.Droop)
            {
                m_HangRate = 0f;
                m_Hang = Mathf.MoveTowards(m_Hang, TripodGait.Droop, 30f * dt);
                return;
            }
            if (m_HangRate == 0f && m_Hang == TripodGait.Droop) return;
            m_HangRate += Falls * dt;
            m_Hang += m_HangRate * dt;
            if (m_Hang < TripodGait.Droop) return;
            m_Hang = TripodGait.Droop;
            m_HangRate = m_HangRate * Bounces < 8f ? 0f : -m_HangRate * Bounces;
        }
    }

    /// <summary>How a tripod robot walks (RobotTraits.Tripod; the listener).</summary>
    [Serializable]
    public class TripodSettings
    {
        [Tooltip("Standing, its feet are this far from its centre, metres.")]
        public float Spread = 0.55f;
        [Tooltip("Legs drawn together, the centre is this near the planted foot, metres.")]
        [SerializeField] internal float Fold = 0.1f;
        [Tooltip("How fast it turns about the planted foot at the reference speed, degrees a second.")]
        public float TurnRate = 220f;
        [Tooltip("The speed the turn rate is for, m/s: faster on the move, it turns faster too.")]
        [SerializeField] internal float ReferenceSpeed = 1.5f;
        [Tooltip("Folding and spreading, its centre moves this many times its travel speed (the turns in between take time too).")]
        [SerializeField] internal float Pace = 1.6f;
        [Tooltip("It starts a new step only when what is left of its way is longer than this, metres.")]
        public float WorthAStep = 0.5f;
    }

    /// <summary>
    /// The walk of a tripod (pure; the server runs it, <see cref="RobotController"/>). To move it picks the foot nearest to
    /// where it is going and plants it; draws its legs together onto that foot (its centre slides to it and the head
    /// rises); turns about the foot to face where it goes; spreads its legs again — its centre now a whole spread beyond
    /// the foot. And again. While it is told not to move it stands exactly as it is, even with its legs half drawn.
    /// </summary>
    public sealed class TripodWalk
    {
        public TripodPhase Phase { get; private set; }
        /// <summary>The robot's centre on the floor.</summary>
        public Vector3 Centre { get; private set; }
        /// <summary>The planted foot.</summary>
        public Vector3 Pivot { get; private set; }

        float m_Angle, m_Radius, m_TargetAngle;
        readonly Vector3[] m_Feet = new Vector3[3];

        public TripodWalk(Vector3 centre, float yaw, float spread)
        {
            Centre = centre;
            Pivot = centre + TripodGait.Dir(yaw) * spread;
            m_Radius = spread;
            m_Angle = yaw + 180f;
        }

        /// <summary>How far the centre is from the planted foot now.</summary>
        public float Spread => m_Radius;

        /// <summary>
        /// One frame. <paramref name="wants"/>: it has somewhere to go and may move; <paramref name="goal"/>: the next
        /// point of its way; <paramref name="speed"/>: how fast it travels. <paramref name="clear"/>: its centre can pass
        /// straight from one point to another (the navmesh). Returns true if it moved.
        /// </summary>
        public bool Tick(bool wants, Vector3 goal, float speed, float dt, TripodSettings s, Func<Vector3, Vector3, bool> clear)
        {
            if (!wants || speed <= 0f || dt <= 0f) return false; // it stands as it is, whatever it was in the middle of
            float lin = speed * s.Pace * dt;
            switch (Phase)
            {
                case TripodPhase.Standing:
                {
                    TripodGait.Feet(Centre, Pivot, TripodGait.Dir(m_Angle + 180f), m_Feet);
                    var from = Centre;
                    int foot = TripodGait.NearestFoot(m_Feet, goal, f => clear == null || clear(from, f));
                    if (foot < 0) return false; // hemmed in: it waits
                    Pivot = new Vector3(m_Feet[foot].x, Centre.y, m_Feet[foot].z);
                    var back = Centre - Pivot;
                    back.y = 0f;
                    m_Radius = back.magnitude;
                    m_Angle = m_Radius > 1e-4f ? TripodGait.AngleOf(back) : m_Angle;
                    Phase = TripodPhase.Folding;
                    break;
                }
                case TripodPhase.Folding:
                    m_Radius = Mathf.MoveTowards(m_Radius, s.Fold, lin);
                    if (m_Radius <= s.Fold + 1e-4f)
                    {
                        m_TargetAngle = PickWay(goal, s, clear);
                        Phase = TripodPhase.Turning;
                    }
                    break;
                case TripodPhase.Turning:
                    m_Angle = Mathf.MoveTowardsAngle(m_Angle, m_TargetAngle, s.TurnRate * Mathf.Max(speed / Mathf.Max(s.ReferenceSpeed, 0.1f), 0.2f) * dt);
                    if (Mathf.Abs(Mathf.DeltaAngle(m_Angle, m_TargetAngle)) < 0.5f)
                    {
                        m_Angle = m_TargetAngle;
                        Phase = TripodPhase.Spreading;
                    }
                    break;
                case TripodPhase.Spreading:
                    m_Radius = Mathf.MoveTowards(m_Radius, s.Spread, lin);
                    if (m_Radius >= s.Spread - 1e-4f) Phase = TripodPhase.Standing;
                    break;
            }
            Centre = Pivot + TripodGait.Dir(m_Angle) * m_Radius;
            return true;
        }

        /// <summary>
        /// Which way from the planted foot it spreads: towards the goal, or — a wall there — the nearest way to that its
        /// centre can go a whole spread; none: back where it came from.
        /// </summary>
        float PickWay(Vector3 goal, TripodSettings s, Func<Vector3, Vector3, bool> clear)
        {
            var to = goal - Pivot;
            to.y = 0f;
            float want = to.magnitude > s.Fold ? TripodGait.AngleOf(to) : m_Angle + 180f;
            if (clear == null) return want;
            for (int step = 0; step <= 7; step++)
                foreach (float side in Sides)
                {
                    if (step == 0 && side < 0f) continue;
                    float a = want + side * step * 25f;
                    if (clear(Pivot, Pivot + TripodGait.Dir(a) * s.Spread)) return a;
                }
            return m_Angle;
        }

        static readonly float[] Sides = { 1f, -1f };
    }
}
