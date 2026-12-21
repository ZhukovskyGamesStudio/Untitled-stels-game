using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>The house's open keys tell what changed (<see cref="KeySet"/>), and a thing is found by its number (<see cref="Numbered{T}"/>): nobody looks through all of them.</summary>
    public class KeySetTests
    {
        [Test]
        public void OnlyWhatReallyChangedIsTold()
        {
            var keys = new KeySet();
            var told = new List<int>();
            keys.Changed += told.Add;
            int door = OpenKeys.Door(3), lamp = OpenKeys.Lights(5);
            Assert.IsTrue(keys.Add(door));
            Assert.IsFalse(keys.Add(door), "open already");
            Assert.IsFalse(keys.Remove(lamp), "shut already");
            Assert.IsFalse(keys.Set(door, true));
            CollectionAssert.AreEqual(new[] { door }, told);
            Assert.IsTrue(keys.Flip(lamp), "switched: open now");
            Assert.IsFalse(keys.Flip(lamp), "and back");
            CollectionAssert.AreEqual(new[] { door, lamp, lamp }, told);
            told.Clear();
            keys.Add(lamp);
            keys.Clear();
            CollectionAssert.AreEquivalent(new[] { lamp, lamp, door }, told, "each of those that were open is told of");
            Assert.AreEqual(0, keys.Count);
            told.Clear();
            keys.Clear();
            Assert.IsEmpty(told, "nothing was open");
        }

        [Test]
        public void EachKindKeepsItsOwnKeysAndCount()
        {
            var keys = new KeySet();
            int holes = keys.VersionOf(OpenKind.Hole);
            keys.Add(OpenKeys.Door(1));
            keys.Add(OpenKeys.Door(2));
            keys.Add(OpenKeys.Hole(0, 4, 6));
            Assert.AreEqual(holes + 1, keys.VersionOf(OpenKind.Hole), "a door is no news to who follows the holes");
            CollectionAssert.AreEquivalent(new[] { OpenKeys.Door(1), OpenKeys.Door(2) }, keys.Of(OpenKind.Door));
            CollectionAssert.AreEquivalent(new[] { OpenKeys.Hole(0, 4, 6) }, keys.Of(OpenKind.Hole));
            keys.Remove(OpenKeys.Door(1));
            CollectionAssert.AreEquivalent(new[] { OpenKeys.Door(2) }, keys.Of(OpenKind.Door));
            Assert.IsEmpty(keys.Of(OpenKind.Safe));
            Assert.AreEqual(2, keys.Count());
        }

        [Test]
        public void AThingIsFoundByItsNumber()
        {
            var things = new Numbered<string>();
            string old = new("door"), next = new("next house's door");
            things.Put(-1, old);
            Assert.IsNull(things.Of(-1), "not numbered");
            things.Put(7, old);
            Assert.AreSame(old, things.Of(7));
            things.Put(7, next);
            Assert.AreSame(next, things.Of(7), "the later one is meant");
            things.Drop(7, old);
            Assert.AreSame(next, things.Of(7), "the old one going takes nothing with it");
            things.Drop(7, next);
            Assert.IsNull(things.Of(7));
        }
    }
}
