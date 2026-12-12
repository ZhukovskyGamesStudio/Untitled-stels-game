namespace Stealth.Level
{
    /// <summary>
    /// What a hospital's intensive care is (the user's references, 2026-12-09): a single room round one powered bed (the
    /// ceiling boom with its monitors over the bed's head, the ventilator and the pump pole beside it, cabinets over a
    /// counter and sink, the patient's recliner), an open bay (powered beds in a row along a wall, each in its curtain with
    /// its pump pole, a ventilator by every other one, the nurse's workstation facing them), or glass cubicles (bays along a
    /// wall between floor-to-ceiling glass partitions, an aisle before them, the nurse's workstation and linen cupboards on
    /// its far side). Which by the room's size and the seed: <see cref="ClinicRooms.IcuLayoutOf"/>.
    /// </summary>
    public enum IcuLayout { Single, OpenBay, Cubicles }
}
