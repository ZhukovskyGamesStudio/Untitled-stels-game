namespace Stealth.Items
{
    /// <summary>
    /// Where on the body a thing is worn (<see cref="ItemCatalog.WornOn"/>): it works only there — a gas mask on the head,
    /// a belt bag on the belt (it brings the belt's grid), boots on the feet.
    /// </summary>
    public enum WearSlot : byte { None, Head, Belt, Feet }
}
