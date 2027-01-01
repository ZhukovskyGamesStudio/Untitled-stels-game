namespace Stealth.Game
{
    /// <summary>
    /// The game's version, shown in the main menu and written at the head of every commit: release.major.feature.small —
    /// a major release (0 until the first one), a major feature, a feature, a small feature or a fix. Raising a number puts
    /// the ones after it back to 0. Raised by <c>python Tools/version.py small|feature|major|release</c> (stealth-commit).
    /// It is code, not a project setting: a build of the code alone carries the new number too.
    /// </summary>
    public static class GameVersion
    {
        public const string Text = "0.2.4.1";
    }
}
