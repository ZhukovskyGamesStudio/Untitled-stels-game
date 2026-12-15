using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A robot as a list of parts: its body (model), how the body is animated, how it behaves (senses and traits), whose
    /// side it is on and how it sounds. A robot's shell names one (<see cref="RobotParts"/>); swapping a part here, or
    /// rebuilding a body prefab, changes the robot without rebuilding the robot's prefab. Made once by the asset builder
    /// (<c>Prefabs/Robots/Robot&lt;Kind&gt;.asset</c>) and then edited by hand: never overwritten.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Robot/Definition", fileName = "Robot")]
    public class RobotDefinition : ScriptableObject
    {
        [Tooltip("The model and everything that follows from it (Prefabs/Robots/Bodies).")]
        [SerializeField] internal RobotBody Body;
        [Tooltip("How the body is animated.")]
        [SerializeField] internal RobotAnimationSet Animation;
        [Tooltip("How it senses, moves, attacks and what its role is (Robot<Kind>Config).")]
        [SerializeField] internal RobotProfile Behaviour;
        [Tooltip("Servants raise alarms and answer them; renegades keep to themselves.")]
        [SerializeField] internal Faction Faction;
        [Tooltip("Motor, voice, steps, attack.")]
        [SerializeField] internal RobotSoundSet Sounds;
    }
}
