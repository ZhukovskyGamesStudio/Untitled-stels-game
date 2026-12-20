using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the ceiling vacuum (RobotVacuumConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Vacuum", fileName = "RobotVacuumConfig")]
    public class VacuumProfile : DeviceProfile
    {
        [Tooltip("Speed along the ceiling, m/s.")]
        [SerializeField] internal float Speed = 1.1f;
        [Tooltip("Rotation of the scan line, degrees per second.")]
        [SerializeField] internal float ScanSpeed = 45f;
        [Tooltip("Half the length of the scan line on the floor, meters.")]
        [SerializeField] internal float HalfLength = 3f;
        [Tooltip("How thick the strip of light is on the floor, metres (it narrows to nothing at the robot's lens).")]
        [SerializeField] internal float Thickness = 0.08f;
    }
}
