using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The worker's arm: from over the bed it reaches the loot in front, grips it, carries it over the cab into the bed (and
    /// the other way to leave it); what it takes and where it stands; robbed, it finds out only when it reaches into the bed.
    /// </summary>
    public class WorkerCargoTests
    {
        const float Mid = (CargoMotion.DownAt + CargoMotion.UpFrom) / 2f;

        [Test]
        public void TheGripperRestsOverTheBedAndComesDownOnTheLootInFront()
        {
            var rest = CargoMotion.At(0f);
            Assert.That(Vector3.Distance(rest.Hand, CargoMotion.Rest), Is.LessThan(1e-4f));
            Assert.That(CargoMotion.Rest.z, Is.LessThan(0f), "over the bed, behind the cab");
            Assert.That(CargoMotion.Rest.y, Is.GreaterThan(CargoMotion.BedSpot.y + 0.3f), "clear of what lies in the bed");
            var down = CargoMotion.At(Mid);
            Assert.AreEqual(CargoMotion.FloorHeight + CargoMotion.GripHeight, down.Hand.y, 1e-3f, "the gripper on the thing on the floor");
            Assert.AreEqual(CargoMotion.StandOff(), down.Hand.z, 1e-3f, "where the loot lies");
            Assert.That(CargoMotion.StandOff(), Is.GreaterThan(CargoMotion.CabFront + 0.2f), "in front of the truck's nose");
            var end = CargoMotion.At(1f);
            Assert.That(Vector3.Distance(end.Hand, CargoMotion.Rest), Is.LessThan(1e-3f), "back at rest");
            Assert.IsFalse(end.Holding);
        }

        [Test]
        public void TheArmNeverStretchesPastItsLinksNorGoesThroughTheCab([Values(SwingKind.Pickup, SwingKind.PutDown, SwingKind.Shelve, SwingKind.Lift)] SwingKind k)
        {
            foreach (float surface in k == SwingKind.Lift ? new[] { 0.45f, 0.75f, CargoMotion.LiftMax } : new[] { CargoMotion.Surface(k) })
                for (int i = 0; i <= 100; i++)
                {
                    float t = i / 100f;
                    var p = CargoMotion.At(t, k, surface);
                    Assert.AreEqual(CargoMotion.UpperLength, Vector3.Distance(CargoMotion.Shoulder, p.Elbow), 1e-3f, $"upper link, t={t}");
                    Assert.AreEqual(CargoMotion.ForeLength, Vector3.Distance(p.Elbow, p.Hand), 1e-3f, $"fore link, t={t}");
                    Assert.AreEqual(0f, p.Hand.x, 1e-5f, "in the truck's middle plane");
                    Assert.That(p.Elbow.y, Is.GreaterThanOrEqualTo(Mathf.Min(CargoMotion.Shoulder.y, p.Hand.y) - 1e-3f), $"the elbow bends up, t={t}");
                    // over the cab the wrist — and the thing hanging under it — clear the roof
                    if (p.Hand.z > 0.02f && p.Hand.z < CargoMotion.CabFront)
                        Assert.That(p.Hand.y - (p.Holding ? CargoMotion.GripHeight : 0f), Is.GreaterThan(CargoMotion.CabTop), $"over the cab at t={t} ({k}, {surface})");
                    Assert.That(p.Grip, Is.InRange(0f, 1f));
                }
        }

        [Test]
        public void TakingTheThingRidesFromWhereItLayIntoTheBed([Values(SwingKind.Pickup, SwingKind.Lift)] SwingKind k)
        {
            float surface = k == SwingKind.Lift ? 0.75f : 0f;
            Assert.IsFalse(CargoMotion.At(CargoMotion.TouchAt - 0.01f, k, surface).Holding, "not before the gripper closed");
            var took = CargoMotion.At(CargoMotion.TouchAt, k, surface);
            Assert.IsTrue(took.Holding);
            Assert.That(Vector3.Distance(CargoMotion.CargoSpot(took), CargoMotion.Target(k, surface)), Is.LessThan(1e-3f), "it leaves the surface from where it lay");
            Assert.AreEqual(1f, took.Grip, 1e-3f, "gripped");
            var stowed = CargoMotion.At(CargoMotion.StowAt - 1e-3f, k, surface);
            Assert.That(Vector3.Distance(CargoMotion.CargoSpot(stowed), CargoMotion.BedSpot), Is.LessThan(0.02f), "let go on the bed's floor");
            Assert.AreEqual(CargoMotion.BedSpot, CargoMotion.CargoSpot(CargoMotion.At(1f, k, surface)), "in the bed after");
            Assert.IsTrue(CargoMotion.Touched(CargoMotion.TouchAt - 0.01f, CargoMotion.TouchAt + 0.01f));
            Assert.IsFalse(CargoMotion.Touched(CargoMotion.TouchAt + 0.01f, CargoMotion.TouchAt + 0.02f));
        }

        [Test]
        public void LeavingTheThingRidesFromTheBedToItsPlace([Values(SwingKind.PutDown, SwingKind.Shelve)] SwingKind k)
        {
            float surface = CargoMotion.Surface(k);
            var grabbed = CargoMotion.At(CargoMotion.GrabAt, k);
            Assert.IsTrue(grabbed.Holding);
            Assert.That(Vector3.Distance(CargoMotion.CargoSpot(grabbed), CargoMotion.BedSpot), Is.LessThan(1e-3f), "taken up from the bed's floor");
            var there = CargoMotion.At(CargoMotion.TouchAt - 1e-3f, k);
            Assert.IsTrue(there.Holding);
            Assert.That(Vector3.Distance(CargoMotion.CargoSpot(there), CargoMotion.Target(k, surface)), Is.LessThan(1e-3f), "set on its place");
            Assert.IsFalse(CargoMotion.At(CargoMotion.TouchAt, k).Holding, "let go: the server makes it a world item here");
            Assert.AreEqual(surface + CargoMotion.FloorHeight, CargoMotion.Target(k, surface).y, 1e-5f);
            if (k == SwingKind.PutDown) Assert.AreEqual(CargoMotion.FloorSpot, CargoMotion.Target(k, surface), "where the server spawns it");
        }

        [Test]
        public void IntoAShelfTheGripperGoesLevelFromItsFront()
        {
            const SwingKind k = SwingKind.Shelve;
            var target = CargoMotion.Over(CargoMotion.Target(k, CargoMotion.ShelfTop));
            float shelfFront = target.z - CargoMotion.ShelfDepth;
            for (int i = 0; i <= 200; i++)
            {
                float t = i / 200f;
                var p = CargoMotion.At(t, k);
                if (p.Hand.z <= shelfFront) continue;
                // past the shelf's front it is level with the board it serves: under the board above
                Assert.That(p.Hand.y, Is.LessThan(target.y + 0.08f), $"t={t}: over the board, not through the one above");
                Assert.That(p.Hand.y, Is.GreaterThan(CargoMotion.ShelfTop), $"t={t}: not through the board");
            }
            Assert.AreEqual(0.47f, CargoMotion.ShelfTop, 1e-5f, "the furnisher's lowest shelf level");
            Assert.That(CargoMotion.TimeOf(k, 1f), Is.GreaterThan(CargoMotion.TimeOf(SwingKind.PutDown, 1f)), "a careful reach takes longer");
        }

        [Test]
        public void ARobbedWorkerThinksItIsLoadedUntilItReachesIntoItsBed()
        {
            short cargo = Detector.EncodeCargo(3, 1);
            Assert.IsTrue(LootErrands.BelievesLoaded(cargo, false), "loaded");
            Assert.IsFalse(LootErrands.BelievesLoaded(-1, false), "empty: it looks for loot");
            Assert.IsTrue(LootErrands.BelievesLoaded(-1, true), "robbed: it drives on to the storage as if loaded");
            Assert.IsFalse(LootErrands.NoticesTheft(cargo, false));
            Assert.IsTrue(LootErrands.NoticesTheft(-1, true), "the arm reaches into an empty bed");
            Assert.IsFalse(LootErrands.NoticesTheft(-1, false), "nothing was taken from it");
        }

        [Test]
        public void WorkersMoveLootButNeverTheTeamsTools()
        {
            for (byte s = 0; s < ItemCatalog.LootShapes; s++) Assert.IsTrue(LootErrands.CanTake(s), $"loot shape {s}");
            Assert.IsTrue(LootErrands.CanTake(ItemCatalog.Shovel));
            foreach (var tool in new[] { ItemCatalog.Key, ItemCatalog.Stun, ItemCatalog.Speaker, ItemCatalog.CageKey })
                Assert.IsFalse(LootErrands.CanTake(tool), $"tool {tool}");
        }

        [Test]
        public void ItTakesTheNearestLootOnItsOwnFloor()
        {
            var robot = new Vector3(0f, 3f, 0f);
            var items = new List<Vector3>
            {
                new(1f, 3f + 1.65f, 0f),  // on a high shelf: out of reach (a desk is not: it lifts things off it)
                new(4f, 3.02f, 0f),
                new(0f, 0.02f, 1f),       // the floor below
                new(-2f, 3.02f, 1f),      // nearest on its floor
                new(9f, 3.02f, 0f),       // too far
            };
            Assert.AreEqual(3, LootErrands.Nearest(robot, items, 6f));
            Assert.AreEqual(-1, LootErrands.Nearest(robot, new List<Vector3> { new(9f, 3f, 0f) }, 6f));
        }

        [Test]
        public void ItStopsWithTheLootJustInFrontOfIt()
        {
            var robot = new Vector3(0f, 0f, 0f);
            var item = new Vector3(3f, 0.02f, 4f);
            var stop = LootErrands.Approach(robot, item);
            var flat = new Vector3(item.x - stop.x, 0f, item.z - stop.z);
            Assert.AreEqual(CargoMotion.StandOff(), flat.magnitude, 1e-4f, "the arm's reach in front of it");
            Assert.AreEqual(robot.y, stop.y, 1e-5f, "stands on its own floor");
            Assert.That(Vector3.Dot(flat.normalized, new Vector3(3f, 0f, 4f).normalized), Is.GreaterThan(0.999f), "comes at it from where it is");
        }
    }
}
