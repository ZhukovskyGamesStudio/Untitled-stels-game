namespace Stealth.Level
{
    /// <summary>
    /// What a hospital is as a whole (user, 2026-12-11: one specialty a house, so its rooms agree): a general hospital, a
    /// dental clinic (its treatment rooms are dental surgeries, its reception a practice's front desk with a fish tank and a
    /// children's corner), or an eye clinic (its treatment rooms are refraction lanes with the acuity chart on the wall, its
    /// reception an optician's with a wall of frames and the fitting table). By the seed: <see cref="ClinicRooms.SpecialtyOf"/>.
    /// </summary>
    public enum HospitalSpecialty { General, Dental, Eye }
}
