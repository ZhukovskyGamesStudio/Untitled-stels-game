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
                    var pose = l.AutoDoors[k.Door];
                    int i = l.Doorways.FindIndex(d => (d.Position - pose.position).sqrMagnitude < 0.1f);
                    Assert.GreaterOrEqual(i, 0);
                    var without = HouseFeatures.Reach(l.Plan, l.Stairs, l.LobbyRoom, true, i);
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
            int tall = 0, backed = 0;
            var loose = new List<string>();
            foreach (var l in TestHouses.Sample)
            {
                int seed = l.Seed;
                if (l.Location is Location.Apartments or Location.Abandoned) Assert.AreEqual(-1, l.PointOfInterest, $"seed {seed}: no piece of furniture to find ({l.Location})");
                else
                {
                    Assert.GreaterOrEqual(l.PointOfInterest, 0, $"seed {seed} ({l.Kind})");
                    Assert.AreEqual(HouseFeatures.PointOfInterestKind(l.Location), l.Props[l.PointOfInterest].Kind);
                }
                if (l.PointOfInterest >= 0 && PropFootprints.Tall.Contains(l.Props[l.PointOfInterest].Kind))
                {
                    tall++;
                    var p = l.Props[l.PointOfInterest];
                    var f = PropFootprints.FootprintOf(p.Kind); // (as placed: scaled to the place it took; 0 = 1)
                    float k = p.Scale > 0f ? p.Scale : 1f;
                    if (HouseFeatures.AtAWall(l, p, new Rect(f.x * k, f.y * k, f.width * k, f.height * k))) backed++;
                    else loose.Add($"{seed}/{l.LevelIndex} {l.Kind} {p.Kind} scale {k:0.00} in {l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Type}");
                }
                Assert.Greater(l.Crates.Count, 0);
                Assert.IsTrue(l.Crates.All(c => l.Props[c].Kind == PropKind.Crate));
                Assert.Greater((l.ExitHatchPosition - l.HatchPosition).magnitude, 8f, $"seed {seed}: the exit is away from the entry");
            }
            // the console is built to stand with its back to a wall (it stood in a locker room's middle, its bare back to the door)
            Assert.Greater(tall, 0, "the sample has offices");
            // (the rule prefers a wall and falls back to a big free place — HouseFeatures.PointOfInterest: of a sample of
            // seven one may; the ceiling grid moved a duct grate and its desk, and one house's console took the fallback)
            Assert.GreaterOrEqual(backed, Mathf.Min(tall * 0.9f, tall - 1), $"a tall point of interest stands at a wall: {backed} of {tall}; not: {string.Join("; ", loose)}");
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
            var floor = new[] { Rect.MinMaxRect(-50f, 0f, 50f, 100f), Rect.MinMaxRect(60f, 0f, 90f, 30f) };
            byte one = (byte)Enumerable.Range(0, ItemCatalog.Shapes.Length).First(s => ItemCatalog.Cells(s) == 1);
            var bed = new Cargo();

            // let go on a clear floor: it lies where it was let go, turned as it was put
            var first = bed.Put(one, 2, new Vector2(10f, 40f), Cargo.YawOf(90f), floor);
            Assert.AreEqual(new Vector2(10f, 40f), first.Spot, "where it was let go (on the floor's grid)");
            var (position, rotation) = Cargo.Place(first);
            Assert.AreEqual(new Vector3(0.1f, 0f, 0.4f), position);
            Assert.AreEqual(90f, rotation.eulerAngles.y, 1.5f, "turned as it was put");

            // let go on it: the next one slides off to the nearest clear spot
            var second = bed.Put(one, 2, new Vector2(10f, 40f), 0, floor);
            Assert.GreaterOrEqual(Vector2.Distance(first.Spot, second.Spot), Cargo.Radius(one) * 2f - 1f, "clear of the first (to the whole centimetre it keeps)");
            Assert.Less(Vector2.Distance(first.Spot, second.Spot), Cargo.Radius(one) * 2f + 7f, "but beside it");

            // let go off the floor (on a seat, on the cushion): onto the floor's nearest spot
            var off = bed.Put(one, 0, new Vector2(55f, 80f), 0, floor);
            Assert.IsTrue(floor.Any(r => r.Contains(off.Spot)), "on the floor");

            // no end: a hundred things, every one on the floor, piled once there is no clear spot
            for (int i = 0; i < 100; i++) bed.Put((byte)(i % 8), 1, new Vector2(0f, 50f), 0, floor);
            Assert.AreEqual(103, bed.Count);
            foreach (var e in bed.Items) Assert.IsTrue(floor.Any(r => r.Contains(e.Spot)), $"{e.Spot} on the floor");

            // the biggest first, all of them
            var all = new Cargo();
            all.PutAll(Enumerable.Range(0, 12).Select(i => ((byte)(i % 8), (byte)1)), new Vector2(0f, 50f), floor);
            Assert.AreEqual(12, all.Count);
            Assert.GreaterOrEqual(ItemCatalog.Cells(all.Items[0].Shape), ItemCatalog.Cells(all.Items[11].Shape));

            // packed for the network, negative spots too; taken off
            var item = new CargoItem { Shape = 5, Color = 3, X = -87, Z = 260, Yaw = 200 };
            Assert.AreEqual(item, CargoItem.Unpack(item.Pack()));
            int version = bed.Version;
            Assert.IsTrue(bed.Remove(first));
            Assert.AreEqual(-1, bed.IndexOf(first));
            Assert.Greater(bed.Version, version);
            Assert.AreEqual(new Vector2(3f, 4f), Cargo.Settle(one, new Vector2(3f, 4f), null, bed.Items), "a car with no floor: where it was let go");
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
            Assert.Less(turn.SteerLimit(10f), turn.SteerLimit(0f), "less lock at speed");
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
        public void SoundsFromOtherFloorsAreMuffledAndLegsSwingWithSpeed()
        {
            Assert.AreEqual(1f, AudioRules.FloorFactor(1.6f, 0.2f, 0.12f), "the same floor");
            Assert.AreEqual(0.12f, AudioRules.FloorFactor(1.6f, 1.6f + LevelMetrics.FloorHeight, 0.12f), 1e-4f, "one floor up");
            Assert.Less(AudioRules.FloorFactor(1.6f, 1.6f + 2 * LevelMetrics.FloorHeight, 0.12f), 0.02f, "two floors up");
            Assert.AreEqual(1f, AudioRules.FloorFactor(1.6f, 2.9f, 0.12f), "a ceiling robot of this floor");
            Assert.Greater(PlayerRules.LegSwing(6f, false), PlayerRules.LegSwing(2f, false), "running: wider strides");
            Assert.Less(PlayerRules.LegSwing(3f, true), PlayerRules.LegSwing(3f, false), "crouched: shorter");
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
                    PropKind.FumeHood, PropKind.Printer3d, PropKind.ComponentShelf, PropKind.RobotTable, PropKind.ScopeCart },
                [RoomType.NapRoom] = new[] { PropKind.SleepPod, PropKind.Hammock, PropKind.BeanBag,
                    PropKind.BunkBed, PropKind.Daybed, PropKind.CurtainDivider, PropKind.FloorCushions, PropKind.NightTable },
                [RoomType.Studio] = new[] { PropKind.MixingDesk, PropKind.MicStand, PropKind.AcousticPanel, PropKind.DrumKit,
                    PropKind.GuitarStand, PropKind.SynthStand, PropKind.VocalBooth, PropKind.AmpCabinet, PropKind.StudioCouch },
                [RoomType.LockerRoom] = new[] { PropKind.Lockers, PropKind.ShowerStall, PropKind.Bench,
                    PropKind.TowelShelf, PropKind.LaundryCart, PropKind.BenchIsland, PropKind.WeighingScale, PropKind.ShoeRack },
                [RoomType.Infirmary] = new[] { PropKind.HospitalBed, PropKind.MedicineCabinet, PropKind.PrivacyScreen, PropKind.DentalChair, PropKind.DentalCounter, PropKind.EyeExamUnit, PropKind.TrialLensCabinet,
                    PropKind.ExamTable, PropKind.Wheelchair, PropKind.IvStand, PropKind.DoctorDesk, PropKind.DefibCabinet },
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
