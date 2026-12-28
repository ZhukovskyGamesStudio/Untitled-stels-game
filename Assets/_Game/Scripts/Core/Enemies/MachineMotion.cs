using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a robot in rigid pieces does this frame, as its body needs to know it: how it goes, what it feels, the attack it
    /// shows. <see cref="RobotAnimator"/> fills it on every peer, the robot's own rule (pure, a state stepped by time) turns
    /// it into the places of its parts.
    /// </summary>
    public struct MachineMotion
    {
        /// <summary>Its velocity in its own axes, m/s (x to the right, z forward), and turn, degrees a second (to the right: over 0).</summary>
        public Vector3 Velocity;
        public float TurnRate;
        /// <summary>What it is about: on its rounds, looking into something, noticed someone, after them.</summary>
        public RobotState State;
        /// <summary>Shares 0..1: how far it is switched off, startled (1 as it notices someone, then falling), a stomp near it.</summary>
        public float Off, Start, Stomp;
        /// <summary>The attack it shows now: its kind and its pose (all 0: none).</summary>
        public AttackKind Attack;
        public AttackPose Pose;
        /// <summary>Metres it hovers over the floor (<see cref="RobotTraits.HoverHeight"/>).</summary>
        public float Hover;
        /// <summary>0..1: up a wall at its work (a repairman at a high grille).</summary>
        public float Climb;
        /// <summary>A number of its own, 0..11: robots of a kind are out of step with each other.</summary>
        public float Seed;
    }
}
