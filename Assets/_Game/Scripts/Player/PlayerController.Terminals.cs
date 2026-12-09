using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using Stealth.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>The player: security terminals (see <see cref="PlayerController"/>).</summary>
    public partial class PlayerController
    {
        // ------------------------------------------------------------------ security terminals

        /// <summary>Owner: the terminal being used (null = none) and, at the hacking terminal, the robot picked on its list.</summary>
        public SecurityTerminal UsingTerminal { get; private set; }

        /// <summary>Server: the terminal this player sits at (-1 none): cameras do not notice them.</summary>
        public int AtTerminal { get; private set; } = -1;
        SecurityCamera m_Steered;

        public void TerminalServer(int terminal, Detector steered, float yaw)
        {
            AtTerminal = terminal;
            var camera = terminal >= 0 ? steered as SecurityCamera : null;
            if (m_Steered != null && m_Steered != camera) m_Steered.ReleaseServer(this);
            m_Steered = camera;
            if (camera != null) camera.SteerServer(this, yaw);
        }

        float m_TerminalSent;

        void SendTerminalState(int terminal, bool now)
        {
            if (!now && Time.time < m_TerminalSent) return;
            m_TerminalSent = Time.time + 0.1f;
            Link.SendTerminal(terminal, null, 0f); // (no camera is steered from a terminal any more: its monitors show them all)
        }
        public Detector TerminalView { get; private set; }
        /// <summary>Owner at the hacking terminal: its list and which one is picked.</summary>
        public IReadOnlyList<Detector> TerminalTargets => m_TerminalTargets;
        public int TerminalIndex => m_TerminalIndex;
        public int TerminalViewNumber => m_TerminalIndex + 1;
        public int TerminalViewCount => m_TerminalTargets.Count;
        /// <summary>Owner: a terminal in reach (press E to use it), null if none.</summary>
        public SecurityTerminal TerminalTarget { get; private set; }
        /// <summary>0..1 of holding E at a hacking terminal.</summary>
        public float TerminalHackShare => m_TerminalHold / Mathf.Max(0.05f, m_Interaction.TerminalHackTime);

        readonly List<Detector> m_TerminalTargets = new();
        int m_TerminalIndex;
        float m_TerminalHold;
        /// <summary>How long E has been down at the terminal (−1: this press does not count — it sat us down, or it hacked).</summary>
        float m_TerminalPress = -1f;

        /// <summary>E let go after a short press: the way out of a terminal (pure but for its one field; <see cref="TerminalRules.Tap"/> is the length).</summary>
        bool TappedToLeave(bool held, float dt)
        {
            if (held)
            {
                if (m_TerminalPress >= 0f) m_TerminalPress += dt;
                return false;
            }
            bool tap = TerminalRules.IsTap(m_TerminalPress);
            m_TerminalPress = 0f;
            return tap;
        }

        /// <summary>Owner: Esc pressed while at a terminal, a safe's dial or a vault console — it leaves that (true), the pause menu stays shut.</summary>
        public bool LeaveModeOnEscape()
        {
            if (UsingTerminal == null && Cracking == null && AtConsole == null) return false;
            LeaveAllModes();
            return true;
        }
        bool m_TerminalWaitRelease;

        /// <summary>A key of the terminal pressed: sitting down at it, another robot on the hacking list.</summary>
        void TerminalKeySound() => Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.TerminalKey : null, Hands, 0.7f, Audio.Sfx.Group.Items);

        /// <summary>
        /// Owner: E at a terminal sits down at it — no screen of the HUD: the eyes go to its monitors (<see cref="ShowTerminalView"/>),
        /// they show what it does (the cameras' pictures, the floors' maps, the hacking list). At the hacking terminal A/D (or the
        /// mouse buttons, the wheel) pick a robot on its list and holding E hacks it (a charge of the terminal is spent on the
        /// server). A tap of E or Esc stands up.
        /// </summary>
        void UpdateTerminal(bool holdE)
        {
            if (UsingTerminal == null)
            {
                TerminalTarget = ReviveTarget == null && HackTarget == null && DoorTarget == null && SafeTarget == null && Cracking == null && StorageTarget == null
                    ? SecurityTerminal.Near(transform.position, Hands, SecurityTerminal.Reach, View) : null;
                if (TerminalTarget != null && TerminalTarget.Kind == TerminalKind.Doors) TerminalTarget = null; // nothing to sit at: hold E to open the door
                if (TerminalTarget != null && TerminalTarget.Off) TerminalTarget = null; // (an overload terminal burnt out: dead)
                if (TerminalTarget == null || CursorMode || !Controls.Pressed(GameAction.Interact)) return;
                StartTerminal(TerminalTarget);
                TerminalKeySound();
                return;
            }
            var t = UsingTerminal;
            var to = t != null ? transform.position - t.transform.position : Vector3.positiveInfinity;
            to.y = 0;
            // E again leaves — a tap of it: a hold is the hacking terminal's hack (Esc leaves too: LeaveModeOnEscape). The
            // jump and back keys no longer do: a finger on them kicked one out.
            if (t == null || to.magnitude > SecurityTerminal.Reach + 0.6f || TappedToLeave(Controls.Held(GameAction.Interact), Time.unscaledDeltaTime))
            {
                StopTerminal();
                return;
            }
            SendTerminalState(t.Index, false);
            if (t.Kind == TerminalKind.Overload)
            {
                TerminalView = null;
                m_TerminalTargets.Clear();
                if (t.Off) { StopTerminal(); return; } // (it died under our hands: a few seconds after its overflow)
                TurnPowerDial(t);
                return;
            }
            if (t.Kind != TerminalKind.Hacking)
            {
                // the cameras and the map: all on the monitors at once — nothing to flip through, nothing to steer
                TerminalView = null;
                m_TerminalTargets.Clear();
                return;
            }
            SecurityTerminal.Targets(t.Kind, t.transform.position, m_TerminalTargets);
            if (m_TerminalTargets.Count == 0) { TerminalView = null; return; }
            var mouse = Mouse.current;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            int shown = m_TerminalIndex;
            if (Controls.Pressed(GameAction.Right) || (mouse != null && mouse.leftButton.wasPressedThisFrame) || wheel < 0f) m_TerminalIndex++;
            if (Controls.Pressed(GameAction.Left) || (mouse != null && mouse.rightButton.wasPressedThisFrame) || wheel > 0f) m_TerminalIndex--;
            if (m_TerminalIndex != shown) TerminalKeySound();
            int n = m_TerminalTargets.Count;
            m_TerminalIndex = (m_TerminalIndex % n + n) % n;
            var view = m_TerminalTargets[m_TerminalIndex];
            if (view != TerminalView) m_TerminalHold = 0f;
            TerminalView = view;
            if (!holdE) m_TerminalWaitRelease = false;
            bool hacking = t.Charges > 0 && holdE && !m_TerminalWaitRelease && !view.IsHacked;
            if (!hacking) { m_TerminalHold = 0f; return; }
            m_TerminalHold += Time.deltaTime;
            if (m_TerminalHold < m_Interaction.TerminalHackTime) return;
            m_TerminalHold = 0f;
            m_TerminalWaitRelease = true;
            m_TerminalPress = -1f; // this press was a hack, not a tap
            Link.SendRemoteHack(view, t.Index);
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
            Link.SendUse(UseKind.Overload, ChargePower.Pack(t.Index, level));
            TerminalKeySound();
        }

        /// <summary>Owner: sit down at a terminal (also a test hook: <paramref name="waitRelease"/> false = E already counts).</summary>
        public void StartTerminal(SecurityTerminal terminal, bool waitRelease = true)
        {
            UsingTerminal = terminal;
            SendTerminalState(terminal.Index, true);
            TerminalView = null;
            m_TerminalIndex = 0;
            m_TerminalHold = 0f;
            m_TerminalWaitRelease = waitRelease; // the E that sat us down is not a hack
            m_TerminalPress = waitRelease ? -1f : 0f; // …nor a tap to leave
            m_TerminalLook = 0f;
        }

        /// <summary>Test hook: the next robot on the hacking terminal's list (as if D was pressed).</summary>
        public void NextTerminalViewForTest() => m_TerminalIndex++;

        /// <summary>Owner: stand up from the terminal; the camera is ours again.</summary>
        public void StopTerminal()
        {
            if (ReferenceEquals(UsingTerminal, null)) return;
            UsingTerminal = null;
            TerminalView = null;
            SendTerminalState(-1, true);
            m_TerminalHold = 0f;
            if (Camera == null) return;
            Camera.transform.localPosition = Vector3.zero;
            Camera.transform.localRotation = Quaternion.identity;
        }

        /// <summary>How far the eyes have gone from the head to the terminal's monitors (0..1) and how fast, a second.</summary>
        float m_TerminalLook;
        const float TerminalLookRate = 3.5f;

        /// <summary>
        /// Owner at a terminal: the eyes go to its monitors and stay there — in front of them, as far as it takes to see every
        /// lit one comfortably (<see cref="SecurityTerminal.ViewPose"/>), easing over from the head (like a safe's dial: no
        /// screen of the HUD, nothing to steer).
        /// </summary>
        void ShowTerminalView()
        {
            var t = UsingTerminal;
            var head = Camera.transform.parent;
            if (t == null || head == null || !t.ViewPose(Camera.fieldOfView, Camera.aspect, out var at, out var rotation)) return;
            m_TerminalLook = Mathf.MoveTowards(m_TerminalLook, 1f, TerminalLookRate * Time.unscaledDeltaTime);
            float k = m_TerminalLook * m_TerminalLook * (3f - 2f * m_TerminalLook);
            Camera.transform.SetPositionAndRotation(Vector3.Lerp(head.position, at, k), Quaternion.Slerp(head.rotation, rotation, k));
        }

        /// <summary>
        /// Knocked out with a teammate still standing: the camera is theirs — exactly where their own camera is in their body
        /// (<see cref="ViewOffset"/>, <see cref="ViewTurn"/>, <see cref="ViewFov"/>: the head's height, bob, dip, shake, the
        /// look, a terminal's picture), and their head is not in the way (<see cref="UpdateOwnLook"/>); the mouse buttons
        /// switch between teammates. Back on your feet, the camera is yours again.
        /// </summary>
        void UpdateWatching()
        {
            s_Mates.Clear();
            var gm = GameManager.Instance;
            if (KnockedOut && gm != null && gm.Phase == RunPhase.Playing)
                foreach (var p in All)
                    if (p != this && p.IsSpawned && !p.KnockedOut) s_Mates.Add(p);
            if (s_Mates.Count == 0)
            {
                if (Watching == null) return;
                Watching = null;
                Camera.transform.localPosition = Vector3.zero;
                Camera.transform.localRotation = Quaternion.identity;
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && !UiFocus.PauseMenu)
            {
                if (mouse.leftButton.wasPressedThisFrame) m_WatchIndex++;
                if (mouse.rightButton.wasPressedThisFrame) m_WatchIndex--;
            }
            var mate = s_Mates[(m_WatchIndex % s_Mates.Count + s_Mates.Count) % s_Mates.Count];
            if (Watching == mate) PlayerRules.FollowView(ref m_WatchOffset, ref m_WatchTurn, mate.ViewOffset, mate.ViewTurn, Time.deltaTime);
            else { m_WatchOffset = mate.ViewOffset; m_WatchTurn = mate.ViewTurn; }
            Watching = mate;
            // in their body's space: the camera stays in the head of the body as it is shown here
            var body = mate.transform;
            Camera.transform.SetPositionAndRotation(body.position + body.rotation * m_WatchOffset, body.rotation * m_WatchTurn);
            Camera.fieldOfView = mate.ViewFov; // (the motor sets our own again once we are up)
        }

        /// <summary>
        /// Server: a callout is in range of this player — or, while knocked out, of a teammate still standing (it is
        /// made through their eyes).
        /// </summary>
        bool WithinCallRange(Vector3 position, float range)
        {
            if ((position - transform.position).magnitude <= range) return true;
            if (!KnockedOut) return false;
            foreach (var p in All)
                if (p != this && !p.KnockedOut && (position - p.transform.position).magnitude <= range) return true;
            return false;
        }

        public void OnPingRequest(Vector3 position)
        {
            var gm = GameManager.Instance;
            if (gm == null || (AtTerminal < 0 && !WithinCallRange(position, Team.PingRange + 5f))) return;
            // knocked out, calling at their own body: a call for help (the team sees them through walls)
            bool help = KnockedOut && (position - transform.position).magnitude < 1.5f;
            gm.CalloutServer(ClientId, help ? PingKind.Help : PingKind.Here, position, null);
        }

        /// <summary>Server: the owner marked a thing (every peer finds it at this point and lights it through walls).</summary>
        public void OnMarkThingRequest(Vector3 point)
        {
            var gm = GameManager.Instance;
            if (gm == null || (AtTerminal < 0 && !WithinCallRange(point, Team.MarkRange + 5f))) return;
            gm.CalloutServer(ClientId, PingKind.Thing, point, null);
        }

        /// <summary>Server: the owner marked a robot / device.</summary>
        public void OnMarkRequest(Detector target)
        {
            var gm = GameManager.Instance;
            if (gm == null || target == null || target.IsHacked) return;
            // at a terminal the player looks through the house's cameras: the mark comes from there, not from their eyes
            if (AtTerminal < 0 && !WithinCallRange(target.Position, Team.MarkRange + 5f)) return;
            gm.CalloutServer(ClientId, PingKind.Enemy, target.Position, target);
        }

        /// <summary>
        /// Where the player looks: E works on what is under the crosshair, not on whatever is nearest (null for the
        /// autopilot that holds E, <see cref="DevFlags.AutoInteract"/>: it uses whatever is in reach).
        /// </summary>
        public Aim? View => DevFlags.AutoInteract ? null
            : Camera != null ? new Aim(Camera.transform.position, Camera.transform.forward) : new Aim(Hands, transform.forward);

        /// <summary>Where the player reaches from (chest height): hacking and cracking need a clear line from here.</summary>
        public Vector3 Hands => transform.position + Vector3.up * (Height * 0.7f);

        /// <summary>
        /// Interactive objects are used by looking right at them (<see cref="LookTarget"/>); the autopilot (tests) and a
        /// player without a camera still use the old "anything within reach".
        /// </summary>
        bool UseLook => Camera != null && !DevFlags.AutoInteract;

        /// <summary>The <typeparamref name="T"/> under the crosshair within <see cref="InteractionSettings.LookReach"/>, or null.</summary>
        T Aimed<T>() where T : Component => LookTarget.At<T>(Camera.transform, transform, m_Interaction.LookReach, m_Interaction.LookRadius);

        /// <summary>The robot / device to hack: the one looked at (or, for the autopilot, the nearest in reach).</summary>
        Detector FindHackTarget()
        {
            if (UseLook)
            {
                var looked = Aimed<Detector>();
                if (looked != null) return looked.CanBeHackedFrom(transform.position, HackReach) && looked.ReachableFrom(Hands) ? looked : null;
                // devices without a body to hit (cameras, sensors, plates): the one closest to the crosshair, if close enough
                Detector bestLook = null;
                float bestAngle = m_Interaction.LookAngle;
                var eye = Camera.transform;
                foreach (var d in Detector.All)
                {
                    if (!d.CanBeHackedFrom(transform.position, HackReach) || !d.ReachableFrom(Hands)) continue;
                    float angle = Vector3.Angle(eye.forward, d.Position - eye.position);
                    if (angle < bestAngle) { bestLook = d; bestAngle = angle; }
                }
                return bestLook;
            }
            Detector best = null;
            float bestDist = float.MaxValue;
            foreach (var d in Detector.All)
            {
                if (!d.CanBeHackedFrom(transform.position, HackReach) || (View.HasValue && !View.Value.At(d.transform.position + Vector3.up * 0.1f, d.Position, 0.45f)) ||
                    !d.ReachableFrom(Hands)) continue;
                float dist = (d.transform.position - transform.position).sqrMagnitude;
                if (dist < bestDist) { best = d; bestDist = dist; }
            }
            return best;
        }
    }
}
