using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The marks of use on a hospital (<see cref="HouseTraces"/>): where they lie, how many, and what they must not give away.</summary>
    public class HouseTracesTests
    {
        const int Houses = 5;
        static readonly List<(LevelLayout layout, LevelShell shell, StyleGeometry g, List<DecorPiece> marks)> s_Houses = new();

        [OneTimeSetUp]
        public void Build()
        {
            s_Houses.Clear();
            var style = GameConfig.Load().Styles.Styles.First(s => s != null && s.name == "S16_Derelict");
            foreach (var layout in TestHouses.First(HouseKind.Hospital, Houses, seed => 1 + seed % 4))
            {
                ActiveLevel.Load(layout, TestAssets.LevelArt);
                var shell = ActiveLevel.Shell;
                var g = VisualStyles.LookOf(layout).Dress(style.Geometry, layout);
                s_Houses.Add((layout, shell, g, Marks(shell, layout, g)));
            }
            ActiveLevel.Clear();
        }

        [OneTimeTearDown]
        public void Clear() => s_Houses.Clear();

        static List<DecorPiece> Marks(LevelShell shell, LevelLayout layout, StyleGeometry g) => ArchitecturePlanner.Plan(shell, layout, g).Where(p => p.Kind == DecorKind.Trace).ToList();

        static TraceMark MarkOf(DecorPiece p) => Enumerable.Range(0, TraceAtlas.Marks).Select(i => (TraceMark)i)
            .First(m => p.Variant >= TraceAtlas.CellOf(m, 0) && p.Variant < TraceAtlas.CellOf(m, 0) + TraceAtlas.Variants(m));

        static bool OnTheFloor(DecorPiece p) => (p.Rotation * Vector3.forward).y < -0.9f;
        static bool OnTheCeiling(DecorPiece p) => (p.Rotation * Vector3.forward).y > 0.9f;

        static IEnumerable<Vector3> Corners(DecorPiece p)
        {
            foreach (float x in new[] { -0.5f, 0.5f })
                foreach (float y in new[] { -0.5f, 0.5f })
                    yield return p.Position + p.Rotation * new Vector3(x * p.Scale.x, y * p.Scale.y, 0f);
        }

        [Test]
        public void TheSheetHoldsEveryMark()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(TraceMark)).Length, TraceAtlas.Marks);
            Assert.AreEqual(TraceAtlas.Cells, Enumerable.Range(0, TraceAtlas.Marks).Sum(i => TraceAtlas.Variants((TraceMark)i)));
            var cells = Enumerable.Range(0, TraceAtlas.Cells).Select(i => TraceAtlas.Tiling(i, false)).Select(t => new Rect(t.z, t.w, t.x, t.y)).ToList();
            for (int i = 0; i < cells.Count; i++)
            {
                Assert.IsTrue(cells[i].xMin >= 0f && cells[i].yMin >= 0f && cells[i].xMax <= 1f && cells[i].yMax <= 1f, $"cell {i} is off the sheet");
                for (int j = 0; j < i; j++) Assert.IsFalse(cells[i].Overlaps(cells[j]), $"cells {i} and {j}");
                var m = TraceAtlas.Tiling(i, true);
                Assert.AreEqual(cells[i].xMin, m.z + m.x, 1e-5f, "mirrored: the same cell from its other side");
                Assert.AreEqual(cells[i].xMax, m.z, 1e-5f);
            }
        }

        [Test]
        public void EveryHospitalIsMarkedAndNoneIsPlasteredOver()
        {
            var seen = new HashSet<TraceMark>();
            var lines = new List<string>();
            foreach (var (l, shell, g, marks) in s_Houses)
            {
                foreach (var p in marks) seen.Add(MarkOf(p));
                float wall = shell.Walls.Where(f => f.Y0 < 0.01f).Sum(f => f.Length * LevelMetrics.WallHeight);
                float on = marks.Where(p => !OnTheFloor(p) && !OnTheCeiling(p)).Sum(p => p.Scale.x * p.Scale.y);
                int cracks = marks.Count(p => MarkOf(p) is TraceMark.CrackCorner or TraceMark.CrackRun);
                lines.Add($"{l.Seed}: {marks.Count} marks in {l.Plan.Rooms.Count} rooms, {on / wall:P1} of the walls, {cracks} cracks; " +
                          string.Join(", ", marks.GroupBy(MarkOf).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}")));
                TestContext.WriteLine(lines[^1]);
                Assert.Greater(marks.Count, l.Plan.Rooms.Count, "a house people used");
                Assert.Less(on / wall, 0.1f, "calm walls: the marks take under a tenth of them, their empty margins counted");
                Assert.Less(cracks, l.Plan.Rooms.Count * 0.7f, "a crack in some of the rooms");
            }
            foreach (var m in new[] { TraceMark.Scuff, TraceMark.Heel, TraceMark.Grime, TraceMark.Leak, TraceMark.CrackCorner, TraceMark.Chip, TraceMark.Ghost, TraceMark.Ring, TraceMark.Wheels, TraceMark.Turn,
                         TraceMark.Puddle, TraceMark.Drips, TraceMark.Dust, TraceMark.Footprints, TraceMark.Paper })
                CollectionAssert.Contains(seen, m, $"no {m} in {Houses} hospitals");
        }

        [Test]
        public void TheMarksOnAFloorStayInTheirRoomOffTheStairs()
        {
            foreach (var (l, shell, g, marks) in s_Houses)
                foreach (var p in marks.Where(OnTheFloor))
                {
                    var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
                    Assert.IsNotNull(room, $"{l.Seed}: {MarkOf(p)} at {p.Position} is in no room");
                    Assert.AreNotEqual(l.VaultRoom, room.Id);
                    foreach (var c in Corners(p)) Assert.AreEqual(room, l.Plan.RoomAt(c + Vector3.up * 0.3f), $"{l.Seed}: {MarkOf(p)} at {p.Position} runs out of its room");
                    foreach (var s in l.Stairs.Where(s => s.Floor == room.Floor)) Assert.IsFalse(StairHoles.StairArea(s, 0f).Contains(new Vector2(p.Position.x, p.Position.z)), $"{l.Seed}: {MarkOf(p)} under the stairs");
                    if (MarkOf(p) == TraceMark.Paper)
                        Assert.IsFalse(shell.Props.Any(q => q.Floor == room.Floor && q.Area.Contains(new Vector2(p.Position.x, p.Position.z))), $"{l.Seed}: a sheet inside the furniture at {p.Position}");
                }
        }

        [Test]
        public void TheMarksOnAWallStayOnItClearOfTheWindows()
        {
            foreach (var (l, shell, g, marks) in s_Houses)
                foreach (var p in marks.Where(p => !OnTheFloor(p) && !OnTheCeiling(p)))
                {
                    var n = -(p.Rotation * Vector3.forward);
                    Assert.IsTrue(shell.Walls.Any(f => f.Y0 < 0.01f && Vector3.Dot(f.Normal, n) > 0.99f && Corners(p).All(c =>
                    {
                        var d = c - f.A;
                        float u = Vector3.Dot(d, f.Along), off = Vector3.Dot(new Vector3(d.x, 0f, d.z), f.Normal) - LevelMetrics.WallThickness / 2f;
                        return u > -0.01f && u < f.Length + 0.01f && off > 0f && off < 0.03f && d.y > -0.01f && d.y < LevelMetrics.WallHeight + 0.01f;
                    })), $"{l.Seed}: {MarkOf(p)} at {p.Position} hangs off its wall");
                    foreach (var (pos, _, width) in shell.Windows)
                    {
                        var d = p.Position - pos;
                        if (Mathf.Abs(Vector3.Dot(d, n)) > 0.2f || Mathf.Abs(d.y) >= p.Scale.y / 2f + LevelMetrics.WindowHeight / 2f - 0.01f) continue;
                        Assert.IsFalse(Mathf.Abs(Vector3.Dot(d, p.Rotation * Vector3.right)) < p.Scale.x / 2f + width / 2f - 0.01f, $"{l.Seed}: {MarkOf(p)} over the window at {pos}");
                    }
                }
        }

        [Test]
        public void PlasterCracksAndTilesDoNot()
        {
            foreach (var (l, shell, g, marks) in s_Houses)
                foreach (var p in marks.Where(p => MarkOf(p) is TraceMark.CrackCorner or TraceMark.CrackRun or TraceMark.Chip or TraceMark.Tally))
                {
                    var n = -(p.Rotation * Vector3.forward);
                    var room = l.Plan.RoomAt(new Vector3(p.Position.x, LevelLayout.FloorY(LevelLayout.FloorOf(p.Position.y)) + 0.5f, p.Position.z) + n * 0.4f);
                    if (room == null) continue; // (a pocket's cells before a slanted wall)
                    int k = g.RoomLookOf(DecorLooks.LookType(room, l), DecorLooks.LookPick(room, l));
                    var wall = k >= 0 && g.RoomLooks[k].Wall != null ? g.RoomLooks[k].Wall : g.Wall;
                    Assert.IsTrue(HouseTraces.Paint(wall), $"{l.Seed}: {MarkOf(p)} in {wall.name}");
                }
        }

        /// <summary>The ends of a wall's faces that are no end to look at: the seams of a hidden room's false wall, as (face, how far along it).</summary>
        static IEnumerable<(WallFace f, float u)> Seams(LevelLayout l, LevelShell shell)
        {
            foreach (var d in l.Doorways.Where(d => d.Kind == EdgeType.Illusion))
                foreach (var f in shell.Walls.Where(f => f.Y0 < 0.01f && f.Floor == d.Floor))
                {
                    var o = d.Position - f.A;
                    if (Mathf.Abs(Vector3.Dot(new Vector3(o.x, 0f, o.z), f.Normal)) > 0.1f || Mathf.Abs(Vector3.Dot(d.Rotation * Vector3.right, f.Along)) < 0.99f) continue;
                    float at = Vector3.Dot(o, f.Along), half = LevelMetrics.ClearWidth(d.Width) / 2f;
                    foreach (float seam in new[] { at - half, at + half })
                        foreach (float end in new[] { 0f, f.Length })
                            if (Mathf.Abs(seam - end) < 0.05f) yield return (f, end);
                }
        }

        /// <summary>How far along a face a point of its marks lies; null: it is not on this face.</summary>
        static float? Along(WallFace f, DecorPiece p, Vector3 point)
        {
            if (LevelLayout.FloorOf(p.Position.y) != f.Floor || Vector3.Dot(f.Normal, p.Rotation * Vector3.forward) > -0.99f) return null;
            var d = p.Position - f.A;
            float u = Vector3.Dot(d, f.Along);
            if (u < 0f || u > f.Length || Mathf.Abs(Vector3.Dot(new Vector3(d.x, 0f, d.z), f.Normal) - LevelMetrics.WallThickness / 2f) > 0.05f) return null;
            return Vector3.Dot(point - f.A, f.Along);
        }

        [Test]
        public void NothingShowsWhereTheHiddenRoomIs()
        {
            // (its false wall is three faces in a row with no corner between them: what leans to a wall's end must lean to a real
            // doorway. Five hundred times the marks: a house as it is has a chip or two at such a seam at most)
            int seams = 0, chips = 0, near = 0;
            float expected = 0f;
            foreach (var (l, shell, g, _) in s_Houses)
            {
                var ends = Seams(l, shell).ToList();
                if (ends.Count == 0) continue;
                seams += ends.Count;
                float was = g.Traces;
                var walls = shell.Walls.ToList();
                List<DecorPiece> marks;
                g.Traces = 500f;
                shell.Walls.Clear(); // (these walls alone: no wall asks another)
                shell.Walls.AddRange(ends.Select(e => e.f).Distinct());
                try { marks = Marks(shell, l, g); }
                finally
                {
                    g.Traces = was;
                    shell.Walls.Clear();
                    shell.Walls.AddRange(walls);
                }
                foreach (var group in ends.GroupBy(e => (e.f.A, e.f.B, e.f.Normal)))
                {
                    var f = group.First().f;
                    foreach (var p in marks.Where(p => MarkOf(p) == TraceMark.CrackCorner))
                        if (Along(f, p, p.Position + p.Rotation * new Vector3((p.Mirrored ? 0.5f : -0.5f) * p.Scale.x, 0f, 0f)) is { } from)
                            foreach (var (_, end) in group) Assert.Greater(Mathf.Abs(from - end), 0.12f, $"{l.Seed}: a crack starts at the seam of the false wall {f.A}–{f.B}");
                    // (where chips can lie at all: half their picture short of each end)
                    if (f.Length < 1.6f || shell.Openings.Any(o => o.Floor == f.Floor && o.Doorway >= 0 && Mathf.Min(Vector2.Distance(new Vector2(o.Center.x, o.Center.z), new Vector2(f.A.x, f.A.z)),
                            Vector2.Distance(new Vector2(o.Center.x, o.Center.z), new Vector2(f.B.x, f.B.z))) < 1.5f)) continue;
                    // (a chip's middle keeps some 0.13 m from an end; each wall is held to its own number: a corridor's has more)
                    float share = Mathf.Min(1f, 0.42f * group.Count() / (f.Length - 0.26f));
                    foreach (var p in marks.Where(p => MarkOf(p) == TraceMark.Chip))
                    {
                        if (Along(f, p, p.Position) is not { } u) continue;
                        chips++;
                        expected += share;
                        if (group.Any(e => Mathf.Abs(u - e.u) < 0.55f)) near++;
                    }
                }
            }
            TestContext.WriteLine($"{seams} seams, {chips} chips on their walls, {near} by the seams, {expected:F1} if they fell anywhere");
            Assert.Greater(seams, 0, "no hidden room in these houses: the test looked at nothing");
            Assert.Greater(chips, 60, "too few chips by the false walls to tell");
            Assert.Less(near, 1.3f * expected + 4f, "chips gather at the seams of the false wall");
        }

        [Test]
        public void ChipsGatherByTheDoorways()
        {
            int chips = 0, near = 0;
            foreach (var (l, shell, _, marks) in s_Houses)
                foreach (var p in marks.Where(p => MarkOf(p) == TraceMark.Chip))
                {
                    chips++;
                    if (shell.Openings.Any(o => o.Floor == LevelLayout.FloorOf(p.Position.y) && o.Doorway >= 0 && l.Doorways[o.Doorway].Kind is EdgeType.Door or EdgeType.Open
                            && Vector2.Distance(new Vector2(o.Center.x, o.Center.z), new Vector2(p.Position.x, p.Position.z)) < o.Width / 2f + 0.85f)) near++;
                }
            TestContext.WriteLine($"{chips} chips, {(float)near / Mathf.Max(1, chips):P0} by a doorway");
            Assert.Greater(chips, 10);
            Assert.Greater((float)near / chips, 0.35f, "a pole knocks the paint off by the doorway");
        }

        [Test]
        public void NoMarkLiesOverAHatchsShaft()
        {
            int shafts = 0;
            foreach (var (l, _, _, marks) in s_Houses)
                foreach (var hole in l.ShaftHoles)
                {
                    shafts++;
                    foreach (var p in marks.Where(p => OnTheFloor(p) && l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Floor == 0))
                    {
                        var c = Corners(p).ToList();
                        var area = Rect.MinMaxRect(c.Min(x => x.x), c.Min(x => x.z), c.Max(x => x.x), c.Max(x => x.z));
                        Assert.IsFalse(area.Overlaps(hole), $"{l.Seed}: {MarkOf(p)} at {p.Position} hangs over the shaft {hole}");
                    }
                }
            Assert.Greater(shafts, 0);
        }

        static (Vector3, int, bool) Key(DecorPiece p) => (p.Position, p.Variant, p.Mirrored);

        [Test]
        public void AWallBrokenInPlayMovesNoOtherMark()
        {
            foreach (var (l, shell, g, marks) in s_Houses.Take(2))
            {
                var things = ArchitecturePlanner.Plan(shell, l, g).Where(p => p.Kind == DecorKind.WallThing).ToList();
                var gone = shell.Walls.First(f => f.Y0 < 0.01f && !f.Exterior && f.Length > 3f && DecorLooks.RoomOf(f, l) is { Type: RoomType.Corridor });
                int at = shell.Walls.IndexOf(gone);
                bool Its(DecorPiece p) // (on the wall that went, or out of it: a leak's ring and puddle, wheels along it)
                {
                    var d = p.Position - gone.A;
                    float off = Vector3.Dot(new Vector3(d.x, 0f, d.z), gone.Normal);
                    return LevelLayout.FloorOf(p.Position.y - 0.1f) == gone.Floor || LevelLayout.FloorOf(p.Position.y) == gone.Floor ? off > -0.2f && off < 2.5f && Vector3.Dot(d, gone.Along) > -2f && Vector3.Dot(d, gone.Along) < gone.Length + 2f : false;
                }
                shell.Walls.RemoveAt(at);
                try
                {
                    var plan = ArchitecturePlanner.Plan(shell, l, g);
                    var after = new HashSet<(Vector3, int, bool)>(plan.Where(p => p.Kind is DecorKind.Trace or DecorKind.WallThing).Select(Key));
                    int looked = 0;
                    foreach (var p in marks.Concat(things).Where(p => !Its(p)))
                    {
                        looked++;
                        Assert.IsTrue(after.Contains(Key(p)), $"{l.Seed}: {(p.Kind == DecorKind.Trace ? MarkOf(p).ToString() : ((WallThing)p.Variant).ToString())} at {p.Position} moved when the wall {gone.A}–{gone.B} went");
                    }
                    Assert.Greater(looked, marks.Count / 2);
                }
                finally { shell.Walls.Insert(at, gone); }
            }
        }

        [Test]
        public void TheOrderTheWallsComeInChangesNothing()
        {
            // (after two breaches one peer's list of walls is not another's)
            var (l, shell, g, marks) = s_Houses[0];
            shell.Walls.Reverse();
            try { CollectionAssert.AreEquivalent(marks.Select(Key), Marks(shell, l, g).Select(Key)); }
            finally { shell.Walls.Reverse(); }
        }

        [Test]
        public void OnlyTheHospitalWearsThem()
        {
            var config = GameConfig.Load().Styles;
            var style = config.Styles.First(s => s != null && s.name == "S16_Derelict");
            Assert.AreEqual(0f, style.Geometry.Traces);
            foreach (var (l, _, g, _) in s_Houses) Assert.Greater(g.Traces, 0f);
            var kit = config.KitFor(ModelFamily.Realistic);
            Assert.IsNotNull(kit.Traces, "the marks' sheet is not in the kit: run the asset build");
            Assert.IsNotNull(kit.Traces.mainTexture);
            Assert.AreEqual((TraceAtlas.Wide, TraceAtlas.High), (kit.Traces.mainTexture.width, kit.Traces.mainTexture.height), "imported whole: the table counts its pixels");
        }
    }
}
