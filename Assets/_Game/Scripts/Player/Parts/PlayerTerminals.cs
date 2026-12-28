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
        // what it takes from the run (null with no game)
        static IRunCommands Commands => Run.Commands;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        readonly PlayerController m_Player;

        internal PlayerTerminals(PlayerController owner)
        {
            m_Player = owner;
        }

        SecurityCamera m_Steered;

        public void TerminalServer(int terminal, Detector steered, float yaw)
        {
            m_Player.AtTerminal = terminal;
            var camera = terminal >= 0 ? steered as SecurityCamera : null;
            if (m_Steered != null && m_Steered != camera) m_Steered.ReleaseServer(m_Player);
            m_Steered = camera;
            if (camera != null) camera.SteerServer(m_Player, yaw);
        }

        float m_TerminalSent;

        void SendTerminalState(int terminal, bool now)
        {
            if (!now && Time.time < m_TerminalSent) return;
            m_TerminalSent = Time.time + 0.1f;
            m_Player.Link.SendTerminal(terminal, null, 0f); // (no camera is steered from a terminal any more: its monitors show them all)
        }

        internal readonly List<Detector> TerminalList = new();
        int m_ListedAt = -1;

        internal int TerminalAt;

        internal float TerminalHold;

        /// <summary>The floor the map terminal's big map shows (the wheel, A/D or the mouse buttons flip it).</summary>
        internal int Floor;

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
            if (m_Player.UsingTerminal == null && m_Player.Cracking == null && m_Player.AtConsole == null) return false;
            m_Player.SafeCracking.LeaveAllModes();
            return true;
        }

        bool m_TerminalWaitRelease;

        /// <summary>A key of the terminal pressed: sitting down at it, another robot on the hacking list.</summary>
        void TerminalKeySound()
        {
            Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.TerminalKey : null, m_Player.Hands, 0.7f, Audio.Sfx.Group.Items);
            m_Player.Noise.WorkNoise(Tuning.Player.Noise.KeysRadius);
        }

        /// <summary>
        /// Owner: E at a terminal sits down at it, the eyes go to its monitors (<see cref="ShowTerminalView"/>). At a map terminal
        /// the house's map opens over them on the whole screen (the HUD's big
        /// map, one floor at a time: the wheel, A/D or the mouse buttons flip the floors — user, 2026-12-14: the old way back);
        /// at the others they show what it does (the cameras' pictures, the hacking list). At the hacking terminal A/D (or the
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
                if (m_Player.TerminalTarget == null || m_Player.CursorMode || m_Player.FurnitureHit.Strikes || !Controls.Pressed(GameAction.Interact)) return;
                StartTerminal(m_Player.TerminalTarget);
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
                StopTerminal();
                return;
            }
            SendTerminalState(t.Index, false);
            if (t.Kind == TerminalKind.Overload)
            {
                m_Player.TerminalView = null;
                TerminalList.Clear();
                if (t.Off) { StopTerminal(); return; } // (it died under our hands: a few seconds after its overflow)
                TurnPowerDial(t);
                return;
            }
            if (t.Kind == TerminalKind.Map)
            {
                // the big map: a floor at a time
                m_Player.TerminalView = null;
                TerminalList.Clear();
                float scroll = Controls.Wheel;
                int step = (Controls.Pressed(GameAction.Right) || Controls.ClickPressed || scroll > 0f ? 1 : 0)
                         - (Controls.Pressed(GameAction.Left) || Controls.AltClickPressed || scroll < 0f ? 1 : 0);
                int floors = Mathf.Max(1, ActiveLevel.Layout != null ? ActiveLevel.Layout.Floors : 1);
                int floor = Mathf.Clamp(Floor + step, 0, floors - 1);
                if (floor != Floor)
                {
                    TerminalKeySound();
                    m_Player.HandWork.Flips(floor < Floor);
                }
                Floor = floor;
                return;
            }
            if (t.Kind != TerminalKind.Hacking)
            {
                // the cameras: all on the monitors at once — nothing to flip through, nothing to steer
                m_Player.TerminalView = null;
                TerminalList.Clear();
                return;
            }
            if (TerminalList.Count == 0 || m_ListedAt != Detector.Comings) // (the same robots and devices: the same list)
            {
                m_ListedAt = Detector.Comings;
                SecurityTerminal.Targets(t.Kind, t.transform.position, TerminalList);
            }
            if (TerminalList.Count == 0) { m_Player.TerminalView = null; return; }
            float wheel = Controls.Wheel;
            int shown = TerminalAt;
            if (Controls.Pressed(GameAction.Right) || Controls.ClickPressed || wheel < 0f) TerminalAt++;
            if (Controls.Pressed(GameAction.Left) || Controls.AltClickPressed || wheel > 0f) TerminalAt--;
            if (TerminalAt != shown)
            {
                TerminalKeySound();
                m_Player.HandWork.Flips(TerminalAt < shown);
            }
            int n = TerminalList.Count;
            TerminalAt = (TerminalAt % n + n) % n;
            var view = TerminalList[TerminalAt];
            if (view != m_Player.TerminalView) TerminalHold = 0f;
            m_Player.TerminalView = view;
            if (!holdE) m_TerminalWaitRelease = false;
            bool hacking = t.Charges > 0 && holdE && !m_TerminalWaitRelease && !view.IsHacked;
            if (!hacking) { TerminalHold = 0f; return; }
            TerminalHold += Time.deltaTime;
            if (TerminalHold < m_Player.Interaction.TerminalHackTime) return;
            TerminalHold = 0f;
            m_TerminalWaitRelease = true;
            m_TerminalPress = -1f; // this press was a hack, not a tap
            m_Player.Link.SendRemoteHack(view, t.Index);
        }

        /// <summary>
        /// Owner at a charging room's overload terminal: the wheel (or A/D, the mouse buttons) turns its power dial a step of
        /// 10 % (<see cref="ChargePower"/>) — the dial moves at once here, the server sets the docks (and at the top, overflows).
        /// </summary>
        void TurnPowerDial(SecurityTerminal t)
        {
            if (t.Spent) return;
            float wheel = Controls.Wheel;
            int step = 0;
            if (Controls.Pressed(GameAction.Right) || Controls.ClickPressed || wheel > 0f) step++;
            if (Controls.Pressed(GameAction.Left) || Controls.AltClickPressed || wheel < 0f) step--;
            if (step == 0) return;
            int level = Mathf.Clamp(t.ShownLevel + step, 0, ChargePower.Steps);
            if (level == t.ShownLevel) return;
            t.PreviewLevel(level);
            m_Player.UseActions.Use(UseKind.Overload, ChargePower.Pack(t.Index, level));
            TerminalKeySound();
        }

        /// <summary>Owner: sit down at a terminal (also a test hook: <paramref name="waitRelease"/> false = E already counts).</summary>
        public void StartTerminal(SecurityTerminal terminal, bool waitRelease = true)
        {
            m_Player.UsingTerminal = terminal;
            SendTerminalState(terminal.Index, true);
            m_Player.TerminalView = null;
            TerminalAt = 0;
            TerminalHold = 0f;
            Floor = Mathf.Max(0, LevelLayout.FloorOf(m_Player.transform.position.y)); // the map opens on the floor one stands on
            m_TerminalWaitRelease = waitRelease; // the E that sat us down is not a hack
            m_TerminalPress = waitRelease ? -1f : 0f; // …nor a tap to leave
            if (!m_AtKeys) m_TerminalLook = 0f;
        }

        /// <summary>Test hook: the next robot on the hacking terminal's list (as if D was pressed).</summary>
        public void NextTerminalViewForTest() => TerminalAt++;

        /// <summary>Owner: stand up from the terminal; the camera is ours again.</summary>
        public void StopTerminal()
        {
            if (ReferenceEquals(m_Player.UsingTerminal, null)) return;
            m_Player.UsingTerminal = null;
            m_Player.TerminalView = null;
            SendTerminalState(-1, true);
            TerminalHold = 0f;
            if (!m_AtKeys) m_TerminalLook = 0f; // (off the keys the look comes back by itself: LookBack)
        }

        /// <summary>How far the look has gone from where the head has it to the terminal's monitors (0..1) and how fast, a second.</summary>
        float m_TerminalLook;

        const float TerminalLookRate = 3.5f;

        /// <summary>The look is on the screens of a terminal the hands work, or on its way there or back; which way that is, and how wide (degrees).</summary>
        bool m_AtKeys;
        Quaternion m_ScreensLook;
        float m_ScreensFov;

        /// <summary>
        /// Owner at a terminal (like a safe's dial: no screen of the HUD but the map, nothing to steer): the view stays in the
        /// body's own eyes, which sit, stand or crouch before it with the hands on it, and only turns to the monitors, as wide as it
        /// takes to see every lit one and the hands (<see cref="SecurityTerminal.LookFrom"/>) — put before the monitors on its own,
        /// it was inside the chest that sat there.
        /// </summary>
        internal void ShowTerminalView(float dt)
        {
            var t = m_Player.UsingTerminal;
            var camera = m_Player.Camera;
            if (t == null) return;
            // (the camera is on the head itself, not under it: the motor has put it in the body's eyes this frame, and this goes on from there)
            if (!t.LookFrom(camera.transform.position, camera.aspect, out var look, out float fov)) return;
            (m_AtKeys, m_ScreensLook, m_ScreensFov) = (true, look, fov);
            m_TerminalLook = Mathf.MoveTowards(m_TerminalLook, 1f, TerminalLookRate * dt);
            LookAtScreens(camera);
        }

        /// <summary>The eyes stay where the body has them: only their look turns to the screens.</summary>
        void LookAtScreens(Camera camera)
        {
            float k = Mathf.SmoothStep(0f, 1f, m_TerminalLook);
            camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, m_ScreensLook, k);
            camera.fieldOfView = Mathf.Lerp(camera.fieldOfView, m_ScreensFov, k); // (the motor sets the player's own every frame)
        }

        /// <summary>Owner, away from a terminal the hands worked: the look comes back from the screens to where the head looks, as it went there.</summary>
        internal void LookBack(float dt)
        {
            if (!m_AtKeys) return;
            m_TerminalLook = Mathf.MoveTowards(m_TerminalLook, 0f, TerminalLookRate * dt);
            if (m_TerminalLook <= 0f || m_Player.Downed) { m_AtKeys = false; m_TerminalLook = 0f; }
            else LookAtScreens(m_Player.Camera);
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
            if (m_Player.Downed && InRun && View.Phase == RunPhase.Playing)
                foreach (var p in PlayerController.All)
                    if (p != m_Player && p.IsSpawned && !p.Downed) PlayerController.Mates.Add(p);
            if (PlayerController.Mates.Count == 0)
            {
                if (m_Player.Watching == null) return;
                m_Player.Watching = null;
                m_Player.Camera.transform.localPosition = Vector3.zero;
                m_Player.Camera.transform.localRotation = Quaternion.identity;
                return;
            }
            if (Controls.HasPointer && !UiFocus.PauseMenu)
            {
                if (Controls.ClickPressed) m_Player.WatchIndex++;
                if (Controls.AltClickPressed) m_Player.WatchIndex--;
            }
            var mate = PlayerController.Mates[(m_Player.WatchIndex % PlayerController.Mates.Count + PlayerController.Mates.Count) % PlayerController.Mates.Count];
            if (m_Player.Watching == mate) PlayerRules.FollowView(ref m_Player.WatchOffset, ref m_Player.WatchTurn, mate.ViewOffset, mate.ViewTurn, Time.deltaTime);
            else { m_Player.WatchOffset = mate.ViewOffset; m_Player.WatchTurn = mate.ViewTurn; }
            m_Player.Watching = mate;
            // in their body's space: the camera stays in the head of the body as it is shown here
            mate.CarriedView.HoldInCar(); // (in the car: in their place in it now, whichever of us comes first this frame)
            var body = mate.transform;
            m_Player.Camera.transform.SetPositionAndRotation(body.position + body.rotation * m_Player.WatchOffset, body.rotation * m_Player.WatchTurn);
            m_Player.Camera.fieldOfView = mate.ViewFov; // (the motor sets our own again once we are up)
        }

        /// <summary>
        /// Server: a callout is in range of this player — or, while knocked out, of a teammate still standing (it is
        /// made through their eyes).
        /// </summary>
        bool WithinCallRange(Vector3 position, float range)
        {
            if ((position - m_Player.transform.position).magnitude <= range) return true;
            if (!m_Player.Downed) return false;
            foreach (var p in PlayerController.All)
                if (p != m_Player && !p.Downed && (position - p.transform.position).magnitude <= range) return true;
            return false;
        }

        public void OnPingRequest(Vector3 position)
        {
            if (!InRun || (m_Player.AtTerminal < 0 && !WithinCallRange(position, m_Player.Callouts.Team.PingRange + 5f))) return;
            // knocked out, calling at their own body: a call for help (the team sees them through walls)
            bool help = m_Player.Downed && (position - m_Player.transform.position).magnitude < 1.5f;
            Commands.CalloutServer(m_Player.ClientId, help ? PingKind.Help : PingKind.Here, position, null);
        }

        /// <summary>Server: the owner marked a thing (every peer finds it at this point and lights it through walls).</summary>
        public void OnMarkThingRequest(Vector3 point)
        {
            if (!InRun || (m_Player.AtTerminal < 0 && !WithinCallRange(point, m_Player.Callouts.Team.MarkRange + 5f))) return;
            Commands.CalloutServer(m_Player.ClientId, PingKind.Thing, point, null);
        }

        /// <summary>Server: the owner marked a robot / device.</summary>
        public void OnMarkRequest(Detector target)
        {
            if (!InRun || target == null || target.IsHacked) return;
            // at a terminal the player looks through the house's cameras: the mark comes from there, not from their eyes
            if (m_Player.AtTerminal < 0 && !WithinCallRange(target.Position, m_Player.Callouts.Team.MarkRange + 5f)) return;
            Commands.CalloutServer(m_Player.ClientId, PingKind.Enemy, target.Position, target);
        }

        /// <summary>
        /// Interactive objects are used by looking right at them (<see cref="LookTarget"/>); the autopilot (tests) and a
        /// player without a camera still use the old "anything within reach".
        /// </summary>
        bool UseLook => m_Player.Camera != null && !DevFlags.AutoInteract;

        /// <summary>The <typeparamref name="T"/> under the crosshair within <see cref="InteractionSettings.LookReach"/>, or null.</summary>
        T Aimed<T>() where T : Component => LookTarget.At<T>(m_Player.Camera.transform, m_Player.transform, m_Player.Interaction.LookReach, m_Player.Interaction.LookRadius);

        /// <summary>The robots and devices a hand could reach from here (a ceiling's too): the middle of a standing player, the reach up to a device on the ceiling.</summary>
        System.Collections.Generic.List<Detector> InHands() => Detector.Around(m_Player.transform.position + Vector3.up * ReachSearch.Middle, m_Player.HackReach + 1.5f);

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
                foreach (var d in InHands())
                {
                    if (!d.CanBeHackedFrom(m_Player.transform.position, m_Player.HackReach)) continue;
                    float angle = Vector3.Angle(eye.forward, d.Position - eye.position);
                    if (angle < bestAngle && d.ReachableFrom(m_Player.Hands)) { bestLook = d; bestAngle = angle; } // (a ray only towards one looked at)
                }
                return bestLook;
            }
            Detector best = null;
            float bestDist = float.MaxValue;
            foreach (var d in InHands())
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
