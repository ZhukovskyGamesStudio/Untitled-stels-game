using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// The house's baked lamp shadows (<see cref="LampBake"/>): the grid's arithmetic the shader repeats
    /// (<see cref="LampBakeGrid"/>), the rooms' table (<see cref="LampBakeRooms"/>) and, where there is a graphics device,
    /// the bake itself on a room of two boxes (<see cref="LampBaker"/>).
    /// </summary>
    public class LampBakeTests
    {
        [Test]
        public void TheGridIsTheMeasuredOneAndCoarserOnlyOverTheCap()
        {
            var grid = new LampBakeGrid(Vector2.zero, 58f, 45f, 3, false);
            Assert.AreEqual(0.125f, grid.Cell);
            Assert.AreEqual(464, grid.NX);
            Assert.AreEqual(360, grid.NZ);
            Assert.AreEqual(24, grid.Layers, "a room's height in cells, a layer under the floor and one over the ceiling");
            Assert.AreEqual(72, grid.NY);
            var tall = new LampBakeGrid(Vector2.zero, 58f, 45f, 3, true);
            Assert.AreEqual(Mathf.CeilToInt(LevelMetrics.FloorHeight / 0.125f), tall.Layers, "a house with a room several storeys high: the layers reach the next storey's");
            var capped = new LampBakeGrid(Vector2.zero, 58f, 45f, 3, false, most: 1_000_000);
            Assert.Greater(capped.Cell, 0.125f);
            Assert.LessOrEqual(capped.Points, 1_000_000);
            Assert.Greater(new LampBakeGrid(Vector2.zero, 58f, 45f, 3, false, most: (long)(capped.Points * LampBakeGrid.Coarser * LampBakeGrid.Coarser * LampBakeGrid.Coarser * 1.2f)).Points, capped.Points,
                "the cell grows a step at a time: no coarser than the cap asks");
        }

        [Test]
        public void ASurfaceHalfACellFromAPointReadsThatPoint()
        {
            var grid = new LampBakeGrid(new Vector2(3f, -2f), 20f, 12f, 3, false);
            foreach (var (x, y, z) in new[] { (0, 1, 0), (17, 5, 40), (159, 23, 95), (4, 24 + 1, 9), (80, 48 + 22, 3) })
            {
                var point = grid.PointAt(x, y, z);
                foreach (var normal in new[] { Vector3.up, Vector3.right, Vector3.back, new Vector3(0.6f, 0.8f, 0f) })
                {
                    Assert.IsTrue(grid.ReadAt(point - normal * (0.5f * grid.Cell), normal, out var texel), $"{x} {y} {z}");
                    Assert.Less(Vector3.Distance(texel, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f)), 1e-3f, $"{x} {y} {z} facing {normal}");
                }
            }
            Assert.Less(Mathf.Abs(grid.PointAt(0, 1, 0).y - 0.5f * grid.Cell), 1e-5f, "a storey's second layer stands half a cell over its floor: where a floor reads");
        }

        [Test]
        public void TwoStoreysLayersAreNeverReadTogether()
        {
            var grid = new LampBakeGrid(Vector2.zero, 20f, 12f, 3, false);
            for (int storey = 0; storey < 3; storey++)
            {
                float floor = LevelLayout.FloorY(storey);
                // (a trilinear read at texel t blends the points at t − 0.5 and t + 0.5: both must be this storey's layers)
                for (float y = floor - 0.4f; y <= floor + LevelMetrics.WallHeight + 0.2f; y += 0.03f)
                    foreach (var normal in new[] { Vector3.up, Vector3.down, Vector3.forward })
                    {
                        if (!grid.ReadAt(new Vector3(5f, y, 5f), normal, out var texel)) continue;
                        Assert.GreaterOrEqual(texel.y, storey * grid.Layers + 0.5f - 1e-4f, $"storey {storey}, y {y}");
                        Assert.LessOrEqual(texel.y, (storey + 1) * grid.Layers - 0.5f + 1e-4f, $"storey {storey}, y {y}");
                    }
                Assert.IsTrue(grid.ReadAt(new Vector3(5f, floor, 5f), Vector3.up, out _), "a floor");
                Assert.IsTrue(grid.ReadAt(new Vector3(5f, floor + LevelMetrics.WallHeight, 5f), Vector3.down, out _), "a ceiling");
                Assert.IsFalse(grid.ReadAt(new Vector3(5f, floor + LevelMetrics.WallHeight + 0.6f, 5f), Vector3.up, out _), "over the ceiling nothing is baked");
            }
            Assert.IsFalse(grid.ReadAt(new Vector3(5f, -1.5f, 5f), Vector3.up, out _), "nor under the house");
        }

        [Test]
        public void ASurfaceTakesThePointsValuesByItsFacing()
        {
            var stored = new Vector3(1f, 0.5f, 0.25f);
            Assert.AreEqual(1f, LampBakeGrid.Share(stored, Vector3.up), 1e-6f);
            Assert.AreEqual(0.5f, LampBakeGrid.Share(stored, Vector3.left), 1e-6f);
            Assert.AreEqual(0.25f, LampBakeGrid.Share(stored, Vector3.forward), 1e-6f);
            Assert.AreEqual(1f, LampBakeGrid.Share(stored, Vector3.down), 1e-6f, "what faces down no ceiling fixture lights: the first value, never a division by nothing");
            Assert.AreEqual(0.375f, LampBakeGrid.Share(stored, new Vector3(1f, 0f, 1f).normalized), 1e-5f);
            Assert.AreEqual(0.75f, LampBakeGrid.Share(stored, new Vector3(1f, 1f, 0f).normalized), 1e-5f);
            Assert.AreEqual(0.5f, LampBakeGrid.Share(stored, new Vector3(1f, -1f, 0f).normalized), 1e-5f, "leaning down, only the part across counts");
        }

        [Test]
        public void TheGridIsCutIntoBoxesThatTakeEveryPointOnce()
        {
            var grid = new LampBakeGrid(Vector2.zero, 6f, 4.5f, 2, false);
            foreach (int most in new[] { 1 << 20, 5000, 700, 30 })
            {
                var taken = new int[grid.NX * grid.NY * grid.NZ];
                var boxes = new List<LampBakeGrid.Box>();
                for (int f = 0; f < grid.Floors; f++) LampBakeGrid.Split(grid.Storey(f), most, boxes);
                foreach (var box in boxes)
                {
                    Assert.IsTrue(box.Points <= most || (box.Size.y == 1 && box.Size.z == 1), $"{box} over {most}");
                    for (int y = 0; y < box.Size.y; y++)
                        for (int z = 0; z < box.Size.z; z++)
                            for (int x = 0; x < box.Size.x; x++)
                                taken[box.Min.x + x + grid.NX * (box.Storey * grid.Layers + box.Min.y + y + grid.NY * (box.Min.z + z))]++;
                }
                foreach (int n in taken) Assert.AreEqual(1, n, $"boxes of {most}");
            }
        }

        [Test]
        public void ABoxIsCutIntoPartsOfAFramesRaysThatTakeEveryAskedPointOnce()
        {
            var box = new LampBakeGrid.Box(1, new Vector3Int(3, 0, 5), new Vector3Int(40, 26, 21));
            // (only the columns with x under 24 are asked for, 100 rays a point)
            long Layer(int x0, int z0, int sx, int sz) => 100L * Mathf.Max(0, Mathf.Min(x0 + sx, 24) - x0) * sz;
            var units = new List<LampBakeGrid.Unit>();
            LampBakeGrid.Units(box, 16, Layer, 60_000, 1 << 16, units);
            var seen = new HashSet<Vector3Int>();
            long rays = 0;
            foreach (var u in units)
            {
                Assert.AreEqual(1, u.Box.Storey);
                Assert.LessOrEqual(u.Box.Size.x, 16);
                Assert.LessOrEqual(u.Box.Size.z, 16);
                Assert.AreEqual(Layer(u.Box.Min.x, u.Box.Min.z, u.Box.Size.x, u.Box.Size.z) * u.Box.Size.y, u.Rays, "a part is counted by its layers");
                Assert.IsTrue(u.Rays <= 60_000 || u.Box.Size.y == 1, $"a part of {u.Rays} rays is over a frame's and more than one layer");
                Assert.Less(u.Box.Min.x, 24, "a tile nothing is asked of is left out");
                rays += u.Rays;
                for (int z = 0; z < u.Box.Size.z; z++)
                    for (int y = 0; y < u.Box.Size.y; y++)
                        for (int x = 0; x < u.Box.Size.x; x++) Assert.IsTrue(seen.Add(u.Box.Min + new Vector3Int(x, y, z)), "a point is in two parts");
            }
            for (int z = box.Min.z; z < box.Min.z + box.Size.z; z++)
                for (int y = 0; y < box.Size.y; y++)
                    for (int x = box.Min.x; x < 24; x++) Assert.IsTrue(seen.Contains(new Vector3Int(x, y, z)), $"asked point {x}, {y}, {z} is in no part");
            Assert.AreEqual(100L * (24 - 3) * 21 * 26, rays, "the parts cost what the asked points do");
            // (one layer of a tile over a frame's rays: a layer a part, never cut; a part is never more points than a dispatch takes)
            units.Clear();
            LampBakeGrid.Units(box, 16, Layer, 1_000, 1 << 16, units);
            Assert.IsTrue(units.TrueForAll(u => u.Box.Size.y == 1));
            units.Clear();
            LampBakeGrid.Units(box, 16, Layer, long.MaxValue, 1024, units);
            Assert.IsTrue(units.TrueForAll(u => u.Box.Points <= 1024));
        }

        [Test]
        public void APartIsCutToWhatAFrameHasLeftAndNoLayerIsLost()
        {
            var part = new LampBakeGrid.Unit(new LampBakeGrid.Box(1, new Vector3Int(4, 3, 8), new Vector3Int(32, 10, 32)), 1000);
            Assert.AreEqual(3, LampBakeGrid.Fits(part, 350));
            Assert.AreEqual(1, LampBakeGrid.Fits(part, 5), "something is always done");
            Assert.AreEqual(10, LampBakeGrid.Fits(part, 1_000_000));
            var now = LampBakeGrid.Cut(part, 3, out var rest);
            Assert.AreEqual((new Vector3Int(4, 3, 8), new Vector3Int(32, 3, 32), 300L), (now.Box.Min, now.Box.Size, now.Rays));
            Assert.AreEqual((new Vector3Int(4, 6, 8), new Vector3Int(32, 7, 32), 700L), (rest.Box.Min, rest.Box.Size, rest.Rays));
            Assert.AreEqual(part.Box.Points, now.Box.Points + rest.Box.Points);
            LampBakeGrid.Cut(part, 10, out rest);
            Assert.AreEqual(0, rest.Box.Points);
        }

        [Test]
        public void AFixtureThatGivesLittleGetsFewRays()
        {
            Assert.AreEqual(LampBaker.Rays, LampBaker.RaysOf(1f), "a room's only fixture gets them all");
            int before = 0;
            for (float share = 0f; share <= 1f; share += 0.001f)
            {
                int n = LampBaker.RaysOf(share);
                if (n == 0)
                {
                    Assert.Less(share, 0.0025f, "only what nobody sees is left out");
                    continue;
                }
                int side = Mathf.RoundToInt(Mathf.Sqrt(n));
                Assert.AreEqual(n, side * side, "a square grid over the face");
                Assert.GreaterOrEqual(n, before, "more light, no fewer rays");
                Assert.Less(share * 0.5f / side, 0.13f, "one fixture's noise stays small");
                before = n;
            }
        }

        [Test]
        public void ARoomsBoxIsWiderThanTheRoomAndInsideTheGrid()
        {
            var grid = new LampBakeGrid(new Vector2(1f, 1f), 10f, 8f, 2, false);
            var box = grid.RoomBox(new Rect(3f, 2f, 4f, 3f), 1);
            Assert.AreEqual(1, box.Storey);
            Assert.AreEqual(new Vector3Int(16 - LampBakeGrid.RoomMargin, 0, 8 - LampBakeGrid.RoomMargin), box.Min);
            Assert.AreEqual(new Vector3Int(32 + 2 * LampBakeGrid.RoomMargin, grid.Layers, 24 + 2 * LampBakeGrid.RoomMargin), box.Size);
            var edge = grid.RoomBox(new Rect(0f, 0f, 30f, 30f), 0);
            Assert.AreEqual(Vector3Int.zero, edge.Min);
            Assert.AreEqual(new Vector3Int(grid.NX, grid.Layers, grid.NZ), edge.Size);
            Assert.AreEqual(edge.Size, grid.Wider(edge).Size, "no wider than the grid");
            var wider = grid.Wider(box);
            Assert.AreEqual(box.Min - new Vector3Int(1, 0, 1), wider.Min);
            Assert.AreEqual(box.Size + new Vector3Int(2, 0, 2), wider.Size);
            Assert.AreEqual(0, grid.RoomBox(new Rect(40f, 40f, 2f, 2f), 0).Points, "a room off the grid has no points");
        }

        [Test]
        public void RoomsWithinALampsReachDifferInColour()
        {
            var rooms = new List<Bounds>();
            for (int f = 0; f < 3; f++)
                for (int z = 0; z < 8; z++)
                    for (int x = 0; x < 10; x++)
                        rooms.Add(new Bounds(new Vector3(x * 5f + 2.5f, f * LevelMetrics.FloorHeight + 1.4f, z * 5f + 2.5f), new Vector3(5f, 2.75f, 5f)));
            const float Reach = 13f;
            var colours = LampBakeRooms.Colour(rooms, Reach);
            int most = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                Assert.Greater(colours[i], 0, "0 is no room");
                most = Mathf.Max(most, colours[i]);
                for (int j = 0; j < i; j++)
                    if (Mathf.Sqrt(rooms[i].SqrDistance(rooms[j].ClosestPoint(rooms[i].center))) <= Reach - 5f)
                        Assert.AreNotEqual(colours[i], colours[j], $"rooms {i} and {j}");
            }
            Assert.Less(most, LampBakeRooms.Colours, "a house needs far fewer colours than a byte has");
        }

        /// <summary>Two rooms 4 x 4 m side by side along x (cells 0..7 and 8..15), a wall between them.</summary>
        static HousePlan TwoRooms()
        {
            var plan = new HousePlan(1, 16, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 16; x++) plan.Set(0, x, z, CellKind.Room, x < 8 ? 0 : 1);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Area = 16f });
            plan.DeriveWalls();
            return plan;
        }

        [Test]
        public void TheTableKnowsEachCellsRoom()
        {
            var plan = new LightGrid(TwoRooms());
            var table = LampBakeRooms.Table(plan, new Dictionary<int, byte> { [0] = 3, [1] = 7 });
            Assert.AreEqual(plan.NX * plan.Floors * plan.NZ, table.Length);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 16; x++) Assert.AreEqual(x < 8 ? 3 : 7, table[x + plan.NX * plan.Floors * z], $"cell {x} {z}");
        }

        [Test]
        public void WithTheMapTheProbesCarryTheirFixturesLightUnhidden()
        {
            var house = new HousePlan(1, 8, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 8; x++) house.Set(0, x, z, CellKind.Room, 0);
            house.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            house.DeriveWalls();
            var grid = new LightGrid(house);
            // a desk over cells 2..5 × 2..5 (1 m to 3 m), from 0.7 m to 0.75 m, under the fixture
            var things = new RoomRadiosity.Surfaces { Bottom = new float[grid.Count], Top = new float[grid.Count], Albedo = new Vector3[grid.Count] };
            for (int x = 2; x <= 5; x++)
                for (int z = 2; z <= 5; z++)
                {
                    int c = RoomRadiosity.CellIndex(grid, 0, x, z);
                    things.Bottom[c] = 0.7f;
                    things.Top[c] = 0.75f;
                    things.Albedo[c] = new Vector3(0.7f, 0.7f, 0.7f);
                }
            var bare = RoomRadiosity.Build(grid, 1)[0];
            var room = RoomRadiosity.Build(grid, 1, things)[0];
            var lamp = new RoomRadiosity.Lamp { Position = new Vector3(2f, LevelMetrics.WallHeight - 0.3f, 2f), Color = Vector3.one, Range = 7.5f, Fixture = true, Pool = 1f };
            // (near the floor under the desk, facing up)
            float Under(RoomRadiosity.Room of, bool unhidden)
            {
                var local = new Vector3[of.ProbeCount * RoomRadiosity.Axes];
                of.Direct(new[] { lamp }, local, unhidden);
                int index = RoomRadiosity.ProbeIndex(grid, 0, 0, 3, 3);
                for (int k = 0; k < of.ProbeCount; k++)
                    if (of.ProbeOf(k) == index) return local[k * RoomRadiosity.Axes + 2].x;
                Assert.Fail("no probe under the desk");
                return 0f;
            }
            float open = Under(bare, false);
            Assert.Greater(open, 0.01f);
            Assert.Less(Under(room, false), open * 0.2f, "the game as it is: the desk hides the fixture from the floor under it");
            Assert.AreEqual(open, Under(room, true), open * 1e-3f, "with the baked map: the probes carry it whole, the map hides it");
        }

        /// <summary>Every storey of the baker's house in every pass, in small parts, and filled, as the game bakes it a share a frame.</summary>
        internal static void BakeWhole(LampBaker baker)
        {
            var parts = new List<LampBakeGrid.Unit>();
            var boxes = new List<LampBakeGrid.Box>();
            for (int f = 0; f < baker.Grid.Floors; f++)
            {
                for (int mode = 0; mode < baker.Modes; mode++)
                {
                    parts.Clear();
                    baker.PlanWhole(f, mode, 100_000, parts);
                    long points = 0;
                    foreach (var part in parts) points += part.Box.Points;
                    Assert.AreEqual(baker.Grid.Storey(f).Points, points, "every point of the storey, also of no room");
                    foreach (var part in parts) baker.Bake(part.Box, mode);
                }
                LampBakeGrid.Split(baker.Grid.Storey(f), 3000, boxes);
                for (int run = 0; run < baker.FillRuns; run++)
                    foreach (var box in boxes) baker.Fill(box, run);
                boxes.Clear();
            }
        }

        static Mesh Box(Vector3 min, Vector3 max)
        {
            var d = max - min;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            // (a face from a corner and two edges whose cross product looks out of the box)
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
            var mesh = new Mesh { name = "LampBakeTests box", hideFlags = HideFlags.HideAndDontSave };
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
        /// How far a room probe sees, on the GPU (skipped where there is none; <see cref="GlassRooms"/>): from over a floor
        /// with a box on it each way's distance is the ray's, in the slice asked for and in no other.
        /// </summary>
        [Test]
        public void AProbeKnowsHowFarItSees()
        {
            var kit = LampBakeKit.Load();
            string why = LampBaker.Unsupported(kit);
            if (why != null) Assert.Ignore(why);
            var house = new HousePlan(1, 8, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 8; x++) house.Set(0, x, z, CellKind.Room, 0);
            house.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            house.DeriveWalls();
            Bounds ground = new(), crate = new();
            ground.SetMinMax(new Vector3(-9f, -0.3f, -9f), new Vector3(13f, 0f, 13f));
            crate.SetMinMax(new Vector3(2.6f, 0f, 0.5f), new Vector3(3.4f, 1.2f, 1.5f));
            var floor = Box(ground.min, ground.max);
            var box = Box(crate.min, crate.max);
            var eye = new Vector3(2f, 1.5f, 2f);
            const int side = 64;
            var baker = new LampBaker(kit, new LampBakeGrid(Vector2.zero, 4f, 4f, 1, false), new LightGrid(house));
            var depth = new RenderTexture(side, side, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R16_SFloat) { dimension = TextureDimension.Tex3D, volumeDepth = 2, enableRandomWrite = true };
            depth.Create();
            try
            {
                baker.Add(floor, 0, Matrix4x4.identity);
                baker.Add(box, 0, Matrix4x4.identity);
                baker.Build();
                baker.SetFixtures(new[] { new LampBaker.Fixture { Face = new Vector3(2f, 2.7f, 2f), HalfX = 0.58f, HalfZ = 0.28f, Weight = 1f, Room = 0 } });
                baker.Shrink();
                baker.See(eye + Vector3.up, depth, 0);
                baker.See(eye, depth, 1);
                var request = AsyncGPUReadback.Request(depth, 0, 0, side, 0, side, 0, 2, TextureFormat.RFloat);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError, "the distances could not be read back");
                var seen = request.GetData<float>(1);
                int onBox = 0;
                for (int y = 0; y < side; y++)
                    for (int x = 0; x < side; x++)
                    {
                        var ray = new Ray(eye, GlassRooms.Way(new Vector2((x + 0.5f) / side * 2f - 1f, (y + 0.5f) / side * 2f - 1f)));
                        float want = ground.IntersectRay(ray, out float d) ? d : 100f;
                        if (crate.IntersectRay(ray, out d) && d < want) { want = d; onBox++; }
                        Assert.AreEqual(want, seen[y * side + x], want * 0.01f + 0.01f, $"way {ray.direction}");
                    }
                Assert.Greater(onBox, 30, "the box is seen");
            }
            finally
            {
                baker.Dispose();
                depth.Release();
                Object.DestroyImmediate(depth);
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(box);
            }
        }

        /// <summary>
        /// The bake on the GPU (skipped where there is none: the usual test run has no graphics device): a room 4 x 4 m,
        /// one fixture over its middle, a box 1 x 1 m on legs of air under it — the floor under the box gets nothing of
        /// the fixture, the floor in the open all of it, and a point inside the box takes its neighbours' value.
        /// </summary>
        [Test]
        public void UnderABoxTheFloorIsShadedAndInTheOpenItIsNot()
        {
            var kit = LampBakeKit.Load();
            string why = LampBaker.Unsupported(kit);
            if (why != null) Assert.Ignore(why);
            var house = new HousePlan(1, 8, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 8; x++) house.Set(0, x, z, CellKind.Room, 0);
            house.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            house.DeriveWalls();
            var plan = new LightGrid(house);
            var grid = new LampBakeGrid(Vector2.zero, 4f, 4f, 1, false);
            var floor = Box(new Vector3(-1f, -0.3f, -1f), new Vector3(5f, 0f, 5f));
            var table = Box(new Vector3(1.5f, 0.5f, 1.5f), new Vector3(2.5f, 0.8f, 2.5f));
            var baker = new LampBaker(kit, grid, plan);
            try
            {
                // (the structure in two goes, as a big house's: what was built first is still there after the second)
                Assert.IsTrue(baker.Add(floor, 0, Matrix4x4.identity));
                Assert.AreEqual(12 + LampBaker.SubmeshCost, baker.Unbuilt);
                baker.Build();
                Assert.AreEqual(0, baker.Unbuilt);
                Assert.IsTrue(baker.Add(floor, 0, Matrix4x4.Translate(new Vector3(0f, -5f, 0f))));
                Assert.AreEqual(0, baker.Unbuilt, "the same mesh in another place needs no structure of its own");
                Assert.IsTrue(baker.Add(table, 0, Matrix4x4.identity));
                baker.Build();
                baker.SetFixtures(new[] { new LampBaker.Fixture { Face = new Vector3(2f, 2.7f, 2f), HalfX = 0.58f, HalfZ = 0.28f, Weight = 1f, Room = 0 } });
                BakeWhole(baker);
                var request = AsyncGPUReadback.Request(baker.Map, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError, "the map could not be read back");
                Color32 At(int x, int y, int z) => request.GetData<Color32>(z)[x + grid.NX * y];
                // (layer 1 stands half a cell over the floor)
                var under = At(16, 1, 16);
                var open = At(4, 1, 4);
                Assert.Less(under.r, 8, "the floor under the box sees nothing of the fixture");
                Assert.AreEqual(255, under.a, "and has a value of its own");
                Assert.Greater(open.r, 247, "the floor in the open sees all of it");
                Assert.AreEqual(255, At(16, 5, 16).a, "a point inside the box took its neighbours' value");
                Assert.Greater(At(16, 8, 16).r, 247, "the air over the box sees the fixture");
                // (the room baked anew gives the same)
                baker.Shrink();
                baker.Rebake(grid.RoomBox(new Rect(0f, 0f, 4f, 4f), 0));
                request = AsyncGPUReadback.Request(baker.Map, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                Assert.Less(At(16, 1, 16).r, 8, "baked anew: the floor under the box");
                Assert.Greater(At(4, 1, 4).r, 247, "baked anew: the floor in the open");
                // (and baked anew a part at a time — first with the fixture out, then burning again: the map shows the room
                // as it was until the last part is in, then what a whole bake of it gives)
                var before = new Color32[] { At(16, 1, 16), At(4, 1, 4), At(16, 5, 16) };
                baker.SetFixtures(new[] { new LampBaker.Fixture { Face = new Vector3(2f, 2.7f, 2f), HalfX = 0.58f, HalfZ = 0.28f, Weight = 0f, Room = 0 } });
                var room = grid.RoomBox(new Rect(0f, 0f, 4f, 4f), 0);
                var parts = new List<LampBakeGrid.Unit>();
                var tight = baker.PlanAnew(room, 0, 0, -1, 20_000, parts);
                Assert.Greater(parts.Count, 4, "the room is baked in several parts");
                Assert.AreEqual(room.Points, tight.Points, "all of a room is baked for its own fixtures");
                baker.BeginAnew(tight, 0, 0);
                foreach (var part in parts) baker.BakeAnew(part.Box);
                request = AsyncGPUReadback.Request(baker.Map, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.AreEqual(before[0], At(16, 1, 16), "until its last part is in, the map shows the room as it was");
                Assert.AreEqual(before[1], At(4, 1, 4));
                baker.EndAnew();
                request = AsyncGPUReadback.Request(baker.Map, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                // (the one fixture does not burn: no point has a value of its own, the fill gives every one a full share)
                Assert.Greater(At(16, 1, 16).r, 247, "baked anew in parts with the fixture out: nothing is hidden under the box");
                Assert.Greater(At(4, 1, 4).r, 247);
                baker.SetFixtures(new[] { new LampBaker.Fixture { Face = new Vector3(2f, 2.7f, 2f), HalfX = 0.58f, HalfZ = 0.28f, Weight = 1f, Room = 0 } });
                parts.Clear();
                tight = baker.PlanAnew(room, 0, 0, -1, 20_000, parts);
                baker.BeginAnew(tight, 0, 0);
                foreach (var part in parts) baker.BakeAnew(part.Box);
                baker.EndAnew();
                request = AsyncGPUReadback.Request(baker.Map, 0, 0, grid.NX, 0, grid.NY, 0, grid.NZ);
                request.WaitForCompletion();
                Assert.IsFalse(request.hasError);
                Assert.Less(At(16, 1, 16).r, 8, "baked anew in parts: the floor under the box");
                Assert.Greater(At(4, 1, 4).r, 247, "baked anew in parts: the floor in the open");
                Assert.AreEqual(255, At(16, 5, 16).a, "baked anew in parts: a point inside the box took its neighbours' value");
                Assert.Greater(At(16, 8, 16).r, 247, "baked anew in parts: the air over the box");
            }
            finally
            {
                baker.Dispose();
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(table);
            }
        }
    }
}
