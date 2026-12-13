using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    public class RouteSheetTests
    {
        [Test]
        public void TheRouteIsLaidThirtyHousesAheadAndTheSameWhenAsked()
        {
            var a = new RunMap(4242);
            var b = new RunMap(4242);
            for (int d = 0; d < RunMap.Planned; d++)
            {
                Assert.AreEqual(a.LanesAt(d), b.LanesAt(d));
                Assert.AreEqual(a.ConspiracyLane(d), b.ConspiracyLane(d));
                for (int l = 0; l < a.LanesAt(d); l++)
                {
                    Assert.AreEqual(a.Node(d, l).Seed, b.Node(d, l).Seed);
                    Assert.AreEqual(a.Node(d, l).Kind, b.Node(d, l).Kind);
                    CollectionAssert.AreEqual(a.Next(d, l), b.Next(d, l));
                }
            }
        }

        [Test]
        public void AMapKeepsTheHouseItWasFoundInAndDrawsEveryHouseByItsKind()
        {
            for (int d = 0; d < RunMap.Planned; d++)
                for (int l = 0; l < RunMap.MaxLanes; l++)
                {
                    Assert.IsTrue(RouteSheet.Found(RouteSheet.Stamp(d, l), out int dd, out int ll));
                    Assert.AreEqual((d, l), (dd, ll));
                }
            Assert.IsFalse(RouteSheet.Found(0, out _, out _), "a map from nowhere");
            var map = new RunMap(77);
            var nodes = new List<SheetNode>();
            var edges = new List<SheetEdge>();
            RouteSheet.Lay(map, 3, 1, nodes, edges);
            foreach (var n in nodes) Assert.AreEqual(map.Node(n.Depth, n.Lane).Kind, n.Kind);
        }

        [Test]
        public void TheSheetShowsEveryWayOnFromHereAndOnlyThose()
        {
            var map = new RunMap(4242);
            var nodes = new List<SheetNode>();
            var edges = new List<SheetEdge>();
            RouteSheet.Lay(map, 1, 0, nodes, edges);
            Assert.AreEqual(1, nodes.Count(n => n.Here), "one house here");
            Assert.IsTrue(nodes[0].Here && nodes[0].Depth == 1 && nodes[0].Lane == 0);
            Assert.AreEqual(map.Next(1, 0).Count, edges.Count(e => e.From == 0), "every way on from here");
            for (int c = 1; c < RouteSheet.Columns; c++)
                Assert.IsTrue(nodes.Any(n => n.Depth == 1 + c), $"column {c} drawn");
            foreach (var n in nodes.Where(n => !n.Here))
                Assert.IsTrue(edges.Any(e => nodes[e.To].Depth == n.Depth && nodes[e.To].Lane == n.Lane), "every house drawn is reached by a drive");
            foreach (var e in edges)
            {
                Assert.AreEqual(nodes[e.From].Depth + 1, nodes[e.To].Depth, "a drive goes one column on");
                Assert.Contains(nodes[e.To].Lane, map.Next(nodes[e.From].Depth, nodes[e.From].Lane).ToList(), "only the map's own roads");
            }
            foreach (var n in nodes)
            {
                Assert.That(n.X, Is.InRange(0f, 1f));
                Assert.That(n.Y, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void OneConspiracyHouseAColumnFromTheThirdAndItIsCircledOnlyAhead()
        {
            var map = new RunMap(777);
            for (int d = -1; d < RunMap.ConspiracyFrom; d++) Assert.AreEqual(-1, map.ConspiracyLane(d), $"none in column {d}");
            for (int d = RunMap.ConspiracyFrom; d < 12; d++)
            {
                int lane = map.ConspiracyLane(d);
                Assert.That(lane, Is.InRange(0, map.LanesAt(d) - 1));
                Assert.AreEqual(lane, new RunMap(777).ConspiracyLane(d), "the same on every peer");
            }
            var nodes = new List<SheetNode>();
            var edges = new List<SheetEdge>();
            for (int here = -1; here < 8; here++)
            {
                RouteSheet.Lay(map, here, 0, nodes, edges);
                foreach (var n in nodes)
                    Assert.AreEqual(n.Depth - here is >= 1 and <= RouteSheet.CircleAhead && map.IsConspiracy(n.Depth, n.Lane), n.Circled, $"{here}: {n.Depth}/{n.Lane}");
            }
        }
    }
}
