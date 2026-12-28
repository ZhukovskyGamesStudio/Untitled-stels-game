using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The special places of a house, the car, the sewer plan and the smaller new rules.</summary>
    public class HouseFeatureTests
    {
        [Test]
        public void HiddenRoomIsEnclosedAndEnteredOnlyThroughIllusions()
        {
            int found = 0;
            // the shared houses (half of the houses have one)
            foreach (var l in TestHouses.Sample)
                {
                    int seed = l.Seed;
                    if (l.HiddenRoom < 0) continue;
                    found++;
                    var plan = l.Plan;
                    foreach (var w in plan.Walls.Where(w => w.RoomA == l.HiddenRoom || w.RoomB == l.HiddenRoom))
                        Assert.IsFalse(w.Exterior || w.Railing, $"seed {seed}: the hidden room has an outer wall");
                    var openings = plan.Openings.Where(o => plan.Walls[o.Wall].RoomA == l.HiddenRoom || plan.Walls[o.Wall].RoomB == l.HiddenRoom).ToList();
                    Assert.IsNotEmpty(openings);
                    Assert.IsTrue(openings.All(o => o.Kind == EdgeType.Illusion), $"seed {seed}: only illusion entrances");
                    Assert.IsTrue(HouseFeatures.Reach(plan, l.Stairs, l.LobbyRoom, true).Contains(l.HiddenRoom), "players get in");
                    Assert.IsFalse(HouseFeatures.Reach(plan, l.Stairs, l.LobbyRoom, false).Contains(l.HiddenRoom), "robots do not");
                    // the map does not see through an illusion
                    var o0 = openings[0];
                    var wall = plan.Walls[o0.Wall];
                    var n = new Vector2(-wall.Dir.y, wall.Dir.x);
                    var mid = wall.At(o0.At);
                    Assert.Less(plan.SightShare(wall.Floor, mid - n * 1f, mid + n * 1f), 0.99f, "an illusion stops the view");
                }
            Assert.Greater(found, 0, "some houses have a hidden room");
        }

        [Test]
        public void KeyDoorsCloseOffAPartAndTheKeyLiesOutside()
        {
            int doors = 0;
            foreach (var l in TestHouses.Sample)
            {
                int seed = l.Seed;
                foreach (var k in l.KeyDoors)
                {
                    doors++;
                    Assert.IsFalse(l.LockedDoors.Contains(k.Door), "not a hackable lock too");
                    var without = HouseFeatures.Reach(l.Plan, l.Stairs, l.LobbyRoom, true, l.AutoDoors[k.Door]);
                    foreach (var r in k.Rooms) Assert.IsFalse(without.Contains(r), $"seed {seed}: room {r} is reached without the key door");
                    var keyRoom = l.Plan.RoomAt(k.Key + Vector3.up * 0.3f);
                    Assert.IsNotNull(keyRoom);
                    Assert.IsTrue(without.Contains(keyRoom.Id), $"seed {seed}: the key lies on this side of its door");
                    bool onFloor = k.Key.y < LevelLayout.FloorY(keyRoom.Floor) + 0.15f;
                    Assert.IsTrue(onFloor || HouseFeatures.OnOpenTop(l, k.Key), $"seed {seed}: the key at {k.Key} lies in plain sight (on a table or the floor), never inside furniture");
                }
            }
            Assert.Greater(doors, 0, "the shared houses have key doors");
        }

        [Test]
        public void EveryLocationHasItsPointOfInterest()
        {
            // which location a house is comes from its kind alone
            var seen = new HashSet<Location>();
            for (int seed = 1; seed < 200; seed++) seen.Add(HouseFeatures.LocationOf(HouseKinds.Of(seed, 2)));
            Assert.AreEqual(5, seen.Count, "offices, hospitals, garages, apartment blocks and abandoned stations");
            int found = 0;
            foreach (var l in TestHouses.Sample)
            {
                int seed = l.Seed;
                if (l.Location is Location.Apartments or Location.Abandoned) Assert.AreEqual(-1, l.PointOfInterest, $"seed {seed}: no piece of furniture to find ({l.Location})");
                else
                {
                    Assert.GreaterOrEqual(l.PointOfInterest, 0, $"seed {seed} ({l.Kind})");
                    Assert.AreEqual(HouseFeatures.PointOfInterestKind(l.Location), l.Props[l.PointOfInterest].Kind);
                    // built to stand with its back to a wall (the console once stood in a locker room's middle, its bare back to the door)
                    Assert.IsTrue(StandingPiece.BackToAWall(l, l.PointOfInterest), $"seed {seed} ({l.Kind}): its back is to a wall");
                    Assert.IsNull(StandingPiece.Trouble(l, l.PointOfInterest), $"seed {seed} ({l.Kind})");
                    found++;
                }
                Assert.Greater(l.Crates.Count, 0);
                Assert.IsTrue(l.Crates.All(c => l.Props[c].Kind == PropKind.Crate));
                Assert.Greater((l.ExitHatchPosition - l.HatchPosition).magnitude, 8f, $"seed {seed}: the exit is away from the entry");
            }
            Assert.Greater(found, 3, "the sample has offices, a hospital, a garage");
        }

        [Test]
        public void TheMedTableIsOnlyInAHospitalAndAnApartmentBlockHasNoPointOfInterest()
        {
            foreach (Location at in System.Enum.GetValues(typeof(Location)))
                if (at != Location.Hospital) Assert.AreNotEqual(PropKind.MedTable, HouseFeatures.PointOfInterestKind(at), $"{at}: no med table");
            Assert.IsNull(HouseFeatures.PointOfInterestKind(Location.Apartments), "an apartment block's find is the shelter map");
            // an apartment block, as the game builds it: no med table, workbench or console anywhere in it
            int seed = Enumerable.Range(1, 400).First(s => HouseKinds.Of(s, s % 5) == HouseKind.Apartments);
            var l = TestHouses.Get(seed, seed % 5);
            Assert.AreEqual(-1, l.PointOfInterest);
            Assert.IsFalse(l.Props.Any(p => p.Kind is PropKind.MedTable or PropKind.Workbench or PropKind.Programmer), $"{seed}/{seed % 5}: a point of interest in an apartment block");
            Assert.GreaterOrEqual(l.MapFlat, 0, $"{seed}/{seed % 5}: the shelter map is its find");
        }

        [Test]
        public void DiamondsAreWorthMoreThanTheirCellAndToolsBurnGrey()
        {
            Assert.Greater(ItemCatalog.Value(ItemCatalog.Diamond, 1), ItemCatalog.Value(3, 1), "a one-cell diamond is worth more than a 4-cell thing of its colour");
            Assert.AreEqual(ItemCatalog.Cells(ItemCatalog.Key) * ItemCatalog.Value(0, 0), ItemCatalog.Value(ItemCatalog.Key, 4), "tools burn at the grey rate, whatever their colour");
            Assert.IsFalse(ItemCatalog.IsLoot(ItemCatalog.Stun));
        }

        [Test]
        public void TheCarsFloorTakesAnyNumberOfThingsLoose()
        {
            var floor = new[] { new CargoArea(Rect.MinMaxRect(-50f, 0f, 50f, 100f)), new CargoArea(Rect.MinMaxRect(60f, 0f, 90f, 30f)) };
            bool OnFloor(CargoItem e) => floor.Any(a => a.Up == e.Up && a.Spot.Contains(new Vector2(e.X, e.Z)));
            byte one = (byte)Enumerable.Range(0, ItemCatalog.Shapes.Length).First(s => ItemCatalog.Cells(s) == 1);
            var bed = new Cargo();

            // let go on a clear floor: it lies where it was let go, turned as it was put
            var first = bed.Put(one, 2, new Vector3(10f, 0f, 40f), Cargo.YawOf(90f), floor);
            Assert.AreEqual(new Vector3(10f, 0f, 40f), first.Spot, "where it was let go (on the floor's grid)");
            var (position, rotation) = Cargo.Place(first);
            Assert.AreEqual(new Vector3(0.1f, 0f, 0.4f), position);
            Assert.AreEqual(90f, rotation.eulerAngles.y, 1.5f, "turned as it was put");

            // let go on it: the next one slides off to the nearest clear spot
            var second = bed.Put(one, 2, new Vector3(10f, 0f, 40f), 0, floor);
            Assert.GreaterOrEqual(Vector3.Distance(first.Spot, second.Spot), Cargo.Radius(one) * 2f - 1f, "clear of the first (to the whole centimetre it keeps)");
            Assert.Less(Vector3.Distance(first.Spot, second.Spot), Cargo.Radius(one) * 2f + 7f, "but beside it");

            // let go off the floor (on a seat, on the cushion): onto the floor's nearest spot
            var off = bed.Put(one, 0, new Vector3(55f, 0f, 80f), 0, floor);
            Assert.IsTrue(OnFloor(off), "on the floor");

            // no end: a hundred things, every one on the floor, piled once there is no clear spot
            for (int i = 0; i < 100; i++) bed.Put((byte)(i % 8), 1, new Vector3(0f, 0f, 50f), 0, floor);
            Assert.AreEqual(103, bed.Count);
            foreach (var e in bed.Items) Assert.IsTrue(OnFloor(e), $"{e.Spot} on the floor");

            // the biggest first, all of them
            var all = new Cargo();
            all.PutAll(Enumerable.Range(0, 12).Select(i => ((byte)(i % 8), (byte)1)), new Vector3(0f, 0f, 50f), floor);
            Assert.AreEqual(12, all.Count);
            Assert.GreaterOrEqual(ItemCatalog.Cells(all.Items[0].Shape), ItemCatalog.Cells(all.Items[11].Shape));

            // packed for the network, negative spots too; taken off
            var item = new CargoItem { Shape = 5, Color = 3, X = -87, Z = 260, Yaw = 200, Up = 132 };
            Assert.AreEqual(item, CargoItem.Unpack(item.Pack()));
            int version = bed.Version;
            Assert.IsTrue(bed.Remove(first));
            Assert.AreEqual(-1, bed.IndexOf(first));
            Assert.Greater(bed.Version, version);
            Assert.AreEqual(new Vector3(3f, 0f, 4f), Cargo.Settle(one, new Vector3(3f, 7f, 4f), null, bed.Items, out int on), "a car with no floor: where it was let go");
            Assert.AreEqual(-1, on);
        }

        /// <summary>
        /// Shelves over the floor: a thing let go over a board lands on it, one let go under it — on the floor there, one let go
        /// elsewhere in the car — on the floor before the shelves are used; what is too tall for a shelf or longer than it goes to
        /// the floor; a long thing lies along its shelf; things on one board do not push those on another aside.
        /// </summary>
        [Test]
        public void AThingLetGoOverAShelfLandsOnIt()
        {
            var places = new[]
            {
                new CargoArea(Rect.MinMaxRect(0f, 0f, 60f, 150f), 0, 50f),
                new CargoArea(Rect.MinMaxRect(0f, 0f, 45f, 150f), 60, 40f),
                new CargoArea(Rect.MinMaxRect(0f, 0f, 40f, 150f), 110, 60f),
            };
            byte one = (byte)Enumerable.Range(0, ItemCatalog.Shapes.Length).First(s => ItemCatalog.Cells(s) == 1);
            var bed = new Cargo();
            Assert.AreEqual(60, bed.Put(one, 1, new Vector3(20f, 75f, 60f), 0, places).Up, "over the lower board");
            Assert.AreEqual(110, bed.Put(one, 1, new Vector3(20f, 130f, 60f), 0, places).Up, "over the upper one");
            Assert.AreEqual(0, bed.Put(one, 1, new Vector3(20f, 30f, 60f), 0, places).Up, "under the boards: the floor");
            Assert.AreEqual(0, bed.Put(one, 1, new Vector3(200f, 100f, 60f), 0, places).Up, "aside of them: the floor first");
            foreach (var e in bed.Items) Assert.IsTrue(places.First(a => a.Up == e.Up).Spot.Contains(new Vector2(e.X, e.Z)));
            var again = bed.Put(one, 1, new Vector3(20f, 75f, 60f), 0, places);
            Assert.IsTrue(again.Up == 60 && Vector3.Distance(again.Spot, bed.Items[0].Spot) >= Cargo.Radius(one) * 2f - 1f, "beside the one on the same board");

            for (byte shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
            {
                var size = ItemCatalog.ModelSize(shape) * 100f;
                var item = new Cargo().Put(shape, 1, new Vector3(20f, 75f, 60f), 0, places);
                var area = places.First(a => a.Up == item.Up);
                if (places.Any(a => a.Takes(shape))) Assert.IsTrue(area.Takes(shape), $"{shape}: where it fits (its height {size.y:0} cm)");
                if (size.x > 45f && item.Up == 60) Assert.AreEqual(90f, Mathf.Abs(Mathf.DeltaAngle(0f, item.Yaw * 360f / 256f)), 1.5f, $"{shape}, {size.x:0} cm long: along the shelf");
            }
        }

        [Test]
        public void ThePickupAcceleratesBrakesReversesAndTurns()
        {
            var car = new CarPhysics(new CarSettings());
            for (int i = 0; i < 300; i++) car.Step(new CarInput { Throttle = 1f }, 0.02f);
            Assert.AreEqual(car.Settings.MaxSpeed, car.Speed, 0.01f, "top speed");
            float before = car.Speed;
            car.Step(new CarInput { Throttle = -1f }, 0.1f);
            Assert.Less(car.Speed, before);
            Assert.Greater(car.Speed, 0f, "the pedal the other way brakes first");
            for (int i = 0; i < 400; i++) car.Step(new CarInput { Throttle = -1f }, 0.02f);
            Assert.AreEqual(-car.Settings.MaxReverse, car.Speed, 0.01f, "then reverses");
            var turn = new CarPhysics(new CarSettings());
            float yaw = 0f;
            for (int i = 0; i < 100; i++) yaw += turn.Step(new CarInput { Throttle = 0.5f, Steer = 1f }, 0.02f).yaw;
            Assert.Greater(yaw, 10f, "right turns right");
            Assert.AreEqual(turn.SteerLimit(0f), turn.SteerLimit(turn.Settings.FullLockSpeed), 1e-3f, "all the lock at the speed a tunnel is turned into");
            Assert.Less(turn.SteerLimit(10f), turn.SteerLimit(turn.Settings.FullLockSpeed), "less lock at speed");
            Assert.Less(turn.TurningRadius, 6f, "it turns round in the sewer's hall");
        }

        [Test]
        public void TheSewerIsDifferentEveryTimeAndJoinsUp()
        {
            var a = SewerPlan.Make(5, 0);
            var b = SewerPlan.Make(5, 1);
            var again = SewerPlan.Make(5, 0);
            CollectionAssert.AreEqual(a.Segments.Select(s => s.Variant), again.Segments.Select(s => s.Variant), "the same on every peer");
            Assert.IsTrue(a.Segments.Select(s => s.Variant).SequenceEqual(b.Segments.Select(s => s.Variant)) == false || a.LampColor != b.LampColor || a.Segments.Count != b.Segments.Count,
                "another stretch after another house");
            for (int i = 1; i < a.Segments.Count; i++)
                Assert.AreEqual(a.Segments[i - 1].X + SewerPlan.SegmentLength, a.Segments[i].X, 0.001f, "segments join end to end");
            Assert.Greater(a.GateX, a.CarX, "the car waits behind the gate");
            Assert.Greater(a.ExitLadderX, a.GateX, "the team comes down past it");
            Assert.AreEqual(a.Segments[^1].X + SewerPlan.SegmentLength, a.HubX, 0.001f);
            var start = SewerPlan.Make(5, -1);
            Assert.Less(start.GateX, 0f, "the start of a run has no gate");
            Assert.Less(start.ExitLadderX, 0f);
        }

        [Test]
        public void SoundsFromOtherFloorsAreMuffled()
        {
            Assert.AreEqual(1f, AudioRules.FloorFactor(1.6f, 0.2f, 0.12f), "the same floor");
            Assert.AreEqual(0.12f, AudioRules.FloorFactor(1.6f, 1.6f + LevelMetrics.FloorHeight, 0.12f), 1e-4f, "one floor up");
            Assert.Less(AudioRules.FloorFactor(1.6f, 1.6f + 2 * LevelMetrics.FloorHeight, 0.12f), 0.02f, "two floors up");
            Assert.AreEqual(1f, AudioRules.FloorFactor(1.6f, 2.9f, 0.12f), "a ceiling robot of this floor");
            Assert.AreNotEqual(AudioRules.VoicePitch(RobotKind.Thumper), AudioRules.VoicePitch(RobotKind.Drone), "robots speak in their own voices");
        }
    
        [Test]
        public void NoKeyDoorShutsAnAtriumAPlayerCouldDropInto()
        {
            int doors = 0;
            foreach (var l in TestHouses.Sample)
                foreach (var k in l.KeyDoors)
                {
                    doors++;
                    foreach (int r in k.Rooms)
                        Assert.AreEqual(1, l.Plan.Rooms[r].Levels, $"seed {l.Seed}: behind the key door is a room {l.Plan.Rooms[r].Levels} storeys high (a gallery above looks into it)");
                }
            Assert.Greater(doors, 0);
        }

        [Test]
        public void ThemedRoomsAreFurnishedAsWhatTheyAre()
        {
            var signature = new Dictionary<RoomType, PropKind[]>
            {
                [RoomType.Gym] = new[] { PropKind.Treadmill, PropKind.ExerciseBike, PropKind.WeightBench, PropKind.DumbbellRack, PropKind.PunchingBag,
                    PropKind.RowingMachine, PropKind.PowerCage, PropKind.KettlebellRack, PropKind.MatRack, PropKind.CableMachine },
                [RoomType.Library] = new[] { PropKind.TallBookcase, PropKind.ReadingTable, PropKind.Globe,
                    PropKind.CardCatalog, PropKind.StudyCarrel, PropKind.Lectern, PropKind.WingbackChair, PropKind.BookCart },
                [RoomType.CopyRoom] = new[] { PropKind.Copier, PropKind.PaperStack, PropKind.MailShelf, PropKind.Shredder,
                    PropKind.Plotter, PropKind.WorkTable, PropKind.SupplyShelf, PropKind.MailCart, PropKind.PaperBin },
                [RoomType.ControlRoom] = new[] { PropKind.MonitorWall, PropKind.ConsoleDesk,
                    PropKind.MapBoard, PropKind.RadioRack, PropKind.OperatorChair, PropKind.SupervisorDesk, PropKind.AlarmPanel },
                [RoomType.Lab] = new[] { PropKind.LabBench, PropKind.DentalLabBench, PropKind.GlazingBench, PropKind.PartsCabinet, PropKind.RobotArm,
                    PropKind.ClinicBench, PropKind.LabIsland, PropKind.BiosafetyCabinet, PropKind.BloodAnalyser, // (a hospital's clinical lab: ClinicLabFurnishing)
                    PropKind.FumeHood, PropKind.Printer3d, PropKind.ComponentShelf, PropKind.RobotTable, PropKind.ScopeCart },
                [RoomType.NapRoom] = new[] { PropKind.SleepPod, PropKind.Hammock, PropKind.BeanBag,
                    PropKind.BunkBed, PropKind.Daybed, PropKind.CurtainDivider, PropKind.FloorCushions, PropKind.NightTable },
                [RoomType.Studio] = new[] { PropKind.MixingDesk, PropKind.MicStand, PropKind.AcousticPanel, PropKind.DrumKit,
                    PropKind.GuitarStand, PropKind.SynthStand, PropKind.VocalBooth, PropKind.AmpCabinet, PropKind.StudioCouch },
                [RoomType.LockerRoom] = new[] { PropKind.Lockers, PropKind.ShowerStall, PropKind.Bench,
                    PropKind.TowelShelf, PropKind.LaundryCart, PropKind.BenchIsland, PropKind.WeighingScale, PropKind.ShoeRack },
                [RoomType.Infirmary] = new[] { PropKind.HospitalBed, PropKind.MedicineCabinet, PropKind.PrivacyScreen, PropKind.DentalChair, PropKind.DentalCounter, PropKind.EyeExamUnit, PropKind.TrialLensCabinet,
                    PropKind.ExamTable, PropKind.Wheelchair, PropKind.IvStand, PropKind.DoctorDesk, PropKind.DefibCabinet,
                    PropKind.PatientRecliner, PropKind.InstrumentTable }, // (a general hospital's infusion and procedure rooms: TreatmentFurnishing)
                [RoomType.GameRoom] = new[] { PropKind.PoolTable, PropKind.Foosball, PropKind.PingPongTable, PropKind.DartBoard, PropKind.BarCounter, PropKind.ArcadeMachine,
                    PropKind.AirHockey, PropKind.PokerTable, PropKind.Jukebox, PropKind.Pinball, PropKind.GamingCorner },
            };
            var seen = new HashSet<RoomType>();
            var bare = new List<string>();
            int themed = 0;
            foreach (var l in TestHouses.Sample)
                foreach (var r in l.Rooms)
                {
                    if (!signature.TryGetValue(r.Type, out var kinds) || r.Area < 12f || r.Id == l.HiddenRoom || r.Id == l.VaultRoom) continue; // the vault is a bank vault inside
                    seen.Add(r.Type);
                    themed++;
                    bool has = l.Props.Any(p => kinds.Contains(p.Kind) && l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == r.Id);
                    if (!has) bare.Add($"seed {l.Seed}: {r.Type} {r.Area:0} m²");
                }
            Assert.Greater(seen.Count, 4, "the shared houses have themed rooms: " + string.Join(", ", seen));
            // a small room with doors on every wall may have no wall left for its piece: a few, not many (one in ten)
            Assert.LessOrEqual(bare.Count, Mathf.Max(3, themed / 10), $"themed rooms without their furniture (of {themed}): " + string.Join("; ", bare));
        }
    }
}
