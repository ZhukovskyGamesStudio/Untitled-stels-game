using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>
    /// The rooms' types in a building of blocks (hospital, office, station), kept reachable, and the doors allowed between clusters.
    /// </summary>
    internal static class BlockRoomTypes
    {
        /// <summary>The share of a room's wall on the facade (its windows), metres.</summary>
        static float Facade(PlanContext c, PlanRegion r) => RoomTyper.OutsideWall(c, r);

        internal static float AreaOf(PlanRegion r) => r.Cells.Count / (float)(M * M);

        /// <summary>How far a patient room may be from its nurse station, metres (FGI/Illinois: ~37 m to the station and its utilities).</summary>
        const float WardReach = 34f;

        /// <summary>A ward floor's patient rooms at the least, however far (<see cref="WardReach"/>).</summary>
        const int MinWards = 4;

        /// <summary>How much an intensive care prefers a plain rectangle (score points: more than its size and place together).</summary>
        const float IcuRectangle = 25f;

        /// <summary>A plain rectangle (its cells fill its bounds).</summary>
        internal static bool Square(PlanRegion r) { var b = RegionGrid.BoundsOf(r.Cells); return b.width * b.height == r.Cells.Count; }

        /// <summary>The narrow side of a room's bounds, plan cells.</summary>
        internal static int Thin(PlanRegion r) { var b = RegionGrid.BoundsOf(r.Cells); return Mathf.Min(b.width, b.height); }

        /// <summary>
        /// What a room of a department scores in its department's part of the floor, loses in another department's, and loses
        /// in a free part where its department has a part already (a department spreads only when its rooms fit nowhere at home).
        /// </summary>
        const float UnitHome = 5f, UnitAway = 15f, UnitSpread = 6f;

        /// <summary>
        /// The hospital: the ground floor its admissions (examination rooms, imaging, a lab, the morgue, the pharmacy, offices, the staff's rooms), the
        /// floors above its wards (patient rooms on the facade, a nurse station on a corridor in the middle; the first of them the intensive care), the top floor
        /// its theatres; toilets by the stairs on every floor. Departments (Docs/HospitalWayfinding.md, B): each part of the floor
        /// along the spine (<see cref="HospitalSpine.SectorAt"/>) is one department — the first room of a department that lands in
        /// a free part takes it, the department's other rooms are drawn to it and kept out of the others' parts, and what is left
        /// of a part becomes its department's kind of room (the clinics examination rooms, the back of the house offices).
        /// </summary>
        internal static void TypeHospital(PlanContext c, int f, List<PlanRegion> regions, System.Random rng, HashSet<PlanRegion> onCorridor, HashSet<PlanRegion> nearCorridor)
        {
            var rooms = Typeable(regions);
            // the light court's garden (HospitalCourt): the ground floor's landmark, the floors above look down into it
            bool court = false;
            if (f == 0)
                foreach (var r in regions)
                    if (r.Piece == RegionPiece.Atrium && r.Cells.Count > 0) { r.Type = RoomType.Lounge; r.Typed = true; r.Landmark = Landmark.Court; court = true; }
            bool top = f == c.Floors - 1 && f > 0;
            var core = HallCentres(c, f);
            // the departments: a part of the floor each (none without a spine)
            var units = new HospitalUnit[c.Spine?.Sectors ?? 0];
            var sectors = new Dictionary<PlanRegion, int>();
            int Sector(PlanRegion r)
            {
                if (sectors.TryGetValue(r, out int s)) return s;
                var count = new int[units.Length];
                foreach (var p in r.Cells) { int k = c.Spine?.SectorAt(p.x / M, p.y / M) ?? -1; if (k >= 0) count[k]++; }
                s = -1;
                for (int k = 0; k < count.Length; k++) if (count[k] > 0 && (s < 0 || count[k] > count[s])) s = k;
                return sectors[r] = s;
            }
            HospitalUnit UnitOf(PlanRegion r) { int s = Sector(r); return s >= 0 ? units[s] : HospitalUnit.None; }
            float Home(PlanRegion r, HospitalUnit u)
            {
                if (u == HospitalUnit.None) return 0f;
                var h = UnitOf(r);
                return h == u ? UnitHome : h != HospitalUnit.None ? -UnitAway : System.Array.IndexOf(units, u) >= 0 ? -UnitSpread : 0f;
            }
            void Claim(PlanRegion r, HospitalUnit u) { int s = Sector(r); if (s >= 0 && u != HospitalUnit.None && units[s] == HospitalUnit.None) units[s] = u; }
            void Take(RoomType t, int n, HospitalUnit unit, System.Func<PlanRegion, float> score)
            {
                for (int k = 0; k < n; k++)
                {
                    PlanRegion best = null;
                    float bs = float.MinValue;
                    foreach (var r in rooms)
                    {
                        if (r.Typed) continue;
                        float s = score(r);
                        if (s <= float.MinValue) continue; // (a room that does not fit: −∞ where two rules said no)
                        s += Home(r, unit);
                        if (s > bs) { bs = s; best = r; }
                    }
                    if (best == null) return;
                    best.Type = t;
                    best.Typed = true;
                    Claim(best, unit);
                }
            }
            float Size(PlanRegion r, float lo, float hi) { float a = AreaOf(r); return a < lo || a > hi ? float.MinValue : 0f; }
            float NearCore(PlanRegion r) => -Near(core, r);
            float Door(PlanRegion r) => onCorridor.Contains(r) ? 0f : float.MinValue; // a one-door room: its door onto a corridor
            float OffCorridor(PlanRegion r) => nearCorridor.Contains(r) ? 0f : -30f; // (any room rather off a corridor than through another)
            bool storage = false;
            if (f == 0 && c.Program != null) foreach (var p in c.Program.Floors[0]) storage |= p.Type == RoomType.Storage && p.Required;
            var profile = c.B.HospitalOf;
            bool clinic = profile.Character == HospitalCharacter.Clinic;
            // the outpatients' part is the one round the lobby (HBN 12: entrance → reception → the clinics off it)
            if (f == 0 && units.Length > 0)
            {
                int at = c.Spine.SectorAt(Mathf.FloorToInt(c.Lobby.center.x / M), Mathf.FloorToInt(c.Lobby.center.y / M));
                if (at >= 0) units[at] = HospitalUnit.Outpatients;
            }
            // (before anything else: it needs its wall on the plot)
            if (f == 0 && profile.Emergency)
            {
                EmergencyRoom(c, rooms, onCorridor);
                foreach (var r in rooms) if (r.Typed && r.Type == RoomType.Infirmary) Claim(r, HospitalUnit.Emergency);
            }
            // the theatres first too: they need the plain big rooms that stand together
            var suite = new List<Vector2>();
            if (top)
                foreach (var r in HospitalRooms.Suite(c, rooms, nearCorridor, profile.Theatres))
                {
                    r.Type = RoomType.Operating;
                    r.Typed = true;
                    suite.Add(Mean(r));
                    Claim(r, HospitalUnit.Theatres);
                }
            // the floor's landmark next: before the departments take every room along the main corridor
            if (units.Length > 0 && !court) PickLandmark(c, f, regions, rooms, core);
            Take(RoomType.Restroom, f == 0 ? 2 : 1, HospitalUnit.None, r => Size(r, 8f, 26f) + NearCore(r) - Facade(c, r));
            if (f == 0) Take(RoomType.Kitchen, 1, HospitalUnit.Services, r => Size(r, 24f, 50f) + NearCore(r) * 0.3f);
            // the outpatients by the entrance (HBN 12: entrance → reception and waiting in the lobby → the clinics off it)
            var lobby = new List<Vector2> { c.Lobby.center };
            float FromLobby(PlanRegion r) => Near(lobby, r);
            if (f == 0)
            {
                if (storage) Take(RoomType.Storage, 1, HospitalUnit.Services, r => Size(r, 12f, 40f) + (Square(r) ? 0f : float.MinValue) - Facade(c, r) * 2f + (r.Piece == RegionPiece.ClusterRoom ? 4f : 0f) + (float)rng.NextDouble());
                // the morgue first (before the X-ray rooms take the big rooms): one door off a corridor, away from the stairs
                // and the public (no windows: LevelGeometry.WindowCuts); a big room, 40–110 m² and the bigger the better up to
                // ~75 (two banks of fridges, a row of tables with a walk round each, counters: MorgueLayoutOf), 5 m across at
                // least; where the floor has no such room, the biggest of 28–64 m² (the fridges and one table)
                // (on the facade too, if it is the big room: it has no windows, and a hospital's spine leaves the deep rooms by the facade)
                bool morgue = false;
                Take(RoomType.Morgue, 1, HospitalUnit.Services, r => Size(r, 40f, 110f) + Door(r) + (Thin(r) < 10 ? float.MinValue : 0f) - Facade(c, r) * 0.5f
                    + (Square(r) ? 6f : 0f) + Mathf.Min(AreaOf(r), 75f) * 0.3f + Mathf.Min(Near(core, r), 20f) * 0.3f + Mathf.Min(FromLobby(r), 30f) * 0.2f); // (no roll: the floor's stream stays as it was)
                foreach (var r in rooms) morgue |= r.Typed && r.Type == RoomType.Morgue;
                if (!morgue)
                    Take(RoomType.Morgue, 1, HospitalUnit.Services, r => Size(r, 28f, 64f) + Door(r) + (Thin(r) < 10 ? float.MinValue : 0f) - Facade(c, r) * 0.5f
                        + Mathf.Min(AreaOf(r), 48f) * 0.25f + Mathf.Min(Near(core, r), 20f) * 0.3f);
                Take(RoomType.Imaging, profile.Imaging, HospitalUnit.Diagnostics, r => Size(r, 22f, 70f) + Door(r) + (Thin(r) < 9 || !Square(r) ? float.MinValue : Thin(r) < 13 ? -50f : 0f) - Facade(c, r) + AreaOf(r) * 0.2f);
                // the pharmacy after the imaging rooms (their scanners want the square rooms), a room of its own size so every
                // piece of its layout fits (ClinicRooms.PharmacyLayoutOf): one door off a corridor, no windows
                // (LevelGeometry.WindowCuts), near the core; 36–90 m² (a smaller one has no room for the stock layout's table and its four steel shelves), the bigger the better up to ~55 (shelves on the walls, a
                // counter, rows of shelving or islands in the middle with walks round them), 4.5 m across at least; where the
                // floor has none, the biggest of 20–50 m² (shelves and one piece)
                bool pharmacy = false;
                Take(RoomType.Pharmacy, 1, HospitalUnit.Outpatients, r => Size(r, 36f, 90f) + Door(r) + (Thin(r) < 9 ? float.MinValue : 0f) - Facade(c, r) * 2f
                    + Mathf.Min(AreaOf(r), 55f) * 0.3f - Mathf.Min(FromLobby(r), 30f) * 0.2f);
                foreach (var r in rooms) pharmacy |= r.Typed && r.Type == RoomType.Pharmacy;
                if (!pharmacy)
                    Take(RoomType.Pharmacy, 1, HospitalUnit.Outpatients, r => Size(r, 20f, 50f) + Door(r) + (Thin(r) < 8 ? float.MinValue : 0f) - Facade(c, r) * 2f
                        + Mathf.Min(AreaOf(r), 40f) * 0.25f - Mathf.Min(FromLobby(r), 30f) * 0.2f);
                // the medical records archive after the pharmacy (ClinicRooms.ArchiveLayoutOf): one door off a corridor, no windows
                // (LevelGeometry.WindowCuts), deep in the building, away from the stairs and the public; 20–70 m², the bigger the
                // better up to ~40 (shelving on the walls, rows of it or a bank of compact shelving with walks before them), 4 m
                // across at least; where the floor has none, the biggest of 14–40 m² (shelving on the walls, the sorting table)
                bool archive = false;
                Take(RoomType.Archive, 1, HospitalUnit.Services, r => Size(r, 20f, 70f) + Door(r) + (Thin(r) < 8 ? float.MinValue : 0f) - Facade(c, r) * 2f
                    + (Thin(r) >= 11 ? 8f : 0f) + (Square(r) ? 4f : 0f) + Mathf.Min(AreaOf(r), 52f) * 0.3f + Mathf.Min(Near(core, r), 20f) * 0.2f);
                foreach (var r in rooms) archive |= r.Typed && r.Type == RoomType.Archive;
                if (!archive)
                    Take(RoomType.Archive, 1, HospitalUnit.Services, r => Size(r, 14f, 40f) + Door(r) + (Thin(r) < 7 ? float.MinValue : 0f) - Facade(c, r) * 2f
                        + Mathf.Min(AreaOf(r), 30f) * 0.25f);
                Take(RoomType.LockerRoom, 1, HospitalUnit.Services, r => Size(r, 14f, 45f) - Facade(c, r));
                // the lab: a big one (its wall pieces round an island with walks on both sides), at least 5 m across if it can
                Take(RoomType.Lab, 1, HospitalUnit.Diagnostics, r => Size(r, 16f, 95f) + Mathf.Min(AreaOf(r), 90f) * 0.4f + (Thin(r) < 10 ? -20f : Thin(r) >= 12 ? 4f : 0f) + (Square(r) ? 4f : 0f) + (float)rng.NextDouble());
                // the examination rooms: a clinic of five or six off the corridors nearest the lobby (its waiting), a cluster's
                // rooms first (a clinic of its own round its hall)
                float least = clinic ? HospitalRooms.ClinicMin : 12f;
                Take(RoomType.Infirmary, profile.Exams, HospitalUnit.Outpatients, r => Size(r, least, least + 24f) + (clinic && Thin(r) < HospitalRooms.ClinicThin ? float.MinValue : 0f) + Door(r) + (r.Piece is RegionPiece.ClusterRoom or RegionPiece.Row ? 3f : 0f) - Mathf.Min(FromLobby(r), 40f) * 0.25f + (float)rng.NextDouble());
                Take(RoomType.CleanUtility, 1, HospitalUnit.Outpatients, r => Size(r, 8f, 36f) + Door(r) - Facade(c, r) * 2f - Mathf.Min(FromLobby(r), 40f) * 0.1f - AreaOf(r) * 0.1f);
                Take(RoomType.DirtyUtility, 1, HospitalUnit.Outpatients, r => Size(r, 8f, 36f) + Door(r) - Facade(c, r) * 2f - Mathf.Min(FromLobby(r), 40f) * 0.1f - AreaOf(r) * 0.1f);
                Take(RoomType.Lounge, 1, HospitalUnit.Services, r => Size(r, 24f, 60f) + OffCorridor(r) - Facade(c, r) * 0.2f + Mathf.Min(FromLobby(r), 40f) * 0.2f); // (the staff room, away from the public)
            }
            else
            {
                // the theatre suite on top (HBN 26, FGI): the theatres side by side, their staff changing (the suite's way in),
                // the sterile store and the dirty utility beside them, and the recovery bay near
                // the intensive care, on the first floor above the admissions (one a hospital): one door off a corridor, a
                // room of its own size so every piece of its layout fits (ClinicRooms.IcuLayoutOf: a single room round one
                // bed under 36 m², a bay of beds or glass cubicles above)
                if (f == 1)
                {
                    bool icu = false;
                    // one in three is a single room (its own stream): a small room round its one bed, so it is full of the
                    // bed's kit — in a 55 m² room the bed and its machines stood lost in an empty floor
                    // (5 m across, ~30 m²: the door's clear space and the patrol spot inside it take ~1.8 m of the room, the
                    // bed with its 0.3 m off the wall 2.5 m — 4–4.5 m rooms of 20–25 m² took no bed at all)
                    if (c.Rng(Salt.IcuRoom).Next(3) == 0)
                        Take(RoomType.IntensiveCare, 1, HospitalUnit.IntensiveCare, r => Size(r, 25f, 35.5f) + Door(r) + (Thin(r) < 10 ? float.MinValue : 0f) + (Square(r) ? IcuRectangle : 0f)
                            - Mathf.Abs(AreaOf(r) - 30f) * 0.5f - Mathf.Min(Near(core, r), 20f) * 0.1f);
                    foreach (var r in rooms) icu |= r.Typed && r.Type == RoomType.IntensiveCare;
                    // (a plain rectangle above all: its beds go a bay at a time along long straight walls — an L round the
                    // courtyard's corner held one)
                    if (!icu) Take(RoomType.IntensiveCare, 1, HospitalUnit.IntensiveCare, r => Size(r, 36f, 80f) + Door(r) + (Thin(r) < 9 ? float.MinValue : 0f) + (Square(r) ? IcuRectangle : 0f)
                        + Mathf.Min(AreaOf(r), 55f) * 0.3f - Mathf.Min(Near(core, r), 20f) * 0.1f);
                    foreach (var r in rooms) icu |= r.Typed && r.Type == RoomType.IntensiveCare;
                    if (!icu)
                        Take(RoomType.IntensiveCare, 1, HospitalUnit.IntensiveCare, r => Size(r, 16f, 40f) + Door(r) + (Thin(r) < 7 ? float.MinValue : 0f) + (Square(r) ? IcuRectangle : 0f)
                            + Mathf.Min(AreaOf(r), 30f) * 0.25f);
                }
                // the ward unit (HBN 04-01, FGI): the nurse station where most patient rooms are near it, the patient rooms on the
                // facade nearest it (no bed more than ~37 m from the station), its clean and dirty utilities and the pantry beside it
                bool Patient(PlanRegion r) => !r.Typed && AreaOf(r) >= 12f && AreaOf(r) <= 75f /* (a four-bed bay: 64–72 m²) */ && Facade(c, r) >= 2f && r.Piece != RegionPiece.Open && onCorridor.Contains(r);
                var beds = new List<Vector2>();
                foreach (var r in rooms) if (Patient(r)) beds.Add(Mean(r));
                var mid = Middle(rooms);
                int Around(PlanRegion r) { int n = 0; var m = Mean(r); foreach (var b in beds) if ((b - m).magnitude / M <= WardReach) n++; return n; }
                Take(RoomType.NurseStation, 1, HospitalUnit.Ward, r => Size(r, 10f, 34f) + Door(r) + (Thin(r) >= 10 ? 0f : -60f) /* (5 m: the counter and the chairs behind it) */ + (r.Cluster >= 0 ? -20f : 0f) + (r.Piece is RegionPiece.Row or RegionPiece.Single ? 0f : -20f)
                    + Mathf.Min(Around(r), 16) - (Mean(r) - mid).magnitude * 0.02f);
                var station = new List<Vector2>();
                foreach (var r in rooms) if (r.Typed && r.Type == RoomType.NurseStation) station.Add(Mean(r));
                // (no room of a station's size with a door: the nearest of any size off a corridor, so no ward floor is without one)
                if (station.Count == 0)
                {
                    Take(RoomType.NurseStation, 1, HospitalUnit.Ward, r => Size(r, 8f, 48f) + (nearCorridor.Contains(r) ? 0f : float.MinValue) + (Thin(r) >= 10 ? 0f : -30f)
                        + Mathf.Min(Around(r), 16) - (Mean(r) - mid).magnitude * 0.02f);
                    foreach (var r in rooms) if (r.Typed && r.Type == RoomType.NurseStation) station.Add(Mean(r));
                }
                float FromStation(PlanRegion r) => station.Count > 0 ? Near(station, r) : (Mean(r) - mid).magnitude / M;
                // (another department's part: as if it were out of reach, taken only to make up the least)
                float Reach(PlanRegion r) => FromStation(r) + (Home(r, HospitalUnit.Ward) < 0f ? 100f : 0f);
                var patients = new List<PlanRegion>();
                foreach (var r in rooms) if (Patient(r)) patients.Add(r);
                patients.Sort((a, b) => Reach(a).CompareTo(Reach(b)));
                for (int k = 0; k < patients.Count; k++)
                {
                    if (k >= MinWards && Reach(patients[k]) > WardReach) break;
                    patients[k].Type = RoomType.Ward;
                    patients[k].Typed = true;
                    Claim(patients[k], HospitalUnit.Ward);
                }
                // the suite's changing (its way in), sterile store and dirty utility beside the theatres, after the ward unit has its
                // station (the suite's small rooms took every room of a station's size on a small top floor)
                if (suite.Count > 0)
                {
                    float NearSuite(PlanRegion r) => Mathf.Min(Near(suite, r), 40f);
                    Take(RoomType.LockerRoom, 1, HospitalUnit.Theatres, r => Size(r, 10f, 32f) + Door(r) - NearSuite(r) - Facade(c, r) * 0.5f);
                    Take(RoomType.CleanUtility, 1, HospitalUnit.Theatres, r => Size(r, 8f, 36f) + Door(r) - NearSuite(r) - Facade(c, r) * 0.5f - AreaOf(r) * 0.2f);
                    Take(RoomType.DirtyUtility, 1, HospitalUnit.Theatres, r => Size(r, 8f, 36f) + Door(r) - NearSuite(r) - Facade(c, r) * 0.5f - AreaOf(r) * 0.2f);
                }
                if (top) Take(RoomType.Imaging, 1, HospitalUnit.Theatres, r => Size(r, 22f, 70f) + Door(r) + (Thin(r) < 9 || !Square(r) ? float.MinValue : Thin(r) < 13 ? -50f : 0f) - Facade(c, r)
                    - (suite.Count > 0 ? Mathf.Min(Near(suite, r), 40f) * 0.2f : 0f)); // (the theatres' imaging, by them)
                Take(RoomType.CleanUtility, 1, HospitalUnit.Ward, r => Size(r, 8f, 36f) + Door(r) - Mathf.Min(FromStation(r), 40f) - Facade(c, r) * 0.5f - AreaOf(r) * 0.2f);
                Take(RoomType.DirtyUtility, 1, HospitalUnit.Ward, r => Size(r, 8f, 36f) + Door(r) - Mathf.Min(FromStation(r), 40f) - Facade(c, r) * 0.5f - AreaOf(r) * 0.2f);
                Take(RoomType.Kitchen, 1, HospitalUnit.Ward, r => Size(r, 24f, 40f) + OffCorridor(r) - Mathf.Min(FromStation(r), 40f) * 0.5f); // (no smaller: a kitchen's rule, RoomRules)
                // a teaching hospital's other labs, one a floor
                if (f < profile.Labs) Take(RoomType.Lab, 1, HospitalUnit.Labs, r => Size(r, 40f, 95f) + OffCorridor(r) + Mathf.Min(AreaOf(r), 90f) * 0.4f + (Thin(r) < 10 ? -20f : 0f) + (Square(r) ? 4f : 0f) - Facade(c, r) * 0.2f);
                // the day room on the facade, the treatment rooms by the station
                Take(RoomType.Lounge, profile.DayRooms, HospitalUnit.Ward, r => Size(r, 20f, 60f) + OffCorridor(r) + Facade(c, r) * 0.3f - Mathf.Min(FromStation(r), 40f) * 0.3f);
                Take(RoomType.Infirmary, 2, HospitalUnit.Ward, r => Size(r, 12f, clinic ? 48f : 32f) + (clinic && Thin(r) < HospitalRooms.ClinicThin ? float.MinValue : 0f) + OffCorridor(r) - Facade(c, r) - Mathf.Min(FromStation(r), 40f) * 0.3f);
            }
            // a part no department took: offices (the administration)
            for (int k = 0; k < units.Length; k++) if (units[k] == HospitalUnit.None) units[k] = HospitalUnit.Admin;
            // the rest: the doctors' rooms (an Office here is a consulting room, the records office or the on-call room:
            // Furnisher.Practice) and treatment rooms, by the part's department — the clinics' rooms examination rooms, the
            // back of the house's, the diagnostics' and the administration's offices, a ward's and the theatres' a mix; of the
            // big ones one lab a floor, then a staff lounge or a treatment hall (no meeting rooms, no second and third lab: a
            // floor of them read as an office with a workshop)
            int labs = 0;
            foreach (var r in rooms) if (r.Typed && r.Type == RoomType.Lab) labs++;
            foreach (var r in rooms)
            {
                if (r.Typed) continue;
                float area = AreaOf(r);
                var unit = UnitOf(r);
                bool exam = clinic ? area >= HospitalRooms.ClinicMin && Thin(r) >= HospitalRooms.ClinicThin : area >= 14f;
                if (area <= 40f) r.Type = unit switch
                {
                    HospitalUnit.Outpatients or HospitalUnit.Emergency => exam ? RoomType.Infirmary : RoomType.Office,
                    HospitalUnit.Ward or HospitalUnit.Theatres or HospitalUnit.None => exam && rng.Next(4) == 0 ? RoomType.Infirmary : RoomType.Office,
                    _ => RoomType.Office,
                };
                else if (labs == 0 && area >= 50f && Thin(r) >= 12 && Square(r)) /* (rows of benches: a plain room 6 m across) */ { r.Type = RoomType.Lab; labs++; }
                else if (clinic && Thin(r) < HospitalRooms.ClinicThin) r.Type = RoomType.Office; // (no chair bay fits across it)
                else r.Type = RoomType.Infirmary; // (a treatment hall: the floor's one lounge is taken above)
                r.Typed = true;
            }
            foreach (var r in rooms) r.Unit = UnitOf(r);
        }

        /// <summary>A landmark's size, m², its least depth (plan cells), its least wall on the main corridor (plan cells: 4 m).</summary>
        const float LandmarkMin = 28f, LandmarkMax = 90f;
        const int LandmarkThin = 8, LandmarkFront = 8;

        /// <summary>
        /// A hospital floor's landmark (Docs/HospitalWayfinding.md, D): of the rooms left, the one with the longest wall on the
        /// main corridor (the spine's 3 m way) — at least 4 m of it, a room 28–90 m², 4 m deep and more — nearest the floor's
        /// stairs; a lounge by type, a café or a waiting hall by turns up the floors (which first, by the house), open to the
        /// corridor along that wall (<see cref="FloorDoorways"/>).
        /// </summary>
        static void PickLandmark(PlanContext c, int f, List<PlanRegion> regions, List<PlanRegion> rooms, List<Vector2> core)
        {
            int nx = c.Plan.NX, nz = c.Plan.NZ;
            // the main corridor's cells (the 3 m way the network carved); a spine with no trunk: any corridor
            var bp = c.Blocks?.On(f);
            var main = bp?.Main;
            bool any = false;
            if (main != null) foreach (bool m in main) any |= m;
            if (!any) main = bp?.Corridor;
            if (main == null || main.GetLength(0) < nx || main.GetLength(1) < nz) return;
            PlanRegion best = null;
            float bs = float.MinValue;
            foreach (var r in rooms)
            {
                if (r.Typed || r.Cluster >= 0) continue;
                float area = AreaOf(r);
                if (area < LandmarkMin || area > LandmarkMax || Thin(r) < LandmarkThin) continue;
                int front = 0;
                foreach (var p in r.Cells)
                    foreach (var d in Steps)
                    {
                        int x = p.x + d.x, z = p.y + d.y;
                        if (x >= 0 && z >= 0 && x < nx && z < nz && main[x, z]) { front++; break; }
                    }
                if (front < LandmarkFront) continue;
                float s = Mathf.Min(front, 24) * 0.5f - Mathf.Min(Near(core, r), 40f) * 0.3f + (Square(r) ? 2f : 0f);
                if (s > bs) { bs = s; best = r; }
            }
            if (best == null) return;
            best.Type = RoomType.Lounge;
            best.Typed = true;
            bool cafeFirst = c.Rng(Salt.Landmarks).Next(2) == 0;
            best.Landmark = (f % 2 == 0) == cafeFirst ? Landmark.Cafe : Landmark.WaitingHall;
        }

        static readonly Vector2Int[] Steps = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        /// <summary>The emergency treatment room, m²: room for a few bays; its outer wall at the least, metres; as far from the lobby as makes it an entrance of its own.</summary>
        const float EmergencyMin = 22f, EmergencyMax = 70f, EmergencyWall = 4f, EmergencyApart = 14f;

        /// <summary>
        /// A hospital's emergency department (HBN 15-01: ambulances by a door of their own, away from the main entrance, straight
        /// into treatment, imaging near): a treatment room on a corridor whose outer wall has nothing of the building before it
        /// up to the plot's edge — a forecourt an ambulance stands in best, then the street's and the alley's side.
        /// </summary>
        static void EmergencyRoom(PlanContext c, List<PlanRegion> rooms, HashSet<PlanRegion> onCorridor)
        {
            PlanRegion best = null;
            float bs = float.MinValue;
            var lobby = new List<Vector2> { c.Lobby.center };
            foreach (var r in rooms)
            {
                float a = AreaOf(r);
                if (r.Typed || a < EmergencyMin || a > EmergencyMax || !onCorridor.Contains(r) || Thin(r) < 8) continue;
                var b = RegionGrid.BoundsOf(r.Cells);
                foreach (var way in FloorZoner.Dirs4)
                {
                    // the metre lines along this side whose first room from the plot's edge is this one
                    int run = 0, longest = 0, back = 0;
                    int from = (way.x != 0 ? b.yMin : b.xMin) / M, to = (way.x != 0 ? b.yMax : b.xMax) / M;
                    for (int u = from; u < to; u++)
                    {
                        int set = LobbyPlanner.SetBack(c, way, u);
                        int edge = (way.x > 0 ? c.Plan.NX - b.xMax : way.x < 0 ? b.xMin : way.y > 0 ? c.Plan.NZ - b.yMax : b.yMin) / M;
                        run = set == edge ? run + 1 : 0;
                        if (run > longest) { longest = run; back = set; }
                    }
                    if (longest < EmergencyWall) continue;
                    float away = Near(lobby, r);
                    if (away < EmergencyApart) continue;
                    bool side = way != c.Entrance && way != -c.Entrance; // (a driveway between two houses: the last choice)
                    float s = Mathf.Min(longest, 8) * 0.5f + Mathf.Min(back, 8) * 0.8f + Mathf.Min(a, 45f) * 0.1f - (side ? 5f : 0f) - (way == c.Entrance && away < 24f ? 3f : 0f) - HospitalRooms.FromBedLift(c, r) * 0.15f;
                    if (s <= bs) continue;
                    bs = s;
                    best = r;
                    c.EmergencyOut = way;
                    c.EmergencyCell = r.Cells[r.Cells.Count / 2];
                }
            }
            if (best == null) return;
            best.Type = RoomType.Infirmary;
            best.Typed = true;
        }

        /// <summary>
        /// An office's rooms follow its room program (<see cref="RoomProgram"/>: what the kind of house has on this floor
        /// and how big): every room of the program, the ones the house must have first, then the biggest, takes the room
        /// that fits its type's rule and is nearest its size — the open space an open plan, the toilets by the stairs and off
        /// the facade, a control room, a kitchen or a meeting room a plain rectangle (their consoles, run and table want a
        /// wall), no anteroom anything but an office or a lounge. What the program did not ask for gets its type from the
        /// kind's weights (<see cref="RoomTyper.AssignTypes"/>), as in an office of wings.
        /// </summary>
        internal static void TypeOffice(PlanContext c, int f, List<PlanRegion> regions, System.Random rng)
        {
            var rooms = Typeable(regions);
            foreach (var r in rooms) if (r.Piece == RegionPiece.Atrium) { r.Type = RoomType.Lounge; r.Typed = true; } // the court
            var core = HallCentres(c, f);
            var wanted = new List<ProgramRoom>();
            if (c.Program != null && f < c.Program.Floors.Length) wanted.AddRange(c.Program.Floors[f]);
            // (a stable order: the must-haves, then by size, then as the program had them)
            var order = new List<int>();
            for (int k = 0; k < wanted.Count; k++) order.Add(k);
            order.Sort((a, b) => wanted[a].Required != wanted[b].Required ? (wanted[a].Required ? -1 : 1)
                : wanted[a].Area != wanted[b].Area ? wanted[b].Area.CompareTo(wanted[a].Area) : a.CompareTo(b));
            bool openSpace = false, lounge = false, office = false;
            foreach (var w in c.B.RoomWeights)
            {
                openSpace |= w.Room == RoomType.OpenSpace && w.Weight > 0;
                lounge |= w.Room == RoomType.Lounge && w.Weight > 0;
                office |= w.Room == RoomType.Office && w.Weight > 0;
            }
            foreach (int k in order)
            {
                var want = wanted[k];
                // the locked storage room is the house's own (StorageRooms): the back rooms its weight stood for are offices
                var type = want.Type == RoomType.Storage && !want.Required ? RoomType.Office : want.Type;
                var rule = RoomRules.For(type, c.B.RoomTypeRules);
                PlanRegion best = null;
                float bs = float.MinValue;
                foreach (var r in rooms)
                {
                    if (r.Typed) continue;
                    var b = RegionGrid.BoundsOf(r.Cells);
                    float area = AreaOf(r), aspect = Mathf.Max(b.width, b.height) / (float)Mathf.Max(1, Mathf.Min(b.width, b.height));
                    bool rect = r.Cells.Count == b.width * b.height;
                    if (!RoomRules.Fits(rule, area, aspect, rule.OutsideWall > 0f ? RoomTyper.OutsideWall(c, r) : 0f, rect)) continue;
                    float s = -10f * Mathf.Abs(area - want.Area) / Mathf.Max(8f, want.Area) + (float)rng.NextDouble();
                    if (type == RoomType.OpenSpace) s += r.Piece == RegionPiece.Open ? 8f : 0f;
                    else if (r.Piece == RegionPiece.Open) s -= 6f;
                    if (r.Piece == RegionPiece.Anteroom && type is not (RoomType.Office or RoomType.Lounge)) s -= 12f;
                    if (type is RoomType.Restroom or RoomType.LockerRoom or RoomType.Storage or RoomType.Server or RoomType.CopyRoom) s -= Facade(c, r) * 0.5f;
                    if (type == RoomType.Restroom) s -= Near(core, r) * 0.5f + (r.Cluster >= 0 ? 10f : 0f);
                    if (type is RoomType.ControlRoom or RoomType.Kitchen or RoomType.Meeting) s += rect && Thin(r) >= 8 ? 4f : -4f;
                    // private rooms lie away from the lobby and the stairs, public ones by them (RoomRule.Privacy: +1 deep, −1 near)
                    s += rule.Privacy * Mathf.Min(Near(core, r), 30f) * 0.25f;
                    if (s > bs) { bs = s; best = r; }
                }
                if (best == null) continue;
                best.Type = type;
                best.Typed = true;
                best.Required = want.Required;
            }
            foreach (var r in rooms)
            {
                if (r.Typed) continue;
                // an open plan nobody asked for is open space all the same; an anteroom is the way into its suite
                if (r.Piece == RegionPiece.Open && openSpace && AreaOf(r) >= 28f) { r.Type = RoomType.OpenSpace; r.Typed = true; }
                else if (r.Piece == RegionPiece.Anteroom && lounge && AreaOf(r) >= 30f) { r.Type = RoomType.Lounge; r.Typed = true; }
                else if (r.Piece == RegionPiece.Anteroom && office) { r.Type = RoomType.Office; r.Typed = true; }
            }
        }

        /// <summary>The station: labs, control and servers below, the staff's quarters above, the computing floor on top.</summary>
        internal static void TypeStation(PlanContext c, int f, List<PlanRegion> regions, System.Random rng)
        {
            var rooms = Typeable(regions);
            bool top = f == c.Floors - 1 && f > 0;
            var core = HallCentres(c, f);
            void Take(RoomType t, int n, System.Func<PlanRegion, float> score)
            {
                for (int k = 0; k < n; k++)
                {
                    PlanRegion best = null;
                    float bs = float.MinValue;
                    foreach (var r in rooms) { if (r.Typed) continue; float s = score(r); if (s > bs) { bs = s; best = r; } }
                    if (best == null || bs == float.MinValue) return;
                    best.Type = t;
                    best.Typed = true;
                }
            }
            float Size(PlanRegion r, float lo, float hi) { float a = AreaOf(r); return a < lo || a > hi ? float.MinValue : 0f; }
            bool storage = false;
            if (f == 0 && c.Program != null) foreach (var p in c.Program.Floors[0]) storage |= p.Type == RoomType.Storage && p.Required;
            Take(RoomType.Restroom, 1, r => Size(r, 8f, 26f) - Near(core, r) - Facade(c, r));
            if (f == 0)
            {
                if (storage) Take(RoomType.Storage, 1, r => Size(r, 12f, 40f) + (Square(r) ? 0f : float.MinValue) - Facade(c, r) * 2f + (float)rng.NextDouble());
                Take(RoomType.ControlRoom, 1, r => Size(r, 24f, 60f) + (r.Piece == RegionPiece.ClusterHall ? -99f : 0f) + (float)rng.NextDouble());
                Take(RoomType.Server, 2 + rng.Next(2), r => Size(r, 16f, 90f) - Facade(c, r));
                Take(RoomType.Kitchen, 1, r => Size(r, 24f, 64f));
                Take(RoomType.LockerRoom, 1, r => Size(r, 14f, 45f) - Facade(c, r));
                Take(RoomType.Infirmary, 1, r => Size(r, 14f, 35f));
                foreach (var r in rooms) if (!r.Typed && AreaOf(r) >= 20f) { r.Type = RoomType.Lab; r.Typed = true; }
            }
            else if (top)
            {
                Take(RoomType.ControlRoom, 1, r => Size(r, 24f, 60f));
                foreach (var r in rooms) if (!r.Typed && AreaOf(r) >= 14f && Facade(c, r) < 3f) { r.Type = RoomType.Server; r.Typed = true; }
            }
            else
            {
                Take(RoomType.Kitchen, 1, r => Size(r, 24f, 64f));
                Take(RoomType.Lounge, 1, r => r.Piece == RegionPiece.Open ? 10f : Size(r, 30f, 200f));
                Take(RoomType.Library, 1, r => Size(r, 22f, 80f) + (float)rng.NextDouble());
                // the quarters: the clusters' rooms and the rows on the facade
                foreach (var r in rooms)
                    if (!r.Typed && AreaOf(r) >= 9f && AreaOf(r) <= 36f && (r.Cluster >= 0 || Facade(c, r) >= 2.5f)) { r.Type = RoomType.Bedroom; r.Typed = true; }
                foreach (var r in rooms) if (!r.Typed && AreaOf(r) >= 24f) { r.Type = RoomType.Lab; r.Typed = true; }
            }
            foreach (var r in rooms) { if (r.Typed) continue; r.Type = RoomType.Office; r.Typed = true; }
        }

        /// <summary>
        /// A one-door room (a patient room, a theatre, imaging, the nurse station) opens only onto a corridor: a room behind it
        /// that has no other way to a corridor would be shut in — that one-door room becomes an office (pure, on the floor's regions).
        /// </summary>
        internal static void KeepReachable(List<PlanRegion> regions, Dictionary<(int, int), int> borders)
        {
            var near = new Dictionary<int, List<int>>();
            foreach (var kv in borders)
            {
                if (kv.Value < 3 * M) continue; // (a door's wall)
                var (a, b) = kv.Key;
                if (!near.TryGetValue(a, out var la)) near[a] = la = new List<int>();
                if (!near.TryGetValue(b, out var lb)) near[b] = lb = new List<int>();
                la.Add(b);
                lb.Add(a);
            }
            bool Way(PlanRegion r) => r.Type == RoomType.Corridor || r.Fixed && !r.Court; // (a light court's garden is no way)
            for (int round = 0; round < 40; round++)
            {
                var reached = new HashSet<int>();
                var q = new Queue<int>();
                for (int i = 0; i < regions.Count; i++) if (regions[i].Cells.Count > 0 && Way(regions[i])) { reached.Add(i); q.Enqueue(i); }
                while (q.Count > 0)
                {
                    int i = q.Dequeue();
                    if (!near.TryGetValue(i, out var l)) continue;
                    foreach (int j in l)
                    {
                        if (reached.Contains(j) || regions[j].Cells.Count == 0) continue;
                        // a one-door room is reached from a corridor only, and leads nowhere
                        if (RoomTraits.OneDoor(regions[j].Type) && !Way(regions[i])) continue;
                        reached.Add(j);
                        if (!RoomTraits.OneDoor(regions[j].Type)) q.Enqueue(j);
                    }
                }
                int fix = -1;
                for (int i = 0; i < regions.Count && fix < 0; i++)
                {
                    if (regions[i].Cells.Count == 0 || reached.Contains(i) || !near.TryGetValue(i, out var l)) continue;
                    foreach (int j in l) if (RoomTraits.OneDoor(regions[j].Type) && reached.Contains(j) && regions[j].Type != RoomType.Storage) { fix = j; break; }
                }
                if (fix < 0) return;
                regions[fix].Type = RoomType.Office;
            }
        }

        static List<PlanRegion> Typeable(List<PlanRegion> regions)
        {
            var l = new List<PlanRegion>();
            foreach (var r in regions) if (r.Cells.Count > 0 && !r.Fixed && r.Type != RoomType.Corridor) { r.Typed = false; l.Add(r); }
            return l;
        }

        static List<Vector2> HallCentres(PlanContext c, int f)
        {
            var l = new List<Vector2>();
            foreach (var h in c.Halls) if (h.floor == f || h.floor + 1 == f) l.Add(h.hall.center);
            if (f == 0) l.Add(c.Lobby.center);
            return l;
        }

        /// <summary>Metres from a room's middle to the nearest of these points (plan cells).</summary>
        static float Near(List<Vector2> points, PlanRegion r)
        {
            var m = Mean(r);
            float best = 99f;
            foreach (var p in points) best = Mathf.Min(best, (p - m).magnitude / M);
            return best;
        }

        static Vector2 Mean(PlanRegion r)
        {
            var s = Vector2.zero;
            foreach (var p in r.Cells) s += p;
            return s / Mathf.Max(1, r.Cells.Count);
        }

        static Vector2 Middle(List<PlanRegion> rooms)
        {
            var s = Vector2.zero;
            int n = 0;
            foreach (var r in rooms) { s += Mean(r) * r.Cells.Count; n += r.Cells.Count; }
            return s / Mathf.Max(1, n);
        }

        internal static bool SameCluster(HousePlan plan, (int, int) key) =>
            plan.Rooms[key.Item1].Cluster >= 0 && plan.Rooms[key.Item1].Cluster == plan.Rooms[key.Item2].Cluster && (plan.Rooms[key.Item1].ClusterDoor || plan.Rooms[key.Item2].ClusterDoor);

        /// <summary>A cluster's rooms open only into their own hall or anteroom; its hall onto the corridors (pure).</summary>
        internal static bool ClusterAllows(HousePlan plan, (int, int) key)
        {
            var a = plan.Rooms[key.Item1];
            var b = plan.Rooms[key.Item2];
            if (a.Cluster < 0 && b.Cluster < 0) return true;
            if (a.Cluster == b.Cluster) return true;
            // one of them is in a cluster, the other not (or in another): only its hall, onto circulation
            bool Hall(PlanRoom r) => r.ClusterDoor;
            bool Circ(PlanRoom r) => r.Cluster < 0 && RoomTraits.Circulation(r.Type);
            return a.Cluster >= 0 ? Hall(a) && Circ(b) : Hall(b) && Circ(a);
        }
    }
}
