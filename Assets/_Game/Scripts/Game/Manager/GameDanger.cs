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
    /// The run's danger (server): the house's clock is the danger — it runs by itself, jumps forward with what the team
    /// does (<see cref="Escalation"/>) and starts each house with a share of the last one's. The reinforcements, the zone
    /// their kinds come from and the armed guards all read that one clock.
    /// </summary>
    public sealed class GameDanger
    {
        readonly GameManager m_Game;

        internal GameDanger(GameManager owner)
        {
            m_Game = owner;
        }

        internal float CarriedDanger;

        int m_ArmedGuards;

        bool m_RedAnnounced;

        /// <summary>Server: the team did something the house notices — its clock jumps forward (every peer sees it jump).</summary>
        public void RaiseDangerServer(DangerEvent what)
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || m_Game.HouseClockAt <= 0) return;
            float seconds = Escalation.Seconds(what, m_Game.Run.Settings.Escalation);
            if (seconds > 0f) m_Game.HouseClockAt -= seconds;
        }

        /// <summary>Server: a new run starts calm.</summary>
        internal void ResetDangerServer() => CarriedDanger = 0f;

        /// <summary>Server: a house starts — nobody has come yet.</summary>
        internal void BeginHouseDangerServer()
        {
            m_ArmedGuards = 0;
            m_RedAnnounced = false;
        }

        /// <summary>
        /// Server: late on the house's clock armed guards come in, one after another (<see cref="EscalationSettings.ArmedAfter"/>):
        /// the sign that it is time to leave. Announced once when the red robots start coming, and with every armed guard.
        /// </summary>
        internal void UpdateEscalation(LevelLayout layout)
        {
            var s = m_Game.Run.Settings.Escalation;
            float clock = m_Game.HouseClock;
            if (!m_RedAnnounced && Escalation.Tier(clock, s) == DangerZone.Red)
            {
                m_RedAnnounced = true; // (no banner: the clock's card going red says it — the user's call, 2026-12-02)
            }
            if (m_ArmedGuards >= Escalation.ArmedDue(clock, s)) return;
            m_ArmedGuards++;
            var at = m_Game.FurthestEntry(layout);
            if (m_Game.SpawnRobotServer(RobotRoster.ArmedGuard, at, Quaternion.identity) == null) return; // (no banner: the user's call, 2026-12-02)
            Debug.Log($"[Game] Armed guard #{m_ArmedGuards} at {at} (clock {clock:0} s)");
        }
    }
}
