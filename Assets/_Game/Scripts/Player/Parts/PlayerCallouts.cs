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
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static PingBoard Pings => Run.Pings;
        static IRunView View => Run.View;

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
            if (m_Player.KnockedOut && !UiFocus.PauseMenu && Controls.Pressed(GameAction.CallHelp) && InRun)
            {
                m_Player.Link.SendPing(m_Player.transform.position + Vector3.up * 0.4f);
                return;
            }
            // Knocked out: still a teammate — pings and marks from the eyes of the one being watched.
            bool canCall = !m_Player.Downed || m_Player.Watching != null;
            if (UiFocus.PauseMenu || !canCall || m_Player.CursorMode || m_Player.Camera == null || !InRun) return;
            if (Controls.PingPressed()) Callout(true);
        }

        int[] m_Layers;

        internal bool ShownCalling;

        /// <summary>
        /// Every peer: a player calling for help (<see cref="PingKind.Help"/>) is drawn through walls like a marked robot — their
        /// body on the Marked layer — while the call lasts.
        /// </summary>
        internal void ShowCalling()
        {
            bool calling = InRun && Pings.Calling(m_Player.ClientId);
            if (calling == ShownCalling || m_Player.Visual == null) return;
            ShownCalling = calling;
            Stealth.Level.XrayPasses.Use(m_Player, Stealth.Enemies.Detector.XrayLayer, calling);
            var rs = m_Player.Visual.GetComponentsInChildren<Renderer>(true);
            if (calling) { m_Layers = new int[rs.Length]; for (int i = 0; i < rs.Length; i++) m_Layers[i] = rs[i].gameObject.layer; }
            for (int i = 0; i < rs.Length; i++)
                rs[i].gameObject.layer = calling ? Stealth.Enemies.Detector.XrayLayer : (m_Layers != null && i < m_Layers.Length ? m_Layers[i] : 0);
        }

        /// <summary>Owner: ping where the crosshair points, or mark the robot in it (falls back to a ping). Also a test hook.</summary>
        public void Callout(bool mark)
        {
            if (m_Player.Camera == null) return;
            var eye = m_Player.Camera.transform.position;
            var forward = m_Player.Camera.transform.forward;
            if (m_Player.UsingTerminal != null && m_Player.Camera.transform.parent != null)
            {
                // at a terminal the camera is at its monitors: a callout still comes from the player's own eyes
                eye = m_Player.Camera.transform.parent.position;
                forward = m_Player.Camera.transform.parent.forward;
            }
            var view = (position: eye, forward: forward);
            if (mark)
            {
                var target = PlayerCallouts.MarkTarget(view.position, view.forward, Team.MarkRange, m_Player.UsingTerminal != null ? m_Player.TerminalView : null);
                if (target != null)
                {
                    m_Player.Link.SendMark(target);
                    return;
                }
                // not a robot: a thing (loot, a crate, a panel…) — marked for the team in yellow-green
                if (MarkedThings.Target(view.position, view.forward, Team.MarkRange, out var point) != null)
                {
                    m_Player.Link.SendMarkThing(point);
                    return;
                }
            }
            if (!Physics.Raycast(view.position, view.forward, out var hit, Team.PingRange, Perception.SightMask, QueryTriggerInteraction.Ignore)) return;
            var spot = hit.point + hit.normal * 0.05f;
            m_Player.Link.SendPing(spot);
        }

        /// <summary>Server: the owner hides in the hatch or climbs out of it.</summary>
        public void OnHatchRequest(bool hide)
        {
            if (!hide) { m_Player.InHatch = false; return; }
            if (m_Player.Downed || !InRun || View.Phase != RunPhase.Playing) return;
            int hatch = Hatch.IndexNear(m_Player.transform.position);
            if (hatch < 0) return;
            m_Player.InHatch = true;
            m_Player.HatchIndex = hatch;
        }

        /// <summary>Server: the team left the house (or a new one starts).</summary>
        public void LeaveHatchServer() => m_Player.InHatch = false;

        /// <summary>Server: a house starts with the team sitting in its entry hatch.</summary>
        public void EnterHatchServer(int hatch)
        {
            m_Player.InHatch = true;
            m_Player.HatchIndex = hatch;
        }

        /// <summary>
        /// The robot / device the player aims at: the crosshair ray hits its body, or it is within a few degrees of the
        /// view and in plain sight (small devices are hard to hit exactly).
        /// </summary>
        public static Detector MarkTarget(Vector3 eye, Vector3 forward, float range, Detector except = null)
        {
            if (Physics.Raycast(eye, forward, out var direct, range, Perception.SightMask, QueryTriggerInteraction.Ignore))
            {
                var hit = direct.collider.GetComponentInParent<Detector>();
                if (hit != null && !hit.IsHacked && hit != except) return hit;
            }
            Detector best = null;
            float bestAngle = 5f;
            foreach (var d in Detector.All)
            {
                var to = d.Position - eye;
                float dist = to.magnitude;
                if (dist > range || dist < 0.01f || d.IsHacked || d == except) continue;
                float angle = Vector3.Angle(forward, to);
                if (angle >= bestAngle) continue;
                if (Physics.Raycast(eye, to / dist, out var block, dist - 0.6f, Perception.SightMask, QueryTriggerInteraction.Ignore)
                    && block.collider.GetComponentInParent<Detector>() != d) continue;
                best = d;
                bestAngle = angle;
            }
            return best;
        }
    }
}
