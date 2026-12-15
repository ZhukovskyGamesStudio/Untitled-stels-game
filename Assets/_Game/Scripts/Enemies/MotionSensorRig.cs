using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What the ceiling motion sensor's body moves: its four head pivots and the necks from the hub to them. On the body
    /// prefab beside <see cref="DeviceBody"/> (it follows from the model: <c>sensor_motion.fbx</c>), handed to
    /// <see cref="MotionSensor"/> as the parts are put together.
    /// </summary>
    public class MotionSensorRig : MonoBehaviour
    {
        [Tooltip("The four head pivots (each turns about its own centre; at rest it looks out from the hub).")]
        [SerializeField] internal Transform[] Heads = new Transform[0];
        [Tooltip("The four flexible necks from the hub to the heads (same order as Heads), bent along a curve every frame.")]
        [SerializeField] internal MotionNeck[] Necks = new MotionNeck[0];
    }
}
