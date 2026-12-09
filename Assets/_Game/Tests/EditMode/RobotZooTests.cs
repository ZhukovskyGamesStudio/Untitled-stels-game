using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The robot zoo of the cheat panel: a pen for every kind of robot and device, walled, with a doorway onto a walk;
    /// only the pens' own floors are part of the navmesh, so no robot leaves its pen.
    /// </summary>
    public class RobotZooTests
    {
        [Test]
        public void EveryKindHasAPenOfItsOwnAndThePensDoNotTouch()
        {
            var kinds = RobotZoo.Kinds();
            Assert.AreEqual(RobotRoster.Kinds.Length, kinds.Count, "every robot and device");
            Assert.AreEqual(kinds.Count, kinds.Distinct().Count());
            CollectionAssert.Contains(kinds, RobotKind.Polluter);
            CollectionAssert.Contains(kinds, RobotKind.Camera);
            int count = kinds.Count;
            var origin = RobotZoo.Origin(3, count);
            var area = RobotZoo.Area(origin, count);
            var pens = Enumerable.Range(0, count).Select(i => RobotZoo.PenOf(origin, i, count)).ToList();
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(RobotZoo.Pen, pens[i].width, 1e-4f);
                Assert.IsTrue(area.Contains(pens[i].min) && area.Contains(pens[i].max - Vector2.one * 0.01f), "on the platform");
                Assert.AreEqual(i, RobotZoo.PenAt(pens, new Vector3(pens[i].center.x, origin.y, pens[i].center.y)));
                for (int j = i + 1; j < count; j++)
                {
                    // a walk between any two: wider than a robot
                    float gapX = Mathf.Max(pens[i].xMin - pens[j].xMax, pens[j].xMin - pens[i].xMax);
                    float gapZ = Mathf.Max(pens[i].yMin - pens[j].yMax, pens[j].yMin - pens[i].yMax);
                    Assert.GreaterOrEqual(Mathf.Max(gapX, gapZ), RobotZoo.Walk - 1e-3f, $"pens {i} and {j}");
                }
            }
            Assert.Less(area.xMax, -CityPlan.Yard, "on the far side of the house, past its yard");
            Assert.AreEqual(origin.y, LevelLayout.FloorY(LevelLayout.FloorOf(origin.y)), 1e-3f, "on the level of a storey (the floor a spider and a vacuum reckon by)");
            Assert.Greater(origin.y, LevelLayout.FloorY(3) + 10f);
        }

        [Test]
        public void APenIsWalledAllRoundButForItsDoorway()
        {
            var pen = new Rect(10f, 20f, RobotZoo.Pen, RobotZoo.Pen);
            const float t = 0.3f, h = 2.75f;
            var walls = RobotZoo.Walls(pen, h, t);
            bool Solid(Vector2 p) => walls.Any(w => Mathf.Abs(p.x - w.centre.x) <= w.size.x / 2f + 1e-4f && Mathf.Abs(p.y - w.centre.z) <= w.size.z / 2f + 1e-4f);
            int open = 0;
            // round the pen along the middle of its walls
            for (float s = 0f; s <= pen.width; s += 0.05f)
            {
                Assert.IsTrue(Solid(new Vector2(pen.xMin + s, pen.yMax + t / 2f)), "the back");
                Assert.IsTrue(Solid(new Vector2(pen.xMin - t / 2f, pen.yMin + s)), "a side");
                Assert.IsTrue(Solid(new Vector2(pen.xMax + t / 2f, pen.yMin + s)), "the other side");
                if (!Solid(new Vector2(pen.xMin + s, pen.yMin - t / 2f))) open++;
            }
            Assert.AreEqual(RobotZoo.Door, open * 0.05f, 0.11f, "one doorway in the front");
            Assert.IsFalse(Solid(new Vector2(pen.center.x, pen.yMin - t / 2f)), "in its middle");
            foreach (var w in walls)
            {
                Assert.AreEqual(h, w.size.y, 1e-4f);
                Assert.IsFalse(pen.Contains(new Vector2(w.centre.x, w.centre.z)), "walls stand outside the inside of the pen");
            }
        }

        [Test]
        public void EachRobotStandsInItsPenAndWalksItsRoundsThere()
        {
            var pen = new Rect(-30f, 5f, RobotZoo.Pen, RobotZoo.Pen);
            foreach (var kind in RobotZoo.Kinds())
            {
                var pose = RobotZoo.Spot(kind, pen);
                Assert.IsTrue(pen.Contains(new Vector2(pose.position.x, pose.position.z)), $"{kind} in its pen");
            }
            Assert.Greater(RobotZoo.Spot(RobotKind.Camera, pen).position.y, 2f, "a camera hangs on the wall");
            Assert.Greater(RobotZoo.Spot(RobotKind.MotionSensor, pen).position.y, 2f);
            Assert.AreEqual(0f, RobotZoo.Spot(RobotKind.Guard, pen).position.y);
            var rng = new System.Random(3);
            for (int i = 0; i < 200; i++)
            {
                var stop = RobotZoo.PatrolSpot(pen, 61.5f, rng);
                Assert.GreaterOrEqual(Mathf.Min(stop.x - pen.xMin, pen.xMax - stop.x, stop.z - pen.yMin, pen.yMax - stop.z), 1.2f - 1e-3f, "in the pen, off the walls");
                Assert.AreEqual(61.5f, stop.y);
            }
            // players arrive on the walk, in no pen
            int count = RobotZoo.Kinds().Count;
            var origin = RobotZoo.Origin(2, count);
            var pens = Enumerable.Range(0, count).Select(k => RobotZoo.PenOf(origin, k, count)).ToList();
            for (int player = 0; player < 8; player++)
                Assert.AreEqual(-1, RobotZoo.PenAt(pens, RobotZoo.Arrival(origin, player, count)), "on the walk");
        }

        [Test]
        public void BuiltByAHouseOnlyThePensFloorsAreForTheNavmesh()
        {
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            Assert.IsNotNull(art.ZooLamp, "the lamp prefab");
            var layout = LevelGenerator.Generate(7, 0);
            try
            {
                ActiveLevel.Load(layout, art);
                CheatPlatforms.AddZoo(art, layout, ActiveLevel.Root);
                int count = RobotZoo.Kinds().Count;
                Assert.AreEqual(count, layout.Pens.Count);
                var root = ActiveLevel.Root.transform;
                var pieces = Enumerable.Range(0, root.childCount).Select(i => root.GetChild(i)).ToList();
                Assert.AreEqual(count, pieces.Count(p => p.name == "ZooPen"));
                Assert.AreEqual(count * 5, pieces.Count(p => p.name == "ZooWall"));
                foreach (var p in pieces.Where(p => p.name == "ZooPen")) Assert.AreNotEqual(LevelMetrics.CeilingLayer, p.gameObject.layer, "the floor of a pen is walked by its robot");
                foreach (var p in pieces.Where(p => p.name == "ZooWalk")) Assert.AreEqual(LevelMetrics.CeilingLayer, p.gameObject.layer, "the walks are not in the navmesh");
                var mid = layout.Pens[0].center;
                var inPen = new Vector3(mid.x, layout.PensY + 1f, mid.y);
                Assert.IsTrue(layout.IsInside(inPen), "no gas up there");
                Assert.AreEqual(layout.Pens[0], layout.RoomRectAt(inPen), "the pen is the room of its robot");
                CheatPlatforms.AddZoo(art, layout, ActiveLevel.Root);
                Assert.AreEqual(count, layout.Pens.Count, "twice is once");
            }
            finally { ActiveLevel.Clear(); }
        }
    }
}
