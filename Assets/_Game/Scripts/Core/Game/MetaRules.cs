using System;
using Stealth.Audio;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>Tuning of the camp (MetaConfig): the buildings' thresholds, what their levels open, the reactor parts' distances.</summary>
    [Serializable]
    public class MetaSettings
    {
        [Header("Thresholds (all-time counters)")]
        [Tooltip("Houses the team must get through (drive on to the next one), in total over all runs, for each level of the crew room's rig. Every level opens one more class, in the order of ItemCatalog.ClassTools (screwdriver, keyboard, tablet).")]
        [SerializeField] internal int[] HrSteps = { 1, 3, 7 };
        [Tooltip("Items burned in the car's engine, in total over all runs, for each level of Supplies (the dispenser).")]
        [SerializeField] internal int[] StorehouseSteps = { 50, 150, 350, 750 };
        [Tooltip("People rescued (hostages freed), in total over all runs, for each level of the barracks. Every level opens one more kind of stall in the sewers (the draftsman, the collector, the third one).")]
        [SerializeField] internal int[] BarracksSteps = { 1, 3, 7 };

        [Tooltip("Big vaults opened (a house's main job), in total over all runs, for each level of the radio station. Every level opens one more radio, in the order of RadioKind; the first radio needs no station.")]
        [SerializeField] internal int[] RadioSteps = { 1, 2, 4, 7 };

        [Header("What the levels open")]
        [Tooltip("How many start items (ItemCatalog.StartItems, in their order: flashlight, medkit, coffee, finder, boots) each level of Supplies (the dispenser) opens, level 1 first.")]
        [SerializeField] internal int[] StartItemsByLevel = { 2, 3, 4, 5 };

        [Header("Sewer stalls (the barracks)")]
        [Tooltip("The chance a stall stands in the sewer under a house, for each level of the barracks (level 1 first); its kind is one of those the level has opened, all as likely.")]
        [SerializeField] internal float[] StallChance = { 0.4f, 0.5f, 0.6f };

        [Header("How lived-in the camp looks")]
        [Tooltip("The sum of every building's level the camp needs for each stage past the first (CampPlan: 0 — the bare bunker round the AI's core, then its eyes in the rooms, the kitchen, the long table, more racks and screens, the washroom open, the AI's cabinet and the map table).")]
        [SerializeField] internal int[] CampStages = { 2, 5, 9 };

        [Header("Reactor")]
        [Tooltip("Fuel the team must have spent on drives in one run before reactor part N lies in every house (until the courier takes it). One entry per part: their number is the reactor's levels. With the default trip prices (RunSettings.Quotas: 335, 450, 590… +225 a house) a team of one finds part 1 in house 4, part 2 in house 6, part 3 in house 8 (more players: sooner).")]
        [SerializeField] internal int[] PartDistances = { 1260, 3080, 5600 };
        [Tooltip("How fast a player walks with a reactor part in the backpack (a share of the usual speed).")]
        [Range(0.3f, 1f)] public float PartCarrySpeed = 0.75f;
    }

    /// <summary>The kinds of stall the barracks open in the sewers under the houses, one more per level.</summary>
    public enum SewerStall : byte
    {
        /// <summary>The draftsman: pick one of two blueprints, free.</summary>
        Draftsman,
        /// <summary>The collector: one item for two random ones a colour lower.</summary>
        Collector,
        /// <summary>Not designed yet.</summary>
        Third,
    }

    /// <summary>One line of the camp's progress board (<see cref="MetaRules.Board"/>).</summary>
    public struct BoardRow
    {
        public CampBuilding Building { get; init; }
        /// <summary>The building's level now (0: not built, shown as a question mark).</summary>
        public int Level { get; init; }
        /// <summary>The building's top level.</summary>
        public int MaxLevel { get; init; }
        /// <summary>The counter now.</summary>
        public int Have { get; init; }
        /// <summary>What the counter must reach for the next level (0 at the top).</summary>
        public int Target { get; init; }
        /// <summary>A level the board has not shown yet (the "new" sticker).</summary>
        public bool New { get; init; }

        public bool Built => Level > 0;
        public bool Done => Level >= MaxLevel;
    }

    /// <summary>
    /// The camp's rules: a building's level from its counter, the next step, what is open (classes, start items, sewer
    /// stalls), the board's lines, and which reactor part lies in the houses. Pure: the settings come as a parameter
    /// (none: the defaults from code).
    /// </summary>
    public static class MetaRules
    {
        static readonly MetaSettings Defaults = new();

        /// <summary>The thresholds of <paramref name="building"/>'s levels, level 1 first.</summary>
        public static int[] Steps(CampBuilding building, MetaSettings s = null)
        {
            s ??= Defaults;
            return building switch
            {
                CampBuilding.Hr => s.HrSteps,
                CampBuilding.Storehouse => s.StorehouseSteps,
                CampBuilding.Barracks => s.BarracksSteps,
                CampBuilding.Radio => s.RadioSteps,
                _ => PartSteps(s),
            } ?? Array.Empty<int>();
        }

        /// <summary>The reactor's thresholds: a level per part handed over.</summary>
        static int[] PartSteps(MetaSettings s)
        {
            int parts = s.PartDistances?.Length ?? 0;
            var known = s_PartSteps; // (asked many times a frame by the camp's stands: made once; one read — a house may be generated on another thread)
            if (known.Length == parts) return known;
            var steps = new int[parts];
            for (int i = 0; i < parts; i++) steps[i] = i + 1;
            return s_PartSteps = steps;
        }

        // survives Play: 1…n for the last part count asked, the same whatever the Play (read only by the callers)
        static int[] s_PartSteps = Array.Empty<int>();

        /// <summary>The top level of <paramref name="building"/>.</summary>
        public static int MaxLevel(CampBuilding building, MetaSettings s = null) => Steps(building, s).Length;

        /// <summary>The level a counter of <paramref name="count"/> gives <paramref name="building"/>.</summary>
        public static int Level(CampBuilding building, int count, MetaSettings s = null)
        {
            var steps = Steps(building, s);
            int level = 0;
            while (level < steps.Length && count >= steps[level]) level++;
            return level;
        }

        /// <summary>The level of <paramref name="building"/> now.</summary>
        public static int Level(CampBuilding building, MetaProgress progress, MetaSettings s = null) =>
            progress == null ? 0 : Level(building, progress.Count(building), s);

        /// <summary>What the counter must reach for the next level (0: the top is reached).</summary>
        public static int NextTarget(CampBuilding building, int count, MetaSettings s = null)
        {
            var steps = Steps(building, s);
            int level = Level(building, count, s);
            return level < steps.Length ? steps[level] : 0;
        }

        /// <summary>The sum of every building's level: how lived-in the camp looks.</summary>
        public static int TotalLevel(MetaProgress progress, MetaSettings s = null)
        {
            int total = 0;
            for (int i = 0; i < MetaProgress.BuildingCount; i++) total += Level((CampBuilding)i, progress, s);
            return total;
        }

        /// <summary>How lived-in the camp is (its stage, 0..<c>CampStages.Length</c>): from the sum of every building's level.</summary>
        public static int CampStage(MetaProgress progress, MetaSettings s = null)
        {
            s ??= Defaults;
            int total = TotalLevel(progress, s), stage = 0;
            var steps = s.CampStages ?? Array.Empty<int>();
            while (stage < steps.Length && total >= steps[stage]) stage++;
            return stage;
        }

        /// <summary>How many classes (from the front of <see cref="ItemCatalog.ClassTools"/>) the crew room's rig opens.</summary>
        public static int OpenClasses(MetaProgress progress, MetaSettings s = null) =>
            Mathf.Min(Level(CampBuilding.Hr, progress, s), ItemCatalog.ClassTools.Length);

        /// <summary>Is class <paramref name="index"/> (in <see cref="ItemCatalog.ClassTools"/>) open.</summary>
        public static bool ClassOpen(int index, MetaProgress progress, MetaSettings s = null) =>
            index >= 0 && index < OpenClasses(progress, s);

        /// <summary>How many start items (from the front of <see cref="ItemCatalog.StartItems"/>) Supplies (the dispenser) opens.</summary>
        public static int OpenStartItems(MetaProgress progress, MetaSettings s = null)
        {
            s ??= Defaults;
            int level = Level(CampBuilding.Storehouse, progress, s);
            if (level <= 0 || s.StartItemsByLevel == null || s.StartItemsByLevel.Length == 0) return 0;
            int count = s.StartItemsByLevel[Mathf.Min(level, s.StartItemsByLevel.Length) - 1];
            return Mathf.Clamp(count, 0, ItemCatalog.StartItems.Length);
        }

        /// <summary>Is start item <paramref name="index"/> (in <see cref="ItemCatalog.StartItems"/>) open.</summary>
        public static bool StartItemOpen(int index, MetaProgress progress, MetaSettings s = null) =>
            index >= 0 && index < OpenStartItems(progress, s);

        /// <summary>No class or start item picked (<see cref="Player.PlayerController.LoadoutClass"/>/<c>LoadoutItem</c>).</summary>
        public const int NoPick = -1;

        /// <summary>A pick as a nibble on the wire: 0..14, <see cref="NoPick"/> as 15.</summary>
        public static int PackPick(int pick) => pick < 0 || pick > 14 ? 15 : pick;

        /// <summary>A pick from its nibble (15: <see cref="NoPick"/>).</summary>
        public static int UnpackPick(int nibble) => (nibble & 15) == 15 ? NoPick : nibble & 15;

        /// <summary>The building where a player picks something (the crew room's rig: a class, Supplies (the dispenser): a start item, the radio station: a radio), or false.</summary>
        public static bool PicksAt(CampBuilding building) => building is CampBuilding.Hr or CampBuilding.Storehouse or CampBuilding.Radio;

        /// <summary>A building whose stand opens a sheet: those that pick, and the barracks (the stalls they have opened, to see).</summary>
        public static bool HasSheet(CampBuilding building) => PicksAt(building) || building == CampBuilding.Barracks;

        /// <summary>How many kinds of stall the barracks can open (<see cref="SewerStall"/>).</summary>
        public const int StallKinds = 3;

        /// <summary>How many things <paramref name="building"/> picks from, open or not (the classes, the start items, the radios; 0 elsewhere).</summary>
        public static int PickCount(CampBuilding building) => building switch
        {
            CampBuilding.Hr => ItemCatalog.ClassTools.Length,
            CampBuilding.Storehouse => ItemCatalog.StartItems.Length,
            CampBuilding.Radio => RadioRules.Count,
            _ => 0,
        };

        /// <summary>
        /// May <paramref name="pick"/> be taken at <paramref name="building"/> now: <see cref="NoPick"/> (taking nothing) always —
        /// but a radio, which everybody carries —, else only what the building's level has opened.
        /// </summary>
        public static bool PickOpen(CampBuilding building, int pick, MetaProgress progress, MetaSettings s = null)
        {
            if (!PicksAt(building)) return false;
            if (building == CampBuilding.Radio) return pick >= 0 && pick < RadioRules.OpenAt(Level(CampBuilding.Radio, progress, s));
            if (pick == NoPick) return true;
            return building == CampBuilding.Hr ? ClassOpen(pick, progress, s) : StartItemOpen(pick, progress, s);
        }

        /// <summary>Has the barracks opened <paramref name="stall"/> (one kind per level, in the enum's order).</summary>
        public static bool StallOpen(SewerStall stall, MetaProgress progress, MetaSettings s = null) =>
            (int)stall < Level(CampBuilding.Barracks, progress, s);

        /// <summary>
        /// The kind of stall standing in a sewer under a house (-1: none): with the plan's rolls (<paramref name="roll"/>,
        /// <paramref name="pick"/> in 0..1), one of the kinds the barracks have opened, at the chance of their level.
        /// </summary>
        public static int StallHere(float roll, float pick, MetaProgress progress, MetaSettings s = null)
        {
            s ??= Defaults;
            int open = Mathf.Min(Level(CampBuilding.Barracks, progress, s), (int)SewerStall.Third + 1);
            if (open <= 0 || s.StallChance == null || s.StallChance.Length == 0) return -1;
            float chance = s.StallChance[Mathf.Min(open, s.StallChance.Length) - 1];
            if (roll >= chance) return -1;
            return Mathf.Clamp((int)(pick * open), 0, open - 1);
        }

        /// <summary>
        /// The reactor part that lies in every house now (its index), or -1: the next part not handed over yet, once the run
        /// has spent its distance on drives — and only while no copy of it is about already (<paramref name="partAbout"/>:
        /// in a backpack, the car, the mule's box or a house).
        /// </summary>
        public static int PartToSpawn(MetaProgress progress, int runFuelSpent, bool partAbout, MetaSettings s = null)
        {
            s ??= Defaults;
            if (partAbout || s.PartDistances == null) return -1;
            int next = progress == null ? 0 : progress.Count(CampBuilding.Reactor);
            if (next < 0 || next >= s.PartDistances.Length) return -1;
            return runFuelSpent >= s.PartDistances[next] ? next : -1;
        }

        /// <summary>
        /// Whether the courier waits in the sewer under house <paramref name="depth"/> for the reactor part that first lay in
        /// house <paramref name="partHouse"/> (-1: none about): only under a later house — the part must ride the car there.
        /// </summary>
        public static bool CourierHere(int partHouse, int depth) => partHouse >= 0 && depth > partHouse;

        /// <summary>The counter that gives <paramref name="building"/> exactly <paramref name="level"/> (0: none; past the top: the top's).</summary>
        public static int CountFor(CampBuilding building, int level, MetaSettings s = null)
        {
            var steps = Steps(building, s);
            if (level <= 0 || steps.Length == 0) return 0;
            return steps[Mathf.Min(level, steps.Length) - 1];
        }

        /// <summary>How many buildings have a level the board has not shown yet (its «new» stickers).</summary>
        public static int NewCount(MetaProgress progress, MetaSettings s = null)
        {
            if (progress == null) return 0;
            int n = 0;
            for (int i = 0; i < MetaProgress.BuildingCount; i++)
                if (Level((CampBuilding)i, progress, s) > progress.Seen((CampBuilding)i)) n++;
            return n;
        }

        /// <summary>The table key of a building's name (<c>camp.hr</c>, <c>camp.storehouse</c>…).</summary>
        public static string NameKey(CampBuilding building) => "camp." + building.ToString().ToLowerInvariant();

        /// <summary>The table key (plural: <c>.one/.few/.many</c>, <c>{0}</c> the target) of what grows a building: «Get through 3 houses».</summary>
        public static string GoalKey(CampBuilding building) => "camp.goal." + building.ToString().ToLowerInvariant();

        /// <summary>
        /// The errand the camp's chief gives (<c>CampChief</c>): the camp's nearest goal not reached yet — the building whose
        /// next level is least of its step away (what is left of the counter's way from the level before to the next one),
        /// the earlier building in <see cref="CampBuilding"/>'s order on a tie — and the counter its next level needs.
        /// (-1, 0): everything is built.
        /// </summary>
        public static (int building, int target) ChiefErrand(MetaProgress progress, MetaSettings s = null)
        {
            int best = -1, bestTarget = 0;
            float bestLeft = float.MaxValue;
            for (int i = 0; i < MetaProgress.BuildingCount; i++)
            {
                var b = (CampBuilding)i;
                int have = progress?.Count(b) ?? 0;
                int target = NextTarget(b, have, s);
                if (target <= 0) continue;
                int from = CountFor(b, Level(b, have, s), s);
                float left = (target - have) / (float)Mathf.Max(1, target - from);
                if (left < bestLeft - 1e-4f) (best, bestTarget, bestLeft) = (i, target, left);
            }
            return (best, bestTarget);
        }

        /// <summary>Is the chief's errand at <paramref name="building"/> (-1: none) done: its counter reached <paramref name="target"/>.</summary>
        public static bool ErrandDone(MetaProgress progress, int building, int target) =>
            building < 0 || building >= MetaProgress.BuildingCount || (progress?.Count((CampBuilding)building) ?? 0) >= target;

        /// <summary>The table key (<c>{0}</c> the counter, <c>{1}</c> the target) of the chief's errand line: «Исследовать район 0/1».</summary>
        public static string ErrandKey(CampBuilding building) => "camp.errand." + building.ToString().ToLowerInvariant();

        /// <summary>The table key of a kind of sewer stall's name.</summary>
        public static string StallKey(SewerStall stall) => "camp.stall." + stall.ToString().ToLowerInvariant();

        /// <summary>
        /// The table keys of what <paramref name="building"/> has opened so far, in order: the crew room's rig's classes, the food
        /// storehouse's start items, the barracks' stalls, the radio station's radios (not the one everybody has); none for the reactor (the board counts its parts).
        /// </summary>
        public static System.Collections.Generic.List<string> OpenKeys(CampBuilding building, MetaProgress progress, MetaSettings s = null)
        {
            var keys = new System.Collections.Generic.List<string>();
            switch (building)
            {
                case CampBuilding.Hr:
                    for (int i = 0; i < OpenClasses(progress, s); i++) keys.Add($"start.class.{i}");
                    break;
                case CampBuilding.Storehouse:
                    for (int i = 0; i < OpenStartItems(progress, s); i++) keys.Add(ItemCatalog.NameKey(ItemCatalog.StartItems[i]));
                    break;
                case CampBuilding.Barracks:
                    for (int i = 0; i < Level(CampBuilding.Barracks, progress, s) && i <= (int)SewerStall.Third; i++) keys.Add(StallKey((SewerStall)i));
                    break;
                case CampBuilding.Radio:
                    for (int i = 1; i < RadioRules.OpenAt(Level(CampBuilding.Radio, progress, s)); i++) keys.Add(RadioRules.NameKey((RadioKind)i));
                    break;
            }
            return keys;
        }

        /// <summary>The board's lines, one per building in the enum's order.</summary>
        public static BoardRow[] Board(MetaProgress progress, MetaSettings s = null)
        {
            var rows = new BoardRow[MetaProgress.BuildingCount];
            for (int i = 0; i < rows.Length; i++)
            {
                var b = (CampBuilding)i;
                int have = progress?.Count(b) ?? 0;
                int level = Level(b, have, s);
                rows[i] = new BoardRow
                {
                    Building = b,
                    Level = level,
                    MaxLevel = MaxLevel(b, s),
                    Have = have,
                    Target = NextTarget(b, have, s),
                    New = progress != null && level > progress.Seen(b),
                };
            }
            return rows;
        }

        /// <summary>The board has shown everything that is new: every building's seen level up to its level now.</summary>
        public static void MarkAllSeen(MetaProgress progress, MetaSettings s = null)
        {
            if (progress == null) return;
            for (int i = 0; i < MetaProgress.BuildingCount; i++)
            {
                var b = (CampBuilding)i;
                progress.MarkSeen(b, Level(b, progress, s));
            }
        }
    }
}
