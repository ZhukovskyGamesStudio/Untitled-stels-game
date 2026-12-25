using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The nurse's ward of the cheat panel: one walled room with a bed and a doorway onto a walk; only the room's own
    /// floor is part of the navmesh, so the nurse keeps to it and the walk is safe from her.
    /// </summary>
    public class NurseWardTests
    {
        [Test]
        public void TheRoomTheWalkAndTheBedFitOnThePlatformClearOfTheZoo()
        {
            for (int floors = 1; floors <= 6; floors++)
            {
                var origin = NurseWard.Origin(floors);
                var area = NurseWard.Area(origin);
                var room = NurseWard.Room(origin);
                Assert.Greater(room.xMin, area.xMin + 1f);
                Assert.Less(room.xMax, area.xMax - 1f);
                Assert.Less(room.yMax, area.yMax - 1f, "an edge behind the room too");
                Assert.AreEqual(NurseWard.Walk, room.yMin - area.yMin, 1e-4f, "the walk lies before the room's doorway");

                // the bed (0.96 x 2.1 m, its long side along z) stands whole in the room, off the doorway's way in
                var bed = NurseWard.Bed(room, origin.y);
                var foot = new Rect(bed.x - 0.48f, bed.z - 1.05f, 0.96f, 2.1f);
                Assert.Greater(foot.xMin, room.xMin);
                Assert.Less(foot.xMax, room.xMax);
                Assert.Greater(foot.yMin, room.yMin);
                Assert.Less(foot.yMax, room.yMax);
                Assert.Greater(foot.xMin, room.center.x + RobotZoo.Door / 2f + 0.5f, "not before the doorway");

                var nurse = NurseWard.Nurse(room, origin.y).position;
                Assert.IsTrue(room.Contains(new Vector2(nurse.x, nurse.z)), "the nurse starts in the room");
                Assert.IsFalse(foot.Contains(new Vector2(nurse.x, nurse.z)), "not on the bed");
                Assert.AreEqual(origin.y, nurse.y, 1e-4f);

                for (int player = 0; player < 8; player++)
                {
                    var at = NurseWard.Arrival(origin, player);
                    var flat = new Vector2(at.x, at.z);
                    Assert.IsTrue(area.Contains(flat), "on the platform");
                    Assert.IsFalse(room.Contains(flat), "on the walk, not in her room");
                    Assert.Less(at.z, room.yMin - 1f);
                    Assert.Less(at.x, room.center.x - RobotZoo.Door / 2f - 0.5f, "beside the doorway: the wall between them and the nurse");
                }

                int pens = RobotZoo.Kinds().Count;
                Assert.IsFalse(area.Overlaps(RobotZoo.Area(RobotZoo.Origin(floors, pens), pens)), "clear of the robot zoo");
                Assert.AreEqual(RobotZoo.Origin(floors, pens).y, origin.y, 1e-4f, "on a storey's own level, as the zoo is");
            }
        }

        [Test]
        public void BuiltByAHouseTheNurseHasARoomABedAndNoWayOut()
        {
            var art = TestAssets.LevelArt;
            var layout = LevelGenerator.Generate(7, 0);
            try
            {
                ActiveLevel.Load(layout, art);
                int props = layout.Props.Count;
                foreach (var _ in art.LoadSteps(NurseWard.Furniture, new (PropKind, byte)[0], false)) { }
                CheatPlatforms.AddWard(art, layout, ActiveLevel.Root);
                var root = ActiveLevel.Root.transform;
                var pieces = Enumerable.Range(0, root.childCount).Select(i => root.GetChild(i)).ToList();
                Assert.AreEqual(1, pieces.Count(p => p.name == "WardRoom"));
                Assert.AreEqual(5, pieces.Count(p => p.name == "WardWall"), "four walls, the front one in two pieces round the doorway");
                foreach (var p in pieces.Where(p => p.name == "WardRoom")) Assert.AreNotEqual(LevelMetrics.CeilingLayer, p.gameObject.layer, "the room's floor is walked by the nurse");
                foreach (var p in pieces.Where(p => p.name == "WardWalk")) Assert.AreEqual(LevelMetrics.CeilingLayer, p.gameObject.layer, "the walk is not in the navmesh");

                // the bed is no prop of the layout (the props' numbers are the peers' shared keys), yet the nurse finds it
                // as she finds a bed of the house, and it is the nearest
                Assert.AreEqual(props, layout.Props.Count);
                var nurse = NurseWard.Nurse(layout.Ward, layout.WardY).position;
                var bedAt = NurseWard.Bed(layout.Ward, layout.WardY);
                var bed = HaulRules.NearestBed(layout, nurse);
                Assert.IsTrue(bed.HasValue);
                Assert.Less(Vector3.Distance(bed.Value, bedAt + Vector3.up * HaulRules.BedHeight), 1e-3f, "her patient goes to the ward's bed");
                Assert.IsNotNull(pieces.FirstOrDefault(p => p.name == "WardBed" && Vector3.Distance(p.position, bedAt) < 0.01f), "the bed's model stands there");

                var inRoom = new Vector3(layout.Ward.center.x, layout.WardY + 1f, layout.Ward.center.y);
                Assert.IsTrue(layout.CheatRoomAt(inRoom, out var own, out float y), "the ward is the room of its nurse");
                Assert.AreEqual(layout.Ward, own);
                Assert.AreEqual(layout.WardY, y);
                Assert.AreEqual(layout.Ward, layout.RoomRectAt(inRoom));
                var onWalk = NurseWard.Arrival(NurseWard.Origin(layout.Floors), 0) + Vector3.up;
                Assert.IsFalse(layout.CheatRoomAt(onWalk, out _, out _), "the walk is nobody's room");
                Assert.IsTrue(layout.IsInside(onWalk), "no gas up there");

                CheatPlatforms.AddWard(art, layout, ActiveLevel.Root);
                Assert.AreEqual(1, Enumerable.Range(0, root.childCount).Count(i => root.GetChild(i).name == "WardRoom"), "twice is once");
            }
            finally { ActiveLevel.Clear(); }
        }
    }
}
