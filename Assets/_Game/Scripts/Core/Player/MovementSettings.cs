using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Tuning of the first person motor (PlayerConfig).</summary>
    [System.Serializable]
    public class MovementSettings
    {
        [Header("Speed (m/s)")]
        public float WalkSpeed = 3.6f;
        public float SprintSpeed = 6.2f;
        public float CrouchSpeed = 1.8f;

        [Header("Acceleration (m/s²)")]
        public float GroundAccel = 45f;
        public float GroundDecel = 60f;
        public float AirAccel = 8f;

        [Header("Jump")]
        public float JumpHeight = 1.05f;
        [Tooltip("Ghost mode (a cheat: flying through walls): metres a second, and with the sprint key held.")]
        public float GhostSpeed = 7f;
        public float GhostFastSpeed = 20f;
        [Tooltip("Jump still works this long after walking off an edge.")]
        public float CoyoteTime = 0.12f;
        [Tooltip("A jump pressed this long before landing is executed on landing.")]
        public float JumpBuffer = 0.15f;
        [Tooltip("Pulling oneself up into a duct by its edge, seconds.")]
        public float PullUpTime = 0.85f;

        [Header("Ground")]
        [Tooltip("When walking down steps or slopes, stick to the ground below if it is at most this far.")]
        public float GroundSnapDistance = 0.45f;

        [Header("Camera")]
        [Tooltip("Extra field of view while sprinting, degrees.")]
        public float SprintFovKick = 7f;
        [Tooltip("Head bob amplitude at walking speed, meters.")]
        public float BobAmplitude = 0.035f;
        [Tooltip("Steps per meter travelled (one step = half a bob cycle).")]
        public float StepsPerMeter = 0.75f;
    }
}
