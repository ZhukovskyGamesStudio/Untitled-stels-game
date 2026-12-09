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
    /// The player: pings, marks and the hatch (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerCallouts
    {
        readonly PlayerController m_Player;

        internal PlayerCallouts(PlayerController owner)
        {
            m_Player = owner;
        }

        internal TeamSettings Team => Tuning.Player.Team;

        /// <summary>
        /// Owner: the callout (Q, or the middle mouse button) marks the robot / device or the thing in the crosshair for the
        /// whole team, and calls "here!" on the spot when there is none — one key for both.
        /// </summary>
        internal void UpdateCallouts()
        {
            // knocked out: call the team to the body (seen through walls by everyone for a while)
            if (m_Player.KnockedOut && !UiFocus.PauseMenu && Controls.Pressed(GameAction.CallHelp) && GameManager.Instance != null)
            {
                m_Player.Link.SendPing(m_Player.transform.position + Vector3.up * 0.4f);
                return;
            }
            // Knocked out: still a teammate — pings and marks from the eyes of the one being watched.
            bool canCall = !m_Player.Downed || m_Player.Watching != null;
            if (UiFocus.PauseMenu || !canCall || m_Player.CursorMode || m_Player.Camera == null || GameManager.Instance == null) return;
            if (Controls.PingPressed()) m_Player.Callout(true);
        }

        int[] m_Layers;

        internal bool ShownCalling;

        /// <summary>
        /// Every peer: a player calling for help (<see cref="PingKind.Help"/>) is drawn through walls like a marked robot — their
        /// body on the Marked layer — while the call lasts.
        /// </summary>
        internal void ShowCalling()
        {
            var gm = GameManager.Instance;
            bool calling = gm != null && gm.Pings.Calling(m_Player.ClientId);
            if (calling == ShownCalling || m_Player.Visual == null) return;
            ShownCalling = calling;
            Stealth.Level.XrayPasses.Use(m_Player, Stealth.Enemies.Detector.XrayLayer, calling);
            var rs = m_Player.Visual.GetComponentsInChildren<Renderer>(true);
            if (calling) { m_Layers = new int[rs.Length]; for (int i = 0; i < rs.Length; i++) m_Layers[i] = rs[i].gameObject.layer; }
            for (int i = 0; i < rs.Length; i++)
                rs[i].gameObject.layer = calling ? Stealth.Enemies.Detector.XrayLayer : (m_Layers != null && i < m_Layers.Length ? m_Layers[i] : 0);
        }
    }
}
