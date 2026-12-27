using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// Step 3 of the render plan: the light a room gets through its doorways in the house's baked lamp shadows
    /// (<see cref="LampBakeDoors"/>: the rules the kernel and the shader repeat, and with a graphics device the bake of
    /// two rooms and a doorway), and the small shadow maps of what moves (<see cref="MoverShadowRules"/>, and with a
    /// graphics device a map as <see cref="MoverShadows"/> draws it).
    /// </summary>
    public class LampBakeDoorsTests
    {
        /// <summary>Two rooms 4 x 4 m side by side along x (cells 0..7 and 8..15), a wall between them with a doorway a metre wide in its middle.</summary>
        static HousePlan TwoRooms(EdgeType kind = EdgeType.Door)
        {
            var plan = new HousePlan(1, 16, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 16; x++) plan.Set(0, x, z, CellKind.Room, x < 8 ? 0 : 1);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Area = 16f });
            plan.DeriveWalls();
            int wall = plan.Walls.FindIndex(w => w.Separates(0, 1));
            plan.Openings.Add(new PlanOpening { Wall = wall, Kind = kind, At = plan.Walls[wall].Length / 2f, Width = 1f });
            return plan;
        }

        [Test]
        public void ADoorwayAndACrawlWayAreSeenFromBothTheirRoomsAndALiftFromNeither()
        {
            var sides = LampBakeDoors.Sides(TwoRooms());
            Assert.AreEqual(2, sides.Count);
            Assert.AreEqual((0, 1), (sides[0].Room, sides[0].Behind), "sorted by the room lit");
            Assert.AreEqual((1, 0), (sides[1].Room, sides[1].Behind));
            foreach (var side in sides)
            {
                Assert.AreEqual(4f, side.Centre.x, 1e-3f);
                Assert.AreEqual(2f, side.Centre.y, 1e-3f);
                Assert.AreEqual(0.5f, side.Half, 1e-3f);
                Assert.AreEqual(1f, Mathf.Abs(side.Along.y), 1e-3f, "the wall runs along z");
                Assert.Less(side.Low, 0f);
                Assert.Greater(side.High, LevelMetrics.WallHeight);
            }
            Assert.AreEqual(2, LampBakeDoors.Sides(TwoRooms(EdgeType.Vent)).Count, "a crawl way is a straight hole through the wall");
            Assert.IsEmpty(LampBakeDoors.Sides(TwoRooms(EdgeType.Lift)));
            Assert.AreEqual(2, LampBakeDoors.Sides(TwoRooms(EdgeType.Breach)).Count);
        }

        /// <summary>
        /// A gallery over a hall two storeys high: its railing is an opening between the gallery and the hall (whose
        /// void is all the plan names on that side), a storey up; without the railing the wall there is shut.
        /// </summary>
        [Test]
        public void AGallerysRailingOpensOntoTheHallUnderIt()
        {
            HousePlan Hall(bool railing)
            {
                var plan = new HousePlan(2, 16, 8);
                for (int z = 0; z < 8; z++)
                    for (int x = 0; x < 16; x++)
                    {
                        plan.Set(0, x, z, CellKind.Room, 0);
                        plan.Set(1, x, z, x < 8 ? CellKind.Void : CellKind.Room, x < 8 ? 0 : 1);
                    }
                plan.Rooms.Add(new PlanRoom { Id = 0, Area = 32f, Levels = 2 });
                plan.Rooms.Add(new PlanRoom { Id = 1, Floor = 1, Area = 16f });
                plan.DeriveWalls((f, voidRoom, other) => railing);
                return plan;
            }
            var sides = LampBakeDoors.Sides(Hall(true));
            Assert.AreEqual(2, sides.Count);
            Assert.AreEqual((0, 1), (sides[0].Room, sides[0].Behind), "the hall is lit through it by the gallery's lamps");
            Assert.AreEqual((1, 0), (sides[1].Room, sides[1].Behind), "and the gallery by the hall's");
            foreach (var side in sides)
            {
                Assert.AreEqual(-1, side.Opening, "the whole railing, no opening of the plan");
                Assert.AreEqual(4f, side.Centre.x, 1e-3f);
                Assert.AreEqual(2f, side.Half, 1e-3f, "the gallery's whole edge");
                Assert.AreEqual(LevelLayout.FloorY(1), side.Low, 0.1f, "a storey up");
            }
            // (from the hall's floor to a lamp over the gallery: over the railing, not through the slab's edge under it)
            Assert.IsTrue(LampBakeDoors.Passes(new Vector3(1f, 1f, 2f), new Vector3(6f, LevelLayout.FloorY(1) + 2.7f, 2f), sides[0]));
            Assert.IsFalse(LampBakeDoors.Passes(new Vector3(1f, 1f, 2f), new Vector3(6f, 2.7f, 2f), sides[0]), "under the gallery: below the railing's opening");
            Assert.IsEmpty(LampBakeDoors.Sides(Hall(false)), "a wall round the void is shut");
        }

        [Test]
        public void AWayPassesOnlyThroughTheOpening()
        {
            var side = LampBakeDoors.Sides(TwoRooms())[0];
            var from = new Vector3(2f, 1f, 2f);
            Assert.IsTrue(LampBakeDoors.Passes(from, new Vector3(6f, 2.7f, 2f), side), "straight through the doorway");
            Assert.IsTrue(LampBakeDoors.Passes(new Vector3(6f, 2.7f, 2f), from, side), "and back");
            Assert.IsFalse(LampBakeDoors.Passes(from, new Vector3(6f, 2.7f, 3.5f), side), "past the jamb: through the wall");
            Assert.IsFalse(LampBakeDoors.Passes(from, new Vector3(3f, 2.7f, 2f), side), "both ends in one room");
            Assert.IsFalse(LampBakeDoors.Passes(from, new Vector3(6f, 6f, 2f), side), "over the storey");
            Assert.IsFalse(LampBakeDoors.Passes(from, new Vector3(2f, 2.7f, 3f), side), "along the wall");
        }

        [Test]
        public void SidesOfOneColourNeverShareAByteAndASmallHouseGivesEachItsOwn()
        {
            // 150 rooms in a row, a doorway between each two: 298 sides, five colours
            var sides = new List<LampBakeDoors.Side>();
            var colourOf = new Dictionary<int, byte>();
            for (int room = 0; room < 150; room++)
            {
                colourOf[room] = (byte)(1 + room % 5);
                if (room > 0) sides.Add(new LampBakeDoors.Side { Room = room, Behind = room - 1 });
                if (room < 149) sides.Add(new LampBakeDoors.Side { Room = room, Behind = room + 1 });
            }
            LampBakeDoors.Bytes(sides, colourOf);
            Assert.IsTrue(sides.All(s => s.Byte >= LampBakeDoors.FirstByte && s.Byte <= LampBakeDoors.LastByte), "each has a byte: neither none nor the mark of a solid");
            Assert.AreEqual(sides.Count, sides.Select(s => (colourOf[s.Room], s.Byte)).Distinct().Count(), "a colour and a byte name one side");
            Assert.AreEqual(254, sides.Take(254).Select(s => s.Byte).Distinct().Count(), "the first 254 sides each have a byte no other has");
            Assert.LessOrEqual(sides.GroupBy(s => s.Byte).Max(g => g.Count()), 2, "past that the bytes are shared evenly");
            // (a room of no colour gets none)
            var lost = new List<LampBakeDoors.Side> { new() { Room = 7, Behind = 8 } };
            LampBakeDoors.Bytes(lost, new Dictionary<int, byte>());
            Assert.AreEqual(0, lost[0].Byte);
        }

        [Test]
        public void AShutDoorLetsNothingByAndAGlazedOneMost()
        {
            Assert.AreEqual(1f, LampBakeDoors.Let(false, false, false, 0f), "no door");
            Assert.AreEqual(0f, LampBakeDoors.Let(true, false, true, 0f), "shut");
            Assert.AreEqual(0.5f, LampBakeDoors.Let(true, false, false, 0.5f), 1e-6f, "half open");
            Assert.AreEqual(1f, LampBakeDoors.Let(true, false, false, 1f), "open");
            Assert.AreEqual(LampBakeDoors.Glazed, LampBakeDoors.Let(true, true, true, 0f), 1e-6f, "glass, shut");
            Assert.AreEqual(1f, LampBakeDoors.Let(true, true, false, 1f), 1e-6f, "glass, open");
        }

        [Test]
        public void WhatAPointKeepsComesBackAsTheLightThatCame()
        {
            const float came = 0.02f; // (in the kernel's units: the brightest face counts 1)
            var kept = new Vector3(LampBakeDoors.Encode(came), LampBakeDoors.Encode(came * 0.5f), 0f);
            Assert.AreEqual(came / LampBakeDoors.Most, LampBakeDoors.Light(kept, Vector3.up), 1e-5f, "a floor: what came from above");
            Assert.AreEqual(came * 0.5f / LampBakeDoors.Most, LampBakeDoors.Light(kept, Vector3.left), 1e-5f, "a wall across x, either way it faces");
            Assert.AreEqual(0f, LampBakeDoors.Light(kept, Vector3.down), 1e-6f, "a ceiling: nothing from a fixture");
            Assert.AreEqual(1f, LampBakeDoors.Encode(10f), "more than the map holds is cut");
            // the table's entry gives the rest: the room behind's colour and strength, the lamp's shape, the door
            var colour = new Vector3(2f, 1.8f, 1.6f);
            float lum = 0.2126f * colour.x + 0.7152f * colour.y + 0.0722f * colour.z;
            var light = LampBakeDoors.Entry(colour, 3f, 2.26f, 0.5f) * LampBakeDoors.Light(kept, Vector3.up);
            Assert.AreEqual(came * 3f * 2.26f * 0.5f, 0.2126f * light.x + 0.7152f * light.y + 0.0722f * light.z, 1e-5f, "as bright as the fixtures behind make it, by what the door lets by");
            Assert.AreEqual(colour.x / lum, light.x / (came * 3f * 2.26f * 0.5f), 1e-4f, "in their colour");
            Assert.AreEqual(Vector3.zero, LampBakeDoors.Entry(colour, 3f, 2.26f, 0f), "a shut door");
            Assert.AreEqual(Vector3.zero, LampBakeDoors.Entry(Vector3.zero, 0f, 2.26f, 1f), "a dark room behind");
        }

        /// <summary>
        /// A place between the map's points takes each opening's light by itself (<see cref="LampBakeDoors.Read"/>, what the
        /// shader does): the light of one opening does not stop at the side of a cell whose points name another first, and
        /// a shut opening's light is not lent to an open one.
        /// </summary>
        [Test]
        public void APlaceBetweenPointsTakesEachOpeningsLightByItself()
        {
            // points along x: on the first two sides of the cell opening 1 is the strongest, on the last two opening 2 — both reach all
            var one = new Vector3(0.5f, 0f, 0f);
            var two = new Vector3(0.6f, 0f, 0f);
            var points = new (Vector3, byte)[16];
            for (int i = 0; i < 8; i++)
            {
                bool far = (i & 1) != 0;
                points[i] = far ? (two, (byte)2) : (one, (byte)1);
                points[i + 8] = far ? (one, (byte)1) : (two, (byte)2);
            }
            // (the second opening's door is shut)
            Vector3 Table(int opening) => opening == 1 ? Vector3.one : Vector3.zero;
            for (float x = 0f; x <= 1f; x += 0.1f)
                Assert.AreEqual(0.25f, LampBakeDoors.Read(points, new Vector3(x, 0.3f, 0.7f), Vector3.up, Table).x, 1e-5f, $"the open doorway's light is even across the cell, at {x}");
            // the first opening's light ends between the points: it fades, whatever the points beyond name
            for (int i = 0; i < 8; i++)
                if ((i & 1) != 0) points[i + 8] = (Vector3.zero, (byte)0);
            float last = 0.25f;
            for (float x = 0.05f; x <= 1f; x += 0.05f)
            {
                float now = LampBakeDoors.Read(points, new Vector3(x, 0.5f, 0.5f), Vector3.up, Table).x;
                Assert.Less(now, last, "it fades");
                Assert.Less(last - now, 0.03f, "and is not cut half way");
                last = now;
            }
            Assert.AreEqual(0f, LampBakeDoors.Read(points, Vector3.right, Vector3.up, Table).x, 1e-5f);
            // both open: they add up
            Assert.AreEqual(0.25f + 0f, LampBakeDoors.Read(points, Vector3.zero, Vector3.up, Table).x, 1e-5f);
            Assert.AreEqual(0.25f + 0.36f, LampBakeDoors.Read(points, Vector3.zero, Vector3.up, _ => Vector3.one).x, 1e-5f);
        }

        /// <summary>
        /// A room's doors' map is baked anew only over the plan cells a changed fixture can light through an opening
        /// (<see cref="LampBakeDoors.Reaches"/>): the rule never leaves out a cell that holds a point the kernel would go to
        /// the fixture from — the kernel's own test, tried at many points of many cells — and leaves out the cells far to the
        /// side, behind the fixture's own wall and out of its range.
        /// </summary>
        [Test]
        public void ACellAFixtureLightsThroughAnOpeningIsNeverLeftOut()
        {
            // (the kernel's test for a point, LampBake.urtshader BakeDoors, on the plan)
            static bool Kernel(LampBakeDoors.Side side, Vector2 c, float size, float range, Vector2 p)
            {
                if (!((c - p).sqrMagnitude < range * range)) return false;
                var n = new Vector2(-side.Along.y, side.Along.x);
                float mine = Vector2.Dot(side.Centre - p, n), across = Vector2.Dot(c - p, n);
                if (Mathf.Abs(across) < 1e-5f) return false;
                float t = mine / across;
                if (t <= 0f || t >= 1f) return false;
                return Mathf.Abs(Vector2.Dot(p + (c - p) * t - side.Centre, side.Along)) <= side.Half + size;
            }
            var rng = new System.Random(17);
            float Roll(float lo, float hi) => lo + (hi - lo) * (float)rng.NextDouble();
            int reached = 0, left = 0;
            for (int i = 0; i < 400; i++)
            {
                float turn = Roll(0f, Mathf.PI * 2f);
                var side = new LampBakeDoors.Side { Centre = new Vector2(Roll(-3f, 3f), Roll(-3f, 3f)), Along = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), Half = Roll(0.3f, 1.5f), Byte = 1 };
                var c = side.Centre + new Vector2(Roll(-8f, 8f), Roll(-8f, 8f));
                float size = Roll(0.2f, 0.8f), range = Roll(3f, 12f);
                for (int k = 0; k < 40; k++)
                {
                    var cell = new Rect(side.Centre.x + Mathf.Floor(Roll(-24f, 24f)) * 0.5f, side.Centre.y + Mathf.Floor(Roll(-24f, 24f)) * 0.5f, 0.5f, 0.5f);
                    bool any = false;
                    for (int z = 0; z < 8 && !any; z++)
                        for (int x = 0; x < 8 && !any; x++) any = Kernel(side, c, size, range, new Vector2(cell.xMin + (x + 0.5f) / 8f * cell.width, cell.yMin + (z + 0.5f) / 8f * cell.height));
                    bool says = LampBakeDoors.Reaches(side, c, size, range, cell);
                    if (any) Assert.IsTrue(says, $"wall at {side.Centre} along {side.Along} half {side.Half}, fixture {c} size {size} range {range}: cell {cell} holds a lit point and is left out");
                    if (says) reached++; else left++;
                }
            }
            Assert.Greater(left, reached, "most cells round an opening are not behind it for a given fixture: the rule narrows");
            // (a wall along z at x 4 with a doorway a metre wide at z 2, a fixture two metres behind it)
            var door = new LampBakeDoors.Side { Centre = new Vector2(4f, 2f), Along = new Vector2(0f, 1f), Half = 0.5f, Byte = 1 };
            var lamp = new Vector2(6f, 2f);
            Assert.IsTrue(LampBakeDoors.Reaches(door, lamp, 0.3f, 10f, new Rect(2f, 1.75f, 0.5f, 0.5f)), "straight before the doorway");
            Assert.IsFalse(LampBakeDoors.Reaches(door, lamp, 0.3f, 10f, new Rect(3f, 6f, 0.5f, 0.5f)), "by the wall, four metres to the side of the doorway");
            Assert.IsFalse(LampBakeDoors.Reaches(door, lamp, 0.3f, 10f, new Rect(5f, 1.75f, 0.5f, 0.5f)), "on the fixture's own side of the wall");
            Assert.IsFalse(LampBakeDoors.Reaches(door, lamp, 0.3f, 3f, new Rect(1f, 1.75f, 0.5f, 0.5f)), "further than the light goes");
        }

        [Test]
        public void ADoorIsFoundByItsPlaceInItsWall()
        {
            var plan = TwoRooms();
            Assert.AreEqual(0, LampBakeDoors.OpeningAt(plan, new Vector3(4.1f, 0f, 2.2f)));
            Assert.AreEqual(-1, LampBakeDoors.OpeningAt(plan, new Vector3(4f, 0f, 3.5f)), "nothing stands there");
            Assert.AreEqual(-1, LampBakeDoors.OpeningAt(plan, new Vector3(4f, LevelMetrics.FloorHeight, 2f)), "another storey");
        }

        [Test]
        public void TheNearestFixturesWithSomeoneUnderThemGetAMap()
        {
            var lights = new List<Vector3>();
            for (int i = 0; i < 12; i++) lights.Add(new Vector3(i * 3f, 2.7f, 0f));
            var movers = new List<Vector3> { new(3f, 0f, 1f), new(30f, 0f, 0f) };
            var picked = new List<int>();
            MoverShadowRules.Pick(lights, movers, new Vector3(0f, 1.6f, 0f), picked);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, picked, "those within reach of the one at x = 3, nearest the eye first; the one at 30 m is past the eye's reach");
            movers.Clear();
            for (int i = 0; i < 12; i++) movers.Add(new Vector3(i * 3f, 0f, 0f));
            MoverShadowRules.Pick(lights, movers, new Vector3(0f, 1.6f, 0f), picked);
            Assert.AreEqual(MoverShadowRules.Max, picked.Count, "no more than the texture has maps");
            CollectionAssert.AreEqual(Enumerable.Range(0, MoverShadowRules.Max), picked);
            Assert.IsFalse(MoverShadowRules.Under(new Vector3(0f, 2.7f, 0f), new Vector3(0f, -LevelMetrics.FloorHeight, 0f)), "the storey below");
            Assert.IsFalse(MoverShadowRules.Under(new Vector3(0f, 2.7f, 0f), new Vector3(0f, 2.6f, 0f)), "level with the light");
        }

        [Test]
        public void APlaceFallsInTheMapByItsBearingFromTheLight()
        {
            var light = new Vector3(10f, 2.7f, 20f);
            Assert.IsTrue(MoverShadowRules.Texel(light, new Vector3(10f, 0f, 20f), out var under, out float drop));
            Assert.AreEqual(MoverShadowRules.Side / 2f, under.x, 1e-3f);
            Assert.AreEqual(MoverShadowRules.Side / 2f, under.y, 1e-3f);
            Assert.AreEqual(2.7f, drop, 1e-5f);
            Assert.IsTrue(MoverShadowRules.Texel(light, new Vector3(11f, 0f, 20f), out var east, out _));
            Assert.IsTrue(MoverShadowRules.Texel(light, new Vector3(10f, 0f, 21f), out var north, out _));
            Assert.Greater(east.x, under.x + 10f, "the column grows with x");
            Assert.AreEqual(under.y, east.y, 1e-3f);
            Assert.Greater(north.y, under.y + 10f, "the row grows with z");
            // (60 degrees to each side: 2.7 m down, the edge is 4.68 m out)
            Assert.IsTrue(MoverShadowRules.Texel(light, new Vector3(14.5f, 0f, 20f), out _, out _));
            Assert.IsFalse(MoverShadowRules.Texel(light, new Vector3(14.8f, 0f, 20f), out _, out _), "past the map's edge");
            Assert.IsFalse(MoverShadowRules.Texel(light, new Vector3(10f, 3f, 20f), out _, out _), "over the light");
            Assert.IsFalse(MoverShadowRules.Texel(light, new Vector3(10f, -3f, 20f), out _, out _), "further under it than the map keeps");
            // the smear of a shadow's edge: none where the caster touches the place, wider the further under it
            Assert.AreEqual(0f, MoverShadowRules.Penumbra(0.4f, 2f, 2f));
            Assert.Greater(MoverShadowRules.Penumbra(0.4f, 1f, 2.7f), MoverShadowRules.Penumbra(0.4f, 2f, 2.7f));
            // (a panel 0.8 m across, a shoulder 1.2 m under it, the floor 2.7 m: an edge a metre wide, 27 texels)
            Assert.AreEqual(2f * 0.4f * 1.5f / 1.2f * MoverShadowRules.Side * MoverShadowRules.Scale / 2.7f, MoverShadowRules.Penumbra(0.4f, 1.2f, 2.7f), 1e-4f);
            Assert.AreEqual(27.4f, MoverShadowRules.Penumbra(0.4f, 1.2f, 2.7f), 0.1f);
            // the copy of the map an edge is read from: the map itself up to a texel and a third, the coarsest past 43
            Assert.AreEqual(0f, MoverShadowRules.Level(1f));
            Assert.AreEqual(2f, MoverShadowRules.Level(4f / 0.75f), 1e-4f);
            Assert.AreEqual(MoverShadowRules.Levels, MoverShadowRules.Level(100f));
            // what is left of the light: all of it under nothing, or under what is level with the place; none wholly under a body
            Assert.AreEqual(1f, MoverShadowRules.Open(0f, 1f, 2.7f));
            Assert.AreEqual(1f, MoverShadowRules.Open(1f, 2.7f, 2.7f));
            Assert.AreEqual(0f, MoverShadowRules.Open(1f, 1.2f, 2.7f));
            Assert.AreEqual(0.6f, MoverShadowRules.Open(0.4f, 1.2f, 2.7f), 1e-5f);
            // whoever may fall in the map is drawn in it, further out than who gets a fixture its map
            Assert.IsTrue(MoverShadowRules.Under(light, new Vector3(13f, 0f, 20f)));
            Assert.IsFalse(MoverShadowRules.Under(light, new Vector3(16f, 0f, 20f)));
            Assert.IsTrue(MoverShadowRules.InView(light, new Vector3(16f, 0f, 20f)));
            Assert.IsFalse(MoverShadowRules.InView(light, new Vector3(20f, 0f, 20f)));
            Assert.IsFalse(MoverShadowRules.InView(light, new Vector3(13f, 4.45f, 20f)), "on the storey above");
        }

        static Mesh Box(Vector3 min, Vector3 max)
        {
            var d = max - min;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Face(Vector3 o, Vector3 u, Vector3 v)
            {
                int at = vertices.Count;
                vertices.AddRange(new[] { o, o + u, o + u + v, o + v });
                triangles.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            }
            Face(new Vector3(min.x, max.y, min.z), new Vector3(0f, 0f, d.z), new Vector3(d.x, 0f, 0f));
            Face(min, new Vector3(d.x, 0f, 0f), new Vector3(0f, 0f, d.z));
            Face(new Vector3(max.x, min.y, min.z), new Vector3(0f, d.y, 0f), new Vector3(0f, 0f, d.z));
            Face(min, new Vector3(0f, 0f, d.z), new Vector3(0f, d.y, 0f));
            Face(new Vector3(min.x, min.y, max.z), new Vector3(d.x, 0f, 0f), new Vector3(0f, d.y, 0f));
            Face(min, new Vector3(0f, d.y, 0f), new Vector3(d.x, 0f, 0f));
            var mesh = new Mesh { name = "LampBakeDoorsTests box", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw;
            mesh.indexBufferTarget |= GraphicsBuffer.Target.Raw;
            mesh.UploadMeshData(false);
            return mesh;
        }

        /// <summary>
        /// The doors' bake on the GPU (skipped where there is none): two rooms 4 x 4 m, a wall between them with a
        /// doorway a metre wide, one fixture in the second room. The first room's floor before the doorway gets the
        /// fixture's light — as much as a rectangle of its size sends there — and names the doorway; its floor behind the
        /// wall gets none; the second room, with no fixture behind its side of the doorway, gets none.
        /// </summary>
        [Test]
        public void LightComesThroughTheDoorwayAndNotThroughTheWall()
        {
            var kit = LampBakeKit.Load();
            string why = LampBaker.Unsupported(kit);
            if (why != null) Assert.Ignore(why);
            var house = TwoRooms();
            var plan = new LightGrid(house);
            var grid = new LampBakeGrid(Vector2.zero, 8f, 4f, 1, false);
            var meshes = new[]
            {
                Box(new Vector3(-1f, -0.3f, -1f), new Vector3(9f, 0f, 5f)),
                Box(new Vector3(3.85f, 0f, -0.5f), new Vector3(4.15f, 2.75f, 1.5f)),
                Box(new Vector3(3.85f, 0f, 2.5f), new Vector3(4.15f, 2.75f, 4.5f)),
            };
            var baker = new LampBaker(kit, grid, plan, true);
            try
            {
                foreach (var mesh in meshes) Assert.IsTrue(baker.Add(mesh, 0, Matrix4x4.identity));
                baker.Build(1 << 16);
                baker.SetFixtures(new[] { new LampBaker.Fixture { Face = new Vector3(6f, 2.7f, 2f), HalfX = 0.58f, HalfZ = 0.28f, Weight = 1f, Room = 1, Range = 10f } });
                var sides = LampBakeDoors.Sides(house);
                LampBakeDoors.Bytes(sides, new Dictionary<int, byte> { [0] = 1, [1] = 2 });
                baker.SetDoors(sides);
                foreach (var box in grid.Whole(1 << 16)) baker.Bake(box);
                baker.Fill(new LampBakeGrid.Box(0, Vector3Int.zero, new Vector3Int(grid.NX, grid.Layers, grid.NZ)));
                var request = AsyncGPUReadback.Request(baker.DoorMap, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError, "the doors' map could not be read back");
                Color32 At(int x, int y, int z) => request.GetData<Color32>(z)[x + grid.NX * y];
                // (layer 1 stands half a cell over the floor; the point at x 3.06, z 2.06 — a metre before the doorway)
                var before = At(24, 1, 16);
                // what a rectangle 1.16 x 0.56 m sends a floor 3 m off and 2.6 m under it, faded as a lamp of 10 m is: 0.017
                // of what it sends straight under itself at a metre — the map keeps its root over 0.25: 66 of 255
                Assert.That((int)before.r, Is.InRange(54, 78), "the floor before the doorway gets the fixture's light");
                Assert.AreEqual(sides.First(s => s.Room == 0).Byte, before.a, "and names the doorway it came through");
                Assert.Greater(before.g, 40, "a wall there, facing the doorway, gets it too");
                Assert.Less(before.b, 30, "a wall across z gets little: the light comes along x");
                // the light's side on the floor, a metre before the doorway: the first point no light reaches still names the
                // doorway — a surface between it and the last lit point reads the light fading, not cut at the cell's side
                int edge = 16;
                while (edge > 0 && At(24, 1, edge).r + At(24, 1, edge).g + At(24, 1, edge).b > 0) edge--;
                Assert.That(edge, Is.InRange(7, 10), "the doorway's jamb cuts the light where the fixture's far edge is last seen past it");
                Assert.AreEqual(before.a, At(24, 1, edge).a, "the dark point next to the light keeps the doorway's byte");
                var hidden = At(28, 1, 3);
                Assert.AreEqual(0, hidden.r, "behind the wall, off the doorway: none");
                Assert.AreEqual(0, hidden.a);
                var own = At(48, 1, 16);
                Assert.AreEqual(0, own.r, "the fixture's own room has no fixture behind its doorway");
                Assert.AreEqual(0, own.a);
                // (the first map is baked as before)
                request = AsyncGPUReadback.Request(baker.Map, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                Assert.Greater(At(48, 1, 16).r, 247, "the fixture's own room sees it");
                // the dark room's doors' map baked anew a part at a time, as when the lit room's lamps change: only where
                // its fixture reaches through the doorway — first as it burns (the same light), then put out (none)
                var dark = grid.RoomBox(new Rect(0f, 0f, 4f, 4f), 0);
                var parts = new List<LampBakeGrid.Unit>();
                var tight = baker.PlanAnew(dark, 0, 1, 1, 200_000, parts);
                Assert.Greater(tight.Points, 0, "the lit room's fixture reaches into the dark one");
                Assert.Greater(parts.Count, 1);
                baker.BeginAnew(tight, 0, 1);
                foreach (var part in parts) baker.BakeAnew(part.Box);
                baker.EndAnew();
                request = AsyncGPUReadback.Request(baker.DoorMap, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                Assert.That((int)At(24, 1, 16).r, Is.InRange(54, 78), "baked anew: the floor before the doorway gets the same light");
                Assert.AreEqual(before.a, At(24, 1, 16).a);
                // (the light's side again: other rays were drawn, it may stand a point off where it stood)
                int again = 16;
                while (again > 0 && At(24, 1, again).r + At(24, 1, again).g + At(24, 1, again).b > 0) again--;
                Assert.That(again, Is.InRange(edge - 1, edge + 1), "baked anew: the jamb cuts the light where it did");
                Assert.AreEqual(before.a, At(24, 1, again).a, "baked anew: the dark point next to the light names the doorway");
                Assert.AreEqual(0, At(28, 1, 3).r, "baked anew: behind the wall, off the doorway, none");
                Assert.AreEqual(0, At(48, 1, 16).r, "baked anew: the lit room's own points are not touched");
                baker.SetFixtures(new[] { new LampBaker.Fixture { Face = new Vector3(6f, 2.7f, 2f), HalfX = 0.58f, HalfZ = 0.28f, Weight = 0f, Room = 1, Range = 10f } });
                parts.Clear();
                tight = baker.PlanAnew(dark, 0, 1, 1, 200_000, parts);
                Assert.Greater(tight.Points, 0, "a fixture that went out is still a reason: its light has to go");
                baker.BeginAnew(tight, 0, 1);
                foreach (var part in parts) baker.BakeAnew(part.Box);
                baker.EndAnew();
                request = AsyncGPUReadback.Request(baker.DoorMap, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                Assert.AreEqual(0, At(24, 1, 16).r, "the fixture is out: no light before the doorway");
            }
            finally
            {
                baker.Dispose();
                foreach (var mesh in meshes) Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>
        /// Two doorways side by side, a fixture behind each (on the GPU, skipped where there is none): the floor between
        /// them keeps the light of both, each with its own doorway's byte — the stronger in the map's lower half, the
        /// other in the upper —, baked whole and baked anew.
        /// </summary>
        [Test]
        public void AFloorLitThroughTwoDoorwaysKeepsTheLightOfEach()
        {
            var kit = LampBakeKit.Load();
            string why = LampBaker.Unsupported(kit);
            if (why != null) Assert.Ignore(why);
            var house = TwoRooms();
            int wall = house.Openings[0].Wall;
            house.Openings.Clear();
            foreach (float at in new[] { 1.25f, 2.75f }) house.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Door, At = at, Width = 1f });
            var plan = new LightGrid(house);
            var grid = new LampBakeGrid(Vector2.zero, 8f, 4f, 1, false);
            var meshes = new[]
            {
                Box(new Vector3(-1f, -0.3f, -1f), new Vector3(9f, 0f, 5f)),
                Box(new Vector3(3.85f, 0f, -0.5f), new Vector3(4.15f, 2.75f, 0.75f)),
                Box(new Vector3(3.85f, 0f, 1.75f), new Vector3(4.15f, 2.75f, 2.25f)),
                Box(new Vector3(3.85f, 0f, 3.25f), new Vector3(4.15f, 2.75f, 4.5f)),
                // (a thin shelf where the two fans meet: the points inside it are filled from those over and under it)
                Box(new Vector3(1.2f, 0.55f, 1.2f), new Vector3(1.8f, 0.7f, 2.8f)),
            };
            var baker = new LampBaker(kit, grid, plan, true);
            try
            {
                foreach (var mesh in meshes) Assert.IsTrue(baker.Add(mesh, 0, Matrix4x4.identity));
                baker.Build(1 << 16);
                // (the one behind the doorway at z 1.25 burns twice as bright: it is the strongest between them)
                LampBaker.Fixture Lamp(float z, float weight) => new() { Face = new Vector3(5f, 2.7f, z), HalfX = 0.28f, HalfZ = 0.28f, Weight = weight, Room = 1, Range = 10f };
                baker.SetFixtures(new[] { Lamp(0.8f, 1f), Lamp(3.2f, 0.5f) });
                var sides = LampBakeDoors.Sides(house);
                LampBakeDoors.Bytes(sides, new Dictionary<int, byte> { [0] = 1, [1] = 2 });
                baker.SetDoors(sides);
                foreach (var box in grid.Whole(1 << 16)) baker.Bake(box);
                baker.Fill(new LampBakeGrid.Box(0, Vector3Int.zero, new Vector3Int(grid.NX, grid.Layers, grid.NZ)));
                byte near = sides.First(s => s.Room == 0 && s.Centre.y < 2f).Byte, far = sides.First(s => s.Room == 0 && s.Centre.y > 2f).Byte;
                Assert.AreNotEqual(near, far);
                void Check(string when)
                {
                    var request = AsyncGPUReadback.Request(baker.DoorMap, 0, 0, grid.NX, 0, grid.NY * 2, 0, grid.NZ);
                    request.WaitForCompletion();
                    Assert.IsFalse(request.hasError, "the doors' map could not be read back");
                    Color32 At(int x, int y, int z) => request.GetData<Color32>(z)[x + grid.NX * y];
                    var first = At(24, 1, 16);
                    var second = At(24, 1 + grid.NY, 16);
                    Assert.AreEqual(near, first.a, when + "the stronger doorway first");
                    Assert.AreEqual(far, second.a, when + "the other one beside it");
                    Assert.Greater(second.r, 20, when + "with its own light");
                    // (half the light is 0.71 of its root)
                    Assert.AreEqual(0.707f, second.r / (float)first.r, 0.12f, when + "each doorway's light by itself, not their sum");
                    Assert.AreEqual(0, At(48, 1 + grid.NY, 16).r, when + "the lit room has nothing behind its doorways");
                    int both = 0;
                    for (int z = 0; z < grid.NZ; z++)
                    {
                        var slice = request.GetData<Color32>(z);
                        for (int i = 0; i < grid.NX * grid.NY; i++)
                        {
                            byte one = slice[i].a, two = slice[i + grid.NX * grid.NY].a;
                            if (one != 0 && two != 0) both++;
                            if (two != 0) Assert.AreNotEqual(one, two, $"{when}point {i % grid.NX}, {i / grid.NX}, {z} names one doorway twice: its light would be added before it is squared");
                        }
                    }
                    Assert.Greater(both, 100, when + "many points are lit through both");
                }
                Check("");
                var parts = new List<LampBakeGrid.Unit>();
                var tight = baker.PlanAnew(grid.RoomBox(new Rect(0f, 0f, 4f, 4f), 0), 0, 1, 1, 200_000, parts);
                baker.BeginAnew(tight, 0, 1);
                foreach (var part in parts) baker.BakeAnew(part.Box);
                baker.EndAnew();
                Check("baked anew: ");
            }
            finally
            {
                baker.Dispose();
                foreach (var mesh in meshes) Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>
        /// A map of what moves as the game draws it (skipped without a graphics device): a box off to the +x, +z side
        /// under a light is found at the texel the rule gives, as far under the light as its top is — and not at that
        /// texel's mirror images, which is where a flipped view would put it.
        /// </summary>
        [Test]
        public void WhatStandsUnderALightIsDrawnWhereTheRuleSaysItFalls()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            var material = MoverShadows.NewMaterial();
            if (material == null) Assert.Ignore("the map's shader is not there");
            var map = MoverShadows.NewMap(1);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                map.Create();
                var light = new Vector3(10f, 2.7f, 20f);
                body.transform.position = new Vector3(10.8f, 0.7f, 20.5f);
                body.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
                MoverShadows.DrawOne(map, material, light, new[] { body.GetComponent<Renderer>() });
                var request = AsyncGPUReadback.Request(map, 0, TextureFormat.RGHalf);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError, "the map could not be read back");
                var data = request.GetData<ushort>();
                float At(Vector2 texel) => Mathf.HalfToFloat(data[2 * ((int)texel.y * MoverShadowRules.Side + (int)texel.x)]) * MoverShadowRules.Far;
                float Covered(Vector2 texel) => 1f - Mathf.HalfToFloat(data[2 * ((int)texel.y * MoverShadowRules.Side + (int)texel.x) + 1]);
                Assert.IsTrue(MoverShadowRules.Texel(light, new Vector3(10.8f, 0.9f, 20.5f), out var top, out float drop));
                Assert.AreEqual(1.8f, drop, 1e-4f);
                Assert.AreEqual(drop, At(top), 0.02f, "the box's top, where the rule says it falls");
                float side = MoverShadowRules.Side;
                Assert.AreEqual(MoverShadowRules.Far, At(new Vector2(side - top.x, top.y)), 0.01f, "not mirrored along x");
                Assert.AreEqual(MoverShadowRules.Far, At(new Vector2(top.x, side - top.y)), 0.01f, "not mirrored along z");
                Assert.AreEqual(MoverShadowRules.Far, At(new Vector2(side / 2f, side / 2f)), 0.01f, "nothing straight under the light");
                Assert.AreEqual(1f, Covered(top), 1e-3f, "something is there");
                Assert.AreEqual(0f, Covered(new Vector2(side / 2f, side / 2f)), 1e-3f);
                // the coarser copies hold the means: three down (a texel a square of 8), the box's top covers its square,
                // at about the drop of the box's top and the sides seen under it; the square straight under the light is bare
                var coarse = AsyncGPUReadback.Request(map, 3, TextureFormat.RGHalf);
                coarse.WaitForCompletion();
                Assert.IsFalse(coarse.hasError, "the map's coarser copy could not be read back");
                var means = coarse.GetData<ushort>();
                int across = MoverShadowRules.Side / 8;
                (float covered, float over) Mean(Vector2 texel)
                {
                    int i = 2 * ((int)(texel.y / 8f) * across + (int)(texel.x / 8f));
                    float r = Mathf.HalfToFloat(means[i]), g = Mathf.HalfToFloat(means[i + 1]);
                    return (1f - g, 1f - g > 1e-3f ? (r - g) / (1f - g) * MoverShadowRules.Far : MoverShadowRules.Far);
                }
                var box = Mean(top);
                Assert.Greater(box.covered, 0.5f, "the coarser copy knows the box covers its square");
                Assert.That(box.over, Is.InRange(1.75f, 2.25f), "and how far under the light it is");
                Assert.AreEqual(0f, Mean(new Vector2(side / 2f, side / 2f)).covered, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(material);
                map.Release();
                Object.DestroyImmediate(map);
            }
        }
    }
}
