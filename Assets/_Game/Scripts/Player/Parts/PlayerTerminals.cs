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
    /// The player: security terminals (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerTerminals
    {
        readonly PlayerController m_Player;

        internal PlayerTerminals(PlayerController owner)
        {
            m_Player = owner;
        }

        internal SecurityCamera Steered;

        float m_TerminalSent;

        internal void SendTerminalState(int terminal, bool now)
        {
            if (!now && Time.time < m_TerminalSent) return;
            m_TerminalSent = Time.time + 0.1f;
            m_Player.Link.SendTerminal(terminal, null, 0f); // (no camera is steered from a terminal any more: its monitors show them all)
        }

        internal readonly List<Detector> TerminalList = new();

        internal int TerminalAt;

        internal float TerminalHold;

        /// <summary>How long E has been down at the terminal (−1: this press does not count — it sat us down, or it hacked).</summary>
        internal float TerminalPress = -1f;

        /// <summary>E let go after a short press: the way out of a terminal (pure but for its one field; <see cref="TerminalRules.Tap"/> is the length).</summary>
        bool TappedToLeave(bool held, float dt)
        {
            if (held)
            {
                if (TerminalPress >= 0f) TerminalPress += dt;
                return false;
            }
            bool tap = TerminalRules.IsTap(TerminalPress);
            TerminalPress = 0f;
            return tap;
        }

        internal bool TerminalWaitRelease;

        /// <summary>A key of the terminal pressed: sitting down at it, another robot on the hacking list.</summary>
        void TerminalKeySound() => Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.TerminalKey : null, m_Player.Hands, 0.7f, Audio.Sfx.Group.Items);

        /// <summary>
        /// Owner: E at a terminal sits down at it — no screen of the HUD: the eyes go to its monitors (<see cref="ShowTerminalView"/>),
        /// they show what it does (the cameras' pictures, the floors' maps, the hacking list). At the hacking terminal A/D (or the
        /// mouse buttons, the wheel) pick a robot on its list and holding E hacks it (a charge of the terminal is spent on the
        /// server). A tap of E or Esc stands up.
        /// </summary>
        internal void UpdateTerminal(bool holdE)
        {
            if (m_Player.UsingTerminal == null)
            {
                m_Player.TerminalTarget = m_Player.ReviveTarget == null && m_Player.HackTarget == null && m_Player.DoorTarget == null && m_Player.SafeTarget == null && m_Player.Cracking == null && m_Player.StorageTarget == null
                    ? SecurityTerminal.Near(m_Player.transform.position, m_Player.Hands, SecurityTerminal.Reach, m_Player.View) : null;
                if (m_Player.TerminalTarget != null && m_Player.TerminalTarget.Kind == TerminalKind.Doors) m_Player.TerminalTarget = null; // nothing to sit at: hold E to open the door
                if (m_Player.TerminalTarget != null && m_Player.TerminalTarget.Off) m_Player.TerminalTarget = null; // (an overload terminal burnt out: dead)
                if (m_Player.TerminalTarget == null || m_Player.CursorMode || !Controls.Pressed(GameAction.Interact)) return;
                m_Player.StartTerminal(m_Player.TerminalTarget);
                TerminalKeySound();
                return;
            }
            var t = m_Player.UsingTerminal;
            var to = t != null ? m_Player.transform.position - t.transform.position : Vector3.positiveInfinity;
            to.y = 0;
            // E again leaves — a tap of it: a hold is the hacking terminal's hack (Esc leaves too: LeaveModeOnEscape). The
            // jump and back keys no longer do: a finger on them kicked one out.
            if (t == null || to.magnitude > SecurityTerminal.Reach + 0.6f || TappedToLeave(Controls.Held(GameAction.Interact), Time.unscaledDeltaTime))
            {
                m_Player.StopTerminal();
                return;
            }
            SendTerminalState(t.Index, false);
            if (t.Kind == TerminalKind.Overload)
            {
                m_Player.TerminalView = null;
                TerminalList.Clear();
                if (t.Off) { m_Player.StopTerminal(); return; } // (it died under our hands: a few seconds after its overflow)
                TurnPowerDial(t);
                return;
            }
            if (t.Kind != TerminalKind.Hacking)
            {
                // the cameras and the map: all on the monitors at once — nothing to flip through, nothing to steer
                m_Player.TerminalView = null;
                TerminalList.Clear();
                return;
            }
            SecurityTerminal.Targets(t.Kind, t.transform.position, TerminalList);
            if (TerminalList.Count == 0) { m_Player.TerminalView = null; return; }
            var mouse = Mouse.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            int shown = TerminalAt;
            if (Controls.Pressed(GameAction.Right) || (mouse != null && mouse.leftButton.wasPressedThisFrame) || wheel < 0f) TerminalAt++;
            if (Controls.Pressed(GameAction.Left) || (mouse != null && mouse.rightButton.wasPressedThisFrame) || wheel > 0f) TerminalAt--;
            if (TerminalAt != shown) TerminalKeySound();
            int n = TerminalList.Count;
            TerminalAt = (TerminalAt % n + n) % n;
            var view = TerminalList[TerminalAt];
            if (view != m_Player.TerminalView) TerminalHold = 0f;
            m_Player.TerminalView = view;
            if (!holdE) TerminalWaitRelease = false;
            bool hacking = t.Charges > 0 && holdE && !TerminalWaitRelease && !view.IsHacked;
            if (!hacking) { TerminalHold = 0f; return; }
            TerminalHold += Time.deltaTime;
            if (TerminalHold < m_Player.Interaction.TerminalHackTime) return;
            TerminalHold = 0f;
            TerminalWaitRelease = true;
            TerminalPress = -1f; // this press was a hack, not a tap
            m_Player.Link.SendRemoteHack(view, t.Index);
        }

        /// <summary>
        /// Owner at a charging room's overload terminal: the wheel (or A/D, the mouse buttons) turns its power dial a step of
        /// 10 % (<see cref="ChargePower"/>) — the dial moves at once here, the server sets the docks (and at the top, overflows).
        /// </summary>
        void TurnPowerDial(SecurityTerminal t)
        {
            if (t.Spent) return;
            var mouse = Mouse.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            int step = 0;
            if (Controls.Pressed(GameAction.Right) || (mouse != null && mouse.leftButton.wasPressedThisFrame) || wheel > 0f) step++;
            if (Controls.Pressed(GameAction.Left) || (mouse != null && mouse.rightButton.wasPressedThisFrame) || wheel < 0f) step--;
            if (step == 0) return;
            int level = Mathf.Clamp(t.ShownLevel + step, 0, ChargePower.Steps);
            if (level == t.ShownLevel) return;
            t.PreviewLevel(level);
            m_Player.Link.SendUse(UseKind.Overload, ChargePower.Pack(t.Index, level));
            TerminalKeySound();
        }

        /// <summary>How far the eyes have gone from the head to the terminal's monitors (0..1) and how fast, a second.</summary>
        internal float TerminalLook;

        const float TerminalLookRate = 3.5f;

        /// <summary>
        /// Owner at a terminal: the eyes go to its monitors and stay there — in front of them, as far as it takes to see every
        /// lit one comfortably (<see cref="SecurityTerminal.ViewPose"/>), easing over from the head (like a safe's dial: no
        /// screen of the HUD, nothing to steer).
        /// </summary>
        internal void ShowTerminalView()
        {
            var t = m_Player.UsingTerminal;
            var head = m_Player.Camera.transform.parent;
            if (t == null || head == null || !t.ViewPose(m_Player.Camera.fieldOfView, m_Player.Camera.aspect, out var at, out var rotation)) return;
            TerminalLook = Mathf.MoveTowards(TerminalLook, 1f, TerminalLookRate * Time.unscaledDeltaTime);
            float k = TerminalLook * TerminalLook * (3f - 2f * TerminalLook);
            m_Player.Camera.transform.SetPositionAndRotation(Vector3.Lerp(head.position, at, k), Quaternion.Slerp(head.rotation, rotation, k));
        }

        /// <summary>
        /// Knocked out with a teammate still standing: the camera is theirs — exactly where their own camera is in their body
        /// (<see cref="ViewOffset"/>, <see cref="ViewTurn"/>, <see cref="ViewFov"/>: the head's height, bob, dip, shake, the
        /// look, a terminal's picture), and their head is not in the way (<see cref="UpdateOwnLook"/>); the mouse buttons
        /// switch between teammates. Back on your feet, the camera is yours again.
        /// </summary>
        internal void UpdateWatching()
        {
            PlayerController.Mates.Clear();
            var gm = GameManager.Instance;
            if (m_Player.KnockedOut && gm != null && gm.Phase == RunPhase.Playing)
                foreach (var p in PlayerController.All)
                    if (p != m_Player && p.IsSpawned && !p.KnockedOut) PlayerController.Mates.Add(p);
            if (PlayerController.Mates.Count == 0)
            {
                if (m_Player.Watching == null) return;
                m_Player.Watching = null;
                m_Player.Camera.transform.localPosition = Vector3.zero;
                m_Player.Camera.transform.localRotation = Quaternion.identity;
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && !UiFocus.PauseMenu)
            {
                if (mouse.leftButton.wasPressedThisFrame) m_Player.WatchIndex++;
                if (mouse.rightButton.wasPressedThisFrame) m_Player.WatchIndex--;
            }
            var mate = PlayerController.Mates[(m_Player.WatchIndex % PlayerController.Mates.Count + PlayerController.Mates.Count) % PlayerController.Mates.Count];
            if (m_Player.Watching == mate) PlayerRules.FollowView(ref m_Player.WatchOffset, ref m_Player.WatchTurn, mate.ViewOffset, mate.ViewTurn, Time.deltaTime);
            else { m_Player.WatchOffset = mate.ViewOffset; m_Player.WatchTurn = mate.ViewTurn; }
            m_Player.Watching = mate;
            // in their body's space: the camera stays in the head of the body as it is shown here
            var body = mate.transform;
            m_Player.Camera.transform.SetPositionAndRotation(body.position + body.rotation * m_Player.WatchOffset, body.rotation * m_Player.WatchTurn);
            m_Player.Camera.fieldOfView = mate.ViewFov; // (the motor sets our own again once we are up)
        }

        /// <summary>
        /// Server: a callout is in range of this player — or, while knocked out, of a teammate still standing (it is
        /// made through their eyes).
        /// </summary>
        internal bool WithinCallRange(Vector3 position, float range)
        {
            if ((position - m_Player.transform.position).magnitude <= range) return true;
            if (!m_Player.KnockedOut) return false;
            foreach (var p in PlayerController.All)
                if (p != m_Player && !p.KnockedOut && (position - p.transform.position).magnitude <= range) return true;
            return false;
        }

        /// <summary>
        /// Interactive objects are used by looking right at them (<see cref="LookTarget"/>); the autopilot (tests) and a
        /// player without a camera still use the old "anything within reach".
        /// </summary>
        bool UseLook => m_Player.Camera != null && !DevFlags.AutoInteract;

        /// <summary>The <typeparamref name="T"/> under the crosshair within <see cref="InteractionSettings.LookReach"/>, or null.</summary>
        T Aimed<T>() where T : Component => LookTarget.At<T>(m_Player.Camera.transform, m_Player.transform, m_Player.Interaction.LookReach, m_Player.Interaction.LookRadius);

        /// <summary>The robot / device to hack: the one looked at (or, for the autopilot, the nearest in reach).</summary>
        internal Detector FindHackTarget()
        {
            if (UseLook)
            {
                var looked = Aimed<Detector>();
                if (looked != null) return looked.CanBeHackedFrom(m_Player.transform.position, m_Player.HackReach) && looked.ReachableFrom(m_Player.Hands) ? looked : null;
                // devices without a body to hit (cameras, sensors, plates): the one closest to the crosshair, if close enough
                Detector bestLook = null;
                float bestAngle = m_Player.Interaction.LookAngle;
                var eye = m_Player.Camera.transform;
                foreach (var d in Detector.All)
                {
                    if (!d.CanBeHackedFrom(m_Player.transform.position, m_Player.HackReach) || !d.ReachableFrom(m_Player.Hands)) continue;
                    float angle = Vector3.Angle(eye.forward, d.Position - eye.position);
                    if (angle < bestAngle) { bestLook = d; bestAngle = angle; }
                }
                return bestLook;
            }
            Detector best = null;
            float bestDist = float.MaxValue;
            foreach (var d in Detector.All)
            {
                if (!d.CanBeHackedFrom(m_Player.transform.position, m_Player.HackReach) || (m_Player.View.HasValue && !m_Player.View.Value.At(d.transform.position + Vector3.up * 0.1f, d.Position, 0.45f)) ||
                    !d.ReachableFrom(m_Player.Hands)) continue;
                float dist = (d.transform.position - m_Player.transform.position).sqrMagnitude;
                if (dist < bestDist) { best = d; bestDist = dist; }
            }
            return best;
        }
    }
}
