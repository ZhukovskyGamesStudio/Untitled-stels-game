using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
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
                ActiveLevel.Load(layout, TestAssets.LevelArt);
            return ActiveLevel.Root;
        }

        /// <summary>
        /// The slab's own parts round a duct and what belongs in it: nothing else may reach into its hollow. (A wall that
        /// goes up to the next floor — the facade, a stair hole's band — is a duct's side: half its thickness lies in the
        /// hollow's edge cell, and so does its post.)
        /// </summary>
        static readonly string[] DuctParts = { "Slab", "Deck", "CeilingBoard", "Floor", "Roof", "VentGrate", "DuctRiser", "Wall", "WallPost" };

        [Test]
        public void NothingReachesIntoTheDucts()
        {
            // (user, 2026-12-15: pieces stuck through the duct) — every mesh of a built house but the slab round the ducts, the
            // grates and the slopes is sampled over its triangles: no point lies in a duct's hollow (between the room's ceiling
            // board and the deck of the floor above, a few centimetres in from its sides)
            var hits = new Dictionary<string, (int count, Vector3 at)>();
            foreach (var (seed, house) in new[] { (99991, 4), (7, 1), (HouseKinds.SeedOf(HouseKind.Hospital, 2, 5), 2), (HouseKinds.SeedOf(HouseKind.Hospital, 3, 5), 3) })
            {
                var root = Built(out var l, seed, house);
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                {
                    var top = mf.transform;
                    while (top.parent != null && top.parent != root.transform) top = top.parent;
                    if (DuctParts.Any(n => top.name == n || top.name.StartsWith(n + "_")) || mf.sharedMesh == null) continue;
                    var r = mf.GetComponent<Renderer>();
                    if (r == null) continue; // (a piece merged into its room's batch is hidden, not gone: it names the culprit)
                    if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue; // (a lamp's speck in the slab, ShadowCache: never seen)
                    var b = r.bounds;
                    if (!l.Vents.Any(n => b.max.y > Band(n).lo && b.min.y < Band(n).hi)) continue;
                    var v = mf.sharedMesh.vertices;
                    var t = mf.sharedMesh.triangles;
                    var m = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(v[t[i]]), c = m.MultiplyPoint3x4(v[t[i + 1]]), d = m.MultiplyPoint3x4(v[t[i + 2]]);
                        for (int u = 0; u <= 6; u++)
                            for (int w = 0; u + w <= 6; w++)
                            {
                                var q = a + (c - a) * (u / 6f) + (d - a) * (w / 6f);
                                if (!InDuct(l, q)) continue;
                                string key = $"{seed}:{top.name}/{mf.name}";
                                hits[key] = (hits.TryGetValue(key, out var h) ? h.count + 1 : 1, hits.TryGetValue(key, out h) ? h.at : q);
                                goto next;
                            }
                        next:;
                    }
                }
            }
            Assert.IsEmpty(hits, "in the ducts: " + string.Join("; ", hits.OrderByDescending(h => h.Value.count).Take(40).Select(h => $"{h.Key} x{h.Value.count} at {h.Value.at}")));
        }

        [Test]
        public void ACrouchingPlayerFitsAlongEverySlope()
        {
            // (user, 2026-12-15: a slope between storeys was closed at its top, then at its foot) — a crouching player's
            // capsule, a little thinner, is stood every 10 cm along each open slope from the middle of its lower void's
            // end cell to its upper one's: nothing solid may overlap it
            var hits = new Dictionary<string, (int count, Vector3 at)>();
            int checkedSlopes = 0;
            const float r = PlayerController.BodyRadius - 0.01f, lift = 0.36f;
            float span = PlayerController.CrouchHeight - 2f * PlayerController.BodyRadius;
            foreach (var (seed, house) in new[] { (99991, 4), (7, 1), (HouseKinds.SeedOf(HouseKind.Hospital, 2, 5), 2), (HouseKinds.SeedOf(HouseKind.Hospital, 3, 5), 3), (1663355657, 0) })
            {
                Built(out var l, seed, house);
                Physics.SyncTransforms();
                for (int i = 0; i < l.Plan.Risers.Count; i++)
                {
                    if (!VentPlan.Open(l, i)) continue;
                    checkedSlopes++;
                    var s = l.Plan.Risers[i];
                    var dir = new Vector2(s.Dir.x, s.Dir.y);
                    var low = VentPlan.CellCenterXZ(s.Low);
                    float y0 = StorageBotRules.DuctFloor(s.Floor) - 0.02f, run = PlanRiser.Run * VentPlan.Res;
                    for (float d = 0f; d <= run + VentPlan.Res + 0.001f; d += 0.1f)
                    {
                        float along = Mathf.Clamp(d - VentPlan.Res / 2f, 0f, run); // (half a cell flat, the slope, half a cell flat)
                        var p = low + dir * d;
                        float y = y0 + along / run * LevelMetrics.FloorHeight;
                        var a = new Vector3(p.x, y + lift, p.y);
                        foreach (var c in Physics.OverlapCapsule(a, a + Vector3.up * span, r, ~0, QueryTriggerInteraction.Ignore))
                        {
                            var top = c.transform;
                            while (top.parent != null && top.parent != ActiveLevel.Root.transform) top = top.parent;
                            string key = $"{seed}:{i}:{top.name}/{c.name}";
                            hits[key] = (hits.TryGetValue(key, out var h) ? h.count + 1 : 1, hits.TryGetValue(key, out h) ? h.at : a);
                        }
                    }
                }
            }
            Assert.Greater(checkedSlopes, 0, "the houses have open slopes to check");
            Assert.IsEmpty(hits, $"in the way along {checkedSlopes} slopes: " + string.Join("; ", hits.OrderByDescending(h => h.Value.count).Take(40).Select(h => $"{h.Key} x{h.Value.count} at {h.Value.at}")));
        }

        [Test]
        public void NothingIsDrawnAcrossASlope()
        {
            // (user, 2026-12-15: a floor seen across a slope's foot from its top) — every mesh of a built house but the slope's
            // own is sampled over its triangles: no point lies inside an open slope's duct (from the middle of its lower end
            // cell to its upper one's, between its floor and ceiling, clear of its sides)
            var hits = new Dictionary<string, (int count, Vector3 at)>();
            int checkedSlopes = 0;
            foreach (var (seed, house) in new[] { (99991, 4), (7, 1), (HouseKinds.SeedOf(HouseKind.Hospital, 2, 5), 2), (HouseKinds.SeedOf(HouseKind.Hospital, 3, 5), 3), (1663355657, 0) })
            {
                var root = Built(out var l, seed, house);
                var slopes = Enumerable.Range(0, l.Plan.Risers.Count).Where(i => VentPlan.Open(l, i)).Select(i => l.Plan.Risers[i]).ToList();
                checkedSlopes += slopes.Count;
                if (slopes.Count == 0) continue;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var top = mf.transform;
                    while (top.parent != null && top.parent != root.transform) top = top.parent;
                    if (top.name.StartsWith("DuctRiser") || mf.name == "Halo" || mf.sharedMesh == null) continue; // (a lamp's glow on the ceiling crosses every wall)
                    var r = mf.GetComponent<Renderer>();
                    if (r == null || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                    var b = r.bounds;
                    if (!slopes.Any(s => SlopeBox(s).Intersects(b))) continue;
                    var v = mf.sharedMesh.vertices;
                    var t = mf.sharedMesh.triangles;
                    var m = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(v[t[i]]), c = m.MultiplyPoint3x4(v[t[i + 1]]), d = m.MultiplyPoint3x4(v[t[i + 2]]);
                        for (int u = 0; u <= 8; u++)
                            for (int w = 0; u + w <= 8; w++)
                            {
                                var q = a + (c - a) * (u / 8f) + (d - a) * (w / 8f);
                                if (!slopes.Any(s => InSlope(s, q))) continue;
                                string key = $"{seed}:{top.name}/{mf.name}";
                                hits[key] = (hits.TryGetValue(key, out var h) ? h.count + 1 : 1, hits.TryGetValue(key, out h) ? h.at : q);
                                goto next;
                            }
                        next:;
                    }
                }
            }
            Assert.Greater(checkedSlopes, 0, "the houses have open slopes to check");
            Assert.IsEmpty(hits, $"across {checkedSlopes} slopes: " + string.Join("; ", hits.OrderByDescending(h => h.Value.count).Take(40).Select(h => $"{h.Key} x{h.Value.count} at {h.Value.at}")));
        }

        static Bounds SlopeBox(PlanRiser s)
        {
            var a = VentPlan.CellCenterXZ(s.Low);
            var c = VentPlan.CellCenterXZ(s.High);
            float y0 = StorageBotRules.DuctFloor(s.Floor);
            var box = new Bounds(new Vector3(a.x, y0, a.y), Vector3.one * VentPlan.Res);
            box.Encapsulate(new Bounds(new Vector3(c.x, y0 + LevelMetrics.FloorHeight + LevelMetrics.VoidHeight, c.y), Vector3.one * VentPlan.Res));
            return box;
        }

        /// <summary>
        /// A point inside slope <paramref name="s"/>'s duct: from the middle of its lower end cell to its upper one's, 8 cm
        /// clear of its floor (the end wall of the room it rises through stands under its last 0.15 m, its top 6 cm over the slope there), 3 cm of its ceiling and 0.32 m of its sides (the facade, flush with one, takes 0.3 m off it: <see cref="PlanRiser.AcrossFrom"/>; the capsule of <see cref="ACrouchingPlayerFitsAlongEverySlope"/> still passes).
        /// </summary>
        static bool InSlope(PlanRiser s, Vector3 q)
        {
            var dir = new Vector2(s.Dir.x, s.Dir.y);
            var rel = new Vector2(q.x, q.z) - VentPlan.CellCenterXZ(s.Low);
            float d = Vector2.Dot(rel, dir), across = Mathf.Abs(rel.x * dir.y - rel.y * dir.x);
            float run = PlanRiser.Run * VentPlan.Res;
            if (d < 0f || d > run + VentPlan.Res || across > VentPlan.Res / 2f - 0.32f) return false;
            float floor = StorageBotRules.DuctFloor(s.Floor) - 0.02f + Mathf.Clamp(d - VentPlan.Res / 2f, 0f, run) / run * LevelMetrics.FloorHeight;
            return q.y > floor + 0.08f && q.y < floor + LevelMetrics.VoidHeight - LevelMetrics.CeilingBoard - 0.03f;
        }

        static (float lo, float hi) Band(VentNet n) =>
            (LevelLayout.FloorY(n.Floor) + LevelMetrics.WallHeight + LevelMetrics.CeilingBoard + 0.03f, LevelLayout.FloorY(n.Floor + 1) - LevelMetrics.DeckThickness - 0.03f);

        /// <summary>A point in some storey's duct hollow, 3 cm in from its sides.</summary>
        static bool InDuct(LevelLayout l, Vector3 q)
        {
            foreach (var n in l.Vents)
            {
                var (lo, hi) = Band(n);
                if (q.y <= lo || q.y >= hi) continue;
                const float m = 0.03f;
                foreach (var (dx, dz) in new[] { (0f, 0f), (m, 0f), (-m, 0f), (0f, m), (0f, -m) })
                    if (!n.Hollow.Contains(new Vector2Int(Mathf.FloorToInt((q.x + dx) / HousePlan.Res), Mathf.FloorToInt((q.z + dz) / HousePlan.Res)))) return false;
                return true;
            }
            return false;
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
                    if (child.name is nameof(PropKind.BedCurtain) or nameof(PropKind.BedCurtainOpen) or nameof(PropKind.SurgicalLights) or nameof(PropKind.IcuBoom)) continue;
                    if (child.name == "Window" || System.Enum.TryParse<PropKind>(child.name, out _))
                    {
                        foreach (var mf in child.GetComponentsInChildren<MeshFilter>())
                        {
                            // (a broken desk's screen lying on its face reaches over the edge, above the seat of the chair before it: only their boxes meet)
                            if (child.name == nameof(PropKind.Desk) && (mf.name.StartsWith("AccentMonitor") || mf.name.StartsWith("Eye")) && mf.sharedMesh.bounds.size.y < 0.2f) continue;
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
                foreach (var (pos, yaw, _) in spots)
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
