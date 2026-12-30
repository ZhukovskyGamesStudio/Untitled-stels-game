using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The architecture a visual style adds to the house: where it goes and what it never covers.</summary>
    public class ArchitectureTests
    {
        static LevelShell s_Shell;
        static LevelLayout s_Layout;

        [OneTimeTearDown]
        public void TearDown()
        {
            ActiveLevel.Clear();
            s_Shell = null;
        }

        /// <summary>One shared house built once for the fixture (the planner only reads its shell).</summary>
        static LevelShell Shell(out LevelLayout layout)
        {
            if (s_Shell == null || ActiveLevel.Layout != s_Layout)
            {
                s_Layout = TestHouses.Get(99991, 4);
                ActiveLevel.Load(s_Layout, TestAssets.LevelArt);
                s_Shell = ActiveLevel.Shell;
            }
            layout = s_Layout;
            return s_Shell;
        }

        static StyleGeometry Everything(CeilingKind ceiling) => new()
        {
            Baseboard = true, Crown = true, RailHeight = 0.9f, Pipes = true, StripSpacing = 2f, Doors = DoorTrim.Arch, Ceiling = ceiling,
            Floor = new Material(Shader.Find("Universal Render Pipeline/Lit")), Wall = new Material(Shader.Find("Universal Render Pipeline/Lit")),
        };

        [Test]
        public void ThresholdsLieWhereTwoFloorsMeetInADoorway()
        {
            var shell = Shell(out var layout);
            Material Lit() => new(Shader.Find("Universal Render Pipeline/Lit"));
            var g = new StyleGeometry { Floor = Lit() };
            // (a doorway between two danger zones gets its strip whatever the floors: Docs/HouseZones.md)
            bool ZoneEdge(DecorPiece s)
            {
                var o = shell.Openings.OrderBy(x => (x.Center - s.Position).sqrMagnitude).First();
                var n = new Vector3(-o.Along.z, 0f, o.Along.x);
                var a = layout.Plan.RoomAt(o.Center + n * 0.6f + Vector3.up * 0.5f);
                var b = layout.Plan.RoomAt(o.Center - n * 0.6f + Vector3.up * 0.5f);
                return a != null && b != null && FloorDecor.ZoneEdge(layout, a.Id, b.Id);
            }
            Assert.IsFalse(ArchitecturePlanner.Plan(shell, layout, g).Any(p => p.Threshold && !ZoneEdge(p)), "one floor everywhere: no thresholds but between zones");
            var type = layout.Rooms.First(r => r.Type is not (RoomType.Corridor or RoomType.Hall or RoomType.Lobby)).Type;
            g.RoomFloors = new[] { new RoomFloor { Room = type, Material = Lit(), Tile = 1f } };
            var strips = ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Threshold && !ZoneEdge(p)).ToList();
            Assert.IsNotEmpty(strips, $"the {type} rooms' doorways get thresholds");
            foreach (var s in strips)
            {
                var o = shell.Openings.OrderBy(x => (x.Center - s.Position).sqrMagnitude).First();
                Assert.Less(Vector3.Distance(o.Center + Vector3.up * FloorDecor.ThresholdLift, s.Position), 0.01f, "in a doorway");
                Assert.AreEqual(o.Width, s.Scale.y, 1e-4f, "as wide as the opening");
                var n = new Vector3(-o.Along.z, 0f, o.Along.x);
                var a = layout.Plan.RoomAt(o.Center + n * 0.6f + Vector3.up * 0.5f);
                var b = layout.Plan.RoomAt(o.Center - n * 0.6f + Vector3.up * 0.5f);
                Assert.IsTrue((a.Type == type) != (b.Type == type), "between the room with its own floor and another");
            }
        }

        /// <summary>
        /// 2026-12-04 play: a short bent piece of a library wall stood bare cream between panelled ones — probing the plan in
        /// front of it found the pocket behind the bend, not the room. Every wall face knows the room it looks into, and it is
        /// the room in front of it wherever a probe finds one.
        /// </summary>
        [Test]
        public void EveryWallFaceKnowsTheRoomItLooksInto()
        {
            var shell = Shell(out var layout);
            int probed = 0;
            bool OverVoid(WallFace f)
            {
                var mid = f.At(f.Length / 2f);
                for (float d = 0.25f; d <= 0.8f; d += 0.25f)
                {
                    var c = HousePlan.CellOf(new Vector2(mid.x + f.Normal.x * d, mid.z + f.Normal.z * d));
                    if (layout.Plan.KindAt(f.Floor, c.x, c.y) == CellKind.Void) return true;
                }
                return false;
            }
            foreach (var f in shell.Walls)
            {
                if (OverVoid(f)) { Assert.Less(f.Room, 0, "over an atrium's void a face has no room on its storey"); continue; }
                Assert.GreaterOrEqual(f.Room, 0, $"a face at {f.At(f.Length / 2f)} (floor {f.Floor}, facing {f.Normal}) knows no room");
                var front = layout.Plan.RoomAt(f.At(f.Length / 2f) + f.Normal * 0.4f + Vector3.up * 0.5f);
                if (front == null) continue;
                probed++;
                Assert.AreEqual(front.Id, f.Room, $"the face at {f.At(f.Length / 2f)} looks into room {front.Id}");
            }
            Assert.Greater(probed, shell.Walls.Count / 2);
            foreach (var p in shell.Posts)
            {
                var front = layout.Plan.RoomAt(p.At(p.Length / 2f) + p.Normal * 0.3f + Vector3.up * 0.5f);
                if (front != null) Assert.AreEqual(front.Id, p.Room, $"the post face at {p.At(0f)} looks into room {front.Id}");
            }
        }

        [Test]
        public void OuterWallsRunUpToTheNextFloor()
        {
            var shell = Shell(out _);
            // the slab's edge between the floors stays behind the facade: no dark band outside, one plane
            var tall = shell.Walls.Where(f => f.Exterior && f.Y0 < 0.01f && f.Y1 > 2.5f).ToList();
            Assert.IsNotEmpty(tall);
            Assert.IsTrue(tall.All(f => f.Y1 >= LevelMetrics.FloorHeight - 0.01f), "an outer wall stops under the slab");
        }

        [Test]
        public void ARoomTypeGetsItsOwnTilesPaintAndCeiling()
        {
            var shell = Shell(out var layout);
            Material Lit() => new(Shader.Find("Universal Render Pipeline/Lit"));
            var type = layout.Rooms.First(r => r.Type is not (RoomType.Corridor or RoomType.Hall or RoomType.Lobby) && r.Levels == 1).Type;
            var g = Everything(CeilingKind.Trays);
            g.WainscotHeight = 1f;
            g.RoomLooks = new[] { new RoomLook { Room = type, Wall = Lit(), WallTile = 2f, Lower = Lit(), LowerTile = 1f, LowerHeight = 1.6f, Plain = true, Ceiling = Lit(), CeilingTile = 1.2f } };
            var plan = ArchitecturePlanner.Plan(shell, layout, g);
            PlanRoom At(Vector3 p) => layout.Plan.RoomAt(p);
            // probed just over the piece's bottom edge (a piece's middle near the ceiling reads as the floor above)
            bool Ours(DecorPiece p, Vector3 into) => At(p.Position + into * 0.3f + Vector3.up * (0.1f - (p.IsQuad ? p.Scale.y / 2f : 0f)))?.Type == type;
            var finishes = plan.Where(p => p.Kind == DecorKind.WallFinish && Ours(p, -(p.Rotation * Vector3.forward))).ToList();
            var lower = finishes.Where(p => p.Variant == 2).ToList();
            var upper = finishes.Where(p => p.Variant == 1).ToList();
            Assert.IsNotEmpty(lower, "tiles at the bottom");
            Assert.IsNotEmpty(upper, "the room's paint above");
            // (the reveals inside the doorways keep the style's wall: they belong to the opening, both rooms see them)
            bool InOpening(DecorPiece p) => shell.Openings.Any(o => Mathf.Abs(o.Center.y - LevelLayout.FloorY(LevelLayout.FloorOf(p.Position.y - p.Scale.y / 2f + 0.1f))) < 0.5f
                && Vector2.Distance(new Vector2(o.Center.x, o.Center.z), new Vector2(p.Position.x, p.Position.z)) < o.Width / 2f + 0.3f);
            var left = finishes.Where(p => p.Variant == 0 && !InOpening(p)).ToList();
            Assert.IsEmpty(left, $"no style wallpaper left in the room: {string.Join(", ", left.Take(3).Select(p => p.Position))}");
            Assert.IsTrue(lower.All(p => p.Position.y + p.Scale.y / 2f - LevelLayout.FloorY(LevelLayout.FloorOf(p.Position.y - p.Scale.y / 2f + 0.1f)) <= 1.6f + 1e-3f), "tiles up to their height");
            Assert.IsFalse(plan.Any(p => p.Kind == DecorKind.Wainscot && Ours(p, p.Rotation * Vector3.forward)), "plain walls: no panels");
            Assert.IsTrue(plan.Any(p => p.Kind == DecorKind.CeilingFinish && p.Variant == 1), "a ceiling of its own");
            // its doorways: each half of a reveal (across the wall) in the finish of the room on its side, the arch's spandrels too
            const float halfWall = LevelMetrics.WallThickness / 2f;
            var reveals = plan.Where(p => p.Kind == DecorKind.WallFinish && Mathf.Abs(p.Scale.x - halfWall) < 1e-3f).ToList();
            Assert.IsTrue(reveals.Any(p => p.Variant is 1 or 2), "the room's half of its doorways' reveals");
            Assert.IsTrue(reveals.Any(p => p.Variant == 0), "the neighbours' halves keep theirs");
            Assert.IsTrue(plan.Any(p => p.Kind == DecorKind.Arch && p.Variant == 1), "arches on the room's side in its paint");
            Assert.IsFalse(plan.Any(p => p.Kind is DecorKind.Tray or DecorKind.TrayHanger && At(p.Position - Vector3.up * 0.5f)?.Type == type), "no trays under it");
        }

        [Test]
        public void ARoomsOwnCeilingCoversAllOfIt()
        {
            // its narrow parts and the triangles behind angled walls too: the style's plaster showed there (dark patches)
            Material Lit() => new(Shader.Find("Universal Render Pipeline/Lit"));
            foreach (var l in new[] { TestHouses.Get(99991, 4), TestHouses.Get(7, 3), TestHouses.Get(42, 5) })
            {
                var g = new StyleGeometry { CeilingFinish = Lit(), RoomLooks = l.Rooms.Select(r => r.Type).Distinct().Select(t => new RoomLook { Room = t, Ceiling = Lit(), CeilingTile = 1f }).ToArray() };
                var shell = new LevelShell();
                var own = ArchitecturePlanner.Plan(shell, l, g).Where(p => p.Kind == DecorKind.CeilingFinish && p.Variant > 0).ToList();
                foreach (var room in l.Rooms.Where(r => r.Levels == 1))
                {
                    float y = LevelLayout.FloorY(room.Floor) + LevelMetrics.WallHeight;
                    var pieces = own.Where(p => Mathf.Abs(p.Position.y - y) < 0.1f)
                        .Select(p => new Rect(p.Position.x - p.Scale.x / 2f, p.Position.z - p.Scale.y / 2f, p.Scale.x, p.Scale.y)).ToList();
                    for (int x = 0; x < l.Plan.NX; x++)
                        for (int z = 0; z < l.Plan.NZ; z++)
                        {
                            if (l.Plan.IdAt(room.Floor, x, z) != room.Id || l.Plan.KindAt(room.Floor, x, z) is not (CellKind.Room or CellKind.Pocket)) continue;
                            var c = HousePlan.CellCenter(x, z);
                            if (l.Stairs.Any(s => s.Floor == room.Floor && StairHoles.HoleOf(s).Contains(c))) continue;
                            Assert.AreEqual(1, pieces.Count(p => p.Contains(c)), $"seed {l.Seed}: {room.Type} {room.Id} at {c} on floor {room.Floor}");
                        }
                }
            }
        }

        [Test]
        public void AGratesHoleIsInItsOwnFloorsCeilingOnly()
        {
            var shell = Shell(out var layout);
            Assert.IsNotEmpty(shell.CeilingHoles);
            // (or a slope between storeys coming up through it: the ceiling finish there closed its top, user 2026-12-15)
            bool Slope(CeilingHole h) => Enumerable.Range(0, layout.Plan.Risers.Count).Any(i => VentPlan.Open(layout, i) && layout.Plan.Risers[i].Floor + 1 == h.Floor
                && Enumerable.Range(0, PlanRiser.Run).Any(k => h.Area.Contains(VentPlan.CellCenterXZ(layout.Plan.Risers[i].Slope(k)))));
            foreach (var h in shell.CeilingHoles)
                Assert.IsTrue(Slope(h) || layout.Vents.Any(n => n.Floor == h.Floor && n.Grates.Any(x => h.Area.Contains(new Vector2(x.Position.x, x.Position.z)))), $"a hole without a grate on floor {h.Floor} at {h.Area.center}");
            // and every open slope's cells have their hole in the ceiling of the storey it rises through
            for (int i = 0; i < layout.Plan.Risers.Count; i++)
            {
                if (!VentPlan.Open(layout, i)) continue;
                var s = layout.Plan.Risers[i];
                for (int k = 0; k < PlanRiser.Run; k++)
                    Assert.IsTrue(shell.HolesOver(s.Floor + 1).Any(a => a.Contains(VentPlan.CellCenterXZ(s.Slope(k)))), $"the slope {i}'s cell {s.Slope(k)} is under a ceiling on floor {s.Floor + 1}");
            }
        }

        [Test]
        public void NoPostStandsBareInARoom()
        {
            var shell = Shell(out var layout);
            Assert.IsNotEmpty(shell.Posts);
            var g = Everything(CeilingKind.None);
            var finishes = ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind == DecorKind.WallFinish).ToList();
            int dressed = 0;
            foreach (var post in shell.Posts)
            {
                var probe = post.At(post.Length / 2f) + post.Normal * 0.3f + Vector3.up * 0.5f;
                if (layout.Plan.RoomAt(probe) == null) continue;
                for (float u = 0.03f; u < post.Length; u += 0.06f)
                {
                    var at = post.At(u) + Vector3.up * 1.3f;
                    bool covered = finishes.Any(p => Vector3.Dot(p.Rotation * Vector3.forward, -post.Normal) > 0.999f
                        && Mathf.Abs(Vector3.Dot(p.Position - at, post.Normal)) < 0.02f
                        && Mathf.Abs(Vector3.Dot(p.Position - at, p.Rotation * Vector3.right)) <= p.Scale.x / 2f + 0.03f
                        && Mathf.Abs(p.Position.y - at.y) <= p.Scale.y / 2f);
                    Assert.IsTrue(covered, $"a bare post at {at}, facing {post.Normal}");
                }
                dressed++;
            }
            Assert.Greater(dressed, 20);
        }

        [Test]
        public void PipesTurnUpBeforeWhatIsMountedOverADoor()
        {
            var shell = new LevelShell();
            var a = new Vector3(0f, 0f, 0f);
            var b = new Vector3(6f, 0f, 0f);
            foreach (var n in new[] { Vector3.forward, Vector3.back })
                shell.Walls.Add(new WallFace { A = a, B = b, Y0 = 0f, Y1 = LevelMetrics.WallHeight, Normal = n });
            var g = new StyleGeometry { Pipes = true };
            int Bends(System.Collections.Generic.List<DecorPiece> p) => p.Count(x => x.Kind == DecorKind.PipeBend);
            Assert.AreEqual(0, Bends(ArchitecturePlanner.Plan(shell, null, g)), "nothing over the door: straight on");
            var sign = DoorPlacer.StorageSign;
            sign.Center += new Vector3(3f, 0f, 0f);
            sign.Along = Vector3.left;
            shell.Signs.Add(sign);
            var plan = ArchitecturePlanner.Plan(shell, null, g);
            Assert.AreEqual(4, Bends(plan), "two ends on each face");
            foreach (var p in plan)
            {
                float half = p.Kind == DecorKind.Pipes ? p.Scale.x / 2f : 0.15f;
                Assert.IsTrue(p.Position.x + half <= 3f - sign.HalfWidth || p.Position.x - half >= 3f + sign.HalfWidth, $"a {p.Kind} over the sign at {p.Position}");
                if (p.Kind != DecorKind.PipeBend) continue;
                // the bend's pipe comes from the far side of the sign: its own −X, mirrored or not, points away from it
                var from = p.Rotation * new Vector3(-p.Scale.x, 0f, 0f);
                Assert.Greater(Vector3.Dot(from, new Vector3(p.Position.x - 3f, 0f, 0f)), 0f, "the bend ends its run");
            }
        }

        [Test]
        public void PostersAndStainsHangOnWallsOnly()
        {
            Material Lit() => new(Shader.Find("Universal Render Pipeline/Lit"));
            var art = TestAssets.LevelArt;
            var g = new StyleGeometry { WallDecay = new[] { Lit() }, Posters = new[] { Lit() }, DecayDensity = 0.2f, PosterChance = 1f };
            int windows = 0;
            foreach (var (seed, house) in new[] { (99991, 4), (7, 3), (42, 5) })
            {
                var l = TestHouses.Get(seed, house);
                ActiveLevel.Load(l, art);
                var shell = ActiveLevel.Shell;
                s_Shell = null; // (this fixture's shared house is gone)
                windows += shell.Openings.Count(o => o.Vent);
                var hung = ArchitecturePlanner.Plan(shell, l, g).Where(p => p.Kind is DecorKind.Poster or DecorKind.WallDecal).ToList();
                Assert.IsNotEmpty(hung);
                foreach (var p in hung)
                    foreach (var o in shell.Openings)
                    {
                        var d = p.Position - o.Center;
                        if (d.y < 0f || d.y > LevelMetrics.WallHeight || Mathf.Abs(Vector3.Dot(d, p.Rotation * Vector3.forward)) > 0.25f || Mathf.Abs(Vector3.Dot(o.Along, p.Rotation * Vector3.forward)) > 0.1f) continue;
                        Assert.GreaterOrEqual(Mathf.Abs(Vector3.Dot(d, o.Along)), p.Scale.x / 2f + o.Width / 2f - 0.02f, $"seed {seed}: a {p.Kind} in the opening at {o.Center}");
                    }
            }
            Assert.Greater(windows, 5, "openings with wall under them");
        }

        [Test]
        public void DecayAndPostersAreSeededStayOnTheirSurfacesAndSkipTheWindows()
        {
            var shell = Shell(out var layout);
            Material Lit() => new(Shader.Find("Universal Render Pipeline/Lit"));
            var g = new StyleGeometry
            {
                FloorDecay = new[] { Lit(), Lit() }, WallDecay = new[] { Lit() }, Posters = new[] { Lit(), Lit(), Lit() },
                DecayDensity = 0.1f, PosterChance = 0.6f,
            };
            // (the dead rooms' ruin and water are their own: DeadRoomsGetTheirRuinWhateverTheStyle)
            var a = ArchitecturePlanner.Plan(shell, layout, g).Where(p => !p.Ruin && !p.Flood).ToList();
            var b = ArchitecturePlanner.Plan(shell, layout, g).Where(p => !p.Ruin && !p.Flood).ToList();
            Assert.AreEqual(a.Count, b.Count, "the same house gets the same decay");
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].Position, b[i].Position);
            var floors = a.Where(p => p.Kind == DecorKind.FloorDecal).ToList();
            var walls = a.Where(p => p.Kind == DecorKind.WallDecal).ToList();
            var posters = a.Where(p => p.Kind == DecorKind.Poster).ToList();
            Assert.IsNotEmpty(floors);
            Assert.IsNotEmpty(walls);
            Assert.IsNotEmpty(posters);
            Assert.IsTrue(a.Where(p => p.Kind is DecorKind.FloorDecal or DecorKind.WallDecal).All(p => p.Variant >= 0 && p.Variant < 2));
            Assert.IsTrue(posters.All(p => p.Variant >= 0 && p.Variant < 3));
            foreach (var p in floors)
            {
                // the whole decal lies on one floor rectangle (never pokes into a wall or a stair hole)
                float r = p.Scale.x / 2f;
                Assert.IsTrue(shell.Floors.Any(f => Mathf.Abs(p.Position.y - f.Y) < 0.05f &&
                                                    p.Position.x - r >= f.Min.x - 0.01f && p.Position.x + r <= f.Max.x + 0.01f &&
                                                    p.Position.z - r >= f.Min.y - 0.01f && p.Position.z + r <= f.Max.y + 0.01f),
                    $"a floor decal at {p.Position} hangs off its floor");
            }
            foreach (var p in posters)
            {
                float y = p.Position.y - LevelLayout.FloorOf(p.Position.y) * LevelMetrics.FloorHeight;
                Assert.That(y, Is.InRange(1.3f, 1.8f), "posters hang at eye height");
            }
            foreach (var (pos, _, width) in shell.Windows)
                foreach (var p in walls.Concat(posters))
                {
                    var local = p.Position - pos;
                    if (Mathf.Abs(Vector3.Dot(local, p.Rotation * Vector3.forward)) > 0.2f) continue; // another wall
                    bool overlapX = Mathf.Abs(Vector3.Dot(local, p.Rotation * Vector3.right)) < p.Scale.x / 2f + width / 2f - 0.01f;
                    bool overlapY = Mathf.Abs(local.y) < p.Scale.y / 2f + LevelMetrics.WindowHeight / 2f - 0.01f;
                    Assert.IsFalse(overlapX && overlapY, $"a {p.Kind} covers the window at {pos}");
                }
            Assert.IsFalse(ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { FloorDecay = g.FloorDecay })
                .Any(p => p.Kind == DecorKind.FloorDecal && !p.Ruin), "no density, no decay");
        }

        [Test]
        public void GooLiesOverEverythingLaidOnTheFloor()
        {
            var shell = Shell(out var layout);
            Material Lit() => new(Shader.Find("Universal Render Pipeline/Lit"));
            var g = new StyleGeometry { Floor = Lit(), FloorDecay = new[] { Lit(), Lit() }, DecayDensity = 0.1f };
            var laid = ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind is DecorKind.FloorFinish or DecorKind.FloorDecal && !p.Flood).ToList();
            Assert.IsTrue(laid.Any(p => p.Kind == DecorKind.FloorFinish) && laid.Any(p => p.Kind == DecorKind.FloorDecal));
            foreach (var p in laid)
                Assert.Less(p.Position.y - LevelLayout.FloorY(LevelLayout.FloorOf(p.Position.y)), Stealth.Enemies.GooMesh.Lift - 0.002f,
                    $"a puddle would lie under the {p.Kind} at {p.Position}");
        }

        [Test]
        public void DeadRoomsGetTheirRuinWhateverTheStyle()
        {
            var shell = Shell(out var layout);
            var plan = ArchitecturePlanner.Plan(shell, layout, new StyleGeometry());
            var dead = layout.Plan.Rooms.Where(r => layout.ZoneOf(r.Id) == DangerZone.Dead).ToList();
            foreach (var p in plan.Where(p => p.Ruin || p.Flood))
            {
                var room = layout.Plan.RoomAt(new Vector3(p.Position.x, LevelLayout.FloorY(LevelLayout.FloorOf(p.Position.y)) + 0.3f, p.Position.z) - (p.Kind == DecorKind.WallDecal ? p.Rotation * Vector3.forward * 0.3f : Vector3.zero));
                Assert.IsNotNull(room, $"{p.Kind} at {p.Position} outside the house");
                Assert.AreEqual(DangerZone.Dead, layout.ZoneOf(room.Id), $"{p.Kind} at {p.Position} in a {layout.ZoneOf(room.Id)} room");
                if (p.Flood) Assert.IsTrue(layout.IsFlooded(room.Id), "water only in a flooded room");
            }
            foreach (var r in dead)
                Assert.IsTrue(plan.Any(p => (p.Ruin || p.Flood) && layout.Plan.RoomAt(new Vector3(p.Position.x, LevelLayout.FloorY(r.Floor) + 0.3f, p.Position.z) - (p.Kind == DecorKind.WallDecal ? p.Rotation * Vector3.forward * 0.3f : Vector3.zero)) == r),
                    $"dead room {r.Id} ({r.Type}) looks like any other");
        }

        [Test]
        public void TheVaultsRoundDoorGetsNoTrimAndNoReveals()
        {
            // its own steel ring and wall corners frame it: a style's casing, arch or reveal finish would clash with them
            LevelShell ShellWith(bool vault)
            {
                var shell = new LevelShell();
                shell.Openings.Add(new WallOpening { Center = Vector3.zero, Along = Vector3.right, Width = 2.4f, Height = LevelMetrics.DoorHeight, Vault = vault });
                return shell;
            }
            var g = Everything(CeilingKind.None);
            Assert.IsNotEmpty(ArchitecturePlanner.Plan(ShellWith(false), null, g), "an ordinary doorway is trimmed");
            Assert.IsEmpty(ArchitecturePlanner.Plan(ShellWith(true), null, g), "the vault's is not");
            Assert.AreEqual(DecorGeometry.FrameReach, DecorGeometry.ReachOf(ShellWith(true).Openings[0], g), "trims along the wall stop short of its ring");
        }

        [Test]
        public void TheShellRecordsWallsFloorsOpeningsAndWindows()
        {
            var shell = Shell(out var layout);
            Assert.IsNotEmpty(shell.Walls);
            Assert.IsNotEmpty(shell.Openings);
            Assert.AreEqual(LevelGeometry.WindowSpots(layout).Count, shell.Windows.Count);
            foreach (var w in shell.Walls.Where(w => w.Exterior))
            {
                // an outer wall's face looks into the building, never out into the gas
                // (a bent wall has a margin of pocket cells on its room side: look a little further too)
                var p = (w.A + w.B) / 2f + w.Normal * 0.4f;
                var q = (w.A + w.B) / 2f + w.Normal * 0.8f;
                bool inside = layout.Plan.SpaceAt(w.Floor, new Vector2(p.x, p.z)) >= 0 || layout.Plan.SpaceAt(w.Floor, new Vector2(q.x, q.z)) >= 0;
                Assert.IsTrue(inside, $"outer wall face at {p} looks outside");
            }
            float area = shell.Floors.Where(f => f.Floor == 0).Sum(f => (f.Max.x - f.Min.x) * (f.Max.y - f.Min.y));
            float rooms = layout.Rooms.Where(r => r.Floor == 0).Sum(r => r.Area);
            float shaft = 2f * 4f * Basement.ShaftHalf * Basement.ShaftHalf; // (the holes down to the basement and the exit hatch's well)
            Assert.GreaterOrEqual(area, rooms - shaft - 0.5f, "the ground floor is covered");
        }

        [Test]
        public void AWallEndsOnASkirtingAndATiledCeilingOnItsEdge()
        {
            static Material Kit(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Data/Styles/Kit/{name}.mat");
            Assert.IsTrue(FloorDecor.TilesToTheFloor(Kit("Fin_TileWhite")), "tiles stand on the floor");
            Assert.IsFalse(FloorDecor.TilesToTheFloor(Kit("Clinic_Guard")), "a painted band ends on a skirting");
            Assert.IsTrue(FloorDecor.HangsInAGrid(Kit("Fin_Acoustic")));
            Assert.IsFalse(FloorDecor.HangsInAGrid(Kit("Fin_PlasterCeiling")), "plaster runs into the wall");
            var shell = Shell(out var layout);
            var plain = ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { Baseboard = true, CeilingFinish = Kit("Fin_Acoustic") });
            Assert.IsTrue(plain.Any(p => p.Kind == DecorKind.Baseboard), "the baseboard");
            Assert.IsFalse(plain.Any(p => p.Kind == DecorKind.CoveBase));
            Assert.IsTrue(plain.Any(p => p.Kind == DecorKind.CeilingEdge), "the wall angle under a tiled ceiling");
            foreach (var p in plain.Where(p => p.Kind == DecorKind.CeilingEdge))
                Assert.AreEqual(LevelMetrics.WallHeight, p.Position.y - LevelLayout.FloorY(Mathf.RoundToInt(p.Position.y / LevelMetrics.FloorHeight - 0.5f)), 0.01f, "it hangs at the ceiling");
            var coved = ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { Baseboard = true, Crown = true, Cove = Kit("Fin_Vinyl"), CeilingFinish = Kit("Fin_Acoustic") });
            Assert.IsFalse(coved.Any(p => p.Kind == DecorKind.Baseboard), "a coved skirting takes the baseboard's place");
            Assert.AreEqual(plain.Count(p => p.Kind == DecorKind.Baseboard), coved.Count(p => p.Kind == DecorKind.CoveBase));
            Assert.IsFalse(coved.Any(p => p.Kind == DecorKind.CeilingEdge), "a cornice hides the edge");
            Assert.IsFalse(ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { Baseboard = true, CeilingFinish = Kit("Fin_PlasterCeiling") }).Any(p => p.Kind == DecorKind.CeilingEdge));
        }

        [Test]
        public void ACovedSkirtingIsOfItsRoomsOwnFloor()
        {
            static Material Kit(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Data/Styles/Kit/{name}.mat");
            var shell = Shell(out var layout);
            var type = layout.Rooms.Select(r => r.Type).First(t => t != RoomType.Lobby);
            var tiles = Kit("Fin_FloorTileGrey");
            var g = new StyleGeometry
            {
                Baseboard = true, Cove = Kit("Fin_Vinyl"),
                RoomFloors = new[] { new RoomFloor { Room = type, Material = tiles, Tile = 0.6f } },
            };
            var coves = ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind == DecorKind.CoveBase).ToList();
            Assert.IsTrue(coves.Any(p => p.Variant == 1), "the rooms with a floor of their own: their floor turned up the wall");
            Assert.IsTrue(coves.Any(p => p.Variant == 0), "the others: the house's cove");
            Assert.AreSame(tiles, StyleDecor.MaterialFor(DecorKind.CoveBase, "Body", g, 1));
            Assert.AreSame(g.Cove, StyleDecor.MaterialFor(DecorKind.CoveBase, "Body", g, 0));
            Assert.AreSame(g.Cove, StyleDecor.MaterialFor(DecorKind.CoveBase, "Body", g, 5), "a floor that is not there: the house's cove");
            foreach (var room in layout.Rooms)
                Assert.AreEqual(room.Type == type ? 1 : 0, WallFaceDecor.CoveOf(room, layout, g), $"room {room.Id} ({room.Type})");
        }

        [Test]
        public void TrimsNeverCrossADoorwayAndFinishesSkipTheWindows()
        {
            var shell = Shell(out var layout);
            var pieces = ArchitecturePlanner.Plan(shell, layout, Everything(CeilingKind.Trays));
            foreach (var o in shell.Openings.Where(o => !o.Vent))
            {
                // the doorway's clear volume (walking height) must stay free of baseboards, rails, panels and strips
                foreach (var p in pieces.Where(p => p.Kind is DecorKind.Baseboard or DecorKind.CoveBase or DecorKind.Rail or DecorKind.Wainscot or DecorKind.Strip))
                {
                    var d = p.Position - o.Center;
                    float along = Mathf.Abs(Vector3.Dot(d, o.Along));
                    float half = Mathf.Abs(Vector3.Dot(p.Rotation * Vector3.right, o.Along)) * p.Scale.x / 2f;
                    bool sameWall = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, o.Along))) < 0.2f && Mathf.Abs(d.y) < 0.5f;
                    if (sameWall) Assert.Greater(along + 0.001f, o.Width / 2f + half - 0.0001f, $"{p.Kind} at {p.Position} (facing {p.Rotation * Vector3.forward}, {p.Scale.x:0.00} long) runs across the doorway at {o.Center} along {o.Along}");
                }
            }
            foreach (var (pos, _, width) in shell.Windows)
                foreach (var p in pieces.Where(p => p.Kind == DecorKind.WallFinish))
                {
                    var right = p.Rotation * Vector3.right;
                    var local = p.Position - pos;
                    if (Mathf.Abs(Vector3.Dot(local, p.Rotation * Vector3.forward)) > 0.2f) continue; // another wall
                    bool overlapX = Mathf.Abs(Vector3.Dot(local, right)) < p.Scale.x / 2f + width / 2f - 0.01f;
                    bool overlapY = Mathf.Abs(local.y) < p.Scale.y / 2f + LevelMetrics.WindowHeight / 2f - 0.01f;
                    Assert.IsFalse(overlapX && overlapY, $"a wall finish covers the window at {pos}");
                }
        }

        [TestCase(DoorTrim.Casing)]
        [TestCase(DoorTrim.Arch)]
        [TestCase(DoorTrim.Pilasters)]
        [TestCase(DoorTrim.SteelFrame)]
        public void LowTrimsStopWhereTheDoorTrimStarts(DoorTrim trim)
        {
            var shell = Shell(out var layout);
            var g = new StyleGeometry { Baseboard = true, Crown = true, RailHeight = 0.9f, Doors = trim };
            var pieces = ArchitecturePlanner.Plan(shell, layout, g);
            var panels = ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { WainscotHeight = 1f, Doors = trim });
            int checkedRuns = 0;
            foreach (var o in shell.Openings.Where(o => !o.Exterior))
                foreach (var p in pieces.Concat(panels).Where(p => p.Kind is DecorKind.Baseboard or DecorKind.CoveBase or DecorKind.Rail or DecorKind.Wainscot))
                {
                    var d = p.Position - o.Center;
                    bool sameWall = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, o.Along))) < 0.2f && Mathf.Abs(d.y) < 1.5f;
                    if (!sameWall) continue;
                    float along = Mathf.Abs(Vector3.Dot(d, o.Along));
                    float half = Mathf.Abs(Vector3.Dot(p.Rotation * Vector3.right, o.Along)) * p.Scale.x / 2f;
                    float reach = DecorGeometry.ReachOf(o, g);
                    if (along - half > o.Width / 2f + reach + 1f) continue; // far along the wall
                    checkedRuns++;
                    Assert.Greater(along - half + 0.001f, o.Width / 2f + reach,
                        $"{p.Kind} at {p.Position} pokes into the {(o.Vent ? "vent's flange" : o.Squeeze ? "slot's frame" : trim.ToString())} of the opening at {o.Center}");
                }
            Assert.Greater(checkedRuns, 0, "runs next to doorways were checked");
            // vents and squeeze slots have frames of their own: no door trim on them
            foreach (var o in shell.Openings.Where(o => o.Vent || o.Squeeze))
                Assert.IsFalse(pieces.Any(p => p.Kind is DecorKind.Arch or DecorKind.Casing or DecorKind.FrameHead or DecorKind.FrameJamb or DecorKind.Pilaster &&
                                               Vector3.Distance(p.Position, o.Center) < o.Width / 2f + 0.6f),
                    $"a {trim} on the {(o.Vent ? "vent" : "slot")} at {o.Center}");
            if (trim is DoorTrim.Casing or DoorTrim.SteelFrame) return;
            foreach (var p in pieces.Where(p => p.Kind == DecorKind.Pilaster))
                Assert.AreEqual(LevelMetrics.WallHeight - DecorGeometry.CrownDrop, p.Scale.y * 3f, 1e-3f,
                    "a pilaster stops under the cornice, which runs on over its capital");
        }

        [TestCase(1.1f)]
        [TestCase(1.2f)]
        [TestCase(0.9f)]
        public void ARailStopsShortOfALightSwitchAtItsHeight(float height)
        {
            // the play of 2026-11-25: the rail that caps a room's lower band ran over the switch by its door
            var shell = Shell(out var layout);
            var rails = ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { RailHeight = height }).Where(p => p.Kind == DecorKind.Rail).ToList();
            Assert.IsNotEmpty(rails);
            var switches = UtilityPlan.SwitchSpots(layout, shell);
            Assert.IsNotEmpty(switches);
            int near = 0;
            foreach (var s in switches)
                foreach (var p in rails)
                {
                    var normal = p.Rotation * Vector3.forward;
                    var d = s.Position - p.Position;
                    if (Vector3.Dot(normal, s.Facing) < 0.9f || Mathf.Abs(Vector3.Dot(d, normal)) > 0.05f) continue; // another wall
                    float along = Mathf.Abs(Vector3.Dot(d, p.Rotation * Vector3.right)) - p.Scale.x / 2f;
                    if (along > 1f) continue;
                    near++;
                    bool across = Mathf.Abs(d.y) < DecorGeometry.SwitchHalfHeight + DecorGeometry.RailHalf;
                    if (across) Assert.Greater(along, DecorGeometry.SwitchHalfWidth, $"the rail at {p.Position} runs over the light switch at {s.Position}");
                }
            Assert.Greater(near, 0, "rails beside switches were checked");
        }

        [Test]
        public void TheArchsSpandrelsContinueTheWallsFinishWithoutASeam()
        {
            var g = Everything(CeilingKind.None);
            Assert.IsTrue(StyleDecor.IsWallPart(DecorKind.Arch, "Body", g), "the spandrels are the wall");
            Assert.IsFalse(StyleDecor.IsWallPart(DecorKind.Arch, "Accent", g), "the moulding is trim");
            Assert.IsFalse(StyleDecor.IsWallPart(DecorKind.Pilaster, "Body", g));
            Assert.IsFalse(StyleDecor.IsWallPart(DecorKind.Arch, "Body", new StyleGeometry { Doors = DoorTrim.Arch }), "no finish: nothing to continue");
            // a point on a wall gets the texture coordinate the wall's finish quad gives it
            var shell = Shell(out var layout);
            g.WallTile = 1.7f;
            int n = 0;
            foreach (var p in ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind == DecorKind.WallFinish && Mathf.Abs((p.Rotation * Vector3.forward).y) < 0.1f).Take(400))
            {
                var right = p.Rotation * Vector3.right;
                var corner = p.Position - right * (p.Scale.x / 2f) - Vector3.up * (p.Scale.y / 2f); // the quad's uv (0, 0)
                bool reveal = p.Scale.x < LevelMetrics.WallThickness + 1e-3f; // a reveal is at most the wall's thickness (a door's: to its leaf, half of it)
                // a face: its normal is the wall's; a reveal (across the wall's thickness): the wall runs along its normal
                // (a sliver of face as wide as the wall is thick reads either way: either must fit)
                var normal = -(p.Rotation * Vector3.forward);
                Vector2 UvAs(bool asReveal)
                {
                    var wallRight = asReveal ? normal : right;
                    var wall = new WallProjection
                    {
                        Right = wallRight, Normal = Vector3.Cross(wallRight, Vector3.up), Across = DecorGeometry.Across(wallRight),
                        Tile = g.WallTile, FloorY = corner.y - p.Surface.w,
                    };
                    return MeshBatcher.Project(wall, corner, normal);
                }
                var uv = UvAs(reveal);
                if (reveal && Mathf.Abs(uv.x - p.Surface.z / g.WallTile) > 1e-3f) uv = UvAs(false);
                Assert.AreEqual(p.Surface.z / g.WallTile, uv.x, 1e-3f, (reveal ? "across the wall, like the arch's soffit" : "along the wall") + $" at {p.Position} yaw {p.Rotation.eulerAngles.y} scale {p.Scale} surface {p.Surface} variant {p.Variant}");
                Assert.AreEqual(p.Surface.w / g.WallTile, uv.y, 1e-3f, "up the wall");
                n++;
            }
            Assert.Greater(n, 0);
        }

        [Test]
        public void CeilingPiecesAvoidStairHolesAndLamps()
        {
            var shell = Shell(out var layout);
            foreach (var kind in new[] { CeilingKind.Trays })
            {
                var pieces = ArchitecturePlanner.Plan(shell, layout, new StyleGeometry { Ceiling = kind });
                Assert.IsNotEmpty(pieces, kind.ToString());
                foreach (var p in pieces)
                {
                    int f = LevelLayout.FloorOf(p.Position.y - LevelMetrics.WallHeight);
                    var flat = new Vector2(p.Position.x, p.Position.z);
                    foreach (var s in layout.Stairs)
                        if (s.Floor == f) Assert.IsFalse(StairHoles.StairArea(s, 0f).Contains(flat), $"{p.Kind} over a stair hole at {flat} floor {f}");
                    if (p.Kind is DecorKind.TrayHanger || p.Ruin || p.Flood) continue; // (and the dead rooms' floor)
                    // (what lies on a floor — a doorway's threshold strip, also between two danger zones — is not under a
                    // ceiling: one upstairs was taken for a piece under the ceiling below and its lamps)
                    if (p.Kind is DecorKind.FloorFinish or DecorKind.FloorDecal) continue;
                    // the ceiling lamps of the room (1.24 x 1.3 m fixtures)
                    var room = layout.RoomAt(new Vector3(p.Position.x, LevelLayout.FloorY(f), p.Position.z));
                    if (room == null) continue;
                    var dir = p.Rotation * Vector3.right;
                    foreach (var spot in LevelGeometry.LightSpots(layout, room))
                    {
                        var lamp = new Vector3(spot.x, p.Position.y, spot.y);
                        if (Mathf.Abs(Vector3.Dot(lamp - p.Position, dir)) > p.Scale.x / 2f + 0.7f) continue; // beyond its ends
                        var d = new Vector3(lamp.x - p.Position.x, 0f, lamp.z - p.Position.z);
                        float across = (d - dir * Vector3.Dot(d, dir)).magnitude;
                        Assert.Greater(across, 0.35f, $"{p.Kind} runs into a ceiling lamp");
                    }
                }
            }
        }

        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void EveryKitPieceHasAPrefabAndEveryFamilyHasVariants()
        {
            var config = GameConfig.Load().Styles;
            foreach (ModelFamily f in System.Enum.GetValues(typeof(ModelFamily)))
            {
                if (!ModelFamilies.InUse(f)) continue; // (the families removed with the storybook, 2026-11-30)
                var kit = config.KitFor(f);
                Assert.IsNotNull(kit, $"no style kit for {f}");
                Assert.AreEqual(f, kit.Family, $"{f} falls back to the kit of another family");
                foreach (DecorKind kind in System.Enum.GetValues(typeof(DecorKind)))
                {
                    if (kind is DecorKind.FloorFinish or DecorKind.WallFinish or DecorKind.CeilingFinish or
                        DecorKind.FloorDecal or DecorKind.WallDecal or DecorKind.Poster or DecorKind.WallThing or DecorKind.Trace) continue; // quads, not kit pieces; things: kit.Things
                    Assert.IsNotNull(kit.Pieces[(int)kind], $"{f}: no prefab for {kind}");
                    foreach (var c in kit.Pieces[(int)kind].GetComponentsInChildren<Collider>(true)) Assert.Fail($"{f}/{kind} has a collider");
                }
                Assert.IsNotNull(kit.Finish);
            }
            Assert.IsNotNull(config.FamilyOf(ModelFamily.Realistic), "the realistic family's content");
            Assert.GreaterOrEqual(config.FamilyOf(ModelFamily.Realistic).Props.Count(p => config.PrefabOf(p) != null && p.Key != null), 8,
                "the realistic family swaps the furniture for scanned models"); // (not the office chair: the designed swivel chair, nor the sofa and the armchair: upholstery.py)
            foreach (var p in config.AllFamilies().SelectMany(c => c.Props))
            {
                Assert.Greater(p.Scale.x, 0.05f); Assert.Greater(p.Scale.y, 0.05f); Assert.Greater(p.Scale.z, 0.05f);
                foreach (var c in config.PrefabOf(p).GetComponentsInChildren<Collider>(true)) Assert.Fail($"{config.PrefabOf(p).name} has a collider");
            }
            // the robots are creatures of their own, the same in every style (VisualStyles.Invariant): only some of the danger zones'
            // have style versions (Tools/Blender/build_bestiary.py) — every part of it, or the original would show through
            string[] robots = VisualStyles.Styled.ToArray();
            foreach (var m in config.StyleModels.Concat<object>(config.AllFamilies().Select(c => c.Meshes)))
            {
                var from = m is StyleMeshes sm ? sm.From : ((MeshVariants)m).From;
                foreach (var mesh in from)
                    Assert.IsFalse(VisualStyles.Creature(System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh))),
                        $"{AssetDatabase.GetAssetPath(mesh)}: a robot with a style version");
            }
            var originals = robots.SelectMany(name => AssetDatabase.FindAssets(name + " t:Model", new[] { "Assets/_Game/Art/Models" })
                    .Select(AssetDatabase.GUIDToAssetPath).Where(path => System.IO.Path.GetFileNameWithoutExtension(path) == name)
                    .SelectMany(path => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()))
                .ToList();
            Assert.Greater(originals.Count, 4, "the styled robots' models are missing");
            foreach (var style in config.Styles.Where(s => s.Geometry.Family != ModelFamily.None))
            {
                var own = config.StyleModels.Where(m => m.Style == style).SelectMany(m => m.From).ToHashSet();
                foreach (var mesh in originals)
                    Assert.IsTrue(own.Contains(mesh), $"{style.name}: no own version of {mesh.name} ({AssetDatabase.GetAssetPath(mesh)})");
            }
            foreach (ModelFamily t in System.Enum.GetValues(typeof(ModelFamily)))
            {
                if (t == ModelFamily.None || !ModelFamilies.InUse(t)) continue;
                var mats = config.FamilyOf(t)?.Materials;
                Assert.IsNotNull(mats, $"no {t} materials");
                Assert.Greater(mats.To.Length, 40, $"{t}: too few materials have a version");
                var set = config.FamilyOf(t)?.Meshes;
                Assert.IsNotNull(set, $"no {t} meshes");
                Assert.Greater(set.From.Length, 40, $"{t}: too few meshes have a variant"); // (the robots have none: they look the same in every style; nor does the spider; nor the designed furniture — one model for every style, 45 pieces by batch 3: the count falls as more are designed)
                for (int i = 0; i < set.From.Length; i++)
                {
                    // same size, give or take the reshaping (a variant must not poke through walls or float)
                    var a = set.From[i].bounds;
                    var b = set.To[i].bounds;
                    Assert.Less((a.center - b.center).magnitude, 0.12f + a.extents.magnitude * 0.1f, $"{t}/{set.From[i].name} moved");
                    Assert.Less(Mathf.Abs(a.extents.magnitude - b.extents.magnitude), 0.1f + a.extents.magnitude * 0.15f, $"{t}/{set.From[i].name} resized");
                }
            }
        }
    
        [Test]
        public void RoomsWithAFloorOfTheirOwnGetItAndNothingElseDoes()
        {
            var shell = Shell(out var layout);
            var tiles = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var g = new StyleGeometry
            {
                Floor = new Material(Shader.Find("Universal Render Pipeline/Lit")),
                RoomFloors = layout.Rooms.Select(r => r.Type).Distinct().Where(t => t != RoomType.Lobby)
                    .Select(t => new RoomFloor { Room = t, Material = tiles, Tile = 1f }).Take(3).ToArray(),
            };
            var floors = ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind == DecorKind.FloorFinish && !p.Threshold).ToList();
            Assert.IsTrue(floors.Any(p => p.Variant == 0), "the style's floor elsewhere");
            Assert.IsTrue(floors.Any(p => p.Variant > 0), "rooms of their own");
            foreach (var p in floors)
            {
                // the middle of every quad lies in a room of the type its floor belongs to (or, for the style's, not of those types)
                var at = new Vector3(p.Position.x, p.Position.y + 0.3f, p.Position.z);
                var room = layout.Plan.RoomAt(at);
                if (room == null) continue; // a pocket or a landing
                int expect = g.RoomFloorOf(room.Type) + 1;
                Assert.AreEqual(expect, p.Variant, $"{room.Type} at {p.Position}");
            }
        }

        /// <summary>A slanted wall cuts its pocket's cells at an angle: their room-side halves carry the room's floor, not the style's.</summary>
        /// <summary>
        /// A straight wall that runs on behind a cut corner or a rotunda into its pocket: the stretch the room still sees, from
        /// the bent wall's end to the room's cells, gets the room's finish (it stood bare — a cream strip in the corner between
        /// the wallpaper, play of 2026-12-06): a face of the room on that side covers the wall right past where the bent wall meets it.
        /// </summary>
        [Test]
        public void TheWallRunningOnBehindACutCornerIsDressedUpToIt()
        {
            var shell = Shell(out var layout);
            var plan = layout.Plan;
            int meets = 0;
            foreach (var o in plan.Walls.Where(w => w.Shaped))
                foreach (var (m, q) in new[] { (o.A, o.B), (o.B, o.A) })
                    foreach (var w in plan.Walls.Where(w => !w.Shaped && w.Floor == o.Floor))
                    {
                        var v = m - w.A;
                        var n = new Vector2(-w.Dir.y, w.Dir.x);
                        float along = Vector2.Dot(v, w.Dir);
                        if (Mathf.Abs(Vector2.Dot(v, n)) > 0.05f || along < 0.1f || along > w.Length - 0.1f) continue;
                        var side = Vector2.Dot(q - w.A, n) > 0f ? n : -n; // the bent wall's side: its room's pocket
                        var c = HousePlan.CellOf(m + side * (HousePlan.Res * 0.5f));
                        if (plan.KindAt(w.Floor, c.x, c.y) != CellKind.Pocket) continue;
                        int room = plan.IdAt(w.Floor, c.x, c.y);
                        // the end of the wall where the room's own cells are: the stretch from the bent wall's end to there is seen
                        int toward = 0;
                        foreach (int e in new[] { -1, 1 })
                        {
                            var past = HousePlan.CellOf(w.At(e < 0 ? -HousePlan.Res * 0.5f : w.Length + HousePlan.Res * 0.5f) + side * (HousePlan.Res * 0.5f));
                            if (plan.KindAt(w.Floor, past.x, past.y) == CellKind.Room && plan.IdAt(w.Floor, past.x, past.y) == room) toward = e;
                        }
                        if (toward == 0) continue;
                        meets++;
                        var at = new Vector3(m.x, 0f, m.y);
                        var into = new Vector3(w.Dir.x, 0f, w.Dir.y) * toward;
                        // just past the bent wall's end, towards the room's end: a face of that room on that side covers it
                        // (the stretch cut to it, or the whole wall where the probe from its middle already met the room)
                        var probe = at + into * 0.05f;
                        bool dressed = shell.Walls.Any(f =>
                        {
                            if (f.Floor != w.Floor || f.RoomTag != room + 1 || Vector3.Dot(f.Normal, new Vector3(side.x, 0f, side.y)) < 0.9f) return false;
                            var a = new Vector3(f.A.x, 0f, f.A.z);
                            var b = new Vector3(f.B.x, 0f, f.B.z);
                            var ab = b - a;
                            float u = Vector3.Dot(probe - a, ab.normalized);
                            return Vector3.Cross(ab.normalized, probe - a).magnitude < 0.05f && u >= -0.01f && u <= ab.magnitude + 0.01f;
                        });
                        Assert.IsTrue(dressed, $"floor {w.Floor}: the wall behind the cut corner of room {room} at {m} is bare up to it");
                    }
            Assume.That(meets, Is.GreaterThan(0), "the shared house has a cut corner ending inside a straight wall");
        }

        [Test]
        public void ThePocketBehindASlantedWallHasItsRoomsFloor()
        {
            LevelLayout layout = null;
            foreach (var l in TestHouses.Sample)
                if (l.Rooms.Any(r => r.Shaped.Count > 0 && r.Type != RoomType.Lobby)) { layout = l; break; }
            Assume.That(layout, Is.Not.Null, "a house with a slanted or round wall");
            var plan = layout.Plan;
            // the planner only needs the slabs here: one over each whole floor
            var shell = new LevelShell();
            for (int f = 0; f < layout.Floors; f++)
                shell.Floors.Add(new FloorRect { Min = Vector2.zero, Max = new Vector2(plan.NX, plan.NZ) * HousePlan.Res, Y = LevelLayout.FloorY(f), Floor = f });
            var tiles = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var g = new StyleGeometry
            {
                Floor = new Material(Shader.Find("Universal Render Pipeline/Lit")),
                RoomFloors = layout.Rooms.Where(r => r.Shaped.Count > 0 && r.Type != RoomType.Lobby).Select(r => r.Type).Distinct()
                    .Select(t => new RoomFloor { Room = t, Material = tiles, Tile = 1f }).ToArray(),
            };
            var floors = ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind == DecorKind.FloorFinish && !p.Threshold).ToList();
            int pockets = 0;
            for (int f = 0; f < layout.Floors; f++)
                for (int x = 0; x < plan.NX; x++)
                    for (int z = 0; z < plan.NZ; z++)
                    {
                        if (plan.KindAt(f, x, z) != CellKind.Pocket) continue;
                        int id = plan.IdAt(f, x, z);
                        if (id < 0 || id >= plan.Rooms.Count || g.RoomFloorOf(plan.Rooms[id].Type) < 0) continue;
                        pockets++;
                        var c = HousePlan.CellCenter(x, z);
                        var quad = floors.First(p => Mathf.Abs(p.Position.y - LevelLayout.FloorY(f)) < 0.1f &&
                                                     Mathf.Abs(p.Position.x - c.x) < p.Scale.x / 2f && Mathf.Abs(p.Position.z - c.y) < p.Scale.y / 2f);
                        Assert.AreEqual(g.RoomFloorOf(plan.Rooms[id].Type) + 1, quad.Variant, $"the pocket cell {x},{z} of the {plan.Rooms[id].Type}");
                    }
            Assert.Greater(pockets, 0);
        }

        /// <summary>
        /// A type with several looks and as many floors: a room takes the floor of the same place in the list as its look
        /// (a tiled toilet over its tiled floor, not over another look's carpet), and every room of it the same pair.
        /// </summary>
        [Test]
        public void ARoomsFloorPairsWithItsLook()
        {
            var floors = new[] { new Material(Shader.Find("Universal Render Pipeline/Lit")), new Material(Shader.Find("Universal Render Pipeline/Lit")), new Material(Shader.Find("Universal Render Pipeline/Lit")) };
            var g = new StyleGeometry
            {
                RoomLooks = new[] { new RoomLook { Room = RoomType.Kitchen }, new RoomLook { Room = RoomType.Restroom }, new RoomLook { Room = RoomType.Restroom }, new RoomLook { Room = RoomType.Restroom } },
                RoomFloors = new[] { new RoomFloor { Room = RoomType.Restroom, Material = floors[0] }, new RoomFloor { Room = RoomType.Kitchen, Material = floors[2] },
                    new RoomFloor { Room = RoomType.Restroom, Material = floors[1] }, new RoomFloor { Room = RoomType.Restroom, Material = floors[2] } },
            };
            var seen = new HashSet<int>();
            for (int pick = 0; pick < 12; pick++)
            {
                int look = g.RoomLookOf(RoomType.Restroom, pick) - 1;   // 0..2 among the restroom's looks
                int floor = g.RoomFloorOf(RoomType.Restroom, pick);
                int nth = floor == 0 ? 0 : floor == 2 ? 1 : 2;
                Assert.AreEqual(look, nth, $"pick {pick}: look {look}, floor {floor}");
                seen.Add(nth);
            }
            Assert.AreEqual(3, seen.Count, "every look comes up");
            Assert.AreEqual(1, g.RoomFloorOf(RoomType.Kitchen, 7), "one floor: whatever the pick");
        }

        /// <summary>The game's style and the houses' looks list a type's floors as many times as its looks (or once): they pair.</summary>
        [Test]
        public void TheStylesRoomLooksAndFloorsComeInPairs()
        {
            var style = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualStyle>("Assets/_Game/Data/Styles/S16_Derelict.asset");
            Assume.That(style, Is.Not.Null);
            var geos = new List<(string, StyleGeometry)> { (style.name, style.Geometry) };
            foreach (var kind in new[] { "Apartments", "Hospital" })
            {
                var look = UnityEditor.AssetDatabase.LoadAssetAtPath<HouseLook>($"Assets/_Game/Data/Styles/Houses/{kind}.asset");
                if (look != null) geos.Add((kind, new StyleGeometry { RoomLooks = look.RoomLooks, RoomFloors = look.RoomFloors }));
            }
            foreach (var (name, g) in geos)
                foreach (var type in g.RoomLooks.Select(r => r.Room).Distinct())
                {
                    int looks = g.RoomLooks.Count(r => r.Room == type), floorCount = g.RoomFloors?.Count(f => f.Room == type && f.Material != null) ?? 0;
                    if (looks > 1 && floorCount > 1) Assert.AreEqual(looks, floorCount, $"{name} {type}: {looks} looks, {floorCount} floors");
                }
        }
    }
}
