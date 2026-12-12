using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Geometry built from prefabs: stair placement, lights, lamps, the built level itself.</summary>
    public class LevelBuilderTests
    {
        [OneTimeTearDown]
        public void Cleanup() => ActiveLevel.Clear();

        [Test]
        public void WallsAlongAStairwellRiseToTheNextFloor()
        {
            var stairs = new List<Stair> { new() { Floor = 0, Origin = Vector2.zero, Corner = new Vector2Int(-1, -1) } }; // hole [0, 4] x [0, 4]
            var along = new PlanWall { Floor = 0, A = new Vector2(-2f, 0f), B = new Vector2(10f, 0f), Exterior = true };
            var bands = LevelGeometry.StairBands(along, stairs);
            Assert.AreEqual(1, bands.Count, "the outer wall by the stairs gets one band");
            Assert.LessOrEqual(bands[0].from, 2f, "from the hole's start");
            Assert.GreaterOrEqual(bands[0].to, 6f, "to its end");
            Assert.Less(bands[0].to, 7f, "not much further");
            Assert.AreEqual(0, LevelGeometry.StairBands(new PlanWall { Floor = 1, A = along.A, B = along.B }, stairs).Count, "the floor above has its slab");
            Assert.AreEqual(0, LevelGeometry.StairBands(new PlanWall { Floor = 0, A = new Vector2(-2f, 6f), B = new Vector2(10f, 6f) }, stairs).Count, "a wall away from the hole");
        }

        /// <summary>One shared house, built once for the fixture's scene tests (they only look at it).</summary>
        static GameObject Built(out LevelLayout layout) => Built(out layout, 99991, 4);

        static GameObject Built(out LevelLayout layout, int seed, int house)
        {
            layout = TestHouses.Get(seed, house);
            if (ActiveLevel.Layout != layout || ActiveLevel.Root == null)
                ActiveLevel.Load(layout, AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset"));
            return ActiveLevel.Root;
        }

        static readonly Vector2Int[] Corners = { new(1, 1), new(-1, -1), new(1, -1), new(-1, 1) };

        [Test]
        public void TheBuiltHouseHasBothHatches()
        {
            Built(out var l);
            // the way out: the exit's hatch; the way in: the lid over the shaft from the basement, its ladder's two ends
            // (both are lids over a shaft with a ladder: the exit's goes down to the passage in the sewer, built with it)
            var all = Object.FindObjectsByType<ShaftHatch>(FindObjectsSortMode.None);
            var hatches = all.Where(h => h.Exit).ToArray();
            Assert.AreEqual(1, hatches.Length, "the way out");
            Assert.IsTrue(hatches.Any(h => (h.transform.position - l.ExitHatchPosition).magnitude < 0.1f), "it stands at the exit");
            Assert.GreaterOrEqual(hatches[0].Index, 0, "the exit's lid is configured");
            var lids = all.Where(h => !h.Exit).ToArray();
            Assert.AreEqual(1, lids.Length, "the way in");
            Assert.Less((lids[0].transform.position - l.HatchPosition).magnitude, 0.1f, "the lid in the lobby's middle");
            Assert.GreaterOrEqual(lids[0].Index, 0, "the lid is configured");
            var ladder = ShaftLadder.At(Basement.LadderFoot(l.Cellar) + (Basement.ClimbPath(l.Cellar, l.HatchPosition, l.ShaftExit)[1] - Basement.LadderFoot(l.Cellar)));
            Assert.IsNotNull(ladder, "the basement's ladder is set up");
            Assert.Greater(ladder.TopY - ladder.Bottom, Basement.Depth - 0.5f, "from the basement's road to the lobby's floor");
            foreach (var h in hatches)
                Assert.IsTrue(h.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "and it is drawn");
        }

        [Test]
        public void BothShaftsAreOpenUnderTheFloor()
        {
            // the exit's shaft once ran into the ground plate and the city's asphalt (cut only for the entry's): a black
            // square with a collider under the open lid, nobody could climb down
            Built(out var l);
            Physics.SyncTransforms();
            float inner = Basement.ShaftHalf - 0.4f;
            foreach (var (name, at) in new[] { ("entry", l.HatchPosition), ("exit", l.ExitHatchPosition) })
            {
                var centre = new Vector3(at.x, LevelLayout.FloorY(0) - 0.8f, at.z);
                var hits = Physics.OverlapBox(centre, new Vector3(inner, 0.7f, inner), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                CollectionAssert.IsEmpty(hits.Select(c => c.name), $"the {name} shaft is open under the floor");
                // the city's merged mesh (the asphalt under the block has no collider): no face across the shaft
                foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                {
                    if (mf.name != "City" || mf.sharedMesh == null) continue;
                    var v = mf.sharedMesh.vertices;
                    var t = mf.sharedMesh.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        var c = mf.transform.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                        bool across = Mathf.Abs(c.x - at.x) < inner && Mathf.Abs(c.z - at.z) < inner && c.y < LevelLayout.FloorY(0) - 0.02f && c.y > -3f;
                        Assert.IsFalse(across, $"the {name} shaft: a city face at {c}");
                    }
                }
            }
        }

        [Test]
        public void StairPrefabPlacementMatchesTheCornerFrame([ValueSource(nameof(Corners))] Vector2Int corner, [Values(false, true)] bool flip)
        {
            var stair = new Stair { Floor = 1, Origin = new Vector2((2 + (corner.x > 0 ? 1 : 0)) * 10f, (1 + (corner.y > 0 ? 1 : 0)) * 10f), Corner = corner, Flip = flip };
            var (mirrored, yaw) = StairGeometry.Placement(corner, flip);
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var box in StairGeometry.Boxes())
            {
                // Where the prefab puts the box (prefab local: mirrored variant flips x) ...
                var local = box.Center;
                if (mirrored) local.x = -local.x;
                var placed = StairGeometry.Origin(stair) + rotation * local;
                // ... must be where the corner frame says it is.
                var expected = StairGeometry.ToWorld(stair, box.Center);
                Assert.That(Vector3.Distance(placed, expected), Is.LessThan(1e-3f), $"{box.Name} for corner {corner}, flip {flip}");
            }
        }

        [Test]
        public void StairsFitIntoTheirCornerAndClimbOneFloor()
        {
            float top = 0f;
            foreach (var box in StairGeometry.Boxes())
            {
                var min = box.Center - box.Size / 2f;
                var max = box.Center + box.Size / 2f;
                Assert.GreaterOrEqual(min.x, 0f, box.Name);
                Assert.GreaterOrEqual(min.z, 0f, box.Name);
                Assert.LessOrEqual(max.x, LevelMetrics.StairSize + 0.1f, box.Name);
                Assert.LessOrEqual(max.z, LevelMetrics.StairSize + 0.1f, box.Name);
                if (box.Name.StartsWith("Step")) top = Mathf.Max(top, max.y);
            }
            Assert.AreEqual(LevelMetrics.FloorHeight, top, 1e-3f, "the last step reaches the next floor");
        }

        [Test]
        public void DarkRoomsAreDimServerRoomsAreBlue()
        {
            var (_, dark) = RoomLighting.For(RoomType.Office, true);
            var (_, lit) = RoomLighting.For(RoomType.Office, false);
            Assert.Less(dark, lit * 0.25f);
            var (server, _) = RoomLighting.For(RoomType.Server, false);
            Assert.Greater(server.b, server.r);
        }

        [Test]
        public void BuiltLevelIsMadeOfPrefabInstances()
        {
            var root = Built(out var layout);
            Assert.AreSame(layout, ActiveLevel.Layout);
            Assert.AreEqual(layout.Stairs.Count, CountNamed(root, "Stairs_"), "one staircase prefab per stair");
            int exits = layout.Doorways.Count(d => d.Exterior && d.Kind == EdgeType.Door);
            Assert.AreEqual(layout.AutoDoors.Count + exits, root.GetComponentsInChildren<AutoDoor>().Length, "inner sliding doors + a door in every exit");
            int lamps = layout.Rooms.Sum(r => LevelGeometry.LightSpots(layout, r).Count);
            Assert.GreaterOrEqual(lamps, layout.Rooms.Count, "ceiling lights in every room");
            Assert.AreEqual(lamps, root.GetComponentsInChildren<RoomLight>().Length);
            Assert.Greater(root.GetComponentsInChildren<LightSource>().Length, lamps, "plus exit signs and lamps");
            Assert.IsNotNull(root.GetComponent<Unity.AI.Navigation.NavMeshSurface>(), "the root carries the navmesh surface");
            int vents = layout.Doorways.Count(d => d.Kind == EdgeType.Vent);
            Assert.AreEqual(vents, CountNamed(root, "VentFrame"));
        }

        static readonly HashSet<string> Floors = new() { "Floor", "Slab", "Roof", "OutsideGround", "Fence" };

        /// <summary>
        /// Furniture must not stick into walls, door frames, stairs or other furniture. Every model part is checked as its
        /// own oriented box (the mesh bounds of that part), with 2 cm of tolerance for things that only touch. Facade windows
        /// (blinds and sills stick into the room) count as well.
        /// </summary>
        [TestCase(99991, 4)] // a hospital
        [TestCase(7, 1)]     // an auto repair shop: cars, lifts, the bays' doors
        [TestCase(12, 2)]    // an apartment block: the flats' furniture, the stacked stairwell
        public void FurnitureDoesNotClip(int seed, int house)
        {
            var root = Built(out _, seed, house);
            var scratch = new GameObject("ClipProbe");
            try
            {
                var parts = new List<(string owner, BoxCollider box)>();
                var solids = new List<(string owner, Collider col)>();
                int index = 0;
                foreach (Transform child in root.transform)
                {
                    index++;
                    string owner = $"{child.name}#{index}@{child.position}";
                    // (a bed's privacy curtain, the theatre's lamps and the ICU's ceiling boom hang round and over the furniture on purpose: no collider, not probed)
                    if (child.name is nameof(PropKind.BedCurtain) or nameof(PropKind.SurgicalLights) or nameof(PropKind.IcuBoom)) continue;
                    if (child.name == "Window" || System.Enum.TryParse<PropKind>(child.name, out _))
                    {
                        foreach (var mf in child.GetComponentsInChildren<MeshFilter>())
                        {
                            var probe = new GameObject("Probe");
                            probe.transform.SetParent(scratch.transform, false);
                            probe.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                            probe.transform.localScale = mf.transform.lossyScale;
                            var box = probe.AddComponent<BoxCollider>();
                            var b = mf.sharedMesh.bounds;
                            box.center = b.center;
                            box.size = Vector3.Max(b.size - Vector3.one * 0.04f, Vector3.one * 0.001f);
                            parts.Add((owner, box));
                        }
                    }
                    else if (!Floors.Contains(child.name))
                        foreach (var col in child.GetComponentsInChildren<Collider>())
                            if (col.enabled && !col.isTrigger) solids.Add((owner, col));
                }
                Physics.SyncTransforms();

                var hits = new List<string>();
                bool Overlap(Collider a, Collider b) => Physics.ComputePenetration(
                    a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out _);
                for (int i = 0; i < parts.Count; i++)
                {
                    var a = parts[i];
                    var ab = a.box.bounds;
                    // Windows sit inside the walls on purpose; they only must not run into furniture.
                    if (!a.owner.StartsWith("Window"))
                        foreach (var s in solids)
                            if (ab.Intersects(s.col.bounds) && Overlap(a.box, s.col)) hits.Add($"{a.owner} x {s.owner}");
                    for (int j = i + 1; j < parts.Count; j++)
                    {
                        var b = parts[j];
                        if (b.owner == a.owner || !ab.Intersects(b.box.bounds)) continue;
                        if (Overlap(a.box, b.box)) hits.Add($"{a.owner} x {b.owner}");
                    }
                }
                var unique = new List<string>(new HashSet<string>(hits));
                Assert.IsEmpty(unique, $"{unique.Count} clipping pairs, e.g.\n" + string.Join("\n", unique.GetRange(0, Mathf.Min(25, unique.Count))));
            }
            finally { Object.DestroyImmediate(scratch); }
        }

        /// <summary>Windows sit in the outer walls with their blinds (local +Z) facing into the building.</summary>
        [Test]
        public void WindowsFaceIntoTheBuilding()
        {
            foreach (var layout in TestHouses.Sample)
            {
                int seed = layout.Seed;
                var spots = LevelGeometry.WindowSpots(layout);
                Assert.Greater(spots.Count, 10, "windows along the facades");
                foreach (var (pos, yaw) in spots)
                {
                    var inward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    int f = LevelLayout.FloorOf(pos.y - 1.7f);
                    Assert.GreaterOrEqual(layout.Plan.SpaceAt(f, new Vector2(pos.x + inward.x * 0.5f, pos.z + inward.z * 0.5f)), 0, $"seed {seed}: window at {pos} faces a room");
                    var o = HousePlan.CellOf(new Vector2(pos.x - inward.x * 0.5f, pos.z - inward.z * 0.5f));
                    Assert.AreEqual(CellKind.Outside, layout.Plan.KindAt(f, o.x, o.y), $"seed {seed}: window at {pos} is in an outer wall");
                }
            }
        }

        static int CountNamed(GameObject root, string prefix)
        {
            int n = 0;
            foreach (Transform t in root.transform) if (t.name.StartsWith(prefix)) n++;
            return n;
        }
    }
}
