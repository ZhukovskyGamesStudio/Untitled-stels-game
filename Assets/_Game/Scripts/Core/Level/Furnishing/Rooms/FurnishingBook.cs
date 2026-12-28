namespace Stealth.Level
{
    /// <summary>Which set of furnishings a room takes, by its type (a hospital's offices and labs have their own).</summary>
    internal sealed class FurnishingBook
    {
        readonly RoomFurnishing m_Home, m_Passage, m_Office, m_Tech, m_Clinic, m_ClinicLab, m_Pharmacy, m_IntensiveCare, m_Archive, m_UtilityRooms, m_Prison, m_Dental, m_Eye, m_Treatment, m_ClinicLounge, m_SpecialtyLab, m_SpecialtyImaging, m_DaySurgery, m_Staff, m_Leisure, m_Service, m_Landmark;

        public FurnishingBook(FurnishSite site)
        {
            m_Home = new HomeFurnishing(site);
            m_Passage = new PassageFurnishing(site);
            m_Office = new OfficeFurnishing(site);
            m_Tech = new TechFurnishing(site);
            m_Clinic = new ClinicFurnishing(site);
            m_ClinicLab = new ClinicLabFurnishing(site);
            m_Pharmacy = new PharmacyFurnishing(site);
            m_IntensiveCare = new IntensiveCareFurnishing(site);
            m_Archive = new ArchiveFurnishing(site);
            m_UtilityRooms = new UtilityRoomFurnishing(site);
            m_Prison = new PrisonFurnishing(site);
            m_Dental = new DentalFurnishing(site);
            m_Eye = new EyeFurnishing(site);
            m_Treatment = new TreatmentFurnishing(site);
            m_ClinicLounge = new ClinicLoungeFurnishing(site);
            m_SpecialtyLab = new SpecialtyLabFurnishing(site);
            m_SpecialtyImaging = new SpecialtyImagingFurnishing(site);
            m_DaySurgery = new DaySurgeryFurnishing(site);
            m_Staff = new StaffFurnishing(site);
            m_Leisure = new LeisureFurnishing(site);
            m_Service = new ServiceFurnishing(site);
            m_Landmark = new LandmarkFurnishing(site);
        }

        /// <summary>
        /// The set for a room (a hospital floor's landmark: its own) of <paramref name="type"/> (<paramref name="clinic"/>: in a hospital, which is a <paramref name="specialty"/>:
        /// a dental or eye clinic's treatment rooms, reception, lab, imaging, theatres and wards have their own); null: nothing to put.
        /// </summary>
        public RoomFurnishing For(PlanRoom room, bool clinic, HospitalSpecialty specialty) =>
            room.Landmark != Landmark.None ? m_Landmark : For(room.Type, clinic, specialty);

        RoomFurnishing For(RoomType type, bool clinic, HospitalSpecialty specialty) => type switch
        {
            RoomType.Infirmary or RoomType.Lobby when clinic && specialty == HospitalSpecialty.Dental => m_Dental,
            RoomType.Infirmary or RoomType.Lobby when clinic && specialty == HospitalSpecialty.Eye => m_Eye,
            RoomType.Infirmary when clinic => m_Treatment, // (a general hospital's: examination, procedure and infusion rooms)
            RoomType.Lounge when clinic => m_ClinicLounge,
            RoomType.Utility when clinic => m_UtilityRooms, // (the drain's plant room: the cleaners' store)
            RoomType.Lab when clinic && specialty != HospitalSpecialty.General => m_SpecialtyLab,
            RoomType.Imaging when clinic && specialty != HospitalSpecialty.General => m_SpecialtyImaging,
            RoomType.Operating or RoomType.Ward when clinic && specialty != HospitalSpecialty.General => m_DaySurgery,
            RoomType.Archive => m_Archive,
            RoomType.CleanUtility or RoomType.DirtyUtility => m_UtilityRooms,
            RoomType.Prison => m_Prison,
            RoomType.Office when clinic => m_Clinic,
            RoomType.Lab when clinic => m_ClinicLab,
            RoomType.Pharmacy => m_Pharmacy,
            RoomType.IntensiveCare => m_IntensiveCare,
            RoomType.Bedroom or RoomType.Living or RoomType.FlatHall or RoomType.Bathroom => m_Home,
            RoomType.Corridor or RoomType.Hall or RoomType.Lobby => m_Passage,
            RoomType.Office or RoomType.OpenSpace or RoomType.Meeting or RoomType.CopyRoom => m_Office,
            RoomType.Server or RoomType.ControlRoom or RoomType.Lab => m_Tech,
            RoomType.Ward or RoomType.NurseStation or RoomType.Operating or RoomType.Morgue or RoomType.Imaging => m_Clinic,
            RoomType.Kitchen or RoomType.Restroom or RoomType.LockerRoom or RoomType.NapRoom or RoomType.Infirmary => m_Staff,
            RoomType.Lounge or RoomType.GameRoom or RoomType.Gym or RoomType.Library or RoomType.Studio => m_Leisure,
            RoomType.Workshop or RoomType.PaintBooth or RoomType.Storage or RoomType.ChargingStation => m_Service,
            _ => null,
        };
    }
}
