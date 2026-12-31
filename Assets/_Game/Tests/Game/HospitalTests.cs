using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The hospital is a building of blocks (PlanGenerator.Blocks): wings round courtyards, corridors that turn and cross,
    /// the admissions with X-ray and CT on the ground floor, patient rooms and a nurse station upstairs, the theatres on top.
    /// </summary>
    public class HospitalTests
    {
        static readonly List<LevelLayout> s_Hospitals = new();

        static List<LevelLayout> Hospitals()
        {
            if (s_Hospitals.Count > 0) return s_Hospitals;
            s_Hospitals.AddRange(TestHouses.First(HouseKind.Hospital, 4, seed => 1 + seed % 4));
            return s_Hospitals;
        }

        static readonly List<LevelLayout> s_General = new();

        /// <summary>The first four general hospitals: a dental or eye clinic's lab, imaging, theatres and wards are its own (<see cref="SpecialtyRoomsAreTheClinicsOwn"/>).</summary>
        static List<LevelLayout> GeneralHospitals()
        {
            if (s_General.Count > 0) return s_General;
            s_General.AddRange(TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4).Where(l => ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.General).Take(4));
            return s_General;
        }

        /// <summary>
        /// 2026-12-04 play: the doctor's chair stood before the desk's drawer pedestal — the drawers opened through it, and it
        /// hid their loot. Groups along walls seen from their other side came mirrored (FurnishGeometry.FaceInto); the chair belongs
        /// in the knee space, the model's −X in Unity (its pedestal is at Blender −X, mirrored on import).
        /// </summary>
        [Test]
        public void TheDoctorsChairStandsInTheKneeSpaceNotBeforeTheDrawers()
        {
            int desks = 0;
            foreach (var l in Hospitals())
                foreach (var desk in l.Props.Where(p => p.Kind == PropKind.DoctorDesk))
                {
                    var toLocal = Quaternion.Inverse(Quaternion.Euler(0f, desk.RotationY, 0f));
                    foreach (var chair in l.Props.Where(p => p.Kind == PropKind.Chair))
                    {
                        var at = toLocal * (chair.Position - desk.Position);
                        if (Mathf.Abs(at.y) > 0.5f || at.z < 0.3f || at.z > 1.4f || Mathf.Abs(at.x) > 0.9f) continue; // (not this desk's chair)
                        desks++;
                        Assert.Less(at.x, 0.05f, $"{l.Seed}/{l.LevelIndex}: the chair of the doctor's desk at {desk.Position} stands before its drawers ({at})");
                    }
                }
            Assert.Greater(desks, 0, "no doctor's desk with its chair in the test hospitals");
        }

        [Test]
        public void AWallSeenFromItsOtherSideComesReversed()
        {
            var w = new PlanWall { A = new Vector2(0f, 0f), B = new Vector2(4f, 0f), RoomA = 1, RoomB = 2 };
            var (same, up) = FurnishGeometry.FaceInto(w, (x, z) => z > 0f);
            Assert.AreSame(w, same);
            Assert.AreEqual(Vector3.forward, up);
            var (back, down) = FurnishGeometry.FaceInto(w, (x, z) => z < 0f);
            Assert.AreEqual(Vector3.back, down);
            Assert.AreEqual(new Vector2(4f, 0f), back.A);
            Assert.AreEqual((2, 1), (back.RoomA, back.RoomB));
            var left = new Vector3(-back.Dir.y, 0f, back.Dir.x);
            Assert.AreEqual(down, left, "the normal into the room is to the left of the wall's direction on either side");
            Assert.IsNull(FurnishGeometry.FaceInto(w, (x, z) => false).wall);
        }

        [Test]
        public void TheHospitalHasItsDepartmentsOnCorridorsThatTurn()
        {
            int stations = 0, wardFloors = 0, built = 0, wanted = 0;
            foreach (var l in Hospitals())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                Assert.IsTrue(new[] { "figure8", "comb", "deep", "pinwheel", "campus", "cross", "stagger" }.Contains(l.Mass), $"{name}: {l.Mass}");
                Assert.That(l.Floors, Is.InRange(3, 4), name);
                for (int f = 0; f < l.Floors; f++)
                {
                    var corridor = l.Rooms.Where(r => r.Floor == f && r.Type == RoomType.Corridor).OrderByDescending(r => r.Area).FirstOrDefault();
                    Assert.IsNotNull(corridor, $"{name}: a corridor on floor {f}");
                    Assert.Greater(Mathf.Min(corridor.Bounds.width, corridor.Bounds.height), 8f, $"{name}: it turns (it spreads both ways) on floor {f}");
                }
                Assert.Greater(l.Rooms.Count(r => r.Type == RoomType.Imaging && r.Floor == 0), 0, $"{name}: X-ray and CT on the ground floor");
                Assert.Greater(l.Rooms.Count(r => r.Type == RoomType.Infirmary && r.Floor == 0), 1, $"{name}: examination rooms in the admissions");
                for (int f = 1; f < l.Floors; f++)
                {
                    Assert.GreaterOrEqual(l.Rooms.Count(r => (r.Type == RoomType.Ward || r.Type == RoomType.Prison && l.PrisonFrom == RoomType.Ward) && r.Floor == f), 4, $"{name}: patient rooms on floor {f}");
                    Assert.LessOrEqual(l.Rooms.Count(r => r.Type == RoomType.NurseStation && r.Floor == f), 1, $"{name}: one nurse station at most on floor {f}");
                    stations += l.Rooms.Count(r => r.Type == RoomType.NurseStation && r.Floor == f); wardFloors++;
                }
                // a theatre's one door must not shut a room in: now and then only one fits
                int theatres = l.Rooms.Count(r => r.Type == RoomType.Operating && r.Floor == l.Floors - 1);
                Assert.That(theatres, Is.InRange(1, 4), $"{name}: theatres on the top floor");
                int program = HospitalProfile.Of(l.Seed).Theatres;
                wanted += program;
                built += Mathf.Min(theatres, program);
            }
            Assert.GreaterOrEqual(built, wanted * 0.6f, $"the theatres the hospital's character asks for: {built} of {wanted}");
            Assert.GreaterOrEqual(stations, wardFloors * 0.7f, $"nurse stations on the ward floors: {stations} of {wardFloors}");
        }

        [Test]
        public void PatientRoomsOpenOntoTheCorridorAndTheStationIsOpenToIt()
        {
            int second = 0, all = 0, stations = 0, open = 0;
            foreach (var l in Hospitals())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                foreach (var r in l.Rooms.Where(r => r.Type is RoomType.Ward or RoomType.Operating or RoomType.Imaging))
                {
                    all++;
                    var ways = l.Doorways.Where(d => d.RoomA == r.Id || d.RoomB == r.Id).ToList();
                    // (a building of blocks gives a one-door room a second door where a room behind it would be shut in)
                    if (ways.Count > 1) { second++; continue; }
                    var other = l.Plan.Rooms[ways[0].RoomA == r.Id ? ways[0].RoomB : ways[0].RoomA];
                    if (other.Type != RoomType.Corridor) { second++; continue; }
                    Assert.AreEqual(EdgeType.Door, ways[0].Kind, $"{name}: through a door");
                }
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.NurseStation))
                {
                    stations++;
                    if (l.Doorways.Any(d => (d.RoomA == r.Id || d.RoomB == r.Id) && d.Kind == EdgeType.Open)) open++;
                }
            }
            Assert.GreaterOrEqual(open, stations * 0.7f, $"stations open to their corridor: {open} of {stations}");
            Assert.LessOrEqual(second, all / 3, $"one-door rooms with a second door or off the corridor: {second} of {all}");
        }

        [Test]
        public void TheRoomsAreFurnishedAsAHospital()
        {
            int scanners = 0, rooms = 0, counters = 0, withCounter = 0, theatres = 0, tables = 0;
            var bare = new List<string>();
            foreach (var l in GeneralHospitals())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                IEnumerable<PropKind> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind);
                var wards = l.Rooms.Where(r => r.Type == RoomType.Ward).ToList();
                int withBeds = wards.Count(r => In(r).Contains(PropKind.HospitalBed) && In(r).Any(k => k is PropKind.WardHeadwall or PropKind.BedHeadwall));
                Assert.GreaterOrEqual(withBeds, wards.Count * 0.6f, $"{name}: beds with their headwalls in the patient rooms ({withBeds} of {wards.Count})");
                Assert.IsTrue(l.Props.Any(p => p.Kind is PropKind.BedCurtain or PropKind.BedCurtainOpen), $"{name}: privacy curtains round the beds");
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.NurseStation)) { counters++; if (In(r).Contains(PropKind.NurseStationDesk)) withCounter++; }
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Operating))
                {
                    var kinds = In(r).ToList();
                    theatres++;
                    if (kinds.Contains(PropKind.SurgicalTable) && kinds.Contains(PropKind.SurgicalLights)) tables++;
                    else bare.Add($"{name} floor {r.Floor} {r.Bounds.width:0.0}×{r.Bounds.height:0.0} m: {string.Join(", ", kinds.Distinct())}");
                }
                // (walls 0.3 m thick and the rule that no piece cuts a room in two leave a narrow imaging room without its machine now and then)
                var imaging = l.Rooms.Where(r => r.Type == RoomType.Imaging).ToList();
                rooms += imaging.Count;
                scanners += imaging.Count(r => In(r).Any(k => k is PropKind.CtScanner or PropKind.XrayMachine));
                Assert.IsTrue(l.Props.Any(p => p.Kind == PropKind.WaitingSeats), $"{name}: waiting seats");
            }
            Assert.GreaterOrEqual(tables, theatres * 0.7f, $"theatres with their table and lamps: {tables} of {theatres}; without:\n{string.Join("\n", bare)}");
            Assert.GreaterOrEqual(withCounter, counters * 0.7f, $"the stations' counters: {withCounter} of {counters}");
            Assert.GreaterOrEqual(scanners, rooms * 0.6f, $"scanners in the imaging rooms ({scanners} of {rooms})");
        }

        /// <summary>
        /// Most hospitals keep a morgue on the ground floor, away from the entrance: one door, its bank of body fridges
        /// against a wall and the autopsy table in the middle.
        /// </summary>
        [Test]
        public void TheMorgueIsDownstairsWithItsFridgesAndTable()
        {
            int houses = 0, morgues = 0, fridges = 0, tables = 0, big = 0, ownPieces = 0;
            var layouts = new HashSet<MorgueLayout>();
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4))
            {
                houses++;
                string name = $"{l.Seed}/{l.LevelIndex}";
                IEnumerable<PropKind> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind);
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Morgue))
                {
                    morgues++;
                    Assert.AreEqual(0, r.Floor, $"{name}: the morgue is on the ground floor");
                    Assert.AreNotEqual(l.ExitRoom, r.Id, $"{name}: not the way out");
                    var kinds = In(r).ToList();
                    var layout = ClinicRooms.MorgueLayoutOf(l.Seed);
                    layouts.Add(layout);
                    if (r.Area >= 40f) big++;
                    if (kinds.Any(k => k is PropKind.MorgueCooler or PropKind.MorgueCoolerSmall)) fridges++;
                    if (kinds.Any(k => k is PropKind.AutopsyTable or PropKind.AutopsyTableCovered)) tables++;
                    // what makes each kind of morgue itself: the suite's tables, the cold room's trolleys, the old morgue's table
                    if (layout == MorgueLayout.Suite ? kinds.Count(k => k is PropKind.AutopsyTable or PropKind.AutopsyTableCovered) >= 2
                        : layout == MorgueLayout.Cold ? kinds.Count(k => k is PropKind.BodyTrolley or PropKind.BodyTrolleySheet or PropKind.BodyTrolleyEmpty) >= 2
                        : kinds.Any(k => k is PropKind.AutopsyTable or PropKind.AutopsyTableCovered)) ownPieces++;
                    seen.AppendLine($"{name}: morgue {r.Area:0} m² {layout}: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
                Assert.LessOrEqual(l.Rooms.Count(r => r.Type == RoomType.Morgue), 1, $"{name}: one morgue");
            }
            Assert.GreaterOrEqual(morgues, houses * 0.7f, $"hospitals with a morgue: {morgues} of {houses}");
            Assert.GreaterOrEqual(big, morgues * 0.6f, $"morgues of 40 m² and more: {big} of {morgues}");
            Assert.GreaterOrEqual(fridges, morgues * 0.8f, $"morgues with their fridges: {fridges} of {morgues}");
            Assert.GreaterOrEqual(tables, morgues * 0.5f, $"morgues with an autopsy table: {tables} of {morgues}");
            Assert.GreaterOrEqual(ownPieces, morgues * 0.6f, $"morgues with what makes their kind: {ownPieces} of {morgues}\n{seen}");
            Assert.AreEqual(3, layouts.Count, $"the suite, the cold room and the old morgue all come up\n{seen}");
        }

        /// <summary>
        /// Every hospital keeps a pharmacy on the ground floor: one door, a room of its own size so its layout fits — the
        /// dispensary's shelving behind its counter, the stock room's rows of steel shelving and its work table, the automated
        /// pharmacy's shelf islands — and in each a dispensing machine locked with a code whose note lies elsewhere.
        /// </summary>
        [Test]
        public void ThePharmacyIsDownstairsWithItsShelvesAndLockedMachine()
        {
            int houses = 0, pharmacies = 0, big = 0, ownPieces = 0, locked = 0;
            var layouts = new HashSet<PharmacyLayout>();
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4))
            {
                houses++;
                string name = $"{l.Seed}/{l.LevelIndex}";
                IEnumerable<PropKind> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind);
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Pharmacy))
                {
                    pharmacies++;
                    Assert.AreEqual(0, r.Floor, $"{name}: the pharmacy is on the ground floor");
                    Assert.AreNotEqual(l.ExitRoom, r.Id, $"{name}: not the way out");
                    var kinds = In(r).ToList();
                    var layout = ClinicRooms.PharmacyLayoutOf(l.Seed);
                    layouts.Add(layout);
                    if (r.Area >= 30f) big++;
                    bool own = layout switch
                    {
                        PharmacyLayout.Dispensary => kinds.Any(k => k is PropKind.PharmacyCounter or PropKind.PharmacyCounterBow)
                            && kinds.Count(k => k is PropKind.PharmacyShelf or PropKind.PharmacyShelfWood) >= 2,
                        PharmacyLayout.Stock => kinds.Contains(PropKind.PharmacyTable) && kinds.Count(k => k == PropKind.PharmacySteelShelf) >= 4,
                        _ => kinds.Contains(PropKind.PharmacyGondola) && kinds.Contains(PropKind.PharmacyShelf),
                    };
                    if (own) ownPieces++;
                    for (int i = 0; i < l.Props.Count; i++)
                    {
                        if (l.Props[i].Kind != PropKind.DrugDispenser || l.Plan.RoomAt(l.Props[i].Position + Vector3.up * 0.3f) != r) continue;
                        var code = l.CodeSafeOf(i);
                        Assert.IsNotNull(code, $"{name}: a dispensing machine without a code");
                        Assert.AreNotEqual(r, l.Plan.RoomAt(code.Value.Note + Vector3.up * 0.3f), $"{name}: its note lies in another room");
                        locked++;
                        break;
                    }
                    seen.AppendLine($"{name}: pharmacy {r.Area:0} m² {layout}: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
                Assert.LessOrEqual(l.Rooms.Count(r => r.Type == RoomType.Pharmacy), 1, $"{name}: one pharmacy");
            }
            Assert.GreaterOrEqual(pharmacies, houses * 0.8f, $"hospitals with a pharmacy: {pharmacies} of {houses}\n{seen}");
            Assert.GreaterOrEqual(big, pharmacies * 0.7f, $"pharmacies of 30 m² and more: {big} of {pharmacies}\n{seen}");
            Assert.GreaterOrEqual(ownPieces, pharmacies * 0.8f, $"pharmacies with what makes their kind: {ownPieces} of {pharmacies}\n{seen}");
            Assert.GreaterOrEqual(locked, pharmacies * 0.9f, $"pharmacies with their locked dispensing machine: {locked} of {pharmacies}\n{seen}");
            Assert.AreEqual(3, layouts.Count, $"the dispensary, the stock room and the automated pharmacy all come up\n{seen}");
        }

        /// <summary>What a records archive is furnished with: its shelving, trolleys, racks and desks (and the climb's low shelf).</summary>
        static readonly HashSet<PropKind> ArchiveOwn = new()
        {
            PropKind.ChartShelf, PropKind.ChartShelfDouble, PropKind.FileTrolley, PropKind.CompactShelving, PropKind.ArchiveShelf,
            PropKind.KickStool, PropKind.FilmRack, PropKind.MicroficheDesk, PropKind.SortingTable, PropKind.LowShelf,
        };

        /// <summary>
        /// Every hospital keeps a medical records archive on its ground floor: one door, not the way out, with only its own
        /// furniture — the chart room's ranges of chart shelving, the compact store's bank of carriages, the box store's
        /// rows of box shelving — and the sorting table; all three kinds come up.
        /// </summary>
        [Test]
        public void TheRecordsArchiveIsDownstairsWithItsShelving()
        {
            int houses = 0, archives = 0, ownPieces = 0, tables = 0;
            var layouts = new HashSet<ArchiveLayout>();
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4))
            {
                houses++;
                string name = $"{l.Seed}/{l.LevelIndex}";
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Archive))
                {
                    archives++;
                    Assert.AreEqual(0, r.Floor, $"{name}: the archive is on the ground floor");
                    Assert.AreNotEqual(l.ExitRoom, r.Id, $"{name}: not the way out");
                    var kinds = l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind).ToList();
                    var layout = ClinicRooms.ArchiveLayoutOf(l.Seed, r.Id);
                    layouts.Add(layout);
                    var foreign = kinds.Where(k => !ArchiveOwn.Contains(k)).Distinct().ToList();
                    Assert.IsEmpty(foreign, $"{name}: only the archive's own furniture in it");
                    bool own = layout switch
                    {
                        ArchiveLayout.Charts => kinds.Count(k => k is PropKind.ChartShelf or PropKind.ChartShelfDouble) >= 3,
                        ArchiveLayout.Compact => kinds.Count(k => k == PropKind.CompactShelving) >= 4,
                        _ => kinds.Count(k => k == PropKind.ArchiveShelf) >= 4,
                    };
                    if (own) ownPieces++;
                    if (kinds.Contains(PropKind.SortingTable)) tables++;
                    seen.AppendLine($"{name}: archive {r.Area:0} m² {layout}: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
                Assert.LessOrEqual(l.Rooms.Count(r => r.Type == RoomType.Archive), 1, $"{name}: one archive");
            }
            TestContext.WriteLine(seen.ToString());
            Assert.GreaterOrEqual(archives, houses * 0.8f, $"hospitals with an archive: {archives} of {houses}\n{seen}");
            Assert.GreaterOrEqual(ownPieces, archives * 0.8f, $"archives with what makes their kind: {ownPieces} of {archives}\n{seen}");
            Assert.GreaterOrEqual(tables, archives * 0.6f, $"archives with their sorting table: {tables} of {archives}\n{seen}");
            Assert.AreEqual(3, layouts.Count, $"the chart room, the compact store and the box store all come up\n{seen}");
        }

        /// <summary>A dental clinic's own pieces: none of them in any other hospital.</summary>
        static readonly HashSet<PropKind> DentalOwn = new()
        {
            PropKind.DentalChair, PropKind.XrayArm, PropKind.DentalCounter, PropKind.DentalCart, PropKind.DentalPartition, // (the operator's stool: the eye clinic's doctor sits on it too)
            PropKind.DentalReception, PropKind.KidsCorner, PropKind.OralCareDisplay, PropKind.Aquarium,
            PropKind.DentalLabBench, PropKind.PlasterUnit, PropKind.MillingUnit, PropKind.PanoramicXray, PropKind.CbctScanner,
        };

        /// <summary>An eye clinic's own pieces: none of them in any other hospital.</summary>
        static readonly HashSet<PropKind> EyeOwn = new()
        {
            PropKind.EyeExamUnit, PropKind.VisionChart, PropKind.EyeInstrumentTable, PropKind.TrialLensCabinet,
            PropKind.OpticalReception, PropKind.FittingTable, PropKind.FrameDisplayWall, PropKind.FrameDisplayTower,
            PropKind.GlazingBench, PropKind.LensEdger, PropKind.LensTrayRack, PropKind.OctTable, PropKind.FundusTable, PropKind.VisualFieldAnalyzer,
            PropKind.OphthalmicMicroscope, PropKind.PhacoMachine,
        };

        /// <summary>
        /// An eye clinic's treatment rooms are examination rooms — the refraction unit in each, most with the acuity chart
        /// straight before it, no bed or couch — and its reception is the optician's front desk; no other hospital holds an eye
        /// clinic's piece.
        /// </summary>
        [Test]
        public void EyeClinicsHaveExamLanesAndAnOptician()
        {
            int clinics = 0, rooms = 0, units = 0, lanes = 0, desks = 0, others = 0;
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4))
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                List<PropPlacement> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).ToList();
                if (ClinicRooms.SpecialtyOf(l.Seed) != HospitalSpecialty.Eye)
                {
                    others++;
                    Assert.IsFalse(l.Props.Any(p => EyeOwn.Contains(p.Kind) && !(p.Kind is PropKind.VisionChart or PropKind.EyeInstrumentTable && l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Post == RoomPost.EyeDoctor)),
                        $"{name}: no eye clinic piece outside an eye clinic, but in a general hospital's eye doctor's room");
                    continue;
                }
                clinics++;
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Infirmary && r.Id != l.VaultRoom))
                {
                    var props = In(r);
                    rooms++;
                    Assert.IsFalse(props.Any(p => p.Kind is PropKind.HospitalBed or PropKind.ExamTable), $"{name}: no bed or couch in an eye room");
                    var unit = props.FirstOrDefault(p => p.Kind == PropKind.EyeExamUnit);
                    if (unit.Kind == PropKind.EyeExamUnit)
                    {
                        units++;
                        // the chart straight before the patient: in front of the unit, within a few degrees of its facing, turned back to it
                        var fwd = Quaternion.Euler(0, unit.RotationY, 0) * Vector3.forward;
                        if (props.Any(p => p.Kind == PropKind.VisionChart && Vector3.Dot((p.Position - unit.Position).normalized, fwd) > 0.97f
                            && Mathf.Abs(Mathf.DeltaAngle(p.RotationY, unit.RotationY + 180f)) < 5f)) lanes++;
                    }
                    seen.AppendLine($"{name}: eye room {r.Area:0} m²: {string.Join(", ", props.GroupBy(p => p.Kind).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Lobby))
                {
                    var props = In(r);
                    if (props.Any(p => p.Kind == PropKind.OpticalReception)) desks++;
                    seen.AppendLine($"{name}: optician {r.Area:0} m²: {string.Join(", ", props.GroupBy(p => p.Kind).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
            }
            TestContext.WriteLine(seen.ToString());
            Assert.GreaterOrEqual(clinics, 3, "eye clinics among the test hospitals");
            Assert.Greater(others, 0, "other hospitals among them");
            Assert.GreaterOrEqual(units, rooms * 0.85f, $"eye rooms with their refraction unit: {units} of {rooms}\n{seen}");
            Assert.GreaterOrEqual(lanes, units * 0.5f, $"units with the chart straight before them: {lanes} of {units}\n{seen}");
            Assert.GreaterOrEqual(desks, clinics * 0.8f, $"eye clinics with the optician's front desk: {desks} of {clinics}\n{seen}");
        }

        /// <summary>Half the hospitals are general ones, a quarter dental clinics, a quarter eye clinics — by the seed alone.</summary>
        [Test]
        public void HospitalSpecialtiesComeByTheSeed()
        {
            var count = new int[3];
            for (int seed = 0; seed < 2000; seed++) count[(int)ClinicRooms.SpecialtyOf(seed)]++;
            Assert.That(count[0], Is.InRange(900, 1100), "general hospitals");
            Assert.That(count[1], Is.InRange(420, 580), "dental clinics");
            Assert.That(count[2], Is.InRange(420, 580), "eye clinics");
            Assert.AreEqual(ClinicRooms.SpecialtyOf(42), ClinicRooms.SpecialtyOf(42), "the same seed, the same hospital");
        }

        /// <summary>
        /// A dental clinic's treatment rooms are dental surgeries — a dental chair in each, no bed or couch — and its reception
        /// is the practice's front desk; no other hospital holds a dental piece.
        /// </summary>
        [Test]
        public void DentalClinicsHaveSurgeriesAndTheirReception()
        {
            int clinics = 0, surgeries = 0, chairs = 0, desks = 0, others = 0;
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4))
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                // the walls of a room with a doorway in them (by the side of the room each doorway lies on)
                int Walls(PlanRoom r) => l.Doorways.Where(d => d.Floor == r.Floor && (d.RoomA == r.Id || d.RoomB == r.Id))
                    .Select(d => Mathf.Abs(d.Position.x - r.Center.x) / r.Bounds.width > Mathf.Abs(d.Position.z - r.Center.z) / r.Bounds.height
                        ? (d.Position.x > r.Center.x ? 0 : 1) : (d.Position.z > r.Center.z ? 2 : 3)).Distinct().Count();
                List<PropKind> KindsIn(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind).ToList();
                if (ClinicRooms.SpecialtyOf(l.Seed) != HospitalSpecialty.Dental)
                {
                    others++;
                    Assert.IsFalse(l.Props.Any(p => DentalOwn.Contains(p.Kind)), $"{name}: no dental piece outside a dental clinic");
                    continue;
                }
                clinics++;
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Infirmary && r.Id != l.VaultRoom))
                {
                    var kinds = KindsIn(r);
                    // (a room passed through, a doorway in the middle of three or four walls, has no wall for a 2.8 m bay: a counter and a cart)
                    if (Walls(r) >= 3) { Assert.IsFalse(kinds.Any(k => k is PropKind.HospitalBed or PropKind.ExamTable), $"{name}: no bed or couch in a dental surgery"); continue; }
                    surgeries++;
                    Assert.IsFalse(kinds.Any(k => k is PropKind.HospitalBed or PropKind.ExamTable), $"{name}: no bed or couch in a dental surgery");
                    if (kinds.Contains(PropKind.DentalChair)) chairs++;
                    seen.AppendLine($"{name}: surgery {r.Area:0} m²: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Lobby))
                {
                    var kinds = KindsIn(r);
                    if (kinds.Contains(PropKind.DentalReception)) desks++;
                    seen.AppendLine($"{name}: reception {r.Area:0} m²: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
            }
            TestContext.WriteLine(seen.ToString());
            Assert.GreaterOrEqual(clinics, 3, "dental clinics among the test hospitals");
            Assert.Greater(others, 0, "other hospitals among them");
            Assert.GreaterOrEqual(chairs, surgeries * 0.9f, $"surgeries with their dental chair: {chairs} of {surgeries}\n{seen}");
            Assert.GreaterOrEqual(desks, clinics * 0.8f, $"dental clinics with the practice's front desk: {desks} of {clinics}\n{seen}");
        }

        /// <summary>What the intensive care is furnished with: its beds and their kit, its station and its wall pieces.</summary>
        static readonly HashSet<PropKind> IcuOwn = new()
        {
            PropKind.IcuBed, PropKind.BedHeadwall, PropKind.IcuBoom, PropKind.InfusionPole, PropKind.Ventilator, PropKind.BedCurtain,
            PropKind.GlassPartition, PropKind.IcuWallCounter, PropKind.AdvancedPc, PropKind.TallStool, PropKind.LouvredCupboard,
            PropKind.MedFridge, PropKind.HandSanitizer,
            PropKind.OverbedTable, PropKind.CrrtMachine, PropKind.ChartingCart, PropKind.IcuCrashCart, PropKind.SupplyCart,
        };

        /// <summary>
        /// 2026-12-22, the pilot lab: a dental clinic's 42 m² lab stood with one bench, no stool and a bare middle — the
        /// technician's stool before a bench's drawers refused the whole bench group (PropOpening.Shoved), and the walk check
        /// held the room's very centre free (WalkGuard.IslandOnCentre). Its storage was the office's (filing cabinets, a shelf
        /// of copy paper).
        /// </summary>
        [Test]
        public void AClinicsLabHasItsBenchesWithStoolsAndSomethingInItsMiddle()
        {
            int labs = 0, benches = 0, stools = 0, big = 0, middle = 0, fitted = 0;
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4))
            {
                var specialty = ClinicRooms.SpecialtyOf(l.Seed);
                if (specialty == HospitalSpecialty.General) continue;
                var bench = specialty == HospitalSpecialty.Dental ? PropKind.DentalLabBench : PropKind.GlazingBench;
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Lab && r.Id != l.VaultRoom && r.Id != l.HiddenRoom))
                {
                    var mine = l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).ToList();
                    int b = mine.Count(p => p.Kind == bench), s = mine.Count(p => p.Kind == PropKind.OperatorStool);
                    // a bench standing free: its whole footprint over 0.9 m inside the room's bounds (its outline, in a plain rectangle)
                    var inner = FurnishGeometry.Grow(r.Bounds, -0.9f);
                    bool free = mine.Any(p => p.Kind == bench && inner.Contains(PropFootprints.FootAt(p.Kind, p.Position, p.RotationY).min) && inner.Contains(PropFootprints.FootAt(p.Kind, p.Position, p.RotationY).max));
                    labs++;
                    benches += b;
                    stools += s;
                    if (r.Area > 30f && r.Bounds.width >= 6f && r.Bounds.height >= 6f) { big++; if (free) middle++; }
                    if (mine.Any(p => p.Kind is PropKind.WallCabinet or PropKind.DentalCounter or PropKind.LouvredCupboard or PropKind.PharmacySteelShelf)) fitted++;
                    seen.AppendLine($"{l.Seed}/{l.LevelIndex} {specialty}: lab {r.Id} {r.Area:0} m² ({r.Bounds.width:0.0}x{r.Bounds.height:0.0}): {b} benches, {s} stools, free bench {free}");
                    Assert.IsFalse(mine.Any(p => p.Kind == PropKind.SupplyShelf), $"{l.Seed}/{l.LevelIndex}: lab {r.Id} has the office's supply shelf (copy paper and toner)");
                }
            }
            Assert.Greater(labs, 3, "no clinic labs in the test hospitals");
            Assert.Greater(big, 0, $"no clinic lab of 6 m across among the test hospitals:\n{seen}");
            Assert.GreaterOrEqual(benches, 2 * labs, $"a clinic lab has two benches on average:\n{seen}");
            Assert.GreaterOrEqual(2 * stools, benches, $"a stool for every second bench at least ({stools} stools, {benches} benches):\n{seen}");
            Assert.GreaterOrEqual(2 * middle, big, $"half the labs of 6 m across and more have a bench standing free in their middle ({middle} of {big}):\n{seen}");
            Assert.GreaterOrEqual(4 * fitted, 3 * labs, $"three labs in four have fitted storage — wall cupboards, tall cupboards or stock shelving ({fitted} of {labs}):\n{seen}");
        }

        /// <summary>
        /// A dental or eye clinic's lab, imaging, theatres and wards are its own: the dental laboratory's benches or the optician's
        /// glazing benches, the panoramic X-ray or the eye diagnostics, the oral-surgery chair or the cataract microscope under the
        /// theatre lamps, recovery recliners instead of beds — and no general hospital holds a recliner.
        /// </summary>
        [Test]
        public void SpecialtyRoomsAreTheClinicsOwn()
        {
            int labs = 0, labsOwn = 0, imaging = 0, imagingOwn = 0, theatres = 0, theatresOwn = 0, wards = 0, wardsOwn = 0;
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4))
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var specialty = ClinicRooms.SpecialtyOf(l.Seed);
                if (specialty == HospitalSpecialty.General)
                {
                    Assert.IsFalse(l.Props.Any(p => p.Kind == PropKind.RecoveryRecliner), $"{name}: no recovery recliner in a general hospital");
                    continue;
                }
                bool dental = specialty == HospitalSpecialty.Dental;
                List<PropKind> KindsIn(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind).ToList();
                foreach (var r in l.Rooms.Where(r => r.Id != l.VaultRoom && r.Id != l.HiddenRoom))
                {
                    var kinds = KindsIn(r);
                    string Line() => $"{name} {specialty}: {r.Type} {r.Area:0} m²: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}";
                    switch (r.Type)
                    {
                        case RoomType.Lab:
                            labs++;
                            Assert.IsFalse(kinds.Any(k => k is PropKind.ClinicBench or PropKind.LabIsland or PropKind.BloodAnalyser or PropKind.FumeHood or PropKind.BiosafetyCabinet), $"{Line()}: the clinical lab's pieces");
                            if (kinds.Contains(dental ? PropKind.DentalLabBench : PropKind.GlazingBench)) labsOwn++;
                            seen.AppendLine(Line());
                            break;
                        case RoomType.Imaging:
                            imaging++;
                            Assert.IsFalse(kinds.Any(k => k is PropKind.CtScanner or PropKind.XrayMachine), $"{Line()}: the hospital's scanners");
                            if (dental ? kinds.Contains(PropKind.PanoramicXray) : kinds.Any(k => k is PropKind.OctTable or PropKind.FundusTable or PropKind.VisualFieldAnalyzer)) imagingOwn++;
                            seen.AppendLine(Line());
                            break;
                        case RoomType.Operating:
                            theatres++;
                            if (kinds.Contains(PropKind.SurgicalLights) && (dental ? kinds.Contains(PropKind.DentalChair) : kinds.Contains(PropKind.OphthalmicMicroscope))) theatresOwn++;
                            seen.AppendLine(Line());
                            break;
                        case RoomType.Ward:
                            wards++;
                            Assert.IsFalse(kinds.Any(k => k is PropKind.HospitalBed or PropKind.BedHeadwall or PropKind.WardHeadwall), $"{Line()}: an overnight bed in a day clinic");
                            if (kinds.Contains(PropKind.RecoveryRecliner)) wardsOwn++;
                            break;
                    }
                }
            }
            TestContext.WriteLine(seen.ToString());
            Assert.Greater(labs, 2, "clinic labs");
            Assert.Greater(imaging, 2, "clinic imaging rooms");
            Assert.Greater(theatres, 2, "clinic theatres");
            Assert.Greater(wards, 4, "clinic wards");
            Assert.GreaterOrEqual(labsOwn, labs * 0.8f, $"clinic labs with their benches: {labsOwn} of {labs}\n{seen}");
            Assert.GreaterOrEqual(imagingOwn, imaging * 0.7f, $"clinic imaging rooms with their machine: {imagingOwn} of {imaging}\n{seen}");
            Assert.GreaterOrEqual(theatresOwn, theatres * 0.7f, $"clinic theatres with their chair or microscope under the lamps: {theatresOwn} of {theatres}\n{seen}");
            Assert.GreaterOrEqual(wardsOwn, wards * 0.7f, $"recovery rooms with their recliners: {wardsOwn} of {wards}\n{seen}");
        }

        /// <summary>
        /// Every hospital keeps an intensive care on its first upper floor: one door, a room of its own size so its layout
        /// fits — the single room's bed with its pump pole, the open bay's row of beds in their curtains, the glass cubicles'
        /// beds between partitions — with only its own furniture, and in the bays the nurse's workstation facing them.
        /// </summary>
        [Test]
        public void TheIntensiveCareIsUpstairsWithItsBeds()
        {
            int houses = 0, units = 0, ownPieces = 0, bays = 0, desks = 0;
            var layouts = new HashSet<IcuLayout>();
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4))
            {
                houses++;
                string name = $"{l.Seed}/{l.LevelIndex}";
                IEnumerable<PropKind> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind);
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.IntensiveCare))
                {
                    units++;
                    Assert.AreEqual(1, r.Floor, $"{name}: the intensive care is on the first floor up");
                    Assert.AreNotEqual(l.ExitRoom, r.Id, $"{name}: not the way out");
                    var kinds = In(r).ToList();
                    // only its own pieces (a doctor's wooden desk, armchairs, a night table, plants and bins, an office
                    // console with a laptop made it a generic room)
                    var foreign = kinds.Where(k => !IcuOwn.Contains(k)).Distinct().ToList();
                    Assert.IsEmpty(foreign, $"{name}: not intensive care furniture: {string.Join(", ", foreign)}");
                    var layout = ClinicRooms.IcuLayoutOf(l.Seed, r);
                    layouts.Add(layout);
                    int beds = kinds.Count(k => k == PropKind.IcuBed);
                    bool own = layout switch
                    {
                        IcuLayout.Single => beds == 1 && kinds.Contains(PropKind.InfusionPole),
                        IcuLayout.OpenBay => beds >= 2 && kinds.Contains(PropKind.BedCurtain),
                        _ => beds >= 2 && kinds.Count(k => k == PropKind.GlassPartition) >= 2,
                    };
                    if (own) ownPieces++;
                    if (layout != IcuLayout.Single)
                    {
                        bays++;
                        if (kinds.Contains(PropKind.AdvancedPc) || kinds.Contains(PropKind.ChartingCart)) desks++; // (the station, or her computer on wheels at a wall)
                    }
                    seen.AppendLine($"{name}: intensive care {r.Area:0} m² {layout}: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
                Assert.LessOrEqual(l.Rooms.Count(r => r.Type == RoomType.IntensiveCare), 1, $"{name}: one intensive care");
            }
            Assert.GreaterOrEqual(units, houses * 0.8f, $"hospitals with an intensive care: {units} of {houses}\n{seen}");
            Assert.GreaterOrEqual(ownPieces, units * 0.8f, $"intensive cares with what makes their kind: {ownPieces} of {units}\n{seen}");
            Assert.GreaterOrEqual(desks, bays * 0.7f, $"bays with the nurse's workstation: {desks} of {bays}\n{seen}");
            Assert.AreEqual(3, layouts.Count, $"the single room, the open bay and the glass cubicles all come up\n{seen}");
        }

        /// <summary>
        /// A hospital's lab is one of three, by the seed: the analysis lab (its floor analysers), the chemistry lab (the
        /// fume hood and walls of reagent bottles and vials), the culture lab (the biosafety cabinet, sample freezers) —
        /// and most labs are big enough for their island.
        /// </summary>
        [Test]
        public void TheLabsComeInThreeKinds()
        {
            int labs = 0, ownPieces = 0, islands = 0, big = 0, rows = 0;
            var layouts = new HashSet<LabLayout>();
            var seen = new System.Text.StringBuilder();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4).Where(l => ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.General)) // (a dental or eye clinic's lab is its own)
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                IEnumerable<PropKind> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind);
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Lab))
                {
                    labs++;
                    var kinds = In(r).ToList();
                    var layout = ClinicRooms.LabLayoutOf(l.Seed, r.Id);
                    layouts.Add(layout);
                    if (r.Area >= 30f) big++;
                    if (layout switch
                        {
                            LabLayout.Analysis => kinds.Contains(PropKind.BloodAnalyser),
                            LabLayout.Chemistry => kinds.Contains(PropKind.FumeHood) && kinds.Contains(PropKind.ReagentShelf),
                            _ => kinds.Contains(PropKind.BiosafetyCabinet),
                        }) ownPieces++;
                    if (kinds.Contains(PropKind.LabIsland) || kinds.Count(k => k == PropKind.ClinicBench) >= 2) islands++;
                    if (kinds.Count(k => k == PropKind.LabIsland) >= 2) rows++;
                    seen.AppendLine($"{name}: lab {r.Area:0} m² {layout}: {string.Join(", ", kinds.GroupBy(k => k).Select(g => $"{g.Key} x{g.Count()}"))}");
                }
            }
            Assert.Greater(labs, 0, "no lab in the hospitals");
            Assert.GreaterOrEqual(ownPieces, labs * 0.75f, $"labs with what makes their kind: {ownPieces} of {labs}\n{seen}");
            Assert.GreaterOrEqual(islands, labs * 0.5f, $"labs with their island or benches: {islands} of {labs}\n{seen}");
            // what a lab is known by (2026-12-08 references): a row of bench modules under their shelves, or two rows
            Assert.GreaterOrEqual(rows, labs * 0.5f, $"labs with a row of lab benches (two modules or more): {rows} of {labs}\n{seen}");
            Assert.GreaterOrEqual(big, labs * 0.5f, $"labs of 30 m² and more: {big} of {labs}\n{seen}");
            Assert.AreEqual(3, layouts.Count, $"the analysis, chemistry and culture labs all come up\n{seen}");
        }

        /// <summary>
        /// A hospital shares the office's room types but not its rooms: the lab is a clinical one (no electronics bench, no
        /// robot, no kitchen fridge), one a floor; no meeting rooms; its offices are consulting rooms, the records and
        /// on-call rooms — not one desk room repeated.
        /// </summary>
        [Test]
        public void TheLabsAndOfficesAreTheHospitalsOwn()
        {
            int labs = 0, benched = 0, consulting = 0, withDesk = 0;
            var practices = new HashSet<Practice>();
            foreach (var l in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4).Where(l => ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.General))
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                List<PropKind> In(PlanRoom r) => l.Props.Where(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == r).Select(p => p.Kind).ToList();
                Assert.AreEqual(0, l.Rooms.Count(r => r.Type == RoomType.Meeting), $"{name}: meeting rooms");
                for (int f = 0; f < l.Floors; f++)
                    Assert.LessOrEqual(l.Rooms.Count(r => r.Type == RoomType.Lab && r.Floor == f), 1, $"{name}: labs on floor {f}");
                // (the core is the robots' repair shop: their arms and tables stand there — Docs/HouseZones.md)
                foreach (var p in l.Props.Where(p => l.ZoneAt(p.Position) != DangerZone.Red))
                    Assert.IsFalse(p.Kind is PropKind.LabBench or PropKind.RobotTable or PropKind.RobotArm or PropKind.ScopeCart or PropKind.ExecutiveDesk or PropKind.ConferenceTable,
                        $"{name}: {p.Kind} at {p.Position}");
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Lab))
                {
                    var kinds = In(r);
                    labs++;
                    if (kinds.Contains(PropKind.ClinicBench)) benched++;
                    Assert.IsFalse(kinds.Contains(PropKind.Fridge), $"{name}: the kitchen's fridge in the lab {r.Id}");
                }
                foreach (var r in l.Rooms.Where(r => r.Type == RoomType.Office && r.Area >= 10f && r.Id != l.VaultRoom))
                {
                    var practice = HospitalPosts.PracticeOf(r.Post);
                    practices.Add(practice);
                    if (practice is not (Practice.Consulting or Practice.Desk)) continue;
                    consulting++;
                    if (In(r).Contains(PropKind.DoctorDesk)) withDesk++;
                }
            }
            Assert.Greater(labs, 0, "labs");
            Assert.GreaterOrEqual(benched, labs * 0.9f, $"labs with a clinical bench: {benched} of {labs}");
            Assert.AreEqual(4, practices.Count, "every practice among the offices");
            Assert.GreaterOrEqual(withDesk, consulting * 0.8f, $"consulting rooms and desk offices with their desk: {withDesk} of {consulting}");
        }

        /// <summary>The lobby's rows of waiting seats in the middle stand back to back, not seat into seat.</summary>
        [Test]
        public void NoOfficeDeskWithItsPcStandsInAMedicalRoom()
        {
            // the play's note: three desks with PCs in an X-ray room, PCs in the treatment rooms — a room's computer is the
            // workstation on wheels, one a room, as the doctor's desk is
            var medical = new[] { RoomType.Imaging, RoomType.Infirmary, RoomType.Ward, RoomType.Operating, RoomType.NurseStation, RoomType.Lab, RoomType.Office };
            var office = new[] { PropKind.Desk, PropKind.StandingDesk, PropKind.ExecutiveDesk, PropKind.SupervisorDesk };
            int carts = 0;
            foreach (var l in TestHouses.First(HouseKind.Hospital, 6, seed => 1 + seed % 4))
            {
                var inRoom = new Dictionary<int, List<PropKind>>();
                foreach (var p in l.Props)
                {
                    var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
                    if (room == null || System.Array.IndexOf(medical, room.Type) < 0) continue;
                    if (!inRoom.TryGetValue(room.Id, out var list)) inRoom[room.Id] = list = new List<PropKind>();
                    // (the desk under a high vent or a ceiling grate is a way up, not the room's desk)
                    if (p.Kind == PropKind.DoctorDesk && l.IsClimbPiece(p.Position)) continue;
                    if (p.Kind == PropKind.DoctorDesk && l.Doorways.Any(d => d.High && new Vector2(d.Position.x - p.Position.x, d.Position.z - p.Position.z).magnitude < 0.9f
                                                                             && LevelLayout.FloorOf(d.Position.y) == LevelLayout.FloorOf(p.Position.y + 0.1f))) continue;
                    list.Add(p.Kind);
                }
                foreach (var (id, kinds) in inRoom)
                {
                    var room = l.Plan.Rooms[id];
                    foreach (var k in office) Assert.IsFalse(kinds.Contains(k), $"seed {l.Seed}: {k} in {room.Type} {id}");
                    int cap = room.Area > 70f ? 2 : 1; // (a hall of a room may have two of a kind: Furnisher's cap)
                    Assert.LessOrEqual(kinds.Count(k => k == PropKind.DoctorDesk), cap, $"seed {l.Seed}: doctor's desks in {room.Type} {id}");
                    Assert.LessOrEqual(kinds.Count(k => k == PropKind.MedWorkstation), cap, $"seed {l.Seed}: workstations in {room.Type} {id}");
                    carts += kinds.Count(k => k == PropKind.MedWorkstation);
                }
            }
            Assert.Greater(carts, 6, "the hospital's own computer hardly ever stands anywhere");
        }

        [Test]
        public void TheXraysColumnStandsClearOfTheLamps()
        {
            // the model: the part declared as reaching the ceiling is where the prefab's tall parts are
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/XrayMachine.prefab");
            var part = PropFootprints.ToCeiling[PropKind.XrayMachine];
            int tall = 0;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                var to = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var p = to.MultiplyPoint3x4(v);
                    if (p.y < 2.6f) continue; // (the detector's wall stand is 2.2 m: well under a lamp)
                    tall++;
                    Assert.IsTrue(part.Contains(new Vector2(p.x, p.z)), $"{mf.name}: a point {p} above 2.6 m outside the part that reaches the ceiling");
                }
            }
            Assert.Greater(tall, 8, "the X-ray machine has no column to the ceiling");
            // the houses: no lamp over it
            int machines = 0;
            foreach (var l in TestHouses.First(HouseKind.Hospital, 8, seed => 1 + seed % 4))
                foreach (var p in l.Props)
                {
                    if (p.Kind != PropKind.XrayMachine) continue;
                    machines++;
                    var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
                    var column = PropFootprints.RectAt(part, p.Position, p.RotationY);
                    float half = VentPlan.LampHalfOf(l, room); // (the big lamp's, or a ceiling grid's small panel's)
                    foreach (var lamp in LevelGeometry.LightSpots(l, room))
                        Assert.IsFalse(column.Overlaps(Rect.MinMaxRect(lamp.x - half, lamp.y - half, lamp.x + half, lamp.y + half)),
                            $"seed {l.Seed}: the X-ray's column in room {room.Id} runs up into a lamp");
                }
            Assert.Greater(machines, 2, "hardly an X-ray machine in eight hospitals");
        }

        [Test]
        public void TheMedicalTableStandsWherePatientsAreTreated()
        {
            // the play's note: the healing station stood in a staff lounge
            int houses = 0, treated = 0;
            foreach (var l in TestHouses.First(HouseKind.Hospital, 10, seed => 1 + seed % 4))
            {
                if (l.PointOfInterest < 0) continue;
                houses++;
                var p = l.Props[l.PointOfInterest];
                Assert.AreEqual(PropKind.MedTable, p.Kind);
                var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
                if (room != null && HouseFeatures.Treatment(l, room)) treated++;
            }
            Assert.Greater(houses, 7);
            Assert.AreEqual(houses, treated, $"the medical table in a treatment room in {treated} of {houses} hospitals");
        }

        [Test]
        public void WaitingSeatsInTheMiddleStandBackToBack()
        {
            int pairs = 0;
            foreach (var l in Hospitals())
            {
                var seats = l.Props.Where(p => p.Kind == PropKind.WaitingSeats).ToList();
                for (int i = 0; i < seats.Count; i++)
                    for (int j = i + 1; j < seats.Count; j++)
                    {
                        var d = seats[j].Position - seats[i].Position;
                        if (Mathf.Abs(d.y) > 0.5f || d.magnitude > 0.75f) continue;
                        // the model's front is its +z in the game: each looks away from the other
                        var front = Quaternion.Euler(0f, seats[i].RotationY, 0f) * Vector3.forward;
                        Assert.Less(Vector3.Dot(front, d.normalized), -0.9f, $"{l.Seed}/{l.LevelIndex}: seats at {seats[i].Position} face the row behind them");
                        pairs++;
                    }
            }
            Assert.Greater(pairs, 0, "rows back to back in the corpus");
        }

        [Test]
        public void TwoHospitalsAreNotPaintedAlike()
        {
            var look = VisualStyles.LookOf(Hospitals()[0]).Dress(new StyleGeometry());
            foreach (RoomType type in System.Enum.GetValues(typeof(RoomType)))
                if (HospitalProfile.WearsFinish(type)) Assert.AreEqual(HospitalProfile.Finishes, look.RoomLooks.Count(r => r.Room == type), $"{type}: a look for every finish");
            foreach (var type in new[] { RoomType.Infirmary, RoomType.Lobby })
                Assert.AreEqual(HospitalProfile.Finishes + 2, look.RoomLooks.Count(r => r.Room == type), $"{type}: the finishes and the two clinics' own");
            Assert.AreEqual(HospitalProfile.Finishes, Enumerable.Range(1, 60).Select(HospitalProfile.FinishOf).Distinct().Count(), "every finish comes by the seed");
            foreach (var l in Hospitals())
                Assert.AreEqual(1, l.Rooms.Where(r => r.Type == RoomType.Corridor).Select(r => DecorLooks.LookPick(r, l)).Distinct().Count(), $"{l.Seed}: one finish through the house");
        }

        /// <summary>
        /// 2026-12-29: a corridor went green, violet and orange by its departments, under brown carved wood. The walls are the
        /// house's now, in one accent; the department's colour is a stripe over the handrail.
        /// </summary>
        [Test]
        public void AHospitalHasOneAccentAndTheDepartmentsColourIsAStripe()
        {
            var house = VisualStyles.LookOf(Hospitals()[0]);
            Assert.AreEqual(HospitalProfile.Finishes, house.Accents.Length, "an accent for every finish");
            Assert.AreEqual(house.Accents.Length, house.Accents.Select(a => a.Band).Distinct().Count());
            foreach (var a in house.Accents) { Assert.IsNotNull(a.Band); Assert.IsNotNull(a.Rail); }
            var bands = house.Accents.Select(a => a.Band).ToList();
            var byFinish = TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4).GroupBy(l => HospitalProfile.FinishOf(l.Seed)).ToList();
            Assert.Greater(byFinish.Count, 3, "finishes among the test hospitals");
            foreach (var l in byFinish.Select(s => s.First()))
            {
                int finish = HospitalProfile.FinishOf(l.Seed);
                var g = house.Dress(new StyleGeometry(), l);
                Assert.AreSame(house.Accents[finish].Rail, g.Rail);
                foreach (var type in new[] { RoomType.Corridor, RoomType.Ward, RoomType.Office, RoomType.Lab, RoomType.IntensiveCare, RoomType.Pharmacy })
                {
                    int looks = g.RoomLooks.Count(r => r.Room == type);
                    foreach (int pick in HospitalProfile.WearsFinish(type) ? new[] { finish } : Enumerable.Range(0, looks))
                    {
                        var lower = g.RoomLooks[g.RoomLookOf(type, pick)].Lower;
                        if (bands.Contains(lower)) Assert.AreSame(house.Accents[finish].Band, lower, $"finish {finish}, {type}: the band is another house's accent");
                    }
                }
            }
            Assert.AreEqual("Clinic_Guard", house.RoomLooks.First(r => r.Room == RoomType.Lab).Lower.name, "the house look itself is as it was");

            var layout = GeneralHospitals()[0];
            ActiveLevel.Load(layout, TestAssets.LevelArt);
            var shell = ActiveLevel.Shell;
            var dressed = house.Dress(new StyleGeometry(), layout);
            var pieces = ArchitecturePlanner.Plan(shell, layout, dressed);
            var stripes = pieces.Where(p => p.Unit != HospitalUnit.None).ToList();
            Assert.Greater(stripes.Select(p => p.Unit).Distinct().Count(), 2, "departments along the corridors");
            foreach (var p in stripes) Assert.LessOrEqual(p.Scale.y, 0.07f, "a stripe, not a painted wall");

            var rails = pieces.Where(p => p.Kind == DecorKind.Handrail).ToList();
            Assert.Greater(rails.Count, 20, "handrails along the corridors");
            Assert.Greater(pieces.Count(p => p.Kind == DecorKind.HandrailEnd), rails.Count, "turned back to the wall at their ends");
            foreach (var p in rails)
            {
                var room = layout.Plan.RoomAt(p.Position + p.Rotation * Vector3.forward * 0.4f);
                if (room != null) Assert.AreEqual(RoomType.Corridor, room.Type, $"a handrail at {p.Position}");
                foreach (var o in shell.Openings.Where(o => !o.Exterior))
                {
                    var d = p.Position - o.Center;
                    if (Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, o.Along))) > 0.2f || Mathf.Abs(d.y) > 1.5f || Mathf.Abs(Vector3.Dot(p.Rotation * Vector3.right, o.Along)) < 0.9f) continue;
                    Assert.Greater(Mathf.Abs(Vector3.Dot(d, o.Along)) - p.Scale.x / 2f, o.Width / 2f + DecorGeometry.HandrailTurn, $"a handrail at {p.Position} runs into the doorway at {o.Center}");
                }
            }
            // no rail in a wall that meets its own: its whole length has the corridor before it
            foreach (var p in rails)
                foreach (float end in new[] { -0.5f, 0f, 0.5f })
                {
                    var at = p.Position + p.Rotation * new Vector3(end * (p.Scale.x + 0.1f), 0f, 0.2f);
                    Assert.IsFalse(shell.Walls.Any(f => f.Y0 < 0.5f && Mathf.Abs(Vector3.Dot(f.Along, p.Rotation * Vector3.right)) < 0.1f && f.Floor == LevelLayout.FloorOf(at.y) && InWall(f, at)),
                        $"a handrail at {p.Position} runs into a wall");
                }
            static bool InWall(WallFace f, Vector3 at)
            {
                var d = at - f.A;
                float u = Vector3.Dot(d, f.Along);
                return u > 0f && u < f.Length && Mathf.Abs(Vector3.Dot(d, f.Normal)) < LevelMetrics.WallThickness / 2f - 0.01f;
            }
            Assert.AreEqual(2 * pieces.Count(p => p.Kind == DecorKind.FrameHead), pieces.Count(p => p.Kind == DecorKind.FrameJamb));
        }

        /// <summary>
        /// The passages' outside corners wear a guard each: walls' mass behind it, open floor on its three other sides (a sealed
        /// strip between two walls gave corners inside a wall), whichever order the walls come in.
        /// </summary>
        [Test]
        public void ThePassagesCornersAreGuarded()
        {
            foreach (var layout in TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4).Take(12))
            {
                ActiveLevel.Load(layout, TestAssets.LevelArt);
                var shell = ActiveLevel.Shell;
                var guards = new List<DecorPiece>();
                foreach (var _ in WallFaceDecor.PlanCornerGuards(guards, shell, layout)) { }
                Assert.Greater(guards.Count, 5, $"seed {layout.Seed}: guards on the passages' corners");
                static (int, int, int) Spot(DecorPiece p) => (Mathf.RoundToInt(p.Position.x * 20f), Mathf.RoundToInt(p.Position.y), Mathf.RoundToInt(p.Position.z * 20f));
                Assert.AreEqual(guards.Count, guards.Select(Spot).Distinct().Count(), "one a corner");
                foreach (var p in guards)
                {
                    bool Solid(float along, float outward)
                    {
                        var at = p.Position + p.Rotation * new Vector3(along * p.Scale.x, 0.4f, outward);
                        return shell.Walls.Any(f => f.Y0 < 0.5f && f.Floor == LevelLayout.FloorOf(at.y) && InWall(f, at));
                    }
                    Assert.IsTrue(Solid(0.08f, -0.08f), $"seed {layout.Seed}: the corner guard at {p.Position} hangs on nothing");
                    Assert.IsFalse(Solid(0.1f, 0.1f) || Solid(-0.1f, 0.1f) || Solid(-0.1f, -0.1f), $"seed {layout.Seed}: the corner guard at {p.Position} stands in a wall");
                    foreach (var o in shell.Openings)
                    {
                        var d = p.Position - o.Center;
                        if (Mathf.Abs(d.y) > 1.6f || Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, o.Along))) > 0.25f) continue;
                        Assert.Greater(Mathf.Abs(Vector3.Dot(d, o.Along)), o.Width / 2f + 0.05f, $"seed {layout.Seed}: the corner guard at {p.Position} on the frame of the doorway at {o.Center}");
                    }
                }
                shell.Walls.Reverse();
                var again = new List<DecorPiece>();
                foreach (var _ in WallFaceDecor.PlanCornerGuards(again, shell, layout)) { }
                CollectionAssert.AreEquivalent(guards.Select(Spot), again.Select(Spot), "the same corners in any order of the walls");
            }
            ActiveLevel.Clear();

            static bool InWall(WallFace f, Vector3 at)
            {
                var d = at - f.A;
                float u = Vector3.Dot(d, f.Along);
                return u > -LevelMetrics.WallThickness && u < f.Length + LevelMetrics.WallThickness && Mathf.Abs(Vector3.Dot(d, f.Normal)) < LevelMetrics.WallThickness / 2f - 0.01f;
            }
        }

        /// <summary>A false wall (a hidden room's entrance) is a piece of its own: the handrail and the skirting run over it as over the rest.</summary>
        [Test]
        public void AHandrailRunsOnOverAFalseWall()
        {
            WallFace Piece(float a, float b) => new() { A = new Vector3(a, 0f, 0f), B = new Vector3(b, 0f, 0f), Y0 = 0f, Y1 = LevelMetrics.WallHeight, Normal = Vector3.forward, RoomTag = 1 };
            var shell = new LevelShell();
            shell.Walls.AddRange(new[] { Piece(2f, 3f), Piece(0f, 2f), Piece(3f, 6f), Piece(8f, 9f) });
            var runs = new List<WallFaceDecor.RailRun>();
            var g = new StyleGeometry { RoomLooks = new[] { new RoomLook { Lower = VisualStyles.LookOf(Hospitals()[0]).Accents[0].Band, LowerTile = 1f, LowerHeight = 0.92f, Plain = true } } };
            var pieces = new List<DecorPiece>();
            foreach (var f in shell.Walls) WallFaceDecor.PlanFace(pieces, f, shell, g, 0, rails: runs);
            Assert.IsFalse(pieces.Any(p => p.Kind == DecorKind.Rail), "a handrail, not a rail besides");
            WallFaceDecor.PlanHandrails(pieces, runs);
            var rails = pieces.Where(p => p.Kind == DecorKind.Handrail).OrderBy(p => p.Position.x).ToList();
            Assert.AreEqual(2, rails.Count, "one over the three pieces of a wall, one on the wall further on");
            Assert.AreEqual(3f, rails[0].Position.x, 1e-3f);
            Assert.AreEqual(6f - 2f * (DecorGeometry.HandrailOffDoor + DecorGeometry.HandrailTurn), rails[0].Scale.x, 1e-3f);
            Assert.AreEqual(4, pieces.Count(p => p.Kind == DecorKind.HandrailEnd));
        }

        [Test]
        public void TheHospitalIsDressedAsOneInEveryStyle()
        {
            var style = new StyleGeometry { Doors = DoorTrim.Arch, Crown = true, WainscotHeight = 1f };
            var clinic = VisualStyles.LookOf(Hospitals()[0]).Dress(style);
            Assert.AreEqual(DoorTrim.SteelFrame, clinic.Doors, "slim steel frames");
            Assert.IsFalse(clinic.Crown);
            var ward = clinic.RoomLooks[clinic.RoomLookOf(RoomType.Ward)];
            Assert.AreEqual("Clinic_WardWall", ward.Wall.name, "warm paint in the wards");
            Assert.AreEqual("Clinic_Guard", ward.Lower.name, "a wall-protection band");
            Assert.AreEqual(1f, ward.LowerHeight, 1e-4f, "to a metre, with its bumper rail on top");
            Assert.AreEqual("Theatre_Wall", clinic.RoomLooks[clinic.RoomLookOf(RoomType.Operating)].Wall.name, "white panels in the theatres");
            Assert.AreEqual("Clinic_Floor", clinic.RoomFloors[clinic.RoomFloorOf(RoomType.Corridor)].Material.name, "sheet vinyl in the corridors");
            Assert.AreSame(style, VisualStyles.LookOf(TestHouses.Get(42, 2)).Dress(style), "an office keeps the style (one that is not made of scans)");
        }
    }
}
