namespace Stealth.Level
{
    /// <summary>
    /// What a general hospital's ward is (<see cref="ClinicRooms.WardLayoutOf"/>): a private room (one bed, the visitor's sofa,
    /// a television before the bed), a shared one (two or three beds side by side, the same before them), an open ward (three
    /// to six beds along its walls, nothing of a hotel's).
    /// </summary>
    public enum WardLayout { Private, Shared, Open }
}
