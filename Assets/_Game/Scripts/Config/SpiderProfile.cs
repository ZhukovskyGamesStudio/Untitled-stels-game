using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the wall spider (RobotSpiderConfig, next to the prefab).</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Devices/Spider", fileName = "RobotSpiderConfig")]
    public class SpiderProfile : DeviceProfile
    {
        [Header("Crawling")]
        [Tooltip("Height on the wall, meters.")]
        [SerializeField] internal float CrawlHeight = 2.6f;
        [SerializeField] internal float CrawlSpeed = 1.3f;
        [Tooltip("About how often it crosses the ceiling to the opposite wall, seconds (0 = it keeps to the walls).")]
        [SerializeField] internal float CeilingEvery = 14f;

        [Header("Web (it has no eyes: the wires across its room tell it)")]
        [Tooltip("Metres between the wires along the room.")]
        [SerializeField] internal float StrandSpacing = 1.7f;
        [Tooltip("The way past a wire at its open end, metres.")]
        [SerializeField] internal float StrandGap = 1.0f;
        [SerializeField] internal int MaxStrands = 6;
        [Tooltip("How fast it scurries along the walls towards whoever touched a wire, m/s.")]
        [SerializeField] internal float RushSpeed = 6f;
        [Tooltip("It leaps once this close to them, metres.")]
        [SerializeField] internal float LeapRange = 4.5f;

        [Header("Leap")]
        [Tooltip("Before a leap it sits still with its legs drawn in for this long, seconds: the player's moment to step away.")]
        [SerializeField] internal float CoilTime = 0.4f;
        [SerializeField] internal float LeapTime = 0.7f;
        [SerializeField] internal float ReturnTime = 1.3f;
        [Tooltip("Seconds between leaps.")]
        [SerializeField] internal float Cooldown = 3f;
        [Tooltip("How fast it corrects the landing point towards a moving target, m/s: a late sidestep still works.")]
        [SerializeField] internal float Homing = 2.2f;
        [Tooltip("Hits if the target is this close at landing.")]
        [SerializeField] internal float HitDistance = 1.5f;
        [Tooltip("A player it knocks out it spins into a cocoon and hangs this high above the floor, metres (a teammate cuts them down with E).")]
        [SerializeField] internal float CocoonHeight = 1.1f;
    }
}
