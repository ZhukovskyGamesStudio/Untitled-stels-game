using Stealth.Level;

namespace Stealth.Player
{
    /// <summary>Keys at a terminal (pure): a short press of the use key leaves it, a long one is a hold — the hacking terminal's hack.</summary>
    public static class TerminalRules
    {
        /// <summary>A press of the use key shorter than this, seconds, is a tap.</summary>
        public const float Tap = 0.3f;

        /// <summary>The key was down this long and is let go: a tap? (0 — it was not down; negative — that press did something else.)</summary>
        public static bool IsTap(float held) => held > 0f && held < Tap;

        /// <summary>A terminal worked at a keyboard, before its screens: a console's (a <paramref name="kiosk"/> has none).</summary>
        public static bool HasKeys(TerminalKind kind, bool kiosk) => !kiosk && kind is TerminalKind.Cameras or TerminalKind.Hacking or TerminalKind.Map;

        /// <summary>A terminal worked by a finger on its screen: one of those standing as a <paramref name="kiosk"/> (the storage door's is not worked at, the overload one has its dial).</summary>
        public static bool HasTouch(TerminalKind kind, bool kiosk) => kiosk && kind is TerminalKind.Hacking or TerminalKind.Map;

        /// <summary>A terminal worked by a hand on its one big dial: a charging room's.</summary>
        public static bool HasDial(TerminalKind kind) => kind == TerminalKind.Overload;
    }
}
