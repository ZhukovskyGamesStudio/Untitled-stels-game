using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the floor of sensors (SensorFloorConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Live Floor", fileName = "SensorFloorConfig")]
    public class LiveFloorProfile : DeviceProfile
    {
        [Tooltip("When its sensors are on and when they rest.")]
        [SerializeField] internal LiveFloorSettings Beat = new();
    }
}
