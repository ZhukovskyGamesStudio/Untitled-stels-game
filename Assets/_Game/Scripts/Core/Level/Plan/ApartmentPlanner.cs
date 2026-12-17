using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The apartment block's plan (<see cref="BuildingSettings.Apartments"/>), laid out like a real one-entrance block: a
    /// short slab, more storeys than other houses and a few flats on each. Everything that runs through the storeys stands
    /// one above the other, as in a real block: one stairwell at the end of the back with its flights stacked floor over
    /// floor (<see cref="Stair.Stacked"/>), and every floor above the ground the same typical floor — the same flats, so
    /// the bathrooms and kitchens (their risers and vent shafts) stack too, and the same doors and crawl ways. On every
    /// floor the landing runs the building's length; two flats at the front, one at the back beside the stairs. The ground
    /// floor keeps the flats that fit under the typical ones; in front of the stairs is the entrance hall (the only way in
    /// from the street) and beside it a store or the caretaker's office. Under the ground floor is the basement (<see cref="HousePlan.Ground"/>), a real block's technical
    /// underground with no flats: the landing's corridor and plant rooms off it (the heating unit with the drain — the entry
    /// hatch —, the water meters, the switchboard); the stairwell and the lift go down into it. A flat is a hallway and a bathroom on the landing's side and its kitchen and rooms by the
    /// windows; flats never open into each other (only crawl ways do), and only the hallway opens onto the landing.
    /// </summary>
    internal static class ApartmentPlanner
    {
        /// <summary>
        /// Depths across the slab, metres, as in a real panel block (the P-44T: a 15–17 m deep body): the flats at the front
        /// (7), the landing (3), the flats, the lift and the stairs at the back (7).
        /// </summary>
        const float FlatDepth = 7f;

        const int LandingDepth = 3;

        /// <summary>The stairwell's width, metres: the two flights side by side (<see cref="StairGeometry"/> lanes, 4 m).</summary>
        const int StairwellWidth = 4;

        /// <summary>A flat's hallway strip (with the bathroom) on the landing's side, cells (3 m: the bathroom's narrow door fits its wall); the rest of its depth (4 m) is its rooms.</summary>
        const int FlatInner = 6;

        /// <summary>The kitchen's width along the facade, cells (3 m: 12 m², a real block's 8–13).</summary>
        const int FlatKitchen = 6;

        /// <summary>A bedroom's width along the facade, cells (3.5 m: 14 m²).</summary>
        const int FlatBedroom = 7;

        /// <summary>The ventilation shaft by each flat's bathroom, cells (1 x 0.5 m), one above the other through every floor.</summary>
        const int ShaftLong = 2, ShaftShort = 1;

        /// <summary>The bathroom's width, cells (3 m: the tub, the basin and the toilet beside the door's swing; our doors are wider than a real block's).</summary>
        const int FlatBath = 6;

        /// <summary>The entrance hall's width at the front, cells (5 m), in front of the stairwell.</summary>
        const int EntranceCells = 10;

        /// <summary>The lift's shaft, metres wide (beside the stairwell, the back band's whole depth: sealed but for its doorway).</summary>
        const int LiftWidth = 3;

        /// <summary>The lift's well, cells deep from the landing (2.5 m): where the cab rides; the shaft behind it is sealed.</summary>
        const int LiftWellCells = 5;

        internal static List<RectInt> ApartmentsMass(PlanContext c, System.Random rng, out string kind)
        {
            int depthCells = Mathf.RoundToInt(FlatDepth * M) * 2 + LandingDepth * M;
            // the back flat from 9 m to 12 m (two rooms: 54–72 m²), the front ones 8 to 9.5 m (48–57 m²)
            int side = 9 + rng.Next(4);
            // a lift beside the stairs: always in a tall block, sometimes in a lower one (its own stream)
            // (its storeys over the basement: the lift never goes down there, HousePlan.Ground)
            int storeys = c.Floors >= 2 ? c.Floors - 1 : c.Floors;
            bool lift = storeys >= c.B.LiftAlwaysFrom || c.Rng(0x11F7).NextDouble() < c.B.LiftChance;
            int liftW = lift ? LiftWidth : 0;
            int width = side + liftW + StairwellWidth;
            int front = Mathf.RoundToInt(FlatDepth * M);
            var a = new ApartmentLayout
            {
                Width = width * M,
                SideLeft = rng.Next(2) == 0,
                Side = side * M,
                Landing = new RectInt(0, front, width * M, LandingDepth * M),
                FrontBand = new RectInt(0, 0, width * M, front),
                BackBand = new RectInt(0, front + LandingDepth * M, width * M, front),
            };
            if (lift) a.Lift = new RectInt(ApX(a, a.Side, liftW * M), a.BackBand.yMin, liftW * M, a.BackBand.height);
            a.Stairwell = new RectInt(ApX(a, a.Side + liftW * M, StairwellWidth * M), a.BackBand.yMin, StairwellWidth * M, a.BackBand.height);
            c.Apartments = a;
            kind = "apartments";
            return new List<RectInt> { new(0, 0, width, depthCells / M) };
        }

        /// <summary>x of a rectangle measured from the back flat's side (mirrors when that flat is at high x).</summary>
        static int ApX(ApartmentLayout a, int x, int w) => a.SideLeft ? x : a.Width - x - w;

        /// <summary>The entrance hall at the front in front of the stairwell; one stairwell, a staircase from every floor in it.</summary>
        internal static void ReserveApartments(PlanContext c)
        {
            var a = c.Apartments;
            c.Lobby = new RectInt(ApX(a, a.Width - EntranceCells, EntranceCells), 0, EntranceCells, a.FrontBand.height);
            // the flights from the back wall towards the landing (Stacked: one above the other), against the end wall
            var corner = new Vector2Int(a.SideLeft ? 1 : -1, 1);
            for (int f = 0; f < c.Floors - 1; f++) c.Halls.Add((f, a.Stairwell, corner));
            if (a.Lift.width > 0) c.Plan.Lifts.Add(new PlanLift { Well = new RectInt(a.Lift.xMin, a.Lift.yMin, a.Lift.width, LiftWellCells), Out = Vector2Int.down });
        }

        /// <summary>
        /// One floor of the block: the landing, then the typical floor's flats — two at the front, one at the back beside
        /// the stairs. On the ground floor the front flat under the stairs' end gives way to the entrance hall, the plant
        /// room and a store.
        /// </summary>
        internal static void ZoneApartments(PlanContext c, int f, List<PlanRegion> regions, int[,] owner, System.Func<RectInt, PlanRegion, int> claim)
        {
            var a = c.Apartments;
            claim(a.Landing, new PlanRegion { Type = RoomType.Corridor, Shape = RoomShape.Corridor, Fixed = true });
            int half = a.Width / 2;
            var frontFar = new RectInt(ApX(a, 0, half), a.FrontBand.yMin, half, a.FrontBand.height);
            var frontNear = new RectInt(ApX(a, half, a.Width - half), a.FrontBand.yMin, a.Width - half, a.FrontBand.height);
            var back = new RectInt(ApX(a, 0, a.Side), a.BackBand.yMin, a.Side, a.BackBand.height);
            if (f < c.Ground) Basement(claim, frontNear, frontFar, back);
            else
            {
                Flat(c, frontFar, true, claim);
                Flat(c, back, false, claim);
            }
            if (f > c.Ground) Flat(c, frontNear, true, claim);
            if (f == c.Ground)
            {
                // beside the entrance hall: the plant room (the drain, the entry hatch) — in the basement, where there is one
                // (then the refuse room there, a real block's chute room: a plant room, never an office the house could make its
                // storage room, StorageRooms)
                bool storage = false;
                if (c.Program != null && c.Ground == 0) foreach (var p in c.Program.Floors[0]) storage |= p.Type == RoomType.Storage && p.Required;
                int rest = frontNear.width - EntranceCells;
                int plantW = c.Ground > 0 ? 0 : rest >= 12 ? 6 : rest;
                if (plantW > 0)
                    claim(new RectInt(ApX(a, half + rest - plantW, plantW), a.FrontBand.yMin, plantW, a.FrontBand.height),
                        new PlanRegion { Type = RoomType.Utility, Shape = RoomShape.Rect, Fixed = true, Typed = true });
                if (rest > plantW)
                    claim(new RectInt(ApX(a, half, rest - plantW), a.FrontBand.yMin, rest - plantW, a.FrontBand.height),
                        new PlanRegion { Type = c.Ground > 0 ? RoomType.Utility : storage ? RoomType.Storage : RoomType.Office, Shape = RoomShape.Rect, Fixed = true, Typed = true });
            }
            RoomTyper.AssignTypes(c, f, regions);
            RoomTyper.Commit(c, f, regions, owner);
            // the lift's shaft: sealed on every floor (nobody's room, nothing placed), its doorway is cut onto the landing
            void Seal(RectInt r)
            {
                for (int x = r.xMin; x < r.xMax; x++)
                    for (int z = r.yMin; z < r.yMax; z++) c.Plan.Set(f, x, z, CellKind.Pocket, -1);
            }
            Seal(a.Lift);
            // the ventilation shafts by the typical floor's bathrooms: through every floor, the ground floor's rooms too
            Seal(Shaft(c, frontFar, true));
            Seal(Shaft(c, frontNear, true));
            Seal(Shaft(c, back, false));
        }

        /// <summary>
        /// The basement under the ground floor: no flats, the landing's corridor as on every floor and a plant room under each
        /// flat, as a real block's technical underground is cut by the walls that carry the flats above (the vent shafts stand
        /// in their corners, as in the bathrooms over them): the heating unit and the drain (the entry hatch,
        /// <see cref="HatchPlacer.EntryHatch"/>, takes the first), the water meters, the switchboard. Plant rooms, not
        /// storerooms: a storage room is the house's one with its workers (<see cref="StorageRooms"/>).
        /// </summary>
        static void Basement(System.Func<RectInt, PlanRegion, int> claim, params RectInt[] under)
        {
            foreach (var r in under)
                claim(r, new PlanRegion { Type = RoomType.Utility, Shape = RoomShape.Rect, Fixed = true, Typed = true });
        }

        /// <summary>Which end of a flat its bathroom is at (the flat's own stream: the same on every floor).</summary>
        static bool BathHigh(PlanContext c, RectInt r, bool front)
        {
            bool roll = c.Rng(0xF1A7, r.xMin * 2 + (front ? 1 : 0)).Next(2) == 0;
            // the back flat's bathroom at its end away from the stairwell (the stairs' approach reaches through that wall)
            return front ? roll : !c.Apartments.SideLeft;
        }

        /// <summary>
        /// A flat's ventilation shaft (cells): a box in its bathroom's outer corner against the landing, beside the neighbour's
        /// — a real block's shafts run beside the bathrooms, floor over floor.
        /// </summary>
        static RectInt Shaft(PlanContext c, RectInt r, bool front)
        {
            bool high = BathHigh(c, r, front);
            int x = high ? r.xMax - ShaftLong : r.xMin; // the bathroom's outer corner against the landing
            int z = front ? r.yMax - ShaftShort : r.yMin;
            return new RectInt(x, z, ShaftLong, ShaftShort);
        }

        /// <summary>
        /// A flat: the hallway and the bathroom along the landing, the kitchen, a bedroom (a wide flat) and the living room
        /// along the facade, the kitchen at the hallway's end away from the bathroom so its door is off the hallway; a narrow
        /// flat is a studio. Which end the bathroom is at follows from the flat's place, not its floor: the flats of every
        /// floor are the same and their bathrooms stack.
        /// </summary>
        internal static void Flat(PlanContext c, RectInt r, bool front, System.Func<RectInt, PlanRegion, int> claim)
        {
            int id = c.Apartments.NextFlat++;
            void Room(RectInt rect, RoomType t) => claim(rect, new PlanRegion { Type = t, Shape = RoomShape.Rect, Fixed = true, Typed = true, Flat = id });
            // the landing is at the band's high z for the front flats, at its low z for the back ones
            int innerZ = front ? r.yMax - FlatInner : r.yMin, outerZ = front ? r.yMin : r.yMin + FlatInner, outerD = r.height - FlatInner;
            bool bathHigh = BathHigh(c, r, front);
            int bath = FlatBath; // (a studio's too: the tub needs the room beside the door's swing)
            int bathX = bathHigh ? r.xMax - bath : r.xMin;
            Room(new RectInt(bathX, innerZ, bath, FlatInner), RoomType.Bathroom);
            Room(new RectInt(bathHigh ? r.xMin : r.xMin + bath, innerZ, r.width - bath, FlatInner), RoomType.FlatHall);
            var rooms = new List<(RoomType type, int w)>();
            if (r.width < 14) rooms.Add((RoomType.Living, r.width));
            else
            {
                rooms.Add((RoomType.Kitchen, FlatKitchen));
                if (r.width >= 20) rooms.Add((RoomType.Bedroom, FlatBedroom));
                int used = 0;
                foreach (var (_, w) in rooms) used += w;
                rooms.Add((RoomType.Living, r.width - used));
            }
            // from the hallway's far end (away from the bathroom): the kitchen first
            int x = bathHigh ? r.xMin : r.xMax;
            foreach (var (type, w) in rooms)
            {
                var rect = bathHigh ? new RectInt(x, outerZ, w, outerD) : new RectInt(x - w, outerZ, w, outerD);
                Room(rect, type);
                x += bathHigh ? w : -w;
            }
        }
    }
}
