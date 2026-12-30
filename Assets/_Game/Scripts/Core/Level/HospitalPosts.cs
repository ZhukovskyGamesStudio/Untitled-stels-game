using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// Who works in a hospital's treatment rooms and offices (pure, by the house's seed; user, 2026-12-30: there is no such
    /// thing as a «doctor's office» — each doctor has a speciality, several of the same are usual). Dealt over the whole
    /// house at once, before the furniture: the room is furnished for it and its plate says it, so the two agree. General
    /// practitioners are every third doctor, no other speciality comes twice until all have come; one head doctor a house.
    /// </summary>
    public static class HospitalPosts
    {
        /// <summary>The specialities of a general hospital's outpatients, besides the general practitioner (a psychologist has no treatment room: an office).</summary>
        internal static readonly RoomPost[] Specialists =
        {
            RoomPost.Cardiologist, RoomPost.Neurologist, RoomPost.Ent, RoomPost.Surgeon, RoomPost.Orthopaedist, RoomPost.Dermatologist,
            RoomPost.Paediatrician, RoomPost.Ultrasound, RoomPost.Physiotherapist, RoomPost.EyeDoctor, RoomPost.Endocrinologist,
        };

        // (in turn, again from the first when there are more rooms)
        static readonly RoomPost[] s_Dental = { RoomPost.Dentist, RoomPost.Dentist, RoomPost.Hygienist, RoomPost.Orthodontist, RoomPost.Dentist, RoomPost.DentalSurgeon };
        static readonly RoomPost[] s_Eye = { RoomPost.EyeDoctor, RoomPost.Optometrist, RoomPost.EyeDoctor, RoomPost.ContactLens, RoomPost.EyeDoctor, RoomPost.Optometrist };
        static readonly RoomPost[] s_Admin = { RoomPost.HeadDoctor, RoomPost.Accounts, RoomPost.HeadNurse, RoomPost.Personnel };
        static readonly RoomPost[] s_AdminMore = { RoomPost.Records, RoomPost.OnCall, RoomPost.Accounts, RoomPost.Personnel };
        static readonly RoomPost[] s_Consulting = { RoomPost.Psychologist, RoomPost.Endocrinologist, RoomPost.Gp, RoomPost.Neurologist };
        static readonly RoomPost[] s_Front = { RoomPost.Cashier, RoomPost.Records, RoomPost.OnCall };
        static readonly RoomPost[] s_Imaging = { RoomPost.Radiologist, RoomPost.Records, RoomPost.OnCall };
        static readonly RoomPost[] s_Labs = { RoomPost.LabManager, RoomPost.Records, RoomPost.OnCall };
        static readonly RoomPost[] s_Services = { RoomPost.Manager, RoomPost.Records, RoomPost.OnCall };
        static readonly RoomPost[] s_Unit = { RoomPost.DepartmentHead, RoomPost.OnCall, RoomPost.Records };

        /// <summary>From this many outpatients' rooms one is the nurses' procedure room; from this many another, big enough, has the drips.</summary>
        internal const int ProcedureFrom = 3, InfusionFrom = 6;

        /// <summary>
        /// Gives every treatment room and office of a hospital its post (<see cref="PlanRoom.Post"/>); nothing in other houses.
        /// After the rooms' types are settled (the robots have taken theirs), before the furniture.
        /// </summary>
        internal static void Assign(LevelLayout l)
        {
            if (l.PlanKind != HouseKind.Hospital) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.HospitalPosts, 0));
            var specialty = ClinicRooms.SpecialtyOf(l.Seed);
            bool general = specialty == HospitalSpecialty.General;
            var clinic = new List<PlanRoom>();
            var offices = new List<PlanRoom>();
            foreach (var r in l.Plan.Rooms)
            {
                if (r.Type is not (RoomType.Infirmary or RoomType.Office)) continue;
                // (the vault, the hidden room and what the brief keeps for staff name nobody on a plate: they take nobody's place)
                if (r.Id == l.VaultRoom || r.Id == l.HiddenRoom || r.Claim is BriefClaim.MainJob or BriefClaim.Charging) r.Post = r.Type == RoomType.Office ? RoomPost.Records : general ? RoomPost.Exam : specialty == HospitalSpecialty.Dental ? RoomPost.Dentist : RoomPost.EyeDoctor;
                else if (r.Type == RoomType.Office) offices.Add(r);
                else if (!general || r.Unit == HospitalUnit.Outpatients) clinic.Add(r);
                else r.Post = PostOf(ClinicRooms.TreatmentKindOf(l.Seed, r));
            }
            Shuffle(clinic, rng);
            if (general) Outpatients(clinic, rng);
            else for (int i = 0; i < clinic.Count; i++) clinic[i].Post = specialty == HospitalSpecialty.Dental ? s_Dental[i % s_Dental.Length] : s_Eye[i % s_Eye.Length];
            var taken = new HashSet<RoomPost>();
            foreach (var r in clinic) taken.Add(r.Post);
            Offices(offices, general, taken, rng);
        }

        /// <summary>The nurses' rooms first (the drips need a long wall: the biggest room), then the doctors; the physiotherapist the biggest of theirs.</summary>
        static void Outpatients(List<PlanRoom> rooms, System.Random rng)
        {
            var left = new List<PlanRoom>(rooms);
            if (rooms.Count >= InfusionFrom && Biggest(left) is { } big && big.Area >= ClinicRooms.InfusionArea) { big.Post = RoomPost.Infusion; left.Remove(big); }
            if (rooms.Count >= ProcedureFrom) { left[0].Post = RoomPost.Procedure; left.RemoveAt(0); }
            var doctors = Doctors(left.Count, rng);
            int gym = doctors.IndexOf(RoomPost.Physiotherapist);
            if (gym >= 0)
            {
                int most = left.IndexOf(Biggest(left));
                (doctors[gym], doctors[most]) = (doctors[most], doctors[gym]);
            }
            for (int i = 0; i < left.Count; i++) left[i].Post = doctors[i];
        }

        /// <summary><paramref name="n"/> doctors: every third a general practitioner, the others each speciality once in a mixed order, then again.</summary>
        internal static List<RoomPost> Doctors(int n, System.Random rng)
        {
            var others = new List<RoomPost>(Specialists);
            Shuffle(others, rng);
            var list = new List<RoomPost>();
            for (int i = 0, next = 0; i < n; i++) list.Add(i % 3 == 0 ? RoomPost.Gp : others[next++ % others.Count]);
            return list;
        }

        /// <summary>The offices department by department on each floor (the administration's over the whole house), in a mixed order.</summary>
        static void Offices(List<PlanRoom> rooms, bool general, HashSet<RoomPost> taken, System.Random rng)
        {
            var given = new Dictionary<(HospitalUnit unit, int floor), int>();
            Shuffle(rooms, rng);
            // a dental or an eye clinic sees its patients before an operation in a room with a couch: its treatment rooms have none
            if (!general && Biggest(rooms) is { } couch) { couch.Post = RoomPost.Exam; rooms.Remove(couch); }
            int first = rng.Next(s_Consulting.Length); // (one consulting office a house: not the same doctor's in every one)
            foreach (var r in rooms)
            {
                bool admin = r.Unit == HospitalUnit.Admin;
                var key = (r.Unit, admin ? 0 : r.Floor);
                int i = given.GetValueOrDefault(key);
                given[key] = i + 1;
                r.Post = r.Unit switch
                {
                    HospitalUnit.Admin => i < s_Admin.Length ? s_Admin[i] : s_AdminMore[(i - s_Admin.Length) % s_AdminMore.Length],
                    HospitalUnit.Outpatients => general ? Consulting(first, taken) : s_Front[i % s_Front.Length],
                    HospitalUnit.Diagnostics => s_Imaging[i % s_Imaging.Length],
                    HospitalUnit.Labs => s_Labs[i % s_Labs.Length],
                    HospitalUnit.Services => s_Services[i % s_Services.Length],
                    _ => s_Unit[i % s_Unit.Length],
                };
            }
        }

        /// <summary>The next doctor of a consulting office: one the house has not got yet, else another general practitioner.</summary>
        static RoomPost Consulting(int first, HashSet<RoomPost> taken)
        {
            for (int i = 0; i < s_Consulting.Length; i++)
                if (taken.Add(s_Consulting[(first + i) % s_Consulting.Length])) return s_Consulting[(first + i) % s_Consulting.Length];
            return RoomPost.Gp;
        }

        /// <summary>What kind of treatment room a post is furnished as.</summary>
        internal static TreatmentKind KindOf(RoomPost post) => post switch
        {
            RoomPost.Procedure => TreatmentKind.Procedure,
            RoomPost.Infusion => TreatmentKind.Infusion,
            _ => TreatmentKind.Examination,
        };

        static RoomPost PostOf(TreatmentKind kind) => kind switch
        {
            TreatmentKind.Procedure => RoomPost.Procedure,
            TreatmentKind.Infusion => RoomPost.Infusion,
            _ => RoomPost.Exam,
        };

        /// <summary>What kind of office a post is furnished as: a doctor's with its couch, the files, a bed for the one on call, else a desk's.</summary>
        internal static Practice PracticeOf(RoomPost post) => post switch
        {
            RoomPost.Gp or RoomPost.Neurologist or RoomPost.Endocrinologist or RoomPost.Exam => Practice.Consulting,
            RoomPost.Records or RoomPost.None => Practice.Records,
            RoomPost.OnCall => Practice.OnCall,
            _ => Practice.Desk,
        };

        /// <summary>
        /// The pieces a post's room is known by, first the one that matters most (none: its couch and desk say enough). The
        /// one at the couch's head is <see cref="Bedside"/>; the ENT doctor's chair and unit stand in place of the couch.
        /// </summary>
        internal static PropKind[] OwnOf(RoomPost post) => post switch
        {
            RoomPost.Gp => s_Gp,
            RoomPost.Exam => s_Exam,
            RoomPost.Neurologist => s_Neurologist,
            RoomPost.Surgeon => s_Surgeon,
            RoomPost.Orthopaedist => s_Orthopaedist,
            RoomPost.Paediatrician => s_Paediatrician,
            RoomPost.Physiotherapist => s_Physiotherapist,
            RoomPost.EyeDoctor => s_EyeDoctor,
            RoomPost.Endocrinologist => s_Endocrinologist,
            RoomPost.Psychologist or RoomPost.HeadDoctor => s_Sofa,
            RoomPost.Radiologist => s_Neurologist,
            RoomPost.HeadNurse => s_HeadNurse,
            RoomPost.Accounts or RoomPost.Personnel or RoomPost.Cashier => s_Copier,
            RoomPost.Manager or RoomPost.DepartmentHead or RoomPost.LabManager => s_Bookshelf,
            _ => s_Nothing,
        };

        static readonly PropKind[] s_Nothing = { }, s_Exam = { PropKind.ExamTable }, s_Gp = { PropKind.WeighingScale }, s_Neurologist = { PropKind.XrayViewer }, s_Surgeon = { PropKind.InstrumentTable },
            s_Orthopaedist = { PropKind.AnatomySkeleton, PropKind.PlasterTrolley, PropKind.XrayViewer }, s_Paediatrician = { PropKind.BabyScale },
            s_Physiotherapist = { PropKind.WallBars, PropKind.ExerciseBike }, s_EyeDoctor = { PropKind.EyeInstrumentTable, PropKind.VisionChart },
            s_Endocrinologist = { PropKind.WeighingScale, PropKind.MedFridge }, s_Sofa = { PropKind.Sofa }, s_HeadNurse = { PropKind.MedicineCabinet },
            s_Copier = { PropKind.Copier }, s_Bookshelf = { PropKind.Bookshelf };

        /// <summary>What stands at the examination couch's head: the doctor's machine, else the vitals monitor.</summary>
        internal static PropKind Bedside(RoomPost post) => post switch
        {
            RoomPost.Cardiologist => PropKind.EcgCart,
            RoomPost.Ultrasound => PropKind.UltrasoundMachine,
            RoomPost.Dermatologist => PropKind.MagnifierLamp,
            _ => PropKind.VitalsMonitor,
        };

        static PlanRoom Biggest(List<PlanRoom> rooms)
        {
            PlanRoom best = null;
            foreach (var r in rooms) if (best == null || r.Area > best.Area) best = r;
            return best;
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
