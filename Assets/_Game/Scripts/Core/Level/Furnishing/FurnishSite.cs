using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The house being furnished, shared by the furnisher's parts: the layout and its plan, the random stream, what stands
    /// on every floor and what must stay clear, the room being furnished right now, the groups the walkability check may
    /// take out again — and the parts themselves, so each can ask another (<see cref="FurnishWorker"/>).
    /// </summary>
    internal sealed class FurnishSite
    {
        public readonly LevelLayout Layout;
        public readonly HousePlan Plan;
        public readonly System.Random Rng;

        /// <summary>Per floor: placed footprints.</summary>
        public readonly RectGrid[] Taken;
        /// <summary>Per floor: must stay clear (doorways, stairs, the hatch).</summary>
        public readonly RectGrid[] KeepClear;
        /// <summary>Per floor: the footprints a walker has to go around (no rugs, nothing hung or standing on a top).</summary>
        public readonly RectGrid[] Solid;
        /// <summary>Per floor: the strip of floor in front of every window (built with the first room).</summary>
        public RectGrid[] Windows;

        // ------------------------------------------------------------------ the room being furnished

        /// <summary>Pieces of the room being furnished, by kind (see <see cref="PropBelonging.CapOf"/>).</summary>
        public readonly Dictionary<PropKind, int> RoomCounts = new();
        /// <summary><see cref="PropBelonging.CapOf"/> times this in the room being furnished.</summary>
        internal int CapScale = 1;
        /// <summary>A printer stands in this room already: at most one per room (they looked like a row of kiosks).</summary>
        internal bool HasPrinter;
        /// <summary>A fridge stands in this room already: every kitchen gets one, first thing along its walls.</summary>
        internal bool HasFridge;
        /// <summary>A table stands in this room already (a kitchen gets one: a small one if the big one did not fit).</summary>
        internal bool HasTable;
        /// <summary>How many times this room's wall passes have asked for its missing table (a hospital kitchen's: StaffFurnishing.KitchenWall).</summary>
        internal int TableTries;
        /// <summary>What the morgue being furnished is (<see cref="ClinicRooms.MorgueLayoutOf"/>).</summary>
        internal MorgueLayout MorgueKind;
        /// <summary>How many autopsy tables (the suite) or trolleys (the cold room) the row is being tried with: three, two, one.</summary>
        internal int MorgueTables = 1;
        /// <summary>What the pharmacy being furnished is (<see cref="ClinicRooms.PharmacyLayoutOf"/>), and whether a dispensary is the wooden one.</summary>
        internal PharmacyLayout PharmacyKind;
        internal bool PharmacyWood;
        /// <summary>How many shelf islands (the automated pharmacy) or rows of steel shelving (the stock room) are being tried: three, two, one.</summary>
        internal int PharmacyRows = 1;
        /// <summary>What the intensive care being furnished is (<see cref="ClinicRooms.IcuLayoutOf"/>).</summary>
        internal IcuLayout IcuKind;
        /// <summary>The intensive care being furnished has its bays: its island is the nurse station (not a free bed).</summary>
        internal bool IcuStation;
        /// <summary>What the archive being furnished is (<see cref="ClinicRooms.ArchiveLayoutOf"/>).</summary>
        internal ArchiveLayout ArchiveKind;
        /// <summary>An archive's walls are being lined (<see cref="WallFurnisher.LineArchive"/>): its walk spots stand further in from them.</summary>
        internal bool Lining;
        /// <summary>What the lab being furnished is (a hospital's; <see cref="ClinicRooms.LabLayoutOf"/>).</summary>
        internal LabLayout LabKind;
        /// <summary>What the office being furnished is (a hospital's; <see cref="HospitalPosts.PracticeOf"/>).</summary>
        internal Practice CurrentPractice;
        /// <summary>Whose the treatment room or office being furnished is (a hospital's; <see cref="HospitalPosts"/>).</summary>
        internal RoomPost Post;
        /// <summary>What the treatment room being furnished is (a general hospital's; <see cref="ClinicRooms.TreatmentKindOf"/>).</summary>
        internal TreatmentKind Treatment;
        /// <summary>A ward's bed bays may stand under a window (<see cref="AnchorPlacer"/>, Ward: only after the walls without one).</summary>
        internal bool BaysUnderWindows;
        /// <summary>What the lounge being furnished is (a hospital's; <see cref="ClinicRooms.LoungeOf"/>).</summary>
        internal ClinicLounge Lounge;
        /// <summary>The charging room being furnished got its generator.</summary>
        internal bool GeneratorPlaced;
        /// <summary>The room's free-standing group without its extras (<see cref="IslandPlacer"/>): the second try where the whole group does not fit.</summary>
        internal bool BareIsland;
        /// <summary>The lab being furnished got its rows of benches (<see cref="AnchorOption.LabRows"/>): no islands then.</summary>
        internal bool LabRowsPlaced;

        HospitalSpecialty? m_Specialty;

        /// <summary>What the house would be as a hospital (<see cref="ClinicRooms.SpecialtyOf"/>, by its seed): read only for a hospital's rooms.</summary>
        internal HospitalSpecialty SpecialtyBySeed => m_Specialty ??= ClinicRooms.SpecialtyOf(Layout.Seed);

        // ------------------------------------------------------------------ the groups (what the walkability check may take out)

        /// <summary>How many groups were committed.</summary>
        internal int GroupCount;
        /// <summary>The committer's footprints (one list for every try: read before it returns).</summary>
        public readonly List<Rect> CommitRects = new();
        /// <summary>The walk grid of the bare building (see <see cref="WalkGrid"/>), built on the first check.</summary>
        internal bool[] WalkFree;
        internal int[] WalkOwner;
        /// <summary>Per prop of the layout: the group it came with (−1: not removable).</summary>
        public readonly List<int> GroupOf = new();
        /// <summary>Per loot spot: the group it came with.</summary>
        public readonly List<int> ItemGroup = new();

        /// <summary>The ways up to vent grates (room → under the grate, the step's side; <see cref="DuctGrate.ClimbDir"/>).</summary>
        public readonly Dictionary<int, (Vector3 under, Vector3 side)> Climbs = new();

        // ------------------------------------------------------------------ the parts

        internal RoomInside Inside;
        internal PiecePlacer Placer;
        public OpeningSpace Openings;
        public WalkGuard Walker;
        internal WallFurnisher WallFill;
        internal CornerFurnisher CornerFill;
        internal ClimbPlacer Climber;
        internal AnchorPlacer Anchors;
        internal IslandPlacer IslandFill;
        public RoomFurnisher RoomFill;
        internal FurnishingBook Furnishings;
        internal FurnitureZoner Zoner;

        public FurnishSite(LevelLayout l, System.Random rng)
        {
            Layout = l;
            Plan = l.Plan;
            Rng = rng;
            Taken = new RectGrid[Plan.Floors];
            KeepClear = new RectGrid[Plan.Floors];
            Solid = new RectGrid[Plan.Floors];
            for (int f = 0; f < Plan.Floors; f++) { Taken[f] = new RectGrid(); KeepClear[f] = new RectGrid(); Solid[f] = new RectGrid(); }
        }

        /// <summary>The box between two points stays clear of furniture.</summary>
        public void Keep(int floor, Vector3 a, Vector3 b) =>
            KeepClear[floor].Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));

        /// <summary>The doorway and a step either side of it stay free (an open passage: the whole wall).</summary>
        public void KeepDoorway(Doorway d)
        {
            var along = d.Rotation * Vector3.right;
            var across = d.Rotation * Vector3.forward;
            float half = d.Width / 2f + 0.35f, depth = d.Kind == EdgeType.Open ? 1.0f : 1.35f;
            Keep(d.Floor, d.Position - along * half - across * depth, d.Position + along * half + across * depth);
        }

        /// <summary>The stairs' squares, the approach to the first step and the landing above stay clear.</summary>
        public void KeepStairs()
        {
            foreach (var s in Layout.Stairs)
            {
                var a = StairHoles.StairArea(s, 0f);
                var grown = new Rect(a.x, a.y, a.width, a.height);
                // the approach to the first step and the landing above (towards +u, the room side of the frame)
                var bottom = LevelLayout.StairEnds(s).bottom;
                grown = FurnishGeometry.Union(grown, new Rect(bottom.x - 1.1f, bottom.z - 1.1f, 2.2f, 2.2f));
                KeepClear[s.Floor].Add(FurnishGeometry.Grow(grown, 0.25f)); // a clock on the far side of the hall's wall is still "at the stair"
                if (s.Floor + 1 < Plan.Floors)
                {
                    var top = LevelLayout.StairEnds(s).top;
                    KeepClear[s.Floor + 1].Add(FurnishGeometry.Grow(FurnishGeometry.Union(a, new Rect(top.x - 1.1f, top.z - 1.1f, 2.2f, 2.2f)), 0.25f));
                }
            }
        }
    }
}
