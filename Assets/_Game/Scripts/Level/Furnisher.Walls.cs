using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The furnisher: the groups along the walls (see <see cref="Furnisher"/>).</summary>
    public sealed partial class Furnisher
    {
        // ------------------------------------------------------------------ walls

        /// <summary>From a wall's line to the first place a group may start: the face of the wall at its end and 3 cm.</summary>
        static readonly float RunStart = LevelMetrics.WallThickness / 2f + 0.03f;
        /// <summary>Of the groups along a wall, this share leaves a step of free wall after it; the rest stand side by side.</summary>
        const float BreakChance = 0.15f;

        void Walls(PlanRoom room)
        {
            // a corridor is a walkway (1.7 m stays free in front of its things, far apart), a room keeps an aisle
            bool corridor = room.Type == RoomType.Corridor;
            foreach (var (w, n) in RunsOf(room)) // longest first: the big pieces get the long walls
                AlongWall(room, w, n, corridor ? 1.4f : Aisle + 0.1f, 3, corridor);
        }

        /// <summary>
        /// Groups of the room's set along one run of wall, from its start to its end: side by side as furniture stands in a
        /// room (now and then a step of bare wall after one), the first from the corner. What does not fit at a spot (too
        /// deep for the room, tall under a window, one too many) gives way to another group of the set before the spot is
        /// given up; the next try is just past whatever stood in the way. Stops when <paramref name="enough"/> says so (true).
        /// </summary>
        bool AlongWall(PlanRoom room, PlanWall w, Vector3 n, float walk, int attempts, bool corridor, System.Func<bool> enough = null)
        {
            float y = LevelLayout.FloorY(room.Floor);
            var u = new Vector3(w.Dir.x, 0, w.Dir.y);
            var start = new Vector3(w.A.x, y, w.A.y);
            float end = w.Length - RunStart;
            float t = corridor ? R(0.15f, 0.9f) : RunStart;
            while (t < end - 0.15f)
            {
                var face = start + u * t + n * (LevelMetrics.WallThickness / 2f);
                float placed = 0f;
                for (int attempt = 0; attempt < attempts && placed <= 0f; attempt++)
                {
                    var batch = new Batch();
                    float width = WallGroup(room, batch, face, u, n);
                    if (width <= 0f || t + width > end) continue;
                    // the group spans [t, t + width] along the wall: shift its pieces to the group's middle
                    var shift = u * (width / 2f);
                    for (int i = 0; i < batch.Pieces.Count; i++)
                    {
                        var p = batch.Pieces[i];
                        p.Pos += shift;
                        batch.Pieces[i] = p;
                    }
                    for (int i = 0; i < batch.Items.Count; i++) batch.Items[i] += shift;
                    for (int i = 0; i < batch.Drops.Count; i++) { var d = batch.Drops[i]; d.Spot += shift; batch.Drops[i] = d; }
                    if (Deep(room, face + shift, n, batch, walk) && TryCommit(room, batch, front: n, ahead: Mathf.Min(Aisle, walk))) placed = width;
                }
                if (placed <= 0f) { t = PastBlock(room.Floor, start, u, n, t); continue; }
                if (enough != null && enough()) return true;
                t += placed + (corridor ? R(4f, 10f) : Chance(BreakChance) && m_Only == null ? R(0.4f, 1.0f) : R(0f, 0.04f)); // (a lining of one piece: no breaks)
            }
            return false;
        }

        /// <summary>The walkway kept in front of an archive's lining: an archive's aisle, narrower than a room's (the walk check still keeps the room one piece).</summary>
        const float ArchiveAisle = 0.9f;

        /// <summary>
        /// An archive's walls lined with its shelving end to end (user, 2026-12-10: the archives with their walls full of
        /// shelving read best, the ones with bare walls between a few pieces read as empty): after the mixed pass, every run
        /// takes the layout's own shelf (chart shelving, or steel shelving of boxes) wherever one still fits, side by side.
        /// </summary>
        void LineArchive(PlanRoom room)
        {
            if (room.Type != RoomType.Archive) return;
            // (the walk spots taken again, into the aisle before the walls: the rest of the room's passes keep them)
            m_Lining = true;
            try { BeginRoomWalk(room); }
            finally { m_Lining = false; }
            m_Only = ArchiveLayoutOf(m_L.Seed, room.Id) == ArchiveLayout.Charts ? PropKind.ChartShelf : PropKind.ArchiveShelf;
            try
            {
                foreach (var (w, n) in RunsOf(room))
                    AlongWall(room, w, n, ArchiveAisle - Facing, 1, false); // (Deep looks on past the walk by Facing, in 0.25 m steps; the walk check keeps the room one piece)
            }
            finally { m_Only = null; }
        }

        readonly List<Rect> m_Probe = new();

        /// <summary>Set: <see cref="WallGroup"/> puts just this piece (one reserved before the room's own set, see <see cref="Station"/>).</summary>
        PropKind? m_Only;

        /// <summary>
        /// The garage's car upgrade station whole (4.9 m, a gantry over a bench): against the hall's longest wall it fits,
        /// before the hall's own benches and racks take the walls. Put in later in the place of a piece, a crowded hall
        /// had no wall left for it and it shrank to a toy (<see cref="HouseFeatures.PointOfInterest"/> keeps it as it is).
        /// </summary>
        void Station(PlanRoom room)
        {
            if (room.Type != RoomType.Workshop || HouseFeatures.PointOfInterestKind(HouseFeatures.LocationOf(m_L.Kind)) != PropKind.Workbench) return;
            if (m_L.Props.Exists(p => p.Kind == PropKind.Workbench)) return;
            float need = FootprintOf(PropKind.Workbench).width + 2f * RunStart;
            m_Only = PropKind.Workbench;
            try
            {
                foreach (var (w, n) in RunsOf(room))
                    if (w.Length >= need && AlongWall(room, w, n, Aisle + 0.1f, 1, false, () => true)) return;
            }
            finally { m_Only = null; }
        }

        /// <summary>
        /// Where along a wall the next try goes after nothing fitted at <paramref name="t"/>: just past the furniture or the
        /// kept spot (a doorway's step, a stair's approach) standing at the wall there, else a quarter of a metre on. Stepping
        /// half a metre blindly left a hole after every piece that was in the way.
        /// </summary>
        float PastBlock(int floor, Vector3 start, Vector3 u, Vector3 n, float t)
        {
            var a = start + u * t + n * (LevelMetrics.WallThickness / 2f + 0.02f);
            var b = start + u * (t + 0.25f) + n * (LevelMetrics.WallThickness / 2f + 0.9f);
            var probe = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            m_Probe.Clear();
            m_Taken[floor].Query(probe, m_Probe);
            m_Keep[floor].Query(probe, m_Probe);
            if (m_Probe.Count == 0) return t + 0.25f;
            float far = t;
            var s0 = new Vector3(start.x, 0, start.z);
            foreach (var r in m_Probe)
            {
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMin, 0, r.yMin) - s0, u));
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMax, 0, r.yMin) - s0, u));
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMin, 0, r.yMax) - s0, u));
                far = Mathf.Max(far, Vector3.Dot(new Vector3(r.xMax, 0, r.yMax) - s0, u));
            }
            // the next group's footprint must keep the commit's gap (4 cm) from it
            return Mathf.Max(t + 0.05f, far + 0.05f);
        }

        /// <summary>
        /// The room's walls as runs: collinear pieces of wall that meet end to end (one for each room behind it) are one
        /// straight face on this side — furnished one by one, every joint between them broke the row with a gap.
        /// Longest first; rails, curves and runs under 0.9 m left out (as <see cref="FacesOf"/>).
        /// </summary>
        List<(PlanWall w, Vector3 n)> RunsOf(PlanRoom room)
        {
            var parts = new List<(Vector2 n, float line, float a, float b, PlanWall w)>();
            foreach (var w in m_P.Walls)
            {
                if (w.Floor != room.Floor || w.Railing || w.Shaped || w.Length < 0.01f) continue;
                if (w.RoomA != room.Id && w.RoomB != room.Id) continue;
                var d = w.Dir;
                var n = new Vector2(-d.y, d.x);
                var mid = w.At(w.Length / 2f);
                if (!InRoom(room.Floor, room.Id, mid.x + n.x * 0.3f, mid.y + n.y * 0.3f)) n = -n;
                if (!InRoom(room.Floor, room.Id, mid.x + n.x * 0.3f, mid.y + n.y * 0.3f)) continue;
                // along the run: the direction that keeps the room on the left of it, as for every piece of it
                var along = new Vector2(n.y, -n.x);
                float ta = Vector2.Dot(w.A, along), tb = Vector2.Dot(w.B, along);
                parts.Add((n, Vector2.Dot(w.A, n), Mathf.Min(ta, tb), Mathf.Max(ta, tb), w));
            }
            parts.Sort((p, q) =>
            {
                int c = Mathf.RoundToInt(p.n.x * 10f).CompareTo(Mathf.RoundToInt(q.n.x * 10f));
                if (c == 0) c = Mathf.RoundToInt(p.n.y * 10f).CompareTo(Mathf.RoundToInt(q.n.y * 10f));
                if (c == 0) c = Mathf.RoundToInt(p.line * 100f).CompareTo(Mathf.RoundToInt(q.line * 100f));
                return c != 0 ? c : p.a.CompareTo(q.a);
            });
            var list = new List<(PlanWall w, Vector3 n)>();
            for (int i = 0; i < parts.Count;)
            {
                var p = parts[i];
                float a = p.a, b = p.b;
                int j = i + 1;
                for (; j < parts.Count; j++)
                {
                    var q = parts[j];
                    if ((q.n - p.n).sqrMagnitude > 1e-4f || Mathf.Abs(q.line - p.line) > 0.01f || q.a > b + 0.01f) break;
                    b = Mathf.Max(b, q.b);
                }
                if (j == i + 1)
                {
                    // (as a merged run: the room on its left — a piece seen from its other side comes reversed, FaceInto)
                    if (p.w.Length >= 0.9f) list.Add(FaceInto(p.w, (x, z) => Vector2.Dot(new Vector2(x, z) - p.w.At(p.w.Length / 2f), p.n) > 0f));
                }
                else if (b - a >= 0.9f)
                {
                    var along = new Vector2(p.n.y, -p.n.x);
                    list.Add((new PlanWall { Floor = room.Floor, A = p.n * p.line + along * a, B = p.n * p.line + along * b, RoomA = room.Id }, new Vector3(p.n.x, 0, p.n.y)));
                }
                i = j;
            }
            list.Sort((p, q) => q.w.Length.CompareTo(p.w.Length));
            return list;
        }

        /// <summary>
        /// A walkway stays in front of a group along a wall: <paramref name="walk"/> of the room's floor, and no other
        /// furniture within <see cref="Facing"/> more — the walkability check wants more room between two pieces than
        /// between a piece and a bare wall (<see cref="Walk"/>: the navmesh erodes more around furniture).
        /// </summary>
        bool Deep(PlanRoom room, Vector3 face, Vector3 n, Batch b, float walk = Aisle + 0.1f)
        {
            // the whole footprint, pushed walk further into the room, must still be the room's floor
            var u = Vector3.Cross(Vector3.up, n);
            foreach (var p in b.Pieces)
            {
                var r = FootAt(p.Kind, p.Pos, p.Yaw);
                if (!Clear(new Vector3(r.xMin, 0, r.yMin)) || !Clear(new Vector3(r.xMax, 0, r.yMin))
                    || !Clear(new Vector3(r.xMin, 0, r.yMax)) || !Clear(new Vector3(r.xMax, 0, r.yMax))) return false;
            }
            return true;

            bool Clear(Vector3 c)
            {
                for (float d = 0f; d <= walk + Facing + 0.01f; d += 0.25f)
                {
                    var q = c + n * d;
                    if (d <= walk + 0.01f && !InRoom(room.Floor, room.Id, q.x, q.z)) return false;
                    if (d > 0.2f && m_Taken[room.Floor].Contains(new Vector2(q.x, q.z))) return false;
                }
                return true;
            }
        }

        /// <summary>One group along a wall, laid out from the wall's face (u along it from 0 to the returned width, n into the room).</summary>
        float WallGroup(PlanRoom room, Batch b, Vector3 face, Vector3 u, Vector3 n)
        {
            var f = new Frame(face, u, n);
            float Single(PropKind k, float w)
            {
                b.Add(k, f.P(0, BackOf(k)), f.Face);
                return w;
            }
            // a thing on the wall (a clock, a board, a cabinet) — nothing on the floor to walk into
            float Hung(PropKind k, float w)
            {
                b.Add(k, f.P(0, BackOf(k)), f.Face, solid: false);
                return w;
            }
            // the hospital's advanced PC: the nurse's workstation (screens on a pole), its tall stool before it, something on the desk
            float AdvancedDesk()
            {
                b.Add(PropKind.AdvancedPc, f.P(0, BackOf(PropKind.AdvancedPc)), f.Face);
                b.Add(PropKind.TallStool, f.P(R(-0.2f, 0.2f), BackOf(PropKind.AdvancedPc) + FootprintOf(PropKind.AdvancedPc).height / 2f + 0.8f) /* (pushed back: clear of the drawers' pull) */, f.Back + R(-30f, 30f));
                if (Chance(0.6)) b.Item(f.P(AdvancedPcLoot.x, BackOf(PropKind.AdvancedPc) + AdvancedPcLoot.y, AdvancedPcTop));
                return FootprintOf(PropKind.AdvancedPc).width + 0.1f;
            }
            // lying along the wall (its side to it): beds, a rowing machine
            float Along(PropKind k, float du = 0f)
            {
                var r = FootprintOf(k);
                b.Add(k, f.P(du, r.width / 2f + WallGap), f.Face + 90f);
                return r.height + 0.05f;
            }
            float Clock(float w)
            {
                if (Chance(0.3)) b.Add(PropKind.WallClock, f.P(0, BackOf(PropKind.WallClock)), f.Face, solid: false); // over something low
                return w;
            }
            if (m_Only is PropKind only) return Single(only, FootprintOf(only).width + 0.05f);
            int roll = m_Rng.Next(100);
            switch (room.Type)
            {
                case RoomType.Bedroom:
                    if (roll < 40) { Single(PropKind.Wardrobe, 1.25f); return 1.25f; }
                    if (roll < 65) { Single(PropKind.Dresser, 1.05f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.Dresser), 0.86f)); return 1.05f; }
                    if (roll < 78) return Single(PropKind.Armchair, 0.9f);
                    if (roll < 90) return Single(PropKind.FloorLamp, 0.5f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Living:
                    if (roll < 28) { Single(PropKind.TvStand, 1.45f); return 1.45f; }
                    if (roll < 50) { Single(PropKind.Bookshelf, 1.25f); return 1.25f; }
                    if (roll < 64) return Single(PropKind.Armchair, 0.9f);
                    if (roll < 76) { Single(PropKind.Dresser, 1.05f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.Dresser), 0.86f)); return 1.05f; }
                    if (roll < 88) return Single(PropKind.FloorLamp, 0.5f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.FlatHall:
                    if (roll < 45) return Single(PropKind.Wardrobe, 1.25f);
                    if (roll < 70) return Single(PropKind.UmbrellaStand, 0.35f);
                    return Single(PropKind.CoatRack, 0.9f);
                case RoomType.Bathroom:
                    if (roll < 60) return Single(PropKind.WashingMachine, 0.65f);
                    return Single(PropKind.SanitaryBin, 0.35f);
                case RoomType.Corridor when m_L.PlanKind == HouseKind.Apartments:
                    // the landing: a notice board, the fire hose cabinet (the lift is a real one now: PlanGenerator.LiftDoorways)
                    if (roll < 50) return Hung(PropKind.NoticeBoard, 1.25f);
                    if (roll < 80) return Hung(PropKind.FireCabinet, 0.45f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Lobby when m_L.PlanKind == HouseKind.Apartments:
                    // the entrance hall: the mailboxes, the notice board, a bench and a plant
                    if (roll < 45) return Hung(PropKind.Mailboxes, 1.25f);
                    if (roll < 65) return Hung(PropKind.NoticeBoard, 1.25f);
                    if (roll < 85) return Single(PropKind.CorridorBench, 1.45f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Corridor when m_L.PlanKind == HouseKind.Hospital:
                    // a ward corridor: trolleys and chairs along the walls, far apart (the beds pass in the middle)
                    if (roll < 22) return Along(PropKind.Gurney);
                    if (roll < 40) return Single(PropKind.WaitingSeats, 2.5f);
                    if (roll < 55) return Single(PropKind.Wheelchair, 0.75f);
                    if (roll < 68) return Single(PropKind.LinenCart, 0.75f);
                    if (roll < 80) return Single(PropKind.MedicationCart, 1.05f);
                    if (roll < 90) return Hung(PropKind.HandSanitizer, 0.3f);
                    return Hung(PropKind.FireCabinet, 0.45f);
                case RoomType.ChargingStation:
                    if (roll < 28) return Single(PropKind.BatteryStack, 0.95f);
                    if (roll < 46) return Single(PropKind.ScrapShrine, 1.5f);
                    if (roll < 62) return Hung(PropKind.ConduitGrowth, 1.3f);
                    if (roll < 78) { b.Add(PropKind.CableMass, f.P(0, 0.65f), f.Face, solid: false); return 2.1f; }
                    if (roll < 88) return Single(PropKind.ChargingDock, 1.2f); // a spare dock
                    return Row(f, b, PropKind.BatteryStack, 2, 0.95f);
                case RoomType.Corridor:
                    // corridors are walkways: only slim things, far apart (Walls keeps 1.7 m free in front of them)
                    if (roll < 28) return Hung(PropKind.FireCabinet, 0.45f);
                    if (roll < 52) return Hung(PropKind.NoticeBoard, 1.25f);
                    if (roll < 70) return Single(PropKind.BinPair, 0.75f);
                    if (roll < 84) return Single(PropKind.UmbrellaStand, 0.35f);
                    return Single(PropKind.CorridorBench, 1.45f);
                case RoomType.Hall:
                    if (roll < 26) return Single(PropKind.Plant, 0.75f); // stair halls stay clear (no vending machines: they look like ATMs)
                    if (roll < 34) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 40) return Single(PropKind.CoatRack, 0.9f);
                    if (roll < 46) return Single(PropKind.Armchair, 0.9f);
                    if (roll < 58) { Single(PropKind.DisplayCase, 1.05f); return Clock(1.05f); }
                    if (roll < 72) { Single(PropKind.HallBench, 1.85f); if (Chance(0.4)) b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.HallBench), 0.455f)); return 1.85f; }
                    if (roll < 82) return Single(PropKind.DirectoryBoard, 0.85f);
                    if (roll < 92) return Single(PropKind.PlanterLarge, 1.05f);
                    { b.Add(PropKind.Sculpture, f.P(0, 0.45f), f.Face); return 0.7f; }
                case RoomType.Lobby when Dental:
                    // a dental practice's waiting room: seats along the walls, the fish tank, the oral-care stand, plants, magazines, water
                    if (roll < 36) return Single(PropKind.WaitingSeats, 2.5f);
                    if (roll < 46) return Single(PropKind.Aquarium, FootprintOf(PropKind.Aquarium).width + 0.1f);
                    if (roll < 54) return Single(PropKind.OralCareDisplay, FootprintOf(PropKind.OralCareDisplay).width + 0.1f);
                    if (roll < 68) return Single(PropKind.Plant, 0.75f);
                    if (roll < 78) return Single(PropKind.MagazineRack, 0.6f);
                    if (roll < 86) return Single(PropKind.WaterCooler, 0.5f);
                    if (roll < 94) return Hung(PropKind.HandSanitizer, 0.3f);
                    return Single(PropKind.CoatRack, 0.6f);
                case RoomType.Lobby when Eye:
                    // an optician's: the wall of frames, seats along the walls, a frame tower, plants, a mirror's worth of wall, water
                    if (roll < 26) { Single(PropKind.FrameDisplayWall, FootprintOf(PropKind.FrameDisplayWall).width + 0.05f); if (Chance(0.4)) b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.FrameDisplayWall) + FrameWallLoot, FrameWallTop)); return FootprintOf(PropKind.FrameDisplayWall).width + 0.05f; }
                    if (roll < 54) return Single(PropKind.WaitingSeats, 2.5f);
                    if (roll < 62) return Single(PropKind.FrameDisplayTower, FootprintOf(PropKind.FrameDisplayTower).width + 0.2f);
                    if (roll < 76) return Single(PropKind.Plant, 0.75f);
                    if (roll < 84) return Single(PropKind.MagazineRack, 0.6f);
                    if (roll < 92) return Single(PropKind.WaterCooler, 0.5f);
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.Lobby when m_L.PlanKind == HouseKind.Hospital:
                    // the admissions' waiting area: rows of seats, water, a wheelchair or two by the door
                    if (roll < 40) return Single(PropKind.WaitingSeats, 2.5f);
                    if (roll < 52) return Single(PropKind.Wheelchair, 0.75f);
                    if (roll < 62) return Single(PropKind.WaterCooler, 0.5f);
                    if (roll < 72) return Single(PropKind.VendingMachine, 1.0f);
                    if (roll < 82) return Hung(PropKind.HandSanitizer, 0.3f);
                    if (roll < 92) return Single(PropKind.Plant, 0.75f);
                    return Single(PropKind.MagazineRack, 0.6f);
                case RoomType.Lobby when m_L.PlanKind == HouseKind.Garage:
                    // the waiting area: chairs along the wall, the tyre display, coffee and water, a rack of brochures
                    if (roll < 30) return Row(f, b, PropKind.GuestChair, 3, 0.65f);
                    if (roll < 48) return Single(PropKind.TireRack, 2.1f);
                    if (roll < 58) return Single(PropKind.VendingMachine, 1.0f);
                    if (roll < 66) return Single(PropKind.WaterCooler, 0.5f);
                    if (roll < 76) { b.Add(PropKind.Sofa, f.P(0, BackOf(PropKind.Sofa)), f.Face); b.Add(PropKind.CoffeeTable, f.P(0, 1.35f), f.Face); b.Item(f.P(0, 1.35f, 0.42f)); return 2.25f; }
                    if (roll < 84) return Single(PropKind.MagazineRack, 0.6f);
                    if (roll < 92) return Single(PropKind.Plant, 0.75f);
                    return Single(PropKind.TireStack, 0.85f);
                case RoomType.Lobby:
                    if (roll < 18) { b.Add(PropKind.Sofa, f.P(0, BackOf(PropKind.Sofa)), f.Face); b.Add(PropKind.CoffeeTable, f.P(0, 1.35f), f.Face); b.Item(f.P(0, 1.35f, 0.42f)); return 2.25f; }
                    if (roll < 30) { b.Add(PropKind.Lockers, f.P(-0.525f, BackOf(PropKind.Lockers)), f.Face); b.Add(PropKind.Lockers, f.P(0.525f, BackOf(PropKind.Lockers)), f.Face); return 2.1f; }
                    if (roll < 40) return Single(PropKind.Plant, 0.75f);                  // no vending machines
                    if (roll < 48) return Single(PropKind.Lockers, 1.05f);                 // lockers to open instead of a plant
                    if (roll < 54) return Single(PropKind.CoatRack, 0.9f);
                    if (roll < 60) return Single(PropKind.FloorLamp, 0.45f);
                    if (roll < 70) return Single(PropKind.LogoTotem, 0.85f);
                    if (roll < 80) return Row(f, b, PropKind.InfoKiosk, 2, 0.7f);
                    if (roll < 90) return Single(PropKind.PlanterLarge, 1.05f);
                    return Single(PropKind.DirectoryBoard, 0.85f);
                case RoomType.Office when Clinic && m_Practice == Practice.Consulting:
                    // a doctor's consulting room: the desk and a chair for the patient, the couch, a screen, a basin, the scales
                    if (roll < 22)
                    {
                        b.Add(PropKind.DoctorDesk, f.P(-0.5f, BackOf(PropKind.DoctorDesk)), f.Face);
                        b.Add(PropKind.Chair, f.P(-0.8f, 1.1f), f.Back);
                        b.Add(PropKind.GuestChair, f.P(0.6f, BackOf(PropKind.GuestChair)), f.Face);
                        b.Item(f.P(-0.15f, BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                        return Clock(2.1f);
                    }
                    if (roll < 36) { float w = Along(PropKind.ExamTable); b.Item(f.P(0, 0.35f + WallGap, 0.725f)); return w; }
                    if (roll < 45 && !m_InRoom.ContainsKey(PropKind.PrivacyScreen)) { b.Add(PropKind.PrivacyScreen, f.P(0, 0.35f), f.Face); return 1.65f; }
                    if (roll < 56) { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                    if (roll < 64 && !m_InRoom.ContainsKey(PropKind.MirrorSink)) return Single(PropKind.MirrorSink, 0.75f); // (one basin, one screen)
                    if (roll < 71) return Single(PropKind.WeighingScale, 0.45f);
                    if (roll < 80) return Row(f, b, PropKind.GuestChair, 2, 0.65f);
                    if (roll < 87) { Single(PropKind.FilingCabinet, 0.5f); b.Item(f.P(0, BackOf(PropKind.FilingCabinet), 1.305f)); return 0.5f; }
                    if (roll < 93) return Single(PropKind.CoatRack, 0.9f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Office when Clinic && m_Practice == Practice.Records:
                    // the records office: the computer on wheels, files along the walls, the copier
                    if (roll < 14) return Single(PropKind.MedWorkstation, 0.85f);
                    if (roll < 20) return Row(f, b, PropKind.GuestChair, 2, 0.65f);
                    if (roll < 46) { Row(f, b, PropKind.FilingCabinet, 3, 0.5f); b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.FilingCabinet), 1.305f)); return Clock(1.55f); }
                    if (roll < 62) { Single(PropKind.Shelf, 2.05f); if (Chance(0.6)) b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.Shelf), ShelfLevels[m_Rng.Next(3)])); return 2.05f; }
                    if (roll < 72) { Single(PropKind.Copier, 1.0f); b.Item(f.P(0.2f, BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
                    if (roll < 81) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 90) return Row(f, b, PropKind.GuestChair, 2, 0.65f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Office when Clinic:
                    // the on-call room: a bed to lie down on, the staff's lockers, an armchair, water
                    if (roll < 26)
                    {
                        b.Add(PropKind.Daybed, f.P(-0.3f, BackOf(PropKind.Daybed)), f.Face);
                        b.Add(PropKind.NightTable, f.P(1.0f, BackOf(PropKind.NightTable)), f.Face);
                        b.Item(f.P(1.0f, BackOf(PropKind.NightTable), 0.405f));
                        return 2.6f;
                    }
                    if (roll < 46) return Row(f, b, PropKind.Lockers, 2, 1.05f);
                    if (roll < 58) return Single(PropKind.Armchair, 0.9f);
                    if (roll < 68) return Single(PropKind.CoatRack, 0.9f);
                    if (roll < 76) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 86) { Single(PropKind.Bookshelf, 1.05f); return Clock(1.05f); }
                    if (roll < 93) return Single(PropKind.MirrorSink, 0.75f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Office:
                    if (roll < 20)
                    {   // a work desk against the wall
                        b.Add(PropKind.Desk, f.P(0, 0.4f + WallGap), f.Face);
                        b.Add(PropKind.Chair, f.P(R(-0.1f, 0.1f), 1.2f), f.Back + R(-15f, 15f));
                        if (Chance(0.6)) b.Add(PropKind.DeskLamp, f.P(0.55f, 0.3f, DeskTop), f.Face, solid: false);
                        b.Item(f.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f));
                        if (!Chance(0.5)) return 1.65f;
                        b.Add(PropKind.FilePedestal, f.P(1.05f, BackOf(PropKind.FilePedestal)), f.Face); // its drawers beside it
                        return 2.55f;
                    }
                    if (roll < 32)
                    {   // the manager's desk: bookcase behind, the desk facing the room, a guest chair
                        b.Add(PropKind.Bookshelf, f.P(0, BackOf(PropKind.Bookshelf)), f.Face);
                        b.Add(PropKind.Chair, f.P(0, 0.85f), f.Face);
                        b.Add(PropKind.Desk, f.P(0, 1.6f), f.Back);
                        b.Add(PropKind.GuestChair, f.P(0, 2.4f), f.Back);
                        b.Item(f.P(R(-0.5f, 0.5f), 1.6f, DeskTop + 0.005f));
                        return 1.65f;
                    }
                    if (roll < 42)
                    {   // the boss's suite: credenza at the wall, the big desk in front of it facing the door, two guest chairs;
                        // the desk's drawers (the model's front) are at the boss's chair, far enough from the credenza for
                        // both to open
                        float doors = BackOf(PropKind.Credenza) + Foot[PropKind.Credenza].yMax + OpenReach(PropKind.Credenza);
                        float desk = doors + OpenReach(PropKind.ExecutiveDesk) + Foot[PropKind.ExecutiveDesk].yMax + 0.02f;
                        b.Add(PropKind.Credenza, f.P(0, BackOf(PropKind.Credenza)), f.Face);
                        b.Add(PropKind.Chair, f.P(0, desk - 0.82f), f.Face);
                        b.Add(PropKind.ExecutiveDesk, f.P(0, desk), f.Back);
                        b.Add(PropKind.GuestChair, f.P(-0.45f, desk + 0.83f), f.Back);
                        b.Add(PropKind.GuestChair, f.P(0.45f, desk + 0.83f), f.Back);
                        b.Item(f.P(R(-0.5f, 0.5f), desk - 0.02f, 0.765f));
                        b.Item(f.P(R(-0.5f, 0.5f), BackOf(PropKind.Credenza), 0.755f));
                        return Clock(1.85f);
                    }
                    if (roll < 50) { Single(PropKind.Safe, 0.85f); b.Item(f.P(0, BackOf(PropKind.Safe), 1.02f)); return 0.85f; }
                    if (roll < 58) { b.Add(PropKind.Bookshelf, f.P(-0.51f, BackOf(PropKind.Bookshelf)), f.Face); b.Add(PropKind.Bookshelf, f.P(0.51f, BackOf(PropKind.Bookshelf)), f.Face); return 2.05f; }
                    if (roll < 66) { Row(f, b, PropKind.FilingCabinet, 2, 0.5f); b.Item(f.P(R(-0.2f, 0.2f), BackOf(PropKind.FilingCabinet), 1.305f)); return Clock(1.05f); }
                    if (roll < 73) { Single(PropKind.Credenza, 1.65f); b.Item(f.P(R(-0.5f, 0.5f), BackOf(PropKind.Credenza), 0.755f)); return Clock(1.65f); }
                    if (roll < 80) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return Clock(0.95f); }
                    if (roll < 86 && !m_Printer) { m_Printer = true; return Single(PropKind.Printer, 0.65f); }
                    if (roll < 93) return Row(f, b, PropKind.GuestChair, 2, 0.65f);
                    return Single(PropKind.Lockers, 1.05f);
                case RoomType.OpenSpace:
                    if (roll < 8 && !m_Printer) { m_Printer = true; return Single(PropKind.Printer, 0.65f); } // one per room, rarely
                    if (roll < 30) { b.Add(PropKind.Cabinet, f.P(-0.475f, BackOf(PropKind.Cabinet)), f.Face); b.Add(PropKind.Cabinet, f.P(0.475f, BackOf(PropKind.Cabinet)), f.Face); b.Item(f.P(0.4f, BackOf(PropKind.Cabinet), CabinetTop)); return Clock(1.9f); }
                    if (roll < 40) { Single(PropKind.StandingDesk, 1.45f); b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.StandingDesk), 1.105f)); return 1.45f; }
                    if (roll < 48) return Row(f, b, PropKind.FilePedestal, 2, 0.45f);
                    if (roll < 56) return Single(PropKind.MobileWhiteboard, 1.45f);
                    if (roll < 64) return Single(PropKind.SofaPod, 1.85f);
                    if (roll < 72) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 82) { b.Add(PropKind.Desk, f.P(0, 0.4f + WallGap), f.Face); b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back); b.Item(f.P(0.3f, 0.5f, DeskTop + 0.005f)); return 1.65f; }
                    if (roll < 92) return Single(PropKind.PlanterDivider, 1.65f);
                    return Single(PropKind.TrashBin, 0.45f);
                case RoomType.Meeting:
                    if (roll < 20) { Single(PropKind.TvStand, 1.45f); return 1.45f; }
                    if (roll < 34) { b.Add(PropKind.Whiteboard, f.P(0, 0.14f), f.Face); return 1.95f; }
                    if (roll < 50)
                    {   // the projector screen over the AV cabinet
                        b.Add(PropKind.AvCredenza, f.P(0, BackOf(PropKind.AvCredenza)), f.Face);
                        b.Add(PropKind.ProjectorScreen, f.P(0, BackOf(PropKind.ProjectorScreen)), f.Face, solid: false);
                        b.Item(f.P(R(-0.6f, 0.1f), BackOf(PropKind.AvCredenza), 0.755f));
                        return 2.05f;
                    }
                    if (roll < 60) return Single(PropKind.Flipchart, 0.75f);
                    if (roll < 70) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return Clock(0.95f); }
                    if (roll < 78) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 90) return Row(f, b, PropKind.MeetingChair, 2, 0.62f);
                    { Single(PropKind.Credenza, 1.65f); b.Item(f.P(R(-0.5f, 0.5f), BackOf(PropKind.Credenza), 0.755f)); return Clock(1.65f); }
                case RoomType.Kitchen:
                    if (!m_Fridge) return Single(PropKind.Fridge, 0.75f); // every kitchen has its fridge
                    if (!m_Table)
                    {   // and its table: by the wall, a chair on each side of it
                        var table = f.P(0, 0.5f + WallGap);
                        b.Add(PropKind.RoundTable, table, 0);
                        foreach (var d in new[] { f.U, -f.U }) b.Add(PropKind.Chair, table + d * 0.95f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                        b.Item(table + Vector3.up * 0.76f);
                        return 2.6f;
                    }
                    if (roll < 26)
                    {   // the kitchen run: sink, cooker (or the dishwasher), worktop with the microwave and the coffee machine, cupboards over it
                        b.Add(PropKind.KitchenSink, f.P(-1.52f, BackOf(PropKind.KitchenSink)), f.Face);
                        var mid = Chance(0.5) ? PropKind.Stove : PropKind.Dishwasher;
                        b.Add(mid, f.P(-0.62f, BackOf(mid)), f.Face);
                        b.Add(PropKind.KitchenCounter, f.P(0.92f, BackOf(PropKind.KitchenCounter)), f.Face);
                        // the counter has its microwave at its local −X: the coffee machine on the other end
                        var cx = Quaternion.Euler(0, f.Face, 0) * Vector3.right;
                        b.Add(PropKind.CoffeeMachine, f.P(0.92f, BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + cx * 0.75f, f.Face, solid: false);
                        b.Add(PropKind.WallCabinet, f.P(-1.52f, BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                        b.Add(PropKind.WallCabinet, f.P(0.92f, BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                        b.Item(f.P(0.9f, BackOf(PropKind.KitchenCounter), 0.93f));
                        return 4.3f;
                    }
                    if (roll < 40)
                    {   // a shorter run: the sink and a worktop
                        b.Add(PropKind.KitchenSink, f.P(-1.22f, BackOf(PropKind.KitchenSink)), f.Face);
                        b.Add(PropKind.KitchenCounter, f.P(0.62f, BackOf(PropKind.KitchenCounter)), f.Face);
                        b.Add(PropKind.WallCabinet, f.P(-1.22f, BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                        b.Item(f.P(0.3f, BackOf(PropKind.KitchenCounter), 0.93f));
                        return 3.7f;
                    }
                    // the fridge is there already (one a kitchen): drawers, a pantry, the water, the recycling, the bin
                    if (roll < 50) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 58) { Single(PropKind.PantryCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.PantryCabinet), 0.915f)); return 0.95f; }
                    if (roll < 66) return Single(PropKind.RecyclingBins, 1.25f);
                    if (roll < 72) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 84)
                    {   // a table pushed against the wall, two chairs at it
                        b.Add(PropKind.DiningTable, f.P(0, 0.45f + WallGap), f.Face);
                        b.Add(PropKind.Chair, f.P(-0.42f, 1.25f), f.Back);
                        b.Add(PropKind.Chair, f.P(0.42f, 1.25f), f.Back);
                        b.Item(f.P(R(-0.5f, 0.5f), 0.4f, 0.755f));
                        return Clock(1.65f);
                    }
                    if (roll < 92) return Single(PropKind.TrashBin, 0.45f);
                    { Single(PropKind.PantryCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.PantryCabinet), 1.315f)); return 0.95f; }
                case RoomType.Server:
                    if (roll < 45)
                    {
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.ServerRack, f.P(i * 0.72f, BackOf(PropKind.ServerRack)), f.Face);
                        return 2.2f;
                    }
                    if (roll < 56) return Row(f, b, PropKind.NetworkCabinet, 2, 0.62f);
                    if (roll < 66) return Single(PropKind.CracUnit, 1.05f);
                    if (roll < 75) return Single(PropKind.TapeLibrary, 1.25f);
                    if (roll < 84) { Row(f, b, PropKind.UpsUnit, 2, 0.55f); b.Item(f.P(R(-0.2f, 0.2f), BackOf(PropKind.UpsUnit), 0.985f)); return 1.15f; }
                    if (roll < 92) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    { Single(PropKind.CrashCart, 0.65f); b.Item(f.P(0, BackOf(PropKind.CrashCart), 0.815f)); return 0.65f; }
                case RoomType.Workshop:
                    // the benches and machines along the walls behind the bays: a real shop's equipment list
                    if (roll < 22) { Single(PropKind.ToolChest, 1.2f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.ToolChest) + 0.1f, 1.06f)); return 1.2f; } // (in front of the hutch at the back of its top: garage_shop.py)
                    if (roll < 34) return Single(PropKind.TireRack, 2.1f);
                    if (roll < 42) return Single(PropKind.TireChanger, 1.2f);
                    if (roll < 50) return Single(PropKind.WheelBalancer, 1.2f);
                    if (roll < 56) return Single(PropKind.AirCompressor, 1.3f);
                    if (roll < 64) { Single(PropKind.OilDrums, 1.25f); return 1.25f; }
                    if (roll < 70) return Single(PropKind.WeldingCart, 0.7f);
                    if (roll < 76) return Single(PropKind.EngineHoist, 1.0f);
                    if (roll < 86) { Single(PropKind.WorkTable, 1.7f); b.Item(f.P(R(-0.5f, 0.5f), BackOf(PropKind.WorkTable), DeskTop + 0.005f)); return 1.7f; }
                    if (roll < 93) return Hung(PropKind.HoseReel, 0.6f);
                    { Single(PropKind.MetalShelving, 1.85f); if (Chance(0.7)) b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.MetalShelving), StorageDecks[m_Rng.Next(3)])); return 1.85f; }
                case RoomType.Ward:
                    if (roll < 25) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 45) return Single(PropKind.GuestChair, 0.7f);
                    if (roll < 60) return Single(PropKind.VitalsMonitor, 0.7f);
                    if (roll < 72) return Hung(PropKind.HandSanitizer, 0.3f);
                    if (roll < 86) return Single(PropKind.Wheelchair, 0.75f);
                    return Single(PropKind.IvStand, 0.5f);
                case RoomType.NurseStation:
                    if (roll < 12) return roll < 8 ? AdvancedDesk() : Single(PropKind.MedWorkstation, 0.85f);
                    if (roll < 30) { Single(PropKind.MedicationCart, 1.05f); b.Item(f.P(0, BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
                    if (roll < 50) return Single(PropKind.LinenCart, 0.75f);
                    if (roll < 70) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 85) return Single(PropKind.VitalsMonitor, 0.7f);
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.Operating:
                    if (roll < 30) return Single(PropKind.ScrubSink, 1.6f);
                    if (roll < 55) { Single(PropKind.MedicationCart, 1.05f); b.Item(f.P(0, BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
                    if (roll < 75) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 88) return Single(PropKind.LinenCart, 0.75f);
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.Morgue:
                    // by what the morgue is (MorgueLayoutOf): the suite's counters and sinks, the cold room's parked trolleys,
                    // the old morgue's light box; the steel cabinet, the cart and the dispenser in any
                    switch (MorgueLayoutOf(m_L.Seed, room.Id))
                    {
                        case MorgueLayout.Suite:
                            if (roll < 30) return Single(PropKind.MorgueCounter, FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                            if (roll < 45) return Single(PropKind.ScrubSink, 1.6f);
                            if (roll < 58) return Along(PropKind.BodyTrolleyEmpty);
                            break;
                        case MorgueLayout.Cold:
                            if (roll < 22) return Along(PropKind.BodyTrolley);
                            if (roll < 40) return Along(PropKind.BodyTrolleySheet);
                            if (roll < 55) return Single(PropKind.MorgueCounter, FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                            break;
                        default:
                            if (roll < 20) return Hung(PropKind.XrayViewer, FootprintOf(PropKind.XrayViewer).width + 0.1f);
                            if (roll < 38) return Single(PropKind.MorgueCounter, FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                            if (roll < 50) return Along(PropKind.BodyTrolleySheet);
                            if (roll < 60) return Single(PropKind.ScrubSink, 1.6f);
                            break;
                    }
                    if (roll < 75) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 88) { Single(PropKind.MedicationCart, 1.05f); b.Item(f.P(0, BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.Pharmacy:
                    // by what the pharmacy is (PharmacyLayoutOf): the walls lined with its shelving (white, over a wooden base,
                    // or grey steel), the medicine fridge, carts, the stock room's boxes, the automated pharmacy's computer
                    switch (PharmacyLayoutOf(m_L.Seed, room.Id))
                    {
                        case PharmacyLayout.Stock:
                            if (roll < 55) return Single(PropKind.PharmacySteelShelf, FootprintOf(PropKind.PharmacySteelShelf).width + 0.02f);
                            if (roll < 66) return Single(PropKind.Boxes, 0.9f);
                            break;
                        case PharmacyLayout.Automated:
                            if (roll < 55) return Single(PropKind.PharmacyShelf, FootprintOf(PropKind.PharmacyShelf).width + 0.02f);
                            if (roll < 63) return Single(PropKind.MedWorkstation, 0.85f);
                            break;
                        default:
                        {
                            var shelf = PharmacyWood(m_L.Seed, room.Id) ? PropKind.PharmacyShelfWood : PropKind.PharmacyShelf;
                            if (roll < 60)
                            {
                                if (shelf == PropKind.PharmacyShelfWood && Chance(0.4)) b.Item(f.P(R(-0.4f, 0.4f), BackOf(shelf) + WoodShelfLedge, WoodShelfTop));
                                return Single(shelf, FootprintOf(shelf).width + 0.02f);
                            }
                            break;
                        }
                    }
                    if (roll < 75) return Single(PropKind.MedFridge, 0.75f);
                    if (roll < 88) { Single(PropKind.MedicationCart, 1.05f); b.Item(f.P(0, BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.Archive:
                    // by what the archive is (ArchiveLayoutOf), only its own: the walls lined with its shelving (charts, or
                    // steel shelving of boxes), the chart trolley, the film racks, the microfiche reader's desk, kick stools
                    // (the sorting table against a wall where the ranges took the middle: one a room)
                    if (roll < 12 && !m_InRoom.ContainsKey(PropKind.SortingTable))
                    {
                        b.Item(f.P(R(SortingLoot.x, SortingLoot.y), BackOf(PropKind.SortingTable), SortingTableTop));
                        return Single(PropKind.SortingTable, FootprintOf(PropKind.SortingTable).width + 0.1f);
                    }
                    switch (ArchiveLayoutOf(m_L.Seed, room.Id))
                    {
                        case ArchiveLayout.Charts:
                            if (roll < 62) { if (Chance(0.3)) b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.ChartShelf), ChartShelfTop)); return Single(PropKind.ChartShelf, FootprintOf(PropKind.ChartShelf).width + 0.02f); }
                            if (roll < 78) { Single(PropKind.FileTrolley, FootprintOf(PropKind.FileTrolley).width + 0.1f); b.Item(f.P(R(FileTrolleyLoot.x, FileTrolleyLoot.y), BackOf(PropKind.FileTrolley), FileTrolleyShelf)); return FootprintOf(PropKind.FileTrolley).width + 0.1f; }
                            if (roll < 88) return Single(PropKind.FilmRack, FootprintOf(PropKind.FilmRack).width + 0.05f);
                            return Single(PropKind.KickStool, 0.5f);
                        case ArchiveLayout.Compact:
                            if (roll < 60) { if (Chance(0.3)) b.Item(f.P(R(ArchiveShelfLoot.x, ArchiveShelfLoot.y), BackOf(PropKind.ArchiveShelf), ArchiveShelfTop)); return Single(PropKind.ArchiveShelf, FootprintOf(PropKind.ArchiveShelf).width + 0.02f); }
                            if (roll < 76) { Single(PropKind.MicroficheDesk, FootprintOf(PropKind.MicroficheDesk).width + 0.1f); b.Item(f.P(R(MicroficheLoot.x, MicroficheLoot.y), BackOf(PropKind.MicroficheDesk), MicroficheDeskTop)); return FootprintOf(PropKind.MicroficheDesk).width + 0.1f; }
                            if (roll < 88) { Single(PropKind.FileTrolley, FootprintOf(PropKind.FileTrolley).width + 0.1f); b.Item(f.P(R(FileTrolleyLoot.x, FileTrolleyLoot.y), BackOf(PropKind.FileTrolley), FileTrolleyShelf)); return FootprintOf(PropKind.FileTrolley).width + 0.1f; }
                            return Single(PropKind.KickStool, 0.5f);
                        default:
                            if (roll < 55) { if (Chance(0.3)) b.Item(f.P(R(ArchiveShelfLoot.x, ArchiveShelfLoot.y), BackOf(PropKind.ArchiveShelf), ArchiveShelfTop)); return Single(PropKind.ArchiveShelf, FootprintOf(PropKind.ArchiveShelf).width + 0.02f); }
                            if (roll < 78) { if (Chance(0.4)) b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.FilmRack), FilmRackTop)); return Single(PropKind.FilmRack, FootprintOf(PropKind.FilmRack).width + 0.02f); }
                            if (roll < 90) { Single(PropKind.MicroficheDesk, FootprintOf(PropKind.MicroficheDesk).width + 0.1f); b.Item(f.P(R(MicroficheLoot.x, MicroficheLoot.y), BackOf(PropKind.MicroficheDesk), MicroficheDeskTop)); return FootprintOf(PropKind.MicroficheDesk).width + 0.1f; }
                            return Single(PropKind.KickStool, 0.5f);
                    }
                case RoomType.IntensiveCare:
                    // round the beds, only the unit's own (user, 2026-12-10: a server-room cart, a tool-chest-like drawer cart and
                    // a red-cross cabinet read as a generic room): the red resuscitation cart, the wire supply cart, linen
                    // cupboards, the medicine fridge, the computer on wheels, a spare pump pole; the hand gel by the door
                    if (roll < 22) return Single(PropKind.IcuCrashCart, FootprintOf(PropKind.IcuCrashCart).width + 0.1f);
                    if (roll < 42) { Single(PropKind.SupplyCart, FootprintOf(PropKind.SupplyCart).width + 0.05f); b.Item(f.P(R(-0.12f, 0.12f), BackOf(PropKind.SupplyCart), SupplyCartShelf)); return FootprintOf(PropKind.SupplyCart).width + 0.05f; }
                    if (roll < 56) return Single(PropKind.LouvredCupboard, FootprintOf(PropKind.LouvredCupboard).width + 0.02f);
                    if (roll < 68) return Single(PropKind.MedFridge, 0.75f);
                    if (roll < 80) { Single(PropKind.ChartingCart, FootprintOf(PropKind.ChartingCart).width + 0.1f); b.Item(f.P(R(-0.15f, 0.15f), BackOf(PropKind.ChartingCart) + 0.02f, ChartingCartTop)); return FootprintOf(PropKind.ChartingCart).width + 0.1f; }
                    if (roll < 90) return Single(PropKind.InfusionPole, 0.7f);
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.Imaging:
                    // (the operator's computer: one, on wheels or the workstation with its screens on a pole — three office desks with PCs stood here)
                    if (roll < 22) return roll < 12 ? AdvancedDesk() : Single(PropKind.MedWorkstation, 0.85f);
                    if (roll < 35) return Single(PropKind.GuestChair, 0.7f);
                    if (roll < 60) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 80) return Single(PropKind.Wheelchair, 0.75f);
                    return Hung(PropKind.HandSanitizer, 0.3f);
                case RoomType.PaintBooth:
                    if (roll < 50) { Single(PropKind.PaintRack, 1.45f); b.Item(f.P(-0.3f, BackOf(PropKind.PaintRack), 0.95f)); return 1.45f; }
                    if (roll < 70) return Single(PropKind.ToolChest, 1.2f);
                    if (roll < 85) return Hung(PropKind.HoseReel, 0.6f);
                    return Single(PropKind.TireStack, 0.85f);
                case RoomType.Storage:
                    if (m_L.PlanKind == HouseKind.Garage && roll < 30) return Single(PropKind.TireRack, 2.1f); // the parts store keeps tyres too
                    if (roll < 86)
                    {
                        // empty pallet racks all round (no boxes on them: the decks are for loot): now and then a thing
                        // on an upper deck from the start, the bottom deck for the workers — three places along it
                        b.Add(PropKind.StorageRack, f.P(0, BackOf(PropKind.StorageRack)), f.Face);
                        if (Chance(0.5)) b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.StorageRack), ShelfLevels[1 + m_Rng.Next(2)]));
                        foreach (float along in new[] { -0.62f, 0f, 0.62f })
                            b.Drops.Add(new StorageDrop { Spot = f.P(along, BackOf(PropKind.StorageRack), Enemies.CargoMotion.ShelfTop + 0.02f), Facing = -f.N, Shelf = true });
                        return 2.05f;
                    }
                    // the rest of the walls: boxes, drums, crates
                    if (roll < 91) { b.Add(PropKind.Boxes, f.P(-0.2f, 0.45f), f.Face + m_Rng.Next(4) * 90f); return 1.2f; }
                    if (roll < 95) return Single(PropKind.DrumPair, 0.95f);
                    if (roll < 98) { Single(PropKind.CrateStack, 1.25f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.CrateStack), 1.385f)); return 1.25f; }
                    return Single(PropKind.RollingCage, 0.95f);
                case RoomType.Restroom:
                    if (roll < 38)
                    {
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.ToiletStall, f.P(i * 1.06f, BackOf(PropKind.ToiletStall)), f.Face);
                        b.Item(f.P(0, 2.1f));
                        return 3.2f;
                    }
                    if (roll < 52)
                    {   // basins with mirrors, the hand dryer beside them
                        b.Add(PropKind.MirrorSink, f.P(-0.62f, BackOf(PropKind.MirrorSink)), f.Face);
                        b.Add(PropKind.MirrorSink, f.P(0.18f, BackOf(PropKind.MirrorSink)), f.Face);
                        b.Add(PropKind.HandDryer, f.P(0.82f, BackOf(PropKind.HandDryer)), f.Face, solid: false);
                        if (Chance(0.4)) b.Item(f.P(-0.62f, BackOf(PropKind.MirrorSink), 0.86f));
                        return 2.0f;
                    }
                    if (roll < 64)
                    {   // the double vanity, the towels beside it
                        b.Add(PropKind.DoubleSink, f.P(-0.15f, BackOf(PropKind.DoubleSink)), f.Face);
                        b.Add(PropKind.TowelDispenser, f.P(0.82f, BackOf(PropKind.TowelDispenser)), f.Face, solid: false);
                        if (Chance(0.4)) b.Item(f.P(-0.15f, BackOf(PropKind.DoubleSink) + 0.05f, 0.855f));
                        return 2.0f;
                    }
                    if (roll < 74) return Row(f, b, PropKind.Urinal, 3, 0.7f);
                    if (roll < 82) return Single(PropKind.JanitorCart, 0.95f);
                    if (roll < 88) return Hung(PropKind.ChangingTable, 0.95f);
                    if (roll < 94) return Single(PropKind.SanitaryBin, 0.35f);
                    return Single(PropKind.TrashBin, 0.45f);
                case RoomType.Lounge:
                    if (roll < 16)
                    {
                        b.Add(PropKind.TvStand, f.P(0, BackOf(PropKind.TvStand)), f.Face);
                        b.Add(PropKind.Armchair, f.P(-0.6f, 2.0f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0.6f, 2.0f), f.Back);
                        return 1.45f;
                    }
                    if (roll < 30)
                    {
                        b.Add(PropKind.Sofa, f.P(0, BackOf(PropKind.Sofa)), f.Face);
                        b.Add(PropKind.CoffeeTable, f.P(0, 1.35f), f.Face);
                        b.Item(f.P(0, BackOf(PropKind.Sofa), 0.46f));
                        b.Item(f.P(0, 1.35f, 0.42f));
                        return Clock(2.25f);
                    }
                    if (roll < 40)
                    {   // the sectional against the wall, a lamp table at its end
                        b.Add(PropKind.SectionalSofa, f.P(-0.3f, BackOf(PropKind.SectionalSofa)), f.Face);
                        b.Add(PropKind.SideTable, f.P(1.2f, BackOf(PropKind.SideTable)), f.Face);
                        b.Item(f.P(1.2f, BackOf(PropKind.SideTable) + 0.1f, 0.555f));
                        return 3.0f;
                    }
                    if (roll < 47) return Single(PropKind.ArcadeMachine, 0.8f);
                    if (roll < 53) return Single(PropKind.Plant, 0.75f);                  // no vending machines
                    if (roll < 58) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 65) { b.Add(PropKind.BeanBag, f.P(0, 0.6f), f.Face); return 0.95f; }
                    if (roll < 76) { b.Add(PropKind.EggChair, f.P(-0.3f, BackOf(PropKind.EggChair)), f.Face); b.Add(PropKind.SideTable, f.P(0.45f, BackOf(PropKind.SideTable)), f.Face); return 1.45f; }
                    if (roll < 84) return Single(PropKind.MagazineRack, 0.65f); // (no loot spot: its slots hold magazines, grey or a real one — PropFiller, PropDressing)
                    if (roll < 92) return Single(PropKind.FloorLamp, 0.45f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Gym:
                    if (roll < 18) return Row(f, b, PropKind.Treadmill, 2, 0.95f);
                    if (roll < 30) return Row(f, b, PropKind.ExerciseBike, 2, 0.65f);
                    if (roll < 40) { Single(PropKind.DumbbellRack, 1.5f); return 1.5f; }
                    if (roll < 47) { b.Add(PropKind.PunchingBag, f.P(0, 0.75f), f.Face); return 0.8f; }
                    if (roll < 52) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 58) return Single(PropKind.Bench, 1.7f);
                    if (roll < 67) return Single(PropKind.KettlebellRack, 1.05f);
                    if (roll < 75) return Single(PropKind.MatRack, 0.85f);
                    if (roll < 85) return Single(PropKind.CableMachine, 1.25f);
                    if (roll < 94) return Along(PropKind.RowingMachine);
                    return Single(PropKind.PowerCage, 1.45f);
                case RoomType.Library:
                    if (roll < 36)
                    {
                        Row(f, b, PropKind.TallBookcase, 2, 1.02f);
                        // (no loot spot on the boards any more: they are full of grey books, a real book stands among them now and
                        // then — PropFiller, PropDressing; the rolls stay, so the rest of the room is furnished as before)
                        if (Chance(0.6)) { R(-0.8f, 0.8f); m_Rng.Next(3); }
                        return 2.05f;
                    }
                    if (roll < 48)
                    {   // a reading corner: the wingback under a floor lamp
                        b.Add(PropKind.WingbackChair, f.P(-0.3f, BackOf(PropKind.WingbackChair) + 0.1f), f.Face);
                        b.Add(PropKind.FloorLamp, f.P(0.45f, 0.3f), f.Face);
                        return 1.4f;
                    }
                    if (roll < 54) { b.Add(PropKind.Globe, f.P(0, 0.4f), f.Face + R(-40f, 40f)); return 0.7f; }
                    if (roll < 60) return Row(f, b, PropKind.Bookshelf, 2, 1.02f);
                    if (roll < 70) { Single(PropKind.CardCatalog, 0.85f); b.Item(f.P(0, BackOf(PropKind.CardCatalog), 1.305f)); return 0.85f; }
                    if (roll < 82)
                    {   // a study carrel with its chair
                        b.Add(PropKind.StudyCarrel, f.P(0, BackOf(PropKind.StudyCarrel)), f.Face);
                        b.Add(PropKind.Chair, f.P(0, 1.12f), f.Back);
                        b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.StudyCarrel) + 0.1f, 0.765f));
                        return 1.05f;
                    }
                    if (roll < 92) return Single(PropKind.BookCart, 0.8f);
                    { b.Add(PropKind.Lectern, f.P(0, 0.45f), f.Face); return 0.55f; }
                case RoomType.CopyRoom:
                    if (roll < 22) { Single(PropKind.Copier, 1.0f); b.Item(f.P(0.2f, BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
                    if (roll < 36) { Single(PropKind.MailShelf, 1.25f); b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.MailShelf), 0.87f)); return 1.25f; }
                    if (roll < 44) return Single(PropKind.PaperStack, 0.85f);
                    if (roll < 50) return Single(PropKind.Shredder, 0.5f);
                    if (roll < 56) return Single(PropKind.Printer, 0.65f);
                    if (roll < 62) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return Clock(0.95f); }
                    if (roll < 72) return Single(PropKind.Plotter, 1.55f);
                    if (roll < 82) { Single(PropKind.SupplyShelf, 1.05f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.SupplyShelf), 0.915f)); return 1.05f; }
                    if (roll < 91) return Single(PropKind.PaperBin, 0.65f);
                    return Single(PropKind.MailCart, 0.95f);
                case RoomType.ControlRoom:
                    if (roll < 30)
                    {   // another robots' control console and its operator (LevelGenerator.PlaceTerminals; spare ones are desks)
                        b.Add(PropKind.Terminal, f.P(0, BackOf(PropKind.Terminal)), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(0, BackOf(PropKind.Terminal) + 0.85f), f.Back);
                        return 1.7f;
                    }
                    if (roll < 50)
                    {   // the video wall, the operators' console in front of it facing it
                        b.Add(PropKind.MonitorWall, f.P(0, BackOf(PropKind.MonitorWall)), f.Face);
                        b.Add(PropKind.ConsoleDesk, f.P(0, 1.55f), f.Face); // its screens face the operators, who face the wall
                        b.Add(PropKind.OperatorChair, f.P(-0.6f, 2.35f), f.Back);
                        b.Add(PropKind.OperatorChair, f.P(0.6f, 2.35f), f.Back);
                        b.Item(f.P(R(-0.7f, 0.7f), 1.85f, DeskTop + 0.005f)); // (on its top in front of the keyboards and short of the phone: control_desks.py)
                        return 2.45f;
                    }
                    if (roll < 44) return Row(f, b, PropKind.ServerRack, 2, 0.72f);
                    if (roll < 52) { Single(PropKind.Cabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
                    if (roll < 56) return Single(PropKind.WaterCooler, 0.4f);
                    if (roll < 66) return Row(f, b, PropKind.RadioRack, 2, 0.65f);
                    if (roll < 78)
                    {   // the supervisor at the wall: the desk, its chair in front
                        b.Add(PropKind.SupervisorDesk, f.P(0, BackOf(PropKind.SupervisorDesk)), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(0, 1.3f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.SupervisorDesk) + 0.2f, 1.105f));
                        return 1.85f;
                    }
                    if (roll < 90) return Hung(PropKind.MapBoard, 2.05f);
                    return Hung(PropKind.AlarmPanel, 0.85f);
                case RoomType.Lab when Clinic:
                {
                    // a hospital's lab by what it is (LabLayoutOf); every one has its microscope bench, a sink and supplies:
                    // the analysis lab more analysers and freezers, the chemistry lab walls of reagent bottles and vials, the
                    // culture lab sample freezers and fridges (the research lab's electronics and the kitchen's fridge read wrong here);
                    // benches most of all, so a wall reads as one long run of them under their shelves (2026-12-08 references)
                    float Bench()
                    {
                        b.Add(PropKind.ClinicBench, f.P(0, BackOf(PropKind.ClinicBench)), f.Face);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 1.05f), f.Back);
                        b.Item(f.P(R(-0.35f, 0.35f), BackOf(PropKind.ClinicBench) + 0.2f, 0.91f));
                        return 1.85f;
                    }
                    float Hood() { Single(PropKind.FumeHood, 1.55f); b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.FumeHood) + 0.05f, 0.935f)); return 1.55f; }
                    float Reagents() => Single(PropKind.ReagentShelf, FootprintOf(PropKind.ReagentShelf).width + 0.05f);
                    float Freezer() => Single(PropKind.LabFreezer, FootprintOf(PropKind.LabFreezer).width + 0.05f);
                    float Analyser() => Single(PropKind.BloodAnalyser, FootprintOf(PropKind.BloodAnalyser).width + 0.05f);
                    float Supplies() { Single(PropKind.SupplyShelf, 1.05f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.SupplyShelf), 0.915f)); return 1.05f; }
                    if (roll >= 92 && roll < 97) return AdvancedDesk(); // (the results read at the workstation)
                    switch (LabLayoutOf(m_L.Seed, room.Id))
                    {
                        case LabLayout.Analysis:
                            if (roll < 40) return Bench();
                            if (roll < 50) return Analyser();
                            if (roll < 60) return Reagents();
                            if (roll < 66) return Single(PropKind.MedFridge, 0.75f);
                            if (roll < 74) return Freezer();
                            if (roll < 80) return Supplies();
                            if (roll < 87) return Single(PropKind.ScrubSink, 1.6f);
                            if (roll < 92) return Single(PropKind.MedicationCart, 1.05f);
                            break;
                        case LabLayout.Chemistry:
                            if (roll < 28) return Reagents();
                            if (roll < 52) return Bench();
                            if (roll < 62) return Hood();
                            if (roll < 70) return Single(PropKind.ScrubSink, 1.6f);
                            if (roll < 78) { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                            if (roll < 86) return Supplies();
                            if (roll < 92) return Single(PropKind.MedFridge, 0.75f);
                            break;
                        default:
                            if (roll < 40) return Bench();
                            if (roll < 54) return Freezer();
                            if (roll < 62) return Single(PropKind.MedFridge, 0.75f);
                            if (roll < 70) return Reagents();
                            if (roll < 77) return Single(PropKind.ScrubSink, 1.6f);
                            if (roll < 85) return Supplies();
                            if (roll < 92) return Single(PropKind.MedicationCart, 1.05f);
                            break;
                    }
                    return Single(PropKind.TrashBin, 0.45f);
                }
                case RoomType.Lab:
                    if (roll < 26)
                    {
                        b.Add(PropKind.LabBench, f.P(0, BackOf(PropKind.LabBench)), f.Face);
                        b.Add(PropKind.Chair, f.P(R(-0.3f, 0.3f), 1.2f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.LabBench) + 0.1f, 0.91f));
                        return 1.85f;
                    }
                    if (roll < 36) { Single(PropKind.PartsCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.PartsCabinet), 1.41f)); return 0.95f; }
                    if (roll < 42) { b.Add(PropKind.RobotArm, f.P(0, BackOf(PropKind.RobotArm)), f.Face); return 0.7f; }
                    if (roll < 48) { Single(PropKind.Shelf, 2.05f); if (Chance(0.6)) b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.Shelf), ShelfLevels[m_Rng.Next(3)])); return 2.05f; }
                    if (roll < 52) return Single(PropKind.TrashBin, 0.45f);
                    if (roll < 63) { Single(PropKind.FumeHood, 1.55f); b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.FumeHood) + 0.05f, 0.935f)); return 1.55f; }
                    if (roll < 73) return Single(PropKind.ComponentShelf, 1.25f);
                    if (roll < 82) return Single(PropKind.Printer3d, 0.78f);
                    if (roll < 90) { Single(PropKind.ScopeCart, 0.65f); b.Item(f.P(0.1f, BackOf(PropKind.ScopeCart), 0.955f)); return 0.65f; }
                    {
                        b.Add(PropKind.RobotTable, f.P(0, BackOf(PropKind.RobotTable)), f.Face);
                        b.Add(PropKind.Chair, f.P(0.35f, 1.3f), f.Back);
                        b.Item(f.P(0.35f, BackOf(PropKind.RobotTable), 0.905f));
                        return 1.85f;
                    }
                case RoomType.NapRoom:
                    if (roll < 26) { Row(f, b, PropKind.SleepPod, 2, 1.15f); b.Item(f.P(R(-0.6f, 0.6f), 2.35f)); return 2.3f; }
                    if (roll < 36) { b.Add(PropKind.Hammock, f.P(0, 0.55f), f.Face); return 2.65f; }
                    if (roll < 42) { b.Add(PropKind.BeanBag, f.P(0, 0.6f), f.Face); return 0.95f; }
                    if (roll < 46) return Single(PropKind.FloorLamp, 0.45f);
                    if (roll < 60)
                    {   // the bunk bed lengthwise along the wall, the night table at its head
                        float w = Along(PropKind.BunkBed, 0.3f);
                        b.Add(PropKind.NightTable, f.P(0.3f - w / 2f - 0.3f, BackOf(PropKind.NightTable)), f.Face);
                        b.Item(f.P(0.3f, 0.5f, 0.505f));
                        return w + 0.6f;
                    }
                    if (roll < 74)
                    {
                        b.Add(PropKind.Daybed, f.P(-0.3f, BackOf(PropKind.Daybed)), f.Face);
                        b.Add(PropKind.NightTable, f.P(1.0f, BackOf(PropKind.NightTable)), f.Face);
                        b.Item(f.P(1.0f, BackOf(PropKind.NightTable), 0.405f));
                        return 2.6f;
                    }
                    if (roll < 84) { b.Add(PropKind.FloorCushions, f.P(0, 0.7f), f.Face); return 1.2f; }
                    if (roll < 92) return Single(PropKind.NightTable, 0.55f);
                    return Single(PropKind.Plant, 0.75f);
                case RoomType.Studio:
                    if (roll < 20)
                    {
                        b.Add(PropKind.MixingDesk, f.P(0, BackOf(PropKind.MixingDesk)), f.Face);
                        b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.MixingDesk) + 0.25f, 0.76f));
                        return 1.65f;
                    }
                    if (roll < 34) { b.Add(PropKind.AcousticPanel, f.P(-0.62f, BackOf(PropKind.AcousticPanel)), f.Face, solid: false); b.Add(PropKind.AcousticPanel, f.P(0.62f, BackOf(PropKind.AcousticPanel)), f.Face, solid: false); return 2.45f; }
                    if (roll < 42) { b.Add(PropKind.DrumKit, f.P(0, 0.75f), f.Face); return 1.65f; }
                    if (roll < 48) { b.Add(PropKind.MicStand, f.P(0, 0.5f), f.Face); return 0.55f; }
                    if (roll < 56) { Single(PropKind.StudioCouch, 2.05f); b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.StudioCouch), 0.465f)); return 2.05f; }
                    if (roll < 66) { b.Add(PropKind.SynthStand, f.P(0, BackOf(PropKind.SynthStand)), f.Face); b.Add(PropKind.BarStool, f.P(0, 0.95f), f.Back); return 1.35f; }
                    if (roll < 76) { b.Add(PropKind.AmpCabinet, f.P(-0.25f, BackOf(PropKind.AmpCabinet)), f.Face); b.Add(PropKind.GuitarStand, f.P(0.4f, BackOf(PropKind.GuitarStand) + 0.05f), f.Face); b.Item(f.P(-0.25f, BackOf(PropKind.AmpCabinet), 0.675f)); return 1.2f; }
                    if (roll < 84) return Row(f, b, PropKind.GuitarStand, 2, 0.5f);
                    if (roll < 93) return Single(PropKind.VocalBooth, 1.25f);
                    return Single(PropKind.AmpCabinet, 0.75f);
                case RoomType.LockerRoom:
                    if (roll < 26) return Row(f, b, PropKind.Lockers, 3, 1.05f);
                    if (roll < 38) return Row(f, b, PropKind.ShowerStall, 2, 0.98f);
                    if (roll < 47)
                    {
                        b.Add(PropKind.MirrorSink, f.P(-0.25f, BackOf(PropKind.MirrorSink)), f.Face);
                        b.Add(PropKind.HandDryer, f.P(0.45f, BackOf(PropKind.HandDryer)), f.Face, solid: false);
                        return 1.2f;
                    }
                    if (roll < 56) { b.Add(PropKind.Bench, f.P(0, 0.35f), f.Face); if (Chance(0.4)) b.Item(f.P(R(-0.5f, 0.5f), 0.35f, 0.46f)); return 1.65f; }
                    if (roll < 60) return Single(PropKind.TrashBin, 0.45f);
                    if (roll < 70) { Single(PropKind.TowelShelf, 0.95f); b.Item(f.P(R(-0.3f, 0.3f), BackOf(PropKind.TowelShelf), 0.865f)); return 0.95f; }
                    // (loot in the middle of the top: a pair of boots may stand at each end — PropDressing)
                    if (roll < 80) { Single(PropKind.ShoeRack, 1.05f); b.Item(f.P(R(-0.3f, 0.3f) * 0.1f, BackOf(PropKind.ShoeRack), 0.605f)); return 1.05f; }
                    if (roll < 88) return Single(PropKind.WeighingScale, 0.45f);
                    return Single(PropKind.LaundryCart, 0.85f);
                case RoomType.Infirmary when Dental:
                    // a dental surgery's walls: the cabinet run, the mobile cabinet, a cupboard, the sanitizer, a plant, a bin
                    if (roll < 28) { Single(PropKind.DentalCounter, FootprintOf(PropKind.DentalCounter).width + 0.05f); b.Item(f.P(R(-0.07f, 0.07f), BackOf(PropKind.DentalCounter), DentalCounterTop)); return FootprintOf(PropKind.DentalCounter).width + 0.05f; }
                    if (roll < 44) { Single(PropKind.DentalCart, FootprintOf(PropKind.DentalCart).width + 0.1f); b.Item(f.P(0, BackOf(PropKind.DentalCart) + 0.11f, DentalCartTop)); return FootprintOf(PropKind.DentalCart).width + 0.1f; } // (loot on the front half: trays at the back)
                    if (roll < 66) return Single(PropKind.Cabinet, 0.95f); // (no X-ray arm or stool here: away from a chair they mean nothing)
                    if (roll < 80) return Hung(PropKind.HandSanitizer, 0.3f);
                    if (roll < 88) return Single(PropKind.Plant, 0.75f);
                    return Single(PropKind.TrashBin, 0.45f);
                case RoomType.Infirmary when Eye:
                    // an eye room's walls: the instrument table, the trial lens cabinet, a cupboard, the basin, the sanitizer, a bin
                    if (roll < 24) { Single(PropKind.EyeInstrumentTable, FootprintOf(PropKind.EyeInstrumentTable).width + 0.1f); if (Chance(0.5)) b.Item(f.P(EyeTableLoot.x, BackOf(PropKind.EyeInstrumentTable) + EyeTableLoot.y, EyeTableTop)); return FootprintOf(PropKind.EyeInstrumentTable).width + 0.1f; }
                    if (roll < 44) { Single(PropKind.TrialLensCabinet, FootprintOf(PropKind.TrialLensCabinet).width + 0.1f); b.Item(f.P(TrialLensLoot.x, BackOf(PropKind.TrialLensCabinet) + TrialLensLoot.y, TrialLensTop)); return FootprintOf(PropKind.TrialLensCabinet).width + 0.1f; }
                    if (roll < 60) return Single(PropKind.Cabinet, 0.95f); // (no chart or stool here: away from the unit they mean nothing)
                    if (roll < 70 && !Has(room, PropKind.MirrorSink)) return Single(PropKind.MirrorSink, 0.75f); // (one basin a room)
                    if (roll < 70) return Single(PropKind.Cabinet, 0.95f);
                    if (roll < 82) return Hung(PropKind.HandSanitizer, 0.3f);
                    if (roll < 90) return Single(PropKind.Plant, 0.75f);
                    return Single(PropKind.TrashBin, 0.45f);
                case RoomType.Infirmary:
                    if (roll < 22) { Row(f, b, PropKind.HospitalBed, 2, 1.15f); b.Item(f.P(R(-0.5f, 0.5f), 1.2f, 0.66f)); return 2.3f; }
                    if (roll < 34) { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                    if (roll < 41) { b.Add(PropKind.PrivacyScreen, f.P(0, 0.35f), f.Face); return 1.65f; }
                    if (roll < 47) { Single(PropKind.MirrorSink, 0.75f); return 0.75f; }
                    if (roll < 52) return Single(PropKind.Cabinet, 0.95f);
                    if (roll < 64)
                    {   // the doctor's desk at the wall, the doctor's chair in front of it
                        b.Add(PropKind.DoctorDesk, f.P(0, BackOf(PropKind.DoctorDesk)), f.Face);
                        b.Add(PropKind.Chair, f.P(-0.3f, 1.1f), f.Back);
                        b.Item(f.P(0.35f, BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                        return Clock(1.45f);
                    }
                    if (roll < 74) { float w = Along(PropKind.ExamTable); b.Item(f.P(0, 0.35f + WallGap, 0.725f)); return w; }
                    if (roll < 80) return Hung(PropKind.DefibCabinet, 0.45f);
                    if (roll < 90) { b.Add(PropKind.Wheelchair, f.P(0, BackOf(PropKind.Wheelchair)), f.Face); return 0.7f; }
                    return Single(PropKind.IvStand, 0.5f);
                case RoomType.GameRoom:
                    if (roll < 12) { b.Add(PropKind.DartBoard, f.P(0, BackOf(PropKind.DartBoard)), f.Face, solid: false); return 0.65f; }
                    if (roll < 24) return Row(f, b, PropKind.ArcadeMachine, 2, 0.8f);
                    if (roll < 36)
                    {   // the bar with stools in front of it
                        b.Add(PropKind.BarCounter, f.P(0, BackOf(PropKind.BarCounter)), f.Face);
                        b.Add(PropKind.BarStool, f.P(-0.55f, 0.95f), f.Back);
                        b.Add(PropKind.BarStool, f.P(0.55f, 0.95f), f.Back);
                        b.Item(f.P(R(-0.7f, 0.7f), BackOf(PropKind.BarCounter), 1.06f));
                        return 2.05f;
                    }
                    if (roll < 46)
                    {
                        b.Add(PropKind.Sofa, f.P(0, BackOf(PropKind.Sofa)), f.Face);
                        b.Add(PropKind.CoffeeTable, f.P(0, 1.35f), f.Face);
                        b.Item(f.P(0, 1.35f, 0.42f));
                        return 2.25f;
                    }
                    if (roll < 52) return Single(PropKind.VendingMachine, 0.95f);
                    if (roll < 56) { b.Add(PropKind.BeanBag, f.P(0, 0.6f), f.Face); return 0.95f; }
                    if (roll < 66) return Single(PropKind.Jukebox, 0.85f);
                    if (roll < 78) return Row(f, b, PropKind.Pinball, 2, 0.8f);
                    if (roll < 90)
                    {   // the console corner: the TV on its stand, two bean bags in front of it
                        b.Add(PropKind.GamingCorner, f.P(0, BackOf(PropKind.GamingCorner)), f.Face);
                        // turned by 15° a 0.9 m bean bag takes 1.1 m: 1.16 m apart, or the two sink into each other
                        b.Add(PropKind.BeanBag, f.P(-0.58f, 1.45f), f.Back + 15f);
                        b.Add(PropKind.BeanBag, f.P(0.58f, 1.45f), f.Back - 15f);
                        b.Item(f.P(0.65f, BackOf(PropKind.GamingCorner), 0.38f));
                        return 1.65f;
                    }
                    return Single(PropKind.Pinball, 0.8f);
            }
            return 0f;
        }

        /// <summary><paramref name="n"/> pieces side by side along a wall, <paramref name="step"/> apart, backs to it; returns the width.</summary>
        float Row(Frame f, Batch b, PropKind k, int n, float step)
        {
            for (int i = 0; i < n; i++) b.Add(k, f.P((i - (n - 1) / 2f) * step, BackOf(k)), f.Face);
            return n * step + 0.05f;
        }

        /// <summary>
        /// A room the rules above left almost bare (small, doors on every wall, windows): its own wall groups once more,
        /// at every spot of every wall, more tries at each, until it has a few pieces for its size.
        /// </summary>
        void Sparse(PlanRoom room)
        {
            if (room.Type is RoomType.Corridor or RoomType.Hall) return;
            int want = Mathf.Clamp(Mathf.RoundToInt(room.Area / 5f), 3, 8);
            int Have() { int n = 0; foreach (var kv in m_InRoom) n += kv.Value; return n; }
            if (Have() >= want) return;
            foreach (var (w, n) in RunsOf(room))
                if (AlongWall(room, w, n, Aisle, 4, false, () => Have() >= want)) return;
        }
    }
}
