using System;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Enemies
{
    /// <summary>
    /// The geometry of a robot that is a tripod (the listener: a tape recorder on a surveyor's tripod, a microphone on a boom over it; pure). Its
    /// three legs hinge on a crown under the head and bend at the knee, and the shoe draws out of the shin on its
    /// rod. How it props itself on them is <see cref="BraceLegs"/>. The model's sizes and the boom's limits are
    /// Tools/Blender/listeners/recorder.py's (LEG, OUT, HINGE, CROWN, JOINT, THIGH, BACK, DOWN, LEANS), which checks that nothing goes into
    /// anything within them: keep them equal.
    /// </summary>
    public static class TripodGait
    {
        /// <summary>A leg from its hinge under the head to its knee, from the knee to its foot, and how far its shoe draws out of the shin, metres.</summary>
        public const float Thigh = 0.62f, Shin = 0.66f, ShoeOut = 0.42f;
        /// <summary>The nearest a foot comes to the head's joint on its way, its knee folded as far as it goes.</summary>
        public const float Folded = 0.7f;
        /// <summary>The nearest to the head's joint a foot stands (its knee bent), and the farthest (straight, drawn out).</summary>
        public const float Shortest = 0.8f, Longest = Thigh + Shin + ShoeOut;
        /// <summary>The farthest a leg leans from straight under the head, degrees: beyond it goes into the recorder.</summary>
        public const float MaxLean = 62f;
        /// <summary>The hinges sit this far from the head's axis.</summary>
        public const float HingeRadius = 0.05f;
        /// <summary>The head (the hub the legs hinge on) in the model: over the origin with the legs hanging straight down (their feet under the origin).</summary>
        public static readonly Vector3 Crown = new(0f, 1f, 0f);
        /// <summary>The joint the microphone's boom swings on, over the head.</summary>
        public static readonly Vector3 BoomJoint = new(0f, 1.42f, 0f);

        /// <summary>
        /// The knee of a leg from its hinge to its foot (<paramref name="leg"/>): bent up and outwards (<paramref name="outward"/> — the hinge's side), the shoe
        /// drawn out as far as the thigh would else go over <see cref="MaxLean"/> from the body's down, or the knee turned aside.
        /// Gives the knee from the hinge, how far the shoe is out, and the way it is bent, square to the leg.
        /// </summary>
        public static Vector3 Knee(Vector3 leg, Vector3 up, Vector3 outward, out float drawn, out Vector3 bent)
        {
            float d = Mathf.Clamp(leg.magnitude, 0.2f, Longest);
            var along = leg.normalized;
            float lean = Vector3.Angle(along, -up) * Mathf.Deg2Rad, most = MaxLean * Mathf.Deg2Rad;
            float bend = Mathf.Clamp(most - lean, 0.07f, 0.6f);
            float shin = Mathf.Clamp(Mathf.Sqrt(Thigh * Thigh + d * d - 2f * Thigh * d * Mathf.Cos(bend)), Shin, Shin + ShoeOut);
            drawn = shin - Shin;
            float cos = Mathf.Clamp((Thigh * Thigh + d * d - shin * shin) / (2f * Thigh * d), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
            bent = Vector3.ProjectOnPlane(up + outward, along);
            if (bent.sqrMagnitude < 1e-6f) bent = Vector3.ProjectOnPlane(outward, along);
            bent = bent.normalized;
            float tilt = sin * Mathf.Sin(lean);
            if (tilt > 1e-3f)
            {
                float aside = Mathf.Acos(Mathf.Clamp((cos * Mathf.Cos(lean) - Mathf.Cos(most + 0.1f)) / tilt, -1f, 1f));
                bent = BraceLegs.About(bent, along, aside * Mathf.Rad2Deg);
            }
            return (along * cos + bent * sin) * Thigh;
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

        /// <summary>Switched off: the feet slide out this far, the head comes down to this height over the floor, the boom hangs this many degrees down from its rest (within <see cref="StrikeDown"/>).</summary>
        public const float SlumpSpread = 1.13f, SlumpHeight = 0.6f, Droop = 70f;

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

    /// <summary>How a tripod robot props itself along (RobotTraits.Tripod; the listener: <see cref="BraceLegs"/>, <see cref="BraceWay"/>).</summary>
    [Serializable]
    public class TripodSettings
    {
        [Tooltip("Standing, its legs lean out this much, degrees from straight under it.")]
        [SerializeField] internal float Stance = 30f;
        [Tooltip("A foot is in the air this long at the reference speed, seconds.")]
        [SerializeField] internal float StepTime = 0.45f;
        [Tooltip("A foot takes the body's weight, or gives it up, in this long at the reference speed, seconds: the pull the body moves by.")]
        [SerializeField] internal float PushTime = 0.25f;
        [Tooltip("The speed the times of a step are for, m/s, and how many times quicker it steps at most.")]
        [SerializeField] internal float ReferenceSpeed = 1f;
        [SerializeField] internal float Quickest = 1.6f;
        [Tooltip("Each foot carries the body this much farther than the one before, metres.")]
        public float Stride = 0.8f;
        [Tooltip("How far off the surfaces a foot swings, as a share of its leg.")]
        [SerializeField] internal float Lift = 0.35f;
        [Tooltip("How much the body sinks for each foot that does not carry it, metres.")]
        [SerializeField] internal float Sway = 0.05f;
        [Tooltip("How softly the body follows its feet, seconds.")]
        [SerializeField] internal float Ease = 0.09f;
        [Tooltip("How much a leg prefers a surface the others do not stand on (0 — not at all).")]
        [SerializeField] internal float Brace = 0.8f;
        [Tooltip("How fast it goes up and down between the floor and the ceiling, m/s.")]
        public float ClimbSpeed = 0.55f;
        [Tooltip("It goes this long one way up — on the floor, on its side, under the ceiling — before it changes, seconds.")]
        [SerializeField] internal float LaneMin = 5f;
        [SerializeField] internal float LaneMax = 11f;
        [Tooltip("How often it takes to the ceiling, and to the walls, of its changes.")]
        [SerializeField] internal float CeilingShare = 0.45f;
        [SerializeField] internal float WallShare = 0.3f;
        [Tooltip("Its prey this near, it is not on its side: it strikes from the floor or from above, metres.")]
        public float NearPrey = 3f;
    }
}
