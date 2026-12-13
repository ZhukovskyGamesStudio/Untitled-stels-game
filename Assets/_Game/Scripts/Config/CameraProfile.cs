using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the wall camera (SecurityCameraConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Camera", fileName = "SecurityCameraConfig")]
    public class CameraProfile : DeviceProfile
    {
        /// <summary>It has a microphone: hears the players talking (DeviceProfile.Hearing; existing assets without the field get this).</summary>
        public CameraProfile() => Hearing = 0.8f;

        [Tooltip("Downward tilt, degrees.")]
        [SerializeField] internal float Tilt = 28f;
        [SerializeField] internal float SweepAngle = 80f;
        [SerializeField] internal float SweepPeriod = 8f;
        [SerializeField] internal float ViewDistance = 14f;
        [SerializeField] internal float ViewAngle = 50f;
        [Tooltip("Seconds to detect a standing player at mid range in a lit room.")]
        [SerializeField] internal float DetectTime = 2.75f;
    }
}
