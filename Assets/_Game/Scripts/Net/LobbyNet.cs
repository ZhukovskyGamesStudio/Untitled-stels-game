using System.Text;
using Stealth.Game;
using Stealth.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Stealth.Net
{
    /// <summary>
    /// The lobby over the network (<see cref="LobbyState"/> decides, this carries it): the host lets each connection in or
    /// refuses it with a reason (Netcode's connection approval), and sends the lobby to everyone in it by a reliable named
    /// message "stealth.lobby" on every change. While the lobby is open nobody has a player; the run's start makes them
    /// (<see cref="GameNetwork"/>), whoever comes back later gets theirs as they are let in.
    /// </summary>
    public sealed class LobbyNet
    {
        const string Message = "stealth.lobby";

        readonly NetworkManager m_Manager;
        /// <summary>Who a connection is by the transport's own word (Steam), or null: only its own word is known.</summary>
        System.Func<ulong, string> m_Vouched;
        int m_Sent = -1;

        /// <summary>The lobby this peer is in, or was last: the host's own, a client's copy; null — none, or not told yet.</summary>
        public LobbyState State { get; private set; }

        /// <summary>Builds must match to play together; empty in the editor, which joins anything.</summary>
        static string Build => Application.buildGUID;

        public LobbyNet(NetworkManager manager)
        {
            m_Manager = manager;
            manager.NetworkConfig.ConnectionApproval = true; // (on every peer: a client sends who it is only then)
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientStarted += Register;
            manager.OnClientConnectedCallback += id => { if (manager.IsServer) m_Sent = -1; }; // (a newcomer must hear of it)
        }

        void Register()
        {
            if (m_Manager.IsServer) return;
            m_Manager.CustomMessagingManager.UnregisterNamedMessageHandler(Message);
            m_Manager.CustomMessagingManager.RegisterNamedMessageHandler(Message, OnMessage);
        }

        /// <summary>Before hosting: a new lobby, empty until the host itself is let in, or a saved run's with its team.</summary>
        public void BeginHost(string id, string name, RunSave saved, System.Func<ulong, string> vouched)
        {
            Introduce(id, name);
            m_Vouched = vouched;
            m_Sent = -1;
            State = saved != null ? LobbyState.Continue(saved) : new LobbyState { Open = DevFlags.SkipLobby };
        }

        /// <summary>Before joining: what the host is told of us.</summary>
        public void BeginClient(string id, string name)
        {
            Introduce(id, name);
            State = null;
        }

        void Introduce(string id, string name) => m_Manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes($"{Build}\n{id}\n{name}");

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            if (State == null || m_Manager.ShutdownInProgress) return; // (refused: the host is leaving)
            var told = Encoding.UTF8.GetString(request.Payload ?? System.Array.Empty<byte>()).Split('\n');
            string Told(int i) => i < told.Length ? told[i] : "";
            ulong client = request.ClientNetworkId;
            string vouched = client == NetworkManager.ServerClientId ? null : m_Vouched?.Invoke(client);
            var verdict = State.Join(client, vouched ?? Told(1), Told(2), Told(0), Build, m_Vouched != null, out var stale);
            // their old connection still hangs: its player goes first, so that this one finds the backpack and the spot kept
            if (stale is { } old) m_Manager.DisconnectClient(old);
            response.Approved = verdict == JoinVerdict.Welcome;
            response.CreatePlayerObject = response.Approved && State.Started;
            if (response.Approved) return;
            response.Reason = LobbyState.RefusalKey(verdict);
            Debug.Log($"[Net] {Told(2)} is not let in: {verdict}");
        }

        /// <summary>Host: a connection is gone.</summary>
        public void Left(ulong client) => State?.Left(client);

        /// <summary>Host: which of the team's places a connection has.</summary>
        public int SlotOf(ulong client) => State?.Of(client)?.Slot ?? PlayerController.SlotFor(client);

        /// <summary>Host, every frame: the lobby to everyone in it, when it changed.</summary>
        public void Tick()
        {
            if (State == null || !m_Manager.IsServer || m_Manager.ShutdownInProgress || m_Sent == State.Version) return;
            m_Sent = State.Version;
            string packed = State.Pack();
            using var writer = new FastBufferWriter(FastBufferWriter.GetWriteSize(packed), Allocator.Temp);
            writer.WriteValueSafe(packed);
            foreach (ulong client in m_Manager.ConnectedClientsIds)
                if (client != NetworkManager.ServerClientId)
                    m_Manager.CustomMessagingManager.SendNamedMessage(Message, client, writer, NetworkDelivery.ReliableFragmentedSequenced);
        }

        void OnMessage(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out string packed);
            State = LobbyState.Unpack(packed) ?? State;
        }
    }
}
