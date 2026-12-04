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
    /// <summary>The player: the vault's lock panels (see <see cref="PlayerController"/>).</summary>
    public partial class PlayerController
    {
        // ------------------------------------------------------------------ the vault's lock panels

        /// <summary>The vault's lock panel whose switch or sequence lock the player works, or null (the dial: <see cref="CrackingConsole"/>).</summary>
        public VaultConsole AtConsole { get; private set; }
        /// <summary>The switch lock being worked (<see cref="VaultGame.Switches"/>), or null.</summary>
        public Items.SwitchPuzzle Switches { get; private set; }
        /// <summary>The sequence lock being worked (<see cref="VaultGame.Sequence"/>), or null.</summary>
        public Items.SequenceLock Sequence { get; private set; }
        /// <summary>When a lock last clanked on a wrong press (the panel flashes red).</summary>
        public float ConsoleWrongTime { get; private set; } = -10f;
        /// <summary>Busy at any lock of the vault (no walking, no reticle).</summary>
        public bool AtVaultLock => AtConsole != null || CrackingConsole != null;
        readonly Dictionary<VaultConsole, Items.SafeLock> m_ConsoleDials = new();
        readonly Dictionary<VaultConsole, Items.SwitchPuzzle> m_ConsoleSwitches = new();

        // the face of the panel the player works, as everyone sees it (VaultConsoleRules): the pointer on it, the last press
        readonly PanelPointer m_Pointer = new();
        readonly List<Vector2> m_PanelSpots = new();
        int m_PanelHover = VaultConsoleRules.None, m_PanelEvent = VaultConsoleRules.None, m_PanelSerial, m_PanelPressed = -1, m_ConsoleStartFrame;
        float m_PanelPressedAt = -10f;
        int m_ConsoleWire;

        /// <summary>How far the pointer goes on a panel's face for a pixel of the mouse, metres.</summary>
        const float PointerRate = 0.0007f;

        /// <summary>
        /// The face of the vault panel this player works, as one number (<see cref="VaultConsoleRules"/>: 0 — at none): the
        /// owner's, sent to everyone (<c>PlayerNet</c>), so the toggles, lamps, keys and the dial move for the whole team.
        /// </summary>
        public int ConsolePacked => m_ConsoleWire;
        /// <summary>The panel this player works (−1: none) — every peer.</summary>
        public int ConsoleIndex => VaultConsoleRules.ConsoleOf(m_ConsoleWire);

        /// <summary>Other peers: the owner's panel face (<see cref="ConsolePacked"/>).</summary>
        public void ApplyConsole(int packed) => m_ConsoleWire = packed;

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
            foreach (var p in All)
                if (p != this && p.ConsoleIndex == c.Index) return true;
            return false;
        }

        /// <summary>
        /// Owner: E at a lock panel starts on it — no screen: the eyes go to its face, the mouse moves over its toggles or
        /// keys (or turns its dial), a click presses; the number keys press them too. A dial keeps its numbers while away; the
        /// switches start from what the panel shows (whoever left them so).
        /// </summary>
        void StartConsole(VaultConsole c)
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
                    Cracking = dial;
                    Cracking.SetDial(c.ShownTurn * Cracking.DialSize); // (from where the knob stands on the panel)
                    CrackingConsole = c;
                    m_CrackStartFrame = Time.frameCount;
                    LastTry = Items.SafeLock.Result.Nothing;
                    PublishConsole();
                    return;
                case VaultGame.Switches:
                    if (!m_ConsoleSwitches.TryGetValue(c, out var switches))
                        m_ConsoleSwitches[c] = switches = new Items.SwitchPuzzle(ConsoleSeed(c), objectives, c.SwitchCount);
                    switches.SetMask(c.ShownLit); // the lamps as the panel shows them (a teammate may have pressed some)
                    Switches = switches;
                    AtConsole = c;
                    break;
                default:
                    Sequence = new Items.SequenceLock(ConsoleSeed(c), Time.time, objectives, VaultConsoleRules.Keys); // it plays again from the start
                    AtConsole = c;
                    break;
            }
            c.Spots(m_PanelSpots);
            m_Pointer.Reset(Vector2.zero);
            PublishConsole();
        }

        void LeaveConsole()
        {
            AtConsole = null;
            Switches = null;
            Sequence = null;
            if (CrackingConsole == null) m_ConsoleWire = 0;
        }

        /// <summary>
        /// Owner at a switch or sequence panel: the eyes on its face, the mouse moves the pointer over its toggles or keys
        /// (the one under it stands out — everyone sees it), a click or a number key presses one. E again, Esc or walking away leaves.
        /// </summary>
        void UpdateConsole()
        {
            var c = AtConsole;
            if (c == null) return;
            bool away = c.Solved || (c.transform.position - transform.position).magnitude > Items.SafeBox.Reach + 0.8f;
            // E again steps away, as from a safe's dial (Esc too: LeaveModeOnEscape)
            bool leave = Time.frameCount != m_ConsoleStartFrame && Controls.Pressed(GameAction.Interact);
            if (away || leave)
            {
                LeaveConsole();
                if (leave) m_UseWaitRelease = true; // (that E does not start it again)
                return;
            }
            LookAtPoint(c.Point);
            var at = c.transform.position;
            int keys = Switches != null ? Switches.Count : Sequence != null ? Sequence.Lamps : 0;
            var mouse = Mouse.current;
            if (mouse != null && m_PanelSpots.Count > 0)
            {
                int spot = m_Pointer.Move(mouse.delta.ReadValue() * PointerRate, m_PanelSpots, 0.04f);
                m_PanelHover = spot < 0 ? VaultConsoleRules.None : PanelElement(spot);
            }
            int press = -1;
            if (Time.frameCount != m_ConsoleStartFrame && mouse != null && mouse.leftButton.wasPressedThisFrame && m_PanelHover != VaultConsoleRules.None)
                press = PanelLamp(m_PanelHover);
            for (int i = 0; i < keys && press < 0; i++)
                if (Controls.DigitPressed(i + 1)) press = i;
            if (press >= 0 && press < keys)
            {
                if (Switches != null)
                {
                    Audio.Sfx.At(Audio.Sfx.Bank?.TerminalKey, at, 0.8f, Audio.Sfx.Group.Items, 0.9f + 0.05f * press);
                    PanelEventNow(press);
                    if (Switches.Press(press)) { SolveConsole(c); LeaveConsole(); return; }
                }
                else if (Sequence != null)
                {
                    var key = VaultConsoleRules.SequenceKeys(Sequence.Lamps)[press];
                    switch (Sequence.Press(press, Time.time))
                    {
                        case Items.SequenceLock.Result.Wrong:
                            Audio.Sfx.At(Audio.Sfx.Bank?.Clank, at, 1f, Audio.Sfx.Group.Items);
                            EmitNoise(Tuning.Items.Objectives.WrongNoise);
                            ConsoleWrongTime = Time.time;
                            PanelEventNow(VaultConsoleRules.Wrong);
                            break;
                        case Items.SequenceLock.Result.Step:
                            Audio.Sfx.At(Audio.Sfx.Bank?.TerminalKey, at, 0.9f, Audio.Sfx.Group.Items, 0.9f + 0.08f * press);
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
        int PanelElement(int spot) => Sequence != null ? VaultConsoleRules.SequenceKeys(Sequence.Lamps)[spot] : spot;

        /// <summary>The lock's switch or lamp an element is (−1: a dark key of the keypad).</summary>
        int PanelLamp(int element)
        {
            if (Sequence == null) return element;
            var keys = VaultConsoleRules.SequenceKeys(Sequence.Lamps);
            for (int i = 0; i < keys.Count; i++) if (keys[i] == element) return i;
            return -1;
        }

        /// <summary>Something happened on the panel (a toggle or key pressed, a wrong press, a number found): every peer sees it once.</summary>
        void PanelEventNow(int evt)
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
        void PublishConsole()
        {
            if (CrackingConsole != null && Cracking != null)
            {
                m_ConsoleWire = VaultConsoleRules.PackDial(CrackingConsole.Index, Cracking.Dial / Cracking.DialSize, Cracking.Found, m_PanelEvent, m_PanelSerial);
                return;
            }
            var c = AtConsole;
            if (c == null) { m_ConsoleWire = 0; return; }
            if (Switches != null)
            {
                m_ConsoleWire = VaultConsoleRules.PackLamps(c.Index, Switches.Mask, 0, m_PanelHover, m_PanelEvent, m_PanelSerial);
                return;
            }
            if (Sequence == null) { m_ConsoleWire = 0; return; }
            float now = Time.time;
            int pressed = now - m_PanelPressedAt < 0.18f ? m_PanelPressed : -1; // a pressed key lights for a moment
            int lit = VaultConsoleRules.SequenceLit(Sequence.Lamps, Sequence.Shown(now), pressed);
            m_ConsoleWire = VaultConsoleRules.PackLamps(c.Index, lit, Sequence.Done, m_PanelHover, m_PanelEvent, m_PanelSerial);
        }

        /// <summary>Owner: a lock panel is solved — the server marks it (and opens the vault with the third).</summary>
        void SolveConsole(VaultConsole c)
        {
            if (c == null) return;
            Audio.Sfx.At(Audio.Sfx.Bank?.UnlockUnit, c.transform.position, 1f, Audio.Sfx.Group.Items);
            Link.SendUse(UseKind.VaultConsole, c.Index);
        }
    }
}
