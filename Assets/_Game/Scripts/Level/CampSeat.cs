using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A player's bed in the bunker's bunkroom (prefab Level/Sewer/Bunker/BunkerSeat, put by <see cref="SewerLocation"/> at
    /// <see cref="CampPlan.Beds"/>): a pre-war steel bed, always there; while the player who has it (<see cref="CampPlan.SeatOf"/>)
    /// is in the session it is made up (<see cref="Body"/>) with their name on a strip of tape on its front rail, otherwise
    /// its blanket lies folded (<see cref="Folded"/>). A player picking their look sits on its edge
    /// (<see cref="PlayerController.Choosing"/>, <see cref="CampPlan.Seat"/>); they come in and get up in front of it.
    /// </summary>
    public class CampSeat : MonoBehaviour
    {
        [Tooltip("The made-up bedding: shown while the bed's player is here.")]
        public GameObject Body;
        [Tooltip("The folded blanket on the bare mattress: shown while nobody has the bed.")]
        [SerializeField] internal GameObject Folded;
        [Tooltip("The bed's looks: the n-th bed shows look n (of as many as there are).")]
        [SerializeField] internal GameObject[] Looks = System.Array.Empty<GameObject>();
        [Tooltip("Each look's name on its tape, in Looks' order.")]
        [SerializeField] internal Text[] Names = System.Array.Empty<Text>();

        Text m_Name;

        int m_Seat;
        string m_Shown;
        bool m_Set; // (an empty seat shows null: m_Shown alone cannot tell it from never shown)

        /// <summary>Sets up the bed as the <paramref name="seat"/>-th (<see cref="CampPlan.Beds"/>).</summary>
        public void Setup(int seat)
        {
            m_Seat = seat;
            int look = Looks.Length > 0 ? seat % Looks.Length : -1;
            for (int i = 0; i < Looks.Length; i++)
                if (Looks[i] != null) Looks[i].SetActive(i == look);
            m_Name = look >= 0 && look < Names.Length ? Names[look] : null;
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
            if (Folded != null) Folded.SetActive(nick == null);
            if (m_Name != null) m_Name.text = nick ?? "";
        }
    }
}
