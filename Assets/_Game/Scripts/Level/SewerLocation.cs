using System;
using System.Collections.Generic;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The sewer between two houses (prefab Level/Sewer), assembled on every peer from the kit pieces by a
    /// <see cref="SewerPlan"/> (the same on every peer: the run's seed and the depth): a closed end, the stretch where
    /// the team's car waits under the hatch it came in through, a gate (opened with a lever on the far side), the stretch
    /// the house's exit drops into, and the hall where three tunnels lead on to the next houses (<see cref="Branches"/>:
    /// left, middle, right; the hall's shape and where its mouths are come from the plan too: <see cref="SewerHall"/>, built
    /// from the kit's tiles by <see cref="HallKits"/>). The team drives the car into a tunnel to choose it; tunnels that lead nowhere are barred.
    /// The road is a steel grate over the water. Nothing in it is networked except the car. If the run ends here, the
    /// water rises (<see cref="Flood"/>).
    /// </summary>
    public class SewerLocation : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static MetaProgress RunCamp => Run.Camp;

        public static SewerLocation Active { get; private set; }

        [Serializable]
        public class Branch
        {
            [Tooltip("The mouth of the tunnel: +X leads into it.")]
            public Transform Mouth;
            [Tooltip("Bars that close the tunnel when it leads nowhere.")]
            [SerializeField] internal GameObject Grate;
            [Tooltip("The panel over the mouth: where it leads.")]
            public MonoBehaviour Sign;
            [Tooltip("The sign's stand: a road sign's board on two posts down to the floor (shown with the sign).")]
            [SerializeField] internal GameObject Stand;
            [Tooltip("Lamps inside and the zone on the floor: shown only when the tunnel is open.")]
            public GameObject Lamp;
            [Tooltip("Bricks in the mouth when it leads nowhere (the bars stay behind them as the stop).")]
            [SerializeField] internal GameObject Plug;
        }

        [Header("Kit (Tools/Blender/sewer.py)")]
        [Tooltip("Straight 6 m segments, one per variant.")]
        [SerializeField] internal GameObject[] Segments;
        [SerializeField] internal GameObject Cap, Lamp, Barrel, Crate, Ladder, Manhole, Flooding;
        [Tooltip("The segment with the alcove beside the car: a ladder up a shaft to the lid of the house's floor (shut from below here).")]
        [SerializeField] internal GameObject Alcove;
        [Tooltip("The way to the house's exit hatch (SewerPlan.Passage): a segment with a doorway in its left wall, 1 m of the passage, its turn, the shaft's foot (its ladder: ShaftLadder).")]
        [SerializeField] internal GameObject DoorSegment, PassageStraight, PassageCorner, PassageEnd;
        [Serializable]
        public class HallKit
        {
            [Tooltip("A cell's groin vault (8 x 8 m), centred on the cell.")]
            public GameObject Vault;
            [Tooltip("A plain wall on a side of a cell (the frame of a side: SewerHall.Frame, +X out of the hall).")]
            public GameObject Wall;
            [Tooltip("A wall with a mouth of the branch's profile: a tunnel or a plug starts at its outer face.")]
            public GameObject Mouth;
            [Tooltip("The wall the sewer's tunnel comes in through, with its walkways and road running through it.")]
            public GameObject Entry;
            [Tooltip("A column at a corner of the cells (half in the wall on the hall's boundary).")]
            [SerializeField] internal GameObject Column;
            [Tooltip("A stone arch between two cells, column to column (spans its local Z).")]
            public GameObject Arch;
        }

        [Header("The hall (SewerHall; Tools/Blender/sewer.py kit_hall)")]
        [Tooltip("A cell's floor: the grate road over the water, its beams and the bed.")]
        [SerializeField] internal GameObject HallFloor;
        [Tooltip("The hall's pieces of each height (SewerHall.Springing): low, high.")]
        [SerializeField] internal HallKit[] HallKits = Array.Empty<HallKit>();
        [Tooltip("Bricks that fill a mouth of the hall leading nowhere this time.")]
        [SerializeField] internal GameObject Plug;
        [Tooltip("An invisible wall across the tunnel behind the car: the way back (where the car came from) is seen, not walked.")]
        [SerializeField] internal GameObject BackWall;
        [Tooltip("Where a branch opens into the kit's wide tunnel again: the drive on to the next house (DrivePath.ReducerX).")]
        [SerializeField] internal GameObject Reducer;
        [Tooltip("The endless tunnel of the drive (DriveTunnel), here after the reducer, in the basement its approach.")]
        [SerializeField] internal DriveTunnel Tunnel;

        /// <summary>The sewer stands this deep under the house: the next house goes up during the drive while the sewer is still there.</summary>
        public static readonly Vector3 Origin = new(0f, -60f, 0f);

        /// <summary>How many segments of the way back are seen behind the car (past the invisible wall), then the cap.</summary>
        public const int BackSegments = 7;
        [Tooltip("The gate across the tunnel: frame, shutter, lever (SewerGate).")]
        [SerializeField] internal SewerGate GatePrefab;
        [Tooltip("A tunnel leading on with its bars, the lights and the zone inside, the stop wall (SewerBranch).")]
        [SerializeField] internal SewerBranch BranchPrefab;
        [Tooltip("The route sign over a tunnel's mouth (UI.RouteSignView: it shows itself; here it is only put and switched).")]
        [SerializeField] internal MonoBehaviour SignPrefab;
        [Tooltip("The route sign's hanger (Tools/Blender/road_sign.py): origin on the floor under the board, its face to −Z like the panel's, two rods up to the tunnel's vault.")]
        [SerializeField] internal GameObject SignStandPrefab;
        [Tooltip("A building's place in the camp of survivors (the run's first sewer): CampStand.")]
        [SerializeField] internal CampStand CampStandPrefab;
        [Tooltip("A stall of the camp's barracks in a sewer under a house (M10): SewerStallView.")]
        [SerializeField] internal SewerStallView StallPrefab;
        [Tooltip("The camp's courier who takes a reactor part in a sewer under a house (M11): ReactorCourier.")]
        [SerializeField] internal ReactorCourier CourierPrefab;

        [Serializable]
        public class CampKit
        {
            [Tooltip("Each building on its plot with a stage per level (CampBuildingView), in CampBuilding's order: HR tent, food storehouse, barracks, reactor.")]
            public CampBuildingView[] Buildings = Array.Empty<CampBuildingView>();
            [Tooltip("The camp's other pieces, in CampPieceKind's order (small tent, big tent, canopy, fire barrel, garland, table, deck, garden, crates, barrels, cordon, campfire, chair, rack).")]
            public GameObject[] Pieces = Array.Empty<GameObject>();
            [Tooltip("The progress board (CampPlan.Board; UI.CampBoardView fills itself).")]
            public MonoBehaviour Board;
            [Tooltip("A person living down here: its body's collider (players do not walk through it) and its head's turn (Resident); the person (People.Make) goes under it.")]
            public Resident Person;
            [Tooltip("The camp's chief by the HR tent (CampChief): gives the team the camp's nearest goal.")]
            public CampChief Chief;
            [Tooltip("A newcomer's seat by the campfire (CampSeat): a keg with the player's name, one per seat (CampPlan.Seats).")]
            public CampSeat Seat;
        }

        [Header("The camp of survivors (the run's first sewer: CampPlan)")]
        [SerializeField] internal CampKit Camp = new();
        /// <summary>
        /// Where a tunnel's panel hangs, in its mouth's frame (+X into the tunnel): a little inside the tunnel, over the
        /// middle of the road, its face to the hall — high enough that the car's roof, roll bar and spot lamps pass under its
        /// board (the branch's vault: walls to 2.6, crown 3.8; SewerKitTests.TheRouteSignHangsInsideTheTunnelFromItsVault).
        /// </summary>
        public static readonly Vector3 SignSpot = new(1.5f, 2.75f, 0f);
        /// <summary>The branch tunnel's vault (sewer.py KIT_BRANCH): half width, wall height, rise of the elliptic arch.</summary>
        public const float BranchHalf = 2.3f, BranchWall = 2.6f, BranchRise = 1.2f;

        // built at run time by Build (not in the prefab)
        public Transform Water { get; private set; }
        public Branch[] Branches { get; private set; } = Array.Empty<Branch>();
        public SewerGate Gate { get; private set; }
        /// <summary>Where the team stands when it comes down, and where the car waits (world).</summary>
        [SerializeField] internal Pose[] Spawns = Array.Empty<Pose>();
        [SerializeField] internal Pose CarSpot;

        /// <summary>The car inside a tunnel this far past its mouth (and up to this deep) chooses it.</summary>
        public const float VoteFrom = 3.0f, VoteTo = 90f, VoteHalfWidth = 2.2f;
        /// <summary>The invisible wall in every tunnel, metres past its mouth (the tunnel itself goes on into the dark): far
        /// enough to drive off into the tunnel while the departure counts down.</summary>
        public const float StopAt = 95f;

        public SewerPlan Plan { get; private set; }

        /// <summary>
        /// The sewer of the house the team is in: it goes on from the basement's gate (the basement is its car's stretch, so
        /// those segments are left out) for as long as the house stands — the team goes down the exit hatch and back up as
        /// often as it likes. Not under a house: the sewer at the run's start (<see cref="Origin"/>, alone).
        /// </summary>
        public bool UnderHouse { get; private set; }

        /// <summary>Set at once after it is made, before it is built (nobody may take it for the sewer between houses meanwhile).</summary>
        public void MarkUnderHouse() => UnderHouse = true;

        /// <summary>Built whole (a piece a frame: its spawns and the gate are there only after the last).</summary>
        public bool Built { get; private set; }

        float m_WaterBase;
        float m_FloodStart = -1f;
        int m_Ways = -1;

        void Awake() => Active = this;

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        // ------------------------------------------------------------------ the drive on

        int m_DriveBranch = -1;
        DriveTunnel m_Drive;

        /// <summary>A tunnel's frame (its mouth: +X leads into it), or null.</summary>
        public Transform BranchFrame(int branch) => branch >= 0 && branch < Branches.Length ? Branches[branch].Mouth : null;

        /// <summary>
        /// The car drives on down tunnel <paramref name="branch"/> (<see cref="DrivePath"/>): its dark end goes, the reducer
        /// opens it into the kit's tunnel, which runs on round the car at <paramref name="x"/> (along the tunnel).
        /// </summary>
        public void FollowDrive(int branch, float x)
        {
            var mouth = BranchFrame(branch);
            if (mouth == null) return;
            if (m_DriveBranch != branch)
            {
                m_DriveBranch = branch;
                foreach (var t in mouth.GetComponentsInChildren<Transform>(true))
                    if (t.name == "DarkEnd") t.gameObject.SetActive(false);
                Put(Reducer, "Reducer", new Vector3(DrivePath.ReducerX, 0f, 0f), 0f, mouth);
                if (Tunnel != null)
                {
                    m_Drive = Instantiate(Tunnel, mouth);
                    m_Drive.transform.SetLocalPositionAndRotation(new Vector3(DrivePath.TunnelFrom, 0f, 0f), Quaternion.identity);
                    m_Drive.From = 0;
                }
                VisualStyles.Dress(mouth.gameObject);
            }
            if (m_Drive != null) m_Drive.Follow(x - DrivePath.TunnelFrom);
        }

        // ------------------------------------------------------------------ building

        GameObject Put(GameObject prefab, string name, Vector3 at, float yaw = 0f, Transform parent = null)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent != null ? parent : transform);
            go.name = name;
            go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        /// <summary>Assembles the sewer of this plan (every peer, the same plan → the same sewer).</summary>
        public void Build(SewerPlan plan)
        {
            foreach (var _ in BuildSteps(plan)) { }
        }

        /// <summary>The same a piece of the frame at a time (<see cref="FrameBudget"/>): under a house it goes up while the team plays.</summary>
        public IEnumerable<bool> BuildSteps(SewerPlan plan)
        {
            Plan = plan;
            Built = false;
            // the way the car came from: a long tunnel behind it, dimly lit, closed by an invisible wall where the sewer starts
            // (under a house that is the basement's: here only from its gate on)
            // (the camp's hall has no tunnel coming in: SewerHall.MakeCamp)
            bool behind = !UnderHouse && plan.Camp == null;
            if (behind) Put(BackWall, "BackWall", Vector3.zero);
            for (int i = 1; i <= BackSegments && behind; i++)
            {
                float bx = -i * SewerPlan.SegmentLength;
                if (Segments != null && Segments.Length > 0) Put(Segments[(i * 3 + plan.Segments.Count) % Segments.Length], $"BackSegment{i}", new Vector3(bx, 0f, 0f));
                bool near = plan.StartLights && i <= 3; // the spawn: the tunnel behind the car lit close by, then fading
                if ((i % 2 == 1 || near) && i < BackSegments)
                {
                    int side = near ? (i % 2 == 1 ? 1 : -1) : i % 4 == 1 ? 1 : -1;
                    var lamp = Put(Lamp, $"BackLamp{i}", new Vector3(bx + SewerPlan.SegmentLength / 2f, 2.3f, side * 3.55f), side > 0 ? 90f : -90f);
                    SewerLamp.Set(lamp, plan.LampColor, plan.LampIntensity * (near ? 0.9f - 0.15f * i : 0.45f), 11f); // fading into the distance
                }
            }
            if (behind) Put(Cap, "Cap", new Vector3(-BackSegments * SewerPlan.SegmentLength, 0f, 0f));
            for (int i = 0; i < plan.Segments.Count; i++)
            {
                var s = plan.Segments[i];
                if (UnderHouse && s.X < plan.GateX - 0.01f) continue; // the car's stretch: the basement
                if (FrameBudget.Over) yield return true;
                if (s.Alcove && Alcove != null) Put(Alcove, $"Segment{i}", new Vector3(s.X, 0f, 0f)); // its lid shut: no ladder to climb here
                else if (s.Door != 0 && DoorSegment != null) // the doorway to the exit's passage (the model's is in its left wall: turned round for the right)
                    Put(DoorSegment, $"Segment{i}", new Vector3(s.Door > 0 ? s.X : s.X + SewerPlan.SegmentLength, 0f, 0f), s.Door > 0 ? 0f : 180f);
                else if (Segments != null && Segments.Length > 0) Put(Segments[s.Variant % Segments.Length], $"Segment{i}", new Vector3(s.X, 0f, 0f));
                if (s.LampSide != 0)
                {
                    float boost = plan.StartLights ? SewerPlan.StartLampBoost : 1f;
                    // both walls: the second lamp a third of a segment along, so the two pools overlap instead of stacking
                    int lamps = s.LampBoth ? 2 : 1;
                    for (int k = 0; k < lamps; k++)
                    {
                        int side = k == 0 ? s.LampSide : -s.LampSide;
                        float along = s.X + SewerPlan.SegmentLength * (k == 0 ? 0.5f : 0.15f);
                        var lamp = Put(Lamp, k == 0 ? $"Lamp{i}" : $"Lamp{i}b", new Vector3(along, 2.3f, side * 3.55f), side > 0 ? 90f : -90f);
                        SewerLamp.Set(lamp, plan.LampColor, plan.LampIntensity * boost * (s.LampBroken ? 0.35f : 1f), plan.StartLights ? 15f : 13f);
                    }
                }
                foreach (var (x, side, barrel) in s.Junk)
                    Put(barrel ? Barrel : Crate, "Junk", new Vector3(x, 0.15f, side * (SewerPlan.WalkwayZ + 0.1f)), x * 47f);
            }

            CarSpot = new Pose(transform.TransformPoint(new Vector3(plan.CarX, 0.05f, plan.Camp != null ? 0f : -0.4f)), transform.rotation * Quaternion.Euler(0f, 90f, 0f)); // facing +X

            if (plan.GateX >= 0f && GatePrefab != null)
            {
                Gate = Instantiate(GatePrefab, transform);
                Gate.name = "Gate";
                Gate.transform.localPosition = new Vector3(plan.GateX, 0f, 0f);
                foreach (var use in Gate.GetComponentsInChildren<Interactable>()) use.Configure(0);
                PlaceLever(Gate);
            }

            // where the team stands when it comes down: at the exit's ladder (after a house), at the campfire (the camp: by
            // their seats, CampPlan.Seat)
            var spawns = new List<Pose>();
            for (int i = 0; i < (plan.Camp != null ? CampPlan.Seats : 4); i++)
            {
                if (plan.Camp != null)
                {
                    var (at, yaw) = plan.Camp.StandBy(i);
                    spawns.Add(new Pose(transform.TransformPoint(at), transform.rotation * Quaternion.Euler(0f, yaw, 0f)));
                    continue;
                }
                var from = new Vector3(plan.ExitLadderX + 0.8f + i * 0.7f, 0.2f, SewerPlan.WalkwayZ - 0.1f - (i % 2) * 0.5f);
                spawns.Add(new Pose(transform.TransformPoint(from), transform.rotation * Quaternion.Euler(0f, -90f, 0f))); // towards the gate
            }
            Spawns = spawns.ToArray();
            // the camp of survivors (the run's first sewer): its buildings' places
            if (CampStandPrefab != null)
                foreach (var (building, at, yaw) in plan.CampStands)
                {
                    var stand = Instantiate(CampStandPrefab, transform);
                    stand.name = $"Camp{building}";
                    stand.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                    stand.Setup(building);
                }
            // a stall of the camp's barracks (sewers under houses): whether it stands follows the camp (SewerStallView)
            if (plan.HasStall && StallPrefab != null)
            {
                var stall = Instantiate(StallPrefab, transform);
                stall.name = "Stall";
                stall.transform.SetLocalPositionAndRotation(plan.Stall.position, plan.Stall.rotation);
                stall.Setup(plan.RunSeed, plan.Depth, plan.StallRoll, plan.StallPick);
            }
            // the reactor's courier (sewers under houses): it waits while a part from an earlier house is about (ReactorCourier)
            if (plan.HasCourier && CourierPrefab != null)
            {
                var courier = Instantiate(CourierPrefab, transform);
                courier.name = "Courier";
                courier.transform.SetLocalPositionAndRotation(plan.Courier.position, plan.Courier.rotation);
                courier.Setup(plan.Depth);
            }
            if (plan.ExitLadderX >= 0f)
            {
                Put(Ladder, "ExitLadder", new Vector3(plan.ExitLadderX, 0.15f, 3.45f));
                Put(Manhole, "ExitManhole", new Vector3(plan.ExitLadderX, 4.15f, 3.2f));
            }
            yield return true;

            foreach (var step in BuildPassage(plan)) yield return step;

            // the hall: its cells (floor and vault), walls (plain, the way in, the mouths), columns, arches, lamps
            BuildHall(plan);
            yield return true;
            BuildCamp(plan);
            // the three tunnels at their mouths; the mouths no tunnel takes are bricked up
            var hub = new Vector3(plan.HubX, 0f, 0f);
            for (int m = 0; m < plan.Mouths.Length; m++)
                if (Array.IndexOf(plan.TunnelMouths, m) < 0 && Plug != null)
                    PutAt(Plug, $"Plug{m}", hub + plan.Mouths[m].position, plan.Mouths[m].rotation);
            Branches = new Branch[SewerBranches.Count];
            for (int i = 0; i < SewerBranches.Count; i++)
            {
                if (FrameBudget.Over) yield return true;
                var mouth = plan.Mouths[plan.TunnelMouths[i]];
                var at = hub + mouth.position;
                if (BranchPrefab == null) continue;
                var b = Instantiate(BranchPrefab, transform);
                b.name = $"Branch{i}";
                b.transform.localPosition = at; // +X leads into it
                b.transform.localRotation = mouth.rotation;
                foreach (var light in b.GetComponentsInChildren<Light>(true))
                    if (b.MouthLights == null || System.Array.IndexOf(b.MouthLights, light) < 0) light.intensity *= 0.45f; // the way on lies in the dark, its mouth is marked
                MonoBehaviour sign = null;
                GameObject stand = null;
                if (SignPrefab != null)
                {
                    sign = Instantiate(SignPrefab, transform);
                    sign.name = $"Sign{i}";
                    // hanging a little inside the tunnel over the road, framed by its arch as the car comes up to it, its face to
                    // the hall (a world-space canvas reads along its +Z: into the tunnel)
                    sign.transform.SetLocalPositionAndRotation(at + mouth.rotation * SignSpot, mouth.rotation * Quaternion.Euler(0f, 90f, 0f));
                    // a road sign: the panel is the face of a board hung on two rods from the vault, not a plate on the wall
                    if (SignStandPrefab != null)
                    {
                        stand = Instantiate(SignStandPrefab, transform);
                        stand.name = $"SignStand{i}";
                        stand.transform.SetLocalPositionAndRotation(at + mouth.rotation * new Vector3(SignSpot.x, 0f, SignSpot.z), sign.transform.localRotation);
                    }
                }
                Branches[i] = new Branch { Mouth = b.transform, Grate = b.Bars, Sign = sign, Stand = stand, Lamp = b.WhenOpen, Plug = b.Plug };
            }
            // the water that rises if the run ends here: under the whole sewer and the hall
            float z0 = Mathf.Min(-10f, plan.Hall.MinZ - 2f), z1 = Mathf.Max(10f, plan.Hall.MaxZ + 2f);
            var water = Put(Flooding, "FloodWater", new Vector3(plan.End / 2f, -0.6f, (z0 + z1) / 2f));
            if (water != null)
            {
                water.transform.localScale = new Vector3(plan.End + 40f, 1f, z1 - z0);
                Water = water.transform;
                m_WaterBase = Water.localPosition.y;
            }
            m_Ways = -1; // (the tunnels' bars and signs for the ways on: set again now that they are there)
            Built = true;
        }

        /// <summary>The passage's lamps on its wall every so many metres of a straight stretch.</summary>
        const float PassageLampEvery = 6f;

        /// <summary>
        /// The way from the doorway to the shaft under the house's exit hatch (<see cref="SewerPlan.Passage"/>): its straight
        /// stretches of the kit's 1 m pieces (the last ones stretched a little to fit), its turns, lamps along its wall, and the
        /// shaft's foot, whose ladder climbs to the hatch's lid in the house's floor (<see cref="ShaftLadder"/>, the lid's key
        /// <see cref="OpenKeys.ExitShaft"/>) — up and down like the basement's.
        /// </summary>
        IEnumerable<bool> BuildPassage(SewerPlan plan)
        {
            for (int i = 0; i < plan.Passage.Count; i++)
            {
                if (FrameBudget.Over) yield return true;
                var piece = plan.Passage[i];
                var rot = Quaternion.Euler(0f, piece.Yaw, 0f);
                var dir = rot * Vector3.right;
                switch (piece.Kind)
                {
                    case PassageKind.Straight:
                        int n = Mathf.Max(1, Mathf.RoundToInt(piece.Length));
                        float step = piece.Length / n;
                        for (int k = 0; k < n; k++)
                        {
                            var go = Put(PassageStraight, $"Passage{i}_{k}", piece.Position + dir * (step * k), piece.Yaw);
                            if (go != null) go.transform.localScale = new Vector3(step, 1f, 1f);
                        }
                        var wall = rot * Vector3.forward; // its left wall
                        for (float d = PassageLampEvery / 2f; d < piece.Length; d += PassageLampEvery)
                        {
                            var lamp = Put(Lamp, $"PassageLamp{i}", piece.Position + dir * d + wall * (SewerPlan.PassageHalf - 0.05f) + Vector3.up * 1.9f, SewerPlan.YawOf(-wall));
                            SewerLamp.Set(lamp, plan.LampColor, plan.LampIntensity * 0.5f, 7f);
                        }
                        break;
                    case PassageKind.Corner:
                        Put(PassageCorner, $"PassageCorner{i}", piece.Position, piece.Yaw);
                        break;
                    case PassageKind.End:
                        var end = Put(PassageEnd, "PassageEnd", piece.Position, piece.Yaw);
                        if (end == null || !end.TryGetComponent<ShaftLadder>(out var ladder)) break;
                        var o = end.transform;
                        var up = o.right; // into the shaft, towards its ladder
                        var hatch = transform.TransformPoint(new Vector3(plan.ExitHatch.x, Basement.Depth, plan.ExitHatch.y));
                        var foot = o.position + up * 0.3f + Vector3.up * 0.2f;
                        var column = o.position + up * (2f * SewerPlan.PassageHalf - 0.25f - 0.4f) + Vector3.up * 0.2f; // 0.4 m in front of the rungs
                        var top = new Vector3(column.x, hatch.y + 0.1f, column.z);
                        var off = hatch + up * (Basement.ShaftHalf + 0.55f) + Vector3.up * 0.05f;
                        ladder.Setup(new[] { foot, column, top, off }, hatch, OpenKeys.ExitShaft);
                        break;
                }
            }
        }

        GameObject PutAt(GameObject prefab, string name, Vector3 at, Quaternion rotation)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, transform);
            go.name = name;
            go.transform.SetLocalPositionAndRotation(at, rotation);
            return go;
        }

        /// <summary>The hall of the plan from the kit's tiles (SewerHall: hall-local from the plan's HubX).</summary>
        void BuildHall(SewerPlan plan)
        {
            var hall = plan.Hall;
            var hub = new Vector3(plan.HubX, 0f, 0f);
            var kit = HallKits != null && HallKits.Length > 0 ? HallKits[Mathf.Clamp(hall.Height, 0, HallKits.Length - 1)] : null;
            foreach (var c in hall.Ordered)
            {
                var at = hub + SewerHall.CellCentre(c);
                Put(HallFloor, $"HallFloor{c.x}_{c.y}", at);
                if (kit != null) Put(kit.Vault, $"HallVault{c.x}_{c.y}", at);
            }
            if (kit == null) return;
            foreach (var e in hall.Edges)
            {
                var piece = e.Kind switch { HallSide.Entry => kit.Entry, HallSide.Mouth => kit.Mouth, _ => kit.Wall };
                PutAt(piece, $"Hall{e.Kind}{e.Cell.x}_{e.Cell.y}_{e.Out.x}_{e.Out.y}", hub + e.Frame.position, e.Frame.rotation);
            }
            foreach (var v in hall.Columns) Put(kit.Column, $"HallColumn{v.x}_{v.y}", hub + SewerHall.Corner(v));
            for (int i = 0; i < hall.Arches.Count; i++) PutAt(kit.Arch, $"HallArch{i}", hub + hall.Arches[i].position, hall.Arches[i].rotation);
            for (int i = 0; i < hall.Lamps.Count; i++)
            {
                var lamp = PutAt(Lamp, $"HallLamp{i}", hub + hall.Lamps[i].position, hall.Lamps[i].rotation);
                bool camp = plan.Camp != null;
                SewerLamp.Set(lamp, plan.LampColor, plan.LampIntensity * (camp ? SewerPlan.CampLampBoost : 1f), camp ? SewerPlan.CampLampRange : 14f);
            }
        }

        // ------------------------------------------------------------------ the camp of survivors

        readonly List<CampBuildingView> m_CampBuildings = new();
        readonly List<(GameObject go, CampPiece piece)> m_CampPieces = new();
        readonly List<CampPerson> m_CampPeople = new();
        int m_CampKey = -1;

        /// <summary>A person of the camp put in the sewer, and its place and when it is there.</summary>
        sealed class CampPerson
        {
            public Resident Body { get; init; }
            public CampResident At { get; init; }
        }

        /// <summary>
        /// The camp in the run's first sewer (<see cref="SewerPlan.Camp"/>): every building with all its stages and every piece
        /// of every stage, all put now; which show follows the host's camp (<see cref="UpdateCamp"/>: on a client it may come a
        /// moment after the sewer is built).
        /// </summary>
        void BuildCamp(SewerPlan plan)
        {
            m_CampBuildings.Clear();
            m_CampPieces.Clear();
            m_CampPeople.Clear();
            m_CampKey = -1;
            if (plan.Camp == null || Camp == null) return;
            foreach (var (building, at, yaw) in plan.Camp.Buildings)
            {
                int i = (int)building;
                if (i >= Camp.Buildings.Length || Camp.Buildings[i] == null) continue;
                var view = Instantiate(Camp.Buildings[i], transform);
                view.name = $"Camp{building}Plot";
                view.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                m_CampBuildings.Add(view);
            }
            if (Camp.Board != null)
            {
                var board = Instantiate(Camp.Board, transform);
                board.name = "CampBoard";
                board.transform.SetLocalPositionAndRotation(plan.Camp.Board.position, plan.Camp.Board.rotation);
            }
            for (int n = 0; n < plan.Camp.Pieces.Count; n++)
            {
                var piece = plan.Camp.Pieces[n];
                int k = (int)piece.Kind;
                var go = k < Camp.Pieces.Length ? Put(Camp.Pieces[k], $"Camp{piece.Kind}{n}", piece.At, piece.Yaw) : null;
                if (go == null) continue;
                go.SetActive(false);
                m_CampPieces.Add((go, piece));
            }
            if (Camp.Chief != null)
            {
                var chief = Instantiate(Camp.Chief, transform);
                chief.name = "CampChief";
                chief.transform.SetLocalPositionAndRotation(plan.Camp.Chief.position, plan.Camp.Chief.rotation);
                chief.Setup();
            }
            // the seats round the campfire, one per player who comes (CampSeat shows its own)
            if (Camp.Seat != null)
                for (int i = 0; i < CampPlan.Seats; i++)
                {
                    var seat = Instantiate(Camp.Seat, transform);
                    seat.name = $"CampSeat{i}";
                    var (at, yaw) = plan.Camp.Seat(i);
                    seat.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                    seat.Setup(i);
                }
            // its people: the same every run (they live here), each a person of the character editor
            for (int n = 0; n < plan.Camp.Residents.Count; n++)
            {
                var at = plan.Camp.Residents[n];
                if (Camp.Person == null) break;
                var body = Instantiate(Camp.Person, transform);
                body.name = $"CampPerson{n}";
                body.transform.SetLocalPositionAndRotation(at.Pose.position, at.Pose.rotation);
                body.Dress(CampResidentRules.LookOf(n), n % PlayerLooks.Slots, at.Crouch, at.Seated, CampResidentRules.CarriesPack(n));
                body.gameObject.SetActive(false);
                m_CampPeople.Add(new CampPerson { Body = body, At = at });
            }
            // the camp is lived in: its own lights brighter than the prefabs' (the stalls under houses keep theirs)
            foreach (var light in transform.GetComponentsInChildren<Light>(true))
                if (light.GetComponentInParent<CampBuildingView>(true) != null || m_CampPieces.Exists(p => light.transform.IsChildOf(p.go.transform)))
                {
                    light.intensity *= SewerPlan.CampLightBoost;
                    light.range *= 1.25f;
                }
            UpdateCamp();
        }

        /// <summary>Shows each building's stage and the camp's stage from the host's camp, when they change.</summary>
        void UpdateCamp()
        {
            if (m_CampBuildings.Count == 0 && m_CampPieces.Count == 0 && m_CampPeople.Count == 0) return;
            var camp = InRun ? RunCamp : null;
            var rules = GameManager.CampRules;
            int key = MetaRules.CampStage(camp, rules);
            for (int i = 0; i < MetaProgress.BuildingCount; i++) key = key * 16 + Mathf.Min(MetaRules.Level((CampBuilding)i, camp, rules), 15);
            if (key == m_CampKey) return;
            m_CampKey = key;
            foreach (var view in m_CampBuildings) view.Show(MetaRules.Level(view.Building, camp, rules));
            int stage = MetaRules.CampStage(camp, rules);
            foreach (var (go, piece) in m_CampPieces) go.SetActive(piece.Shown(stage, b => MetaRules.Level(b, camp, rules)));
            foreach (var p in m_CampPeople)
                if (p.Body != null) p.Body.gameObject.SetActive(p.At.Shown(stage, b => MetaRules.Level(b, camp, rules)));
        }

        /// <summary>The lever's height on the wall and the stretch past the gate (exit side, +X) it may hang along.</summary>
        static readonly float[] LeverAlong = { 1.2f, 1.6f, 2.0f, 2.4f, 2.8f, 3.2f, 0.9f };
        const float LeverHeight = 1.25f;

        /// <summary>
        /// Hangs the gate's lever on the real face of the tunnel's wall on the exit's side: the segments differ (ribs at
        /// their joints, niches, pipes), so a fixed spot sank into the brick in some of them and E never reached it. A ray
        /// from the tunnel's axis finds the wall at a few heights; the first stretch where it is flat takes the lever, its
        /// back (the model's origin) on the brick.
        /// </summary>
        /// <summary>How far from the gate's axis the wall the lever hangs on may be, metres.</summary>
        const float LeverMinWall = 3.0f, LeverMaxWall = 6.5f;

        void PlaceLever(SewerGate gate)
        {
            var lever = gate.GetComponentInChildren<GateLever>();
            if (lever == null) return;
            Physics.SyncTransforms();
            var g = gate.transform;
            float side = Mathf.Sign(g.InverseTransformPoint(lever.transform.position).z);
            if (side == 0f) side = 1f;
            float Wall(float x, float y)
            {
                var from = g.TransformPoint(new Vector3(x, y, 0f));
                var dir = g.forward * side;
                var hits = Physics.RaycastAll(from, dir, 8f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                foreach (var h in hits)
                {
                    // the tunnel's own drawn wall only: invisible stops (the car's bounds, a tunnel's bars) are flat too
                    if (h.collider.transform.IsChildOf(g) || h.collider is not MeshCollider || !h.collider.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
                    if (h.distance < best) best = h.distance;
                }
                // a wall is beyond the walkway (z ±3.1 from the tunnel's axis): anything nearer stands in the tunnel
                return best >= LeverMinWall && best < LeverMaxWall ? best : -1f;
            }
            foreach (float x in LeverAlong)
            {
                float a = Wall(x, LeverHeight - 0.25f), b = Wall(x, LeverHeight), c = Wall(x, LeverHeight + 0.25f);
                float l = Wall(x - 0.2f, LeverHeight), r = Wall(x + 0.2f, LeverHeight);
                if (a < 0f || b < 0f || c < 0f || l < 0f || r < 0f) continue;
                float flat = Mathf.Max(Mathf.Abs(a - b), Mathf.Abs(c - b), Mathf.Abs(l - b), Mathf.Abs(r - b));
                if (flat > 0.03f) continue; // a rib, a niche, a pipe: further along
                lever.transform.localPosition = new Vector3(x, LeverHeight, side * (b - 0.005f));
                if (gate.LeverLight != null)
                {
                    // 0.6 m out of the wall and 0.9 m up, looking down at the handle
                    var at = g.TransformPoint(new Vector3(x, LeverHeight + 0.9f, side * (b - 0.6f)));
                    gate.LeverLight.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lever.transform.position - at));
                }
                return;
            }
            Debug.LogWarning("[Sewer] no flat wall for the gate's lever: left where the prefab has it");
        }

        // ------------------------------------------------------------------ queries

        public Vector3 SpawnFor(int slot) =>
            Spawns.Length > 0 ? Spawns[Mathf.Abs(slot) % Spawns.Length].position : transform.position + Vector3.up;

        public Quaternion SpawnRotation(int slot) =>
            Spawns.Length > 0 ? Spawns[Mathf.Abs(slot) % Spawns.Length].rotation : transform.rotation;

        /// <summary>The tunnel (0 left, 1 middle, 2 right) a point (the car) is in, or −1.</summary>
        public int BranchAt(Vector3 p)
        {
            for (int i = 0; i < Branches.Length; i++)
            {
                var m = Branches[i].Mouth;
                if (m == null) continue;
                var local = m.InverseTransformPoint(p);
                if (local.x >= VoteFrom && local.x <= VoteTo && Mathf.Abs(local.z) <= VoteHalfWidth && Mathf.Abs(local.y) < 2.5f) return i;
            }
            return -1;
        }

        /// <summary>Open as many tunnels as there are ways on (1–3); the others get their bars.</summary>
        public void ShowWays(int ways)
        {
            if (ways == m_Ways) return;
            m_Ways = ways;
            for (int i = 0; i < Branches.Length; i++)
            {
                bool open = SewerBranches.WayOf(i, ways) >= 0;
                var b = Branches[i];
                if (b.Grate != null) b.Grate.SetActive(!open);
                if (b.Plug != null) b.Plug.SetActive(!open); // a way that leads nowhere is bricked up: only the ways on show
                if (b.Sign != null) b.Sign.gameObject.SetActive(open);
                if (b.Stand != null) b.Stand.SetActive(open);
                if (b.Lamp != null) b.Lamp.SetActive(open);
            }
        }

        /// <summary>The run ends here: the water rises over the next seconds.</summary>
        public void Flood()
        {
            if (m_FloodStart < 0f) m_FloodStart = Time.time;
        }

        /// <summary>The water has risen (the run ended here): a new run builds the sewer afresh.</summary>
        public bool Flooded => m_FloodStart >= 0f;

        void Update()
        {
            UpdateCamp();
            if (Water == null || m_FloodStart < 0f) return;
            float t = Mathf.Clamp01((Time.time - m_FloodStart) / 6f);
            var p = Water.localPosition;
            Water.localPosition = new Vector3(p.x, m_WaterBase + Mathf.SmoothStep(0f, 2.6f, t), p.z);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = default;
        }
    }
}
