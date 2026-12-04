using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A person who lives down here (prefab Level/Sewer/Camp/CampPerson: only its body's capsule): a resident or a keeper of
    /// the camp of survivors, a stall's keeper in a sewer — dressed as a person of the character editor (<see cref="People.Make"/>),
    /// standing in its Idle (or squatting at a fire), its head turned to the nearest player who comes near
    /// (<see cref="CampResidentRules.HeadTurn"/>).
    /// </summary>
    public class Resident : MonoBehaviour
    {
        HumanRig m_Rig;
        Vector2 m_Head;
        bool m_Crouch;

        /// <summary>The person now under it (null: none, or no rig in the style).</summary>
        public HumanRig Rig => m_Rig;

        /// <summary>Dresses it as <paramref name="look"/> in slot <paramref name="slot"/>'s colours (again: the old person goes).</summary>
        public void Dress(HumanLook look, int slot, bool crouch = false)
        {
            if (m_Rig != null) Destroy(m_Rig.gameObject);
            m_Rig = People.Make(look, transform, slot);
            m_Crouch = crouch;
            m_Head = Vector2.zero;
        }

        void Update()
        {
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
            m_Rig.Pose(0f, m_Crouch, false, m_Head.y, yaw: m_Head.x);
        }
    }
}
