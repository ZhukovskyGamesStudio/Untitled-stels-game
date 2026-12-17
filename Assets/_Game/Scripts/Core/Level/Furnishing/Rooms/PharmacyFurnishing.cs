using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's pharmacy by its layout (<see cref="PharmacyLayout"/>): the locked dispensing machine, the shelving with
    /// the counter before it, the stock room's rows of steel shelving and its work table, the automated pharmacy's islands;
    /// its walls lined with shelving, the medicine fridge, carts.
    /// </summary>
    internal sealed class PharmacyFurnishing : RoomFurnishing
    {
        public PharmacyFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            // by what the pharmacy is (PharmacyLayoutOf): the walls lined with its shelving (white, over a wooden base,
            // or grey steel), the medicine fridge, carts, the stock room's boxes, the automated pharmacy's computer
            switch (ClinicRooms.PharmacyLayoutOf(Layout.Seed, room.Id))
            {
                case PharmacyLayout.Stock:
                    if (!RoomCounts.ContainsKey(PropKind.PharmacyTable)) // (the middle took none in a small room: at a wall, its drawers to the room)
                    {
                        s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.PharmacyTable), ClinicRooms.PharmacyTableTop));
                        s.Add(PropKind.PharmacyTable, s.P(0, PropFootprints.BackOf(PropKind.PharmacyTable)), s.Back);
                        return PropFootprints.FootprintOf(PropKind.PharmacyTable).width + 0.1f;
                    }
                    if (roll < 55) return s.Single(PropKind.PharmacySteelShelf, PropFootprints.FootprintOf(PropKind.PharmacySteelShelf).width + 0.02f);
                    if (roll < 66) return s.Single(PropKind.Boxes, 0.9f);
                    break;
                case PharmacyLayout.Automated:
                    if (roll < 55) return s.Single(PropKind.PharmacyShelf, PropFootprints.FootprintOf(PropKind.PharmacyShelf).width + 0.02f);
                    if (roll < 63) return s.Single(PropKind.MedWorkstation, 0.85f);
                    break;
                default:
                {
                    var shelf = ClinicRooms.PharmacyWood(Layout.Seed, room.Id) ? PropKind.PharmacyShelfWood : PropKind.PharmacyShelf;
                    if (roll < 60)
                    {
                        if (shelf == PropKind.PharmacyShelfWood && Chance(0.4)) s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(shelf) + ClinicRooms.WoodShelfLedge, ClinicRooms.WoodShelfTop));
                        return s.Single(shelf, PropFootprints.FootprintOf(shelf).width + 0.02f);
                    }
                    break;
                }
            }
            if (roll < 75) return s.Single(PropKind.MedFridge, 0.75f);
            if (roll < 88) { s.Single(PropKind.MedicationCart, 1.05f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            // the dispensing machine whose cabinet opens with a code (SafeCodes), against a wall
            if (option == AnchorOption.Dispenser) return s.Single(PropKind.DrugDispenser, PropFootprints.FootprintOf(PropKind.DrugDispenser).width + 0.05f);
            // its back wall: shelving units side by side, the counter before them facing the room (its drawers to the
            // staff's aisle, a stool there), something to take on its top
            if (option >= AnchorOption.PharmacyBack && option < AnchorOption.PharmacyBack + 3)
            {
                int units = 3 - (option - AnchorOption.PharmacyBack);
                var shelf = PharmacyWood ? PropKind.PharmacyShelfWood : PropKind.PharmacyShelf;
                var counter = PharmacyWood ? PropKind.PharmacyCounterBow : PropKind.PharmacyCounter;
                float sw = PropFootprints.FootprintOf(shelf).width, depth = PropFootprints.FootprintOf(shelf).height;
                for (int i = 0; i < units; i++) s.Add(shelf, s.P((i - (units - 1) / 2f) * sw, PropFootprints.BackOf(shelf)), s.Face);
                if (PharmacyWood && Chance(0.5)) s.Item(s.P((Rng.Next(units) - (units - 1) / 2f) * sw + R(-0.4f, 0.4f), PropFootprints.BackOf(shelf) + ClinicRooms.WoodShelfLedge, ClinicRooms.WoodShelfTop));
                float v = WallGap + depth + ClinicRooms.CounterAisle - PropFootprints.FootprintOf(counter).yMin;
                s.Add(counter, s.P(0, v), s.Face);
                if (Chance(0.8)) s.Add(PropKind.BarStool, s.P(R(-0.6f, 0.6f), WallGap + depth + ClinicRooms.CounterAisle / 2f), s.Face);
                s.Item(s.P(R(-0.65f, 0.65f), v, ClinicRooms.PharmacyCounterTop));
                return Mathf.Max(units * sw, PropFootprints.FootprintOf(counter).width) + 0.05f;
            }
            // the stock room's rows: two steel units back to back, each facing its aisle, rows side by side along the wall
            if (option >= AnchorOption.StockRows && option < AnchorOption.StockRows + ClinicRooms.StockRowShapes.Length)
            {
                var (rows, units) = ClinicRooms.StockRowShapes[option - AnchorOption.StockRows];
                var k = PropKind.PharmacySteelShelf;
                float w = PropFootprints.FootprintOf(k).width, d = PropFootprints.FootprintOf(k).height, half = (rows - 1) / 2f;
                for (int r = 0; r < rows; r++)
                {
                    float u = (r - half) * ClinicRooms.StockRowStep;
                    for (int m = 0; m < units; m++)
                    {
                        float v = WallGap + w * (m + 0.5f);
                        s.Add(k, s.P(u - d / 2f, v), s.AgainstU);
                        s.Add(k, s.P(u + d / 2f, v), s.AlongU);
                    }
                }
                return (rows - 1) * ClinicRooms.StockRowStep + 2f * d + 0.05f;
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (PharmacyKind)
            {
                case PharmacyLayout.Dispensary: // (no wall took the shelving with the counter: the counter alone, a stool behind it)
                    s.Add(PharmacyWood ? PropKind.PharmacyCounterBow : PropKind.PharmacyCounter, s.P(0, 0), s.Face);
                    if (Chance(0.8)) s.Add(PropKind.BarStool, s.P(R(-0.6f, 0.6f), -0.9f), s.Face); // (this counter only ever stands alone)
                    s.Item(s.P(R(-0.65f, 0.65f), 0, ClinicRooms.PharmacyCounterTop));
                    break;
                case PharmacyLayout.Stock: // the work table piled with packs, a stool at it on the drawers' side and one opposite
                    s.Add(PropKind.PharmacyTable, s.P(0, 0), s.Face);
                    if (!BareIsland)
                    {
                        s.Add(PropKind.BarStool, s.P(R(-0.5f, 0.5f), -1.0f), s.Face);
                        if (Chance(0.6)) s.Add(PropKind.BarStool, s.P(R(-0.6f, 0.6f), 1.0f), s.Back);
                    }
                    s.Item(s.P(R(-0.4f, 0.4f), R(-0.2f, 0.2f), ClinicRooms.PharmacyTableTop));
                    break;
                default: // the shelf islands side by side, lengthwise, an aisle between them
                {
                    int n = BareIsland ? 1 : PharmacyRows;
                    for (int i = 0; i < n; i++) s.Add(PropKind.PharmacyGondola, s.P(0, (i - (n - 1) / 2f) * ClinicRooms.GondolaStep), s.Face);
                    s.Item(s.P(R(-0.6f, 0.6f), (Rng.Next(n) - (n - 1) / 2f) * ClinicRooms.GondolaStep, ClinicRooms.GondolaTop));
                    break;
                }
            }
        }
    }
}
