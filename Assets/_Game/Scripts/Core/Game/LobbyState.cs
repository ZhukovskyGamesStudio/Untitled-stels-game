using System.Collections.Generic;

namespace Stealth.Game
{
    /// <summary>What the host answers one who wants to join.</summary>
    public enum JoinVerdict : byte { Welcome, Full, Started, OtherVersion }

    /// <summary>One of the run's team: their place is theirs until the run is over, whoever drops out comes back to it.</summary>
    public sealed class LobbyMember
    {
        /// <summary>Who they are across reconnects (the Steam id, or the computer's); the clients are not told it.</summary>
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        /// <summary>Their connection now (while <see cref="Here"/>).</summary>
        public ulong Client { get; internal set; }
        public bool Here { get; internal set; }
        /// <summary>Theirs was the game when it was saved (<see cref="LobbyState.Continue"/>).</summary>
        internal bool Hosted { get; init; }
        /// <summary>The one whose game it is.</summary>
        public bool IsHost => Here && Client == LobbyState.HostClient;
        /// <summary>Their number in the team, 0…5: the colour, the bed, the place to stand.</summary>
        public int Slot { get; internal set; }
    }

    /// <summary>
    /// The lobby of a run (pure): who is in it, what the host chose, whether the run has started. Friends join until the host
    /// starts; from then on the team is locked — its own members may drop out and come back, nobody else gets in. A saved run's
    /// lobby is locked to its team from the first (<see cref="Continue"/>), and whoever of it is missing may come later. The host
    /// owns one and sends it to the others (<see cref="Pack"/>), who only show it.
    /// </summary>
    public sealed class LobbyState
    {
        /// <summary>The most players in a run.</summary>
        public const int MaxPlayers = 6;

        /// <summary>The host's own connection.</summary>
        internal const ulong HostClient = 0;

        readonly List<LobbyMember> m_Members = new();
        RunTerms m_Terms;

        /// <summary>The team, by place.</summary>
        public IReadOnlyList<LobbyMember> Members => m_Members;
        /// <summary>The run began: the team is locked.</summary>
        public bool Started { get; private set; }
        /// <summary>A saved run is continued: the house it goes on from (1 — the first); 0 — a new run.</summary>
        public int FromHouse { get; private set; }
        /// <summary>Nobody but the team gets in: the run has started, or it is a saved one.</summary>
        public bool Locked => (Started || FromHouse > 0) && !Open;
        /// <summary>Anyone may join a started run too (the autopilot, whose windows come one after another).</summary>
        public bool Open { get; init; }
        /// <summary>Grows with every change (what to send, what to draw again).</summary>
        public int Version { get; private set; }

        /// <summary>The lobby of a saved run: its team, nobody here yet, on the terms it was started with.</summary>
        public static LobbyState Continue(RunSave save)
        {
            var lobby = new LobbyState { m_Terms = save.Terms, FromHouse = save.House + 1 };
            foreach (var m in save.Team)
                if (!lobby.m_Members.Exists(o => o.Slot == m.Slot))
                    lobby.m_Members.Add(new LobbyMember { Id = m.Id, Name = Clean(m.Name), Slot = m.Slot, Hosted = m.Host });
            lobby.m_Members.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            return lobby;
        }

        /// <summary>What the host chose; fixed once the run has started, and in a saved one.</summary>
        public RunTerms Terms
        {
            get => m_Terms;
            set
            {
                if (Started || FromHouse > 0 || m_Terms.Equals(value)) return;
                m_Terms = value;
                Version++;
            }
        }

        /// <summary>How many of the team are connected.</summary>
        public int Here
        {
            get
            {
                int n = 0;
                foreach (var m in m_Members) if (m.Here) n++;
                return n;
            }
        }

        /// <summary>
        /// Someone asks to join. A member of the team who dropped out gets their place back; one whose old connection still
        /// hangs is let in on the new one, and <paramref name="stale"/> is the old one to close: where an id is one person
        /// (<paramref name="oneEach"/>: Steam; two windows on one computer have the same id and are two players), and anywhere
        /// once the team is locked (nobody new gets in, so it is them again: their game crashed).
        /// </summary>
        public JoinVerdict Join(ulong client, string id, string name, string build, string hostBuild, bool oneEach, out ulong? stale)
        {
            stale = null;
            id ??= "";
            if (!string.IsNullOrEmpty(build) && !string.IsNullOrEmpty(hostBuild) && build != hostBuild) return JoinVerdict.OtherVersion;
            // (the host of a saved run has their place whatever their id is now: with Steam off, on another port, it is another)
            var own = client == HostClient ? m_Members.Find(m => m.Hosted) : null;
            if (own == null && id.Length > 0) own = m_Members.Find(m => m.Id == id && !m.Here && !m.Hosted);
            if (own == null && (oneEach || Locked) && id.Length > 0)
            {
                // (several windows with one id: whose connection hangs cannot be told, and a live one must not be closed)
                var same = m_Members.FindAll(m => m.Id == id && m.Client != HostClient);
                own = same.Count == 1 ? same[0] : null;
                if (own != null) stale = own.Client;
            }
            if (own == null)
            {
                if (Locked) return JoinVerdict.Started;
                if (m_Members.Count >= MaxPlayers) return JoinVerdict.Full;
                own = new LobbyMember { Id = id, Slot = FreeSlot() };
                m_Members.Add(own);
                m_Members.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            }
            if (id.Length > 0) own.Id = id;
            own.Client = client;
            own.Name = Clean(name);
            own.Here = true;
            Version++;
            return JoinVerdict.Welcome;
        }

        /// <summary>A connection is gone: before the start of a new run its place is free again, after it (and in a saved run) the place is kept.</summary>
        public void Left(ulong client)
        {
            var m = Of(client);
            if (m == null) return;
            if (Started || FromHouse > 0) m.Here = false;
            else m_Members.Remove(m);
            Version++;
        }

        /// <summary>The host starts the run: the team is who is here now. False if it has started already.</summary>
        public bool Start()
        {
            if (Started) return false;
            Started = true;
            Version++;
            return true;
        }

        /// <summary>The member behind a connection (null: none).</summary>
        public LobbyMember Of(ulong client) => m_Members.Find(m => m.Here && m.Client == client);

        /// <summary>Can this person get into the run now, as far as the team goes (what friends see before they join).</summary>
        public static bool TeamHas(string team, string id)
        {
            if (string.IsNullOrEmpty(team)) return true; // (not started: open to friends)
            return System.Array.IndexOf(team.Split(','), id) >= 0;
        }

        /// <summary>The locked team for <see cref="TeamHas"/>: its ids, or nothing while the lobby is open.</summary>
        public string Team
        {
            get
            {
                if (!Locked) return "";
                return string.Join(",", m_Members.ConvertAll(m => m.Id));
            }
        }

        int FreeSlot()
        {
            for (int s = 0; s < MaxPlayers; s++) if (!m_Members.Exists(m => m.Slot == s)) return s;
            return 0;
        }

        static string Clean(string name) => (name ?? "").Replace('\n', ' ').Replace('|', ' ').Trim();

        // ------------------------------------------------------------------ the host's message to the others

        /// <summary>The lobby as the clients see it (no ids).</summary>
        public string Pack()
        {
            var lines = new List<string> { $"{Terms.Pack()}|{(Started ? 1 : 0)}|{FromHouse}" };
            foreach (var m in m_Members) lines.Add($"{m.Slot}|{(m.Here ? 1 : 0)}|{m.Client}|{m.Name}");
            return string.Join("\n", lines);
        }

        /// <summary>A client: the lobby of the host's message, or null if it is not one.</summary>
        public static LobbyState Unpack(string packed)
        {
            var lines = (packed ?? "").Split('\n');
            var head = lines[0].Split('|');
            if (head.Length != 3 || !byte.TryParse(head[0], out byte terms) || !int.TryParse(head[2], out int from)) return null;
            var lobby = new LobbyState { m_Terms = RunTerms.Unpack(terms), Started = head[1] == "1", FromHouse = from };
            for (int i = 1; i < lines.Length; i++)
            {
                var part = lines[i].Split('|');
                if (part.Length != 4 || !int.TryParse(part[0], out int slot) || !ulong.TryParse(part[2], out ulong client)) return null;
                lobby.m_Members.Add(new LobbyMember { Slot = slot, Here = part[1] == "1", Client = client, Name = part[3] });
            }
            return lobby;
        }

        // ------------------------------------------------------------------ the answer to one who is refused

        const string RefusalPrefix = "lobby.refused_";

        /// <summary>The key of why someone was not let in (it travels as the connection's end reason).</summary>
        public static string RefusalKey(JoinVerdict v) => RefusalPrefix + v switch
        {
            JoinVerdict.Full => "full",
            JoinVerdict.Started => "started",
            _ => "version",
        };

        /// <summary>The refusal's key in a connection's end reason, or null: the connection ended some other way.</summary>
        public static string RefusalIn(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return null;
            foreach (var v in new[] { JoinVerdict.Full, JoinVerdict.Started, JoinVerdict.OtherVersion })
                if (reason.Contains(RefusalKey(v))) return RefusalKey(v);
            return null;
        }
    }
}
