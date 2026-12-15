using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A device's body: everything that follows from its model and nothing about how it behaves — the model with its baked
    /// pivots, the point the HUD points to, its lenses and lamps and its status light. The root of a body prefab
    /// (<c>Prefabs/Sensors/Bodies/&lt;Name&gt;Body.prefab</c>), placed under the device's shell by <see cref="DeviceParts"/>, so
    /// another model is another body prefab and never a rebuilt device. What a device moves of its own (the motion sensor's
    /// heads and necks) is a component of its own beside it (<see cref="MotionSensorRig"/>).
    /// </summary>
    public class DeviceBody : MonoBehaviour
    {
        [Tooltip("The model (the FBX with its pivots).")]
        [SerializeField] internal Transform Model;
        [Tooltip("The point the HUD's indicators point to.")]
        [SerializeField] internal Transform Point;

        [Header("Lights")]
        [Tooltip("The model's lenses (parts named Eye…): they glow in the status colour.")]
        [SerializeField] internal Renderer[] Lens = new Renderer[0];
        [Tooltip("The model's other glowing parts that go with its hearing (yellow, or dark on a deaf device).")]
        [SerializeField] internal Renderer[] Lamps = new Renderer[0];
        [SerializeField] internal Light StatusLight;
    }
}
