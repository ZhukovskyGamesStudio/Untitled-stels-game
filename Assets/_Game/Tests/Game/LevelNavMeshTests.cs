using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Tests
{
    /// <summary>Builds real level geometry in the editor, bakes the navmesh and checks paths between floors.</summary>
    [TestFixture(99991, 4)] // a hospital
    [TestFixture(7, 1)]     // an auto repair shop: the hall, its cars and lifts, the gallery
    [TestFixture(12, 2)]    // an apartment block: the flats off the landings, the stacked stairwell
    public class LevelNavMeshTests
    {
        // one shared house, built and baked once for the fixture: every test only asks the navmesh
        readonly int Seed, Level;
        LevelLayout m_Layout;
        bool m_VaultShut;

        public LevelNavMeshTests(int seed, int level)
        {
            Seed = seed;
            Level = level;
        }

        [OneTimeSetUp]
        public void Build()
        {
            var art = TestAssets.LevelArt;
            Assert.IsNotNull(art, "run Stealth/Build Prototype Assets first");
            m_Layout = TestHouses.Get(Seed, Level);
            if (m_Layout.VaultRoom >= 0)
            {
                // the house as the robots have it: the vault shut
                ActiveLevel.Load(m_Layout, art).GetComponent<NavMeshSurface>().BuildNavMesh();
                m_VaultShut = !Reach(m_Layout.HatchPosition, m_Layout.Plan.Rooms[m_Layout.VaultRoom].Center, NavMesh.AllAreas);
                ActiveLevel.Clear();
                NavMesh.RemoveAllNavMeshData();
            }
            var root = ActiveLevel.Load(m_Layout, art);
            Vault(open: true); // (as a player leaves it: everything past it can be walked to)
            root.GetComponent<NavMeshSurface>().BuildNavMesh(); // configured in the LevelRoot prefab
        }

        /// <summary>The vault's barrier to robots, off (a player has opened it) or on.</summary>
        static void Vault(bool open)
        {
            foreach (var door in Object.FindObjectsByType<AutoDoor>())
                if (door.Barrier != null) door.Barrier.enabled = !open;
        }

        [Test]
        public void TheShutVaultIsOutOfTheRobotsReach()
        {
            if (m_Layout.VaultRoom < 0) Assert.Pass("no vault in this house");
            var vault = m_Layout.Plan.Rooms[m_Layout.VaultRoom].Center;
            Assert.IsTrue(Reach(m_Layout.HatchPosition, vault, NavMesh.AllAreas), "open: walked into");
            Assert.IsTrue(m_VaultShut, "shut: no way in");
        }

        /// <summary>
        /// The listener's props in a furnished house (the user 2026-12-28): along real paths, under real ceilings and lintels, a leg
        /// always holds, it does hang under the ceiling a good part of its way, and its body goes through nothing there.
        /// </summary>
        [Test]
        public void TheListenerPropsItselfThroughTheHouseByItsCeilingsToo()
        {
            const float dt = 1f / 60f;
            var s = new Enemies.TripodSettings();
            var way = new Enemies.BraceWay(new System.Random(3));
            var legs = new Enemies.BraceLegs(new[] { 0f, 120f, 240f });
            bool Probe(Vector3 from, Vector3 dir, float reach, out Vector3 point, out Vector3 normal)
            {
                bool met = Physics.Raycast(from, dir, out var hit, reach, Enemies.RobotTripodGait.HoldMask, QueryTriggerInteraction.Ignore);
                (point, normal) = (hit.point, hit.normal);
                return met;
            }
            // (every door stands open, as it does for a robot that has come up to it)
            var leaves = Object.FindObjectsByType<AutoDoor>().SelectMany(d => new[] { d.Leaf, d.LeafB }).Where(c => c != null && c.enabled).ToArray();
            foreach (var leaf in leaves) leaf.enabled = false;
            Physics.SyncTransforms();
            var time = new float[3];
            float now = 0f, look = 0f, none = 0f, inside = 0f, lag = 0f, late = 0f;
            foreach (var room in m_Layout.Plan.Rooms.Where((_, i) => i % 5 == 0).Take(14))
            {
                if (!NavMesh.SamplePosition(room.Center, out var a, 2f, NavMesh.AllAreas)) continue;
                var next = m_Layout.Plan.Rooms.Where(r => Mathf.Abs(r.Center.y - room.Center.y) < 0.5f).OrderByDescending(r => (r.Center - room.Center).sqrMagnitude).First();
                var path = new NavMeshPath();
                if (!NavMesh.SamplePosition(next.Center, out var b, 2f, NavMesh.AllAreas) || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.corners.Length < 2) continue;
                var at = path.corners[0];
                var ahead = Vector3.forward;
                float height = Enemies.BraceWay.Height(way.Lane);
                legs.Place(at + Vector3.up * height, Enemies.BraceWay.Up(height, Vector3.right), ahead, Probe, s);
                float gone = 0f;
                for (int corner = 1; corner < path.corners.Length && gone < 12f;)
                {
                    var to = path.corners[corner] - at;
                    float speed = 1.2f * Enemies.BraceLegs.Pace(legs.Lag); // (it waits for its legs)
                    if (to.magnitude < speed * dt) { corner++; continue; }
                    ahead = Vector3.RotateTowards(ahead, new Vector3(to.x, 0f, to.z).normalized, 6f * dt, 0f);
                    at += to.normalized * (speed * dt);
                    now += dt;
                    gone += dt;
                    var right = Vector3.Cross(Vector3.up, ahead);
                    if (now >= look)
                    {
                        look = now + 0.15f;
                        var (from, corner0, along) = (at, path.corners[corner], ahead);
                        way.Look(now, true, false, Enemies.RobotTripodGait.CeilingOver(at), Enemies.RobotTripodGait.WallBeside(at, right), (l, side) => Enemies.RobotTripodGait.Free(from, corner0, along, l, side), s);
                    }
                    height = Mathf.MoveTowards(height, Enemies.BraceWay.Height(way.Lane), s.ClimbSpeed * Enemies.BraceLegs.Pace(legs.Lag) * dt);
                    legs.Step(at + Vector3.up * height, Enemies.BraceWay.Up(height, right * way.Aside), ahead, to.normalized * speed, dt, Probe, s);
                    time[(int)way.Lane] += dt;
                    if (legs.Holding == 0 && gone > 0.3f) none += dt; // (just put into the next room, it feels for its first holds)
                    if (gone > 1f && legs.Lag > 1.6f) late += dt;
                    lag = Mathf.Max(lag, gone > 1f ? legs.Lag : 0f);
                    if (height > 1.2f && Physics.CheckCapsule(legs.Crown + legs.Up * 0.05f, legs.Crown + legs.Up * 0.45f, 0.12f, Enemies.RobotTripodGait.HoldMask, QueryTriggerInteraction.Ignore)) inside += dt;
                }
            }
            foreach (var leaf in leaves) leaf.enabled = true;
            Debug.Log($"[listener] house {Seed}/{Level}: {now:0} s, floor {time[0] / now:0.00}, wall {time[1] / now:0.00}, ceiling {time[2] / now:0.00}, no hold {none:0.00} s, inside things {inside:0.00} s, lag to {lag:0.00}, over 1.6 for {late:0.00} s");
            Assert.Greater(now, 20f);
            Assert.Greater((time[1] + time[2]) / now, 0.15f, "it does leave the floor");
            Assert.AreEqual(0f, none, "a leg always holds");
            Assert.Less(inside / now, 0.05f, "its body is free");
            Assert.Less(late / now, 0.02f, "and is not left behind where a ceiling ends");
        }

        [OneTimeTearDown]
        public void Cleanup()
        {
            NavMesh.RemoveAllNavMeshData();
            ActiveLevel.Clear();
        }

        static bool Reach(Vector3 from, Vector3 to, int areaMask)
        {
            if (!NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(to, out var b, 2f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(a.position, b.position, areaMask, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>The room's floor clear of furniture, nearest to <paramref name="p"/> first.</summary>
        System.Collections.Generic.IEnumerable<Vector3> OpenFloor(PlanRoom r, Vector3 p)
        {
            var cells = new System.Collections.Generic.List<Vector3>();
            for (float x = r.Bounds.xMin + 0.5f; x < r.Bounds.xMax - 0.4f; x += 0.5f)
                for (float z = r.Bounds.yMin + 0.5f; z < r.Bounds.yMax - 0.4f; z += 0.5f)
                {
                    var q = new Vector3(x, p.y, z);
                    if (m_Layout.Plan.SpaceAt(r.Floor, new Vector2(x, z)) == r.Id && Stealth.Items.LootPlanner.ClearOfFurniture(m_Layout, q, r.Floor, 0.3f)) cells.Add(q);
                }
            return cells.OrderBy(q => (q - p).sqrMagnitude);
        }

        [Test]
        public void EveryFloorIsReachableFromTheHatchByStairs()
        {
            int seed = Seed;
            foreach (var r in m_Layout.Rooms)
                if (r.Id != m_Layout.HiddenRoom) // robots never get into the hidden room
                {
                    // the exit hatch stands in the middle of its room: walk up to it
                    var target = (r.Center - m_Layout.ExitHatchPosition).sqrMagnitude < 0.1f ? r.Center + new Vector3(1.6f, 0f, 0f) : r.Center;
                    // a piece standing on the middle (the hostage's cage, a table): any open floor of the room will do
                    // (a strip walled in behind such a piece is a pocket nobody needs, not a room out of reach)
                    if (!Stealth.Items.LootPlanner.ClearOfFurniture(m_Layout, target, r.Floor, 0.3f))
                        foreach (var q in OpenFloor(r, target))
                            if (Reach(m_Layout.HatchPosition, q, NavMesh.AllAreas)) { target = q; break; }
                    Assert.IsTrue(Reach(m_Layout.HatchPosition, target, NavMesh.AllAreas), $"seed {seed}: {r.Type} ({r.Shape}, {r.Area:0} m²) on floor {r.Floor} at {r.Center}" +
                        $" (exit hatch {(r.Center - m_Layout.ExitHatchPosition).magnitude:0.0} m away, hidden {m_Layout.HiddenRoom}, key rooms {string.Join(",", m_Layout.KeyDoors.SelectMany(k => k.Rooms))}, room {r.Id}, POI {m_Layout.PointOfInterest})");
                }
        }

        [Test]
        public void WithoutStairsAreaRobotsStayOnTheirFloor()
        {
            int noStairs = NavMesh.AllAreas & ~(1 << LevelMetrics.StairsArea);
            var upstairs = LevelLayout.StairEnds(m_Layout.Stairs[0]).top;
            Assert.IsTrue(Reach(m_Layout.HatchPosition, upstairs, NavMesh.AllAreas));
            Assert.IsFalse(Reach(m_Layout.HatchPosition, upstairs, noStairs), "wheels cannot climb stairs");
        }

        [Test]
        public void RobotsCannotUseVents()
        {
            int seed = Seed;
            int checkedVents = 0;
            foreach (var d in m_Layout.Doorways)
                    {
                        var edge = d.Kind;
                        if (edge is not (EdgeType.Vent or EdgeType.Squeeze or EdgeType.Hole or EdgeType.InnerWindow)) continue; // crawl vents, slots, holes, inner windows: players only
                        // Points right on both sides of the opening.
                        var across = d.Rotation * Vector3.forward;
                        var a = d.Position - across * 0.8f;
                        var b = d.Position + across * 0.8f;
                        var at = d.Position;
                        int f = d.Floor;
                        if (!NavMesh.SamplePosition(a, out var ha, 0.6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var hb, 0.6f, NavMesh.AllAreas)) continue;
                        var path = new NavMeshPath();
                        NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
                        float len = 0f;
                        for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                        Assert.IsTrue(path.status != NavMeshPathStatus.PathComplete || len > 3f, $"seed {seed}: robots get through the {edge} at {at} floor {f}");
                        checkedVents++;
                    }
            if (m_Layout.Kind != HouseKind.Apartments) Assert.Greater(checkedVents, 0, "the level has vents"); // (a block of flats has none)
        }

        [Test]
        public void ItemSpotsAreOnTheNavMeshOrFurniture()
        {
            int seed = Seed;
            foreach (var spot in m_Layout.ItemSpots)
            {
                // Spots on desks / shelves are above the floor: there must be walkable floor of the same storey nearby.
                // (1.8 m along the floor is 1.9 m from a player's eyes to a desk's top, inside PlayerRules.LookReach; the navmesh is
                // a robot's, twice a player's width, and stops short of a desk with its chair)
                int floor = LevelLayout.FloorOf(spot.y);
                var atFloor = new Vector3(spot.x, LevelLayout.FloorY(floor), spot.z);
                Assert.IsTrue(NavMesh.SamplePosition(atFloor, out var hit, 1.8f, NavMesh.AllAreas), $"seed {seed}: item at {spot} unreachable");
                Assert.AreEqual(floor, LevelLayout.FloorOf(hit.position.y), $"item at {spot} is reachable from its own floor");
            }
        }
    }
}
