using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The floor one stands on before a charging room's power dial or a kiosk's screen: the hands are short of it from anywhere else.</summary>
    public class StandRoomTests
    {
        static IEnumerable<LevelLayout> Houses =>
            TestHouses.Corpus(27).Concat(TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4)).Where(l => l.KioskTerminals.Count > 0);

        [Test]
        public void NothingStandsBeforeAStand()
        {
            int stands = 0, blocked = 0;
            foreach (var l in Houses)
                foreach (int stand in l.KioskTerminals)
                {
                    stands++;
                    var before = StandRoom.StandingBefore(l, stand);
                    if (before.Count == 0 && StandRoom.InTheWay(l, stand) < 0) continue;
                    blocked++;
                    TestContext.WriteLine($"seed {l.Seed} house {l.LevelIndex} {l.Kind}: {string.Join(", ", before.Select(i => l.Props[i].Kind))} before stand {stand}");
                }
            Assert.Greater(stands, 40);
            Assert.AreEqual(0, blocked, $"{blocked} of {stands}");
        }

        /// <summary>The desk's chair goes beside the stand, on whichever side has room, its back to the wall — whatever way the stand looks.</summary>
        [Test]
        public void ItsChairIsPutBesideIt()
        {
            int moved = 0;
            foreach (var shared in Houses.Take(8))
            {
                var l = LevelGenerator.Generate(shared.Seed, shared.LevelIndex);
                foreach (int stand in l.OverloadRooms.Keys)
                {
                    var at = l.Props[stand];
                    var turn = Quaternion.Euler(0f, at.RotationY, 0f);
                    l.Props.Add(new PropPlacement { Kind = PropKind.Chair, Position = at.Position + turn * new Vector3(0.1f, 0f, 0.85f), RotationY = at.RotationY + 170f });
                    int chair = l.Props.Count - 1;
                    Assert.Contains(chair, StandRoom.StandingBefore(l, stand), "it is in the way");
                    StandRoom.SetAside(l, stand);
                    var off = Quaternion.Inverse(turn) * (l.Props[chair].Position - at.Position);
                    if (off.z > 0.5f) continue; // (no room on either side: the one it had is there already, or a neighbour)
                    moved++;
                    Assert.IsFalse(StandRoom.StandingBefore(l, stand).Contains(chair));
                    Assert.AreEqual(StandRoom.Beside, Mathf.Abs(off.x), 1e-3f);
                    Assert.AreEqual(at.RotationY, l.Props[chair].RotationY, 1e-3f);
                }
            }
            Assert.Greater(moved, 3);
        }

        /// <summary>A low table that reaches onto the floor before a stand (an armchair's, whose place the stand took) is pushed off it, no further than it must be, and what lies on it goes with it.</summary>
        [Test]
        public void ALowTableIsPushedOffItsFloorWithWhatLiesOnIt()
        {
            int moved = 0;
            foreach (var shared in Houses.Take(12))
            {
                var l = LevelGenerator.Generate(shared.Seed, shared.LevelIndex);
                foreach (int stand in l.KioskTerminals)
                {
                    var at = l.Props[stand];
                    var turn = Quaternion.Euler(0f, at.RotationY, 0f);
                    l.Props.Add(new PropPlacement { Kind = PropKind.CoffeeTable, Position = at.Position + turn * new Vector3(0.55f, 0f, 1f), RotationY = at.RotationY });
                    int table = l.Props.Count - 1;
                    var was = l.Props[table].Position;
                    var onIt = new Vector3(was.x, was.y + 0.42f, was.z);
                    l.ItemSpots.Add(onIt);
                    Assert.Contains(table, StandRoom.StandingBefore(l, stand), "it is in the way");
                    StandRoom.SetAside(l, stand);
                    var by = l.Props[table].Position - was;
                    Assert.Less((l.ItemSpots[l.ItemSpots.Count - 1] - onIt - by).magnitude, 1e-4f, "the loot on it");
                    if (by.sqrMagnitude > 0f)
                    {
                        moved++;
                        Assert.IsFalse(StandRoom.StandingBefore(l, stand).Contains(table));
                        Assert.LessOrEqual(by.magnitude, StandRoom.Push);
                        StandsFree(l, table);
                        // no further than it must be: five centimetres less and it is in the way
                        var p = l.Props[table];
                        l.Props[table] = new PropPlacement { Kind = p.Kind, Position = p.Position - by.normalized * 0.05f, RotationY = p.RotationY };
                        Assert.Contains(table, StandRoom.StandingBefore(l, stand), "pushed no further than it must be");
                    }
                    l.Props.RemoveAt(table);
                    l.ItemSpots.RemoveAt(l.ItemSpots.Count - 1);
                }
            }
            Assert.Greater(moved, 3);
        }

        /// <summary>A piece stands on its room's floor, in no other piece and in no doorway.</summary>
        static void StandsFree(LevelLayout l, int piece)
        {
            var p = l.Props[piece];
            var foot = PropFootprints.FootAt(p.Kind, p.Position, p.RotationY);
            var inner = Rect.MinMaxRect(foot.xMin + 0.07f, foot.yMin + 0.07f, foot.xMax - 0.07f, foot.yMax - 0.07f);
            string where = $"seed {l.Seed} house {l.LevelIndex}: {p.Kind} at {p.Position}";
            var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
            Assert.IsNotNull(room, where);
            Assert.IsTrue(PropOpening.OnRoomFloor(l.Plan, LevelLayout.FloorOf(p.Position.y + 0.1f), room.Id, inner, 0f), $"{where} is in a wall");
            for (int i = 0; i < l.Props.Count; i++)
            {
                var q = l.Props[i];
                if (i == piece || Mathf.Abs(q.Position.y - p.Position.y) > 0.5f || !PropFootprints.InTheWay(q.Kind)) continue;
                Assert.IsFalse(PropFootprints.FootAt(q.Kind, q.Position, q.RotationY).Overlaps(inner), $"{where} is in a {q.Kind}");
            }
            foreach (var d in l.Doorways)
            {
                if (d.High || Mathf.Abs(d.Position.y - p.Position.y) > 0.5f) continue;
                var off = Quaternion.Inverse(d.Rotation) * (p.Position - d.Position);
                Assert.IsFalse(Mathf.Abs(off.x) < d.Width / 2f && Mathf.Abs(off.z) < 0.7f, $"{where} is in a doorway");
            }
        }

        /// <summary>What lay on the desk a stand took the place of does not hang in the air beside it.</summary>
        [Test]
        public void NoLootHangsWhereTheDeskWas()
        {
            foreach (var l in Houses)
                foreach (int stand in l.StorageTerminal >= 0 ? l.KioskTerminals.Append(l.StorageTerminal) : l.KioskTerminals)
                {
                    var at = l.Props[stand];
                    var top = PropFootprints.RectAt(Rect.MinMaxRect(-0.6f, -0.3f, 0.6f, 0.3f), at.Position, at.RotationY);
                    foreach (var spot in l.ItemSpots)
                        Assert.IsFalse(spot.y > at.Position.y + 0.5f && spot.y < at.Position.y + 1.5f && top.Contains(new Vector2(spot.x, spot.z)), $"seed {l.Seed} house {l.LevelIndex}: loot at {spot}");
                }
        }
    }
}
