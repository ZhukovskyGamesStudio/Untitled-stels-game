using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The way of the driller's track links round their wheels (<see cref="TrackPath"/>).</summary>
    public class TrackPathTests
    {
        static readonly TrackPath s_Way = GrinderDrive.Way;

        [Test]
        public void TheWayIsClosedAndHasNoBreaks()
        {
            Assert.Less(Vector2.Distance(s_Way.Point(0f), s_Way.Point(s_Way.Length - 1e-5f)), 1e-3f);
            const int n = 4000;
            float step = s_Way.Length / n;
            for (int i = 0; i < n; i++)
                Assert.That(Vector2.Distance(s_Way.Point(i * step), s_Way.Point((i + 1) * step)), Is.InRange(step * 0.98f, step * 1.02f), $"at {i * step:0.000} m");
        }

        [Test]
        public void ItLiesOnTheFloorAndReachesAsFarAsTheModel()
        {
            float low = 9f, front = -9f, rear = 9f;
            for (float s = 0f; s < s_Way.Length; s += 0.002f)
            {
                var p = s_Way.Point(s);
                (low, front, rear) = (Mathf.Min(low, p.y), Mathf.Max(front, p.x), Mathf.Min(rear, p.x));
            }
            Assert.AreEqual(0.024f, low, 1e-3f, "the links' middle line, their outer edge on the floor");
            Assert.AreEqual(0.420f - 0.024f, front, 1e-3f);
            Assert.AreEqual(-0.620f + 0.024f, rear, 1e-3f);
        }

        [Test]
        public void EachLinkBeginsWhereTheOneBeforeItEndsAndAllAreOneLength([Values(0f, 0.013f, 0.031f, 1.7f)] float rolled)
        {
            for (int k = 0; k < s_Way.Links; k++)
            {
                var (at, turn) = (s_Way.Link(k, rolled, out float a), a);
                var (next, turned) = (s_Way.Link(k + 1, rolled, out float b), b);
                Vector2 Along(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), -Mathf.Sin(degrees * Mathf.Deg2Rad));
                Assert.Less(Vector2.Distance(at + Along(turn) * s_Way.Pitch * 0.5f, next - Along(turned) * s_Way.Pitch * 0.5f), 1e-3f, $"link {k}");
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(turn, turned)), 360f / s_Way.Teeth + 0.5f, "no sharper than round a wheel");
            }
        }

        [Test]
        public void OnTheFloorALinkGoesBackAsFarAsTheRobotGoesForward()
        {
            var a = s_Way.Link(3, 0f, out float turn);
            var b = s_Way.Link(3, 0.05f, out _);
            Assert.AreEqual(180f, Mathf.Abs(turn), 0.1f, "its outer side down");
            Assert.AreEqual(-0.05f, b.x - a.x, 1e-4f);
            Assert.AreEqual(a.y, b.y, 1e-5f);
            Assert.Greater(s_Way.Link(24, 0.05f, out _).x, s_Way.Link(24, 0f, out _).x, "on top forwards");
        }

        [Test]
        public void TheRearWheelsTeethStandInTheJoints()
        {
            for (float rolled = 0f; rolled < s_Way.Length; rolled += 0.0071f)
            {
                float turned = s_Way.Tooth(0f) + rolled / s_Way.Radius * Mathf.Rad2Deg; // (as the body turns it: GrinderBody)
                int met = 0;
                for (int k = 0; k < s_Way.Links; k++)
                {
                    var joint = s_Way.Point(k * s_Way.Pitch + rolled) - s_Way.Rear;
                    if (joint.x > -0.01f || Mathf.Abs(joint.magnitude - s_Way.Radius) > 1e-3f) continue;
                    float up = Mathf.Atan2(joint.y, -joint.x) * Mathf.Rad2Deg, tooth = 360f / s_Way.Teeth;
                    Assert.AreEqual(0f, Mathf.Repeat(up - turned + tooth * 0.5f, tooth) - tooth * 0.5f, 0.1f, $"rolled {rolled:0.000}, joint {k}");
                    met++;
                }
                Assert.GreaterOrEqual(met, 8);
            }
        }
    }
}
