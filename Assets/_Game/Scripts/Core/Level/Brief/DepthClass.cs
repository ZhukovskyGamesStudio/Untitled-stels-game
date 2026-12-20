namespace Stealth.Level
{
    /// <summary>
    /// How deep a room is from its corridor (Docs/ProgramFirstGenerator.md, "Depth classes"): a side of a corridor keeps one depth
    /// along a department, so its rooms differ only in width.
    /// </summary>
    public enum DepthClass : byte
    {
        /// <summary>4–5 m: stores, utilities, offices, consulting rooms.</summary>
        Shallow,
        /// <summary>6–7 m: bedrooms, treatment, labs, the pharmacy.</summary>
        Standard,
        /// <summary>8–10 m: theatres, imaging, the morgue, the café and the waiting hall.</summary>
        Deep,
    }
}
