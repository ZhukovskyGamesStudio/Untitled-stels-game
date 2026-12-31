using System;
using System.Collections.Generic;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using Unity.Netcode;
using UnityEngine;

namespace Stealth.Net
{
    /// <summary>Wire format of <see cref="LevelInfo"/>.</summary>
    public struct NetLevelInfo : INetworkSerializeByMemcpy, IEquatable<NetLevelInfo>
    {
        public int Seed { get; init; }
        public int Index { get; init; }
        public byte Players { get; init; }
        public byte Lane;
        public int RunSeed { get; init; }
        /// <summary>RunTerms.Pack.</summary>
        public byte Terms { get; init; }
        public bool Equals(NetLevelInfo o) => Seed == o.Seed && Index == o.Index && Players == o.Players && Lane == o.Lane && RunSeed == o.RunSeed && Terms == o.Terms;
    }

    /// <summary>Wire format of a vote for the next house.</summary>
    public struct NetVote : INetworkSerializeByMemcpy, IEquatable<NetVote>
    {
        public ulong Client { get; init; }
        public byte Lane;
        public bool Equals(NetVote o) => Client == o.Client && Lane == o.Lane;
    }

    /// <summary>The lift's state in one variable (its parts never arrive one without the others).</summary>
    public struct NetLift : INetworkSerializeByMemcpy, IEquatable<NetLift>
    {
        public sbyte From { get; init; }
        public sbyte To { get; init; }
        public double Start { get; private set; }
        public bool Equals(NetLift o) => From == o.From && To == o.To && Start.Equals(o.Start);
        public static NetLift Of(Stealth.Level.LiftState s) => new() { From = (sbyte)s.From, To = (sbyte)s.To, Start = s.Start };
        public Stealth.Level.LiftState State => new() { From = From, To = To, Start = Start };
    }

    /// <summary>The states of all the house's lifts (<see cref="Stealth.Level.LiftRules.Most"/> of them).</summary>
    public struct NetLifts : INetworkSerializeByMemcpy, IEquatable<NetLifts>
    {
        NetLift m_A, m_B, m_C;
        public bool Equals(NetLifts o) => m_A.Equals(o.m_A) && m_B.Equals(o.m_B) && m_C.Equals(o.m_C);
        public static NetLifts Parked
        {
            get
            {
                var at = NetLift.Of(Stealth.Level.LiftState.ParkedAt(0));
                return new NetLifts { m_A = at, m_B = at, m_C = at };
            }
        }
        public static NetLifts Of(GameManager g) => new() { m_A = NetLift.Of(g.LiftAt(0)), m_B = NetLift.Of(g.LiftAt(1)), m_C = NetLift.Of(g.LiftAt(2)) };
        public readonly void Apply(GameManager g)
        {
            g.SetLift(0, m_A.State);
            g.SetLift(1, m_B.State);
            g.SetLift(2, m_C.State);
        }
    }

    /// <summary>
    /// Network twin of <see cref="GameManager"/>: replicates the current house (seed → every peer builds the level)
    /// and the run state (quota, deposits, phase, alarm), carries "next house" / "new run" requests to the server
    /// and banners to everyone.
    /// </summary>
    public class GameManagerNet : NetworkBehaviour, IGameLink, INetSync
    {
        readonly NetworkVariable<NetLevelInfo> m_Level = new();
        readonly NetworkVariable<int> m_Quota = new();
        readonly NetworkVariable<int> m_Collected = new();
        readonly NetworkVariable<int> m_RunTotal = new();
        readonly NetworkVariable<RunPhase> m_Phase = new();
        readonly NetworkVariable<double> m_AlarmUntil = new();
        readonly NetworkVariable<double> m_LeaveAt = new();
        readonly NetworkVariable<double> m_GoAt = new();
        readonly NetworkVariable<sbyte> m_Chosen = new(-1);
        NetworkList<int> m_Opened;
        NetworkList<NetVote> m_Votes;
        int m_PushedVotes = -1;
        /// <summary>What is typed on the code safes' keypads (CodeLock.Wire: one int a safe).</summary>
        NetworkList<int> m_SafeEntries;
        int m_PushedSafeEntries = -1;
        /// <summary>The host's camp of survivors (MetaProgress.Pack: the counters, then the seen levels).</summary>
        NetworkList<int> m_Camp;
        int m_PushedCamp = -1;
        readonly List<KeyValuePair<ulong, int>> m_VoteBuffer = new();
        NetworkList<NetInventoryEntry> m_Stash, m_Bench;
        /// <summary>The car's workbench: the recipes made this run (bits) and the last press of «combine».</summary>
        readonly NetworkVariable<int> m_Known = new(), m_LastCombine = new();
        /// <summary>The house the reactor part about now first lay in (GameManager.PartHouse; -1: none).</summary>
        readonly NetworkVariable<int> m_PartHouse = new(-1);
        /// <summary>The camp chief's errand (GameManager.Errand, ErrandTarget): the building + 8 × the target, and <see cref="ErrandFromCar"/> when the car's terminal gave it; -1: none.</summary>
        readonly NetworkVariable<int> m_Errand = new(-1);
        const int ErrandFromCar = 1 << 24;
        int m_PushedBench = -1;
        /// <summary>The car's crates (GameManager.Crates), one list each (fields of their own: NGO finds no list in an array).</summary>
        NetworkList<NetInventoryEntry> m_Crate0, m_Crate1, m_Crate2, m_Crate3;
        NetworkList<NetInventoryEntry>[] m_Crates;
        readonly int[] m_PushedCrates = { -1, -1, -1, -1 };
        NetworkList<ulong> m_Cargo, m_Shred;
        readonly NetworkVariable<double> m_ShredStart = new();
        int m_PushedShred = -1;
        readonly NetworkVariable<double> m_DriveUntil = new(), m_ArriveAt = new(), m_StunnedUntil = new(), m_DepartAt = new();
        readonly NetworkVariable<Vector4> m_DriveFrom = new();
        readonly NetworkVariable<double> m_HouseClock = new();
        readonly NetworkVariable<Vector3> m_AlarmAt = new();
        readonly NetworkVariable<uint> m_Upgrades = new();
        readonly NetworkVariable<byte> m_TeleportCharge = new();
        readonly NetworkVariable<sbyte> m_Cassette = new(-1);
        readonly NetworkVariable<sbyte> m_DriveBranch = new(-1);
        /// <summary>The house the server takes the team to (GameMoves.Target).</summary>
        readonly NetworkVariable<byte> m_MovesTo = new();
        readonly NetworkVariable<NetLifts> m_Lifts = new(NetLifts.Parked);
        int m_PushedCargo = -1;
        /// <summary>What the team has seen of the house: [0] = the house seed, then the bits of <see cref="Stealth.Level.ExplorationMap"/>.</summary>
        NetworkList<ulong> m_Explored;
        int m_PushedExplored = -1;
        /// <summary>Client: the map that has the team's part in it.</summary>
        ExplorationMap m_ExploredInto;
        float m_NextExploredPush;
        int m_PushedStash = -1;
        readonly List<InventoryEntry> m_Buffer = new();
        GameManager m_Game;

        void Awake()
        {
            m_Game = GetComponent<GameManager>();
            m_Stash = new NetworkList<NetInventoryEntry>();
            m_Bench = new NetworkList<NetInventoryEntry>();
            m_Crate0 = new NetworkList<NetInventoryEntry>();
            m_Crate1 = new NetworkList<NetInventoryEntry>();
            m_Crate2 = new NetworkList<NetInventoryEntry>();
            m_Crate3 = new NetworkList<NetInventoryEntry>();
            m_Crates = new[] { m_Crate0, m_Crate1, m_Crate2, m_Crate3 };
            m_Cargo = new NetworkList<ulong>();
            m_Shred = new NetworkList<ulong>();
            m_Explored = new NetworkList<ulong>();
            m_Opened = new NetworkList<int>();
            m_Votes = new NetworkList<NetVote>();
            m_SafeEntries = new NetworkList<int>();
            m_Camp = new NetworkList<int>();
        }

        public override void OnNetworkSpawn()
        {
            m_Game.Bind(this, IsServer);
            if (IsServer)
            {
                foreach (int key in m_Game.Opened) m_Opened.Add(key);
                m_Game.Opened.Changed += SendOpened;
                PushState();
                return;
            }
            Pull();
            m_Level.OnValueChanged += (_, _) => Pull();
            m_Quota.OnValueChanged += (_, _) => Pull();
            m_Collected.OnValueChanged += (_, _) => Pull();
            m_RunTotal.OnValueChanged += (_, _) => Pull();
            m_Phase.OnValueChanged += (_, _) => Pull();
            m_AlarmUntil.OnValueChanged += (_, _) => Pull();
            m_LeaveAt.OnValueChanged += (_, _) => Pull();
            m_GoAt.OnValueChanged += (_, _) => Pull();
            m_Chosen.OnValueChanged += (_, _) => Pull();
            PullOpened();
            m_Opened.OnListChanged += TakeOpened;
            PullSafeEntries();
            m_SafeEntries.OnListChanged += _ => PullSafeEntries();
            PullCamp();
            m_Camp.OnListChanged += _ => PullCamp();
            PullVotes();
            m_Votes.OnListChanged += _ => PullVotes();
            PullStash();
            m_Stash.OnListChanged += _ => m_Game.Stash.ApplyReplicated(Entries(m_Stash));
            m_Bench.OnListChanged += _ => m_Game.Bench.ApplyReplicated(Entries(m_Bench));
            for (int i = 0; i < m_Crates.Length; i++)
            {
                int crate = i;
                m_Crates[i].OnListChanged += _ => m_Game.Crates[crate].ApplyReplicated(Entries(m_Crates[crate]));
            }
            m_Known.OnValueChanged += (_, _) => m_Game.Crafting.ApplyCrafting(m_Known.Value, m_LastCombine.Value);
            m_LastCombine.OnValueChanged += (_, _) => m_Game.Crafting.ApplyCrafting(m_Known.Value, m_LastCombine.Value);
            m_Game.Crafting.ApplyCrafting(m_Known.Value, m_LastCombine.Value);
            m_PartHouse.OnValueChanged += (_, v) => m_Game.CampSite.ApplyPartHouse(v);
            m_Game.CampSite.ApplyPartHouse(m_PartHouse.Value);
            m_Errand.OnValueChanged += (_, v) => PullErrand(v);
            PullErrand(m_Errand.Value);
            m_Cargo.OnListChanged += _ => PullCargo();
            PullCargo();
            m_Shred.OnListChanged += _ => PullShred();
            m_ShredStart.OnValueChanged += (_, _) => PullShred();
            PullShred();
            // (the drive's start before its times: a peer never moves the car from a stale start)
            m_DepartAt.OnValueChanged += (_, v) => m_Game.DepartAt = v;
            m_Game.DepartAt = m_DepartAt.Value;
            m_DriveFrom.OnValueChanged += (_, v) => m_Game.DriveFrom = v;
            m_Game.DriveFrom = m_DriveFrom.Value;
            m_DriveBranch.OnValueChanged += (_, v) => m_Game.DriveBranch = v;
            m_Game.DriveBranch = m_DriveBranch.Value;
            m_DriveUntil.OnValueChanged += (_, v) => m_Game.DriveUntil = v;
            m_Game.DriveUntil = m_DriveUntil.Value;
            m_ArriveAt.OnValueChanged += (_, v) => m_Game.ArriveAt = v;
            m_Game.ArriveAt = m_ArriveAt.Value;
            m_MovesTo.OnValueChanged += (_, v) => m_Game.Moves.ApplyTarget(v);
            m_Game.Moves.ApplyTarget(m_MovesTo.Value);
            m_Lifts.OnValueChanged += (_, v) => v.Apply(m_Game);
            m_Lifts.Value.Apply(m_Game);
            m_StunnedUntil.OnValueChanged += (_, v) => m_Game.Features.ApplyStun(v);
            m_HouseClock.OnValueChanged += (_, v) => m_Game.ApplyHouseClock(v);
            m_Game.ApplyHouseClock(m_HouseClock.Value);
            m_AlarmAt.OnValueChanged += (_, v) => m_Game.ApplyAlarm(v);
            m_Game.ApplyAlarm(m_AlarmAt.Value);
            m_Upgrades.OnValueChanged += (_, v) => m_Game.UpgradeBench.ApplyUpgrades(v);
            m_Game.UpgradeBench.ApplyUpgrades(m_Upgrades.Value);
            m_TeleportCharge.OnValueChanged += (_, v) => m_Game.CarExtras.ApplyTeleportCharge(v);
            m_Game.CarExtras.ApplyTeleportCharge(m_TeleportCharge.Value);
            m_Cassette.OnValueChanged += (_, v) => m_Game.CarExtras.ApplyCassette(v);
            m_Game.CarExtras.ApplyCassette(m_Cassette.Value);
            m_Explored.OnListChanged += TakeExplored;
        }

        public override void OnNetworkDespawn()
        {
            m_Game.Opened.Changed -= SendOpened;
            m_Game.Unbind();
        }

        /// <summary>Server: one thing of the house was opened or shut — that one key goes out, not the house's.</summary>
        void SendOpened(int key)
        {
            if (m_Game.IsOpened(key)) m_Opened.Add(key);
            else m_Opened.Remove(key);
        }

        /// <summary>Client: what came of the server's keys, one by one (the whole list only when it came whole).</summary>
        void TakeOpened(NetworkListEvent<int> e)
        {
            switch (e.Type)
            {
                case NetworkListEvent<int>.EventType.Add:
                case NetworkListEvent<int>.EventType.Insert:
                    m_Game.ApplyOpened(e.Value, true);
                    break;
                case NetworkListEvent<int>.EventType.Remove:
                case NetworkListEvent<int>.EventType.RemoveAt:
                    m_Game.ApplyOpened(e.Value, false);
                    break;
                default:
                    PullOpened();
                    break;
            }
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("GameManagerNet.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            if (!IsSpawned) return;
            if (IsServer) PushState();
            else if (m_Game.Exploration != m_ExploredInto)
            {
                m_ExploredInto = m_Game.Exploration;
                PullExplored(); // the house has just been built here: what the team saw of it meanwhile
            }
        }

        /// <summary>The shredder's heap (a method of its own: its starts go as offsets from the heap's earliest, and that one travels into the packing — a piece of garbage every frame while it stood in <see cref="PushState"/>).</summary>
        void PushShred()
        {
            double earliest = m_Game.Shredder.Started;
            NetSync.SetList(m_Shred, ref m_PushedShred, m_Game.Shredder.Version, m_Game.Shredder.Pile, p => Stealth.Vehicles.Shredder.Pack(p, earliest));
        }

        // a method group makes a new delegate at every call: one made once
        static readonly Func<InventoryEntry, NetInventoryEntry> s_FromEntry = NetInventoryEntry.From;

        public void PushState()
        {
            NetSync.Set(m_Level, new NetLevelInfo
            {
                Seed = m_Game.Level.Seed, Index = m_Game.Level.Index, Players = (byte)Mathf.Clamp(m_Game.Level.Players, 0, 255),
                Lane = (byte)Mathf.Clamp(m_Game.Level.Lane, 0, 255), RunSeed = m_Game.Level.RunSeed,
                Terms = m_Game.Level.Terms.Pack(),
            });
            NetSync.Set(m_Quota, m_Game.Quota);
            NetSync.Set(m_Collected, m_Game.Collected);
            NetSync.Set(m_RunTotal, m_Game.RunTotal);
            NetSync.Set(m_Phase, m_Game.Phase);
            NetSync.Set(m_AlarmUntil, m_Game.AlarmUntil);
            NetSync.Set(m_LeaveAt, m_Game.LeaveAt);
            NetSync.Set(m_GoAt, m_Game.GoAt);
            NetSync.Set(m_Chosen, (sbyte)Mathf.Clamp(m_Game.ChosenLane, -1, 127));
            // (the entries' iterator is made only when they changed, like the camp's packing)
            if (m_PushedSafeEntries != m_Game.SafeEntriesVersion) NetSync.SetList(m_SafeEntries, ref m_PushedSafeEntries, m_Game.SafeEntriesVersion, m_Game.SafeEntryWire, w => w);
            if (m_PushedCamp != m_Game.Camp.Version) NetSync.SetList(m_Camp, ref m_PushedCamp, m_Game.Camp.Version, m_Game.Camp.Pack(), w => w);
            NetSync.SetList(m_Votes, ref m_PushedVotes, m_Game.Votes.Version, m_Game.Votes.All, v => new NetVote { Client = v.Key, Lane = (byte)v.Value });
            PushExplored();
            NetSync.SetList(m_Stash, ref m_PushedStash, m_Game.Stash.Version, m_Game.Stash.Items, s_FromEntry);
            NetSync.SetList(m_Bench, ref m_PushedBench, m_Game.Bench.Version, m_Game.Bench.Items, s_FromEntry);
            for (int i = 0; i < m_Crates.Length; i++)
                NetSync.SetList(m_Crates[i], ref m_PushedCrates[i], m_Game.Crates[i].Version, m_Game.Crates[i].Items, s_FromEntry);
            NetSync.Set(m_Known, m_Game.KnownRecipes);
            NetSync.Set(m_PartHouse, m_Game.PartHouse);
            NetSync.Set(m_Errand, m_Game.Errand < 0 ? -1 : m_Game.Errand + 8 * m_Game.ErrandTarget + (m_Game.ErrandFromCar ? ErrandFromCar : 0));
            NetSync.Set(m_LastCombine, m_Game.LastCombine);
            NetSync.SetList(m_Cargo, ref m_PushedCargo, m_Game.Cargo.Version, m_Game.Cargo.Items, c => c.Pack());
            NetSync.Set(m_ShredStart, m_Game.Shredder.Started);
            if (m_PushedShred != m_Game.Shredder.Version) PushShred();
            NetSync.Set(m_DepartAt, m_Game.DepartAt);
            NetSync.Set(m_DriveFrom, m_Game.DriveFrom);
            NetSync.Set(m_DriveBranch, (sbyte)Mathf.Clamp(m_Game.DriveBranch, -1, 127));
            NetSync.Set(m_DriveUntil, m_Game.DriveUntil);
            NetSync.Set(m_ArriveAt, m_Game.ArriveAt);
            NetSync.Set(m_MovesTo, m_Game.Moves.Target);
            NetSync.Set(m_StunnedUntil, m_Game.StunnedUntil);
            NetSync.Set(m_Lifts, NetLifts.Of(m_Game));
            NetSync.Set(m_HouseClock, m_Game.HouseClockAt);
            NetSync.Set(m_AlarmAt, m_Game.AlarmAt);
            NetSync.Set(m_Upgrades, m_Game.Upgrades.Pack());
            NetSync.Set(m_TeleportCharge, (byte)m_Game.TeleportChargePercent);
            NetSync.Set(m_Cassette, (sbyte)m_Game.Cassette);
        }

        /// <summary>Sends only the changed chunks, a few times a second; a new house resends the whole list.</summary>
        void PushExplored()
        {
            var map = m_Game.Exploration;
            if (map == null || map.Version == m_PushedExplored || Time.unscaledTime < m_NextExploredPush) return;
            m_PushedExplored = map.Version;
            m_NextExploredPush = Time.unscaledTime + 0.25f;
            ulong seed = (uint)map.Seed;
            if (m_Explored.Count != map.ChunkCount + 1 || m_Explored[0] != seed)
            {
                m_Explored.Clear();
                m_Explored.Add(seed);
                for (int i = 0; i < map.ChunkCount; i++) m_Explored.Add(map.Chunk(i));
                return;
            }
            for (int i = 0; i < map.ChunkCount; i++)
                if (m_Explored[i + 1] != map.Chunk(i)) m_Explored[i + 1] = map.Chunk(i);
        }

        /// <summary>Client: one stretch of the map the team has seen more of — that one is added; the whole map only when it came whole.</summary>
        void TakeExplored(NetworkListEvent<ulong> e)
        {
            if (e.Type != NetworkListEvent<ulong>.EventType.Value || e.Index == 0) PullExplored();
            else if (ExploredHere(out var map)) map.Merge(e.Index - 1, e.Value);
        }

        /// <summary>The replicated map is whole and of the house standing here.</summary>
        bool ExploredHere(out ExplorationMap map)
        {
            map = m_Game.Exploration;
            return map != null && m_Explored.Count == map.ChunkCount + 1 && m_Explored[0] == (uint)map.Seed;
        }

        void PullExplored()
        {
            if (!ExploredHere(out var map)) return;
            for (int i = 0; i < map.ChunkCount; i++) map.Merge(i, m_Explored[i + 1]);
        }

        void PullOpened()
        {
            var keys = new List<int>();
            foreach (var k in m_Opened) keys.Add(k);
            m_Game.ApplyOpened(keys);
        }

        void PullCamp()
        {
            var packed = new int[m_Camp.Count];
            for (int i = 0; i < packed.Length; i++) packed[i] = m_Camp[i];
            m_Game.CampSite.ApplyCamp(packed);
        }

        void PullSafeEntries()
        {
            var wire = new List<int>();
            foreach (var w in m_SafeEntries) wire.Add(w);
            m_Game.CodeSafes.ApplySafeEntries(wire);
        }

        void PullVotes()
        {
            m_VoteBuffer.Clear();
            foreach (var v in m_Votes) m_VoteBuffer.Add(new KeyValuePair<ulong, int>(v.Client, v.Lane));
            m_Game.Votes.ApplyReplicated(m_VoteBuffer);
        }

        void PullStash()
        {
            m_Game.Stash.ApplyReplicated(Entries(m_Stash));
            m_Game.Bench.ApplyReplicated(Entries(m_Bench));
            for (int i = 0; i < m_Crates.Length; i++) m_Game.Crates[i].ApplyReplicated(Entries(m_Crates[i]));
        }

        /// <summary>A grid's things as they came (one buffer for all of them: read at once).</summary>
        List<InventoryEntry> Entries(NetworkList<NetInventoryEntry> list)
        {
            m_Buffer.Clear();
            foreach (var e in list) m_Buffer.Add(e.ToEntry());
            return m_Buffer;
        }

        readonly List<ulong> m_CargoBuffer = new();

        void PullShred()
        {
            m_CargoBuffer.Clear();
            foreach (var c in m_Shred) m_CargoBuffer.Add(c);
            m_Game.Shredder.ApplyReplicated(m_CargoBuffer, m_ShredStart.Value);
        }

        void PullCargo()
        {
            m_CargoBuffer.Clear();
            foreach (var c in m_Cargo) m_CargoBuffer.Add(c);
            m_Game.Cargo.ApplyReplicated(m_CargoBuffer);
        }

        void Pull()
        {
            var l = m_Level.Value;
            m_Game.ApplyReplicated(new LevelInfo { Seed = l.Seed, Index = l.Index, Players = l.Players, Lane = l.Lane, RunSeed = l.RunSeed, Terms = RunTerms.Unpack(l.Terms) },
                m_Quota.Value, m_Collected.Value, m_RunTotal.Value, m_Phase.Value, m_AlarmUntil.Value, m_LeaveAt.Value, m_GoAt.Value, m_Chosen.Value);
        }

        // ------------------------------------------------------------------ IGameLink


        public void RequestRestart() => RestartRpc();
        public void BroadcastBanner(string text) => BannerRpc(text);
        public void BroadcastHouseStats(string packed) => HouseStatsRpc(packed);

        public void BroadcastSound(Stealth.Audio.GameSound sound, Vector3 at) => SoundRpc((byte)sound, at);

        [Rpc(SendTo.Everyone)]
        void SoundRpc(byte sound, Vector3 at) => m_Game.Features.ReceiveSound((Stealth.Audio.GameSound)sound, at);

        [Rpc(SendTo.Everyone)]
        void HouseStatsRpc(string packed) => m_Game.Stats.ReceiveHouseStats(packed);
        public void BroadcastPing(ulong owner, PingKind kind, Vector3 position, ulong target) => PingRpc(owner, kind, position, target);

        [Rpc(SendTo.Everyone)]
        void PingRpc(ulong owner, PingKind kind, Vector3 position, ulong target) => m_Game.ReceivePing(owner, kind, position, target);



        [Rpc(SendTo.Server)]
        void RestartRpc() => m_Game.RestartRunServer();

        [Rpc(SendTo.Everyone)]
        void BannerRpc(string text) => m_Game.ShowBanner(text);

        void PullErrand(int v)
        {
            if (v < 0) m_Game.CampSite.ApplyErrand(-1, 0, false);
            else m_Game.CampSite.ApplyErrand(v % 8, v % ErrandFromCar / 8, v >= ErrandFromCar);
        }
    }
}
