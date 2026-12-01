using NUnit.Framework;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Ghost mode of the cheat panel: flying where the view looks, through anything; its key and its button.</summary>
    public class GhostModeTests
    {
        [Test]
        public void TheGhostFliesWhereTheViewLooks()
        {
            var ahead = GhostRules.Velocity(0f, 0f, new Vector2(0f, 1f), false, false, false, 7f, 20f);
            Assert.That(Vector3.Distance(ahead, new Vector3(0f, 0f, 7f)), Is.LessThan(1e-4f), "forward, level");
            var east = GhostRules.Velocity(0f, 90f, new Vector2(0f, 1f), false, false, false, 7f, 20f);
            Assert.That(Vector3.Distance(east, new Vector3(7f, 0f, 0f)), Is.LessThan(1e-4f), "turned: along the look");
            var climbing = GhostRules.Velocity(-60f, 0f, new Vector2(0f, 1f), false, false, false, 7f, 20f);
            Assert.Greater(climbing.y, 5f, "looking up, forward climbs");
            var diving = GhostRules.Velocity(60f, 0f, new Vector2(0f, 1f), false, false, false, 7f, 20f);
            Assert.Less(diving.y, -5f, "looking down, forward dives");
            var back = GhostRules.Velocity(0f, 0f, new Vector2(0f, -1f), false, false, false, 7f, 20f);
            Assert.Less(back.z, -6.9f);
            var side = GhostRules.Velocity(0f, 0f, new Vector2(1f, 0f), false, false, false, 7f, 20f);
            Assert.Greater(side.x, 6.9f);
        }

        [Test]
        public void UpAndDownHaveTheirKeysAndNothingAddsUpToMoreThanTheSpeed()
        {
            Assert.AreEqual(7f, GhostRules.Velocity(30f, 10f, Vector2.zero, true, false, false, 7f, 20f).y, 1e-4f, "straight up");
            Assert.AreEqual(-7f, GhostRules.Velocity(30f, 10f, Vector2.zero, false, true, false, 7f, 20f).y, 1e-4f, "straight down");
            Assert.AreEqual(Vector3.zero, GhostRules.Velocity(0f, 0f, Vector2.zero, false, false, true, 7f, 20f), "nothing held: it hangs still");
            Assert.AreEqual(Vector3.zero, GhostRules.Velocity(0f, 0f, Vector2.zero, true, true, false, 7f, 20f), "up and down cancel");
            var all = GhostRules.Velocity(-40f, 25f, new Vector2(1f, 1f), true, false, false, 7f, 20f);
            Assert.LessOrEqual(all.magnitude, 7f + 1e-3f);
            Assert.AreEqual(20f, GhostRules.Velocity(0f, 0f, new Vector2(0f, 1f), false, false, true, 7f, 20f).magnitude, 1e-3f, "faster with sprint");
        }

        [Test]
        public void AGhostsBodyCollidesWithNothingAndComesBackSolid()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab"));
            try
            {
                var motor = go.GetComponent<PlayerMotor>();
                var body = go.GetComponent<CharacterController>();
                Assert.IsFalse(motor.Ghost);
                motor.SetGhost(true);
                Assert.IsTrue(motor.Ghost);
                Assert.IsFalse(body.enabled, "no collisions while it flies");
                motor.SetGhost(false);
                Assert.IsTrue(body.enabled, "solid again");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GhostModeHasItsOwnKey()
        {
            Assert.AreEqual("F5", Controls.Label(GameAction.Ghost).ToUpperInvariant());
        }
    }
}
