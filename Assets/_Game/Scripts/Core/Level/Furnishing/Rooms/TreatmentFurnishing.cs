using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A general hospital's treatment rooms by what each is (<see cref="TreatmentKind"/>): the examination room, the procedure
    /// room, the infusion room. Their own pieces first (<see cref="AnchorPlacer"/>, TreatmentRoom), the walls take the rest:
    /// what a nurse reaches for there — carts, cupboards, the light box, monitors — and no ward beds (a treatment room is not
    /// a patient room; the office's first-aid room stood here, with two beds and little else).
    /// </summary>
    internal sealed class TreatmentFurnishing : RoomFurnishing
    {
        public TreatmentFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll) => Treatment switch
        {
            TreatmentKind.Examination => ExaminationWall(room, s, roll),
            TreatmentKind.Procedure => ProcedureWall(s, roll),
            _ => InfusionWall(s, roll),
        };

        // (one of each a room: a treatment room is known by having what it needs, not three monitors in a row — a roll
        // whose piece already stands falls through to the next; nothing left, a bare stretch of wall)
        float ExaminationWall(PlanRoom room, GroupSpot s, int roll)
        {
            if (roll < 14 && Has(PropKind.MedicineCabinet) == 0) return Cupboard(s);
            if (roll < 24 && Has(PropKind.GuestChair) < 3) return s.Row(PropKind.GuestChair, 2, 0.65f);
            if (roll < 32 && Has(PropKind.WeighingScale) == 0) return s.Single(PropKind.WeighingScale, 0.45f);
            // (only by those who read bones and heads: it hung in every examination room and said nothing of its doctor)
            if (roll < 42 && (room.Post is RoomPost.Surgeon or RoomPost.Orthopaedist or RoomPost.Neurologist) && Has(PropKind.XrayViewer) == 0) return s.Hung(PropKind.XrayViewer, PropFootprints.FootprintOf(PropKind.XrayViewer).width + 0.1f);
            if (roll < 52 && Has(PropKind.Cabinet) == 0) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 60 && Has(PropKind.SupplyCart) == 0) return SupplyCart(s);
            if (roll < 68 && Has(PropKind.VitalsMonitor) == 0) return s.Single(PropKind.VitalsMonitor, 0.7f);
            if (roll < 76 && Has(PropKind.CoatRack) == 0) return s.Single(PropKind.CoatRack, 0.9f);
            if (roll < 84 && Has(PropKind.HandSanitizer) == 0) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 92 && Has(PropKind.Wheelchair) == 0) return s.Single(PropKind.Wheelchair, 0.75f);
            if (Has(PropKind.LouvredCupboard) == 0) return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
            return 0f;
        }

        float ProcedureWall(GroupSpot s, int roll)
        {
            if (roll < 14 && Has(PropKind.MedicationCart) == 0) { s.Single(PropKind.MedicationCart, 1.05f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicationCart), 1.06f)); return 1.05f; }
            if (roll < 26 && Has(PropKind.SupplyCart) == 0) return SupplyCart(s);
            if (roll < 36 && Has(PropKind.LouvredCupboard) == 0) return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
            if (roll < 46 && Has(PropKind.MedFridge) == 0) return s.Single(PropKind.MedFridge, 0.75f);
            if (roll < 56 && Has(PropKind.LinenCart) == 0) return s.Single(PropKind.LinenCart, 0.75f);
            if (roll < 66 && Has(PropKind.Cabinet) == 0) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 74 && Has(PropKind.DefibCabinet) == 0) return s.Hung(PropKind.DefibCabinet, 0.45f);
            if (roll < 82 && Has(PropKind.HandSanitizer) == 0) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 90 && Has(PropKind.Wheelchair) == 0) return s.Single(PropKind.Wheelchair, 0.75f);
            if (Has(PropKind.VitalsMonitor) == 0) return s.Single(PropKind.VitalsMonitor, 0.7f);
            if (Has(PropKind.Gurney) == 0) return s.Along(PropKind.Gurney);
            return 0f;
        }

        float InfusionWall(GroupSpot s, int roll)
        {
            if (roll < 16 && Has(PropKind.MedFridge) == 0) return s.Single(PropKind.MedFridge, 0.75f);
            if (roll < 30 && Has(PropKind.SupplyCart) == 0) return SupplyCart(s);
            if (roll < 42 && Has(PropKind.GuestChair) < 2) return s.Single(PropKind.GuestChair, 0.7f);
            if (roll < 52 && Has(PropKind.LouvredCupboard) == 0) return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
            if (roll < 62 && Has(PropKind.MagazineRack) == 0) return s.Single(PropKind.MagazineRack, 0.65f);
            if (roll < 70 && Has(PropKind.WaterCooler) == 0) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 80 && Has(PropKind.VitalsMonitor) == 0) return s.Single(PropKind.VitalsMonitor, 0.7f);
            if (roll < 88 && Has(PropKind.HandSanitizer) == 0) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 94 && Has(PropKind.Wheelchair) == 0) return s.Single(PropKind.Wheelchair, 0.75f);
            if (Has(PropKind.Plant) == 0) return s.Single(PropKind.Plant, 0.75f);
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.TreatCouch when Treatment == TreatmentKind.Procedure:
                {
                    // the procedure bay, 3 m of wall: the couch head to the wall, reached from both sides; the monitor at its head
                    // on one side with the drip before it, on the other the doctor's stool and past it the instrument table, its
                    // long side along the couch (free in the middle of the room the group never fitted: these rooms are 3-5 m across)
                    var couch = PropFootprints.FootprintOf(PropKind.ExamTable);
                    float n = couch.height / 2f + WallGap + 0.1f;
                    s.Add(PropKind.VitalsMonitor, s.P(-1.15f, PropFootprints.BackOf(PropKind.VitalsMonitor)), s.Face);
                    s.Add(PropKind.IvStand, s.P(-1.1f, 1.05f), s.Face);
                    s.Add(PropKind.ExamTable, s.P(-0.45f, n), s.Face);
                    s.Add(PropKind.OperatorStool, s.P(0.3f, n + R(-0.2f, 0.3f)), s.AgainstU + R(-20f, 20f));
                    s.Add(PropKind.InstrumentTable, s.P(1.1f, PropFootprints.FootprintOf(PropKind.InstrumentTable).width / 2f + WallGap), s.Face + 90f);
                    s.Item(s.P(-0.45f, n + 0.3f, 0.725f));
                    return 3.0f;
                }
                case AnchorOption.TreatCouch:
                {
                    // the couch bay, 3 m of wall: the monitor on its stand (the doctor's machine) at the couch's head, the couch along the wall with the
                    // doctor's stool before it, the screen out from the wall across its foot end (between it and the rest of the room)
                    var screen = PropFootprints.FootprintOf(PropKind.PrivacyScreen);
                    var beside = HospitalPosts.Bedside(Post);
                    s.Add(beside, s.P(-1.175f, PropFootprints.BackOf(beside)), s.Face);
                    Couch(s, 0.075f);
                    s.Add(PropKind.PrivacyScreen, s.P(1.325f, WallGap + screen.width / 2f), s.Face + 90f);
                    return 3.0f;
                }
                case AnchorOption.TreatDesk:
                case AnchorOption.TreatDeskBare:
                {
                    // the doctor's desk at the wall, the doctor's chair in its knee space, a chair for the patient beside it
                    bool guest = option == AnchorOption.TreatDesk;
                    float u = guest ? -0.35f : 0f;
                    s.Add(PropKind.DoctorDesk, s.P(u, PropFootprints.BackOf(PropKind.DoctorDesk)), s.Face);
                    s.Add(PropKind.Chair, s.P(u - 0.3f, 1.1f), s.Back);
                    s.Item(s.P(u + 0.35f, PropFootprints.BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                    if (guest) s.Add(PropKind.GuestChair, s.P(u + 1.1f, PropFootprints.BackOf(PropKind.GuestChair)), s.Face);
                    return guest ? 2.2f : 1.45f;
                }
                case AnchorOption.TreatCounter:
                case AnchorOption.TreatCounterBare:
                {
                    // the counter with its sink, the glazed cupboard at its end (loot on the top beside the sink, as the intensive care's)
                    bool cupboard = option == AnchorOption.TreatCounter;
                    float half = PropFootprints.FootprintOf(PropKind.IcuWallCounter).width / 2f;
                    float u = cupboard ? -0.5f : 0f;
                    s.Add(PropKind.IcuWallCounter, s.P(u, PropFootprints.BackOf(PropKind.IcuWallCounter)), s.Face);
                    s.Item(s.P(u + R(0.15f, 1.0f), PropFootprints.BackOf(PropKind.IcuWallCounter) + 0.05f, ClinicRooms.IcuCounterTop));
                    if (!cupboard) return half * 2f + 0.05f;
                    s.Add(PropKind.MedicineCabinet, s.P(u + half + 0.5f, PropFootprints.BackOf(PropKind.MedicineCabinet)), s.Face);
                    s.Item(s.P(u + half + 0.5f, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f));
                    return half * 2f + 1.05f;
                }
                case AnchorOption.TreatBasin:
                    s.Add(PropKind.MirrorSink, s.P(-0.22f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                    s.Add(PropKind.HandSanitizer, s.P(0.42f, PropFootprints.BackOf(PropKind.HandSanitizer)), s.Face, solid: false);
                    return 1.2f;
                case AnchorOption.TreatRecliners:
                case AnchorOption.TreatRecliners + 1:
                case AnchorOption.TreatRecliners + 2:
                    return Recliners(s, 3 - (option - AnchorOption.TreatRecliners));
                case AnchorOption.TreatInstruments:
                case AnchorOption.TreatInstrumentsBare:
                {
                    // the instrument table along a wall, the drip stand at its end
                    bool drip = option == AnchorOption.TreatInstruments;
                    float half = PropFootprints.FootprintOf(PropKind.InstrumentTable).width / 2f;
                    float u = drip ? -0.3f : 0f;
                    s.Add(PropKind.InstrumentTable, s.P(u, PropFootprints.BackOf(PropKind.InstrumentTable)), s.Face);
                    if (!drip) return half * 2f + 0.1f;
                    s.Add(PropKind.IvStand, s.P(u + half + 0.35f, PropFootprints.BackOf(PropKind.IvStand)), s.Face);
                    return half * 2f + 0.7f;
                }
                case AnchorOption.TreatCupboard:
                    return Cupboard(s);
                case AnchorOption.TreatCart:
                    // the nurse's computer on wheels, something on its worksurface now and then
                    s.Add(PropKind.ChartingCart, s.P(0, PropFootprints.BackOf(PropKind.ChartingCart)), s.Face);
                    if (Chance(0.7)) s.Item(s.P(R(-0.15f, 0.15f), PropFootprints.BackOf(PropKind.ChartingCart) + 0.02f, ClinicRooms.ChartingCartTop));
                    return PropFootprints.FootprintOf(PropKind.ChartingCart).width + 0.1f;
                case AnchorOption.TreatEnt:
                case AnchorOption.TreatEntBare:
                {
                    // the patient's chair out from the wall (the doctor works round it), the treatment unit at its side, the stool before them
                    var chair = PropFootprints.FootprintOf(PropKind.EntChair);
                    var unit = PropFootprints.FootprintOf(PropKind.EntUnit);
                    bool stool = option == AnchorOption.TreatEnt;
                    float gap = stool ? 0.35f : 0.1f, w = chair.width + gap + unit.width;
                    s.Add(PropKind.EntChair, s.P(-w / 2f + chair.width / 2f, PropFootprints.BackOf(PropKind.EntChair) + (stool ? 0.4f : 0.15f)), s.Face);
                    s.Add(PropKind.EntUnit, s.P(w / 2f - unit.width / 2f, PropFootprints.BackOf(PropKind.EntUnit)), s.Face);
                    if (Chance(0.5)) s.Item(s.P(w / 2f - unit.width / 2f + ClinicRooms.EntUnitLoot.x, PropFootprints.BackOf(PropKind.EntUnit) + ClinicRooms.EntUnitLoot.y, ClinicRooms.EntUnitTop));
                    if (stool) s.Add(PropKind.OperatorStool, s.P(w / 2f - unit.width / 2f - 0.1f, unit.height + 0.45f), s.AgainstU + R(-20f, 20f));
                    return w + 0.1f;
                }
                case >= AnchorOption.PostOwn: return OwnPiece(s, option - AnchorOption.PostOwn);
                case AnchorOption.Signature when Post == RoomPost.Ent: return s.Single(PropKind.EntChair, PropFootprints.FootprintOf(PropKind.EntChair).width + 0.1f);
                case AnchorOption.Signature:
                    // (a room that got none of its own: one recliner, or the couch along a wall)
                    if (Treatment == TreatmentKind.Infusion) return Recliners(s, 1);
                    Couch(s, 0f);
                    return PropFootprints.FootprintOf(PropKind.ExamTable).height + 0.05f;
            }
            return 0f;
        }

        /// <summary>The examination couch along the wall at <paramref name="u"/>, the doctor's stool before it; something on the couch now and then.</summary>
        void Couch(GroupSpot s, float u)
        {
            var couch = PropFootprints.FootprintOf(PropKind.ExamTable);
            s.Add(PropKind.ExamTable, s.P(u, couch.width / 2f + WallGap), s.Face + 90f);
            s.Add(PropKind.OperatorStool, s.P(u + R(-0.3f, 0.3f), couch.width + WallGap + 0.5f), s.Back + R(-25f, 25f));
            if (Chance(0.6)) s.Item(s.P(u, couch.width / 2f + WallGap, 0.725f));
        }

        /// <summary><paramref name="n"/> recliners side by side, backs to the wall, the pump pole by each; the width.</summary>
        float Recliners(GroupSpot s, int n)
        {
            float chair = PropFootprints.FootprintOf(PropKind.PatientRecliner).width, pole = PropFootprints.FootprintOf(PropKind.InfusionPole).width;
            float step = chair + pole + 0.35f, first = -(n - 1) / 2f * step - (pole + 0.05f) / 2f;
            for (int i = 0; i < n; i++)
            {
                float u = first + i * step;
                s.Add(PropKind.PatientRecliner, s.P(u, PropFootprints.BackOf(PropKind.PatientRecliner) + 0.15f), s.Face); // (out from the wall: its back tilts)
                s.Add(PropKind.InfusionPole, s.P(u + chair / 2f + pole / 2f + 0.05f, PropFootprints.BackOf(PropKind.InfusionPole) + 0.1f), s.Face + R(-20f, 20f));
            }
            return n * step + 0.05f;
        }

        /// <summary>The glazed medicine cupboard, something on its shelf.</summary>
        float Cupboard(GroupSpot s)
        {
            s.Single(PropKind.MedicineCabinet, 0.95f);
            s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f));
            return 0.95f;
        }

        /// <summary>The wire supply cart, loot on its middle shelf.</summary>
        float SupplyCart(GroupSpot s)
        {
            float w = s.Single(PropKind.SupplyCart, PropFootprints.FootprintOf(PropKind.SupplyCart).width + 0.05f);
            s.Item(s.P(R(-0.12f, 0.12f), PropFootprints.BackOf(PropKind.SupplyCart), ClinicRooms.SupplyCartShelf));
            return w;
        }
    }
}
