using System.Collections.Generic;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Stealth.Net
{
    /// <summary>
    /// Entry point for starting / stopping a session and the bridge between Netcode and the game:
    /// registers <see cref="Session.Backend"/> (NGO) and <see cref="Session.Launcher"/> (this) on start.
    /// Steam: real online play with friends. Local: UDP on 127.0.0.1 / LAN for testing two instances on one PC.
    /// </summary>
    public class GameNetwork : MonoBehaviour, ISessionLauncher
    {
        public static GameNetwork Instance { get; private set; }

        [SerializeField] internal NetworkManager Manager;
        [SerializeField] internal UnityTransport LocalTransport;
        [SerializeField] internal SteamNetworkingTransport SteamTransport;
        [SerializeField] internal GameObject SessionPrefab;
        [SerializeField] internal Camera MenuCamera;
        [SerializeField] internal ushort LocalPort = 7777;

        public string Status { get; private set; } = "";
        public bool IsRunning => Manager != null && (Manager.IsServer || Manager.IsClient);
        public bool UsingSteam { get; private set; }

        void BindContent(Stealth.Game.GameRoot root)
        {
            if (root.Session != null) SessionPrefab = root.Session;
            if (root.Player != null) Manager.NetworkConfig.PlayerPrefab = root.Player;
            if (root.NetworkPrefabs is NetworkPrefabsList list && !Manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(list))
                Manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            if (SessionPrefab == null) Debug.LogError("[Net] no session prefab in the game's content root");
        }

        void Awake()
        {
            Instance = this;
            // the session, the player and every networked prefab come from the game's content root (P27: the scene
            // links to none of them), once Boot has it in — a session asked for before that waits (OnceLoaded)
            Stealth.Game.Boot.WhenReady(BindContent);
            // -port N: another local UDP port (several test windows hosting at once must not share one)
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-port");
            if (i >= 0 && i + 1 < args.Length && ushort.TryParse(args[i + 1], out var port)) LocalPort = port;
            Session.Backend = new NgoSessionBackend(Manager);
            Session.Launcher = this;
            PlayerController.LocalChanged.Listen(OnLocalPlayerChanged);
            Application.runInBackground = true;
            if (QualitySettings.vSyncCount == 0) Application.targetFrameRate = 144;
            Manager.OnClientDisconnectCallback += OnClientDisconnect;
            VoiceNet.Attach(Manager);
            Manager.OnClientConnectedCallback += id =>
            {
                if (id != Manager.LocalClientId) return;
                SetStatus("");
                m_Rejoins = 0; // (in again: a later drop may rejoin as many times anew)
            };
        }

        void OnDestroy()
        {
            Stealth.Game.Boot.Forget(BindContent);
            PlayerController.LocalChanged.Unlisten(OnLocalPlayerChanged);
            if (Session.Launcher == (ISessionLauncher)this) Session.Launcher = null;
            if (Instance == this) Session.Backend = null;
        }

        System.Action m_Asked;

        /// <summary>
        /// Starts or joins a session once the game's content is in (the menu comes up before it): at once if it is, else the
        /// menu says it is loading and the last one asked for starts then.
        /// </summary>
        public void OnceLoaded(System.Action start)
        {
            m_Asked = start;
            if (Stealth.Game.Boot.Root == null)
            {
                SetStatus(Loc.T("boot.loading"));
                Stealth.Game.Boot.Hurry();
            }
            Stealth.Game.Boot.WhenReady(_ =>
            {
                var asked = m_Asked;
                m_Asked = null;
                if (this != null) asked?.Invoke();
            });
        }

        void OnLocalPlayerChanged(bool present) => ShowMenuCamera(!present);

        public void SetStatus(string status)
        {
            Status = status;
            if (!string.IsNullOrEmpty(status)) Debug.Log("[Net] " + status);
        }

        public void StartHostSteam()
        {
            UsingSteam = true;
            Manager.NetworkConfig.NetworkTransport = SteamTransport;
            if (Manager.StartHost()) OnHostStarted();
            else SetStatus(Loc.T("net.host_steam_failed"));
        }

        public void StartClientSteam(ulong hostSteamId)
        {
            UsingSteam = true;
            SteamTransport.ConnectToSteamId = hostSteamId;
            Manager.NetworkConfig.NetworkTransport = SteamTransport;
            SetStatus(Loc.T("net.connecting_steam"));
            if (!Manager.StartClient()) SetStatus(Loc.T("net.connect_failed"));
        }

        public void StartHostLocal()
        {
            UsingSteam = false;
            LocalTransport.SetConnectionData(true, "127.0.0.1", LocalPort, "0.0.0.0"); // (true: NGO itself reads -port/-ip from the command line and would override what we pass — a -port window then joined its own port)
            Manager.NetworkConfig.NetworkTransport = LocalTransport;
            if (Manager.StartHost()) OnHostStarted();
            else SetStatus(Loc.F("net.port_failed", LocalPort));
        }

        public void StartClientLocal(string address)
        {
            UsingSteam = false;
            // "address:port" joins a host on another port (a window that hosted on its own port joining another, the autopilot "switch")
            string host = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            ushort port = LocalPort;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon && ushort.TryParse(host.Substring(colon + 1), out var given)) { port = given; host = host.Substring(0, colon); }
            LocalTransport.SetConnectionData(true, host, port);
            Manager.NetworkConfig.NetworkTransport = LocalTransport;
            SetStatus(Loc.F("net.connecting", host, port));
            if (!Manager.StartClient()) SetStatus(Loc.T("net.connect_failed"));
        }

        void OnHostStarted()
        {
            SetStatus("");
            var session = Instantiate(SessionPrefab);
            session.GetComponent<NetworkObject>().Spawn();
        }

        public void Leave()
        {
            m_Asked = null;
            if (m_Rejoin != null) StopCoroutine(m_Rejoin);
            m_Rejoin = null;
            Manager.Shutdown();
            if (SteamLobby.Instance != null) SteamLobby.Instance.Leave();
            ActiveLevel.Clear();
            ShowMenuCamera(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnClientDisconnect(ulong clientId)
        {
            if (Manager.IsServer || clientId != Manager.LocalClientId) return;
            // We were disconnected from the host.
            if (!string.IsNullOrEmpty(Manager.DisconnectReason)) Debug.Log($"[Net] Disconnected: {Manager.DisconnectReason}");
            ulong lobby = SteamLobby.Instance != null ? SteamLobby.Instance.LobbyId : 0;
            bool rejoin = UsingSteam && SteamTransport.LostStream && lobby != 0 && m_Rejoins < MaxRejoins;
            SetStatus(Loc.T(rejoin ? "net.rejoining" : "net.lost")); // (the transport's own reason is for the log)
            Leave();
            if (!rejoin) return;
            m_Rejoins++;
            m_Rejoin = StartCoroutine(Rejoin(lobby));
        }

        /// <summary>Joins dropped in a row without getting in again: then the player is left in the menu.</summary>
        const int MaxRejoins = 3;

        /// <summary>A moment for the host to let the dropped connection go (it keeps the backpack: GameReconnects).</summary>
        const float RejoinDelay = 2f;

        int m_Rejoins;
        Coroutine m_Rejoin;

        /// <summary>
        /// The connection to the host was lost, not closed by it (a timeout, a broken reliable stream): the same lobby is
        /// joined again, and the host gives the backpack and the spot back — before, the client stayed out of step until
        /// the player left and joined by hand.
        /// </summary>
        System.Collections.IEnumerator Rejoin(ulong lobby)
        {
            yield return new WaitForSecondsRealtime(RejoinDelay);
            m_Rejoin = null;
            if (IsRunning || SteamLobby.Instance == null) yield break;
            Debug.Log($"[Net] the connection was lost: joining lobby {lobby} again ({m_Rejoins}/{MaxRejoins})");
            SteamLobby.Instance.JoinLobby(lobby);
        }

        public void ShowMenuCamera(bool show)
        {
            if (MenuCamera != null) MenuCamera.gameObject.SetActive(show);
        }

        void OnApplicationQuit()
        {
            if (IsRunning) Manager.Shutdown();
        }

        // ------------------------------------------------------------------ ISessionLauncher (menu)

        ushort ISessionLauncher.LocalPort => LocalPort;
        bool ISessionLauncher.IsHost => Manager.IsHost;
        bool ISessionLauncher.SteamAvailable => SteamManager.Initialized;
        string ISessionLauncher.SteamStatus => SteamManager.Initialized ? Loc.F("net.steam_on", SteamManager.PersonaName) : Loc.T("net.steam_off"); // (the reason — SteamManager.Error — goes to the log, not to the player)
        string ISessionLauncher.LocalPlayerName => SteamManager.Initialized ? SteamManager.PersonaName : null;
        string ISessionLauncher.LocalPlayerId
        {
            get
            {
                if (SteamManager.Initialized) return "steam:" + Steamworks.SteamUser.GetSteamID().m_SteamID;
                const string key = "stealth.player_id";
                if (!Prefs.HasKey(key)) Prefs.SetString(key, System.Guid.NewGuid().ToString("N"));
                return "local:" + Prefs.GetString(key) + ":" + LocalPort; // two windows on one computer are two players
            }
        }
        bool ISessionLauncher.CanInviteFriends => UsingSteam && SteamLobby.Instance != null && SteamLobby.Instance.InLobby;

        IReadOnlyList<FriendLobby> ISessionLauncher.FriendLobbies =>
            SteamLobby.Instance != null ? SteamLobby.Instance.Friends.Lobbies : System.Array.Empty<FriendLobby>();

        void ISessionLauncher.HostSteam() => OnceLoaded(() => SteamLobby.Instance.HostLobby());
        void ISessionLauncher.RefreshFriendLobbies() => SteamLobby.Instance?.RefreshFriends();

        void ISessionLauncher.JoinFriendLobby(ulong lobbyId)
        {
            if (IsRunning) Leave();
            OnceLoaded(() => SteamLobby.Instance.JoinLobby(lobbyId));
        }
        void ISessionLauncher.HostLocal() => OnceLoaded(StartHostLocal);
        void ISessionLauncher.JoinLocal(string address) => OnceLoaded(() => StartClientLocal(address));
        void ISessionLauncher.InviteFriends() => SteamLobby.Instance.OpenInviteDialog();

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
        }
    }
}
