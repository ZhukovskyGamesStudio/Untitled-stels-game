using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>
    /// What robots do to a player short of knocking them out (<see cref="AilmentRules"/>): a drone's net (hold E to tear
    /// out), a banshee's stun, the muddled head after the nurse's bed, the goo, smoke and gas left on the floor
    /// (<see cref="Hazards"/>). The server owns the net, the stun and the muddle; the owner reads the patches it stands in.
    /// </summary>
    public sealed class PlayerAilments
    {
        readonly PlayerController m_Player;

        internal PlayerAilments(PlayerController owner)
        {
            m_Player = owner;
        }

        internal AilmentSettings AilmentTuning = new();

        internal float Struggle, m_NettedAt;

        /// <summary>Client: the server's ailments of this player.</summary>
        public void ApplyAilments(bool netted, double stunnedUntil, Muddle muddle, double muddledUntil)
        {
            m_Player.Netted = netted;
            m_Player.StunnedUntil = stunnedUntil;
            m_Player.Muddled = muddle;
            m_Player.MuddledUntil = muddledUntil;
        }

        /// <summary>
        /// Owner: what the ailments do to this frame's input — a muddled head turns the keys round, a net or a stun holds
        /// the legs; holding E tears the net. Also reads the patches under the feet (goo slows, smoke blinds, gas is gas).
        /// </summary>
        internal PlayerInputState AilInput(PlayerInputState input)
        {
            double now = Session.ServerTime;
            Hazards.Expire(now);
            m_Player.InGoo = !m_Player.Downed && Hazards.At(HazardKind.Goo, m_Player.transform.position, now);
            m_Player.InSmoke = Hazards.At(HazardKind.Smoke, m_Player.transform.position, now);
            var muddle = m_Player.ActiveMuddle;
            input.Move = AilmentRules.Move(input.Move, muddle);
            input.Look = AilmentRules.Look(input.Look, muddle);
            if (m_Player.Netted || m_Player.Stunned)
            {
                input.Move = Vector2.zero;
                input.Jump = false;
                input.Sprint = false;
            }
            m_Player.Tearing = m_Player.Netted && !m_Player.Downed && !UiFocus.PauseMenu && Controls.Held(GameAction.Interact);
            if (m_Player.Tearing)
            {
                Struggle += Time.deltaTime;
                if (Struggle >= AilmentTuning.NetHoldTime)
                {
                    Struggle = 0f;
                    m_Player.Link.SendStruggle();
                }
            }
            else if (!m_Player.Netted) Struggle = 0f;
            return input;
        }

        /// <summary>Owner: share of the walking speed the ailments leave.</summary>
        internal float AilmentSpeed => AilmentRules.Speed(m_Player.InGoo, m_Player.Netted, m_Player.Stunned, AilmentTuning);

        /// <summary>Server: a net lands on the player.</summary>
        public void NetServer()
        {
            if (!m_Player.IsServer || m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.Netted = true;
            m_NettedAt = Time.time;
        }

        /// <summary>Server: the owner tore out of the net.</summary>
        public void OnStruggleRequest() => m_Player.Netted = false;

        /// <summary>Server: stunned for so many seconds (a banshee's shriek).</summary>
        public void StunServer(float seconds)
        {
            if (!m_Player.IsServer || m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.StunnedUntil = System.Math.Max(m_Player.StunnedUntil, Session.ServerTime + seconds);
        }

        /// <summary>Server: a muddled head for a while (which one — by the seeded number).</summary>
        public void MuddleServer(int seed)
        {
            if (!m_Player.IsServer) return;
            m_Player.Muddled = AilmentRules.Pick(seed);
            m_Player.MuddledUntil = Session.ServerTime + AilmentTuning.MuddleTime;
        }

        /// <summary>Server, every frame: a net falls off by itself in the end, and off a player who went down.</summary>
        internal void UpdateAilmentsServer()
        {
            if (m_Player.Netted && (m_Player.Downed || Time.time - m_NettedAt >= AilmentTuning.NetTimeout)) m_Player.Netted = false;
        }

        internal void ClearAilmentsServer()
        {
            m_Player.Netted = false;
            m_Player.StunnedUntil = 0;
            m_Player.MuddledUntil = 0;
            m_Player.Muddled = Muddle.None;
        }
    }
}
