using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A player's health on the server: knocked out by a hit, the sedative or the gas, brought back by the invulnerability
    /// cheat, conscious again for a new house; the traumas the body carries (<see cref="TraumaRules"/>) — what changes goes to
    /// the replicated Downed and Traumas.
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
            if (!m_Player.Health.TryHit(Time.time)) return;
            m_Player.DownedBy = cause;
            m_Player.HeldSince = Time.time;
            PublishHealth();
            Stats?.NoteServer(m_Player, StatKind.Downs);
            var away = m_Player.transform.position - source;
            away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -m_Player.transform.forward;
            m_Player.Link.SendHitFeedback(away);
        }

        public void ReviveServer() => m_Player.Captivity.FreeServer();

        /// <summary>Server: the body's traumas are now <paramref name="traumas"/> (a fall, the gas, a cure).</summary>
        public void HurtServer(Trauma traumas)
        {
            if (!m_Player.IsServer) return;
            m_Player.Traumas = traumas;
        }

        /// <summary>
        /// Server: the invulnerability cheat brings the player back at once — on their feet with no traumas, out of a robot's
        /// arms, a place, a net or a stun; a robot carrying them lets go (it sees them free).
        /// </summary>
        public void RestoreServer()
        {
            m_Player.Health = HealthState.Fresh(Time.time, m_Player.m_HealthSettings);
            m_Player.Traumas = Trauma.None;
            m_Player.Captivity.ClearCaptivityServer();
            m_Player.Ailments.ClearAilmentsServer();
            PublishHealth();
        }

        /// <summary>Server: conscious for a new house; the traumas stay with the body.</summary>
        public void ResetForLevelServer()
        {
            m_Player.Health = HealthState.Fresh(Time.time, m_Player.m_HealthSettings);
            m_Player.Captivity.ClearCaptivityServer();
            m_Player.Ailments.ClearAilmentsServer();
            m_Player.InHatch = false;
            PublishHealth();
        }

        /// <summary>Server: a new run — whole again.</summary>
        public void ResetForRunServer()
        {
            m_Player.Traumas = Trauma.None;
            ResetForLevelServer();
        }

        internal void PublishHealth()
        {
            m_Player.Downed = m_Player.Health.Downed;
        }

        /// <summary>Server: out at once, whatever the grace (a sedative).</summary>
        public void KnockOutServer(DownCause cause)
        {
            if (!m_Player.IsServer || m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.Health.Knockout(Time.time);
            m_Player.DownedBy = cause;
            m_Player.HeldSince = Time.time;
            PublishHealth();
            Stats?.NoteServer(m_Player, StatKind.Downs);
        }

        /// <summary>Server: the owner passed out from the gas — the lungs are hurt, unless a gas mask is on.</summary>
        public void OnGasKnockoutRequest()
        {
            if (m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.Health.Knockout(Time.time);
            m_Player.DownedBy = DownCause.Self;
            m_Player.HeldSince = Time.time;
            var inv = m_Player.Inventory;
            HurtServer(TraumaRules.AfterGas(m_Player.Traumas, inv != null && inv.Backpack.Wears(ItemCatalog.GasMask)));
            PublishHealth();
        }
    }
}
