using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The house's statistics: the server counts what each player does in a house (<see cref="HouseStats"/>); when the team
    /// drives off to the next one it sends everyone the titles, shown on the drive (UI.GameHUD).
    /// </summary>
    public sealed class GameStats
    {
        readonly GameManager m_Game;

        internal GameStats(GameManager owner)
        {
            m_Game = owner;
        }

        readonly HouseStats m_Stats = new();

        readonly Dictionary<PlayerController, (Vector3 at, bool inCar)> m_StatLast = new();

        /// <summary>Server: a house begins — nothing counted yet.</summary>
        internal void BeginHouseStatsServer()
        {
            m_Stats.Clear();
            m_StatLast.Clear();
        }

        /// <summary>Server: a player did something worth counting in the house.</summary>
        public void NoteServer(PlayerController player, StatKind kind, float amount = 1f)
        {
            if (!m_Game.IsServerSide || player == null || m_Game.Phase != RunPhase.Playing || Stealth.Level.ActiveLevel.Layout == null) return;
            m_Stats.Add(player.ClientId, kind, amount);
            // what the house notices moves its clock forward (the run's danger)
            if (kind == StatKind.Hacks) m_Game.Danger.RaiseDangerServer(DangerEvent.Hack);
            else if (kind == StatKind.Downs) m_Game.Danger.RaiseDangerServer(DangerEvent.Down);
        }

        public void NoteFallServer(PlayerController player) => NoteServer(player, StatKind.Falls);

        public void NoteHackServer(PlayerController player) => NoteServer(player, StatKind.Hacks);

        /// <summary>Server, every frame: the walking and the crouching are counted here.</summary>
        internal void UpdateStatsServer()
        {
            if (m_Game.Phase != RunPhase.Playing) return;
            float dt = Time.deltaTime;
            foreach (var p in PlayerController.All)
            {
                if (!p.IsSpawned) continue;
                var at = p.StepsAt; // (walking in the car: his own steps, not its road)
                if (m_StatLast.TryGetValue(p, out var last) && !p.Downed && p.SeatIndex < 0 && last.inCar == p.InCar)
                {
                    var d = at - last.at;
                    d.y = 0f;
                    float m = d.magnitude;
                    if (m < 3f) m_Stats.Add(p.ClientId, StatKind.Distance, m); // (a teleport is not a walk)
                    if (p.Crouching) m_Stats.Add(p.ClientId, StatKind.Crouch, dt);
                }
                m_StatLast[p] = (at, p.InCar);
            }
        }

        /// <summary>Server: the team drives off — everyone's titles to every peer.</summary>
        internal void SendHouseStatsServer()
        {
            var ids = new List<ulong>();
            foreach (var p in PlayerController.All) if (p.IsSpawned) ids.Add(p.ClientId);
            if (ids.Count == 0) return;
            ids.Sort();
            m_Game.Link.BroadcastHouseStats(HouseStats.Pack(m_Game.Level.Index + 1, m_Stats.Titles(ids)));
        }

        /// <summary>Every peer: the titles of the house just left.</summary>
        public void ReceiveHouseStats(string packed)
        {
            if (!HouseStats.Unpack(packed, out int house, m_Game.LastTitles)) return;
            m_Game.LastTitlesHouse = house;
            m_Game.LastTitlesAt = Time.time;
        }
    }
}
