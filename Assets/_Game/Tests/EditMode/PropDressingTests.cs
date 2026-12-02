using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The things that lie with furniture (PropDressing): on the piece they belong to, the same for the same seed.</summary>
    public class PropDressingTests
    {
        static readonly DressingSettings Always = new() { ToiletPaperChance = 1f, BinChance = 1f, SpotChance = 1f };

        /// <summary>A bookcase's spots as its prefab has them (one a board), for the pure planner.</summary>
        static PropSpots Spots(PropKind kind)
        {
            if (kind != PropKind.Bookshelf) return null;
            var go = new GameObject("spots");
            var s = go.AddComponent<PropSpots>();
            s.Items = new[] { "book", "book" };
            s.Points = new[] { new Vector3(0f, 0.52f, 0f), new Vector3(0f, 1.02f, 0f) };
            s.Yaws = new[] { 0f, 0f };
            return s;
        }

        [Test]
        public void EveryPieceGetsItsThingOnItselfWhenTheChanceIsCertain()
        {
            int books = 0, junk = 0;
            foreach (var l in TestHouses.Offices())
            {
                var things = PropDressing.Plan(l, new System.Random(5), Always, Spots);
                foreach (var t in things)
                {
                    // the piece under it: its footprint holds the thing
                    var owner = l.Props.FirstOrDefault(p => Mathf.Abs(p.Position.y - t.Position.y) < 2f && Furnisher.FootAt(p.Kind, p.Position, p.RotationY).Contains(new Vector2(t.Position.x, t.Position.z))
                                                           && p.Kind is PropKind.Bookshelf or PropKind.ToiletStall or PropKind.TrashBin);
                    Assert.IsTrue(owner.Kind is PropKind.Bookshelf or PropKind.ToiletStall or PropKind.TrashBin, $"{ItemCatalog.Shapes[t.Shape].Id} at {t.Position} lies on no piece of its own");
                    float over = t.Position.y - owner.Position.y;
                    switch (owner.Kind)
                    {
                        case PropKind.Bookshelf:
                            Assert.AreEqual(ItemCatalog.Book, t.Shape);
                            Assert.IsTrue(Mathf.Abs(over - 0.54f) < 0.01f || Mathf.Abs(over - 1.04f) < 0.01f, $"a book {over:0.00} m up: on none of its spots");
                            books++;
                            break;
                        case PropKind.ToiletStall:
                            Assert.AreEqual(PropDressing.ToiletPaper, t.Shape);
                            Assert.AreEqual(PropDressing.DuctTop + 0.02f, over, 0.01f);
                            break;
                        case PropKind.TrashBin:
                            Assert.LessOrEqual(Mathf.Max(ItemCatalog.ModelSize(t.Shape).x, ItemCatalog.ModelSize(t.Shape).z), 0.45f, "junk in a bin fits in it");
                            junk++;
                            break;
                    }
                }
                Assert.AreEqual(l.Props.Count(p => p.Kind == PropKind.ToiletStall), things.Count(t => t.Shape == PropDressing.ToiletPaper), "a roll in every cubicle");
            }
            Assert.Greater(books, 0, "the offices have bookcases");
            Assert.Greater(junk, 0, "and bins");
        }

        [Test]
        public void TheSameSeedLaysTheSameThings()
        {
            var l = TestHouses.Offices()[0];
            var a = PropDressing.Plan(l, new System.Random(11));
            var b = PropDressing.Plan(l, new System.Random(11));
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].Position, b[i].Position);
        }

        [Test]
        public void NothingLiesWhereTheChanceIsNil()
        {
            var none = new DressingSettings { ToiletPaperChance = 0f, BinChance = 0f, SpotChance = 0f };
            Assert.IsEmpty(PropDressing.Plan(TestHouses.Offices()[0], new System.Random(3), none, Spots));
        }
    }
}
