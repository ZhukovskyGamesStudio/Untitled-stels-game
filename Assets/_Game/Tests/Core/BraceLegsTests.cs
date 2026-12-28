using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The listener propped between the floor, the walls and the ceiling (the user 2026-12-28: its legs are props, at least one
    /// always holds and the others go on; so it goes over the ceiling and the walls as it likes).
    /// </summary>
    public class BraceLegsTests
    {
        const float Dt = 1f / 60f, High = LevelMetrics.WallHeight;
        static readonly float[] Sectors = { 0f, 120f, 240f };

        /// <summary>A room without furniture, met from inside.</summary>
        sealed class Box
        {
            public Vector3 Min, Max;

            public bool Probe(Vector3 from, Vector3 dir, float reach, out Vector3 point, out Vector3 normal)
            {
                float best = reach;
                normal = Vector3.zero;
                for (int a = 0; a < 3; a++)
                {
                    if (Mathf.Abs(dir[a]) < 1e-5f) continue;
                    float d = ((dir[a] > 0f ? Max[a] : Min[a]) - from[a]) / dir[a];
                    if (d < 0f || d >= best) continue;
                    best = d;
                    normal = Vector3.zero;
                    normal[a] = dir[a] > 0f ? -1f : 1f;
                }
                point = from + dir * best;
                return normal != Vector3.zero;
            }

            public float Free(Vector3 p) => Mathf.Min(Mathf.Min(p.x - Min.x, Max.x - p.x), Mathf.Min(p.y - Min.y, Max.y - p.y), Mathf.Min(p.z - Min.z, Max.z - p.z));
            public int Surface(Vector3 p)
            {
                var off = new[] { p.x - Min.x, Max.x - p.x, p.y - Min.y, Max.y - p.y, p.z - Min.z, Max.z - p.z };
                return Array.IndexOf(off, off.Min());
            }
        }

        static Box Corridor => new() { Min = new Vector3(-1f, 0f, -50f), Max = new Vector3(1f, High, 50f) };
        static Box Hall => new() { Min = new Vector3(-6f, 0f, -50f), Max = new Vector3(6f, High, 50f) };

        /// <summary>What was the worst while it went.</summary>
        sealed class Seen
        {
            public int LeastHolding = 3, Steps, Frames, With, LongWay, FromAhead, LeansFar;
            public float Lag, OffSurface, Slid, Inside, Short = 9f, Long, Lean, Jump, Way, Pulled, Drifted, Apart = 180f;
            public readonly HashSet<int> Surfaces = new();
            public override string ToString() => $"least {LeastHolding} hold of {Frames} frames, {Steps} steps ({FromAhead} not from behind), lag {Lag:0.00}, off {OffSurface:0.000}, slid {Slid:0.000}, inside {Inside:0.000}, legs {Short:0.00}..{Long:0.00}, lean {Lean:0}, jump {Jump:0.000}, by one side {With}, the long way {LongWay}, legs apart {Apart:0}, leans far {LeansFar}, surfaces {string.Join("", Surfaces.OrderBy(x => x))}, way {Way:0.0}, of it with a foot in the air {Drifted / (Pulled + Drifted):0.00}";
        }

        /// <summary>Goes along +Z for so long at a speed, its body at the heights asked for, one lane after another.</summary>
        static Seen Go(Box room, float speed, float seconds, params BraceLane[] lanes)
        {
            var s = new TripodSettings();
            var legs = new BraceLegs(Sectors);
            float height = BraceWay.Height(lanes[0]);
            var at = new Vector3(0f, 0f, -20f);
            var up = BraceWay.Up(height, Vector3.right);
            legs.Place(at + Vector3.up * height, up, Vector3.forward, room.Probe, s);
            var seen = new Seen();
            var was = new BraceLegs.Foot[3];
            var round = new float[3]; // how far a foot has swung round the body, degrees
            for (float t = 0f; t < seconds; t += Dt)
            {
                float wanted = BraceWay.Height(lanes[Mathf.Min((int)(t / seconds * lanes.Length), lanes.Length - 1)]);
                float went = height;
                height = Mathf.MoveTowards(height, wanted, s.ClimbSpeed * BraceLegs.Pace(legs.Lag) * Dt);
                float pace = speed * BraceLegs.Pace(legs.Lag); // (as the server does)
                at += Vector3.forward * (pace * Dt);
                up = BraceWay.Up(height, Vector3.right);
                legs.Feet.CopyTo(was, 0);
                var crownWas = legs.Crown;
                legs.Step(at + Vector3.up * height, up, Vector3.forward, Vector3.forward * pace + Vector3.up * ((height - went) / Dt), Dt, room.Probe, s);
                seen.Frames++;
                seen.LeastHolding = Mathf.Min(seen.LeastHolding, legs.Holding);
                if (t > 0.5f) seen.Lag = Mathf.Max(seen.Lag, legs.Lag);
                float moved = Vector3.Distance(crownWas, legs.Crown);
                if (legs.Holding < 3 && legs.Feet.All(f => f.Holds ? f.Load >= 1f : f.T > 0.35f)) seen.Drifted += moved;
                else seen.Pulled += moved;
                seen.Jump = Mathf.Max(seen.Jump, Vector3.Distance(crownWas, legs.Crown));
                for (int k = 0; k < 3; k++)
                {
                    var f = legs.Feet[k];
                    float d = Vector3.Distance(f.At, legs.Crown);
                    seen.Short = Mathf.Min(seen.Short, d);
                    seen.Long = Mathf.Max(seen.Long, d);
                    seen.Inside = Mathf.Max(seen.Inside, -room.Free(f.At));
                    if (!f.Holds)
                    {
                        if (was[k].Holds) round[k] = 0f;
                        else round[k] += Vector3.SignedAngle(Vector3.ProjectOnPlane(was[k].At - crownWas, legs.Up), Vector3.ProjectOnPlane(f.At - legs.Crown, legs.Up), legs.Up);
                        if (f.T > 0.15f && f.T < 0.85f)
                            foreach (var o in legs.Feet) if (o.Holds) seen.Apart = Mathf.Min(seen.Apart, Vector3.Angle(f.At - legs.Crown, o.At - legs.Crown));
                    }
                    if ((legs.Landed & 1 << k) != 0)
                    {
                        seen.Steps++;
                        if (round[k] > 0f) seen.With++;
                        if (Mathf.Abs(round[k]) > 215f) seen.LongWay++;
                    }
                    if (was[k].Holds && !f.Holds && t > 1f && was[k].At.z > legs.Crown.z - 0.1f) seen.FromAhead++;
                    if (!f.Holds) continue;
                    seen.Surfaces.Add(room.Surface(f.At));
                    seen.OffSurface = Mathf.Max(seen.OffSurface, Mathf.Abs(room.Free(f.At)));
                    if (Vector3.Angle(f.At - legs.Crown, -legs.Up) > 95f) seen.LeansFar++;
                    seen.Lean = Mathf.Max(seen.Lean, Vector3.Angle(f.At - legs.Crown, -legs.Up));
                    if (was[k].Holds) seen.Slid = Mathf.Max(seen.Slid, Vector3.Distance(was[k].At, f.At));
                }
            }
            seen.Way = legs.Crown.z + 20f;
            return seen;
        }

        [Test]
        public void AtLeastOneFootAlwaysHoldsAndTheBodyKeepsUp([Values(1f, 1.6f)] float speed, [Values(false, true)] bool hall,
            [Values(BraceLane.Floor, BraceLane.Wall, BraceLane.Ceiling)] BraceLane lane)
        {
            if (hall && lane == BraceLane.Wall) return; // (it lies on its side only by a wall: BraceWay)
            var seen = Go(hall ? Hall : Corridor, speed, 8f, lane);
            Console.WriteLine($"[brace] {lane} {(hall ? "hall" : "corridor")} {speed}: {seen}");
            Check(seen);
            Assert.LessOrEqual(seen.Steps, 16, "its steps are long and unhurried: no more than two a second");
            Assert.Greater(seen.Way, speed * 8f - 1.3f, "it gets on nearly as fast as it is told to, once under way");
            Assert.That(seen.With, Is.InRange(seen.Steps / 4, seen.Steps - seen.Steps / 4), "its feet swing round by either side, not always clockwise");
            Assert.AreEqual(0, seen.LongWay, "by the shorter one");
            if (hall) Assert.Greater(seen.Apart, 25f, "and clear of the legs that stand");
            Assert.AreEqual(0, seen.FromAhead, "it is always the foot left behind that steps, never one ahead");
        }

        [Test]
        public void FromTheFloorOverTheWallsToTheCeilingAndBack([Values(1f, 1.6f)] float speed, [Values(false, true)] bool hall)
        {
            var lanes = hall ? new[] { BraceLane.Floor, BraceLane.Ceiling, BraceLane.Floor, BraceLane.Ceiling, BraceLane.Floor }
                : new[] { BraceLane.Floor, BraceLane.Ceiling, BraceLane.Wall, BraceLane.Floor, BraceLane.Wall, BraceLane.Ceiling, BraceLane.Floor };
            var seen = Go(hall ? Hall : Corridor, speed, 16f, lanes);
            Console.WriteLine($"[brace] all lanes {(hall ? "hall" : "corridor")} {speed}: {seen}");
            Check(seen);
            Assert.Greater(seen.Way, 7f, "it turns over as it goes");
            Assert.IsTrue(seen.Surfaces.Contains(2) && seen.Surfaces.Contains(3), "it held to the floor and to the ceiling");
            if (!hall) Assert.IsTrue(seen.Surfaces.Contains(0) || seen.Surfaces.Contains(1), "and to the walls");
        }

        [Test]
        public void ItChangesItsWayAsItGoesAndOnlyWhereThatIsOpen()
        {
            var s = new TripodSettings();
            var way = new BraceWay(new System.Random(5));
            var was = new HashSet<BraceLane>();
            for (float t = 0f; t < 120f; t += 0.15f)
            {
                way.Look(t, true, false, true, 1, (_, _) => true, s);
                was.Add(way.Lane);
                if (way.Lane == BraceLane.Wall) Assert.AreEqual(-1, way.Aside, "its feet are on the wall");
            }
            Assert.AreEqual(3, was.Count, "the floor, the walls and the ceiling");
            for (float t = 200f; t < 400f && way.Lane != BraceLane.Ceiling; t += 1f) way.Look(t, true, false, true, 0, (_, _) => true, s);
            Assert.AreEqual(BraceLane.Ceiling, way.Lane);
            way.Look(900f, true, false, true, 0, (_, _) => false, s);
            Assert.AreEqual(BraceLane.Floor, way.Lane, "a lintel ahead: down");
            for (float t = 1000f; t < 1060f; t += 0.15f)
            {
                way.Look(t, true, false, false, 1, (_, _) => true, s);
                Assert.AreEqual(BraceLane.Floor, way.Lane, "no ceiling within its reach: it stays on the floor");
            }
        }

        [Test]
        public void ItTurnsOverWithItsHeight()
        {
            Assert.Greater(BraceWay.Up(BraceWay.Height(BraceLane.Floor), Vector3.right).y, 0.999f);
            Assert.Greater(BraceWay.Up(BraceWay.Height(BraceLane.Wall), Vector3.right).x, 0.999f);
            Assert.Less(BraceWay.Up(BraceWay.Height(BraceLane.Ceiling), Vector3.right).y, -0.999f);
        }

        static void Check(Seen seen)
        {
            Assert.GreaterOrEqual(seen.LeastHolding, 2, "one foot steps at a time");
            Assert.Less(seen.Drifted, (seen.Drifted + seen.Pulled) * 0.12f, "the body waits while a foot is in the air: only its feet move it, as they take its weight");
            Assert.Less(seen.OffSurface, 0.01f, "a foot that holds is on a surface");
            Assert.Less(seen.Slid, 1e-4f, "and does not slide");
            Assert.Less(seen.Inside, 0.05f, "nor goes through one on its way");
            Assert.GreaterOrEqual(seen.Short, TripodGait.Shortest - 0.03f);
            Assert.LessOrEqual(seen.Long, TripodGait.Longest + 0.03f, "within what a leg draws out to");
            Assert.Less(seen.Lean, 120f);
            Assert.Less(seen.LeansFar, seen.Frames * 0.03f, "a leg is over the level of the crown, by the recorder, only for a moment as the body turns over");
            Assert.Less(seen.Lag, 1.3f, "the body is not left behind");
            Assert.Less(seen.Jump, 0.12f, "nor jumps");
        }
    }
}
