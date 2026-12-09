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

        internal float Struggle, NettedAt;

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

        /// <summary>Server, every frame: a net falls off by itself in the end, and off a player who went down.</summary>
        internal void UpdateAilmentsServer()
        {
            if (m_Player.Netted && (m_Player.Downed || Time.time - NettedAt >= AilmentTuning.NetTimeout)) m_Player.Netted = false;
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
