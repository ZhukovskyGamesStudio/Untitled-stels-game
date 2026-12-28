using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The drone's net (<see cref="NetSheet"/>, <see cref="NetPattern"/>, <see cref="NetShape"/>, <see cref="NetThrow"/>): it opens in the air, comes down over a body, falls on the floor, tears.</summary>
    public class NetSheetTests
    {
        const float Frame = 1f / 60f, Height = 1.8f;
        static readonly Vector3 From = new(0f, 1.8f, 0f), Feet = new(0f, 0f, 4f);
        static readonly NetWall Floor = new() { Point = Vector3.zero, Normal = Vector3.up };

        static readonly NetLimb[] Person =
        {
            new() { A = Feet + Vector3.up * 1.6f, B = Feet + Vector3.up * 1.67f, Radius = 0.13f },
            new() { A = Feet + Vector3.up * 0.95f, B = Feet + Vector3.up * 1.35f, Radius = 0.17f },
            new() { A = Feet + new Vector3(-0.19f, 1.43f, 0f), B = Feet + new Vector3(0.19f, 1.43f, 0f), Radius = 0.08f },
            new() { A = Feet + new Vector3(-0.1f, 0.9f, 0f), B = Feet + new Vector3(-0.12f, 0.05f, 0f), Radius = 0.08f },
            new() { A = Feet + new Vector3(0.1f, 0.9f, 0f), B = Feet + new Vector3(0.12f, 0.05f, 0f), Radius = 0.08f },
        };

        static void For(NetSheet net, float seconds, NetLimb[] body = null, System.Action each = null, float frame = Frame)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += frame)
            {
                net.Tick(frame, body, Feet, Height);
                each?.Invoke();
            }
        }

        static NetSheet Thrown(out float flight, params NetWall[] walls)
        {
            var net = new NetSheet();
            var to = NetThrow.Middle(From, Feet + Vector3.up * 1.1f);
            flight = NetThrow.Flight(From, to);
            net.Throw(From, to, flight);
            net.Between(walls.Length > 0 ? walls : new[] { Floor });
            return net;
        }

        static float Wide(NetSheet net) => NetPattern.Weights.Max(a => NetPattern.Weights.Max(b => Vector3.Distance(net.At[a], net.At[b])));

        static float Stretch(NetSheet net)
        {
            float most = 0f;
            for (int c = 0; c < NetPattern.Cords.Length; c++)
                if (!net.IsCut(c)) most = Mathf.Max(most, Vector3.Distance(net.At[NetPattern.Cords[c].A], net.At[NetPattern.Cords[c].B]) / NetPattern.Cords[c].Length);
            return most;
        }

        [Test]
        public void ItIsTiedAsOneSheetWithARoundHemAndWeightsOnIt()
        {
            var seen = new HashSet<int> { NetPattern.Middle };
            for (int was = 0; was != seen.Count;)
            {
                was = seen.Count;
                foreach (var c in NetPattern.Cords) if (seen.Contains(c.A) || seen.Contains(c.B)) { seen.Add(c.A); seen.Add(c.B); }
            }
            Assert.AreEqual(NetPattern.Knots.Length, seen.Count, "all in one piece");
            Assert.AreEqual(NetPattern.Cords.Length, NetPattern.Cords.Select(c => (Mathf.Min(c.A, c.B), Mathf.Max(c.A, c.B))).Distinct().Count(), "no cord twice");
            Assert.IsTrue(NetPattern.Cords.All(c => c.Length < NetPattern.Mesh * 1.5f), "the hem goes from knot to neighbour");
            Assert.That(NetPattern.Weights.Length, Is.InRange(8, 16));
        }

        [Test]
        public void ItLeavesTheTubeAsABundleAndIsOpenWhenItComes()
        {
            var net = Thrown(out float flight);
            Assert.Less(Wide(net), 0.12f, "it came out of a tube");
            For(net, flight * 0.5f);
            Assert.IsTrue(net.Flying);
            Assert.That(Wide(net), Is.InRange(1f, 3.4f), "opening");
            For(net, flight * 0.5f + Frame);
            Assert.IsFalse(net.Flying, "there on time");
            Assert.Greater(Wide(net), 2.8f, "open");
            Assert.Less(Vector3.Distance(net.At[NetPattern.Middle], Feet + Vector3.up * 1.7f), 0.7f, "where it was thrown");
        }

        [Test]
        public void ItComesDownOverTheBodyItCaughtAndHangsStill()
        {
            var net = Thrown(out float flight);
            For(net, flight);
            net.Catch();
            For(net, 4f, Person);
            Assert.Less(Stretch(net), 1.15f);
            Assert.Greater(net.At[NetPattern.Middle].y, 1.5f, "on the head");
            foreach (int w in NetPattern.Weights)
            {
                var off = net.At[w] - Feet;
                Assert.Less(off.y, 0.5f, "its weights are down");
                Assert.Less(new Vector2(off.x, off.z).magnitude, 1.1f, "round them");
            }
            var middle = NetPattern.Weights.Aggregate(Vector3.zero, (s, w) => s + net.At[w]) / NetPattern.Weights.Length - Feet;
            Assert.Less(new Vector2(middle.x, middle.z).magnitude, 0.35f, "on every side of them");
            for (int i = 0; i < NetPattern.Knots.Length; i++)
            {
                var k = NetPattern.Knots[i];
                if (Mathf.Abs(k.x) <= 1 && Mathf.Abs(k.y) is >= 3 and <= 8)
                    Assert.AreEqual(k.y > 0, net.At[i].z > Feet.z, $"knot {k}: its lower half before them, the upper behind: it went over them, not through");
            }
            For(net, 6f, Person);
            Assert.IsTrue(net.Resting, "nothing to step");
        }

        [Test]
        public void ItLiesOnThingsNotInThem()
        {
            var net = Thrown(out float flight);
            For(net, flight);
            net.Catch();
            For(net, 0.6f, Person);
            For(net, 3f, Person, () =>
            {
                foreach (var p in net.At)
                {
                    Assert.Greater(p.y, -0.002f, "over the floor");
                    foreach (var l in Person)
                    {
                        var d = l.B - l.A;
                        var near = l.A + d * Mathf.Clamp01(Vector3.Dot(p - l.A, d) / d.sqrMagnitude);
                        Assert.Greater(Vector3.Distance(p, near), l.Radius - 0.035f, "outside the body");
                    }
                }
            });
        }

        [Test]
        public void ThrownPastItFallsAndLiesOnTheFloorThisSideOfAWall()
        {
            var wall = new NetWall { Point = Vector3.forward * 5f, Normal = Vector3.back };
            var net = Thrown(out _, Floor, wall);
            For(net, 8f, null, () => { foreach (var p in net.At) Assert.That(p.z, Is.LessThan(5.002f)); });
            Assert.Less(net.At.Max(p => p.y), 0.25f, "on the floor");
            Assert.IsTrue(net.Resting);
            Assert.Greater(Wide(net), 1.2f, "spread, not a heap");
        }

        [Test]
        public void TornItOpensBeforeThemAndSlidesOffBehind()
        {
            var net = Thrown(out float flight);
            For(net, flight);
            net.Catch();
            For(net, 3f, Person);
            net.Tear(Vector3.back);
            Assert.Greater(Enumerable.Range(0, NetPattern.Cords.Length).Count(net.IsCut), 5);
            foreach (int c in Enumerable.Range(0, NetPattern.Cords.Length).Where(net.IsCut))
                Assert.Less(net.At[NetPattern.Cords[c].A].z, Feet.z + 0.25f, "cut before them");
            For(net, 0.9f, Person);
            For(net, 4f);
            Assert.Less(net.At.Max(p => p.y), 0.3f, "on the floor");
            Assert.Greater(net.At.Average(p => p.z), Feet.z, "behind them");
        }

        [Test]
        public void HungAtOnceItHangsAsOneThatWasThrown()
        {
            var net = new NetSheet();
            net.Hang(Feet, Height, Vector3.forward);
            net.Between(new[] { Floor });
            Assert.Less(Stretch(net), 1.8f);
            For(net, 2f, Person);
            Assert.Less(Stretch(net), 1.15f);
            Assert.Greater(net.At[NetPattern.Middle].y, 1.5f);
        }

        [Test]
        public void AHandHoldsTheNetAndLetsItGo()
        {
            var net = new NetSheet();
            net.Hang(Feet, Height, Vector3.forward);
            net.Between(new[] { Floor });
            For(net, 1f, Person);
            var hand = Feet + new Vector3(0.1f, 1.4f, -0.45f);
            net.Grab(0, hand);
            For(net, 0.5f, Person);
            Assert.Less(net.At.Min(p => Vector3.Distance(p, hand)), 0.06f, "in the hand");
            Assert.Less(Stretch(net), 1.35f);
            net.LetGo();
            For(net, 1f, Person);
            Assert.Greater(net.At.Min(p => Vector3.Distance(p, hand)), 0.08f, "it fell back");
        }

        [Test]
        public void ItIsNeverPulledApartWhateverTheFrameRate([Values(1f / 200f, 1f / 60f, 1f / 12f)] float frame)
        {
            var net = Thrown(out float flight);
            For(net, flight, null, null, frame);
            net.Catch();
            For(net, 3f, Person, () =>
            {
                net.Grab(1, Feet + new Vector3(0.2f + 0.15f * Mathf.Sin(net.Age * 9f), 1.4f, -0.35f));
                Assert.Less(Stretch(net), 2.6f);
                foreach (var p in net.At) Assert.Less(Vector3.Distance(p, Feet), 4f);
            }, frame);
        }

        [Test]
        public void ItsShapeKeepsItsPointsWhereTheKnotsAre()
        {
            var mesh = NetShape.Build();
            try
            {
                Assert.That(mesh.triangles.Length / 3, Is.InRange(5000, 12000));
                var net = Thrown(out float flight);
                For(net, flight);
                var shape = new NetShape();
                var bounds = shape.Write(net, From);
                Assert.AreEqual(mesh.vertexCount, shape.Points.Length);
                foreach (var p in shape.Points) Assert.IsTrue(bounds.Contains(p));
                foreach (var n in shape.Normals) Assert.AreEqual(1f, n.magnitude, 1e-3f);
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void EveryFaceOfTheShapeLooksOutward()
        {
            var mesh = NetShape.Build();
            try
            {
                var (p, n, f) = (mesh.vertices, mesh.normals, mesh.triangles);
                for (int i = 0; i < f.Length; i += 3)
                {
                    var face = Vector3.Cross(p[f[i + 1]] - p[f[i]], p[f[i + 2]] - p[f[i]]);
                    if (face.sqrMagnitude < 1e-16f) continue;
                    Assert.Greater(Vector3.Dot(face, n[f[i]] + n[f[i + 1]] + n[f[i + 2]]), 0f, $"triangle {i / 3}");
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void ItIsAimedAheadOfAWalkerButNotFarAheadOfARunner()
        {
            Assert.AreEqual(Feet, NetThrow.Aim(From, Feet, Vector3.zero, 0.3f));
            Assert.AreEqual(Feet, NetThrow.Aim(From, Feet, Vector3.up * 5f, 0.3f), "a jump is not a walk");
            var walk = NetThrow.Aim(From, Feet, Vector3.right * 1.5f, 0.1f);
            Assert.AreEqual(1.5f * (0.1f + NetThrow.Flight(From, Feet)), walk.x, 1e-4f, "who goes on is there as it comes");
            Assert.AreEqual(NetThrow.MostAhead, NetThrow.Aim(From, Feet, Vector3.right * 20f, 0.3f).x, 1e-4f);
        }
    }
}
