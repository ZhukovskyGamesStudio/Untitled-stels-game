using System;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The repairman's steps over <see cref="LegMath"/> with the model's joints (<see cref="ToolboxLife"/>) and the numbers of its
    /// animation settings, stepped as <c>ProceduralLegs</c> steps them: legs never meet, the knees keep clear of the lamp's
    /// foot and of the arm's, on the flat every foot is in reach.
    /// </summary>
    public class RepairmanGaitTests
    {
        /// <summary>RobotRepairmanConfig's AnimationSettings: of a leg's length, seconds, of a leg's length.</summary>
        const float StepStride = 0.13f, StepTime = 0.09f, StepLift = 0.07f;

        const float Step = 1f / 60f;

        sealed class Walk
        {
            readonly ToolboxLife m_Life = new(1f);
            readonly Vector3[] m_Planted = new Vector3[4], m_From = new Vector3[4], m_To = new Vector3[4];
            readonly float[] m_StepT = { -1f, -1f, -1f, -1f };
            readonly Func<float, float> m_Floor;
            readonly float m_Length = ToolboxLife.Thigh + ToolboxLife.Shin;
            float m_Z;

            public readonly Vector3[] Hips = new Vector3[4], Knees = new Vector3[4], Feet = new Vector3[4];
            public Quaternion Lean;
            public Vector3 Shift;
            public int Steps;

            public Walk(Func<float, float> floor)
            {
                m_Floor = floor;
                for (int i = 0; i < 4; i++) m_Planted[i] = OnFloor(ToolboxLife.Foot(i));
            }

            Vector3 OnFloor(Vector3 at) => new(at.x, m_Floor(at.z), at.z);

            /// <summary>A frame at <paramref name="speed"/>; <paramref name="body"/> is where the robot's own floor is.</summary>
            public void Go(float speed, Func<float, float> body, float dt)
            {
                m_Z += speed * dt;
                var root = new Vector3(0f, body(m_Z), m_Z);
                for (int i = 0; i < 4; i++) m_Life.Stands(i, (m_StepT[i] >= 0f ? m_To[i] : m_Planted[i]) - root);
                m_Life.Step(new MachineMotion { Velocity = new Vector3(0f, 0f, speed) }, dt);
                (Lean, Shift) = (Quaternion.Euler(m_Life.Pitch, 0f, m_Life.Roll), m_Life.Shift);
                var lead = Vector3.forward * (speed * StepTime * 0.6f);
                for (int i = 0; i < 4; i++)
                {
                    bool may = true;
                    for (int j = 0; j < 4; j++) may &= m_StepT[j] < 0f || ToolboxLife.Group(j) == ToolboxLife.Group(i);
                    var target = m_To[i] = OnFloor(root + ToolboxLife.Foot(i)) + lead;
                    if (m_StepT[i] < 0f && may && LegMath.ShouldStep(m_Planted[i], target, m_Length * StepStride)) (m_StepT[i], m_From[i]) = (0f, m_Planted[i]);
                    var foot = m_Planted[i];
                    if (m_StepT[i] >= 0f)
                    {
                        m_StepT[i] += dt / Mathf.Max(0.05f, LegMath.StepTimeAt(StepTime, m_Length, Mathf.Abs(speed)));
                        foot = LegMath.Swing(m_From[i], target, m_StepT[i], Vector3.up, m_Length * StepLift);
                        if (m_StepT[i] >= 1f) (m_Planted[i], m_StepT[i], Steps) = (target, -1f, Steps + 1);
                    }
                    Feet[i] = foot;
                    Hips[i] = root + Shift + Lean * ToolboxLife.Hip(i);
                    Knees[i] = LegMath.Knee(Hips[i], foot, ToolboxLife.Thigh, ToolboxLife.Shin, ToolboxLife.Knee(i) - ToolboxLife.Hip(i));
                }
                Root = root;
            }

            public Vector3 Root;
            public Vector3 OfBody(Vector3 p) => Root + Shift + Lean * p;
        }

        /// <summary>How near two straight pieces come to each other.</summary>
        static float Apart(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float least = float.MaxValue;
            for (int i = 0; i <= 20; i++)
            {
                var p = Vector3.Lerp(a, b, i / 20f);
                float t = Mathf.Clamp01(Vector3.Dot(p - c, d - c) / (d - c).sqrMagnitude);
                least = Mathf.Min(least, Vector3.Distance(p, Vector3.Lerp(c, d, t)));
            }
            return least;
        }

        /// <summary>No leg near another, its lamp's or its arm's foot: metres between their middle lines.</summary>
        static void KeepsClear(Walk walk, bool thighsToo = true)
        {
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    Assert.Greater(Mathf.Min(Apart(walk.Knees[i], walk.Feet[i], walk.Knees[j], walk.Feet[j]), Apart(walk.Hips[i], walk.Knees[i], walk.Hips[j], walk.Knees[j])), 0.10f, $"legs {i} and {j}");
            // (the lamp's post and lower link on the right, the arm's upper link on the left)
            Vector3 lamp = walk.OfBody(ToolboxLife.LampFoot), lampUp = walk.OfBody(ToolboxLife.LampElbow), arm = walk.OfBody(ToolboxLife.Shoulder), armUp = walk.OfBody(ToolboxLife.Elbow);
            for (int i = 0; i < 4; i++)
            {
                var (from, to) = i % 2 == 0 ? (lamp, lampUp) : (arm, armUp);
                Assert.Greater(Vector3.Distance(walk.Knees[i], from), 0.09f, $"knee {i} and what stands on its side");
                if (thighsToo) Assert.Greater(Apart(walk.Hips[i], walk.Knees[i], from, to), 0.10f, $"thigh {i}");
            }
        }

        [Test]
        public void OnTheFlatItTakesQuickLightStepsAndNothingMeets([Values(0.4f, 1.6f, 2f)] float speed, [Values(1f / 200f, Step, 1f / 30f)] float dt)
        {
            var walk = new Walk(_ => 0f);
            for (float t = 0f; t < 6f; t += dt)
            {
                walk.Go(speed, _ => 0f, dt);
                KeepsClear(walk);
                for (int i = 0; i < 4; i++)
                {
                    float reach = Vector3.Distance(walk.Hips[i], walk.Feet[i]);
                    Assert.That(reach, Is.InRange(ToolboxLife.Shin - ToolboxLife.Thigh + 0.01f, ToolboxLife.Shin + ToolboxLife.Thigh - 0.02f), $"foot {i} in reach");
                    Assert.AreEqual(ToolboxLife.Shin, Vector3.Distance(walk.Knees[i], walk.Feet[i]), 0.002f);
                }
            }
            float each = 6f * speed / (walk.Steps / 4f);
            Assert.Less(each, 0.6f, "short steps");
        }

        [Test]
        public void OnTheStairsItTipsWithThemAndNothingMeets([Values(1.6f, 2f)] float speed, [Values(1f, -1f)] float way)
        {
            // a house's flight (LevelMetrics: seven steps to half a floor); the robot's own floor is the slope over them
            float rise = Level.LevelMetrics.FloorHeight / 2f / Level.LevelMetrics.StepsPerFlight * way, run = Level.LevelMetrics.StepRun;
            var walk = new Walk(z => rise * Mathf.Floor(z / run));
            float tips = 0f;
            int n = 0, short_ = 0;
            for (float t = 0f; t < 3f; t += Step)
            {
                walk.Go(speed, z => rise * (z / run - 0.5f), Step);
                KeepsClear(walk, thighsToo: false);
                if (t < 1f) continue;
                for (int i = 0; i < 4; i++)
                {
                    float reach = Vector3.Distance(walk.Hips[i], walk.Feet[i]);
                    if (reach < ToolboxLife.Shin - ToolboxLife.Thigh || reach > ToolboxLife.Shin + ToolboxLife.Thigh) short_++;
                }
                tips += walk.Lean.eulerAngles.x > 180f ? walk.Lean.eulerAngles.x - 360f : walk.Lean.eulerAngles.x;
                n++;
            }
            Assert.Less(short_ / (4f * n), 0.2f, "a step is nearly as high as its thigh is long: a foot may leave it early, but not often");
            Assert.Less(tips / n * way, -15f, "nose up climbing, down descending");
        }
    }
}
