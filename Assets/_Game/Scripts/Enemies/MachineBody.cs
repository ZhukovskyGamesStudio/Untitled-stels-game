using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The moving parts of a robot in rigid pieces (on the root of its body prefab): each frame, on every peer,
    /// <see cref="RobotAnimator"/> says how the robot goes and what attack it shows, and the body puts its parts there by a
    /// pure rule of its own. The legs of one that walks are <see cref="ProceduralLegs"/>' beside it.
    /// </summary>
    public abstract class MachineBody : MonoBehaviour
    {
        /// <summary>How far the whole body has come down from where it hovers (switched off), metres: its capsule goes with it.</summary>
        internal virtual float Fallen => 0f;

        /// <summary>One frame: its parts are put; <paramref name="lean"/> and <paramref name="shift"/> are the whole model's, from how it stands at rest.</summary>
        internal abstract void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift);
    }
}
