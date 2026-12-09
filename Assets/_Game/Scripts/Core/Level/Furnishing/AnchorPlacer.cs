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
            if (room.Type == RoomType.Lobby && Layout.PlanKind == HouseKind.Hospital) { Anchor(room, AnchorOption.Seats, 2, false); return; } // the waiting area's rows of seats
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
            if (room.Type == RoomType.Ward) { if (!Anchor(room, AnchorOption.Biggest, 1, false)) Anchor(room, AnchorOption.Smaller, 1, false); return; } // two beds, or one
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
                MorgueKind = ClinicRooms.MorgueLayoutOf(Layout.Seed, room.Id);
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
                AnchorFree(room);
                if (room.Type == RoomType.Operating)
                    for (int i = Layout.Props.Count - 1; i >= 0; i--)
                        if (Layout.Props[i].Kind == PropKind.SurgicalTable && Plan.RoomAt(Layout.Props[i].Position + Vector3.up * 0.3f) == room)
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
        /// The first of <paramref name="count"/> options of <see cref="AnchorGroup"/> from <paramref name="first"/> (an <see cref="AnchorOption"/>)
        /// that fits along a wall (or, when <paramref name="free"/>, in the middle).
        /// </summary>
        internal bool Anchor(PlanRoom room, int first, int count, bool free, float narrowest = 1.0f)
        {
            var faces = Inside.FacesOf(room);
            // stalls are deep (1.5 m): at the end wall of a narrow restroom they leave the whole length to walk, along
            // its side they would leave a slot
            if (room.Type == RoomType.Restroom && first == AnchorOption.Stalls) faces.Reverse();
            float y = LevelLayout.FloorY(room.Floor);
            // the best option first (the biggest), smaller ones where doors leave too little wall
            for (int option = first; option < first + count; option++)
                foreach (float walk in narrowest < 1.0f ? new[] { 1.7f, 1.0f, narrowest } : new[] { 1.7f, 1.0f })
                    foreach (var (w, n) in faces)
                    {
                        var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                        // (from the faces of the walls at its ends: the wall's line runs into them by half their thickness)
                        float end0 = LevelMetrics.WallThickness / 2f + 0.05f, end1 = w.Length - LevelMetrics.WallThickness / 2f - 0.05f;
                        for (float t = end0; t < end1 - 0.1f; t += 0.25f)
                        {
                            var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                            var batch = new PieceBatch();
                            float width = AnchorGroup(room, batch, new WallFrame(face, u, n), option);
                            if (width <= 0f || t + width > end1) break;
                            var shift = u * (width / 2f);
                            for (int i = 0; i < batch.Pieces.Count; i++) { var q = batch.Pieces[i]; q.Pos += shift; batch.Pieces[i] = q; }
                            for (int i = 0; i < batch.Items.Count; i++) batch.Items[i] += shift;
                            if (WallFill.Deep(room, face + shift, n, batch, walk) && Placer.TryCommit(room, batch, front: n)) return true;
                        }
                    }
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

        /// <summary>How many docks a charging room tries for — one per this much of its floor, m² (pairs while the walls take them, then singles).</summary>
        const float AreaPerDock = 4f;

        /// <summary>A charging room's docks at least and at most.</summary>
        const int FewestDocks = 4, MostDocks = 12;

        /// <summary>
        /// The robots' charging room (<see cref="ChargingRooms"/>): their docks along the walls first — where the guards
        /// rest —, then the generator (free in the middle of a big room, else against a wall), and the one piece the humans
        /// left, pushed askew against a wall. The walls then fill with battery stacks, scrap shrines, conduit growths and
        /// cable masses (<see cref="WallFurnisher.WallGroup"/>).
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
            foreach (var d in Layout.Doorways)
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
                    var b = new PieceBatch();
                    b.Add(PropKind.NurseStationDesk, p, yaw);
                    b.Add(PropKind.Chair, p + across * 0.95f - along * 0.7f, yaw);
                    b.Add(PropKind.Chair, p + across * 0.95f + along * 0.7f, yaw);
                    b.Item(p + across * 0.1f + along * R(-1f, 1f) + Vector3.up * 0.765f); // (the work top: 0.76)
                    if (Placer.TryCommit(room, b, 0.05f)) return true;
                }
            }
            return false;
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

        /// <summary>
        /// A themed room's group against a wall (centred on the frame, u along the wall) for an <see cref="AnchorOption"/>;
        /// its width, 0 = no such option.
        /// </summary>
        float AnchorGroup(PlanRoom room, PieceBatch b, WallFrame f, int option)
        {
            float Single(PropKind k, float w) { b.Add(k, f.P(0, PropFootprints.BackOf(k)), f.Face); return w; }
            float Out(PropKind k, float v, float w) { b.Add(k, f.P(0, v), f.Face); return w; }
            // lying along the wall (its side to it): beds, pods
            float Along(PropKind k)
            {
                var r = PropFootprints.FootprintOf(k);
                b.Add(k, f.P(0, r.width / 2f + WallGap), f.Face + 90f);
                return r.height + 0.05f;
            }
            switch (room.Type, option)
            {
                // the robots' charging room: docks in pairs or alone, the generator against a wall, the humans' remnant askew
                case (RoomType.ChargingStation, AnchorOption.DockPair):
                    foreach (float u in new[] { -0.62f, 0.62f }) b.Add(PropKind.ChargingDock, f.P(u, PropFootprints.BackOf(PropKind.ChargingDock)), f.Face);
                    return 2.45f;
                case (RoomType.ChargingStation, AnchorOption.Dock): return Single(PropKind.ChargingDock, 1.2f);
                case (RoomType.ChargingStation, AnchorOption.Generator): return Single(PropKind.Generator, 1.9f);
                case (RoomType.ChargingStation, AnchorOption.Remnant):
                {
                    var k = ChargingRooms.Remnant(Layout.ChargingFrom.TryGetValue(room.Id, out var from) ? from : RoomType.Office);
                    var r = PropFootprints.FootprintOf(k);
                    b.Add(k, f.P(0f, PropFootprints.BackOf(k) + 0.15f), f.Face + (Chance(0.5) ? 14f : -14f));
                    return r.width + 0.5f;
                }
                case (RoomType.Kitchen, AnchorOption.Biggest):
                case (RoomType.Kitchen, AnchorOption.Smaller):
                {
                    // the kitchen run (or its shorter half): sink, cooker, worktop with its microwave and the coffee machine, cupboards
                    // over it, and the fridge at its end (every kitchen has one); the whole run shifted to centre it
                    bool full = option == AnchorOption.Biggest;
                    float shift = full ? -0.36f : -0.355f;
                    float sink = (full ? -1.52f : -1.22f) + shift, counter = (full ? 0.92f : 0.62f) + shift;
                    b.Add(PropKind.KitchenSink, f.P(sink, PropFootprints.BackOf(PropKind.KitchenSink)), f.Face);
                    if (full) b.Add(PropKind.Stove, f.P(-0.62f + shift, PropFootprints.BackOf(PropKind.Stove)), f.Face);
                    b.Add(PropKind.Fridge, f.P(counter + 1.22f + 0.37f, PropFootprints.BackOf(PropKind.Fridge)), f.Face);
                    b.Add(PropKind.KitchenCounter, f.P(counter, PropFootprints.BackOf(PropKind.KitchenCounter)), f.Face);
                    var cx = Quaternion.Euler(0, f.Face, 0) * Vector3.right;
                    b.Add(PropKind.CoffeeMachine, f.P(counter, PropFootprints.BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + cx * 0.75f, f.Face, solid: false);
                    b.Add(PropKind.WallCabinet, f.P(sink, PropFootprints.BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                    if (full) b.Add(PropKind.WallCabinet, f.P(counter, PropFootprints.BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                    b.Item(f.P(counter, PropFootprints.BackOf(PropKind.KitchenCounter), 0.93f));
                    return full ? 5.02f : 4.41f;
                }
                case (RoomType.Kitchen, AnchorOption.Smallest):
                    // the smallest: the sink and the fridge beside it
                    b.Add(PropKind.KitchenSink, f.P(-0.36f, PropFootprints.BackOf(PropKind.KitchenSink)), f.Face);
                    b.Add(PropKind.WallCabinet, f.P(-0.36f, PropFootprints.BackOf(PropKind.WallCabinet)), f.Face, solid: false);
                    b.Add(PropKind.Fridge, f.P(0.61f, PropFootprints.BackOf(PropKind.Fridge)), f.Face);
                    return 1.96f;
                // the stalls: three, two, one
                case (RoomType.Restroom, AnchorOption.Stalls): return WallFill.Row(f, b, PropKind.ToiletStall, room.Area > 14f ? 3 : 2, 1.06f);
                case (RoomType.Restroom, AnchorOption.Stalls + 1): return WallFill.Row(f, b, PropKind.ToiletStall, room.Area > 14f ? 2 : 1, 1.06f);
                case (RoomType.Restroom, AnchorOption.Stalls + 2): return WallFill.Row(f, b, PropKind.ToiletStall, 1, 1.06f);
                // the basins under their mirrors, the hand dryer beside them
                case (RoomType.Restroom, AnchorOption.Basins):
                    b.Add(PropKind.MirrorSink, f.P(-0.62f, PropFootprints.BackOf(PropKind.MirrorSink)), f.Face);
                    b.Add(PropKind.MirrorSink, f.P(0.18f, PropFootprints.BackOf(PropKind.MirrorSink)), f.Face);
                    b.Add(PropKind.HandDryer, f.P(0.82f, PropFootprints.BackOf(PropKind.HandDryer)), f.Face, solid: false);
                    return 2.0f;
                case (RoomType.Restroom, AnchorOption.Basins + 1):
                    b.Add(PropKind.MirrorSink, f.P(-0.22f, PropFootprints.BackOf(PropKind.MirrorSink)), f.Face);
                    b.Add(PropKind.HandDryer, f.P(0.42f, PropFootprints.BackOf(PropKind.HandDryer)), f.Face, solid: false);
                    return 1.2f;
                case (RoomType.Restroom, AnchorOption.Basins + 2): return Single(PropKind.MirrorSink, 0.75f);
                case (RoomType.Restroom, AnchorOption.Urinals): return WallFill.Row(f, b, PropKind.Urinal, 3, 0.7f);
                case (RoomType.Restroom, AnchorOption.Urinals + 1): return WallFill.Row(f, b, PropKind.Urinal, 2, 0.7f);
                case (RoomType.Restroom, AnchorOption.Urinals + 2): return Single(PropKind.Urinal, 0.6f);
                case (RoomType.Gym, AnchorOption.Biggest): return Single(PropKind.DumbbellRack, 1.5f);
                case (RoomType.Gym, AnchorOption.Smaller): return Single(PropKind.ExerciseBike, 0.65f);
                case (RoomType.Gym, AnchorOption.Smallest): return Out(PropKind.PunchingBag, 0.5f, 0.7f);
                case (RoomType.Library, AnchorOption.Biggest): return WallFill.Row(f, b, PropKind.TallBookcase, 2, 1.02f);
                case (RoomType.Library, AnchorOption.Smaller): return Single(PropKind.TallBookcase, 1.05f);
                case (RoomType.Library, AnchorOption.Smallest): return Out(PropKind.Globe, 0.4f, 0.7f);
                case (RoomType.CopyRoom, AnchorOption.Biggest): { Single(PropKind.Copier, 1.0f); b.Item(f.P(0.2f, PropFootprints.BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
                case (RoomType.CopyRoom, AnchorOption.Smaller): return Single(PropKind.PaperStack, 0.85f);
                case (RoomType.CopyRoom, AnchorOption.Smallest): return Single(PropKind.Shredder, 0.5f);
                // the robots' control consoles (the house's terminals, TerminalPlan.Place), an operator's chair at each
                case (RoomType.ControlRoom, AnchorOption.TwoTerminals):
                    foreach (float u in new[] { -0.85f, 0.85f })
                    {
                        b.Add(PropKind.Terminal, f.P(u, PropFootprints.BackOf(PropKind.Terminal)), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(u, PropFootprints.BackOf(PropKind.Terminal) + 0.85f), f.Back);
                    }
                    return 3.4f;
                case (RoomType.ControlRoom, AnchorOption.OneTerminal):
                    b.Add(PropKind.Terminal, f.P(0, PropFootprints.BackOf(PropKind.Terminal)), f.Face);
                    b.Add(PropKind.OperatorChair, f.P(0, PropFootprints.BackOf(PropKind.Terminal) + 0.85f), f.Back);
                    return 1.7f;
                case (RoomType.ControlRoom, AnchorOption.VideoWall): return Single(PropKind.MonitorWall, 2.45f);
                // a hospital's lab (Clinic): the bench with its microscope and centrifuge, the sample fridge, the reagents
                case (RoomType.Lab, AnchorOption.Biggest) when Clinic:
                case (RoomType.Lab, AnchorOption.Signature) when Clinic:
                    b.Add(PropKind.ClinicBench, f.P(0, PropFootprints.BackOf(PropKind.ClinicBench)), f.Face);
                    b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 1.05f), f.Back);
                    b.Item(f.P(R(-0.35f, 0.35f), PropFootprints.BackOf(PropKind.ClinicBench) + 0.2f, 0.91f));
                    return 1.85f;
                case (RoomType.Lab, AnchorOption.Smaller) when Clinic: return Single(PropKind.MedFridge, 0.75f);
                case (RoomType.Lab, AnchorOption.Smallest) when Clinic: { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                case (RoomType.Lab, AnchorOption.Signature + 1) when Clinic: return Single(PropKind.ClinicBench, 1.85f);
                // a hospital's lab by what it is (LabLayoutOf): two analysers side by side, the fume hood with the reagent shelf beside
                // it, the biosafety cabinet with a sample freezer beside it — then the first of them alone
                case (RoomType.Lab, AnchorOption.LabPair) when Clinic:
                case (RoomType.Lab, AnchorOption.LabOne) when Clinic:
                {
                    var (a, c) = LabKind switch
                    {
                        LabLayout.Analysis => (PropKind.BloodAnalyser, PropKind.BloodAnalyser),
                        LabLayout.Chemistry => (PropKind.FumeHood, PropKind.ReagentShelf),
                        _ => (PropKind.BiosafetyCabinet, PropKind.LabFreezer),
                    };
                    if (option == AnchorOption.LabOne) return Single(a, PropFootprints.FootprintOf(a).width + 0.05f);
                    float wa = PropFootprints.FootprintOf(a).width, wc = PropFootprints.FootprintOf(c).width, gap = 0.08f, half = (wa + gap + wc) / 2f;
                    b.Add(a, f.P(-half + wa / 2f, PropFootprints.BackOf(a)), f.Face);
                    b.Add(c, f.P(half - wc / 2f, PropFootprints.BackOf(c)), f.Face);
                    return wa + gap + wc + 0.05f;
                }
                // a hospital's lab's rows: bench modules end to end out from the wall (the first one's end at it), a stool at
                // each module's knee space on both sides, loot on a work strip beside the shelves; the rows side by side along the wall
                case (RoomType.Lab, >= AnchorOption.LabRows) when Clinic && option < AnchorOption.LabRows + ClinicRooms.LabRowShapes.Length:
                {
                    var (rows, modules) = ClinicRooms.LabRowShapes[option - AnchorOption.LabRows];
                    float length = PropFootprints.FootprintOf(PropKind.LabIsland).width, half = (rows - 1) / 2f;
                    for (int r = 0; r < rows; r++)
                    {
                        float u = (r - half) * ClinicRooms.LabRowStep;
                        for (int m = 0; m < modules; m++)
                        {
                            float v = WallGap + length * (m + 0.5f);
                            b.Add(PropKind.LabIsland, f.P(u, v), f.Face + 90f);
                            if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u - ClinicRooms.LabIslandStool, v + R(-0.15f, 0.15f)), f.Face);
                            if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u + ClinicRooms.LabIslandStool, v + R(-0.15f, 0.15f)), f.Face);
                        }
                        if (Chance(0.7)) b.Item(f.P(u + (Chance(0.5) ? ClinicRooms.LabIslandLoot : -ClinicRooms.LabIslandLoot), WallGap + length * (Rng.Next(modules) + 0.5f) + R(-0.3f, 0.3f), ClinicRooms.LabIslandTop));
                    }
                    return (rows - 1) * ClinicRooms.LabRowStep + PropFootprints.FootprintOf(PropKind.LabIsland).height + 2f * (ClinicRooms.LabIslandStool + 0.2f - PropFootprints.FootprintOf(PropKind.LabIsland).height / 2f) + 0.05f;
                }
                // a hospital's offices (Practice): the doctor's desk with a chair for the patient, the on-call room's bed
                case (RoomType.Office, >= AnchorOption.Signature) when Clinic && CurrentPractice == Practice.Consulting:
                    b.Add(PropKind.DoctorDesk, f.P(0, PropFootprints.BackOf(PropKind.DoctorDesk)), f.Face);
                    b.Add(PropKind.Chair, f.P(-0.3f, 1.1f), f.Back);
                    b.Item(f.P(0.35f, PropFootprints.BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                    if (option != AnchorOption.Signature) return 1.45f;
                    b.Add(PropKind.GuestChair, f.P(1.1f, PropFootprints.BackOf(PropKind.GuestChair)), f.Face);
                    return 2.55f;
                case (RoomType.Office, >= AnchorOption.Signature) when Clinic && CurrentPractice == Practice.Records:
                    // the records office: the computer on wheels by a row of files (no clerk's desk with a PC)
                    // (two cabinets: the cap of drawers a room; the smaller options are the computer alone, then the files alone)
                    if (option == AnchorOption.Signature + 1) return Single(PropKind.MedWorkstation, 0.85f);
                    if (option != AnchorOption.Signature) { WallFill.Row(f, b, PropKind.FilingCabinet, 2, 0.5f); b.Item(f.P(R(-0.2f, 0.2f), PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f)); return 1.05f; }
                    b.Add(PropKind.MedWorkstation, f.P(-0.6f, PropFootprints.BackOf(PropKind.MedWorkstation)), f.Face);
                    foreach (float u in new[] { 0.2f, 0.7f }) b.Add(PropKind.FilingCabinet, f.P(u, PropFootprints.BackOf(PropKind.FilingCabinet)), f.Face);
                    b.Item(f.P(0.45f, PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f));
                    return 2.0f;
                case (RoomType.Office, >= AnchorOption.Signature) when Clinic && CurrentPractice == Practice.OnCall:
                    b.Add(PropKind.Daybed, f.P(option == AnchorOption.Signature ? -0.3f : 0f, PropFootprints.BackOf(PropKind.Daybed)), f.Face);
                    if (option != AnchorOption.Signature) return 2.05f;
                    b.Add(PropKind.NightTable, f.P(1.0f, PropFootprints.BackOf(PropKind.NightTable)), f.Face);
                    b.Item(f.P(1.0f, PropFootprints.BackOf(PropKind.NightTable), 0.405f));
                    return 2.6f;
                case (RoomType.Lab, AnchorOption.Biggest):
                    b.Add(PropKind.LabBench, f.P(0, PropFootprints.BackOf(PropKind.LabBench)), f.Face);
                    b.Item(f.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.LabBench) + 0.1f, 0.91f));
                    return 1.85f;
                case (RoomType.Lab, AnchorOption.Smaller): return Single(PropKind.PartsCabinet, 0.95f);
                case (RoomType.Lab, AnchorOption.Smallest): return Single(PropKind.RobotArm, 0.7f);
                case (RoomType.NapRoom, AnchorOption.Biggest): return Single(PropKind.SleepPod, PropFootprints.FootprintOf(PropKind.SleepPod).width + 0.05f); // (head to the wall: the pod opens at its foot, rest_rooms.py)
                case (RoomType.NapRoom, AnchorOption.Smaller): return Out(PropKind.BeanBag, 0.6f, 0.95f);
                case (RoomType.Studio, AnchorOption.Biggest):
                    b.Add(PropKind.AcousticPanel, f.P(-0.62f, PropFootprints.BackOf(PropKind.AcousticPanel)), f.Face, solid: false);
                    b.Add(PropKind.AcousticPanel, f.P(0.62f, PropFootprints.BackOf(PropKind.AcousticPanel)), f.Face, solid: false);
                    b.Add(PropKind.MicStand, f.P(0, 0.9f), f.Face);
                    return 2.45f;
                case (RoomType.Studio, AnchorOption.Smaller): return Single(PropKind.MixingDesk, 1.65f);
                case (RoomType.Studio, AnchorOption.Smallest): { b.Add(PropKind.AcousticPanel, f.P(0, PropFootprints.BackOf(PropKind.AcousticPanel)), f.Face, solid: false); return 1.25f; }
                case (RoomType.LockerRoom, AnchorOption.Biggest): return WallFill.Row(f, b, PropKind.Lockers, 2, 1.05f);
                case (RoomType.LockerRoom, AnchorOption.Smaller): return Single(PropKind.Lockers, 1.05f);
                case (RoomType.LockerRoom, AnchorOption.Smallest): return Out(PropKind.Bench, 0.3f, 1.65f);
                case (RoomType.Lobby, AnchorOption.Seats): return WallFill.Row(f, b, PropKind.WaitingSeats, 2, 2.5f);
                case (RoomType.Lobby, AnchorOption.Seats + 1): return Single(PropKind.WaitingSeats, 2.5f);
                case (RoomType.Lobby, AnchorOption.Mailboxes): { b.Add(PropKind.Mailboxes, f.P(0, PropFootprints.BackOf(PropKind.Mailboxes)), f.Face, solid: false); return 1.25f; } // on the wall
                case (RoomType.Morgue, AnchorOption.Biggest): return Single(PropKind.MorgueCooler, PropFootprints.FootprintOf(PropKind.MorgueCooler).width + 0.05f); // (three by three drawers)
                case (RoomType.Morgue, AnchorOption.Smaller): return Single(PropKind.MorgueCoolerSmall, PropFootprints.FootprintOf(PropKind.MorgueCoolerSmall).width + 0.05f);
                case (RoomType.Morgue, AnchorOption.Smallest): return Single(PropKind.AutopsyTable, PropFootprints.FootprintOf(PropKind.AutopsyTable).width + 0.6f); // (its head to the wall, the drain end out)
                case (RoomType.Morgue, AnchorOption.MorgueCounter): return Single(PropKind.MorgueCounter, PropFootprints.FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                case (RoomType.Ward, AnchorOption.Biggest):
                case (RoomType.Ward, AnchorOption.Smaller):
                {
                    // patient beds head to the wall: the headwall unit over each, its curtain round it, a monitor and a night table beside
                    int beds = option == AnchorOption.Biggest ? 2 : 1;
                    float step = 1.78f, w = beds * step; // (two beds in a 4 m ward between walls 0.3 m thick)
                    for (int i = 0; i < beds; i++)
                    {
                        float u = (i - (beds - 1) / 2f) * step;
                        float n = PropFootprints.BackOf(PropKind.HospitalBed) + 0.45f; // pulled out from the wall: the nurses reach the head, the headwall's call cord hangs free
                        b.Add(PropKind.HospitalBed, f.P(u, n), f.Face);
                        b.Add(PropKind.BedHeadwall, f.P(u, PropFootprints.BackOf(PropKind.BedHeadwall)), f.Face, solid: false);
                        b.Add(PropKind.BedCurtain, f.P(u - 0.05f, n + 0.05f), f.Face, solid: false);
                        if (Chance(0.6)) b.Item(f.P(u + 0.2f, n + 0.4f, 0.66f));
                    }
                    b.Add(PropKind.NightTable, f.P(beds == 2 ? 0f : 0.82f, PropFootprints.BackOf(PropKind.NightTable)), f.Face);
                    return w + (beds == 1 ? 0.5f : 0f);
                }
                case (RoomType.Bedroom, AnchorOption.Biggest):
                case (RoomType.Bedroom, AnchorOption.Smaller):
                {
                    // the double bed head to the wall, a night table each side (a small room: the bed alone)
                    b.Add(PropKind.DoubleBed, f.P(0, PropFootprints.BackOf(PropKind.DoubleBed)), f.Face);
                    if (option == AnchorOption.Smaller) return 1.7f;
                    foreach (float s in new[] { -1.1f, 1.1f }) b.Add(PropKind.NightTable, f.P(s, PropFootprints.BackOf(PropKind.NightTable)), f.Face);
                    if (Chance(0.5)) b.Item(f.P(Chance(0.5) ? -1.1f : 1.1f, PropFootprints.BackOf(PropKind.NightTable), 0.56f));
                    return 2.75f;
                }
                case (RoomType.Living, AnchorOption.Biggest):
                case (RoomType.Living, AnchorOption.Smaller):
                    // the sofa against the wall (and its coffee table in front of it)
                    b.Add(PropKind.Sofa, f.P(0, PropFootprints.BackOf(PropKind.Sofa)), f.Face);
                    if (option == AnchorOption.Biggest) b.Add(PropKind.CoffeeTable, f.P(0, PropFootprints.BackOf(PropKind.Sofa) * 2f + 0.62f), f.Face);
                    return 2.3f;
                case (RoomType.Bathroom, AnchorOption.Bath): return Single(PropKind.Bathtub, 1.75f);
                case (RoomType.Bathroom, AnchorOption.ToiletBasin):
                    b.Add(PropKind.HomeToilet, f.P(-0.42f, PropFootprints.BackOf(PropKind.HomeToilet)), f.Face);
                    b.Add(PropKind.BathVanity, f.P(0.36f, PropFootprints.BackOf(PropKind.BathVanity)), f.Face);
                    return 1.35f;
                case (RoomType.FlatHall, AnchorOption.Biggest):
                    // the shoe cabinet under the coat hooks, a mirror's worth of wall beside
                    b.Add(PropKind.ShoeCabinet, f.P(-0.55f, PropFootprints.BackOf(PropKind.ShoeCabinet)), f.Face);
                    b.Add(PropKind.HallHooks, f.P(0.55f, PropFootprints.BackOf(PropKind.HallHooks)), f.Face, solid: false);
                    return 2.1f;
                case (RoomType.FlatHall, AnchorOption.Smaller): return Single(PropKind.ShoeCabinet, 0.95f); // a hallway of doors: the shoe cabinet alone
                case (RoomType.Infirmary, AnchorOption.Biggest): { float w = Along(PropKind.HospitalBed); b.Item(f.P(0, 0.5f, 0.66f)); return w; }
                case (RoomType.Infirmary, AnchorOption.Smaller): { Single(PropKind.MedicineCabinet, 0.95f); b.Item(f.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                case (RoomType.Infirmary, AnchorOption.Smallest): return Out(PropKind.PrivacyScreen, 0.3f, 1.65f);
                case (RoomType.Lounge, AnchorOption.StaffDesk):
                    b.Add(PropKind.Desk, f.P(0, 0.4f + WallGap), f.Face);
                    b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                    return 1.65f;
                // the signature pieces (Signature): compact, against a wall
                case (RoomType.Office, AnchorOption.Signature):
                case (RoomType.Office, AnchorOption.Signature + 1):
                case (RoomType.OpenSpace, AnchorOption.Signature + 1):
                    b.Add(PropKind.Desk, f.P(0, 0.4f + WallGap), f.Face);
                    b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                    b.Item(f.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f));
                    if (option != AnchorOption.Signature) return 1.65f;
                    b.Add(PropKind.FilePedestal, f.P(1.05f, PropFootprints.BackOf(PropKind.FilePedestal)), f.Face);
                    return 2.55f;
                case (RoomType.OpenSpace, AnchorOption.Signature):
                    foreach (float u in new[] { -0.82f, 0.82f })
                    {
                        b.Add(PropKind.Desk, f.P(u, 0.4f + WallGap), f.Face);
                        b.Add(PropKind.Chair, f.P(u, 1.2f), f.Back);
                    }
                    b.Item(f.P(R(-1.2f, 1.2f), 0.5f, DeskTop + 0.005f));
                    return 3.3f;
                case (RoomType.OpenSpace, AnchorOption.Signature + 2):
                    Single(PropKind.StandingDesk, 1.45f);
                    b.Item(f.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.StandingDesk), 1.105f));
                    return 1.45f;
                case (RoomType.Server, AnchorOption.Signature):
                    for (int i = -1; i <= 1; i++) b.Add(PropKind.ServerRack, f.P(i * 0.72f, PropFootprints.BackOf(PropKind.ServerRack)), f.Face);
                    return 2.2f;
                case (RoomType.Server, AnchorOption.Signature + 1): return WallFill.Row(f, b, PropKind.ServerRack, 2, 0.72f);
                case (RoomType.Server, AnchorOption.Signature + 2): return WallFill.Row(f, b, PropKind.NetworkCabinet, 2, 0.62f);
                case (RoomType.Meeting, AnchorOption.Signature):
                case (RoomType.Meeting, AnchorOption.Signature + 1):
                    // a small table against the wall, two chairs on the room side (or one)
                    b.Add(PropKind.RoundTable, f.P(0, 0.5f + WallGap), 0);
                    if (option == AnchorOption.Signature) { b.Add(PropKind.Chair, f.P(-0.35f, 1.3f), f.Back); b.Add(PropKind.Chair, f.P(0.35f, 1.3f), f.Back); }
                    else b.Add(PropKind.Chair, f.P(0, 1.3f), f.Back);
                    b.Item(f.P(0, 0.5f + WallGap, 0.76f));
                    return 1.25f;
                case (RoomType.Lab, AnchorOption.Signature):
                    b.Add(PropKind.WorkTable, f.P(0, PropFootprints.BackOf(PropKind.WorkTable)), f.Face);
                    b.Add(PropKind.Chair, f.P(0, 1.2f), f.Back);
                    b.Item(f.P(R(-0.5f, 0.5f), PropFootprints.BackOf(PropKind.WorkTable), DeskTop + 0.005f));
                    return 1.65f;
                case (RoomType.Lab, AnchorOption.Signature + 1): return Single(PropKind.WorkTable, 1.65f);
                case (RoomType.Office, AnchorOption.Signature + 2): b.Item(f.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f)); return Single(PropKind.Desk, 1.65f);
                case (RoomType.Infirmary, AnchorOption.Signature): return Along(PropKind.ExamTable);
                case (RoomType.GameRoom, AnchorOption.Biggest): return WallFill.Row(f, b, PropKind.ArcadeMachine, 2, 0.8f);
                case (RoomType.GameRoom, AnchorOption.Smaller): return Single(PropKind.ArcadeMachine, 0.8f);
                case (RoomType.GameRoom, AnchorOption.Smallest): { b.Add(PropKind.DartBoard, f.P(0, PropFootprints.BackOf(PropKind.DartBoard)), f.Face, solid: false); return 0.65f; }
            }
            return 0f;
        }
    }
}
