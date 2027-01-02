using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// Both hands over an edge above the head while the body pulls itself up by it (<see cref="BodyPose.PullUp"/>): the palms on
    /// its top, the fingers on along the way in. The hands stay there as the body rises past them: the elbows bend, then go up
    /// over the edge.
    /// </summary>
    public sealed class HumanRigEdge
    {
        readonly HumanRig m_Rig;

        internal HumanRigEdge(HumanRig owner)
        {
            m_Rig = owner;
        }

        Vector3 m_Left, m_Right, m_Way;
        bool m_On;
        float m_Weight;

        /// <summary>The hands to the edge this frame (world points on its top), the body going over it along <paramref name="way"/>.</summary>
        public void Hold(Vector3 left, Vector3 right, Vector3 way) => (m_Left, m_Right, m_Way, m_On) = (left, right, way, true);

        public void LetGo() => m_On = false;

        /// <summary>How fast the hands go to the edge and come off it, per second.</summary>
        const float Rate = 9f;
        /// <summary>The fingertips this far in past the edge, metres.</summary>
        const float FingersIn = 0.05f;

        /// <summary>After the animation: the arms to the edge.</summary>
        internal void Arms(float dt)
        {
            m_Weight = Mathf.MoveTowards(m_Weight, m_On ? 1f : 0f, dt * Rate);
            if (m_Weight <= 0f) return;
            m_Rig.BindBones();
            float size = m_Rig.m_Size;
            void Hand(bool left, Transform upper, Transform fore, Transform hand, Vector3 at)
            {
                if (upper == null || fore == null || hand == null || !m_Rig.Fingers.Axes(left, out var alongLocal, out var palmLocal)) return;
                var turn = HandContact.Turn(alongLocal, palmLocal, m_Way, Vector3.down);
                var wrist = HandContact.Wrist(at + m_Way * FingersIn, turn, m_Rig.Fingers.BarOnPalm(left) * size);
                var side = Vector3.Cross(Vector3.up, m_Way) * (left ? -1f : 1f);
                // (the elbows out and back: under the edge as the body hangs, over it as it presses itself up)
                var elbow = (upper.position + wrist) * 0.5f + side * (0.35f * size) - m_Way * (0.25f * size);
                var take = hand.rotation;
                m_Rig.StretchTo(left, wrist, m_Weight);
                LimbIK.Reach(upper, fore, hand, wrist, elbow, m_Weight);
                hand.rotation = Quaternion.Slerp(take, turn, m_Weight);
            }
            Hand(true, m_Rig.m_UpperArmL, m_Rig.m_ForearmL, m_Rig.m_HandL, m_Left);
            Hand(false, m_Rig.m_UpperArmR, m_Rig.m_ForearmR, m_Rig.HandR, m_Right);
        }
    }
}
