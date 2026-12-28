using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The furniture showroom of the cheat panel: every piece of furniture once, on a grid at equal steps on a flat
    /// platform clear of the house; built by the standing house, its pieces are props like the house's own.
    /// </summary>
    public class FurnitureShowroomTests
    {
        [Test]
        public void EveryKindOfFurnitureStandsOnceAndNothingElse()
        {
            var kinds = FurnitureShowroom.Kinds();
            Assert.AreEqual(kinds.Count, kinds.Distinct().Count(), "each kind once");
            CollectionAssert.DoesNotContain(kinds, PropKind.Hatch);
            CollectionAssert.DoesNotContain(kinds, PropKind.ShaftHatch);
            CollectionAssert.DoesNotContain(kinds, PropKind.Cage);
            CollectionAssert.Contains(kinds, PropKind.Desk);
            CollectionAssert.Contains(kinds, PropKind.Lockers);
            int all = System.Enum.GetValues(typeof(PropKind)).Length;
            Assert.AreEqual(all - 3, kinds.Count, "everything but the hatches and the cage");
            var pieces = FurnitureShowroom.Pieces();
            Assert.AreEqual(pieces.Count, pieces.Distinct().Count(), "each model once");
            Assert.AreEqual(kinds.Count + FurnitureShowroom.Looks().Count, pieces.Count, "and the containers' broken models and look-alikes");
        }

        [Test]
        public void ThePiecesStandAtEqualStepsOnThePlatform([Values(1, 7, 100, 333)] int count)
        {
            var origin = FurnitureShowroom.Origin(40f, 3);
            var area = FurnitureShowroom.Area(origin, count);
            var spots = Enumerable.Range(0, count).Select(i => FurnitureShowroom.Spot(origin, i, count)).ToList();
            Assert.AreEqual(count, spots.Distinct().Count(), "no two in one place");
            foreach (var s in spots)
            {
                Assert.AreEqual(origin.y, s.y, 1e-4f, "on the platform's top");
                Assert.IsTrue(area.Contains(new Vector2(s.x, s.z)), "on the platform");
                Assert.GreaterOrEqual(Mathf.Min(s.x - area.xMin, area.xMax - s.x, s.z - area.yMin, area.yMax - s.z), FurnitureShowroom.Border - 1e-3f, "off the edge");
            }
            for (int i = 1; i < count; i++)
            {
                float nearest = spots.Where((_, j) => j != i).Min(o => (o - spots[i]).magnitude);
                Assert.AreEqual(FurnitureShowroom.Step, nearest, 1e-3f, "the same step to the nearest neighbour");
            }
        }

        [Test]
        public void ThePlatformStandsClearOfTheHouseAndPlayersArriveBetweenThePieces()
        {
            var origin = FurnitureShowroom.Origin(40f, 3);
            Assert.Greater(origin.x, 40f + CityPlan.Yard, "beside the house, past its yard");
            Assert.Greater(origin.y, LevelLayout.FloorY(3) + 10f, "high over its roof");
            const int count = 100;
            var area = FurnitureShowroom.Area(origin, count);
            for (int player = 0; player < 8; player++)
            {
                var at = FurnitureShowroom.Arrival(origin, player, count);
                Assert.IsTrue(area.Contains(new Vector2(at.x, at.z)), "on the platform");
                for (int i = 0; i < count; i++)
                    Assert.Greater((FurnitureShowroom.Spot(origin, i, count) - at).magnitude, FurnitureShowroom.Step * 0.45f, "not in a piece");
            }
            Assert.IsNotEmpty(FurnitureShowroom.Lamps(origin, count));
        }

        [Test]
        public void BuiltByAHouseItsPiecesArePropsLikeTheHousesOwn()
        {
            var art = TestAssets.LevelArt;
            Assert.IsNotNull(art.ShowroomFloor, "the floor's prefab");
            Assert.IsNotNull(art.ShowroomLamp, "the lamp's prefab");
            var layout = LevelGenerator.Generate(7, 0); // (its own: the showroom adds to its props)
            int own = layout.Props.Count;
            try
            {
                ActiveLevel.Load(layout, art);
                CheatPlatforms.AddShowroom(art, layout, ActiveLevel.Root);
                int added = layout.Props.Count - own;
                Assert.AreEqual(FurnitureShowroom.Pieces().Count, added, "the game's furniture: every kind and every other model of the containers");
                var models = new HashSet<(PropKind, byte)>(); // (a kind stands there with its broken and look-alike models)
                for (int i = own; i < layout.Props.Count; i++)
                {
                    var p = layout.Props[i];
                    Assert.IsTrue(models.Add((p.Kind, p.Look)), $"{p.Kind}{PropLooks.Suffix(p.Look)} twice");
                    Assert.IsTrue(layout.Showroom.Contains(new Vector2(p.Position.x, p.Position.z)), $"{p.Kind} on the platform");
                    Assert.IsTrue(layout.IsInside(p.Position + Vector3.up), "no gas up there");
                    Assert.IsNull(layout.Plan.RoomAt(p.Position), $"{p.Kind} in no room of the house");
                }
                // what opens there has its own index: its drawers' keys are no other prop's
                var indexes = new HashSet<int>();
                var storages = ActiveLevel.Root.GetComponentsInChildren<Storage>();
                foreach (var s in storages)
                    if (s.Index >= 0) Assert.IsTrue(indexes.Add(s.Index), $"storage index {s.Index} twice");
                Assert.IsTrue(storages.Any(s => s.Index >= own), "a cupboard of the showroom can be opened");
                // twice is once
                CheatPlatforms.AddShowroom(art, layout, ActiveLevel.Root);
                Assert.AreEqual(own + added, layout.Props.Count);
            }
            finally { ActiveLevel.Clear(); }
        }
    }
}
