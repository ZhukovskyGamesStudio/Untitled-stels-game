namespace Stealth.Level
{
    /// <summary>
    /// What a hospital's office is: a doctor's consulting room (the desk, a chair for the patient, the couch behind its
    /// screen), the records office (the clerk's desk, files, the copier), the staff's on-call room (a bed, lockers,
    /// armchairs) or the desk of someone who sees no patients there (the head doctor, the accounts, a manager). By its post:
    /// <see cref="HospitalPosts.PracticeOf"/>.
    /// </summary>
    public enum Practice { Consulting, Records, OnCall, Desk }
}
