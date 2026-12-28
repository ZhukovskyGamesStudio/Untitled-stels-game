using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Furniture that opens (cupboards, chests of drawers, fridges, lockers): the strip its doors and drawers swing into is
    /// the room's own floor — it never faces a wall — and no other furniture stands in it; two such pieces never open into
    /// each other. Chairs and bins do not count.
    /// </summary>
    public class OpeningFurnitureTests
    {
        static string Describe(LevelLayout l, (int prop, int other) c)
        {
            var p = l.Props[c.prop];
            string what = c.other < 0 ? "faces a wall" : $"blocked by {l.Props[c.other].Kind} at {l.Props[c.other].Position} yaw {l.Props[c.other].RotationY:0}";
            return $"{p.Kind} at {p.Position} yaw {p.RotationY:0}: {what} (room {l.Plan.RoomAt(p.Position + Vector3.up * 0.1f)?.Type})";
        }

        static void Check(IEnumerable<LevelLayout> houses)
        {
            var report = new List<string>();
            int opening = 0;
            foreach (var l in houses)
            {
                opening += l.Props.Count(p => PropOpening.Opens.Contains(p.Kind));
                foreach (var c in PropOpening.OpeningClashes(l)) report.Add($"seed {l.Seed} house {l.LevelIndex}: {Describe(l, c)}");
            }
            Assert.Greater(opening, 20, "the sample has furniture that opens");
            Assert.IsEmpty(report, $"{report.Count} of {opening}:\n" + string.Join("\n", report.Take(40)));
        }

        [Test]
        public void WhatOpensHasRoomToOpen() => Check(TestHouses.Sample);

        [Test]
        public void WhatOpensHasRoomToOpenInEveryKindOfHouse()
        {
            // a house of every kind at 1 and 3: the houses the map terminals and the light are checked on too
            Check(TestHouses.Kinds(1, 3).Select(k => k.layout).ToList());
        }

        [Test]
        public void TheStripIsInFrontOfThePieceAndNeighboursAlongAWallDoNotClash()
        {
            // a cabinet at the origin facing +Z: its strip lies in front of it, as wide as it is
            var foot = PropFootprints.FootAt(PropKind.Cabinet, Vector3.zero, 0f);
            var swing = PropOpening.SwingAt(PropKind.Cabinet, Vector3.zero, 0f);
            Assert.Greater(swing.yMin, foot.yMax - 0.001f);
            Assert.AreEqual(PropOpening.OpenReach(PropKind.Cabinet), swing.yMax - foot.yMax, 0.02f);
            Assert.LessOrEqual(swing.width, foot.width);
            // turned to face +X, the strip is at +X
            var turned = PropOpening.SwingAt(PropKind.Cabinet, Vector3.zero, 90f);
            Assert.Greater(turned.xMin, 0f);
            // the next cabinet along the same wall: neither stands in the other's strip, the strips do not cross
            var next = new Vector3(foot.width, 0f, 0f);
            Assert.IsFalse(PropFootprints.FootAt(PropKind.Cabinet, next, 0f).Overlaps(swing));
            Assert.IsFalse(PropOpening.SwingAt(PropKind.Cabinet, next, 0f).Overlaps(swing));
        }

        [Test]
        public void ChairsAndBinsMayStandInFrontButFurnitureMayNot()
        {
            // (2026-12-22: the technician's stool was not among them, and a clinic lab's bench groups were refused with it)
            Assert.IsFalse(PropOpening.BlocksOpening(PropKind.DentalLabBench, PropKind.OperatorStool), "a technician's stool is pushed aside");
            Assert.IsFalse(PropOpening.BlocksOpening(PropKind.GlazingBench, PropKind.OperatorStool), "a technician's stool is pushed aside");
            Assert.IsFalse(PropOpening.BlocksOpening(PropKind.ExecutiveDesk, PropKind.Chair), "the boss's own chair");
            Assert.IsFalse(PropOpening.BlocksOpening(PropKind.Cabinet, PropKind.TrashBin));
            Assert.IsTrue(PropOpening.BlocksOpening(PropKind.Cabinet, PropKind.Desk));
            Assert.IsTrue(PropOpening.BlocksOpening(PropKind.MirrorSink, PropKind.Wheelchair), "a vanity's door swings into a parked wheelchair");
            Assert.IsTrue(PropOpening.BlocksOpening(PropKind.Dresser, PropKind.DoubleBed));
            Assert.IsFalse(PropOpening.BlocksOpening(PropKind.WallCabinet, PropKind.KitchenCounter), "the cupboards over the counter open over it");
            Assert.IsTrue(PropOpening.BlocksOpening(PropKind.WallCabinet, PropKind.Fridge), "a tall fridge is in a wall cupboard's way");
            Assert.IsFalse(PropOpening.BlocksOpening(PropKind.KitchenCounter, PropKind.WallCabinet));
        }

        [Test]
        public void TheListOfWhatOpensMatchesThePrefabs()
        {
            var art = TestAssets.LevelArt;
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab == null) continue;
                bool opens = prefab.GetComponentInChildren<Stealth.Items.Storage>(true) != null;
                Assert.AreEqual(opens, PropOpening.Opens.Contains(kind), $"{kind}: Items.Storage on its prefab and PropOpening.Opens disagree");
            }
        }
    }
}
