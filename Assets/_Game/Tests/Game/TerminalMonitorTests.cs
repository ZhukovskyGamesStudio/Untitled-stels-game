using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The terminals' monitors (MonitorRules): how many light for what the terminal does, where, which floors, how far the eyes stand.</summary>
    public class TerminalMonitorTests
    {
        [Test]
        public void AMapTerminalLightsAMonitorAFloorUpToThree()
        {
            Assert.AreEqual(1, MonitorRules.Count(TerminalKind.Map, 1, 0), "one floor: one monitor");
            Assert.AreEqual(2, MonitorRules.Count(TerminalKind.Map, 2, 5));
            Assert.AreEqual(3, MonitorRules.Count(TerminalKind.Map, 3, 0));
            Assert.AreEqual(3, MonitorRules.Count(TerminalKind.Map, 7, 0), "never more than three");
            Assert.AreEqual(1, MonitorRules.Count(TerminalKind.Map, 0, 0), "a house has at least its ground floor");
        }

        [Test]
        public void ACameraTerminalLightsAMonitorACameraUpToSix()
        {
            for (int cameras = 1; cameras <= 6; cameras++) Assert.AreEqual(cameras, MonitorRules.Count(TerminalKind.Cameras, 2, cameras));
            Assert.AreEqual(MonitorRules.MaxMonitors, MonitorRules.Count(TerminalKind.Cameras, 2, 11), "the nearest six");
            Assert.AreEqual(1, MonitorRules.Count(TerminalKind.Cameras, 2, 0), "not dark before its cameras come");
            Assert.AreEqual(1, MonitorRules.Count(TerminalKind.Hacking, 3, 9), "the hacking terminal: one monitor");
            Assert.AreEqual(0, MonitorRules.Count(TerminalKind.Doors, 3, 9), "the door's kiosk has none");
        }

        [Test]
        public void TheMonitorsFillTheDeskFirstSymmetrically()
        {
            CollectionAssert.AreEqual(new[] { 1 }, MonitorRules.Slots(1), "one: in the middle");
            CollectionAssert.AreEqual(new[] { 0, 2 }, MonitorRules.Slots(2), "two: apart");
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, MonitorRules.Slots(3));
            for (int n = 1; n <= MonitorRules.MaxMonitors; n++)
            {
                var slots = MonitorRules.Slots(n);
                Assert.AreEqual(n, slots.Count);
                Assert.AreEqual(n, slots.Distinct().Count(), "a place once");
                Assert.IsTrue(slots.All(s => s >= 0 && s < MonitorRules.MaxMonitors));
                Assert.AreEqual(Mathf.Min(n, MonitorRules.Row), slots.Count(s => !MonitorRules.Upper(s)), $"{n}: the desk's row first");
                // left and right of the middle the same: the group stands centred on the desk
                foreach (var row in new[] { slots.Where(s => !MonitorRules.Upper(s)), slots.Where(MonitorRules.Upper) })
                {
                    var x = row.Select(s => s % MonitorRules.Row - 1).ToList();
                    if (x.Count > 0) Assert.AreEqual(0, x.Sum(), $"{n}: centred");
                }
            }
        }

        [Test]
        public void TheMapShowsTheFloorsAroundTheTerminalLowestOnTheLeft()
        {
            var floors = new List<int>();
            MonitorRules.MapFloors(1, 0, floors);
            CollectionAssert.AreEqual(new[] { 0 }, floors);
            MonitorRules.MapFloors(3, 2, floors);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, floors, "every floor of a three-storey house, wherever the terminal is");
            MonitorRules.MapFloors(5, 2, floors);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, floors, "its own floor in the middle");
            MonitorRules.MapFloors(5, 0, floors);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, floors, "at the bottom: up from it");
            MonitorRules.MapFloors(5, 4, floors);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, floors, "at the top: down from it");
            for (int total = 1; total <= 6; total++)
                for (int at = 0; at < total; at++)
                {
                    MonitorRules.MapFloors(total, at, floors);
                    Assert.AreEqual(MonitorRules.Count(TerminalKind.Map, total, 0), floors.Count, "a floor per monitor");
                    CollectionAssert.Contains(floors, at, "the terminal's own floor is always shown");
                    CollectionAssert.IsOrdered(floors);
                }
        }

        [Test]
        public void TheEyesStandFarEnoughToSeeEveryMonitor()
        {
            // three monitors on a desk (1.5 m wide, 0.35 m high) seen with a 60° camera at 16:9
            float d = MonitorRules.FitDistance(0.75f, 0.175f, 60f, 16f / 9f);
            float tanV = Mathf.Tan(30f * Mathf.Deg2Rad), tanH = tanV * 16f / 9f;
            Assert.GreaterOrEqual(d * tanH, 0.75f, "the width fits");
            Assert.GreaterOrEqual(d * tanV, 0.175f, "the height fits");
            Assert.Less(d, 1.2f, "and no further than a seat at the desk");
            Assert.Greater(MonitorRules.FitDistance(0.75f, 0.4f, 60f, 1f), d, "a narrower window stands back further");
            Assert.Greater(MonitorRules.FitDistance(0.25f, 0.6f, 60f, 16f / 9f), MonitorRules.FitDistance(0.25f, 0.3f, 60f, 16f / 9f), "two rows: further than one");
        }

        [Test]
        public void TheKioskShowsItsFloorsSideBySideOnItsOneScreen()
        {
            Assert.AreEqual((1, 1), MonitorRules.Grid(1));
            Assert.AreEqual((2, 1), MonitorRules.Grid(2));
            Assert.AreEqual((2, 2), MonitorRules.Grid(3));
            for (int n = 1; n <= 3; n++)
            {
                float area = 0f;
                for (int i = 0; i < n; i++)
                {
                    var tile = MonitorRules.Tile(i, n);
                    Assert.IsTrue(tile.xMin >= -1e-5f && tile.yMin >= -1e-5f && tile.xMax <= 1.00001f && tile.yMax <= 1.00001f, "inside the screen");
                    for (int j = 0; j < i; j++) Assert.IsFalse(tile.Overlaps(ShrunkTile(j, n)), "tiles do not overlap");
                    area += tile.width * tile.height;
                }
                Assert.LessOrEqual(area, 1.0001f);
            }
            Assert.Greater(MonitorRules.Tile(0, 2).center.x, -1f);
            Assert.Less(MonitorRules.Tile(0, 2).center.x, MonitorRules.Tile(1, 2).center.x, "the lower floor on the left");
        }

        [Test]
        public void EveryMonitorIsWholeNothingOfAnotherHangsBeforeIt()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/Terminal.prefab");
            var terminal = prefab.GetComponent<SecurityTerminal>();
            for (int slot = 0; slot < MonitorRules.Row; slot++)
            {
                var screen = terminal.MonitorScreens[slot];
                Assert.IsNotNull(screen, $"monitor {slot}");
                var at = screen.bounds.center;
                foreach (var r in terminal.Monitors[slot].GetComponentsInChildren<MeshRenderer>(true))
                {
                    // a monitor is 0.54 m wide: its case, stand and screen keep within it (the middle one's edge strips went
                    // with the side monitors once, cut triangle by triangle at x = ±0.25, and hung before the screens)
                    var b = r.bounds;
                    Assert.Less(new Vector2(b.center.x - at.x, b.center.z - at.z).magnitude, 0.12f, $"monitor {slot}: {r.name} is not about its screen");
                    Assert.Less(Mathf.Max(b.size.x, b.size.z), 0.6f, $"monitor {slot}: {r.name} {b.size} holds pieces of another");
                }
            }
        }

        static Rect ShrunkTile(int i, int n)
        {
            var r = MonitorRules.Tile(i, n);
            return new Rect(r.x + 1e-4f, r.y + 1e-4f, r.width - 2e-4f, r.height - 2e-4f);
        }
    }
}
