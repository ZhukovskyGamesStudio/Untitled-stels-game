using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A hospital as a building (user, 2026-12-16: the street entrance and the reception, visitors' and surgery lifts, no two
    /// alike): its character by the seed, its main doors and the ambulances', the canopies over them, the reception desk in the
    /// lobby, the lifts whose landings open into the way through every floor.
    /// </summary>
    public class HospitalBuildingTests
    {
        static List<LevelLayout> Houses() => TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4);

        static string Name(LevelLayout l) => $"{l.Seed}/{l.LevelIndex}";

        [Test]
        public void HospitalsDifferInWhatTheyAreFor()
        {
            var seen = new Dictionary<HospitalCharacter, int>();
            var programs = new HashSet<string>();
            for (int seed = 1; seed <= 200; seed++)
            {
                var p = HospitalProfile.Of(seed);
                Assert.AreEqual(p.Theatres, HospitalProfile.Of(seed).Theatres, "the same hospital from the same seed");
                seen[p.Character] = seen.GetValueOrDefault(p.Character) + 1;
                programs.Add($"{p.Character} {p.Emergency} {p.Exams} {p.Imaging} {p.Labs} {p.Theatres} {p.LobbyFront} {p.VisitorLifts}");
                bool clinic = ClinicRooms.SpecialtyOf(seed) != HospitalSpecialty.General;
                Assert.AreEqual(clinic, p.Character == HospitalCharacter.Clinic, $"{seed}: a dental or eye clinic is a clinic");
                if (clinic) Assert.IsFalse(p.Emergency || p.BedLift, $"{seed}: a clinic has no ambulances and no surgery lift");
                Assert.LessOrEqual(p.VisitorLifts + (p.BedLift ? 1 : 0), LiftRules.Most, $"{seed}: the network carries so many lifts");
            }
            foreach (HospitalCharacter kind in System.Enum.GetValues(typeof(HospitalCharacter))) Assert.Greater(seen.GetValueOrDefault(kind), 0, $"no {kind} hospital in 200");
            Assert.Greater(programs.Count, 120, "different programs in 200 hospitals");
        }

        [Test]
        public void EveryHospitalHasItsMainDoorsIntoTheLobby()
        {
            int wanted = 0, emergency = 0;
            foreach (var l in Houses())
            {
                var main = l.Doorways.Where(d => d.Exterior && d.Street == StreetDoor.Main).ToList();
                Assert.That(main.Count, Is.InRange(1, 2), $"{Name(l)}: main doors");
                foreach (var d in main)
                {
                    Assert.AreEqual(l.Ground, d.Floor, $"{Name(l)}: from the street");
                    Assert.AreEqual(l.LobbyRoom, Mathf.Max(d.RoomA, d.RoomB), $"{Name(l)}: into the lobby");
                }
                int ambulances = l.Doorways.Count(d => d.Street == StreetDoor.Emergency);
                if (!HospitalProfile.Of(l.Seed).Emergency) { Assert.AreEqual(0, ambulances, $"{Name(l)}: no emergency entrance"); continue; }
                wanted++;
                if (ambulances == 1) emergency++;
                foreach (var d in l.Doorways.Where(d => d.Street == StreetDoor.Emergency))
                    Assert.AreEqual(RoomType.Infirmary, l.Rooms[Mathf.Max(d.RoomA, d.RoomB)].Type, $"{Name(l)}: the ambulances' door opens into a treatment room");
            }
            Assert.GreaterOrEqual(emergency, wanted * 0.8f, $"emergency entrances: {emergency} of {wanted}");
        }

        [Test]
        public void ACanopyMarksTheEntranceAndKeepsOffTheHouse()
        {
            foreach (var l in Houses())
            {
                int front = CityPlan.FrontOf(l);
                var site = YardSite.Of(l, front, CityPlan.LotOf(new Rect(0f, 0f, l.SizeX, l.SizeZ), front, l.Seed));
                var plain = YardSite.Of(l, front, site.Lot);
                for (int i = 0; i < plain.Doors.Count; i++) plain.Doors[i] = new YardDoor { At = plain.Doors[i].At, Out = plain.Doors[i].Out, Width = plain.Doors[i].Width };
                var city = new City();
                YardPlan.Make(site, city);
                var bare = new City();
                YardPlan.Make(plain, bare);
                int High(City c) => c.Boxes.Count(b => b.Bounds.max.y > 2.5f);
                Assert.AreEqual(0, High(bare), $"{Name(l)}: only a canopy is that high in a yard");
                foreach (var door in site.Doors.Where(d => d.Street != StreetDoor.Plain))
                    Assert.IsTrue(city.Boxes.Any(b => b.Bounds.min.y > 2.5f && b.Bounds.min.y < 3.5f && Over(b.Bounds, door.At + door.Out * 0.8f)), $"{Name(l)}: a roof over the {door.Street} doors at {door.At}");
                YardPlanTests.NothingOnTheHouse(Name(l), site);
                YardPlanTests.ClearPaths(Name(l), site);
            }
        }

        static bool Over(Bounds b, Vector2 p) => p.x > b.min.x && p.x < b.max.x && p.y > b.min.z && p.y < b.max.z;

        [Test]
        public void AGeneralHospitalsLobbyHasItsReception()
        {
            int lobbies = 0, desks = 0;
            foreach (var l in Houses().Where(l => ClinicRooms.SpecialtyOf(l.Seed) == HospitalSpecialty.General))
            {
                lobbies++;
                if (l.Props.Any(p => p.Kind == PropKind.ReceptionDesk && l.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == l.LobbyRoom)) desks++;
            }
            Assert.Greater(lobbies, 2);
            Assert.AreEqual(lobbies, desks, "a reception desk in the lobby of every general hospital");
        }

        [Test]
        public void TheLiftsStandAboveEachOtherAndOpenIntoTheWayThroughTheFloor()
        {
            int lifts = 0, beds = 0, wanted = 0;
            foreach (var l in Houses())
            {
                Assert.That(l.Lifts.Count, Is.InRange(1, LiftRules.Most), $"{Name(l)}: lifts");
                lifts += l.Lifts.Count;
                beds += l.Lifts.Count(x => x.Beds);
                if (HospitalProfile.Of(l.Seed).BedLift) wanted++;
                if (l.PlanAttempt < LevelGenerator.WaysUpAttempts) Assert.IsTrue(LiftPlanner.LandingsOpen(l.Plan), $"{Name(l)}: a landing off the corridors");
                Assert.AreEqual(l.Lifts.Count * (l.Floors - l.Ground), l.Doorways.Count(d => d.Kind == EdgeType.Lift), $"{Name(l)}: a doorway for each lift on every floor");
                foreach (var lift in l.Lifts)
                    for (int f = 0; f < l.Floors; f++)
                    {
                        foreach (var p in lift.Well.allPositionsWithin) Assert.AreEqual(CellKind.Pocket, l.Plan.KindAt(f, p.x, p.y), $"{Name(l)}: the shaft is sealed on floor {f}");
                        Assert.IsFalse(l.Stairs.Any(s => l.Plan.Rooms[s.Room].Bounds.Overlaps(lift.Area)), $"{Name(l)}: the shaft is clear of the stairs");
                    }
                foreach (var r in l.Rooms.Where(r => l.IsLiftLobby(r.Id)))
                {
                    bool Its(int door)
                    {
                        var d = DoorRules.DoorwayAt(l, l.AutoDoors[door].position);
                        return d.RoomA == r.Id || d.RoomB == r.Id;
                    }
                    Assert.IsFalse(l.KeyDoors.Any(k => Its(k.Door)), $"{Name(l)}: no key door before the lifts");
                    Assert.IsFalse(l.LockedDoors.Any(Its), $"{Name(l)}: no lock before the lifts");
                    Assert.AreNotEqual(r, l.ExitRoom, $"{Name(l)}: the way out is not before the lifts");
                }
                for (int i = 0; i < l.Lifts.Count; i++)
                    for (int k = 0; k < i; k++) Assert.IsFalse(l.Lifts[i].Area.Overlaps(l.Lifts[k].Area), $"{Name(l)}: two lifts in one shaft");
            }
            Assert.GreaterOrEqual(beds, wanted * 0.7f, $"surgery lifts: {beds} of {wanted}");
        }

        [Test]
        public void ALiftsButtonKnowsItsLiftAndFloor()
        {
            for (int lift = 0; lift < LiftRules.Most; lift++)
                for (int floor = 0; floor < 9; floor++)
                {
                    int key = LiftRules.Key(lift, floor);
                    Assert.AreEqual((lift, floor), (LiftRules.LiftOf(key), LiftRules.FloorOf(key)));
                }
        }

        [Test]
        public void OnlyHospitalsHaveTheseThings()
        {
            foreach (var (kind, _, l) in TestHouses.Kinds(3))
            {
                if (kind == HouseKind.Hospital) continue;
                Assert.IsFalse(l.Doorways.Any(d => d.Street != StreetDoor.Plain), $"{kind}: no canopy doors");
                if (kind != HouseKind.Apartments) Assert.AreEqual(0, l.Lifts.Count, $"{kind}: no lifts");
            }
        }
    }
}
