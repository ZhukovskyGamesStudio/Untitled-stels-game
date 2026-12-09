using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The vault room: its treasure and loot lie on its cash shelves, on the stacks of money (not on the floor); its pressure
    /// plate waits in its middle, not a step past the round door; a blueprint lying in the world shows the «?» of the
    /// backpack's blueprint.
    /// </summary>
    public class VaultRoomTests
    {
        static bool OnACashShelf(LevelLayout l, Vector3 at)
        {
            foreach (var p in l.Props)
            {
                if (p.Kind != PropKind.CashShelf) continue;
                var rot = Quaternion.Euler(0f, p.RotationY, 0f);
                float scale = p.Scale > 0f ? p.Scale : 1f;
                foreach (var local in FurnishGeometry.CashShelfSpots)
                    if ((p.Position + rot * (local * scale) - at).sqrMagnitude < 0.0025f) return true;
            }
            return false;
        }

        [Test]
        public void TheVaultsTreasureAndLootLieOnItsShelves()
        {
            int vaults = 0, shelved = 0;
            foreach (var l in TestHouses.Sample.Where(h => h.Objective == ObjectiveKind.Vault))
            {
                vaults++;
                string at = $"seed {l.Seed} house {l.LevelIndex}";
                float floor = LevelLayout.FloorY(l.Plan.Rooms[l.VaultRoom].Floor);
                // the loot spots in the vault: on a shelf's stack of money (the gold's pyramid has none: things slid off it)
                foreach (var s in l.ItemSpots.Where(s => l.Plan.RoomAt(s + Vector3.up * 0.3f)?.Id == l.VaultRoom))
                    Assert.IsTrue(OnACashShelf(l, s), $"{at}: a loot spot in the vault at {s} is on no cash shelf's stack");
                if (l.VaultTreasureYaw.Count == 0) continue; // (no cash shelf at all: the ring on the floor stays)
                shelved++;
                Assert.AreEqual(l.VaultTreasure.Count, l.VaultTreasureYaw.Count, at);
                Assert.Greater(l.VaultTreasure.Count, 2, $"{at}: room for the treasure");
                foreach (var t in l.VaultTreasure)
                {
                    Assert.IsTrue(OnACashShelf(l, t), $"{at}: treasure at {t} is not on a shelf");
                    Assert.Greater(t.y - floor, 0.6f, $"{at}: treasure at {t} lies low, not on the shelves within reach");
                    Assert.IsFalse(l.ItemSpots.Any(s => (s - t).sqrMagnitude < 0.09f), $"{at}: treasure and loot on one stack");
                }
                Assert.AreEqual(l.VaultTreasure.Count, l.VaultTreasure.Distinct().Count(), $"{at}: one thing a place");
            }
            Assert.Greater(vaults, 0, "the sample has vaults");
            Assert.GreaterOrEqual(shelved, vaults - 1, "nearly every vault's treasure is on its shelves");
        }

        [Test]
        public void TheVaultsPlateWaitsInItsMiddle()
        {
            int plates = 0;
            foreach (var l in TestHouses.Sample.Where(h => h.Objective == ObjectiveKind.Vault && h.WardedRooms.Contains(h.VaultRoom)))
            {
                var room = l.Plan.Rooms[l.VaultRoom];
                var inVault = l.RobotSpawns.Where(s => s.Kind == RobotKind.PressurePlate && l.Plan.RoomAt(s.Position + Vector3.up * 0.3f)?.Id == l.VaultRoom).ToList();
                if (inVault.Count == 0) continue; // (no way in found for a plate)
                plates++;
                Assert.IsTrue(inVault.Any(s => Vector2.Distance(new Vector2(s.Position.x, s.Position.z), new Vector2(room.Center.x, room.Center.z)) < 0.05f),
                    $"seed {l.Seed} house {l.LevelIndex}: the vault's plate is not in its middle");
            }
            Assert.Greater(plates, 0, "the sample's vaults have plates");
        }

        [Test]
        public void ALyingBlueprintShowsTheQuestionMark()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Items/BlueprintModel.prefab");
            Assert.IsNotNull(model);
            var sheet = model.GetComponentInChildren<BlueprintSheet>(true);
            Assert.IsNotNull(sheet, "the blueprint's face");
            Assert.IsNotNull(sheet.Result, "a slot for what it makes");
            Assert.IsNotNull(sheet.ResultSticker, "its sticker");
            Assert.IsNotNull(sheet.Question, "the «?»");
            Assert.AreEqual("question", sheet.Question.name, "the backpack's «?»");
            Assert.IsTrue(sheet.Result.transform.IsChildOf(sheet.Face) && sheet.ResultSticker.transform.IsChildOf(sheet.Face));
            Assert.Greater(sheet.Result.transform.GetSiblingIndex(), sheet.ResultSticker.transform.GetSiblingIndex(), "the «?» over its sticker");
        }
    }
}
