using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What a vault lock panel shows on its own face (pure, unit tested) — no screen: the switch lock's lamps over its
    /// toggles, the sequence lock's lamps among the nine keys of its keypad, the dial lock's knob and the LEDs of the
    /// numbers found, a toggle flipped, a key pressed, a red flash on a wrong press. The player at a panel packs what it
    /// shows into one number (<see cref="Player.PlayerController.ConsolePacked"/>) that every peer reads, so the whole
    /// team sees the same face (<see cref="VaultConsole"/>). The locks' rules are <see cref="Items.SwitchPuzzle"/>,
    /// <see cref="Items.SequenceLock"/> and <see cref="Items.SafeLock"/>.
    /// </summary>
    public static class VaultConsoleRules
    {
        /// <summary>The sequence panel's keypad: 3 × 3 keys, numbered by rows from the top left as the player sees it.</summary>
        public const int Keys = 9;
        /// <summary>No key or toggle under the player's pointer; an event that is a wrong press; one that is a number found on the dial.</summary>
        public const int None = 15, Wrong = 15, Found = 14;

        // the keys n lamps of the sequence play on (the others stay dark): a shape that reads at once
        static readonly int[][] KeyLayouts =
        {
            new int[0], new[] { 4 }, new[] { 3, 5 }, new[] { 3, 4, 5 }, new[] { 1, 3, 5, 7 }, new[] { 1, 3, 4, 5, 7 },
            new[] { 0, 2, 3, 5, 6, 8 }, new[] { 0, 2, 3, 4, 5, 6, 8 }, new[] { 0, 1, 2, 3, 5, 6, 7, 8 }, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 },
        };

        /// <summary>The keys (0..8) the sequence lock's lamps are, lamp by lamp.</summary>
        public static IReadOnlyList<int> SequenceKeys(int lamps) => KeyLayouts[Mathf.Clamp(lamps, 0, Keys)];

        /// <summary>The switch lock's size on a panel with <paramref name="toggles"/> toggles (none known: as configured): at least three, no more than it has.</summary>
        public static int SwitchCount(int configured, int toggles)
        {
            int n = Mathf.Max(3, configured);
            return toggles <= 0 ? n : Mathf.Min(n, Mathf.Max(3, toggles));
        }

        /// <summary>The sequence lock's lamps on a keypad (at least two, at most its nine keys).</summary>
        public static int SequenceLamps(int configured) => Mathf.Clamp(configured, 2, Keys);

        // ------------------------------------------------------------------ the face on the wire

        /// <summary>The panel's face as the player at it shows it (unpacked).</summary>
        public struct Face
        {
            /// <summary>The panel's index (−1: the player is at none).</summary>
            [SerializeField] internal int Console;
            /// <summary>Lit lamps, a bit each (switch lock: per toggle; sequence lock: per key).</summary>
            public int Lit;
            /// <summary>Steps of the sequence repeated / numbers of the dial found (its LEDs).</summary>
            public int Done;
            /// <summary>The toggle or key under the player's pointer (<see cref="None"/>: none).</summary>
            public int Hover;
            /// <summary>The last thing that happened: a toggle or key pressed (its index), <see cref="Wrong"/> or <see cref="Found"/>…</summary>
            public int Event;
            /// <summary>…counted 0..7, so a peer sees a new one even when it is the same key again.</summary>
            public int Serial;
            /// <summary>The dial's turn (0..1).</summary>
            public float Turn;
        }

        const int ConsoleShift = 28, SerialShift = 21, EventShift = 17;

        /// <summary>A switch or sequence panel's face as one number: the panel + 1 in bits 28–29, the lamps in 0–8, the steps
        /// done in 9–12, the pointer in 13–16, the event in 17–20 and its count in 21–23.</summary>
        public static int PackLamps(int console, int lit, int done, int hover, int evt, int serial)
        {
            if (console < 0) return 0;
            return ((console + 1) & 3) << ConsoleShift | (lit & 0x1FF) | (Mathf.Clamp(done, 0, 15) << 9) | ((hover & 15) << 13)
                   | ((evt & 15) << EventShift) | ((serial & 7) << SerialShift);
        }

        /// <summary>A dial panel's face as one number: the panel + 1 in bits 28–29, the turn in 1/16383 in 0–13, the numbers
        /// found in 14–16, the event and its count as <see cref="PackLamps"/>.</summary>
        public static int PackDial(int console, float turn, int found, int evt, int serial)
        {
            if (console < 0) return 0;
            return ((console + 1) & 3) << ConsoleShift | (Mathf.RoundToInt(Mathf.Repeat(turn, 1f) * 16383f) & 0x3FFF) | (Mathf.Clamp(found, 0, 7) << 14)
                   | ((evt & 15) << EventShift) | ((serial & 7) << SerialShift);
        }

        /// <summary>The panel a packed face is of (−1: none).</summary>
        public static int ConsoleOf(int packed) => ((packed >> ConsoleShift) & 3) - 1;

        /// <summary>A packed face back (<paramref name="dial"/>: the panel is the dial lock's).</summary>
        public static Face Unpack(int packed, bool dial)
        {
            var f = new Face
            {
                Console = ConsoleOf(packed), Event = (packed >> EventShift) & 15, Serial = (packed >> SerialShift) & 7, Hover = None,
            };
            if (f.Console < 0) return f;
            if (dial)
            {
                f.Turn = (packed & 0x3FFF) / 16383f;
                f.Done = (packed >> 14) & 7;
            }
            else
            {
                f.Lit = packed & 0x1FF;
                f.Done = (packed >> 9) & 15;
                f.Hover = (packed >> 13) & 15;
            }
            return f;
        }

        /// <summary>The sequence lock's lamps as keys: the lit lamp (−1: none) on its key, and a key just pressed (−1: none).</summary>
        public static int SequenceLit(int lamps, int litLamp, int pressedKey)
        {
            var keys = SequenceKeys(SequenceLamps(lamps));
            int mask = litLamp >= 0 && litLamp < keys.Count ? 1 << keys[litLamp] : 0;
            if (pressedKey >= 0 && pressedKey < Keys) mask |= 1 << pressedKey;
            return mask;
        }
    }

    /// <summary>
    /// The player's pointer on a panel's face (pure, unit tested): the mouse moves it over the face, it stays within the
    /// toggles or keys (and a little round them), and what it rests on is the one nearest to it — what a click presses.
    /// Positions are in metres on the face, as the player sees it (x right, y up).
    /// </summary>
    public sealed class PanelPointer
    {
        public Vector2 At { get; private set; }

        public void Reset(Vector2 at) => At = at;

        /// <summary>Moves by <paramref name="delta"/> (metres), kept within the spots' box grown by <paramref name="margin"/>; the spot it rests on (−1: none).</summary>
        public int Move(Vector2 delta, IReadOnlyList<Vector2> spots, float margin)
        {
            if (spots == null || spots.Count == 0) return -1;
            Vector2 min = spots[0], max = spots[0];
            foreach (var s in spots)
            {
                min = Vector2.Min(min, s);
                max = Vector2.Max(max, s);
            }
            var at = At + delta;
            At = new Vector2(Mathf.Clamp(at.x, min.x - margin, max.x + margin), Mathf.Clamp(at.y, min.y - margin, max.y + margin));
            return Nearest(At, spots);
        }

        /// <summary>The spot nearest to <paramref name="at"/> (−1: none).</summary>
        public static int Nearest(Vector2 at, IReadOnlyList<Vector2> spots)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; spots != null && i < spots.Count; i++)
            {
                float d = (spots[i] - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
    }
}
