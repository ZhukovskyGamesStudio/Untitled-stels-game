using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// What opens and what must stay in front of it (pure): doors and drawers that swing out, pieces used from the front,
    /// the swing's footprint, which pieces may stand in another's way, and the clashes left in a layout.
    /// </summary>
    public static class PropOpening
    {
        /// <summary>
        /// Furniture whose doors or drawers open for real (Items.Storage on its prefab: checked by a test), at its front
        /// (the model's +Z).
        /// </summary>
        public static readonly HashSet<PropKind> Opens = new()
        {
            PropKind.Cabinet, PropKind.Lockers, PropKind.KitchenCounter, PropKind.Fridge, PropKind.TvStand,
            PropKind.WallCabinet, PropKind.MedicineCabinet, PropKind.PartsCabinet, PropKind.MailShelf, PropKind.PantryCabinet,
            PropKind.Wardrobe, PropKind.Dresser, PropKind.ShoeCabinet,
            PropKind.KitchenSink, PropKind.BathVanity, PropKind.MirrorSink, PropKind.Dishwasher, PropKind.DoubleSink, PropKind.Credenza, PropKind.AvCredenza,
            PropKind.FilingCabinet, PropKind.FilePedestal, PropKind.ExecutiveDesk, PropKind.NightTable,
            PropKind.Desk, PropKind.ReceptionDesk, PropKind.ToiletStall, PropKind.Safe,
            PropKind.DoctorDesk, PropKind.NurseStationDesk, PropKind.AnesthesiaMachine, PropKind.MedicationCart, PropKind.MedWorkstation,
            PropKind.FumeHood, PropKind.GamingCorner, PropKind.Stove, PropKind.Microwave, PropKind.WashingMachine, PropKind.KitchenIsland,
            PropKind.ClinicBench, PropKind.MedFridge, // (2026-12-04 play: they looked like storage and did not open)
            PropKind.MorgueCooler, PropKind.MorgueCoolerSmall, PropKind.LabFreezer, PropKind.DrugDispenser, PropKind.LouvredCupboard, PropKind.AdvancedPc,
            PropKind.IcuCrashCart,
            // (2026-12-14 play: the new hospital rooms' casework showed doors and drawers that did not open)
            PropKind.DentalCounter, PropKind.DentalCart, PropKind.DentalReception, PropKind.DentalLabBench, PropKind.PlasterUnit,
            PropKind.OpticalReception, PropKind.TrialLensCabinet, PropKind.GlazingBench, PropKind.LensEdger,
            PropKind.ReagentShelf, PropKind.LabIsland, PropKind.IcuWallCounter, PropKind.MicroficheDesk,
            PropKind.PharmacyCounter, PropKind.PharmacyCounterBow, PropKind.PharmacyTable, PropKind.PharmacyShelfWood,
        };

        /// <summary>Of <see cref="Opens"/>: those whose drawers face the back (the model's −Z: the reception desk's, the receptionist's side).</summary>
        public static readonly HashSet<PropKind> OpensAtBack = new()
        {
            PropKind.ReceptionDesk, PropKind.NurseStationDesk, PropKind.KitchenIsland,
            PropKind.DentalReception, PropKind.OpticalReception, PropKind.PharmacyCounter, PropKind.PharmacyCounterBow, PropKind.PharmacyTable, // (the staff's side)
        };

        /// <summary>Standing pieces with a face to be seen (their front, the model's +Z): it keeps a strip of floor clear before it, like a cupboard's doors.</summary>
        public static readonly HashSet<PropKind> Faced = new()
        {
            PropKind.LogoTotem, PropKind.InfoKiosk, PropKind.DirectoryBoard, PropKind.Flipchart, PropKind.MobileWhiteboard, PropKind.MapBoard,
            PropKind.VendingMachine, PropKind.Jukebox, PropKind.DisplayCase, PropKind.MagazineRack,
        };

        /// <summary>The piece keeps the floor before its front clear: it opens there, or it is looked at from there.</summary>
        public static bool NeedsFront(PropKind k) => Opens.Contains(k) || Faced.Contains(k);

        /// <summary>Things one shoves aside to get at a door or a drawer: they may stand in front of it (not an armchair: a
        /// row of them in front of a cupboard read as the cupboard opening into them; not a wheelchair either — a vanity's
        /// door swung right through one parked before it).</summary>
        static readonly HashSet<PropKind> Shoved = new()
        {
            PropKind.Chair, PropKind.MeetingChair, PropKind.OperatorChair, PropKind.BarStool,
            PropKind.TrashBin, PropKind.PaperBin, PropKind.SanitaryBin,
        };

        /// <summary>
        /// How far a piece opens in front of itself, metres: a drawer's travel (Items.StorageMath.DrawerTravel 0.38) and a
        /// narrow door's leaf with a little to spare; the wide leaves of a wardrobe, a fridge, a pantry and lockers reach further.
        /// </summary>
        public static float OpenReach(PropKind k) =>
            k is PropKind.ToiletStall ? 0.62f :
            k is PropKind.Wardrobe or PropKind.Fridge or PropKind.MedFridge or PropKind.PantryCabinet or PropKind.Lockers or PropKind.Safe or
                PropKind.MorgueCooler or PropKind.MorgueCoolerSmall or PropKind.LabFreezer or PropKind.LouvredCupboard or PropKind.ReagentShelf or PropKind.PharmacyShelfWood or PropKind.LensEdger ? 0.55f :
            k is PropKind.DrugDispenser ? 0.75f : // (its cabinet's one wide door)
            Faced.Contains(k) ? 0.7f : 0.45f;

        /// <summary>The strip of floor a placed piece opens into (world x/z): as wide as the piece, <see cref="OpenReach"/> deep in front of it (behind it: <see cref="OpensAtBack"/>).</summary>
        public static Rect SwingAt(PropKind k, Vector3 p, float yaw)
        {
            var r = PropFootprints.FootprintOf(k);
            const float side = 0.03f; // (neighbours along one wall touch: their strips do not overlap)
            if (OpensAtBack.Contains(k)) return PropFootprints.RectAt(Rect.MinMaxRect(r.xMin + side, r.yMin - OpenReach(k), r.xMax - side, r.yMin - 0.01f), p, yaw);
            return PropFootprints.RectAt(Rect.MinMaxRect(r.xMin + side, r.yMax + 0.01f, r.xMax - side, r.yMax + OpenReach(k)), p, yaw);
        }

        /// <summary>The piece hangs on the wall over what stands under it: its doors swing over counters, into tall things only.</summary>
        internal static bool OpensHigh(PropKind k) => PropFootprints.OnWall.Contains(k) || PropFootprints.Hung.Contains(k);

        /// <summary>
        /// A piece of kind <paramref name="other"/> standing in the strip of <paramref name="opener"/> blocks it (pure): not
        /// what is shoved aside, lies flat or sits on a top; a cupboard up on the wall is blocked only by tall things and by
        /// what hangs there too.
        /// </summary>
        public static bool BlocksOpening(PropKind opener, PropKind other)
        {
            if (Shoved.Contains(other)) return false;
            if (other is PropKind.AreaRug or PropKind.BayLines or PropKind.DeskLamp or PropKind.CoffeeMachine or PropKind.Microwave or PropKind.Hatch
                or PropKind.ShaftHatch or PropKind.BedCurtain or PropKind.SurgicalLights or PropKind.IcuBoom) return false;
            bool otherHigh = OpensHigh(other) || PropFootprints.OnWall.Contains(other) || PropFootprints.Hung.Contains(other);
            if (OpensHigh(opener)) return otherHigh || PropFootprints.Tall.Contains(other);
            return !otherHigh;
        }

        /// <summary>The rect is the floor of <paramref name="room"/> on storey <paramref name="floor"/>, <paramref name="margin"/> off its walls' axes (pure).</summary>
        public static bool OnRoomFloor(HousePlan plan, int floor, int room, Rect r, float margin)
        {
            var g = Grow(r, margin);
            const float s = HousePlan.Res * 0.5f;
            bool In(float x, float z)
            {
                var c = HousePlan.CellOf(new Vector2(x, z));
                return plan.KindAt(floor, c.x, c.y) == CellKind.Room && plan.IdAt(floor, c.x, c.y) == room;
            }
            for (float x = g.xMin + 0.01f; x < g.xMax; x += s)
                for (float z = g.yMin + 0.01f; z < g.yMax; z += s)
                    if (!In(x, z)) return false;
            return In(g.xMax - 0.01f, g.yMax - 0.01f) && In(g.xMax - 0.01f, g.yMin + 0.01f) && In(g.xMin + 0.01f, g.yMax - 0.01f);
        }

        /// <summary>
        /// What is wrong with the furniture that opens in a finished house (pure; empty: nothing): a piece whose front is
        /// to a wall (<c>other</c> −1) or whose strip another piece stands in (<c>other</c>: its index in the layout's props).
        /// </summary>
        public static List<(int prop, int other)> OpeningClashes(LevelLayout l)
        {
            var bad = new List<(int, int)>();
            var props = l.Props;
            var floors = new int[props.Count];
            var feet = new Rect[props.Count];
            for (int i = 0; i < props.Count; i++)
            {
                floors[i] = LevelLayout.FloorOf(props[i].Position.y + 0.1f);
                feet[i] = l.KioskTerminals.Contains(i) || l.StorageTerminal == i // a map kiosk or the storage door's access stand in place of a cupboard: a stand, not the desk a terminal usually is
                    ? new Rect(props[i].Position.x - 0.3f, props[i].Position.z - 0.3f, 0.6f, 0.6f)
                    : Scaled(PropFootprints.FootAt(props[i].Kind, props[i].Position, props[i].RotationY), props[i]);
            }
            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                if (!Opens.Contains(p.Kind) || floors[i] < 0) continue;
                var room = l.Plan.RoomAt(new Vector3(p.Position.x, LevelLayout.FloorY(floors[i]) + 0.1f, p.Position.z));
                if (room == null) continue;
                var swing = SwingAt(p.Kind, p.Position, p.RotationY);
                if (!OnRoomFloor(l.Plan, floors[i], room.Id, swing, PropFootprints.WallClear)) { bad.Add((i, -1)); continue; }
                for (int j = 0; j < props.Count; j++)
                {
                    if (j == i || floors[j] != floors[i] || !BlocksOpening(p.Kind, props[j].Kind)) continue;
                    if (feet[j].Overlaps(swing)) { bad.Add((i, j)); break; }
                    // two pieces opening into each other: their strips cross (not two side by side along one wall)
                    if (j > i && Opens.Contains(props[j].Kind) && BlocksOpening(props[j].Kind, p.Kind)
                        && SwingAt(props[j].Kind, props[j].Position, props[j].RotationY).Overlaps(swing)) { bad.Add((i, j)); break; }
                }
            }
            return bad;
        }

        internal static bool BlocksLow(PropKind k) => BlocksOpening(PropKind.Cabinet, k);

        internal static bool BlocksHigh(PropKind k) => BlocksOpening(PropKind.WallCabinet, k);

        /// <summary>A prop's footprint with its own scale (a point of interest shrunk to the piece it replaced).</summary>
        static Rect Scaled(Rect r, PropPlacement p)
        {
            float k = p.Scale > 0f ? p.Scale : 1f;
            if (Mathf.Approximately(k, 1f)) return r;
            var c = r.center;
            return new Rect(c.x - r.width * k / 2f, c.y - r.height * k / 2f, r.width * k, r.height * k);
        }
    }
}
