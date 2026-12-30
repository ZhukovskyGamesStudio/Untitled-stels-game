using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>The flat top of a piece of furniture a person can stand on, in the piece's own space (its yaw 0).</summary>
    public readonly struct FootholdTop
    {
        public readonly Rect Area;
        /// <summary>How high over the floor, metres.</summary>
        public readonly float Height;
        public FootholdTop(float x, float z, float width, float depth, float height) { Area = new Rect(x, z, width, depth); Height = height; }
    }

    /// <summary>
    /// Which furniture a player can climb onto (pure): measured on the prefabs' colliders (<c>FootholdTests</c>:
    /// <c>FILTER=Stealth.Tests.FootholdTests.WriteTheTable</c> writes the table, a test holds it to the prefabs).
    /// </summary>
    public static class Footholds
    {
        /// <summary>A top this high over the floor is off it; higher than the second no jump from the floor takes a player (their jump is 1.05 m), metres.</summary>
        public const float Lowest = 0.25f, Highest = 1.0f;
        /// <summary>A top narrower than this holds nobody, metres.</summary>
        public const float Narrowest = 0.35f;

        public static readonly Dictionary<PropKind, FootholdTop> Tops = new()
        {
            [PropKind.Desk] = new(-0.80f, -0.15f, 1.60f, 0.55f, 0.92f),
            [PropKind.Chair] = new(-0.25f, -0.08f, 0.45f, 0.35f, 0.49f),
            [PropKind.MeetingTable] = new(-1.55f, -0.60f, 3.10f, 1.20f, 0.78f),
            [PropKind.KitchenCounter] = new(-1.22f, -0.35f, 2.45f, 0.70f, 0.93f),
            [PropKind.Boxes] = new(-0.32f, -0.23f, 0.55f, 0.55f, 0.90f),
            [PropKind.Sofa] = new(-0.90f, -0.08f, 1.80f, 0.50f, 0.47f),
            [PropKind.RoundTable] = new(-0.40f, -0.35f, 0.80f, 0.70f, 0.76f),
            [PropKind.Armchair] = new(-0.29f, -0.18f, 0.55f, 0.55f, 0.46f),
            [PropKind.CoffeeTable] = new(-0.50f, -0.27f, 1.00f, 0.55f, 0.42f),
            [PropKind.ReceptionDesk] = new(0.30f, -0.35f, 0.85f, 0.55f, 0.92f),
            [PropKind.Pallet] = new(-0.55f, -0.45f, 0.55f, 0.90f, 0.54f),
            [PropKind.WashBasin] = new(-0.20f, -0.21f, 0.40f, 0.45f, 0.85f),
            [PropKind.PingPongTable] = new(-1.37f, -0.77f, 1.35f, 1.55f, 0.76f),
            [PropKind.Safe] = new(-0.31f, -0.35f, 0.70f, 0.60f, 1.00f),
            [PropKind.Terminal] = new(-0.35f, -0.05f, 0.80f, 0.45f, 0.75f),
            [PropKind.Crate] = new(-0.32f, -0.27f, 0.70f, 0.55f, 0.59f),
            [PropKind.MedTable] = new(-0.12f, -0.32f, 0.70f, 0.65f, 0.88f),
            [PropKind.Programmer] = new(-0.99f, -0.30f, 1.95f, 0.35f, 1.00f),
            [PropKind.KitchenSink] = new(-0.60f, -0.31f, 0.50f, 0.60f, 0.92f),
            [PropKind.Bench] = new(-0.80f, -0.20f, 1.60f, 0.40f, 0.45f),
            [PropKind.HospitalBed] = new(-0.42f, -0.27f, 0.85f, 1.20f, 0.66f),
            [PropKind.Hammock] = new(-0.27f, -0.35f, 0.70f, 0.70f, 0.54f),
            [PropKind.ReadingTable] = new(-0.65f, -0.45f, 1.30f, 0.90f, 0.76f),
            [PropKind.Shredder] = new(-0.23f, -0.18f, 0.45f, 0.35f, 0.70f),
            [PropKind.ConsoleDesk] = new(-0.85f, -0.05f, 2.00f, 0.50f, 0.94f),
            [PropKind.MixingDesk] = new(-0.45f, 0.06f, 1.25f, 0.35f, 0.79f),
            [PropKind.PoolTable] = new(-1.10f, 0.10f, 2.35f, 0.50f, 0.80f),
            [PropKind.LabBench] = new(-0.30f, -0.08f, 0.70f, 0.45f, 0.90f),
            [PropKind.FilePedestal] = new(-0.20f, -0.28f, 0.40f, 0.55f, 0.61f),
            [PropKind.SofaPod] = new(-0.80f, -0.10f, 1.60f, 0.50f, 0.42f),
            [PropKind.ExecutiveDesk] = new(-0.90f, -0.45f, 1.40f, 0.90f, 0.76f),
            [PropKind.Credenza] = new(-0.80f, -0.23f, 1.60f, 0.45f, 0.75f),
            [PropKind.GuestChair] = new(-0.24f, -0.12f, 0.45f, 0.35f, 0.47f),
            [PropKind.ConferenceTable] = new(-1.55f, -0.45f, 3.10f, 0.90f, 0.75f),
            [PropKind.AvCredenza] = new(-0.30f, -0.24f, 1.10f, 0.50f, 0.75f),
            [PropKind.MeetingChair] = new(-0.23f, -0.14f, 0.35f, 0.35f, 0.47f),
            [PropKind.DiningTable] = new(-0.80f, -0.45f, 1.60f, 0.90f, 0.75f),
            [PropKind.KitchenIsland] = new(-0.45f, -0.45f, 1.45f, 0.90f, 0.92f),
            [PropKind.Dishwasher] = new(-0.30f, -0.31f, 0.60f, 0.60f, 0.92f),
            [PropKind.RecyclingBins] = new(-0.60f, -0.20f, 0.50f, 0.40f, 0.89f),
            [PropKind.ChangingTable] = new(-0.40f, -0.20f, 0.80f, 0.35f, 0.88f),
            [PropKind.SectionalSofa] = new(-0.85f, -0.45f, 0.50f, 1.00f, 0.46f),
            [PropKind.CorridorBench] = new(-0.70f, -0.22f, 1.40f, 0.45f, 0.45f),
            [PropKind.UpsUnit] = new(-0.25f, -0.41f, 0.50f, 0.80f, 0.98f),
            [PropKind.WorkTable] = new(-0.55f, -0.40f, 1.15f, 0.80f, 0.92f),
            [PropKind.OperatorChair] = new(-0.24f, -0.10f, 0.50f, 0.40f, 0.57f),
            [PropKind.ShoeRack] = new(-0.52f, -0.18f, 1.00f, 0.35f, 0.60f),
            [PropKind.BedsideLocker] = new(-0.22f, -0.21f, 0.44f, 0.42f, 0.86f),
            [PropKind.WardSofa] = new(-0.80f, -0.05f, 1.60f, 0.42f, 0.44f),
            [PropKind.EntChair] = new(-0.22f, -0.20f, 0.45f, 0.40f, 0.56f),
            [PropKind.BabyScale] = new(0.05f, -0.27f, 0.40f, 0.60f, 0.89f),
            [PropKind.ExamTable] = new(-0.30f, -0.50f, 0.60f, 1.35f, 0.76f),
            [PropKind.Wheelchair] = new(-0.17f, -0.25f, 0.35f, 0.45f, 0.52f),
            [PropKind.DoctorDesk] = new(-0.70f, -0.15f, 1.40f, 0.50f, 0.76f),
            [PropKind.Daybed] = new(-0.75f, -0.19f, 1.50f, 0.55f, 0.50f),
            [PropKind.StudyCarrel] = new(-0.45f, -0.10f, 0.90f, 0.45f, 0.76f),
            [PropKind.WingbackChair] = new(-0.25f, -0.15f, 0.50f, 0.50f, 0.48f),
            [PropKind.BookCart] = new(-0.34f, -0.20f, 0.70f, 0.40f, 0.80f),
            [PropKind.RobotTable] = new(0.55f, -0.05f, 0.35f, 0.50f, 0.90f),
            [PropKind.AmpCabinet] = new(-0.36f, -0.20f, 0.70f, 0.40f, 0.68f),
            [PropKind.StudioCouch] = new(-0.85f, -0.10f, 0.55f, 0.50f, 0.46f),
            [PropKind.AirHockey] = new(-1.00f, -0.55f, 2.00f, 1.10f, 0.85f),
            [PropKind.PokerTable] = new(-0.30f, -0.50f, 0.60f, 0.95f, 0.81f),
            [PropKind.Pinball] = new(-0.33f, -0.20f, 0.65f, 0.45f, 0.95f),
            [PropKind.GamingCorner] = new(-0.80f, -0.10f, 0.35f, 0.40f, 0.38f),
            [PropKind.CarParked] = new(-0.70f, -2.19f, 1.40f, 0.75f, 0.92f),
            [PropKind.CarHoodOpen] = new(-0.70f, -2.19f, 1.40f, 0.75f, 0.92f),
            [PropKind.WheelBalancer] = new(-0.48f, -0.22f, 0.65f, 0.50f, 0.89f),
            [PropKind.WeldingCart] = new(-0.18f, -0.22f, 0.40f, 0.50f, 0.51f),
            [PropKind.NurseStationDesk] = new(-1.07f, -0.49f, 2.10f, 0.50f, 0.76f),
            [PropKind.Gurney] = new(-0.28f, -0.17f, 0.60f, 1.10f, 0.73f),
            [PropKind.LinenCart] = new(-0.34f, -0.27f, 0.70f, 0.45f, 0.97f),
            [PropKind.SurgicalTable] = new(-0.27f, -0.68f, 0.50f, 0.60f, 0.85f),
            [PropKind.InstrumentTable] = new(0.31f, -0.32f, 0.60f, 0.65f, 0.90f),
            [PropKind.ScrubSink] = new(-0.70f, -0.13f, 1.40f, 0.35f, 0.69f),
            [PropKind.XrayMachine] = new(-0.11f, 0.77f, 0.70f, 0.70f, 0.74f),
            [PropKind.CtScanner] = new(-0.24f, -0.39f, 0.45f, 1.75f, 0.73f),
            [PropKind.WaitingSeats] = new(-1.12f, -0.15f, 0.45f, 0.40f, 0.46f),
            [PropKind.DoubleBed] = new(-0.75f, -0.07f, 1.50f, 1.00f, 0.54f),
            [PropKind.Dresser] = new(-0.50f, -0.25f, 1.00f, 0.50f, 0.85f),
            [PropKind.WashingMachine] = new(-0.30f, -0.31f, 0.60f, 0.60f, 0.85f),
            [PropKind.ShoeCabinet] = new(-0.45f, -0.16f, 0.90f, 0.35f, 0.95f),
            [PropKind.ClinicBench] = new(-0.45f, -0.13f, 0.95f, 0.50f, 0.90f),
            [PropKind.AutopsyTable] = new(-0.30f, -0.94f, 0.60f, 1.95f, 0.88f),
            [PropKind.BodyTrolley] = new(-0.16f, -0.47f, 0.35f, 0.45f, 0.95f),
            [PropKind.MorgueCounter] = new(-0.50f, -0.30f, 1.65f, 0.60f, 0.89f),
            [PropKind.AutopsyTableCovered] = new(-0.30f, -0.94f, 0.60f, 0.45f, 0.88f),
            [PropKind.BodyTrolleySheet] = new(-0.18f, -0.42f, 0.35f, 0.50f, 0.95f),
            [PropKind.BodyTrolleyEmpty] = new(-0.31f, -0.97f, 0.60f, 1.95f, 0.78f),
            [PropKind.LabIsland] = new(-0.50f, -0.75f, 1.05f, 0.55f, 0.92f),
            [PropKind.PharmacyCounter] = new(-0.85f, -0.38f, 2.05f, 0.75f, 0.95f),
            [PropKind.PharmacyCounterBow] = new(-0.85f, -0.50f, 1.85f, 0.85f, 0.95f),
            [PropKind.PharmacyTable] = new(-0.55f, -0.60f, 1.10f, 1.20f, 0.92f),
            [PropKind.IcuBed] = new(-0.45f, -0.22f, 0.85f, 0.80f, 0.61f),
            [PropKind.PatientRecliner] = new(-0.26f, -0.11f, 0.50f, 0.45f, 0.57f),
            [PropKind.AdvancedPc] = new(-0.75f, -0.10f, 0.90f, 0.45f, 0.90f),
            [PropKind.OverbedTable] = new(-0.41f, -0.22f, 0.75f, 0.40f, 0.90f),
            [PropKind.SortingTable] = new(-0.50f, -0.45f, 0.95f, 0.90f, 0.90f),
            [PropKind.DentalChair] = new(-0.13f, -0.13f, 0.40f, 0.45f, 0.62f),
            [PropKind.DentalReception] = new(-0.90f, -0.36f, 0.60f, 0.35f, 0.74f),
            [PropKind.EyeExamUnit] = new(-0.75f, 0.14f, 0.35f, 0.40f, 0.80f),
            [PropKind.EyeInstrumentTable] = new(-0.50f, -0.34f, 0.60f, 0.50f, 0.75f),
            [PropKind.TrialLensCabinet] = new(-0.45f, -0.15f, 0.70f, 0.40f, 0.85f),
            [PropKind.OpticalReception] = new(-0.95f, -0.38f, 0.95f, 0.45f, 0.74f),
            [PropKind.FittingTable] = new(-0.25f, -0.37f, 0.55f, 0.70f, 0.74f),
            [PropKind.DentalLabBench] = new(-0.20f, -0.27f, 0.40f, 0.65f, 0.90f),
            [PropKind.PlasterUnit] = new(-0.15f, -0.10f, 0.40f, 0.40f, 0.90f),
            [PropKind.GlazingBench] = new(-0.65f, 0.00f, 1.55f, 0.35f, 0.90f),
            [PropKind.OctTable] = new(-0.50f, -0.14f, 0.60f, 0.50f, 0.75f),
            [PropKind.FundusTable] = new(-0.50f, -0.24f, 0.60f, 0.50f, 0.75f),
            [PropKind.RecoveryRecliner] = new(-0.13f, -0.09f, 0.50f, 0.85f, 0.57f),
        };
    }
}
