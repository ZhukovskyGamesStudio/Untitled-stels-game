using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The thumper's body: a torn armchair hung on eight legs (<see cref="ProceduralLegs"/> walks them, the hips go with the
    /// model). It rides on them as <see cref="ArmchairSway"/> has it; every foot that comes down is felt.
    /// </summary>
    public sealed class ArmchairBody : MachineBody
    {
        ProceduralLegs m_Legs;
        ArmchairSway m_Sway;
        bool[] m_InStep;

        internal ArmchairSway Sway => m_Sway;

        internal override float Fallen => m_Sway?.Fallen ?? 0f;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            if (m_Sway == null)
            {
                m_Sway = new ArmchairSway(motion.Seed);
                m_Legs = GetComponent<ProceduralLegs>();
                m_InStep = new bool[m_Legs.Legs.Length];
            }
            for (int i = 0; i < m_InStep.Length; i++)
            {
                var leg = m_Legs.Legs[i];
                if (m_InStep[i] && !leg.Stepping) m_Sway.Land(leg.RestFoot);
                m_InStep[i] = leg.Stepping;
            }
            m_Sway.Step(motion, dt);
            // (the same as the animator set from the pose, but it does not vanish with a blow that is dropped)
            if (m_Sway.Tuck > 0f || m_Legs.Tuck > 0f) m_Legs.Tuck = m_Sway.Tuck;
            lean = Quaternion.Euler(m_Sway.Pitch, 0f, m_Sway.Roll);
            shift = m_Sway.Shift;
        }
    }
}
