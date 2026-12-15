using UnityEngine;
using Stealth.Configs;

namespace Stealth.Enemies
{
    /// <summary>
    /// How a robot's body is animated (bob, lean, steps of its legs, rotors): one part of a <see cref="RobotDefinition"/>,
    /// a separate asset so that a body can be re-animated without touching the robot or its behaviour.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Robot/Animation Set", fileName = "RobotAnimation")]
    public class RobotAnimationSet : ScriptableObject
    {
        [SerializeField] internal AnimationSettings Settings = new();
    }
}
