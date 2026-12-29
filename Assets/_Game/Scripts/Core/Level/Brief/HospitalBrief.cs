using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's brief from its seed (pure; Docs/ProgramFirstGenerator.md, stage 1): the size, the character
    /// (<see cref="HospitalProfile"/>), the departments the character and the size call for, each with its rooms at the game's
    /// size, the floor of each, the order from the entrance, the danger (N − 1 core departments for N floors, the dead parts) and
    /// the rooms the level names (<see cref="BriefClaim"/>). Every part draws from a stream of its own.
    /// </summary>
    public static class HospitalBrief
    {
        /// <summary>The departments after the ground floor's, in the order a character wants them (the first the most).</summary>
        static HospitalUnit[] Wanted(HospitalCharacter c) => c switch
        {
            HospitalCharacter.Acute => new[] { HospitalUnit.IntensiveCare, HospitalUnit.Ward, HospitalUnit.Theatres, HospitalUnit.Ward, HospitalUnit.Admin, HospitalUnit.Labs, HospitalUnit.Ward, HospitalUnit.Outpatients, HospitalUnit.Ward, HospitalUnit.Admin },
            HospitalCharacter.Surgical => new[] { HospitalUnit.Theatres, HospitalUnit.Ward, HospitalUnit.IntensiveCare, HospitalUnit.Ward, HospitalUnit.Admin, HospitalUnit.Labs, HospitalUnit.Ward, HospitalUnit.Outpatients, HospitalUnit.Ward, HospitalUnit.Admin },
            HospitalCharacter.Teaching => new[] { HospitalUnit.Labs, HospitalUnit.Ward, HospitalUnit.Theatres, HospitalUnit.IntensiveCare, HospitalUnit.Labs, HospitalUnit.Admin, HospitalUnit.Ward, HospitalUnit.Outpatients, HospitalUnit.Ward, HospitalUnit.Admin },
            HospitalCharacter.LongStay => new[] { HospitalUnit.Ward, HospitalUnit.Ward, HospitalUnit.Admin, HospitalUnit.Theatres, HospitalUnit.Ward, HospitalUnit.Labs, HospitalUnit.Outpatients, HospitalUnit.Ward, HospitalUnit.IntensiveCare, HospitalUnit.Admin },
            HospitalCharacter.Clinic => new[] { HospitalUnit.Outpatients, HospitalUnit.Admin, HospitalUnit.Theatres, HospitalUnit.Labs, HospitalUnit.Outpatients, HospitalUnit.Admin, HospitalUnit.Outpatients, HospitalUnit.Labs, HospitalUnit.Outpatients, HospitalUnit.Admin },
            _ => new[] { HospitalUnit.Ward, HospitalUnit.Theatres, HospitalUnit.IntensiveCare, HospitalUnit.Admin, HospitalUnit.Ward, HospitalUnit.Labs, HospitalUnit.Ward, HospitalUnit.Outpatients, HospitalUnit.Ward, HospitalUnit.Admin },
        };

        /// <summary>Which department of an upper floor is its core, the first the likeliest (the main job's is the first core of these).</summary>
        static readonly HospitalUnit[] CoreOrder =
        {
            HospitalUnit.Theatres, HospitalUnit.IntensiveCare, HospitalUnit.Labs, HospitalUnit.Ward, HospitalUnit.Admin, HospitalUnit.Outpatients,
        };

        /// <summary>A floor that has a ward already counts this much fuller to the next ward, m²: wards on floors of their own when it costs little.</summary>
        const float WardApart = 400f;

        public static HouseBrief Of(int seed, BuildingSettings building = null, DangerSettings danger = null)
        {
            building ??= new BuildingSettings();
            var s = building.HospitalBrief ?? new HospitalBriefSettings();
            danger ??= new DangerSettings();
            var brief = new HouseBrief { Seed = seed, Profile = HospitalProfile.Of(seed) };
            brief.Size = SizeOf(seed, s);
            var spec = s.SpecOf(brief.Size);
            brief.Floors = Mathf.Max(2, spec.Floors);
            brief.Court = Rng(seed, Salt.BriefCourt).NextDouble() < s.CourtChance;
            var rooms = new RoomMaker(s, building.RoomTypeRules);
            var units = Departments(brief, spec, Rng(seed, Salt.BriefDepartments), out int ground, out int count);
            for (int i = 0; i < count; i++) brief.Departments.Add(Schedule(units[i], brief, spec, rooms));
            // far too small for its size at the rooms' usual sizes: the next departments the character wants, rather than many
            // rooms padded onto a few later
            float k = 1f / (1f - Mathf.Clamp(s.CirculationShare, 0.15f, 0.5f));
            while (count < units.Count && (spec.Area.x / k - brief.RoomArea) > 0.5f * brief.RoomArea / brief.Departments.Count)
                brief.Departments.Add(Schedule(units[count++], brief, spec, rooms));
            Floors(brief, ground, s);
            Order(brief);
            Cores(brief, s, danger, Rng(seed, Salt.BriefDanger));
            Landmarks(brief, rooms, Rng(seed, Salt.BriefLandmarks));
            Claims(brief, rooms, Rng(seed, Salt.BriefClaims));
            Fit(brief, spec, s, rooms);
            DeadParts(brief, danger, Rng(seed, Salt.BriefDead));
            return brief;
        }

        static System.Random Rng(int seed, int salt) => new(LevelRandom.Mix(seed, salt, 0));

        /// <summary>The size: the forced one for playtests, else rolled by the weights.</summary>
        internal static HospitalSize SizeOf(int seed, HospitalBriefSettings s)
        {
            if (s.ForcedSize is >= 0 and <= (int)HospitalSize.Large) return (HospitalSize)s.ForcedSize;
            int total = 0;
            foreach (int w in s.SizeWeights) total += Mathf.Max(0, w);
            if (total <= 0) return HospitalSize.Medium;
            int roll = Rng(seed, Salt.BriefSize).Next(total);
            for (int i = 0; i < s.SizeWeights.Length; i++)
            {
                roll -= Mathf.Max(0, s.SizeWeights[i]);
                if (roll < 0) return (HospitalSize)Mathf.Min(i, (int)HospitalSize.Large);
            }
            return HospitalSize.Medium;
        }

        /// <summary>
        /// The departments: the ground floor's (outpatients round the lobby, diagnostics, the back of the house, an emergency if
        /// the hospital takes ambulances), then what the character wants, in its order, up to the size's most: the first
        /// <paramref name="count"/> (the drawn count, at least two for every upper floor) are the house's, the rest are what it
        /// takes next if its rooms are far too few for its size.
        /// </summary>
        static List<HospitalUnit> Departments(HouseBrief brief, HospitalSizeSpec spec, System.Random rng, out int ground, out int count)
        {
            var list = new List<HospitalUnit> { HospitalUnit.Outpatients, HospitalUnit.Diagnostics, HospitalUnit.Services };
            if (brief.Profile.Emergency) list.Insert(2, HospitalUnit.Emergency);
            ground = list.Count;
            int most = Mathf.Max(spec.Departments.x, spec.Departments.y);
            count = Mathf.Max(ground + 2 * (brief.Floors - 1), rng.Next(spec.Departments.x, most + 1));
            var wanted = Wanted(brief.Profile.Character);
            for (int i = 0; list.Count < Mathf.Max(count, most) && i < 4 * wanted.Length; i++)
            {
                var u = wanted[i % wanted.Length];
                if (u == HospitalUnit.Theatres && brief.Profile.Theatres <= 0 || list.Contains(u) && u is HospitalUnit.Theatres or HospitalUnit.IntensiveCare) continue;
                list.Add(u);
            }
            count = Mathf.Min(count, list.Count);
            return list;
        }

        /// <summary>A department's rooms by its kind, the character's counts and the size's.</summary>
        static BriefDepartment Schedule(HospitalUnit unit, HouseBrief brief, HospitalSizeSpec spec, RoomMaker rooms)
        {
            var d = new BriefDepartment { Unit = unit, Danger = DangerZone.Yellow };
            var p = brief.Profile;
            bool clinic = p.Character == HospitalCharacter.Clinic;
            void Add(RoomType t, int n = 1, RoomNeeds extra = RoomNeeds.None) { for (int i = 0; i < n; i++) d.Rooms.Add(rooms.Make(t, extra)); }
            bool first = !brief.Departments.Exists(o => o.Unit == unit);
            switch (unit)
            {
                case HospitalUnit.Outpatients:
                    Add(RoomType.Infirmary, first ? p.Exams : Mathf.Max(4, p.Exams - 2));
                    if (first) { Add(RoomType.Pharmacy); Add(RoomType.Utility); Add(RoomType.Restroom, 2, RoomNeeds.Public); }
                    else Add(RoomType.Restroom);
                    if (first) { Add(RoomType.CleanUtility); Add(RoomType.DirtyUtility); }
                    Add(RoomType.Office, 1, RoomNeeds.Optional);
                    break;
                case HospitalUnit.Diagnostics:
                    Add(RoomType.Imaging, Mathf.Max(1, p.Imaging));
                    if (p.Character != HospitalCharacter.Teaching) Add(RoomType.Lab);
                    Add(RoomType.Office);
                    Add(RoomType.Restroom);
                    break;
                case HospitalUnit.Services:
                    if (clinic) { Add(RoomType.CleanUtility); Add(RoomType.Office); } // (nobody lies or dies in a dental or eye clinic: its sterilization room, its manager)
                    else Add(RoomType.Morgue);
                    Add(RoomType.Archive);
                    Add(RoomType.LockerRoom);
                    Add(RoomType.Lounge, 1, RoomNeeds.Staff);
                    Add(RoomType.Kitchen);
                    Add(RoomType.Storage);
                    Add(RoomType.Restroom);
                    break;
                case HospitalUnit.Emergency:
                    Add(RoomType.Infirmary, p.Character == HospitalCharacter.Acute ? 4 : 3);
                    Add(RoomType.NurseStation);
                    if (p.Character == HospitalCharacter.Acute) Add(RoomType.Imaging);
                    Add(RoomType.CleanUtility);
                    Add(RoomType.DirtyUtility);
                    Add(RoomType.Restroom);
                    break;
                case HospitalUnit.Ward:
                    Add(RoomType.Ward, spec.WardRooms);
                    Add(RoomType.NurseStation);
                    Add(RoomType.CleanUtility);
                    Add(RoomType.DirtyUtility);
                    Add(RoomType.Kitchen);
                    Add(RoomType.Lounge, Mathf.Max(1, p.DayRooms));
                    Add(RoomType.Infirmary);
                    Add(RoomType.Office, 1, RoomNeeds.Optional);
                    break;
                case HospitalUnit.IntensiveCare:
                    Add(RoomType.IntensiveCare, spec.IcuRooms);
                    Add(RoomType.NurseStation);
                    Add(RoomType.CleanUtility);
                    Add(RoomType.DirtyUtility);
                    Add(RoomType.Storage);
                    break;
                case HospitalUnit.Theatres:
                    Add(RoomType.Operating, Mathf.Max(1, p.Theatres));
                    Add(clinic ? RoomType.Ward : RoomType.IntensiveCare); // (the recovery: a clinic's is a row of recliners, DaySurgeryFurnishing)
                    Add(RoomType.LockerRoom);
                    Add(RoomType.CleanUtility); // (the sterile store)
                    Add(RoomType.DirtyUtility);
                    break;
                case HospitalUnit.Labs:
                    Add(RoomType.Lab, Mathf.Max(2, p.Labs));
                    Add(RoomType.Office);
                    Add(RoomType.Storage);
                    break;
                default: // the administration
                    Add(RoomType.Office, 3);
                    Add(RoomType.Meeting);
                    Add(RoomType.Restroom);
                    Add(RoomType.Office, 1, RoomNeeds.Optional);
                    break;
            }
            return d;
        }

        /// <summary>
        /// The floors: the ground floor's departments (the first <paramref name="ground"/>, with the lobby) stay there; the
        /// theatres take the top floor; the rest go biggest first to the floor that would be least full for
        /// its size — the top one smaller (<see cref="HospitalBriefSettings.TopFloorShare"/>), a second ward on a floor or a ward
        /// on the ground floor counted <see cref="WardApart"/> fuller; the administration, labs, a second outpatients and a ward
        /// may stay on the ground floor. An upper floor with fewer than <see cref="MinPerUpperFloor"/> departments takes the
        /// smallest free one from the upper floor with the most departments, else from the ground floor; then
        /// <see cref="Balance"/>.
        /// </summary>
        static void Floors(HouseBrief brief, int ground, HospitalBriefSettings s)
        {
            int top = brief.Floors - 1;
            var load = new float[brief.Floors];
            var capacity = new float[brief.Floors];
            var wards = new int[brief.Floors];
            for (int f = 0; f <= top; f++) capacity[f] = f == top && top > 1 ? Mathf.Clamp(s.TopFloorShare, 0.3f, 1f) : 1f;
            load[0] = brief.Profile.LobbyFront * brief.Profile.LobbyDepth;
            var rest = new List<BriefDepartment>();
            for (int i = 0; i < brief.Departments.Count; i++)
            {
                var d = brief.Departments[i];
                if (i < ground) d.Floor = 0;
                else if (d.Unit == HospitalUnit.Theatres) d.Floor = top;
                else { rest.Add(d); continue; }
                load[d.Floor] += d.Area;
            }
            var index = new Dictionary<BriefDepartment, int>();
            for (int i = 0; i < rest.Count; i++) index[rest[i]] = i;
            rest.Sort((a, b) => a.Area != b.Area ? b.Area.CompareTo(a.Area) : index[a].CompareTo(index[b]));
            foreach (var d in rest)
            {
                bool groundOk = MayBeLow(d.Unit);
                int best = 1;
                float bestScore = float.MaxValue;
                for (int f = groundOk ? 0 : 1; f <= top; f++)
                {
                    float score = (load[f] + d.Area) / capacity[f] + (d.Unit == HospitalUnit.Ward ? (wards[f] + (f == 0 ? 1 : 0)) * WardApart : 0f);
                    if (score < bestScore) { bestScore = score; best = f; }
                }
                d.Floor = best;
                load[best] += d.Area;
                if (d.Unit == HospitalUnit.Ward) wards[best]++;
            }
            var count = new int[brief.Floors];
            foreach (var d in brief.Departments) count[d.Floor]++;
            // an upper floor with fewer than two departments takes the smallest free one from the upper floor that has the
            // most, else from the ground floor's free ones
            for (int f = 1; f <= top; f++)
                while (count[f] < MinPerUpperFloor)
                {
                    BriefDepartment move = null;
                    foreach (var d in rest)
                    {
                        if (d.Floor == f || d.Floor > 0 && count[d.Floor] <= MinPerUpperFloor) continue;
                        if (move == null) { move = d; continue; }
                        bool upper = d.Floor > 0, moveUpper = move.Floor > 0;
                        if (upper != moveUpper) { if (upper) move = d; continue; }
                        if (count[d.Floor] != count[move.Floor]) { if (count[d.Floor] > count[move.Floor]) move = d; continue; }
                        if (d.Area < move.Area) move = d;
                    }
                    if (move == null) break;
                    count[move.Floor]--;
                    load[move.Floor] -= move.Area;
                    if (move.Unit == HospitalUnit.Ward) { wards[move.Floor]--; wards[f]++; }
                    move.Floor = f;
                    count[f]++;
                    load[f] += move.Area;
                }
            Balance(rest, load, capacity, wards, count);
        }

        /// <summary>Departments an upper floor has at least (when the house has that many).</summary>
        const int MinPerUpperFloor = 2;



        /// <summary>A department that may lie on the ground floor beside the lobby's own: the administration, labs, more clinics, a ward (a rehabilitation ward on the garden).</summary>
        static bool MayBeLow(HospitalUnit u) => u is HospitalUnit.Admin or HospitalUnit.Labs or HospitalUnit.Outpatients or HospitalUnit.Ward;

        /// <summary>A department that is more of the same when the house is bigger (the theatres and the back of the house last).</summary>
        static bool Grows(HospitalUnit u) => u is not (HospitalUnit.Services or HospitalUnit.Theatres);

        /// <summary>The room a department has more of when the house is to be bigger.</summary>
        static RoomType MainRoom(HospitalUnit u) => u switch
        {
            HospitalUnit.Outpatients or HospitalUnit.Emergency => RoomType.Infirmary,
            HospitalUnit.Ward => RoomType.Ward,
            HospitalUnit.IntensiveCare => RoomType.IntensiveCare,
            HospitalUnit.Labs => RoomType.Lab,
            HospitalUnit.Diagnostics => RoomType.Imaging,
            HospitalUnit.Theatres => RoomType.Infirmary, // (the anaesthetic rooms)
            HospitalUnit.Services => RoomType.Lounge, // (the staff's)
            _ => RoomType.Office,
        };

        /// <summary>
        /// Moves and swaps of the free departments between floors while they even the floors out (never leaving an upper floor
        /// under <see cref="MinPerUpperFloor"/> departments; the cost: each floor's fullness
        /// for its size, a second ward, or a ward on the ground floor, counted <see cref="WardApart"/> fuller, squared and summed); what <see cref="MayBeLow"/> may go to
        /// the ground floor, the rest upstairs.
        /// </summary>
        static void Balance(List<BriefDepartment> free, float[] load, float[] capacity, int[] wards, int[] count)
        {
            float Cost()
            {
                float c = 0f;
                for (int f = 0; f < load.Length; f++)
                {
                    float x = load[f] / capacity[f] + Mathf.Max(0, wards[f] - (f == 0 ? 0 : 1)) * WardApart;
                    c += x * x;
                }
                return c;
            }
            void Put(BriefDepartment d, int f)
            {
                count[d.Floor]--;
                count[f]++;
                load[d.Floor] -= d.Area;
                if (d.Unit == HospitalUnit.Ward) wards[d.Floor]--;
                d.Floor = f;
                load[f] += d.Area;
                if (d.Unit == HospitalUnit.Ward) wards[f]++;
            }
            bool Allowed(BriefDepartment d, int f) => f > 0 || MayBeLow(d.Unit);
            for (int pass = 0; pass < 8; pass++)
            {
                bool better = false;
                foreach (var d in free)
                    for (int f = 0; f < load.Length; f++)
                    {
                        if (f == d.Floor || !Allowed(d, f) || d.Floor > 0 && count[d.Floor] <= MinPerUpperFloor) continue;
                        float before = Cost();
                        int from = d.Floor;
                        Put(d, f);
                        if (Cost() < before - 1f) better = true;
                        else Put(d, from);
                    }
                for (int i = 0; i < free.Count; i++)
                    for (int j = i + 1; j < free.Count; j++)
                    {
                        var a = free[i];
                        var b = free[j];
                        if (a.Floor == b.Floor || !Allowed(a, b.Floor) || !Allowed(b, a.Floor)) continue;
                        float before = Cost();
                        int fa = a.Floor, fb = b.Floor;
                        Put(a, fb);
                        Put(b, fa);
                        if (Cost() < before - 1f) better = true;
                        else { Put(a, fa); Put(b, fb); }
                    }
                if (!better) break;
            }
        }

        /// <summary>The order from the entrance: floor by floor; on the ground floor the outpatients first, the back of the house last.</summary>
        static void Order(HouseBrief brief)
        {
            int Rank(BriefDepartment d) => d.Floor > 0 ? 0 : d.Unit switch
            {
                HospitalUnit.Outpatients => 0, HospitalUnit.Diagnostics => 1, HospitalUnit.Emergency => 2, HospitalUnit.Services => 4, _ => 3,
            };
            var sorted = new List<BriefDepartment>(brief.Departments);
            var index = new Dictionary<BriefDepartment, int>();
            for (int i = 0; i < sorted.Count; i++) index[sorted[i]] = i;
            sorted.Sort((a, b) => a.Floor != b.Floor ? a.Floor.CompareTo(b.Floor) : Rank(a) != Rank(b) ? Rank(a).CompareTo(Rank(b)) : index[a].CompareTo(index[b]));
            brief.Departments.Clear();
            brief.Departments.AddRange(sorted);
            for (int i = 0; i < sorted.Count; i++) sorted[i].Order = i;
        }

        /// <summary>
        /// A landmark on every floor, in the floor's first department by the order that is no core (a public room never inside a
        /// red one): the ground floor's the light court if the house has one, else a café or a waiting hall, by turns up the
        /// floors (which first by the house).
        /// </summary>
        static void Landmarks(HouseBrief brief, RoomMaker rooms, System.Random rng)
        {
            bool cafe = rng.Next(2) == 0;
            for (int f = 0; f < brief.Floors; f++)
            {
                var d = brief.Departments.Find(o => o.Floor == f && !o.Core) ?? brief.Departments.Find(o => o.Floor == f);
                if (d == null) continue;
                var mark = f == 0 && brief.Court ? Landmark.Court : cafe ? Landmark.Cafe : Landmark.WaitingHall;
                if (mark != Landmark.Court) cafe = !cafe;
                var r = rooms.Landmark(mark);
                r.Landmark = mark;
                d.Rooms.Insert(0, r);
            }
        }

        /// <summary>
        /// The danger: the outpatients round the lobby living (green), every upper floor one core department (red: the first of
        /// <see cref="CoreOrder"/> there) — N − 1 cores for N floors — the rest workshop. With zones off the house is all yellow,
        /// but the cores are still chosen: the main job and the robots' rooms are in them.
        /// </summary>
        static void Cores(HouseBrief brief, HospitalBriefSettings s, DangerSettings danger, System.Random rng)
        {
            var lobby = brief.Departments.Find(o => o.Unit == HospitalUnit.Outpatients && o.Floor == 0);
            foreach (var d in brief.Departments)
            {
                d.Danger = d == lobby && danger.Enabled ? DangerZone.Green : DangerZone.Yellow;
                d.CoreShare = 0f;
                d.Core = false;
            }
            for (int f = 1; f < brief.Floors; f++)
            {
                BriefDepartment core = null;
                foreach (var u in CoreOrder)
                {
                    core = brief.Departments.Find(d => d.Floor == f && d.Unit == u);
                    if (core != null) break;
                }
                core ??= brief.Departments.Find(d => d.Floor == f);
                if (core == null) continue;
                core.Core = true;
                float share = Mathf.Lerp(s.CoreShare.x, s.CoreShare.y, (float)rng.NextDouble());
                if (!danger.Enabled) continue;
                core.Danger = DangerZone.Red;
                core.CoreShare = share;
            }
        }

        /// <summary>
        /// By the settings' chance, up to the settings' dead parts (the renegades'), each the last few rooms no claim names in a
        /// department's list (its far end, where the plan is to put them) — the back of the house, then the last workshop
        /// department upstairs — all of them under the settings' share of the rooms' area.
        /// </summary>
        static void DeadParts(HouseBrief brief, DangerSettings danger, System.Random rng)
        {
            if (!danger.Enabled || danger.DeadParts <= 0 || rng.NextDouble() >= danger.DeadChance) return;
            int parts = 1 + rng.Next(danger.DeadParts);
            float allowed = danger.DeadShare * brief.RoomArea, dead = 0f;
            var candidates = new List<BriefDepartment>();
            var services = brief.Departments.Find(d => d.Unit == HospitalUnit.Services);
            if (services != null) candidates.Add(services);
            for (int i = brief.Departments.Count - 1; i >= 0; i--)
            {
                var d = brief.Departments[i];
                if (d.Danger == DangerZone.Yellow && d != services && d.Floor > 0) { candidates.Add(d); break; }
            }
            foreach (var d in candidates)
            {
                if (parts-- <= 0) break;
                int want = Mathf.Clamp(1 + rng.Next(Mathf.Max(1, danger.DeadPartRooms)), 1, Mathf.Max(1, d.Rooms.Count / 3));
                var pick = new List<BriefRoom>();
                float area = 0f;
                for (int k = d.Rooms.Count - 1; k >= 0 && pick.Count < want; k--)
                {
                    var r = d.Rooms[k];
                    if (r.Claim != BriefClaim.None) continue;
                    pick.Add(r);
                    area += r.Area;
                }
                if (pick.Count == 0 || dead + area > allowed) continue;
                foreach (var r in pick) r.Dead = true;
                dead += area;
            }
        }

        /// <summary>
        /// The rooms the level names: the entry hatch's plant room and the exit's wet room, the storage room, the main job in
        /// the first core (a room of its own, the size of a vault: a core's big rooms are full of their machines), a charging room
        /// in every core, the control room in a workshop department below the top floor (its consoles — the camera and the hacking
        /// terminal — stand in the workshop's zone only, <see cref="SecuritySettings.ZonesOf"/>), the hidden room in one upstairs, the prison in one (every hospital has it).
        /// </summary>
        static void Claims(HouseBrief brief, RoomMaker rooms, System.Random rng)
        {
            void Name(HospitalUnit unit, RoomType type, BriefClaim claim)
            {
                var d = brief.Departments.Find(o => o.Unit == unit);
                var r = d?.Rooms.Find(o => o.Type == type && o.Claim == BriefClaim.None && !o.Optional);
                if (r != null) r.Claim = claim;
            }
            Name(HospitalUnit.Outpatients, RoomType.Utility, BriefClaim.EntryHatch);
            Name(HospitalUnit.Services, RoomType.Restroom, BriefClaim.Exit);
            var services = brief.Departments.Find(d => d.Unit == HospitalUnit.Services);
            int store = services?.Rooms.FindIndex(r => r.Type == RoomType.Storage && r.Claim == BriefClaim.None && !r.Optional) ?? -1;
            if (store >= 0) services.Rooms[store] = Claimed(rooms.Storage(), BriefClaim.Storage); // (its own size)
            foreach (var d in brief.Departments) foreach (var r in d.Rooms) if (r.Landmark != Landmark.None) r.Claim = BriefClaim.Landmark;
            var cores = brief.Departments.FindAll(d => d.Core);
            cores.Sort((a, b) =>
            {
                int byUnit = System.Array.IndexOf(CoreOrder, a.Unit).CompareTo(System.Array.IndexOf(CoreOrder, b.Unit));
                return byUnit != 0 ? byUnit : a.Order.CompareTo(b.Order);
            });
            if (cores.Count > 0)
            {
                cores[0].Rooms.Add(Claimed(rooms.MainJob(), BriefClaim.MainJob));
                foreach (var c in cores) c.Rooms.Add(Claimed(rooms.Charging(), BriefClaim.Charging));
            }
            var yellow = brief.Departments.FindAll(d => d.Floor > 0 && !d.Core);
            var hidden = yellow.Count > 0 ? yellow[rng.Next(yellow.Count)] : brief.Departments.Find(d => d.Unit == HospitalUnit.Services);
            hidden?.Rooms.Add(Claimed(rooms.Make(RoomType.Storage), BriefClaim.HiddenRoom));
            // (not on the smaller top floor; never the lobby's department, which is green)
            var staff = brief.Departments.FindAll(d => d.Floor < brief.Floors - 1 && !d.Core && !(d.Floor == 0 && d.Unit == HospitalUnit.Outpatients));
            if (staff.Count > 0) staff[rng.Next(staff.Count)].Rooms.Add(Claimed(rooms.Make(RoomType.ControlRoom), BriefClaim.ControlRoom));
            // the prison: always, upstairs where a workshop department is (a teammate has a way to go), below the smaller top floor
            var upstairs = staff.FindAll(d => d.Floor > 0);
            if (upstairs.Count > 0) staff = upstairs;
            if (staff.Count == 0) staff = brief.Departments.FindAll(d => !d.Core);
            if (staff.Count == 0) staff = brief.Departments;
            staff[rng.Next(staff.Count)].Rooms.Add(Claimed(rooms.Make(RoomType.Prison), BriefClaim.Prison));
        }

        static BriefRoom Claimed(BriefRoom r, BriefClaim claim)
        {
            r.Claim = claim;
            return r;
        }

        /// <summary>
        /// The building's area into the size's range and the floors alike (one footprint for all, the top one smaller): the
        /// optional rooms go while it is too big, and a smaller top floor's — then some of its ward's bedrooms — while its rooms at their smallest are still too many for it (the biggest first); every room grows or shrinks between its smallest and biggest
        /// to bring the building into range; then each floor's rooms grow or shrink so every floor is as full for its size
        /// (<see cref="EvenFloors"/>). Where that is not enough — the building under its smallest, or the floors still more than
        /// <see cref="FloorSpread"/> apart — a department's main room (optional) is added on the full floor least full (never the
        /// smaller top one, which may stay smaller still: its terraces bigger), to the
        /// department there that has been given the fewest so far (one that grows by its own rooms — beds, consulting rooms,
        /// labs, offices — before the theatres and the back of the house), never past the building's biggest; last the whole shrunk to the
        /// biggest once more (should evening a floor stuck at its rooms' smallest have pushed it over).
        /// </summary>
        static void Fit(HouseBrief brief, HospitalSizeSpec spec, HospitalBriefSettings s, RoomMaker rooms)
        {
            float k = 1f / (1f - Mathf.Clamp(s.CirculationShare, 0.15f, 0.5f));
            float Building() => brief.RoomArea * k;
            bool DropOptional(int floor) // (−1: of all floors)
            {
                BriefDepartment from = null;
                BriefRoom drop = null;
                foreach (var d in brief.Departments)
                    foreach (var r in d.Rooms)
                        if ((floor < 0 || d.Floor == floor) && r.Optional && r.Claim == BriefClaim.None && (drop == null || r.Area > drop.Area)) { drop = r; from = d; }
                if (drop == null) return false;
                from.Rooms.Remove(drop);
                return true;
            }
            // (a smaller top floor's ward gives up bedrooms where its floor has nothing optional left, down to a half of a ward's)
            bool DropBedroom(int floor)
            {
                foreach (var d in brief.Departments)
                {
                    if (d.Floor != floor || d.Unit != HospitalUnit.Ward) continue;
                    var beds = d.Rooms.FindAll(r => r.Type == RoomType.Ward && r.Claim == BriefClaim.None && !r.Dead);
                    if (beds.Count > Mathf.Max(1, spec.WardRooms / 2)) return d.Rooms.Remove(beds[beds.Count - 1]);
                }
                return false;
            }
            while (Building() > spec.Area.y && DropOptional(-1)) { }
            Scale(brief, -1, spec.Area.y / k, shrink: true);
            Scale(brief, -1, spec.Area.x / k, shrink: false);
            var given = new Dictionary<BriefDepartment, int>();
            for (int guard = 0; guard < 400; guard++)
            {
                EvenFloors(brief, s, spec.Area.y / k);
                int light = 0;
                float lightFill = float.MaxValue, heavyFill = 0f;
                for (int f = 0; f < FullFloors(brief); f++)
                {
                    float fill = FloorFill(brief, f, s);
                    if (fill < lightFill) { lightFill = fill; light = f; }
                    heavyFill = Mathf.Max(heavyFill, fill);
                }
                int top = brief.Floors - 1;
                if (FullFloors(brief) <= top && FloorFill(brief, top, s) > lightFill * FloorSpread && (DropOptional(top) || DropBedroom(top))) continue;
                bool small = Building() < spec.Area.x;
                bool uneven = heavyFill > lightFill * FloorSpread;
                if (!small && !uneven) break;
                BriefDepartment to = null;
                foreach (var d in brief.Departments)
                {
                    if (d.Floor != light) continue;
                    int n = given.TryGetValue(d, out int g) ? g : 0, best = to != null && given.TryGetValue(to, out int bg) ? bg : 0;
                    bool grows = Grows(d.Unit), toGrows = to != null && Grows(to.Unit);
                    if (to == null || grows && !toGrows || grows == toGrows && (n < best || n == best && d.Area < to.Area)) to = d;
                }
                if (to == null) break;
                var room = rooms.Make(MainRoom(to.Unit), RoomNeeds.Optional);
                if (Building() + room.Area * k > spec.Area.y) break;
                to.Rooms.Add(room);
                given[to] = (given.TryGetValue(to, out int had) ? had : 0) + 1;
            }
            Scale(brief, -1, spec.Area.y / k, shrink: true);
        }

        /// <summary>The floors' fullness may differ by this factor before the light ones get more rooms.</summary>
        const float FloorSpread = 1.08f;

        /// <summary>
        /// Each floor's rooms grown or shrunk (between their smallest and biggest) so the full floors are all as full — the
        /// house's rooms, the lobby with them, never more than <paramref name="most"/> m² of rooms — and the smaller top floor
        /// (three floors and more) is its share of one as far as its own rooms reach, smaller if they cannot: the total kept
        /// as near as the ranges allow (a floor stuck at its rooms' biggest or smallest moves the total; the caller checks it).
        /// </summary>
        static void EvenFloors(HouseBrief brief, HospitalBriefSettings s, float most)
        {
            int full = FullFloors(brief);
            float load = 0f, lobby = 0f;
            for (int f = 0; f < brief.Floors; f++)
            {
                load += brief.RoomAreaOn(f) + Lobby(brief, f);
                lobby += Lobby(brief, f);
            }
            load = Mathf.Min(load, most + lobby);
            float fill = load / full;
            if (full < brief.Floors)
            {
                int top = brief.Floors - 1;
                float share = Mathf.Clamp(s.TopFloorShare, 0.3f, 1f);
                float least = 0f, mostTop = 0f;
                foreach (var d in brief.Departments)
                    if (d.Floor == top)
                        foreach (var r in d.Rooms) { least += r.MinArea; mostTop += r.MaxArea; }
                float topLoad = Mathf.Clamp(share * load / (full + share), least, mostTop);
                Scale(brief, top, topLoad, shrink: brief.RoomAreaOn(top) > topLoad);
                fill = (load - topLoad) / full;
            }
            for (int f = 0; f < full; f++)
            {
                float want = fill - Lobby(brief, f);
                Scale(brief, f, want, shrink: brief.RoomAreaOn(f) > want);
            }
        }

        /// <summary>The floors of full size: all but a smaller top one (three floors and more).</summary>
        static int FullFloors(HouseBrief brief) => brief.Floors > 2 ? brief.Floors - 1 : brief.Floors;

        /// <summary>A floor's size over a full one's: the top floor (3 floors and more) <see cref="HospitalBriefSettings.TopFloorShare"/>.</summary>
        static float FloorSize(HouseBrief brief, int floor, HospitalBriefSettings s) =>
            floor == brief.Floors - 1 && brief.Floors > 2 ? Mathf.Clamp(s.TopFloorShare, 0.3f, 1f) : 1f;

        /// <summary>The lobby's floor area on the ground floor (a room the plan adds, not the brief), m².</summary>
        static float Lobby(HouseBrief brief, int floor) => floor == 0 ? brief.Profile.LobbyFront * brief.Profile.LobbyDepth : 0f;

        /// <summary>A floor's rooms (the ground floor's with the lobby) over its size: a full floor's, the top one smaller.</summary>
        internal static float FloorFill(HouseBrief brief, int floor, HospitalBriefSettings s) =>
            (brief.RoomAreaOn(floor) + Lobby(brief, floor)) / FloorSize(brief, floor, s);

        /// <summary>
        /// Every room's area (of one floor, or of all with <paramref name="floor"/> −1) moved the same share of the way to its
        /// smallest (shrink) or biggest, to bring those rooms' total to <paramref name="target"/> (as near as their ranges allow).
        /// </summary>
        static void Scale(HouseBrief brief, int floor, float target, bool shrink)
        {
            float now = 0f, room = 0f;
            foreach (var d in brief.Departments)
                if (floor < 0 || d.Floor == floor)
                    foreach (var r in d.Rooms)
                    {
                        now += r.Area;
                        room += shrink ? r.Area - r.MinArea : r.MaxArea - r.Area;
                    }
            if ((shrink ? now <= target : now >= target) || room <= 0f) return;
            float t = Mathf.Clamp01(Mathf.Abs(now - target) / room);
            foreach (var d in brief.Departments)
                if (floor < 0 || d.Floor == floor)
                    foreach (var r in d.Rooms)
                        r.Area = shrink ? Mathf.Lerp(r.Area, r.MinArea, t) : Mathf.Lerp(r.Area, r.MaxArea, t);
        }

        /// <summary>Rooms at the game's size: the real one times the scale, never under the type's smallest or what its furniture needs.</summary>
        sealed class RoomMaker
        {
            readonly HospitalBriefSettings m_S;
            readonly RoomRule[] m_Rules;

            /// <summary>The least a landmark's furniture needs (its counter and tables, its rows of seats), m².</summary>
            const float LandmarkFurnishMin = 28f;

            public RoomMaker(HospitalBriefSettings s, RoomRule[] rules)
            {
                m_S = s;
                m_Rules = rules;
            }

            public BriefRoom Make(RoomType type, RoomNeeds extra = RoomNeeds.None)
            {
                var real = m_S.RoomOf(type);
                return Sized(type, real.Real, Mathf.Max(real.FurnishMin, RoomRules.MinArea(type, m_Rules)), real.Depth, real.Needs | extra);
            }

            public BriefRoom Landmark(Landmark mark) => Sized(RoomType.Lounge, mark == Stealth.Level.Landmark.Court ? m_S.CourtArea : m_S.LandmarkArea,
                Mathf.Max(LandmarkFurnishMin, RoomRules.MinArea(RoomType.Lounge, m_Rules)), DepthClass.Deep, RoomNeeds.Public);

            /// <summary>The main job's room: an office (what it stays in a house too early for a job), shut in like a vault.</summary>
            public BriefRoom MainJob() => Sized(RoomType.Office, m_S.MainJobArea, RoomRules.MinArea(RoomType.Office, m_Rules), DepthClass.Standard, RoomNeeds.NoWindow);

            /// <summary>The locked storage room, bigger than a department's store.</summary>
            public BriefRoom Storage()
            {
                var real = m_S.RoomOf(RoomType.Storage);
                return Sized(RoomType.Storage, m_S.StorageArea, RoomRules.MinArea(RoomType.Storage, m_Rules), DepthClass.Standard, real.Needs);
            }

            /// <summary>A charging room: an office till the robots take it (<see cref="ChargingRooms.Convert"/>).</summary>
            public BriefRoom Charging() => Sized(RoomType.Office, m_S.ChargingArea, RoomRules.MinArea(RoomType.Office, m_Rules), DepthClass.Standard, RoomNeeds.NoWindow);

            BriefRoom Sized(RoomType type, Vector3 real, float least, DepthClass depth, RoomNeeds needs)
            {
                float scale = Mathf.Max(0.5f, m_S.RoomScale);
                float min = Mathf.Max(real.x * scale, least), max = Mathf.Max(real.z * scale, min);
                return new BriefRoom
                {
                    Type = type, MinArea = min, MaxArea = max, Area = Mathf.Clamp(real.y * scale, min, max), Depth = depth,
                    Needs = (needs & RoomNeeds.Window) != 0 && (needs & RoomNeeds.NoWindow) != 0 ? needs & ~RoomNeeds.Window : needs,
                };
            }
        }
    }
}
