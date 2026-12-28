using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// "Here!" — a spot; Enemy — a robot marked for the team (it is also lit through walls while marked); Thing — a thing
    /// marked for the team (loot, a crate, a panel…: lit through walls in yellow-green, <see cref="Level.MarkedThings"/>); Help —
    /// a knocked-out player calls the team to themselves: their body is seen through walls while it lasts; Linus — he was
    /// called: his mark goes with him (<see cref="StorageBotRules.Marked"/>). Append only (sent over the network).
    /// </summary>
    public enum PingKind : byte { Here, Enemy, Thing, Help, Linus }

    public struct TeamPing
    {
        public ulong Owner { get; init; }
        public PingKind Kind { get; init; }
        public Vector3 Position { get; init; }
        /// <summary>The marked detector's NetId (Enemy), otherwise 0.</summary>
        public ulong Target { get; init; }
        /// <summary>Local time it appeared and disappears.</summary>
        public float Born { get; init; }
        public float Until { get; init; }

        public float Age(float now) => now - Born;
    }

    /// <summary>Tuning of team callouts (PlayerConfig.Team): pings, marking robots, how far the map reveals.</summary>
    [System.Serializable]
    public class TeamSettings
    {
        [Tooltip("How far a player reveals the map around them (not through walls), metres.")]
        public float RevealRadius = 14f;
        [Tooltip("How far a player outside the building reveals the map (the gas hides everything further), metres.")]
        public float OutsideRevealRadius = 4f;
        [Tooltip("Seconds a ping stays on screen and on the map.")]
        public float PingDuration = 8f;
        [Tooltip("How far a ping reaches along the view, metres.")]
        public float PingRange = 80f;
        [Tooltip("Seconds a marked robot or thing is shown through walls to the whole team.")]
        public float MarkDuration = 12f;
        [Tooltip("How far a robot can be marked, metres.")]
        public float MarkRange = 45f;
        [Tooltip("Minimum seconds between two callouts of one player (no spamming).")]
        public float Cooldown = 0.5f;
    }

    /// <summary>
    /// The team's pings on this peer (pure, unit tested). One "here" ping per player: a new one replaces the old.
    /// A marked robot keeps one entry per robot. Expired pings go away.
    /// </summary>
    public sealed class PingBoard
    {
        readonly List<TeamPing> m_Pings = new();
        readonly Dictionary<ulong, float> m_LastCallout = new();

        public IReadOnlyList<TeamPing> Active => m_Pings;
        public int Version { get; private set; }

        public void Add(TeamPing p)
        {
            for (int i = m_Pings.Count - 1; i >= 0; i--)
            {
                var o = m_Pings[i];
                bool same = p.Kind switch
                {
                    PingKind.Here => o.Kind == PingKind.Here && o.Owner == p.Owner,
                    PingKind.Help => o.Kind == PingKind.Help && o.Owner == p.Owner,
                    PingKind.Thing => o.Kind == PingKind.Thing && (o.Position - p.Position).sqrMagnitude < 0.25f, // the same thing marked again
                    PingKind.Linus => o.Kind == PingKind.Linus, // (one Linus, whoever calls)
                    _ => o.Kind == PingKind.Enemy && o.Target == p.Target,
                };
                if (same) m_Pings.RemoveAt(i);
            }
            m_Pings.Add(p);
            Version++;
        }

        public void Expire(float now)
        {
            // (asked every frame: a loop, not RemoveAll with a lambda that captures the time)
            int removed = 0;
            for (int i = m_Pings.Count - 1; i >= 0; i--)
                if (now >= m_Pings[i].Until) { m_Pings.RemoveAt(i); removed++; }
            if (removed > 0) Version++;
        }

        /// <summary>This player is calling for help now (a Help ping of theirs is up).</summary>
        public bool Calling(ulong owner)
        {
            foreach (var p in m_Pings) if (p.Kind == PingKind.Help && p.Owner == owner) return true;
            return false;
        }

        /// <summary>The mark of Linus's last call, while it lasts.</summary>
        public bool LinusCalled(out TeamPing call)
        {
            foreach (var p in m_Pings) if (p.Kind == PingKind.Linus) { call = p; return true; }
            call = default;
            return false;
        }

        public void Clear()
        {
            if (m_Pings.Count == 0) return;
            m_Pings.Clear();
            Version++;
        }

        /// <summary>Server: may this player call out again (not faster than <paramref name="cooldown"/>)? Records the call if so.</summary>
        public bool TryCallout(ulong owner, float now, float cooldown)
        {
            if (m_LastCallout.TryGetValue(owner, out var last) && now - last < cooldown) return false;
            m_LastCallout[owner] = now;
            return true;
        }
    }
}
