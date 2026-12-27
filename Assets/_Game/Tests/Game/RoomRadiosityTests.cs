using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A room's solved bounce light: its lamp lights the ceiling and the undersides by bouncing; the room next door gets
    /// nothing through a wall and some through an open passage; the surfaces' colours tint it; furniture shades it.
    /// </summary>
    public class RoomRadiosityTests
    {
        /// <summary>Two rooms 4 x 4 m side by side along x (cells 0..7 and 8..15), a wall between them (or an open passage 2 m wide).</summary>
        static HousePlan TwoRooms(bool passage = false)
        {
            var plan = new HousePlan(1, 16, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 16; x++) plan.Set(0, x, z, CellKind.Room, x < 8 ? 0 : 1);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Area = 16f });
            plan.DeriveWalls();
            if (passage)
            {
                int wall = plan.Walls.FindIndex(w => w.Separates(0, 1));
                plan.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Open, At = plan.Walls[wall].Length / 2f, Width = 2f });
            }
            return plan;
        }

        static uint[] ProbesOf(LightGrid grid) => new uint[grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes];

        static RoomRadiosity.Lamp LampOver(float x, float z) => new()
        {
            Position = new Vector3(x, LevelMetrics.WallHeight - 0.1f, z),
            Color = new Vector3(3.6f, 3.6f, 3.6f),
            Range = 8f, Outer = 150f, Inner = 90f,
        };

        static Vector3 Probe(LightGrid grid, uint[] probes, int layer, int x, int z, int axis) =>
            RoomRadiosity.Unpack(probes[RoomRadiosity.ProbeIndex(grid, 0, layer, x, z) * RoomRadiosity.Axes + axis]);

        [Test]
        public void TheLampsLightBouncesOntoTheCeilingAndStaysInItsRoom()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var probes = new uint[grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes];
            rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, null);
            rooms[1].Solve(new RoomRadiosity.Lamp[0], null, probes, null);
            // under the ceiling, facing down (the ceiling's own face) the lit floor is seen; facing up (a cabinet top) the ceiling
            var ceiling = Probe(grid, probes, 2, 4, 4, 3);
            Assert.Greater(ceiling.x, 0.01f, "the ceiling over a lit floor gets light");
            // near the floor, facing down (the underside of a bench) — lit too
            Assert.Greater(Probe(grid, probes, 0, 4, 4, 3).x, 0.01f);
            // the floor faces a dark ceiling: it gets less bounce than the ceiling gets from the lit floor
            Assert.Less(Probe(grid, probes, 0, 4, 4, 2).x, Probe(grid, probes, 2, 4, 4, 3).x);
            // a plausible size: a bounce, not a second lamp (the lamp gives the floor under it ~0.5)
            Assert.Less(ceiling.x, 0.5f);
            // the room next door: nothing, at every height and facing
            for (int layer = 0; layer < RoomRadiosity.Layers; layer++)
                for (int axis = 0; axis < RoomRadiosity.Axes; axis++)
                    for (int x = 8; x < 16; x++)
                        Assert.AreEqual(Vector3.zero, Probe(grid, probes, layer, x, 3, axis), $"room 1, cell {x}, layer {layer}, axis {axis}");
        }

        /// <summary>
        /// The solve runs a few rounds, and in a pale room every bounce still carries most of the one before it: what the
        /// rounds leave out is added as the tail of the series, by the room's own ratio. A short solve with the tail is the
        /// long solve; without it the room's bounce is a fifth and more short (ceilings some 20 levels too dark against a
        /// path traced room, 2026-12-22).
        /// </summary>
        [Test]
        public void TheBouncesAfterTheLastRoundAreCountedToo()
        {
            Assert.AreEqual(0f, RoomRadiosity.Tail(0f));
            Assert.AreEqual(1f, RoomRadiosity.Tail(0.5f), 1e-5f);
            Assert.AreEqual(RoomRadiosity.Tail(RoomRadiosity.MaxGain), RoomRadiosity.Tail(1f), "a room of mirrors still ends");
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            float floor = RoomRadiosity.FloorAlbedo, wall = RoomRadiosity.WallAlbedo, ceiling = RoomRadiosity.CeilingAlbedo;
            try
            {
                // (a pale room: the rounds leave the most out)
                RoomRadiosity.FloorAlbedo = 0.5f;
                RoomRadiosity.WallAlbedo = 0.8f;
                RoomRadiosity.CeilingAlbedo = 0.85f;
                Vector3 gain = default;
                // (a new room each time: a room keeps the ratio it measured in its first solve)
                Vector3[] Solved(int rounds, bool tail)
                {
                    RoomRadiosity.Rounds = rounds;
                    RoomRadiosity.NoTail = !tail;
                    var room = RoomRadiosity.Build(grid, plan.Rooms.Count)[0];
                    var light = new Vector3[room.ProbeCount * RoomRadiosity.Axes];
                    Assert.IsTrue(room.Solve(new[] { LampOver(1.5f, 2f) }, null, light, null));
                    gain = room.Gain;
                    return light;
                }
                var whole = Solved(40, false);
                var cut = Solved(RoomRadiosity.Bounces, false);
                var closed = Solved(RoomRadiosity.Bounces, true);
                Assert.Greater(gain.x, 0.5f, "a pale room keeps most of a bounce");
                Assert.Less(gain.x, RoomRadiosity.MaxGain);
                float Sum(Vector3[] light) => light.Sum(e => e.x + e.y + e.z);
                Assert.Less(Sum(cut), 0.85f * Sum(whole), "the rounds alone leave much of a pale room's bounce out");
                Assert.AreEqual(Sum(whole), Sum(closed), 0.06f * Sum(whole), "with the tail a short solve is the long one");
                float most = whole.Max(e => e.x);
                for (int i = 0; i < whole.Length; i++)
                    if (whole[i].x > 0.3f * most) Assert.AreEqual(whole[i].x, closed[i].x, 0.2f * whole[i].x, $"probe value {i}");
            }
            finally
            {
                RoomRadiosity.FloorAlbedo = floor;
                RoomRadiosity.WallAlbedo = wall;
                RoomRadiosity.CeilingAlbedo = ceiling;
                RoomRadiosity.Rounds = RoomRadiosity.Bounces;
                RoomRadiosity.NoTail = false;
            }
        }

        /// <summary>The light budget takes panels in and out as the player walks: what each gives the probes is worked out once, at unit colour, and added up (RoomGIField).</summary>
        [Test]
        public void PanelsWorkedOutOneByOneAddUpToAllOfThem()
        {
            var plan = TwoRooms();
            var room = RoomRadiosity.Build(new LightGrid(plan), plan.Rooms.Count)[0];
            var lamps = new[] { LampOver(1f, 1f), LampOver(3f, 2.5f) };
            int size = room.ProbeCount * RoomRadiosity.Axes;
            var all = new Vector3[size];
            Assert.IsTrue(room.Direct(lamps, all));
            var sum = new Vector3[size];
            foreach (var lamp in lamps)
            {
                var unit = lamp;
                unit.Color = Vector3.one;
                var one = new Vector3[size];
                Assert.IsTrue(room.Direct(new[] { unit }, one));
                for (int i = 0; i < size; i++) sum[i] += Vector3.Scale(one[i], lamp.Color);
            }
            for (int i = 0; i < size; i++) Assert.Less((sum[i] - all[i]).magnitude, 1e-4f, $"value {i}");
        }

        /// <summary>A changed room sends the card its own stretches of the house's probe list: every probe of it must be in one, and they must not be the whole list.</summary>
        [Test]
        public void ARoomsStretchesHoldAllItsProbes()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            foreach (var room in RoomRadiosity.Build(grid, plan.Rooms.Count))
            {
                var spans = RoomGIField.SpansOf(room, grid.NX * grid.NZ);
                Assert.AreEqual(RoomRadiosity.Layers, spans.Length, "one a height");
                for (int p = 0; p < room.ProbeCount; p++)
                    Assert.IsTrue(spans.Any(s => room.ProbeOf(p) >= s.from && room.ProbeOf(p) < s.from + s.count), $"probe {p}");
                Assert.Less(spans.Sum(s => s.count), grid.Count * RoomRadiosity.Layers);
                Assert.LessOrEqual(spans.Max(s => s.from + s.count), grid.Count * RoomRadiosity.Layers);
            }
        }

        [Test]
        public void ARoomWithoutLampsIsBlack()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var probes = new uint[grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes];
            for (int i = 0; i < probes.Length; i++) probes[i] = uint.MaxValue; // (it must write its zeros)
            rooms[0].Solve(new RoomRadiosity.Lamp[0], null, probes, null);
            for (int layer = 0; layer < RoomRadiosity.Layers; layer++)
                for (int axis = 0; axis < RoomRadiosity.Axes; axis++)
                    Assert.AreEqual(Vector3.zero, Probe(grid, probes, layer, 3, 3, axis));
        }

        [Test]
        public void TheMoonThroughAWindowLightsOnlyWhereItsBeamLands()
        {
            var glows = new System.Collections.Generic.List<RoomRadiosity.Glow>();
            RoomGIField.GlowsOf(new Vector3(0f, LevelMetrics.WindowCenterY, 2f), 90f, glows);
            var beam = (Quaternion.Euler(30f, 90f, 0f) * Vector3.forward).normalized; // into the room (+x), 30 degrees down
            float Lit(Vector3 p) { float sum = 0f; foreach (var g in glows) sum += RoomRadiosity.BeamShare(g, beam, p, Vector3.up); return sum; }
            // the window's middle, 1.7 m up, lands 1.7 / tan 30 = 2.9 m in
            Assert.Greater(Lit(new Vector3(2.9f, 0f, 2f)), 0.1f, "the floor under the beam");
            Assert.AreEqual(0f, Lit(new Vector3(0.8f, 0f, 2f)), "the floor under the window: the beam passes over it");
            Assert.AreEqual(0f, Lit(new Vector3(2.9f, 0f, 4.5f)), "the floor beside the beam");
            float back = 0f;
            foreach (var g in glows) back += RoomRadiosity.BeamShare(g, -beam, new Vector3(2.9f, 0f, 2f), Vector3.up);
            Assert.AreEqual(0f, back, "a moon on the other side of the house");
        }

        [Test]
        public void AWindowsGlowLightsItsDarkRoomSoftlyAndStaysInIt()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var probes = ProbesOf(grid);
            // a window in room 0's outer wall (x = 0), its inner side turned to +x
            var glows = new System.Collections.Generic.List<RoomRadiosity.Glow>();
            RoomGIField.GlowsOf(new Vector3(0f, LevelMetrics.WindowCenterY, 2f), 90f, glows);
            Assert.Greater(glows.Count, 1, "a window is solved in pieces");
            float area = 0f;
            foreach (var g in glows)
            {
                Assert.Less(Vector3.Distance(g.Normal, Vector3.right), 1e-4f, "it faces into the room");
                Assert.AreEqual(RoomGIField.GlowInset, g.Position.x, 1e-4f, "a step inside the wall");
                area += g.Area;
            }
            Assert.AreEqual(LevelMetrics.WindowWidth * LevelMetrics.WindowHeight, area, 1e-3f);
            Assert.IsTrue(rooms[0].Solve(new RoomRadiosity.Lamp[0], null, probes, null, glows), "no lamp burns, the room is lit");
            rooms[1].Solve(new RoomRadiosity.Lamp[0], null, probes, null);
            // at mid height, facing the window (light from −x): bright by it, less across the room, never more than the sheet itself
            float near = Probe(grid, probes, 1, 1, 4, 1).x, far = Probe(grid, probes, 1, 6, 4, 1).x;
            Assert.Greater(near, far * 2f);
            Assert.Greater(far, 0.005f, "it reaches across the room");
            Assert.Less(near, 1f);
            // what faces away from the window has only the walls' bounce
            Assert.Less(Probe(grid, probes, 1, 3, 4, 0).x, Probe(grid, probes, 1, 3, 4, 1).x * 0.5f);
            Assert.Greater(Probe(grid, probes, 1, 3, 4, 0).x, 0f);
            // the room behind the wall: nothing
            for (int layer = 0; layer < RoomRadiosity.Layers; layer++)
                for (int axis = 0; axis < RoomRadiosity.Axes; axis++)
                    for (int x = 8; x < 16; x++)
                        Assert.AreEqual(Vector3.zero, Probe(grid, probes, layer, x, 3, axis), $"room 1, cell {x}, layer {layer}, axis {axis}");
        }

        [Test]
        public void AnOpenPassageLetsSomeLightIntoTheRoomBeyond()
        {
            var plan = TwoRooms(passage: true);
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            Assert.Greater(rooms[0].LinkCount, 0, "the passage is linked");
            Assert.AreEqual(rooms[0].LinkCount, rooms[1].LinkCount);
            var probes = ProbesOf(grid);
            var through0 = new Vector3[rooms[0].LinkCount];
            var through1 = new Vector3[rooms[1].LinkCount];
            rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, through0);
            Assert.Greater(through0[0].x, 0f, "the lit room's light reaches the passage");
            var incoming = new Vector3[rooms[1].LinkCount];
            for (int k = 0; k < incoming.Length; k++)
            {
                var (other, theirs) = rooms[1].LinkTo(k);
                Assert.AreEqual(0, other);
                incoming[k] = through0[theirs];
            }
            Assert.IsTrue(rooms[1].Solve(new RoomRadiosity.Lamp[0], incoming, probes, through1), "the dark room beyond is lit by the passage");
            // beside the passage, facing it (−x: toward room 0), more than at the far wall
            var near = Probe(grid, probes, 1, 9, 4, 1);
            var far = Probe(grid, probes, 1, 15, 4, 1);
            Assert.Greater(near.x, 0.002f);
            Assert.Greater(near.x, far.x);
            // a spill, not a lamp: well under what the lit room's own floor gets
            Assert.Less(near.x, Probe(grid, probes, 0, 4, 4, 3).x + 0.05f);
        }

        [Test]
        public void TheSurfacesColourTheBounce()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            // a red floor in room 0, the rest as by default
            var things = new RoomRadiosity.Surfaces { Finish = (p, n) => n.y > 0.5f ? new Vector3(0.6f, 0.05f, 0.05f) : (Vector3?)null };
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count, things);
            var probes = ProbesOf(grid);
            rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, null);
            var ceiling = Probe(grid, probes, 2, 4, 4, 3); // under the ceiling, facing down: the red floor
            Assert.Greater(ceiling.x, ceiling.y * 2f, "the light from a red floor is red (the grey walls it also sees thin it)");
        }

        [Test]
        public void FurnitureShadesWhatIsUnderItAndBehindIt()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var bare = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var bareProbes = ProbesOf(grid);
            bare[0].Solve(new[] { LampOver(2f, 2f) }, null, bareProbes, null);
            // a desk over cells 2..5 × 2..5 (1 m to 3 m), from 0.7 m to 0.75 m, white
            var things = new RoomRadiosity.Surfaces
            {
                Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count],
            };
            for (int x = 2; x <= 5; x++)
                for (int z = 2; z <= 5; z++)
                {
                    int c = RoomRadiosity.CellIndex(grid, 0, x, z);
                    things.Bottom[c] = 0.7f;
                    things.Top[c] = 0.75f;
                    things.Albedo[c] = new Vector3(0.7f, 0.7f, 0.7f);
                }
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count, things);
            Assert.Greater(rooms[0].PatchCount, bare[0].PatchCount, "the desk's top, underside and sides are patches");
            var probes = ProbesOf(grid);
            rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, null);
            // near the floor under the desk, facing up: the desk's underside, not the lit ceiling far above
            var under = Probe(grid, probes, 0, 3, 3, 2);
            var bareUnder = Probe(grid, bareProbes, 0, 3, 3, 2);
            Assert.Less(under.x, bareUnder.x * 0.7f, "under a desk is darker");
            // under the ceiling over the desk, facing down: the white desk top under the lamp lights the ceiling
            Assert.Greater(Probe(grid, probes, 2, 3, 3, 3).x, 0.01f);
        }

        [Test]
        public void AnLShapedRoomsArmsHideEachOther()
        {
            // one room in an L: the bar along z (x 0..3, z 0..15) and the foot along x (x 4..15, z 0..3)
            var plan = new HousePlan(1, 16, 16);
            for (int z = 0; z < 16; z++)
                for (int x = 0; x < 16; x++)
                    if (x < 4 || z < 4) plan.Set(0, x, z, CellKind.Room, 0);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 28f });
            plan.DeriveWalls();
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var probes = ProbesOf(grid);
            // a lamp at the end of the foot: the end of the bar sees nothing of where it shines but by bounces round the corner
            rooms[0].Solve(new[] { LampOver(7f, 1f) }, null, probes, null);
            var bar = Probe(grid, probes, 1, 1, 15, 4) + Probe(grid, probes, 1, 1, 15, 5);
            var foot = Probe(grid, probes, 1, 12, 1, 0) + Probe(grid, probes, 1, 12, 1, 1);
            Assert.Less(bar.x, foot.x * 0.2f, "the far arm is much darker than the lit one");
        }

        [Test]
        public void AProbeKeepsItsLight()
        {
            foreach (var v in new[] { Vector3.zero, new Vector3(0.01f, 0.1f, 0.2f), new Vector3(3.5f, 0.6f, 0.001f) })
                Assert.Less((RoomRadiosity.Unpack(RoomRadiosity.Pack(v)) - v).magnitude, 0.01f, v.ToString());
        }

        /// <summary>
        /// What makes a switch instant (RoomGIField keeps each lamp group's solve at unit colour and multiplies): the room
        /// under two lamps is the room under each, times its colour, added.
        /// </summary>
        [Test]
        public void ARoomsLightIsTheSumOfItsLampsEachTimesItsColour()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var room = RoomRadiosity.Build(grid, plan.Rooms.Count)[0];
            int count = room.ProbeCount * RoomRadiosity.Axes;
            var warm = new Vector3(3.6f, 2.4f, 1.2f);
            var cold = new Vector3(0.5f, 1.5f, 2.5f);
            RoomRadiosity.Lamp Lit(float x, float z, Vector3 colour) { var l = LampOver(x, z); l.Color = colour; return l; }
            var both = new Vector3[count];
            Assert.IsTrue(room.Solve(new[] { Lit(2f, 2f, warm), Lit(3f, 3f, cold) }, null, both, null));
            var first = new Vector3[count];
            var second = new Vector3[count];
            room.Solve(new[] { Lit(2f, 2f, Vector3.one) }, null, first, null);
            room.Solve(new[] { Lit(3f, 3f, Vector3.one) }, null, second, null);
            float most = 0f;
            for (int i = 0; i < count; i++)
            {
                var sum = Vector3.Scale(first[i], warm) + Vector3.Scale(second[i], cold);
                Assert.Less((sum - both[i]).magnitude, 1e-3f + 1e-3f * both[i].magnitude, $"probe value {i}");
                most = Mathf.Max(most, both[i].magnitude);
            }
            Assert.Greater(most, 0.05f, "the room is lit");
            // (and the packed field is the same solve)
            var packed = ProbesOf(grid);
            room.Solve(new[] { Lit(2f, 2f, warm), Lit(3f, 3f, cold) }, null, packed, null);
            for (int k = 0; k < room.ProbeCount; k++)
                for (int axis = 0; axis < RoomRadiosity.Axes; axis++)
                {
                    var want = both[k * RoomRadiosity.Axes + axis];
                    var got = RoomRadiosity.Unpack(packed[room.ProbeOf(k) * RoomRadiosity.Axes + axis]);
                    Assert.Less((got - Vector3.Min(want, Vector3.one * RoomRadiosity.MaxLevel)).magnitude, 0.02f);
                }
        }

        /// <summary>
        /// The same through a passage: what a lit room sends through is its unit solve times the lamp's colour, and the
        /// room beyond under its own lamp and that is the sum of the two solved apart (all the passage's pieces at once).
        /// </summary>
        [Test]
        public void LightThroughAPassageAddsUpToo()
        {
            var plan = TwoRooms(passage: true);
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var warm = new Vector3(3.6f, 2.4f, 1.2f);
            RoomRadiosity.Lamp Lit(float x, float z, Vector3 colour) { var l = LampOver(x, z); l.Color = colour; return l; }
            int links = rooms[0].LinkCount;
            Assert.Greater(links, 1, "the passage is several pieces");
            var throughUnit = new Vector3[links];
            var throughWarm = new Vector3[links];
            var scratch = new Vector3[rooms[0].ProbeCount * RoomRadiosity.Axes];
            rooms[0].Solve(new[] { Lit(2f, 2f, Vector3.one) }, null, scratch, throughUnit);
            rooms[0].Solve(new[] { Lit(2f, 2f, warm) }, null, scratch, throughWarm);
            var incomingUnit = new Vector3[rooms[1].LinkCount];
            var incomingWarm = new Vector3[rooms[1].LinkCount];
            for (int k = 0; k < incomingUnit.Length; k++)
            {
                int theirs = rooms[1].LinkTo(k).link;
                Assert.Less((Vector3.Scale(throughUnit[theirs], warm) - throughWarm[theirs]).magnitude, 1e-4f, "what goes through scales with the lamp");
                incomingUnit[k] = throughUnit[theirs];
                incomingWarm[k] = throughWarm[theirs];
            }
            int count = rooms[1].ProbeCount * RoomRadiosity.Axes;
            var cold = new Vector3(0.5f, 1.5f, 2.5f);
            var whole = new Vector3[count];
            var own = new Vector3[count];
            var came = new Vector3[count];
            Assert.IsTrue(rooms[1].Solve(new[] { Lit(6f, 2f, cold) }, incomingWarm, whole, null));
            rooms[1].Solve(new[] { Lit(6f, 2f, Vector3.one) }, null, own, null);
            Assert.IsTrue(rooms[1].Solve(new RoomRadiosity.Lamp[0], incomingUnit, came, null), "the neighbour's light alone lights the room");
            for (int i = 0; i < count; i++)
            {
                var sum = Vector3.Scale(own[i], cold) + Vector3.Scale(came[i], warm);
                Assert.Less((sum - whole[i]).magnitude, 1e-3f + 1e-3f * whole[i].magnitude, $"probe value {i}");
            }
        }

        [Test]
        public void ThingsOnABenchAreLitAsItsTopIs()
        {
            // a probe that would stand inside a bench stands just over it: what lies on the bench is not lit as the inside of a box
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var things = new RoomRadiosity.Surfaces
            {
                Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count],
            };
            // a bench over cells 2..5 × 2..5, from the floor to 0.9 m
            for (int x = 2; x <= 5; x++)
                for (int z = 2; z <= 5; z++)
                {
                    int c = RoomRadiosity.CellIndex(grid, 0, x, z);
                    things.Top[c] = 0.9f;
                    things.Albedo[c] = new Vector3(0.5f, 0.5f, 0.5f);
                }
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count, things);
            var probes = ProbesOf(grid);
            rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, null);
            // the low probe of a bench's cell (0.15 m: inside it): the ceiling's light falls on it, none comes from below
            Assert.Greater(Probe(grid, probes, 0, 4, 4, 2).x, 0.002f, "over the bench: the ceiling's bounce falls on what lies there");
            Assert.AreEqual(0f, Probe(grid, probes, 0, 4, 4, 3).x, 1e-4f, "the bench's own lit top is no light from below for what is in it");
        }

        [Test]
        public void ACabinetUpToTheCeilingIsLitAsWhatStandsBeforeIt()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var things = new RoomRadiosity.Surfaces
            {
                Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count],
            };
            // a cabinet in the cell (0, 4), floor to ceiling: its probes cannot be lifted over it
            int c = RoomRadiosity.CellIndex(grid, 0, 0, 4);
            things.Top[c] = LevelMetrics.WallHeight;
            things.Albedo[c] = new Vector3(0.5f, 0.5f, 0.5f);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count, things);
            var probes = ProbesOf(grid);
            rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, null);
            for (int layer = 0; layer < 2; layer++)
                for (int axis = 0; axis < RoomRadiosity.Axes; axis++)
                {
                    var inside = Probe(grid, probes, layer, 0, 4, axis);
                    var nearest = new[] { Probe(grid, probes, layer, 1, 4, axis), Probe(grid, probes, layer, 0, 3, axis), Probe(grid, probes, layer, 0, 5, axis) };
                    Assert.IsTrue(System.Array.Exists(nearest, v => (v - inside).magnitude < 1e-5f), $"layer {layer}, axis {axis}: the cabinet's probe has a free neighbour's light");
                }
            Assert.Greater(Probe(grid, probes, 0, 0, 4, 2).x, 0.002f, "and that is not darkness");
        }

        [Test]
        public void ASpotsLightInAllIsItsConesSolidAngle()
        {
            Assert.AreEqual(4f * Mathf.PI, RoomRadiosity.SpotFlux(0f, 0f), 1e-4f, "a point light");
            // a hemisphere full to its rim (inner = outer): 2π
            Assert.AreEqual(2f * Mathf.PI, RoomRadiosity.SpotFlux(180f, 179.9f), 0.05f);
            // a soft edge gives less than a hard one of the same outer angle, more than a hard one of the inner
            float soft = RoomRadiosity.SpotFlux(160f, 90f);
            Assert.Less(soft, RoomRadiosity.SpotFlux(160f, 159.9f));
            Assert.Greater(soft, RoomRadiosity.SpotFlux(90f, 89.9f));
        }

        [Test]
        public void AnOpenShadesTopLightsTheCeilingOverTheLampAndLittleBelow()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var probes = ProbesOf(grid);
            // a floor lamp's shade in room 0's middle: 0.4 m wide, its top 1.6 m up
            var top = RoomRadiosity.ShadeTop(new Bounds(new Vector3(2f, 1.4f, 2f), new Vector3(0.4f, 0.3f, 0.4f)));
            Assert.AreEqual(Vector3.up, top.Normal);
            Assert.AreEqual(1.6f, top.Position.y, 0.1f);
            Assert.AreEqual(0.08f, top.Area, 1e-4f);
            Assert.IsTrue(rooms[0].Solve(new RoomRadiosity.Lamp[0], null, probes, null, new[] { top }), "the room is lit by the shade alone");
            rooms[1].Solve(new RoomRadiosity.Lamp[0], null, probes, null);
            // under the ceiling, facing down — the ceiling's own face — over the lamp: lit straight by the top
            float over = Probe(grid, probes, 2, 4, 4, 3).x, aside = Probe(grid, probes, 2, 0, 0, 3).x;
            Assert.Greater(over, aside * 1.5f, "a pool over the lamp, dimmer in the corner");
            Assert.Greater(aside, 0f);
            // near the floor, facing up: only what the lit ceiling sends back down — far less than the ceiling gets
            Assert.Less(Probe(grid, probes, 0, 1, 1, 2).x, over * 0.5f);
            // a plausible size at unit brightness: the 0.08 m² sheet r under the probe — about A / (π r²)
            float r = RoomRadiosity.Heights[2] - top.Position.y;
            Assert.AreEqual(top.Area / (Mathf.PI * r * r), over, over * 0.5f);
            // the room behind the wall: nothing
            for (int layer = 0; layer < RoomRadiosity.Layers; layer++)
                for (int axis = 0; axis < RoomRadiosity.Axes; axis++)
                    for (int x = 8; x < 16; x++)
                        Assert.AreEqual(Vector3.zero, Probe(grid, probes, layer, x, 3, axis), $"room 1, cell {x}, layer {layer}, axis {axis}");
        }
    

        static RoomRadiosity.Lamp Unit(float x, float z) { var l = LampOver(x, z); l.Color = Vector3.one; return l; }

        /// <summary>A hall 12 × 6 m (big enough for its rows to run on all cores) and a small room beyond an open passage, a desk in the hall.</summary>
        static (HousePlan plan, RoomRadiosity.Surfaces things) HallAndRoom()
        {
            var plan = new HousePlan(1, 32, 12);
            for (int z = 0; z < 12; z++)
                for (int x = 0; x < 32; x++) plan.Set(0, x, z, CellKind.Room, x < 24 ? 0 : 1);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 72f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Area = 24f });
            plan.DeriveWalls();
            int wall = plan.Walls.FindIndex(w => w.Separates(0, 1));
            plan.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Open, At = plan.Walls[wall].Length / 2f, Width = 2f });
            var grid = new LightGrid(plan);
            var things = new RoomRadiosity.Surfaces { Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count] };
            for (int x = 6; x <= 11; x++)
                for (int z = 4; z <= 7; z++)
                {
                    int c = RoomRadiosity.CellIndex(grid, 0, x, z);
                    things.Bottom[c] = 0.7f; things.Top[c] = 0.75f; things.Albedo[c] = new Vector3(0.6f, 0.5f, 0.4f);
                }
            return (plan, things);
        }

        [Test]
        public void SolvingARoomsLightsTogetherGivesWhatSolvingEachAloneGives()
        {
            var (plan, things) = HallAndRoom();
            var grid = new LightGrid(plan);
            var glows = new[] { new RoomRadiosity.Glow { Position = new Vector3(0.3f, 1.5f, 3f), Normal = Vector3.right, Area = 1.5f } };
            var none = new RoomRadiosity.Lamp[0];
            var parts = new[]
            {
                new RoomRadiosity.Room.Part { Lamps = new[] { Unit(2f, 2f) } },
                new RoomRadiosity.Room.Part { Lamps = none }, // (lights nothing: stays black, its slot untouched by the others)
                new RoomRadiosity.Room.Part { Lamps = new[] { Unit(9f, 3f), Unit(4f, 5f) } },
                new RoomRadiosity.Room.Part { Lamps = none, Glows = glows },
                new RoomRadiosity.Room.Part { Lamps = none, Glows = glows, Beam = new Vector3(0.6f, -0.8f, 0f) },
            };
            var together = RoomRadiosity.Build(grid, plan.Rooms.Count, things)[0];
            Assert.Greater(together.PatchCount, 500, "big enough for the rows side by side");
            int size = together.ProbeCount * RoomRadiosity.Axes;
            var locals = new Vector3[parts.Length][];
            var throughs = new Vector3[parts.Length][];
            for (int p = 0; p < parts.Length; p++) { locals[p] = new Vector3[size]; throughs[p] = new Vector3[together.LinkCount]; }
            var lit = together.SolveAll(parts, locals, throughs);
            Assert.IsFalse(lit[1]);
            for (int p = 0; p < parts.Length; p++)
            {
                var alone = RoomRadiosity.Build(grid, plan.Rooms.Count, things)[0];
                var local = new Vector3[size];
                var through = new Vector3[alone.LinkCount];
                bool any = alone.Solve(parts[p].Lamps, null, local, through, parts[p].Glows, parts[p].Beam);
                Assert.AreEqual(any, lit[p], $"part {p} lit");
                for (int k = 0; k < size; k++) Assert.AreEqual(local[k], locals[p][k], $"part {p}, probe value {k}");
                for (int k = 0; k < through.Length; k++) Assert.AreEqual(through[k], throughs[p][k], $"part {p}, passage {k}");
            }
        }

        [Test]
        public void SolvingAgainGivesTheSameLight()
        {
            var (plan, things) = HallAndRoom();
            var grid = new LightGrid(plan);
            var room = RoomRadiosity.Build(grid, plan.Rooms.Count, things)[0];
            var lamps = new[] { Unit(9f, 3f) };
            var first = new Vector3[room.ProbeCount * RoomRadiosity.Axes];
            var second = new Vector3[first.Length];
            Assert.IsTrue(room.Solve(lamps, null, first, null));
            room.Solve(lamps, null, second, null);
            CollectionAssert.AreEqual(first, second);
            Assert.Greater(first.Max(v => v.x), 0.01f);
        }
    

        /// <summary>An L of a hall on the ground floor and a room over part of it open to it (a void), furniture in both.</summary>
        static (HousePlan plan, RoomRadiosity.Surfaces things) LAndVoid()
        {
            var plan = new HousePlan(2, 24, 16);
            for (int z = 0; z < 16; z++)
                for (int x = 0; x < 24; x++)
                    if (x < 8 || z < 6) plan.Set(0, x, z, CellKind.Room, 0);
            for (int z = 0; z < 6; z++)
                for (int x = 0; x < 6; x++) plan.Set(1, x, z, CellKind.Room, 0); // (the same room up there: a two-storey part)
            for (int z = 8; z < 16; z++)
                for (int x = 10; x < 24; x++) plan.Set(0, x, z, CellKind.Room, 1);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 64f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Area = 28f });
            plan.DeriveWalls();
            var grid = new LightGrid(plan);
            var things = new RoomRadiosity.Surfaces { Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count] };
            void Box(int f, int x0, int x1, int z0, int z1, float bottom, float top)
            {
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        int c = RoomRadiosity.CellIndex(grid, f, x, z);
                        things.Bottom[c] = f * LevelMetrics.FloorHeight + bottom; things.Top[c] = f * LevelMetrics.FloorHeight + top;
                        things.Albedo[c] = new Vector3(0.5f, 0.5f, 0.5f);
                    }
            }
            Box(0, 2, 5, 10, 12, 0.7f, 0.75f);   // a desk in the L's arm
            Box(0, 12, 13, 1, 4, 0f, 2.75f);     // a cabinet to the ceiling in the L's leg
            Box(0, 14, 20, 11, 11, 0f, 1.2f);    // a counter in the other room
            Box(1, 1, 2, 1, 2, 0f, 1.0f);        // a box upstairs
            return (plan, things);
        }

        /// <summary>Two rooms open to each other, a cabinet to the ceiling in each: a lamp next door meets the cabinet of its own room.</summary>
        static (HousePlan plan, RoomRadiosity.Surfaces things) TallInBoth()
        {
            var plan = TwoRooms(true);
            var grid = new LightGrid(plan);
            var things = new RoomRadiosity.Surfaces { Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count] };
            foreach (var (x, z) in new[] { (1, 1), (11, 4) })
            {
                int c = RoomRadiosity.CellIndex(grid, 0, x, z);
                things.Bottom[c] = 0f; things.Top[c] = LevelMetrics.WallHeight; things.Albedo[c] = new Vector3(0.5f, 0.5f, 0.5f);
            }
            return (plan, things);
        }

        [Test]
        public void TheRoomsOwnCopyOfTheCellsGivesTheSameLightAsTheHouseTables()
        {
            foreach (var (plan, things) in new[] { HallAndRoom(), LAndVoid(), (TwoRooms(true), (RoomRadiosity.Surfaces)null), TallInBoth() })
            {
                var grid = new LightGrid(plan);
                Vector3[][] Light(bool slow)
                {
                    RoomRadiosity.NoRoomTables = slow;
                    try
                    {
                        var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count, things);
                        var result = new Vector3[rooms.Length][];
                        for (int r = 0; r < rooms.Length; r++)
                        {
                            result[r] = new Vector3[rooms[r].ProbeCount * RoomRadiosity.Axes];
                            rooms[r].Solve(new[] { Unit(1.2f, 1.3f), Unit(3.1f, 6.7f), Unit(7.3f, 1.9f), Unit(9.2f, 5.1f), Unit(6.0f, 2.25f) }, null, result[r], null);
                        }
                        return result;
                    }
                    finally { RoomRadiosity.NoRoomTables = false; }
                }
                var fast = Light(false);
                var slow = Light(true);
                Assert.Greater(fast[0].Max(v => v.x), 0.01f, "the first room is lit");
                for (int r = 0; r < fast.Length; r++) CollectionAssert.AreEqual(slow[r], fast[r], $"room {r} of a {plan.NX}×{plan.NZ} plan");
            }
        }

        [Test]
        public void ACellsBoxIsAsHighAsWhatMostlyCoversIt()
        {
            const int n = RoomRadiosity.TopSamples * RoomRadiosity.TopSamples;
            var heights = new float[3 * n];
            // a bench's top over the whole cell, a lamp's arm over a tenth of it: the bench's height, hardly raised
            for (int i = 0; i < n; i++) heights[i] = i < 3 ? 1.45f : 0.9f;
            float bench = RoomRadiosity.TopOf(heights, 0);
            Assert.That(bench, Is.GreaterThan(0.9f).And.LessThan(1.0f), "a thin part over a bench must not lift its box to its own height");
            // a stool's corner: under half of the cell
            for (int i = 0; i < n / 2; i++) heights[n + i] = 0.5f;
            Assert.That(RoomRadiosity.TopOf(heights, n), Is.EqualTo(0f), "a cell under half covered is no box");
            // just over half: a box as high as what is there
            for (int i = 0; i <= n / 2; i++) heights[2 * n + i] = 0.75f;
            Assert.That(RoomRadiosity.TopOf(heights, 2 * n), Is.EqualTo(0.75f).Within(1e-4f));
        }

        [Test]
        public void ALockerAgainstAWallIsABoxThoughTheWallTakesTwoRowsOfItsCell()
        {
            const int side = RoomRadiosity.TopSamples, n = side * side;
            var heights = new float[n];
            var lows = new float[n];
            // the wall on the cell's −z side: the locker stands on the three rows off it, four points of five along the wall
            for (int row = RoomRadiosity.WallRows; row < side; row++)
                for (int col = 0; col < 4; col++) heights[row * side + col] = 2f;
            Assert.That(RoomRadiosity.TopOf(heights, 0), Is.EqualTo(0f), "12 points of 25: no box in the open");
            Assert.That(RoomRadiosity.TopOf(heights, 0, 4), Is.EqualTo(2f).Within(1e-4f), "12 points of the 15 off the wall: a box");
            // one wall leaves 15 points: 8 of them make a box, 7 do not
            System.Array.Clear(heights, 0, n);
            for (int i = 0; i < 7; i++) heights[n - 1 - i] = 2f;
            Assert.That(RoomRadiosity.TopOf(heights, 0, 4), Is.EqualTo(0f), "7 points of 15");
            heights[n - 8] = 2f;
            Assert.That(RoomRadiosity.TopOf(heights, 0, 4), Is.EqualTo(2f).Within(1e-4f), "8 points of 15");
            // between two walls a point's width is left: five points at least, whatever the share
            System.Array.Clear(heights, 0, n);
            for (int i = 0; i < 4; i++) heights[i] = 2f;
            Assert.That(RoomRadiosity.TopOf(heights, 0, 3), Is.EqualTo(0f), "four points are no box");
            heights[4] = 2f;
            Assert.That(RoomRadiosity.TopOf(heights, 0, 3), Is.EqualTo(2f).Within(1e-4f), "five are");
            // a cupboard on the wall (from 1.4 m) with a bench's end under three of its points: a box well off the floor
            for (int i = 0; i < n; i++) { heights[i] = 2.1f; lows[i] = i < 3 ? 0f : 1.4f; }
            Assert.That(RoomRadiosity.BottomOf(heights, lows, 0), Is.GreaterThan(1.2f).And.LessThan(1.4f));
        }

        /// <summary>
        /// The rounds are bounces one by one (development: the room export's ROUNDS, set beside a picture traced with as
        /// many): one round leaves the room its first bounce alone, every further one adds less than the one before.
        /// </summary>
        [Test]
        public void EachRoundIsOneMoreBounce()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            try
            {
                float Sum(int rounds)
                {
                    RoomRadiosity.Rounds = rounds;
                    RoomRadiosity.NoTail = true;
                    var room = RoomRadiosity.Build(grid, plan.Rooms.Count)[0];
                    var light = new Vector3[room.ProbeCount * RoomRadiosity.Axes];
                    Assert.IsTrue(room.Solve(new[] { LampOver(1.5f, 2f) }, null, light, null));
                    return light.Sum(e => e.x);
                }
                float one = Sum(1), two = Sum(2), three = Sum(3);
                Assert.Greater(one, 0f, "the first bounce alone lights the room");
                Assert.AreEqual(one, Sum(0), 1e-4f * one, "no solve runs less than one round");
                Assert.Greater(two, one * 1.05f);
                Assert.Greater(three, two);
                Assert.Less(three - two, two - one, "each bounce carries less than the one before");
            }
            finally
            {
                RoomRadiosity.Rounds = RoomRadiosity.Bounces;
                RoomRadiosity.NoTail = false;
            }
        }

        /// <summary>
        /// An outer window is no wall: its part of the wall sends back what its blinds and glass do, and a wall's piece
        /// the window half covers is half the window's. Glass on furniture sends back only what of it is not see-through.
        /// </summary>
        [Test]
        public void AWindowSendsBackWhatItsBlindsAndGlassDo()
        {
            Assert.That(RoomRadiosity.WindowAlbedo, Is.InRange(0.15f, 0.3f), "far under a painted wall's");
            Assert.Less(RoomRadiosity.WindowAlbedo, 0.5f * RoomRadiosity.WallAlbedo);
            // a storey's wall in four pieces, the window's middle 1.7 m up: the rows' middles lie −1.36, −0.67, 0.02 and 0.71 m from it
            float piece = LevelMetrics.WallHeight / 4f;
            float covered = 0f;
            for (int row = 0; row < 4; row++)
                for (int cell = -4; cell <= 4; cell++)
                    covered += RoomRadiosity.WindowCover(cell * 0.5f + 0.1f, (row + 0.5f) * piece - LevelMetrics.WindowCenterY, LevelMetrics.WindowWidth, 0.5f, piece) * 0.5f * piece;
            Assert.AreEqual(LevelMetrics.WindowWidth * LevelMetrics.WindowHeight, covered, 1e-3f, "the pieces' shares are the window, whole");
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(0f, (0.5f * piece) - LevelMetrics.WindowCenterY, LevelMetrics.WindowWidth, 0.5f, piece), "the wall under the sill is wall");
            Assert.AreEqual(1f, RoomRadiosity.WindowCover(0f, 0f, LevelMetrics.WindowWidth, 0.5f, piece), 1e-5f);
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(LevelMetrics.WindowWidth, 0f, LevelMetrics.WindowWidth, 0.5f, piece), "the wall beside it too");

            // whose wall a piece is: the window looks +z into its room, the piece 2 cm before the wall's line
            Vector3 into = Vector3.forward, near = new Vector3(0.1f, 0f, 0.02f);
            Assert.AreEqual(1f, RoomRadiosity.WindowCover(near, into, into, LevelMetrics.WindowWidth, 0.5f, piece), 1e-5f);
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(new Vector3(0.1f, 0f, -0.02f), -into, into, LevelMetrics.WindowWidth, 0.5f, piece), "the wall's other face is the street's");
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(new Vector3(0.1f, 0f, 0.52f), into, into, LevelMetrics.WindowWidth, 0.5f, piece), "the next wall along is not the window's");
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(near, Vector3.right, into, LevelMetrics.WindowWidth, 0.5f, piece), "nor a wall across it");
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(near + Vector3.up * LevelMetrics.FloorHeight, into, into, LevelMetrics.WindowWidth, 0.5f, piece), "nor the storey above");
            // (turned a quarter: the window looks +x, the wall runs along z)
            Assert.AreEqual(1f, RoomRadiosity.WindowCover(new Vector3(0.02f, 0f, -0.3f), Vector3.right, Vector3.right, LevelMetrics.WindowWidth, 0.5f, piece), 1e-5f);
            Assert.AreEqual(0f, RoomRadiosity.WindowCover(new Vector3(0.02f, 0f, -1.6f), Vector3.right, Vector3.right, LevelMetrics.WindowWidth, 0.5f, piece));

            var white = Vector3.one * 0.9f;
            Assert.AreEqual(0.9f, SurfaceAlbedo.Through(white, 1f).x, 1e-5f, "what is not see-through is paint");
            Assert.AreEqual(RoomRadiosity.GlassReflects, SurfaceAlbedo.Through(white, 0f).x, 1e-5f, "clear glass sends back a little");
            Assert.That(SurfaceAlbedo.Through(white, 0.25f).x, Is.InRange(0.25f, 0.3f));
        }

        /// <summary>
        /// A shut door of glass between two rooms lets the bounced light through as a window between rooms does — its
        /// panes' share of it, and only where the door stands; to the grid the doorway stays shut.
        /// </summary>
        [Test]
        public void AGlassDoorLetsItsShareOfTheBounceThrough()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            // the wall between the rooms runs along z at x = 4 m; a door 1.8 m wide in it, its middle at z = 2 m
            var sides = new System.Collections.Generic.List<(int x, int z, int axis)>();
            RoomRadiosity.DoorSides(new Vector3(4f, 0f, 2f), Vector3.forward, 1.8f, sides);
            CollectionAssert.AreEqual(new[] { (7, 2, 0), (7, 3, 0), (7, 4, 0), (7, 5, 0) }, sides, "the cell sides in the door's clear width (1.6 m)");
            sides.Clear();
            RoomRadiosity.DoorSides(new Vector3(2f, 0f, 4f), Vector3.right, 1.8f, sides);
            CollectionAssert.AreEqual(new[] { (2, 7, 1), (3, 7, 1), (4, 7, 1), (5, 7, 1) }, sides, "and of a door in a wall along x");

            RoomRadiosity.Room[] With(float share, float returns = 0f)
            {
                var panes = new System.Collections.Generic.Dictionary<(int f, int x, int z, int axis), (float passes, float returns, float sill, float head)>();
                for (int z = 2; z <= 5; z++) panes[(0, 7, z, 0)] = (share, returns, 0f, LevelMetrics.DoorHeight);
                return RoomRadiosity.Build(grid, plan.Rooms.Count, new RoomRadiosity.Surfaces { Panes = panes });
            }
            Vector3 Beyond(RoomRadiosity.Room[] rooms)
            {
                var probes = ProbesOf(grid);
                var through = new Vector3[rooms[0].LinkCount];
                rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, through);
                var incoming = new Vector3[rooms[1].LinkCount];
                for (int k = 0; k < incoming.Length; k++)
                {
                    var (other, theirs) = rooms[1].LinkTo(k);
                    Assert.AreEqual(0, other);
                    incoming[k] = through[theirs] * rooms[1].LinkShare(k);
                }
                rooms[1].Solve(new RoomRadiosity.Lamp[0], incoming, probes, new Vector3[rooms[1].LinkCount]);
                return Probe(grid, probes, 1, 9, 3, 1); // (beside the door, facing it)
            }

            Assert.AreEqual(0, RoomRadiosity.Build(grid, plan.Rooms.Count)[0].LinkCount, "no door of glass: the wall is shut");
            var half = With(0.5f);
            Assert.Greater(half[0].LinkCount, 0);
            Assert.AreEqual(half[0].LinkCount, half[1].LinkCount, "the door is the same hole on both sides");
            Assert.AreEqual(4 * 3, half[0].LinkCount, "four cells wide, the door's height in three pieces: the wall over it stays wall");
            for (int k = 0; k < half[1].LinkCount; k++) Assert.AreEqual(0.5f, half[1].LinkShare(k));
            Assert.IsFalse(grid.Opens(0, 7, 3, 1, 0), "the grid's doorway stays shut: no lamp is drawn through it for this");
            var clear = Beyond(With(1f));
            var dim = Beyond(half);
            Assert.Greater(clear.x, 0.002f, "the room beyond is lit through the door");
            Assert.AreEqual(0.5f, dim.x / clear.x, 0.04f, "by the panes' share");

            // what the door does not let through it partly sends back into the lit room, and no more gets through for that
            Vector3 Before(RoomRadiosity.Room[] rooms, out Vector3 reached)
            {
                var probes = ProbesOf(grid);
                var through = new Vector3[rooms[0].LinkCount];
                rooms[0].Solve(new[] { LampOver(2f, 2f) }, null, probes, through);
                reached = through[0];
                return Probe(grid, probes, 1, 6, 3, 0); // (in the lit room, a step before the door, facing it)
            }
            var black = Before(With(0.5f), out var reachedBlack);
            var grey = Before(With(0.5f, 0.5f), out var reachedGrey);
            Assert.Greater(grey.x, black.x * 1.02f, "the door's own share comes back");
            Assert.AreEqual(reachedBlack.x, reachedGrey.x, reachedBlack.x * 0.2f, "what reaches the door is the room's light, not the door's own");
            // and in the room beyond the door sends on all that came through: its own share is of that room's light only
            var beyondGrey = Beyond(With(0.5f, 0.5f));
            Assert.GreaterOrEqual(beyondGrey.x, dim.x * 0.98f, "what came through is not dimmed by what the door sends back");
            Assert.Less(beyondGrey.x, dim.x * 1.35f);
        }

        /// <summary>A crawl way in the wall between two rooms lets the bounced light through from its sill to its head: wall under it and over it.</summary>
        [Test]
        public void ACrawlWayLetsTheBounceThroughAboveItsSill()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            RoomRadiosity.Room[] With(float sill, float head)
            {
                var panes = new System.Collections.Generic.Dictionary<(int f, int x, int z, int axis), (float passes, float returns, float sill, float head)>
                {
                    [(0, 7, 3, 0)] = (LampBakeDoors.Grille, 0f, sill, head), [(0, 7, 4, 0)] = (LampBakeDoors.Grille, 0f, sill, head),
                };
                return RoomRadiosity.Build(grid, plan.Rooms.Count, new RoomRadiosity.Surfaces { Panes = panes });
            }
            var rooms = With(LevelMetrics.VentSill, LevelMetrics.VentSill + LevelMetrics.VentHeight);
            Assert.Greater(rooms[0].LinkCount, 0, "a hole in the wall");
            Assert.AreEqual(rooms[0].LinkCount, rooms[1].LinkCount, "the same from both sides");
            for (int k = 0; k < rooms[1].LinkCount; k++) Assert.AreEqual((0, k), rooms[1].LinkTo(k), "each piece meets its other side");
            Assert.Less(rooms[0].LinkCount, With(0f, LevelMetrics.WallHeight)[0].LinkCount, "not the whole wall");
            // (the wall's pieces and the hole's together are the wall as it was)
            float Wall(RoomRadiosity.Room[] of) => of[0].TotalArea;
            Assert.AreEqual(Wall(RoomRadiosity.Build(grid, plan.Rooms.Count)), Wall(rooms), 1e-3f, "wall under it and over it, nothing twice");
        }

        /// <summary>
        /// A wall reads the probe of the cell before it, and its light is gathered half a cell back, at the wall, not at
        /// the probe: the lit floor at its foot counts (gathered at the probe that strip lay edge-on or behind, and
        /// walls came out short). The same on all four sides.
        /// </summary>
        [Test]
        public void AWallsLightCountsTheFloorAtItsFoot()
        {
            var plan = TwoRooms();
            var grid = new LightGrid(plan);
            // room 0 is 4 × 4 m; a lamp over the cell at the foot of a wall, and what that wall reads at the floor's height
            float Read(float back, float lampX, float lampZ, int x, int z, int axis)
            {
                RoomRadiosity.Back = back;
                try
                {
                    // (the values as solved, not packed for the card: the four walls must agree to a thousandth)
                    var solved = RoomRadiosity.Build(grid, plan.Rooms.Count)[0];
                    var light = new Vector3[solved.ProbeCount * RoomRadiosity.Axes];
                    solved.Solve(new[] { LampOver(lampX, lampZ) }, null, light, null);
                    int at = Enumerable.Range(0, solved.ProbeCount).First(i => solved.ProbeOf(i) == RoomRadiosity.ProbeIndex(grid, 0, 0, x, z));
                    return light[at * RoomRadiosity.Axes + axis].x;
                }
                finally { RoomRadiosity.Back = RoomRadiosity.ProbeBack; }
            }
            // (the wall at x = 0 looks along +x: axis 0; at x = 4 along −x: 1; at z = 0 along +z: 4; at z = 4 along −z: 5)
            var walls = new (float lampX, float lampZ, int x, int z, int axis)[]
            {
                (0.25f, 2.25f, 0, 4, 0), (3.75f, 2.25f, 7, 4, 1), (2.25f, 0.25f, 4, 0, 4), (2.25f, 3.75f, 4, 7, 5),
            };
            float first = 0f;
            foreach (var w in walls)
            {
                float now = Read(RoomRadiosity.ProbeBack, w.lampX, w.lampZ, w.x, w.z, w.axis);
                float before = Read(0f, w.lampX, w.lampZ, w.x, w.z, w.axis);
                Assert.Greater(now, 0.01f, $"axis {w.axis}");
                Assert.Greater(now, before * 1.3f, $"axis {w.axis}: gathered at the probe, the floor under it gave the wall nothing");
                Assert.Less(now, before * 2.2f, $"axis {w.axis}");
                if (first == 0f) first = now;
                else Assert.AreEqual(first, now, first * 0.001f, $"axis {w.axis}: the four walls of a square room read alike");
            }
            // a face a cell further in has that strip of floor behind it
            Assert.Greater(Read(RoomRadiosity.ProbeBack, 0.25f, 2.25f, 0, 4, 0), Read(RoomRadiosity.ProbeBack, 0.25f, 2.25f, 1, 4, 0));

            // the share itself: nothing from behind the face or from a patch that looks away, and as the two cosines say
            Assert.AreEqual(0f, RoomRadiosity.Room.Falls(0.25f, 0f, 1f, -1f));
            Assert.AreEqual(0f, RoomRadiosity.Room.Falls(0.25f, -0.5f, 1f, -1f));
            Assert.AreEqual(0f, RoomRadiosity.Room.Falls(0.25f, 0.5f, 1f, 0.2f));
            // (a patch of 0.25 m² 2 m straight before the face, facing it: 0.25 ÷ (π 4 + 0.25))
            Assert.AreEqual(0.25f / (Mathf.PI * 4f + 0.25f), RoomRadiosity.Room.Falls(0.25f, 2f, 4f, -2f), 1e-6f);
        }
    }
}
