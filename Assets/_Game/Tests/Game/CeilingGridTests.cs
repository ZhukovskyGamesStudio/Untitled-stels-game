using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The suspended ceiling's grid of small panels: where they hang, which cast shadows of their own, what burns at night,
    /// and the light of the panels nothing draws, put straight on the room's probes.
    /// </summary>
    public class CeilingGridTests
    {
        [Test]
        public void TheGridSpreadsItsPanelsEvenlyAboutAPitchApart()
        {
            var room = new Rect(3f, 5f, 10f, 6f);
            var spots = new List<Vector2>();
            CeilingGrid.Points(room, 2.4f, spots);
            Assert.AreEqual(4 * 2, spots.Count, "10 x 6 m at 2.4 m: four by two (a pitch rounds to the room)");
            foreach (var p in spots) Assert.IsTrue(room.Contains(p), $"{p} hangs inside the room");
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.Greater((spots[i] - spots[j]).magnitude, 2.4f * 0.75f, "no two panels closer than about a pitch");
            spots.Clear();
            CeilingGrid.Points(new Rect(0f, 0f, 1.4f, 1.2f), 3.6f, spots);
            Assert.AreEqual(1, spots.Count, "a closet hangs one");
            Assert.AreEqual(new Vector2(0.7f, 0.6f), spots[0]);
        }

        [Test]
        public void EveryPanelHangsNearOneWithShadowsOfItsOwn()
        {
            var settings = new CeilingGridSettings();
            foreach (var (room, pitch) in new[] { (new Rect(0f, 0f, 30f, 2.5f), settings.Pitch), (new Rect(0f, 0f, 10f, 10f), settings.WorkPitch),
                         (new Rect(0f, 0f, 10f, 10f), settings.Pitch), (new Rect(0f, 0f, 3f, 3f), settings.Pitch), (new Rect(0f, 0f, 24f, 14f), settings.WorkPitch) })
            {
                var spots = new List<Vector2>();
                CeilingGrid.Points(room, pitch, spots);
                var keys = CeilingGrid.Keys(spots, settings.KeyReach, out int first);
                Assert.IsTrue(keys[first], "the first is one of them");
                float nearest = spots.Min(p => (p - room.center).magnitude);
                Assert.AreEqual(nearest, (spots[first] - room.center).magnitude, 1e-3f, "the first hangs nearest the middle");
                for (int i = 0; i < spots.Count; i++)
                    Assert.LessOrEqual(Enumerable.Range(0, spots.Count).Where(k => keys[k]).Min(k => (spots[k] - spots[i]).magnitude), settings.KeyReach + 1e-3f,
                        $"{room.size} at {pitch}: panel {i} within reach of one with shadows");
                int count = keys.Count(k => k);
                if (spots.Count >= 6) Assert.LessOrEqual(count, spots.Count / 2, $"{room.size} at {pitch}: most of a big grid needs no shadow map ({count} of {spots.Count})");
                CollectionAssert.AreEqual(keys, CeilingGrid.Keys(spots, settings.KeyReach, out int again), "the same every time");
                Assert.AreEqual(first, again);
            }
            // a corridor's row: about every third
            var row = new List<Vector2>();
            CeilingGrid.Points(new Rect(0f, 0f, 36f, 2.5f), settings.Pitch, row);
            int rowKeys = CeilingGrid.Keys(row, settings.KeyReach, out _).Count(k => k);
            Assert.That(rowKeys, Is.InRange(row.Count / 4, row.Count * 5 / 12), $"{rowKeys} of {row.Count} along a corridor");
        }

        [Test]
        public void ARoomsNightStateIsTheSameForEveryPeerAndFollowsItsUse()
        {
            var s = new CeilingGridSettings();
            var before = new CeilingGridSettings { Focus = false };
            Assert.AreEqual(CeilingState.Full, CeilingGrid.StateOf(RoomType.NurseStation, DangerZone.Green, 5, 3, s), "a staffed room is lit");
            Assert.AreEqual(CeilingState.Full, CeilingGrid.StateOf(RoomType.Server, DangerZone.Green, 5, 4, s));
            var never = new CeilingGridSettings { LitWholeChance = 0f };
            var always = new CeilingGridSettings { LitWholeChance = 1f };
            int full = 0, core = 0, coreWhole = 0, single = 0, night = 0;
            for (int room = 0; room < 1000; room++)
            {
                var state = CeilingGrid.StateOf(RoomType.Office, DangerZone.Green, 77, room, s);
                Assert.AreEqual(state, CeilingGrid.StateOf(RoomType.Office, DangerZone.Green, 77, room, s));
                // (found lit: over its work places with the partly-lit trial — one in five its whole grid all the same —,
                // its whole grid without the trial: the same rooms)
                bool lit = state is CeilingState.Task or CeilingState.Full;
                Assert.AreEqual(lit, CeilingGrid.StateOf(RoomType.Office, DangerZone.Green, 77, room, before) == CeilingState.Full, "the same rooms are found lit with the trial and without");
                if (lit) full++;
                else { Assert.AreEqual(CeilingState.Single, state, "an office not left lit keeps one panel on"); single++; }
                var inCore = CeilingGrid.StateOf(RoomType.Office, DangerZone.Red, 77, room, s);
                if (inCore is CeilingState.Task or CeilingState.Full) core++;
                if (inCore == CeilingState.Full) coreWhole++;
                Assert.AreEqual(inCore != CeilingState.Single, CeilingGrid.StateOf(RoomType.Office, DangerZone.Red, 77, room, never) == CeilingState.Task, "no chance of the whole grid: every lit room is lit over its work places");
                Assert.AreEqual(inCore != CeilingState.Single, CeilingGrid.StateOf(RoomType.Office, DangerZone.Red, 77, room, always) == CeilingState.Full, "the chance at one: every lit room burns its whole grid");
                var hall = CeilingGrid.StateOf(RoomType.Corridor, DangerZone.Green, 77, room, s);
                if (hall == CeilingState.Night) night++;
                else Assert.AreEqual(CeilingState.Full, hall);
            }
            Assert.That(full / 1000f, Is.InRange(s.LeftOnChance - 0.05f, s.LeftOnChance + 0.05f), "the chance of a room left lit");
            Assert.That(core / 1000f, Is.InRange(s.CoreOnChance - 0.05f, s.CoreOnChance + 0.05f), "more of them where the machines work");
            Assert.That(coreWhole / (float)core, Is.InRange(s.LitWholeChance - 0.06f, s.LitWholeChance + 0.06f), "a share of the rooms found lit burn their whole grid");
            Assert.Greater(night, 700, "corridors burn a part of their grid");
            // what burns
            Assert.IsTrue(CeilingGrid.Burns(CeilingState.Full, false, false, false));
            Assert.IsTrue(CeilingGrid.Burns(CeilingState.Night, true, false, false));
            Assert.IsFalse(CeilingGrid.Burns(CeilingState.Night, false, false, true));
            Assert.IsTrue(CeilingGrid.Burns(CeilingState.Single, true, true, false));
            Assert.IsFalse(CeilingGrid.Burns(CeilingState.Single, true, false, true));
            Assert.IsTrue(CeilingGrid.Burns(CeilingState.Task, false, false, true), "lit over its work places: the chosen panels");
            Assert.IsFalse(CeilingGrid.Burns(CeilingState.Task, true, true, false));
        }

        [Test]
        public void AFittingGivesItsLumensAndHangsAsFarApartAsTheyReach()
        {
            var s = new CeilingGridSettings();
            Assert.AreEqual(1f, CeilingGrid.OutputOf(CeilingFixture.Panel, s), 1e-5f);
            Assert.Greater(CeilingGrid.OutputOf(CeilingFixture.Louvre, s), 1f, "two tubes behind a louvre give more than a panel");
            Assert.Less(CeilingGrid.OutputOf(CeilingFixture.Disc, s), 0.5f, "a wet room's disc gives far less");
            Assert.That(CeilingGrid.OutputOf(CeilingFixture.Batten, s), Is.InRange(0.7f, 1f));
            foreach (CeilingFixture f in System.Enum.GetValues(typeof(CeilingFixture)))
                foreach (var type in new[] { RoomType.Ward, RoomType.Lab, RoomType.Corridor })
                {
                    // the light per square metre a room's type asks for, whatever hangs
                    float pitch = CeilingGrid.PitchOf(type, f, s), panel = CeilingGrid.PitchOf(type, s);
                    Assert.AreEqual(1f / (panel * panel), CeilingGrid.OutputOf(f, s) / (pitch * pitch), 1e-4f, $"{f} in a {type}");
                }
            Assert.Less(CeilingGrid.PitchOf(RoomType.Restroom, CeilingFixture.Disc, s), 2.2f, "discs hang close");
        }

        [Test]
        public void ARoomHangsTheFixtureOfItsUseInTheCeilingsTiles()
        {
            Assert.AreEqual(CeilingFixture.Disc, CeilingGrid.FixtureOf(RoomType.Restroom, HouseKind.Hospital, 5, 1));
            Assert.AreEqual(CeilingFixture.Batten, CeilingGrid.FixtureOf(RoomType.Morgue, HouseKind.Hospital, 5, 1));
            Assert.AreEqual(CeilingFixture.Louvre, CeilingGrid.FixtureOf(RoomType.Corridor, HouseKind.Hospital, 5, 1), "an old house's corridors");
            Assert.AreEqual(CeilingFixture.Panel, CeilingGrid.FixtureOf(RoomType.Operating, HouseKind.Hospital, 5, 1), "a theatre is refitted");
            int louvres = 0, old = 0;
            for (int i = 0; i < 400; i++)
            {
                var f = CeilingGrid.FixtureOf(RoomType.Ward, HouseKind.Hospital, 9, i);
                Assert.AreEqual(f, CeilingGrid.FixtureOf(RoomType.Ward, HouseKind.Hospital, 9, i), "the same for every peer");
                if (f == CeilingFixture.Louvre) louvres++;
                else Assert.AreEqual(CeilingFixture.Panel, f);
                if (CeilingGrid.Old(HouseKind.Office, i)) old++;
                else Assert.AreEqual(CeilingFixture.Panel, CeilingGrid.FixtureOf(RoomType.Corridor, HouseKind.Office, i, 3), "a newer house: LED panels");
            }
            Assert.That(louvres, Is.InRange(100, 200), "some of an old house's rooms keep their louvres");
            Assert.That(old, Is.InRange(100, 220), "some offices are old");
            // in the tiles: a square one fills a tile, a long one two along its length
            Assert.Less((new Vector2(3.3f, 5.1f) - CeilingGrid.Snap(new Vector2(3.4f, 5.25f), CeilingFixture.Panel, true)).magnitude, 1e-4f);
            var a = CeilingGrid.Snap(new Vector2(3.4f, 5.25f), CeilingFixture.Louvre, true);
            Assert.AreEqual(3.6f, a.x, 1e-4f, "on the line between two tiles along its length");
            Assert.AreEqual(5.1f, a.y, 1e-4f);
            var b = CeilingGrid.Snap(new Vector2(3.4f, 5.25f), CeilingFixture.Louvre, false);
            Assert.AreEqual(3.3f, b.x, 1e-4f);
            Assert.AreEqual(5.4f, b.y, 1e-4f);
            Assert.Less((a - CeilingGrid.Snap(a, CeilingFixture.Louvre, true)).magnitude, 1e-4f, "a fixture in its place stays");
            Assert.Less((new Vector2(0.298f, 0.598f) - CeilingGrid.HalfOf(CeilingFixture.Louvre, false)).magnitude, 1e-4f);
        }

        [Test]
        public void AnAbandonedHouseHasDeadPanelsAndRoomsWithoutPower()
        {
            var s = new CeilingGridSettings();
            Assert.IsTrue(CeilingGrid.Abandoned(HouseKind.Hospital));
            Assert.IsFalse(CeilingGrid.Abandoned(HouseKind.Office));
            int broken = 0, dark = 0, patchy = 0;
            for (int i = 0; i < 2000; i++)
            {
                bool dead = CeilingGrid.Broken(HouseKind.Hospital, 31, i / 10, i % 10, s);
                Assert.AreEqual(dead, CeilingGrid.Broken(HouseKind.Hospital, 31, i / 10, i % 10, s));
                if (dead) broken++;
                Assert.IsFalse(CeilingGrid.Broken(HouseKind.Office, 31, i / 10, i % 10, s), "a kept house has none");
                if (CeilingGrid.Unpowered(RoomType.Ward, HouseKind.Hospital, i, 4, 2, s)) dark++;
                Assert.IsFalse(CeilingGrid.Unpowered(RoomType.NurseStation, HouseKind.Hospital, i, 4, 2, s), "a room that never sleeps keeps its power");
                Assert.IsFalse(CeilingGrid.Unpowered(RoomType.Ward, HouseKind.Office, i, 4, 2, s));
                if (CeilingGrid.Patchy(HouseKind.Hospital, 31, i, s)) patchy++;
            }
            Assert.That(broken / 2000f, Is.InRange(s.BrokenShare - 0.03f, s.BrokenShare + 0.03f));
            float expected = 1f - (1f - s.PowerOutChance) * (1f - s.CircuitOutChance);
            Assert.That(dark / 2000f, Is.InRange(expected - 0.04f, expected + 0.04f), "a room's own fault or its circuit's");
            Assert.That(patchy / 2000f, Is.InRange(s.PatchyChance - 0.04f, s.PatchyChance + 0.04f));
            // a circuit takes its rooms together
            for (int seed = 0; seed < 200; seed++)
            {
                bool one = CeilingGrid.Unpowered(RoomType.Ward, HouseKind.Hospital, seed, 1, 3, new CeilingGridSettings { PowerOutChance = 0f });
                bool other = CeilingGrid.Unpowered(RoomType.Corridor, HouseKind.Hospital, seed, 2, 3, new CeilingGridSettings { PowerOutChance = 0f });
                Assert.AreEqual(one, other, "two rooms of one circuit");
            }
            Assert.AreEqual(0, CeilingGrid.CircuitOf(0, 3f, 40f));
            Assert.AreEqual(3, CeilingGrid.CircuitOf(1, 30f, 40f));
            int which = CeilingGrid.Flickerer(7, 12, 9);
            Assert.That(which, Is.InRange(0, 8));
            Assert.AreEqual(which, CeilingGrid.Flickerer(7, 12, 9));
            Assert.AreEqual(-1, CeilingGrid.Flickerer(7, 12, 0));
            // in a built plan: some rooms dark, most not
            var l = TestHouses.OfKind(HouseKind.Hospital, 1);
            int rooms = l.Plan.Rooms.Count(r => CeilingGrid.Hangs(l, r)), out_ = l.Plan.Rooms.Count(r => CeilingGrid.Unpowered(l, r));
            Assert.Less(out_, rooms * 0.6f, $"{out_} of {rooms} rooms without power");
        }

        /// <summary>The share of a room's floor (0.5 m samples) within a stair's opening, as the lamps keep clear of it.</summary>
        static float StairShare(LevelLayout l, PlanRoom r)
        {
            int cells = 0, open = 0;
            var b = r.Bounds;
            for (float x = b.xMin + 0.25f; x < b.xMax; x += 0.5f)
                for (float z = b.yMin + 0.25f; z < b.yMax; z += 0.5f)
                {
                    var p = new Vector3(x, LevelLayout.FloorY(r.Floor), z);
                    if (l.Plan.RoomAt(p) != r) continue;
                    cells++;
                    bool hole = false;
                    for (int f = r.Floor; f < r.Floor + r.Levels; f++) hole |= l.NearStair(f, p, 0.8f);
                    if (hole) open++;
                }
            return cells == 0 ? 0f : open / (float)cells;
        }

        [Test]
        public void HousesWithSuspendedCeilingsHangTheGridInTheirLowRooms()
        {
            Assert.IsTrue(CeilingGrid.Suits(HouseKind.Hospital));
            Assert.IsTrue(CeilingGrid.Suits(HouseKind.Office));
            Assert.IsFalse(CeilingGrid.Suits(HouseKind.Apartments), "a flat has no suspended ceiling");
            Assert.IsFalse(CeilingGrid.Suits(HouseKind.Garage));
            Assert.IsFalse(CeilingGrid.Suits(HouseKind.Abandoned));
            Assert.IsFalse(CeilingGrid.Hangs(null, null));
            var l = TestHouses.OfKind(HouseKind.Hospital, 1);
            Assert.IsNotNull(l.Ceiling, "the house carries the grid's settings");
            int grids = 0, panels = 0, keyed = 0;
            foreach (var r in l.Plan.Rooms)
            {
                var spots = LevelGeometry.LightSpots(l, r);
                Assert.Greater(spots.Count, 0, $"room {r.Id} ({r.Type}) has a light");
                if (!CeilingGrid.Hangs(l, r)) continue;
                grids++;
                panels += spots.Count;
                keyed += CeilingGrid.Keys(spots, l.Ceiling.KeyReach, out _).Count(k => k);
                foreach (var p in spots)
                    Assert.AreSame(r, l.Plan.RoomAt(new Vector3(p.x, LevelLayout.FloorY(r.Floor), p.y)), $"room {r.Id}: the panel at {p} hangs over its own floor");
                for (int i = 0; i < spots.Count; i++)
                    for (int j = i + 1; j < spots.Count; j++)
                        Assert.Greater((spots[i] - spots[j]).magnitude, 0.7f, $"room {r.Id} ({r.Type}): two panels in one place");
                // (what the ceiling covers: a stair's opening has none — the generator's stair halls, 2026-12-17, are 6 × 6 m
                // round their flight, two thirds of them open to the storeys)
                float covered = r.Area * (1f - StairShare(l, r));
                if (covered > 30f) Assert.Greater(spots.Count, Mathf.RoundToInt(covered / RoomLighting.SparseLampArea), $"room {r.Id} ({r.Type}, {covered:0} of {r.Area:0} m2 under a ceiling): a grid, not the one big lamp");
            }
            Assert.Greater(grids, 10, "the hospital's rooms hang grids");
            Assert.Less(keyed, panels * 0.6f, $"most panels need no light of their own ({keyed} of {panels})");
            // without the settings (the -nogrid switch, a hand-made layout): the old lamps
            var plain = new LevelLayout { Plan = l.Plan, Kind = l.Kind, OwnPlan = l.OwnPlan };
            Assert.IsFalse(CeilingGrid.Hangs(plain, l.Plan.Rooms[0]));
        }

        /// <summary>
        /// A corridor's fixtures hang in its arms, along them, clear of the walls and of the strip its duct runs in (play of
        /// 2026-12-26: a row tight by the wall, another in the duct); only where an arm is too narrow for both the duct and
        /// a fixture is none hung.
        /// </summary>
        [Test]
        public void ACorridorsFixturesHangClearOfItsWallsAndDuct()
        {
            int fixtures = 0, turned = 0, arms = 0, unlit = 0;
            foreach (var (kind, n) in new[] { (HouseKind.Hospital, 1), (HouseKind.Hospital, 2), (HouseKind.Hospital, 3), (HouseKind.Office, 1), (HouseKind.Business, 1), (HouseKind.DataCenter, 1), (HouseKind.Headquarters, 1) })
            {
                var l = TestHouses.OfKind(kind, n);
                if (kind == HouseKind.Hospital && n == 1)
                {
                    // (another peer builds the house for itself)
                    var twin = LevelGenerator.Generate(l.Seed, n);
                    for (int i = 0; i < l.Plan.Rooms.Count; i++)
                        CollectionAssert.AreEqual(LevelGeometry.LightSpots(l, l.Plan.Rooms[i]), LevelGeometry.LightSpots(twin, twin.Plan.Rooms[i]), "the same for every peer");
                }
                foreach (var r in l.Plan.Rooms)
                {
                    if (r.Type is not (RoomType.Corridor or RoomType.Hall) || !CeilingGrid.Hangs(l, r)) continue;
                    var lies = new List<bool>();
                    var spots = LevelGeometry.LightSpots(l, r, lies);
                    Assert.AreEqual(spots.Count, lies.Count);
                    var fixture = CeilingGrid.FixtureOf(r.Type, l.PlanKind, l.Seed, r.Id);
                    var ducts = new List<Rect>();
                    foreach (var cells in r.Rects)
                        if (UtilityPlan.DuctStrip(l, r, cells, out var line, out _)) ducts.Add(line);
                    for (int i = 0; i < spots.Count; i++)
                    {
                        fixtures++;
                        var half = CeilingGrid.HalfOf(fixture, lies[i]);
                        var foot = Rect.MinMaxRect(spots[i].x - half.x, spots[i].y - half.y, spots[i].x + half.x, spots[i].y + half.y);
                        foreach (var d in ducts) Assert.IsFalse(d.Overlaps(foot), $"{kind} {n}, room {r.Id}: the fixture at {spots[i]} hangs in the duct {d}");
                        foreach (var (cx, cz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
                        {
                            var corner = spots[i] + new Vector2(cx * half.x, cz * half.y);
                            Assert.AreSame(r, l.Plan.RoomAt(new Vector3(corner.x, LevelLayout.FloorY(r.Floor), corner.y)), $"{kind} {n}, room {r.Id} {r.Type}, {string.Join(" + ", r.Rects)} cells: the fixture at {spots[i]} (of {spots.Count}, along x {lies[i]}) reaches into a wall");
                        }
                        if (lies[i] != CeilingGrid.AlongX(r.Bounds)) turned++;
                    }
                    foreach (var cells in r.Rects)
                    {
                        float length = Mathf.Max(cells.width, cells.height) * HousePlan.Res;
                        if (length < 5f || Mathf.Min(cells.width, cells.height) * HousePlan.Res < 1.9f) continue;
                        arms++;
                        var rect = new Rect(cells.xMin * HousePlan.Res, cells.yMin * HousePlan.Res, cells.width * HousePlan.Res, cells.height * HousePlan.Res);
                        if (!spots.Any(p => rect.Contains(p))) unlit++;
                    }
                }
            }
            Assert.Greater(fixtures, 40);
            Assert.Greater(turned, 0, "an arm across the corridor's long side has its fixtures along itself");
            Assert.LessOrEqual(unlit, arms / 20, $"{unlit} of {arms} arms have no fixture");
        }

        [Test]
        public void RobotsCountAPanelNothingDraws()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/Troffer.prefab");
            Assert.NotNull(prefab, "the panel's prefab (build the assets)");
            var carried = Object.Instantiate(prefab);
            var own = Object.Instantiate(prefab);
            try
            {
                var lamp = carried.GetComponent<RoomLight>();
                lamp.Panel(true, 7.5f, 0.3f);
                lamp.Init(Color.white, 1f, false, 0f, 3, false, Color.white, 1f);
                var source = lamp.Lamp.GetComponent<LightSource>();
                Assert.IsTrue(lamp.IsPanel && lamp.Carried && lamp.CarriedNow);
                Assert.IsFalse(lamp.Lamp.enabled, "nothing draws it as a light");
                Assert.AreEqual(LightShadows.None, lamp.Lamp.shadows, "the light budget never takes it up");
                Assert.AreEqual(1f, source.Brightness, 1e-3f, "robots count it as it burns");
                Assert.IsTrue(source.Still);
                Assert.AreEqual(7.5f, source.StillRange, 1e-4f);
                Assert.AreEqual(lamp.Lamp.transform.position, source.StillAt);
                lamp.Init(Color.white, 0f, false, 0f, 3, false, Color.white, 1f);
                Assert.AreEqual(0f, source.Brightness, 1e-5f, "and not when it is out");
                // one with a light of its own: a lamp like any other
                var key = own.GetComponent<RoomLight>();
                key.Panel(false, 7.5f, 0.3f);
                key.Init(Color.white, 1f, false, 0f, 3, false, Color.white, 1f);
                Assert.IsTrue(key.IsPanel && !key.Carried && !key.CarriedNow);
                Assert.IsTrue(key.Lamp.enabled);
                Assert.AreNotEqual(LightShadows.None, key.Lamp.shadows);
                Assert.AreEqual(1f, key.Lamp.GetComponent<LightSource>().Brightness, 1e-3f);
                key.Lamp.cullingMask = 0; // (the light budget has put it out)
                Assert.IsTrue(key.CarriedNow, "the room's light carries it meanwhile");
                // a dead one (an abandoned house): nothing to count, nothing to draw
                var dead = Object.Instantiate(prefab);
                try
                {
                    var broken = dead.GetComponent<RoomLight>();
                    broken.Panel(true, 7.5f, 0f, 0.5f, true);
                    broken.Init(Color.white, 0f, false, 0f, 3, false, Color.white, 0f);
                    Assert.IsTrue(broken.Dead);
                    Assert.IsFalse(broken.Lamp.gameObject.activeSelf, "its light is put away");
                    Assert.AreEqual(0f, broken.Output.maxColorComponent, "a dead panel gives the room nothing");
                }
                finally { Object.DestroyImmediate(dead); }
            }
            finally
            {
                Object.DestroyImmediate(carried);
                Object.DestroyImmediate(own);
            }
        }

        [Test]
        public void APanelsLightComesThroughAnOpenPassageAndNotThroughAWall()
        {
            foreach (bool passage in new[] { false, true })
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
                var grid = new LightGrid(plan);
                var rooms = RoomRadiosity.Build(grid, 2);
                var lamp = new RoomRadiosity.Lamp { Position = new Vector3(3.25f, LevelMetrics.WallHeight - 0.3f, 2.25f), Color = Vector3.one, Range = 7.5f, Fixture = true, Pool = 1f };
                var local = new Vector3[rooms[1].ProbeCount * RoomRadiosity.Axes];
                bool any = rooms[1].Spill(grid, new[] { lamp }, local);
                Assert.AreEqual(passage, any, passage ? "through the passage" : "a wall lets nothing through");
                if (!passage) { Assert.IsTrue(local.All(v => v == Vector3.zero)); continue; }
                // straight across the passage (cells z 2..5): the floor beyond is lit from the lamp's side; round the corner it is not
                float Floor(int x, int z)
                {
                    int index = RoomRadiosity.ProbeIndex(grid, 0, 0, x, z);
                    for (int k = 0; k < rooms[1].ProbeCount; k++)
                        if (rooms[1].ProbeOf(k) == index) return local[k * RoomRadiosity.Axes + 2].x;
                    return -1f;
                }
                Assert.Greater(Floor(9, 4), 0.01f);
                Assert.AreEqual(0f, Floor(8, 0), 1e-6f, "behind the wall beside the passage");
            }
        }

        [Test]
        public void TheProbesCarryTheLightOfAPanelNothingDraws()
        {
            var plan = new HousePlan(1, 8, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 8; x++) plan.Set(0, x, z, CellKind.Room, 0);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            plan.DeriveWalls();
            var grid = new LightGrid(plan);
            var room = RoomRadiosity.Build(grid, 1)[0];
            var lamp = new RoomRadiosity.Lamp { Position = new Vector3(2.25f, LevelMetrics.WallHeight - 0.3f, 2.25f), Color = Vector3.one, Range = 7.5f, Fixture = true, Pool = 1f };
            var local = new Vector3[room.ProbeCount * RoomRadiosity.Axes];
            Assert.IsTrue(room.Direct(new[] { lamp }, local));
            Vector3 At(int layer, int x, int z, int axis)
            {
                int index = RoomRadiosity.ProbeIndex(grid, 0, layer, x, z);
                for (int k = 0; k < room.ProbeCount; k++)
                    if (room.ProbeOf(k) == index) return local[k * RoomRadiosity.Axes + axis];
                Assert.Fail($"no probe at {layer}, {x}, {z}");
                return default;
            }
            // right under the panel, near the floor: what the panel's own light would put on the floor there
            float under = At(0, 4, 4, 2).x;
            float height = lamp.Position.y - RoomRadiosity.Heights[0];
            var expected = RoomRadiosity.DirectAt(lamp, new Vector3(2.25f, RoomRadiosity.Heights[0], 2.25f), Vector3.up).x;
            Assert.AreEqual(LightMath.PoolGain(1f) * LightMath.Attenuation(height, lamp.Range), expected, 1e-3f);
            Assert.AreEqual(expected, under, expected * 0.05f, "a floor under the panel gets its light");
            Assert.AreEqual(0f, At(0, 4, 4, 3).x, 1e-5f, "nothing comes from below");
            // aside: less, and from the panel's side
            Assert.Less(At(0, 7, 4, 2).x, under * 0.7f);
            Assert.Greater(At(0, 7, 4, 1).x, 0f, "a wall facing the panel is lit");
            Assert.AreEqual(0f, At(0, 7, 4, 0).x, 1e-5f, "one facing away is not");
            // a flat panel sends nothing level with itself: the top of the wall is dark
            Assert.Less(At(2, 7, 4, 1).x, At(1, 7, 4, 1).x);
            // twice the light, twice the probes'
            var twice = new Vector3[local.Length];
            lamp.Color = new Vector3(2f, 2f, 2f);
            room.Direct(new[] { lamp }, twice);
            for (int i = 0; i < local.Length; i++) Assert.AreEqual(local[i].x * 2f, twice[i].x, 1e-4f);
            // out of the panel's reach: nothing at all
            lamp.Range = 0.5f;
            Assert.IsFalse(room.Direct(new[] { lamp }, twice));
        }
    }
}
