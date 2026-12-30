namespace Stealth.Level
{
    /// <summary>
    /// Whose a hospital's treatment room or office is (<see cref="HospitalPosts"/>): a doctor of one speciality, a room
    /// nurses work in, or one of the people who run the place. A plate's name is the value's own, in small letters
    /// (<see cref="RoomTitles"/>).
    /// </summary>
    public enum RoomPost
    {
        None,
        // the doctors of a general hospital's outpatients
        Gp, Cardiologist, Neurologist, Ent, Surgeon, Orthopaedist, Dermatologist, Paediatrician, Ultrasound, Physiotherapist, EyeDoctor, Endocrinologist, Psychologist,
        // the treatment rooms of the wards and the emergency department, the outpatients' nurses' rooms
        Exam, Procedure, Infusion,
        // the offices
        HeadDoctor, HeadNurse, Accounts, Personnel, Manager, Cashier, DepartmentHead, Radiologist, LabManager, Records, OnCall,
        // a dental clinic's and an eye clinic's
        Dentist, Orthodontist, DentalSurgeon, Hygienist, Optometrist, ContactLens,
    }
}
