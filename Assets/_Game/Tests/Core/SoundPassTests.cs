using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The sound pass after the play of 2026-12-17: walls, steps, the robots' feet.</summary>
    public class SoundPassTests
    {
        [Test]
        public void TheCollidersOfOneWallAreOneWall()
        {
            // a wall: its plaster face, its block, the other face, a skirting — met within a few centimetres of each other
            var at = new[] { 3.02f, 3.0f, 3.28f, 3.05f };
            var through = new[] { 0.35f, 0.35f, 0.35f, 0.85f };
            Assert.AreEqual(0.35f, SensorMath.Layers(at, through, 4), 1e-5f, "one wall, not four");
            // two walls of a room between: each counts
            var two = new[] { 6.1f, 2.0f, 2.1f, 6.0f };
            Assert.AreEqual(0.35f * 0.35f, SensorMath.Layers(two, new[] { 0.35f, 0.35f, 0.35f, 0.35f }, 4), 1e-5f);
            // a door in a wall's layer: the densest of the layer
            Assert.AreEqual(0.35f, SensorMath.Layers(new[] { 1f, 1.1f }, new[] { 0.6f, 0.35f }, 2), 1e-5f);
            Assert.AreEqual(1f, SensorMath.Layers(new float[0], new float[0], 0));
        }

        [Test]
        public void AFootIsHeardOnceEachTimeItComesDown()
        {
            bool down = true;
            int steps = 0;
            // a walk: lifted to 12 cm, down, lifted again — twice
            foreach (float h in new[] { 0f, 0.03f, 0.08f, 0.12f, 0.06f, 0.02f, 0.01f, 0f, 0.02f, 0.07f, 0.1f, 0.01f })
                if (HumanMath.FootLands(ref down, h, 1f)) steps++;
            Assert.AreEqual(2, steps);
            // shuffling on the spot under the lift: never
            down = true;
            foreach (float h in new[] { 0f, 0.03f, 0.04f, 0.01f, 0.035f, 0f })
                Assert.IsFalse(HumanMath.FootLands(ref down, h, 1f));
        }

        [Test]
        public void ARobotWithoutEyesStrikesOnlyWhatItHeardJustNow()
        {
            // the banshee: no eyes, ears only for what it does; a player who falls silent beside it is not struck
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var player = new FakeIntruder { ClientId = 1, Position = new Vector3(0f, 0f, 3f) };
            var senses = new RobotSenses { HasEyes = false, HearingMultiplier = 2f, HearingSpeed = 1f };
            var traits = new RobotTraits { WarningTime = 0.5f, LoseTargetAfter = 4f, AttackRange = 6f, AttackCooldown = 0.5f };
            var brain = new RobotBrain(senses, traits, body, new System.Random(1));
            float now = 1f;
            for (int i = 0; i < 4; i++) brain.OnNoise(player.Position, 0.3f, player, now);
            for (; now < 2f; now += 0.1f) { brain.OnNoise(player.Position, 0.1f, player, now); brain.Tick(now, 0.1f); }
            Assert.AreEqual(RobotState.Chase, brain.State);
            Assert.Greater(body.Attacks.Count, 0, "it strikes what it hears");
            // silence: the player tiptoes aside, still in reach; what it heard a moment ago fades out of its reach
            player.Position = new Vector3(3f, 0f, 0f);
            float t = now;
            for (; t < now + RobotBrain.BlindStrikeFresh + 0.2f; t += 0.1f) brain.Tick(t, 0.1f);
            int struck = body.Attacks.Count;
            for (; t < now + 3.5f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.AreEqual(struck, body.Attacks.Count, "no strikes at a player it no longer hears");
            Assert.AreEqual(new Vector3(0f, 0f, 3f), body.Destination, "it goes where it heard them, not where they are");
        }

        [Test]
        public void TheThumpersFieldSmothersWhatIsMadeOrHeardInItAndDoublesOnceAlerted()
        {
            var at = new Vector3(10f, 3f, 10f); // its feet, on the first floor
            Assert.AreEqual(3f, MuffleRules.Radius(3f, 2f, false));
            Assert.AreEqual(6f, MuffleRules.Radius(3f, 2f, true), "twice as wide once it has noticed someone");
            Assert.AreEqual(0f, MuffleRules.Radius(0f, 2f, true), "no field, never one");
            var inside = at + new Vector3(2f, 1.6f, 0f);
            var outside = at + new Vector3(8f, 1.6f, 0f);
            var below = at + new Vector3(1f, -2f, 0f); // the floor under it
            Assert.IsTrue(MuffleRules.Inside(inside, at, 3f));
            Assert.IsFalse(MuffleRules.Inside(outside, at, 3f));
            Assert.IsFalse(MuffleRules.Inside(below, at, 3f), "a storey down is not in it");
            Assert.AreEqual(0.06f, MuffleRules.Through(inside, outside, at, 3f, 0.06f), 1e-6f, "made in it: not heard outside");
            Assert.AreEqual(0.06f, MuffleRules.Through(outside, inside, at, 3f, 0.06f), 1e-6f, "heard in it: next to nothing");
            Assert.AreEqual(0.06f, MuffleRules.Through(inside, inside, at, 3f, 0.06f), 1e-6f, "both beside it: nothing either");
            Assert.AreEqual(1f, MuffleRules.Through(outside, outside + Vector3.right, at, 3f, 0.06f));
            Assert.AreEqual(1f, MuffleRules.Depth(at + new Vector3(0.5f, 1.6f, 0f), at, 3f), 1e-5f);
            Assert.AreEqual(0f, MuffleRules.Depth(outside, at, 3f));
            Assert.That(MuffleRules.Depth(at + new Vector3(2.8f, 1.6f, 0f), at, 3f), Is.InRange(0.1f, 0.6f), "a soft edge");
        }

        [Test]
        public void AFieldsMapGridFindsItsOwnRaysAndItsEdgeIsWhereItEnds()
        {
            // the shader finds a surface's cell by the same arithmetic the CPU cast its rays by
            var axis = new Vector3(0.3f, -0.8f, 0.5f).normalized;
            float tan = Mathf.Tan(35f * Mathf.Deg2Rad);
            const int res = 24;
            foreach (var (i, j) in new[] { (0, 0), (5, 17), (23, 23), (11, 12) })
            {
                var uv = FieldShape.ConeUv(axis, tan, FieldShape.ConeCell(axis, tan, res, i, j));
                Assert.AreEqual((i + 0.5f) / res, uv.x, 1e-4f);
                Assert.AreEqual((j + 0.5f) / res, uv.y, 1e-4f);
            }
            Assert.AreEqual(0.5f, FieldShape.ConeUv(Vector3.down, tan, Vector3.down).x, 1e-5f, "the axis is the grid's middle");
            for (int k = 0; k < 48; k++) Assert.AreEqual((k + 0.5f) / 48f, FieldShape.FloorU(FieldShape.FloorCell(48, k)), 1e-4f, "round the ring");
            for (int k = 0; k < 48; k++) Assert.AreEqual((k + 0.5f) / 48f, FieldShape.WedgeU(Vector3.right, 50f, FieldShape.WedgeCell(Vector3.right, 50f, 48, k)), 1e-4f, "across a wedge");
            // a lens 3 m up looking straight down, a 60° opening: its rim meets the floor √3 m out
            var lens = new Vector3(0f, 3f, 0f);
            float rim = 3f * Mathf.Tan(30f * Mathf.Deg2Rad);
            Assert.AreEqual(0f, FieldShape.Inside(lens, Vector3.down, 30f, 10f, new Vector3(rim, 0f, 0f)), 1e-4f, "0 on the rim");
            Assert.Greater(FieldShape.Inside(lens, Vector3.down, 30f, 10f, Vector3.zero), 1f, "inside below the lens");
            Assert.Less(FieldShape.Inside(lens, Vector3.down, 30f, 10f, new Vector3(rim + 0.5f, 0f, 0f)), 0f, "outside past the rim");
            Assert.Less(FieldShape.Inside(lens, Vector3.down, 30f, 2f, Vector3.zero), 0f, "outside past its reach");
            Assert.IsTrue(FieldShape.Round(360f));
            Assert.IsFalse(FieldShape.Round(100f));
        }

        [Test]
        public void ARoomsCornerIsNoHoleInAZoneAndAWallHidesWhatIsBehindIt()
        {
            // a lens 1.2 m up, a wall 5 m ahead: one ray meets the floor 4 m out, its neighbour the wall
            var lens = new Vector3(0f, 1.2f, 0f);
            Vector4 Ray(Vector3 at, Vector3 normal) => FieldShape.Met((at - lens).normalized, (at - lens).magnitude, normal);
            var floor = Ray(new Vector3(0f, 0f, 4f), Vector3.up);
            var wall = Ray(new Vector3(0f, 0.3f, 5f), Vector3.back);
            foreach (var p in new[] { new Vector3(0f, 0f, 4.98f), new Vector3(0f, 0.02f, 5f), new Vector3(0.2f, 0f, 4.5f) })
            {
                Assert.AreEqual(1f, FieldShape.Seen(floor, p - lens), $"{p}: by the floor's ray");
                Assert.AreEqual(1f, FieldShape.Seen(wall, p - lens), $"{p}: by the wall's ray");
            }
            Assert.AreEqual(0f, FieldShape.Seen(wall, new Vector3(0f, 1f, 5.4f) - lens), "behind the wall");
            Assert.AreEqual(0f, FieldShape.Seen(floor, new Vector3(0f, -0.4f, 4f) - lens), "under the floor");
            // a normal handed over the wrong way round is turned to the lens; a length alone is a plane across the ray
            Assert.AreEqual(wall, Ray(new Vector3(0f, 0.3f, 5f), Vector3.forward));
            var only = FieldShape.Met(Vector3.forward, 3f, Vector3.zero);
            Assert.AreEqual(1f, FieldShape.Seen(only, Vector3.forward * 2.9f));
            Assert.AreEqual(0f, FieldShape.Seen(only, Vector3.forward * 3.5f));
        }

        [Test]
        public void TheWalkingRobotsEachStepTheirOwnWay()
        {
            // the legged ones and the tripod: no two with the same family and pitch
            var walkers = new[] { RobotKind.Guard, RobotKind.Gunner, RobotKind.Maniac, RobotKind.Mimic, RobotKind.Repairman, RobotKind.Thumper, RobotKind.Listener };
            var sounds = walkers.Select(k => (AudioRules.StepOf(k), AudioRules.StepPitch(k))).ToArray();
            Assert.AreEqual(sounds.Length, sounds.Distinct().Count(), string.Join(", ", sounds));
        }
    }
}
