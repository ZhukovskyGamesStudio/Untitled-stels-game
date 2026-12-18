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
    /// Knocked-out and held players (server): a carrier is sent for a body the servants put down, a lone player comes
    /// round by themself a few times a house, a sleeper wakes in the ward, and the run is lost when everybody lies with
    /// nobody coming back (<see cref="CaptiveRules"/>).
    /// </summary>
    public sealed class GameCaptives
    {
        readonly GameManager m_Game;

        internal GameCaptives(GameManager owner)
        {
            m_Game = owner;
        }

        int m_SoloRescues;

        float m_NextCaptiveCheck;

        /// <summary>Server: a house starts — the lone player's rescues are back.</summary>
        internal void BeginHouseCaptivesServer() => m_SoloRescues = 0;

        /// <summary>Server, every frame of a house: true when the run is lost (everybody is down for good).</summary>
        internal bool UpdateCaptivesServer()
        {
            var s = Tuning.Player.Captive;
            int players = PlayerController.All.Count, out_ = 0, asleep = 0;
            bool check = Time.time >= m_NextCaptiveCheck;
            if (check) m_NextCaptiveCheck = Time.time + 0.5f;
            foreach (var p in PlayerController.All)
            {
                if (!p.KnockedOut) continue;
                out_++;
                float lying = Time.time - p.HeldSince;
                if (p.Captive == CaptiveKind.Ward)
                {
                    asleep++;
                    if (lying >= s.WardSleep) WakeInWardServer(p);
                    continue;
                }
                float after = CaptiveRules.SoloRescueAfter(p.Captive, players, m_SoloRescues, s);
                if (after >= 0f && lying >= after)
                {
                    m_SoloRescues++;
                    p.Captivity.FreeServer();
                    m_Game.Banner(Loc.Pack("banner.came_round", s.SoloRescues - m_SoloRescues));
                    continue;
                }
                if (check && p.CanBeCarried && CaptiveRules.Carried(p.DownedBy) && lying >= s.CarrierDelay
                    && (p.Fetcher == null || !p.Fetcher.Hauling)) SendCarrierServer(p, s.CarrierRange);
            }
            return CaptiveRules.Wiped(players, out_, asleep, m_SoloRescues < s.SoloRescues);
        }

        /// <summary>Server: the nearest free servant that carries players goes for this body.</summary>
        void SendCarrierServer(PlayerController body, float range)
        {
            RobotController best = null;
            float bestDistance = range;
            foreach (var r in RobotController.Robots)
            {
                if (r == null || r.IsHacked || r.Hauling || r.Resting || !r.Traits.CarriesPlayers || r.Faction != Stealth.Level.Faction.Servant) continue;
                if (r.Carrier.GaveUpOn(body, Time.time)) continue; // (its way to the prison was blocked a moment ago)
                if (r.Brain != null && r.Brain.Recharging) continue; // (off to charge: it would go on to charge at the prison)
                float d = Vector3.Distance(r.transform.position, body.transform.position);
                if (d < bestDistance) { bestDistance = d; best = r; }
            }
            best?.FetchServer(body);
        }

        /// <summary>How many times each player woke in the nurse's bed this run (which after-effect comes next).</summary>
        readonly Scoped<Dictionary<ulong, int>> m_Wakes = new(Scope.Run, () => new Dictionary<ulong, int>());

        /// <summary>
        /// Server: the sleeper in the hospital bed wakes by themself, with one thing the sedative leaves
        /// (<see cref="AilmentRules.WakeWith"/>, <see cref="PlayerAilments"/>): a muddled head, the room swimming round,
        /// voices heard backwards or haunted ears — a few naps bring each of them once.
        /// </summary>
        void WakeInWardServer(PlayerController p)
        {
            p.Captivity.FreeServer();
            var wakes = m_Wakes.Value;
            wakes.TryGetValue(p.ClientId, out int wake);
            wakes[p.ClientId] = wake + 1;
            int seed = m_Game.RunSeed;
            switch (AilmentRules.WakeWith(LevelRandom.Mix(seed, Salt.Sedation, (int)p.ClientId), wake))
            {
                case Sedation.Dizzy: p.Ailments.DizzyServer(); break;
                case Sedation.Backwards: p.Ailments.HearBackwardsServer(); break;
                case Sedation.Haunted: p.Ailments.HauntServer(); break;
                case Sedation.Colours: p.Ailments.ColoursServer(); break;
                default: p.Ailments.MuddleServer(LevelRandom.Mix(seed, Salt.Muddle, (int)p.ClientId + wake * 31)); break;
            }
        }
    }
}
