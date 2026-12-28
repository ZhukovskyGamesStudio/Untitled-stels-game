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
    /// The player: the vault's lock panels (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerVaultPanels
    {
        readonly PlayerController m_Player;

        internal PlayerVaultPanels(PlayerController owner)
        {
            m_Player = owner;
        }

        readonly Dictionary<VaultConsole, Items.SafeLock> m_ConsoleDials = new();

        readonly Dictionary<VaultConsole, Items.SwitchPuzzle> m_ConsoleSwitches = new();

        // the face of the panel the player works, as everyone sees it (VaultConsoleRules): the pointer on it, the last press
        readonly PanelPointer m_Pointer = new();

        readonly List<Vector2> m_PanelSpots = new();

        int m_PanelHover = VaultConsoleRules.None, m_PanelEvent = VaultConsoleRules.None, m_PanelSerial, m_PanelPressed = -1, m_ConsoleStartFrame;

        float m_PanelPressedAt = -10f;

        int m_ConsoleWire;

        /// <summary>The panel this player works and how its face stands (<see cref="VaultConsoleRules"/>): the panel hears of every change.</summary>
        internal int ConsoleWire
        {
            get => m_ConsoleWire;
            set
            {
                if (m_ConsoleWire == value) return;
                int left = VaultConsoleRules.ConsoleOf(m_ConsoleWire), at = VaultConsoleRules.ConsoleOf(value);
                m_ConsoleWire = value;
                VaultConsole.Touched(at);
                if (left != at) VaultConsole.Touched(left);
            }
        }

        int m_HandSerial = -1, m_HandAt = VaultConsoleRules.None; // the press the finger has shown last, the toggle or key it is at

        /// <summary>Every peer: a hand at the panel this player works — round the dial's knob, or a fingertip before the toggle or key under the pointer, in at every press.</summary>
        internal void ShowHand()
        {
            var rig = m_Player.BodyView.Rig;
            var c = m_Player.Downed || m_Player.ConsoleIndex < 0 ? null : Interactable.Find(UseKind.VaultConsole, m_Player.ConsoleIndex) as VaultConsole;
            if (c == null || rig == null || m_Player.HandWork.BothHold)
            {
                (m_HandSerial, m_HandAt) = (-1, VaultConsoleRules.None);
                return;
            }
            bool left = m_Player.HandWork.RightHolds;
            if (c.Game == VaultGame.Dial)
            {
                rig.Controls.HoldDial(c.KnobPoint, c.transform.forward, VaultConsole.KnobRadius, c.ShownTurn, left);
                return;
            }
            var face = VaultConsoleRules.Unpack(ConsoleWire, false);
            bool pressed = m_HandSerial >= 0 && face.Serial != m_HandSerial;
            m_HandSerial = face.Serial;
            // (a wrong key is told as a wrong press, not as itself: the one under the finger; and one pressed by its number is not
            // under the pointer: the finger stays with it until it has been in)
            if (pressed && face.Event is >= 0 and < VaultConsoleRules.Keys) m_HandAt = face.Event;
            else if (face.Hover != VaultConsoleRules.None && (m_HandAt == VaultConsoleRules.None || !rig.Controls.FingerGoesIn(left))) m_HandAt = face.Hover;
            if (c.FingerOn(m_HandAt, out var at, out var outward)) rig.Controls.FingerAt(at, outward, left, pressed);
        }

        /// <summary>How far the pointer goes on a panel's face for a pixel of the mouse, metres.</summary>
        const float PointerRate = 0.0007f;

        /// <summary>Other peers: the owner's panel face (<see cref="ConsolePacked"/>).</summary>
        public void ApplyConsole(int packed) => ConsoleWire = packed;

        int ConsoleSeed(VaultConsole c) => VaultConsole.SeedOf(c.Index);

        static void ForgetGone<T>(Dictionary<VaultConsole, T> games)
        {
            if (games.Count == 0) return;
            var gone = new List<VaultConsole>();
            foreach (var c in games.Keys) if (c == null) gone.Add(c);
            foreach (var c in gone) games.Remove(c);
        }

        /// <summary>Someone else works this panel now (its face is theirs: wait for them).</summary>
        bool PanelTaken(VaultConsole c)
        {
            foreach (var p in PlayerController.All)
                if (p != m_Player && p.ConsoleIndex == c.Index) return true;
            return false;
        }

        /// <summary>
        /// Owner: E at a lock panel starts on it — no screen: the eyes go to its face, the mouse moves over its toggles or
        /// keys (or turns its dial), a click presses; the number keys press them too. A dial keeps its numbers while away; the
        /// switches start from what the panel shows (whoever left them so).
        /// </summary>
        internal void StartConsole(VaultConsole c)
        {
            if (c == null || c.Solved || PanelTaken(c)) return;
            // the panels of houses left behind are gone: their minigames with them
            ForgetGone(m_ConsoleDials);
            ForgetGone(m_ConsoleSwitches);
            var objectives = Tuning.Items.Objectives;
            m_ConsoleStartFrame = Time.frameCount;
            m_PanelHover = VaultConsoleRules.None;
            m_PanelEvent = VaultConsoleRules.None;
            m_PanelPressed = -1;
            switch (c.Game)
            {
                case VaultGame.Dial:
                    if (!m_ConsoleDials.TryGetValue(c, out var dial))
                    {
                        var safes = objectives.VaultDial(Tuning.Items.Safes);
                        dial = new Items.SafeLock(ConsoleSeed(c), safes);
                        dial.SetDial(new System.Random(ConsoleSeed(c) ^ 0x5A).Next(safes.DialSize));
                        m_ConsoleDials[c] = dial;
                    }
                    m_Player.Cracking = dial;
                    m_Player.Cracking.SetDial(c.ShownTurn * m_Player.Cracking.DialSize); // (from where the knob stands on the panel)
                    m_Player.CrackingConsole = c;
                    m_Player.SafeCracking.CrackStartFrame = Time.frameCount;
                    m_Player.LastTry = Items.SafeLock.Result.Nothing;
                    PublishConsole();
                    return;
                case VaultGame.Switches:
                    if (!m_ConsoleSwitches.TryGetValue(c, out var switches))
                        m_ConsoleSwitches[c] = switches = new Items.SwitchPuzzle(ConsoleSeed(c), objectives, c.SwitchCount);
                    switches.SetMask(c.ShownLit); // the lamps as the panel shows them (a teammate may have pressed some)
                    m_Player.Switches = switches;
                    m_Player.AtConsole = c;
                    break;
                default:
                    m_Player.Sequence = new Items.SequenceLock(ConsoleSeed(c), Time.time, objectives, VaultConsoleRules.Keys); // it plays again from the start
                    m_Player.AtConsole = c;
                    break;
            }
            c.Spots(m_PanelSpots);
            m_Pointer.Reset(Vector2.zero);
            PublishConsole();
        }

        internal void LeaveConsole()
        {
            m_Player.AtConsole = null;
            m_Player.Switches = null;
            m_Player.Sequence = null;
            if (m_Player.CrackingConsole == null) ConsoleWire = 0;
        }

        /// <summary>
        /// Owner at a switch or sequence panel: the eyes on its face, the mouse moves the pointer over its toggles or keys
        /// (the one under it stands out — everyone sees it), a click or a number key presses one. E again, Esc or walking away leaves.
        /// </summary>
        internal void UpdateConsole()
        {
            var c = m_Player.AtConsole;
            if (c == null) return;
            bool away = c.Solved || (c.transform.position - m_Player.transform.position).magnitude > Items.SafeBox.Reach + 0.8f;
            // E again steps away, as from a safe's dial (Esc too: LeaveModeOnEscape)
            bool leave = Time.frameCount != m_ConsoleStartFrame && Controls.Pressed(GameAction.Interact);
            if (away || leave)
            {
                LeaveConsole();
                if (leave) m_Player.UseActions.UseWaitRelease = true; // (that E does not start it again)
                return;
            }
            m_Player.SafeCracking.LookAtPoint(c.Point);
            var at = c.transform.position;
            int keys = m_Player.Switches != null ? m_Player.Switches.Count : m_Player.Sequence != null ? m_Player.Sequence.Lamps : 0;
            if (Controls.HasPointer && m_PanelSpots.Count > 0)
            {
                int spot = m_Pointer.Move(Controls.PointerDelta * PointerRate, m_PanelSpots, 0.04f);
                m_PanelHover = spot < 0 ? VaultConsoleRules.None : PanelElement(spot);
            }
            int press = -1;
            if (Time.frameCount != m_ConsoleStartFrame && Controls.ClickPressed && m_PanelHover != VaultConsoleRules.None)
                press = PanelLamp(m_PanelHover);
            for (int i = 0; i < keys && press < 0; i++)
                if (Controls.DigitPressed(i + 1)) press = i;
            if (press >= 0 && press < keys)
            {
                if (m_Player.Switches != null)
                {
                    Audio.Sfx.At(Audio.Sfx.Bank?.TerminalKey, at, 0.8f, Audio.Sfx.Group.Items, 0.9f + 0.05f * press);
                    m_Player.Noise.WorkNoise(Tuning.Player.Noise.KeysRadius);
                    PanelEventNow(press);
                    if (m_Player.Switches.Press(press)) { SolveConsole(c); LeaveConsole(); return; }
                }
                else if (m_Player.Sequence != null)
                {
                    var key = VaultConsoleRules.SequenceKeys(m_Player.Sequence.Lamps)[press];
                    switch (m_Player.Sequence.Press(press, Time.time))
                    {
                        case Items.SequenceLock.Result.Wrong:
                            Audio.Sfx.At(Audio.Sfx.Bank?.Clank, at, 1f, Audio.Sfx.Group.Items);
                            m_Player.Noise.EmitNoise(Tuning.Items.Objectives.WrongNoise);
                            m_Player.ConsoleWrongTime = Time.time;
                            PanelEventNow(VaultConsoleRules.Wrong);
                            break;
                        case Items.SequenceLock.Result.Step:
                            Audio.Sfx.At(Audio.Sfx.Bank?.TerminalKey, at, 0.9f, Audio.Sfx.Group.Items, 0.9f + 0.08f * press);
                            m_Player.Noise.WorkNoise(Tuning.Player.Noise.KeysRadius);
                            PanelEventNow(key);
                            break;
                        case Items.SequenceLock.Result.Opened:
                            SolveConsole(c);
                            LeaveConsole();
                            return;
                    }
                }
            }
            PublishConsole();
        }

        /// <summary>The panel's element (toggle, or key of the keypad) a pointer spot is: the sequence's spots are its lamps' keys.</summary>
        int PanelElement(int spot) => m_Player.Sequence != null ? VaultConsoleRules.SequenceKeys(m_Player.Sequence.Lamps)[spot] : spot;

        /// <summary>The lock's switch or lamp an element is (−1: a dark key of the keypad).</summary>
        int PanelLamp(int element)
        {
            if (m_Player.Sequence == null) return element;
            var keys = VaultConsoleRules.SequenceKeys(m_Player.Sequence.Lamps);
            for (int i = 0; i < keys.Count; i++) if (keys[i] == element) return i;
            return -1;
        }

        /// <summary>Something happened on the panel (a toggle or key pressed, a wrong press, a number found): every peer sees it once.</summary>
        internal void PanelEventNow(int evt)
        {
            m_PanelEvent = evt;
            m_PanelSerial = (m_PanelSerial + 1) & 7;
            if (evt is >= 0 and < VaultConsoleRules.Keys)
            {
                m_PanelPressed = evt;
                m_PanelPressedAt = Time.time;
            }
        }

        /// <summary>Owner: the face of the panel worked now, packed for everyone (<see cref="ConsolePacked"/>).</summary>
        internal void PublishConsole()
        {
            if (m_Player.CrackingConsole != null && m_Player.Cracking != null)
            {
                ConsoleWire = VaultConsoleRules.PackDial(m_Player.CrackingConsole.Index, m_Player.Cracking.Dial / m_Player.Cracking.DialSize, m_Player.Cracking.Found, m_PanelEvent, m_PanelSerial);
                return;
            }
            var c = m_Player.AtConsole;
            if (c == null) { ConsoleWire = 0; return; }
            if (m_Player.Switches != null)
            {
                ConsoleWire = VaultConsoleRules.PackLamps(c.Index, m_Player.Switches.Mask, 0, m_PanelHover, m_PanelEvent, m_PanelSerial);
                return;
            }
            if (m_Player.Sequence == null) { ConsoleWire = 0; return; }
            float now = Time.time;
            int pressed = now - m_PanelPressedAt < 0.18f ? m_PanelPressed : -1; // a pressed key lights for a moment
            int lit = VaultConsoleRules.SequenceLit(m_Player.Sequence.Lamps, m_Player.Sequence.Shown(now), pressed);
            ConsoleWire = VaultConsoleRules.PackLamps(c.Index, lit, m_Player.Sequence.Done, m_PanelHover, m_PanelEvent, m_PanelSerial);
        }

        /// <summary>Owner: a lock panel is solved — the server marks it (and opens the vault with the third).</summary>
        internal void SolveConsole(VaultConsole c)
        {
            if (c == null) return;
            Audio.Sfx.At(Audio.Sfx.Bank?.UnlockUnit, c.transform.position, 1f, Audio.Sfx.Group.Items);
            m_Player.UseActions.Use(UseKind.VaultConsole, c.Index);
        }
    }
}
