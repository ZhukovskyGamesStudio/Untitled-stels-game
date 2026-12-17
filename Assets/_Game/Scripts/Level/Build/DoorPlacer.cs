using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The doors of the house: the inner doors of the layout (their kind, way, hinges and locks, the storage room's exit
    /// button, the vault's panel and consoles), the outer doors and the lift's doors in the walls, the signs over doorways.
    /// </summary>
    public sealed class DoorPlacer : SiteBuilder
    {
        public DoorPlacer(BuildSite site) : base(site) { }

        int m_OuterDoors;

        /// <summary>
        /// Over the doorways, between their trim and the ceiling: the storage room's lit sign and the vault's plate of lamps
        /// (the middle's height over the floor, half the size; AssetBuilder builds them to these).
        /// </summary>
        public static readonly WallSign StorageSign = new() { Center = new Vector3(0f, LevelMetrics.WallHeight - 0.15f, 0f), HalfWidth = 0.55f, HalfHeight = 0.13f };

        public static readonly WallSign VaultSign = new() { Center = new Vector3(0f, LevelMetrics.WallHeight - 0.13f, 0f), HalfWidth = 0.37f, HalfHeight = 0.1f };

        /// <summary>An outer door (the street's, a balcony's): its spot comes after the inner doors', in the order they are built.</summary>
        internal void OuterDoor(GameObject go)
        {
            if (go != null && go.TryGetComponent<AutoDoor>(out var door)) door.Spot = Layout.AutoDoors.Count + m_OuterDoors++;
        }

        /// <summary>The doorway (index in <see cref="LevelLayout.Doorways"/>) whose opening is at <paramref name="at"/> on this floor.</summary>
        internal int DoorwayIndex(Vector3 at)
        {
            for (int i = 0; i < Layout.Doorways.Count; i++)
            {
                var d = Layout.Doorways[i];
                if (d.Floor == CurrentFloor && new Vector2(d.Position.x - at.x, d.Position.z - at.z).sqrMagnitude < 0.01f) return i;
            }
            return -1;
        }

        /// <summary>
        /// The number of the flat a door opens (its rooms' flat, counted from 1 on the ground floor up, as on a real block's
        /// doors), or empty for any other door.
        /// </summary>
        internal static string FlatNumber(LevelLayout l, int door)
        {
            var d = DoorRules.DoorwayAt(l, l.AutoDoors[door].position);
            foreach (int id in new[] { d.RoomA, d.RoomB })
                if (id >= 0 && l.Plan.Rooms[id].Flat >= 0) return (l.Plan.Rooms[id].Flat + 1).ToString();
            return "";
        }

        /// <summary>
        /// An exit sign goes only over the doorways on the way out, as in a real building: into a stairwell (the evacuation
        /// route) and from the lobby onto the corridors leading to the street door — not over every room's door.
        /// </summary>
        internal bool OnEscapeRoute(PlanWall w)
        {
            RoomType? Type(int id) => id >= 0 && id < Plan.Rooms.Count ? Plan.Rooms[id].Type : null;
            var a = Type(w.RoomA);
            var b = Type(w.RoomB);
            if (a == RoomType.Hall || b == RoomType.Hall) return true;
            return (a == RoomType.Lobby && b == RoomType.Corridor) || (b == RoomType.Lobby && a == RoomType.Corridor);
        }

        /// <summary>
        /// A lift's doors on this floor's landing (+Z out onto the landing, the room's side of the wall) and, on the ground
        /// floor, the cab in the well behind them (+Z towards the landings).
        /// </summary>
        internal void PlaceLiftDoor(Vector3 mid, Vector3 along, List<Vector3> inner)
        {
            var landing = inner.Count > 0 ? inner[0] : Quaternion.Euler(0f, -90f, 0f) * along;
            var lifts = Layout.Lifts;
            var behind = new Vector2(mid.x - landing.x, mid.z - landing.z);
            int lift = 0;
            while (lift < lifts.Count && !lifts[lift].Area.Contains(behind)) lift++;
            if (lift == lifts.Count) return;
            if (Art.LiftDoor != null)
                Place(Art.LiftDoor, $"LiftDoor{lift}_{CurrentFloor}", mid, Quaternion.LookRotation(landing)).GetComponent<LiftDoor>()?.Configure(lift, CurrentFloor);
            if (CurrentFloor != Layout.Ground || Art.LiftCab == null) return; // (it stands on the street's floor: never in the basement)
            var cab = Art.LiftCab.GetComponent<LiftCab>();
            float half = cab != null ? cab.HalfSize.y : 1.05f;
            // the cab's front a few centimetres off the shaft's wall, its middle in the well across
            var well = lifts[lift].Area;
            var at = new Vector3(well.center.x, 0f, well.center.y);
            var front = mid - landing * (LevelMetrics.WallThickness / 2f + 0.03f + half);
            at += Vector3.Project(front - at, landing);
            Place(Art.LiftCab, $"LiftCab{lift}", at, Quaternion.LookRotation(landing)).GetComponent<LiftCab>()?.Configure(lift, Layout.Floors, Layout.Ground);
        }

        /// <summary>The vault's doorway (<see cref="LevelLayout.VaultDoorway"/>) — wider, for the round bank door.</summary>
        internal bool IsVaultDoorway(int wall, PlanOpening o)
        {
            int v = Layout.VaultDoorway;
            if (v < 0 || v >= Plan.Openings.Count || Art.VaultDoor == null) return false;
            var vo = Plan.Openings[v];
            return vo.Wall == wall && Mathf.Abs(vo.At - o.At) < 0.01f && o.Kind == EdgeType.Door;
        }

        /// <summary>The paint booth's doorway (<see cref="LevelLayout.BoothDoorway"/>) — a car goes through it.</summary>
        internal bool IsBoothDoorway(int wall, PlanOpening o)
        {
            int v = Layout.BoothDoorway;
            if (v < 0 || v >= Plan.Openings.Count) return false;
            var vo = Plan.Openings[v];
            return vo.Wall == wall && Mathf.Abs(vo.At - o.At) < 0.01f && o.Kind == EdgeType.Door;
        }

        /// <summary>
        /// The layout's doors: their kind, way, hinges and locks (DoorRules), the storage room's exit button, the signs over
        /// doorways, the vault's panel and its consoles.
        /// </summary>
        internal void PlaceDoors()
        {
            var l = Layout;
            for (int i = 0; i < l.AutoDoors.Count; i++)
            {
                var d = l.AutoDoors[i];
                bool vault = i == l.VaultDoor && Art.VaultDoor != null;
                var rot = d.rotation;
                if (vault && l.VaultRoom >= 0 && Vector3.Dot(l.Plan.Rooms[l.VaultRoom].Center - d.position, d.rotation * Vector3.forward) < 0f)
                    rot *= Quaternion.Euler(0f, 180f, 0f); // the round door's +Z into the vault
                // the kind of door (DoorRules: wood between rooms, a flat's padded steel, the hospital's laminate, glass sliding
                // doors where the tech is…), which way it opens (a hinged door's prefab opens to its +Z) and the hinges' jamb
                var spec = DoorRules.Of(l, i);
                bool hinged = DoorRules.Hinged(spec.Kind);
                if (hinged && spec.Back) rot *= Quaternion.Euler(0f, 180f, 0f);
                var prefab = vault ? Art.VaultDoor : Art.Door(spec.Kind, l.DoorWidthOf(i) < LevelMetrics.DoorWidth - 0.01f);
                var door = Place(prefab, vault ? "VaultDoor" : $"Door{spec.Kind}", d.position, rot).GetComponent<AutoDoor>();
                if (door != null)
                {
                    door.Spot = i;
                    if (hinged && spec.HingeRight) door.HingeRight();
                    if (door.Number != null) door.Number.text = FlatNumber(l, i);
                    bool keyed = false;
                    foreach (var k in l.KeyDoors) keyed |= k.Door == i;
                    bool storage = i == l.StorageDoor && StorageRooms.Locked(l);
                    var inward = Vector3.zero;
                    var room = default(Rect);
                    if (storage)
                    {
                        // which way the room is: across the doorway, towards the storage room's middle
                        var across = d.rotation * Vector3.forward;
                        var to = l.Plan.Rooms[l.StorageRoom].Center - d.position;
                        inward = Vector3.Dot(to, across) >= 0f ? across : -across;
                        inward.y = 0f;
                        inward.Normalize();
                        room = l.Plan.Rooms[l.StorageRoom].Bounds;
                    }
                    bool boarded = l.BoardedDoors.Contains(i);
                    door.Configure(i, l.LockedDoors.Contains(i) && !boarded, keyed, i == l.VaultDoor, storage, inward, room, DoorRules.LockOf(l.PlanKind, spec.Kind), boarded);
                    // the planks nailed across it, on both sides (their navmesh obstacle keeps the robots' paths off it)
                    if (boarded && Art.Boards != null)
                        foreach (float side in new[] { 0f, 180f })
                            Place(Art.Boards, "Boards", d.position, d.rotation * Quaternion.Euler(0f, side, 0f));
                    if (storage && Art.ExitButton != null)
                    {
                        // the way out for whoever is locked in: a push button on the room's side of the wall, on the side of
                        // the doorway that is this room's wall and has no light switch
                        var along = Vector3.Cross(Vector3.up, inward);
                        float clear = LevelMetrics.ClearWidth(LevelMetrics.DoorWidth);
                        float side = 1f, best = float.MinValue;
                        foreach (float s in new[] { 1f, -1f })
                        {
                            var at = ExitButton.Spot(d.position, inward, along, clear, s);
                            float score = l.Plan.RoomAt(at + inward * 0.4f)?.Id == l.StorageRoom ? 10f : 0f;
                            float nearest = 3f;
                            foreach (var sw in UtilityPlan.SwitchSpots(l, Shell)) nearest = Mathf.Min(nearest, (sw.Position - at).magnitude);
                            score += nearest;
                            if (score > best) { best = score; side = s; }
                        }
                        var button = Place(Art.ExitButton, "ExitButton", ExitButton.Spot(d.position, inward, along, clear, side), Quaternion.LookRotation(inward));
                        if (button.TryGetComponent<ExitButton>(out var exit)) exit.Setup(0, i);
                    }
                    if (door.WallParts != null)
                        foreach (var part in door.WallParts)
                            if (part != null) Shell.WallParts.Add(part);
                }
                // what is mounted over the doorway stays in sight: the pipes along the wall keep off it (StyleDecor)
                var over = i == l.VaultDoor ? VaultSign : spec.Kind == DoorKind.Storage ? StorageSign : default;
                if (over.HalfWidth > 0f)
                {
                    over.Center = d.position + Vector3.up * over.Center.y;
                    over.Along = d.rotation * Vector3.right;
                    over.Floor = LevelLayout.FloorOf(d.position.y);
                    Shell.Signs.Add(over);
                }
                if (i == l.VaultDoor && Art.VaultPanel != null)
                {
                    // the vault's plate with its three lamps over the doorway, on both faces of the wall
                    var across = d.rotation * Vector3.forward;
                    foreach (float side in new[] { 1f, -1f })
                        Place(Art.VaultPanel, "VaultPanel", d.position + Vector3.up * VaultSign.Center.y + across * (side * (LevelMetrics.WallThickness / 2f + 0.01f)),
                            Quaternion.LookRotation(across * side));
                }
            }
            if (Art.VaultConsole != null)
                for (int i = 0; i < l.VaultConsoles.Count; i++)
                    Place(Art.VaultConsole, $"VaultConsole{i}", l.VaultConsoles[i].position, l.VaultConsoles[i].rotation).GetComponent<VaultConsole>()?.Configure(i);
        }
    }
}
