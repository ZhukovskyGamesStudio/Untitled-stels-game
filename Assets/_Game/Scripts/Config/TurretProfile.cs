using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the sentry turret (RobotTurretConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Turret", fileName = "RobotTurretConfig")]
    public class TurretProfile : DeviceProfile
    {
        /// <summary>It has a microphone: hears the players talking (DeviceProfile.Hearing; existing assets without the field get this).</summary>
        public TurretProfile() => Hearing = 0.6f;

        [Header("Eyes")]
        [SerializeField] internal float Range = 14f;
        [SerializeField] internal float ViewAngle = 60f;
        [Tooltip("Suspicion per second while it sees you standing.")]
        [SerializeField] internal float DetectionRate = 2.2f;
        [Tooltip("Detection rate multiplier when you crouch.")]
        [SerializeField] internal float CrouchFactor = 0.7f;

        [Header("Head")]
        [SerializeField] internal float SweepAngle = 120f;
        [SerializeField] internal float SweepPeriod = 7f;

        [Header("Shooting")]
        [Tooltip("Seconds of red laser sight before the shot: time to get out of view.")]
        [SerializeField] internal float LockTime = 1.1f;
        [Tooltip("The last part of the lock the aim stands still on the spot it will hit, seconds: step off it and the shot misses.")]
        [SerializeField] internal float AimHold = 0.3f;
        [Tooltip("Seconds between shots.")]
        [SerializeField] internal float Cooldown = 2.5f;
    }
}
