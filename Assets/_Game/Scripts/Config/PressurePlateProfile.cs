using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the pressure plate (SensorPlateConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Pressure Plate", fileName = "SensorPlateConfig")]
    public class PressurePlateProfile : DeviceProfile
    {
        [Tooltip("Half the side of the plate, meters.")]
        [SerializeField] internal float HalfSize = 0.55f;
    }
}
