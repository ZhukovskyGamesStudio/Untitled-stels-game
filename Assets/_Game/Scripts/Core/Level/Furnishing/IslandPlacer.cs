using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The free-standing groups in the middle of a room, with aisles round them: desk clusters, tables with chairs, the lab's benches.
    /// </summary>
    internal sealed class IslandPlacer : FurnishWorker
    {
        public IslandPlacer(FurnishSite site) : base(site) { }

        internal void Islands(PlanRoom room, int count)
        {
            if (count <= 0) return;
            if (room.Type == RoomType.Lab && Clinic && LabRowsPlaced) return; // (the lab's rows are its middle)
            if (room.Type == RoomType.Lab && Clinic && Specialty == HospitalSpecialty.General && !BareIsland) // (a dental or eye clinic's lab: its own islands, SpecialtyLabFurnishing)
            {
                // no row out from a wall fit (doorways, windows, the terminal desk): free-standing rows of bench modules in
                // the middle — two end to end, else one — then the bench pairs: while the island fit nowhere every try asked
                // for it again, and the middle stayed bare
                m_IslandModules = 2;
                int got = IslandsAt(room, count);
                m_IslandModules = 1;
                if (got == 0) got = IslandsAt(room, 1);
                m_NoLabIsland = true;
                IslandsAt(room, count - got);
                m_NoLabIsland = false;
                return;
            }
            IslandsAt(room, count);
        }

        bool m_NoLabIsland; // (Islands: the lab island was tried; the benches now)

        /// <summary>A hospital lab's free-standing rows were tried: its islands are bench pairs now (<see cref="ClinicLabFurnishing"/>).</summary>
        internal bool NoLabIsland => m_NoLabIsland;

        int m_IslandModules = 1; // (Islands: bench modules end to end in a lab's free-standing row)

        /// <summary>Bench modules end to end in a hospital lab's free-standing row.</summary>
        internal int IslandModules => m_IslandModules;

        /// <summary>Up to <paramref name="count"/> island groups, middle first; how many went in.</summary>
        internal int IslandsAt(PlanRoom room, int count)
        {
            if (count <= 0) return 0;
            var spots = new List<Vector3>();
            var b = room.Bounds;
            for (float x = b.xMin + 1.5f; x < b.xMax - 1.4f; x += 0.5f)
                for (float z = b.yMin + 1.5f; z < b.yMax - 1.4f; z += 0.5f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, LevelLayout.FloorY(room.Floor), z));
            // closest to the centre first, a little shuffled
            var c = room.Center;
            var keys = new Dictionary<Vector3, float>();
            // (a small clinic lab's bench island stays by the centre: 1.2 m off it, it left one wall no room for a cupboard)
            float shuffle = room.Type == RoomType.Lab && (Dental || Eye) && room.Area < ClinicRooms.BenchIslandSnug ? 1f : 6f;
            foreach (var s in spots) keys[s] = (s - c).sqrMagnitude + (float)Rng.NextDouble() * shuffle;
            spots.Sort((p, q) => keys[p].CompareTo(keys[q]));
            int placed = 0;
            foreach (var s in spots)
            {
                if (placed >= count) break;
                bool turn = Chance(0.5);
                var f = new WallFrame(s, turn ? Vector3.forward : Vector3.right, turn ? Vector3.left : Vector3.forward);
                var batch = new PieceBatch();
                Island(room, f, batch);
                // a small room keeps a narrower way round its table (the walk check at placement has the last word)
                // (a clinic lab's bench island: the lab island's aisle, and the small room's under ClinicRooms.BenchIslandSnug m² —
                // a 6.5 m lab, its door on one wall and benches with their stools at the other, missed the lab island's by 8 cm
                // and its middle stayed bare)
                bool benches = batch.Pieces.Exists(p => p.Kind is PropKind.DentalLabBench or PropKind.GlazingBench);
                float aisle = room.Area < 24f || (benches && room.Area < ClinicRooms.BenchIslandSnug) ? 0.8f : benches || batch.Pieces.Exists(p => p.Kind == PropKind.LabIsland) ? ClinicRooms.LabIslandAisle
                    : IcuStation ? ClinicRooms.LabIslandAisle : Aisle; // (the station's stools stand out into its walk)
                if (batch.Pieces.Count > 0 && Placer.TryCommit(room, batch, 0.05f, aisle)) placed++;
            }
            return placed;
        }

        /// <summary>One island group of the room's set around the frame's origin.</summary>
        internal void Island(PlanRoom room, WallFrame f, PieceBatch b)
        {
            double roll = Rng.NextDouble();
            FurnishingOf(room)?.Island(room, new GroupSpot(f, b, Rng), roll);
        }

        /// <summary>The metal shelving's decks within reach (Tools/Blender/rooms2_tech.py).</summary>
        internal static readonly float[] StorageDecks = { 0.61f, 1.09f, 1.57f };

        /// <summary>
        /// A kitchen whose middle had no room for the table with chairs all round (its middle stays free for the robots'
        /// patrol stop): a round table with a chair on each of two sides and a narrower walkway, or else the table against a
        /// wall with chairs on its three open sides.
        /// </summary>
        internal void SmallTable(PlanRoom room)
        {
            if (FreeTable(room)) return;
            float y = LevelLayout.FloorY(room.Floor);
            foreach (var (w, n) in Inside.FacesOf(room))
            {
                var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                for (float t = 1.4f; t < w.Length - 1.4f; t += 0.25f)
                {
                    var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                    var f = new WallFrame(face, u, n);
                    var batch = new PieceBatch();
                    var table = f.P(0, 0.5f + WallGap);
                    batch.Add(PropKind.RoundTable, table, 0);
                    foreach (var d in new[] { f.U, -f.U, f.N }) batch.Add(PropKind.Chair, table + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                    batch.Item(table + Vector3.up * 0.76f);
                    if (Placer.TryCommit(room, batch, 0.05f, front: n)) return;
                }
            }
        }

        bool FreeTable(PlanRoom room)
        {
            var b = room.Bounds;
            float y = LevelLayout.FloorY(room.Floor);
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.1f; x < b.xMax - 1.0f; x += 0.25f)
                for (float z = b.yMin + 1.1f; z < b.yMax - 1.0f; z += 0.25f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            // the chairs across the room: the robots' stop is along its long side (LevelGenerator.PatrolCentre)
            bool wide = b.width >= b.height;
            // two chairs, else one (a doorway's free floor on one side)
            foreach (int chairs in new[] { 2, 1 })
                foreach (var s in spots)
                    foreach (float side in chairs == 2 ? new[] { 1f } : new[] { 1f, -1f })
                    {
                        var f = new WallFrame(s, wide ? Vector3.forward : Vector3.right, wide ? Vector3.right : Vector3.forward);
                        var batch = new PieceBatch();
                        batch.Add(PropKind.RoundTable, f.P(0, 0), 0);
                        foreach (var d in chairs == 2 ? new[] { f.U, -f.U } : new[] { f.U * side })
                            batch.Add(PropKind.Chair, f.O + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                        batch.Item(f.P(0, 0, 0.76f));
                        // a walkway round it, clear of other furniture (it may cross a doorway's or the patrol stop's free
                        // floor: those are walkways too)
                        var all = PropFootprints.FootAt(PropKind.RoundTable, f.O, 0);
                        foreach (var p in batch.Pieces) all = Union(all, PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw));
                        if (Taken[room.Floor].Overlaps(Grow(all, 0.7f)) || !Inside.OnFloor(room.Floor, room.Id, all, 0.5f)) continue;
                        if (Placer.TryCommit(room, batch, 0.05f)) return true;
                    }
            return false;
        }

    }
}
