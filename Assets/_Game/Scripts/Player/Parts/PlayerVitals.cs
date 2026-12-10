using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A player's health on the server: hit, knocked out, got up, brought back by the invulnerability cheat, full again for a new house; what changes goes to the replicated Hp and Downed.
    /// </summary>
    public sealed class PlayerVitals
    {
        // what it takes from the run (null with no game)
        static GameStats Stats => Run.Stats;

        readonly PlayerController m_Player;

        internal PlayerVitals(PlayerController owner)
        {
            m_Player = owner;
        }

        public void HitServer(Vector3 source, DownCause cause = DownCause.Servant)
        {
            if (!m_Player.IsServer || m_Player.Invulnerable) return;
            bool wasDown = m_Player.Downed;
            if (!m_Player.Health.TryHit(Time.time)) return;
            m_Player.DownedBy = cause;
            m_Player.HeldSince = Time.time;
            PublishHealth();
            if (m_Player.Downed && !wasDown) Stats?.NoteServer(m_Player, StatKind.Downs);
            var away = m_Player.transform.position - source;
            away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -m_Player.transform.forward;
            m_Player.Link.SendHitFeedback(away);
        }

        public void ReviveServer() => m_Player.Captivity.FreeServer();

        /// <summary>
        /// Server: the invulnerability cheat brings the player back at once — on their feet with full health (a gold heart
        /// kept), out of a robot's arms, a place, a net or a stun; a robot carrying them lets go (it sees them free).
        /// </summary>
        public void RestoreServer()
        {
            int had = m_Player.Health.Hp;
            m_Player.Health = HealthState.Full(Time.time, m_Player.m_HealthSettings);
            if (had > HealthState.MaxHp) m_Player.Health.Heal(had);
            m_Player.Captivity.ClearCaptivityServer();
            m_Player.Ailments.ClearAilmentsServer();
            PublishHealth();
        }

        public void ResetForLevelServer()
        {
            m_Player.Health = HealthState.Full(Time.time, m_Player.m_HealthSettings);
            m_Player.Captivity.ClearCaptivityServer();
            m_Player.Ailments.ClearAilmentsServer();
            m_Player.InHatch = false;
            PublishHealth();
        }

        internal void PublishHealth()
        {
            if (m_Player.Health.Downed && !m_Player.Downed) m_Player.m_DownedSince = Time.time;
            m_Player.Hp = m_Player.Health.Hp;
            m_Player.Downed = m_Player.Health.Downed;
        }

        /// <summary>Server: out at once, whatever the health (a sedative).</summary>
        public void KnockOutServer(DownCause cause)
        {
            if (!m_Player.IsServer || m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.Health.Knockout(Time.time);
            m_Player.DownedBy = cause;
            m_Player.HeldSince = Time.time;
            PublishHealth();
            Stats?.NoteServer(m_Player, StatKind.Downs);
        }

        /// <summary>Server: the owner passed out from the gas.</summary>
        public void OnGasKnockoutRequest()
        {
            if (m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.Health.Knockout(Time.time);
            m_Player.DownedBy = DownCause.Self;
            m_Player.HeldSince = Time.time;
            PublishHealth();
        }

        /// <summary>Server: the owner wants to get up (lying with HP left).</summary>
        public void OnGetUpRequest()
        {
            if (m_Player.Health.GetUp(Time.time)) PublishHealth();
        }
    }
}
