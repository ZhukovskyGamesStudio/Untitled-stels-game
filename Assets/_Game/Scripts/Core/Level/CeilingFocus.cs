using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What a partly lit room's light is for (pure): the pieces people work at, lie on or are served at draw the light, and
    /// the panels of the room's grid that hang nearest them are the ones that burn. A lit bench in a dark laboratory says
    /// what the room is; a lit middle of its floor says nothing (the user, 2026-12-24: "lamps giving accents on what's in
    /// the room"). The fixtures are the ceiling's own, where the grid hung them: nothing is added or aimed.
    /// </summary>
    public static class CeilingFocus
    {
        /// <summary>A place the light belongs over: the middle of a piece on the plan (x, z) and how strongly it draws.</summary>
        public readonly struct Subject
        {
            public readonly Vector2 At;
            public readonly float Weight;
            public Subject(Vector2 at, float weight) { At = at; Weight = weight; }
        }

        static readonly CeilingGridSettings Defaults = new();

        /// <summary>
        /// How strongly a piece draws the light (0: not at all). 3 — what a room is for: where someone lies or is served,
        /// the table everyone stands round, the big machine; 2 — a place one works at; 1 — where people sit and wait, and
        /// what is only looked at. Shelves, cupboards, carts and what stands by the walls draw none; neither do the
        /// house's features and what players work at unseen (the security terminal, the safe, the cage, the medical
        /// table, the workbench, the programming console): where those stand is not the light's to give away.
        /// </summary>
        public static float WeightOf(PropKind kind) => kind switch
        {
            PropKind.HospitalBed or PropKind.ExamTable or PropKind.SurgicalTable or PropKind.AutopsyTable or PropKind.AutopsyTableCovered
                or PropKind.IcuBed or PropKind.DentalChair or PropKind.EyeExamUnit or PropKind.EntChair or PropKind.PatientRecliner or PropKind.RecoveryRecliner
                or PropKind.ReceptionDesk or PropKind.NurseStationDesk or PropKind.PharmacyCounter or PropKind.PharmacyCounterBow
                or PropKind.DentalReception or PropKind.OpticalReception or PropKind.BarCounter
                or PropKind.MeetingTable or PropKind.ConferenceTable or PropKind.RoundTable or PropKind.DiningTable or PropKind.KitchenIsland
                or PropKind.LabIsland or PropKind.LabBench or PropKind.ClinicBench or PropKind.DentalLabBench or PropKind.GlazingBench
                or PropKind.RobotTable or PropKind.SortingTable or PropKind.PharmacyTable or PropKind.FittingTable
                or PropKind.PoolTable or PropKind.PingPongTable or PropKind.PokerTable or PropKind.AirHockey or PropKind.Foosball
                or PropKind.XrayMachine or PropKind.CtScanner or PropKind.PanoramicXray or PropKind.CbctScanner
                or PropKind.MixingDesk or PropKind.DrumKit => 3f,
            PropKind.Desk or PropKind.ExecutiveDesk or PropKind.StandingDesk or PropKind.DoctorDesk or PropKind.SupervisorDesk
                or PropKind.ConsoleDesk or PropKind.MedWorkstation or PropKind.AdvancedPc or PropKind.MicroficheDesk or PropKind.StudyCarrel
                or PropKind.ReadingTable or PropKind.WorkTable or PropKind.KitchenCounter or PropKind.Stove
                or PropKind.MorgueCounter or PropKind.IcuWallCounter or PropKind.DentalCounter or PropKind.EyeInstrumentTable
                or PropKind.InstrumentTable or PropKind.BloodAnalyser or PropKind.FumeHood or PropKind.BiosafetyCabinet
                or PropKind.OctTable or PropKind.FundusTable or PropKind.VisualFieldAnalyzer or PropKind.PlasterUnit or PropKind.MillingUnit
                or PropKind.EntUnit or PropKind.BabyScale or PropKind.LensEdger or PropKind.Copier or PropKind.Plotter
                or PropKind.MorgueCooler or PropKind.MorgueCoolerSmall or PropKind.BodyTrolley or PropKind.BodyTrolleySheet
                or PropKind.DoubleBed or PropKind.BunkBed or PropKind.Daybed or PropKind.SleepPod or PropKind.Hammock
                or PropKind.WeightBench or PropKind.PowerCage or PropKind.Treadmill or PropKind.ExerciseBike or PropKind.RowingMachine
                or PropKind.CableMachine or PropKind.BenchIsland => 2f,
            PropKind.Sofa or PropKind.SectionalSofa or PropKind.SofaPod or PropKind.StudioCouch or PropKind.WaitingSeats or PropKind.WardSofa
                or PropKind.CoffeeTable or PropKind.GamingCorner or PropKind.Aquarium or PropKind.KidsCorner
                or PropKind.Gurney or PropKind.BodyTrolleyEmpty or PropKind.PharmacyGondola or PropKind.FrameDisplayTower
                or PropKind.DisplayCase or PropKind.Sculpture => 1f,
            _ => 0f,
        };

        /// <summary>
        /// The places a room's light belongs over (pure): each of its pieces that draws the light, at its footprint's
        /// middle; a piece the room is known by (<see cref="RoomSignatures.SignaturesOf"/>) draws one step more — an
        /// office's desk before its meeting table, an archive's cabinets where nothing else stands.
        /// </summary>
        public static List<Subject> Subjects(LevelLayout l, PlanRoom r)
        {
            var list = new List<Subject>();
            if (l == null || r == null) return list;
            var own = RoomSignatures.SignaturesOf(l, r);
            var b = r.Bounds;
            foreach (var prop in l.Props)
            {
                float weight = WeightOf(prop.Kind);
                if (own != null && System.Array.IndexOf(own, prop.Kind) >= 0) weight += 1f;
                if (weight <= 0f) continue;
                if (prop.Position.x < b.xMin || prop.Position.x > b.xMax || prop.Position.z < b.yMin || prop.Position.z > b.yMax) continue;
                if (LevelLayout.FloorOf(prop.Position.y + 0.1f) != r.Floor || l.Plan.RoomAt(prop.Position + Vector3.up * 0.3f) != r) continue;
                list.Add(new Subject(PropFootprints.FootAt(prop.Kind, prop.Position, prop.RotationY).center, weight));
            }
            return list;
        }

        /// <summary>
        /// Which of a room's panels burn while it is partly lit (pure; indices into <paramref name="spots"/>, the first
        /// the strongest): the panel with the most to light within <see cref="CeilingGridSettings.FocusReach"/> of it,
        /// then — what stands within <see cref="CeilingGridSettings.FocusLit"/> of a chosen panel being lit already — the
        /// next, until <paramref name="most"/> burn or nothing is left in the dark. Fewer than <paramref name="least"/>:
        /// the panels with the most standing by them join (a second one over the same bench), else those nearest the
        /// first. Where no panel hangs within reach of anything (the one over the bench is dead), the panel nearest
        /// the room's strongest piece burns; a room with nothing that draws the light burns the panel nearest its
        /// panels' middle, as a room did before. The same for every peer: equal panels go to the one nearer the middle,
        /// then the lower index.
        /// </summary>
        public static int[] Pick(IReadOnlyList<Vector2> spots, IReadOnlyList<Subject> subjects, int most, int least = 1, CeilingGridSettings s = null)
        {
            if (spots == null || spots.Count == 0 || most <= 0) return System.Array.Empty<int>();
            s ??= Defaults;
            float reach = Mathf.Max(0.1f, s.FocusReach), lit = s.FocusLit;
            var middle = Vector2.zero;
            foreach (var p in spots) middle += p;
            middle /= spots.Count;
            int count = subjects?.Count ?? 0;
            var left = new float[count];
            for (int k = 0; k < count; k++) left[k] = subjects[k].Weight;
            var taken = new bool[spots.Count];
            var picks = new List<int>();
            while (picks.Count < most)
            {
                int best = -1;
                float bestScore = 1e-3f, bestOff = float.MaxValue;
                for (int i = 0; i < spots.Count; i++)
                {
                    if (taken[i]) continue;
                    float score = 0f;
                    for (int k = 0; k < count; k++)
                        if (left[k] > 0f) score += left[k] * Mathf.Max(0f, 1f - (subjects[k].At - spots[i]).magnitude / reach);
                    float off = (spots[i] - middle).sqrMagnitude;
                    if (score > bestScore + 1e-4f || (best >= 0 && Mathf.Abs(score - bestScore) <= 1e-4f && off < bestOff - 1e-4f))
                    { best = i; bestScore = score; bestOff = off; }
                }
                if (best < 0) break;
                taken[best] = true;
                picks.Add(best);
                for (int k = 0; k < count; k++)
                    if ((subjects[k].At - spots[best]).sqrMagnitude <= lit * lit) left[k] = 0f;
            }
            if (picks.Count == 0)
            {
                // nothing within a panel's reach: the panel nearest the strongest piece; nothing draws the light at all:
                // the one nearest the middle (CeilingGrid.Keys' first)
                var to = middle;
                float heaviest = 0f;
                for (int k = 0; k < count; k++)
                    if (subjects[k].Weight > heaviest) { heaviest = subjects[k].Weight; to = subjects[k].At; }
                int nearest = 0;
                float off = float.MaxValue;
                for (int i = 0; i < spots.Count; i++)
                {
                    float d = (spots[i] - to).sqrMagnitude;
                    if (d < off - 1e-4f) { off = d; nearest = i; }
                }
                picks.Add(nearest);
                taken[nearest] = true;
            }
            // a room in use burns more than one: the panels with the most standing by them, then those nearest the first
            for (int want = Mathf.Min(Mathf.Min(least, most), spots.Count); picks.Count < want;)
            {
                int best = -1;
                float bestScore = -1f, bestOff = float.MaxValue;
                for (int i = 0; i < spots.Count; i++)
                {
                    if (taken[i]) continue;
                    float score = 0f;
                    for (int k = 0; k < count; k++) score += subjects[k].Weight * Mathf.Max(0f, 1f - (subjects[k].At - spots[i]).magnitude / reach);
                    float off = (spots[i] - spots[picks[0]]).sqrMagnitude;
                    if (score > bestScore + 1e-4f || (Mathf.Abs(score - bestScore) <= 1e-4f && off < bestOff - 1e-4f)) { best = i; bestScore = score; bestOff = off; }
                }
                taken[best] = true;
                picks.Add(best);
            }
            return picks.ToArray();
        }
    }
}
