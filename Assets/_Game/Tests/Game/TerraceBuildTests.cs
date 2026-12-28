using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A program-first hospital's roof terraces built (<see cref="SlabBuilder"/>, <see cref="WallBuilder"/>,
    /// <see cref="FixtureBuilder.BuildFireLadders"/>): a slab to walk on over each, the railings, a door out onto it, a
    /// fire ladder without a lid.
    /// </summary>
    public class TerraceBuildTests
    {
        [OneTimeTearDown]
        public void Cleanup() => ActiveLevel.Clear();

        [Test]
        public void ATerraceHasItsSlabRailingsDoorsAndFireLadder()
        {
            var settings = new BuildingSettings { ProgramFirstHospitals = true };
            var key = TestHouses.FirstKeys(HouseKind.Hospital, 12, seed => 2 + seed % 4)
                .First(k => LevelGenerator.Generate(k.Seed, k.Level, settings).Plan.Terraces.Count > 0);
            var layout = LevelGenerator.Generate(key.Seed, key.Level, settings);
            ActiveLevel.Load(layout, TestAssets.LevelArt);
            var root = ActiveLevel.Root;
            var plan = layout.Plan;
            var children = root.transform.Cast<Transform>().ToList();
            foreach (var t in plan.Terraces)
            {
                // the slab under every cell of it, its top at the terrace's floor
                foreach (var c in t.Cells.allPositionsWithin)
                {
                    var p = HousePlan.CellCenter(c.x, c.y);
                    var top = new Vector3(p.x, LevelLayout.FloorY(t.Floor), p.y);
                    Assert.IsTrue(children.Any(ch => ch.name == "Terrace" && ch.TryGetComponent<Collider>(out var col) && col.bounds.Contains(top - Vector3.up * 0.05f)),
                        $"terrace {t.Cells}: a slab under {c}");
                }
            }
            Assert.GreaterOrEqual(children.Count(ch => ch.name == "TerraceDoor"), 2 * plan.Terraces.Count, "a door onto each from its corridor and its stair house");
            Assert.Greater(children.Count(ch => ch.name == "Railing"), 0, "the railings");
            Assert.AreEqual(TerraceDressing.Of(plan, layout.Seed).Count, children.Count(ch => ch.name == "TerracePlant"), "a solid for every piece of the plant");
            var ladders = children.Where(ch => ch.name.StartsWith("FireLadder_")).Select(ch => ch.GetComponent<ShaftLadder>()).ToList();
            Assert.AreEqual(plan.FireLadders.Count, ladders.Count, "a ladder's climb for every fire ladder");
            foreach (var l in ladders)
            {
                Assert.AreEqual(ShaftLadder.NoLid, l.LidKey, "no lid over a fire ladder");
                Assert.IsTrue(l.Open);
                Assert.IsTrue(ShaftLadder.All.Contains(l), "set up: a body at it climbs");
            }
        }
    }
}
