using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A general hospital's shared room types are furnished as a hospital's (2026-12-23: its treatment rooms were the office's
    /// first-aid room, its lounges the office's lounge without the pieces a hospital refuses): treatment rooms by
    /// <see cref="TreatmentKind"/>, lounges by <see cref="ClinicLounge"/>, a sink in every sluice, the drain's plant room a store.
    /// </summary>
    public class HospitalRoomSetTests
    {
        static readonly List<LevelLayout> s_General = new();

        static List<LevelLayout> GeneralHospitals()
        {
            if (s_General.Count > 0) return s_General;
            s_General.AddRange(TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4).Where(l => ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.General).Take(6));
            return s_General;
        }

        static List<PropKind> In(LevelLayout l, PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind).ToList();

        /// <summary>A room some other step took whole (the vault, the robots' docks, the cells): its furniture is that step's.</summary>
        static bool Taken(LevelLayout l, PlanRoom r) => r.Id == l.VaultRoom || r.Id == l.HiddenRoom || l.IsChargingRoom(r.Id) || r.Landmark != Landmark.None;

        [Test]
        public void TreatmentRoomsAreExaminationProcedureAndInfusionRooms()
        {
            var rooms = new Dictionary<TreatmentKind, int>();
            var own = new Dictionary<TreatmentKind, int>();
            var bare = new List<string>();
            foreach (var l in GeneralHospitals())
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Infirmary && !Taken(l, r)))
                {
                    var kinds = In(l, r);
                    var kind = ClinicRooms.TreatmentKindOf(l.Seed, r);
                    Assert.IsFalse(kinds.Contains(PropKind.HospitalBed), $"{l.Seed}/{l.LevelIndex} room {r.Id}: a ward bed in a treatment room ({string.Join(", ", kinds.Distinct())})");
                    rooms[kind] = rooms.GetValueOrDefault(kind) + 1;
                    bool has = kind switch
                    {
                        TreatmentKind.Examination when r.Post == RoomPost.Ent => kinds.Contains(PropKind.EntChair) && kinds.Contains(PropKind.EntUnit),
                        TreatmentKind.Examination => kinds.Contains(PropKind.ExamTable) && kinds.Any(k => k is PropKind.DoctorDesk or PropKind.MirrorSink or PropKind.PrivacyScreen),
                        TreatmentKind.Procedure => kinds.Contains(PropKind.ExamTable) && kinds.Any(k => k is PropKind.InstrumentTable or PropKind.IcuWallCounter),
                        _ => kinds.Contains(PropKind.PatientRecliner) && kinds.Contains(PropKind.InfusionPole),
                    };
                    if (has) own[kind] = own.GetValueOrDefault(kind) + 1;
                    else bare.Add($"{l.Seed}/{l.LevelIndex} {kind} room {r.Id} {r.Bounds.width:0.0}×{r.Bounds.height:0.0} m: {string.Join(", ", kinds.Distinct())}");
                    if (kind == TreatmentKind.Infusion) Assert.GreaterOrEqual(r.Area, ClinicRooms.InfusionArea, "an infusion room's size");
                }
            foreach (TreatmentKind kind in System.Enum.GetValues(typeof(TreatmentKind)))
            {
                Assert.Greater(rooms.GetValueOrDefault(kind), 0, $"{kind} rooms in the test hospitals");
                Assert.GreaterOrEqual(own.GetValueOrDefault(kind), rooms[kind] * 0.7f, $"{kind} rooms with their own pieces: {own.GetValueOrDefault(kind)} of {rooms[kind]}; without:\n{string.Join("\n", bare)}");
            }
        }

        [Test]
        public void ATreatmentRoomsKindComesByTheSeedAndTheRoom()
        {
            var counts = new int[3];
            for (int id = 0; id < 300; id++)
            {
                var big = new PlanRoom { Id = id, Area = 30f, Unit = HospitalUnit.Outpatients };
                var kind = ClinicRooms.TreatmentKindOf(12345, big);
                Assert.AreEqual(kind, ClinicRooms.TreatmentKindOf(12345, big), "the same room, the same kind");
                counts[(int)kind]++;
                var small = new PlanRoom { Id = id, Area = ClinicRooms.InfusionArea - 1f, Unit = HospitalUnit.Ward };
                Assert.AreNotEqual(TreatmentKind.Infusion, ClinicRooms.TreatmentKindOf(12345, small), "no row of recliners in a small room");
                var emergency = new PlanRoom { Id = id, Area = 40f, Unit = HospitalUnit.Emergency };
                Assert.AreNotEqual(TreatmentKind.Infusion, ClinicRooms.TreatmentKindOf(12345, emergency), "no infusion room in the emergency department");
            }
            foreach (int n in counts) Assert.Greater(n, 40, $"each kind comes up: {string.Join(", ", counts)}");
        }

        [Test]
        public void LoungesAreDayRoomsStaffRoomsAndRelativesRooms()
        {
            var rooms = new Dictionary<ClinicLounge, int>();
            var own = new Dictionary<ClinicLounge, int>();
            var bare = new List<string>();
            foreach (var l in GeneralHospitals())
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Lounge && !Taken(l, r)))
                {
                    var kinds = In(l, r);
                    var kind = ClinicRooms.LoungeOf(l.Seed, r);
                    Assert.IsFalse(kinds.Contains(PropKind.PingPongTable), $"{l.Seed}/{l.LevelIndex} room {r.Id}: a ping-pong table in a hospital's lounge");
                    rooms[kind] = rooms.GetValueOrDefault(kind) + 1;
                    bool has = kind switch
                    {
                        ClinicLounge.DayRoom => kinds.Any(k => k is PropKind.TvStand or PropKind.Armchair or PropKind.Sofa),
                        ClinicLounge.StaffRoom => kinds.Any(k => k is PropKind.KitchenSink or PropKind.Lockers or PropKind.DiningTable),
                        _ => kinds.Contains(PropKind.WaitingSeats),
                    };
                    if (has) own[kind] = own.GetValueOrDefault(kind) + 1;
                    else bare.Add($"{l.Seed}/{l.LevelIndex} {kind} room {r.Id} {r.Bounds.width:0.0}×{r.Bounds.height:0.0} m: {string.Join(", ", kinds.Distinct())}");
                }
            int all = rooms.Values.Sum(), good = own.Values.Sum();
            Assert.Greater(all, 0, "lounges in the test hospitals");
            Assert.GreaterOrEqual(good, all * 0.8f, $"lounges with their own pieces: {good} of {all}; without:\n{string.Join("\n", bare)}");
        }

        [Test]
        public void AWardsLoungeIsItsDayRoomTheServicesTheStaffRoom()
        {
            for (int id = 0; id < 50; id++)
            {
                Assert.AreEqual(ClinicLounge.DayRoom, ClinicRooms.LoungeOf(7, new PlanRoom { Id = id, Unit = HospitalUnit.Ward }));
                Assert.AreEqual(ClinicLounge.StaffRoom, ClinicRooms.LoungeOf(7, new PlanRoom { Id = id, Unit = HospitalUnit.Services }));
                Assert.AreNotEqual(ClinicLounge.DayRoom, ClinicRooms.LoungeOf(7, new PlanRoom { Id = id, Unit = HospitalUnit.Outpatients }));
            }
        }

        [Test]
        public void EverySluiceHasItsSink()
        {
            int rooms = 0, sinks = 0;
            foreach (var l in GeneralHospitals())
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.DirtyUtility && !Taken(l, r)))
                {
                    rooms++;
                    if (In(l, r).Contains(PropKind.ScrubSink)) sinks++;
                }
            Assert.Greater(rooms, 0, "dirty utilities in the test hospitals");
            Assert.GreaterOrEqual(sinks, rooms * 0.8f, $"sluices with their sink: {sinks} of {rooms}");
        }

        [Test]
        public void TheDrainsPlantRoomIsAStore()
        {
            int rooms = 0, dressed = 0;
            foreach (var l in GeneralHospitals())
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Utility && !Taken(l, r)))
                {
                    rooms++;
                    if (In(l, r).Count(k => k is not (PropKind.ShaftHatch or PropKind.Hatch)) >= 2) dressed++;
                }
            if (rooms == 0) Assert.Ignore("no plant rooms in the test hospitals");
            Assert.GreaterOrEqual(dressed, rooms * 0.6f, $"plant rooms with a store's things: {dressed} of {rooms}");
        }
    }
}
