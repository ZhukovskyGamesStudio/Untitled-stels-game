using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the exterminator, a gas stove in a gas mask (Tools/Blender/exterminators): <see cref="StovePressure"/> works
    /// out what its pressure does to every part, here they are put. The cloud itself is the game's (<see cref="HazardView"/>).
    /// </summary>
    public class StoveBody : MachineBody
    {
        [Tooltip("The wheels, each a pivot at its hub with the axle along X, in the order of StovePressure.Wheels.")]
        [SerializeField] internal Transform[] Wheels = new Transform[4];
        [Tooltip("The gas mask on its ball joint, and the oven's door on its hinge at the bottom (opens about its X).")]
        [SerializeField] internal Transform Mask, Door;
        [Tooltip("The burners' caps: hop and tilt.")]
        [SerializeField] internal Transform[] Caps = new Transform[4];
        [Tooltip("The gauges' needles: turn about their Z.")]
        [SerializeField] internal Transform[] Needles = new Transform[2];
        [Tooltip("The hoses at their roots: its right one, its left one.")]
        [SerializeField] internal Transform[] Hoses = new Transform[2];

        StovePressure m_Pressure;
        Vector3[] m_CapRest;

        internal StovePressure Pressure => m_Pressure;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            if (m_Pressure == null)
            {
                m_Pressure = new StovePressure(motion.Seed);
                m_CapRest = System.Array.ConvertAll(Caps, c => c.localPosition);
            }
            var p = m_Pressure;
            bool stood = p.Still;
            p.Step(motion, dt);
            lean = Quaternion.Euler(p.Pitch, 0f, p.Lean);
            shift = p.Shift;
            if (stood && p.Still) return; // (off: it all stands)
            for (int i = 0; i < Wheels.Length; i++) Wheels[i].localRotation = Quaternion.Euler(p.Rolled[i], 0f, 0f);
            Mask.localRotation = Quaternion.Euler(p.Mask.x, p.Mask.y, 0f);
            Door.localRotation = Quaternion.Euler(p.Door, 0f, 0f);
            for (int i = 0; i < Caps.Length; i++)
            {
                float hop = p.Hops[i], way = p.HopWays[i] * Mathf.Deg2Rad;
                Caps[i].localPosition = m_CapRest[i] + Vector3.up * hop;
                Caps[i].localRotation = Quaternion.AngleAxis(StovePressure.MaxTilt * hop / StovePressure.MaxHop, new Vector3(Mathf.Cos(way), 0f, Mathf.Sin(way)));
            }
            for (int i = 0; i < Needles.Length; i++) Needles[i].localRotation = Quaternion.Euler(0f, 0f, p.NeedleTurn(i));
            for (int i = 0; i < Hoses.Length; i++) Hoses[i].localRotation = Quaternion.Euler(p.Hoses[i].x, 0f, p.Hoses[i].y);
        }
    }
}
