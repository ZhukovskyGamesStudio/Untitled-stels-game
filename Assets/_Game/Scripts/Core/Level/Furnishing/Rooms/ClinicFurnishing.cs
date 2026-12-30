using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The hospital's rooms: the doctors' offices by their practice (consulting room, records, on-call room), wards, the nurse
    /// station, theatres, the morgue by its layout, imaging.
    /// </summary>
    internal sealed class ClinicFurnishing : RoomFurnishing
    {
        public ClinicFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Office when Clinic && CurrentPractice == Practice.Consulting: return ConsultingRoomWall(room, s, roll);
                case RoomType.Office when Clinic && CurrentPractice == Practice.Records: return RecordsOfficeWall(s, roll);
                case RoomType.Office when Clinic && CurrentPractice == Practice.Desk: return DeskOfficeWall(s, roll);
                case RoomType.Office when Clinic: return OnCallRoomWall(room, s, roll);
                case RoomType.Ward: return WardWall(s, roll);
                case RoomType.NurseStation: return NurseStationWall(s, roll);
                case RoomType.Operating: return OperatingWall(s, roll);
                case RoomType.Morgue: return MorgueWall(room, s, roll);
                case RoomType.Imaging: return ImagingWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.Office: return OfficeAnchor(room, s, option);
                case RoomType.Morgue: return MorgueAnchor(s, option);
                case RoomType.Ward: return WardAnchor(s, option, room.Floor);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.NurseStation: NurseStationIsland(s); return;
                case RoomType.Operating: OperatingIsland(room, s); return;
                case RoomType.Morgue: MorgueIsland(room, s, roll); return;
                case RoomType.Imaging: ImagingIsland(room, s, roll); return;
                case RoomType.Office when Clinic: OfficeIsland(room, s); return;
            }
        }

        float ConsultingRoomWall(PlanRoom room, GroupSpot s, int roll)
        {
            // a doctor's consulting room: the desk and a chair for the patient, the couch, a screen, a basin, the scales
            if (roll < 22)
            {
                s.Add(PropKind.DoctorDesk, s.P(-0.5f, PropFootprints.BackOf(PropKind.DoctorDesk)), s.Face);
                s.Add(PropKind.Chair, s.P(-0.8f, 1.1f), s.Back);
                s.Add(PropKind.GuestChair, s.P(0.6f, PropFootprints.BackOf(PropKind.GuestChair)), s.Face);
                s.Item(s.P(-0.15f, PropFootprints.BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                return s.Clock(2.1f);
            }
            if (roll < 36) { float w = s.Along(PropKind.ExamTable); s.Item(s.P(0, 0.35f + WallGap, 0.725f)); return w; }
            if (roll < 45 && !RoomCounts.ContainsKey(PropKind.PrivacyScreen)) { s.Add(PropKind.PrivacyScreen, s.P(0, 0.35f), s.Face); return 1.65f; }
            if (roll < 56) { s.Single(PropKind.MedicineCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
            if (roll < 64 && !RoomCounts.ContainsKey(PropKind.MirrorSink)) return s.Single(PropKind.MirrorSink, 0.75f); // (one basin, one screen)
            if (roll < 71) return s.Single(PropKind.WeighingScale, 0.45f);
            if (roll < 80) return s.Row(PropKind.GuestChair, 2, 0.65f);
            if (roll < 87) { s.Single(PropKind.FilingCabinet, 0.5f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f)); return 0.5f; }
            if (roll < 93) return s.Single(PropKind.CoatRack, 0.9f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float RecordsOfficeWall(GroupSpot s, int roll)
        {
            // the records office: the computer on wheels, files along the walls, the copier
            if (roll < 14) return s.Single(PropKind.MedWorkstation, 0.85f);
            if (roll < 20) return s.Row(PropKind.GuestChair, 2, 0.65f);
            if (roll < 46) { s.Row(PropKind.FilingCabinet, 3, 0.5f); s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f)); return s.Clock(1.55f); }
            if (roll < 62) { s.Single(PropKind.Shelf, 2.05f); if (Chance(0.6)) s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.Shelf), ShelfLevels[Rng.Next(3)])); return 2.05f; }
            if (roll < 72) { s.Single(PropKind.Copier, 1.0f); s.Item(s.P(0.2f, PropFootprints.BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
            if (roll < 81) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 90) return s.Row(PropKind.GuestChair, 2, 0.65f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float DeskOfficeWall(GroupSpot s, int roll)
        {
            // someone who sees no patients there: files, books, seats for whoever comes in, no couch or basin
            if (roll < 20) { s.Row(PropKind.FilingCabinet, 2, 0.5f); s.Item(s.P(R(-0.2f, 0.2f), PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f)); return s.Clock(1.05f); }
            if (roll < 36) { s.Single(PropKind.Bookshelf, 1.05f); return s.Clock(1.05f); }
            if (roll < 48) return s.Row(PropKind.GuestChair, 2, 0.65f);
            if (roll < 58) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 70) return s.Single(PropKind.Armchair, 0.9f);
            if (roll < 80) return s.Single(PropKind.CoatRack, 0.9f);
            if (roll < 86) return s.Single(PropKind.WaterCooler, 0.4f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float OnCallRoomWall(PlanRoom room, GroupSpot s, int roll)
        {
            // the on-call room: a bed to lie down on, the staff's lockers, an armchair, water
            if (roll < 26)
            {
                s.Add(PropKind.Daybed, s.P(-0.3f, PropFootprints.BackOf(PropKind.Daybed)), s.Face);
                s.Add(PropKind.NightTable, s.P(1.0f, PropFootprints.BackOf(PropKind.NightTable)), s.Face);
                s.Item(s.P(1.0f, PropFootprints.BackOf(PropKind.NightTable), 0.405f));
                return 2.6f;
            }
            if (roll < 46) return s.Row(PropKind.Lockers, 2, 1.05f);
            if (roll < 58) return s.Single(PropKind.Armchair, 0.9f);
            if (roll < 68) return s.Single(PropKind.CoatRack, 0.9f);
            if (roll < 76) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 86) { s.Single(PropKind.Bookshelf, 1.05f); return s.Clock(1.05f); }
            if (roll < 93) return s.Single(PropKind.MirrorSink, 0.75f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float OfficeAnchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                // a hospital's offices (Practice): the doctor's desk with a chair for the patient, the on-call room's bed
                case >= AnchorOption.PostOwn: return OwnPiece(s, option - AnchorOption.PostOwn);
                case >= AnchorOption.Signature when CurrentPractice is Practice.Consulting or Practice.Desk:
                    s.Add(PropKind.DoctorDesk, s.P(0, PropFootprints.BackOf(PropKind.DoctorDesk)), s.Face);
                    s.Add(PropKind.Chair, s.P(-0.3f, 1.1f), s.Back);
                    s.Item(s.P(0.35f, PropFootprints.BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                    if (option != AnchorOption.Signature) return 1.45f;
                    s.Add(PropKind.GuestChair, s.P(1.1f, PropFootprints.BackOf(PropKind.GuestChair)), s.Face);
                    return 2.55f;
                case >= AnchorOption.Signature when CurrentPractice == Practice.Records:
                    // the records office: the computer on wheels by a row of files (no clerk's desk with a PC)
                    // (two cabinets: the cap of drawers a room; the smaller options are the computer alone, then the files alone)
                    if (option == AnchorOption.Signature + 1) return s.Single(PropKind.MedWorkstation, 0.85f);
                    if (option != AnchorOption.Signature) { s.Row(PropKind.FilingCabinet, 2, 0.5f); s.Item(s.P(R(-0.2f, 0.2f), PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f)); return 1.05f; }
                    s.Add(PropKind.MedWorkstation, s.P(-0.6f, PropFootprints.BackOf(PropKind.MedWorkstation)), s.Face);
                    foreach (float u in new[] { 0.2f, 0.7f }) s.Add(PropKind.FilingCabinet, s.P(u, PropFootprints.BackOf(PropKind.FilingCabinet)), s.Face);
                    s.Item(s.P(0.45f, PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f));
                    return 2.0f;
                case >= AnchorOption.Signature when CurrentPractice == Practice.OnCall:
                    s.Add(PropKind.Daybed, s.P(option == AnchorOption.Signature ? -0.3f : 0f, PropFootprints.BackOf(PropKind.Daybed)), s.Face);
                    if (option != AnchorOption.Signature) return 2.05f;
                    s.Add(PropKind.NightTable, s.P(1.0f, PropFootprints.BackOf(PropKind.NightTable)), s.Face);
                    s.Item(s.P(1.0f, PropFootprints.BackOf(PropKind.NightTable), 0.405f));
                    return 2.6f;
            }
            return 0f;
        }

        void OfficeIsland(PlanRoom room, GroupSpot s)
        {
            if (CurrentPractice == Practice.Consulting)
            {   // the examination couch behind its screen
                s.Add(PropKind.ExamTable, s.P(0, 0), s.Face);
                s.Add(PropKind.PrivacyScreen, s.P(0.75f, 0), s.Face + 90f);
                s.Item(s.P(0, 0.3f, 0.725f));
            }
            else if (CurrentPractice == Practice.Records)
            {   // the sorting table in the middle: files are laid out on it, a chair at either side
                s.Add(PropKind.ReadingTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Chair, s.P(R(-0.4f, 0.4f), 0.75f), s.Back);
                s.Add(PropKind.Chair, s.P(R(-0.4f, 0.4f), -0.75f), s.Face);
                s.Item(s.P(R(-0.6f, 0.6f), R(-0.15f, 0.15f), 0.765f));
            }
            else
            {   // the on-call room: two armchairs at a low table
                s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Armchair, s.P(0, 0.85f), s.Back);
                s.Add(PropKind.Armchair, s.P(0, -0.85f), s.Face);
                s.Item(s.P(0, 0, 0.42f));
            }
        }

        /// <summary>
        /// What stands along a ward's walls besides its bays: a few of each, by the beds (a row of the same monitors and chairs
        /// round an empty floor read as a store); 0: the wall stays bare there, for its pictures.
        /// </summary>
        float WardWall(GroupSpot s, int roll)
        {
            int beds = Mathf.Max(1, Has(PropKind.HospitalBed));
            if (roll < 16) return Has(PropKind.WardWardrobe) < Mathf.Min(3, beds) ? s.Single(PropKind.WardWardrobe, 0.95f) : 0f;
            if (roll < 32) return Has(PropKind.GuestChair) <= beds ? s.Single(PropKind.GuestChair, 0.7f) : 0f;
            if (roll < 44) return Has(PropKind.VitalsMonitor) < (beds + 1) / 2 ? s.Single(PropKind.VitalsMonitor, 0.7f) : 0f;
            if (roll < 54) return Has(PropKind.HandSanitizer) < 1 ? s.Hung(PropKind.HandSanitizer, 0.3f) : 0f;
            if (roll < 62) return s.Single(PropKind.Wheelchair, 0.75f);
            if (roll < 72) return Has(PropKind.IvStand) < beds ? s.Single(PropKind.IvStand, 0.5f) : 0f;
            if (roll < 82) return Has(PropKind.LinenCart) < 1 ? s.Single(PropKind.LinenCart, 0.75f) : 0f;
            if (roll < 92) return Has(PropKind.LouvredCupboard) < 1 ? s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f) : 0f;
            return 0f;
        }

        float WardAnchor(GroupSpot s, int option, int floor)
        {
            switch (option)
            {
                case AnchorOption.WardThree:
                case AnchorOption.WardTwo:
                case AnchorOption.WardOne:
                {
                    int bays = 3 - (option - AnchorOption.WardThree);
                    // (the anchor pass moves the group half its width on from the spot: the wall units are looked for where they will hang)
                    if (!BaysUnderWindows && Windows != null)
                        for (int i = 0; i < bays; i++)
                            if (Windows[floor].Overlaps(PropFootprints.FootAt(PropKind.WardHeadwall, s.P((i + 0.5f) * ClinicRooms.WardBay, PropFootprints.BackOf(PropKind.WardHeadwall)), s.Face))) return -1f; // (not at this spot)
                    for (int i = 0; i < bays; i++) WardBay(s, (i - (bays - 1) / 2f) * ClinicRooms.WardBay);
                    return bays * ClinicRooms.WardBay;
                }
                case AnchorOption.WardBare:
                    // a ward with doors in three walls: the bed and a short headwall alone, near the wall (without it the room was no ward: 14 % of them)
                    s.Add(PropKind.HospitalBed, s.P(0f, PropFootprints.BackOf(PropKind.HospitalBed) + 0.3f), s.Face);
                    s.Add(PropKind.BedHeadwall, s.P(0f, PropFootprints.BackOf(PropKind.BedHeadwall)), s.Face, solid: false);
                    return PropFootprints.FootprintOf(PropKind.HospitalBed).width + 0.1f;
                case AnchorOption.WardSofa:
                    return s.Single(PropKind.WardSofa, PropFootprints.FootprintOf(PropKind.WardSofa).width + 0.1f);
                case AnchorOption.WardWardrobe:
                    return s.Single(PropKind.WardWardrobe, 0.95f);
            }
            return 0f;
        }

        /// <summary>
        /// One bed bay round u: its length of wall unit; the bed to one side of it under the lamp, the curtain on that side
        /// (one in three drawn: the beds are what a ward is known by); the locker by the bed's head and a chair beside it.
        /// </summary>
        void WardBay(GroupSpot s, float u)
        {
            float bed = u - 0.45f, n = PropFootprints.BackOf(PropKind.HospitalBed) + 0.2f; // (off the wall unit: the call cord and the gases hang behind its head)
            float side = u + 0.31f, back = PropFootprints.BackOf(PropKind.BedsideLocker) + 0.02f;
            s.Add(PropKind.HospitalBed, s.P(bed, n), s.Face);
            s.Add(PropKind.WardHeadwall, s.P(u, PropFootprints.BackOf(PropKind.WardHeadwall)), s.Face, solid: false);
            s.Add(PropKind.BedsideLocker, s.P(side, back), s.Face);
            s.Add(Chance(1.0 / 3.0) ? PropKind.BedCurtain : PropKind.BedCurtainOpen, s.P(bed - 0.05f, n + 0.05f), s.Face, solid: false);
            if (Chance(0.6)) s.Add(PropKind.GuestChair, s.P(u + 0.87f, PropFootprints.BackOf(PropKind.GuestChair) + 0.02f), s.Face);
            if (Chance(0.4)) s.Item(s.P(bed + 0.1f, n - 0.05f, 0.69f)); // (flat on every bedding)
            if (Chance(0.4)) s.Item(s.P(side, back, 0.87f)); // (inside its lip)
        }

        float NurseStationWall(GroupSpot s, int roll)
        {
            if (roll < 12) return roll < 8 ? ClinicRooms.AdvancedDesk(s, Rng) : s.Single(PropKind.MedWorkstation, 0.85f);
            if (roll < 30) { s.Single(PropKind.MedicationCart, 1.05f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
            if (roll < 50) return s.Single(PropKind.LinenCart, 0.75f);
            if (roll < 70) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 85) return s.Single(PropKind.VitalsMonitor, 0.7f);
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        void NurseStationIsland(GroupSpot s)
        {
            // the counter facing the corridor's way, the nurses' chairs behind, a cart beside
            s.Add(PropKind.NurseStationDesk, s.P(0, 0), s.Face);
            s.Add(PropKind.Chair, s.P(-0.7f, -0.95f), s.Face);
            s.Add(PropKind.Chair, s.P(0.7f, -0.95f), s.Face);
            s.Item(s.P(R(-1f, 1f), -0.1f, 0.765f)); // (on the work top, 0.76, on the nurses' side of the monitors: hospital_ward.py)
        }

        float OperatingWall(GroupSpot s, int roll)
        {
            if (roll < 30) return s.Single(PropKind.ScrubSink, 1.6f);
            if (roll < 55) { s.Single(PropKind.MedicationCart, 1.05f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
            if (roll < 75) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 88) return s.Single(PropKind.LinenCart, 0.75f);
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        void OperatingIsland(PlanRoom room, GroupSpot s)
        {
            // the table under its lamps, the anaesthesia machine at the head, the instruments at the side
            s.Add(PropKind.SurgicalTable, s.P(0, 0), s.AlongU);
            s.Add(PropKind.AnesthesiaMachine, s.P(-2.0f, 0), s.AlongU); // (its drawers open towards the table: room for them before it)
            s.Add(PropKind.InstrumentTable, s.P(0.3f, 1.5f), s.Back);
            s.Add(PropKind.VitalsMonitor, s.P(-1.6f, 1.0f), s.Back);
        }

        float MorgueWall(PlanRoom room, GroupSpot s, int roll)
        {
            // by what the morgue is (MorgueLayoutOf): the suite's counters and sinks, the cold room's parked trolleys,
            // the old morgue's light box; the steel cabinet, the cart and the dispenser in any
            switch (ClinicRooms.MorgueLayoutOf(Layout.Seed))
            {
                case MorgueLayout.Suite:
                    if (roll < 30) return s.Single(PropKind.MorgueCounter, PropFootprints.FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                    if (roll < 45) return s.Single(PropKind.ScrubSink, 1.6f);
                    if (roll < 58) return s.Along(PropKind.BodyTrolleyEmpty);
                    break;
                case MorgueLayout.Cold:
                    if (roll < 22) return s.Along(PropKind.BodyTrolley);
                    if (roll < 40) return s.Along(PropKind.BodyTrolleySheet);
                    if (roll < 55) return s.Single(PropKind.MorgueCounter, PropFootprints.FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                    break;
                default:
                    if (roll < 20) return s.Hung(PropKind.XrayViewer, PropFootprints.FootprintOf(PropKind.XrayViewer).width + 0.1f);
                    if (roll < 38) return s.Single(PropKind.MorgueCounter, PropFootprints.FootprintOf(PropKind.MorgueCounter).width + 0.05f);
                    if (roll < 50) return s.Along(PropKind.BodyTrolleySheet);
                    if (roll < 60) return s.Single(PropKind.ScrubSink, 1.6f);
                    break;
            }
            if (roll < 75) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 88) { s.Single(PropKind.MedicationCart, 1.05f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        float MorgueAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    return s.Single(PropKind.MorgueCooler, PropFootprints.FootprintOf(PropKind.MorgueCooler).width + 0.05f); // (three by three drawers)
                case AnchorOption.Smaller:
                    return s.Single(PropKind.MorgueCoolerSmall, PropFootprints.FootprintOf(PropKind.MorgueCoolerSmall).width + 0.05f);
                case AnchorOption.Smallest:
                    return s.Single(PropKind.AutopsyTable, PropFootprints.FootprintOf(PropKind.AutopsyTable).width + 0.6f); // (its head to the wall, the drain end out)
                case AnchorOption.MorgueCounter:
                    return s.Single(PropKind.MorgueCounter, PropFootprints.FootprintOf(PropKind.MorgueCounter).width + 0.05f);
            }
            return 0f;
        }

        void MorgueIsland(PlanRoom room, GroupSpot s, double roll)
        {
            if (BareIsland) { s.Add(PropKind.AutopsyTable, s.P(0, 0), s.AlongU); return; }
            switch (MorgueKind)
            {
                case MorgueLayout.Suite: // the tables side by side, lengthwise, a walk between them; some under a sheet
                {
                    float half = (MorgueTables - 1) / 2f;
                    for (int i = 0; i < MorgueTables; i++)
                        s.Add(i == 1 || (i == 0 && roll < 0.35) ? PropKind.AutopsyTableCovered : PropKind.AutopsyTable, s.P(0, (i - half) * ClinicRooms.MorgueTableStep), s.AlongU);
                    if (MorgueTables == 1) s.Add(PropKind.InstrumentTable, s.P(0.3f, 1.0f), s.Back); // (a row: the tables alone, the walks between them)
                    break;
                }
                case MorgueLayout.Cold: // a row of trolleys side by side: bagged, sheeted, empty
                {
                    PropKind[] kinds = { PropKind.BodyTrolley, PropKind.BodyTrolleySheet, PropKind.BodyTrolleyEmpty };
                    int n = MorgueTables, first = (int)(roll * 3) % 3;
                    for (int i = 0; i < n; i++) s.Add(kinds[(first + i) % 3], s.P(0, (i - (n - 1) / 2f) * 0.95f), s.AlongU);
                    break;
                }
                default: // the steel table (bare, or a body under a sheet), the instrument table, a sheeted trolley in a big room
                    s.Add(roll < 0.5 ? PropKind.AutopsyTableCovered : PropKind.AutopsyTable, s.P(0, 0), s.AlongU);
                    s.Add(PropKind.InstrumentTable, s.P(0.3f, 1.0f), s.Back);
                    if (room.Area >= 36f && roll > 0.3) s.Add(PropKind.BodyTrolleySheet, s.P(0, -1.2f), s.AlongU);
                    break;
            }
        }

        float ImagingWall(GroupSpot s, int roll)
        {
            // (the operator's computer: one, on wheels or the workstation with its screens on a pole — three office desks with PCs stood here)
            if (roll < 22) return roll < 12 ? ClinicRooms.AdvancedDesk(s, Rng) : s.Single(PropKind.MedWorkstation, 0.85f);
            if (roll < 35) return s.Single(PropKind.GuestChair, 0.7f);
            if (roll < 60) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 80) return s.Single(PropKind.Wheelchair, 0.75f);
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        readonly System.Collections.Generic.Dictionary<int, int> m_ScannerTries = new();

        /// <summary>Spots an imaging room tries its own machine at before it tries the other one at every second spot.</summary>
        const int ScannerTries = 8;

        void ImagingIsland(PlanRoom room, GroupSpot s, double roll)
        {
            // the room's machine (ClinicRooms.ScannerOf: a roll at every spot gave the scanner to every room where the longer
            // X-ray table missed one spot), then the other one at every second spot (a room where neither fits the middle
            // ran out of spots before it came to the other)
            m_ScannerTries.TryGetValue(room.Id, out int tries);
            m_ScannerTries[room.Id] = ++tries;
            bool scanner = ClinicRooms.ScannerOf(Layout.Seed, room);
            bool ct = tries > ScannerTries && tries % 2 == 0 ? !scanner && room.Area >= 30f : scanner;
            s.Add(ct ? PropKind.CtScanner : PropKind.XrayMachine, s.P(0, 0), s.AlongU);
        }
    }
}
