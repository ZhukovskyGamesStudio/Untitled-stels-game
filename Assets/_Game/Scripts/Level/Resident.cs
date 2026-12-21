using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A person who lives down here (prefab Level/Sewer/Camp/CampPerson: only its body's capsule): a resident or a keeper of
    /// the camp of survivors, a stall's keeper in a sewer — dressed as a person of the character editor (<see cref="People.Make"/>),
    /// standing in its Idle (squatting at a fire, or sitting on a bench: its root on the bench's top), its head turned to the
    /// nearest player who comes near (<see cref="CampResidentRules.HeadTurn"/>); a rucksack on its back if it carries one.
    /// </summary>
    public class Resident : MonoBehaviour
    {
        [Tooltip("A rucksack (Level/Sewer/Camp/Backpack: its back at its origin's z 0, its bottom at y 0), hung on the chest of one who carries it.")]
        [SerializeField] internal GameObject Pack;

        /// <summary>A seated person's body under its seat's top (as in the car: PlayerController.ModelUnderSeat).</summary>
        const float UnderSeat = 0.85f;
        /// <summary>The rucksack behind the chest bone, and its bottom under the neck bone, metres (before the person's height).</summary>
        const float PackBehind = 0.115f, PackUnderNeck = 0.56f;

        HumanRig m_Rig;
        GameObject m_Pack;
        Vector2 m_Head;
        bool m_Crouch, m_Seated, m_PackPlaced;

        /// <summary>The person now under it (null: none, or no rig in the style).</summary>
        public HumanRig Rig => m_Rig;

        /// <summary>Dresses it as <paramref name="look"/> in slot <paramref name="slot"/>'s colours (again: the old person goes).</summary>
        public void Dress(HumanLook look, int slot, bool crouch = false, bool seated = false, bool pack = false)
        {
            if (m_Rig != null) Destroy(m_Rig.gameObject);
            m_Rig = People.Make(look, transform, slot);
            m_Crouch = crouch && !seated;
            m_Seated = seated;
            if (m_Rig != null && seated) m_Rig.transform.localPosition = Vector3.down * UnderSeat;
            m_Head = Vector2.zero;
            m_Pack = pack && Pack != null && m_Rig != null ? Instantiate(Pack, transform) : null;
            m_PackPlaced = false;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("Resident.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (m_Rig == null) return;
            var eyes = transform.position + Vector3.up * (1.6f * transform.lossyScale.y * (m_Crouch ? 0.65f : 1f));
            var want = Vector2.zero;
            float best = float.MaxValue;
            foreach (var player in PlayerController.All)
            {
                if (player == null) continue;
                var head = player.transform.position + Vector3.up * 1.6f;
                float d = (head - eyes).sqrMagnitude;
                if (d >= best) continue;
                var turn = CampResidentRules.HeadTurn(eyes, transform.rotation, head);
                if (turn == Vector2.zero) continue;
                best = d;
                want = turn;
            }
            m_Head = Vector2.MoveTowards(m_Head, want, CampResidentRules.TurnRate * Time.deltaTime);
            m_Rig.Pose(0f, m_Crouch, false, m_Head.y, m_Seated, yaw: m_Head.x);
        }

        // the rucksack, once the body stands in its pose: hung on the chest bone, behind it, its straps over the shoulders
        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("Resident.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            if (m_Pack == null || m_PackPlaced || m_Rig == null || m_Rig.Animator == null) return;
            var chest = m_Rig.Animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? m_Rig.Animator.GetBoneTransform(HumanBodyBones.Chest);
            var neck = m_Rig.Animator.GetBoneTransform(HumanBodyBones.Neck);
            if (chest == null || neck == null) return;
            float k = m_Rig.transform.lossyScale.y;
            var at = chest.position - transform.forward * (PackBehind * k);
            at.y = neck.position.y - PackUnderNeck * k;
            m_Pack.transform.SetParent(chest, true);
            m_Pack.transform.SetPositionAndRotation(at, transform.rotation);
            m_Pack.transform.localScale = Vector3.one * (k / chest.lossyScale.y);
            m_PackPlaced = true;
        }
    }
}
