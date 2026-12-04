using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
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
        public void TheStartScreensCameraLooksFromTheCampfireAtTheSitterWithTheNeighboursSeatsInTheFrame()
        {
            var camp = CampPlan.Make(0f, new System.Random(3));
            for (int seat = 0; seat < CampPlan.Seats; seat++)
            {
                var way = CampPlan.SeatWay(seat);
                var (cam, look) = PickingRules.Camera(camp.Fire, way);
                Vector2 View(Vector3 p)
                {
                    var l = Quaternion.Inverse(look) * (p - cam);
                    Assert.Greater(l.z, 0f, "in front of the camera");
                    float t = Mathf.Tan(PickingRules.Fov * 0.5f * Mathf.Deg2Rad);
                    return new Vector2(0.5f + l.x / (l.z * 2f * t * 16f / 9f), 0.5f + l.y / (l.z * 2f * t));
                }
                var (at, yaw) = camp.Seat(seat);
                Assert.AreEqual(CampPlan.SeatRadius, Vector3.Distance(at, camp.Fire), 1e-3f, "round the fire");
                Assert.Greater(Vector3.Dot(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, camp.Fire - at), 0f, "its name to the fire");
                Assert.Less(Vector3.Distance(new Vector3(cam.x, 0f, cam.z), camp.Fire), 1f, "the camera at the fire");
                var hips = View(at + Vector3.up * CampPlan.SeatTop);
                var head = View(at + Vector3.up * (CampPlan.SeatTop + 0.8f));
                var feet = View(at - way * 0.45f);
                Assert.AreEqual(0.5f, hips.x, 1e-3f, "the sitter in the middle");
                Assert.Less(head.y, 0.95f, "the head in the frame");
                Assert.Greater(feet.y, 0.3f, "the cards fit under the feet");
                Assert.Greater(head.y - feet.y, 0.4f, "big on the screen");
                foreach (int n in new[] { seat - 1, seat + 1 })
                {
                    float x = View(camp.Seat((n + CampPlan.Seats) % CampPlan.Seats).at + Vector3.up * 0.3f).x;
                    Assert.IsTrue(x > 0.02f && x < 0.98f, $"seat {seat}: the neighbour's seat in the frame ({x})");
                }
            }
        }

        [Test]
        public void EveryPlayerHasTheirOwnSeatAndGetsUpBehindIt()
        {
            var camp = CampPlan.Make(0f, new System.Random(3));
            CollectionAssert.AreEqual(Enumerable.Range(0, 8), Enumerable.Range(0, 8).Select(i => CampPlan.SeatOf((ulong)i)), "the first eight joiners: a seat each");
            for (int seat = 0; seat < CampPlan.Seats; seat++)
            {
                var (at, _) = camp.Seat(seat);
                var (up, yaw) = camp.StandBy(seat);
                Assert.Greater(Vector3.Distance(up, camp.Fire), Vector3.Distance(at, camp.Fire) + 0.6f, "behind the seat, out from the fire");
                Assert.Greater(Vector3.Dot(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, camp.Fire - up), 0f, "facing the fire");
                Assert.IsTrue(CampPlan.Inside.Contains(new Vector2(up.x, up.z)), "in the room");
                for (int o = 0; o < seat; o++) Assert.Greater(Vector3.Distance(at, camp.Seat(o).at), 1.2f, "room between the seats");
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
            Assert.AreEqual(ItemCatalog.Shapes.Length - 1, ItemCatalog.Reactor, "the reactor part ends the catalogue");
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
