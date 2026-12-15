namespace Stealth.Level
{
    /// <summary>
    /// The rules of the furniture's filler (pure, unit tested; the filler itself — <see cref="PropFiller"/>, the books of a
    /// bookcase's boards and the magazines of a rack, built into the prefabs by the asset builder): which of a set's looks
    /// shows, the same on every peer from the house's seed.
    /// </summary>
    public static class FillerRules
    {
        /// <summary>Which of <paramref name="count"/> looks set <paramref name="set"/> of piece <paramref name="prop"/> shows (the same on every peer).</summary>
        public static int Pick(int seed, int prop, int set, int count) =>
            count <= 1 ? 0 : (int)((uint)LevelRandom.Mix(seed, Salt.FillerLook, prop * 64 + set) % (uint)count);
    }
}
