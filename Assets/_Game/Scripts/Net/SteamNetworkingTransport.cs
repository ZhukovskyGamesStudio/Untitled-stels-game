using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Netcode;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Stealth.Net
{
    /// <summary>
    /// Netcode for GameObjects transport over Steam Networking Sockets (P2P through Valve relays, no port forwarding).
    /// The host listens on virtual port 0; clients connect to the host's SteamID taken from the lobby owner.
    /// NGO takes a transport's reliable delivery on trust: a reliable message Steam refuses (its send buffer full, a
    /// message over 512 KB) and the transport drops leaves the peers out of step for good, with no error on the client.
    /// So a long payload goes in pieces (<see cref="SteamFraming"/>), the send buffer is large, and a reliable send Steam
    /// still refuses closes the connection: the client drops out and joins again (<see cref="LostStream"/>).
    /// </summary>
    public class SteamNetworkingTransport : NetworkTransport
    {
        [Tooltip("SteamID of the host to connect to (set by SteamLobby before StartClient).")]
        [SerializeField] internal ulong ConnectToSteamId;

        public override ulong ServerClientId => 0;
        public override bool IsSupported => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>
        /// The client's connection was lost (a timeout, a reliable message refused on either side) rather than closed by
        /// the host: worth joining again at once. Reset when a connection starts.
        /// </summary>
        public bool LostStream { get; private set; }

        /// <summary>The end reason a peer closes with when its reliable stream broke (the other side then rejoins).</summary>
        internal const int StreamBrokenReason = 1001; // (k_ESteamNetConnectionEnd_App_Min + 1)

        /// <summary>Bytes Steam may hold unsent per connection (its default, 512 KB, filled up in a house's first seconds).</summary>
        internal const int SendBufferBytes = 32 * 1024 * 1024;

        /// <summary>
        /// Bytes a second Steam sends to a peer. Steam does not measure a link's bandwidth: it sends at its first guess
        /// clamped to [SendRateMin, SendRateMax] and never changes it, so both are set to this (Valve's advice). With only
        /// the maximum raised, the minimum's default 256 KB/s held every connection there: a burst queued up, and the
        /// client saw the house later and later until the player left to join again (playtest, 2026-12-17).
        /// </summary>
        internal const int SendRateBytes = 1024 * 1024; // 4x the old rate; five clients at the peak are about 40 Mbit/s of the host's upload

        /// <summary>The minimum and maximum send rate given to Steam: equal, so the rate is exactly <see cref="SendRateBytes"/>.</summary>
        internal static (int Min, int Max) SendRates => (SendRateBytes, SendRateBytes);

        /// <summary>Bytes received Steam may hold for us (our main thread can stall for seconds while a house is built).</summary>
        internal const int RecvBufferBytes = 32 * 1024 * 1024;

        readonly Queue<(NetworkEvent type, ulong clientId, ArraySegment<byte> data)> m_Events = new();

#if !DISABLESTEAMWORKS
        readonly Dictionary<ulong, HSteamNetConnection> m_ClientToConn = new();
        readonly Dictionary<HSteamNetConnection, ulong> m_ConnToClient = new();
        readonly List<ulong> m_ClientIds = new();
        readonly IntPtr[] m_Messages = new IntPtr[256];
        readonly Dictionary<ulong, SteamReassembly> m_Reassembly = new();
        byte[] m_SendBuffer = new byte[2048];
        byte[] m_ReceiveBuffer = new byte[2048];
        Callback<SteamNetConnectionStatusChangedCallback_t> m_StatusCallback;
        HSteamListenSocket m_Listen = HSteamListenSocket.Invalid;
        HSteamNetConnection m_ServerConn = HSteamNetConnection.Invalid;
        bool m_IsServer;
        ulong m_NextClientId = 1;

        public override void Initialize(NetworkManager networkManager = null)
        {
            m_Events.Clear();
            if (SteamManager.Initialized && m_StatusCallback == null)
                m_StatusCallback = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnConnectionStatusChanged);
        }

        public override bool StartServer()
        {
            if (!SteamManager.Initialized) { Debug.LogError("[SteamTransport] Steam is not initialized"); return false; }
            SteamNetworkingUtils.InitRelayNetworkAccess();
            m_IsServer = true;
            var options = Options(); // (inherited by the connections it accepts)
            m_Listen = SteamNetworkingSockets.CreateListenSocketP2P(0, options.Length, options);
            Debug.Log($"[SteamTransport] Listening as {SteamUser.GetSteamID()}");
            return m_Listen != HSteamListenSocket.Invalid;
        }

        public override bool StartClient()
        {
            if (!SteamManager.Initialized) { Debug.LogError("[SteamTransport] Steam is not initialized"); return false; }
            SteamNetworkingUtils.InitRelayNetworkAccess();
            m_IsServer = false;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(new CSteamID(ConnectToSteamId));
            LostStream = false;
            m_Reassembly.Clear();
            var options = Options();
            m_ServerConn = SteamNetworkingSockets.ConnectP2P(ref identity, 0, options.Length, options);
            Debug.Log($"[SteamTransport] Connecting to {ConnectToSteamId}");
            return m_ServerConn != HSteamNetConnection.Invalid;
        }

        static SteamNetworkingConfigValue_t[] Options() => new[]
        {
            Int32(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendBufferSize, SendBufferBytes),
            Int32(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendRateMin, SendRates.Min),
            Int32(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendRateMax, SendRates.Max),
            Int32(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_RecvBufferSize, RecvBufferBytes),
        };

        static SteamNetworkingConfigValue_t Int32(ESteamNetworkingConfigValue what, int value) => new()
        {
            m_eValue = what, m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
            m_val = new SteamNetworkingConfigValue_t.OptionValue { m_int32 = value },
        };

        void OnConnectionStatusChanged(SteamNetConnectionStatusChangedCallback_t cb)
        {
            var conn = cb.m_hConn;
            switch (cb.m_info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (m_IsServer && cb.m_info.m_hListenSocket == m_Listen)
                    {
                        var result = SteamNetworkingSockets.AcceptConnection(conn);
                        if (result != EResult.k_EResultOK) Debug.LogWarning($"[SteamTransport] Accept failed: {result}");
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (m_IsServer)
                    {
                        if (m_ConnToClient.ContainsKey(conn)) break;
                        ulong id = m_NextClientId++;
                        m_ClientToConn[id] = conn;
                        m_ConnToClient[conn] = id;
                        m_ClientIds.Add(id);
                        m_Events.Enqueue((NetworkEvent.Connect, id, default));
                        Debug.Log($"[SteamTransport] Client {id} connected ({cb.m_info.m_identityRemote.GetSteamID()})");
                    }
                    else if (conn == m_ServerConn)
                    {
                        m_Events.Enqueue((NetworkEvent.Connect, ServerClientId, default));
                        Debug.Log("[SteamTransport] Connected to host");
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    Debug.Log($"[SteamTransport] Connection closed: {cb.m_info.m_eState} {cb.m_info.m_eEndReason} {cb.m_info.m_szEndDebug}");
                    if (!m_IsServer && conn == m_ServerConn) Receive(conn, ServerClientId); // (the host's last words — why we are not let in — before closing drops them)
                    SteamNetworkingSockets.CloseConnection(conn, 0, "closed", false);
                    if (m_IsServer)
                    {
                        if (m_ConnToClient.TryGetValue(conn, out var clientId))
                        {
                            RemoveClient(clientId);
                            m_Events.Enqueue((NetworkEvent.Disconnect, clientId, default));
                        }
                    }
                    else if (conn == m_ServerConn)
                    {
                        // timed out, or the host's stream to us broke: join again; the host leaving or kicking: not
                        LostStream = cb.m_info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally
                            || cb.m_info.m_eEndReason == StreamBrokenReason;
                        m_ServerConn = HSteamNetConnection.Invalid;
                        m_Events.Enqueue((NetworkEvent.Disconnect, ServerClientId, default));
                    }
                    break;
            }
        }

        void RemoveClient(ulong clientId)
        {
            if (m_ClientToConn.TryGetValue(clientId, out var conn)) m_ConnToClient.Remove(conn);
            m_ClientToConn.Remove(clientId);
            m_ClientIds.Remove(clientId);
            m_Reassembly.Remove(clientId);
        }

        /// <summary>
        /// A reliable message Steam refused: the stream to this peer has a hole NGO never fills, so the connection is
        /// closed (the peer is told why and joins again) instead of going on out of step.
        /// </summary>
        void BreakStream(HSteamNetConnection conn, ulong clientId, EResult result, int bytes, string why = null)
        {
            // (no connection: the peer has just closed it — a player who left — and its status callback has not run yet)
            if (result == EResult.k_EResultNoConnection && why == null) Debug.Log($"[SteamTransport] {clientId} has already closed the connection: {bytes} bytes not sent");
            else Debug.LogError(why ?? $"[SteamTransport] a reliable message of {bytes} bytes to {clientId} was refused ({result}): the connection is closed so that the peer joins again");
            SteamNetworkingSockets.CloseConnection(conn, StreamBrokenReason, "stream broken", false);
            if (m_IsServer)
            {
                if (!m_ClientToConn.ContainsKey(clientId)) return;
                RemoveClient(clientId);
                m_Events.Enqueue((NetworkEvent.Disconnect, clientId, default));
                return;
            }
            if (m_ServerConn == HSteamNetConnection.Invalid) return;
            LostStream = true;
            m_ServerConn = HSteamNetConnection.Invalid;
            m_Events.Enqueue((NetworkEvent.Disconnect, ServerClientId, default));
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            HSteamNetConnection conn;
            if (m_IsServer)
            {
                if (!m_ClientToConn.TryGetValue(clientId, out conn)) return;
            }
            else conn = m_ServerConn;
            if (conn == HSteamNetConnection.Invalid) return;

            bool reliable = networkDelivery is not (NetworkDelivery.Unreliable or NetworkDelivery.UnreliableSequenced);
            int flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle : Constants.k_nSteamNetworkingSend_UnreliableNoDelay;
            int pieces = reliable ? SteamFraming.Pieces(payload.Count) : 1;
            if (!reliable && payload.Count > SteamFraming.MaxPiece) return; // (NGO keeps unreliable messages to one packet)
            for (int i = 0; i < pieces; i++)
            {
                int count = SteamFraming.WritePiece(payload, i, ref m_SendBuffer);
                var handle = GCHandle.Alloc(m_SendBuffer, GCHandleType.Pinned);
                EResult result;
                try { result = SteamNetworkingSockets.SendMessageToConnection(conn, handle.AddrOfPinnedObject(), (uint)count, flags, out _); }
                finally { handle.Free(); }
                if (result == EResult.k_EResultOK) continue;
                if (!reliable) return; // (an unreliable message may be lost: NGO expects it)
                BreakStream(conn, m_IsServer ? clientId : ServerClientId, result, payload.Count);
                return;
            }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            if (m_Events.Count == 0) Pump();
            receiveTime = Time.realtimeSinceStartup;
            if (m_Events.Count > 0)
            {
                var e = m_Events.Dequeue();
                clientId = e.clientId;
                payload = e.data;
                return e.type;
            }
            clientId = 0;
            payload = default;
            return NetworkEvent.Nothing;
        }

        /// <summary>Unsent bytes to a peer above which the log says so (a stall of the link shows up here before anything breaks).</summary>
        const int BacklogWarnBytes = 256 * 1024;

        float m_NextBacklogCheck;

        /// <summary>
        /// Every couple of seconds: a connection whose unsent data piles up (the link stalled — packet loss, a relay's
        /// route changing) is written to the log with its ping and quality, so a playtest's log shows why a peer fell
        /// behind. Before, the buffer filled up silently in a few seconds of such a stall and then messages were lost.
        /// </summary>
        void CheckBacklog()
        {
            if (Time.unscaledTime < m_NextBacklogCheck) return;
            m_NextBacklogCheck = Time.unscaledTime + 2f;
            if (m_IsServer)
            {
                foreach (var pair in m_ClientToConn) CheckBacklog(pair.Value, pair.Key);
            }
            else if (m_ServerConn != HSteamNetConnection.Invalid) CheckBacklog(m_ServerConn, ServerClientId);
        }

        void CheckBacklog(HSteamNetConnection conn, ulong clientId)
        {
            var status = new SteamNetConnectionRealTimeStatus_t();
            var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            if (SteamNetworkingSockets.GetConnectionRealTimeStatus(conn, ref status, 0, ref lanes) != EResult.k_EResultOK) return;
            int pending = status.m_cbPendingReliable + status.m_cbPendingUnreliable + status.m_cbSentUnackedReliable;
            if (pending < BacklogWarnBytes) return;
            Debug.LogWarning($"[SteamTransport] {pending / 1024} KB unsent to {clientId} (ping {status.m_nPing} ms, quality {status.m_flConnectionQualityLocal:0.00} here / {status.m_flConnectionQualityRemote:0.00} there, {status.m_nSendRateBytesPerSecond / 1024} KB/s)");
        }

        void Pump()
        {
            CheckBacklog();
            if (m_IsServer)
            {
                for (int i = 0; i < m_ClientIds.Count; i++)
                    Receive(m_ClientToConn[m_ClientIds[i]], m_ClientIds[i]);
            }
            else if (m_ServerConn != HSteamNetConnection.Invalid)
            {
                Receive(m_ServerConn, ServerClientId);
            }
        }

        void Receive(HSteamNetConnection conn, ulong clientId)
        {
            int count = SteamNetworkingSockets.ReceiveMessagesOnConnection(conn, m_Messages, m_Messages.Length);
            if (count <= 0) return;
            if (!m_Reassembly.TryGetValue(clientId, out var reassembly)) m_Reassembly[clientId] = reassembly = new SteamReassembly();
            for (int i = 0; i < count; i++)
            {
                var msg = SteamNetworkingMessage_t.FromIntPtr(m_Messages[i]);
                int size = msg.m_cbSize;
                if (m_ReceiveBuffer.Length < size) m_ReceiveBuffer = new byte[Mathf.NextPowerOfTwo(size)];
                Marshal.Copy(msg.m_pData, m_ReceiveBuffer, 0, size);
                SteamNetworkingMessage_t.Release(m_Messages[i]);
                ArraySegment<byte> payload;
                try
                {
                    if (!reassembly.Accept(m_ReceiveBuffer, size, out payload)) continue;
                }
                catch (System.IO.InvalidDataException e)
                {
                    for (int j = i + 1; j < count; j++) SteamNetworkingMessage_t.Release(m_Messages[j]);
                    BreakStream(conn, clientId, EResult.k_EResultInvalidParam, size, e.Message);
                    return;
                }
                m_Events.Enqueue((NetworkEvent.Data, clientId, payload));
            }
        }

        public override void DisconnectRemoteClient(ulong clientId)
        {
            if (m_ClientToConn.TryGetValue(clientId, out var conn))
                SteamNetworkingSockets.CloseConnection(conn, 0, "kicked", NetworkManager.Singleton != null && !NetworkManager.Singleton.ShutdownInProgress); // (lingers: why they are not let in still gets through; the host leaving closes at once — the listen socket going under a lingering connection would leave them to time out)
            RemoveClient(clientId);
        }

        /// <summary>Host: who a connection is by Steam's own word, as ISessionLauncher.LocalPlayerId writes it; null — unknown.</summary>
        public string IdentityOf(ulong clientId) =>
            m_ClientToConn.TryGetValue(clientId, out var conn) && SteamNetworkingSockets.GetConnectionInfo(conn, out var info)
                ? "steam:" + info.m_identityRemote.GetSteamID().m_SteamID : null;

        public override void DisconnectLocalClient()
        {
            if (m_ServerConn != HSteamNetConnection.Invalid)
                SteamNetworkingSockets.CloseConnection(m_ServerConn, 0, "disconnect", false);
            m_ServerConn = HSteamNetConnection.Invalid;
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            var conn = m_IsServer ? (m_ClientToConn.TryGetValue(clientId, out var c) ? c : HSteamNetConnection.Invalid) : m_ServerConn;
            if (conn == HSteamNetConnection.Invalid) return 0;
            var status = new SteamNetConnectionRealTimeStatus_t();
            var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            SteamNetworkingSockets.GetConnectionRealTimeStatus(conn, ref status, 0, ref lanes);
            return (ulong)Mathf.Max(0, status.m_nPing);
        }

        public override void Shutdown()
        {
            if (!SteamManager.Initialized) return;
            foreach (var conn in m_ClientToConn.Values) SteamNetworkingSockets.CloseConnection(conn, 0, "shutdown", false);
            m_ClientToConn.Clear();
            m_ConnToClient.Clear();
            m_ClientIds.Clear();
            m_Reassembly.Clear();
            DisconnectLocalClient();
            if (m_Listen != HSteamListenSocket.Invalid) SteamNetworkingSockets.CloseListenSocket(m_Listen);
            m_Listen = HSteamListenSocket.Invalid;
            m_Events.Clear();
            m_NextClientId = 1;
        }
#else
        public override void Initialize(NetworkManager networkManager = null) { }
        public override bool StartServer() => false;
        public override bool StartClient() => false;
        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery) { }
        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        { clientId = 0; payload = default; receiveTime = 0; return NetworkEvent.Nothing; }
        public override void DisconnectRemoteClient(ulong clientId) { }
        public string IdentityOf(ulong clientId) => null;
        public override void DisconnectLocalClient() { }
        public override ulong GetCurrentRtt(ulong clientId) => 0;
        public override void Shutdown() { }
#endif
    }
}
