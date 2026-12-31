using System;
using Stealth.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A row of the main menu's "friends in game" list: who, how many players, and a join button.</summary>
    public class FriendLobbyRowView : MonoBehaviour
    {
        [SerializeField] internal Text Label;
        [SerializeField] internal Button Join;

        ulong m_Lobby;
        Action<ulong> m_OnJoin;
        // what the label was written from: the menu sets the rows every frame, the words are made again only on a change
        string m_Name;
        int m_Players = -1, m_Max = -1, m_Loc = -1;
        bool m_Compatible, m_Locked;

        void Awake() => Join.onClick.AddListener(() => m_OnJoin?.Invoke(m_Lobby));

        public void Set(FriendLobby lobby, Action<ulong> onJoin)
        {
            m_Lobby = lobby.LobbyId;
            m_OnJoin = onJoin;
            if (m_Loc != Loc.Version || !string.Equals(m_Name, lobby.FriendName) || m_Players != lobby.Players || m_Max != lobby.MaxPlayers || m_Compatible != lobby.Compatible || m_Locked != lobby.Locked)
            {
                (m_Loc, m_Name, m_Players, m_Max, m_Compatible, m_Locked) = (Loc.Version, lobby.FriendName, lobby.Players, lobby.MaxPlayers, lobby.Compatible, lobby.Locked);
                Label.text = Describe(lobby);
            }
            Ui.Show(Join, lobby.CanJoin); // the label says why not
        }

        /// <summary>"Sasha · 2/6", with the reason when joining is impossible (pure).</summary>
        public static string Describe(FriendLobby l)
        {
            string count = l.MaxPlayers > 0 ? $" · {l.Players}/{l.MaxPlayers}" : "";
            string why = !l.Compatible ? " · " + Loc.T("friends.other_version") : l.Locked ? " · " + Loc.T("friends.started") : l.IsFull ? " · " + Loc.T("friends.full") : "";
            return $"{l.FriendName}{count}{why}";
        }
    }
}
