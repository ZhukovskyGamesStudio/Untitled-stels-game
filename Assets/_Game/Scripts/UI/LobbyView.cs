using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The lobby of a run, new or saved (a page of prefab UI/Menu): the team by its places, what the host chose — the others see it and
    /// cannot touch it — and the host's button that starts the run and locks the team.
    /// </summary>
    public class LobbyView : MonoBehaviour
    {
        [Tooltip("One per place of the team (LobbyState.MaxPlayers), in order.")]
        [SerializeField] internal Text[] Places = new Text[0];
        [Tooltip("Steps through the difficulties (RunTerms.Difficulties); its label names the current one.")]
        [SerializeField] internal Button Difficulty;
        [Tooltip("Steps through the run's lengths (RunTerms.Lengths); its label says how many houses.")]
        [SerializeField] internal Button Length;
        [Tooltip("The arachnophobia mode (RunTerms.NoSpiders).")]
        [SerializeField] internal Toggle NoSpiders;
        [Tooltip("Connecting, or that the host is the one who starts.")]
        [SerializeField] internal Text Status;
        [SerializeField] internal Button StartRun;
        [SerializeField] internal Button Invite;
        [SerializeField] internal Button Settings;
        [SerializeField] internal Button Leave;

        Text m_DifficultyLabel, m_LengthLabel;
        // what the page was written from: it is asked every frame, the words are made again only on a change
        LobbyState m_Shown;
        int m_Version = -1, m_Loc = -1;

        void Awake()
        {
            m_DifficultyLabel = Difficulty.GetComponentInChildren<Text>();
            Difficulty.onClick.AddListener(() => Choose(t => { t.Difficulty = RunTerms.Next(t.Difficulty); return t; }));
            m_LengthLabel = Length.GetComponentInChildren<Text>();
            Length.onClick.AddListener(() => Choose(t => { t.Length = RunTerms.Next(t.Length); return t; }));
            NoSpiders.onValueChanged.AddListener(on => Choose(t => { t.NoSpiders = on; return t; }));
            StartRun.onClick.AddListener(() => Session.Launcher.StartRun());
            Invite.onClick.AddListener(() => Session.Launcher.InviteFriends());
            Leave.onClick.AddListener(() => Session.Launcher.Leave());
        }

        static void Choose(System.Func<RunTerms, RunTerms> change)
        {
            var net = Session.Launcher;
            if (net?.Lobby != null) net.SetTerms(change(net.Lobby.Terms));
        }

        /// <summary>The lobby as it is now (null: not told of it yet — connecting).</summary>
        public void Show(ISessionLauncher net)
        {
            var lobby = net.Lobby;
            bool host = net.IsHost && lobby != null;
            Difficulty.interactable = Length.interactable = NoSpiders.interactable = host && lobby.FromHouse == 0; // (a saved run keeps the terms it was started with)
            Ui.Show(StartRun, host);
            Ui.Show(Invite, net.CanInviteFriends);
            string status = lobby == null ? net.Status : StatusOf(lobby, host);
            Ui.Show(Status, !string.IsNullOrEmpty(status));
            if (!string.IsNullOrEmpty(status) && Status.text != status) Status.text = status;

            int version = lobby != null ? lobby.Version : -1;
            if (m_Shown == lobby && m_Version == version && m_Loc == Loc.Version) return;
            (m_Shown, m_Version, m_Loc) = (lobby, version, Loc.Version);
            for (int i = 0; i < Places.Length; i++) Ui.Set(Places[i], Loc.T(lobby is { Locked: true } ? "lobby.closed" : "lobby.free"), UiPalette.EtchFaint);
            if (lobby != null)
                foreach (var m in lobby.Members)
                    if (m.Slot >= 0 && m.Slot < Places.Length)
                        Ui.Set(Places[m.Slot], PlaceText(m), m.Here ? UiPalette.EtchOf(PlayerLooks.TeamColor(m.Slot)) : UiPalette.EtchFaint);
            var terms = lobby != null ? lobby.Terms : default;
            m_DifficultyLabel.text = Loc.F("lobby.difficulty", Loc.T(RunTerms.NameKey(terms.Difficulty)));
            m_LengthLabel.text = Loc.F("lobby.length", Tuning.Run.Rules.HousesOf(terms.Length));
            NoSpiders.SetIsOnWithoutNotify(terms.NoSpiders);
        }

        /// <summary>A member's line: the name, and which of them is the host or not here yet.</summary>
        internal static string PlaceText(LobbyMember m) => m.IsHost ? Loc.F("lobby.host", m.Name) : m.Here ? m.Name : Loc.F("lobby.away", m.Name);

        /// <summary>The line over the start: the house a saved run goes on from, or who starts (empty: nothing to say).</summary>
        internal static string StatusOf(LobbyState lobby, bool host) =>
            lobby.FromHouse > 0 ? Loc.F("lobby.from_house", lobby.FromHouse) : host ? null : Loc.T("lobby.host_starts");
    }
}
