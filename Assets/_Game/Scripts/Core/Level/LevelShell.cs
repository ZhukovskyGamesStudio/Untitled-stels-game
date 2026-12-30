using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>One face of a wall piece that a room can see (exterior walls only on their inner side).</summary>
    public struct WallFace
    {
        /// <summary>Ends of the piece on the wall's centre line (at floor level of its floor).</summary>
        public Vector3 A, B;
        /// <summary>Height range above the floor: 0..WallHeight for a wall, DoorHeight..WallHeight for a lintel.</summary>
        public float Y0, Y1;
        /// <summary>Horizontal unit vector out of the face into the room.</summary>
        public Vector3 Normal { get; init; }
        public int Floor;
        public bool Exterior { get; init; }
        /// <summary>The end meets a corner post (decoration reaches into the room's corner), not an opening.</summary>
        public bool CornerA, CornerB;
        /// <summary>
        /// The end meets the next piece of a bent wall (a chamfer, an arc) at a shallow angle: decoration runs exactly to the
        /// joint, so the pieces of both meet instead of crossing.
        /// </summary>
        public bool JointA, JointB;
        /// <summary>
        /// The corner post at this end stands in the middle of a straight wall (another wall runs on behind it, a third
        /// meets them from the other side): this face and the next one share the post's face — half of it each.
        /// </summary>
        public bool StraightA, StraightB;
        /// <summary>
        /// The room the face looks into, plus one (0: not known — then <see cref="ArchitecturePlanner"/> probes the plan in
        /// front of it). Known from the cells the builder looked at for the wall's sides: probing again later missed the room
        /// of a short bent piece by a pocket, and it was dressed in the style's plain wall.
        /// </summary>
        public int RoomTag { get; init; }
        /// <summary>The room the face looks into (<see cref="RoomTag"/>), or −1.</summary>
        public int Room => RoomTag - 1;

        public Vector3 Along => (B - A).normalized;
        public float Length => (B - A).magnitude;
        /// <summary>A point on the face plane at the floor, at distance <paramref name="u"/> from <see cref="A"/>.</summary>
        public Vector3 At(float u) => A + Along * u + Normal * (LevelMetrics.WallThickness / 2f);
    }

    /// <summary>The walkable top of a floor slab (stair holes left out).</summary>
    public struct FloorRect
    {
        public Vector2 Min { get; init; }
        public Vector2 Max { get; init; } // x, z
        public float Y { get; init; }
        public int Floor;
    }

    /// <summary>A doorway or a vent in a wall.</summary>
    public struct WallOpening
    {
        /// <summary>Bottom centre of the opening on the wall's centre line.</summary>
        public Vector3 Center { get; init; }
        /// <summary>Unit vector along the wall.</summary>
        public Vector3 Along { get; init; }
        public float Width { get; init; }
        public float Height { get; init; }
        public bool Vent { get; init; }
        public bool Exterior { get; init; }
        /// <summary>A narrow slot with its own frame on both faces (Level/SqueezeFrame): no door trim of the style.</summary>
        public bool Squeeze { get; init; }
        /// <summary>The vault's round door or the lift's doorway: their own steel ring / portal, no trim, no reveals of the style.</summary>
        public bool Vault { get; init; }
        /// <summary>The doorway it is (index in <see cref="LevelLayout.Doorways"/>), −1 for an opening of no house.</summary>
        public int Doorway { get => m_DoorwayPlusOne - 1; init => m_DoorwayPlusOne = value + 1; }
        readonly int m_DoorwayPlusOne; // (a struct starts as zeros: none)
        public int Floor;
    }

    /// <summary>
    /// The surfaces of the built house, recorded by <see cref="LevelBuilder"/>: what a visual style can dress
    /// (trims, panels, finishes, ceiling beams) without touching the geometry the game plays on.
    /// </summary>
    public sealed class LevelShell
    {
        public readonly List<WallFace> Walls = new();
        /// <summary>
        /// The faces of the posts at the walls' ends, but where a wall goes on from them: the planner dresses what the walls'
        /// own faces leave bare (the joints of angled and round walls, free ends at open passages).
        /// </summary>
        public readonly List<WallFace> Posts = new();
        /// <summary>What is mounted on a wall over a doorway, under the ceiling: lamps, panels, signs. Nothing of the decor may cover it.</summary>
        public readonly List<WallSign> Signs = new();
        public readonly List<FloorRect> Floors = new();
        /// <summary>
        /// Ceiling boards with no floor over them (under the foot of a slope between storeys, <see cref="PlanRiser"/>):
        /// <see cref="FloorRect.Y"/> is where that floor's top would be — the ceiling finish goes under them as under a slab.
        /// </summary>
        public readonly List<FloorRect> Boards = new();
        /// <summary>Holes in the ceilings (the duct grates), each in the ceiling of its floor's rooms: no ceiling finish there.</summary>
        public readonly List<CeilingHole> CeilingHoles = new();

        /// <summary>The holes in the ceiling of a floor's rooms.</summary>
        public List<Rect> HolesOver(int floor)
        {
            var list = new List<Rect>();
            foreach (var h in CeilingHoles) if (h.Floor == floor) list.Add(h.Area);
            return list;
        }
        /// <summary>Holes knocked in a floor (the heavy hammer, <see cref="FloorHoles"/>): x/z in metres and the floor whose slab it is.</summary>
        public readonly List<(Rect hole, int floor)> FloorHoles = new();
        public readonly List<WallOpening> Openings = new();
        /// <summary>Where the electrical panels hang (<see cref="UtilityPlan.PanelSpots"/>), as the walls stood when the house was built; null until asked.</summary>
        internal List<(Vector3 at, Vector3 facing)> Panels;
        /// <summary>Renderers that are the wall itself (<see cref="AutoDoor.WallParts"/>): <see cref="StyleDecor"/> dresses them in the wall finish.</summary>
        public readonly List<MeshRenderer> WallParts = new();
        /// <summary>Window centres, yaws and widths (see <see cref="LevelGeometry.WindowSpots"/>).</summary>
        public readonly List<(Vector3 pos, float yaw, float width)> Windows = new();
        /// <summary>Furniture footprints for the map (x/z in metres, from the placed models).</summary>
        public readonly List<MapProp> Props = new();
    }

    /// <summary>A hole in the ceiling of a floor's rooms (x/z in metres).</summary>
    public struct CeilingHole
    {
        public int Floor;
        public Rect Area;
    }

    /// <summary>Something mounted over a doorway on both faces of its wall: its middle on the wall's centre line, half its size along the wall and up.</summary>
    public struct WallSign
    {
        public Vector3 Center, Along;
        public float HalfWidth { get; init; }
        public float HalfHeight { get; init; }
        public int Floor;
    }

    /// <summary>The footprint of a piece of furniture on the map.</summary>
    public struct MapProp
    {
        public int Floor;
        public PropKind Kind { get; init; }
        /// <summary>x = world x, y = world z.</summary>
        public Rect Area;
    }
}
