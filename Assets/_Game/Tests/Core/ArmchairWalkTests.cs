using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The thumper's eight legs by the rules the game walks them with (<see cref="LegMath"/>, <see cref="StepTurns"/>, as
    /// ProceduralLegs puts them together): hammers never pass through each other, knees never go into the arms, no leg is
    /// stretched, and the feet are seen to lift.
    /// </summary>
    public class ArmchairWalkTests
    {
        /// <summary>Its animation numbers (RobotThumperConfig: StepTime, StepStride, StepLift).</summary>
        const float StepTime = 0.14f, Stride = 0.06f, Lift = 0.085f;
        /// <summary>The model's (Tools/Blender/thumpers/armchair.py), metres: a hammer's and a shin's radius, half a thigh with its motor; an arm's roll with its blanket, a side's wall.</summary>
        const float Hammer = 0.0685f, Shin = 0.036f, Thigh = 0.048f, RollAt = 0.345f, RollHigh = 0.795f, Roll = 0.112f, Wall = 0.385f;

        sealed class Leg
        {
            public Vector3 Hip, Rest, Hint, Planted, From, To, Foot, Knee;
            public float Upper, Lower, T = -1f;
            public int Group;
            public float Length => Upper + Lower;
        }

        sealed class Walk
        {
            public readonly Leg[] Legs = Enumerable.Range(0, ArmchairSway.LegCount).Select(k =>
            {
                Vector3 hip = ArmchairSway.Hip(k), knee = ArmchairSway.Knee(k), foot = ArmchairSway.Foot(k);
                var hint = Vector3.Scale(foot - hip, new Vector3(1f, 0f, 1f)).normalized + Vector3.up;
                return new Leg { Hip = hip, Rest = foot, Planted = foot, Hint = hint, Upper = Vector3.Distance(hip, knee), Lower = Vector3.Distance(knee, foot), Group = ArmchairSway.Group(k) };
            }).ToArray();

            Vector3 m_At, m_Velocity;
            Quaternion m_Turned = Quaternion.identity;
            int m_Last = 1;

            /// <summary>A frame of ProceduralLegs.Step on a flat floor; feet and knees come out in the robot's own axes, the body off its rest by <paramref name="lean"/> and <paramref name="shift"/>.</summary>
            public void Step(float speed, float turn, float dt, Quaternion lean, Vector3 shift)
            {
                m_Turned = Quaternion.AngleAxis(turn * dt, Vector3.up) * m_Turned;
                var move = m_Turned * Vector3.forward * (speed * dt);
                m_At += move;
                m_Velocity = Vector3.Lerp(m_Velocity, move / dt, 1f - Mathf.Exp(-8f * dt));
                Vector3 Target(Leg leg) => m_At + m_Turned * leg.Rest + m_Velocity * (StepTime * 0.6f);
                bool Due(Leg leg) => leg.T < 0f && LegMath.ShouldStep(leg.Planted, Target(leg), leg.Length * Stride);
                var busy = Legs.Where(l => l.T >= 0f).ToArray();
                int may = StepTurns.May(busy.Length > 0 ? busy[0].Group : StepTurns.None, busy.Length > 0 ? busy.Max(l => l.T) : 0f, m_Last,
                    Legs.Any(l => l.Group == 0 && Due(l)), Legs.Any(l => l.Group == 1 && Due(l)));
                foreach (var leg in Legs)
                {
                    if (leg.Group == may && Due(leg)) (leg.T, leg.From, m_Last) = (0f, leg.Planted, may);
                    var foot = leg.Planted;
                    if (leg.T >= 0f)
                    {
                        leg.T += dt / Mathf.Max(0.05f, LegMath.StepTimeAt(StepTime, leg.Length, m_Velocity.magnitude));
                        foot = LegMath.Swing(leg.From, Target(leg), leg.T, Vector3.up, leg.Length * Lift);
                        if (leg.T >= 1f) (leg.T, leg.Planted) = (-1f, Target(leg));
                    }
                    leg.Foot = Quaternion.Inverse(m_Turned) * (foot - m_At);
                    leg.To = lean * leg.Hip + shift;                    // (the hip now)
                    leg.Knee = LegMath.Knee(leg.To, leg.Foot, leg.Upper, leg.Lower, leg.Hint);
                }
            }
        }

        /// <summary>The nearest two lines come, metres.</summary>
        static float Apart(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                var p = Vector3.Lerp(a, b, i / 8f);
                var way = d - c;
                float t = Mathf.Clamp01(Vector3.Dot(p - c, way) / Mathf.Max(way.sqrMagnitude, 1e-9f));
                best = Mathf.Min(best, Vector3.Distance(p, c + way * t));
            }
            return best;
        }

        static void Clear(Walk walk, Quaternion lean, Vector3 shift, string when)
        {
            for (int k = 0; k < walk.Legs.Length; k++)
            {
                var leg = walk.Legs[k];
                float reach = Vector3.Distance(leg.To, leg.Foot);
                Assert.Less(reach, leg.Length * 0.95f, $"{when}: leg {k} is stretched");
                Assert.Greater(reach, LegMath.LeastReach(leg.Upper, leg.Lower), $"{when}: leg {k} is folded under its hip");
                Assert.Greater(Mathf.Abs(leg.Knee.x), Mathf.Abs(leg.To.x), $"{when}: knee {k} bends outwards");
                // the thigh and the knee against the chair, in the chair's own axes
                for (int i = 4; i <= 10; i++)
                {
                    var p = Quaternion.Inverse(lean) * (Vector3.Lerp(leg.To, leg.Knee, i / 10f) - shift);
                    if (p.z < -0.30f || p.z > 0.43f) continue;
                    float x = p.x * Mathf.Sign(leg.Hip.x);
                    if (p.y > 0.68f) Assert.Greater(new Vector2(x - RollAt, p.y - RollHigh).magnitude, Roll + Thigh, $"{when}: thigh {k} in the arm's roll");
                    else if (p.y > 0.42f) Assert.Greater(x, Wall + Thigh - 0.005f, $"{when}: thigh {k} in the arm's side");
                }
                if (k % 4 == 3) continue;
                var next = walk.Legs[k + 1];
                Vector3 up = (leg.Knee - leg.Foot).normalized * 0.065f, nextUp = (next.Knee - next.Foot).normalized * 0.065f;
                Assert.Greater(Vector3.Distance(leg.Foot + up, next.Foot + nextUp), 2f * Hammer, $"{when}: hammers {k} and {k + 1}");
                Assert.Greater(Apart(leg.Foot + 2f * up, leg.Knee, next.Foot + 2f * nextUp, next.Knee), 2f * Shin, $"{when}: shins {k} and {k + 1}");
                Assert.Greater(Apart(leg.To, leg.Knee, next.To, next.Knee), 2f * Shin, $"{when}: thighs {k} and {k + 1}");
            }
        }

        [Test]
        public void ItShufflesWithoutTouchingItself([Values(30, 60, 200)] int fps)
        {
            foreach (var (speed, turn) in new[] { (1.2f, 0f), (2.2f, 0f), (3f, 0f), (0f, 120f), (0f, -120f), (1.2f, 60f), (1.2f, -120f) })
            {
                var walk = new Walk();
                var sway = new ArmchairSway(3f);
                float highest = 0f;
                for (int i = 1; i <= 4 * fps; i++)
                {
                    float go = Mathf.Min(1f, i / (0.4f * fps));
                    var was = walk.Legs.Select(l => l.T >= 0f).ToArray();
                    var lean = Quaternion.Euler(sway.Pitch, 0f, sway.Roll);
                    walk.Step(speed * go, turn * go, 1f / fps, lean, sway.Shift);
                    Clear(walk, lean, sway.Shift, $"{speed} m/s, {turn} deg/s, {i / (float)fps:0.00} s");
                    for (int k = 0; k < was.Length; k++)
                        if (was[k] && walk.Legs[k].T < 0f) sway.Land(walk.Legs[k].Rest);
                    sway.Step(new MachineMotion { Velocity = new Vector3(0f, 0f, speed * go), TurnRate = turn * go, Seed = 3f }, 1f / fps);
                    highest = Mathf.Max(highest, walk.Legs.Max(l => l.Foot.y));
                }
                Assert.Greater(highest, 0.065f, $"{speed} m/s, {turn} deg/s: the feet are seen to lift");
            }
        }

        [Test]
        public void ItsLegsReachTheFloorAtEveryPoseOfTheBody()
        {
            var walk = new Walk();
            void Pose(string what, float nose, float side, float up, float forward, float tuck)
            {
                var lean = Quaternion.Euler(nose, 0f, side);
                var shift = new Vector3(0f, up, forward);
                foreach (var leg in walk.Legs)
                {
                    leg.To = lean * leg.Hip + shift;
                    leg.Foot = Vector3.Lerp(leg.Rest, Vector3.zero, tuck);
                    leg.Knee = LegMath.Knee(leg.To, leg.Foot, leg.Upper, leg.Lower, leg.Hint);
                    Assert.Greater(leg.To.y, 0.055f, $"{what}: a hip's motor over the floor");
                }
                Clear(walk, lean, shift, what);
            }
            const float more = ArmchairSway.MaxLean, low = ArmchairSway.MaxSink;
            foreach (float side in new[] { -more, 0f, more })
            {
                Pose("reared up", -ArmchairSway.RearLean - more * 0.5f, side, ArmchairSway.RearLift + ArmchairSway.MaxRise, -ArmchairSway.RearBack, 0.6f * 0.45f);
                Pose("slammed down", ArmchairSway.SlamLean + more, side, -ArmchairSway.SlamSink - low, ArmchairSway.SlamForward, 0f);
                Pose("switched off", ArmchairSway.OffNod, side, -ArmchairSway.OffSink, 0f, 0f);
            }
        }
    }
}
