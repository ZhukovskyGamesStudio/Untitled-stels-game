using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The hand slot, the flashlight with its charge, batteries, the test level's loot and lights.</summary>
    public class FlashlightTests
    {
        GameObject m_Player;

        [TearDown]
        public void Cleanup()
        {
            Tuning.Apply(); // back to the configured loot table
            if (m_Player == null) return;
            m_Player.GetComponent<PlayerController>().Unbind();
            Object.DestroyImmediate(m_Player);
        }

        [TestCase("WallCabinet", 2)]
        [TestCase("MedicineCabinet", 4)] // (the glazed upper doors open too)
        [TestCase("PartsCabinet", 2)]
        [TestCase("MailShelf", 3)]
        public void TheThemedRoomsCupboardsOpenLikeLockers(string prefab, int doors)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{prefab}.prefab");
            Assert.IsNotNull(go.GetComponent<Storage>(), $"{prefab} opens");
            var parts = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("BodyDoor")).ToArray();
            Assert.AreEqual(doors, parts.Length);
            foreach (var p in parts) Assert.IsNotNull(p.GetComponent<Collider>(), $"{prefab} {p.name}: can be looked at");
        }

        [Test]
        public void EveryItemThatIsNotATetrisPieceHasAPictureOfItsCells()
        {
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            for (int s = ItemCatalog.LootShapes; s < ItemCatalog.Shapes.Length; s++)
            {
                var icon = visuals.Icons[s];
                Assert.IsNotNull(icon, $"{ItemCatalog.Shapes[s].Id}: a picture in the backpack");
                var size = ItemCatalog.Size(ItemCatalog.Shapes[s].Cells);
                Assert.AreEqual(size.x / (float)size.y, icon.rect.width / icon.rect.height, 0.01f, $"{ItemCatalog.Shapes[s].Id}: its cells' shape");
            }
        }

        [Test]
        public void TheLootTableKeepsTheHousesValueBudget()
        {
            // the old loot: the eight tetris pieces, drawn evenly — that is the budget the quota is a share of
            ItemCatalog.ConfigureLoot(null);
            float oldMean = 0f;
            for (int i = 0; i < ItemCatalog.LootShapes; i++) oldMean += ItemCatalog.MeanValueCells(i);
            oldMean /= ItemCatalog.LootShapes;
            Assert.AreEqual(oldMean / ItemCatalog.MeanValueCells(ItemCatalog.Shovel), ItemCatalog.ItemsPerOldItem(), 1e-4f, "shovels only: fewer, bigger");
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Game/Data/Config/Level.asset");
            ItemCatalog.ConfigureLoot(level.Loot.Table);
            float k = ItemCatalog.ItemsPerOldItem();
            float now = 0f, w = 0f;
            foreach (var t in ItemCatalog.LootTable) { now += t.weight * ItemCatalog.MeanValueCells(t.shape); w += t.weight; }
            Assert.AreEqual(oldMean, k * now / w, 1e-3f, "items × their mean value = the old budget");
            Assert.Greater(ItemCatalog.MeanValueCells(ItemCatalog.Battery), 1f, "batteries carry a value colour like loot");
            Assert.IsTrue(ItemCatalog.LootTable.All(t => t.shape >= ItemCatalog.LootShapes), "no tetris pieces in the table");
        }

        [Test]
        public void TheViewShowsAHandHoldingTheFlashlight()
        {
            var player = TestAssets.Player.GetComponent<PlayerController>();
            Assert.IsNotNull(player.ViewFlashlight, "the hand in the first-person view");
            Assert.IsFalse(player.ViewFlashlight.activeSelf, "hidden until a flashlight is in the hand");
            Assert.AreEqual(player.Head, player.ViewFlashlight.transform.parent, "it moves with the view");
        }

        PlayerInventory Inventory()
        {
            m_Player = Object.Instantiate(TestAssets.Player);
            return m_Player.GetComponent<PlayerInventory>();
        }

        [Test]
        public void TheHandHoldsOneFlashlightOrBatteryOutsideTheGrid()
        {
            var inv = Inventory();
            Assert.IsTrue(inv.Backpack.CanPlace(ItemCatalog.Flashlight, 0, Backpack.HandX, 0), "a flashlight goes in the hand");
            Assert.IsFalse(inv.Backpack.CanPlace(ItemCatalog.Shovel, 0, Backpack.HandX, 0), "a shovel does not");
            inv.Backpack.ApplyReplicated(new[] { new InventoryEntry { Shape = ItemCatalog.Flashlight, Color = 50, X = Backpack.HandX } });
            Assert.AreEqual(0, inv.Backpack.HandIndex());
            Assert.IsFalse(inv.Backpack.CanPlace(ItemCatalog.Battery, 0, Backpack.HandX, 0), "one item in the hand");
            Assert.IsEmpty(inv.Backpack.Occupied(), "the hand takes no backpack cells");
            Assert.AreEqual(-1, inv.Backpack.IndexAt(Vector2Int.zero));
            Assert.IsTrue(inv.Backpack.CanPlace(ItemCatalog.Shovel, 0, 1, 0), "the backpack is still free");
        }

        [Test]
        public void AThingDraggedIntoABusyHandSwapsWithTheHeldOne()
        {
            var inv = Inventory();
            inv.Backpack.ApplyReplicated(new[]
            {
                new InventoryEntry { Shape = ItemCatalog.Flashlight, Color = 50, X = Backpack.HandX },
                new InventoryEntry { Shape = ItemCatalog.Screwdriver, Color = 0, X = 2, Y = 1 },
            });
            Assert.IsTrue(inv.Backpack.CanSwapHand(1, out var x, out var y, out _));
            Assert.AreEqual((2, 1), ((int)x, (int)y), "the held one takes the place of the one going into the hand");
            inv.Bind(null);
            inv.RequestSwapHand(1);
            Assert.AreEqual(ItemCatalog.Screwdriver, inv.Items[inv.Backpack.HandIndex()].Shape);
            var back = inv.Items.First(e => e.Shape == ItemCatalog.Flashlight);
            Assert.AreEqual((2, 1), ((int)back.X, (int)back.Y));
            Assert.IsFalse(inv.Backpack.CanSwapHand(inv.Backpack.HandIndex(), out _, out _, out _), "the held one itself: nothing to swap");
        }

        [Test]
        public void AThingFromOutsideGoesStraightIntoTheHand()
        {
            var inv = Inventory();
            inv.Bind(null);
            for (int shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
            {
                Assert.AreEqual(ItemCatalog.Holdable(shape), inv.Backpack.CanTake(shape, 0, Backpack.HandX, 0), $"shape {shape}: an empty hand");
                inv.Backpack.ApplyReplicated(new[] { new InventoryEntry { Shape = ItemCatalog.Flashlight, Color = 50, X = Backpack.HandX } });
                Assert.AreEqual(ItemCatalog.Holdable(shape), inv.Backpack.CanTake(shape, 0, Backpack.HandX, 0), $"shape {shape}: a busy hand");
                inv.Backpack.ApplyReplicated(new InventoryEntry[0]);
            }
            // a thing lying on the floor, the hand busy: the held one goes into the backpack
            inv.Backpack.ApplyReplicated(new[] { new InventoryEntry { Shape = ItemCatalog.Flashlight, Color = 50, X = Backpack.HandX } });
            var go = new GameObject("Item");
            go.SetActive(false);
            var item = go.AddComponent<WorldItem>();
            item.SetLook(ItemCatalog.Screwdriver, 0);
            go.transform.position = inv.transform.position;
            inv.PickupServer(item, Backpack.HandX, 0, 0);
            Assert.AreEqual(ItemCatalog.Screwdriver, inv.Items[inv.Backpack.HandIndex()].Shape);
            Assert.AreEqual(2, inv.Items.Count, "nothing is lost");
            Assert.IsFalse(Backpack.InHand(inv.Items.First(e => e.Shape == ItemCatalog.Flashlight)));
            if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void ABatteryRechargesAFlashlightThatIsNotFull()
        {
            var inv = Inventory();
            inv.Backpack.ApplyReplicated(new[]
            {
                new InventoryEntry { Shape = ItemCatalog.Flashlight, Color = 12, X = 0, Y = 0 },
                new InventoryEntry { Shape = ItemCatalog.Battery, X = 2, Y = 0 },
                new InventoryEntry { Shape = ItemCatalog.Battery, X = 3, Y = 0 },
            });
            Assert.IsTrue(inv.Backpack.CanRecharge(0));
            inv.RechargeServer(1, 0);
            Assert.AreEqual(2, inv.Items.Count, "one battery used up");
            Assert.AreEqual(ItemCatalog.FullCharge, inv.Items[0].Color, "full again");
            Assert.IsFalse(inv.Backpack.CanRecharge(0), "a full flashlight takes no battery");
            inv.RechargeServer(1, 0);
            Assert.AreEqual(2, inv.Items.Count, "the second battery stays");
            inv.SetChargeServer(0, 3);
            Assert.AreEqual(3, inv.Items[0].Color, "it drains");
        }

        [Test]
        public void FlashlightsComeChargedAndAreToolsWithPhysics()
        {
            Assert.AreEqual(ItemCatalog.FullCharge, ItemCatalog.FreshColor(ItemCatalog.Flashlight, 2));
            Assert.AreEqual(ItemCatalog.Rarity(ItemCatalog.Shovel), ItemCatalog.FreshColor(ItemCatalog.Shovel, 2), "a shovel has its own rarity, whatever was rolled");
            Assert.IsFalse(ItemCatalog.IsTool(ItemCatalog.Flashlight) || ItemCatalog.IsTool(ItemCatalog.Battery), "they burn into fuel at the end");
            Assert.Greater(ItemCatalog.Value(ItemCatalog.Flashlight, ItemCatalog.FullCharge), ItemCatalog.Value(ItemCatalog.Battery, 0));
            Assert.Greater(ItemCatalog.Value(ItemCatalog.Battery, 0), 0);
            Assert.IsTrue(ItemCatalog.HasPhysics(ItemCatalog.Flashlight) && ItemCatalog.HasPhysics(ItemCatalog.Battery));
            Assert.AreEqual(new Vector2Int(1, 3), ItemCatalog.Size(ItemCatalog.Shapes[ItemCatalog.Flashlight].Cells));
            Assert.AreEqual(new Vector2Int(1, 1), ItemCatalog.Size(ItemCatalog.Shapes[ItemCatalog.Battery].Cells));
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            foreach (var s in new[] { ItemCatalog.Flashlight, ItemCatalog.Battery })
            {
                Assert.IsNotNull(visuals.Models[s], $"{ItemCatalog.Shapes[s].Id}: its model");
                Assert.IsNotNull(visuals.Icons[s], $"{ItemCatalog.Shapes[s].Id}: its picture");
            }
            var player = TestAssets.Player.GetComponent<PlayerController>();
            Assert.IsNotNull(player.Flashlight, "the beam");
            Assert.AreEqual(LightType.Spot, player.Flashlight.type);
            Assert.IsFalse(player.Flashlight.enabled, "off until switched on");
            Assert.IsNotNull(player.Flashlight.GetComponent<LightSource>(), "robots see a player in its light");
        }

        [Test]
        public void TheTestLevelsLootIsShovelsFlashlightsAndBatteries()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Game/Data/Config/RoomsTest/Level.asset");
            ItemCatalog.ConfigureLoot(level.Loot.Table);
            var rng = new System.Random(3);
            var seen = Enumerable.Range(0, 300).Select(_ => ItemCatalog.LootShape(rng)).Distinct().OrderBy(s => s).ToArray();
            CollectionAssert.AreEqual(new[] { ItemCatalog.Shovel, ItemCatalog.Flashlight, ItemCatalog.Battery }, seen);
            ItemCatalog.ConfigureLoot(null);
            Assert.AreEqual(ItemCatalog.Shovel, ItemCatalog.LootShape(rng), "the game's default: shovels only");
            Assert.IsFalse(level.Features.Gadgets, "no lure speakers or stun cubes in the test level");
            Assert.AreEqual(0, level.Features.KeyDoors, "no key doors (no keys lying around)");
        }

        [Test]
        public void TheLampsBiasKnowsHowThePipelineFiltersTheirShadows()
        {
            string asset = System.IO.File.ReadAllText("Assets/Settings/PC_RPAsset.asset");
            bool sizeAware = asset.Contains("m_AdditionalLightShadowsPCSS: 1") && asset.Contains("m_SoftShadowQuality: 3") && asset.Contains("m_SoftShadowsSupported: 1");
            Assert.AreEqual(RoomLight.SizeAwareShadows, sizeAware,
                "RoomLight.SizeAwareShadows says what the pipeline asset does (size-aware shadows: the flag, soft shadows on and at High): the lights' shadow bias is scaled for it");
            float filter = RoomLight.SizeAwareShadows ? RoomLight.SizeAwareBias : 1f;
            foreach (string path in new[] { "Assets/_Game/Prefabs/Level/RoomLight.prefab", "Assets/_Game/Prefabs/Player/Player.prefab", "Assets/_Game/Prefabs/Robots/RobotGuard.prefab" })
                foreach (var light in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Light>(true))
                {
                    if (light.shadows != LightShadows.Soft) continue;
                    Assert.AreEqual((light.type == LightType.Point ? 0.2f : 0.03f) * filter, light.shadowBias, 1e-4f, $"{path}: {light.name} keeps the offset its bias was set for");
                }
        }

        [Test]
        public void AWorkRoomsPanelsShareItsLight()
        {
            int shared = 0, single = 0;
            foreach (var (kind, level, l) in TestHouses.Kinds(3, 5))
                foreach (var r in l.Rooms)
                {
                    int lamps = LevelGeometry.LightSpots(l, r).Count;
                    var (share, fill) = RoomLighting.LampShare(r, lamps);
                    int sparse = Mathf.Max(1, Mathf.RoundToInt(r.Area / RoomLighting.SparseLampArea));
                    string where = $"{kind} {level}: {r.Type} of {r.Area:0} m² with {lamps} lamps";
                    if (r.Levels > 1 || !RoomLighting.EvenLit(r.Type) || lamps <= sparse)
                    {
                        Assert.AreEqual((1f, 1f), (share, fill), $"{where}: its lamps burn whole");
                        if (RoomLighting.EvenLit(r.Type)) single++;
                        continue;
                    }
                    shared++;
                    Assert.AreEqual(sparse, lamps * share * fill, 1e-3f, $"{where}: the even fill counts the sparse rule's lamps");
                    Assert.LessOrEqual(lamps * share, RoomLighting.WorkRoomLight * sparse + 1e-3f, $"{where}: no more light than the kit gives, however the grid rounds");
                    Assert.Greater(lamps * share, sparse, $"{where}: more light than one lamp per 70 m² gave");
                }
            Assert.Greater(shared, 0, "some work room hangs a row of panels");
            Assert.Greater(single, 0, "and a small one keeps its lamp whole");
        }

        [Test]
        public void EveryTestRoomHasALightNormalDimOrFlickering()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Game/Data/Config/RoomsTest/Level.asset");
            Assert.IsTrue(level.Building.DarkRoomsDim);
            Assert.AreEqual(0.25f, level.Building.FlickerChance, 1e-4f);
            int dim = 0, flicker = 0, rooms = 0;
            RoomsTestHouses.RoomsTests(24); // (made at once)
            for (int seed = 1; seed <= 16; seed++)
            {
                var l = RoomsTestHouses.RoomsTest(seed - 1);
                Assert.IsTrue(l.DarkRoomsDim);
                foreach (var r in l.Rooms)
                {
                    rooms++;
                    Assert.Greater(LevelGeometry.LightSpots(l, r).Count, 0, $"seed {seed}: {r.Type} has a lamp");
                    var (_, intensity) = RoomLighting.For(r.Type, r.Dark, l.DimShare);
                    Assert.Greater(intensity, 0f, $"seed {seed}: {r.Type} is lit");
                    if (r.Dark) dim++;
                    if (r.Flicker) flicker++;
                }
                Assert.Greater(BuildingSettings.CountJoiningCorridors(l), 0, $"seed {seed}: a corridor between the rooms");
            }
            Assert.Greater(dim, 0, "some dim rooms");
            Assert.Greater(flicker, 0, "some flickering lamps");
        }

        [Test]
        public void DesksAreTallerButNotWider()
        {
            var desk = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Models/Props/desk.fbx").OfType<Mesh>().ToArray();
            float top = desk.Max(m => m.bounds.max.y);
            Assert.Greater(LevelMetrics.DeskTop, 0.9f, "the desk's top is higher than an ordinary 0.75 m");
            float width = desk.Max(m => m.bounds.size.x);
            Assert.AreEqual(1.6f, width, 0.06f, "the same width as before");
            Assert.Greater(top, LevelMetrics.DeskTop - 0.05f);
        }
    }
}
