using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the repairman, a toolbox on four legs with a drafting lamp to look with and an arm that holds a drill
    /// (Tools/Blender/repairmen): puts its parts where <see cref="ToolboxLife"/> has them. The legs are
    /// <see cref="ProceduralLegs"/>' beside it: from them it knows where its feet stand, and switched off it lets them slide out.
    /// </summary>
    public class ToolboxBody : MachineBody
    {
        [Tooltip("The lamp, each a child of the one before: its fork on the post (turns about Y), its two links (about their own Z, along the axle), the shade with the lens.")]
        [SerializeField] internal Transform LampTurn, LampLower, LampUpper, Lamp;
        [Tooltip("The arm, each a child of the one before, turning about its X: at the shoulder, the elbow, the wrist; the bit turns about its own Z.")]
        [SerializeField] internal Transform ArmUpper, ArmLower, Driver, Bit;
        [Tooltip("The lid, a pivot on its hinge (about X).")]
        [SerializeField] internal Transform Lid;

        ToolboxLife m_Life;
        ProceduralLegs m_Legs;
        Quaternion m_LowerRest, m_UpperRest, m_BitRest;
        Vector3[] m_FootRest = Array.Empty<Vector3>();
        bool[] m_InStep = Array.Empty<bool>();
        bool m_Stands;

        internal override float Fallen => m_Life?.Sink ?? 0f;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            if (m_Life == null) Begin(motion.Seed);
            FeelTheFeet();
            m_Life.Climb = motion.Climb;
            m_Life.Step(motion, dt);
            lean = Quaternion.Euler(m_Life.Pitch, 0f, m_Life.Roll);
            shift = m_Life.Shift;
            if (m_Stands && m_Life.Settled) return; // (off: it all stands)
            m_Stands = m_Life.Settled;

            var look = m_Life.Lamp;
            LampTurn.localRotation = Quaternion.Euler(0f, -look.Turn, 0f);
            LampLower.localRotation = m_LowerRest * Quaternion.Euler(0f, 0f, m_Life.LampLower);
            LampUpper.localRotation = m_UpperRest * Quaternion.Euler(0f, 0f, m_Life.LampUpper);
            // (the shade keeps its own way however the links under it lie)
            Lamp.localRotation = Quaternion.Inverse(LampTurn.localRotation * LampLower.localRotation * LampUpper.localRotation)
                * Quaternion.Euler(look.Down - ToolboxLife.Rest.Down, -look.Left, 0f);
            ArmUpper.localRotation = Quaternion.Euler(m_Life.ArmUpper, 0f, 0f);
            ArmLower.localRotation = Quaternion.Euler(m_Life.ArmLower, 0f, 0f);
            Driver.localRotation = Quaternion.Euler(m_Life.Driver, 0f, 0f);
            Bit.localRotation = m_BitRest * Quaternion.Euler(0f, 0f, m_Life.Bit);
            Lid.localRotation = Quaternion.Euler(m_Life.Lid, 0f, 0f);
        }

        void Begin(float seed)
        {
            m_Life = new ToolboxLife(seed);
            m_Legs = GetComponent<ProceduralLegs>();
            (m_LowerRest, m_UpperRest, m_BitRest) = (LampLower.localRotation, LampUpper.localRotation, Bit.localRotation);
            m_FootRest = Array.ConvertAll(m_Legs.Legs, leg => leg.RestFoot);
            m_InStep = new bool[m_FootRest.Length];
        }

        /// <summary>Where its feet stand or step to, and which have just come down.</summary>
        void FeelTheFeet()
        {
            for (int i = 0; i < m_FootRest.Length; i++)
            {
                var leg = m_Legs.Legs[i];
                if (leg.Ready) m_Life.Stands(i, transform.InverseTransformPoint(leg.Stepping ? leg.To : leg.Planted));
                if (m_InStep[i] && !leg.Stepping) m_Life.Landed(i);
                m_InStep[i] = leg.Stepping;
                var rest = m_FootRest[i];
                leg.RestFoot = rest + new Vector3(rest.x, 0f, rest.z).normalized * m_Life.Splay;
            }
        }
    }
}
