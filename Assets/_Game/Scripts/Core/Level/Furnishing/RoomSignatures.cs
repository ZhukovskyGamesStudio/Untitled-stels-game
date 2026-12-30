using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The pieces that make a room what it is: by its type, and in a hospital's office by its practice.
    /// </summary>
    public static class RoomSignatures
    {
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
            [RoomType.Prison] = new[] { PropKind.BunkBed },
        };

        /// <summary>The pieces a consulting room and an on-call room are known by (instead of the office's desks).</summary>
        static readonly PropKind[] ConsultingSignatures = { PropKind.DoctorDesk }, OnCallSignatures = { PropKind.Daybed },
            RecordsSignatures = { PropKind.MedWorkstation, PropKind.FilingCabinet }, DentalSignatures = { PropKind.DentalChair },
            EyeSignatures = { PropKind.EyeExamUnit }, TreatmentSignatures = { PropKind.ExamTable, PropKind.PatientRecliner }, EntSignatures = { PropKind.EntChair }, DentalLabSignatures = { PropKind.DentalLabBench }, OpticalLabSignatures = { PropKind.GlazingBench };

        /// <summary>
        /// The pieces that make this room what it is (pure; null: its type has none): <see cref="Signatures"/> by its type,
        /// in a hospital's office by its practice, in a dental or eye clinic's treatment room and lab by what the clinic is.
        /// </summary>
        public static PropKind[] SignaturesOf(LevelLayout l, PlanRoom room)
        {
            if (!Signatures.TryGetValue(room.Type, out var kinds)) return null;
            if (l.PlanKind == HouseKind.Hospital && room.Type == RoomType.Infirmary)
                return ClinicRooms.SpecialtyOf(l.Seed) switch { HospitalSpecialty.Dental => DentalSignatures, HospitalSpecialty.Eye => EyeSignatures, _ => room.Post == RoomPost.Ent ? EntSignatures : TreatmentSignatures };
            if (l.PlanKind == HouseKind.Hospital && room.Type == RoomType.Lab && ClinicRooms.SpecialtyOf(l.Seed) != HospitalSpecialty.General)
                return ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.Dental ? DentalLabSignatures : OpticalLabSignatures;
            if (l.PlanKind != HouseKind.Hospital || room.Type != RoomType.Office) return kinds;
            return HospitalPosts.PracticeOf(room.Post) switch { Practice.Consulting or Practice.Desk => ConsultingSignatures, Practice.OnCall => OnCallSignatures, _ => RecordsSignatures };
        }
    }
}
