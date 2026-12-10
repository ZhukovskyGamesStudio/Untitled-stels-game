namespace Stealth.Level
{
    /// <summary>
    /// What a hospital's pharmacy is (the user's references, 2026-12-08): the dispensary (a wall of shelving behind a
    /// dispensing counter that faces the room — white and glossy, or a bowed wood-faced counter before shelves over a wooden
    /// base: <see cref="ClinicRooms.PharmacyWood"/>), the stock room (grey steel shelving on the walls and in rows, a work table
    /// piled with packs), or the automated pharmacy (dispensing machines in a white shelf wall, double-sided shelf islands
    /// in the middle, a service counter). Every one has a dispensing machine whose cabinet opens with a code.
    /// </summary>
    public enum PharmacyLayout { Dispensary, Stock, Automated }
}
