using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// What a hospital room's door plate calls it (pure; <see cref="RoomPlates"/>): what the room is furnished as, so the
    /// plate and what is behind the door agree. What the robots took over or keep shut (the vault, the charging rooms) is
    /// only «staff only»: the plate gives no job away.
    /// </summary>
    public static class RoomTitles
    {
        static readonly string[] s_Dental = { "dentist", "dentist", "dentist", "orthodontist", "dentalsurgeon", "hygienist" };
        static readonly string[] s_Eye = { "eyedoctor", "eyedoctor", "eyedoctor", "optometrist", "optometrist", "contactlens" };
        static readonly string[] s_Doctors = { "gp", "gp", "cardiologist", "neurologist", "ent", "surgeon", "orthopaedist" };

        /// <summary>Every name a plate may have (their texts: <see cref="KeyOf"/>).</summary>
        internal static readonly string[] All =
        {
            "dentist", "orthodontist", "dentalsurgeon", "hygienist", "eyedoctor", "optometrist", "contactlens", "gp", "cardiologist", "neurologist", "ent", "surgeon",
            "orthopaedist", "exam", "procedure", "infusion", "doctor", "records", "oncall", "ward", "recovery", "nurses", "icu", "operating", "xray", "ct", "dentalxray",
            "eyetests", "lab", "dentallab", "lenslab", "morgue", "pharmacy", "archive", "clean", "sterile", "dirty", "storage", "cleaners", "restroom", "lockers", "kitchen",
            "dayroom", "staffroom", "relatives", "meeting", "security", "isolation", "staffonly",
        };

        /// <summary>A name's text key.</summary>
        public static string KeyOf(string name) => "room." + name;

        /// <summary>The room's name in a hospital's <paramref name="layout"/> (one of <see cref="All"/>).</summary>
        public static string Of(LevelLayout layout, PlanRoom room)
        {
            if (room.Id == layout.VaultRoom || room.Claim is BriefClaim.MainJob or BriefClaim.Charging) return "staffonly";
            int seed = layout.Seed;
            var specialty = ClinicRooms.SpecialtyOf(seed);
            bool general = specialty == HospitalSpecialty.General, dental = specialty == HospitalSpecialty.Dental;
            string Rolled(string[] names) => names[new System.Random(LevelRandom.Mix(seed, Salt.RoomTitles, room.Id)).Next(names.Length)];
            switch (room.Type)
            {
                case RoomType.Infirmary:
                    if (!general) return Rolled(dental ? s_Dental : s_Eye);
                    return ClinicRooms.TreatmentKindOf(seed, room) switch
                    {
                        TreatmentKind.Procedure => "procedure",
                        TreatmentKind.Infusion => "infusion",
                        _ => room.Unit == HospitalUnit.Outpatients ? Rolled(s_Doctors) : "exam",
                    };
                case RoomType.Office:
                    return ClinicRooms.PracticeOf(seed, room.Id) switch { Practice.Records => "records", Practice.OnCall => "oncall", _ => "doctor" };
                case RoomType.Ward: return general ? "ward" : "recovery";
                case RoomType.NurseStation: return "nurses";
                case RoomType.IntensiveCare: return "icu";
                case RoomType.Operating: return "operating";
                case RoomType.Imaging: return general ? Holds(layout, room, PropKind.CtScanner) ? "ct" : "xray" : dental ? "dentalxray" : "eyetests";
                case RoomType.Lab: return general ? "lab" : dental ? "dentallab" : "lenslab";
                case RoomType.Morgue: return "morgue";
                case RoomType.Pharmacy: return "pharmacy";
                case RoomType.Archive: return "archive";
                case RoomType.CleanUtility: return room.Unit is HospitalUnit.Theatres or HospitalUnit.Services ? "sterile" : "clean";
                case RoomType.DirtyUtility: return "dirty";
                case RoomType.Storage: return "storage";
                case RoomType.Utility: return "cleaners";
                case RoomType.Restroom: return "restroom";
                case RoomType.LockerRoom: return "lockers";
                case RoomType.Kitchen: return "kitchen";
                case RoomType.Meeting: return "meeting";
                case RoomType.ControlRoom: return "security";
                case RoomType.Prison: return "isolation";
                case RoomType.Lounge:
                    return ClinicRooms.LoungeOf(seed, room) switch { ClinicLounge.DayRoom => "dayroom", ClinicLounge.Relatives => "relatives", _ => "staffroom" };
                default: return "staffonly";
            }
        }

        /// <summary>A piece of <paramref name="kind"/> stands in the room.</summary>
        static bool Holds(LevelLayout layout, PlanRoom room, PropKind kind)
        {
            foreach (var p in layout.Props)
                if (p.Kind == kind && layout.RoomAt(p.Position + UnityEngine.Vector3.up * 0.3f)?.Id == room.Id) return true;
            return false;
        }
    }
}
