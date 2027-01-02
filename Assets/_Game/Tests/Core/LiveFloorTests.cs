using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The floor of sensors: its beat, what it feels, and the rooms it is laid in.</summary>
    public class LiveFloorTests
    {
        static readonly LiveFloorSettings s_Beat = new();
        static readonly WardSettings s_Wards = new();

        static IEnumerable<LevelLayout> Houses => TestHouses.Corpus(TestHouses.CorpusSize);

        [Test]
        public void ItRestsWarnsAndSensesInTurn()
        {
            Assert.AreEqual(LiveFloorPhase.Off, LiveFloorRules.At(0, s_Beat).phase);
            Assert.AreEqual(LiveFloorPhase.Warning, LiveFloorRules.At(s_Beat.Off - 0.1, s_Beat).phase);
            Assert.AreEqual(LiveFloorPhase.On, LiveFloorRules.At(s_Beat.Off + 0.1, s_Beat).phase);
            Assert.AreEqual(LiveFloorPhase.Off, LiveFloorRules.At(s_Beat.Period + 0.1, s_Beat).phase, "round again");
            Assert.AreEqual(LiveFloorRules.At(1.0, s_Beat).phase, LiveFloorRules.At(1.0 + 500 * (double)s_Beat.Period, s_Beat).phase, "the same beat hours on");
        }

        [Test]
        public void ItFeelsOnlyWhileOnAndForgivesTheFirstMoment()
        {
            Assert.IsFalse(LiveFloorRules.Feels(s_Beat.Off - 0.01, s_Beat), "the warning is still free");
            Assert.IsFalse(LiveFloorRules.Feels(s_Beat.Off + s_Beat.Grace * 0.5, s_Beat), "a step up begun in time counts");
            Assert.IsTrue(LiveFloorRules.Feels(s_Beat.Off + s_Beat.Grace + 0.05, s_Beat));
            Assert.IsTrue(LiveFloorRules.Feels(s_Beat.Period - 0.01, s_Beat), "to its last moment");
        }

        [Test]
        public void OnlyFeetOnTheFloorAreFelt()
        {
            Assert.IsTrue(LiveFloorRules.Stands(3.02f, 3f, s_Beat));
            Assert.IsFalse(LiveFloorRules.Stands(3f + Footholds.Lowest, 3f, s_Beat), "on the lowest thing one can climb onto");
            Assert.IsFalse(LiveFloorRules.Stands(6f, 3f, s_Beat), "a floor above");
            Assert.IsFalse(LiveFloorRules.Stands(0f, 3f, s_Beat), "a floor below");
        }

        [Test]
        public void ItGlowsWhileItFeels()
        {
            for (double t = 0; t < s_Beat.Period; t += 0.02)
                if (LiveFloorRules.Feels(t, s_Beat)) Assert.AreEqual(1f, LiveFloorRules.Glow(t, s_Beat), $"at {t:0.00} s it feels and does not shine");
            Assert.Less(LiveFloorRules.Glow(s_Beat.Off * 0.5, s_Beat), 0.01f, "at rest it is dark");
        }

        /// <summary>The dash the rooms are chosen by is walked in one rest with a second to look round and climb.</summary>
        [Test]
        public void ARestIsEnoughForTheLongestDash()
        {
            float walk = new MovementSettings().WalkSpeed;
            Assert.LessOrEqual(s_Wards.LiveFloorDash, walk * (s_Beat.Off - 1f) + 0.001f + walk * s_Beat.Grace);
        }

        [Test]
        public void DashesLeadFromTheDoorOverTheFurniture()
        {
            var islands = new List<Rect> { new(4f, 0f, 1f, 1f), new(8f, 0f, 1f, 1f), new(20f, 0f, 1f, 1f) };
            var reached = LiveFloorPlan.Reached(islands, new List<Vector2> { Vector2.zero }, 5f);
            Assert.AreEqual(2, reached.Count, "the third is too far from the second");
        }

        [Test]
        public void EveryLiveFloorCanBeCrossedAndPassedBy()
        {
            int floors = 0, houses = 0;
            foreach (var l in Houses)
            {
                houses++;
                Assert.LessOrEqual(l.LiveFloors.Count, 1, $"seed {l.Seed}: one a house");
                Assert.AreEqual(l.LiveFloors.Count, l.RobotSpawns.Count(r => r.Kind == RobotKind.LiveFloor));
                foreach (int id in l.LiveFloors)
                {
                    floors++;
                    var room = l.Plan.Rooms[id];
                    string at = $"seed {l.Seed} house {l.LevelIndex}: {room.Type}";
                    Assert.IsTrue(LiveFloorPlan.Crossable(l, room, s_Wards.LiveFloorDash), at + " cannot be crossed over its furniture");
                    Assert.IsTrue(LiveFloorPlan.Avoidable(l, room), at + " has to be walked through");
                    Assert.Contains(id, l.WardedRooms, at);
                    var box = l.RobotSpawns.First(r => r.Kind == RobotKind.LiveFloor);
                    Assert.AreEqual(id, l.Plan.RoomAt(box.Position + box.Rotation * Vector3.forward * 0.3f)?.Id, at + ": its box hangs elsewhere");
                    Assert.IsFalse(l.RobotSpawns.Any(r => r.Kind is RobotKind.MotionSensor or RobotKind.Lidar && l.Plan.SpaceAt(room.Floor, new Vector2(r.Position.x, r.Position.z)) == id && r.Floor == room.Floor),
                        at + ": another device in the room of the live floor");
                }
            }
            Assert.Greater(floors, houses / 2, $"{floors} of {houses} houses have one");
        }

        [Test]
        public void AFloorNobodyCanCrossAnyMoreIsLetGo()
        {
            var shared = Houses.First(h => h.LiveFloors.Count > 0);
            var l = LevelGenerator.Generate(shared.Seed, shared.LevelIndex); // (its own: the test changes it)
            LiveFloorPlan.LetGo(l, s_Wards.LiveFloorDash);
            Assert.AreEqual(1, l.LiveFloors.Count, "it can be crossed: it stays");
            var room = l.Plan.Rooms[l.LiveFloors[0]];
            l.Props.RemoveAll(p => l.Plan.RoomAt(p.Position + Vector3.up * 0.3f) == room);
            LiveFloorPlan.LetGo(l, 0.05f);
            Assert.IsEmpty(l.LiveFloors, "nothing left to jump from");
            Assert.IsFalse(l.RobotSpawns.Any(s => s.Kind == RobotKind.LiveFloor), "its box too");
            Assert.IsTrue(MotionSensorSpot.HasOne(l, room) || !l.WardedRooms.Contains(room.Id) || l.LaserSpots.Any(s => l.Doorways[s.Doorway].RoomA == room.Id || l.Doorways[s.Doorway].RoomB == room.Id), "the room is still watched");
        }

        [Test]
        public void TheSheetCoversTheRoomAndKnowsItsEdges()
        {
            var l = Houses.First(h => h.LiveFloors.Count > 0);
            var room = l.Plan.Rooms[l.LiveFloors[0]];
            var mesh = LiveFloorMesh.Of(l, room);
            Assert.AreEqual(mesh.Places.Count, mesh.Edge.Count);
            float area = 0f;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                if (mesh.Edge[mesh.Triangles[i]].y > 0f) continue;
                Vector3 a = mesh.Places[mesh.Triangles[i]], b = mesh.Places[mesh.Triangles[i + 1]], c = mesh.Places[mesh.Triangles[i + 2]];
                var up = Vector3.Cross(b - a, c - a);
                Assert.Greater(up.y, 0f, "it looks up");
                area += up.y / 2f;
            }
            Assert.That(area, Is.InRange(room.Area * 0.85f, room.Area * 1.3f), "as much floor as the room has");
            foreach (var r in LiveFloorPlan.Islands(l, room)) Assert.Less(mesh.ToEdge(r.center), 0.01f, "the strip runs round what can be climbed onto");
        }

        [Test, Explicit("writes a report: Logs/live_floors.txt"), Category("Report")]
        public void WriteWhereTheyLie()
        {
            var text = new StringBuilder();
            foreach (var l in Houses)
            {
                var ranked = Wards.Ranked(l);
                int big = ranked.Count(r => LiveFloorPlan.Crossable(l, r, s_Wards.LiveFloorDash)), free = ranked.Count(r => LiveFloorPlan.Avoidable(l, r));
                var room = l.LiveFloors.Count > 0 ? l.Plan.Rooms[l.LiveFloors[0]] : null;
                text.AppendLine($"seed {l.Seed} house {l.LevelIndex} {l.Kind}: rooms {ranked.Count}, crossable {big}, avoidable {free}, boxes {ranked.Count(r => LiveFloorPlan.Box(l, r, s_Wards.LiveFloorDash) != null)} -> "
                    + (room == null ? "none" : $"{room.Type} {room.Area:0} m2 floor {room.Floor}, islands {LiveFloorPlan.Islands(l, room).Count}, doors {LiveFloorPlan.Doors(l, room).Count}")
                    + $"; motion {l.RobotSpawns.Count(r => r.Kind == RobotKind.MotionSensor)}, lidars {l.RobotSpawns.Count(r => r.Kind == RobotKind.Lidar)}, lasers {l.LaserSpots.Count}, cameras {l.CameraSpots.Count}");
            }
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "live_floors.txt"), text.ToString());
        }
    }
}
