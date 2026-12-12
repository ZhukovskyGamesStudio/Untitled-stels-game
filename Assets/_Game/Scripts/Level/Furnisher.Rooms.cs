using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The furnisher: room by room: anchors, islands and the groups of each type (see <see cref="Furnisher"/>).</summary>
    public sealed partial class Furnisher
    {
        // ------------------------------------------------------------------ rooms

        /// <summary>How far in front of a window (from the wall's axis) a tall piece still covers it.</summary>
        const float WindowDepth = 1.0f;

        /// <summary>The strip of floor in front of every window of the house, per floor (<see cref="LevelBuilder.WindowCuts"/>).</summary>
        RectGrid[] WindowStrips()
        {
            var grids = new RectGrid[m_P.Floors];
            for (int f = 0; f < grids.Length; f++) grids[f] = new RectGrid();
            foreach (var (pos, yaw, _, _) in LevelBuilder.WindowCuts(m_L))
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 inward = q * Vector3.forward, along = q * Vector3.right * (LevelMetrics.WindowWidth / 2f + 0.1f);
                Vector3 a = pos - along, c = pos + along + inward * WindowDepth;
                int floor = LevelLayout.FloorOf(pos.y - LevelMetrics.WindowCenterY + 0.3f);
                if (floor < 0 || floor >= grids.Length) continue;
                grids[floor].Add(Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.z, c.z), Mathf.Max(a.x, c.x), Mathf.Max(a.z, c.z)));
            }
            return grids;
        }

        /// <summary>Furnishes one room: islands first in big rooms, then the walls, then the corners.</summary>
        /// <summary>A printer stands in this room already: at most one per room (they looked like a row of kiosks).</summary>
        bool m_Printer;
        /// <summary>A fridge stands in this room already: every kitchen gets one, first thing along its walls.</summary>
        bool m_Fridge;
        /// <summary>A table stands in this room already (a kitchen gets one: a small one if the big one did not fit).</summary>
        bool m_Table;

        public void FurnishRoom(PlanRoom room)
        {
            if (room.Area < 4f) return;
            m_Printer = false;
            m_Fridge = false;
            m_LabRows = false;
            m_Table = false;
            m_InRoom.Clear();
            m_Cap = room.Area > 70f ? 2 : 1;
            m_Practice = PracticeOf(m_L.Seed, room.Id);
            m_Windows ??= WindowStrips();
            BeginRoomWalk(room);
            if (room.Id == m_L.VaultRoom) { VaultRoom(room); return; }
            // the way up to the grate first — but after the hospital rooms' own pieces (a ward's beds, a theatre's table): they need those walls
            bool climbLate = RoomTraits.Equipped(room.Type) || (room.Type == RoomType.Infirmary && (Dental || Eye)); // (a dental surgery's chair, an eye room's unit first)
            if (!climbLate) Climb(room);
            // islands in the middle: about one and a half times what an office planner would call "enough" — a house to search
            int islands = room.Type switch
            {
                RoomType.OpenSpace => Mathf.RoundToInt(room.Area / 15f),
                RoomType.Server => Mathf.RoundToInt(room.Area / 11f),
                RoomType.Storage => room.Area > 24f ? 1 : 0, // a pallet or so: the middle is the pile's floor (the workers stack loot there)
                RoomType.Meeting => room.Area > 60f ? 3 : room.Area > 30f ? 2 : 1,
                RoomType.Kitchen => Mathf.Max(1, Mathf.RoundToInt(room.Area / 17f)),
                RoomType.Lounge => Mathf.Max(1, Mathf.RoundToInt(room.Area / 19f)),
                RoomType.Lobby when m_L.PlanKind == HouseKind.Apartments => 0,
                RoomType.Lobby => 3,
                RoomType.Living => room.Area > 14f ? 1 : 0,
                RoomType.Office => room.Area > 22f ? Mathf.Max(1, Mathf.RoundToInt(room.Area / 28f)) : 0,
                RoomType.Hall => room.Area > 30f ? 1 : 0,
                RoomType.Gym => Mathf.Max(1, Mathf.RoundToInt(room.Area / 16f)),
                RoomType.Library => Mathf.Max(1, Mathf.RoundToInt(room.Area / 14f)),
                RoomType.CopyRoom => room.Area > 14f ? 1 : 0,
                RoomType.ControlRoom => room.Area > 20f ? 1 : 0,
                RoomType.Lab => Mathf.Max(1, Mathf.RoundToInt(room.Area / 16f)),
                RoomType.NapRoom => room.Area > 16f ? 1 : 0,
                RoomType.Studio => room.Area > 14f ? 1 : 0,
                RoomType.LockerRoom => Mathf.Max(1, Mathf.RoundToInt(room.Area / 18f)),
                RoomType.Infirmary when Dental => 0, // (the chair is the room's middle: DentalSurgery)
                RoomType.Infirmary when Eye => 0, // (the lane from the unit to its chart stays open: EyeRoom)
                RoomType.Infirmary => room.Area > 16f ? 1 : 0,
                RoomType.GameRoom => Mathf.Max(1, Mathf.RoundToInt(room.Area / 15f)),
                RoomType.Workshop => Mathf.RoundToInt(room.Area / 70f), // tyres, an engine, the drain cart: the walkway behind the bays stays open
                RoomType.ChargingStation => room.Area > 34f ? 1 : 0, // battery stacks back to back (the generator came with the anchors)
                _ => 0,
            };
            Anchor(room);
            // a hospital's desks are doctors' (no PC: BelongsIn); its terminals want a plain desk in their zone, the workshop
            // (SecuritySettings.*TerminalZones) — a camera terminal has no kiosk to fall back on: the staff lounges there keep one
            if (room.Type == RoomType.Lounge && m_L.PlanKind == HouseKind.Hospital && m_L.Zones != null && m_L.ZoneOf(room.Id) == DangerZone.Yellow)
                Anchor(room, Option.StaffDesk, 1, false, 0.8f);
            Station(room);
            if (climbLate) Climb(room);
            Islands(room, islands);
            if (room.Type == RoomType.Meeting) MeetingTable(room);
            if (room.Type == RoomType.Kitchen && !m_Table) SmallTable(room);
            Signature(room);
            Walls(room);
            LineArchive(room);
            if (room.Type != RoomType.Corridor) Walls(room); // a second pass fills the gaps the first left
            Corners(room);
            Sparse(room);
        }

        /// <summary>
        /// The vault behind the bank door: deposit boxes and cash shelves along every wall, gold on pallets and carts of
        /// money around the treasure in the middle (kept free by <see cref="HouseFeatures.PlanObjective"/>); the quarter
        /// circle the round door swings through stays clear.
        /// </summary>
        void VaultRoom(PlanRoom room)
        {
            if (m_L.VaultDoorway >= 0 && m_L.VaultDoorway < m_L.Doorways.Count)
            {
                var d = m_L.Doorways[m_L.VaultDoorway];
                var along = d.Rotation * Vector3.right;
                var across = d.Rotation * Vector3.forward;
                if (Vector3.Dot(room.Center - d.Position, across) < 0f) across = -across;
                Keep(room.Floor, d.Position - along * 1.4f, d.Position + along * 1.4f + across * 2.6f);
            }
            var faces = FacesOf(room);
            float y = LevelLayout.FloorY(room.Floor);
            int cash = 0; // the cash shelves standing: the vault's loot lies on them (HouseFeatures.ShelveTreasure) — the first two come sooner
            foreach (var (w, n) in faces)
            {
                var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                for (float t = 0.1f; t < w.Length - 0.3f;)
                {
                    var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                    var f = new Frame(face, u, n);
                    var batch = new Batch();
                    bool boxes = Chance(cash < 2 ? 0.3 : 0.7);
                    var kind = boxes ? PropKind.DepositWall : PropKind.CashShelf;
                    float width = boxes ? 2.05f : 1.65f;
                    var at = f.P(width / 2f, BackOf(kind));
                    batch.Add(kind, at, f.Face);
                    // loot on one of the shelf's stacks of cash (not in them: a random place along the board was inside the bricks)
                    if (!boxes) batch.Item(at + Quaternion.Euler(0f, f.Face, 0f) * CashShelfSpots[Mathf.Clamp((int)((R(-0.5f, 0.5f) + 0.5f) * CashShelfSpots.Length), 0, CashShelfSpots.Length - 1)]);
                    if (t + width <= w.Length - 0.05f && Deep(room, face, n, batch, 0.9f) && TryCommit(room, batch, 0.02f)) { t += width + 0.02f; if (!boxes) cash++; }
                    else t += 0.25f;
                }
            }
            // gold and money between the walls and the treasure
            var b = room.Bounds;
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.0f; x < b.xMax - 0.9f; x += 0.5f)
                for (float z = b.yMin + 1.0f; z < b.yMax - 0.9f; z += 0.5f)
                    if (InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            Shuffle(spots);
            int placed = 0, max = Mathf.Clamp(Mathf.RoundToInt(room.Area / 6f), 2, 8);
            foreach (var s in spots)
            {
                if (placed >= max) break;
                var batch = new Batch();
                var kind = Chance(0.6) ? PropKind.GoldPallet : PropKind.MoneyCart;
                batch.Add(kind, s, m_Rng.Next(4) * 90f);
                if (kind == PropKind.GoldPallet) Chance(0.5); // (no loot on the gold's pyramid: it slid off onto the floor; the roll stays)
                if (TryCommit(room, batch, 0.05f, 0.75f)) placed++;
            }
        }

        /// <summary>
        /// Where a thing lies on a cash shelf (Tools/Blender/rooms2_special.py cash_shelf, in the prefab's space: Blender's X
        /// mirrored, its −Y to the front): on the top of each stack of strapped bricks of the shelves within reach — between
        /// the bags, next to the money, never on the floor. The middle of the stack's top, the long side along the shelf.
        /// </summary>
        public static readonly Vector3[] CashShelfSpots =
        {
            new(0.368f, 0.787f, 0.077f), new(-0.398f, 0.724f, 0.077f),   // the second shelf (top 0.60): four bricks three high, three two high
            new(0.452f, 1.184f, 0.077f), new(-0.448f, 1.247f, 0.077f),   // the third (1.06)
            new(-0.032f, 1.644f, 0.077f),                                // the fourth (1.52), between its bags
        };

        /// <summary>
        /// A meeting room is its table. Where the islands found no place for one (doors on every wall leave little of a
        /// small room), a smaller set gets every spot of the room and a narrower way round: the long table with six chairs,
        /// the round one with four, with two, alone.
        /// </summary>
        void MeetingTable(PlanRoom room)
        {
            if (m_InRoom.ContainsKey(PropKind.ConferenceTable) || m_InRoom.ContainsKey(PropKind.MeetingTable) || m_InRoom.ContainsKey(PropKind.RoundTable)) return;
            var b = room.Bounds;
            var spots = new List<Vector3>();
            float y = LevelLayout.FloorY(room.Floor);
            for (float x = b.xMin + 1.0f; x < b.xMax - 0.9f; x += 0.5f)
                for (float z = b.yMin + 1.0f; z < b.yMax - 0.9f; z += 0.5f)
                    if (InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            bool wide = b.width >= b.height;
            for (int option = room.Area > 18f ? 0 : 1; option < 4; option++)
                foreach (var s in spots)
                    for (int turn = 0; turn < (option == 3 ? 1 : 2); turn++)
                    {
                        // the table along the room first
                        bool alongX = wide == (turn == 0);
                        var f = new Frame(s, alongX ? Vector3.right : Vector3.forward, alongX ? Vector3.forward : Vector3.left);
                        var batch = new Batch();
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
                            if (option == 1) Chairs(f, batch, 4);
                            if (option == 2)
                            {
                                batch.Add(PropKind.Chair, f.P(0, 1.0f), f.Back);
                                batch.Add(PropKind.Chair, f.P(0, -1.0f), f.Face);
                            }
                            batch.Item(f.P(0, 0, 0.76f));
                        }
                        if (TryCommit(room, batch, 0.05f, 0.6f)) return;
                    }
        }

        /// <summary>
        /// The pieces that make a room what it is: an office without a desk, a server room without a rack, a meeting room
        /// without a table reads as a mistake (measured over 72 houses: 61 % of offices had no desk — the wall groups gave
        /// them guest chairs, a safe and shelves —, 20 % of server rooms no rack, 13 % of meeting rooms no table).
        /// </summary>
        public static readonly Dictionary<RoomType, PropKind[]> Signatures = new()
        {
            [RoomType.Office] = new[] { PropKind.Desk, PropKind.ExecutiveDesk, PropKind.StandingDesk, PropKind.Terminal, PropKind.ConsoleDesk, PropKind.SupervisorDesk, PropKind.DoctorDesk },
            [RoomType.OpenSpace] = new[] { PropKind.Desk, PropKind.StandingDesk, PropKind.Terminal },
            [RoomType.Server] = new[] { PropKind.ServerRack, PropKind.NetworkCabinet, PropKind.TapeLibrary },
            [RoomType.Meeting] = new[] { PropKind.MeetingTable, PropKind.RoundTable, PropKind.ConferenceTable },
            [RoomType.Lab] = new[] { PropKind.LabBench, PropKind.RobotTable, PropKind.WorkTable, PropKind.ClinicBench },
            [RoomType.Infirmary] = new[] { PropKind.HospitalBed, PropKind.ExamTable },
        };

        /// <summary>
        /// After the room's own groups and islands: a room still without its signature piece (<see cref="Signatures"/>)
        /// gets a compact one against a wall — a desk and its chair, a row of racks, a small table with two chairs, a work
        /// table, an examination couch — before the walls fill up with the rest.
        /// </summary>
        void Signature(PlanRoom room)
        {
            var kinds = SignaturesOf(m_L, room);
            if (kinds == null) return;
            foreach (var k in kinds) if (m_InRoom.ContainsKey(k)) return;
            Anchor(room, Option.Signature, 3, false, 0.7f); // a small room with doors on every wall: a narrower way past it
        }

        /// <summary>
        /// The options of <see cref="AnchorGroup"/> by name: the one contract between the callers of <see cref="Anchor(PlanRoom, int, int, bool, float)"/>
        /// and its cases. Per room type, a run of options from the biggest to ever smaller ones; a room with several groups
        /// (a restroom's stalls, basins, urinals; a charging room's docks and generator) has a run for each.
        /// </summary>
        static class Option
        {
            /// <summary>Any themed room's own piece: the biggest, then smaller ones (<see cref="Count"/> of them).</summary>
            public const int Biggest = 0, Smaller = 1, Smallest = 2, Count = 3;
            /// <summary>A restroom: three runs of three — the stalls, the basins under their mirrors, the urinals.</summary>
            public const int Stalls = 0, Basins = 3, Urinals = 6;
            /// <summary>The robots' charging room: a pair of docks, one dock, the generator, the remnant the humans left.</summary>
            public const int DockPair = 0, Dock = 1, Generator = 2, Remnant = 3;
            /// <summary>The control room: two terminals side by side, one, the video wall.</summary>
            public const int TwoTerminals = 0, OneTerminal = 1, VideoWall = 2;
            /// <summary>A lobby: the waiting seats (two rows, one), the mailboxes on the wall.</summary>
            public const int Seats = 0, Mailboxes = 2;
            /// <summary>A dental practice's reception (<see cref="Dental"/>): the front desk with the staff's chair behind it, the fish tank.</summary>
            public const int DentalDesk = 3, FishTank = 4;
            /// <summary>
            /// A dental surgery (<see cref="DentalSurgery"/>): two chairs either side of a half-glazed partition, one chair (each
            /// head to the wall, the dentist's stool behind it, the X-ray arm on the wall beside it), the chair lying along a
            /// wall; the cabinet run with its sink and sterilizer; last, the chair and stool alone (no arm: a short wall between doors).
            /// </summary>
            public const int DentalPair = 0, DentalChair = 1, DentalAlong = 2, DentalCounter = 3, DentalBare = 4;
            /// <summary>
            /// An eye examination room (<see cref="EyeRoom"/>): the refraction unit back to a wall with a lane before it, the
            /// unit back to any wall; the acuity chart on a wall of its own; the instrument table, the trial lens cabinet.
            /// </summary>
            public const int EyeLane = 0, EyeUnit = 1, EyeChart = 2, EyeTable = 3, TrialLens = 4;
            /// <summary>An optician's (<see cref="Eye"/>): the front desk with the staff's chair behind it, the wall of frames (two units, one).</summary>
            public const int OpticalDesk = 5, FrameWall = 6;
            /// <summary>A flat's bathroom: the bath, then the toilet with the basin.</summary>
            public const int Bath = 0, ToiletBasin = 1;
            /// <summary>A hospital's staff lounge in the workshop zone: the plain desk a camera terminal needs (LevelGenerator.PlaceTerminals).</summary>
            public const int StaffDesk = 0;
            /// <summary>A morgue: the steel counter with its sink (after the fridges' three options).</summary>
            public const int MorgueCounter = 3;
            /// <summary>A hospital's lab (<see cref="LabLayout"/>): its own pair of pieces against a wall, then the one (after the three generic options).</summary>
            public const int LabPair = 3, LabOne = 4;
            /// <summary>A hospital's lab: its rows of bench modules out from a wall (<see cref="LabRowShapes"/>, biggest first).</summary>
            public const int LabRows = 5;
            /// <summary>
            /// A pharmacy (<see cref="PharmacyLayout"/>): the locked dispensing machine; the back wall — shelving units side by
            /// side with the dispensing counter before them (three, two, one unit); the stock room's rows of steel shelving
            /// out from a wall (<see cref="StockRowShapes"/>, biggest first).
            /// </summary>
            public const int Dispenser = 0, PharmacyBack = 1, StockRows = 4;
            // the intensive care (IcuLayoutOf), a bed at a time: the single room's bed with its kit; an open bay's bed in its
            // curtain with a ventilator, or with a night table; a glass cubicle; the counter with its sink, the nurse's
            // workstation, a linen cupboard
            public const int IcuBay = 0, IcuBayVent = 1, IcuBayPlain = 2, IcuCubicle = 3, IcuCounter = 7, IcuDesk = 8, IcuCupboards = 9;
            /// <summary>
            /// A records archive (<see cref="ArchiveLayout"/>): ranges of shelving out from a wall (<see cref="ArchiveRowShapes"/>,
            /// biggest first: double-sided chart shelving, or steel box shelving back to back), then the bank of compact mobile
            /// shelving along a wall (six, five, four, three carriages with one aisle open; nine at most: 10 is <see cref="Signature"/>).
            /// </summary>
            public const int ArchiveRows = 0, CompactBank = 6;
            /// <summary>The first of the signature pieces (<see cref="Signature"/>; after every themed room's own runs).</summary>
            public const int Signature = 10;
        }

        void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = m_Rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>
        /// A themed room's own piece first, compact enough for a small room (a bed lengthwise along the wall, one pod, the
        /// video wall without its console…), so the room always reads as what it is; the rest comes after it. Tried along
        /// every wall, longest first, with the usual walkway in front, then with a narrower one.
        /// </summary>
        void Anchor(PlanRoom room)
        {
            if (room.Type == RoomType.Lobby && m_L.PlanKind == HouseKind.Hospital)
            {
                // a dental practice's front desk with the staff's chair behind it, its fish tank against a wall; every
                // hospital's waiting area its rows of seats
                if (Dental) { Anchor(room, Option.DentalDesk, 1, false, 0.8f); Anchor(room, Option.FishTank, 1, false, 0.8f); }
                if (Eye) { Anchor(room, Option.OpticalDesk, 1, false, 0.8f); Anchor(room, Option.FrameWall, 2, false, 0.8f); }
                Anchor(room, Option.Seats, 2, false);
                return;
            }
            if (room.Type == RoomType.Infirmary && Dental) { DentalSurgery(room); return; }
            if (room.Type == RoomType.Infirmary && Eye) { EyeRoom(room); return; }
            if (room.Type == RoomType.Lobby && m_L.PlanKind == HouseKind.Apartments) { Anchor(room, Option.Mailboxes, 1, false, 0.6f); return; } // the entrance hall's mailboxes
            if (room.Type < RoomType.Gym && room.Type is not (RoomType.Kitchen or RoomType.Restroom)) return;
            if (room.Type == RoomType.Restroom)
            {
                // a restroom is its stalls and its basins: both, each as big as the room takes; where no stall fits
                // (they are 1.5 m deep: a narrow room with doors at both ends has no place for one) urinals on a wall
                if (!Anchor(room, Option.Stalls, 3, false)) Anchor(room, Option.Urinals, 3, false);
                Anchor(room, Option.Basins, 3, false);
                return;
            }
            if (room.Type == RoomType.Workshop) { WorkshopBays(room); return; }
            if (room.Type == RoomType.Ward) { if (!Anchor(room, Option.Biggest, 1, false)) Anchor(room, Option.Smaller, 1, false); return; } // two beds, or one
            // the flats: the bed with its night tables (or the bed alone), the sofa (with its coffee table), the bath, then the
            // toilet and the basin, the hallway's shoe cabinet under the coat hooks
            if (room.Type is RoomType.Bedroom or RoomType.Living) { if (!Anchor(room, Option.Biggest, 1, false, 0.8f)) Anchor(room, Option.Smaller, 1, false, 0.7f); return; }
            if (room.Type == RoomType.Bathroom) { Anchor(room, Option.Bath, 1, false, 0.6f); Anchor(room, Option.ToiletBasin, 1, false, 0.6f); return; }
            if (room.Type == RoomType.FlatHall) { Anchor(room, Option.Biggest, 2, false, 0.7f); return; }
            if (room.Type == RoomType.Morgue)
            {
                // the bank of body fridges against a wall (the big one, or the small one where doors leave less wall; the
                // cold room a second bank), the suite's counter with its sink, then the free-standing group in the middle
                // (MorgueLayoutOf: the suite's row of tables, the cold room's row of trolleys, the mixed morgue's table)
                m_Morgue = MorgueLayoutOf(m_L.Seed, room.Id);
                if (!Anchor(room, Option.Biggest, 1, false, 0.8f)) Anchor(room, Option.Smaller, 1, false, 0.7f);
                else if (m_Morgue == MorgueLayout.Cold) Anchor(room, Option.Smaller, 1, false, 0.8f);
                if (m_Morgue == MorgueLayout.Suite) Anchor(room, Option.MorgueCounter, 1, false, 0.8f);
                for (m_MorgueTables = m_Morgue == MorgueLayout.Mixed ? 1 : 3; m_MorgueTables >= 1; m_MorgueTables--)
                    if (AnchorFree(room))
                    {
                        if (m_Morgue == MorgueLayout.Suite) LampsOverTables(room);
                        m_MorgueTables = 1;
                        return;
                    }
                m_MorgueTables = 1;
                m_BareIsland = true; // (a small morgue: the table alone, or its head against a wall)
                bool free = AnchorFree(room);
                m_BareIsland = false;
                if (!free) Anchor(room, Option.Smallest, 1, false, 0.8f);
                if (m_Morgue == MorgueLayout.Suite) LampsOverTables(room);
                return;
            }
            if (room.Type == RoomType.Pharmacy)
            {
                // what the pharmacy is (PharmacyLayoutOf). The dispensary: its wall of shelving with the counter before it
                // first (the counter free in the room where no wall takes both), then the locked dispensing machine. The
                // stock room and the automated pharmacy: the machine first (the room's lock: its wall is never taken), then
                // what stands free in the middle — the work table; three, two, one shelf islands — and then their wall: rows
                // of steel shelving out from it, or the shelving with the service counter before it (and a second machine)
                m_Pharmacy = PharmacyLayoutOf(m_L.Seed, room.Id);
                m_PharmacyWood = m_Pharmacy == PharmacyLayout.Dispensary && PharmacyWood(m_L.Seed, room.Id);
                if (m_Pharmacy == PharmacyLayout.Dispensary)
                {
                    if (!Anchor(room, Option.PharmacyBack, 3, false, 0.8f))
                    {
                        m_BareIsland = true;
                        AnchorFree(room);
                        m_BareIsland = false;
                    }
                    Anchor(room, Option.Dispenser, 1, false, 0.7f);
                    return;
                }
                bool dispenser = Anchor(room, Option.Dispenser, 1, false, 0.7f);
                bool middle = false;
                for (m_PharmacyRows = m_Pharmacy == PharmacyLayout.Automated ? 3 : 1; m_PharmacyRows >= 1 && !middle; m_PharmacyRows--)
                    middle = AnchorFree(room);
                m_PharmacyRows = 1;
                if (!middle)
                {
                    m_BareIsland = true;
                    AnchorFree(room);
                    m_BareIsland = false;
                }
                if (m_Pharmacy == PharmacyLayout.Stock) Anchor(room, Option.StockRows, StockRowShapes.Length, false, 0.8f);
                else
                {
                    Anchor(room, Option.PharmacyBack, 3, false, 0.8f);
                    if (dispenser) Anchor(room, Option.Dispenser, 1, false, 0.8f);
                }
                return;
            }
            if (room.Type == RoomType.Archive)
            {
                // what the archive is (ArchiveLayoutOf). The chart room and the box store: ranges of shelving out from a
                // wall (charts double-sided, boxes in steel units back to back), the compact store: its bank of carriages
                // against a wall; then the sorting table free in the middle (alone where the room is small). The walls
                // take their shelving after (Furnisher.Walls).
                m_Archive = ArchiveLayoutOf(m_L.Seed, room.Id);
                if (m_Archive == ArchiveLayout.Compact) Anchor(room, Option.CompactBank, 4, false, 0.8f);
                else Anchor(room, Option.ArchiveRows, ArchiveRowShapes.Length, false, 0.8f);
                if (!AnchorFree(room))
                {
                    m_BareIsland = true;
                    AnchorFree(room);
                    m_BareIsland = false;
                }
                return;
            }
            if (room.Type == RoomType.IntensiveCare)
            {
                // what the intensive care is (IcuLayoutOf). The single room: its bed with its kit (against a wall, or free in
                // the room), then the counter with its sink. The bays: a bed for every 12 m² (2–4), each a bay of its own
                // along the walls (a glass cubicle, or a curtained bed), the linen cupboards; the nurse station in the middle
                m_Icu = IcuLayoutOf(m_L.Seed, room);
                m_IcuStation = false;
                if (m_Icu == IcuLayout.Single)
                {
                    if (!Anchor(room, Option.IcuBay, 1, true, 0.8f)) return;
                    Anchor(room, Option.IcuCounter, 1, false, 0.7f);
                    Anchor(room, Option.IcuDesk, 1, false, 0.7f);
                    return;
                }
                int want = Mathf.Clamp(Mathf.FloorToInt(room.Area / IcuAreaPerBed), 2, 4), beds = 0;
                for (int i = 0; i < want; i++)
                {
                    int bay = m_Icu == IcuLayout.Cubicles ? Option.IcuCubicle : i % 2 == 0 ? Option.IcuBayVent : Option.IcuBayPlain;
                    if (Anchor(room, bay, 1, false, 0.8f) || (bay != Option.IcuBayPlain && Anchor(room, Option.IcuBayPlain, 1, false, 0.8f))) beds++;
                }
                if (beds == 0 && !Anchor(room, Option.IcuBay, 1, true, 0.8f)) return;
                // the nurse station in the middle, among the beds; none fits there — her workstation against a wall
                m_IcuStation = true;
                int station = IslandsAt(room, 1);
                m_IcuStation = false;
                if (station == 0) Anchor(room, Option.IcuDesk, 1, false, 0.8f);
                for (int i = 0; i < 2; i++) Anchor(room, Option.IcuCupboards, 1, false, 0.8f);
                return;
            }
            if (room.Type == RoomType.Lab && Clinic)
            {
                // what the lab is (LabLayoutOf) by its wall piece — the analysers, the fume hood with its reagents, the biosafety
                // cabinet with its freezer — and its island (the islands pass adds more of them where the floor takes them)
                m_Lab = LabLayoutOf(m_L.Seed, room.Id);
                if (!Anchor(room, Option.LabPair, 1, false, 0.8f)) Anchor(room, Option.LabOne, 1, false, 0.7f);
                // then what a lab is known by (2026-12-08 references): rows of the same bench out from a wall, each under its
                // reagent shelves, stools down both sides and aisles between — the islands pass is the fallback where none fit
                m_LabRows = Anchor(room, Option.LabRows, LabRowShapes.Length, false, 0.8f);
                return;
            }
            if (room.Type == RoomType.NurseStation && StationCounter(room)) return;
            if (room.Type is RoomType.NurseStation or RoomType.Operating or RoomType.Imaging) // in the middle
            {
                AnchorFree(room);
                if (room.Type == RoomType.Operating)
                    for (int i = m_L.Props.Count - 1; i >= 0; i--)
                        if (m_L.Props[i].Kind == PropKind.SurgicalTable && m_P.RoomAt(m_L.Props[i].Position + Vector3.up * 0.3f) == room)
                        {
                            // the lamps hang from the ceiling over the table (nothing to walk into: no check against what stands under them)
                            Put(room, PropKind.SurgicalLights, m_L.Props[i].Position, m_L.Props[i].RotationY);
                            break;
                        }
                return;
            }
            if (room.Type == RoomType.ChargingStation) { ChargingStation(room); return; }
            if (room.Type == RoomType.PaintBooth) { AnchorFree(room); return; } // the car in the middle of the booth
            if (room.Type == RoomType.ControlRoom)
            {
                // the house's two robot terminals: side by side, or each against its own wall (the video wall if neither fits)
                // (a narrower way past them where the walls are short: the second terminal belongs here too)
                if (Anchor(room, Option.TwoTerminals, 1, false, 0.7f)) return;
                if (Anchor(room, Option.OneTerminal, 1, false, 0.7f)) { Anchor(room, Option.OneTerminal, 1, false, 0.7f); return; }
                Anchor(room, Option.VideoWall, 1, true);
                return;
            }
            Anchor(room, Option.Biggest, Option.Count, true);
        }

        /// <summary>How many docks a charging room tries for — one per this much of its floor, m² (pairs while the walls take them, then singles).</summary>
        const float AreaPerDock = 4f;
        /// <summary>A charging room's docks at least and at most.</summary>
        const int FewestDocks = 4, MostDocks = 12;
        bool m_GeneratorPlaced;

        /// <summary>
        /// The robots' charging room (<see cref="ChargingRooms"/>): their docks along the walls first — where the guards
        /// rest —, then the generator (free in the middle of a big room, else against a wall), and the one piece the humans
        /// left, pushed askew against a wall. The walls then fill with battery stacks, scrap shrines, conduit growths and
        /// cable masses (<see cref="WallGroup"/>).
        /// </summary>
        void ChargingStation(PlanRoom room)
        {
            m_GeneratorPlaced = false;
            int docks = 0, wanted = Mathf.Clamp(Mathf.FloorToInt(room.Area / AreaPerDock), FewestDocks, MostDocks);
            while (docks + 2 <= wanted && Anchor(room, Option.DockPair, 1, false, 0.8f)) docks += 2;
            while (docks < wanted && Anchor(room, Option.Dock, 1, false, 0.8f)) docks++;
            if (!(room.Area >= 24f && AnchorFree(room))) Anchor(room, Option.Generator, 1, false, 0.8f);
            m_GeneratorPlaced = true;
            Anchor(room, Option.Remnant, 1, false, 0.8f);
        }

        /// <summary>
        /// The workshop hall's service bays along the street wall, one per 4 m: a closed sectional door against the wall, the
        /// painted lines of the bay and in it a car up on a lift, a car with its hood up, one parked, one on jack stands or
        /// a lift waiting empty — nose in, as they drive in. Where a doorway keeps the floor clear, the bay is left out.
        /// </summary>
        void WorkshopBays(PlanRoom room)
        {
            (PlanWall w, Vector3 n) street = default;
            bool found = false;
            foreach (var face in FacesOf(room))
            {
                if (face.n.z < 0.9f) continue;                     // the street is at z = 0: its wall's inner side looks +z
                if (!found || face.w.A.y < street.w.A.y - 0.01f || (Mathf.Abs(face.w.A.y - street.w.A.y) < 0.01f && face.w.Length > street.w.Length))
                {
                    street = face;
                    found = true;
                }
            }
            if (!found) return;
            var (wall, n) = street;
            var u = new Vector3(wall.Dir.x, 0, wall.Dir.y);
            float y = LevelLayout.FloorY(room.Floor);
            var origin = new Vector3(wall.A.x, y, wall.A.y) + n * (LevelMetrics.WallThickness / 2f);
            float bay = PlanGenerator.BayWidth;
            int count = Mathf.FloorToInt((wall.Length - 0.6f) / bay);
            float t0 = (wall.Length - count * bay) / 2f;
            var cars = new[] { PropKind.LiftCar, PropKind.CarHoodOpen, PropKind.CarParked, PropKind.CarOnStands, PropKind.LiftEmpty };
            var odds = new[] { 0.35, 0.2, 0.15, 0.15, 0.15 };
            for (int k = 0; k < count; k++)
            {
                var f = new Frame(origin + u * (t0 + k * bay + bay / 2f), u, n);
                double roll = m_Rng.NextDouble();
                int pick = 0;
                for (double acc = odds[0]; pick < odds.Length - 1 && roll > acc; acc += odds[++pick]) { }
                var car = cars[pick];
                // the whole bay first; where a doorway or a patrol keeps some of it free: without the door, without the lines,
                // a narrower car
                foreach (var (door, lines, kind) in new[] { (true, true, car), (false, true, car), (false, false, car), (false, false, PropKind.CarParked) })
                {
                    var b = new Batch();
                    if (door) b.Add(PropKind.GarageDoor, f.P(0, 0.01f), f.Face, solid: false);
                    if (lines) b.Add(PropKind.BayLines, f.P(0, 3.3f, 0.002f), f.Face, solid: false);
                    b.Add(kind, f.P(0, 3.4f), f.Face);
                    // a part left on the trunk lid of a car waiting its turn
                    if (kind is PropKind.CarParked or PropKind.CarHoodOpen && Chance(0.5)) b.Item(f.P(R(-0.3f, 0.3f), 1.7f, 0.9f));
                    if (TryCommit(room, b, 0.05f)) break;
                }
            }
        }

        /// <summary>
        /// The nurse station's counter: parallel to its open side, facing the corridor a little way in (the nurses see
        /// the corridor and whoever comes up to the ledge), their chairs behind it.
        /// </summary>
        bool StationCounter(PlanRoom room)
        {
            foreach (var d in m_L.Doorways)
            {
                if (d.Kind != EdgeType.Open || (d.RoomA != room.Id && d.RoomB != room.Id)) continue;
                var across = d.Rotation * Vector3.forward;
                across.y = 0f;
                if (Vector3.Dot(room.Center - d.Position, across) < 0f) across = -across;
                across.Normalize();
                var along = Vector3.Cross(Vector3.up, across);
                float yaw = Mathf.Atan2(-across.x, -across.z) * Mathf.Rad2Deg; // its front to the corridor
                foreach (float depth in new[] { 4.6f, 4.0f, 3.2f, 2.6f, 2.1f, 1.7f }) // past the room's middle: the floor before it stays open to the corridor (a shallow station: nearer the open wall)
                {
                    var p = d.Position + across * depth;
                    p.y = LevelLayout.FloorY(room.Floor);
                    var b = new Batch();
                    b.Add(PropKind.NurseStationDesk, p, yaw);
                    b.Add(PropKind.Chair, p + across * 0.95f - along * 0.7f, yaw);
                    b.Add(PropKind.Chair, p + across * 0.95f + along * 0.7f, yaw);
                    b.Item(p + across * 0.1f + along * R(-1f, 1f) + Vector3.up * 0.765f); // (the work top: 0.76)
                    if (TryCommit(room, b, 0.05f)) return true;
                }
            }
            return false;
        }

        /// <summary>The room's own free-standing group in the middle (no option against a wall tried).</summary>
        bool AnchorFree(PlanRoom room) => Anchor(room, 0, 0, true);

        /// <summary>The room's free-standing group without its extras (<see cref="Island"/>): the second try where the whole group does not fit.</summary>
        bool m_BareIsland;

        /// <summary>Between the middles of the autopsy suite's tables, side by side: a table's 0.8 m and a walk of 1.3 m (the lamps over them, 2.04 m across, clear each other).</summary>
        const float MorgueTableStep = 2.1f;

        /// <summary>The lab island (hospital_lab.py): a stool's middle from the island's, its worktop's height and a free strip on it for loot (each long side), metres.</summary>
        const float LabIslandStool = 0.98f, LabIslandTop = 0.925f, LabIslandLoot = 0.45f;
        /// <summary>A lab's rows (<see cref="Option.LabRows"/>): how many rows side by side and how many bench modules in each, biggest first (five at most: option 10 is <see cref="Option.Signature"/>). Every lab kind gets them.</summary>
        static readonly (int rows, int modules)[] LabRowShapes = { (3, 2), (2, 2), (1, 3), (1, 2), (2, 1) }; // (a longer row before two stubs: the stubs left the middle bare; one module alone is the islands pass)

        /// <summary>The stock room's rows (<see cref="Option.StockRows"/>): how many rows of steel shelving side by side and how many units long, biggest first (six at most: option 10 is <see cref="Option.Signature"/>).</summary>
        static readonly (int rows, int units)[] StockRowShapes = { (3, 3), (2, 3), (3, 2), (2, 2), (1, 3), (1, 2) };

        /// <summary>Between the middles of two rows of steel shelving: a row is two units back to back (1 m), an aisle of 1.2 m.</summary>
        const float StockRowStep = 2.2f;

        /// <summary>The automated pharmacy's shelf islands side by side: an island's 0.9 m and an aisle of 1.3 m.</summary>
        const float GondolaStep = 2.2f;

        /// <summary>The staff's aisle between the pharmacy's wall shelving and the back of its counter, metres.</summary>
        const float CounterAisle = 1.0f;

        /// <summary>Heights of the pharmacy pieces' clear tops (hospital_pharmacy.py): where loot lies on them, metres.</summary>
        const float PharmacyCounterTop = 0.955f, PharmacyTableTop = 0.925f, GondolaTop = 1.505f;
        // the wood shelving unit's waist-high ledge (hospital_pharmacy.py): its free strip is 0.08..0.24 m before the unit's middle
        const float WoodShelfTop = 0.925f, WoodShelfLedge = 0.16f;

        /// <summary>
        /// The intensive care's bed (hospital_icu.py): pulled this far from the wall (the nurses reach its head); a bay with
        /// its kit this wide; the open bay's beds this far apart (a bed's metre, the ventilator and the next bed's pump pole
        /// between them); a glass cubicle this wide.
        /// </summary>
        const float IcuBedOut = 0.3f, IcuBayWidth = 2.4f, IcuBayGap = 0.2f, IcuCubicleWidth = 3.2f, IcuAreaPerBed = 12f;

        /// <summary>The nurse's workstation (hospital_icu_fit.py): its desktop's height and a clear spot on it for loot (u, from its middle toward the front).</summary>
        const float AdvancedPcTop = 0.905f;
        static readonly Vector2 AdvancedPcLoot = new(0.57f, 0.19f);
        const float IcuCounterTop = 0.925f;
        /// <summary>The charting cart's worksurface, for loot (hospital_icu_bedside.py).</summary>
        const float ChartingCartTop = 1.0f;
        /// <summary>The supply cart's middle shelf, kept clear for loot (hospital_icu_carts.py).</summary>
        const float SupplyCartShelf = 0.96f;

        /// <summary>An archive's ranges (<see cref="Option.ArchiveRows"/>): how many side by side and how many units long, biggest first (six at most: then <see cref="Option.CompactBank"/>).</summary>
        static readonly (int rows, int units)[] ArchiveRowShapes = { (3, 3), (2, 3), (3, 2), (2, 2), (1, 3), (1, 2) };
        /// <summary>Between the middles of two ranges: a double-sided chart range (0.75 m) or two box units back to back (0.9 m), an aisle of 1.1 m.</summary>
        const float ChartRowStep = 1.85f, BoxRowStep = 2.0f;
        /// <summary>The compact store's open aisle between two carriages, metres (the bank's carriages otherwise touch).</summary>
        const float CompactAisle = 0.9f;
        /// <summary>Heights of the archive pieces' clear tops and shelves (hospital_archive_*.py): where loot lies, metres.</summary>
        const float ChartShelfTop = 2.1f, FilmRackTop = 1.5f, MicroficheDeskTop = 0.74f, SortingTableTop = 0.9f;
        const float FileTrolleyShelf = 0.218f;
        // where loot lies clear on the archive pieces (hospital_archive_*.py), along the model's x in Unity (a wall piece's
        // x is the wall's u; a range unit's x points out of its back side): the box shelving's top deck (a flat box at its
        // −x end), the chart trolley's bottom shelf (a stack of charts at its +x end), the microfiche desk (the reader at
        // its −x half), the sorting table (piles at its +x end)
        const float ArchiveShelfTop = 2.098f;
        static readonly Vector2 ArchiveShelfLoot = new(-0.12f, 0.5f), FileTrolleyLoot = new(-0.3f, -0.02f), MicroficheLoot = new(0.06f, 0.27f), SortingLoot = new(-0.38f, 0.12f);

        /// <summary>
        /// An intensive care bed at (u, n) of a group, head to the wall, with its kit: the headwall over it, the ceiling boom
        /// with its monitors at its head, the pump pole on one side and the ventilator (or the dialysis machine) on the other, the over-bed table by its foot half.
        /// </summary>
        void IcuBedKit(Frame f, Batch b, float u, float n, bool ventilator)
        {
            b.Add(PropKind.IcuBed, f.P(u, n), f.Face);
            b.Add(PropKind.BedHeadwall, f.P(u, BackOf(PropKind.BedHeadwall)), f.Face, solid: false);
            b.Add(PropKind.IcuBoom, f.P(u + IcuBoomSide, BackOf(PropKind.IcuBoom)), f.Face, solid: false); // (its mount on the wall, the arm out over the bed's head)
            float side = FootprintOf(PropKind.IcuBed).xMax + 0.08f;
            b.Add(PropKind.InfusionPole, f.P(u - side - FootprintOf(PropKind.InfusionPole).xMax, n - 0.35f), f.Face + R(-20f, 20f));
            if (ventilator) b.Add(PropKind.Ventilator, f.P(u + side + FootprintOf(PropKind.Ventilator).xMax, n - 0.45f), f.AgainstU + R(-15f, 15f)); // (its screen to the bed)
            else b.Add(PropKind.CrrtMachine, f.P(u + side + FootprintOf(PropKind.CrrtMachine).yMax, n - 0.45f), f.AgainstU + R(-15f, 15f)); // (the dialysis machine, its pumps to the bed: a night table read as a bedroom)
            // the over-bed table parked by the foot half on the machine's side, its long side along the bed
            if (Chance(0.7)) b.Add(PropKind.OverbedTable, f.P(u + side + FootprintOf(PropKind.OverbedTable).yMax + 0.02f, n + 0.6f), f.AgainstU + R(-8f, 8f));
            if (Chance(0.4)) b.Item(f.P(u + R(-0.25f, 0.25f), n + 0.25f, IcuMattressTop)); // (on the sheet, below the raised backrest)
        }

        /// <summary>Where the boom's mount is from the bed's middle, across (hospital_icu.py), and the bed's mattress top for loot.</summary>
        const float IcuBoomSide = 0.75f, IcuMattressTop = 0.635f;

        /// <summary>Between the middles of two rows of lab benches: a bench's 1.5 m, a stool each side, a walk of 0.85 m between the stools.</summary>
        const float LabRowStep = 3.2f;

        /// <summary>The lab being furnished got its rows of benches (<see cref="Option.LabRows"/>): no islands then.</summary>
        bool m_LabRows;

        const float LabIslandAisle = 1.0f; // (the walkway round the lab island: a robot is 0.8 m wide — the full aisle kept it out of labs under 7 m)

        /// <summary>The suite's lamps from the ceiling, one over each of its autopsy tables (nothing to walk into, as in a theatre).</summary>
        void LampsOverTables(PlanRoom room)
        {
            int count = m_L.Props.Count;
            for (int i = 0; i < count; i++)
                if (m_L.Props[i].Kind is PropKind.AutopsyTable or PropKind.AutopsyTableCovered && m_P.RoomAt(m_L.Props[i].Position + Vector3.up * 0.3f) == room)
                    Put(room, PropKind.SurgicalLights, m_L.Props[i].Position, m_L.Props[i].RotationY);
        }

        /// <summary>
        /// The first of <paramref name="count"/> options of <see cref="AnchorGroup"/> from <paramref name="first"/> (an <see cref="Option"/>)
        /// that fits along a wall (or, when <paramref name="free"/>, in the middle).
        /// </summary>
        bool Anchor(PlanRoom room, int first, int count, bool free, float narrowest = 1.0f)
        {
            var faces = FacesOf(room);
            // stalls are deep (1.5 m): at the end wall of a narrow restroom they leave the whole length to walk, along
            // its side they would leave a slot
            if (room.Type == RoomType.Restroom && first == Option.Stalls) faces.Reverse();
            // an intensive care's beds go a bay at a time: the walls furthest from its doors first, so they line up there (the
            // first bed pushed mid-wall by a door's clear space left its walkway across the next wall's bays)
            if (room.Type == RoomType.IntensiveCare) faces.Sort((a, c) => FromDoors(room, c.w).CompareTo(FromDoors(room, a.w)));
            float y = LevelLayout.FloorY(room.Floor);
            // the best option first (the biggest), smaller ones where doors leave too little wall
            for (int option = first; option < first + count; option++)
                foreach (float walk in narrowest < 1.0f ? new[] { 1.7f, 1.0f, narrowest } : new[] { 1.7f, 1.0f })
                    foreach (var (w, n) in faces)
                    {
                        var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                        // (from the faces of the walls at its ends: the wall's line runs into them by half their thickness)
                        float end0 = LevelMetrics.WallThickness / 2f + 0.05f, end1 = w.Length - LevelMetrics.WallThickness / 2f - 0.05f;
                        var ts = new List<float>();
                        for (float t = end0; t < end1 - 0.1f; t += 0.25f) ts.Add(t);
                        // the intensive care's one bed: from the wall's middle out (pushed into a corner from the wall's
                        // start it read as a bed parked aside; the bay's beds line up from the corner, a bay at a time)
                        bool middle = room.Type == RoomType.IntensiveCare && option == Option.IcuBay;
                        if (middle) ts.Sort((a, c) => Mathf.Abs(a + IcuBayWidth / 2f - (end0 + end1) / 2f).CompareTo(Mathf.Abs(c + IcuBayWidth / 2f - (end0 + end1) / 2f)));
                        foreach (float t in ts)
                        {
                            var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                            var batch = new Batch();
                            float width = AnchorGroup(room, batch, new Frame(face, u, n), option);
                            if (width < 0f) continue; // (no such group at this spot: the next one)
                            if (width == 0f) break;
                            if (t + width > end1) { if (middle) continue; break; }
                            var shift = u * (width / 2f);
                            for (int i = 0; i < batch.Pieces.Count; i++) { var q = batch.Pieces[i]; q.Pos += shift; batch.Pieces[i] = q; }
                            for (int i = 0; i < batch.Items.Count; i++) batch.Items[i] += shift;
                            if (Deep(room, face + shift, n, batch, walk) && TryCommit(room, batch, front: n)) return true;
                        }
                    }
            if (!free) return false;
            // doors everywhere along the walls: the piece stands free in the room, an aisle round it
            var b = room.Bounds;
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.2f; x < b.xMax - 1.1f; x += 0.5f)
                for (float z = b.yMin + 1.2f; z < b.yMax - 1.1f; z += 0.5f)
                    if (InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            bool wide = b.width >= b.height;
            foreach (var s in spots)
            {
                // the room's own free-standing group (a table, a bed, a pool table — never a thing that hangs on a wall)
                var f = new Frame(s, wide ? Vector3.right : Vector3.forward, wide ? Vector3.forward : Vector3.left);
                var batch = new Batch();
                Island(room, f, batch);
                if (batch.Pieces.Count > 0 && batch.Pieces.TrueForAll(p => p.Solid) && TryCommit(room, batch, 0.05f, 0.9f)) return true;
            }
            return false;
        }

        /// <summary>
        /// A themed room's group against a wall (centred on the frame, u along the wall) for an <see cref="Option"/>;
        /// its width, 0 = no such option, below 0 = not at this spot.
        /// </summary>
        float AnchorGroup(PlanRoom room, Batch b, Frame f, int option)
        {
            float Single(PropKind k, float w) { b.Add(k, f.P(0, BackOf(k)), f.Face); return w; }
            float Out(PropKind k, float v, float w) { b.Add(k, f.P(0, v), f.Face); return w; }
            // lying along the wall (its side to it): beds, pods
            float Along(PropKind k)
            {
                var r = FootprintOf(k);
                b.Add(k, f.P(0, r.width / 2f + WallGap), f.Face + 90f);
                return r.height + 0.05f;
            }
            switch (room.Type, option)
            {
                // the robots' charging room: docks in pairs or alone, the generator against a wall, the humans' remnant askew
                case (RoomType.ChargingStation, Option.DockPair):
                    foreach (float u in new[] { -0.62f, 0.62f }) b.Add(PropKind.ChargingDock, f.P(u, BackOf(PropKind.ChargingDock)), f.Face);
                    return 2.45f;
                case (RoomType.ChargingStation, Option.Dock): return Single(PropKind.ChargingDock, 1.2f);
                case (RoomType.ChargingStation, Option.Generator): return Single(PropKind.Generator, 1.9f);
                case (RoomType.ChargingStation, Option.Remnant):
                {
                    var k = ChargingRooms.Remnant(m_L.ChargingFrom.TryGetValue(room.Id, out var from) ? from : RoomType.Office);
                    var r = FootprintOf(k);
                    b.Add(k, f.P(0f, BackOf(k) + 0.15f), f.Face + (Chance(0.5) ? 14f : -14f));
                    return r.width + 0.5f;
                }
                case (RoomType.Kitchen, Option.Biggest):
                case (RoomType.Kitchen, Option.Smaller):
                {
                    // the kitchen run (or its shorter half): sink, cooker, worktop with its microwave and the coffee machine, cupboards
                    // over it, and the fridge at its end (every kitchen has one); the whole run shifted to centre it
                    bool full = option == Option.Biggest;
                    float shift = full ? -0.36f : -0.355f;
                    float sink = (full ? -1.52f : -1.22f) + shift, counter = (full ? 0.92f : 0.62f) + shift;
                    b.Add(PropKind.KitchenSink, f.P(sink, BackOf(PropKind.KitchenSink)), f.Face);
                    if (full) b.Add(PropKind.Stove, f.P(-0.62f + shift, BackOf(PropKind.Stove)), f.Face);
                    b.Add(PropKind.Fridge, f.P(counter + 1.22f + 0.37f, BackOf(PropKind.Fridge)), f.Face);
                    b.Add(PropKind.KitchenCounter, f.P(counter, BackOf(PropKind.KitchenCounter)), f.Face);
                    var cx = Quaternion.Euler(0, f.Face, 0) * Vector3.right;
                    b.Add(PropKind.CoffeeMachine, f.P(counter, BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + cx * 0.75f, f.Face, solid: false);
                    b.Add(PropKind.WallCabinet, f.P(sink, BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                    if (full) b.Add(PropKind.WallCabinet, f.P(counter, BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                    b.Item(f.P(counter, BackOf(PropKind.KitchenCounter), 0.93f));
                    return full ? 5.02f : 4.41f;
                }
                case (RoomType.Kitchen, Option.Smallest):
                    // the smallest: the sink and the fridge beside it
                    b.Add(PropKind.KitchenSink, f.P(-0.36f, BackOf(PropKind.KitchenSink)), f.Face);
                    b.Add(PropKind.WallCabinet, f.P(-0.36f, BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                    b.Add(PropKind.Fridge, f.P(0.61f, BackOf(PropKind.Fridge)), f.Face);
                    return 1.96f;
                // the stalls: three, two, one
                case (RoomType.Restroom, Option.Stalls): return Row(f, b, PropKind.ToiletStall, room.Area > 14f ? 3 : 2, 1.06f);
                case (RoomType.Restroom, Option.Stalls + 1): return Row(f, b, PropKind.ToiletStall, room.Area > 14f ? 2 : 1, 1.06f);
                case (RoomType.Restroom, Option.Stalls + 2): return Row(f, b, PropKind.ToiletStall, 1, 1.06f);
                // the basins under their mirrors, the hand dryer beside them
                case (RoomType.Restroom, Option.Basins):
                    b.Add(PropKind.MirrorSink, f.P(-0.62f, BackOf(PropKind.MirrorSink)), f.Face);
                    b.Add(PropKind.MirrorSink, f.P(0.18f, BackOf(PropKind.MirrorSink)), f.Face);
                    b.Add(PropKind.HandDryer, f.P(0.82f, BackOf(PropKind.HandDryer)), f.Face, solid: false);
                    return 2.0f;
                case (RoomType.Restroom, Option.Basins + 1):
                    b.Add(PropKind.MirrorSink, f.P(-0.22f, BackOf(PropKind.MirrorSink)), f.Face);
                    b.Add(PropKind.HandDryer, f.P(0.42f, BackOf(PropKind.HandDryer)), f.Face, solid: false);
                    return 1.2f;
                case (RoomType.Restroom, Option.Basins + 2): return Single(PropKind.MirrorSink, 0.75f);
                case (RoomType.Restroom, Option.Urinals): return Row(f, b, PropKind.Urinal, 3, 0.7f);
                case (RoomType.Restroom, Option.Urinals + 1): return Row(f, b, PropKind.Urinal, 2, 0.7f);
                case (RoomType.Restroom, Option.Urinals + 2): return Single(PropKind.Urinal, 0.6f);
                case (RoomType.Gym, Option.Biggest): return Single(PropKind.DumbbellRack, 1.5f);
                case (RoomType.Gym, Option.Smaller): return Single(PropKind.ExerciseBike, 0.65f);
                case (RoomType.Gym, Option.Smallest): return Out(PropKind.PunchingBag, 0.5f, 0.7f);
                case (RoomType.Library, Option.Biggest): return Row(f, b, PropKind.TallBookcase, 2, 1.02f);
                case (RoomType.Library, Option.Smaller): return Single(PropKind.TallBookcase, 1.05f);
                case (RoomType.Library, Option.Smallest): return Out(PropKind.Globe, 0.4f, 0.7f);
                case (RoomType.CopyRoom, Option.Biggest): { Single(PropKind.Copier, 1.0f); b.Item(f.P(0.2f, BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
                case (RoomType.CopyRoom, Option.Smaller): return Single(PropKind.PaperStack, 0.85f);
                case (RoomType.CopyRoom, Option.Smallest): return Single(PropKind.Shredder, 0.5f);
                // the robots' control consoles (the house's terminals, LevelGenerator.PlaceTerminals), an operator's chair at each
                case (RoomType.ControlRoom, Option.TwoTerminals):
                    foreach (float u in new[] { -0.85f, 0.85f })
                    {
                        b.Add(PropKind.Terminal, f.P(u, BackOf(PropKind.Terminal)), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(u, BackOf(PropKind.Terminal) + 0.85f), f.Back);
                    }
                    return 3.4f;
                case (RoomType.ControlRoom, Option.OneTerminal):
                    b.Add(PropKind.Terminal, f.P(0, BackOf(PropKind.Terminal)), f.Face);
                    b.Add(PropKind.OperatorChair, f.P(0, BackOf(PropKind.Terminal) + 0.85f), f.Back);
                    return 1.7f;
                case (RoomType.ControlRoom, Option.VideoWall): return Single(PropKind.MonitorWall, 2.45f);
                // a hospital's lab (Clinic): the bench with its microscope and centrifuge, the sample fridge, the reagents
                case (RoomType.Lab, Option.Biggest) when Clinic:
                case (RoomType.Lab, Option.Signature) when Clinic:
                    b.Add(PropKind.ClinicBench, f.P(0, BackOf(PropKind.ClinicBench)), f.Face);
                    b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 1.05f), f.Back);
                    b.Item(f.P(R(-0.35f, 0.35f), BackOf(PropKind.ClinicBench) + 0.2f, 0.91f));
                    return 1.85f;
                case (RoomType.Lab, Option.Smaller) when Clinic: return Single(PropKind.MedFridge, 0.75f);
                case (RoomType.Lab, Option.Smallest) when Clinic: { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                case (RoomType.Lab, Option.Signature + 1) when Clinic: return Single(PropKind.ClinicBench, 1.85f);
                // a hospital's lab by what it is (LabLayoutOf): two analysers side by side, the fume hood with the reagent shelf beside
                // it, the biosafety cabinet with a sample freezer beside it — then the first of them alone
                case (RoomType.Lab, Option.LabPair) when Clinic:
                case (RoomType.Lab, Option.LabOne) when Clinic:
                {
                    var (a, c) = m_Lab switch
                    {
                        LabLayout.Analysis => (PropKind.BloodAnalyser, PropKind.BloodAnalyser),
                        LabLayout.Chemistry => (PropKind.FumeHood, PropKind.ReagentShelf),
                        _ => (PropKind.BiosafetyCabinet, PropKind.LabFreezer),
                    };
                    if (option == Option.LabOne) return Single(a, FootprintOf(a).width + 0.05f);
                    float wa = FootprintOf(a).width, wc = FootprintOf(c).width, gap = 0.08f, half = (wa + gap + wc) / 2f;
                    b.Add(a, f.P(-half + wa / 2f, BackOf(a)), f.Face);
                    b.Add(c, f.P(half - wc / 2f, BackOf(c)), f.Face);
                    return wa + gap + wc + 0.05f;
                }
                // a hospital's lab's rows: bench modules end to end out from the wall (the first one's end at it), a stool at
                // each module's knee space on both sides, loot on a work strip beside the shelves; the rows side by side along the wall
                case (RoomType.Lab, >= Option.LabRows) when Clinic && option < Option.LabRows + LabRowShapes.Length:
                {
                    var (rows, modules) = LabRowShapes[option - Option.LabRows];
                    float length = FootprintOf(PropKind.LabIsland).width, half = (rows - 1) / 2f;
                    for (int r = 0; r < rows; r++)
                    {
                        float u = (r - half) * LabRowStep;
                        for (int m = 0; m < modules; m++)
                        {
                            float v = WallGap + length * (m + 0.5f);
                            b.Add(PropKind.LabIsland, f.P(u, v), f.Face + 90f);
                            if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u - LabIslandStool, v + R(-0.15f, 0.15f)), f.Face);
                            if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u + LabIslandStool, v + R(-0.15f, 0.15f)), f.Face);
                        }
                        if (Chance(0.7)) b.Item(f.P(u + (Chance(0.5) ? LabIslandLoot : -LabIslandLoot), WallGap + length * (m_Rng.Next(modules) + 0.5f) + R(-0.3f, 0.3f), LabIslandTop));
                    }
                    return (rows - 1) * LabRowStep + FootprintOf(PropKind.LabIsland).height + 2f * (LabIslandStool + 0.2f - FootprintOf(PropKind.LabIsland).height / 2f) + 0.05f;
                }
                // a hospital's offices (Practice): the doctor's desk with a chair for the patient, the on-call room's bed
                case (RoomType.Office, >= Option.Signature) when Clinic && m_Practice == Practice.Consulting:
                    b.Add(PropKind.DoctorDesk, f.P(0, BackOf(PropKind.DoctorDesk)), f.Face);
                    b.Add(PropKind.Chair, f.P(-0.3f, 1.1f), f.Back);
                    b.Item(f.P(0.35f, BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                    if (option != Option.Signature) return 1.45f;
                    b.Add(PropKind.GuestChair, f.P(1.1f, BackOf(PropKind.GuestChair)), f.Face);
                    return 2.55f;
                case (RoomType.Office, >= Option.Signature) when Clinic && m_Practice == Practice.Records:
                    // the records office: the computer on wheels by a row of files (no clerk's desk with a PC)
                    // (two cabinets: the cap of drawers a room; the smaller options are the computer alone, then the files alone)
                    if (option == Option.Signature + 1) return Single(PropKind.MedWorkstation, 0.85f);
                    if (option != Option.Signature) { Row(f, b, PropKind.FilingCabinet, 2, 0.5f); b.Item(f.P(R(-0.2f, 0.2f), BackOf(PropKind.FilingCabinet), 1.305f)); return 1.05f; }
                    b.Add(PropKind.MedWorkstation, f.P(-0.6f, BackOf(PropKind.MedWorkstation)), f.Face);
                    foreach (float u in new[] { 0.2f, 0.7f }) b.Add(PropKind.FilingCabinet, f.P(u, BackOf(PropKind.FilingCabinet)), f.Face);
                    b.Item(f.P(0.45f, BackOf(PropKind.FilingCabinet), 1.305f));
                    return 2.0f;
                case (RoomType.Office, >= Option.Signature) when Clinic && m_Practice == Practice.OnCall:
                    b.Add(PropKind.Daybed, f.P(option == Option.Signature ? -0.3f : 0f, BackOf(PropKind.Daybed)), f.Face);
                    if (option != Option.Signature) return 2.05f;
                    b.Add(PropKind.NightTable, f.P(1.0f, BackOf(PropKind.NightTable)), f.Face);
                    b.Item(f.P(1.0f, BackOf(PropKind.NightTable), 0.405f));
                    return 2.6f;
                case (RoomType.Lab, Option.Biggest):
                    b.Add(PropKind.LabBench, f.P(0, BackOf(PropKind.LabBench)), f.Face);
                    b.Item(f.P(R(-0.6f, 0.6f), BackOf(PropKind.LabBench) + 0.1f, 0.91f));
                    return 1.85f;
                case (RoomType.Lab, Option.Smaller): return Single(PropKind.PartsCabinet, 0.95f);
                case (RoomType.Lab, Option.Smallest): return Single(PropKind.RobotArm, 0.7f);
                case (RoomType.NapRoom, Option.Biggest): return Single(PropKind.SleepPod, FootprintOf(PropKind.SleepPod).width + 0.05f); // (head to the wall: the pod opens at its foot, rest_rooms.py)
                case (RoomType.NapRoom, Option.Smaller): return Out(PropKind.BeanBag, 0.6f, 0.95f);
                case (RoomType.Studio, Option.Biggest):
                    b.Add(PropKind.AcousticPanel, f.P(-0.62f, BackOf(PropKind.AcousticPanel)), f.Face, solid: false);
                    b.Add(PropKind.AcousticPanel, f.P(0.62f, BackOf(PropKind.AcousticPanel)), f.Face, solid: false);
                    b.Add(PropKind.MicStand, f.P(0, 0.9f), f.Face);
                    return 2.45f;
                case (RoomType.Studio, Option.Smaller): return Single(PropKind.MixingDesk, 1.65f);
                case (RoomType.Studio, Option.Smallest): { b.Add(PropKind.AcousticPanel, f.P(0, BackOf(PropKind.AcousticPanel)), f.Face, solid: false); return 1.25f; }
                case (RoomType.LockerRoom, Option.Biggest): return Row(f, b, PropKind.Lockers, 2, 1.05f);
                case (RoomType.LockerRoom, Option.Smaller): return Single(PropKind.Lockers, 1.05f);
                case (RoomType.LockerRoom, Option.Smallest): return Out(PropKind.Bench, 0.3f, 1.65f);
                case (RoomType.Lobby, Option.Seats): return Row(f, b, PropKind.WaitingSeats, 2, 2.5f);
                // a dental practice's front desk out from a wall, the staff's chair between it and the wall; its fish tank
                case (RoomType.Lobby, Option.DentalDesk):
                {
                    var d = FootprintOf(PropKind.DentalReception);
                    b.Add(PropKind.DentalReception, f.P(0, WallGap + 1.0f - d.yMin), f.Face);
                    b.Add(PropKind.Chair, f.P(R(-0.3f, 0.3f), WallGap + 0.45f), f.Face);
                    b.Item(f.P(R(-0.5f, 0.5f), WallGap + 1.0f - d.yMin + d.yMax - 0.12f, DentalReceptionLedge));
                    return d.width + 0.1f;
                }
                case (RoomType.Lobby, Option.FishTank):
                {
                    var a = FootprintOf(PropKind.Aquarium);
                    b.Add(PropKind.Aquarium, f.P(0, BackOf(PropKind.Aquarium)), f.Face);
                    if (m_Rng.NextDouble() < 0.5) b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.Aquarium), AquariumTop)); // (on its flat hood)
                    return a.width + 0.1f;
                }
                // an optician's front desk out from a wall, the staff's chair between it and the wall; the wall of frames
                case (RoomType.Lobby, Option.OpticalDesk):
                {
                    var d = FootprintOf(PropKind.OpticalReception);
                    float n = WallGap + 1.0f - d.yMin;
                    b.Add(PropKind.OpticalReception, f.P(0, n), f.Face);
                    b.Add(PropKind.Chair, f.P(R(-0.3f, 0.3f), WallGap + 0.45f), f.Face);
                    b.Item(f.P(OpticalDeskLoot.x, n + OpticalDeskLoot.y, OpticalDeskTop));
                    return d.width + 0.1f;
                }
                case (RoomType.Lobby, Option.FrameWall):
                case (RoomType.Lobby, Option.FrameWall + 1):
                {
                    var w = FootprintOf(PropKind.FrameDisplayWall);
                    int units = option == Option.FrameWall ? 2 : 1;
                    for (int i = 0; i < units; i++)
                    {
                        float u = (i - (units - 1) / 2f) * w.width;
                        b.Add(PropKind.FrameDisplayWall, f.P(u, BackOf(PropKind.FrameDisplayWall)), f.Face);
                    }
                    if (Chance(0.5)) b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.FrameDisplayWall) + FrameWallLoot, FrameWallTop)); // (on its base cabinet)
                    return units * w.width + 0.1f;
                }
                case (RoomType.Lobby, Option.Seats + 1): return Single(PropKind.WaitingSeats, 2.5f);
                case (RoomType.Lobby, Option.Mailboxes): { b.Add(PropKind.Mailboxes, f.P(0, BackOf(PropKind.Mailboxes)), f.Face, solid: false); return 1.25f; } // on the wall
                // the intensive care's beds one bay at a time (as many as the walls take: a row of them needed one long clear wall,
                // and the door and the windows broke most): the single room's bed with its kit; an open bay's bed in its curtain,
                // with a ventilator or a dialysis machine; a glass cubicle — the bed between two partitions out from the wall
                case (RoomType.IntensiveCare, Option.IcuBay): IcuBedKit(f, b, 0f, BackOf(PropKind.IcuBed) + IcuBedOut, true); return IcuBayWidth;
                case (RoomType.IntensiveCare, Option.IcuBayVent or Option.IcuBayPlain):
                {
                    float n = BackOf(PropKind.IcuBed) + IcuBedOut;
                    IcuBedKit(f, b, 0f, n, option == Option.IcuBayVent);
                    b.Add(PropKind.BedCurtain, f.P(-0.05f, n + 0.05f), f.Face, solid: false);
                    return IcuBayWidth + IcuBayGap;
                }
                case (RoomType.IntensiveCare, Option.IcuCubicle):
                {
                    float half = FootprintOf(PropKind.GlassPartition).width / 2f;
                    foreach (float side in new[] { -1f, 1f })
                        b.Add(PropKind.GlassPartition, f.P(side * IcuCubicleWidth / 2f, WallGap + half), f.Face + 90f);
                    IcuBedKit(f, b, 0f, BackOf(PropKind.IcuBed) + IcuBedOut, true);
                    return IcuCubicleWidth + FootprintOf(PropKind.GlassPartition).height + 0.05f;
                }
                case (RoomType.IntensiveCare, Option.IcuCounter):
                    // (loot on the top beside the sink: hospital_icu_fit.py, its left half seen from the room)
                    Single(PropKind.IcuWallCounter, 0f);
                    b.Item(f.P(R(0.15f, 1.0f), BackOf(PropKind.IcuWallCounter) + 0.05f, IcuCounterTop));
                    return FootprintOf(PropKind.IcuWallCounter).width + 0.05f;
                // the nurse's computer on wheels parked at the wall, something on its worksurface (an office-like desk read as a
                // generic room — user, 2026-12-10; the bays' nurse station keeps the advanced PCs)
                case (RoomType.IntensiveCare, Option.IcuDesk):
                {
                    b.Add(PropKind.ChartingCart, f.P(0, BackOf(PropKind.ChartingCart)), f.Face);
                    if (Chance(0.7)) b.Item(f.P(R(-0.15f, 0.15f), BackOf(PropKind.ChartingCart) + 0.02f, ChartingCartTop));
                    return FootprintOf(PropKind.ChartingCart).width + 0.1f;
                }
                case (RoomType.IntensiveCare, Option.IcuCupboards): return Single(PropKind.LouvredCupboard, FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
                // the pharmacy: the dispensing machine whose cabinet opens with a code (SafeCodes), against a wall
                case (RoomType.Pharmacy, Option.Dispenser): return Single(PropKind.DrugDispenser, FootprintOf(PropKind.DrugDispenser).width + 0.05f);
                // its back wall: shelving units side by side, the counter before them facing the room (its drawers to the
                // staff's aisle, a stool there), something to take on its top
                case (RoomType.Pharmacy, >= Option.PharmacyBack) when option < Option.PharmacyBack + 3:
                {
                    int units = 3 - (option - Option.PharmacyBack);
                    var shelf = m_PharmacyWood ? PropKind.PharmacyShelfWood : PropKind.PharmacyShelf;
                    var counter = m_PharmacyWood ? PropKind.PharmacyCounterBow : PropKind.PharmacyCounter;
                    float sw = FootprintOf(shelf).width, depth = FootprintOf(shelf).height;
                    for (int i = 0; i < units; i++) b.Add(shelf, f.P((i - (units - 1) / 2f) * sw, BackOf(shelf)), f.Face);
                    if (m_PharmacyWood && Chance(0.5)) b.Item(f.P((m_Rng.Next(units) - (units - 1) / 2f) * sw + R(-0.4f, 0.4f), BackOf(shelf) + WoodShelfLedge, WoodShelfTop));
                    float v = WallGap + depth + CounterAisle - FootprintOf(counter).yMin;
                    b.Add(counter, f.P(0, v), f.Face);
                    if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(R(-0.6f, 0.6f), WallGap + depth + CounterAisle / 2f), f.Face);
                    b.Item(f.P(R(-0.65f, 0.65f), v, PharmacyCounterTop));
                    return Mathf.Max(units * sw, FootprintOf(counter).width) + 0.05f;
                }
                // the stock room's rows: two steel units back to back, each facing its aisle, rows side by side along the wall
                case (RoomType.Pharmacy, >= Option.StockRows) when option < Option.StockRows + StockRowShapes.Length:
                {
                    var (rows, units) = StockRowShapes[option - Option.StockRows];
                    var k = PropKind.PharmacySteelShelf;
                    float w = FootprintOf(k).width, d = FootprintOf(k).height, half = (rows - 1) / 2f;
                    for (int r = 0; r < rows; r++)
                    {
                        float u = (r - half) * StockRowStep;
                        for (int m = 0; m < units; m++)
                        {
                            float v = WallGap + w * (m + 0.5f);
                            b.Add(k, f.P(u - d / 2f, v), f.AgainstU);
                            b.Add(k, f.P(u + d / 2f, v), f.AlongU);
                        }
                    }
                    return (rows - 1) * StockRowStep + 2f * d + 0.05f;
                }
                // an archive's ranges out from a wall: a double-sided chart range of units in a row, or steel box shelving two
                // units back to back, each facing its aisle (ArchiveLayoutOf)
                case (RoomType.Archive, >= Option.ArchiveRows) when option < Option.ArchiveRows + ArchiveRowShapes.Length:
                {
                    var (rows, units) = ArchiveRowShapes[option - Option.ArchiveRows];
                    bool charts = m_Archive == ArchiveLayout.Charts;
                    var k = charts ? PropKind.ChartShelfDouble : PropKind.ArchiveShelf;
                    float w = FootprintOf(k).width, d = FootprintOf(k).height, half = (rows - 1) / 2f, step = charts ? ChartRowStep : BoxRowStep;
                    for (int r = 0; r < rows; r++)
                    {
                        float u = (r - half) * step;
                        for (int m = 0; m < units; m++)
                        {
                            float v = WallGap + w * (m + 0.5f);
                            if (charts) b.Add(k, f.P(u, v), f.AgainstU); // (its closed end panel, the model's +x, to the room: +n)
                            else
                            {
                                b.Add(k, f.P(u - d / 2f, v), f.AgainstU);
                                b.Add(k, f.P(u + d / 2f, v), f.AlongU);
                            }
                        }
                    }
                    if (Chance(0.7))
                    {
                        float u = (m_Rng.Next(rows) - half) * step, v = WallGap + w * (m_Rng.Next(units) + 0.5f);
                        if (charts) b.Item(f.P(u, v + R(-0.25f, 0.25f), ChartShelfTop));
                        else if (Chance(0.5)) b.Item(f.P(u + d / 2f, v - R(ArchiveShelfLoot.x, ArchiveShelfLoot.y), ArchiveShelfTop)); // (facing along u: its x is −n)
                        else b.Item(f.P(u - d / 2f, v + R(ArchiveShelfLoot.x, ArchiveShelfLoot.y), ArchiveShelfTop));
                    }
                    return (rows - 1) * step + (charts ? d : 2f * d) + 0.05f;
                }
                // the compact store's bank: carriages side by side along the wall, each running out from it on its rails with
                // its handwheel end to the room, one aisle open between two of them
                case (RoomType.Archive, >= Option.CompactBank) when option < Option.CompactBank + 4:
                {
                    int n = 6 - (option - Option.CompactBank), gap = 1 + m_Rng.Next(n - 1);
                    var k = PropKind.CompactShelving;
                    var fp = FootprintOf(k);
                    float depth = fp.height, total = n * depth + CompactAisle, v = WallGap + fp.width / 2f;
                    // (the model's long axis is its x, the handwheel at its −x in Unity: turned so that end points into the room)
                    float yaw = Vector3.Dot(Quaternion.Euler(0, f.AlongU, 0) * Vector3.left, f.N) > 0f ? f.AlongU : f.AgainstU;
                    float u = -total / 2f;
                    for (int i = 0; i < n; i++)
                    {
                        if (i == gap) u += CompactAisle;
                        b.Add(k, f.P(u + depth / 2f, v), yaw);
                        u += depth;
                    }
                    // something left on the floor of the open aisle
                    if (Chance(0.8)) b.Item(f.P(-total / 2f + gap * depth + CompactAisle / 2f + R(-0.15f, 0.15f), v + R(-0.5f, 0.5f)));
                    return total + 0.05f;
                }
                case (RoomType.Morgue, Option.Biggest): return Single(PropKind.MorgueCooler, FootprintOf(PropKind.MorgueCooler).width + 0.05f); // (three by three drawers)
                case (RoomType.Morgue, Option.Smaller): return Single(PropKind.MorgueCoolerSmall, FootprintOf(PropKind.MorgueCoolerSmall).width + 0.05f);
                case (RoomType.Morgue, Option.Smallest): return Single(PropKind.AutopsyTable, FootprintOf(PropKind.AutopsyTable).width + 0.6f); // (its head to the wall, the drain end out)
                case (RoomType.Morgue, Option.MorgueCounter): return Single(PropKind.MorgueCounter, FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                case (RoomType.Ward, Option.Biggest):
                case (RoomType.Ward, Option.Smaller):
                {
                    // patient beds head to the wall: the headwall unit over each, its curtain round it, a monitor and a night table beside
                    int beds = option == Option.Biggest ? 2 : 1;
                    float step = 1.78f, w = beds * step; // (two beds in a 4 m ward between walls 0.3 m thick)
                    for (int i = 0; i < beds; i++)
                    {
                        float u = (i - (beds - 1) / 2f) * step;
                        float n = BackOf(PropKind.HospitalBed) + 0.45f; // pulled out from the wall: the nurses reach the head, the headwall's call cord hangs free
                        b.Add(PropKind.HospitalBed, f.P(u, n), f.Face);
                        b.Add(PropKind.BedHeadwall, f.P(u, BackOf(PropKind.BedHeadwall)), f.Face, solid: false);
                        b.Add(PropKind.BedCurtain, f.P(u - 0.05f, n + 0.05f), f.Face, solid: false);
                        if (Chance(0.6)) b.Item(f.P(u + 0.2f, n + 0.4f, 0.66f));
                    }
                    b.Add(PropKind.NightTable, f.P(beds == 2 ? 0f : 0.82f, BackOf(PropKind.NightTable)), f.Face);
                    return w + (beds == 1 ? 0.5f : 0f);
                }
                case (RoomType.Bedroom, Option.Biggest):
                case (RoomType.Bedroom, Option.Smaller):
                {
                    // the double bed head to the wall, a night table each side (a small room: the bed alone)
                    b.Add(PropKind.DoubleBed, f.P(0, BackOf(PropKind.DoubleBed)), f.Face);
                    if (option == Option.Smaller) return 1.7f;
                    foreach (float s in new[] { -1.1f, 1.1f }) b.Add(PropKind.NightTable, f.P(s, BackOf(PropKind.NightTable)), f.Face);
                    if (Chance(0.5)) b.Item(f.P(Chance(0.5) ? -1.1f : 1.1f, BackOf(PropKind.NightTable), 0.56f));
                    return 2.75f;
                }
                case (RoomType.Living, Option.Biggest):
                case (RoomType.Living, Option.Smaller):
                    // the sofa against the wall (and its coffee table in front of it)
                    b.Add(PropKind.Sofa, f.P(0, BackOf(PropKind.Sofa)), f.Face);
                    if (option == Option.Biggest) b.Add(PropKind.CoffeeTable, f.P(0, BackOf(PropKind.Sofa) * 2f + 0.62f), f.Face);
                    return 2.3f;
                case (RoomType.Bathroom, Option.Bath): return Single(PropKind.Bathtub, 1.75f);
                case (RoomType.Bathroom, Option.ToiletBasin):
                    b.Add(PropKind.HomeToilet, f.P(-0.42f, BackOf(PropKind.HomeToilet)), f.Face);
                    b.Add(PropKind.BathVanity, f.P(0.36f, BackOf(PropKind.BathVanity)), f.Face);
                    return 1.35f;
                case (RoomType.FlatHall, Option.Biggest):
                    // the shoe cabinet under the coat hooks, a mirror's worth of wall beside
                    b.Add(PropKind.ShoeCabinet, f.P(-0.55f, BackOf(PropKind.ShoeCabinet)), f.Face);
                    b.Add(PropKind.HallHooks, f.P(0.55f, BackOf(PropKind.HallHooks)), f.Face, solid: false);
                    return 2.1f;
                case (RoomType.FlatHall, Option.Smaller): return Single(PropKind.ShoeCabinet, 0.95f); // a hallway of doors: the shoe cabinet alone
                // a dental clinic's surgery (DentalSurgery): two chairs either side of their partition (running out from the
                // wall between them), one chair, the chair lying along the wall with the stool at its head; the cabinet run
                // with the mobile cabinet beside it
                case (RoomType.Infirmary, Option.DentalPair) when Dental:
                {
                    float h = DentalPairStep / 2f;
                    DentalBay(b, f, -h, -1f);
                    DentalBay(b, f, h, 1f);
                    var p = FootprintOf(PropKind.DentalPartition);
                    b.Add(PropKind.DentalPartition, f.P(0, p.width / 2f + WallGap), f.Face + 90f);
                    return DentalPairStep + FootprintOf(PropKind.DentalChair).width + 2f * FootprintOf(PropKind.XrayArm).width;
                }
                case (RoomType.Infirmary, Option.DentalChair) when Dental:
                {
                    float side = Chance(0.5) ? 1f : -1f, w = DentalBay(b, f, 0f, side);
                    for (int i = 0; i < b.Pieces.Count; i++) { var q = b.Pieces[i]; q.Pos -= f.U * (side * FootprintOf(PropKind.XrayArm).width / 2f); b.Pieces[i] = q; }
                    return w + 0.05f;
                }
                case (RoomType.Infirmary, Option.DentalBare) when Dental: return DentalBay(b, f, 0f, 0f) + 0.05f;
                case (RoomType.Infirmary, Option.DentalAlong) when Dental:
                {
                    float w = Along(PropKind.DentalChair);
                    b.Pieces[^1] = new Piece { Kind = PropKind.DentalChair, Pos = b.Pieces[^1].Pos + f.U * 0.3f, Yaw = b.Pieces[^1].Yaw, Solid = true };
                    b.Add(PropKind.OperatorStool, f.P(-w / 2f, 0.5f), f.Face);
                    return w + 0.6f;
                }
                case (RoomType.Infirmary, Option.DentalCounter) when Dental:
                {
                    var k = FootprintOf(PropKind.DentalCounter);
                    bool cart = Chance(0.6);
                    var c = FootprintOf(PropKind.DentalCart);
                    float wide = k.width + (cart ? c.width + 0.1f : 0f), at = -wide / 2f + k.width / 2f;
                    b.Add(PropKind.DentalCounter, f.P(at, BackOf(PropKind.DentalCounter)), f.Face);
                    b.Item(f.P(at + R(-0.07f, 0.07f), BackOf(PropKind.DentalCounter), DentalCounterTop)); // (between the sink and the sterilizer)
                    if (cart) b.Add(PropKind.DentalCart, f.P(wide / 2f - c.width / 2f, BackOf(PropKind.DentalCart)), f.Face);
                    return wide + 0.05f;
                }
                case (RoomType.Infirmary, >= Option.Signature) when Dental:
                    if (option != Option.Signature) return 0f;
                    return Along(PropKind.DentalChair);
                // an eye clinic's examination room (EyeRoom): the refraction unit back to the wall — first where the room runs
                // a lane's length before it —, the acuity chart alone, the instrument table, the trial lens cabinet
                case (RoomType.Infirmary, Option.EyeLane) when Eye:
                case (RoomType.Infirmary, Option.EyeUnit) when Eye:
                {
                    var c = FootprintOf(PropKind.EyeExamUnit);
                    float n = WallGap + EyeUnitBack - c.yMin;
                    float width = c.width + 0.6f;
                    if (option == Option.EyeLane)
                    {
                        // (from where the patient's eyes end up: Anchor shifts the group by half its width after this)
                        var eyes = f.P(width / 2f - EyeStoolSide * 0.3f + EyeChairX, n + EyeFromMiddle);
                        float lane = RunTo(room, eyes, f.N);
                        if (lane < EyeLaneMin || lane > 7f) return -1f; // (not here: the next spot along the wall)
                        // (nor where the far wall there is a window: the chart hangs on the wall, never over the glass)
                        var chart = eyes + f.N * (lane - BackOf(PropKind.VisionChart));
                        if (m_Windows != null && m_Windows[room.Floor].Overlaps(FootAt(PropKind.VisionChart, chart, f.Back))) return -1f;
                    }
                    EyeUnitAt(b, f, -EyeStoolSide * 0.3f, n); // (the group's middle between the unit and its stool)
                    return width;
                }
                case (RoomType.Infirmary, Option.EyeChart) when Eye:
                {
                    b.Add(PropKind.VisionChart, f.P(0, BackOf(PropKind.VisionChart)), f.Face, solid: false);
                    return FootprintOf(PropKind.VisionChart).width + 0.1f;
                }
                case (RoomType.Infirmary, Option.EyeTable) when Eye:
                {
                    var t = FootprintOf(PropKind.EyeInstrumentTable);
                    b.Add(PropKind.EyeInstrumentTable, f.P(0, BackOf(PropKind.EyeInstrumentTable)), f.Face);
                    if (Chance(0.5)) b.Item(f.P(EyeTableLoot.x, BackOf(PropKind.EyeInstrumentTable) + EyeTableLoot.y, EyeTableTop));
                    return t.width + 0.1f;
                }
                case (RoomType.Infirmary, Option.TrialLens) when Eye:
                {
                    b.Add(PropKind.TrialLensCabinet, f.P(0, BackOf(PropKind.TrialLensCabinet)), f.Face);
                    b.Item(f.P(TrialLensLoot.x, BackOf(PropKind.TrialLensCabinet) + TrialLensLoot.y, TrialLensTop));
                    return FootprintOf(PropKind.TrialLensCabinet).width + 0.1f;
                }
                case (RoomType.Infirmary, >= Option.Signature) when Eye:
                    if (option != Option.Signature) return 0f;
                    return Single(PropKind.EyeExamUnit, FootprintOf(PropKind.EyeExamUnit).width + 0.1f);
                case (RoomType.Infirmary, Option.Biggest): { float w = Along(PropKind.HospitalBed); b.Item(f.P(0, 0.5f, 0.66f)); return w; }
                case (RoomType.Infirmary, Option.Smaller): { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                case (RoomType.Infirmary, Option.Smallest): return Out(PropKind.PrivacyScreen, 0.3f, 1.65f);
                case (RoomType.Lounge, Option.StaffDesk):
                    b.Add(PropKind.Desk, f.P(0, 0.4f + WallGap), f.Face);
                    b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                    return 1.65f;
                // the signature pieces (Signature): compact, against a wall
                case (RoomType.Office, Option.Signature):
                case (RoomType.Office, Option.Signature + 1):
                case (RoomType.OpenSpace, Option.Signature + 1):
                    b.Add(PropKind.Desk, f.P(0, 0.4f + WallGap), f.Face);
                    b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                    b.Item(f.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f));
                    if (option != Option.Signature) return 1.65f;
                    b.Add(PropKind.FilePedestal, f.P(1.05f, BackOf(PropKind.FilePedestal)), f.Face);
                    return 2.55f;
                case (RoomType.OpenSpace, Option.Signature):
                    foreach (float u in new[] { -0.82f, 0.82f })
                    {
                        b.Add(PropKind.Desk, f.P(u, 0.4f + WallGap), f.Face);
                        b.Add(PropKind.Chair, f.P(u, 1.2f), f.Back);
                    }
                    b.Item(f.P(R(-1.2f, 1.2f), 0.5f, DeskTop + 0.005f));
                    return 3.3f;
                case (RoomType.OpenSpace, Option.Signature + 2):
                    Single(PropKind.StandingDesk, 1.45f);
                    b.Item(f.P(R(-0.4f, 0.4f), BackOf(PropKind.StandingDesk), 1.105f));
                    return 1.45f;
                case (RoomType.Server, Option.Signature):
                    for (int i = -1; i <= 1; i++) b.Add(PropKind.ServerRack, f.P(i * 0.72f, BackOf(PropKind.ServerRack)), f.Face);
                    return 2.2f;
                case (RoomType.Server, Option.Signature + 1): return Row(f, b, PropKind.ServerRack, 2, 0.72f);
                case (RoomType.Server, Option.Signature + 2): return Row(f, b, PropKind.NetworkCabinet, 2, 0.62f);
                case (RoomType.Meeting, Option.Signature):
                case (RoomType.Meeting, Option.Signature + 1):
                    // a small table against the wall, two chairs on the room side (or one)
                    b.Add(PropKind.RoundTable, f.P(0, 0.5f + WallGap), 0);
                    if (option == Option.Signature) { b.Add(PropKind.Chair, f.P(-0.35f, 1.3f), f.Back); b.Add(PropKind.Chair, f.P(0.35f, 1.3f), f.Back); }
                    else b.Add(PropKind.Chair, f.P(0, 1.3f), f.Back);
                    b.Item(f.P(0, 0.5f + WallGap, 0.76f));
                    return 1.25f;
                case (RoomType.Lab, Option.Signature):
                    b.Add(PropKind.WorkTable, f.P(0, BackOf(PropKind.WorkTable)), f.Face);
                    b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                    b.Item(f.P(R(-0.5f, 0.5f), BackOf(PropKind.WorkTable), DeskTop + 0.005f));
                    return 1.65f;
                case (RoomType.Lab, Option.Signature + 1): return Single(PropKind.WorkTable, 1.65f);
                case (RoomType.Office, Option.Signature + 2): b.Item(f.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f)); return Single(PropKind.Desk, 1.65f);
                case (RoomType.Infirmary, Option.Signature): return Along(PropKind.ExamTable);
                case (RoomType.GameRoom, Option.Biggest): return Row(f, b, PropKind.ArcadeMachine, 2, 0.8f);
                case (RoomType.GameRoom, Option.Smaller): return Single(PropKind.ArcadeMachine, 0.8f);
                case (RoomType.GameRoom, Option.Smallest): { b.Add(PropKind.DartBoard, f.P(0, BackOf(PropKind.DartBoard)), f.Face, solid: false); return 0.65f; }
            }
            return 0f;
        }

        /// <summary>How far a wall's middle is from the nearest doorway of its room (metres).</summary>
        float FromDoors(PlanRoom room, PlanWall w)
        {
            var mid = new Vector3((w.A.x + w.B.x) / 2f, 0f, (w.A.y + w.B.y) / 2f);
            float best = float.MaxValue;
            foreach (var d in m_L.Doorways)
            {
                if (d.Floor != room.Floor) continue;
                var across = d.Rotation * Vector3.forward * 0.6f + Vector3.up * 0.3f;
                if (m_L.Plan.RoomAt(d.Position + across) != room && m_L.Plan.RoomAt(d.Position - across) != room) continue;
                best = Mathf.Min(best, Vector2.Distance(new Vector2(mid.x, mid.z), new Vector2(d.Position.x, d.Position.z)));
            }
            return best;
        }

        /// <summary>
        /// The walls of a room with the normal into it, longest first (rails, curves and stubs left out). Each runs so that
        /// its normal is to the left of its direction — a wall seen from its other side comes reversed (B to A) — so a group
        /// laid out along it (<see cref="Frame"/>: u along, n out) has the models' own handedness on every wall. With the
        /// normal merely flipped, half the walls mirrored the groups: a desk's chair stood before its drawer pedestal.
        /// </summary>
        List<(PlanWall w, Vector3 n)> FacesOf(PlanRoom room)
        {
            var list = new List<(PlanWall w, Vector3 n)>();
            foreach (var w in m_P.Walls)
            {
                if (w.Floor != room.Floor || w.Railing || w.Shaped || w.Length < 0.9f) continue;
                if (w.RoomA != room.Id && w.RoomB != room.Id) continue;
                var (wall, n) = FaceInto(w, (x, z) => InRoom(room.Floor, room.Id, x, z));
                if (wall != null) list.Add((wall, n));
            }
            list.Sort((p, q) => q.w.Length.CompareTo(p.w.Length));
            return list;
        }

        /// <summary>
        /// A wall as seen from the side where <paramref name="inside"/> holds 0.3 m off its middle (pure): itself, or reversed,
        /// so that the normal into that side is to the left of its direction ((−d.z, d.x)); null if neither side is inside.
        /// </summary>
        public static (PlanWall wall, Vector3 n) FaceInto(PlanWall w, System.Func<float, float, bool> inside)
        {
            var d = w.Dir;
            var n = new Vector3(-d.y, 0, d.x);
            var mid = w.At(w.Length / 2f);
            if (inside(mid.x + n.x * 0.3f, mid.y + n.z * 0.3f)) return (w, n);
            if (!inside(mid.x - n.x * 0.3f, mid.y - n.z * 0.3f)) return (null, Vector3.zero);
            var back = new PlanWall
            {
                Floor = w.Floor, A = w.B, B = w.A, RoomA = w.RoomB, RoomB = w.RoomA, Exterior = w.Exterior, Shaped = w.Shaped,
                Railing = w.Railing, FullHeight = w.FullHeight,
            };
            return (back, -n);
        }

        void Islands(PlanRoom room, int count)
        {
            if (count <= 0) return;
            if (room.Type == RoomType.Lab && Clinic && m_LabRows) return; // (the lab's rows are its middle)
            if (room.Type == RoomType.Lab && Clinic && !m_BareIsland)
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
        int m_IslandModules = 1; // (Islands: bench modules end to end in a lab's free-standing row)

        /// <summary>Up to <paramref name="count"/> island groups, middle first; how many went in.</summary>
        int IslandsAt(PlanRoom room, int count)
        {
            if (count <= 0) return 0;
            var spots = new List<Vector3>();
            var b = room.Bounds;
            for (float x = b.xMin + 1.5f; x < b.xMax - 1.4f; x += 0.5f)
                for (float z = b.yMin + 1.5f; z < b.yMax - 1.4f; z += 0.5f)
                    if (InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, LevelLayout.FloorY(room.Floor), z));
            // closest to the centre first, a little shuffled
            var c = room.Center;
            var keys = new Dictionary<Vector3, float>();
            foreach (var s in spots) keys[s] = (s - c).sqrMagnitude + (float)m_Rng.NextDouble() * 6f;
            spots.Sort((p, q) => keys[p].CompareTo(keys[q]));
            int placed = 0;
            foreach (var s in spots)
            {
                if (placed >= count) break;
                bool turn = Chance(0.5);
                var f = new Frame(s, turn ? Vector3.forward : Vector3.right, turn ? Vector3.left : Vector3.forward);
                var batch = new Batch();
                Island(room, f, batch);
                // a small room keeps a narrower way round its table (the walk check at placement has the last word)
                float aisle = room.Area < 24f ? 0.8f : batch.Pieces.Exists(p => p.Kind == PropKind.LabIsland) ? LabIslandAisle
                    : m_IcuStation ? LabIslandAisle : Aisle; // (the station's stools stand out into its walk)
                if (batch.Pieces.Count > 0 && TryCommit(room, batch, 0.05f, aisle)) placed++;
            }
            return placed;
        }

        /// <summary>One island group of the room's type around frame origin.</summary>
        void Island(PlanRoom room, Frame f, Batch b)
        {
            double roll = m_Rng.NextDouble();
            switch (room.Type)
            {
                case RoomType.Living:
                    // the rug and the coffee table on it, a magazine or a cup
                    b.Add(PropKind.AreaRug, f.P(0, 0), f.Face, solid: false);
                    b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                    if (roll < 0.6) b.Item(f.P(R(-0.3f, 0.3f), 0, 0.45f));
                    break;
                case RoomType.ChargingStation:
                    // the generator in the middle; later islands: battery stacks back to back
                    if (!m_GeneratorPlaced) { b.Add(PropKind.Generator, f.P(0, 0), f.Face); break; }
                    b.Add(PropKind.BatteryStack, f.P(0, 0.31f), f.Face);
                    b.Add(PropKind.BatteryStack, f.P(0, -0.31f), f.Back);
                    break;
                case RoomType.OpenSpace:
                    if (roll < 0.62) DeskCluster(f, b);
                    else if (roll < 0.78)
                    {   // standing desks back to back, a planter at the end
                        b.Add(PropKind.StandingDesk, f.P(0, 0.38f), f.Face);
                        b.Add(PropKind.StandingDesk, f.P(0, -0.38f), f.Back);
                        b.Add(PropKind.PlanterDivider, f.P(1.12f, 0), f.Face + 90f);
                        b.Item(f.P(R(-0.4f, 0.4f), Chance(0.5) ? 0.4f : -0.4f, 1.105f));
                    }
                    else if (roll < 0.88)
                    {   // two quiet pods facing each other over a pedestal
                        b.Add(PropKind.SofaPod, f.P(0, 0.75f), f.Back);
                        b.Add(PropKind.SofaPod, f.P(0, -0.75f), f.Face);
                    }
                    else { b.Add(PropKind.RoundTable, f.P(0, 0), 0); Chairs(f, b, 3); }
                    break;
                case RoomType.Meeting:
                    if (room.Area > 26f && roll < 0.55)
                    {   // the board table: chairs down both sides and one at each end
                        b.Add(PropKind.ConferenceTable, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++)
                        {
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, 0.95f), f.Back);
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, -0.95f), f.Face);
                        }
                        b.Add(PropKind.MeetingChair, f.P(-2.15f, 0), f.Face + 90f);
                        b.Add(PropKind.MeetingChair, f.P(2.15f, 0), f.Face - 90f);
                        b.Item(f.P(R(-1.4f, 1.4f), R(-0.3f, 0.3f), 0.755f));
                    }
                    else if (room.Area > 20f && roll < 0.85)
                    {
                        b.Add(PropKind.MeetingTable, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++)
                        {
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, 1.0f), f.Back);
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, -1.0f), f.Face);
                        }
                        b.Item(f.P(R(-1.2f, 1.2f), R(-0.3f, 0.3f), 0.78f));
                    }
                    else { b.Add(PropKind.RoundTable, f.P(0, 0), 0); Chairs(f, b, 4); b.Item(f.P(0, 0, 0.76f)); }
                    break;
                case RoomType.Kitchen:
                    if (roll < 0.35)
                    {   // the island: worktop, cupboards to the back, three stools at its overhang
                        b.Add(PropKind.KitchenIsland, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.BarStool, f.P(i * 0.62f, 0.78f), f.Back);
                        b.Item(f.P(R(-0.7f, 0.7f), 0, 0.925f));
                    }
                    else if (roll < 0.55)
                    {   // a breakfast bar: the counter and its stools on the far side
                        b.Add(PropKind.BarCounter, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.BarStool, f.P(i * 0.62f, 0.62f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), 0, 1.06f));
                    }
                    else if (roll < 0.85)
                    {   // the dining table, chairs round it
                        b.Add(PropKind.DiningTable, f.P(0, 0), f.Face);
                        foreach (float u in new[] { -0.42f, 0.42f })
                        {
                            b.Add(PropKind.Chair, f.P(u, 0.78f), f.Back);
                            b.Add(PropKind.Chair, f.P(u, -0.78f), f.Face);
                        }
                        if (Chance(0.5)) b.Add(PropKind.Chair, f.P(1.12f, 0), f.Face - 90f);
                        b.Item(f.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), 0.755f));
                    }
                    else
                    {
                        b.Add(PropKind.RoundTable, f.P(0, 0), 0);
                        Chairs(f, b, 3 + m_Rng.Next(2)); // the kitchen table, chairs all round
                        b.Item(f.P(R(-0.2f, 0.2f), 0, 0.76f));
                    }
                    break;
                case RoomType.Gym:
                    if (roll < 0.3) { b.Add(PropKind.WeightBench, f.P(0, 0), f.Face); b.Item(f.P(0.6f, 0.4f)); }
                    else if (roll < 0.5) { b.Add(PropKind.Treadmill, f.P(-0.5f, 0), f.Face); b.Add(PropKind.Treadmill, f.P(0.5f, 0), f.Face); }
                    else if (roll < 0.72) { b.Add(PropKind.PowerCage, f.P(0, 0), f.Face); b.Item(f.P(0, 0)); }
                    else { b.Add(PropKind.RowingMachine, f.P(-0.42f, 0), f.Face); b.Add(PropKind.RowingMachine, f.P(0.42f, 0), f.Face); }
                    break;
                case RoomType.Library:
                    if (roll < 0.38)
                    {   // a reading table, chairs along both sides
                        b.Add(PropKind.ReadingTable, f.P(0, 0), f.Face);
                        foreach (float u in new[] { -0.5f, 0.5f })
                        {
                            b.Add(PropKind.Chair, f.P(u, 0.75f), f.Back);
                            b.Add(PropKind.Chair, f.P(u, -0.75f), f.Face);
                        }
                        b.Item(f.P(R(-0.7f, 0.7f), R(-0.2f, 0.2f), 0.77f));
                    }
                    else if (roll < 0.72)
                    {   // a double-sided stack of bookcases
                        foreach (float u in new[] { -0.5f, 0.5f })
                        {
                            b.Add(PropKind.TallBookcase, f.P(u, 0.18f), f.Face);
                            b.Add(PropKind.TallBookcase, f.P(u, -0.18f), f.Back);
                        }
                        // (no loot spot on the boards: grey books fill them, a real one stands among them now and then — PropFiller;
                        // the rolls stay, so the rest is furnished as before)
                        R(-0.8f, 0.8f);
                        Chance(0.5);
                        m_Rng.Next(3);
                    }
                    else
                    {   // study carrels back to back, a chair at each
                        b.Add(PropKind.StudyCarrel, f.P(0, 0.36f), f.Face);
                        b.Add(PropKind.StudyCarrel, f.P(0, -0.36f), f.Back);
                        b.Add(PropKind.Chair, f.P(0, 1.05f), f.Back);
                        b.Add(PropKind.Chair, f.P(0, -1.05f), f.Face);
                        b.Item(f.P(R(-0.3f, 0.3f), 0.45f, 0.765f));
                    }
                    break;
                case RoomType.CopyRoom:
                    if (roll < 0.5)
                    {
                        b.Add(PropKind.Desk, f.P(0, 0.4f), f.Face);
                        b.Add(PropKind.Desk, f.P(0, -0.4f), f.Back);
                        b.Add(PropKind.PaperStack, f.P(1.3f, 0), f.Face);
                        b.Item(f.P(R(-0.5f, 0.5f), 0.3f, 0.77f));
                    }
                    else
                    {   // the binding table, the mail cart beside it
                        b.Add(PropKind.WorkTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.MailCart, f.P(1.35f, 0), f.Face + 90f);
                        b.Item(f.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), DeskTop + 0.005f));
                    }
                    break;
                case RoomType.ControlRoom:
                    if (roll < 0.5)
                    {
                        b.Add(PropKind.ConsoleDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(-0.6f, 0.85f), f.Back);
                        b.Add(PropKind.OperatorChair, f.P(0.6f, 0.85f), f.Back);
                        b.Item(f.P(R(-0.7f, 0.7f), 0.3f, DeskTop + 0.005f)); // (its top is the desks' now, in front of the keyboards and short of the phone: control_desks.py)
                    }
                    else
                    {   // the supervisor's desk: screens at its back, two operators at its front
                        b.Add(PropKind.SupervisorDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(-0.45f, 0.85f), f.Back);
                        b.Add(PropKind.OperatorChair, f.P(0.45f, 0.85f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), 0.2f, 1.105f));
                    }
                    break;
                case RoomType.Lab when Clinic && !m_BareIsland && !m_NoLabIsland:
                {
                    // a free-standing row of lab bench modules (hospital_lab.py: open shelves over a double-sided bench), end to
                    // end along u, a stool at each module's knee space on both sides
                    float length = FootprintOf(PropKind.LabIsland).width, half = (m_IslandModules - 1) / 2f;
                    for (int m = 0; m < m_IslandModules; m++)
                    {
                        float u = (m - half) * length;
                        b.Add(PropKind.LabIsland, f.P(u, 0), f.Face);
                        if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u + R(-0.15f, 0.15f), LabIslandStool), f.Back);
                        if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u + R(-0.15f, 0.15f), -LabIslandStool), f.Face);
                    }
                    b.Item(f.P((m_Rng.Next(m_IslandModules) - half) * length + R(-0.3f, 0.3f), Chance(0.5) ? LabIslandLoot : -LabIslandLoot, LabIslandTop)); // (the clear strips beside its duct, between its racks)
                    break;
                }
                case RoomType.Lab when Clinic:
                    if (m_BareIsland) { b.Add(PropKind.ClinicBench, f.P(0, 0), f.Face); break; }
                    if (roll < 0.65)
                    {   // the lab's island: two benches back to back, a stool at each
                        b.Add(PropKind.ClinicBench, f.P(0, 0.4f), f.Face);
                        b.Add(PropKind.ClinicBench, f.P(0, -0.4f), f.Back);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 1.1f), f.Back);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), -1.1f), f.Face);
                        b.Item(f.P(R(-0.35f, 0.35f), Chance(0.5) ? 0.62f : -0.62f, 0.91f));
                    }
                    else
                    {   // a bench alone, the trolley of samples at its end
                        b.Add(PropKind.ClinicBench, f.P(0, 0), f.Face);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 0.75f), f.Back);
                        b.Add(PropKind.MedicationCart, f.P(1.5f, 0), f.Face - 90f);
                        b.Item(f.P(R(-0.35f, 0.35f), 0.2f, 0.91f));
                    }
                    break;
                case RoomType.Lab:
                    if (roll < 0.45)
                    {   // two benches back to back
                        b.Add(PropKind.LabBench, f.P(0, 0.4f), f.Face);
                        b.Add(PropKind.LabBench, f.P(0, -0.4f), f.Back);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), 1.2f), f.Back);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), -1.2f), f.Face);
                        b.Item(f.P(R(-0.6f, 0.6f), Chance(0.5) ? 0.5f : -0.5f, 0.91f));
                    }
                    else if (roll < 0.62) { b.Add(PropKind.RobotArm, f.P(0, 0), f.Face + m_Rng.Next(4) * 90f); b.Item(f.P(0.7f, 0.4f)); }
                    else
                    {   // the robot on its table, a stool each side and the scope cart
                        b.Add(PropKind.RobotTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(-0.5f, 0.85f), f.Back);
                        b.Add(PropKind.ScopeCart, f.P(1.3f, 0), f.Face - 90f);
                        b.Item(f.P(0.35f, 0.1f, 0.905f));
                    }
                    break;
                case RoomType.NapRoom:
                    if (roll < 0.32) b.Add(PropKind.Hammock, f.P(0, 0), f.Face);
                    else if (roll < 0.6)
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.BeanBag, f.P(-1.0f, 0.2f), f.Face + 60f);
                        b.Add(PropKind.BeanBag, f.P(1.0f, 0.2f), f.Face - 60f);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    else if (roll < 0.8)
                    {   // a daybed screened off by its curtain, the night table at its head
                        b.Add(PropKind.Daybed, f.P(0, 0), f.Face);
                        b.Add(PropKind.CurtainDivider, f.P(0, -0.62f), f.Face);
                        b.Add(PropKind.NightTable, f.P(1.3f, -0.1f), f.Face);
                        b.Item(f.P(1.3f, -0.1f, 0.405f));
                    }
                    else { b.Add(PropKind.FloorCushions, f.P(0, 0), f.Face); b.Add(PropKind.FloorLamp, f.P(0.95f, -0.4f), f.Face); }
                    break;
                case RoomType.Studio:
                    if (roll < 0.4) { b.Add(PropKind.DrumKit, f.P(0, 0), f.Face); }
                    else if (roll < 0.7)
                    {   // two voices at their mics, facing each other
                        b.Add(PropKind.MicStand, f.P(0, 0.45f), f.Back);
                        b.Add(PropKind.MicStand, f.P(0, -0.45f), f.Face);
                        b.Add(PropKind.BarStool, f.P(0, 1.0f), f.Back);
                        b.Add(PropKind.BarStool, f.P(0, -1.0f), f.Face);
                    }
                    else
                    {   // the keyboard player: synth, stool, an amp beside
                        b.Add(PropKind.SynthStand, f.P(0, 0), f.Face);
                        b.Add(PropKind.BarStool, f.P(0, 0.75f), f.Back);
                        b.Add(PropKind.AmpCabinet, f.P(1.1f, 0), f.Face);
                    }
                    break;
                case RoomType.LockerRoom:
                    if (roll < 0.5) { b.Add(PropKind.Bench, f.P(0, 0), f.Face); if (Chance(0.5)) b.Item(f.P(R(-0.5f, 0.5f), 0, 0.46f)); }
                    else { b.Add(PropKind.BenchIsland, f.P(0, 0), f.Face); b.Item(f.P(R(-0.6f, 0.6f), Chance(0.5) ? 0.25f : -0.25f, 0.455f)); }
                    break;
                case RoomType.Infirmary when Dental:
                    // a dental chair free in the room (no wall took it), the dentist's stool at its head
                    b.Add(PropKind.DentalChair, f.P(0, 0), f.Face);
                    b.Add(PropKind.OperatorStool, f.P(R(-0.15f, 0.15f), FootprintOf(PropKind.DentalChair).yMin - 0.35f), f.Face);
                    break;
                case RoomType.Infirmary when Eye:
                    // the refraction unit free in the room (no wall took it), the doctor's stool at its side
                    EyeUnitAt(b, f, 0f, 0f);
                    break;
                case RoomType.Infirmary:
                    if (roll < 0.5)
                    {
                        b.Add(PropKind.HospitalBed, f.P(0, 0), f.Face);
                        b.Add(PropKind.PrivacyScreen, f.P(1.25f, 0), f.Face + 90f);
                        b.Add(PropKind.IvStand, f.P(-0.8f, -0.6f), f.Face);
                        b.Item(f.P(0, 0.6f, 0.66f));
                    }
                    else
                    {   // the examination couch, the drip by it
                        b.Add(PropKind.ExamTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.IvStand, f.P(0.65f, -0.55f), f.Face);
                        b.Item(f.P(0, 0.3f, 0.725f));
                    }
                    break;
                case RoomType.GameRoom:
                    int game = m_Rng.Next(5);
                    if (game == 0) { b.Add(PropKind.PoolTable, f.P(0, 0), f.Face); b.Item(f.P(R(-0.15f, 0.15f), -0.25f + R(-0.02f, 0.02f), 0.81f)); } // (clear cloth on the side the cue does not cross — it lies through the middle — and off the balls: game_room.py, 17 cm and more either way the model is mirrored)
                    else if (game == 1) { b.Add(PropKind.Foosball, f.P(0, 0), f.Face); b.Item(f.P(m_Rng.Next(2) == 0 ? -0.45f : 0.45f, 0, 0.77f)); } // (by a goal: the rods' men stand over the rest of the field)
                    else if (game == 2) { b.Add(PropKind.PingPongTable, f.P(0, 0), f.Face); b.Item(f.P(0.6f, 0, 0.78f)); }
                    else if (game == 3) { b.Add(PropKind.AirHockey, f.P(0, 0), f.Face); b.Item(f.P(R(-0.6f, 0.6f), 0, 0.85f)); }
                    else { b.Add(PropKind.PokerTable, f.P(0, 0), f.Face); Chairs(f, b, 4); b.Item(f.P(R(-0.3f, 0.3f), R(-0.3f, 0.3f), 0.785f)); }
                    break;
                case RoomType.Server: // a cold aisle between two rows of racks
                    if (roll < 0.75)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            b.Add(PropKind.ServerRack, f.P(i * 0.72f, 1.25f), f.Back);
                            b.Add(PropKind.ServerRack, f.P(i * 0.72f, -1.25f), f.Face);
                        }
                        b.Item(f.P(R(-0.8f, 0.8f), 0));
                    }
                    else
                    {   // the tape library back to back with the power: a block in the middle of the floor
                        b.Add(PropKind.TapeLibrary, f.P(-0.3f, 0.42f), f.Face);
                        b.Add(PropKind.UpsUnit, f.P(0.6f, -0.42f), f.Back + 90f);
                        b.Add(PropKind.NetworkCabinet, f.P(-0.55f, -0.33f), f.Back);
                    }
                    break;
                case RoomType.Workshop: // loose things on the floor between the bays and the benches
                    if (roll < 0.3) b.Add(PropKind.TireStack, f.P(0, 0), 0);
                    else if (roll < 0.55) { b.Add(PropKind.EngineStand, f.P(0, 0), f.Face); b.Item(f.P(-0.2f, 0, 1.14f)); }
                    else if (roll < 0.75) b.Add(PropKind.OilDrain, f.P(0, 0), 0);
                    else if (roll < 0.9) b.Add(PropKind.FloorJack, f.P(0, 0), f.Face);
                    else { b.Add(PropKind.TireStack, f.P(-0.45f, 0), 0); b.Add(PropKind.TireStack, f.P(0.45f, 0), 0); }
                    break;
                case RoomType.NurseStation: // the counter facing the corridor's way, the nurses' chairs behind, a cart beside
                    b.Add(PropKind.NurseStationDesk, f.P(0, 0), f.Face);
                    b.Add(PropKind.Chair, f.P(-0.7f, -0.95f), f.Face);
                    b.Add(PropKind.Chair, f.P(0.7f, -0.95f), f.Face);
                    b.Item(f.P(R(-1f, 1f), -0.1f, 0.765f)); // (on the work top, 0.76, on the nurses' side of the monitors: hospital_ward.py)
                    break;
                case RoomType.Operating: // the table under its lamps, the anaesthesia machine at the head, the instruments at the side
                    b.Add(PropKind.SurgicalTable, f.P(0, 0), f.AlongU);
                    b.Add(PropKind.AnesthesiaMachine, f.P(-2.0f, 0), f.AlongU); // (its drawers open towards the table: room for them before it)
                    b.Add(PropKind.InstrumentTable, f.P(0.3f, 1.5f), f.Back);
                    b.Add(PropKind.VitalsMonitor, f.P(-1.6f, 1.0f), f.Back);
                    break;
                case RoomType.Morgue:
                    if (m_BareIsland) { b.Add(PropKind.AutopsyTable, f.P(0, 0), f.AlongU); break; }
                    switch (m_Morgue)
                    {
                        case MorgueLayout.Suite: // the tables side by side, lengthwise, a walk between them; some under a sheet
                        {
                            float half = (m_MorgueTables - 1) / 2f;
                            for (int i = 0; i < m_MorgueTables; i++)
                                b.Add(i == 1 || (i == 0 && roll < 0.35) ? PropKind.AutopsyTableCovered : PropKind.AutopsyTable, f.P(0, (i - half) * MorgueTableStep), f.AlongU);
                            if (m_MorgueTables == 1) b.Add(PropKind.InstrumentTable, f.P(0.3f, 1.0f), f.Back); // (a row: the tables alone, the walks between them)
                            break;
                        }
                        case MorgueLayout.Cold: // a row of trolleys side by side: bagged, sheeted, empty
                        {
                            PropKind[] kinds = { PropKind.BodyTrolley, PropKind.BodyTrolleySheet, PropKind.BodyTrolleyEmpty };
                            int n = m_MorgueTables, first = (int)(roll * 3) % 3;
                            for (int i = 0; i < n; i++) b.Add(kinds[(first + i) % 3], f.P(0, (i - (n - 1) / 2f) * 0.95f), f.AlongU);
                            break;
                        }
                        default: // the steel table (bare, or a body under a sheet), the instrument table, a sheeted trolley in a big room
                            b.Add(roll < 0.5 ? PropKind.AutopsyTableCovered : PropKind.AutopsyTable, f.P(0, 0), f.AlongU);
                            b.Add(PropKind.InstrumentTable, f.P(0.3f, 1.0f), f.Back);
                            if (room.Area >= 36f && roll > 0.3) b.Add(PropKind.BodyTrolleySheet, f.P(0, -1.2f), f.AlongU);
                            break;
                    }
                    break;
                case RoomType.IntensiveCare when m_IcuStation:
                {
                    // the nurse station among the beds: two workstations back to back, a tall stool before each, the
                    // crash cart at one end (their screens look over the bays)
                    float d = FootprintOf(PropKind.AdvancedPc).height / 2f + 0.01f, seat = d + FootprintOf(PropKind.AdvancedPc).height / 2f + 0.8f;
                    b.Add(PropKind.AdvancedPc, f.P(0, -d), f.Back);
                    b.Add(PropKind.AdvancedPc, f.P(0, d), f.Face);
                    b.Add(PropKind.TallStool, f.P(R(-0.2f, 0.2f), -seat), f.Face + R(-30f, 30f));
                    b.Add(PropKind.TallStool, f.P(R(-0.2f, 0.2f), seat), f.Back + R(-30f, 30f));
                    if (!m_BareIsland && Chance(0.6)) // (the unit's red resuscitation cart parked at the station's end)
                        b.Add(PropKind.IcuCrashCart, f.P(FootprintOf(PropKind.AdvancedPc).xMax + FootprintOf(PropKind.IcuCrashCart).height / 2f + 0.15f, 0), f.AlongU);
                    if (Chance(0.6)) b.Item(f.P(AdvancedPcLoot.x, d + AdvancedPcLoot.y, AdvancedPcTop));
                    break;
                }
                case RoomType.IntensiveCare:
                {
                    // (no wall took the bed: it stands free, its pole and ventilator beside it — the headwall and the boom need a wall)
                    b.Add(PropKind.IcuBed, f.P(0, 0), f.Face);
                    float side = FootprintOf(PropKind.IcuBed).xMax + 0.08f;
                    b.Add(PropKind.InfusionPole, f.P(-side - FootprintOf(PropKind.InfusionPole).xMax, -0.35f), f.Face);
                    if (!m_BareIsland) b.Add(PropKind.Ventilator, f.P(side + FootprintOf(PropKind.Ventilator).xMax, -0.45f), f.AgainstU);
                    break;
                }
                case RoomType.Archive: // the sorting table with a kick stool by it (alone where the room is small)
                    b.Add(PropKind.SortingTable, f.P(0, 0), f.Face);
                    if (!m_BareIsland && Chance(0.6)) b.Add(PropKind.KickStool, f.P(R(-0.6f, 0.6f), -0.85f), f.Face);
                    b.Item(f.P(R(SortingLoot.x, SortingLoot.y), R(-0.15f, 0.15f), SortingTableTop));
                    break;
                case RoomType.Pharmacy:
                    switch (m_Pharmacy)
                    {
                        case PharmacyLayout.Dispensary: // (no wall took the shelving with the counter: the counter alone, a stool behind it)
                            b.Add(m_PharmacyWood ? PropKind.PharmacyCounterBow : PropKind.PharmacyCounter, f.P(0, 0), f.Face);
                            if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(R(-0.6f, 0.6f), -0.9f), f.Face); // (this counter only ever stands alone)
                            b.Item(f.P(R(-0.65f, 0.65f), 0, PharmacyCounterTop));
                            break;
                        case PharmacyLayout.Stock: // the work table piled with packs, a stool at it on the drawers' side and one opposite
                            b.Add(PropKind.PharmacyTable, f.P(0, 0), f.Face);
                            if (!m_BareIsland)
                            {
                                b.Add(PropKind.BarStool, f.P(R(-0.5f, 0.5f), -1.0f), f.Face);
                                if (Chance(0.6)) b.Add(PropKind.BarStool, f.P(R(-0.6f, 0.6f), 1.0f), f.Back);
                            }
                            b.Item(f.P(R(-0.4f, 0.4f), R(-0.2f, 0.2f), PharmacyTableTop));
                            break;
                        default: // the shelf islands side by side, lengthwise, an aisle between them
                        {
                            int n = m_BareIsland ? 1 : m_PharmacyRows;
                            for (int i = 0; i < n; i++) b.Add(PropKind.PharmacyGondola, f.P(0, (i - (n - 1) / 2f) * GondolaStep), f.Face);
                            b.Item(f.P(R(-0.6f, 0.6f), (m_Rng.Next(n) - (n - 1) / 2f) * GondolaStep, GondolaTop));
                            break;
                        }
                    }
                    break;
                case RoomType.Imaging: // a CT scanner where it fits, else the X-ray room's table and tube stand
                    if (room.Area >= 30f && roll < 0.6) b.Add(PropKind.CtScanner, f.P(0, 0), f.AlongU);
                    else b.Add(PropKind.XrayMachine, f.P(0, 0), f.AlongU);
                    break;
                case RoomType.PaintBooth: // the car being painted, lengthwise in the booth
                    b.Add(PropKind.CarParked, f.P(0, 0), f.AlongU);
                    break;
                case RoomType.Storage: // a wrapped pallet and a stack of boxes by the pile
                    b.Add(PropKind.Pallet, f.P(0, 0), m_Rng.Next(2) * 90f);
                    b.Add(PropKind.Boxes, f.P(0.2f, 1.2f), f.Face);
                    break;
                case RoomType.Lounge:
                    if (roll < 0.22) { b.Add(PropKind.PingPongTable, f.P(0, 0), f.Face); b.Item(f.P(0.6f, 0, 0.78f)); }
                    else if (roll < 0.72)
                    {   // the living corner on a rug: coffee table, sofa, armchairs at its ends
                        b.Add(PropKind.AreaRug, f.P(0, -0.3f), f.Face, solid: false);
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Sofa, f.P(0, -1.15f), f.Face);
                        b.Add(PropKind.Armchair, f.P(-1.35f, 0.2f), f.Face + 90f);
                        if (Chance(0.6)) b.Add(PropKind.Armchair, f.P(1.35f, 0.2f), f.Face - 90f);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    else
                    {   // the big sectional round a coffee table
                        b.Add(PropKind.SectionalSofa, f.P(0, -0.55f), f.Face);
                        b.Add(PropKind.AreaRug, f.P(0, 0.6f), f.Face, solid: false);
                        b.Add(PropKind.CoffeeTable, f.P(0, 0.85f), f.Face);
                        b.Item(f.P(0, 0.85f, 0.42f));
                    }
                    break;
                case RoomType.Lobby when Dental:
                    // a dental practice's waiting room: the children's corner, the oral-care stand, rows of seats back to back
                    if (roll < 0.3) b.Add(PropKind.KidsCorner, f.P(0, 0), f.Face);
                    else if (roll < 0.45) { b.Add(PropKind.OralCareDisplay, f.P(0, 0), f.Face); b.Add(PropKind.Plant, f.P(0.75f, 0), f.Face); }
                    else
                    {
                        b.Add(PropKind.WaitingSeats, f.P(0, 0.35f), f.Face);
                        b.Add(PropKind.WaitingSeats, f.P(0, -0.35f), f.Back);
                    }
                    break;
                case RoomType.Lobby when Eye:
                    // an optician's shop floor: the fitting table with its two chairs, a frame tower, rows of seats back to back
                    if (roll < 0.35) { b.Add(PropKind.FittingTable, f.P(0, 0), f.Face); if (Chance(0.4)) b.Item(f.P(FittingLoot.x, FittingLoot.y, FittingTableTop)); }
                    else if (roll < 0.6) { b.Add(PropKind.FrameDisplayTower, f.P(0, 0), f.Face + R(-30f, 30f)); b.Add(PropKind.Plant, f.P(0.8f, 0), f.Face); }
                    else
                    {
                        b.Add(PropKind.WaitingSeats, f.P(0, 0.35f), f.Face);
                        b.Add(PropKind.WaitingSeats, f.P(0, -0.35f), f.Back);
                    }
                    break;
                case RoomType.Lobby when m_L.PlanKind == HouseKind.Hospital:
                    // the admissions desk, rows of waiting seats back to back
                    if (roll < 0.45)
                    {
                        b.Add(PropKind.ReceptionDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
                    }
                    else
                    {
                        b.Add(PropKind.WaitingSeats, f.P(0, 0.35f), f.Face); // (each looks away from the other: they stood face to face, seat into seat)
                        b.Add(PropKind.WaitingSeats, f.P(0, -0.35f), f.Back);
                    }
                    break;
                case RoomType.Lobby when m_L.PlanKind == HouseKind.Garage:
                    // the shop's front desk: the service counter, a row of waiting chairs facing it, a stack of tyres on show
                    if (roll < 0.45)
                    {
                        b.Add(PropKind.ReceptionDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
                    }
                    else if (roll < 0.8)
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.GuestChair, f.P(i * 0.65f, 0), f.Face);
                    else { b.Add(PropKind.TireStack, f.P(-0.45f, 0), 0f); b.Add(PropKind.TireStack, f.P(0.45f, 0), 0f); }
                    break;
                case RoomType.Lobby:
                    if (roll < 0.32)
                    {   // the reception, the queue lines in front of it
                        b.Add(PropKind.ReceptionDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(0, -0.85f), f.Face);
                        b.Add(PropKind.QueueBarrier, f.P(-0.85f, 1.55f), f.Face);
                        b.Add(PropKind.QueueBarrier, f.P(0.85f, 1.55f), f.Face);
                        b.Item(f.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
                    }
                    else if (roll < 0.55) b.Add(PropKind.RoundBenchPlanter, f.P(0, 0), 0f);
                    else if (roll < 0.7)
                    {   // the security line: turnstiles side by side, a kiosk at the end
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.SecurityTurnstile, f.P(i * 1.22f, 0), f.Face);
                        b.Add(PropKind.InfoKiosk, f.P(2.2f, 0), f.Face);
                    }
                    else
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(-1.1f, 0), f.Face + 90f);
                        b.Add(PropKind.Armchair, f.P(1.1f, 0), f.Face - 90f);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
                case RoomType.Office when Clinic:
                    if (m_Practice == Practice.Consulting)
                    {   // the examination couch behind its screen
                        b.Add(PropKind.ExamTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.PrivacyScreen, f.P(0.75f, 0), f.Face + 90f);
                        b.Item(f.P(0, 0.3f, 0.725f));
                    }
                    else if (m_Practice == Practice.Records)
                    {   // the sorting table in the middle: files are laid out on it, a chair at either side
                        b.Add(PropKind.ReadingTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), 0.75f), f.Back);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), -0.75f), f.Face);
                        b.Item(f.P(R(-0.6f, 0.6f), R(-0.15f, 0.15f), 0.765f));
                    }
                    else
                    {   // the on-call room: two armchairs at a low table
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(0, 0.85f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
                case RoomType.Office:
                    if (roll < 0.5)
                    {   // the boss's desk in the middle: the chair behind it (at its drawers: the model's front), two guests in front
                        b.Add(PropKind.ExecutiveDesk, f.P(0, 0), f.Back);
                        b.Add(PropKind.Chair, f.P(0, -0.8f), f.Face);
                        b.Add(PropKind.GuestChair, f.P(-0.45f, 0.85f), f.Back);
                        b.Add(PropKind.GuestChair, f.P(0.45f, 0.85f), f.Back);
                        b.Item(f.P(R(-0.5f, 0.5f), 0.1f, 0.765f));
                    }
                    else
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(0, 0.85f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
                case RoomType.Hall:
                    if (roll < 0.4) b.Add(PropKind.Sculpture, f.P(0, 0), f.Face);
                    else if (roll < 0.7) b.Add(PropKind.RoundBenchPlanter, f.P(0, 0), 0f);
                    else
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(0, 0.85f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
            }
        }

        /// <summary>The metal shelving's decks within reach (Tools/Blender/rooms2_tech.py).</summary>
        static readonly float[] StorageDecks = { 0.61f, 1.09f, 1.57f };

        /// <summary>Back-to-back cluster of four desks with privacy screens, a planter closing one end sometimes; loot on some of them.</summary>
        void DeskCluster(Frame f, Batch b)
        {
            foreach (float u in new[] { -0.8f, 0.8f })
            {
                b.Add(PropKind.Desk, f.P(u, 0.4f), f.Face);
                b.Add(PropKind.Chair, f.P(u + R(-0.1f, 0.1f), 1.15f), f.Back + R(-12f, 12f));
                b.Add(PropKind.Desk, f.P(u, -0.4f), f.Back);
                b.Add(PropKind.Chair, f.P(u + R(-0.1f, 0.1f), -1.15f), f.Face + R(-12f, 12f));
                b.Add(PropKind.Partition, f.P(u, 0f), f.Face, solid: false);
                if (Chance(0.6)) b.Item(f.P(u + (Chance(0.5) ? -0.5f : 0.5f), Chance(0.5) ? 0.2f : -0.2f, DeskTop + 0.005f));
                if (Chance(0.35)) b.Add(PropKind.DeskLamp, f.P(u + 0.55f, 0.55f, DeskTop), f.Back, solid: false);
            }
            if (Chance(0.5)) b.Add(PropKind.PlanterDivider, f.P(Chance(0.5) ? 1.82f : -1.82f, 0), f.Face + 90f);
        }

        /// <summary>
        /// A kitchen whose middle had no room for the table with chairs all round (its middle stays free for the robots'
        /// patrol stop): a round table with a chair on each of two sides and a narrower walkway, or else the table against a
        /// wall with chairs on its three open sides.
        /// </summary>
        void SmallTable(PlanRoom room)
        {
            if (FreeTable(room)) return;
            float y = LevelLayout.FloorY(room.Floor);
            foreach (var (w, n) in FacesOf(room))
            {
                var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                for (float t = 1.4f; t < w.Length - 1.4f; t += 0.25f)
                {
                    var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                    var f = new Frame(face, u, n);
                    var batch = new Batch();
                    var table = f.P(0, 0.5f + WallGap);
                    batch.Add(PropKind.RoundTable, table, 0);
                    foreach (var d in new[] { f.U, -f.U, f.N }) batch.Add(PropKind.Chair, table + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                    batch.Item(table + Vector3.up * 0.76f);
                    if (TryCommit(room, batch, 0.05f, front: n)) return;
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
                    if (InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            // the chairs across the room: the robots' stop is along its long side (LevelGenerator.PatrolCentre)
            bool wide = b.width >= b.height;
            // two chairs, else one (a doorway's free floor on one side)
            foreach (int chairs in new[] { 2, 1 })
                foreach (var s in spots)
                    foreach (float side in chairs == 2 ? new[] { 1f } : new[] { 1f, -1f })
                    {
                        var f = new Frame(s, wide ? Vector3.forward : Vector3.right, wide ? Vector3.right : Vector3.forward);
                        var batch = new Batch();
                        batch.Add(PropKind.RoundTable, f.P(0, 0), 0);
                        foreach (var d in chairs == 2 ? new[] { f.U, -f.U } : new[] { f.U * side })
                            batch.Add(PropKind.Chair, f.O + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                        batch.Item(f.P(0, 0, 0.76f));
                        // a walkway round it, clear of other furniture (it may cross a doorway's or the patrol stop's free
                        // floor: those are walkways too)
                        var all = FootAt(PropKind.RoundTable, f.O, 0);
                        foreach (var p in batch.Pieces) all = Union(all, FootAt(p.Kind, p.Pos, p.Yaw));
                        if (m_Taken[room.Floor].Overlaps(Grow(all, 0.7f)) || !OnFloor(room.Floor, room.Id, all, 0.5f)) continue;
                        if (TryCommit(room, batch, 0.05f)) return true;
                    }
            return false;
        }

        void Chairs(Frame f, Batch b, int n)
        {
            // around a round table: on its four sides, facing it
            var sides = new[] { -f.N, f.U, f.N, -f.U };
            for (int i = 0; i < Mathf.Min(n, 4); i++)
            {
                var d = sides[i];
                b.Add(PropKind.Chair, f.O + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
            }
        }
    }
}
