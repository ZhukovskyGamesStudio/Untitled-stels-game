using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A hospital's signs belong to its building (user, 2026-12-30): the robots' rooms keep the hospital's plates, doctors have names,
    /// some plates are damaged (<see cref="SignWear"/>, <see cref="HospitalNames"/>).
    /// </summary>
    public sealed class SignWearTests
    {
        static System.Collections.Generic.IEnumerable<LevelLayout> Hospitals() => TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4).Concat(TestHouses.Many(
            TestHouses.FirstKeys(HouseKind.Hospital, 12, seed => 2 + seed % 4).Select(k => new TestHouses.Spec(k.Seed, k.Level, new BuildingSettings { ProgramFirstHospitals = true }))));

        [Test]
        public void NoPlateGivesTheRobotsRoomsAway()
        {
            int taken = 0, marked = 0, all = 0;
            foreach (var l in Hospitals())
            {
                bool clinic = ClinicRooms.SpecialtyOf(l.Seed) != HospitalSpecialty.General;
                foreach (var p in RoomPlates.Of(l))
                {
                    all++;
                    var room = l.Plan.Rooms[p.Room];
                    if (!RoomTitles.Taken(l, room))
                    {
                        Assert.AreEqual(PlateMark.None, p.Mark, $"{l.Seed}: {p.Title} is not theirs");
                        continue;
                    }
                    taken++;
                    if (p.Mark != PlateMark.None) marked++;
                    Assert.AreNotEqual("staffonly", p.Title, $"{l.Seed}: the {room.Type}'s plate");
                    CollectionAssert.Contains(RoomTitles.All, p.Title);
                    if (clinic) Assert.IsFalse(p.Title is "ward" or "ultrasound", $"{l.Seed}: a clinic's {p.Title}");
                    Assert.AreEqual(0, p.Person, "nobody's name on it");
                }
            }
            Assert.Greater(taken, 20);
            Assert.That(marked, Is.InRange(1, taken * 0.55f), $"{marked} of {taken} marked");
            TestContext.WriteLine($"{all} plates, {taken} of the robots' rooms, {marked} marked");
        }

        [Test]
        public void ADoctorHasOneNameAndNobodyComesTwice()
        {
            var styles = new System.Collections.Generic.HashSet<NameStyle>();
            foreach (var l in Hospitals())
            {
                var style = HospitalNames.StyleOf(l.Seed);
                styles.Add(style);
                var named = RoomPlates.Of(l).Where(p => p.Person > 0).ToList();
                if (style == NameStyle.None) Assert.IsEmpty(named, $"{l.Seed}: no names here");
                foreach (var p in named)
                {
                    Assert.AreEqual(style == NameStyle.Card, p.Card);
                    Assert.IsTrue(HospitalNames.Personal(l.Plan.Rooms[p.Room].Post), $"{l.Seed}: {p.Title} is nobody's own");
                    Assert.IsFalse(p.Over || p.Wear is PlateWear.Hanging or PlateWear.Gone, "no room for a name under it");
                }
                foreach (var g in named.GroupBy(p => p.Person)) Assert.AreEqual(1, g.Select(p => p.Room).Distinct().Count(), $"{l.Seed}: person {g.Key} in two rooms");
                foreach (var g in named.GroupBy(p => p.Room)) Assert.AreEqual(1, g.Select(p => p.Person).Distinct().Count(), $"{l.Seed}: room {g.Key} of two people");
            }
            Assert.AreEqual(3, styles.Count, "plates, cards and none");
            for (int i = 1; i <= HospitalNames.People; i++) Assert.IsTrue(Loc.Has(HospitalNames.KeyOf(i)), HospitalNames.KeyOf(i));
            Assert.IsFalse(Loc.Has(HospitalNames.KeyOf(HospitalNames.People + 1)), "every name of the list is used");
        }

        [Test]
        public void AFewPlatesAreDamagedInAKeptHospitalAndMoreInAPoorOne()
        {
            float Hurt(NameStyle style)
            {
                int hurt = 0, all = 0;
                foreach (int seed in Enumerable.Range(1, 400).Where(s => HospitalNames.StyleOf(s) == style))
                    for (int i = 0; i < 40; i++, all++)
                        if (SignWear.Of(seed, i, false, false).wear != PlateWear.Sound) hurt++;
                return hurt / (float)all;
            }
            Assert.AreEqual(SignWear.KeptShare, Hurt(NameStyle.Plate), 0.03f);
            Assert.AreEqual(SignWear.PoorShare, Hurt(NameStyle.Card), 0.03f);
            var met = new System.Collections.Generic.HashSet<PlateWear>();
            for (int i = 0; i < 3000; i++)
            {
                met.Add(SignWear.Of(7, i, false, false).wear);
                Assert.IsFalse(SignWear.Of(7, i, true, false).wear is PlateWear.Hanging or PlateWear.Gone, "over a doorway");
                var (tilt, row, _, _) = SignWear.OfPost(7, i, 4);
                Assert.LessOrEqual(Mathf.Abs(tilt), 1.8f, "a direction sign stays readable");
                Assert.That(row, Is.InRange(-1, 3));
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(PlateWear)).Length, met.Count, "every kind of damage comes");
        }

        [Test]
        public void ALostLetterIsNeverTheFirstAndTheRestStand()
        {
            foreach (string name in new[] { "X-ray", "Кабинет УЗИ", "Department of radiology", "7" })
                for (int roll = 1; roll < 60; roll++)
                {
                    string shown = SignWear.Lost(name, roll, "#FFFFFF20");
                    Assert.AreEqual(name, Regex.Replace(shown, "<.*?>", ""), "every letter keeps its place");
                    Assert.AreEqual(name[0], shown[0]);
                    int lost = Regex.Matches(shown, "<color").Count;
                    Assert.That(lost, Is.InRange(name.Length > 1 ? 1 : 0, 2));
                }
        }

        [Test]
        public void APlateShowsWhatHappenedToIt()
        {
            foreach (var prefab in TestAssets.LevelArt.RoomPlates)
            {
                var go = Object.Instantiate(prefab);
                try
                {
                    var plate = go.GetComponent<RoomPlate>();
                    RoomPlateSpot Spot(PlateWear wear, bool doorAtX = false) => new() { Number = 214, Title = "xray", Unit = HospitalUnit.Diagnostics, Wear = wear, DoorAtX = doorAtX, Roll = 5 };
                    plate.Show(Spot(PlateWear.Sound));
                    Assert.IsTrue(plate.Plate.gameObject.activeSelf);
                    Assert.IsFalse(plate.Patch.activeSelf || plate.Crack.activeSelf || plate.Crossed.activeSelf || plate.Stamped.activeSelf || plate.NamePlate.activeSelf || plate.NameCard.activeSelf);
                    Assert.Less(plate.Plate.localPosition.magnitude, 1e-5f);
                    foreach (bool doorAtX in new[] { false, true })
                    {
                        plate.Show(Spot(PlateWear.Hanging, doorAtX));
                        var middle = plate.Plate.localPosition;
                        Assert.Greater(middle.x * (doorAtX ? -1f : 1f), 0.1f, "away from the door");
                        Assert.Less(middle.y, -0.05f, "down");
                        // (the screw that holds stays where it is)
                        var screw = new Vector3((doorAtX ? -1f : 1f) * plate.Screw.x, plate.Screw.y, 0f);
                        Assert.Less((plate.Plate.localPosition + plate.Plate.localRotation * screw - screw).magnitude, 1e-4f);
                        Assert.IsTrue(plate.Patch.activeSelf);
                    }
                    plate.Show(Spot(PlateWear.Gone));
                    Assert.IsTrue(plate.Patch.activeSelf && !plate.Plate.gameObject.activeSelf);
                    var named = Spot(PlateWear.Sound);
                    (named.Person, named.Doctor) = (1, true);
                    plate.Show(named);
                    Assert.IsTrue(plate.NamePlate.activeSelf && !plate.NameCard.activeSelf);
                    Assert.AreEqual(Loc.F("room.dr", Loc.T(HospitalNames.KeyOf(1))), plate.PlateName.text);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }
    }
}
