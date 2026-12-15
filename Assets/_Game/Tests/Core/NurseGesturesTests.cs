using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The nurse's gestures (<see cref="NurseGestures"/>, <see cref="GesturePlayer"/>).</summary>
    public class NurseGesturesTests
    {
        [Test]
        public void WhatSheIsUpToGoesByWhatMattersMost()
        {
            Assert.AreEqual(GestureAct.Drag, NurseGestures.ActOf(RobotState.Chase, 3f, true, true, GestureAct.Idle));
            Assert.AreEqual(GestureAct.Fight, NurseGestures.ActOf(RobotState.Chase, 3f, true, false, GestureAct.Idle));
            Assert.AreEqual(GestureAct.Chase, NurseGestures.ActOf(RobotState.Alerted, 0f, false, false, GestureAct.Idle));
            Assert.AreEqual(GestureAct.Ride, NurseGestures.ActOf(RobotState.Patrol, 1f, false, false, GestureAct.Idle));
            Assert.AreEqual(GestureAct.Idle, NurseGestures.ActOf(RobotState.Patrol, 0.3f, false, false, GestureAct.Idle), "not yet riding");
            Assert.AreEqual(GestureAct.Ride, NurseGestures.ActOf(RobotState.Patrol, 0.3f, false, false, GestureAct.Ride), "still riding");
        }

        [Test]
        public void EveryWayOfEveryActKeepsHerHandsWithinReach()
        {
            // the arms are 0.55–0.57 m from shoulder to hand (nurse.py); a hand asked further would stretch the arm straight
            var left = new Vector3(-0.2f, 1.4f, 0f);
            var right = new Vector3(0.2f, 1.4f, 0f);
            foreach (GestureAct act in System.Enum.GetValues(typeof(GestureAct)))
                for (int v = 0; v < NurseGestures.Variants; v++)
                    for (float t = 0f; t < 14f; t += 0.37f)
                    {
                        var g = NurseGestures.Pose(act, v, t, 2f);
                        if (g.LeftWeight > 0f) Assert.Less((g.LeftHand - left).magnitude, 0.55f, $"{act} {v} left at {t}");
                        if (g.RightWeight > 0f) Assert.Less((g.RightHand - right).magnitude, 0.55f, $"{act} {v} right at {t}");
                        Assert.Less(Mathf.Abs(g.Pitch) + Mathf.Abs(g.Roll), 14f, "a small sway on one wheel");
                        if (act == GestureAct.Drag) Assert.AreEqual(0f, g.LeftWeight, "the dragging arm is the body's");
                    }
        }

        [Test]
        public void SheChangesHerWayOfWaitingAndFadesBetweenPoses()
        {
            var player = new GesturePlayer(7);
            player.Tick(0.1f, 0f, 0f, RobotState.Patrol, false, false);
            int first = player.Variant;
            float t = 0f;
            int changes = 0, was = first;
            for (int i = 0; i < 600; i++)
            {
                t += 0.1f;
                player.Tick(0.1f, t, 0f, RobotState.Patrol, false, false);
                if (player.Variant != was) { changes++; was = player.Variant; }
            }
            Assert.GreaterOrEqual(changes, 3, "a minute of waiting shows more than one way of it");

            var g = player.Tick(0.016f, t, 0f, RobotState.Chase, false, false);
            Assert.AreEqual(GestureAct.Chase, player.Act);
            var aim = NurseGestures.Pose(GestureAct.Chase, player.Variant, t, 0f);
            Assert.AreNotEqual(aim.Pitch, g.Pitch, "a fade, not a jump");
            for (int i = 0; i < 60; i++) g = player.Tick(0.016f, t, 0f, RobotState.Chase, false, false);
            Assert.AreEqual(NurseGestures.Pose(GestureAct.Chase, player.Variant, t, 0f).Pitch, g.Pitch, 1e-4f, "faded in");
        }

        [Test]
        public void TheFirstWayOfABlowIsEveryRobotsBlow()
        {
            NurseGestures.StrikeArc(0, false, 1f, out var raised, out var struck);
            Assert.AreEqual((new Vector3(0.3f, 0.9f, -0.35f).normalized * 0.85f - raised).magnitude, 0f, 1e-5f);
            Assert.AreEqual((new Vector3(-0.2f, -0.3f, 1f).normalized * 0.98f - struck).magnitude, 0f, 1e-5f);
            for (int v = 0; v < NurseGestures.Variants; v++)
            {
                NurseGestures.StrikeArc(v, true, -1f, out raised, out struck);
                Assert.Greater(struck.z, 0.4f, $"way {v}: the blow lands in front");
                Assert.LessOrEqual(raised.magnitude, 1f);
            }
        }
    }
}
