using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The vault panels worked on their own faces (VaultConsoleRules, PanelPointer): what goes over the wire, which keys play, the pointer.</summary>
    public class VaultConsoleFaceTests
    {
        [Test]
        public void ASwitchOrSequenceFaceCrossesTheWireWhole()
        {
            for (int console = 0; console < 3; console++)
                foreach (int lit in new[] { 0, 1, 0b1010, 0x1FF })
                    foreach (int hover in new[] { 0, 3, 8, VaultConsoleRules.None })
                    {
                        int packed = VaultConsoleRules.PackLamps(console, lit, 5, hover, VaultConsoleRules.Wrong, 6);
                        Assert.AreEqual(console, VaultConsoleRules.ConsoleOf(packed));
                        var f = VaultConsoleRules.Unpack(packed, false);
                        Assert.AreEqual(console, f.Console);
                        Assert.AreEqual(lit, f.Lit);
                        Assert.AreEqual(5, f.Done);
                        Assert.AreEqual(hover, f.Hover);
                        Assert.AreEqual(VaultConsoleRules.Wrong, f.Event);
                        Assert.AreEqual(6, f.Serial);
                    }
            Assert.AreEqual(0, VaultConsoleRules.PackLamps(-1, 0x1FF, 3, 2, 1, 1), "at no panel: nothing");
            Assert.AreEqual(-1, VaultConsoleRules.ConsoleOf(0));
            Assert.AreEqual(-1, VaultConsoleRules.Unpack(0, false).Console);
            Assert.AreEqual(0, VaultConsoleRules.Unpack(VaultConsoleRules.PackLamps(1, 0, 0, 0, 0, 9), false).Serial & ~7, "the count wraps in three bits");
        }

        [Test]
        public void ADialFaceCrossesTheWireWhole()
        {
            foreach (float turn in new[] { 0f, 0.25f, 0.5f, 0.999f })
                for (int found = 0; found <= 3; found++)
                {
                    int packed = VaultConsoleRules.PackDial(2, turn, found, VaultConsoleRules.Found, 3);
                    var f = VaultConsoleRules.Unpack(packed, true);
                    Assert.AreEqual(2, f.Console);
                    Assert.AreEqual(turn, f.Turn, 1e-3f);
                    Assert.AreEqual(found, f.Done);
                    Assert.AreEqual(VaultConsoleRules.Found, f.Event);
                    Assert.AreEqual(3, f.Serial);
                }
            Assert.AreEqual(0.25f, VaultConsoleRules.Unpack(VaultConsoleRules.PackDial(0, 1.25f, 0, 0, 0), true).Turn, 1e-3f, "a whole turn more is the same place");
        }

        [Test]
        public void TheSequencePlaysOnAShapeOfTheKeypad()
        {
            for (int lamps = 0; lamps <= VaultConsoleRules.Keys; lamps++)
            {
                var keys = VaultConsoleRules.SequenceKeys(lamps);
                Assert.AreEqual(lamps, keys.Count);
                Assert.AreEqual(lamps, keys.Distinct().Count(), "a key a lamp");
                Assert.IsTrue(keys.All(k => k >= 0 && k < VaultConsoleRules.Keys));
                // mirrored left to right: a shape that reads at once
                var mirrored = keys.Select(k => k / 3 * 3 + (2 - k % 3)).OrderBy(k => k);
                CollectionAssert.AreEqual(keys.OrderBy(k => k), mirrored, $"{lamps} lamps: symmetric");
            }
            CollectionAssert.AreEqual(new[] { 1, 3, 5, 7 }, VaultConsoleRules.SequenceKeys(4), "the default four: a cross");
            Assert.AreEqual(VaultConsoleRules.Keys, VaultConsoleRules.SequenceKeys(40).Count, "never more than the keypad");
            Assert.AreEqual(1 << 5, VaultConsoleRules.SequenceLit(4, 2, -1), "lamp 2 of four is the key on the right");
            Assert.AreEqual((1 << 1) | (1 << 8), VaultConsoleRules.SequenceLit(4, 0, 8), "and a key just pressed lights with it");
            Assert.AreEqual(0, VaultConsoleRules.SequenceLit(4, -1, -1));
        }

        [Test]
        public void ALockFitsItsPanel()
        {
            Assert.AreEqual(4, VaultConsoleRules.SwitchCount(4, 4));
            Assert.AreEqual(4, VaultConsoleRules.SwitchCount(6, 4), "no more switches than toggles");
            Assert.AreEqual(3, VaultConsoleRules.SwitchCount(1, 4), "at least three");
            Assert.AreEqual(6, VaultConsoleRules.SwitchCount(6, 0), "a panel not known: as configured");
            Assert.AreEqual(4, new SwitchPuzzle(5, new ObjectiveSettings { Switches = 7 }, 4).Count);
            Assert.AreEqual(VaultConsoleRules.Keys, new SequenceLock(3, 0f, new ObjectiveSettings { SequenceLamps = 20 }, VaultConsoleRules.Keys).Lamps);
            Assert.AreEqual(4, new SequenceLock(3, 0f, new ObjectiveSettings(), VaultConsoleRules.Keys).Lamps, "the default is unchanged");
            Assert.AreEqual(new SequenceLock(3, 0f).At(1), new SequenceLock(3, 0f, null, VaultConsoleRules.Keys).At(1), "and so is its sequence");
        }

        [Test]
        public void TheSwitchesStartFromWhatThePanelShows()
        {
            var a = new SwitchPuzzle(17);
            var mask = a.Mask;
            a.Press(1);
            Assert.AreNotEqual(mask, a.Mask, "a press shows on the lamps");
            // a teammate left the panel so: another player's lock takes it up from there and solves it the same
            var b = new SwitchPuzzle(17);
            b.SetMask(a.Mask);
            Assert.AreEqual(a.Mask, b.Mask);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a.Lit(i), b.Lit(i));
            b.SetMask((1 << b.Count) - 1);
            Assert.IsFalse(b.Solved, "never handed over open");
            Assert.AreEqual(new SwitchPuzzle(17).Mask, new SwitchPuzzle(17).Mask, "the same on every peer");
        }

        [Test]
        public void ThePointerRestsOnTheNearestToggleAndStaysOnTheFace()
        {
            var spots = new List<Vector2> { new(-0.2f, 0f), new(-0.07f, 0f), new(0.07f, 0f), new(0.2f, 0f) };
            var p = new PanelPointer();
            p.Reset(Vector2.zero);
            Assert.AreEqual(1, p.Move(new Vector2(-0.05f, 0f), spots, 0.04f));
            Assert.AreEqual(0, p.Move(new Vector2(-5f, 3f), spots, 0.04f), "far left: the first");
            Assert.AreEqual(-0.24f, p.At.x, 1e-4f, "kept within the toggles and a little round them");
            Assert.AreEqual(0.04f, p.At.y, 1e-4f);
            Assert.AreEqual(3, p.Move(new Vector2(10f, 0f), spots, 0.04f));
            Assert.AreEqual(-1, p.Move(Vector2.zero, new List<Vector2>(), 0.04f), "nothing to rest on");
            Assert.AreEqual(2, PanelPointer.Nearest(new Vector2(0.1f, 0.1f), spots));
        }
    }
}
