using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The four kinds of Windows player (pure, unit tested). Development has the cheats (F4 panel, ghost key) and Unity's
    /// development console and profiler; Release has neither. Each comes as a Shipping version too: the same player with
    /// its data and content compressed (fast LZ4) — smaller to hand out, slower to build. The plain ones are uncompressed:
    /// quick to build, for working on the game.
    /// </summary>
    public enum BuildVariant { Development, Release, DevelopmentShipping, ReleaseShipping }
}
