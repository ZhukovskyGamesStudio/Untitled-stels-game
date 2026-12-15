using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A device as a list of parts: its body (model), how it behaves (its config), whose side it is on and how it sounds.
    /// How it moves and decides stays its class (<see cref="SecurityDevice"/>): only what can be swapped is here. A device's
    /// shell names one (<see cref="DeviceParts"/>); swapping a part, or rebuilding a body prefab, changes the device without
    /// rebuilding its prefab. Made once by the asset builder (<c>Prefabs/Sensors/&lt;Name&gt;.asset</c>) and then edited by
    /// hand: never overwritten.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Device/Definition", fileName = "Device")]
    public class DeviceDefinition : ScriptableObject
    {
        [Tooltip("The model and everything that follows from it (Prefabs/Sensors/Bodies).")]
        [SerializeField] internal DeviceBody Body;
        [Tooltip("Its numbers (<Name>Config): the config type its class reads.")]
        [SerializeField] internal DeviceProfile Behaviour;
        [Tooltip("Servants raise alarms and answer them; renegades keep to themselves.")]
        [SerializeField] internal Faction Faction;
        [Tooltip("Its motor and voice lines.")]
        [SerializeField] internal DeviceSoundSet Sounds;
    }
}
