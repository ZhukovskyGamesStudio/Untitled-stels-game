using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A hospital's brief, decided from the seed before any geometry (Docs/ProgramFirstGenerator.md, stage 1; user, 2026-12-20):
    /// its size, its departments with their rooms at 1.5 × real size, the floor of each, the order from the entrance, one core
    /// department for every upper floor, the dead parts and the rooms the level names.
    /// </summary>
    public class HouseBriefTests
    {
        const int Seeds = 200;

        static IEnumerable<HouseBrief> Briefs(BuildingSettings building = null)
        {
            building ??= new BuildingSettings();
            for (int seed = 1; seed <= Seeds; seed++) yield return HospitalBrief.Of(seed, building);
        }

        static IEnumerable<BriefRoom> Rooms(HouseBrief b) => b.Departments.SelectMany(d => d.Rooms);

        /// <summary>Everything a brief decided, room by room.</summary>
        static string Dump(HouseBrief b) => b + string.Join("\n", b.Departments.Select(d =>
            $"{d.Order} {d.Unit} f{d.Floor} {d.Danger} {d.Core} {d.CoreShare}: " + string.Join("; ", d.Rooms.Select(r =>
                $"{r.Type} {r.MinArea}/{r.Area}/{r.MaxArea} {r.Depth} {r.Needs} {r.Claim} {r.Landmark} {r.Dead}"))));

        /// <summary>Which department of an upper floor is its core, the first the likeliest (as the brief has it).</summary>
        static readonly HospitalUnit[] CoreOrder =
        {
            HospitalUnit.Theatres, HospitalUnit.IntensiveCare, HospitalUnit.Labs, HospitalUnit.Ward, HospitalUnit.Admin, HospitalUnit.Outpatients,
        };

        [Test]
        public void TheSameSeedGivesTheSameBrief()
        {
            for (int seed = 1; seed <= 20; seed++)
                Assert.AreEqual(Dump(HospitalBrief.Of(seed)), Dump(HospitalBrief.Of(seed)), $"hospital {seed}");
        }

        [Test]
        public void EverySizeComesAndAPlaytestMayForceOne()
        {
            var seen = Briefs().GroupBy(b => b.Size).ToDictionary(g => g.Key, g => g.Count());
            foreach (HospitalSize size in System.Enum.GetValues(typeof(HospitalSize)))
                Assert.Greater(seen.TryGetValue(size, out int n) ? n : 0, Seeds / 10, $"{size} hospitals of {Seeds}");

            var building = new BuildingSettings();
            building.HospitalBrief.ForcedSize = (int)HospitalSize.Large;
            var large = building.HospitalBrief.SpecOf(HospitalSize.Large);
            foreach (var b in Briefs(building).Take(30))
            {
                Assert.AreEqual(HospitalSize.Large, b.Size, $"hospital {b.Seed}");
                Assert.AreEqual(large.Floors, b.Floors, $"hospital {b.Seed}");
            }
        }

        [Test]
        public void TheBuildingIsAsBigAsItsSize()
        {
            var s = new BuildingSettings().HospitalBrief;
            float k = 1f / (1f - s.CirculationShare);
            foreach (var b in Briefs())
            {
                var spec = s.SpecOf(b.Size);
                float building = b.RoomArea * k;
                Assert.That(building, Is.InRange(spec.Area.x - 1f, spec.Area.y + 1f), $"hospital {b.Seed} ({b.Size}): building {building:0} m²");
                Assert.That(b.Departments.Count, Is.InRange(spec.Departments.x, spec.Departments.y), $"hospital {b.Seed} ({b.Size}): departments");
                Assert.AreEqual(spec.Floors, b.Floors, $"hospital {b.Seed} ({b.Size}): floors");
            }
        }

        [Test]
        public void RoomsAreAtTheGameSizeAndNeverTooSmallForTheirFurniture()
        {
            var building = new BuildingSettings();
            var s = building.HospitalBrief;
            foreach (var b in Briefs(building))
                foreach (var r in Rooms(b))
                {
                    string where = $"hospital {b.Seed}: {r}";
                    Assert.That(r.Area, Is.InRange(r.MinArea - 0.01f, r.MaxArea + 0.01f), where);
                    Assert.GreaterOrEqual(r.MinArea, RoomRules.MinArea(r.Type, building.RoomTypeRules) - 0.01f, where);
                    if (r.Landmark != Landmark.None) continue;
                    if (r.Claim is BriefClaim.MainJob or BriefClaim.Charging or BriefClaim.Storage)
                    {
                        // sizes of their own: a vault, a room of docks, a storage room the level steps take
                        var f = new FeatureSettings();
                        if (r.Claim == BriefClaim.MainJob) Assert.That(new[] { r.MinArea, r.MaxArea }, Is.All.InRange(f.HostageMinArea, f.VaultArea.y), where);
                        if (r.Claim == BriefClaim.Charging) Assert.GreaterOrEqual(r.MinArea, new ChargingSettings().MinArea, where);
                        if (r.Claim == BriefClaim.Storage) Assert.LessOrEqual(r.MaxArea, RoomRules.For(RoomType.Storage, building.RoomTypeRules).Area.y, where);
                        continue;
                    }
                    var real = s.RoomOf(r.Type);
                    Assert.GreaterOrEqual(r.MinArea, Mathf.Max(real.Real.x * s.RoomScale, real.FurnishMin) - 0.01f, where);
                    Assert.LessOrEqual(r.MinArea, Mathf.Max(real.Real.z * s.RoomScale, real.FurnishMin, RoomRules.MinArea(r.Type, building.RoomTypeRules)) + 0.01f, where);
                }
            // what the furnishing work found: the pharmacy's stock layout needs 36 m², a theatre's table 38
            Assert.GreaterOrEqual(Briefs().Take(20).SelectMany(Rooms).Where(r => r.Type == RoomType.Pharmacy).Min(r => r.MinArea), 36f);
            Assert.GreaterOrEqual(Briefs().Take(20).SelectMany(Rooms).Where(r => r.Type == RoomType.Operating).Min(r => r.MinArea), 38f);
        }

        [Test]
        public void TheFloorsAreAlikeAndTheTopOneSmaller()
        {
            var s = new BuildingSettings().HospitalBrief;
            foreach (var b in Briefs())
            {
                for (int f = 0; f < b.Floors; f++)
                    Assert.GreaterOrEqual(b.Departments.Count(d => d.Floor == f), f == 0 ? 1 : 2, $"hospital {b.Seed}: departments on floor {f}");
                // the full floors alike; the smaller top one (three floors and more) never fuller, smaller still if its rooms cannot fill it
                var fill = Enumerable.Range(0, b.Floors).Select(f => HospitalBrief.FloorFill(b, f, s)).ToArray();
                var full = b.Floors > 2 ? fill.Take(b.Floors - 1).ToArray() : fill;
                string floors = string.Join(", ", fill.Select(x => x.ToString("0")));
                Assert.LessOrEqual(full.Max() / full.Min(), 1.15f, $"hospital {b.Seed}: floors {floors}");
                if (b.Floors > 2) Assert.LessOrEqual(fill[b.Floors - 1], full.Max() * 1.15f, $"hospital {b.Seed}: floors {floors}");
                if (b.Floors > 2)
                {
                    float lobby = b.Profile.LobbyFront * b.Profile.LobbyDepth;
                    float others = Enumerable.Range(0, b.Floors - 1).Average(f => b.RoomAreaOn(f) + (f == 0 ? lobby : 0f));
                    Assert.LessOrEqual(b.RoomAreaOn(b.Floors - 1), (s.TopFloorShare + 0.1f) * others, $"hospital {b.Seed}: the top floor is not smaller");
                }
            }
        }

        [Test]
        public void ExtraRoomsAreSpreadAndLandmarksAreRoomy()
        {
            foreach (var b in Briefs())
            {
                for (int f = 0; f < b.Floors; f++)
                {
                    var optional = b.Departments.Where(d => d.Floor == f).Select(d => d.Rooms.Count(r => r.Optional)).ToList();
                    Assert.LessOrEqual(optional.Max() - optional.Min(), 4, $"hospital {b.Seed}: floor {f}'s extra rooms on one department ({string.Join(", ", optional)})");
                }
                foreach (var d in b.Departments)
                    Assert.LessOrEqual(d.Rooms.Count(r => r.Optional), Mathf.Max(3, 0.5f * d.Rooms.Count), $"hospital {b.Seed}: {d} is mostly padding");
                // as big as today's plans make them (café and waiting hall 28–86 m², the court 48–120)
                foreach (var r in Rooms(b).Where(r => r.Landmark != Landmark.None))
                    Assert.That(r.Area, r.Landmark == Landmark.Court ? Is.InRange(48f, 120f) : Is.InRange(36f, 86f), $"hospital {b.Seed}: {r}");
            }
        }

        [Test]
        public void TheOrderRunsFromTheLobbyUpTheFloors()
        {
            foreach (var b in Briefs())
            {
                var first = b.Departments[0];
                Assert.AreEqual(HospitalUnit.Outpatients, first.Unit, $"hospital {b.Seed}: the lobby opens into the clinics");
                Assert.AreEqual(0, first.Floor, $"hospital {b.Seed}");
                for (int i = 0; i < b.Departments.Count; i++)
                {
                    Assert.AreEqual(i, b.Departments[i].Order, $"hospital {b.Seed}");
                    if (i > 0) Assert.GreaterOrEqual(b.Departments[i].Floor, b.Departments[i - 1].Floor, $"hospital {b.Seed}: order goes up the floors");
                }
                var services = b.Departments.Single(d => d.Unit == HospitalUnit.Services);
                Assert.AreEqual(0, services.Floor, $"hospital {b.Seed}: the back of the house on the ground floor");
                Assert.AreEqual(b.Departments.Count(d => d.Floor == 0) - 1, services.Order, $"hospital {b.Seed}: the back of the house last on the ground floor");
                foreach (var d in b.Departments.Where(d => d.Unit == HospitalUnit.Theatres))
                    Assert.AreEqual(b.Floors - 1, d.Floor, $"hospital {b.Seed}: theatres on top");
            }
        }

        [Test]
        public void EveryUpperFloorHasOneCoreAndTheLobbyIsLiving()
        {
            var s = new BuildingSettings().HospitalBrief;
            foreach (var b in Briefs())
            {
                Assert.AreEqual(DangerZone.Green, b.Departments[0].Danger, $"hospital {b.Seed}: the clinics round the lobby");
                Assert.AreEqual(1, b.Departments.Count(d => d.Danger == DangerZone.Green), $"hospital {b.Seed}: green departments");
                for (int f = 0; f < b.Floors; f++)
                {
                    Assert.AreEqual(f == 0 ? 0 : 1, b.Departments.Count(d => d.Floor == f && d.Danger == DangerZone.Red), $"hospital {b.Seed}: cores on floor {f}");
                    if (f == 0) continue;
                    var here = b.Departments.Where(d => d.Floor == f).ToList();
                    int Rank(BriefDepartment d) { int i = System.Array.IndexOf(CoreOrder, d.Unit); return i < 0 ? CoreOrder.Length : i; }
                    var expected = here.OrderBy(Rank).ThenBy(d => d.Order).First();
                    Assert.AreSame(expected, here.Single(d => d.Core), $"hospital {b.Seed}: floor {f}'s core is not its first of the core order");
                }
                foreach (var d in b.Departments.Where(d => d.Unit == HospitalUnit.Theatres))
                    Assert.IsTrue(d.Core, $"hospital {b.Seed}: the theatres are no core");
                foreach (var d in b.Departments)
                {
                    Assert.AreEqual(d.Core, d.Danger == DangerZone.Red, $"hospital {b.Seed}: {d}");
                    if (d.Core) Assert.That(d.CoreShare, Is.InRange(s.CoreShare.x, s.CoreShare.y), $"hospital {b.Seed}: {d}");
                    else Assert.AreEqual(0f, d.CoreShare, $"hospital {b.Seed}: {d}");
                }
            }
        }

        [Test]
        public void DeadPartsAreSmallAndHoldNothingTheLevelNeeds()
        {
            var danger = new DangerSettings();
            int withDead = 0;
            foreach (var b in Briefs())
            {
                float dead = Rooms(b).Where(r => r.Dead).Sum(r => r.Area);
                Assert.LessOrEqual(dead, danger.DeadShare * b.RoomArea + 0.01f, $"hospital {b.Seed}: dead {dead:0} m²");
                Assert.LessOrEqual(b.Departments.Count(d => d.DeadRooms > 0), danger.DeadParts, $"hospital {b.Seed}: dead parts");
                foreach (var r in Rooms(b).Where(r => r.Dead))
                    Assert.AreEqual(BriefClaim.None, r.Claim, $"hospital {b.Seed}: {r}");
                foreach (var d in b.Departments.Where(d => d.DeadRooms > 0))
                    Assert.AreNotEqual(DangerZone.Red, d.Danger, $"hospital {b.Seed}: a core with dead rooms");
                if (dead > 0f) withDead++;
            }
            // the settings' chance of a dead part (0.8), give or take
            Assert.That(withDead, Is.InRange(Seeds * (danger.DeadChance - 0.12f), Seeds * (danger.DeadChance + 0.12f)), "hospitals with dead parts");
        }

        [Test]
        public void WithoutZonesTheHouseIsYellowAndStillHasItsJob()
        {
            var danger = new DangerSettings { Enabled = false };
            for (int seed = 1; seed <= 40; seed++)
            {
                var b = HospitalBrief.Of(seed, null, danger);
                Assert.IsTrue(b.Departments.All(d => d.Danger == DangerZone.Yellow && d.CoreShare == 0f), $"hospital {seed}: zones off");
                Assert.IsFalse(Rooms(b).Any(r => r.Dead), $"hospital {seed}: dead rooms with zones off");
                Assert.AreEqual(b.Floors - 1, b.Departments.Count(d => d.Core), $"hospital {seed}: cores");
                Assert.AreEqual(1, b.AllClaimed(BriefClaim.MainJob).Count(), $"hospital {seed}: main job");
                Assert.AreEqual(1, b.AllClaimed(BriefClaim.ControlRoom).Count(), $"hospital {seed}: control room");
                Assert.AreEqual(b.Floors - 1, b.AllClaimed(BriefClaim.Charging).Count(), $"hospital {seed}: charging rooms");
            }
        }

        [Test]
        public void TheRoomsTheLevelNeedsAreNamed()
        {
            foreach (var b in Briefs())
            {
                string name = $"hospital {b.Seed}";
                var entry = b.AllClaimed(BriefClaim.EntryHatch).ToList();
                Assert.AreEqual(1, entry.Count, $"{name}: entry hatch");
                Assert.AreEqual(0, entry[0].department.Floor, $"{name}: entry hatch off the lobby");
                var exit = b.AllClaimed(BriefClaim.Exit).ToList();
                Assert.AreEqual(1, exit.Count, $"{name}: exit");
                Assert.AreEqual(0, exit[0].department.Floor, $"{name}: exit on the ground floor");
                Assert.AreEqual(RoomType.Restroom, exit[0].room.Type, $"{name}: the exit's wet room");
                Assert.AreEqual(1, b.AllClaimed(BriefClaim.Storage).Count(), $"{name}: storage");
                var job = b.AllClaimed(BriefClaim.MainJob).ToList();
                Assert.AreEqual(1, job.Count, $"{name}: main job");
                Assert.AreEqual(DangerZone.Red, job[0].department.Danger, $"{name}: main job in a core");
                var cores = b.Departments.Where(d => d.Danger == DangerZone.Red).ToList();
                foreach (var c in cores)
                    Assert.AreEqual(1, c.Rooms.Count(r => r.Claim == BriefClaim.Charging), $"{name}: charging room in {c}");
                Assert.AreEqual(cores.Count, b.AllClaimed(BriefClaim.Charging).Count(), $"{name}: charging rooms outside cores");
                var control = b.AllClaimed(BriefClaim.ControlRoom).ToList();
                Assert.AreEqual(1, control.Count, $"{name}: control room");
                Assert.AreEqual(DangerZone.Yellow, control[0].department.Danger, $"{name}: the control room where its terminals may stand");
                var hidden = b.AllClaimed(BriefClaim.HiddenRoom).ToList();
                Assert.AreEqual(1, hidden.Count, $"{name}: hidden room");
                Assert.IsFalse(hidden[0].department.Core, $"{name}: hidden room in a core");
                var prison = b.AllClaimed(BriefClaim.Prison).ToList();
                Assert.AreEqual(1, prison.Count, $"{name}: prison");
                Assert.AreEqual(RoomType.Prison, prison[0].room.Type, $"{name}: the prison's type");
                Assert.IsFalse(prison[0].department.Core, $"{name}: the prison in a core");
                Assert.IsFalse(Rooms(b).Any(r => r.Claim != BriefClaim.None && r.Optional), $"{name}: an optional room claimed (Fit may drop it)");
                var firstCore = cores.OrderBy(c => System.Array.IndexOf(CoreOrder, c.Unit)).ThenBy(c => c.Order).First();
                Assert.AreSame(firstCore, job[0].department, $"{name}: main job in the first core");
                var marks = b.AllClaimed(BriefClaim.Landmark).ToList();
                for (int f = 0; f < b.Floors; f++)
                {
                    Assert.AreEqual(1, marks.Count(m => m.department.Floor == f), $"{name}: landmarks on floor {f}");
                    var mark = marks.First(m => m.department.Floor == f);
                    if (b.Departments.Any(d => d.Floor == f && !d.Core))
                        Assert.IsFalse(mark.department.Core, $"{name}: the landmark of floor {f} inside a core");
                }
                Assert.AreEqual(b.Court, marks.Any(m => m.room.Landmark == Landmark.Court && m.department.Floor == 0), $"{name}: the court");
            }
        }

        [Test]
        public void TheBriefIsTheHospitalsCharacter()
        {
            foreach (var b in Briefs())
            {
                var p = HospitalProfile.Of(b.Seed);
                string name = $"hospital {b.Seed} ({p.Character})";
                Assert.AreEqual(p.Character, b.Profile.Character, name);
                Assert.AreEqual(p.Emergency, b.Departments.Any(d => d.Unit == HospitalUnit.Emergency), $"{name}: emergency");
                foreach (var unit in new[] { HospitalUnit.Emergency, HospitalUnit.Theatres, HospitalUnit.IntensiveCare, HospitalUnit.Diagnostics, HospitalUnit.Services })
                    Assert.LessOrEqual(b.Departments.Count(d => d.Unit == unit), 1, $"{name}: {unit} twice");
                var theatres = b.Departments.FirstOrDefault(d => d.Unit == HospitalUnit.Theatres);
                if (theatres != null)
                    Assert.AreEqual(Mathf.Max(1, p.Theatres), theatres.Rooms.Count(r => r.Type == RoomType.Operating && !r.Optional), $"{name}: theatres");
                var diagnostics = b.Departments.First(d => d.Unit == HospitalUnit.Diagnostics);
                Assert.AreEqual(Mathf.Max(1, p.Imaging), diagnostics.Rooms.Count(r => r.Type == RoomType.Imaging && !r.Optional), $"{name}: imaging");
            }
        }

        /// <summary>User, 2026-12-29: a dental or eye clinic has doctors' rooms, not rooms where patients live: no ward, no intensive care, no morgue; it recovers its patients in one room of recliners.</summary>
        [Test]
        public void NobodyLivesInAClinic()
        {
            int clinics = 0;
            foreach (var b in Briefs())
            {
                bool clinic = b.Profile.Character == HospitalCharacter.Clinic;
                int Of(RoomType t) => Rooms(b).Count(r => r.Type == t);
                Assert.AreEqual(clinic ? 0 : 1, Of(RoomType.Morgue), $"hospital {b.Seed} ({b.Profile.Character}): morgues");
                if (!clinic) continue;
                clinics++;
                string name = $"clinic {b.Seed}";
                Assert.AreEqual(0, Of(RoomType.IntensiveCare), $"{name}: intensive care");
                Assert.AreEqual(b.Departments.Count(d => d.Unit == HospitalUnit.Theatres), Of(RoomType.Ward), $"{name}: a recovery room by its theatres, no bedrooms");
                Assert.IsFalse(b.Departments.Any(d => d.Unit is HospitalUnit.Ward or HospitalUnit.IntensiveCare or HospitalUnit.Emergency), $"{name}: a hospital's department");
            }
            Assert.Greater(clinics, Seeds / 4, "clinics");
        }
    }
}
