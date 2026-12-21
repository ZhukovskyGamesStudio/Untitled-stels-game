using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's building from its brief (pure; Docs/ProgramFirstGenerator.md, stage 3), one footprint for the floors below the top, the top floor smaller on it:
    /// <list type="number">
    /// <item>Each floor's rooms dealt to the wings in the brief's order (the first ones on the street wing, the back of the
    /// house farthest), the floors below the top cut where the wings' longest floors stay shortest together, the top floor
    /// filling the wings in order as far as they go; how many wings — the street wing along
    /// the street (the lobby at its start), and none to three back from it — is the count that makes them least long
    /// together, a wing past <see cref="StreetWingSettings.MaxWingLength"/> counted three times over; then the shape (a bar,
    /// an ell or a tee for one back, a U or an F for two, an E for three — stream <see cref="Salt.BriefMass"/>).</item>
    /// <item>Each wing's depths (the back side deep where a room on it, on any floor, is deep), then the wings
    /// placed: the ones back from the street wing at its start, middle or end, open ground between them — the light court in
    /// the first gap when the house has one.</item>
    /// <item>The rooms laid on each floor's wings as on one street wing: deep ones on the deep side, the rest biggest first to the
    /// side that would end sooner, a department's dead rooms last, round the cores and the corridors to the wings back; each
    /// wing as long as its longest floor needs, a stair core across its far end.</item>
    /// <item>What a lighter floor has left: filler rooms of the department beside it, a niche where no room fits; on the top
    /// floor each wing past its last rooms a roof terrace, the far stairs rising onto it; the doors to the street (the lobby's, the emergency department's, the back of the house's).</item>
    /// </list>
    /// The brief's rooms keep their size (rounded up to whole cells).
    /// </summary>
    public static class HospitalBuilding
    {
        const float Cell = HousePlan.Res * HousePlan.Res;

        /// <summary>What cutting a department between two wings costs, cells of wing: it is split only when that saves more (6 m).</summary>
        const float SplitCost = 12f;

        /// <summary>How much shorter than the floors below the top floor fills a wing, cells (2 m): what it lays out may come out longer than it estimates.</summary>
        const float TopSlack = 4f;

        public static BuildingPlan Plan(HouseBrief brief, StreetWingSettings s = null)
        {
            s ??= new StreetWingSettings();
            var k = new Kit(s);
            var floors = new List<List<BriefDepartment>>();
            for (int f = 0; f < brief.Floors; f++) floors.Add(brief.Departments.FindAll(d => d.Floor == f));
            int lobby = Mathf.CeilToInt(brief.Profile.LobbyFront * brief.Profile.LobbyDepth / (s.Cells(DepthClass.Standard) * Cell) - 0.001f);

            // 1, 2. how many wings — the count whose wings, each floor's rooms dealt to them, are least long together (a wing
            // past the longest it should be counts three times over) — then the shape
            int wings = 0;
            BriefRoom courtRoom = null;
            List<(BriefDepartment department, BriefRoom room)>[][] groups = null;
            float best = float.MaxValue;
            for (int n = 1; n <= 4; n++)
            {
                var court = brief.Court && n >= 3 ? FindCourt(brief, out _) : null; // (else the court is a room on a wing)
                var dealt = Deal(floors, Least(n, k), lobby, court, k, Cells(s.MaxWingLength), out float cost);
                if (cost >= best) continue;
                (best, wings, courtRoom, groups) = (cost, n, court, dealt);
            }
            var rng = new System.Random(LevelRandom.Mix(brief.Seed, Salt.BriefMass, 0));
            var plan = new BuildingPlan
            {
                Mass = wings switch { 1 => "bar", 2 => rng.Next(2) == 0 ? "ell" : "tee", 3 => rng.Next(2) == 0 ? "u" : "f", _ => "e" },
            };

            // 3. the wings' depths and places
            for (int w = 0; w < wings; w++)
            {
                bool deep = false, standard = false;
                for (int f = 0; f < floors.Count; f++)
                    foreach (var (_, r) in groups[f][w])
                    {
                        deep |= r.Depth == DepthClass.Deep;
                        standard |= r.Depth == DepthClass.Standard;
                    }
                plan.Wings.Add(new BuildingWing
                {
                    Index = w,
                    FrontDepth = s.Cells(standard || deep || w == 0 ? DepthClass.Standard : DepthClass.Shallow),
                    CorridorWidth = Cells(s.CorridorWidth),
                    BackDepth = s.Cells(deep ? DepthClass.Deep : standard || w == 0 ? DepthClass.Standard : DepthClass.Shallow),
                    EndStairs = k.Stairs,
                    Along = w == 0 ? Vector2Int.right : Vector2Int.up,
                    Across = w == 0 ? Vector2Int.up : Vector2Int.right,
                });
            }
            Place(plan, floors, groups, lobby, k, courtRoom != null);

            // 4. the rooms, floor by floor; each wing as long as its longest floor
            var laid = new List<Side[,]>();
            for (int f = 0; f < floors.Count; f++)
            {
                var sides = new Side[wings, 2];
                for (int w = 0; w < wings; w++)
                {
                    var wing = plan.Wings[w];
                    for (int side = 0; side < 2; side++) sides[w, side] = new Side(wing.SideDepth(side));
                    Block(plan, wing, f, lobby, k, sides[w, 0], sides[w, 1]);
                    Lay(groups[f][w], sides[w, 0], sides[w, 1], k);
                }
                laid.Add(sides);
            }
            for (int w = 0; w < wings; w++)
            {
                int end = 0;
                foreach (var sides in laid) end = Mathf.Max(end, Mathf.Max(sides[w, 0].End, sides[w, 1].End));
                var wing = plan.Wings[w];
                int least = w == 0 ? End(plan) : Cells(s.MinWingLength) - k.Stairs;
                wing.Length = Mathf.Max(end, least) + k.Stairs;
            }
            Tops(plan, floors.Count > 1 ? laid[floors.Count - 1] : null, k);
            if (plan.Court != null)
            {
                Court(plan);
                plan.Court.Room = FindCourt(brief, out var owner);
                plan.Court.Department = owner;
            }

            // 5. the spaces: rooms, fillers, cores, corridors, then the doors
            for (int f = 0; f < floors.Count; f++)
            {
                var spaces = new List<WingSpace>();
                plan.Floors.Add(spaces);
                bool top = f == floors.Count - 1;
                for (int w = 0; w < wings; w++) Spaces(plan.Wings[w], laid[f][w, 0], laid[f][w, 1], top, spaces, k);
                if (f == 0 && plan.Court != null) spaces.Add(plan.Court);
            }
            int nx = 0, nz = 0;
            foreach (var w in plan.Wings)
            {
                nx = Mathf.Max(nx, w.Bounds.xMax);
                nz = Mathf.Max(nz, w.Bounds.yMax);
            }
            plan.NX = nx;
            plan.NZ = nz;
            Doors(plan);
            return plan;
        }

        /// <summary>The settings as plan cells.</summary>
        sealed class Kit
        {
            public readonly StreetWingSettings S;
            /// <summary>A wing's far stair core along it; the street wing's start core, two stairs side by side (used floor by floor in turn).</summary>
            public readonly int Stairs, Core;
            public readonly int Lift, MinWidth, Gap, Filler;
            public Kit(StreetWingSettings s)
            {
                S = s;
                Stairs = Cells(s.StairWidth);
                Core = 2 * Stairs;
                Lift = Cells(s.LiftWidth);
                MinWidth = Cells(s.MinRoomWidth);
                Gap = Cells(s.WingGap);
                Filler = Mathf.Max(Cells(s.MinRoomWidth), Cells(s.FillerWidth));
            }
        }

        /// <summary>Metres to plan cells, rounded up.</summary>
        static int Cells(float metres) => Mathf.CeilToInt(metres / HousePlan.Res - 0.001f);

        /// <summary>The brief's light court and its department (null: none).</summary>
        static BriefRoom FindCourt(HouseBrief brief, out BriefDepartment owner)
        {
            foreach (var d in brief.Departments)
                foreach (var r in d.Rooms)
                    if (r.Landmark == Landmark.Court) { owner = d; return r; }
            owner = null;
            return null;
        }

        // ---- estimates for dealing --------------------------------------------------------------------------------------

        /// <summary>About how long a room makes a wing: its width over both sides' depth (rounded up to whole cells).</summary>
        static float Estimate(BriefRoom r, Kit k)
        {
            int depth = k.S.Cells(DepthClass.Standard) + k.S.Cells(r.Depth == DepthClass.Deep ? DepthClass.Deep : DepthClass.Standard);
            return Mathf.Max(k.MinWidth * 0.5f, r.Area / (depth * Cell)) + 0.25f;
        }

        /// <summary>About where a wing's rooms start: the street wing after its lobby and core, the first wing back after the beds' lift.</summary>
        static int Start(int floor, int wing, int lobby, Kit k) => wing switch
        {
            0 => ((floor == 0 ? lobby : 0) + k.Core + k.Lift) / 2,
            1 => k.Lift / 2,
            _ => 0,
        };

        /// <summary>
        /// The least each wing will be, whatever is on it (cells, about): the street wing long enough for the wings back from it
        /// and the ground between them (each about a standard and a deep side and a corridor wide), a wing back
        /// <see cref="StreetWingSettings.MinWingLength"/>.
        /// </summary>
        static float[] Least(int wings, Kit k)
        {
            var least = new float[wings];
            int width = k.S.Cells(DepthClass.Standard) + Cells(k.S.CorridorWidth) + k.S.Cells(DepthClass.Deep);
            if (wings > 1) least[0] = k.Core + k.Lift + (wings - 1) * width + (wings - 2) * k.Gap + k.Stairs;
            for (int w = 1; w < wings; w++) least[w] = Cells(k.S.MinWingLength);
            return least;
        }

        /// <summary>A floor's rooms in the order they are laid: its departments in the brief's order, each one's as <see cref="Ordered"/> has them.</summary>
        static List<(BriefDepartment department, BriefRoom room)> Run(List<BriefDepartment> floor, BriefRoom court)
        {
            var run = new List<(BriefDepartment, BriefRoom)>();
            foreach (var d in floor)
                foreach (var r in Ordered(d))
                    if (r != court) run.Add((d, r));
            return run;
        }

        /// <summary>
        /// Each floor's run of rooms (<see cref="Run"/>) cut into the wings in order, a wing taking none or more. The floors below
        /// the top set the footprint: their cuts keep the sum of the wings' longest floors least (each at least
        /// <paramref name="least"/>), floor by floor until no floor changes (twelve passes at most); a cut inside a department costs
        /// <see cref="SplitCost"/> (a department runs on into the next wing only when that saves more); the ground floor's street
        /// wing always gets the first of its rooms (the lobby's department starts there). The top floor (of two or more) fills the
        /// wings in order, as far as the floors below make each long, so that what it leaves is one roof terrace per wing's far part.
        /// </summary>
        static List<(BriefDepartment department, BriefRoom room)>[][] Deal(List<List<BriefDepartment>> floors, float[] least, int lobby, BriefRoom court, Kit k,
            int longest, out float cost)
        {
            int n = floors.Count, wings = least.Length;
            var runs = new List<(BriefDepartment department, BriefRoom room)>[n];
            var sums = new float[n][];
            for (int f = 0; f < n; f++)
            {
                runs[f] = Run(floors[f], court);
                sums[f] = new float[runs[f].Count + 1];
                for (int i = 0; i < runs[f].Count; i++) sums[f][i + 1] = sums[f][i] + Estimate(runs[f][i].room, k);
            }
            float Length(int f, int w, int from, int to) =>
                w > 0 && from == to ? 0f : Start(f, w, lobby, k) + k.Stairs + sums[f][to] - sums[f][from];
            float Split(int f, int at) =>
                at > 0 && at < runs[f].Count && runs[f][at - 1].department == runs[f][at].department ? SplitCost : 0f;
            // the top floor's cuts: each wing in turn filled as far as the floors below make it long (back to a department's start
            // when that leaves less than a split costs), the rest on the last wing — the top floor as compact as it can be
            int[] Top(int f, float[] length)
            {
                var cut = new int[wings - 1];
                int from = 0;
                for (int w = 0; w < wings - 1; w++)
                {
                    int to = from;
                    while (to < runs[f].Count && Length(f, w, from, to + 1) <= length[w] - TopSlack + 0.001f) to++;
                    for (int b = to; b > from && to < runs[f].Count; b--)
                    {
                        if (sums[f][to] - sums[f][b] > SplitCost) break;
                        if (Split(f, b) == 0f) { to = b; break; }
                    }
                    cut[w] = from = to;
                }
                return cut;
            }
            var cuts = new int[n][];
            for (int f = 0; f < n; f++)
            {
                cuts[f] = new int[wings - 1];
                for (int w = 0; w < wings - 1; w++) cuts[f][w] = Mathf.RoundToInt(runs[f].Count * (w + 1) / (float)wings);
            }
            float[] Lengths(int f, int[] cut)
            {
                var len = new float[wings];
                for (int w = 0; w < wings; w++) len[w] = Length(f, w, w == 0 ? 0 : cut[w - 1], w == wings - 1 ? runs[f].Count : cut[w]);
                return len;
            }
            int lower = n > 1 ? n - 1 : n; // (the floors that set the footprint: all but the top, which fills what they leave)
            for (int pass = 0; pass < 12; pass++)
            {
                bool changed = false;
                for (int f = 0; f < lower; f++)
                {
                    var others = (float[])least.Clone();
                    for (int g = 0; g < lower; g++)
                        if (g != f)
                        {
                            var len = Lengths(g, cuts[g]);
                            for (int w = 0; w < wings; w++) others[w] = Mathf.Max(others[w], len[w]);
                        }
                    float best = float.MaxValue;
                    int[] bestCut = cuts[f];
                    int first = runs[f].Count > 0 ? 1 : 0;
                    foreach (var cut in Cuts(runs[f].Count, wings - 1))
                    {
                        if (f == 0 && wings > 1 && cut[0] < first) continue; // (the lobby's department on the street wing)
                        float sum = 0f;
                        for (int w = 0; w < wings; w++)
                        {
                            int from = w == 0 ? 0 : cut[w - 1], to = w == wings - 1 ? runs[f].Count : cut[w];
                            sum += Mathf.Max(others[w], Length(f, w, from, to));
                            if (w > 0 && (w == 1 || from != cut[w - 2])) sum += Split(f, from); // (a cut shared by an empty wing counts once)
                        }
                        if (sum < best - 0.001f) { best = sum; bestCut = cut; }
                    }
                    if (!Same(bestCut, cuts[f])) changed = true;
                    cuts[f] = bestCut;
                }
                if (!changed) break;
            }
            var lengths = (float[])least.Clone();
            for (int f = 0; f < lower; f++)
            {
                var len = Lengths(f, cuts[f]);
                for (int w = 0; w < wings; w++) lengths[w] = Mathf.Max(lengths[w], len[w]);
            }
            if (lower < n) cuts[n - 1] = Top(n - 1, lengths);
            cost = 0f;
            for (int w = 0; w < wings; w++)
            {
                float length = lengths[w];
                for (int f = lower; f < n; f++) length = Mathf.Max(length, Lengths(f, cuts[f])[w]);
                cost += length + 2f * Mathf.Max(0f, length - longest);
            }
            var groups = new List<(BriefDepartment, BriefRoom)>[n][];
            for (int f = 0; f < n; f++)
            {
                groups[f] = new List<(BriefDepartment, BriefRoom)>[wings];
                for (int w = 0; w < wings; w++)
                {
                    int from = w == 0 ? 0 : cuts[f][w - 1], to = w == wings - 1 ? runs[f].Count : cuts[f][w];
                    groups[f][w] = runs[f].GetRange(from, to - from);
                }
            }
            return groups;
        }

        /// <summary>Every way to cut a run of <paramref name="count"/> into <paramref name="cuts"/> + 1 runs (cut positions, not falling).</summary>
        static IEnumerable<int[]> Cuts(int count, int cuts)
        {
            var c = new int[cuts];
            if (cuts == 0) { yield return c; yield break; }
            while (true)
            {
                yield return (int[])c.Clone();
                int i = cuts - 1;
                while (i >= 0 && c[i] == count) i--;
                if (i < 0) yield break;
                c[i]++;
                for (int j = i + 1; j < cuts; j++) c[j] = c[i];
            }
        }

        static bool Same(int[] a, int[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ---- the wings' places ----------------------------------------------------------------------------------------

        /// <summary>
        /// Where the wings back from the street wing stand along it: by the shape at its start (after the lobby's core), middle or
        /// end, with open ground between them; the street wing as long as they need. Their length comes later.
        /// </summary>
        static void Place(BuildingPlan plan, List<List<BriefDepartment>> floors, List<(BriefDepartment department, BriefRoom room)>[][] groups, int lobby, Kit k, bool court)
        {
            var street = plan.Wings[0];
            street.Origin = Vector2Int.zero;
            int back = plan.Wings.Count - 1;
            if (back == 0) return;
            // the street wing's estimated length: its longest floor
            float estimate = 0f;
            for (int f = 0; f < floors.Count; f++)
            {
                float len = Start(f, 0, lobby, k) + k.Stairs;
                foreach (var (_, r) in groups[f][0]) len += Estimate(r, k);
                estimate = Mathf.Max(estimate, len);
            }
            int first = k.Core + k.Lift; // (the start's core: no corridor to a wing back through it)
            int need = first + (back - 1) * k.Gap;
            for (int w = 1; w <= back; w++) need += plan.Wings[w].Width;
            int length = Mathf.Max(Mathf.CeilToInt(estimate), need + k.Stairs);
            var at = new int[back + 1];
            int last = length - k.Stairs - plan.Wings[back].Width; // (flush with the far stairs' inner side)
            switch (plan.Mass)
            {
                case "ell": at[1] = last; break;
                case "tee": at[1] = Mathf.Max(first, (length - plan.Wings[1].Width) / 2); break;
                case "u": at[1] = first; at[2] = last; break;
                case "f":
                    at[2] = last;
                    at[1] = Mathf.Clamp((length - plan.Wings[1].Width) / 2, first, at[2] - k.Gap - plan.Wings[1].Width);
                    break;
                default: // "e"
                    at[1] = first;
                    at[3] = last;
                    at[2] = Mathf.Clamp((at[1] + plan.Wings[1].Width + at[3]) / 2 - plan.Wings[2].Width / 2, at[1] + plan.Wings[1].Width + k.Gap,
                        at[3] - k.Gap - plan.Wings[2].Width);
                    break;
            }
            for (int w = 1; w <= back; w++) plan.Wings[w].Origin = new Vector2Int(at[w], street.Width);
            if (court)
                plan.Court = new WingSpace { Kind = WingSpaceKind.Court, Wing = -1, Side = 1 }; // (its rectangle once the wings' lengths are known)
        }

        /// <summary>The street wing's least length: past the last wing back from it and its own far stairs.</summary>
        static int End(BuildingPlan plan)
        {
            int end = 0;
            for (int w = 1; w < plan.Wings.Count; w++) end = Mathf.Max(end, plan.Wings[w].Origin.x + plan.Wings[w].Width);
            return end;
        }

        /// <summary>The court: the open ground between the first two wings back, as far back as the shorter of them.</summary>
        static void Court(BuildingPlan plan)
        {
            BuildingWing a = plan.Wings[1], b = plan.Wings[2];
            int from = a.Origin.x + a.Width;
            plan.Court.Rect = new RectInt(from, plan.Wings[0].Width, b.Origin.x - from, Mathf.Min(a.Length, b.Length));
        }

        // ---- laying the rooms -----------------------------------------------------------------------------------------

        /// <summary>One side of a wing on one floor: what is fixed on it (cores, the corridors through it) and the rooms laid along it.</summary>
        sealed class Side
        {
            public readonly int Depth;
            public readonly List<(int from, int to, WingSpaceKind kind)> Fixed = new();
            public readonly List<(BriefRoom room, BriefDepartment department, int from, int width)> Rooms = new();
            public int End;
            public Side(int depth) { Depth = depth; }

            /// <summary>Where a room this wide goes next: past the last room, clear of what is fixed.</summary>
            public int Fit(int width)
            {
                int at = End;
                bool moved = true;
                while (moved)
                {
                    moved = false;
                    foreach (var (from, to, _) in Fixed)
                        if (at < to && at + width > from) { at = to; moved = true; }
                }
                return at;
            }

            public void Fix(int from, int to, WingSpaceKind kind)
            {
                Fixed.Add((from, to, kind));
                if (from <= End) End = Mathf.Max(End, to);
            }
        }

        /// <summary>
        /// What is fixed on a wing's sides on a floor: the street wing's lobby (ground floor, front), its stair core and the
        /// visitors' lift (back), the corridors through its back side to the wings back; the first wing back's beds' lift (back).
        /// </summary>
        static void Block(BuildingPlan plan, BuildingWing wing, int floor, int lobby, Kit k, Side front, Side back)
        {
            if (wing.Index == 0)
            {
                if (floor == 0) front.Fix(0, lobby, WingSpaceKind.Lobby);
                back.Fix(0, k.Core, WingSpaceKind.Stairs);
                back.Fix(k.Core, k.Core + k.Lift, WingSpaceKind.Lift);
                for (int w = 1; w < plan.Wings.Count; w++)
                {
                    var other = plan.Wings[w];
                    int at = other.Origin.x + other.FrontDepth;
                    back.Fix(at, at + other.CorridorWidth, WingSpaceKind.Corridor);
                }
            }
            else if (wing.Index == 1) back.Fix(0, k.Lift, WingSpaceKind.Lift);
        }

        /// <summary>A wing's share of a floor's rooms (in their order) on its two sides, as <see cref="Side.Fit"/> lets them.</summary>
        static void Lay(List<(BriefDepartment department, BriefRoom room)> rooms, Side front, Side back, Kit k)
        {
            var sides = new[] { front, back };
            int Width(BriefRoom r, Side side) => Mathf.Max(k.MinWidth, Mathf.CeilToInt(r.Area / (side.Depth * Cell) - 0.001f));
            bool deepBack = back.Depth > front.Depth;
            foreach (var (d, r) in rooms)
            {
                int pick;
                if (r.Depth == DepthClass.Deep && deepBack) pick = 1;
                else if (deepBack && k.MinWidth * back.Depth * Cell > r.MaxArea) pick = 0;
                else pick = front.Fit(Width(r, front)) + Width(r, front) <= back.Fit(Width(r, back)) + Width(r, back) ? 0 : 1;
                var side = sides[pick];
                int w = Width(r, side), at = side.Fit(w);
                side.Rooms.Add((r, d, at, w));
                side.End = at + w;
            }
        }

        /// <summary>
        /// A department's rooms in the order they are dealt: the living before the dead (which end the department), in each the deep
        /// ones first, then the biggest first (the brief's order between equals).
        /// </summary>
        static List<BriefRoom> Ordered(BriefDepartment d)
        {
            var order = new List<BriefRoom>(d.Rooms);
            var index = new Dictionary<BriefRoom, int>();
            for (int i = 0; i < order.Count; i++) index[order[i]] = i;
            order.Sort((a, b) =>
            {
                if (a.Dead != b.Dead) return a.Dead ? 1 : -1;
                int deepA = a.Depth == DepthClass.Deep ? 0 : 1, deepB = b.Depth == DepthClass.Deep ? 0 : 1;
                if (deepA != deepB) return deepA.CompareTo(deepB);
                return a.Area != b.Area ? b.Area.CompareTo(a.Area) : index[a].CompareTo(index[b]);
            });
            return order;
        }

        /// <summary>
        /// How far the top floor is built over each wing (<see cref="BuildingWing.TopLength"/>): over all the street wing (its far
        /// stairs are the top floor's second way down, far from the first), over a wing back as far as its rooms on it go, all
        /// of it where the terrace would be narrower than a room. A house of one floor is all top.
        /// </summary>
        static void Tops(BuildingPlan plan, Side[,] top, Kit k)
        {
            var wings = plan.Wings;
            for (int w = wings.Count - 1; w >= 0; w--)
            {
                var wing = wings[w];
                int full = wing.Length - k.Stairs;
                if (top == null || w == 0) { wing.TopLength = full; continue; } // (the street wing's far stairs: the top floor's second way down)
                int end = Mathf.Max(top[w, 0].End, top[w, 1].End);
                for (int side = 0; side < 2; side++) // (no fixed place cut by the terrace)
                    foreach (var (from, to, _) in top[w, side].Fixed)
                        if (from < end && to > end) end = to;
                wing.TopLength = full - end < k.MinWidth ? full : end;
            }
        }

        /// <summary>
        /// A wing's spaces on one floor: its corridor and far stairs, then each side's fixed places, rooms and the fill between
        /// them — on the top floor up to <see cref="BuildingWing.TopLength"/>, the roof terrace past it.
        /// </summary>
        static void Spaces(BuildingWing wing, Side front, Side back, bool top, List<WingSpace> spaces, Kit k)
        {
            int end = top ? wing.TopLength : wing.Length - k.Stairs;
            if (end > 0) spaces.Add(new WingSpace { Kind = WingSpaceKind.Corridor, Rect = top ? wing.TopCorridor : wing.Corridor, Wing = wing.Index, Side = 1 });
            spaces.Add(new WingSpace { Kind = WingSpaceKind.Stairs, Rect = wing.Rect(wing.Length - k.Stairs, 0, k.Stairs, wing.Width), Wing = wing.Index, Side = 1 });
            if (end < wing.Length - k.Stairs) spaces.Add(new WingSpace { Kind = WingSpaceKind.Terrace, Rect = wing.Terrace, Wing = wing.Index, Side = 1 });
            var sides = new[] { front, back };
            for (int s = 0; s < 2; s++)
            {
                var side = sides[s];
                int v = wing.SideFrom(s), depth = side.Depth;
                var taken = new List<(int from, int to, BriefDepartment department)>();
                foreach (var (from, to, kind) in side.Fixed)
                {
                    if (from >= end) continue; // (under the terrace: a corridor to a wing the top floor is not built over)
                    spaces.Add(new WingSpace { Kind = kind, Rect = wing.Rect(from, v, to - from, depth), Wing = wing.Index, Side = s });
                    taken.Add((from, to, null));
                }
                foreach (var (room, department, from, width) in side.Rooms)
                {
                    spaces.Add(new WingSpace { Kind = WingSpaceKind.Room, Rect = wing.Rect(from, v, width, depth), Wing = wing.Index, Side = s, Room = room, Department = department });
                    taken.Add((from, from + width, department));
                }
                taken.Sort((a, b) => a.from.CompareTo(b.from));
                // the gaps up to the far stairs: filler rooms of the department before them (or after), a niche where none fits
                int at = 0;
                BriefDepartment last = null;
                for (int i = 0; i <= taken.Count; i++)
                {
                    int next = i < taken.Count ? taken[i].from : end;
                    if (next > at)
                    {
                        var owner = last;
                        for (int j = i; owner == null && j < taken.Count; j++) owner = taken[j].department;
                        Fill(wing, s, v, depth, at, next, owner, spaces, k);
                    }
                    if (i < taken.Count)
                    {
                        at = Mathf.Max(at, taken[i].to);
                        if (taken[i].department != null) last = taken[i].department;
                    }
                }
            }
        }

        /// <summary>A gap on a side filled: rooms of at most <see cref="StreetWingSettings.FillerWidth"/> evenly, or a niche when narrower than a room.</summary>
        static void Fill(BuildingWing wing, int side, int v, int depth, int from, int to, BriefDepartment owner, List<WingSpace> spaces, Kit k)
        {
            int length = to - from;
            if (length < k.MinWidth || owner == null)
            {
                spaces.Add(new WingSpace { Kind = WingSpaceKind.Spare, Rect = wing.Rect(from, v, length, depth), Wing = wing.Index, Side = side });
                return;
            }
            int count = Mathf.Max(1, Mathf.Min(Mathf.CeilToInt(length / (float)k.Filler), length / k.MinWidth)); // (none narrower than a room)
            int at = from;
            for (int i = 0; i < count; i++)
            {
                int w = (to - at) / (count - i);
                float area = w * depth * Cell;
                var room = new BriefRoom
                {
                    Type = FillerType(owner.Unit, area), MinArea = area, Area = area, MaxArea = area,
                    Depth = depth >= k.S.Cells(DepthClass.Deep) ? DepthClass.Deep : depth >= k.S.Cells(DepthClass.Standard) ? DepthClass.Standard : DepthClass.Shallow,
                    Needs = RoomNeeds.Optional,
                };
                spaces.Add(new WingSpace { Kind = WingSpaceKind.Filler, Rect = wing.Rect(at, v, w, depth), Wing = wing.Index, Side = side, Room = room, Department = owner });
                at += w;
            }
        }

        /// <summary>What a filler room of a department is: a store when small, else a room of the department's kind of work.</summary>
        static RoomType FillerType(HospitalUnit unit, float area)
        {
            if (area < 16f) return RoomType.Storage;
            return unit switch
            {
                HospitalUnit.Ward or HospitalUnit.IntensiveCare or HospitalUnit.Emergency => RoomType.Lounge,
                HospitalUnit.Services or HospitalUnit.Theatres => RoomType.Storage,
                _ => RoomType.Office,
            };
        }

        // ---- the doors to the street ----------------------------------------------------------------------------------

        /// <summary>
        /// The doors to the street on the ground floor: the lobby's in the street facade, the emergency department's in the
        /// facade of its first room that has one, the back of the house's in its last room's.
        /// </summary>
        static void Doors(BuildingPlan plan)
        {
            var ground = plan.Floors[0];
            foreach (var s in ground)
                if (s.Kind == WingSpaceKind.Lobby && Facade(plan, s, out var cell, out var dir))
                    plan.Doors.Add(new BuildingDoor { Cell = cell, Out = dir, Kind = StreetDoor.Main, Space = s });
            WingSpace emergency = null, back = null;
            foreach (var s in ground)
            {
                // (no door from the street into a room the level needs: the storage room and the vault have one way in, the hatches' rooms are shut)
                if (s.Kind != WingSpaceKind.Room || s.Room.Dead || s.Room.Claim != BriefClaim.None || !Facade(plan, s, out _, out _)) continue;
                if (s.Department.Unit == HospitalUnit.Emergency && emergency == null) emergency = s;
                if (s.Department.Unit == HospitalUnit.Services) back = s;
            }
            foreach (var (s, kind) in new[] { (emergency, StreetDoor.Emergency), (back, StreetDoor.Plain) })
                if (s != null && Facade(plan, s, out var cell, out var dir))
                    plan.Doors.Add(new BuildingDoor { Cell = cell, Out = dir, Kind = kind, Space = s });
        }

        /// <summary>The middle of a space's outer wall that gives onto the street (not onto another wing or the court).</summary>
        static bool Facade(BuildingPlan plan, WingSpace s, out Vector2Int cell, out Vector2Int dir)
        {
            var wing = plan.Wings[s.Wing];
            dir = s.Side == 0 ? -wing.Across : wing.Across;
            var r = s.Rect;
            var along = wing.Along;
            // the cells of the space on its outer edge, middle first
            int n = Mathf.Abs(along.x) * r.width + Mathf.Abs(along.y) * r.height;
            var start = dir.x < 0 ? new Vector2Int(r.xMin, r.yMin) : dir.x > 0 ? new Vector2Int(r.xMax - 1, r.yMin)
                : dir.y < 0 ? new Vector2Int(r.xMin, r.yMin) : new Vector2Int(r.xMin, r.yMax - 1);
            for (int i = 0; i < n; i++)
            {
                int k = n / 2 + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
                if (k < 0 || k >= n) continue;
                cell = start + new Vector2Int(Mathf.Abs(along.x), Mathf.Abs(along.y)) * k;
                var outside = cell + dir;
                if (!plan.Inside(outside) && (plan.Court == null || !plan.Court.Rect.Contains(outside))) return true;
            }
            cell = default;
            return false;
        }
    }
}
