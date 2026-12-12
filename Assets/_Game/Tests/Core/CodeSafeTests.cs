using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Code safes: the keypad's rules (<see cref="CodeLock"/>) and which safes take a code and where their notes lie (<see cref="SafeCodes"/>).</summary>
    public class CodeSafeTests
    {
        static CodeEntry Type(int code, params int[] keys)
        {
            var e = new CodeEntry();
            foreach (int k in keys) CodeLock.Press(ref e, k, code);
            return e;
        }

        [Test]
        public void DigitAndLetterKeysCarryTheirSymbols()
        {
            Assert.AreEqual("1234567890", new string(Enumerable.Range(0, 10).Select(k => CodeLock.Glyph(CodeAlphabet.Digits, k)).ToArray()));
            Assert.AreEqual("ABCDEFGHIJ", new string(Enumerable.Range(0, 10).Select(k => CodeLock.Glyph(CodeAlphabet.Letters, k)).ToArray()));
            Assert.AreEqual(' ', CodeLock.Glyph(CodeAlphabet.Digits, CodeLock.Enter), "enter has no symbol");
            // a code is three keys of its safe's kind: 3 digits or 3 letters
            int code = 4 * 100 + 9 * 10 + 0; // keys 4, 9, 0
            Assert.AreEqual("501", CodeLock.Text(CodeAlphabet.Digits, code));
            Assert.AreEqual("EJA", CodeLock.Text(CodeAlphabet.Letters, code));
            Assert.AreEqual(new[] { 4, 9, 0 }, Enumerable.Range(0, 3).Select(i => CodeLock.KeyOfCode(code, i)).ToArray());
        }

        [Test]
        public void TheRightThreeKeysAndEnterOpenIt()
        {
            int code = 3 * 100 + 0 * 10 + 7;
            var e = Type(code, 3, 0, 7);
            Assert.AreEqual(3, e.Count);
            Assert.AreEqual("4 1 8", CodeLock.Shown(CodeAlphabet.Digits, e), "the screen shows what is typed");
            Assert.AreEqual(CodeLock.Result.Opened, CodeLock.Press(ref e, CodeLock.Enter, code));
            Assert.AreEqual(0, e.Count, "the entry is wiped when it opens");
            Assert.AreEqual(0, e.Fails);
        }

        [Test]
        public void AWrongCodeWipesTheEntryAndCountsATry()
        {
            int code = 123;
            var e = Type(code, 1, 2, 4);
            Assert.AreEqual(CodeLock.Result.Wrong, CodeLock.Press(ref e, CodeLock.Enter, code));
            Assert.AreEqual(0, e.Count, "entry resets");
            Assert.AreEqual(1, e.Fails, "every peer sees a new wrong try");
            Assert.AreEqual("_ _ _", CodeLock.Shown(CodeAlphabet.Letters, e));
            // enter with fewer than three typed is wrong too
            CodeLock.Press(ref e, 1, code);
            Assert.AreEqual(CodeLock.Result.Wrong, CodeLock.Press(ref e, CodeLock.Enter, code));
            Assert.AreEqual(2, e.Fails);
            Assert.AreEqual(CodeLock.Result.Wrong, CodeLock.Press(ref e, CodeLock.Enter, code));
            Assert.AreEqual(CodeLock.Result.Wrong, CodeLock.Press(ref e, CodeLock.Enter, code));
            Assert.AreEqual(0, e.Fails, "counted mod 4: consecutive tries still differ");
            // after a wrong try the right code still opens it
            e = Type(code, 1, 2, 3);
            Assert.AreEqual(CodeLock.Result.Opened, CodeLock.Press(ref e, CodeLock.Enter, code));
        }

        [Test]
        public void AFourthSymbolIsNotTaken()
        {
            int code = 555;
            var e = Type(code, 5, 5, 5);
            var before = e;
            Assert.AreEqual(CodeLock.Result.Ignored, CodeLock.Press(ref e, 1, code));
            Assert.AreEqual(before, e, "nothing changes: nobody sees a press");
            Assert.AreEqual(CodeLock.Result.Ignored, CodeLock.Press(ref e, 12, code), "no such key");
            Assert.AreEqual(CodeLock.Result.Opened, CodeLock.Press(ref e, CodeLock.Enter, code));
        }

        [Test]
        public void EntriesAndKeysSurviveTheWire()
        {
            var e = Type(999, 9, 0, 4);
            CodeLock.Press(ref e, CodeLock.Enter, 999);
            e = Type(999, 7, 2);
            e.Fails = 3;
            Assert.AreEqual(e, CodeLock.Unpack(CodeLock.Pack(e)));
            foreach (int safe in new[] { 0, 5, 517, 40000 })
            {
                var (s, back) = CodeLock.FromWire(CodeLock.Wire(safe, e));
                Assert.AreEqual(safe, s);
                Assert.AreEqual(e, back);
            }
            for (int safe = 0; safe < 300; safe += 37)
                for (int key = 0; key <= CodeLock.Enter; key++)
                    Assert.AreEqual((safe, key), CodeLock.OfKeyIndex(CodeLock.KeyIndex(safe, key)));
        }

        [Test]
        public void CodesComeFromTheSeed()
        {
            var a = new System.Random(42);
            var b = new System.Random(42);
            var seen = new HashSet<int>();
            for (int i = 0; i < 200; i++)
            {
                int code = CodeLock.RandomCode(a);
                Assert.AreEqual(code, CodeLock.RandomCode(b));
                Assert.That(code, Is.InRange(0, 999));
                seen.Add(code);
            }
            Assert.Greater(seen.Count, 100, "codes vary");
        }

        static readonly FeatureSettings AllCoded = new() { CodeSafeShare = 1f, LetterCodeShare = 0.5f };

        [Test]
        public void EveryCodeSafeHasExactlyOneNoteOffTheFloor()
        {
            int safes = 0, letters = 0, digits = 0, otherRoom = 0;
            foreach (var l in TestHouses.Corpus(TestHouses.CorpusSize))
            {
                // (the shared house is not changed: its spots copied, the notes chosen again with every safe coded)
                var spots = new List<Vector3>(l.ItemSpots);
                var coded = SafeCodes.Choose(l, AllCoded, spots);
                int houseSafes = l.Props.Count(p => p.Kind is PropKind.Safe or PropKind.DrugDispenser);
                Assert.AreEqual(houseSafes, coded.Count, $"seed {l.Seed}: every safe (and every dispensing machine) takes a code at share 1");
                Assert.AreEqual(coded.Count, coded.Select(c => c.Prop).Distinct().Count(), "one entry (one note) a safe");
                Assert.AreEqual(coded.Count, coded.Select(c => c.Note).Distinct().Count(), "no two notes on one spot");
                Assert.AreEqual(coded.Count, coded.Select(c => (c.Alphabet, c.Code)).Distinct().Count(), "each safe takes only its own code");
                foreach (var c in coded)
                {
                    safes++;
                    if (c.Alphabet == CodeAlphabet.Letters) letters++;
                    else digits++;
                    Assert.That(l.Props[c.Prop].Kind is PropKind.Safe or PropKind.DrugDispenser);
                    Assert.IsTrue(SafeCodes.OffTheFloor(c.Note), $"seed {l.Seed}: a note lies on furniture, not on the floor ({c.Note})");
                    Assert.IsFalse(spots.Contains(c.Note), "the note's spot is taken from the loot");
                    var room = l.RoomAt(c.Note + Vector3.up * 0.3f);
                    Assert.IsNotNull(room);
                    Assert.AreNotEqual(l.VaultRoom, room.Id, "not in the vault");
                    Assert.AreNotEqual(l.StorageRoom, room.Id, "not in the storage room");
                    if (room != l.RoomAt(l.Props[c.Prop].Position + Vector3.up * 0.3f)) otherRoom++;
                }
                // the same house, the same safes, codes and notes
                var again = SafeCodes.Choose(l, AllCoded, new List<Vector3>(l.ItemSpots));
                CollectionAssert.AreEqual(coded.Select(c => (c.Prop, c.Alphabet, c.Code, c.Note)), again.Select(c => (c.Prop, c.Alphabet, c.Code, c.Note)));
            }
            Assert.Greater(safes, 3, "the corpus has safes");
            Assert.Greater(letters, 0, "some letter safes");
            Assert.Greater(digits, 0, "some digit safes");
            Assert.Greater(otherRoom, safes / 2, "a note mostly lies in another room than its safe");
        }

        [Test]
        public void TheHouseCodesSomeOfItsSafesAndTheirNotesLeaveTheLoot()
        {
            int coded = 0, dial = 0;
            foreach (var l in TestHouses.Corpus(TestHouses.CorpusSize))
            {
                foreach (var c in l.CodeSafes)
                {
                    coded++;
                    Assert.That(l.Props[c.Prop].Kind is PropKind.Safe or PropKind.DrugDispenser);
                    Assert.IsFalse(l.ItemSpots.Contains(c.Note), $"seed {l.Seed}: no loot on a note");
                    Assert.AreEqual(c.Prop, l.CodeSafeOf(c.Prop)?.Prop);
                }
                for (int i = 0; i < l.Props.Count; i++)
                {
                    if (l.Props[i].Kind == PropKind.Safe && l.CodeSafeOf(i) == null) dial++;
                    if (l.Props[i].Kind == PropKind.DrugDispenser) Assert.IsNotNull(l.CodeSafeOf(i), $"seed {l.Seed}: a dispensing machine always takes a code");
                }
            }
            Assert.Greater(coded, 0, "some safes take a code");
            Assert.Greater(dial, 0, "some keep the dial");
            var none = TestHouses.Corpus(1)[0];
            Assert.AreEqual(none.Props.Count(p => p.Kind == PropKind.DrugDispenser), SafeCodes.Choose(none, new FeatureSettings { CodeSafeShare = 0f }, new List<Vector3>()).Count, "share 0: no safe (a dispensing machine still)");
        }

        [Test]
        public void ANoteReadsFromTheFrontOfItsFurniture()
        {
            int checkedNotes = 0;
            foreach (var l in TestHouses.Corpus(TestHouses.CorpusSize))
                foreach (var c in SafeCodes.Choose(l, AllCoded, new List<Vector3>(l.ItemSpots)))
                {
                    int under = SafeCodes.PropUnder(l, c.Note);
                    if (under < 0) continue;
                    checkedNotes++;
                    float off = Mathf.Abs(Mathf.DeltaAngle(c.NoteYaw, l.Props[under].RotationY + 180f));
                    Assert.LessOrEqual(off, 20f, $"seed {l.Seed}: the note's top points away from the furniture's front");
                }
            Assert.Greater(checkedNotes, 0);
        }
    }
}
