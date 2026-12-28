using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The tape recorder of the listener (Tools/Blender/listeners): its two reels wind by <see cref="RecorderReels"/>. The rest
    /// of the body — the legs, the head, the boom — is <see cref="TripodRig"/>'s beside it.
    /// </summary>
    public class RecorderBody : MachineBody
    {
        [Tooltip("The reels, each a pivot at its spindle, its Z out of the recorder's face: the full one it plays from, the thin one it plays to.")]
        [SerializeField] internal Transform ReelA, ReelB;

        RecorderReels m_Reels;
        Quaternion m_RestA, m_RestB;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            lean = Quaternion.identity; // (the rig holds the head)
            shift = Vector3.zero;
            if (m_Reels == null)
            {
                m_Reels = new RecorderReels(motion.Seed);
                (m_RestA, m_RestB) = (ReelA.localRotation, ReelB.localRotation);
            }
            m_Reels.Step(motion, dt);
            if (m_Reels.Still) return;
            // (the tape comes off the full reel's outer side downwards and up onto the thin one's: seen from the front both turn against the clock)
            ReelA.localRotation = m_RestA * Quaternion.Euler(0f, 0f, -m_Reels.TurnA);
            ReelB.localRotation = m_RestB * Quaternion.Euler(0f, 0f, -m_Reels.TurnB);
        }
    }
}
