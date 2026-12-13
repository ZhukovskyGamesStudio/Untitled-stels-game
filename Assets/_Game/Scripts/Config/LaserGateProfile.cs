using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the laser gates (LaserGateConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Laser Gate", fileName = "LaserGateConfig")]
    public class LaserGateProfile : ScriptableObject
    {
        [Header("Blinking pattern")]
        [SerializeField] internal float OnTime = 2.4f;
        [SerializeField] internal float OffTime = 1.6f;

        [Header("Moving pattern")]
        [Tooltip("Seconds for one full up-and-down cycle.")]
        [SerializeField] internal float MovePeriod = LaserGate.DefaultMovePeriod;

        [Header("Touching a beam")]
        [SerializeField] internal float AlarmRadius = 30f;
        [Tooltip("The same player can be hit again only after this many seconds.")]
        [SerializeField] internal float HitCooldown = 1.5f;
    }
}
