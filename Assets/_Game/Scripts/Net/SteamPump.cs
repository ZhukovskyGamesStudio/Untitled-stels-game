#if !DISABLESTEAMWORKS
using System;
using System.Collections.Concurrent;
using System.Threading;
using Steamworks;
using UnityEngine;

namespace Stealth.Net
{
    /// <summary>
    /// Steam's callbacks collected on a thread of their own. Asking Steam for them may take it hundreds of milliseconds (up
    /// to 1.4 s in the log of the play of 2026-12-30), and on the main thread that was a frame as long, with the voice and
    /// the network standing still. Here only what came of it is handed to the main thread (<see cref="Drain"/>), in the order
    /// it came. What else may make Steam wait — a lobby made, its data written — is sent to the same thread (<see cref="Post"/>).
    /// </summary>
    internal sealed class SteamPump
    {
        const int EveryMs = 10, StopWithinMs = 3000;

        // (all of them listened for before the thread starts: one made later could miss what came just then)
        readonly Callback<GameLobbyJoinRequested_t> m_JoinRequested;
        readonly Callback<LobbyEnter_t> m_Entered;
        readonly Callback<LobbyDataUpdate_t> m_Data;
        readonly Callback<SteamNetConnectionStatusChangedCallback_t> m_Connection;
        readonly CallResult<LobbyCreated_t> m_Created;

        /// <summary>What Steam said, on the main thread.</summary>
        internal Action<GameLobbyJoinRequested_t> JoinRequested;
        internal Action<LobbyEnter_t> LobbyEntered;
        internal Action<LobbyDataUpdate_t> LobbyData;
        internal Action<SteamNetConnectionStatusChangedCallback_t> ConnectionChanged;

        readonly ConcurrentQueue<Action> m_ToMain = new(), m_ToSteam = new();
        readonly AutoResetEvent m_Wake = new(false);
        readonly Thread m_Thread;
        volatile bool m_Stop;

        internal SteamPump()
        {
            m_JoinRequested = Callback<GameLobbyJoinRequested_t>.Create(x => m_ToMain.Enqueue(() => JoinRequested?.Invoke(x)));
            m_Entered = Callback<LobbyEnter_t>.Create(x => m_ToMain.Enqueue(() => LobbyEntered?.Invoke(x)));
            m_Data = Callback<LobbyDataUpdate_t>.Create(x => m_ToMain.Enqueue(() => LobbyData?.Invoke(x)));
            m_Connection = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(x => m_ToMain.Enqueue(() => ConnectionChanged?.Invoke(x)));
            m_Created = CallResult<LobbyCreated_t>.Create();
            m_Thread = new Thread(Work) { IsBackground = true, Name = "Steam callbacks" };
            m_Thread.Start();
        }

        /// <summary>Done on Steam's thread, soon, in the order it was asked for.</summary>
        internal void Post(Action what)
        {
            m_ToSteam.Enqueue(what);
            m_Wake.Set();
        }

        /// <summary>A lobby made; the answer comes on the main thread. (Asked for on the thread that collects answers: this one cannot come before it is waited for.)</summary>
        internal void CreateLobby(ELobbyType type, int players, Action<LobbyCreated_t, bool> made) => Post(() =>
            m_Created.Set(SteamMatchmaking.CreateLobby(type, players), (result, failed) => m_ToMain.Enqueue(() => made(result, failed))));

        /// <summary>The main thread, once a frame: hands on what came.</summary>
        internal void Drain()
        {
            SteamAPI.ReleaseCurrentThreadMemory(); // (what running the callbacks here did for this thread's own calls)
            for (int n = m_ToMain.Count; n > 0 && m_ToMain.TryDequeue(out var what); n--) Do(what);
        }

        /// <summary>The thread is over: Steam may be shut down (false: it hangs in a call to Steam, which then must be left alone).</summary>
        internal bool Stop()
        {
            m_Stop = true;
            m_Wake.Set();
            return m_Thread.Join(StopWithinMs);
        }

        void Work()
        {
            while (!m_Stop)
            {
                while (m_ToSteam.TryDequeue(out var what)) Do(what);
                Do(SteamAPI.RunCallbacks);
                SteamAPI.ReleaseCurrentThreadMemory();
                m_Wake.WaitOne(EveryMs);
            }
            while (m_ToSteam.TryDequeue(out var last)) Do(last); // (a lobby left as the game closes)
        }

        static void Do(Action what)
        {
            try { what(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
#endif
