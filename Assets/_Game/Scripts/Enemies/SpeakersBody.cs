using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the banshee, a sheaf of loudspeaker horns over a skirt of tarpaulin (Tools/Blender/banshees): puts its parts where
    /// <see cref="BansheeWail"/> has them.
    /// </summary>
    public class SpeakersBody : MachineBody
    {
        [Tooltip("The head, a pivot on the neck's string of insulators; the horns, the lamp, the hair and the torn horn are its children.")]
        [SerializeField] internal Transform Head;
        [Tooltip("The eight horns, each a pivot at its neck, square to the robot.")]
        [SerializeField] internal Transform[] Horns = new Transform[BansheeWail.Horns];
        [Tooltip("What hangs from the head: the cables down her back, the torn horn on its wire — pivots at their upper ends.")]
        [SerializeField] internal Transform Hair, Hung;
        [Tooltip("The skirt's lengths — right, front, left, back — each a pivot at the waist.")]
        [SerializeField] internal Transform[] Skirt = new Transform[BansheeWail.Lengths];
        [Tooltip("The arms, her left first, each a child of the one before: pivots at the shoulder, the elbow and the wrist.")]
        [SerializeField] internal Transform[] Uppers = new Transform[2], Lowers = new Transform[2], Hands = new Transform[2];
        [Tooltip("The fingers of each hand, a pivot at the knuckles whose Z is the line they close about.")]
        [SerializeField] internal Transform[] Fingers = new Transform[2];

        BansheeWail m_Wail;
        readonly Vector3[] m_HornRest = new Vector3[BansheeWail.Horns];
        readonly Quaternion[] m_FingersRest = new Quaternion[2];
        bool m_Lies;

        internal override float Fallen => m_Wail?.Fallen ?? 0f;

        internal override void Move(in MachineMotion motion, float dt, out Quaternion lean, out Vector3 shift)
        {
            if (m_Wail == null) Wake(motion.Seed);
            m_Wail.Step(motion, dt);
            lean = Quaternion.Euler(m_Wail.Pitch, 0f, m_Wail.Roll);
            shift = m_Wail.Shift;
            if (m_Lies && m_Wail.Settled) return; // (off: it all lies)
            m_Lies = m_Wail.Settled;
            var head = Quaternion.Euler(m_Wail.HeadPitch, 0f, m_Wail.HeadTilt);
            Head.localRotation = head;
            for (int k = 0; k < Horns.Length; k++)
                Horns[k].SetLocalPositionAndRotation(m_HornRest[k] + m_Wail.HornShift(k), m_Wail.HornTurn(k));
            var plumb = Quaternion.Inverse(head);
            Hair.localRotation = plumb * BansheeWail.Swinging(m_Wail.Hair);
            Hung.localRotation = plumb * BansheeWail.Swinging(m_Wail.Hung);
            for (int n = 0; n < Skirt.Length; n++) Skirt[n].localRotation = BansheeWail.Swinging(m_Wail.Cloth(n));
            for (int i = 0; i < 2; i++)
            {
                var arm = m_Wail.Arm(i);
                float side = i == 0 ? -1f : 1f; // (spread: her left arm to her left)
                Uppers[i].localRotation = Quaternion.Euler(-arm.x, 0f, side * arm.y);
                Lowers[i].localRotation = Quaternion.Euler(-arm.w, 0f, side * arm.z);
                Hands[i].localRotation = Quaternion.Euler(-m_Wail.Wrist(i), 0f, 0f);
                Fingers[i].localRotation = m_FingersRest[i] * Quaternion.Euler(0f, 0f, -m_Wail.Curl(i));
            }
        }

        void Wake(float seed)
        {
            m_Wail = new BansheeWail(seed);
            for (int k = 0; k < Horns.Length; k++) m_HornRest[k] = Horns[k].localPosition;
            for (int i = 0; i < 2; i++) m_FingersRest[i] = Fingers[i].localRotation;
        }
    }
}
