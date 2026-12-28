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
                    StandRoom.SetSeatsAside(l, stand);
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
