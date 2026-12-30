using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Whose a hospital's rooms are (<see cref="HospitalPosts"/>): each doctor a speciality, the room furnished for it and named by it.</summary>
    public sealed class HospitalPostsTests
    {
        // both generators: the game builds its hospitals from a brief, the blocks are what is left without it
        static IEnumerable<LevelLayout> Hospitals() => TestHouses.First(HouseKind.Hospital, 20, seed => 1 + seed % 4).Concat(TestHouses.Many(
            TestHouses.FirstKeys(HouseKind.Hospital, 12, seed => 2 + seed % 4).Select(k => new TestHouses.Spec(k.Seed, k.Level, new BuildingSettings { ProgramFirstHospitals = true }))));

        static bool Plated(LevelLayout l, PlanRoom r) => r.Id != l.HiddenRoom && r.Id != l.VaultRoom && r.Claim is not (BriefClaim.MainJob or BriefClaim.Charging);

        static bool General(LevelLayout l) => ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.General;

        [Test]
        public void GeneralPractitionersRepeatAndNoSpecialistDoesBeforeAllHaveCome()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var doctors = HospitalPosts.Doctors(12, new System.Random(seed));
                Assert.AreEqual(4, doctors.Count(p => p == RoomPost.Gp), "every third a general practitioner");
                var others = doctors.Where(p => p != RoomPost.Gp).ToList();
                Assert.AreEqual(others.Count, others.Distinct().Count(), $"{seed}: a speciality twice before all have come");
            }
            Assert.AreEqual(100, HospitalPosts.Doctors(100, new System.Random(1)).Count, "more rooms than specialities");
        }

        [Test]
        public void EveryTreatmentRoomAndOfficeHasItsPost()
        {
            var seen = new HashSet<RoomPost>();
            foreach (var l in Hospitals())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                foreach (var r in l.Rooms)
                {
                    bool room = r.Type is RoomType.Infirmary or RoomType.Office;
                    Assert.AreEqual(room, r.Post != RoomPost.None, $"{name}: room {r.Id}, {r.Type}, {r.Post}");
                    if (!room) continue;
                    seen.Add(r.Post);
                    CollectionAssert.Contains(RoomTitles.All, RoomTitles.NameOf(r.Post), $"{name}: a name for {r.Post}");
                }
                foreach (var one in new[] { RoomPost.HeadDoctor, RoomPost.HeadNurse })
                    Assert.LessOrEqual(l.Rooms.Count(r => r.Post == one), 1, $"{name}: {one}");
                foreach (var r in l.Rooms.Where(r => !Plated(l, r) && r.Post != RoomPost.None))
                    Assert.IsTrue(r.Post is RoomPost.Records or RoomPost.Exam or RoomPost.Dentist or RoomPost.EyeDoctor, $"{name}: room {r.Id} shows no plate and takes the {r.Post}'s place");
                if (!General(l))
                {
                    if (l.Rooms.Any(r => r.Type == RoomType.Office && Plated(l, r))) Assert.IsTrue(l.Rooms.Any(r => r.Type == RoomType.Office && HouseFeatures.Treatment(l, r)), $"{name}: a clinic's consulting room");
                    continue;
                }
                var doctors = l.Rooms.Where(r => Plated(l, r) && System.Array.IndexOf(HospitalPosts.Specialists, r.Post) >= 0).Select(r => r.Post).ToList();
                if (doctors.Distinct().Count() < HospitalPosts.Specialists.Length) Assert.AreEqual(doctors.Distinct().Count(), doctors.Count, $"{name}: a speciality twice before all have come: {string.Join(", ", doctors)}");
                var clinic = l.Rooms.Where(r => r.Type == RoomType.Infirmary && r.Unit == HospitalUnit.Outpatients && Plated(l, r)).ToList();
                if (clinic.Count == 0) continue;
                Assert.IsTrue(clinic.Any(r => r.Post == RoomPost.Gp), $"{name}: a general practitioner");
                Assert.IsFalse(clinic.Any(r => r.Post == RoomPost.Exam), $"{name}: a nameless examination room among the doctors'");
            }
            foreach (var post in HospitalPosts.Specialists) CollectionAssert.Contains(seen, post, "every speciality in some hospital");
        }

        [Test]
        public void ASpecialistsRoomHoldsWhatTheSpecialistWorksWith()
        {
            var rooms = new Dictionary<RoomPost, (int all, int own)>();
            var bare = new List<string>();
            int desks = 0;
            foreach (var l in Hospitals().Where(General))
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Infirmary && Plated(l, r) && System.Array.IndexOf(HospitalPosts.Specialists, r.Post) >= 0))
                {
                    var kinds = l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind).ToList();
                    var beside = HospitalPosts.Bedside(r.Post);
                    var known = r.Post == RoomPost.Ent ? PropKind.EntChair : beside != PropKind.VitalsMonitor ? beside : HospitalPosts.OwnOf(r.Post)[0];
                    bool has = kinds.Contains(known);
                    if (kinds.Contains(PropKind.DoctorDesk)) desks++;
                    var had = rooms.GetValueOrDefault(r.Post);
                    rooms[r.Post] = (had.all + 1, had.own + (has ? 1 : 0));
                    if (!has) bare.Add($"{l.Seed}/{l.LevelIndex} {r.Post} room {r.Id} {r.Bounds.width:0.0}×{r.Bounds.height:0.0} m: {string.Join(", ", kinds.Distinct())}");
                }
            int all = rooms.Values.Sum(v => v.all), own = rooms.Values.Sum(v => v.own);
            Assert.Greater(all, 0, "specialists");
            Assert.GreaterOrEqual(own, all * 0.85f, $"specialists' rooms with the piece they are known by: {own} of {all}; without:\n{string.Join("\n", bare)}");
            foreach (var (post, had) in rooms.Select(p => (p.Key, p.Value)))
                Assert.GreaterOrEqual(had.own, Mathf.Max(1f, had.all * 0.5f), $"{post}: with their piece {had.own} of {had.all}");
            Debug.Log($"[Posts] with a desk {desks}/{all}; {string.Join(", ", rooms.Select(p => $"{p.Key} {p.Value.own}/{p.Value.all}"))}\n{string.Join("\n", bare)}");
        }
    }
}
