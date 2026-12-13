using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the lidar pole (SensorLidarConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Lidar", fileName = "SensorLidarConfig")]
    public class LidarProfile : DeviceProfile
    {
        [Tooltip("Height of the beam above the floor: jump over it.")]
        [SerializeField] internal float BeamHeight = 0.38f;
        [SerializeField] internal float Range = 6f;
        [Tooltip("Rotation, degrees per second.")]
        [SerializeField] internal float Speed = 110f;
    }
}
