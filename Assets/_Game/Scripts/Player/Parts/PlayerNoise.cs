using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The noise a player makes: the owner's steps and voice for the HUD's meter, sent to the server, which makes the robots hear it.
    /// </summary>
    public sealed class PlayerNoise
    {
        // what it takes from the run (null with no game)
        static GameStats Stats => Run.Stats;

        readonly PlayerController m_Player;

        internal PlayerNoise(PlayerController owner)
        {
            m_Player = owner;
        }

        internal void UpdateNoise()
        {
            float radius = m_Player.m_Footsteps.Tick(m_Player.Motor.HorizontalSpeed, m_Player.Motor.Grounded && !m_Player.Downed, m_Player.Crouching, m_Player.IsSprinting, Time.deltaTime);
            if (radius > 0f) EmitNoise(radius);
            UpdateCough();
        }

        double m_CoughCheckedAt = double.NaN;

        /// <summary>Owner: hurt lungs cough now and then (<see cref="TraumaRules.Coughs"/>) — a noise robots hear; every peer plays the sound by the same rule.</summary>
        void UpdateCough()
        {
            double now = Session.ServerTime;
            double from = double.IsNaN(m_CoughCheckedAt) ? now : m_CoughCheckedAt;
            m_CoughCheckedAt = now;
            if (m_Player.Downed || !TraumaRules.Has(m_Player.Traumas, Trauma.Lungs)) return;
            if (TraumaRules.Coughs(m_Player.CoughSeed, from, now, m_Player.TraumaTuning)) EmitNoise(m_Player.TraumaTuning.CoughNoise);
        }

        /// <summary>
        /// Owner: a noise the server makes for the robots (the voice: VoiceHub; a thing used or moved: <see cref="MadeServer"/>)
        /// — the HUD's speaker shows it like a step.
        /// </summary>
        public void ShowNoise(float radius)
        {
            if (radius <= 0f) return;
            if (Time.time - LastNoiseTime > 0.3f || radius >= LastNoiseRadius) LastNoiseRadius = radius;
            LastNoiseTime = Time.time;
        }

        public float LastNoiseRadius { get; private set; }

        public float LastNoiseTime { get; private set; } = -10f;

        internal void EmitNoise(float radius)
        {
            LastNoiseRadius = radius;
            LastNoiseTime = Time.time;
            m_Player.Link.SendNoise(m_Player.transform.position, radius);
        }

        /// <summary>Seconds between two noises of the same work: its sounds come faster than the robots need to hear them.</summary>
        const float WorkEvery = 0.5f;

        float m_NextWork;

        /// <summary>Owner: its hands are at work (a dial, keys, a screw): robots hear it now and then while it goes on.</summary>
        internal void WorkNoise(float radius)
        {
            if (radius <= 0f || Time.time < m_NextWork) return;
            m_NextWork = Time.time + WorkEvery;
            EmitNoise(radius);
        }

        /// <summary>Server: what this player just did was heard this far (0: not at all).</summary>
        internal void MadeServer(float radius)
        {
            if (radius > 0f) OnNoiseRequest(m_Player.transform.position, radius);
        }

        /// <summary>Server: the owner made a noise.</summary>
        public void OnNoiseRequest(Vector3 position, float radius)
        {
            if (m_Player.Downed || m_Player.Invisible) return; // the invisibility cheat: robots ignore m_Player player completely
            NoiseSystem.EmitServer(position, Mathf.Min(radius, 20f), m_Player.ClientId);
            if (radius > Tuning.Player.Noise.ScrewRadius) Stats?.NoteServer(m_Player, StatKind.Noise); // (louder than any work: a run, a hard landing, not a step)
        }
    }
}
