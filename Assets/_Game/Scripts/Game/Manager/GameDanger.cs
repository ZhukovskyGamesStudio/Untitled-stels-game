using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The house's awareness of the team (server): its clock runs from the moment the first player came up into the house
    /// and jumps forward with what the team does (<see cref="Awareness"/>); the awareness is that clock over the house's
    /// time. The robots follow its stage themselves (<see cref="RobotController"/>); at full awareness armed guards come in
    /// through the street doors, one after another.
    /// </summary>
    public sealed class GameDanger
    {
        readonly GameManager m_Game;

        internal GameDanger(GameManager owner)
        {
            m_Game = owner;
        }

        int m_ArmedGuards;
        float m_FullAt = -1f;
        readonly Dictionary<int, float> m_ComputerAt = new();
        readonly Dictionary<ulong, float> m_SpottedAt = new();

        /// <summary>Server: the team did something the house notices — its awareness jumps (every peer sees the clock jump).</summary>
        public void RaiseDangerServer(DangerEvent what)
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || !m_Game.HouseClockRuns) return;
            float seconds = Awareness.Seconds(what, m_Game.AwarenessTime, Tuning.Run.Rules.Awareness);
            if (seconds > 0f) m_Game.HouseClockAt = Awareness.Jump(m_Game.HouseClockAt, seconds);
        }

        /// <summary>
        /// Server: a player used computer <paramref name="key"/> (a terminal, a vault console): the house notices — the same
        /// one again only after <see cref="AwarenessSettings.ComputerCooldown"/>.
        /// </summary>
        public void ComputerUsedServer(int key)
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || !m_Game.HouseClockRuns) return;
            float last = m_ComputerAt.TryGetValue(key, out var at) ? at : float.NegativeInfinity;
            if (!Awareness.ComputerCounts(last, Time.time, Tuning.Run.Rules.Awareness)) return;
            m_ComputerAt[key] = Time.time;
            RaiseDangerServer(DangerEvent.Computer);
        }

        /// <summary>
        /// Server: robot <paramref name="robot"/> (its network id) of <paramref name="faction"/> spotted a player — a little
        /// awareness, the same robot again only after <see cref="AwarenessSettings.SpottedCooldown"/>; a renegade's is nothing.
        /// </summary>
        public void SpottedServer(ulong robot, Faction faction)
        {
            var s = Tuning.Run.Rules.Awareness;
            if (!Awareness.TellsTheHouse(faction) || !m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || !m_Game.HouseClockRuns) return;
            float last = m_SpottedAt.TryGetValue(robot, out var at) ? at : float.NegativeInfinity;
            if (!Awareness.SpottingCounts(last, Time.time, s)) return;
            m_SpottedAt[robot] = Time.time;
            RaiseDangerServer(DangerEvent.Spotted);
        }

        /// <summary>Computer keys: a security terminal by its index, a vault console by its index (apart from the terminals).</summary>
        public static int TerminalKey(int terminal) => terminal;
        public static int ConsoleKey(int console) => 100000 + console;

        /// <summary>Server: a house starts — calm, nobody has come yet.</summary>
        internal void BeginHouseDangerServer()
        {
            m_ArmedGuards = 0;
            m_FullAt = -1f;
            m_ComputerAt.Clear();
            m_SpottedAt.Clear();
        }

        /// <summary>
        /// Server, every frame of a house the team is up in: once the awareness is full, armed guards come in through the
        /// street doors one after another (<see cref="AwarenessSettings.ArmedGuards"/>), quietly.
        /// </summary>
        internal void UpdateAwarenessServer(LevelLayout layout)
        {
            var s = Tuning.Run.Rules.Awareness;
            if (m_Game.AwarenessStage < AwarenessStage.Full) return;
            if (m_FullAt < 0f) { m_FullAt = Time.time; Debug.Log($"[Game] The house is fully aware (clock {m_Game.HouseClock:0} s of {m_Game.AwarenessTime:0} s)"); }
            if (m_ArmedGuards >= Awareness.ArmedDue(Time.time - m_FullAt, s)) return;
            var (at, facing) = StreetDoor(layout, m_ArmedGuards);
            m_ArmedGuards++;
            if (m_Game.SpawnRobotServer(RobotRoster.ArmedGuard, at, facing) == null) return; // (no banner: the user's call, 2026-12-02)
            Debug.Log($"[Game] Armed guard #{m_ArmedGuards} at {at}");
        }

        /// <summary>
        /// Where the <paramref name="n"/>-th armed guard comes in: just inside a street door of the street's floor — the doors
        /// furthest from the players first, in turn — or, a house without one, the ground floor's spot furthest from them.
        /// </summary>
        (Vector3, Quaternion) StreetDoor(LevelLayout layout, int n)
        {
            var doors = new List<(Vector3 at, Vector3 inward, float far)>();
            // the street's floor: the lowest one with a street door (a block over a technical basement has it a floor up)
            int street = int.MaxValue;
            foreach (var d in layout.Doorways)
                if (d.Kind == EdgeType.Door && d.Exterior) street = Mathf.Min(street, d.Floor);
            foreach (var d in layout.Doorways)
            {
                if (d.Kind != EdgeType.Door || !d.Exterior || d.Floor != street) continue;
                var across = d.Rotation * Vector3.forward;
                across.y = 0f;
                if (across.sqrMagnitude < 1e-4f) continue;
                across.Normalize();
                // inside is the side a room of the house is on
                var inward = layout.RoomAt(d.Position + across * 1.5f + Vector3.up * 0.3f) != null ? across
                    : layout.RoomAt(d.Position - across * 1.5f + Vector3.up * 0.3f) != null ? -across : Vector3.zero;
                if (inward == Vector3.zero) continue;
                var spot = d.Position + inward * 1.5f;
                if (!NavMesh.SamplePosition(spot, out var hit, 2f, NavMesh.AllAreas)) continue;
                float far = float.MaxValue;
                foreach (var p in PlayerController.All) far = Mathf.Min(far, Vector3.Distance(hit.position, p.transform.position));
                doors.Add((hit.position, inward, far));
            }
            if (doors.Count == 0) return (m_Game.FurthestEntry(layout), Quaternion.identity);
            doors.Sort((a, b) => b.far.CompareTo(a.far));
            var door = doors[n % doors.Count];
            return (door.at, Quaternion.LookRotation(door.inward));
        }
    }
}
