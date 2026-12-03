using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The classes, the starting items and the junk: fixed rarities, the coffee, hard landings, the fuel finder, the start
    /// screen's row, the house's clock and the titles of the drive.
    /// </summary>
    public class GearTests
    {
        [Test]
        public void EveryThingHasItsOwnFixedRarity()
        {
            Assert.AreEqual(4, ItemCatalog.Rarity(ItemCatalog.FirstJunk + 11), "the necklace is gold");
            Assert.AreEqual(0, ItemCatalog.Rarity(ItemCatalog.FirstJunk + 8), "the apple core is grey");
            for (int shape = ItemCatalog.FirstJunk; shape <= ItemCatalog.LastJunk; shape++)
            {
                Assert.IsTrue(ItemCatalog.IsLoot(shape) && ItemCatalog.IsJunk(shape) && !ItemCatalog.IsTool(shape), ItemCatalog.Shapes[shape].Id);
                Assert.GreaterOrEqual(ItemCatalog.Rarity(shape), 0, ItemCatalog.Shapes[shape].Id + " has no rarity");
                // whatever colour was rolled, it spawns with its own and is worth its own
                for (int rolled = 0; rolled < ItemCatalog.Colors.Length; rolled++)
                {
                    Assert.AreEqual(ItemCatalog.Rarity(shape), ItemCatalog.FreshColor(shape, rolled));
                    Assert.AreEqual(ItemCatalog.Value(shape, ItemCatalog.Rarity(shape)), ItemCatalog.Value(shape, rolled));
                }
            }
            Assert.AreEqual(ItemCatalog.FullCharge, ItemCatalog.FreshColor(ItemCatalog.Flashlight, 2), "a flashlight still comes charged");
            Assert.AreEqual(3, ItemCatalog.FreshColor(ItemCatalog.Diamond, 3), "a diamond keeps the workbench's colour");
        }

        [Test]
        public void TheJunkTakesDifferentShapes()
        {
            var shapes = new HashSet<string>();
            for (int shape = ItemCatalog.FirstJunk; shape <= ItemCatalog.LastJunk; shape++)
                shapes.Add(string.Join(";", ItemCatalog.Shapes[shape].Cells.Select(c => c.ToString())));
            Assert.GreaterOrEqual(shapes.Count, 5);
        }

        [Test]
        public void ClassToolsAndStartingItemsAreToolsInReach()
        {
            Assert.AreEqual(4, ItemCatalog.ClassTools.Length);
            Assert.AreEqual(5, ItemCatalog.StartItems.Length);
            foreach (var t in ItemCatalog.ClassTools) Assert.IsTrue(ItemCatalog.Holdable(t) && ItemCatalog.IsTool(t), ItemCatalog.Shapes[t].Id);
            foreach (var t in ItemCatalog.StartItems) Assert.IsTrue(ItemCatalog.IsTool(t) || t == ItemCatalog.Flashlight, ItemCatalog.Shapes[t].Id);
            Assert.IsTrue(ItemCatalog.Consumable(ItemCatalog.Medkit) && ItemCatalog.Consumable(ItemCatalog.Coffee));
            Assert.IsFalse(ItemCatalog.Holdable(ItemCatalog.Boots), "the boots are worn (carried), not held");
        }

        [Test]
        public void TheStartingItemsAndClassToolsLieInTheHousesToo()
        {
            var table = Configs.GameConfig.Load().Level.Loot.Table.Select(r => r.Item).ToList();
            foreach (var t in ItemCatalog.ClassTools.Concat(ItemCatalog.StartItems))
                Assert.Contains(ItemCatalog.Shapes[t].Id, table, "not found in houses");
            for (int shape = ItemCatalog.FirstJunk; shape <= ItemCatalog.LastJunk; shape++)
                Assert.Contains(ItemCatalog.Shapes[shape].Id, table);
        }

        [Test]
        public void AHardLandingSlowsAndAHigherOneHurtsButNotInTheBoots()
        {
            var s = new GadgetSettings();
            Assert.AreEqual((1f, false), GearRules.Landing(2.5f, false, s), "a jump off a desk");
            var (slow, hurt) = GearRules.Landing(3.5f, false, s);
            Assert.Less(slow, 1f);
            Assert.IsFalse(hurt);
            var (slower, hurts) = GearRules.Landing(7f, false, s);
            Assert.Less(slower, slow, "higher: slower");
            Assert.IsTrue(hurts);
            Assert.AreEqual((1f, false), GearRules.Landing(20f, true, s), "the boots take any fall");
            Assert.AreEqual(1f, GearRules.SlowNow(0.5f, s.FallSlowSeconds, s.FallSlowSeconds), 1e-4f, "worn off after the slow");
            Assert.AreEqual(3f, GearRules.FallHeight(Mathf.Sqrt(2f * 9.81f * 3f)), 1e-3f);
        }

        [Test]
        public void TheFinderBlinksFasterNearLoot()
        {
            var s = new GadgetSettings();
            float near = GearRules.FinderPeriod(1f, s), mid = GearRules.FinderPeriod(12f, s), far = GearRules.FinderPeriod(100f, s);
            Assert.Less(near, mid);
            Assert.Less(mid, far);
            Assert.Greater(GearRules.FinderPeriod(float.PositiveInfinity, s), far, "nothing left: it barely blinks");
            Assert.Less(GearRules.FinderReading(10f, 1f, s), GearRules.FinderReading(10f, 0f, s), "ahead reads nearer than aside");
            Assert.Less(GearRules.FinderReading(10f, 0f, s), GearRules.FinderReading(10f, -1f, s), "aside nearer than behind");
            Assert.AreEqual(10f, GearRules.FinderReading(10f, 1f, s), 1e-4f, "straight ahead: just the distance");
            Assert.AreEqual(10f * s.FinderBehind, GearRules.FinderReading(10f, -1f, s), 1e-3f);
            Assert.IsTrue(GearRules.FinderLit(0.01f, 1f));
            Assert.IsFalse(GearRules.FinderLit(0.5f, 1f));
            // the glass comes up and dies away softly, dark again before the next flash, and does not bloom much
            foreach (float period in new[] { s.FinderFastPeriod, s.FinderSlowPeriod })
            {
                float top = 0f;
                for (float t = 0f; t < period; t += 0.002f) top = Mathf.Max(top, GearRules.FinderGlass(t, period));
                Assert.Greater(top, 0.9f);
                Assert.Less(GearRules.FinderGlass(period - 1e-3f, period), 0.05f);
            }
            Assert.LessOrEqual(s.FinderGlow, 1.3f, "before the eyes: no halo");
        }

        [Test]
        public void RunningOnCoffeeFeelsFast()
        {
            Assert.AreEqual(0f, RushRules.Strength(false, 9f, 3.6f), "no coffee: nothing");
            Assert.AreEqual(0f, RushRules.Strength(true, 0f, 3.6f), "standing: nothing");
            Assert.AreEqual(0f, RushRules.Strength(true, 2.5f, 3.6f), "a slow walk: nothing");
            Assert.AreEqual(1f, RushRules.Strength(true, 3.6f * 1.5f * 1.2f, 3.6f), "the coffee's run: full");
            Assert.Less(RushRules.Strength(true, 4f, 3.6f), RushRules.Strength(true, 5f, 3.6f));
        }

        [Test]
        public void TheTeamStandsInARowFacingTheCamera()
        {
            var car = new Vector3(10f, 0f, 5f);
            var rot = Quaternion.Euler(0f, 90f, 0f);
            var (cam, look) = PickingRules.Camera(car, rot);
            var spots = Enumerable.Range(0, 4).Select(i => PickingRules.Spot(car, rot, i, 4)).ToArray();
            for (int i = 0; i < 4; i++)
            {
                var toCam = cam - spots[i].at;
                toCam.y = 0f;
                Assert.Less(Vector3.Angle(Quaternion.Euler(0f, spots[i].yaw, 0f) * Vector3.forward, toCam), 35f, "faces the camera");
                Assert.Greater(Vector3.Dot(look * Vector3.forward, spots[i].at - cam), 0f, "in front of the camera");
                if (i > 0) Assert.That(Vector3.Distance(spots[i].at, spots[i - 1].at), Is.InRange(PickingRules.Gap - 1e-3f, PickingRules.Gap * 1.15f), "side by side");
                // before the car's bonnet (the car stands behind the team), not behind it
                Assert.Greater(Vector3.Dot(rot * Vector3.forward, spots[i].at - car), 3.2f, $"figure {i} before the car");
                Assert.Greater(Vector3.Distance(cam, car), Vector3.Distance(cam, spots[i].at), "between the camera and the car");
            }
            // a small half-circle: the ends a little nearer the camera than the middle
            float Far(int i) => Vector3.Dot(look * Vector3.forward, spots[i].at - cam);
            Assert.Less(Far(0), Far(1) - 0.2f);
            Assert.Less(Far(3), Far(2) - 0.2f);
            Assert.AreEqual(Far(1), Far(2), 1e-3f);
            Assert.Less(Far(1) - Far(0), 0.7f, "small: not a ring");
            // left to right as the camera sees them
            var right = look * Vector3.right;
            Assert.Greater(Vector3.Dot(spots[3].at - spots[0].at, right), 0f);
        }

        [Test]
        public void WhenAllAreReadyEachRunsRoundTheBonnetToItsOwnSeat()
        {
            var slots = new[] { 3, 0, 2 };
            Assert.AreEqual(0, PickingRules.RowIndex(0, slots));
            Assert.AreEqual(1, PickingRules.RowIndex(2, slots));
            Assert.AreEqual(2, PickingRules.RowIndex(3, slots));
            // the driver's seat on the car's left (x < 0), the passenger's on its right, the bed's two behind them
            var seatsAt = new[] { new Vector3(-0.45f, 0.9f, 0.3f), new Vector3(0.45f, 0.9f, 0.3f), new Vector3(-0.5f, 1f, -1.6f), new Vector3(0.5f, 1f, -1.6f) };
            var four = Enumerable.Range(0, 4).Select(i => PickingRules.SeatOf(i, 4, seatsAt)).ToArray();
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, four, "a seat each");
            // the camera's left is the car's right: the two on its left take the right-hand seats, the inner one in front
            Assert.AreEqual(new[] { 3, 1, 0, 2 }, four, "nobody's way crosses another's");
            Assert.AreEqual(0, PickingRules.SeatOf(0, 1, seatsAt), "alone: the driver");
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, Enumerable.Range(0, 2).Select(i => PickingRules.SeatOf(i, 2, seatsAt)).ToArray(), "two: in front");

            var car = new Vector3(4f, 0f, -2f);
            var rot = Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < 4; i++)
            {
                var (at, _) = PickingRules.Spot(car, rot, i, 4);
                foreach (float side in new[] { -1f, 1f })
                {
                    var door = car + rot * new Vector3(side * 2.1f, 0.1f, 0.4f);
                    // walk the way the targets lead, a small step at a time: it never goes through the car and ends at the door
                    var p = at;
                    for (int step = 0; step < 400 && Vector3.Distance(p, door) > 0.1f; step++)
                    {
                        var target = PickingRules.BoardingTarget(p, car, rot, door);
                        var to = target - p;
                        to.y = 0f;
                        if (to.magnitude < 0.05f) { p = target; continue; }
                        p += to.normalized * Mathf.Min(0.05f, to.magnitude);
                        var local = Quaternion.Inverse(rot) * (p - car);
                        Assert.IsFalse(Mathf.Abs(local.x) < 1.0f + 0.3f && Mathf.Abs(local.z) < 2.5f + 0.3f, $"figure {i} ran into the car at {local}");
                    }
                    Assert.Less(Vector3.Distance(new Vector3(p.x, door.y, p.z), door), 0.2f, $"figure {i} reached the {(side > 0 ? "right" : "left")} door");
                }
            }
        }

        [Test]
        public void ASingleFigureStandsBigInTheMiddleWithRoomForItsColumnUnderIt()
        {
            var car = new Vector3(-3f, 0f, 8f);
            var rot = Quaternion.Euler(0f, 30f, 0f);
            var (cam, look) = PickingRules.Camera(car, rot);
            var (at, _) = PickingRules.Spot(car, rot, 0, 1);
            Vector2 View(Vector3 p)
            {
                var l = Quaternion.Inverse(look) * (p - cam);
                float t = Mathf.Tan(PickingRules.Fov * 0.5f * Mathf.Deg2Rad);
                return new Vector2(0.5f + l.x / (l.z * 2f * t * 16f / 9f), 0.5f + l.y / (l.z * 2f * t));
            }
            var feet = View(at);
            var head = View(at + Vector3.up * 1.8f);
            Assert.AreEqual(0.5f, feet.x, 1e-3f, "alone: in the middle");
            Assert.Greater(head.y - feet.y, 0.45f, "big on the screen");
            Assert.Less(head.y, 0.95f, "the head is in the frame");
            Assert.Greater(feet.y, 0.34f, "the column of the class and the item fits under the feet, above the ready button");
            // four: the outer ones are in the frame too
            for (int i = 0; i < 4; i++)
            {
                float x = View(PickingRules.Spot(car, rot, i, 4).at).x;
                Assert.IsTrue(x > 0.12f && x < 0.88f, $"figure {i} at {x}");
            }
        }

        /// <summary>The class gives the main tool and nothing else: the person and the clothes are the player's character.</summary>
        [Test]
        public void TheClassGivesTheToolNotTheLook()
        {
            // the person: the character's template, or the slot's when untouched — no class in it
            var made = new Player.HumanLook { Person = 3 };
            for (int slot = 0; slot < 4; slot++) Assert.AreEqual(Player.Department.Sysadmin, Player.HumanLookRules.PersonOf(made, slot));
            Assert.AreEqual(4, Enumerable.Range(0, 4).Select(s => Player.HumanLookRules.PersonOf(default, s)).Distinct().Count(), "untouched, the team comes different");
            // the clothes' colour is the top's, the team colour and the face stay the slot's
            var shirt = Player.PlayerLooks.ClothesColor("shirt");
            Assert.IsTrue(Player.PlayerLooks.PartColor("Body", 2, shirt, out var body));
            Assert.AreEqual(Player.PlayerLooks.DepartmentColors[1], body, "the shirt is white on anyone");
            Assert.AreNotEqual(Player.PlayerLooks.ClothesColor("hoodie"), shirt);
            Assert.IsTrue(Player.PlayerLooks.PartColor("Accent", 2, shirt, out var team));
            Assert.AreEqual(Player.PlayerLooks.TeamColor(2), team);
        }

        [Test]
        public void TheClockCountsUpAndShowsWhenTheNextRobotComes()
        {
            Assert.AreEqual("0:00", HouseClockRules.Format(0f));
            Assert.AreEqual("2:05", HouseClockRules.Format(125.9f));
            Assert.AreEqual(0f, HouseClockRules.Heat(0));
            Assert.AreEqual(1f, HouseClockRules.Heat(20), "capped: it never gets redder than this");
            var calm = HouseClockRules.ColorOf(0f);
            var hot = HouseClockRules.ColorOf(1f);
            Assert.Greater(hot.r, calm.r);
            Assert.Less(hot.b, calm.b);
            Assert.Less(hot.r, 0.95f, "a red that does not hurt the eyes");
        }

        [Test]
        public void EveryoneGetsTheTitleTheyStandOutIn()
        {
            var s = new HouseStats();
            s.Add(1, StatKind.Fuel, 200);
            s.Add(2, StatKind.Fuel, 20);
            s.Add(2, StatKind.Downs, 3);
            s.Add(3, StatKind.Talk, 90);
            s.Add(3, StatKind.Fuel, 10);
            var titles = s.Titles(new ulong[] { 1, 2, 3, 4 });
            Assert.AreEqual(StatKind.Fuel, titles[0].Kind);
            Assert.AreEqual(StatKind.Downs, titles[1].Kind, "fuel is taken: what they stand out in next");
            Assert.AreEqual(StatKind.Talk, titles[2].Kind);
            Assert.AreEqual(StatKind.None, titles[3].Kind, "did nothing: the shadow");
            Assert.AreEqual(200, titles[0].Fuel);

            var alone = new HouseStats();
            alone.Add(7, StatKind.Distance, 900);
            alone.Add(7, StatKind.Revives, 0.5f);
            Assert.AreEqual(StatKind.Distance, alone.Titles(new ulong[] { 7 })[0].Kind, "alone: the most remarkable for one house");
        }

        [Test]
        public void TheTitlesTravelAsOneString()
        {
            var titles = new List<HouseTitle> { new() { Player = 5, Kind = StatKind.Falls, Value = 2, Fuel = 30, Downs = 1, Revives = 0, Metres = 412 } };
            var packed = HouseStats.Pack(3, titles);
            var back = new List<HouseTitle>();
            Assert.IsTrue(HouseStats.Unpack(packed, out int house, back));
            Assert.AreEqual(3, house);
            Assert.AreEqual(1, back.Count);
            Assert.AreEqual(5UL, back[0].Player);
            Assert.AreEqual(StatKind.Falls, back[0].Kind);
            Assert.AreEqual(412, back[0].Metres);
        }
        [Test]
        public void TheNewLootIsJunkWithItsOwnRarityAndTheBandageHeals()
        {
            Assert.AreEqual("ssd", ItemCatalog.Shapes[ItemCatalog.Ssd].Id);
            Assert.AreEqual("gamepad", ItemCatalog.Shapes[ItemCatalog.Gamepad].Id);
            Assert.AreEqual("gamekeyboard", ItemCatalog.Shapes[ItemCatalog.GameKeyboard].Id);
            Assert.AreEqual("canister", ItemCatalog.Shapes[ItemCatalog.Canister].Id);
            Assert.AreEqual("bandage", ItemCatalog.Shapes[ItemCatalog.Bandage].Id);
            Assert.AreEqual(ItemCatalog.FirstCrafted - 1, ItemCatalog.LastJunk, "the junk runs up to the workbench's things");
            Assert.AreEqual(ItemCatalog.Cassette - 1, ItemCatalog.LastChess, "the chess pieces, then the radio's cassette");
            Assert.AreEqual(ItemCatalog.Cassette + 1, ItemCatalog.Mouse, "the cassette, then the furniture's things");
            Assert.AreEqual(ItemCatalog.Shapes.Length - 1, ItemCatalog.Stethoscope, "the stethoscope ends the catalogue");
            Assert.AreEqual("cassette", ItemCatalog.Shapes[ItemCatalog.Cassette].Id);
            Assert.AreEqual(4, ItemCatalog.Rarity(ItemCatalog.Canister), "fuel is gold");
            int best = Enumerable.Range(ItemCatalog.FirstJunk, ItemCatalog.LastJunk - ItemCatalog.FirstJunk + 1).Max(s => ItemCatalog.Value(s, 0));
            Assert.AreEqual(best, ItemCatalog.Value(ItemCatalog.Canister, 0), "a canister of fuel burns best of all the junk");
            // the gaming keyboard is loot, not the hacker's tool
            Assert.IsFalse(ItemCatalog.IsTool(ItemCatalog.GameKeyboard));
            Assert.IsFalse(ItemCatalog.Holdable(ItemCatalog.GameKeyboard));
            Assert.IsTrue(ItemCatalog.IsTool(ItemCatalog.Keyboard));
            // bandages: loot that is also used from the hand
            Assert.IsTrue(ItemCatalog.IsLoot(ItemCatalog.Bandage) && ItemCatalog.Holdable(ItemCatalog.Bandage) && ItemCatalog.Consumable(ItemCatalog.Bandage));
            Assert.Greater(new GadgetSettings().BandageHp, 0);
            Assert.Less(new GadgetSettings().BandageHp, Stealth.Player.HealthState.MaxHp, "less than a medkit: that heals in full");
            foreach (byte s in new[] { ItemCatalog.Ssd, ItemCatalog.Gamepad, ItemCatalog.GameKeyboard, ItemCatalog.Canister })
                Assert.IsFalse(ItemCatalog.Consumable(s));
        }

        [Test]
        public void TheBookTakesTwoByTwoCells()
        {
            var cells = ItemCatalog.Shapes[ItemCatalog.Book].Cells;
            Assert.AreEqual(4, cells.Length);
            Assert.AreEqual(1, cells.Max(c => c.x));
            Assert.AreEqual(1, cells.Max(c => c.y));
        }
    }
}
