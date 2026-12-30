using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A themed room's own piece first, compact enough for a small room (a bed lengthwise along the wall, one pod, the
    /// video wall without its console…), so the room always reads as what it is: the anchors by <see cref="AnchorOption"/>,
    /// the charging room's docks and generator, the workshop's bays, the station's counter.
    /// </summary>
    internal sealed class AnchorPlacer : FurnishWorker
    {
        public AnchorPlacer(FurnishSite site) : base(site) { }

        /// <summary>
        /// A themed room's own piece first, compact enough for a small room (a bed lengthwise along the wall, one pod, the
        /// video wall without its console…), so the room always reads as what it is; the rest comes after it. Tried along
        /// every wall, longest first, with the usual walkway in front, then with a narrower one.
        /// </summary>
        internal void Anchor(PlanRoom room)
        {
            if (room.Type == RoomType.Lobby && Layout.PlanKind == HouseKind.Hospital)
            {
                // a dental practice's front desk with the staff's chair behind it, its fish tank against a wall; an optician's
                // front desk and its wall of frames; every hospital's waiting area its rows of seats
                // (where doors leave its desk no wall, the desk stands free in the waiting hall)
                if (Dental) { if (!Anchor(room, AnchorOption.DentalDesk, 1, false, 0.8f)) FreeAnchor(room, AnchorOption.DentalDesk); Anchor(room, AnchorOption.FishTank, 1, false, 0.8f); }
                if (Eye) { if (!Anchor(room, AnchorOption.OpticalDesk, 1, false, 0.8f)) FreeAnchor(room, AnchorOption.OpticalDesk); Anchor(room, AnchorOption.FrameWall, 2, false, 0.8f); }
                // a general hospital's: the reception counter across from the street doors, the board that says where what is and
                // a wheelchair by the way in
                if (!Dental && !Eye)
                {
                    Anchor(room, AnchorOption.AdmissionsDesk, 2, false, 0.8f);
                    Anchor(room, AnchorOption.AdmissionsBoard, 1, false, 0.8f);
                    Anchor(room, AnchorOption.AdmissionsChair, 1, false, 0.8f);
                }
                Anchor(room, AnchorOption.Seats, 2, false);
                return;
            }
            if (room.Landmark != Landmark.None)
            {   // the café's counter, the waiting hall's seats: standing free where doors and the open front leave no wall
                if (!Anchor(room, AnchorOption.LandmarkMain, 2, false, 0.6f)) FreeAnchor(room, AnchorOption.LandmarkMain + 1);
                return;
            }
            if (room.Type == RoomType.Infirmary && Dental) { DentalSurgery(room); return; }
            if (room.Type == RoomType.Infirmary && Eye) { EyeRoom(room); return; }
            if (room.Type == RoomType.Infirmary && General) { TreatmentRoom(room); return; }
            if (room.Type == RoomType.Office && Clinic)
            {
                // the desk (or the files, the bed) before the post's own piece; what does not fit is left to the signature's pass
                if (HospitalPosts.OwnOf(Post).Length == 0) return;
                if (!Inside.Has(room, PropKind.DoctorDesk)) Anchor(room, AnchorOption.Signature, 2, false, 0.8f);
                PostPieces(room, 0, AnchorOption.PostOwnMost);
                return;
            }
            if (room.Type == RoomType.Lounge && Clinic) { ClinicLoungeRoom(room); return; }
            if (room.Type == RoomType.DirtyUtility)
            {   // a sluice is its sink (it came by a roll, and half stood without); then, as before, its trolley parked free
                // in the middle — the set's island, which the free pass lays where no anchor option is left
                Anchor(room, AnchorOption.Sluice, 1, false, 0.7f);
                Anchor(room, AnchorOption.Sluice + 1, 1, true);
                return;
            }
            if ((Dental || Eye) && room.Type is RoomType.Lab or RoomType.Imaging or RoomType.Ward) { SpecialtyRoom(room); return; }
            if (room.Type == RoomType.Lobby && Layout.PlanKind == HouseKind.Apartments) { Anchor(room, AnchorOption.Mailboxes, 1, false, 0.6f); return; } // the entrance hall's mailboxes
            if (room.Type < RoomType.Gym && room.Type is not (RoomType.Kitchen or RoomType.Restroom)) return;
            if (room.Type == RoomType.Restroom)
            {
                // a restroom is its stalls and its basins: both, each as big as the room takes; where no stall fits
                // (they are 1.5 m deep: a narrow room with doors at both ends has no place for one) urinals on a wall
                if (!Anchor(room, AnchorOption.Stalls, 3, false)) Anchor(room, AnchorOption.Urinals, 3, false);
                Anchor(room, AnchorOption.Basins, 3, false);
                return;
            }
            if (room.Type == RoomType.Workshop) { WorkshopBays(room); return; }
            if (room.Type == RoomType.Prison) { if (!Anchor(room, AnchorOption.Biggest, 1, false, 0.8f)) Anchor(room, AnchorOption.Smaller, 1, false, 0.7f); return; } // a bunk before all else
            if (room.Type == RoomType.Ward) { Ward(room); return; }
            // the flats: the bed with its night tables (or the bed alone), the sofa (with its coffee table), the bath, then the
            // toilet and the basin, the hallway's shoe cabinet under the coat hooks
            if (room.Type is RoomType.Bedroom or RoomType.Living) { if (!Anchor(room, AnchorOption.Biggest, 1, false, 0.8f)) Anchor(room, AnchorOption.Smaller, 1, false, 0.7f); return; }
            if (room.Type == RoomType.Bathroom) { Anchor(room, AnchorOption.Bath, 1, false, 0.6f); Anchor(room, AnchorOption.ToiletBasin, 1, false, 0.6f); return; }
            if (room.Type == RoomType.FlatHall) { Anchor(room, AnchorOption.Biggest, 2, false, 0.7f); return; }
            if (room.Type == RoomType.Morgue)
            {
                // the bank of body fridges against a wall (the big one, or the small one where doors leave less wall; the
                // cold room a second bank), the suite's counter with its sink, then the free-standing group in the middle
                // (MorgueLayoutOf: the suite's row of tables, the cold room's row of trolleys, the mixed morgue's table)
                MorgueKind = ClinicRooms.MorgueLayoutOf(Layout.Seed);
                if (!Anchor(room, AnchorOption.Biggest, 1, false, 0.8f)) Anchor(room, AnchorOption.Smaller, 1, false, 0.7f);
                else if (MorgueKind == MorgueLayout.Cold) Anchor(room, AnchorOption.Smaller, 1, false, 0.8f);
                if (MorgueKind == MorgueLayout.Suite) Anchor(room, AnchorOption.MorgueCounter, 1, false, 0.8f);
                for (MorgueTables = MorgueKind == MorgueLayout.Mixed ? 1 : 3; MorgueTables >= 1; MorgueTables--)
                    if (AnchorFree(room))
                    {
                        if (MorgueKind == MorgueLayout.Suite) LampsOverTables(room);
                        MorgueTables = 1;
                        return;
                    }
                MorgueTables = 1;
                BareIsland = true; // (a small morgue: the table alone, or its head against a wall)
                bool free = AnchorFree(room);
                BareIsland = false;
                if (!free) Anchor(room, AnchorOption.Smallest, 1, false, 0.8f);
                if (MorgueKind == MorgueLayout.Suite) LampsOverTables(room);
                return;
            }
            if (room.Type == RoomType.Pharmacy) { Pharmacy(room); return; }
            if (room.Type == RoomType.IntensiveCare) { IntensiveCare(room); return; }
            if (room.Type == RoomType.Archive) { Archive(room); return; }
            if (room.Type == RoomType.Lab && Clinic)
            {
                // what the lab is (LabLayoutOf) by its wall piece — the analysers, the fume hood with its reagents, the biosafety
                // cabinet with its freezer — and its island (the islands pass adds more of them where the floor takes them)
                LabKind = ClinicRooms.LabLayoutOf(Layout.Seed, room.Id);
                if (!Anchor(room, AnchorOption.LabPair, 1, false, 0.8f)) Anchor(room, AnchorOption.LabOne, 1, false, 0.7f);
                // then what a lab is known by (2026-12-08 references): rows of the same bench out from a wall, each under its
                // reagent shelves, stools down both sides and aisles between — the islands pass is the fallback where none fit
                LabRowsPlaced = Anchor(room, AnchorOption.LabRows, ClinicRooms.LabRowShapes.Length, false, 0.8f);
                return;
            }
            if (room.Type == RoomType.NurseStation && StationCounter(room)) return;
            if (room.Type is RoomType.NurseStation or RoomType.Operating or RoomType.Imaging) // in the middle
            {
                // (a clinic's day-surgery theatre: the compact group where the whole one finds no room — its chair or table,
                // the stool and one machine)
                if (!AnchorFree(room) && room.Type == RoomType.Operating && (Dental || Eye)) { BareIsland = true; AnchorFree(room); BareIsland = false; }
                if (room.Type == RoomType.Operating)
                    for (int i = Layout.Props.Count - 1; i >= 0; i--)
                        if ((Layout.Props[i].Kind == PropKind.SurgicalTable || (Dental && Layout.Props[i].Kind == PropKind.DentalChair)) && Plan.RoomAt(Layout.Props[i].Position + Vector3.up * 0.3f) == room)
                        {
                            // the lamps hang from the ceiling over the table (nothing to walk into: no check against what stands under them)
                            Placer.Put(room, PropKind.SurgicalLights, Layout.Props[i].Position, Layout.Props[i].RotationY);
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
                if (Anchor(room, AnchorOption.TwoTerminals, 1, false, 0.7f)) return;
                if (Anchor(room, AnchorOption.OneTerminal, 1, false, 0.7f)) { Anchor(room, AnchorOption.OneTerminal, 1, false, 0.7f); return; }
                Anchor(room, AnchorOption.VideoWall, 1, true);
                return;
            }
            Anchor(room, AnchorOption.Biggest, AnchorOption.Count, true);
        }

        /// <summary>
        /// The first of <paramref name="count"/> options of <see cref="RoomFurnishing.Anchor"/> from <paramref name="first"/> (an <see cref="AnchorOption"/>)
        /// that fits along a wall (or, when <paramref name="free"/>, in the middle).
        /// </summary>
        internal bool Anchor(PlanRoom room, int first, int count, bool free, float narrowest = 1.0f)
        {
            WalkReport.BeginAnchor();
            var faces = Inside.FacesOf(room);
            // stalls are deep (1.5 m): at the end wall of a narrow restroom they leave the whole length to walk, along
            // its side they would leave a slot
            if (room.Type == RoomType.Restroom && first == AnchorOption.Stalls) faces.Reverse();
            // an intensive care's beds go a bay at a time: the walls furthest from its doors first, so they line up there (the
            // first bed pushed mid-wall by a door's clear space left its walkway across the next wall's bays)
            if (room.Type == RoomType.IntensiveCare) faces.Sort((a, c) => FromDoors(room, c.w).CompareTo(FromDoors(room, a.w)));
            // a hospital's reception counter looks at its street doors, what helps on the way in stands beside them
            if (room.Type == RoomType.Lobby && first >= AnchorOption.AdmissionsDesk && FromStreet(room, faces[0].w) < float.MaxValue)
                faces.Sort((a, c) => first < AnchorOption.AdmissionsBoard ? FromStreet(room, c.w).CompareTo(FromStreet(room, a.w)) : FromStreet(room, a.w).CompareTo(FromStreet(room, c.w)));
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
                        bool middle = room.Type == RoomType.IntensiveCare && option == AnchorOption.IcuBay;
                        middle |= room.Type == RoomType.Lobby && first == AnchorOption.AdmissionsDesk;
                        if (middle)
                        {
                            float mid = (end0 + end1) / 2f - (room.Type == RoomType.Lobby ? PropFootprints.FootprintOf(PropKind.ReceptionDesk).width * (option == first ? 1f : 0.5f) : ClinicRooms.IcuBayWidth / 2f);
                            ts.Sort((a, c) => Mathf.Abs(a - mid).CompareTo(Mathf.Abs(c - mid)));
                        }
                        foreach (float t in ts)
                        {
                            var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                            var batch = new PieceBatch();
                            float width = FurnishingOf(room)?.Anchor(room, new GroupSpot(new WallFrame(face, u, n), batch, Rng), option) ?? 0f;
                            if (width < 0f) continue; // (no such group at this spot: the next one)
                            if (width == 0f) break;
                            if (t + width > end1) { WalkReport.No("past the wall's end"); if (middle) continue; break; }
                            var shift = u * (width / 2f);
                            for (int i = 0; i < batch.Pieces.Count; i++) { var q = batch.Pieces[i]; q.Pos += shift; batch.Pieces[i] = q; }
                            for (int i = 0; i < batch.Items.Count; i++) batch.Items[i] += shift;
                            if (!WallFill.Deep(room, face + shift, n, batch, walk)) { WalkReport.No("no depth before it"); continue; }
                            if (Placer.TryCommit(room, batch, front: n)) return true;
                        }
                    }
            if (WalkReport.TraceRefusals) WalkReport.RefuseAnchor($"#{room.Id} {room.Type} floor {room.Floor}, options {first}..{first + count - 1}{(free ? " at a wall (free next)" : "")}");
            if (!free) return false;
            // doors everywhere along the walls: the piece stands free in the room, an aisle round it
            var b = room.Bounds;
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.2f; x < b.xMax - 1.1f; x += 0.5f)
                for (float z = b.yMin + 1.2f; z < b.yMax - 1.1f; z += 0.5f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            bool wide = b.width >= b.height;
            foreach (var s in spots)
            {
                // the room's own free-standing group (a table, a bed, a pool table — never a thing that hangs on a wall)
                var f = new WallFrame(s, wide ? Vector3.right : Vector3.forward, wide ? Vector3.forward : Vector3.left);
                var batch = new PieceBatch();
                IslandFill.Island(room, f, batch);
                if (batch.Pieces.Count > 0 && batch.Pieces.TrueForAll(p => p.Solid) && Placer.TryCommit(room, batch, 0.05f, 0.9f)) return true;
            }
            return false;
        }

        /// <summary>
        /// A wall group stood free in the room (a front desk where doors leave it no wall): built as against a wall whose face
        /// is a spot of the floor, the spots nearest the room's middle first, each way round, with an aisle round it.
        /// </summary>
        bool FreeAnchor(PlanRoom room, int option)
        {
            var b = room.Bounds;
            float y = LevelLayout.FloorY(room.Floor);
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.2f; x < b.xMax - 1.1f; x += 0.5f)
                for (float z = b.yMin + 1.2f; z < b.yMax - 1.1f; z += 0.5f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            var ways = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            foreach (var s in spots)
                foreach (var n in ways)
                {
                    var u = new Vector3(n.z, 0f, -n.x);
                    var batch = new PieceBatch();
                    float width = FurnishingOf(room)?.Anchor(room, new GroupSpot(new WallFrame(s, u, n), batch, Rng), option) ?? 0f;
                    if (width < 0f) continue; // (no such group at this spot: the next one)
                    if (width == 0f) return false; // (the group is built round the spot: no shift as along a wall)
                    if (Placer.TryCommit(room, batch, 0.05f, 0.9f, front: n)) return true;
                }
            return false;
        }

        /// <summary>How many docks a charging room tries for — one per this much of its floor, m² (pairs while the walls take them, then singles).</summary>
        const float AreaPerDock = 4f;

        /// <summary>A charging room's docks at least and at most.</summary>
        const int FewestDocks = 4, MostDocks = 12;

        /// <summary>
        /// The robots' charging room (<see cref="ChargingRooms"/>): their docks along the walls first — where the guards
        /// rest —, then the generator (free in the middle of a big room, else against a wall), and the one piece the humans
        /// left, pushed askew against a wall. The walls then fill with battery stacks, scrap shrines, conduit growths and
        /// cable masses (<see cref="ServiceFurnishing"/>).
        /// </summary>
        void ChargingStation(PlanRoom room)
        {
            GeneratorPlaced = false;
            int docks = 0, wanted = Mathf.Clamp(Mathf.FloorToInt(room.Area / AreaPerDock), FewestDocks, MostDocks);
            while (docks + 2 <= wanted && Anchor(room, AnchorOption.DockPair, 1, false, 0.8f)) docks += 2;
            while (docks < wanted && Anchor(room, AnchorOption.Dock, 1, false, 0.8f)) docks++;
            if (!(room.Area >= 24f && AnchorFree(room))) Anchor(room, AnchorOption.Generator, 1, false, 0.8f);
            GeneratorPlaced = true;
            Anchor(room, AnchorOption.Remnant, 1, false, 0.8f);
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
            foreach (var face in Inside.FacesOf(room))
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
            float bay = GaragePlanner.BayWidth;
            int count = Mathf.FloorToInt((wall.Length - 0.6f) / bay);
            float t0 = (wall.Length - count * bay) / 2f;
            var cars = new[] { PropKind.LiftCar, PropKind.CarHoodOpen, PropKind.CarParked, PropKind.CarOnStands, PropKind.LiftEmpty };
            var odds = new[] { 0.35, 0.2, 0.15, 0.15, 0.15 };
            for (int k = 0; k < count; k++)
            {
                var f = new WallFrame(origin + u * (t0 + k * bay + bay / 2f), u, n);
                double roll = Rng.NextDouble();
                int pick = 0;
                for (double acc = odds[0]; pick < odds.Length - 1 && roll > acc; acc += odds[++pick]) { }
                var car = cars[pick];
                // the whole bay first; where a doorway or a patrol keeps some of it free: without the door, without the lines,
                // a narrower car
                foreach (var (door, lines, kind) in new[] { (true, true, car), (false, true, car), (false, false, car), (false, false, PropKind.CarParked) })
                {
                    var b = new PieceBatch();
                    if (door) b.Add(PropKind.GarageDoor, f.P(0, 0.01f), f.Face, solid: false);
                    if (lines) b.Add(PropKind.BayLines, f.P(0, 3.3f, 0.002f), f.Face, solid: false);
                    b.Add(kind, f.P(0, 3.4f), f.Face);
                    // a part left on the trunk lid of a car waiting its turn
                    if (kind is PropKind.CarParked or PropKind.CarHoodOpen && Chance(0.5)) b.Item(f.P(R(-0.3f, 0.3f), 1.7f, 0.9f));
                    if (Placer.TryCommit(room, b, 0.05f)) break;
                }
            }
        }

        /// <summary>
        /// The nurse station's counter: parallel to its open side, facing the corridor a little way in (the nurses see
        /// the corridor and whoever comes up to the ledge), their chairs behind it.
        /// </summary>
        bool StationCounter(PlanRoom room)
        {
            // two chairs behind it at every open side first, then one, then the counter alone (a shallow station, or a
            // second door's clear space behind it: half the stations stood without their counter)
            for (int chairs = 2; chairs >= 0; chairs--)
                foreach (var d in Layout.Doorways)
                {
                    if (d.Kind != EdgeType.Open || (d.RoomA != room.Id && d.RoomB != room.Id)) continue;
                    var across = d.Rotation * Vector3.forward;
                    across.y = 0f;
                    if (Vector3.Dot(room.Center - d.Position, across) < 0f) across = -across;
                    across.Normalize();
                    var along = Vector3.Cross(Vector3.up, across);
                    float yaw = Mathf.Atan2(-across.x, -across.z) * Mathf.Rad2Deg; // its front to the corridor
                    foreach (float depth in new[] { 4.6f, 4.0f, 3.2f, 2.6f, 2.1f, 1.7f, 1.3f }) // past the room's middle: the floor before it stays open to the corridor (a shallow station: nearer the open wall)
                    {
                        if (chairs == 2 && depth < 1.5f) continue; // (the first pass as it always was)
                        var p = d.Position + across * depth;
                        p.y = LevelLayout.FloorY(room.Floor);
                        var b = new PieceBatch();
                        b.Add(PropKind.NurseStationDesk, p, yaw);
                        if (chairs == 2) b.Add(PropKind.Chair, p + across * 0.95f - along * 0.7f, yaw);
                        if (chairs >= 1) b.Add(PropKind.Chair, p + across * 0.95f + along * (chairs == 2 ? 0.7f : 0f), yaw);
                        b.Item(p + across * 0.1f + along * R(-1f, 1f) + Vector3.up * 0.765f); // (the work top: 0.76)
                        if (Placer.TryCommit(room, b, 0.05f)) return true;
                    }
                }
            return false;
        }

        /// <summary>
        /// What the pharmacy is (<see cref="ClinicRooms.PharmacyLayoutOf"/>). The dispensary: its wall of shelving with the
        /// counter before it first (the counter free in the room where no wall takes both), then the locked dispensing machine.
        /// The stock room and the automated pharmacy: the machine first (the room's lock: its wall is never taken), then what
        /// stands free in the middle — the work table; three, two, one shelf islands — and then their wall: rows of steel
        /// shelving out from it, or the shelving with the service counter before it (and a second machine).
        /// </summary>
        void Pharmacy(PlanRoom room)
        {
            PharmacyKind = ClinicRooms.PharmacyLayoutOf(Layout.Seed);
            PharmacyWood = PharmacyKind == PharmacyLayout.Dispensary && ClinicRooms.PharmacyWood(Layout.Seed);
            if (PharmacyKind == PharmacyLayout.Dispensary)
            {
                if (!Anchor(room, AnchorOption.PharmacyBack, 3, false, 0.8f)) BareFree(room);
                Anchor(room, AnchorOption.Dispenser, 1, false, 0.7f);
                return;
            }
            bool dispenser = Anchor(room, AnchorOption.Dispenser, 1, false, 0.7f);
            bool middle = false;
            for (PharmacyRows = PharmacyKind == PharmacyLayout.Automated ? 3 : 1; PharmacyRows >= 1 && !middle; PharmacyRows--)
                middle = AnchorFree(room);
            PharmacyRows = 1;
            if (!middle) BareFree(room);
            if (PharmacyKind == PharmacyLayout.Stock) Anchor(room, AnchorOption.StockRows, ClinicRooms.StockRowShapes.Length, false, 0.8f);
            else
            {
                Anchor(room, AnchorOption.PharmacyBack, 3, false, 0.8f);
                if (dispenser) Anchor(room, AnchorOption.Dispenser, 1, false, 0.8f);
            }
        }

        /// <summary>
        /// What the intensive care is (<see cref="ClinicRooms.IcuLayoutOf"/>). The single room: its bed with its kit (against a
        /// wall, or free in the room), then the counter with its sink and the nurse's computer on wheels. The bays: a bed for
        /// every 12 m² (2–4), each a bay of its own along the walls (a glass cubicle, or a curtained bed), the nurse station in
        /// the middle, the linen cupboards.
        /// </summary>
        void IntensiveCare(PlanRoom room)
        {
            IcuKind = ClinicRooms.IcuLayoutOf(Layout.Seed, room);
            IcuStation = false;
            if (IcuKind == IcuLayout.Single)
            {
                if (!Anchor(room, AnchorOption.IcuBay, 1, true, 0.8f)) return;
                Anchor(room, AnchorOption.IcuCounter, 1, false, 0.7f);
                Anchor(room, AnchorOption.IcuDesk, 1, false, 0.7f);
                return;
            }
            int want = Mathf.Clamp(Mathf.FloorToInt(room.Area / ClinicRooms.IcuAreaPerBed), 2, 4), beds = 0;
            for (int i = 0; i < want; i++)
            {
                int bay = IcuKind == IcuLayout.Cubicles ? AnchorOption.IcuCubicle : i % 2 == 0 ? AnchorOption.IcuBayVent : AnchorOption.IcuBayPlain;
                if (Anchor(room, bay, 1, false, 0.8f) || (bay != AnchorOption.IcuBayPlain && Anchor(room, AnchorOption.IcuBayPlain, 1, false, 0.8f))) beds++;
            }
            if (beds == 0 && !Anchor(room, AnchorOption.IcuBay, 1, true, 0.8f)) return;
            // the nurse station in the middle, among the beds; none fits there — her computer on wheels against a wall
            IcuStation = true;
            int station = IslandFill.IslandsAt(room, 1);
            IcuStation = false;
            if (station == 0) Anchor(room, AnchorOption.IcuDesk, 1, false, 0.8f);
            for (int i = 0; i < 2; i++) Anchor(room, AnchorOption.IcuCupboards, 1, false, 0.8f);
        }

        /// <summary>
        /// What the archive is (<see cref="ClinicRooms.ArchiveLayoutOf"/>). The chart room and the box store: ranges of shelving
        /// out from a wall (charts double-sided, boxes in steel units back to back), the compact store: its bank of carriages
        /// against a wall; then the sorting table free in the middle (alone where the room is small). The walls take their
        /// shelving after (<see cref="WallFurnisher.LineArchive"/>).
        /// </summary>
        void Archive(PlanRoom room)
        {
            ArchiveKind = ClinicRooms.ArchiveLayoutOf(Layout.Seed, room.Id);
            if (ArchiveKind == ArchiveLayout.Compact) Anchor(room, AnchorOption.CompactBank, 4, false, 0.8f);
            else Anchor(room, AnchorOption.ArchiveRows, ClinicRooms.ArchiveRowShapes.Length, false, 0.8f);
            if (!AnchorFree(room)) BareFree(room);
        }

        /// <summary>
        /// A general hospital's ward (<see cref="ClinicRooms.WardLayoutOf"/>): its beds in bays end to end along the walls, as many
        /// as such a ward has and the walls take (the longest runs first); then, but for an open ward, the television on the wall
        /// the first bed looks at and the visitor's sofa; the patients' wardrobes. The walls take the rest.
        /// </summary>
        void Ward(PlanRoom room)
        {
            var kind = ClinicRooms.WardLayoutOf(Layout.Seed, room.Id, room.Area);
            int want = ClinicRooms.WardBeds(kind, room.Area), beds = 0;
            // (a bay's wall unit is what makes it one: the walls without a window first, then beds under the windows)
            foreach (bool under in new[] { false, true })
            {
                BaysUnderWindows = under;
                while (beds < want)
                {
                    int row = 0;
                    for (int n = Mathf.Min(3, want - beds); n > 0 && row == 0; n--)
                        if (Anchor(room, AnchorOption.WardThree + 3 - n, 1, false, 0.8f)) row = n;
                    if (row == 0) break;
                    beds += row;
                }
            }
            if (beds == 0 && !Anchor(room, AnchorOption.WardOne, 1, false, 0.6f) && !Anchor(room, AnchorOption.WardBare, 1, false, 0.6f)) return;
            if (kind != WardLayout.Open)
            {
                TvBeforeBed(room);
                if (kind == WardLayout.Private || room.Area >= 36f) Anchor(room, AnchorOption.WardSofa, 1, false, 0.8f);
            }
            for (int i = 0; i < (kind == WardLayout.Shared ? 2 : 1); i++) Anchor(room, AnchorOption.WardWardrobe, 1, false, 0.8f);
        }

        /// <summary>The television on the wall a ward's first bed looks at, straight before it, where that wall is near and free.</summary>
        void TvBeforeBed(PlanRoom room)
        {
            for (int i = Layout.Props.Count - 1; i >= 0; i--)
            {
                var bed = Layout.Props[i];
                if (bed.Kind != PropKind.HospitalBed) { if (Layout.Plan.RoomAt(bed.Position + Vector3.up * 0.3f) != room) return; continue; }
                if (Layout.Plan.RoomAt(bed.Position + Vector3.up * 0.3f) != room) return;
                var fwd = Quaternion.Euler(0, bed.RotationY, 0) * Vector3.forward;
                var foot = bed.Position + fwd * PropFootprints.FootprintOf(PropKind.HospitalBed).yMax;
                float run = Inside.RunTo(room, foot, fwd);
                if (run < ClinicRooms.WardTvNear || run > ClinicRooms.WardTvFar) continue;
                var batch = new PieceBatch();
                batch.Add(PropKind.WardTv, foot + fwd * (run - PropFootprints.BackOf(PropKind.WardTv)), bed.RotationY + 180f, solid: false);
                if (Placer.TryCommit(room, batch)) return;
            }
        }

        /// <summary>
        /// A dental or eye clinic's lab, imaging room or ward (<see cref="SpecialtyLabFurnishing"/>, <see cref="SpecialtyImagingFurnishing"/>,
        /// <see cref="DaySurgeryFurnishing"/>): the lab's two benches (or one), its plaster corner or edgers, its mill or tray rack;
        /// the panoramic X-ray and, in a room big enough, the cone-beam CT; the eye clinic's three diagnostic tables, each on a
        /// wall of its own; the recovery room's row of recliners. The walls take the rest.
        /// </summary>
        void SpecialtyRoom(PlanRoom room)
        {
            switch (room.Type)
            {
                case RoomType.Lab:
                    if (!Anchor(room, AnchorOption.SpecialtyBenches, 1, false, 0.8f)) Anchor(room, AnchorOption.SpecialtyBench, 1, false, 0.7f);
                    Anchor(room, AnchorOption.SpecialtyMachine, 1, false, 0.8f);
                    Anchor(room, AnchorOption.SpecialtyStore, 1, false, 0.8f);
                    return;
                case RoomType.Imaging when Dental:
                    Anchor(room, AnchorOption.DentalPanoramic, 1, false, 0.8f);
                    if (room.Area >= ClinicRooms.CbctArea) Anchor(room, AnchorOption.DentalCbct, 1, false, 0.8f);
                    return;
                case RoomType.Imaging:
                    Anchor(room, AnchorOption.EyeOct, 1, false, 0.8f);
                    Anchor(room, AnchorOption.EyeFundus, 1, false, 0.8f);
                    Anchor(room, AnchorOption.EyePerimeter, 1, false, 0.8f);
                    return;
                case RoomType.Ward:
                    Anchor(room, AnchorOption.Recliners, 3, false, 0.8f);
                    if (room.Area > 45f) Anchor(room, AnchorOption.Recliners, 3, false, 0.8f); // (a hall of a recovery room: a second row)
                    return;
            }
        }

        /// <summary>
        /// A dental clinic's treatment room (<see cref="HospitalSpecialty.Dental"/>): its chair first, head to a wall with the
        /// dentist's stool behind and the X-ray arm on the wall beside it — two of them either side of a half-glazed partition
        /// in a big room —, else free in the room, else lying along a wall; then the cabinet run with its sink and sterilizer
        /// (the mobile cabinet by it). The walls take the rest (<see cref="DentalFurnishing"/>).
        /// </summary>
        void DentalSurgery(PlanRoom room)
        {
            bool chair = room.Area >= ClinicRooms.DentalPairArea && Anchor(room, AnchorOption.DentalPair, 1, false, 0.8f);
            chair = chair || Anchor(room, AnchorOption.DentalChair, 1, false, 0.8f) || AnchorFree(room) || Anchor(room, AnchorOption.DentalAlong, 1, false, 0.7f);
            if (!chair) Anchor(room, AnchorOption.DentalBare, 1, false, 0.6f); // (a short wall between doors: the chair without its X-ray arm)
            Anchor(room, AnchorOption.DentalCounter, 1, false, 0.8f);
        }

        /// <summary>
        /// A general hospital's treatment room by what it is (<see cref="TreatmentKind"/>). Examination: the couch bay against a
        /// wall (else the couch alone), the doctor's desk with a chair for the patient (the way up to a grate may have brought the
        /// desk already), the basin. Procedure: the couch head to a wall with the instrument table, the stool, the drip and the
        /// monitor round it (else along a wall), the counter with its sink and cupboard. Infusion: recliners in a row, a second
        /// row in a big room, the counter, the nurse's computer on wheels. The walls take the rest (<see cref="TreatmentFurnishing"/>).
        /// </summary>
        void TreatmentRoom(PlanRoom room)
        {
            switch (Treatment)
            {
                case TreatmentKind.Examination:
                    if (Post == RoomPost.Ent) { if (!Anchor(room, AnchorOption.TreatEnt, 2, false, 0.8f)) Anchor(room, AnchorOption.Signature, 1, false, 0.7f); }
                    else if (!Anchor(room, AnchorOption.TreatCouch, 1, false, 0.8f)) Anchor(room, AnchorOption.Signature, 1, false, 0.7f);
                    // (what the doctor is known by, then the desk: a small room has no wall for all of an orthopaedist's things and it)
                    PostPieces(room, 0, 1);
                    if (!Inside.Has(room, PropKind.DoctorDesk)) Anchor(room, AnchorOption.TreatDesk, 2, false, 0.8f);
                    PostPieces(room, 1, AnchorOption.PostOwnMost);
                    Anchor(room, AnchorOption.TreatBasin, 1, false, 0.7f);
                    break;
                case TreatmentKind.Procedure:
                    if (!Anchor(room, AnchorOption.TreatCouch, 1, false, 0.8f))
                    {
                        // (the bay is 3 m of wall and 2.9 m deep with the way past its foot: a room 4–4.5 m across with its
                        // patrol's spot in the middle has no place for it — the couch along a wall then, its table at another)
                        Anchor(room, AnchorOption.Signature, 1, false, 0.7f);
                        Anchor(room, AnchorOption.TreatInstruments, 2, false, 0.7f);
                    }
                    if (!Anchor(room, AnchorOption.TreatCounter, 2, false, 0.7f)) Anchor(room, AnchorOption.TreatCupboard, 1, false, 0.7f);
                    break;
                default:
                    if (Anchor(room, AnchorOption.TreatRecliners, 3, false, 0.8f) && room.Area >= ClinicRooms.InfusionSecondRow)
                        Anchor(room, AnchorOption.TreatRecliners + 1, 2, false, 0.8f);
                    Anchor(room, AnchorOption.TreatCounter, 2, false, 0.8f);
                    Anchor(room, AnchorOption.TreatCart, 1, false, 0.7f);
                    break;
            }
        }

        /// <summary>
        /// The pieces the room's doctor is known by (<see cref="HospitalPosts.OwnOf"/>); the machine that belongs at the couch's
        /// head on its own at a wall where the couch bay found no place.
        /// </summary>
        void PostPieces(PlanRoom room, int from, int to)
        {
            for (int i = from; i < to; i++)
                if (i < HospitalPosts.OwnOf(Post).Length && !Inside.Has(room, HospitalPosts.OwnOf(Post)[i])) Anchor(room, AnchorOption.PostOwn + i, 1, false, 0.7f);
            if (from > 0) return;
            var beside = HospitalPosts.Bedside(Post);
            if (room.Type == RoomType.Infirmary && beside != PropKind.VitalsMonitor && !Inside.Has(room, beside)) Anchor(room, AnchorOption.PostOwn + AnchorOption.PostOwnMost, 1, false, 0.7f);
        }

        /// <summary>
        /// A hospital's lounge by what it is (<see cref="ClinicLounge"/>). A ward's day room: the television with armchairs
        /// before it, a sofa. The staff room: the kitchenette, the lockers, a sofa. A relatives' room: rows of waiting seats on
        /// two walls. The middle and the walls take the rest (<see cref="ClinicLoungeFurnishing"/>).
        /// </summary>
        void ClinicLoungeRoom(PlanRoom room)
        {
            switch (Lounge)
            {
                case ClinicLounge.DayRoom:
                    Anchor(room, AnchorOption.LoungeTv, 2, false, 0.8f);
                    Anchor(room, AnchorOption.LoungeSofa, 1, false, 0.8f);
                    break;
                case ClinicLounge.StaffRoom:
                    Anchor(room, AnchorOption.LoungeKitchen, 2, false, 0.8f);
                    Anchor(room, AnchorOption.LoungeLockers, 1, false, 0.8f);
                    Anchor(room, AnchorOption.LoungeSofa, 1, false, 0.8f);
                    break;
                default:
                    Anchor(room, AnchorOption.LoungeSeats, 2, false, 0.8f);
                    Anchor(room, AnchorOption.LoungeSeats, 2, false, 0.8f);
                    Anchor(room, AnchorOption.LoungeTvBare, 1, false, 0.8f);
                    break;
            }
        }

        /// <summary>
        /// An eye clinic's treatment room (<see cref="HospitalSpecialty.Eye"/>): the refraction unit back to a wall with a lane
        /// before it to the far wall, else back to any wall, else free in the room; the acuity chart on the far wall straight
        /// before the patient (else on any wall); the instrument table with the auto-refractor and the trial lens cabinet
        /// against the walls. The lane before the unit stays open (no islands). The walls take the rest (<see cref="EyeFurnishing"/>).
        /// </summary>
        void EyeRoom(PlanRoom room)
        {
            if (Anchor(room, AnchorOption.EyeLane, 2, false, 0.8f) || AnchorFree(room)) ChartBeforeUnit(room);
            if (!Inside.Has(room, PropKind.VisionChart)) Anchor(room, AnchorOption.EyeChart, 1, false, 0.6f);
            Anchor(room, AnchorOption.EyeTable, 2, false, 0.8f);
        }

        /// <summary>
        /// The acuity chart on the wall the room's refraction unit faces, straight before the patient's eyes, when the lane
        /// there is a real one (<see cref="ClinicRooms.EyeLaneMin"/> to <see cref="ClinicRooms.EyeLaneMax"/>).
        /// </summary>
        void ChartBeforeUnit(PlanRoom room)
        {
            int i = Inside.Newest(room, PropKind.EyeExamUnit);
            if (i < 0) return;
            var unit = Layout.Props[i];
            var fwd = Quaternion.Euler(0, unit.RotationY, 0) * Vector3.forward;
            var eyes = unit.Position + Quaternion.Euler(0, unit.RotationY, 0) * Vector3.right * ClinicRooms.EyeChairX + fwd * ClinicRooms.EyeFromMiddle;
            float lane = Inside.RunTo(room, eyes, fwd);
            if (lane < ClinicRooms.EyeLaneMin || lane > ClinicRooms.EyeLaneMax) return;
            var batch = new PieceBatch();
            var wall = eyes + fwd * lane;
            batch.Add(PropKind.VisionChart, wall - fwd * PropFootprints.BackOf(PropKind.VisionChart), unit.RotationY + 180f, solid: false);
            Placer.TryCommit(room, batch);
        }

        /// <summary>The room's free-standing group without its extras (where the whole group fits nowhere).</summary>
        void BareFree(PlanRoom room)
        {
            BareIsland = true;
            AnchorFree(room);
            BareIsland = false;
        }

        /// <summary>How far a wall's middle is from the nearest doorway of its room (metres).</summary>
        float FromDoors(PlanRoom room, PlanWall w)
        {
            var mid = new Vector3((w.A.x + w.B.x) / 2f, 0f, (w.A.y + w.B.y) / 2f);
            float best = float.MaxValue;
            foreach (var d in Layout.Doorways)
            {
                if (d.Floor != room.Floor) continue;
                var across = d.Rotation * Vector3.forward * 0.6f + Vector3.up * 0.3f;
                if (Plan.RoomAt(d.Position + across) != room && Plan.RoomAt(d.Position - across) != room) continue;
                best = Mathf.Min(best, Vector2.Distance(new Vector2(mid.x, mid.z), new Vector2(d.Position.x, d.Position.z)));
            }
            return best;
        }

        /// <summary>How far a wall's middle is from the house's main street doors (a hospital's: <see cref="StreetDoor.Main"/>), metres.</summary>
        float FromStreet(PlanRoom room, PlanWall w)
        {
            var mid = new Vector2((w.A.x + w.B.x) / 2f, (w.A.y + w.B.y) / 2f);
            float best = float.MaxValue;
            foreach (var d in Layout.Doorways)
                if (d.Street == StreetDoor.Main) best = Mathf.Min(best, Vector2.Distance(mid, new Vector2(d.Position.x, d.Position.z)));
            return best;
        }

        /// <summary>The room's own free-standing group in the middle (no option against a wall tried).</summary>
        bool AnchorFree(PlanRoom room) => Anchor(room, 0, 0, true);

        /// <summary>The suite's lamps from the ceiling, one over each of its autopsy tables (nothing to walk into, as in a theatre).</summary>
        void LampsOverTables(PlanRoom room)
        {
            int count = Layout.Props.Count;
            for (int i = 0; i < count; i++)
                if (Layout.Props[i].Kind is PropKind.AutopsyTable or PropKind.AutopsyTableCovered && Plan.RoomAt(Layout.Props[i].Position + Vector3.up * 0.3f) == room)
                    Placer.Put(room, PropKind.SurgicalLights, Layout.Props[i].Position, Layout.Props[i].RotationY);
        }

    }
}
