using Stealth.Audio;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Puts a device together from the parts its <see cref="DeviceDefinition"/> lists, on every peer, before anything else on
    /// the device wakes: the body (model) goes under the shell, the device gets its behaviour and its body's moving parts,
    /// the status lights the body's lenses and lamps, the animator the model, the motor its clip. The shell prefab holds no
    /// model and no numbers. Edit-mode tools and tests call <see cref="Assemble"/> themselves (<see cref="MadeOfParts"/>);
    /// it is safe to call twice.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(SecurityDevice))]
    public class DeviceParts : MonoBehaviour
    {
        [Tooltip("The device's parts (Prefabs/Sensors/<Name>.asset).")]
        [SerializeField] internal DeviceDefinition Definition;

        DeviceBody m_Body;

        /// <summary>The body put in place (null before <see cref="Assemble"/>, or without a definition).</summary>
        public DeviceBody Body => m_Body;

        void Awake() => Assemble();

        /// <summary>Builds the device from its parts once; later calls return the body already in place.</summary>
        public DeviceBody Assemble()
        {
            if (m_Body != null) return m_Body;
            if (Definition == null || Definition.Body == null || Definition.Behaviour == null)
            {
                Debug.LogError($"[DeviceParts] {name}: the definition, its body or its behaviour is missing", this);
                return null;
            }
            m_Body = GetComponentInChildren<DeviceBody>(true);
            if (m_Body == null)
            {
                m_Body = Instantiate(Definition.Body, transform, false);
                m_Body.name = Definition.Body.name;
            }
            var device = GetComponent<SecurityDevice>();
            device.UseParts(Definition, m_Body);
            device.Point = m_Body.Point;
            device.Status.Light = m_Body.StatusLight;
            device.Status.Renderers = m_Body.Lens;
            device.Status.Ears = m_Body.Lamps;
            device.Status.Dark = new Renderer[0];
            var anim = GetComponent<RobotAnimator>();
            if (anim != null) anim.Model = m_Body.Model;
            var motor = GetComponent<LoopSound>();
            if (motor != null && motor.Source != null && Definition.Sounds != null)
            {
                motor.Source.clip = Definition.Sounds.Motor;
                motor.Source.pitch = Definition.Sounds.MotorPitch;
            }
            return m_Body;
        }
    }
}
