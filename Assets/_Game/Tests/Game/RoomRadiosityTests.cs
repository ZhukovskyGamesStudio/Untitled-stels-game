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

        static uint[] ProbesOf(RoomFill.Grid grid) => new uint[grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes];

        static RoomRadiosity.Lamp LampOver(float x, float z) => new()
        {
            Position = new Vector3(x, LevelMetrics.WallHeight - 0.1f, z),
            Color = new Vector3(3.6f, 3.6f, 3.6f),
            Range = 8f, Outer = 150f, Inner = 90f,
        };

        static Vector3 Probe(RoomFill.Grid grid, uint[] probes, int layer, int x, int z, int axis) =>
            RoomRadiosity.Unpack(probes[RoomRadiosity.ProbeIndex(grid, 0, layer, x, z) * RoomRadiosity.Axes + axis]);

        [Test]
        public void TheLampsLightBouncesOntoTheCeilingAndStaysInItsRoom()
        {
            var plan = TwoRooms();
            var grid = new RoomFill.Grid(plan);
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

        /// <summary>The light budget takes panels in and out as the player walks: what each gives the probes is worked out once, at unit colour, and added up (RoomFillField).</summary>
        [Test]
        public void PanelsWorkedOutOneByOneAddUpToAllOfThem()
        {
            var plan = TwoRooms();
            var room = RoomRadiosity.Build(new RoomFill.Grid(plan), plan.Rooms.Count)[0];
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
            var grid = new RoomFill.Grid(plan);
            foreach (var room in RoomRadiosity.Build(grid, plan.Rooms.Count))
            {
                var spans = RoomFillField.SpansOf(room, grid.NX * grid.NZ);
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
            var grid = new RoomFill.Grid(plan);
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
            RoomFillField.GlowsOf(new Vector3(0f, LevelMetrics.WindowCenterY, 2f), 90f, glows);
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
            var grid = new RoomFill.Grid(plan);
            var rooms = RoomRadiosity.Build(grid, plan.Rooms.Count);
            var probes = ProbesOf(grid);
            // a window in room 0's outer wall (x = 0), its inner side turned to +x
            var glows = new System.Collections.Generic.List<RoomRadiosity.Glow>();
            RoomFillField.GlowsOf(new Vector3(0f, LevelMetrics.WindowCenterY, 2f), 90f, glows);
            Assert.Greater(glows.Count, 1, "a window is solved in pieces");
            float area = 0f;
            foreach (var g in glows)
            {
                Assert.Less(Vector3.Distance(g.Normal, Vector3.right), 1e-4f, "it faces into the room");
                Assert.AreEqual(RoomFillField.GlowInset, g.Position.x, 1e-4f, "a step inside the wall");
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
        /// What makes a switch instant (RoomFillField keeps each lamp group's solve at unit colour and multiplies): the room
        /// under two lamps is the room under each, times its colour, added.
        /// </summary>
        [Test]
        public void ARoomsLightIsTheSumOfItsLampsEachTimesItsColour()
        {
            var plan = TwoRooms();
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
            var grid = new RoomFill.Grid(plan);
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
                var grid = new RoomFill.Grid(plan);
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
    }
}
