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
    /// The player: safes (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerSafeCracking
    {
        readonly PlayerController m_Player;

        internal PlayerSafeCracking(PlayerController owner)
        {
            m_Player = owner;
        }

        internal int CrackStartFrame;

        /// <summary>
        /// The dials this player has worked on in this house: walking away from a safe keeps the digits already found
        /// (two found, a walk, the third next time). Safes are new objects in every house, so stale keys just drop out.
        /// </summary>
        readonly Dictionary<Items.SafeBox, Items.SafeLock> m_Dials = new();

        /// <summary>The dial of this safe as it was left, or a new one (its code from the safe's seed).</summary>
        Items.SafeLock DialOf(Items.SafeBox safe)
        {
            if (m_Dials.TryGetValue(safe, out var dial)) return dial;
            var stale = new List<Items.SafeBox>();
            foreach (var k in m_Dials.Keys) if (k == null) stale.Add(k);
            foreach (var k in stale) m_Dials.Remove(k);
            var settings = Tuning.Items.Safes;
            dial = new Items.SafeLock(safe.Seed, settings);
            dial.SetDial(new System.Random(safe.Seed ^ Time.frameCount).Next(settings.DialSize));
            m_Dials[safe] = dial;
            return dial;
        }

        /// <summary>Test hook: start cracking this safe as if E was pressed next to it.</summary>
        public void StartCrackForTest(Items.SafeBox safe)
        {
            if (safe == null) { StopCracking(); return; }
            m_Player.Cracking = DialOf(safe);
            m_Player.CrackingSafe = safe;
            CrackStartFrame = Time.frameCount;
        }

        /// <summary>Other peers: the owner's dial (<see cref="DialPacked"/>).</summary>
        public void ApplyDial(int packed)
        {
            m_Player.DialSafe = (packed >> 16) - 1;
            m_Player.DialFound = (packed >> 14) & 3;
            m_Player.DialTurn = (packed & 0x3FFF) / 16383f;
        }

        /// <summary>Every peer: the dial this player turns shows where it stands, a hand on its knob.</summary>
        internal void ShowDial()
        {
            var safe = m_Player.Downed ? null : Items.SafeBox.ByIndex(m_Player.DialSafe);
            if (safe != null)
            {
                safe.TurnDial(m_Player.DialTurn);
                safe.ShowFound(m_Player.DialFound);
            }
            if (m_Player.BodyView.Rig == null) return;
            if (safe != null && !m_Player.HandWork.BothHold) m_Player.BodyView.Rig.Controls.HoldDial(safe.KnobPoint, safe.Outward, safe.DialRadius, m_Player.DialTurn, m_Player.HandWork.RightHolds);
        }

        /// <summary>Owner, cracking a safe or at a vault panel: the eyes go to its dial or face (the mouse works it, not the view).</summary>
        internal void LookAtPoint(Vector3 point)
        {
            if (m_Player.Camera == null) return;
            var to = point - m_Player.Camera.transform.position;
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat < 0.05f) return;
            float step = DialLookRate * Time.deltaTime;
            float yaw = Mathf.MoveTowardsAngle(m_Player.transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, step);
            m_Player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            m_Player.Motor.SetPitch(Mathf.MoveTowards(m_Player.Motor.Pitch, Mathf.Clamp(Mathf.Atan2(-to.y, flat) * Mathf.Rad2Deg, -80f, 80f), step));
        }

        /// <summary>How fast the view turns to a safe's dial, degrees a second.</summary>
        const float DialLookRate = 260f;

        /// <summary>
        /// Owner: E at a closed safe starts on its dial (crouched, the eyes on it: the dial turns on the door itself, and a
        /// small strip of graph paper listens to it, SafeCrackView); the mouse turns it, the left button tries the number;
        /// E again or Esc leaves (LeaveModeOnEscape). A vault console's dial works the same, its knob turning on the panel.
        /// </summary>
        internal void UpdateSafe()
        {
            m_Player.SafeTarget = m_Player.ReviveTarget == null && m_Player.HackTarget == null && m_Player.DoorTarget == null ? Items.SafeBox.ClosedNear(m_Player.transform.position, m_Player.Hands, Items.SafeBox.Reach, m_Player.View) : null;
            if (m_Player.Cracking == null)
            {
                m_Player.DialSafe = -1;
                if (m_Player.SafeTarget == null || !Controls.Pressed(GameAction.Interact) || m_Player.CursorMode || m_Player.FurnitureHit.Strikes) return;
                m_Player.Cracking = DialOf(m_Player.SafeTarget); // the digits found before are still found
                m_Player.Cracking.SetDial(m_Player.SafeTarget.ShownTurn * m_Player.Cracking.DialSize); // (from where the dial stands on the door)
                m_Player.CrackingSafe = m_Player.SafeTarget;
                CrackStartFrame = Time.frameCount;
                m_Player.LastTry = Items.SafeLock.Result.Nothing;
                return;
            }
            var safe = m_Player.CrackingSafe;
            var host = safe != null ? safe.transform : m_Player.CrackingConsole != null ? m_Player.CrackingConsole.transform : null;
            bool away = host == null || (safe != null && safe.Opened) || (m_Player.CrackingConsole != null && m_Player.CrackingConsole.Solved)
                        || (host.position - m_Player.transform.position).magnitude > Items.SafeBox.Reach + 0.6f;
            bool leave = Time.frameCount != CrackStartFrame && Controls.Pressed(GameAction.Interact); // E again: step away (Esc too)
            if (away || leave)
            {
                StopCracking();
                if (leave) m_Player.UseActions.UseWaitRelease = true; // (that E does not start a vault panel again)
                return;
            }
            if (Controls.HasPointer)
            {
                int ticks = m_Player.Cracking.Turn(Controls.PointerDelta.x);
                if (ticks > 0)
                {
                    Audio.Sfx.At(Audio.Sfx.Bank?.SafeTick, host.position + Vector3.up, 0.15f + 0.85f * m_Player.Cracking.Closeness(), Audio.Sfx.Group.Items,
                        0.8f + 0.5f * m_Player.Cracking.Closeness());
                    m_Player.Noise.WorkNoise(Tuning.Player.Noise.DialRadius);
                }
            }
            if (safe != null)
            {
                m_Player.DialSafe = safe.Index;
                m_Player.DialTurn = m_Player.Cracking.Dial / m_Player.Cracking.DialSize;
                m_Player.DialFound = m_Player.Cracking.Found;
                LookAtPoint(safe.KnobPoint);
            }
            else if (m_Player.CrackingConsole != null)
            {
                LookAtPoint(m_Player.CrackingConsole.KnobPoint);
                m_Player.VaultPanels.PublishConsole(); // (the knob turns on the panel for everyone)
            }
            bool tryNow = Time.frameCount != CrackStartFrame && Controls.ClickPressed;
            if (tryNow) TryDial();
        }

        /// <summary>Owner: try the number under the pointer (LMB; also a test hook).</summary>
        public void TryDial()
        {
            var safe = m_Player.CrackingSafe;
            var host = safe != null ? safe.transform : m_Player.CrackingConsole != null ? m_Player.CrackingConsole.transform : null;
            if (m_Player.Cracking == null || host == null) return;
            m_Player.LastTry = m_Player.Cracking.Try();
            m_Player.LastTryTime = Time.time;
            switch (m_Player.LastTry)
            {
                case Items.SafeLock.Result.Wrong:
                    // A loud clank: robots with ears may come.
                    Audio.Sfx.At(Audio.Sfx.Bank?.Clank, host.position + Vector3.up, 1f, Audio.Sfx.Group.Items);
                    m_Player.Noise.EmitNoise(Tuning.Items.Safes.WrongNoise);
                    if (m_Player.CrackingConsole != null) m_Player.VaultPanels.PanelEventNow(VaultConsoleRules.Wrong);
                    break;
                case Items.SafeLock.Result.Digit:
                    Audio.Sfx.At(Audio.Sfx.Bank?.Latch, host.position + Vector3.up, 0.9f, Audio.Sfx.Group.Items);
                    if (m_Player.CrackingConsole != null) m_Player.VaultPanels.PanelEventNow(VaultConsoleRules.Found);
                    break;
                case Items.SafeLock.Result.Opened:
                    Audio.Sfx.At(Audio.Sfx.Bank?.Unlock, host.position + Vector3.up, 1f, Audio.Sfx.Group.Items);
                    if (safe != null)
                    {
                        m_Player.UseActions.Use(UseKind.Safe, safe.Index);
                    }
                    else m_Player.VaultPanels.SolveConsole(m_Player.CrackingConsole);
                    StopCracking();
                    break;
            }
        }

        /// <summary>Owner: the dial (a safe's or a lock panel's) leaves the screen.</summary>
        void StopCracking()
        {
            if (m_Player.CrackingConsole != null) m_Player.VaultPanels.ConsoleWire = 0;
            m_Player.DialSafe = -1;
            m_Player.Cracking = null;
            m_Player.CrackingSafe = null;
            m_Player.CrackingConsole = null;
        }

        /// <summary>Owner: out of every mode the hands can be busy in — a dial, a lock panel, a terminal (moved, unstuck, knocked out).</summary>
        internal void LeaveAllModes()
        {
            StopCracking();
            m_Player.VaultPanels.LeaveConsole();
            m_Player.Terminals.StopTerminal();
        }
    }
}
