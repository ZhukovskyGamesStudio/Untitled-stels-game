using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A paper pinned to the conspiracy theorist's wall: its middle, its yaw (its face looks along it), its tilt on the wall, which one.</summary>
    public struct TheoristPaper
    {
        public Vector3 Position;
        public float Yaw, Roll;
        public int Variant;
        /// <summary>Where its pin is (the top middle, the threads run between pins).</summary>
        internal Vector3 Pin;
    }

    /// <summary>
    /// The flat of the apartment block's conspiracy theorist (pure, from the house's seed): the flat the shelter map is hidden
    /// in (<see cref="LevelLayout.MapFlat"/>) is his, and it reads so at its door — every wall but the bathroom's pinned
    /// over with papers in clusters (clippings, scribbles, photographs circled in red, a plan with a cross, a map with pins,
    /// lists struck through, an eye in a triangle, pages blacked out), red threads strung between their pins, and piles of
    /// folders stamped secret on its tables and floors. No ordinary pictures hang there (<c>WallThingDecor</c> leaves it).
    /// His sealed room under the hatch (<see cref="ConspiracyRoom"/>, any house kind) is pinned over the same way.
    /// </summary>
    public static class TheoristFlat
    {
        /// <summary>The papers' sizes on the wall, metres (Tools/Art/generate_theorist_papers.py PAPERS, the same order).</summary>
        public static readonly Vector2[] PaperSizes =
        {
            new(0.16f, 0.22f), new(0.15f, 0.20f), new(0.15f, 0.11f), new(0.30f, 0.21f), new(0.30f, 0.24f), new(0.21f, 0.30f),
            new(0.20f, 0.20f), new(0.21f, 0.30f),
        };

        public static int PaperKinds => PaperSizes.Length;

        /// <summary>A folder's size lying flat, metres (x across, z deep).</summary>
        public static readonly Vector2 FolderSize = new(0.24f, 0.32f);

        /// <summary>Is this room his (the walls pinned over)? Not his bathroom.</summary>
        public static bool Dressed(LevelLayout l, PlanRoom r) =>
            l != null && l.MapFlat >= 0 && r != null && r.Flat == l.MapFlat && r.Type is not (RoomType.Bathroom or RoomType.Restroom);

        /// <summary>Are this room's walls pinned over with his papers: his flat's (<see cref="Dressed"/>) or his sealed room's.</summary>
        public static bool Pinned(LevelLayout l, PlanRoom r) =>
            Dressed(l, r) || (l != null && r != null && l.SealedRoom >= 0 && l.Plan.Rooms[l.SealedRoom].Id == r.Id);

        /// <summary>
        /// His walls (and his sealed room's): clusters of papers every metre or so along every full-height face of his rooms, clear of windows, of the
        /// ends of the face, of what is mounted or stands tall there; threads between pins of a cluster and on to the next.
        /// </summary>
        public static void Papers(LevelShell shell, LevelLayout l, List<TheoristPaper> papers, List<(Vector3 a, Vector3 b)> threads)
        {
            papers.Clear();
            threads.Clear();
            if (l == null || (l.MapFlat < 0 && l.SealedRoom < 0) || shell == null) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.TheoristFlat, 0));
            var mounted = WallThingDecor.Mounted(shell, l);
            foreach (var f in shell.Walls)
            {
                if (f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f || f.Length < 0.7f) continue;
                var room = DecorLooks.RoomOf(f, l);
                if (!Pinned(l, room)) continue;
                var holes = DecorGeometry.WindowHoles(f, shell);
                var yaw = Quaternion.LookRotation(f.Normal).eulerAngles.y;
                Vector3? lastPin = null;
                for (float u = 0.35f; u < f.Length - 0.25f; u += rng.Range(0.45f, 0.7f))
                {
                    if (DecorGeometry.Inside(holes, u, 0.35f)) { lastPin = null; continue; }
                    int n = rng.Next(6, 12), first = papers.Count;
                    for (int k = 0; k < n; k++)
                    {
                        int v = rng.Next(PaperKinds);
                        var size = PaperSizes[v];
                        float du = Mathf.Clamp(u + rng.Range(-0.4f, 0.4f), size.x / 2f + 0.12f, f.Length - size.x / 2f - 0.12f);
                        if (DecorGeometry.Inside(holes, du, size.x / 2f + 0.05f)) continue;
                        float y = rng.Range(0.85f, 2.25f);
                        // a little proud of the wall, each next one a hair further out (they overlap)
                        var at = f.At(du) + f.Normal * (0.006f + 0.0012f * (papers.Count - first)) + Vector3.up * y;
                        if (Covers(at, size.x / 2f, f, mounted)) continue;
                        float roll = rng.Range(-9f, 9f);
                        var up = Quaternion.AngleAxis(roll, f.Normal) * Vector3.up;
                        papers.Add(new TheoristPaper { Position = at, Yaw = yaw, Roll = roll, Variant = v, Pin = at + up * (size.y / 2f - 0.02f) + f.Normal * 0.004f });
                    }
                    int made = papers.Count - first;
                    // threads: between two or three pairs of the cluster, one on to the cluster before
                    for (int k = 0; made >= 2 && k < Mathf.Min(5, made - 1); k++)
                    {
                        int a = first + rng.Next(made), b = first + rng.Next(made);
                        if (a != b) threads.Add((papers[a].Pin, papers[b].Pin));
                    }
                    if (made > 0 && lastPin.HasValue && rng.NextDouble() < 0.7) threads.Add((lastPin.Value, papers[first].Pin));
                    lastPin = made > 0 ? papers[papers.Count - 1].Pin : null;
                }
            }
        }

        /// <summary>
        /// His folders: piles on the floor of his rooms and on his tables (a point over the top: the builder lays them on
        /// what is under it), each a stack of 1–5 (x, y, z, yaw; the count in the list in a row).
        /// </summary>
        public static List<(Vector3 at, float yaw, int count)> Folders(LevelLayout l)
        {
            var piles = new List<(Vector3, float, int)>();
            if (l == null || l.MapFlat < 0) return piles;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.TheoristFlat, 1));
            var rooms = new HashSet<int>();
            foreach (var r in l.Rooms) if (Dressed(l, r) && r.Type != RoomType.FlatHall) rooms.Add(r.Id);
            foreach (var p in l.Props)
            {
                if (p.Kind is not (PropKind.Desk or PropKind.CoffeeTable or PropKind.RoundTable or PropKind.ReadingTable or PropKind.ExecutiveDesk
                    or PropKind.MeetingTable or PropKind.DiningTable)) continue;
                var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
                if (room == null || !rooms.Contains(room.Id)) continue;
                piles.Add((p.Position + Vector3.up * 1.2f, rng.Range(0f, 360f), rng.Next(1, 4)));
            }
            foreach (var at in Items.LootPlanner.FloorSpots(l, rooms, 2 * rooms.Count, 0.7f))
                piles.Add((at, rng.Range(0f, 360f), rng.Next(2, 6)));
            return piles;
        }

        static bool Covers(Vector3 at, float half, WallFace f, List<(int floor, Rect area)> mounted)
        {
            var a = at - f.Along * half - f.Normal * 0.05f;
            var b = at + f.Along * half + f.Normal * 0.45f;
            var strip = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            foreach (var (floor, area) in mounted)
                if (floor == f.Floor && area.Overlaps(strip)) return true;
            return false;
        }
    }
}
