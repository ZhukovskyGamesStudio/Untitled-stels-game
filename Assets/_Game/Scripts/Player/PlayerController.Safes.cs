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
    /// <summary>The player: safes (see <see cref="PlayerController"/>).</summary>
    public partial class PlayerController
    {
        // ------------------------------------------------------------------ safes

        /// <summary>Owner: the dial being turned (null when not cracking a safe).</summary>
        public Items.SafeLock Cracking { get; private set; }
        public Items.SafeBox CrackingSafe { get; private set; }
        /// <summary>The vault's lock panel whose dial is being turned (the dial lock is the safe's minigame), or null.</summary>
        public VaultConsole CrackingConsole { get; private set; }
        /// <summary>Owner: a closed safe in reach (press E to start), null if none.</summary>
        public Items.SafeBox SafeTarget { get; private set; }
        /// <summary>Owner: the last try on the dial and when (for the minigame's feedback).</summary>
        public Items.SafeLock.Result LastTry { get; private set; }
        public float LastTryTime { get; private set; } = -10f;
        int m_CrackStartFrame;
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
            Cracking = DialOf(safe);
            CrackingSafe = safe;
            m_CrackStartFrame = Time.frameCount;
        }

        // ------------------------------------------------------------------ the dial everyone sees

        /// <summary>The safe whose dial this player turns (its index in the house's props, -1: none) — every peer (the owner's, replicated).</summary>
        public int DialSafe { get; private set; } = -1;
        /// <summary>Where that dial stands, a share of a whole turn (0..1) — every peer.</summary>
        public float DialTurn { get; private set; }
        /// <summary>How many numbers of its code the player at the dial has found — every peer (the safe's digit lamps).</summary>
        public int DialFound { get; private set; }
        /// <summary>All three as one number for the wire: the safe + 1 in the high half (0: none), the numbers found in the next
        /// 2 bits, the turn in 1/16383 in the low 14.</summary>
        public int DialPacked => DialSafe < 0 ? 0 : ((DialSafe + 1) << 16) | (Mathf.Clamp(DialFound, 0, 3) << 14) | (Mathf.RoundToInt(Mathf.Repeat(DialTurn, 1f) * 16383f) & 0x3FFF);

        /// <summary>Other peers: the owner's dial (<see cref="DialPacked"/>).</summary>
        public void ApplyDial(int packed)
        {
            DialSafe = (packed >> 16) - 1;
            DialFound = (packed >> 14) & 3;
            DialTurn = (packed & 0x3FFF) / 16383f;
        }

        /// <summary>Every peer: the dial this player turns shows where it stands, the right hand on its knob.</summary>
        void ShowDial()
        {
            var safe = Downed ? null : Items.SafeBox.Find(DialSafe);
            if (safe != null)
            {
                safe.TurnDial(DialTurn);
                safe.ShowFound(DialFound);
            }
            if (m_Rig == null) return;
            if (safe == null) m_Rig.LetGoOfDial();
            else m_Rig.HoldDial(safe.KnobPoint, safe.Outward, safe.DialRadius, DialTurn);
        }

        /// <summary>Owner, cracking a safe or at a vault panel: the eyes go to its dial or face (the mouse works it, not the view).</summary>
        void LookAtPoint(Vector3 point)
        {
            if (Camera == null) return;
            var to = point - Camera.transform.position;
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat < 0.05f) return;
            float step = DialLookRate * Time.deltaTime;
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, step);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Motor.SetPitch(Mathf.MoveTowards(Motor.Pitch, Mathf.Clamp(Mathf.Atan2(-to.y, flat) * Mathf.Rad2Deg, -80f, 80f), step));
        }

        /// <summary>How fast the view turns to a safe's dial, degrees a second.</summary>
        const float DialLookRate = 260f;

        /// <summary>
        /// Owner: E at a closed safe starts on its dial (crouched, the eyes on it: the dial turns on the door itself, and a
        /// small strip of graph paper listens to it, SafeCrackView); the mouse turns it, the left button tries the number;
        /// E again or Esc leaves (LeaveModeOnEscape). A vault console's dial works the same, its knob turning on the panel.
        /// </summary>
        void UpdateSafe()
        {
            SafeTarget = ReviveTarget == null && HackTarget == null && DoorTarget == null ? Items.SafeBox.ClosedNear(transform.position, Hands, Items.SafeBox.Reach, View) : null;
            if (Cracking == null)
            {
                DialSafe = -1;
                if (SafeTarget == null || !Controls.Pressed(GameAction.Interact) || CursorMode) return;
                Cracking = DialOf(SafeTarget); // the digits found before are still found
                Cracking.SetDial(SafeTarget.ShownTurn * Cracking.DialSize); // (from where the dial stands on the door)
                CrackingSafe = SafeTarget;
                m_CrackStartFrame = Time.frameCount;
                LastTry = Items.SafeLock.Result.Nothing;
                return;
            }
            var safe = CrackingSafe;
            var host = safe != null ? safe.transform : CrackingConsole != null ? CrackingConsole.transform : null;
            bool away = host == null || (safe != null && safe.Opened) || (CrackingConsole != null && CrackingConsole.Solved)
                        || (host.position - transform.position).magnitude > Items.SafeBox.Reach + 0.6f;
            bool leave = Time.frameCount != m_CrackStartFrame && Controls.Pressed(GameAction.Interact); // E again: step away (Esc too)
            if (away || leave)
            {
                StopCracking();
                if (leave) m_UseWaitRelease = true; // (that E does not start a vault panel again)
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                int ticks = Cracking.Turn(mouse.delta.ReadValue().x);
                if (ticks > 0)
                    Audio.Sfx.At(Audio.Sfx.Bank?.SafeTick, host.position + Vector3.up, 0.15f + 0.85f * Cracking.Closeness(), Audio.Sfx.Group.Items,
                        0.8f + 0.5f * Cracking.Closeness());
            }
            if (safe != null)
            {
                DialSafe = safe.Index;
                DialTurn = Cracking.Dial / Cracking.DialSize;
                DialFound = Cracking.Found;
                LookAtPoint(safe.KnobPoint);
            }
            else if (CrackingConsole != null)
            {
                LookAtPoint(CrackingConsole.KnobPoint);
                PublishConsole(); // (the knob turns on the panel for everyone)
            }
            bool tryNow = Time.frameCount != m_CrackStartFrame && mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (tryNow) TryDial();
        }

        /// <summary>Owner: try the number under the pointer (LMB; also a test hook).</summary>
        public void TryDial()
        {
            var safe = CrackingSafe;
            var host = safe != null ? safe.transform : CrackingConsole != null ? CrackingConsole.transform : null;
            if (Cracking == null || host == null) return;
            LastTry = Cracking.Try();
            LastTryTime = Time.time;
            switch (LastTry)
            {
                case Items.SafeLock.Result.Wrong:
                    // A loud clank: robots with ears may come.
                    Audio.Sfx.At(Audio.Sfx.Bank?.Clank, host.position + Vector3.up, 1f, Audio.Sfx.Group.Items);
                    EmitNoise(Tuning.Items.Safes.WrongNoise);
                    if (CrackingConsole != null) PanelEventNow(VaultConsoleRules.Wrong);
                    break;
                case Items.SafeLock.Result.Digit:
                    Audio.Sfx.At(Audio.Sfx.Bank?.Latch, host.position + Vector3.up, 0.9f, Audio.Sfx.Group.Items);
                    if (CrackingConsole != null) PanelEventNow(VaultConsoleRules.Found);
                    break;
                case Items.SafeLock.Result.Opened:
                    Audio.Sfx.At(Audio.Sfx.Bank?.Unlock, host.position + Vector3.up, 1f, Audio.Sfx.Group.Items);
                    if (safe != null)
                    {
                        Link.SendUse(UseKind.Safe, safe.Index);
                    }
                    else SolveConsole(CrackingConsole);
                    StopCracking();
                    break;
            }
        }

        /// <summary>Owner: the dial (a safe's or a lock panel's) leaves the screen.</summary>
        void StopCracking()
        {
            if (CrackingConsole != null) m_ConsoleWire = 0;
            DialSafe = -1;
            Cracking = null;
            CrackingSafe = null;
            CrackingConsole = null;
        }

        /// <summary>Owner: out of every mode the hands can be busy in — a dial, a lock panel, a terminal (moved, unstuck, knocked out).</summary>
        void LeaveAllModes()
        {
            StopCracking();
            LeaveConsole();
            StopTerminal();
        }
    }
}
