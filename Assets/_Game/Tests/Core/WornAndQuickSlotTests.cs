using NUnit.Framework;
using Stealth.Items;
using Stealth.Player;

namespace Stealth.Tests
{
    /// <summary>The body's slots (head, belt, feet: worn things work) and the quick slots (keys 1–3 into the hand) of the backpack.</summary>
    public class WornAndQuickSlotTests
    {
        static Backpack With(params InventoryEntry[] items)
        {
            var b = new Backpack();
            b.ApplyReplicated(items);
            return b;
        }

        [Test]
        public void EachThingIsWornInItsOwnSlot()
        {
            Assert.AreEqual(WearSlot.Head, ItemCatalog.WornOn(ItemCatalog.GasMask));
            Assert.AreEqual(WearSlot.Belt, ItemCatalog.WornOn(ItemCatalog.BeltBag));
            Assert.AreEqual(WearSlot.Feet, ItemCatalog.WornOn(ItemCatalog.Boots));
            Assert.AreEqual(WearSlot.Feet, ItemCatalog.WornOn(ItemCatalog.JumpBoots));
            Assert.AreEqual(WearSlot.None, ItemCatalog.WornOn(ItemCatalog.Flashlight));
            var b = With();
            Assert.IsTrue(b.CanPlace(ItemCatalog.Boots, 0, Backpack.FeetX, 0));
            Assert.IsFalse(b.CanPlace(ItemCatalog.Boots, 0, Backpack.HeadX, 0), "boots do not go on the head");
            Assert.IsFalse(b.CanPlace(ItemCatalog.Flashlight, 0, Backpack.FeetX, 0));
            Assert.IsTrue(b.CanPlace(ItemCatalog.GasMask, 0, Backpack.HeadX, 0));
        }

        [Test]
        public void WornThingsWorkCarriedOnesDoNot()
        {
            var packed = With(new InventoryEntry { Shape = ItemCatalog.Boots, X = 0, Y = 0 });
            Assert.IsTrue(packed.Carries(ItemCatalog.Boots));
            Assert.IsFalse(packed.Wears(ItemCatalog.Boots), "in the backpack the boots do nothing");
            var worn = With(new InventoryEntry { Shape = ItemCatalog.JumpBoots, X = Backpack.FeetX });
            Assert.IsTrue(worn.Wears(ItemCatalog.Boots), "the jump boots are boots too");
            Assert.IsTrue(worn.WearsExactly(ItemCatalog.JumpBoots));
            Assert.IsFalse(worn.CanPlace(ItemCatalog.Boots, 0, Backpack.FeetX, 0), "one pair on the feet");
            Assert.IsFalse(worn.Occupied().Count > 0, "a worn thing takes no cells");
        }

        [Test]
        public void APickedUpThingToWearIsPutOnWhenItsSlotIsFree()
        {
            var b = With();
            Assert.IsTrue(b.FindSpot(ItemCatalog.GasMask, out byte x, out _, out _));
            Assert.AreEqual(Backpack.HeadX, x);
            b = With(new InventoryEntry { Shape = ItemCatalog.Boots, X = Backpack.FeetX });
            Assert.IsTrue(b.FindSpot(ItemCatalog.JumpBoots, out x, out _, out _));
            Assert.Less(x, Backpack.BeltX0, "the feet are taken: into the backpack's grid");
        }

        [Test]
        public void AQuickSlotsKeySwapsItsThingWithTheHand()
        {
            var b = With(
                new InventoryEntry { Shape = ItemCatalog.Medkit, X = Backpack.QuickX0 },
                new InventoryEntry { Shape = ItemCatalog.Flashlight, X = Backpack.HandX });
            Assert.IsTrue(b.QuickToHand(0));
            Assert.AreEqual(ItemCatalog.Medkit, b.Entries[b.HandIndex()].Shape, "the slot's thing is in the hand");
            Assert.AreEqual(ItemCatalog.Flashlight, b.Entries[b.QuickIndex(0)].Shape, "the held one sits in the slot");
            Assert.IsTrue(b.QuickToHand(0));
            Assert.AreEqual(ItemCatalog.Flashlight, b.Entries[b.HandIndex()].Shape, "again: back as it was");
        }

        [Test]
        public void AnEmptyQuickSlotsKeyHolstersTheHand()
        {
            var b = With(new InventoryEntry { Shape = ItemCatalog.Coffee, X = Backpack.HandX });
            Assert.IsTrue(b.QuickToHand(2));
            Assert.AreEqual(-1, b.HandIndex());
            Assert.AreEqual(ItemCatalog.Coffee, b.Entries[b.QuickIndex(2)].Shape);
            Assert.IsFalse(With().QuickToHand(1), "nothing in the slot or the hand: nothing to do");
            Assert.IsFalse(With().QuickToHand(Backpack.QuickSlots), "no such slot");
        }

        [Test]
        public void OnlyHoldableThingsSitInAQuickSlotOneEach()
        {
            var b = With(new InventoryEntry { Shape = ItemCatalog.Medkit, X = Backpack.QuickX0 + 1 });
            Assert.IsFalse(b.CanPlace(ItemCatalog.Book, 0, Backpack.QuickX0, 0), "a book is not held");
            Assert.IsTrue(b.CanPlace(ItemCatalog.Coffee, 0, Backpack.QuickX0, 0));
            Assert.IsFalse(b.CanPlace(ItemCatalog.Coffee, 0, Backpack.QuickX0 + 1, 0), "the slot is taken");
            Assert.AreEqual(0, b.Occupied().Count, "a quick slot's thing takes no cells");
        }

        [Test]
        public void ATakenWearableIsPutOnWhereverItCameFrom()
        {
            var b = With();
            Assert.IsTrue(b.PlaceTaken(ItemCatalog.GasMask, 0, 0, 0, 0, out _), "dropped onto the grid from the stash or the bench");
            Assert.AreEqual(WearSlot.Head, Backpack.WornIn(b.Entries[0]), "it is put on: a gas mask in the backpack would do nothing");
            Assert.IsTrue(b.PlaceTaken(ItemCatalog.GasMask, 0, 2, 0, 0, out _), "a second one");
            Assert.AreEqual(WearSlot.None, Backpack.WornIn(b.Entries[1]), "the head is taken: the second goes into the grid");
            Assert.IsFalse(b.PlaceTaken(ItemCatalog.Boots, 0, Backpack.HandX, 0, 0, out _), "boots are not held");
            Assert.IsTrue(b.PlaceTaken(ItemCatalog.Boots, 0, Backpack.QuickX0, 0, 0, out _) == false, "nor kept in a quick slot");
        }
    }
}
