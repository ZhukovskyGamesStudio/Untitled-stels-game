using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    /// <summary>The run's map on the car's screens (RouteBoard) and how far along it the car is (DriveProgress).</summary>
    public class RouteBoardTests
    {
        const float W = 732f, H = 368f;

        static (List<BoardStop> stops, List<BoardWay> ways) Lay(RunMap map, int from, int depth, int lane) => Lay(map, from, depth, lane, out _);

        static (List<BoardStop> stops, List<BoardWay> ways) Lay(RunMap map, int from, int depth, int lane, out float scale)
        {
            var stops = new List<BoardStop>();
            var ways = new List<BoardWay>();
            scale = RouteBoard.Lay(map, from, depth, lane, W, H, stops, ways);
            return (stops, ways);
        }

        [TestCase(1, 30)]
        [TestCase(7, 30)]
        [TestCase(42, 30)]
        [TestCase(622765233, 30)]
        [TestCase(1, 5)]
        [TestCase(7, 8)]
        [TestCase(42, 12)]
        [TestCase(42, 13)]
        [TestCase(7, 17)] // (two strips of different lengths)
        public void EveryHouseAndEveryWayOfTheRunIsOnTheMap(int seed, int houses)
        {
            var map = new RunMap(seed, houses: houses);
            var (stops, ways) = Lay(map, 0, 0, 0);
            Assert.IsTrue(stops.Any(s => s.Camp), "the camp the run starts in");
            var drawn = ways.Select(w => (stops[w.From].Depth, stops[w.From].Lane, stops[w.To].Depth, stops[w.To].Lane)).ToHashSet();
            Assert.AreEqual(drawn.Count, ways.Count, "no way twice");
            Assert.AreEqual(houses - 1, stops.Max(s => s.Depth), "the run's last houses, nothing after them");
            for (int d = 0; d < houses; d++)
            for (int l = 0; l < map.LanesAt(d); l++)
            {
                var here = stops.Where(s => s.Depth == d && s.Lane == l).ToArray();
                Assert.IsNotEmpty(here, $"house {d}/{l}");
                Assert.IsTrue(here.All(s => s.Kind == map.Node(d, l).Kind), $"house {d}/{l}: its kind");
                if (d + 1 < houses)
                    foreach (int n in map.Next(d, l)) Assert.IsTrue(drawn.Contains((d, l, d + 1, n)), $"the way {d}/{l} to {n}");
            }
        }

        [TestCase(5, 5)]
        [TestCase(5, 9)]
        [TestCase(5, 10)]
        [TestCase(8, 8)]
        [TestCase(12, 23)]
        public void ARunPastTheEndOfAShortRouteGetsTheNextPage(int houses, int depth)
        {
            var map = new RunMap(7, houses: houses);
            var (stops, ways) = Lay(map, RouteBoard.FromLane(map, depth, 0, -1), depth, 0);
            int page = depth / houses * houses;
            Assert.AreEqual((page - 1, page + houses - 1), (stops.Min(s => s.Depth), stops.Max(s => s.Depth)), "from the column the page before ended with");
            Assert.AreEqual(1, ways.Count(w => w.Driven), "the way the car is on");
        }

        [TestCase(1, 0)]
        [TestCase(7, 5)]
        [TestCase(42, 14)]
        [TestCase(1, 15)]
        [TestCase(622765233, 29)]
        [TestCase(7, 30)]
        [TestCase(42, 44)]
        public void ThePlacesKeepApartAndInside(int seed, int depth)
        {
            var map = new RunMap(seed);
            var (stops, _) = Lay(map, 0, depth, 0);
            for (int i = 0; i < stops.Count; i++)
            {
                var a = stops[i];
                Assert.IsTrue(a.X >= 13f && a.X <= W - 13f && a.Y >= 13f && a.Y <= H - 13f, $"{a.Depth}/{a.Lane} at {a.X:0}, {a.Y:0}");
                for (int k = i + 1; k < stops.Count; k++)
                    Assert.Greater(System.Math.Max(System.Math.Abs(a.X - stops[k].X), System.Math.Abs(a.Y - stops[k].Y)), 27f, $"{a.Depth}/{a.Lane} and {stops[k].Depth}/{stops[k].Lane} one over another");
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(14)]
        [TestCase(15)]
        [TestCase(29)]
        [TestCase(30)]
        [TestCase(31)]
        public void TheCarsWayIsOneAndLongerThanTheOthers(int depth)
        {
            var map = new RunMap(42);
            int from = RouteBoard.FromLane(map, depth, 0, -1);
            var (stops, ways) = Lay(map, from, depth, 0);
            var driven = ways.Single(w => w.Driven);
            Assert.AreEqual((depth - 1, from, StopLook.From), (stops[driven.From].Depth, stops[driven.From].Lane, stops[driven.From].Look));
            Assert.AreEqual((depth, 0, StopLook.To), (stops[driven.To].Depth, stops[driven.To].Lane, stops[driven.To].Look));
            float Long(BoardWay w) => stops[w.To].X - stops[w.From].X;
            Assert.IsTrue(ways.Where(w => stops[w.To].Depth != depth).All(w => Long(driven) > 3f * Long(w)), "its progress can be seen");
        }

        /// <summary>A shorter run is easier to read: larger places, still apart and inside, and no less way for the car to be seen on.</summary>
        [Test]
        public void AShorterRunIsDrawnLarger()
        {
            float before = float.MaxValue;
            foreach (int houses in new[] { 5, 8, 12, 13, 17, 30, 40 })
            foreach (int seed in new[] { 1, 7, 42, 622765233 })
            {
                var map = new RunMap(seed, houses: houses);
                float scale = 0f;
                for (int depth = 0; depth < houses; depth++)
                {
                    int from = RouteBoard.FromLane(map, depth, 0, -1);
                    var (stops, ways) = Lay(map, from, depth, 0, out scale);
                    var driven = ways.Single(w => w.Driven);
                    float half = 18f * scale; // (the larger icons, of the way's two ends)
                    for (int i = 0; i < stops.Count; i++)
                    {
                        var a = stops[i];
                        Assert.IsTrue(a.X >= half && a.X <= W - half && a.Y >= half && a.Y <= H - half, $"{houses} houses, {a.Depth}/{a.Lane} at {a.X:0}, {a.Y:0}");
                        for (int k = i + 1; k < stops.Count; k++)
                            Assert.Greater(System.Math.Max(System.Math.Abs(a.X - stops[k].X), System.Math.Abs(a.Y - stops[k].Y)), 31.5f * scale, $"{houses} houses: {a.Depth}/{a.Lane} and {stops[k].Depth}/{stops[k].Lane} one over another");
                    }
                    Assert.Greater(stops[driven.To].X - stops[driven.From].X, (houses > 30 ? 150f : 175f), $"{houses} houses, into {depth}: its progress can be seen");
                }
                if (houses is not (13 or 17)) Assert.LessOrEqual(scale, before, $"{houses} houses"); // (just over one strip: two short ones have a little more room than a full one)
                if (houses is 5 or 8) Assert.Greater(scale, 1.6f, $"{houses} houses");
                if (houses == 30) Assert.AreEqual(1f, scale, 1e-3f);
                if (houses is not (13 or 17)) before = scale;
            }
        }

        [Test]
        public void OnlyWhatCanStillBeReachedIsOpen()
        {
            var map = new RunMap(7);
            const int depth = 3;
            var (stops, ways) = Lay(map, 0, depth, 0);
            Assert.IsTrue(stops.Where(s => s.Depth < depth).All(s => s.Look is StopLook.Behind or StopLook.From));
            Assert.IsTrue(stops.Where(s => s.Depth == depth && s.Lane != 0).All(s => s.Look == StopLook.Closed));
            foreach (var s in stops.Where(s => s.Depth == depth + 1))
                Assert.AreEqual(map.Next(depth, 0).Contains(s.Lane), s.Look == StopLook.Open, $"house {s.Depth}/{s.Lane}");
            Assert.IsTrue(ways.Where(w => w.Open).All(w => stops[w.From].Look is StopLook.Open or StopLook.To && stops[w.To].Look == StopLook.Open));
        }

        [Test]
        public void TheCarComesFromTheHouseItLeft()
        {
            var map = new RunMap(42);
            for (int d = 1; d < 20; d++)
            for (int l = 0; l < map.LanesAt(d - 1); l++)
                foreach (int to in map.Next(d - 1, l)) Assert.AreEqual(l, RouteBoard.FromLane(map, d, to, l), "the known one");
            for (int d = 0; d < 20; d++)
            for (int to = 0; to < map.LanesAt(d); to++)
                CollectionAssert.Contains(map.Next(d - 1, RouteBoard.FromLane(map, d, to, -1)), to, "not known: one that leads there");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheDriveNeverGoesBackAndEndsAtTheStop(bool server)
        {
            float last = 0f;
            foreach (var (stage, known) in new[] { (DriveStage.Waiting, false), (DriveStage.Building, true), (DriveStage.Light, false), (DriveStage.Pictures, true), (DriveStage.Peers, false) })
                for (int i = 0; i <= 20; i++)
                {
                    float at = DriveProgress.Reached(stage, known ? i / 20f : -1f, i * 3f, server);
                    Assert.GreaterOrEqual(at, last - 1e-5f, $"{stage} {i}");
                    last = at;
                }
            Assert.Less(last, 1f, "the way is not over before the car stops");
            Assert.AreEqual(last, DriveProgress.Arriving(last, 10.0, 10.0, 18.0), 1e-4f);
            Assert.AreEqual(1f, DriveProgress.Arriving(last, 10.0, 18.0, 18.0), 1e-4f);
            Assert.AreEqual(1f, DriveProgress.Arriving(last, 18.0, 18.0, 18.0), 1e-4f, "known only at the stop");
        }
    }
}
