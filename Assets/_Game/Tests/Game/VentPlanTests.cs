using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The crawl ducts in the ceiling voids (VentPlan): a hidden way from the lobby to the exit room on every house, most
    /// rooms reached, the tunnels only where the void is (no stair hole, atrium, vault or storage room), a player fits and a
    /// robot does not.
    /// </summary>
    public class VentPlanTests
    {
        static IEnumerable<LevelLayout> Houses()
        {
            foreach (var l in TestHouses.Corpus(16)) yield return l;
        }

        [Test]
        public void APlayerFitsInADuctAndARobotDoesNot()
        {
            // a crouched player moves in a duct with room over the head (at 1.15 m the capsule and its skin filled the void: nobody got in)
            Assert.GreaterOrEqual(LevelMetrics.VoidHeight, Player.PlayerController.CrouchHeight + 0.3f, "a crouched player fits with room to spare");
            Assert.Less(LevelMetrics.VoidHeight, 1.6f, "no robot fits (its navmesh agent is 2 m tall)");
            Assert.LessOrEqual(LevelMetrics.FloorHeight / (2 * LevelMetrics.StepsPerFlight), 0.33f, "a stair step is walked up, under the player's 0.35 m");
            Assert.Greater(LevelMetrics.LandingEnd - 0.12f, 0.9f, "the landing is wide enough to turn on");
        }

        [Test]
        public void ACrouchedPlayerClimbsTheSlopeBetweenStoreys()
        {
            float run = PlanRiser.Run * VentPlan.Res, angle = Mathf.Atan2(LevelMetrics.FloorHeight, run) * Mathf.Rad2Deg;
            Assert.Less(angle, 45f - 3f, "the slope is walked (the controller's slope limit 45°)");
            // an upright capsule in a sloped duct: its lower sphere stands r / cos a over the floor at its middle, the upper
            // one's centre must keep r off the ceiling square to it (the ceiling VoidHeight straight above the floor)
            float r = Player.PlayerController.BodyRadius, h = Player.PlayerController.CrouchHeight, cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            float needs = h - 2f * r + 2f * r / cos;
            Assert.Greater(LevelMetrics.VoidHeight, needs + 0.1f, $"a crouched capsule fits up the {angle:0.#}° slope ({needs:0.00} m of {LevelMetrics.VoidHeight} m)");
        }

        [Test]
        public void TheStoreysDuctsJoinBySlopes()
        {
            int pairs = 0, planned = 0, joined = 0, crossed = 0, tops = 0;
            foreach (var l in Houses())
            {
                if (l.Floors < 2 || l.PlanKind == HouseKind.Apartments) continue;
                for (int f = 0; f + 1 < l.Floors; f++)
                {
                    pairs++;
                    if (l.Plan.Risers.Any(s => s.Floor == f)) planned++;
                    if (Enumerable.Range(0, l.Plan.Risers.Count).Any(i => l.Plan.Risers[i].Floor == f && VentPlan.Open(l, i))) joined++;
                }
                for (int i = 0; i < l.Plan.Risers.Count; i++)
                {
                    var s = l.Plan.Risers[i];
                    // its strip is sealed off the room above, and no other duct runs on its slope
                    for (int k = 0; k < PlanRiser.Run; k++)
                    {
                        var c = s.Slope(k);
                        for (int a = 0; a < 2; a++)
                            for (int b = 0; b < 2; b++)
                                Assert.AreEqual(CellKind.Pocket, l.Plan.KindAt(s.Floor + 1, c.x * 2 + a, c.y * 2 + b), $"seed {l.Seed}: the slope's strip is open on floor {s.Floor + 1}");
                        Assert.IsFalse(l.Vents[s.Floor].Cells.Contains(c) || l.Vents[s.Floor + 1].Cells.Contains(c), $"seed {l.Seed}: a duct on the slope");
                    }
                    if (VentPlan.Open(l, i))
                    {
                        Assert.IsTrue(l.Vents[s.Floor].Cells.Contains(s.Low) && l.Vents[s.Floor + 1].Cells.Contains(s.High), $"seed {l.Seed}: an open slope off the ducts");
                        var route = StorageBotRules.Slope(s);
                        for (int k = 1; k < route.Count; k++) Assert.Greater(route[k].y, route[k - 1].y, "the slope rises");
                    }
                }
                // from the arrival's grate to a grate of the top storey without leaving the ducts
                var top = l.Vents[l.Floors - 1];
                if (l.Vents[0].Grates.Count == 0 || top.Grates.Count == 0) continue;
                tops++;
                if (StorageBotRules.CrawlAcross(l, 0, l.Vents[0].Grates[0].Cell, l.Floors - 1, top.Grates[0].Cell) != null) crossed++;
            }
            TestContext.WriteLine($"{planned} of {pairs} storey pairs planned a slope, {joined} joined, {crossed} of {tops} houses crossed from the arrival to the top");
            Assert.Greater(pairs, 0);
            Assert.GreaterOrEqual(joined, pairs * 0.85f, $"{joined} of {pairs} storey pairs have a slope between their ducts ({planned} planned one)");
            Assert.GreaterOrEqual(crossed, tops * 0.75f, $"{crossed} of {tops} houses lead through the ducts from the arrival to the top storey");
        }

        [Test]
        public void TheDuctsLeadFromTheLobbyToTheExitRoom()
        {
            foreach (var l in Houses())
            {
                Assert.AreEqual(l.Floors, l.Vents.Count);
                var net = l.Vents[0];
                int exit = l.Plan.RoomAt(l.ExitHatchPosition + Vector3.up * 0.3f).Id;
                // the lobby, or (an atrium lobby has no ceiling of its own) the room with a grate nearest it
                var lobby = l.Lobby;
                var from = net.Grates.Where(g => g.Room == l.LobbyRoom).ToList();
                if (from.Count == 0 && (lobby.Levels > 1 || lobby.Floor != 0)) // (or over a basement: the arrival is down there)
                    from = net.Grates.OrderBy(g => (l.Plan.Rooms[g.Room].Center - lobby.Center).sqrMagnitude).Take(1).ToList();
                var to = net.Grates.Where(g => g.Room == exit).ToList();
                Assert.AreEqual(1, from.Count, $"seed {l.Seed}: no grate in the lobby");
                Assert.AreEqual(1, to.Count, $"seed {l.Seed}: no grate in the exit room");
                Assert.IsNotNull(VentPlan.Path(net, from[0].Cell, to[0].Cell), $"seed {l.Seed}: no duct from the lobby to the exit room");
            }
        }

        [Test]
        public void MostRoomsHaveAGrateAndEveryGrateIsOnTheNetwork()
        {
            int rooms = 0, grated = 0;
            foreach (var l in Houses())
                foreach (var net in l.Vents)
                {
                    rooms += l.Plan.Rooms.Count(r => r.Floor == net.Floor && r.Levels == 1 && r.Area >= 12f && r.Type != RoomType.Corridor
                        && r.Id != l.VaultRoom && r.Id != l.StorageRoom);
                    grated += net.Grates.Count(g => l.Plan.Rooms[g.Room].Type != RoomType.Corridor && l.Plan.Rooms[g.Room].Area >= 12f);
                    if (net.Grates.Count == 0) continue;
                    var first = net.Grates[0].Cell;
                    foreach (var g in net.Grates)
                    {
                        Assert.IsNotNull(VentPlan.Path(net, first, g.Cell), $"seed {l.Seed} floor {net.Floor}: a grate off the network");
                        Assert.AreEqual(g.Room, l.Plan.RoomAt(new Vector3(g.Position.x, LevelLayout.FloorY(net.Floor) + 0.3f, g.Position.z))?.Id, "the grate over its room");
                    }
                }
            Assert.Greater(grated, rooms * 0.6f, $"{grated} of {rooms} rooms have a grate");
        }

        [Test]
        public void ACrawlingPlayerGoesPastAnOpenGrate()
        {
            // (user, 2026-12-14: a duct as wide as its grate dropped everyone through it; 2026-12-15: two cells was too wide,
            // about 1.2) — a duct is a metre and a half across (its cell and a half-metre strip), a grate has the half-metre
            // ring round it: with the grate's own four plan cells taken out, the tunnels on its sides still meet
            int grates = 0, past = 0, wide = 0, cells = 0, hollow = 0;
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            foreach (var l in Houses())
                foreach (var net in l.Vents)
                {
                    hollow += net.Hollow.Count;
                    foreach (var c in net.Cells)
                    {
                        cells++;
                        // a strip of the hollow beside it, along x or along z
                        bool alongX = net.Hollow.Contains(new Vector2Int(c.x * 2, c.y * 2 + 2)) && net.Hollow.Contains(new Vector2Int(c.x * 2 + 1, c.y * 2 + 2));
                        bool alongZ = net.Hollow.Contains(new Vector2Int(c.x * 2 + 2, c.y * 2)) && net.Hollow.Contains(new Vector2Int(c.x * 2 + 2, c.y * 2 + 1));
                        if (alongX || alongZ) wide++;
                    }
                    foreach (var g in net.Grates)
                    {
                        var round = dirs.Select(d => g.Cell + d).Where(net.Cells.Contains).ToList();
                        if (round.Count < 2) continue;
                        grates++;
                        bool Grate(Vector2Int p) => p.x / 2 == g.Cell.x && p.y / 2 == g.Cell.y;
                        bool Near(Vector2Int p) => p.x >= g.Cell.x * 2 - 2 && p.x <= g.Cell.x * 2 + 3 && p.y >= g.Cell.y * 2 - 2 && p.y <= g.Cell.y * 2 + 3;
                        var start = new Vector2Int(round[0].x * 2, round[0].y * 2);
                        var seen = new HashSet<Vector2Int> { start };
                        var queue = new Queue<Vector2Int>(seen);
                        while (queue.Count > 0)
                        {
                            var c = queue.Dequeue();
                            foreach (var d in dirs)
                            {
                                var n = c + d;
                                if (Grate(n) || !Near(n) || !net.Hollow.Contains(n) || !seen.Add(n)) continue;
                                queue.Enqueue(n);
                            }
                        }
                        if (round.All(r => seen.Contains(new Vector2Int(r.x * 2, r.y * 2)))) past++;
                    }
                }
            Assert.Greater(grates, 50, "grates with duct round them");
            Assert.GreaterOrEqual(past, grates * 0.95f, $"{past} of {grates} grates have a way round them in the half-metre ring about them");
            Assert.Greater(wide, cells * 0.9f, $"the ducts are wider than a grate: {wide} of {cells} cells have a strip beside them");
            Assert.Less(hollow, cells * 4 * 1.9f, $"and no wider than about a metre and a half: {hollow} plan cells of hollow for {cells} duct cells");
        }

        [Test]
        public void TheDuctsRunOnlyWhereThereIsAVoid()
        {
            foreach (var l in Houses())
                foreach (var net in l.Vents)
                {
                    foreach (var p in net.Hollow)
                        Assert.IsTrue(VentPlan.Hollowable(l, net.Floor, p.x, p.y), $"seed {l.Seed} floor {net.Floor}: a hollow at plan cell {p}");
                    foreach (var c in net.Cells)
                    {
                        Assert.IsTrue(VentPlan.Allowed(l, net.Floor, c), $"seed {l.Seed} floor {net.Floor}: a duct at {c}");
                        foreach (var s in l.Stairs)
                            if (s.Floor == net.Floor)
                                Assert.IsFalse(StairHoles.StairArea(s, 0f).Overlaps(new Rect(c.x * VentPlan.Res, c.y * VentPlan.Res, VentPlan.Res, VentPlan.Res)), $"seed {l.Seed}: a duct through a stair hole");
                    }
                }
        }

        [Test]
        public void TheCeilingFinishGoesRoundTheGrates()
        {
            var pieces = DecorGeometry.CutHoles(Vector2.zero, new Vector2(4f, 4f), new List<Rect> { new Rect(1f, 1f, 1f, 1f) });
            float area = pieces.Sum(p => (p.max.x - p.min.x) * (p.max.y - p.min.y));
            Assert.AreEqual(15f, area, 1e-4f);
            foreach (var (a, b) in pieces) Assert.IsFalse(new Rect(a, b - a).Overlaps(new Rect(1.001f, 1.001f, 0.998f, 0.998f)), "a piece over the hole");
            Assert.AreEqual(1, DecorGeometry.CutHoles(Vector2.zero, Vector2.one, new List<Rect> { new Rect(5f, 5f, 1f, 1f) }).Count, "a hole elsewhere leaves it whole");
        }

        [Test]
        public void NoGrateCutsIntoACeilingLamp()
        {
            foreach (var l in Houses())
                foreach (var net in l.Vents)
                    foreach (var g in net.Grates)
                    {
                        var room = l.Plan.Rooms[g.Room];
                        Assert.IsFalse(VentPlan.ClashesLamp(g.Cell, LevelGeometry.LightSpots(l, room), VentPlan.LampHalfOf(l, room)), $"seed {l.Seed}: the grate in {room.Type} on floor {net.Floor} touches a lamp");
                    }
        }

        [Test]
        public void NothingHidesAGrate()
        {
            // a ceiling of its own goes round the grates (as the style's does), so does the corridors' duct
            var ceiling = new Material(Shader.Find("Hidden/InternalErrorShader"));
            var g = new StyleGeometry
            {
                RoomLooks = new[] { RoomType.Office, RoomType.Corridor, RoomType.Meeting, RoomType.Restroom, RoomType.Kitchen }
                    .Select(t => new RoomLook { Room = t, Ceiling = ceiling, CeilingTile = 1f }).ToArray(),
            };
            try
            {
                foreach (var l in Houses().Take(6))
                {
                    var shell = new LevelShell();
                    var holes = new List<(Rect hole, float y)>();
                    foreach (var net in l.Vents)
                        foreach (var grate in net.Grates)
                        {
                            var h = new Rect(grate.Cell.x * VentPlan.Res, grate.Cell.y * VentPlan.Res, VentPlan.Res, VentPlan.Res);
                            shell.CeilingHoles.Add(new CeilingHole { Floor = net.Floor, Area = h });
                            holes.Add((new Rect(h.x + 0.02f, h.y + 0.02f, h.width - 0.04f, h.height - 0.04f), grate.Position.y));
                        }
                    foreach (var piece in ArchitecturePlanner.Plan(shell, l, g))
                    {
                        if (piece.Kind != DecorKind.CeilingFinish) continue;
                        var r = new Rect(piece.Position.x - piece.Scale.x / 2f, piece.Position.z - piece.Scale.y / 2f, piece.Scale.x, piece.Scale.y);
                        foreach (var (h, y) in holes)
                            Assert.IsFalse(Mathf.Abs(piece.Position.y - y) < 0.1f && r.Overlaps(h), $"seed {l.Seed}: a ceiling over the grate at {h.center}");
                    }
                    foreach (var part in UtilityPlan.Make(l, shell))
                    {
                        if (part.Slot != UtilitySlot.Duct) continue;
                        var r = new Rect(part.Center.x - part.Size.x / 2f, part.Center.z - part.Size.z / 2f, part.Size.x, part.Size.z);
                        foreach (var (h, y) in holes)
                            Assert.IsFalse(Mathf.Abs(part.Center.y - y) < 0.5f && r.Overlaps(h), $"seed {l.Seed}: a duct under the grate at {h.center}");
                    }
                }
            }
            finally { Object.DestroyImmediate(ceiling); }
        }

        [Test]
        public void SomeGratesHaveAWayUpButNeverTheFirstRoom()
        {
            int climbs = 0, grates = 0;
            var kinds = new System.Collections.Generic.HashSet<PropKind>();
            foreach (var l in Houses())
            {
                Assert.AreEqual(-1, l.Vents[0].Grates[0].ClimbDir, $"seed {l.Seed}: a way up in the team's first room");
                foreach (var net in l.Vents)
                    foreach (var g in net.Grates)
                    {
                        // (a hospital's patient and treatment rooms give their walls to the beds and machines first: ClimbPlacer.Climb)
                        if (g.Room >= 0 && l.Plan.Rooms[g.Room].Type is RoomType.Ward or RoomType.Operating or RoomType.Imaging or RoomType.NurseStation or RoomType.Morgue or RoomType.Pharmacy or RoomType.IntensiveCare or RoomType.Archive) continue;
                        grates++;
                        if (g.ClimbDir < 0) continue;
                        climbs++;
                        Assert.AreNotEqual(l.LobbyRoom, g.Room, "never in the lobby");
                        // the room's own furniture: the top right under the grate, the step beside it
                        var under = new Vector3(g.Position.x, LevelLayout.FloorY(net.Floor), g.Position.z);
                        var type = l.Plan.Rooms[g.Room].Type;
                        Assert.IsTrue(ClimbRules.HasClimb(l, type, under, VentPlan.ClimbSide(g.ClimbDir)), $"seed {l.Seed}: half a way up in a {type}");
                        kinds.Add(ClimbRules.ClimbOf(type).Top);
                        // (crates only where crates are kept: a plant room — the apartment block's basement has several)
                        if (ClimbRules.ClimbOf(type).Top == PropKind.CrateStack) Assert.AreEqual(RoomType.Utility, type, "crates only where crates are kept");
                    }
            }
            // (corridors, halls, the lobby, the exit and the robots' rooms never have one; a busy room may have no place for it)
            // (the whole-room walk check keeps a busy room's way up out more often than it used to; grates clear of the lamps and
            // the smaller hospitals leave fewer rooms with a place for one: a thirtieth at least)
            Assert.That(climbs, Is.InRange(grates / 30, grates * 3 / 4), $"{climbs} of {grates} grates have a way up");
            Assert.GreaterOrEqual(kinds.Count, 3, "not the same pile everywhere: " + string.Join(", ", kinds));
        }

        /// <summary>The highest solid top of a piece at a point of its own floor plan (0: nothing there).</summary>
        static float TopAt(GameObject go, float x, float z)
        {
            float top = 0f;
            foreach (var c in go.GetComponentsInChildren<Collider>())
                if (!c.isTrigger && c.Raycast(new Ray(go.transform.position + new Vector3(x, 4f, z), Vector3.down), out var hit, 5f)) top = Mathf.Max(top, hit.point.y - go.transform.position.y);
            return top;
        }

        [Test]
        public void EveryRoomsWayUpCanBeClimbed()
        {
            var art = TestAssets.LevelArt;
            const float jump = 1.05f;
            foreach (RoomType type in System.Enum.GetValues(typeof(RoomType)))
            {
                var set = ClimbRules.ClimbOf(type);
                float Height(PropKind kind, float at)
                {
                    var prefab = art.Prop(kind);
                    Assert.IsNotNull(prefab, $"{type}: no {kind}");
                    var go = Object.Instantiate(prefab, new Vector3(700f, 0f, 700f), Quaternion.identity);
                    try
                    {
                        Physics.SyncTransforms();
                        // most of what is under the feet (a bench's slats have gaps between them)
                        var tops = new System.Collections.Generic.List<float>();
                        for (float x = -0.2f; x <= 0.21f; x += 0.08f)
                            for (float z = -0.14f; z <= 0.15f; z += 0.07f) tops.Add(TopAt(go, at + x, z));
                        tops.Sort();
                        return tops[tops.Count / 2];
                    }
                    finally { Object.DestroyImmediate(go); }
                }
                // (a desk's middle holds its screen: beside it)
                float step = Height(set.Step, set.Step is PropKind.Desk or PropKind.DoctorDesk or PropKind.WorkTable or PropKind.ReadingTable ? 0.55f : 0f);
                if (set.Top == PropKind.CrateStack) continue; // as it always was
                float top = Height(set.Top, 0.1f);
                Assert.That(step, Is.InRange(0.4f, 1.0f), $"{type}: from the floor onto the {set.Step}");
                Assert.LessOrEqual(top - step, jump - 0.05f, $"{type}: from the {set.Step} onto the {set.Top}");
                // under the room's ceiling (user, 2026-12-14: nobody got up): a standing jump from the floor lands on the step
                // and the player stands there; from the step the jump is tucked (PlayerMotor.TuckHeadroom), crouched over the top
                float ceiling = LevelMetrics.WallHeight, stand = Player.PlayerController.StandHeight, crouch = Player.PlayerController.CrouchHeight;
                Assert.LessOrEqual(step, ceiling - stand - 0.02f, $"{type}: standing on the {set.Step} ({step:0.00} m) under the ceiling");
                Assert.Less(ceiling - stand - step, Player.PlayerMotor.TuckHeadroom, $"{type}: the jump from the {set.Step} is tucked");
                Assert.LessOrEqual(top, Mathf.Min(step + jump, ceiling - crouch) - 0.03f, $"{type}: a tucked jump from the {set.Step} clears the {set.Top} ({top:0.00} m)");
                Assert.IsTrue(VentGrate.IntoDuct(new Vector3(0f, top + jump, 0f), new Vector3(0f, LevelMetrics.WallHeight, 0f), true, true), $"{type}: from the {set.Top} ({top:0.00} m) into the duct");
                Assert.Less(top + 1.1f, LevelMetrics.WallHeight, $"{type}: crouched on the {set.Top}, under the ceiling");
                // the pieces stand side by side: touching, not in one another, the top under the grate
                foreach (bool flip in new[] { false, true })
                {
                    var pieces = ClimbRules.ClimbPieces(type, Vector3.zero, Vector3.right, flip);
                    for (int i = 0; i < pieces.Count; i++)
                        for (int j = 0; j < i; j++)
                        {
                            var a = PropFootprints.FootAt(pieces[i].kind, pieces[i].pos, pieces[i].yaw);
                            var b = PropFootprints.FootAt(pieces[j].kind, pieces[j].pos, pieces[j].yaw);
                            a = new Rect(a.x + 0.005f, a.y + 0.005f, a.width - 0.01f, a.height - 0.01f);
                            Assert.IsFalse(a.Overlaps(b), $"{type}: {pieces[i].kind} in {pieces[j].kind}");
                        }
                    Assert.Less(Mathf.Abs(pieces[pieces.Count - 1].pos.x), 1.6f, $"{type}: the step within reach");
                }
            }
        }

        [Test]
        public void ACrouchedJumpFromTheCratesGetsIntoTheDuct()
        {
            var grate = new Vector3(0f, LevelMetrics.WallHeight, 0f);
            float crates = 1.3f, jump = 1.05f; // (the lowest top: a filing cabinet)
            Assert.IsTrue(VentGrate.IntoDuct(new Vector3(0.1f, crates + jump, 0f), grate, true, true), "the top of the jump from the crates");
            Assert.IsFalse(VentGrate.IntoDuct(new Vector3(0.1f, crates + jump, 0f), grate, false, true), "standing: the head bumps");
            Assert.IsFalse(VentGrate.IntoDuct(new Vector3(0.1f, 0.92f + jump, 0f), grate, true, true), "from the step: too low");
            Assert.IsFalse(VentGrate.IntoDuct(new Vector3(0.8f, crates + jump, 0f), grate, true, true), "beside the hole");
            Assert.IsFalse(VentGrate.IntoDuct(new Vector3(0f, crates + jump, 0f), grate, true, false), "falling back down");
        }
    }
}
