using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A newcomer's seat by the camp's campfire (prefab Level/Sewer/Camp/CampSeat, put by <see cref="SewerLocation"/> at
    /// <see cref="CampPlan.Seat"/>): a low keg that stands there while a player who has this seat
    /// (<see cref="CampPlan.SeatOf"/>) is in the session, their name painted on its side toward the fire. A player picking
    /// their look sits on it (<see cref="PlayerController.Choosing"/>); after that it stays theirs.
    /// </summary>
    public class CampSeat : MonoBehaviour
    {
        [Tooltip("The keg (and its collider): shown while the seat's player is here.")]
        public GameObject Body;
        [Tooltip("The name painted on its side, toward the fire.")]
        [SerializeField] internal Text Name;

        int m_Seat;
        string m_Shown;
        bool m_Set; // (an empty seat shows null: m_Shown alone cannot tell it from never shown)

        /// <summary>Sets up the seat as the <paramref name="seat"/>-th round the fire.</summary>
        public void Setup(int seat)
        {
            m_Seat = seat;
            m_Shown = null;
            m_Set = false;
            Show(null);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CampSeat.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            PlayerController owner = null;
            foreach (var p in PlayerController.All)
                if (p != null && p.IsSpawned && CampPlan.SeatOf(p.ClientId) == m_Seat) { owner = p; break; }
            Show(owner != null ? owner.Nick : null);
        }

        void Show(string nick)
        {
            if (m_Set && nick == m_Shown) return;
            m_Set = true;
            m_Shown = nick;
            if (Body != null) Body.SetActive(nick != null);
            if (Name != null) Name.text = nick ?? "";
        }
    }
}
