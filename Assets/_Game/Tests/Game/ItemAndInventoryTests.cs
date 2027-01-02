using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    public class ItemAndInventoryTests
    {
        [Test]
        public void MirroringFlipsAPieceAndKeepsItsTurn()
        {
            int tetL = 6;
            var plain = ItemCatalog.RotatedCells(tetL, 0);
            var mirrored = ItemCatalog.RotatedCells(tetL, ItemCatalog.Mirrored(0));
            CollectionAssert.AreEquivalent(new[] { new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(1, 2), new Vector2Int(0, 0) }, mirrored);
            CollectionAssert.AreNotEquivalent(plain, mirrored);
            int rot = ItemCatalog.Turned(ItemCatalog.Mirrored(1));
            Assert.IsTrue(ItemCatalog.IsMirrored(rot), "turning keeps the mirror");
            Assert.AreEqual(2, rot & 3);
            Assert.AreEqual(1, ItemCatalog.Turned(0));
            Assert.AreEqual(0, ItemCatalog.Turned(3), "four turns come back");
            Assert.AreEqual(0, ItemCatalog.Mirrored(ItemCatalog.Mirrored(0)));
            var stash = new TeamStash(8, 4);
            Assert.IsTrue(stash.Add((byte)tetL, 0, 0, 0, (byte)ItemCatalog.Mirrored(0)));
            Assert.AreEqual(0, stash.IndexAt(new Vector2Int(1, 2)), "the mirrored L takes the mirrored cells");
            Assert.AreEqual(-1, stash.IndexAt(new Vector2Int(0, 2)));
        }

        /// <summary>
        /// Whatever is laid by the stash grid (Linus's pack) covers exactly the cells it takes there: the base shape — grid x
        /// along −X, grid y along +Z, centred — placed by <see cref="CartGrid.Place"/> has every cell over one of them.
        /// </summary>
        [Test]
        public void AThingLaidByTheGridLiesOverItsStashCells()
        {
            const float c = CartGrid.Cell;
            for (int shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
            {
                var own = ItemCatalog.Shapes[shape].Cells;
                float midX = (own.Min(v => v.x) + own.Max(v => v.x)) / 2f, midY = (own.Min(v => v.y) + own.Max(v => v.y)) / 2f;
                for (int rot = 0; rot < 8; rot++)
                {
                    var e = new InventoryEntry { Shape = (byte)shape, X = 2, Y = 1, Rot = (byte)rot };
                    var (pos, q, scale) = CartGrid.Place(e);
                    var m = Matrix4x4.TRS(pos, q, scale);
                    var lain = own.Select(v => m.MultiplyPoint3x4(new Vector3(-(v.x - midX) * c, 0f, (v.y - midY) * c)))
                        .Select(w => new Vector2Int(Mathf.FloorToInt(w.x / c), Mathf.FloorToInt(TeamStash.Height - w.z / c)));     // grid x along +X, rows along −Z from the far edge
                    CollectionAssert.AreEquivalent(ItemCatalog.RotatedCells(shape, rot).Select(v => new Vector2Int(e.X + v.x, e.Y + v.y)), lain,
                        $"{ItemCatalog.Shapes[shape].Id} rot {rot}");
                }
            }
        }

        [Test]
        public void TeamStashIsARectangularGrid()
        {
            var stash = new TeamStash(8, 4);
            Assert.IsTrue(stash.CanPlace(0, 0, 8 - 1, 4 - 1));
            Assert.IsFalse(stash.CanPlace(0, 0, 8, 0), "right of the grid");
            Assert.IsFalse(stash.CanPlace(0, 0, 0, -1), "above the grid");
            int v = stash.Version;
            Assert.IsTrue(stash.Add(3, 4, 0, 0, 0)); // I piece, gold
            Assert.Greater(stash.Version, v);
            Assert.AreEqual(ItemCatalog.Value(3, 4), stash.TotalValue);
            Assert.IsFalse(stash.Add(0, 0, 0, 0, 0), "cell taken");
            Assert.AreEqual(0, stash.IndexAt(new Vector2Int(0, 0)));
            Assert.AreEqual(-1, stash.IndexAt(new Vector2Int(5, 3)));
        }

        [Test]
        public void TeamStashActsOnTheEntryARequestNames()
        {
            var stash = new TeamStash(8, 4);
            stash.Add(0, 1, 2, 1, 0);
            stash.Add(0, 2, 5, 1, 0);
            var second = stash.Items[1];
            Assert.IsTrue(stash.Move(second, 6, 3, 0));
            Assert.AreEqual(6, stash.Items[1].X);
            Assert.IsFalse(stash.Take(second), "it moved: the old entry is gone");
            var stale = new InventoryEntry { Shape = 0, Color = 3, X = 2, Y = 1 };
            Assert.IsFalse(stash.Take(stale), "another colour at that place is not taken");
            Assert.IsTrue(stash.Take(stash.Items[0]));
            Assert.AreEqual(1, stash.Items.Count);
            stash.Clear();
            Assert.AreEqual(0, stash.Items.Count);
        }

        [Test]
        public void ValueGrowsWithSizeAndColor()
        {
            Assert.AreEqual(5, ItemCatalog.Value(0, 0)); // 1 cell, grey
            Assert.AreEqual(4 * 8 * 5, ItemCatalog.Value(3, 4)); // I piece, gold
            for (int c = 1; c < ItemCatalog.Colors.Length; c++)
                Assert.Greater(ItemCatalog.Value(0, c), ItemCatalog.Value(0, c - 1));
        }

        [Test]
        public void RotationKeepsCellCountAndNormalizes()
        {
            for (int s = 0; s < ItemCatalog.Shapes.Length; s++)
                for (int r = 0; r < 4; r++)
                {
                    var cells = ItemCatalog.RotatedCells(s, r);
                    Assert.AreEqual(ItemCatalog.Shapes[s].Cells.Length, cells.Length);
                    Assert.AreEqual(0, cells.Min(c => c.x));
                    Assert.AreEqual(0, cells.Min(c => c.y));
                    Assert.AreEqual(cells.Length, cells.Distinct().Count());
                }
        }

        [Test]
        public void FourRotationsReturnToStart()
        {
            for (int s = 0; s < ItemCatalog.Shapes.Length; s++)
            {
                int rot = 0;
                for (int i = 0; i < 4; i++) rot = ItemCatalog.Turned(rot);
                Assert.AreEqual(0, rot);
                CollectionAssert.AreEquivalent(ItemCatalog.RotatedCells(s, 0), ItemCatalog.RotatedCells(s, 3 + 1 & 3));
            }
        }

        [Test]
        public void IPieceRotatesToVertical()
        {
            var size = ItemCatalog.Size(ItemCatalog.RotatedCells(3, 1));
            Assert.AreEqual(new Vector2Int(1, 4), size);
        }

        [Test]
        public void FitsRespectsHolesAndOccupiedCells()
        {
            var mono = ItemCatalog.RotatedCells(0, 0);
            var occupied = new HashSet<Vector2Int>();
            Assert.IsTrue(InventoryLayout.Fits(mono, 0, 0, occupied));
            Assert.IsFalse(InventoryLayout.Fits(mono, 0, InventoryLayout.Height - 1, occupied), "bottom-left corner is a hole");
            Assert.IsFalse(InventoryLayout.Fits(mono, -1, 0, occupied));
            Assert.IsFalse(InventoryLayout.Fits(mono, InventoryLayout.Width, 0, occupied));
            occupied.Add(new Vector2Int(2, 1));
            Assert.IsFalse(InventoryLayout.Fits(ItemCatalog.RotatedCells(3, 0), 0, 1, occupied), "I piece crosses an occupied cell");
            Assert.IsTrue(InventoryLayout.Fits(ItemCatalog.RotatedCells(3, 0), 0, 0, occupied));
        }

        [Test]
        public void StashAllPutsWhatFitsAndKeepsTheRest()
        {
            var stash = new TeamStash(8, 4);
            var items = new List<InventoryEntry>();
            // More single cells than the stash holds: the extra ones stay in the backpack.
            for (int i = 0; i < 8 * 4 + 3; i++) items.Add(new InventoryEntry { Shape = 0, Color = 1, X = (byte)(i % 8), Y = (byte)(i / 8) });
            int added = stash.AddAll(items, out var left);
            Assert.AreEqual(8 * 4, added);
            Assert.AreEqual(3, left.Count);
            Assert.IsFalse(stash.FindSpot(0, out _, out _, out _), "the stash is full");

            // A big piece goes in before the small ones fill the gaps.
            var fresh = new TeamStash(8, 4);
            var mixed = new List<InventoryEntry> { new() { Shape = 0 }, new() { Shape = 3 }, new() { Shape = 0 } };
            Assert.AreEqual(3, fresh.AddAll(mixed, out var rest));
            Assert.AreEqual(0, rest.Count);
        }

        /// <summary>A thing in every slot, and loot in the backpack's and the belt's grids.</summary>
        static InventoryEntry[] Equipped() => new InventoryEntry[]
        {
            new() { Shape = ItemCatalog.Book, Color = 1, X = Backpack.HandX }, // (any loot will do: what counts is the slot)
            new() { Shape = ItemCatalog.Book, Color = 2, X = Backpack.QuickX0 + 1 },
            new() { Shape = ItemCatalog.BeltBag, X = Backpack.WornX },
            new() { Shape = ItemCatalog.GasMask, X = Backpack.HeadX },
            new() { Shape = ItemCatalog.Boots, X = Backpack.FeetX },
        };

        static readonly InventoryEntry[] s_InTheGrids =
        {
            new() { Shape = ItemCatalog.Cans, Color = 1, X = 2, Y = 1 },
            new() { Shape = ItemCatalog.Cans, Color = 2, X = Backpack.BeltX0, Y = 0 },
        };

        [Test]
        public void PuttingAllAwayLeavesTheHandTheWornAndTheQuickSlots()
        {
            var pack = new Backpack();
            pack.ApplyReplicated(Equipped().Concat(s_InTheGrids));
            Assert.AreEqual(2, pack.LooseCount);
            CollectionAssert.AreEquivalent(s_InTheGrids, pack.Loose());
            int version = pack.Version;
            pack.KeepEquipped(new[] { s_InTheGrids[0] });
            CollectionAssert.AreEquivalent(Equipped().Append(s_InTheGrids[0]), pack.Entries, "what had no room is still carried");
            pack.KeepEquipped();
            CollectionAssert.AreEquivalent(Equipped(), pack.Entries);
            Assert.AreEqual(0, pack.LooseCount, "nothing to stash: no key hint");
            Assert.Greater(pack.Version, version, "the clients hear of it");
        }

        [Test]
        public void TheEngineTakesOnlyTheLootInTheGrids()
        {
            var inv = new GameObject("inv").AddComponent<PlayerInventory>();
            try
            {
                inv.Backpack.ApplyReplicated(Equipped().Concat(s_InTheGrids).Append(new InventoryEntry { Shape = ItemCatalog.Screwdriver, X = 5, Y = 1 }));
                int loose = s_InTheGrids.Sum(e => e.Value);
                Assert.AreEqual(loose, Stealth.Vehicles.CarHopper.LooseFuel(inv), "the prompt promises what goes in");
                Assert.Greater(Stealth.Vehicles.CarHopper.BackpackFuel(inv), loose, "what is held still counts as fuel the team has");
                var into = new List<(byte shape, byte color)>();
                inv.TakeLootServer(into);
                CollectionAssert.AreEquivalent(s_InTheGrids.Select(e => (e.Shape, e.Color)), into);
                CollectionAssert.AreEquivalent(Equipped().Select(e => e.Shape).Append(ItemCatalog.Screwdriver), inv.Items.Select(e => e.Shape));
            }
            finally { Object.DestroyImmediate(inv.gameObject); }
        }

        [Test]
        public void RandomColorFavoursRareColorsDeeper()
        {
            int Gold(int bonus)
            {
                var rng = new System.Random(1);
                int gold = 0;
                for (int i = 0; i < 5000; i++) if (ItemCatalog.RandomColor(rng, bonus) == 4) gold++;
                return gold;
            }
            Assert.Greater(Gold(10), Gold(0));
        }

        [Test]
        public void AThingsColourIsItsTypeNotItsWorth()
        {
            Assert.AreEqual(ItemType.Loot, ItemTypes.Of(ItemCatalog.Book));
            Assert.AreEqual(ItemType.Loot, ItemTypes.Of(ItemCatalog.Canister), "the dearest loot is still loot");
            Assert.AreEqual(ItemType.Hand, ItemTypes.Of(ItemCatalog.Flashlight));
            Assert.AreEqual(ItemType.Hand, ItemTypes.Of(ItemCatalog.Speaker), "thrown: from the hand");
            Assert.AreEqual(ItemType.Special, ItemTypes.Of(ItemCatalog.Key), "held too, but a job's");
            Assert.AreEqual(ItemType.Special, ItemTypes.Of(ItemCatalog.Reactor));
            for (int s = 0; s < ItemCatalog.Shapes.Length; s++)
            {
                string id = ItemCatalog.Shapes[s].Id;
                if (ItemCatalog.WornOn(s) != WearSlot.None) Assert.AreEqual(ItemType.Worn, ItemTypes.Of(s), id);
                else if (ItemCatalog.Holdable(s)) Assert.AreNotEqual(ItemType.Loot, ItemTypes.Of(s), id + ": the hand can use it");
                if (ItemTypes.Of(s) == ItemType.Loot) Assert.IsFalse(ItemCatalog.Interactive(s), id + " does something: not mere loot");
            }
        }

        [Test]
        public void TheFourTypesAreToldApart()
        {
            var colours = new[] { ItemCatalog.Book, ItemCatalog.Flashlight, ItemCatalog.Boots, ItemCatalog.Key }.Select(s => ItemTypes.ColorOf(s)).ToArray();
            for (int a = 0; a < colours.Length; a++)
                for (int b = a + 1; b < colours.Length; b++)
                    Assert.Greater(Mathf.Abs(colours[a].r - colours[b].r) + Mathf.Abs(colours[a].g - colours[b].g) + Mathf.Abs(colours[a].b - colours[b].b), 0.25f, $"{a} and {b}");
        }
    }
}
