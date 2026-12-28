using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the salesman, a soda water machine on castors with a horn on its roof and a tray on a desk lamp's arm
    /// (Tools/Blender/salesmen): puts its parts where <see cref="VendorSway"/> has them.
    /// </summary>
    public class VendorBody : MachineBody
    {
        [Tooltip("The horn on its ball joint: turns about its Y and nods about its X.")]
        [SerializeField] internal Transform Horn;
        [Tooltip("The arm, each a child of the one before, a pivot at the shoulder, the elbow and the wrist that turns about its X; the tray with what is on it.")]
        [SerializeField] internal Transform Upper, Lower, Tray;
        [Tooltip("The coin flap, a pivot at its upper edge (about X); the glass, a pivot in the middle of its rim.")]
        [SerializeField] internal Transform Flap, Glass;
        [Tooltip("The castors, each a pivot at its hub with the axle along X: front left, front right, rear left, rear right.")]
        [SerializeField] internal Transform[] Wheels = new Transform[4];
        [Tooltip("The lamp in its niche, and what it wears while the machine is on and off.")]
        [SerializeField] internal Renderer Lamp;
        [SerializeField] internal Material LampLit, LampDark;

        VendorSway m_Sway;
        Vector3 m_GlassRest;
        bool m_Stands;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            if (m_Sway == null)
            {
                m_Sway = new VendorSway(motion.Seed);
                m_GlassRest = Glass.localPosition;
            }
            m_Sway.Step(motion, dt);
            lean = Quaternion.Euler(m_Sway.Pitch, 0f, m_Sway.Roll);
            shift = m_Sway.Shift;
            if (m_Stands && m_Sway.Settled) return; // (off: it all stands)
            m_Stands = m_Sway.Settled;
            Horn.localRotation = Quaternion.Euler(m_Sway.Nod, m_Sway.Yaw, 0f);
            Upper.localRotation = Quaternion.Euler(m_Sway.Upper, 0f, 0f);
            Lower.localRotation = Quaternion.Euler(m_Sway.Lower, 0f, 0f);
            Tray.localRotation = Quaternion.Euler(m_Sway.Tray, 0f, 0f);
            Flap.localRotation = Quaternion.Euler(-m_Sway.Flap, 0f, 0f);
            Glass.localPosition = m_GlassRest + m_Sway.GlassShift;
            Glass.localRotation = Quaternion.Euler(m_Sway.GlassTilt.x, 0f, m_Sway.GlassTilt.y);
            for (int i = 0; i < Wheels.Length; i++)
                Wheels[i].localRotation = Quaternion.Euler(i % 2 == 0 ? m_Sway.RolledLeft : m_Sway.RolledRight, 0f, 0f);
            var worn = m_Sway.Power > 0.35f ? LampLit : LampDark;
            if (Lamp.sharedMaterial != worn) Lamp.sharedMaterial = worn;
        }
    }
}
