using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the wall motion sensor (SensorMotionConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Motion Sensor", fileName = "SensorMotionConfig")]
    public class MotionSensorProfile : DeviceProfile
    {
        /// <summary>It has a microphone: hears the players talking (DeviceProfile.Hearing; existing assets without the field get this).</summary>
        public MotionSensorProfile() => Hearing = 0.5f;

        [SerializeField] internal float Range = 9f;
        [SerializeField] internal float ViewAngle = 100f;
        [Tooltip("Moving faster than this is noticed (crouch-walk 1.8, walk 3.6 m/s).")]
        [SerializeField] internal float SpeedThreshold = 0.35f;
        [Tooltip("How fast the suspicion fills while someone moves in view (per second at the base rate; 1.5: noticed in about twice the time it took at 3).")]
        [SerializeField] internal float DetectionRate = 1.5f;
    }
}
