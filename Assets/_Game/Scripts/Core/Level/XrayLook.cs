namespace Stealth.Level
{
    /// <summary>
    /// How something is drawn through walls, the weakest first: one renderer marked twice shows the stronger. Each has its
    /// own rendering layer, which the renderer's see-through passes draw (<c>XrayPasses</c>).
    /// </summary>
    public enum XrayLook
    {
        /// <summary>Seen only in view.</summary>
        None,
        /// <summary>A thing a player marked for the team: yellow-green (features "MarkedThing*").</summary>
        Thing,
        /// <summary>Linus crawling in a duct: pale blue (features "MuleXray*").</summary>
        MuleInDuct,
        /// <summary>Linus on his way to a call or back to the car, on the floor or in a duct: green (features "MuleCalled*").</summary>
        MuleCalled,
        /// <summary>A robot or device a teammate marked, a player calling for help: red (features "MarkedXray*").</summary>
        Marked,
    }
}
