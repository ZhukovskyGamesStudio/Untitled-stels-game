using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// Furnishes one room: its way up, the anchors, the islands, the signature pieces, the walls twice, the corners; and the vault.
    /// </summary>
    internal sealed class RoomFurnisher : FurnishWorker
    {
        public RoomFurnisher(FurnishSite site) : base(site) { }

        /// <summary>The strip of floor in front of every window of the house, per floor (<see cref="LevelGeometry.WindowCuts"/>).</summary>
        RectGrid[] WindowStrips()
        {
            var grids = new RectGrid[Plan.Floors];
            for (int f = 0; f < grids.Length; f++) grids[f] = new RectGrid();
            foreach (var (pos, yaw, _, _, width) in LevelGeometry.WindowCuts(Layout))
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 inward = q * Vector3.forward, along = q * Vector3.right * (width / 2f + 0.1f);
                Vector3 a = pos - along, c = pos + along + inward * WindowDepth;
                int floor = LevelLayout.FloorOf(pos.y - LevelMetrics.WindowCenterY + 0.3f);
                if (floor < 0 || floor >= grids.Length) continue;
                grids[floor].Add(Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.z, c.z), Mathf.Max(a.x, c.x), Mathf.Max(a.z, c.z)));
            }
            return grids;
        }

        /// <summary>The location's own piece, while the rooms it may stand in are furnished and none has taken it (<see cref="FurnishRooms"/>).</summary>
        PropKind? m_Station;

        /// <summary>
        /// Every room of the house: first the ones the location's own piece may stand in, the best first, until one has it
        /// (<see cref="HouseFeatures.PointOfInterestRooms"/>), then the rest in the plan's order.
        /// </summary>
        public void FurnishRooms()
        {
            m_Station = HouseFeatures.PointOfInterestKind(HouseFeatures.LocationOf(Layout.Kind));
            var done = new HashSet<PlanRoom>();
            foreach (var room in HouseFeatures.PointOfInterestRooms(Layout))
            {
                if (m_Station == null) break;
                FurnishRoom(room);
                done.Add(room);
            }
            m_Station = null;
            foreach (var room in Layout.Rooms) if (!done.Contains(room)) FurnishRoom(room);
        }

        void FurnishRoom(PlanRoom room)
        {
            if (room.Area < 4f) return;
            HasPrinter = false;
            HasFridge = false;
            LabRowsPlaced = false;
            HasTable = false;
            TableTries = 0;
            RoomCounts.Clear();
            CapScale = room.Area > 70f ? 2 : 1;
            Post = room.Post;
            CurrentPractice = HospitalPosts.PracticeOf(Post);
            Treatment = ClinicRooms.TreatmentKindOf(Layout.Seed, room);
            Lounge = ClinicRooms.LoungeOf(Layout.Seed, room);
            Windows ??= WindowStrips();
            Walker.BeginRoomWalk(room);
            if (room.Id == Layout.VaultRoom) { VaultRoom(room); return; }
            // the way up to the grate first — but after the hospital rooms' own pieces (a ward's beds, a theatre's table): they need those walls
            bool climbLate = RoomTraits.Equipped(room.Type) || (room.Type is RoomType.Infirmary or RoomType.Lab && (Dental || Eye)); // (a dental surgery's chair, an eye room's unit, a clinic lab's benches first)
            if (!climbLate) Climber.Climb(room);
            // islands in the middle: about one and a half times what an office planner would call "enough" — a house to search
            int islands = room.Type switch
            {
                RoomType.OpenSpace => Mathf.RoundToInt(room.Area / 15f),
                RoomType.Server => Mathf.RoundToInt(room.Area / 11f),
                RoomType.Storage => room.Area > 24f ? 1 : 0, // a pallet or so: the middle is the pile's floor (the workers stack loot there)
                RoomType.Meeting => room.Area > 60f ? 3 : room.Area > 30f ? 2 : 1,
                RoomType.Kitchen => Mathf.Max(1, Mathf.RoundToInt(room.Area / 17f)),
                RoomType.Lounge => Mathf.Max(1, Mathf.RoundToInt(room.Area / 19f)),
                RoomType.Lobby when Layout.PlanKind == HouseKind.Apartments => 0,
                RoomType.Lobby => 3,
                RoomType.Living => room.Area > 14f ? 1 : 0,
                RoomType.Office => room.Area > 22f ? Mathf.Max(1, Mathf.RoundToInt(room.Area / 28f)) : 0,
                RoomType.Hall => room.Area > 30f ? 1 : 0,
                RoomType.Gym => Mathf.Max(1, Mathf.RoundToInt(room.Area / 16f)),
                RoomType.Library => Mathf.Max(1, Mathf.RoundToInt(room.Area / 14f)),
                RoomType.CopyRoom => room.Area > 14f ? 1 : 0,
                RoomType.ControlRoom => room.Area > 20f ? 1 : 0,
                RoomType.Lab when Dental || Eye => room.Area > 55f ? 2 : room.Area > 30f ? 1 : 0, // (a clinic's lab: its benches along the walls, two back to back in a big one, twice in a hall)
                RoomType.Lab => Mathf.Max(1, Mathf.RoundToInt(room.Area / 16f)),
                RoomType.NapRoom => room.Area > 16f ? 1 : 0,
                RoomType.Studio => room.Area > 14f ? 1 : 0,
                RoomType.LockerRoom => Mathf.Max(1, Mathf.RoundToInt(room.Area / 18f)),
                RoomType.Infirmary when Dental => 0, // (the chair is the room's middle: AnchorPlacer.DentalSurgery)
                RoomType.Infirmary when Eye => 0, // (the lane from the unit to its chart stays open: AnchorPlacer.EyeRoom)
                RoomType.Infirmary when General => 0, // (its couch, desk or recliners stand at its walls, the middle is the way round them: AnchorPlacer.TreatmentRoom)
                RoomType.Infirmary => room.Area > 16f ? 1 : 0,
                RoomType.GameRoom => Mathf.Max(1, Mathf.RoundToInt(room.Area / 15f)),
                RoomType.Workshop => Mathf.RoundToInt(room.Area / 70f), // tyres, an engine, the drain cart: the walkway behind the bays stays open
                RoomType.ChargingStation => room.Area > 34f ? 1 : 0, // battery stacks back to back (the generator came with the anchors)
                _ => 0,
            };
            // a hospital's desks are doctors' (no PC: BelongsIn); its terminals want a plain desk in their zone, the workshop
            // (SecuritySettings.*TerminalZones) — a camera terminal has no kiosk to fall back on: the staff lounges there keep one
            // (before the lounge's own groups, as it stood before they came: a kitchenette and lockers leave a small room no wall for it)
            if (room.Type == RoomType.Lounge && room.Landmark == Landmark.None && Layout.PlanKind == HouseKind.Hospital && Layout.Zones != null && Layout.ZoneOf(room.Id) == DangerZone.Yellow)
                Anchors.Anchor(room, AnchorOption.StaffDesk, 1, false, 0.8f);
            Anchors.Anchor(room);
            if (m_Station is PropKind own && WallFill.Station(room, own)) m_Station = null;
            if (climbLate) Climber.Climb(room);
            WalkReport.BeginAnchor();
            IslandFill.Islands(room, islands);
            if (room.Type == RoomType.Meeting) MeetingTable(room);
            if ((room.Type == RoomType.Kitchen || room.Landmark == Landmark.Cafe) && !HasTable) IslandFill.SmallTable(room);
            // (the room audit's trace: what the tries of the room's middle, then of its walls, failed on)
            if (WalkReport.TraceRefusals) WalkReport.RefuseAnchor($"#{room.Id} {room.Type} floor {room.Floor}, islands and tables");
            Signature(room);
            WalkReport.BeginAnchor();
            WallFill.Walls(room);
            WallFill.LineArchive(room);
            if (room.Type != RoomType.Corridor) WallFill.Walls(room); // a second pass fills the gaps the first left
            CornerFill.Corners(room);
            WallFill.Sparse(room);
            WallFill.LineBare(room);
            if (WalkReport.TraceRefusals) WalkReport.RefuseAnchor($"#{room.Id} {room.Type} floor {room.Floor}, wall groups");
        }

        /// <summary>
        /// The vault behind the bank door: deposit boxes and cash shelves along every wall, gold on pallets and carts of
        /// money around the treasure in the middle (kept free by <see cref="HouseFeatures.PlanObjective"/>); the quarter
        /// circle the round door swings through stays clear.
        /// </summary>
        /// <summary>The vault's treasure lies on cash shelves (HouseFeatures.ShelveTreasure): this many stand in every vault.</summary>
        internal const int MinCashShelves = 2;

        void VaultRoom(PlanRoom room)
        {
            if (Layout.VaultDoorway >= 0 && Layout.VaultDoorway < Layout.Doorways.Count)
            {
                var d = Layout.Doorways[Layout.VaultDoorway];
                var along = d.Rotation * Vector3.right;
                var across = d.Rotation * Vector3.forward;
                if (Vector3.Dot(room.Center - d.Position, across) < 0f) across = -across;
                Keep(room.Floor, d.Position - along * 1.4f, d.Position + along * 1.4f + across * 2.6f);
            }
            var faces = Inside.FacesOf(room);
            float y = LevelLayout.FloorY(room.Floor);
            int cash = 0; // the cash shelves standing: the vault's loot lies on them (HouseFeatures.ShelveTreasure) — the first two come sooner
            foreach (var (w, n) in faces)
            {
                var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                for (float t = 0.1f; t < w.Length - 0.3f;)
                {
                    var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                    var f = new WallFrame(face, u, n);
                    var batch = new PieceBatch();
                    bool boxes = Chance(0.7) && cash >= MinCashShelves; // (the first ones always cash: the treasure lies on them, never on the floor)
                    var kind = boxes ? PropKind.DepositWall : PropKind.CashShelf;
                    float width = boxes ? 2.05f : 1.65f;
                    var at = f.P(width / 2f, PropFootprints.BackOf(kind));
                    batch.Add(kind, at, f.Face);
                    // loot on one of the shelf's stacks of cash (not in them: a random place along the board was inside the bricks)
                    if (!boxes) batch.Item(at + Quaternion.Euler(0f, f.Face, 0f) * FurnishGeometry.CashShelfSpots[Mathf.Clamp((int)((R(-0.5f, 0.5f) + 0.5f) * FurnishGeometry.CashShelfSpots.Length), 0, FurnishGeometry.CashShelfSpots.Length - 1)]);
                    if (t + width <= w.Length - 0.05f && WallFill.Deep(room, face, n, batch, 0.9f) && Placer.TryCommit(room, batch, 0.02f)) { t += width + 0.02f; if (!boxes) cash++; }
                    else t += 0.25f;
                }
            }
            // gold and money between the walls and the treasure
            var b = room.Bounds;
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.0f; x < b.xMax - 0.9f; x += 0.5f)
                for (float z = b.yMin + 1.0f; z < b.yMax - 0.9f; z += 0.5f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            Shuffle(spots);
            int placed = 0, max = Mathf.Clamp(Mathf.RoundToInt(room.Area / 6f), 2, 8);
            foreach (var s in spots)
            {
                if (placed >= max && cash >= MinCashShelves) break;
                var batch = new PieceBatch();
                // too few cash shelves on the walls (a small vault, doors everywhere): the rest stand free in the room
                var kind = cash < MinCashShelves ? PropKind.CashShelf : Chance(0.6) ? PropKind.GoldPallet : PropKind.MoneyCart;
                float yaw = Rng.Next(4) * 90f;
                batch.Add(kind, s, yaw);
                if (kind == PropKind.CashShelf)
                {
                    if (Placer.TryCommit(room, batch, 0.05f, 0.75f)) cash++;
                    continue;
                }
                if (kind == PropKind.GoldPallet) Chance(0.5); // (no loot on the gold's pyramid: it slid off onto the floor; the roll stays)
                if (Placer.TryCommit(room, batch, 0.05f, 0.75f)) placed++;
            }
        }

        /// <summary>
        /// A meeting room is its table. Where the islands found no place for one (doors on every wall leave little of a
        /// small room), a smaller set gets every spot of the room and a narrower way round: the long table with six chairs,
        /// the round one with four, with two, alone.
        /// </summary>
        void MeetingTable(PlanRoom room)
        {
            if (RoomCounts.ContainsKey(PropKind.ConferenceTable) || RoomCounts.ContainsKey(PropKind.MeetingTable) || RoomCounts.ContainsKey(PropKind.RoundTable)) return;
            var b = room.Bounds;
            var spots = new List<Vector3>();
            float y = LevelLayout.FloorY(room.Floor);
            for (float x = b.xMin + 1.0f; x < b.xMax - 0.9f; x += 0.5f)
                for (float z = b.yMin + 1.0f; z < b.yMax - 0.9f; z += 0.5f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            bool wide = b.width >= b.height;
            for (int option = room.Area > 18f ? 0 : 1; option < 4; option++)
                foreach (var s in spots)
                    for (int turn = 0; turn < (option == 3 ? 1 : 2); turn++)
                    {
                        // the table along the room first
                        bool alongX = wide == (turn == 0);
                        var f = new WallFrame(s, alongX ? Vector3.right : Vector3.forward, alongX ? Vector3.forward : Vector3.left);
                        var batch = new PieceBatch();
                        if (option == 0)
                        {
                            batch.Add(PropKind.MeetingTable, f.P(0, 0), f.Face);
                            for (int i = -1; i <= 1; i++)
                            {
                                batch.Add(PropKind.MeetingChair, f.P(i * 1.1f, 1.0f), f.Back);
                                batch.Add(PropKind.MeetingChair, f.P(i * 1.1f, -1.0f), f.Face);
                            }
                            batch.Item(f.P(R(-1.2f, 1.2f), R(-0.3f, 0.3f), 0.78f));
                        }
                        else
                        {
                            batch.Add(PropKind.RoundTable, f.P(0, 0), 0);
                            if (option == 1) new GroupSpot(f, batch, Rng).Chairs(4);
                            if (option == 2)
                            {
                                batch.Add(PropKind.Chair, f.P(0, 1.0f), f.Back);
                                batch.Add(PropKind.Chair, f.P(0, -1.0f), f.Face);
                            }
                            batch.Item(f.P(0, 0, 0.76f));
                        }
                        if (Placer.TryCommit(room, batch, 0.05f, 0.6f)) return;
                    }
        }

        /// <summary>
        /// After the room's own groups and islands: a room still without its signature piece (<see cref="RoomSignatures.Signatures"/>)
        /// gets a compact one against a wall — a desk and its chair, a row of racks, a small table with two chairs, a work
        /// table, an examination couch — before the walls fill up with the rest.
        /// </summary>
        void Signature(PlanRoom room)
        {
            var kinds = RoomSignatures.SignaturesOf(Layout, room);
            if (kinds == null) return;
            foreach (var k in kinds) if (RoomCounts.ContainsKey(k)) return;
            Anchors.Anchor(room, AnchorOption.Signature, 3, false, 0.7f); // a small room with doors on every wall: a narrower way past it
        }

        void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
