using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the ceiling motion sensor (SensorMotionConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Motion Sensor", fileName = "SensorMotionConfig")]
    public class MotionSensorProfile : DeviceProfile
    {
        [Tooltip("How far it sees motion, metres.")]
        [SerializeField] internal float Range = 9f;
        [Tooltip("Its four heads together see everything below it inside this cone about straight down, degrees (180 = down to its own height).")]
        [SerializeField] internal float ViewDown = 170f;
        [Tooltip("Moving faster than this is noticed (crouch-walk 1.8, walk 3.6 m/s): players and the house's robots alike.")]
        [SerializeField] internal float SpeedThreshold = 0.35f;
        [Tooltip("How fast the suspicion fills while something moves in view (per second at the base rate; 1.5: about 1 s for a walker in the middle of the room).")]
        [SerializeField] internal float DetectionRate = 1.5f;
        [Tooltip("Its sequence: how long it holds on a stopped motion, scans, stays alarmed, rests and trusts a robot it cleared.")]
        [SerializeField] internal MotionWatchSettings Watch = new();

        [Header("Heads")]
        [Tooltip("Degrees a second a head turns to what it looks at.")]
        [SerializeField] internal float TurnSpeed = 240f;
        [Tooltip("At rest the heads look this far down from the horizontal, degrees.")]
        [SerializeField] internal float RestPitch = 35f;
        [Tooltip("At rest the heads sway left and right by this much, degrees (a slow look round).")]
        [SerializeField] internal float RestSway = 20f;
        [Tooltip("Seconds of one sway at rest.")]
        [SerializeField] internal float RestSwayPeriod = 7f;
        [Tooltip("How far a head turns from where it looks at rest, degrees (the heads on the far side of what it watches turn only this far — a neck cannot bend back through its head).")]
        [SerializeField] internal float MaxTurn = 110f;
        [Tooltip("How far a head leans on its neck toward what it looks at, metres (a snake's head reaching out).")]
        [SerializeField] internal float HeadReach = 0.06f;
        [Tooltip("At rest each head bobs up and down by this much, metres, as if breathing.")]
        [SerializeField] internal float HeadBob = 0.012f;
        [Tooltip("Seconds of one bob at rest.")]
        [SerializeField] internal float HeadBobPeriod = 2.6f;
    }
}
