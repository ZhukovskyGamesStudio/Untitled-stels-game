using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Turns a <see cref="LevelLayout"/> into scene objects. Everything is instantiated from the prefabs of
    /// <see cref="LevelArt"/>: structure blocks are unit cubes scaled (and turned) to size, pieces (stairs, doors, vents,
    /// lights, lamps) and furniture are placed as they are. Walls follow the plan (<see cref="HousePlan.Walls"/>):
    /// straight, diagonal and arcs of short pieces, railings on the edges of galleries; slabs follow its raster.
    /// </summary>
    public sealed partial class LevelBuilder
    {
        readonly LevelArt m_Art;
        readonly LevelLayout m_Layout;
        readonly HousePlan m_Plan;
        Transform m_Root;
        int m_Floor;

        const float RailingHeight = 1.05f, RailingThickness = 0.08f;

        /// <summary>Surfaces recorded while building.</summary>
        public LevelShell Shell { get; } = new();
        /// <summary>The furniture placed (not static-batched: styles swap its meshes; <see cref="PropBatches"/> merges it).</summary>
        public List<GameObject> Props { get; } = new();
        /// <summary>Meshes made while building (the city's): destroyed with the level.</summary>
        public List<Mesh> Meshes { get; } = new();

        public LevelBuilder(LevelArt art, LevelLayout layout)
        {
            m_Art = art;
            m_Layout = layout;
            m_Plan = layout.Plan;
        }

        /// <summary>The level's root while it is being built (and after).</summary>
        public GameObject RootObject => m_Root != null ? m_Root.gameObject : null;

        /// <summary>Builds the whole level at once.</summary>
        public GameObject Build()
        {
            foreach (var _ in Steps()) { }
            return RootObject;
        }

        public IEnumerable<bool> Steps()
        {
            var l = m_Layout;
            var root = Object.Instantiate(m_Art.LevelRoot);
            root.name = $"Level_{l.Seed}";
            m_Root = root.transform;
            LiveScreens.Clear();

            float W = l.SizeX, H = l.SizeZ;
            FrameBudget.Step = "house: slabs, roof, ground";
            // Ground under the building, slabs between floors (holes for stairs and atriums), the roof, the yard and its fence.
            for (int f = 0; f < l.Floors; f++) BuildSlab(f);
            BuildRoof();
            BuildGrates();
            float yard = CityPlan.Yard, far = 2f * CityPlan.Reach;
            // the ground outside is the street's level (a kerb under the house's floor); the pavements stand on it (BuildCity)
            // (with holes where the shafts go down — to the basement and from the exit hatch: pieces round them)
            float gy = CityPlan.RoadTop - 0.06f;
            var ground = Rect.MinMaxRect(W / 2 - (W + far) / 2, H / 2 - (H + far) / 2, W / 2 + (W + far) / 2, H / 2 + (H + far) / 2);
            foreach (var (a, b) in DecorGeometry.CutHoles(ground.min, ground.max, l.ShaftHoles))
                Block(m_Art.OutsideGround, "OutsideGround", new Vector3((a.x + b.x) / 2f, gy, (a.y + b.y) / 2f), new Vector3(b.x - a.x, 0.1f, b.y - a.y));
            // the invisible wall round the yard; the street and the city beyond it are scenery (BuildCity)
            Block(m_Art.Fence, "Fence", new Vector3(W / 2, 4f, -yard - 0.5f), new Vector3(W + 2f * yard + 2f, 8f, 1f));
            Block(m_Art.Fence, "Fence", new Vector3(W / 2, 4f, H + yard + 0.5f), new Vector3(W + 2f * yard + 2f, 8f, 1f));
            Block(m_Art.Fence, "Fence", new Vector3(-yard - 0.5f, 4f, H / 2), new Vector3(1f, 8f, H + 2f * yard + 2f));
            Block(m_Art.Fence, "Fence", new Vector3(W + yard + 0.5f, 4f, H / 2), new Vector3(1f, 8f, H + 2f * yard + 2f));
            yield return true;

            FrameBudget.Step = "house: window cuts";
            m_WindowCuts.Clear();
            foreach (var cut in LevelGeometry.WindowCuts(l))
            {
                if (!m_WindowCuts.TryGetValue(cut.wall, out var at)) m_WindowCuts[cut.wall] = at = new List<float>();
                at.Add(cut.at);
            }
            for (int f = 0; f < l.Floors; f++)
            {
                m_Floor = f;
                FrameBudget.Step = $"house: walls of floor {f}";
                BuildWalls(f);
                yield return true;
            }
            FrameBudget.Step = "house: lights, stairs";
            foreach (var r in l.Rooms) BuildLights(r);
            if (m_Art.RoomProbe != null)
                foreach (var r in l.Rooms) // the room's own reflections (RoomProbes): a picture, robots do not read it
                {
                    var (eye, centre, size) = RoomProbes.Box(r);
                    Place(m_Art.RoomProbe, $"Probe_{r.Id}", eye, Quaternion.identity).GetComponent<RoomProbe>().Setup(r.Id, eye, centre, size);
                }
            foreach (var s in l.Stairs) BuildStair(s);
            yield return true;
            FrameBudget.Step = "house: doors, consoles, facade";
            for (int i = 0; i < l.AutoDoors.Count; i++)
            {
                var d = l.AutoDoors[i];
                bool vault = i == l.VaultDoor && m_Art.VaultDoor != null;
                var rot = d.rotation;
                if (vault && l.VaultRoom >= 0 && Vector3.Dot(l.Plan.Rooms[l.VaultRoom].Center - d.position, d.rotation * Vector3.forward) < 0f)
                    rot *= Quaternion.Euler(0f, 180f, 0f); // the round door's +Z into the vault
                // the kind of door (DoorRules: wood between rooms, a flat's padded steel, the hospital's laminate, glass sliding
                // doors where the tech is…), which way it opens (a hinged door's prefab opens to its +Z) and the hinges' jamb
                var spec = DoorRules.Of(l, i);
                bool hinged = DoorRules.Hinged(spec.Kind);
                if (hinged && spec.Back) rot *= Quaternion.Euler(0f, 180f, 0f);
                var prefab = vault ? m_Art.VaultDoor : m_Art.Door(spec.Kind, l.DoorWidthOf(i) < LevelMetrics.DoorWidth - 0.01f);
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
                    door.Configure(i, l.LockedDoors.Contains(i), keyed, i == l.VaultDoor, storage, inward, room, DoorRules.LockOf(l.PlanKind, spec.Kind));
                    if (storage && m_Art.ExitButton != null)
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
                        var button = Place(m_Art.ExitButton, "ExitButton", ExitButton.Spot(d.position, inward, along, clear, side), Quaternion.LookRotation(inward));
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
                if (i == l.VaultDoor && m_Art.VaultPanel != null)
                {
                    // the vault's plate with its three lamps over the doorway, on both faces of the wall
                    var across = d.rotation * Vector3.forward;
                    foreach (float side in new[] { 1f, -1f })
                        Place(m_Art.VaultPanel, "VaultPanel", d.position + Vector3.up * VaultSign.Center.y + across * (side * (LevelMetrics.WallThickness / 2f + 0.01f)),
                            Quaternion.LookRotation(across * side));
                }
            }
            if (m_Art.VaultConsole != null)
                for (int i = 0; i < l.VaultConsoles.Count; i++)
                    Place(m_Art.VaultConsole, $"VaultConsole{i}", l.VaultConsoles[i].position, l.VaultConsoles[i].rotation).GetComponent<VaultConsole>()?.Configure(i);
            BuildFacade();
            yield return true;
            // static batching a piece at a time (the whole house in one call was the drive's longest frame, ~0.5 s)
            if (Application.isPlaying)
                foreach (var step in CombineStaticSteps(root)) yield return step;
            yield return true;
            FrameBudget.Step = "house: city";
            foreach (var step in BuildCitySteps(W, H)) yield return step; // one mesh of its own: not static-batched
            yield return true;
            FrameBudget.Step = "house: utilities, switches";
            BuildUtilities();
            yield return true;
            BuildSwitches();
            yield return true;
            FrameBudget.Step = "house: props";
            // which spots get the real thing (the server's dressing, worked out here from the same seed): the grey stand-ins step aside
            var dressing = Stealth.Configs.Tuning.LevelOf(l.Kind).Loot.Dressing ?? new Items.DressingSettings();
            m_FillerChance = dressing.FillerChance;
            m_Dressed = Items.PropDressing.Dressed(Items.PropDressing.Plan(l, Items.PropDressing.Stream(l), dressing,
                kind => m_Art.Prop(kind) is { } prefab ? prefab.GetComponent<Items.PropSpots>()?.Set : null));

            for (int i = 0; i < l.Props.Count; i++)
            {
                PlaceProp(i);
                if (FrameBudget.Over) yield return true; // (by the frame's budget: 80 at a time was a 50 ms step)
            }
            BuildCodeNotes(); // after the props: they lie on them
            BuildBasement(); // after the props: the lid over the shaft is one
        }

        // ------------------------------------------------------------------ helpers

        GameObject Place(GameObject prefab, string name, Vector3 position, Quaternion rotation)
        {
            var go = Object.Instantiate(prefab, position, rotation, m_Root);
            go.name = name;
            return go;
        }

        /// <summary>A unit-cube prefab stretched to <paramref name="size"/> (and turned by <paramref name="rotation"/>).</summary>
        GameObject Block(GameObject prefab, string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = Place(prefab, name, center, rotation ?? Quaternion.identity);
            go.transform.localScale = size;
            return go;
        }

        // ------------------------------------------------------------------ light, stairs, facade

        /// <summary>
        /// Windows in the outer walls of every floor: the wall has a real hole there (<see cref="Wall"/>), the prefab
        /// frames it with glass you see the yard, the gas and the sky through (it blocks bodies, not sight), blinds inside.
        /// </summary>
        void BuildFacade()
        {
            foreach (var (p, yaw) in LevelGeometry.WindowSpots(m_Layout))
            {
                Place(m_Art.Window, "Window", p, Quaternion.Euler(0f, yaw, 0f));
                Shell.Windows.Add((p, yaw));
            }
        }

        /// <summary>Static batching of everything that never moves (walls, slabs, stairs, windows). Doors stay dynamic.</summary>
        /// <summary>
        /// A renderer that moves or changes while the house is played (a door's leaves, the lift's doors and cab, a vent's
        /// grille, a cage's door): never batched — a batched mesh stays where it was merged, whatever its transform does.
        /// </summary>
        public static bool KeepsMoving(Renderer r) => r.GetComponentInParent<AutoDoor>(true) != null || r.GetComponentInParent<KeepUnmerged>(true) != null;

        /// <summary>Renderers static-batched per call: each call is its own batch, so the work can be split over frames.</summary>
        public const int CombinePerStep = 160;

        static IEnumerable<bool> CombineStaticSteps(GameObject root)
        {
            FrameBudget.Step = "house: static batching";
            var list = new List<GameObject>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (KeepsMoving(r)) continue;
                // the unchanging shell is merged per room cell instead (PropBatches): static batching would keep each renderer
                if (PropBatches.IsShell(r, root.transform) && MeshBatcher.CanMerge(r, out _)) continue;
                list.Add(r.gameObject);
            }
            yield return true;
            for (int i = 0; i < list.Count; i += CombinePerStep)
            {
                StaticBatchingUtility.Combine(list.GetRange(i, Mathf.Min(CombinePerStep, list.Count - i)).ToArray(), root);
                yield return true;
            }
        }
    }
}
