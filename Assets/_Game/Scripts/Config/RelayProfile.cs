using UnityEngine;
using Stealth.Enemies;

namespace Stealth.Configs
{
    /// <summary>Tuning of the relay (Prefabs/Sensors/SensorRelayConfig): how often and to whom it calls.</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Relay Profile", fileName = "RelayConfig")]
    public class RelayProfile : DeviceProfile
    {
        [Tooltip("Seconds between its calls (a little more or less each time).")]
        [SerializeField] internal float Period = 28f;
        [Tooltip("It calls only when a player is within this distance, metres.")]
        [SerializeField] internal float Earshot = 22f;
        [Tooltip("…and nobody is closer than this (they would see who is calling), metres.")]
        [SerializeField] internal float TooClose = 5f;

        [Header("A teammate's own words")]
        [Tooltip("The words it plays back last at least this long, seconds (shorter speech is not used).")]
        [SerializeField] internal float SnippetMin = 0.8f;
        [Tooltip("…and at most this long, seconds.")]
        [SerializeField] internal float SnippetMax = 2.5f;
        [Tooltip("Seconds of each player's latest speech the server remembers while a relay stands in the house.")]
        [SerializeField] internal float RememberSeconds = 8f;
        [Tooltip("Speech older than this is forgotten, seconds.")]
        [SerializeField] internal float ForgetAfter = 60f;
    }
}
