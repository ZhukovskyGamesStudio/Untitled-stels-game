using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Vehicles;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// What a player carries (pure; the same on every peer — the server decides, the clients get it replicated): the
    /// backpack's grid, the belt's when a belt bag is worn, the hand slot, the three worn slots (head, belt, feet: what is
    /// worn works, <see cref="Wears"/>) and the quick slots (keys 1–3 put their thing in the hand). Where a thing fits, what is
    /// held, what a recipe can take; the place a thing taken from outside goes to.
    /// </summary>
    public sealed class Backpack
    {
        /// <summary>The hand slot: an entry with this X is held in the hand, not in the backpack's grid (one at a time).</summary>
        public const byte HandX = 255;

        public static bool InHand(InventoryEntry e) => e.X == HandX;

        /// <summary>The belt bag being worn: an entry with this X (no cells of the backpack). It brings the belt's grid.</summary>
        public const byte WornX = 254;

        /// <summary>The belt's 4 x 4 grid: entries with X from here (X − BeltX0 is the belt's column).</summary>
        public const byte BeltX0 = 100;

        public const int BeltSize = 4;

        public static bool Worn(InventoryEntry e) => e.X == WornX;

        /// <summary>The head's slot (a gas mask) and the feet's (boots): an entry with this X is worn there.</summary>
        public const byte HeadX = 253, FeetX = 252;

        /// <summary>The X of a worn slot (the belt's is <see cref="WornX"/>).</summary>
        public static byte XOf(WearSlot slot) => slot switch { WearSlot.Head => HeadX, WearSlot.Belt => WornX, _ => FeetX };

        /// <summary>The worn slot an entry is in, or <see cref="WearSlot.None"/>.</summary>
        public static WearSlot WornIn(InventoryEntry e) => e.X switch { HeadX => WearSlot.Head, WornX => WearSlot.Belt, FeetX => WearSlot.Feet, _ => WearSlot.None };

        /// <summary>The quick slots: an entry with X = <see cref="QuickX0"/> + n sits in quick slot n (its key puts it in the hand).</summary>
        public const byte QuickX0 = 240;

        public const int QuickSlots = 3;

        public static bool InQuick(InventoryEntry e) => e.X >= QuickX0 && e.X < QuickX0 + QuickSlots;

        public static bool InBelt(InventoryEntry e) => e.X >= BeltX0 && e.X < BeltX0 + BeltSize;

        /// <summary>
        /// In a slot of its own — the hand, a worn slot, a quick slot — and not in the backpack's or the belt's grid: what
        /// puts everything away at once (Linus, the car's floor, the engine) leaves it where it is.
        /// </summary>
        public static bool Equipped(InventoryEntry e) => InHand(e) || WornIn(e) != WearSlot.None || InQuick(e);

        public readonly List<InventoryEntry> Entries = new();

        /// <summary>Bumped on every change (the network twin replicates on change).</summary>
        public int Version { get; private set; }

        /// <summary>Client: contents as decided by the server.</summary>
        public void ApplyReplicated(IEnumerable<InventoryEntry> items)
        {
            Entries.Clear();
            Entries.AddRange(items);
            Version++;
        }

        /// <summary>How many things lie in the grids (not <see cref="Equipped"/>): what "stash all" would put away.</summary>
        public int LooseCount
        {
            get
            {
                int n = 0;
                foreach (var e in Entries) if (!Equipped(e)) n++;
                return n;
            }
        }

        /// <summary>The things in the grids (a new list).</summary>
        public List<InventoryEntry> Loose() => Entries.FindAll(e => !Equipped(e));

        /// <summary>The grids emptied: only what is <see cref="Equipped"/> stays, and what of them had no room elsewhere (<paramref name="left"/>).</summary>
        public void KeepEquipped(IEnumerable<InventoryEntry> left = null)
        {
            Entries.RemoveAll(e => !Equipped(e));
            if (left != null) Entries.AddRange(left);
            Changed();
        }

        public int TotalValue
        {
            get
            {
                int sum = 0;
                foreach (var e in Entries) sum += e.Value;
                return sum;
            }
        }

        public bool Carries(int color)
        {
            foreach (var e in Entries) if (ItemCatalog.ColorOf(e.Shape, e.Color) == color) return true; // (a blueprint's byte is its recipe)
            return false;
        }

        /// <summary>Anywhere on the player (backpack, belt, hand, a slot) — an upgraded one counts as its base (<see cref="ItemCatalog.Works"/>).</summary>
        public bool Carries(byte shape)
        {
            foreach (var e in Entries) if (ItemCatalog.Works(e.Shape, shape)) return true;
            return false;
        }

        /// <summary>Worn in its slot (boots on the feet, a gas mask on the head): only then does it work. An upgraded one counts as its base.</summary>
        public bool Wears(byte shape)
        {
            foreach (var e in Entries) if (WornIn(e) != WearSlot.None && ItemCatalog.Works(e.Shape, shape)) return true;
            return false;
        }

        /// <summary>This very thing worn (not a thing it is the upgrade of).</summary>
        public bool WearsExactly(byte shape)
        {
            foreach (var e in Entries) if (WornIn(e) != WearSlot.None && e.Shape == shape) return true;
            return false;
        }

        /// <summary>What is worn in <paramref name="slot"/> (index in <see cref="Entries"/>), -1 if nothing.</summary>
        public int WornIndex(WearSlot slot, int ignoreIndex = -1)
        {
            byte x = XOf(slot);
            for (int i = 0; i < Entries.Count; i++) if (i != ignoreIndex && Entries[i].X == x) return i;
            return -1;
        }

        /// <summary>What sits in a one-thing place (the hand, a quick slot, a body slot: its code), -1 if nothing.</summary>
        public int IndexIn(byte place)
        {
            for (int i = 0; i < Entries.Count; i++) if (Entries[i].X == place) return i;
            return -1;
        }

        /// <summary>What sits in quick slot <paramref name="slot"/> (index in <see cref="Entries"/>), -1 if nothing.</summary>
        public int QuickIndex(int slot, int ignoreIndex = -1)
        {
            for (int i = 0; i < Entries.Count; i++) if (i != ignoreIndex && Entries[i].X == QuickX0 + slot) return i;
            return -1;
        }

        public HashSet<Vector2Int> Occupied(int ignoreIndex = -1)
        {
            var set = new HashSet<Vector2Int>();
            for (int i = 0; i < Entries.Count; i++)
            {
                if (i == ignoreIndex || Equipped(Entries[i])) continue;
                var e = Entries[i];
                foreach (var c in e.Cells) set.Add(new Vector2Int(e.X + c.x, e.Y + c.y));
            }
            return set;
        }

        public int IndexAt(Vector2Int cell)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                if (Equipped(e)) continue;
                foreach (var c in e.Cells)
                    if (e.X + c.x == cell.x && e.Y + c.y == cell.y) return i;
            }
            return -1;
        }

        public bool CanPlace(int shape, int rot, int x, int y, int ignoreIndex = -1)
        {
            // the worn bag stays on while its belt holds something
            if (ignoreIndex >= 0 && ignoreIndex < Entries.Count && Worn(Entries[ignoreIndex]) && x != WornX && BeltCount() > 0) return false;
            if (x == HandX) return ItemCatalog.Holdable(shape) && HandIndex(ignoreIndex) < 0;
            if (x == WornX) return shape == ItemCatalog.BeltBag && WornIndex(ignoreIndex) < 0;
            if (x == HeadX || x == FeetX)
            {
                var slot = x == HeadX ? WearSlot.Head : WearSlot.Feet;
                return ItemCatalog.WornOn(shape) == slot && WornIndex(slot, ignoreIndex) < 0;
            }
            if (x >= QuickX0 && x < QuickX0 + QuickSlots) return ItemCatalog.Holdable(shape) && QuickIndex(x - QuickX0, ignoreIndex) < 0;
            if (x >= BeltX0 && x < BeltX0 + BeltSize)
                return WornIndex(ignoreIndex) >= 0 && BeltFits(ItemCatalog.RotatedCells(shape, rot), x, y, Occupied(ignoreIndex));
            return InventoryLayout.Fits(ItemCatalog.RotatedCells(shape, rot), x, y, Occupied(ignoreIndex));
        }

        /// <summary>Cells inside the belt's 4 x 4 grid (in the inventory's columns: <see cref="BeltX0"/> on) and free.</summary>
        public static bool BeltFits(Vector2Int[] cells, int x, int y, HashSet<Vector2Int> occupied)
        {
            foreach (var c in cells)
            {
                int cx = x + c.x, cy = y + c.y;
                if (cx < BeltX0 || cx >= BeltX0 + BeltSize || cy < 0 || cy >= BeltSize || occupied.Contains(new Vector2Int(cx, cy))) return false;
            }
            return true;
        }

        /// <summary>The worn belt bag (index in <see cref="Items"/>), -1 without one.</summary>
        public int WornIndex(int ignoreIndex = -1) => WornIndex(WearSlot.Belt, ignoreIndex);

        /// <summary>A belt bag is worn: the belt's grid is there.</summary>
        public bool HasBelt => WornIndex() >= 0;

        /// <summary>How many things are in the belt.</summary>
        public int BeltCount()
        {
            int n = 0;
            foreach (var e in Entries) if (InBelt(e)) n++;
            return n;
        }

        /// <summary>The item held in the hand slot (index in <see cref="Items"/>), -1 if the hand is empty.</summary>
        public int HandIndex(int ignoreIndex = -1)
        {
            for (int i = 0; i < Entries.Count; i++) if (i != ignoreIndex && InHand(Entries[i])) return i;
            return -1;
        }

        /// <summary>A flashlight that a battery can recharge: a flashlight below full charge.</summary>
        public bool CanRecharge(int flashlight) =>
            flashlight >= 0 && flashlight < Entries.Count && Entries[flashlight].Shape == ItemCatalog.Flashlight && Entries[flashlight].Color < ItemCatalog.FullCharge;

        /// <summary>First free position for an item, trying all rotations: the backpack, then the belt (if worn). Used by tests and quick pickup.</summary>
        public bool FindSpot(int shape, out byte x, out byte y, out byte rot)
        {
            var wear = ItemCatalog.WornOn(shape);
            if (wear != WearSlot.None && WornIndex(wear) < 0) { x = XOf(wear); y = 0; rot = 0; return true; } // a belt bag, boots, a gas mask are put on
            return FindSpotIn(shape, Occupied(), out x, out y, out rot);
        }

        /// <summary>The first free spot for a shape (backpack, then belt) among <paramref name="occupied"/> cells.</summary>
        bool FindSpotIn(int shape, HashSet<Vector2Int> occupied, out byte x, out byte y, out byte rot)
        {
            if (FindIn(shape, occupied, out x, out y, out rot)) return true;
            if (!HasBelt) return false;
            for (int r = 0; r < 4; r++)
            {
                var cells = ItemCatalog.RotatedCells(shape, r);
                for (int yy = 0; yy < BeltSize; yy++)
                    for (int xx = BeltX0; xx < BeltX0 + BeltSize; xx++)
                        if (BeltFits(cells, xx, yy, occupied))
                        {
                            x = (byte)xx; y = (byte)yy; rot = (byte)r;
                            return true;
                        }
            }
            return false;
        }

        static bool FindIn(int shape, HashSet<Vector2Int> occupied, out byte x, out byte y, out byte rot)
        {
            for (int r = 0; r < 4; r++)
            {
                var cells = ItemCatalog.RotatedCells(shape, r);
                for (int yy = 0; yy < InventoryLayout.Height; yy++)
                    for (int xx = 0; xx < InventoryLayout.Width; xx++)
                        if (InventoryLayout.Fits(cells, xx, yy, occupied))
                        {
                            x = (byte)xx; y = (byte)yy; rot = (byte)r;
                            return true;
                        }
            }
            x = y = rot = 0;
            return false;
        }

        /// <summary>
        /// Whether the thing at <paramref name="index"/> (in the backpack or the belt) can go into the occupied hand with the
        /// held one going back where it was — its place first (any turn), else the first free spot — and where that is.
        /// </summary>
        public bool CanSwapHand(int index, out byte x, out byte y, out byte rot)
        {
            x = y = rot = 0;
            int hand = HandIndex();
            if (index < 0 || index >= Entries.Count || hand < 0 || hand == index) return false;
            var e = Entries[index];
            var held = Entries[hand];
            if (Equipped(e) || !ItemCatalog.Holdable(e.Shape)) return false;
            var occupied = Occupied(index); // (the held one is off the grid)
            bool belt = e.X >= BeltX0 && e.X < BeltX0 + BeltSize;
            for (int r = 0; r < 4; r++)
            {
                var cells = ItemCatalog.RotatedCells(held.Shape, r);
                bool fits = belt ? HasBelt && BeltFits(cells, e.X, e.Y, occupied) : InventoryLayout.Fits(cells, e.X, e.Y, occupied);
                if (!fits) continue;
                x = e.X; y = e.Y; rot = (byte)r;
                return true;
            }
            return FindSpotIn(held.Shape, occupied, out x, out y, out rot);
        }

        /// <summary>
        /// Whether a thing from outside the backpack (the floor, the car's bed, the team stash) can go to this place: a free one,
        /// or the hand whatever it holds — the held thing makes way (<see cref="PlaceTaken"/>).
        /// </summary>
        public bool CanTake(int shape, int rot, int x, int y) =>
            x == HandX ? ItemCatalog.Holdable(shape) : CanPlace(shape, rot, x, y);

        /// <summary>
        /// Puts a thing taken from outside at its place (a wearable into its free slot instead of the grid). Into a busy hand: the held one goes to the first free spot of the
        /// backpack or the belt; with none, it is <paramref name="evicted"/> — the caller leaves it where the taken one was.
        /// </summary>
        public bool PlaceTaken(byte shape, byte color, byte x, byte y, byte rot, out InventoryEntry? evicted)
        {
            evicted = null;
            // a belt bag, boots, a gas mask taken into the grid are put on if their slot is free (from the floor, the stash,
            // the bench, the car's bed, a shelf alike): a thing that works only worn does not sit in the backpack by mistake
            var wear = ItemCatalog.WornOn(shape);
            if (wear != WearSlot.None && WornIndex(wear) < 0 && x != HandX && !(x >= QuickX0 && x < QuickX0 + QuickSlots)) { x = XOf(wear); y = 0; rot = 0; }
            if (!CanTake(shape, rot, x, y)) return false;
            int hand = x == HandX ? HandIndex() : -1;
            if (hand >= 0)
            {
                var held = Entries[hand];
                Entries.RemoveAt(hand);
                if (FindSpotIn(held.Shape, Occupied(), out var hx, out var hy, out var hr))
                {
                    held.X = hx; held.Y = hy; held.Rot = hr;
                    Entries.Add(held);
                }
                else evicted = held;
            }
            Entries.Add(new InventoryEntry { Shape = shape, Color = color, X = x, Y = y, Rot = rot });
            Changed();
            return true;
        }

        public void Changed() => Version++;

        /// <summary>
        /// A quick slot's key: its thing goes into the hand and what the hand held takes its place; an empty slot takes the
        /// held thing back (the key holsters). False if neither has anything.
        /// </summary>
        public bool QuickToHand(int slot)
        {
            if (slot < 0 || slot >= QuickSlots) return false;
            int quick = QuickIndex(slot), hand = HandIndex();
            if (quick < 0 && hand < 0) return false;
            if (hand >= 0) Entries[hand] = Moved(Entries[hand], (byte)(QuickX0 + slot));
            if (quick >= 0) Entries[quick] = Moved(Entries[quick], HandX);
            Changed();
            return true;
        }

        static InventoryEntry Moved(InventoryEntry e, byte x)
        {
            e.X = x;
            e.Y = 0;
            e.Rot = 0;
            return e;
        }

        /// <summary>The worn belt bag comes off only empty (its belt's things have nowhere to go).</summary>
        public bool Locked(int index) => Worn(Entries[index]) && BeltCount() > 0;

        /// <summary>Anywhere on the player, this very thing (not a thing it is the upgrade of).</summary>
        public bool CarriesExactly(byte shape)
        {
            foreach (var e in Entries) if (e.Shape == shape) return true;
            return false;
        }

        /// <summary>Whether the hand slot holds an item of this shape (keys and the stun work only from the hand).</summary>
        public bool Holds(byte shape)
        {
            int h = HandIndex();
            return h >= 0 && ItemCatalog.Works(Entries[h].Shape, shape);
        }

        /// <summary>Whether the hand slot holds this very thing (not a thing it is the upgrade of).</summary>
        public bool HoldsExactly(byte shape)
        {
            int h = HandIndex();
            return h >= 0 && Entries[h].Shape == shape;
        }

        /// <summary>Whether the backpack or the hand has an item of this shape (or its upgrade).</summary>
        public bool Has(byte shape) => Carries(shape);

        /// <summary>
        /// The shape of every thing a recipe may take (index = the backpack's), -1 for one it may not: the worn belt bag
        /// itself (the things in it count, like the one in the hand).
        /// </summary>
        public void CarriedForRecipe(List<int> into)
        {
            into.Clear();
            for (int i = 0; i < Entries.Count; i++) into.Add(Worn(Entries[i]) ? -1 : Entries[i].Shape);
        }

        /// <summary>Whether this backpack holds everything of <paramref name="recipe"/> (every peer: backpacks are replicated).</summary>
        public bool HoldsRecipe(IReadOnlyList<byte> recipe)
        {
            CarriedForRecipe(s_Carried);
            return CarUpgrades.Gather(s_Carried, recipe, s_Take);
        }

        /// <summary>For each thing of <paramref name="recipe"/>, whether this backpack has it (the bench ticks them off).</summary>
        public void RecipeHave(IReadOnlyList<byte> recipe, List<bool> have)
        {
            have.Clear();
            CarriedForRecipe(s_Carried);
            s_Take.Clear();
            foreach (byte need in recipe)
            {
                int found = -1;
                for (int i = 0; i < s_Carried.Count && found < 0; i++)
                    if (s_Carried[i] == need && !s_Take.Contains(i)) found = i;
                if (found >= 0) s_Take.Add(found);
                have.Add(found >= 0);
            }
        }

        static readonly List<int> s_Carried = new(), s_Take = new();
    }
}
