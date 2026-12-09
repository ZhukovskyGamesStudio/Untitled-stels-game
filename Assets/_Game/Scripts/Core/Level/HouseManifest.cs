using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// What a house needs loaded before it is built (P27, pure): worked out from its plan alone, so every peer comes to
    /// the same list from the same seed and nothing needs sending. For now the furniture kinds it places (the themed rooms'
    /// pieces are loadable content: <see cref="LevelArt.RoomProps"/>); the style's variants and the robots join it next.
    /// </summary>
    public static class HouseManifest
    {
        /// <summary>The kinds of furniture the house places, each once, in the order they first appear.</summary>
        public static List<PropKind> PropKinds(LevelLayout layout)
        {
            var kinds = new List<PropKind>();
            if (layout == null) return kinds;
            var seen = new HashSet<PropKind>();
            foreach (var p in layout.Props)
                if (seen.Add(p.Kind)) kinds.Add(p.Kind);
            return kinds;
        }
    }
}
