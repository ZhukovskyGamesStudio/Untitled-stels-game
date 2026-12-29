using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's building from its brief (pure; Docs/ProgramFirstGenerator.md, stage 3), one footprint for the floors below the top, the top floor smaller on it:
    /// <list type="number">
    /// <item>The shape (<see cref="HospitalMass"/>: how many wings, where they stand off the street wing, which are loops): for
    /// each, every floor's rooms dealt to the wings in the brief's order (the first ones on the street wing, the back of the
    /// house farthest), the floors below the top cut where the wings' longest floors stay shortest together, the top floor
    /// filling the wings in order as far as they go; each built (the next steps), and of those whose wings stay under about
    /// <see cref="StreetWingSettings.MaxWingLength"/> and whose floors are together within <see cref="StreetWingSettings.ShapeWaste"/> of
    /// the tightest, the seed picks one, then one of its layouts (stream <see cref="Salt.BriefMass"/>).</item>
    /// <item>Each wing's depths (the back side deep where a room on it, on any floor, is deep), then the wings
    /// placed along the street wing, open ground between them — the light court in the first gap when the house has one.</item>
    /// <item>The rooms laid on each floor's wings: deep ones on the deep side, those that need no window into a loop's core
    /// first, the rest biggest first to the side that would end sooner, a department's dead rooms last, round the cores and
    /// the corridors to the wings off it; each wing as long as its longest floor needs, a stair core across its far end.</item>
    /// <item>What a lighter floor has left: its rooms widened into it as far as their biggest, then filler rooms of the department beside it, a niche where no room fits; on the top
    /// floor each wing past its last rooms a roof terrace, the far stairs rising onto it; half the houses turned over left to right; the doors to the street (the lobby's, the emergency department's, the back of the house's).</item>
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

            // 1, 2. the shape: every one of the house's kind built; the seed picks among those that fit
            bool clinic = brief.Profile.Character == HospitalCharacter.Clinic;
            var entrance = Entrance(s, new System.Random(LevelRandom.Mix(brief.Seed, Salt.BriefEntrance, 0)));
            var built = new List<(HospitalMass mass, BuildingPlan plan, int over, float area, float fill, int bare)>();
            foreach (var m in HospitalMass.All)
            {
                if (m.Weight(clinic) == 0) continue;
                if (m.Backs >= 2 && !brief.Court) continue; // (the ground between two wings back is the court, closed by the corridor between them)
                var court = m.Backs >= 2 ? FindCourt(brief, out _) : null; // (else the court is a room on a wing)
                var plan = Build(brief, floors, lobby, entrance, Deal(floors, m, lobby, court, k), k, new System.Random(LevelRandom.Mix(brief.Seed, Salt.BriefMass, 1 + built.Count)));
                int longer = 0;
                foreach (var w in plan.Wings) longer = Mathf.Max(longer, w.Length - k.Longest(m, w.Index));
                float area = 0f, fill = 0f;
                for (int f = 0; f < floors.Count; f++)
                {
                    area += plan.FloorArea(f);
                    fill = Mathf.Max(fill, plan.FillShare(f));
                }
                built.Add((m, plan, longer, area, fill, Bare(plan) + (BackDoorElsewhere(plan) ? 1 : 0)));
            }
            return Pick(built, clinic, k, new System.Random(LevelRandom.Mix(brief.Seed, Salt.BriefMass, 0)));
        }

        /// <summary>The wings no room of the brief lies in, counted on every floor they are built over (a corridor to a far stair and nothing else).</summary>
        static int Bare(BuildingPlan plan)
        {
            int bare = 0;
            for (int f = 0; f < plan.Floors.Count; f++)
                foreach (var w in plan.Wings)
                    if ((f == 0 || f < plan.Floors.Count - 1 || w.TopLength > 0)
                        && !plan.Floors[f].Exists(s => s.Wing == w.Index && s.Kind is WingSpaceKind.Room or WingSpaceKind.Lobby)) bare++;
            return bare;
        }

        /// <summary>Is the back door another department's: none of the services' rooms left on a facade (all of them in a loop's core)?</summary>
        static bool BackDoorElsewhere(BuildingPlan plan) =>
            plan.Doors.Exists(d => d.Kind == StreetDoor.Plain && d.Space.Department.Unit != HospitalUnit.Services);

        /// <summary>How much longer than its longest a wing may come out once its rooms are laid, cells (4 m).</summary>
        const int LengthSlack = 8;

        /// <summary>
        /// The house's shape out of all built: those whose wings keep to their longest (<see cref="LengthSlack"/>; none: the one
        /// least too long), with no floor left more than <see cref="StreetWingSettings.MostFill"/> to fillers (none: the one with
        /// the least), the fewest wings without a room (<see cref="Bare"/>; a back door that is not the services' counts as one, <see cref="BackDoorElsewhere"/>) and whose floors together are within <see cref="StreetWingSettings.ShapeWaste"/> of the smallest of
        /// them; one of their names picked (by <see cref="HospitalMass.Weight"/>), then one of its layouts, one with corridors
        /// that go round where any fits.
        /// </summary>
        static BuildingPlan Pick(List<(HospitalMass mass, BuildingPlan plan, int over, float area, float fill, int bare)> built, bool clinic, Kit k, System.Random rng)
        {
            int over = int.MaxValue;
            foreach (var b in built) over = Mathf.Min(over, b.over);
            var fit = built.FindAll(b => b.over <= Mathf.Max(over, LengthSlack));
            float least = float.MaxValue, emptiest = float.MaxValue;
            foreach (var b in fit) emptiest = Mathf.Min(emptiest, b.fill);
            fit = fit.FindAll(b => b.fill <= Mathf.Max(emptiest, k.S.MostFill));
            int bare = int.MaxValue;
            foreach (var b in fit) bare = Mathf.Min(bare, b.bare);
            fit = fit.FindAll(b => b.bare == bare);
            foreach (var b in fit) least = Mathf.Min(least, b.area);
            fit = fit.FindAll(b => b.area <= least * Mathf.Max(1f, k.S.ShapeWaste) + 0.01f);
            var names = new List<string>(); // (each as many times as it weighs)
            foreach (var b in fit)
                if (!names.Contains(b.mass.Name))
                    for (int i = 0; i < b.mass.Weight(clinic); i++) names.Add(b.mass.Name);
            string name = names[rng.Next(names.Count)];
            var layouts = fit.FindAll(b => b.mass.Name == name);
            var round = layouts.FindAll(b => b.mass.Round);
            if (round.Count > 0) layouts = round;
            return layouts[rng.Next(layouts.Count)].plan;
        }

        /// <summary>The house in one shape: steps 3 to 5.</summary>
        static BuildingPlan Build(HouseBrief brief, List<List<BriefDepartment>> floors, int lobby, HospitalEntrance entrance, Dealt dealt, Kit k, System.Random rng)
        {
            var s = k.S;
            var (mass, groups, lengths) = (dealt.Mass, dealt.Groups, dealt.Lengths);
            int wings = mass.Wings;
            var plan = new BuildingPlan { Mass = mass.Name };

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
                    CoreRows = mass.Rows[w],
                    CoreDepth = k.CoreDepth,
                    EndStairs = k.Stairs,
                    Along = w == 0 ? Vector2Int.right : mass.Forward[w] ? Vector2Int.down : Vector2Int.up,
                    Across = w == 0 ? Vector2Int.up : Vector2Int.right,
                });
            }
            Place(plan, mass, lengths, lobby, entrance, k, dealt.Court != null, rng);

            // 4. the rooms, floor by floor; each wing as long as its longest floor
            var laid = new List<Side[][]>();
            for (int f = 0; f < floors.Count; f++)
            {
                var sides = new Side[wings][];
                bool top = f > 0 && f == floors.Count - 1;
                for (int w = 0; w < wings; w++)
                {
                    var wing = plan.Wings[w];
                    sides[w] = new Side[wing.Sides];
                    for (int side = 0; side < wing.Sides; side++) sides[w][side] = new Side(wing.SideDepth(side));
                    Block(plan, wing, f, lobby, Mathf.CeilToInt(lengths[w]), top, k, sides[w], other => top && other > 1 && groups[f][other].Count == 0);
                    Lay(groups[f][w], sides[w], k);
                }
                laid.Add(sides);
            }
            for (int w = 0; w < wings; w++)
            {
                int end = 0;
                foreach (var sides in laid)
                    foreach (var side in sides[w]) end = Mathf.Max(end, side.End);
                var wing = plan.Wings[w];
                int least = w == 0 ? Mathf.Max(End(plan), Mathf.Max(plan.LobbyAt + lobby, plan.LiftAt + k.Lift)) : k.Shortest(mass, w) - k.Stairs;
                if (plan.Court != null && w > 0 && !mass.Forward[w]) least = Mathf.Max(least, plan.BridgeAt + k.Corridor);
                wing.Length = Mathf.Max(end, least) + k.Stairs;
                // (a crossing placed by the estimate that would run into the far stairs: they close the loop there)
                foreach (var sides in laid)
                    for (int side = 2; side < wing.Sides; side++) sides[w][side].Fixed.RemoveAll(x => x.to > wing.Length - k.Stairs);
            }
            Tops(plan, floors.Count > 1 ? laid[floors.Count - 1] : null, k);
            if (plan.Court != null)
            {
                Court(plan, k);
                plan.Court.Room = FindCourt(brief, out var owner);
                plan.Court.Department = owner;
            }

            // 5. the spaces: rooms, fillers, cores, corridors, then the doors
            for (int f = 0; f < floors.Count; f++)
            {
                var spaces = new List<WingSpace>();
                plan.Floors.Add(spaces);
                bool top = f == floors.Count - 1;
                for (int w = 0; w < wings; w++)
                    foreach (var side in laid[f][w]) Stretch(side, top ? plan.Wings[w].TopLength : plan.Wings[w].Length - k.Stairs, k);
                for (int w = 0; w < wings; w++) Spaces(plan.Wings[w], laid[f][w], floors[f].Count > 0 ? floors[f][floors[f].Count - 1] : null, top, spaces, k);
                if (f == 0 && plan.Court != null) spaces.Add(plan.Court);
                if (plan.Court != null && !(top && f > 0)) spaces.Add(new WingSpace { Kind = WingSpaceKind.Corridor, Rect = plan.Bridge, Wing = -1, Side = 1 });
            }
            Settle(plan, rng.Next(2) == 0);
            Doors(plan);
            return plan;
        }

        /// <summary>The settings as plan cells.</summary>
        sealed class Kit
        {
            public readonly StreetWingSettings S;
            /// <summary>A wing's far stair core along it; the street wing's start core, two stairs side by side (used floor by floor in turn).</summary>
            public readonly int Stairs, Core;
            public readonly int Lift, MinWidth, Gap, Filler, Decent, Corridor, CoreDepth, Cross, Bridge;
            public Kit(StreetWingSettings s)
            {
                S = s;
                Stairs = Cells(s.StairWidth);
                Core = 2 * Stairs;
                Lift = Cells(s.LiftWidth);
                MinWidth = Cells(s.MinRoomWidth);
                Corridor = Cells(s.CorridorWidth);
                CoreDepth = s.Cells(DepthClass.Shallow);
                Cross = Cells(s.LoopCross);
                Bridge = Mathf.Min(Cells(s.BridgeFrom), Cells(s.MinWingLength) - Stairs - Corridor); // (on the shortest wing before its far stairs)
                Gap = Cells(s.WingGap);
                Filler = Mathf.Max(Cells(s.MinRoomWidth), Cells(s.FillerWidth));
                Decent = Mathf.Clamp(Cells(s.FillerLeast), MinWidth, Filler);
            }

            /// <summary>The least and the most a wing is long (the street wing: the most).</summary>
            public int Shortest(HospitalMass m, int w) => Mathf.Min(Cells(S.MinWingLength), Longest(m, w));
            public int Longest(HospitalMass m, int w) => Cells(m.Forward[w] ? S.ForwardLength : S.MaxWingLength);

            /// <summary>About how wide a wing is (a standard and a deep side).</summary>
            public int Width(HospitalMass m, int w) => S.Cells(DepthClass.Standard) + S.Cells(DepthClass.Deep) + Corridor
                + (m.Rows[w] > 0 ? Corridor + m.Rows[w] * CoreDepth : 0);

            /// <summary>Where wings off the street wing may start: past its stair and lift cores (back), past the lobby and the ground beside its door (forward).</summary>
            public int BackFrom => Core + Lift;
            public int ForwardFrom(int lobby) => lobby + MinWidth;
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

        /// <summary>A shape with the house's rooms dealt to its wings, and about how long each comes out, cells.</summary>
        sealed class Dealt
        {
            public HospitalMass Mass;
            public BriefRoom Court;
            public List<(BriefDepartment department, BriefRoom room)>[][] Groups;
            public float[] Lengths;
        }

        /// <summary>
        /// How well a room does without a window, in a loop's core: 2 — it wants none (stores, utilities, the nurses' post
        /// between the two corridors), 1 — it can (consulting rooms, offices), 0 — it stays on a facade (it needs the window or
        /// the depth, the level names it for something that does — a claim —, or the ambulances come to it: the emergency
        /// department's treatment rooms).
        /// </summary>
        static int Inner(BriefDepartment d, BriefRoom r)
        {
            if (r.Depth == DepthClass.Deep || r.Landmark != Landmark.None || r.Claim is not (BriefClaim.None or BriefClaim.ControlRoom or BriefClaim.Charging or BriefClaim.Prison)) return 0;
            if ((r.Needs & RoomNeeds.Window) != 0) return r.Type == RoomType.Office || (r.Type == RoomType.Infirmary && d.Unit != HospitalUnit.Emergency) ? 1 : 0;
            return 2;
        }

        /// <summary>About how long a room makes a wing with this many rows of inner rooms: its width over all its rows' depth (rounded up to whole cells).</summary>
        static float Estimate(BriefRoom r, int rows, Kit k)
        {
            int depth = k.S.Cells(DepthClass.Standard) + k.S.Cells(r.Depth == DepthClass.Deep ? DepthClass.Deep : DepthClass.Standard) + rows * k.CoreDepth;
            return Mathf.Max(k.MinWidth / (2f + rows), r.Area / (depth * Cell)) + 0.5f / (2f + rows);
        }

        /// <summary>What is fixed on a wing's sides, over all its rows: the street wing's lobby and cores, the beds' lift of the first wing off it.</summary>
        static float Start(int floor, int wing, int lobby, int rows, Kit k) => wing switch
        {
            0 => ((floor == 0 ? lobby : 0) + k.Core + k.Lift + rows * k.Corridor) / (2f + rows),
            1 => k.Lift / (2f + rows),
            _ => 0f,
        };

        /// <summary>
        /// The least each wing will be, whatever is on it (cells, about): the street wing long enough for the wings off it and the
        /// ground between them, a wing off it <see cref="StreetWingSettings.MinWingLength"/> (a forward one its longest, if less).
        /// </summary>
        static float[] Least(HospitalMass m, int lobby, Kit k)
        {
            var widths = new int[m.Wings];
            for (int w = 1; w < m.Wings; w++) widths[w] = k.Width(m, w);
            var least = new float[m.Wings];
            least[0] = m.Least(widths, k.BackFrom, k.ForwardFrom(lobby), k.MinWidth, k.Gap, k.Stairs);
            for (int w = 1; w < m.Wings; w++) least[w] = k.Shortest(m, w);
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
        /// <see cref="Least"/>, a forward wing's excess counted four times over), floor by floor until no floor changes (twelve passes at most); a cut inside a department costs
        /// <see cref="SplitCost"/> (a department runs on into the next wing only when that saves more); the ground floor's street
        /// wing always gets the first of its rooms (the lobby's department starts there). The top floor (of two or more) fills the
        /// wings in order, as far as the floors below make each long, so that what it leaves is one roof terrace per wing's far part.
        /// </summary>
        static Dealt Deal(List<List<BriefDepartment>> floors, HospitalMass mass, int lobby, BriefRoom court, Kit k)
        {
            int n = floors.Count, wings = mass.Wings;
            var least = Least(mass, lobby, k);
            var runs = new List<(BriefDepartment department, BriefRoom room)>[n];
            // the rooms' lengths summed up: by floor and rows of inner rooms, all of them over all the rows; and those that must
            // stand on a facade over a wing's two sides alone (a loop is as long as the longer of the two)
            var sums = new float[n][][];
            var facade = new float[n][];
            for (int f = 0; f < n; f++)
            {
                runs[f] = Run(floors[f], court);
                int count = runs[f].Count;
                sums[f] = new float[3][];
                for (int rows = 0; rows < 3; rows++)
                {
                    var sum = sums[f][rows] = new float[count + 1];
                    for (int i = 0; i < count; i++) sum[i + 1] = sum[i] + Estimate(runs[f][i].room, rows, k);
                }
                facade[f] = new float[count + 1];
                for (int i = 0; i < count; i++) facade[f][i + 1] = facade[f][i] + (Inner(runs[f][i].department, runs[f][i].room) == 0 ? Estimate(runs[f][i].room, 0, k) : 0f);
            }
            float Length(int f, int w, int from, int to)
            {
                if (w > 0 && from == to) return 0f;
                int rows = mass.Rows[w];
                float length = Start(f, w, lobby, rows, k) + sums[f][rows][to] - sums[f][rows][from];
                if (rows > 0) length = Mathf.Max(length, Start(f, w, lobby, 0, k) + facade[f][to] - facade[f][from]);
                return length + k.Stairs;
            }
            float Over(int w, float length) => mass.Forward[w] ? 4f * Mathf.Max(0f, length - k.Longest(mass, w)) : 0f;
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
                        if (sums[f][0][to] - sums[f][0][b] > SplitCost) break;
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
                            float length = Mathf.Max(others[w], Length(f, w, from, to));
                            sum += length + Over(w, length);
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
            if (lower < n)
            {
                var top = Lengths(n - 1, cuts[n - 1]);
                for (int w = 0; w < wings; w++) lengths[w] = Mathf.Max(lengths[w], top[w]);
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
            return new Dealt { Mass = mass, Court = court, Groups = groups, Lengths = lengths };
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
        /// Where the wings off the street wing stand along it (<see cref="HospitalMass.Places"/>), the street wing about
        /// as long as its estimate (<paramref name="lengths"/>) or as they need; their length comes later. Then where its lobby
        /// stands on it (<see cref="HospitalEntrance"/>), the visitors' lift across the corridor from it, and how far back the court's corridor runs.
        /// </summary>
        static void Place(BuildingPlan plan, HospitalMass mass, float[] lengths, int lobby, HospitalEntrance entrance, Kit k, bool court, System.Random rng)
        {
            var street = plan.Wings[0];
            street.Origin = Vector2Int.zero;
            var widths = new int[mass.Wings];
            for (int w = 1; w < mass.Wings; w++) widths[w] = plan.Wings[w].Width;
            int first = k.BackFrom, front = k.ForwardFrom(lobby); // (no corridor to a wing through the start's cores or the lobby)
            int length = Mathf.Max(Mathf.CeilToInt(lengths[0]), mass.Least(widths, first, front, k.MinWidth, k.Gap, k.Stairs));
            var at = mass.Places(widths, first, front, length - k.Stairs, k.Gap, rng); // (at the end: flush with the far stairs' inner side)
            for (int w = 1; w < mass.Wings; w++) plan.Wings[w].Origin = new Vector2Int(at[w], mass.Forward[w] ? 0 : street.Width);
            if (mass.Embraces) entrance = HospitalEntrance.Middle;
            if (entrance == HospitalEntrance.Middle) plan.LobbyAt = mass.LobbyAt(at, widths, lobby, k.MinWidth, length - k.Stairs, k.S.LobbySpread, rng);
            plan.Entrance = entrance == HospitalEntrance.Middle && plan.LobbyAt == 0 ? HospitalEntrance.Corner : entrance;
            plan.LiftAt = LiftAt(plan, plan.LobbyAt + lobby / 2, length - k.Stairs, k);
            if (!court) return;
            var (a, b) = Joined(plan);
            plan.BridgeAt = mass.Quad ? Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(lengths[a.Index], lengths[b.Index])) - k.Stairs - k.Corridor, k.Bridge, Mathf.Max(k.Bridge, Cells(k.S.QuadTo))) : k.Bridge;
            plan.Court = new WingSpace { Kind = WingSpaceKind.Court, Wing = -1, Side = 1 }; // (its rectangle once the wings' lengths are known)
        }

        /// <summary>
        /// Where the visitors' lift stands on the street wing's back side: beside the stair core when the lobby is at the
        /// start, else as near across from the lobby's <paramref name="middle"/> as the corridors to the wings back leave it, right
        /// against one of them or the core, or with room for a room between.
        /// </summary>
        static int LiftAt(BuildingPlan plan, int middle, int end, Kit k)
        {
            if (plan.LobbyAt == 0) return k.Core;
            bool Free(int at)
            {
                bool Clear(int from, int to) => // (a fixed place on the same side: flush with it, or a room's width off)
                    at == to || at >= to + k.MinWidth || at + k.Lift == from || at + k.Lift + k.MinWidth <= from;
                if (!Clear(0, k.Core) || !Clear(end, end + k.Stairs)) return false;
                foreach (var w in plan.Wings)
                    if (w.Index > 0 && w.Along.y > 0)
                        for (int c = 0; c < w.Corridors; c++)
                            if (!Clear(w.Origin.x + w.CorridorFrom(c), w.Origin.x + w.CorridorFrom(c) + w.CorridorWidth)) return false;
                return true;
            }
            int want = Mathf.Max(k.Core, middle - k.Lift / 2);
            for (int off = 0; off < end; off++)
            {
                if (Free(want - off)) return want - off;
                if (Free(want + off)) return want + off;
            }
            return k.Core;
        }

        /// <summary>Where the house wants its entrance, by the weights <see cref="StreetWingSettings.Entrances"/>.</summary>
        static HospitalEntrance Entrance(StreetWingSettings s, System.Random rng)
        {
            var w = s.Entrances;
            float roll = (float)rng.NextDouble() * (w.x + w.y + w.z);
            return roll < w.x ? HospitalEntrance.Corner : roll < w.x + w.y ? HospitalEntrance.Middle : HospitalEntrance.Gable;
        }

        /// <summary>
        /// The finished building moved so its cells start at 0 (a wing forward lay before it) and, when
        /// <paramref name="mirror"/>, turned over left to right.
        /// </summary>
        static void Settle(BuildingPlan plan, bool mirror)
        {
            var min = plan.Wings[0].Bounds.min;
            var max = plan.Wings[0].Bounds.max;
            foreach (var w in plan.Wings)
            {
                min = Vector2Int.Min(min, w.Bounds.min);
                max = Vector2Int.Max(max, w.Bounds.max);
            }
            plan.NX = max.x - min.x;
            plan.NZ = max.y - min.y;
            plan.Mirrored = mirror;
            foreach (var w in plan.Wings)
            {
                w.Origin -= min;
                if (!mirror) continue;
                w.Origin = new Vector2Int(plan.NX - w.Origin.x, w.Origin.y);
                w.Along = new Vector2Int(-w.Along.x, w.Along.y);
                w.Across = new Vector2Int(-w.Across.x, w.Across.y);
            }
            RectInt Moved(RectInt r)
            {
                r.position -= min;
                if (mirror) r.x = plan.NX - r.xMax;
                return r;
            }
            if (plan.Court != null) plan.Bridge = Moved(plan.Bridge);
            foreach (var floor in plan.Floors)
                foreach (var s in floor) s.Rect = Moved(s.Rect);
        }

        /// <summary>The street wing's least length: past the last wing back from it and its own far stairs.</summary>
        static int End(BuildingPlan plan)
        {
            int end = 0;
            for (int w = 1; w < plan.Wings.Count; w++) end = Mathf.Max(end, plan.Wings[w].Origin.x + plan.Wings[w].Width);
            return end;
        }

        /// <summary>The two wings back from the street wing the court lies between.</summary>
        static (BuildingWing a, BuildingWing b) Joined(BuildingPlan plan)
        {
            var backs = plan.Wings.FindAll(w => w.Index > 0 && w.Along.y > 0);
            return (backs[0], backs[1]);
        }

        /// <summary>The court: the open ground between two wings back, up to the corridor that joins them (<see cref="BuildingPlan.Bridge"/>).</summary>
        static void Court(BuildingPlan plan, Kit k)
        {
            var (a, b) = Joined(plan);
            int from = a.Origin.x + a.Width, back = plan.Wings[0].Width;
            plan.Court.Rect = new RectInt(from, back, b.Origin.x - from, plan.BridgeAt);
            plan.Bridge = new RectInt(from, back + plan.BridgeAt, b.Origin.x - from, k.Corridor);
        }

        // ---- laying the rooms -----------------------------------------------------------------------------------------

        /// <summary>One side of a wing on one floor: what is fixed on it (cores, the corridors through it) and the rooms laid along it.</summary>
        sealed class Side
        {
            public readonly int Depth;
            public readonly List<(int from, int to, WingSpaceKind kind)> Fixed = new();
            public readonly List<(BriefRoom room, BriefDepartment department, int from, int width)> Rooms = new();
            /// <summary>Where another wing stands against it: a room there has no window.</summary>
            public readonly List<(int from, int to)> Covered = new();
            public int End;
            public Side(int depth) { Depth = depth; }

            public bool Dark(int at, int width) => Covered.Exists(c => at >= c.from && at + width <= c.to);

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
        /// visitors' lift (back), the corridors through its sides to the wings off it (one to each of a loop's two; only one
        /// to a wing with nothing on this floor, <paramref name="bare"/>); the beds' lift of the first wing off it (back); below the
        /// top floor the corridor between the court's two wings through a side of each; a loop's
        /// crossings of its core: at the street wing's start, then every <see cref="StreetWingSettings.LoopCross"/> while the
        /// wing, about <paramref name="length"/> long, has room for two rooms past one.
        /// </summary>
        static void Block(BuildingPlan plan, BuildingWing wing, int floor, int lobby, int length, bool top, Kit k, Side[] sides, System.Func<int, bool> bare)
        {
            if (wing.Index == 0)
            {
                if (floor == 0) sides[0].Fix(plan.LobbyAt, plan.LobbyAt + lobby, WingSpaceKind.Lobby);
                sides[1].Fix(0, k.Core, WingSpaceKind.Stairs);
                sides[1].Fix(plan.LiftAt, plan.LiftAt + k.Lift, WingSpaceKind.Lift);
                for (int w = 1; w < plan.Wings.Count; w++)
                {
                    var other = plan.Wings[w];
                    sides[other.Along.y < 0 ? 0 : 1].Covered.Add((other.Origin.x, other.Origin.x + other.Width));
                    for (int c = 0; c < (bare(w) ? 1 : other.Corridors); c++)
                    {
                        int at = other.Origin.x + other.CorridorFrom(c);
                        sides[other.Along.y < 0 ? 0 : 1].Fix(at, at + other.CorridorWidth, WingSpaceKind.Corridor);
                    }
                }
            }
            else if (wing.Index == 1) sides[1].Fix(0, k.Lift, WingSpaceKind.Lift);
            if (plan.Court != null && !top)
            {
                var (a, b) = Joined(plan);
                if (wing == a) sides[1].Fix(plan.BridgeAt, plan.BridgeAt + k.Corridor, WingSpaceKind.Corridor);
                if (wing == b) sides[0].Fix(plan.BridgeAt, plan.BridgeAt + k.Corridor, WingSpaceKind.Corridor);
            }
            for (int side = 2; side < wing.Sides; side++)
            {
                if (wing.Index == 0) sides[side].Fix(0, k.Corridor, WingSpaceKind.Corridor);
                for (int at = k.Cross; at + k.Corridor + 2 * k.MinWidth <= length - k.Stairs; at += k.Cross + k.Corridor)
                    sides[side].Fix(at, at + k.Corridor, WingSpaceKind.Corridor);
            }
        }

        /// <summary>How much further along than its facades a loop's core takes the rooms that want no window, cells (8 m).</summary>
        const int CoreAhead = 16;

        /// <summary>How much further along the other side a room that needs a window goes rather than behind another wing, cells (8 m).</summary>
        const int WindowAhead = 16;

        /// <summary>
        /// A wing's share of a floor's rooms on its sides, as <see cref="Side.Fit"/> lets them, in their order — but where
        /// another wing stands against the side (<see cref="Side.Dark"/>) a room that needs a window lets the next one of its
        /// department that needs none go first, or goes to the other side when that is not much further along.
        /// </summary>
        static void Lay(List<(BriefDepartment department, BriefRoom room)> rooms, Side[] sides, Kit k)
        {
            int Width(BriefRoom r, Side side) => Mathf.Max(k.MinWidth, Mathf.CeilToInt(r.Area / (side.Depth * Cell) - 0.001f));
            int Reach(BriefRoom r, Side side) => side.Fit(Width(r, side)) + Width(r, side);
            bool deepBack = sides[1].Depth > sides[0].Depth;
            bool Dark(BriefRoom r, int side) => (r.Needs & RoomNeeds.Window) != 0 && sides[side].Dark(sides[side].Fit(Width(r, sides[side])), Width(r, sides[side]));
            int Facade(BriefRoom r, out bool only)
            {
                only = true;
                if (r.Depth == DepthClass.Deep && deepBack) return 1;
                if (deepBack && k.MinWidth * sides[1].Depth * Cell > r.MaxArea) return 0;
                only = false;
                return Reach(r, sides[0]) <= Reach(r, sides[1]) ? 0 : 1;
            }
            var left = new List<(BriefDepartment department, BriefRoom room)>(rooms);
            while (left.Count > 0)
            {
                int next = 0;
                int pick = Facade(left[0].room, out bool only);
                if (Dark(left[0].room, pick))
                {
                    int instead = left.FindIndex(x => x.department == left[0].department && x.room.Dead == left[0].room.Dead
                        && (x.room.Needs & RoomNeeds.Window) == 0 && Facade(x.room, out _) == pick);
                    if (instead >= 0) next = instead;
                    else if (!only && !Dark(left[0].room, 1 - pick) && Reach(left[0].room, sides[1 - pick]) <= Reach(left[0].room, sides[pick]) + WindowAhead) pick = 1 - pick;
                }
                var (d, r) = left[next];
                left.RemoveAt(next);
                int inner = next == 0 ? Inner(d, r) : 0; // (one let first stays on the side it was let onto)
                if (inner > 0 && sides.Length > 2)
                {
                    int core = sides.Length > 3 && Reach(r, sides[3]) < Reach(r, sides[2]) ? 3 : 2;
                    if (Reach(r, sides[core]) <= Reach(r, sides[pick]) + (inner == 2 ? CoreAhead : 0)) pick = core;
                }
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

        /// <summary>The shallowest a roof terrace is, cells (4 m).</summary>
        const int MinTerrace = 8;

        /// <summary>
        /// How far the top floor is built over each wing (<see cref="BuildingWing.TopLength"/>): over all the street wing (its far
        /// stairs are the top floor's second way down, far from the first), over a wing back as far as its rooms on it go, all
        /// of it where the terrace would be too shallow for a fire ladder's gap in its railing (<see cref="MinTerrace"/>). A house of one floor is all top.
        /// </summary>
        static void Tops(BuildingPlan plan, Side[][] top, Kit k)
        {
            var wings = plan.Wings;
            for (int w = wings.Count - 1; w >= 0; w--)
            {
                var wing = wings[w];
                int full = wing.Length - k.Stairs;
                if (top == null || w == 0) { wing.TopLength = full; continue; } // (the street wing's far stairs: the top floor's second way down)
                int end = 0;
                foreach (var side in top[w]) end = Mathf.Max(end, side.End);
                // (a loop is closed before the terrace: a last crossing past its core's rooms)
                for (int side = 2; end > 0 && side < wing.Sides; side++) end = Mathf.Max(end, top[w][side].End + k.Corridor);
                foreach (var side in top[w]) // (no fixed place cut by the terrace)
                    foreach (var (from, to, _) in side.Fixed)
                        if (from < end && to > end) end = to;
                wing.TopLength = full - end < MinTerrace ? full : end;
                if (wing.TopLength == full || end == 0) continue;
                for (int side = 2; side < wing.Sides; side++)
                    if (!top[w][side].Fixed.Exists(x => x.from < end && x.to > end - k.Corridor)) top[w][side].Fix(end - k.Corridor, end, WingSpaceKind.Corridor);
            }
        }

        /// <summary>
        /// The rooms of a side widened into what is left before the next fixed place or the side's
        /// <paramref name="end"/>: all of it where they can take it, past their biggest too (by
        /// <see cref="StreetWingSettings.Overgrow"/> at most: fewer, roomier rooms rather than more of them), else as much as
        /// leaves a filler room worth having (<see cref="Kit.Decent"/>).
        /// </summary>
        static void Stretch(Side side, int end, Kit k)
        {
            var rooms = side.Rooms;
            for (int i = 0; i < rooms.Count;)
            {
                int j = i + 1; // (rooms i to j − 1 stand wall to wall)
                while (j < rooms.Count && rooms[j].from == rooms[j - 1].from + rooms[j - 1].width) j++;
                int last = rooms[j - 1].from + rooms[j - 1].width, next = end;
                foreach (var (from, _, _) in side.Fixed) if (from >= last) next = Mathf.Min(next, from);
                var more = new int[j - i];
                float over = 1f;
                int Most(int r) => Mathf.FloorToInt(rooms[r].room.MaxArea * over / (side.Depth * Cell) + 0.001f) - rooms[r].width;
                int Can()
                {
                    int sum = 0;
                    for (int r = i; r < j; r++) sum += Mathf.Max(0, Most(r));
                    return sum;
                }
                int gap = next - last, can = Can();
                if (can < gap)
                {
                    over = Mathf.Max(1f, k.S.Overgrow);
                    can = Can();
                }
                if (can < gap) gap = Mathf.Clamp(gap - k.Decent, 0, can);
                for (; gap > 0; gap--)
                {
                    int pick = -1; // (a cell at a time to the room with the most left to grow for its size)
                    float best = 0f;
                    for (int r = i; r < j; r++)
                    {
                        float left = (Most(r) - more[r - i]) / (float)rooms[r].width;
                        if (left > best) { best = left; pick = r; }
                    }
                    more[pick - i]++;
                }
                int moved = 0;
                for (int r = i; r < j; r++)
                {
                    var (room, department, from, width) = rooms[r];
                    rooms[r] = (room, department, from + moved, width + more[r - i]);
                    moved += more[r - i];
                }
                i = j;
            }
        }

        /// <summary>
        /// A wing's spaces on one floor: its corridors and far stairs, then each side's fixed places, rooms and the fill between
        /// them — on the top floor up to <see cref="BuildingWing.TopLength"/>, the roof terrace past it.
        /// </summary>
        static void Spaces(BuildingWing wing, Side[] sides, BriefDepartment spare, bool top, List<WingSpace> spaces, Kit k)
        {
            int end = top ? wing.TopLength : wing.Length - k.Stairs;
            for (int c = 0; end > 0 && c < wing.Corridors; c++)
                spaces.Add(new WingSpace { Kind = WingSpaceKind.Corridor, Rect = wing.Rect(0, wing.CorridorFrom(c), end, wing.CorridorWidth), Wing = wing.Index, Side = 1 });
            spaces.Add(new WingSpace { Kind = WingSpaceKind.Stairs, Rect = wing.Rect(wing.Length - k.Stairs, 0, k.Stairs, wing.Width), Wing = wing.Index, Side = 1 });
            if (end < wing.Length - k.Stairs) spaces.Add(new WingSpace { Kind = WingSpaceKind.Terrace, Rect = wing.Terrace, Wing = wing.Index, Side = 1 });
            // (a side with no room of its own is filled as the wing's other sides are, a wing with none as the floor's last department)
            foreach (var side in sides) if (side.Rooms.Count > 0) { spare = side.Rooms[side.Rooms.Count - 1].department; break; }
            for (int s = 0; s < sides.Length; s++)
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
                        owner ??= spare;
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
                    Type = FillerType(owner.Unit, area, i + side + from / k.Filler, side >= 2), MinArea = area, Area = area, MaxArea = area,
                    Depth = depth >= k.S.Cells(DepthClass.Deep) ? DepthClass.Deep : depth >= k.S.Cells(DepthClass.Standard) ? DepthClass.Standard : DepthClass.Shallow,
                    Needs = RoomNeeds.Optional,
                };
                spaces.Add(new WingSpace { Kind = WingSpaceKind.Filler, Rect = wing.Rect(at, v, w, depth), Wing = wing.Index, Side = side, Room = room, Department = owner });
                at += w;
            }
        }

        /// <summary>
        /// What a filler room of a department is: a store when small, else a room of the department's own work, by turns along
        /// the side (<paramref name="turn"/>) so no two alike stand side by side; an inner one (a loop's core, no window) from
        /// the rooms that do without daylight: treatment, staff rooms, one store in five.
        /// </summary>
        static RoomType FillerType(HospitalUnit unit, float area, int turn, bool inner)
        {
            if (area < 14f) return RoomType.Storage;
            var kinds = inner ? s_Inner : unit switch
            {
                HospitalUnit.Ward or HospitalUnit.Emergency => s_Care,
                HospitalUnit.IntensiveCare or HospitalUnit.Theatres => s_Acute,
                HospitalUnit.Services => s_Staff,
                HospitalUnit.Admin or HospitalUnit.Labs => s_Desk,
                _ => s_Clinic,
            };
            return kinds[turn % kinds.Length];
        }

        static readonly RoomType[] s_Inner = { RoomType.Infirmary, RoomType.LockerRoom, RoomType.Meeting, RoomType.Storage, RoomType.Lounge };
        static readonly RoomType[] s_Care = { RoomType.Lounge, RoomType.Infirmary };
        static readonly RoomType[] s_Acute = { RoomType.Infirmary, RoomType.Lounge, RoomType.Office };
        static readonly RoomType[] s_Staff = { RoomType.Lounge, RoomType.LockerRoom, RoomType.Office };
        static readonly RoomType[] s_Desk = { RoomType.Office, RoomType.Meeting };
        static readonly RoomType[] s_Clinic = { RoomType.Infirmary, RoomType.Office };

        // ---- the doors to the street ----------------------------------------------------------------------------------

        /// <summary>
        /// The doors to the street on the ground floor: the lobby's in the street facade, the emergency department's in the
        /// facade of its first room that has one (a filler's, should none), the back of the house's in its last room's (its filler's, should every room of
        /// its own be inside or taken; else the last room on a facade that is not the emergency department's).
        /// </summary>
        static void Doors(BuildingPlan plan)
        {
            var ground = plan.Floors[0];
            foreach (var s in ground)
                if (s.Kind != WingSpaceKind.Lobby) continue;
                else if (plan.Entrance == HospitalEntrance.Gable)
                {
                    // the street runs along the wing's end: the door in the middle of the lobby's wall there
                    var w = plan.Wings[0];
                    plan.Doors.Add(new BuildingDoor { Cell = w.Rect(0, w.FrontDepth / 2, 1, 1).min, Out = -w.Along, Kind = StreetDoor.Main, Space = s });
                }
                else if (Facade(plan, s, out var cell, out var dir))
                    plan.Doors.Add(new BuildingDoor { Cell = cell, Out = dir, Kind = StreetDoor.Main, Space = s });
            WingSpace emergency = null, back = null, filler = null, ambulances = null, other = null;
            foreach (var s in ground)
            {
                // (no door from the street into a room the level needs: the storage room and the vault have one way in, the hatches' rooms are shut)
                if (s.Kind == WingSpaceKind.Filler && s.Department.Unit == HospitalUnit.Services && Facade(plan, s, out _, out _)) filler = s;
                if (s.Kind == WingSpaceKind.Filler && s.Department.Unit == HospitalUnit.Emergency && ambulances == null && Facade(plan, s, out _, out _)) ambulances = s;
                if (s.Kind != WingSpaceKind.Room || s.Room.Dead || s.Room.Claim != BriefClaim.None || !Facade(plan, s, out _, out _)) continue;
                if (s.Department.Unit == HospitalUnit.Emergency && emergency == null) emergency = s;
                if (s.Department.Unit == HospitalUnit.Services) back = s;
                else if (s.Department.Unit != HospitalUnit.Emergency) other = s;
            }
            emergency ??= ambulances;
            back ??= filler ?? other;
            foreach (var (s, kind) in new[] { (emergency, StreetDoor.Emergency), (back, StreetDoor.Plain) })
                if (s != null && Facade(plan, s, out var cell, out var dir))
                    plan.Doors.Add(new BuildingDoor { Cell = cell, Out = dir, Kind = kind, Space = s });
        }

        /// <summary>The least outer wall a street door goes into, cells (2.5 m: a narrow room's).</summary>
        const int DoorWall = 5;

        /// <summary>
        /// The middle of the longest stretch of a space's outer wall that gives onto the street (not onto another wing or the
        /// court); false: none a door fits in.
        /// </summary>
        static bool Facade(BuildingPlan plan, WingSpace s, out Vector2Int cell, out Vector2Int dir)
        {
            var wing = plan.Wings[s.Wing];
            dir = s.Side == 0 ? -wing.Across : wing.Across;
            var r = s.Rect;
            var along = wing.Along;
            // the cells of the space on its outer edge: the longest run of them with the street before it
            int n = Mathf.Abs(along.x) * r.width + Mathf.Abs(along.y) * r.height;
            var start = dir.x < 0 ? new Vector2Int(r.xMin, r.yMin) : dir.x > 0 ? new Vector2Int(r.xMax - 1, r.yMin)
                : dir.y < 0 ? new Vector2Int(r.xMin, r.yMin) : new Vector2Int(r.xMin, r.yMax - 1);
            var step = new Vector2Int(Mathf.Abs(along.x), Mathf.Abs(along.y));
            int from = 0, best = 0, bestFrom = 0;
            for (int i = 0; i <= n; i++)
            {
                var outside = start + step * i + dir;
                if (i < n && !plan.Inside(outside) && (plan.Court == null || !plan.Court.Rect.Contains(outside))) continue;
                if (i - from > best) { best = i - from; bestFrom = from; }
                from = i + 1;
            }
            cell = start + step * (bestFrom + best / 2);
            return best >= DoorWall;
        }
    }
}
