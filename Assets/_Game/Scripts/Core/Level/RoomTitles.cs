using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// What a hospital room's door plate calls it (pure; <see cref="RoomPlates"/>): what the room is furnished as, so the
    /// plate and what is behind the door agree. What the robots took over (the prison, the charging rooms, the vault) still
    /// has the plate of what the hospital had there (<see cref="Former"/>; user, 2026-12-30: nobody hung an «Isolation room» on a prison).
    /// </summary>
    public static class RoomTitles
    {
        /// <summary>Every name a plate may have (their texts: <see cref="KeyOf"/>).</summary>
        internal static readonly string[] All =
        {
            "dentist", "orthodontist", "dentalsurgeon", "hygienist", "eyedoctor", "optometrist", "contactlens", "gp", "cardiologist", "neurologist", "ent", "surgeon",
            "orthopaedist", "dermatologist", "paediatrician", "ultrasound", "physiotherapist", "endocrinologist", "psychologist", "exam", "procedure", "infusion",
            "headdoctor", "headnurse", "accounts", "personnel", "manager", "cashier", "departmenthead", "radiologist", "labmanager", "records", "oncall", "ward", "recovery", "nurses", "icu", "operating", "xray", "ct", "dentalxray",
            "eyetests", "lab", "dentallab", "lenslab", "morgue", "pharmacy", "archive", "clean", "sterile", "dirty", "storage", "cleaners", "restroom", "lockers", "kitchen",
            "dayroom", "staffroom", "relatives", "meeting", "security", "staffonly",
        };

        /// <summary>A name's text key.</summary>
        public static string KeyOf(string name) => "room." + name;

        /// <summary>The room's name in a hospital's <paramref name="layout"/> (one of <see cref="All"/>).</summary>
        public static string Of(LevelLayout layout, PlanRoom room)
        {
            if (Taken(layout, room)) return Former(layout, room);
            int seed = layout.Seed;
            var specialty = ClinicRooms.SpecialtyOf(seed);
            bool general = specialty == HospitalSpecialty.General, dental = specialty == HospitalSpecialty.Dental;
            switch (room.Type)
            {
                case RoomType.Infirmary or RoomType.Office: return room.Post == RoomPost.None ? "staffonly" : NameOf(room.Post);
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
                case RoomType.Lounge:
                    return ClinicRooms.LoungeOf(seed, room) switch { ClinicLounge.DayRoom => "dayroom", ClinicLounge.Relatives => "relatives", _ => "staffroom" };
                default: return "staffonly";
            }
        }

        /// <summary>The robots have it now: the vault, a charging room, the prison.</summary>
        internal static bool Taken(LevelLayout layout, PlanRoom room) =>
            room.Id == layout.VaultRoom || room.Claim is BriefClaim.MainJob or BriefClaim.Charging || room.Type is RoomType.Prison or RoomType.ChargingStation;

        /// <summary>
        /// What a room of the robots' was in the hospital: one of the plain rooms its department has several of, by the house's seed
        /// (the plate alone tells it, the furniture is the robots').
        /// </summary>
        static string Former(LevelLayout layout, PlanRoom room)
        {
            bool general = ClinicRooms.SpecialtyOf(layout.Seed) == HospitalSpecialty.General;
            var had = room.Unit switch
            {
                HospitalUnit.Outpatients => general ? s_HadOutpatients : s_HadClinic,
                HospitalUnit.Emergency => s_HadOutpatients,
                HospitalUnit.Diagnostics => general ? s_HadDiagnostics : s_HadClinic,
                HospitalUnit.Ward or HospitalUnit.IntensiveCare => general ? s_HadWard : s_HadClinic,
                HospitalUnit.Theatres => s_HadTheatres,
                HospitalUnit.Labs => s_HadLabs,
                HospitalUnit.Admin => s_HadAdmin,
                _ => s_HadServices,
            };
            return had[new System.Random(LevelRandom.Mix(layout.Seed, Salt.FormerRooms, room.Id)).Next(had.Length)];
        }

        static readonly string[] s_HadOutpatients = { "exam", "procedure", "exam", "records" }, s_HadClinic = { "recovery", "records", "storage", "staffroom" },
            s_HadDiagnostics = { "ultrasound", "records", "exam" }, s_HadWard = { "ward", "ward", "ward", "procedure" }, s_HadTheatres = { "recovery", "sterile", "lockers" },
            s_HadLabs = { "lab", "storage", "records" }, s_HadAdmin = { "meeting", "accounts", "staffroom", "records" }, s_HadServices = { "storage", "clean", "lockers", "staffroom" };

        /// <summary>A post's name on a plate.</summary>
        internal static string NameOf(RoomPost post) => post.ToString().ToLowerInvariant();

        /// <summary>A piece of <paramref name="kind"/> stands in the room.</summary>
        static bool Holds(LevelLayout layout, PlanRoom room, PropKind kind)
        {
            foreach (var p in layout.Props)
                if (p.Kind == kind && layout.RoomAt(p.Position + UnityEngine.Vector3.up * 0.3f)?.Id == room.Id) return true;
            return false;
        }
    }
}
