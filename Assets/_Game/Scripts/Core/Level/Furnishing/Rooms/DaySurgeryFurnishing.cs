using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A dental or eye clinic's theatres and wards (<see cref="HospitalSpecialty"/>): day surgery, no overnight beds. The
    /// dental clinic's theatre is oral surgery (the chair under the theatre lamps, the anaesthesia machine), the eye clinic's
    /// is a cataract theatre (the table with the ophthalmic microscope over its head, the cataract machine beside it, the
    /// surgeon's stool at the head); a ward is the recovery room (a row of recliners, the monitors, a chair for the one
    /// who takes the patient home).
    /// </summary>
    internal sealed class DaySurgeryFurnishing : RoomFurnishing
    {
        public DaySurgeryFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll) => room.Type == RoomType.Ward ? RecoveryWall(s, roll) : TheatreWall(s, roll);

        float TheatreWall(GroupSpot s, int roll)
        {
            if (roll < 28) return s.Single(PropKind.ScrubSink, 1.6f);
            if (roll < 50) { s.Single(PropKind.MedicationCart, 1.05f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
            if (roll < 70) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 80 && Eye) return s.Single(PropKind.MedWorkstation, 0.85f); // (the biometry read before the lens goes in)
            if (roll < 88) return s.Single(PropKind.LinenCart, 0.75f);
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        float RecoveryWall(GroupSpot s, int roll)
        {
            // (a few of each, by the recliners: six monitors in a row round an empty floor read as a store)
            int seats = Mathf.Max(1, Has(PropKind.RecoveryRecliner));
            if (roll < 22) return Has(PropKind.GuestChair) <= seats ? s.Single(PropKind.GuestChair, 0.7f) : 0f;
            if (roll < 40) return Has(PropKind.VitalsMonitor) < (seats + 1) / 2 ? s.Single(PropKind.VitalsMonitor, 0.7f) : 0f;
            if (roll < 56) return Has(PropKind.LouvredCupboard) < 2 ? s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f) : 0f;
            if (roll < 68) return Has(PropKind.IvStand) < seats ? s.Single(PropKind.IvStand, 0.5f) : 0f;
            if (roll < 78) return s.Single(PropKind.Wheelchair, 0.75f);
            if (roll < 88) return s.Hung(PropKind.HandSanitizer, 0.3f);
            return s.Single(PropKind.WaterCooler, 0.5f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            if (room.Type != RoomType.Ward || option < AnchorOption.Recliners || option >= AnchorOption.Recliners + 3) return 0f;
            // the recovery room's recliners side by side, backs to the wall: three, two, one; a pump pole between two of them
            int n = 3 - (option - AnchorOption.Recliners);
            float step = PropFootprints.FootprintOf(PropKind.RecoveryRecliner).width + ClinicRooms.ReclinerGap;
            float back = PropFootprints.BackOf(PropKind.RecoveryRecliner);
            for (int i = 0; i < n; i++)
            {
                float u = (i - (n - 1) / 2f) * step;
                s.Add(PropKind.RecoveryRecliner, s.P(u, back), s.Face);
                if (Chance(0.4)) s.Item(s.P(u + ClinicRooms.ReclinerTrayLoot.x, back + ClinicRooms.ReclinerTrayLoot.y, ClinicRooms.ReclinerTrayTop));
            }
            return n * step + 0.05f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            if (room.Type != RoomType.Operating) return;
            if (Dental)
            {
                // oral surgery: the chair lying along the room (its head toward −u), the surgeon's stool at the head, the
                // anaesthesia machine behind it to one side, the instruments and the monitor on the other
                var c = PropFootprints.FootprintOf(PropKind.DentalChair);
                s.Add(PropKind.DentalChair, s.P(0, 0), s.AlongU);
                s.Add(PropKind.OperatorStool, s.P(c.yMin - 0.35f, R(-0.2f, 0.2f)), s.AlongU);
                s.Add(PropKind.AnesthesiaMachine, s.P(c.yMin - 1.1f, -1.1f), s.AlongU); // (behind the stool to one side, its drawers open towards the chair with room to pull them)
                if (BareIsland) return; // (a small theatre: the chair, the stool and the anaesthesia)
                s.Add(PropKind.InstrumentTable, s.P(0.3f, 1.3f), s.Back);
                s.Add(PropKind.VitalsMonitor, s.P(c.yMin - 0.4f, 1.2f), s.Back);
                return;
            }
            // the cataract theatre: the table along the room (its head toward −u), the surgeon's stool at the head, the
            // microscope's base beside the head with its arm over it, the cataract machine on the far side
            var t = PropFootprints.FootprintOf(PropKind.SurgicalTable);
            float head = -t.height / 2f, side = t.width / 2f; // (lying along u its length is the footprint's z, its width across)
            s.Add(PropKind.SurgicalTable, s.P(0, 0), s.AlongU);
            s.Add(PropKind.OperatorStool, s.P(head - 0.35f, R(-0.15f, 0.15f)), s.AlongU);
            // (the base clear of the table's side, the arm over its head: pieces of one group may share their footprints)
            s.Add(PropKind.OphthalmicMicroscope, s.P(head + ClinicRooms.MicroscopeAlong, side + ClinicRooms.MicroscopeOut), s.Back);
            if (BareIsland) return; // (a small theatre: the table, the stool and the microscope)
            s.Add(PropKind.PhacoMachine, s.P(head + 0.5f, -side - 0.4f), s.Face);
            s.Add(PropKind.InstrumentTable, s.P(0.9f, -side - 0.45f), s.Face);
        }
    }
}
