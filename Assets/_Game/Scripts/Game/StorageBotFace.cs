using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Linus's face on his bones and lids, on every peer: what <see cref="MuleFace"/> says, laid over the take the animator
    /// has just posed (<see cref="StorageBotAnimator"/> calls it each frame he is drawn). Purely visual.
    /// </summary>
    public class StorageBotFace : MonoBehaviour
    {
        [Tooltip("His eyelids (blend shapes Half, Shut, Smile, Wide).")]
        [SerializeField] internal SkinnedMeshRenderer Lids;
        [Tooltip("The bone \"head\": the eyes and ears turn about its axes.")]
        [SerializeField] internal Transform Head;
        [Tooltip("The bones of the eyes and ears: left, right.")]
        [SerializeField] internal Transform EyeL, EyeR, EarL, EarR;

        MuleFace m_Face;
        Vector3 m_Up, m_Right;
        int m_Half = -1, m_Shut = -1, m_Smile = -1, m_Wide = -1;

        void Awake()
        {
            // (before the first take: the prefab stands at rest, its head level)
            if (Head == null) return;
            var level = Quaternion.Inverse(Head.rotation);
            m_Up = level * transform.up;
            m_Right = level * transform.right;
            if (Lids == null || Lids.sharedMesh == null) return;
            m_Half = Lids.sharedMesh.GetBlendShapeIndex("Half");
            m_Shut = Lids.sharedMesh.GetBlendShapeIndex("Shut");
            m_Smile = Lids.sharedMesh.GetBlendShapeIndex("Smile");
            m_Wide = Lids.sharedMesh.GetBlendShapeIndex("Wide");
        }

        /// <summary>His face this frame, over the pose of his take.</summary>
        /// <param name="player">The eyes of the player nearest him, or null.</param>
        /// <param name="sat">He sits waiting.</param>
        public void Show(float dt, MuleMood mood, Vector3? player, bool sat)
        {
            if (Head == null) return;
            var s = Tuning.Run.Mule;
            m_Face ??= new MuleFace(LevelRandom.Next(RandomChannel.Audio), s);
            Vector3 up = Head.rotation * m_Up, right = Head.rotation * m_Right;
            // (whether he sees him goes by his body, how far his eyes turn by his head: the takes turn it too)
            Vector2? look = player is Vector3 p && StorageBotRules.Sight(transform.forward, Head.position, p, s) != null
                ? StorageBotRules.FromHead(Vector3.Cross(right, up), up, p - Head.position) : null;
            m_Face.Step(dt, mood, look, sat && look != null, s);
            Weigh(m_Half, m_Face.Lids.Half);
            Weigh(m_Shut, m_Face.Lids.Shut);
            Weigh(m_Smile, m_Face.Lids.Smile);
            Weigh(m_Wide, m_Face.Lids.Wide);
            var eyes = Quaternion.AngleAxis(m_Face.Eyes.x, up) * Quaternion.AngleAxis(-m_Face.Eyes.y, right);
            Turn(EyeL, eyes);
            Turn(EyeR, eyes);
            var back = Quaternion.AngleAxis(-m_Face.EarsBack, right);
            Turn(EarL, Quaternion.AngleAxis(-m_Face.Flick.x, up) * back);
            Turn(EarR, Quaternion.AngleAxis(m_Face.Flick.y, up) * back);
        }

        static void Turn(Transform bone, Quaternion by)
        {
            if (bone != null) bone.rotation = by * bone.rotation;
        }

        void Weigh(int shape, float weight)
        {
            if (shape >= 0) Lids.SetBlendShapeWeight(shape, 100f * weight);
        }
    }
}
