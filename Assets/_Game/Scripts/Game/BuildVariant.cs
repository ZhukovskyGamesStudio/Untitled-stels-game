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

    /// <summary>What each <see cref="BuildVariant"/> is, where it goes, and whether the running player has cheats.</summary>
    public static class BuildVariants
    {
        public static readonly BuildVariant[] All =
            { BuildVariant.Development, BuildVariant.Release, BuildVariant.DevelopmentShipping, BuildVariant.ReleaseShipping };

        /// <summary>A development player: cheats, Unity's development console and profiler.</summary>
        public static bool IsDevelopment(BuildVariant v) => v is BuildVariant.Development or BuildVariant.DevelopmentShipping;

        /// <summary>A shipping player: data and content compressed.</summary>
        public static bool IsShipping(BuildVariant v) => v is BuildVariant.DevelopmentShipping or BuildVariant.ReleaseShipping;

        /// <summary>
        /// The folder the player goes to. Development keeps <c>Builds/Windows</c>: the dev cycle, the autopilot and the
        /// stamps of scripts-only builds all live there.
        /// </summary>
        public static string Folder(BuildVariant v) => v switch
        {
            BuildVariant.Release => "Builds/Release",
            BuildVariant.DevelopmentShipping => "Builds/DevelopmentShipping",
            BuildVariant.ReleaseShipping => "Builds/ReleaseShipping",
            _ => "Builds/Windows",
        };

        public static string Exe(BuildVariant v) => Folder(v) + "/USG.exe";

        /// <summary>Where the content directory of such a player is built (compressed and uncompressed apart: neither rebuilds the other).</summary>
        public static string ContentFolder(BuildVariant v) => IsShipping(v) ? "Builds/ContentShipping" : "Builds/Content";

        /// <summary>
        /// A variant by name, as <c>BUILD=</c> gives it (case, dashes, underscores and spaces ignored): dev / development,
        /// release, devship / developmentshipping, ship / shipping / releaseshipping. False for anything else.
        /// </summary>
        public static bool TryParse(string name, out BuildVariant v)
        {
            v = BuildVariant.Release;
            if (string.IsNullOrWhiteSpace(name)) return false;
            var key = name.Trim().ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");
            switch (key)
            {
                case "dev": case "development": v = BuildVariant.Development; return true;
                case "release": v = BuildVariant.Release; return true;
                case "devship": case "devshipping": case "developmentshipping": v = BuildVariant.DevelopmentShipping; return true;
                case "ship": case "shipping": case "releaseship": case "releaseshipping": v = BuildVariant.ReleaseShipping; return true;
                default: return false;
            }
        }

        /// <summary>The running player has the cheats: a development build, the editor, or the autopilot (-autotest) in any build.</summary>
        public static bool HasCheats => Debug.isDebugBuild || DevFlags.AutotestCheats;
    }
}
