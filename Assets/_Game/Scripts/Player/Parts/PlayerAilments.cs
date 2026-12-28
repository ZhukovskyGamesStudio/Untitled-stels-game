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
    /// out), a banshee's shriek that deafens, what the nurse's sedative leaves after her bed (a muddled head, the room swimming round,
    /// teammates heard backwards), the goo, smoke and gas left on the floor (<see cref="Hazards"/>). The server owns the
    /// net, the deafness and the sedative's after-effects; the owner reads the patches it stands in.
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
        public void ApplyAilments(bool netted, double deafUntil, Muddle muddle, double muddledUntil, double dizzyUntil, double backwardsUntil, double hauntedUntil, double coloursUntil)
        {
            m_Player.Netted = netted;
            m_Player.DeafUntil = deafUntil;
            m_Player.Muddled = muddle;
            m_Player.MuddledUntil = muddledUntil;
            m_Player.DizzyUntil = dizzyUntil;
            m_Player.BackwardsUntil = backwardsUntil;
            m_Player.HauntedUntil = hauntedUntil;
            m_Player.ColoursUntil = coloursUntil;
        }

        /// <summary>A smoke machine's cloud stands at <paramref name="feet"/> now.</summary>
        internal bool SmokeAt(Vector3 feet) => Hazards.At(HazardKind.Smoke, feet, Session.ServerTime);

        /// <summary>
        /// Owner: what the ailments do to this frame's input — a muddled head turns the keys round, a dizzy one turns and
        /// leans the view by itself, a net holds the legs; holding E tears the net. Also reads the patches under
        /// the feet (goo slows, smoke blinds, gas is gas).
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
            // the room swims round: the motor turns and leans the view (not a player lying down, not one at a safe's dial or a terminal: their look is held to it)
            float dizzy = m_Player.Downed || m_Player.CrackingSafe != null || m_Player.UsingTerminal != null ? 0f : AilmentRules.Dizziness(now, m_Player.DizzyUntil, AilmentTuning);
            m_Player.Motor.Spin = dizzy * AilmentRules.Spin(now, m_Player.DizzyUntil, AilmentTuning);
            m_Player.Motor.Tilt = dizzy * AilmentRules.Tilt(now, AilmentTuning);
            if (m_Player.Netted)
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
        internal float AilmentSpeed => AilmentRules.Speed(m_Player.InGoo, m_Player.Netted, AilmentTuning);

        /// <summary>Server: a net lands on the player.</summary>
        public void NetServer()
        {
            if (!m_Player.IsServer || m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.Netted = true;
            m_NettedAt = Time.time;
        }

        /// <summary>Server: the owner tore out of the net.</summary>
        public void OnStruggleRequest() => m_Player.Netted = false;

        /// <summary>Server: deaf to the whole game for <see cref="AilmentSettings.DeafTime"/>, then hearing comes back (a banshee's shriek; what is heard — <see cref="Stealth.Audio.AudioDirector"/>, on their own peer).</summary>
        public void DeafenServer()
        {
            if (!m_Player.IsServer || m_Player.Downed || m_Player.Invulnerable) return;
            m_Player.DeafUntil = System.Math.Max(m_Player.DeafUntil, Session.ServerTime + AilmentTuning.DeafTime);
        }

        /// <summary>Server: a muddled head for a while (which one — by the seeded number).</summary>
        public void MuddleServer(int seed)
        {
            if (!m_Player.IsServer) return;
            m_Player.Muddled = AilmentRules.Pick(seed);
            m_Player.MuddledUntil = Session.ServerTime + AilmentTuning.MuddleTime;
        }

        /// <summary>Server: the room swims round the player for a while (<see cref="AilmentRules.Spin"/>).</summary>
        public void DizzyServer()
        {
            if (!m_Player.IsServer) return;
            m_Player.DizzyUntil = Session.ServerTime + AilmentTuning.DizzyTime;
        }

        /// <summary>Server: the player hears the others' voices backwards for a while (<see cref="Stealth.Audio.VoicePlayback"/>).</summary>
        public void HearBackwardsServer()
        {
            if (!m_Player.IsServer) return;
            m_Player.BackwardsUntil = Session.ServerTime + AilmentTuning.BackwardsTime;
        }

        /// <summary>Server: the player's ears are haunted for a while (what they hear — <see cref="Stealth.Audio.AudioDirector"/>, on their own peer).</summary>
        public void HauntServer()
        {
            if (!m_Player.IsServer) return;
            m_Player.HauntedUntil = Session.ServerTime + AilmentTuning.HauntTime;
        }

        /// <summary>Server: the player's eyes go colour-mad for a while (what they see — <see cref="Stealth.Level.HauntedSight"/>, on their own peer).</summary>
        public void ColoursServer()
        {
            if (!m_Player.IsServer) return;
            m_Player.ColoursUntil = Session.ServerTime + AilmentTuning.ColoursTime;
        }

        /// <summary>Server, every frame: a net falls off by itself in the end, and off a player who went down.</summary>
        internal void UpdateAilmentsServer()
        {
            if (m_Player.Netted && (m_Player.Downed || Time.time - m_NettedAt >= AilmentTuning.NetTimeout)) m_Player.Netted = false;
        }

        internal void ClearAilmentsServer()
        {
            m_Player.Netted = false;
            m_Player.DeafUntil = 0;
            m_Player.MuddledUntil = 0;
            m_Player.Muddled = Muddle.None;
            m_Player.DizzyUntil = 0;
            m_Player.BackwardsUntil = 0;
            m_Player.HauntedUntil = 0;
            m_Player.ColoursUntil = 0;
        }
    }
}
