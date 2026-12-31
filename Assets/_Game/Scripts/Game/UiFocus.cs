using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// What the screens hold right now, for the code under them (Stealth.UI sits on top of Game and is not seen from it):
    /// the pause menu or the cheat panel takes the keys and frees the cursor, the studio's splash plays its own sound.
    /// Written by the screens (<c>GameMenu</c>, <c>CheatPanel</c>, <c>StudioSplash</c>, <c>HudLoadingFade</c>), read by the player, the car and the audio.
    /// </summary>
    public static class UiFocus
    {
        /// <summary>The pause menu is open.</summary>
        public static bool PauseMenu { get; set; }
        /// <summary>The cheat panel (F4) is open.</summary>
        public static bool CheatPanel { get; set; }
        /// <summary>The studio's splash is playing: the menu's music waits.</summary>
        public static bool Splash { get; set; }
        /// <summary>The screen is black while a place comes up: the work behind it may take bigger pieces (FrameBudget.Covered).</summary>
        public static bool Loading { get; set; }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PauseMenu = default;
            CheatPanel = default;
            Splash = default;
            Loading = default;
        }
    }
}
