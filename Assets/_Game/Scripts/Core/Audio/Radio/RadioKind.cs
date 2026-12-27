namespace Stealth.Audio
{
    /// <summary>
    /// The players' radios: each works at any distance and each is broken in its own way (there is no good one) — the
    /// player picks which fault to live with at the bunker's radio station. In the order the station opens them; the
    /// number travels and is baked into the screens, so a new one goes at the end.
    /// </summary>
    public enum RadioKind : byte
    {
        /// <summary>Its speed and pitch wander slowly: a dull bass now, helium a minute later.</summary>
        Drift,
        /// <summary>Holds some lines for a few seconds before sending them, says some twice.</summary>
        Jam,
        /// <summary>Runs on a hand dynamo: nothing is sent unless the speaker keeps pressing Space.</summary>
        Dynamo,
        /// <summary>Tunes everything said to a melody.</summary>
        Music,
        /// <summary>Is heard from a second place of the house too: the voice does not tell where its speaker is.</summary>
        Echo,
    }
}
