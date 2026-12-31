using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Every prefab the level builder instantiates. Created by the asset builder (Stealth / Build Prototype Assets),
    /// then freely editable: swap a prefab here to restyle the whole office.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Level Art")]
    public class LevelArt : ScriptableObject
    {
        [Header("Root (NavMeshSurface)")]
        [SerializeField] internal GameObject LevelRoot;

        [Header("Structure: unit cubes scaled by the builder")]
        [SerializeField] internal GameObject WallBlock;
        [SerializeField] internal GameObject TrimBlock;
        [SerializeField] internal GameObject FloorSlab;
        [Tooltip("A hole the heavy hammer knocked in a floor (a unit square scaled to it): the broken edge, rubble below, a navmesh obstacle.")]
        [SerializeField] internal GameObject FloorHole;
        [SerializeField] internal GameObject Roof;
        [SerializeField] internal GameObject OutsideGround;
        [Tooltip("The land round the house to the horizon (looks only): flat in the middle, mounds, rubble, far ridges")]
        [SerializeField] internal GameObject OutsideTerrain;
        [SerializeField] internal GameObject Fence;
        [Tooltip("The city round the yard (CityPlan): the object its merged mesh is drawn with, the materials by CitySlot, a street lamp's light.")]
        [SerializeField] internal GameObject CityPiece;
        [SerializeField] internal Material[] CityMaterials = new Material[0];
        [Tooltip("The city's models (CityPropKind, Tools/Blender/street.py): street furniture, cars, trees, the facades' kit; merged into the city's mesh.")]
        [SerializeField] internal CityMesh[] CityMeshes = new CityMesh[0];
        [Tooltip("The house's services (UtilityPlan): materials by UtilitySlot (drawn with CityPiece).")]
        [SerializeField] internal Material[] UtilityMaterials = new Material[0];
        [Tooltip("The electrical panel on a corridor wall of every floor (UtilityPlan.PanelSpots; +Z out of the wall, its bottom's middle at the origin)")] [SerializeField] internal GameObject ElectricPanel;
        [Tooltip("What differs from piece to piece (PropPictures), by PictureKind: whiteboards' writing, mirror glass, a projector's screen")] [SerializeField] internal Material[] Pictures = new Material[0];
        [Tooltip("The mirrors' plain glass on the models: swapped for Pictures[Mirror] in a house")] public Material Mirror;
        [Tooltip("The small displays of appliances and instruments: every picture on one texture (ScreenLooks.DisplayOf)")] [SerializeField] internal Material Displays;
        [Tooltip("The furniture's screens: the glowing material the models carry, then what it becomes in a house — off, static, cracked, no signal, the boot menu (ScreenLook's order; ScreenLooks).")]
        [SerializeField] internal Material[] Screens = new Material[0];
        [Tooltip("A plain steel door-and-a-half on hinges (the shop, the plant room, storerooms): a louvre at the bottom, a wired-glass slot")] [SerializeField] internal GameObject ShopDoor;
        [Tooltip("The paint booth's sliding door, wide enough for a car (LevelMetrics.VehicleDoorWidth)")] [SerializeField] internal GameObject VehicleDoor;
        [Tooltip("The hospital's door-and-a-half on hinges: pale laminate, a vision slot, a steel kick plate")] [SerializeField] internal GameObject ClinicDoor;
        [Tooltip("The hospital's double doors with round windows that swing both ways (corridors, theatres)")] [SerializeField] internal GameObject ClinicSwingDoor;
        [Tooltip("A flat's entry door off the apartment block's landing: a padded steel door-and-a-half with a peephole and a number, opening out")] [SerializeField] internal GameObject FlatDoor;
        [Tooltip("A narrow wooden door-and-a-half (a flat's bathroom, LevelMetrics.NarrowDoorWidth)")] [SerializeField] internal GameObject NarrowDoor;
        [Tooltip("The thin wooden door-and-a-half between rooms: panelled leaves on hinges")] [SerializeField] internal GameObject WoodDoor;
        [Tooltip("Double wooden doors with glazed panels (big rooms, a flat's living room)")] [SerializeField] internal GameObject WoodDoubleDoor;
        [Tooltip("The apartment block's street door: thick steel, an intercom, a closer, opening out")] [SerializeField] internal GameObject EntranceDoor;
        [Tooltip("The storage room's door: steel leaves with a hazard band and a big lit sign (red: locked, green: open)")] [SerializeField] internal GameObject StorageDoor;
        [Tooltip("A light switch beside a doorway (UtilityPlan.SwitchSpots): switches its room's lamps.")]
        [SerializeField] internal GameObject LightSwitch;
        [Tooltip("The push button inside the storage room that lets one out (ExitButton)")] [SerializeField] internal GameObject ExitButton;
        [Tooltip("A sticky note with a code safe's code written on it, lying on a desk, a table or a shelf (CodeNote, SafeCodes).")]
        [SerializeField] internal GameObject CodeNote;
        [Tooltip("A grate in a room's ceiling: the way into the crawl ducts (VentPlan).")]
        [SerializeField] internal GameObject VentGrate;
        [Tooltip("A sloped duct from one storey's crawl void up to the next one's (PlanRiser): floor, ceiling and side walls.")]
        [SerializeField] internal GameObject DuctRiser;
        [Tooltip("The lid over the shaft in the lobby (ShaftHatch), with the ladder's top under it (ShaftLadder).")]
        [SerializeField] internal GameObject ShaftHatch;
        [Tooltip("The ladder's foot in the basement (ShaftLadder).")]
        [SerializeField] internal GameObject ShaftLadder;
        [Tooltip("The conspiracy theorist's hatch (ShaftHatch, Sealed) with its two code locks (HatchLock) bolted on its lid.")]
        [SerializeField] internal GameObject SealedHatch;
        [Tooltip("The steel ladder under it, a floor high (its origin at its foot, the rungs across its X).")]
        [SerializeField] internal GameObject SealedLadder;
        [Tooltip("The planks nailed across a boarded-up door, one side (with a navmesh obstacle).")]
        [SerializeField] internal GameObject Boards;
        [Tooltip("The apartment block's conspiracy theorist's papers pinned to his walls, one per TheoristFlat.PaperSizes (its face towards -Z, its middle at the origin).")]
        [SerializeField] internal GameObject[] TheoristPapers;
        [Tooltip("A red thread between two pins on his wall: 1 m along +Z from the origin, stretched to its length.")]
        [SerializeField] internal GameObject TheoristThread;
        [Tooltip("A manila folder stamped secret, lying flat (its origin on the bottom face's middle).")]
        [SerializeField] internal GameObject SecretFolder;
        [Tooltip("The clothes on a hanger in the conspiracy theorist's room (ClothesHanger).")]
        [SerializeField] internal GameObject ClothesHanger;
        [Tooltip("A navmesh link up the shaft (the storage robot climbs the ladder while the lid is open).")]
        [SerializeField] internal GameObject ShaftLink;
        [SerializeField] internal GameObject CityLamp;
        [Tooltip("The furniture showroom of the cheat panel (FurnitureShowroom): its flat grey floor (a unit cube scaled to it) and a lamp over it.")]
        [SerializeField] internal GameObject ShowroomFloor;
        [SerializeField] internal GameObject ShowroomLamp;
        [Tooltip("A lamp over a pen of the robot zoo (RobotZoo): it lights the players for the robots to see by (a LightSource), unlike the showroom lamp.")]
        [SerializeField] internal GameObject ZooLamp;
        [Tooltip("A little sign with a name on it by a piece of furniture of the showroom or a pen of the zoo: E copies the name (NameSign).")]
        [SerializeField] internal GameObject NameSign;

        [Header("Pieces")]
        [SerializeField] internal GameObject Stairs;
        [SerializeField] internal GameObject StairsMirrored;
        [Tooltip("A stairwell's flight stacked floor over floor (the apartment block, Stair.Stacked): thin flights, the floor's landing open.")]
        [SerializeField] internal GameObject StairsStacked, StairsStackedMirrored;
        [SerializeField] internal GameObject VentFrame;
        [Tooltip("A vent under the ceiling with the crate stacks under it on both sides.")]
        [SerializeField] internal GameObject HighVentFrame;
        [Tooltip("Frame of a narrow slot in a wall, with the navmesh volume that keeps robots out.")]
        [SerializeField] internal GameObject SqueezeFrame;
        [Tooltip("The broken edges and rubble of a breach (a stretch of wall knocked out; no colliders).")]
        [SerializeField] internal GameObject BreachFrame;
        [Tooltip("The broken edges and rubble of a hole at the floor, with the navmesh volume that keeps robots out.")]
        [SerializeField] internal GameObject HoleFrame;
        [Tooltip("The frame of a window between rooms, its glass gone (no colliders: the wall pieces are the sill and the head).")]
        [SerializeField] internal GameObject InnerWindowFrame;
        [Tooltip("One bay of a gallery railing in every staircase look (StairLook picks one).")]
        [SerializeField] internal GameObject RailingBay;
        [Tooltip("An invisible box collider, stretched along a railing.")]
        [SerializeField] internal GameObject RailingBlock;
        [Tooltip("A balcony of the apartment block: the slab and the parapet outside the facade (+Z out of the house).")]
        [SerializeField] internal GameObject Balcony;
        [Tooltip("The apartment block's lift: its doors on a landing (with the call button) and its cab.")]
        [SerializeField] internal GameObject LiftDoor, LiftCab;
        [Tooltip("The office's glass sliding door (server rooms, labs, control rooms: DoorKind.Slide).")]
        [SerializeField] internal GameObject AutoDoor;
        [SerializeField] internal GameObject RoomLight;
        [Tooltip("The basement's ceiling lamp: a bare bulb on a cord (LevelLayout.InBasement), the same RoomLight.")]
        [SerializeField] internal GameObject BasementLight;
        [Tooltip("A small panel of a suspended ceiling's grid (CeilingGrid): the room lamp's little brother, 0.6 m.")]
        [SerializeField] internal GameObject Troffer;
        [Tooltip("The grid's other fixtures (CeilingFixture): the fluorescent louvre, the round disc, the bare batten.")]
        [SerializeField] internal GameObject TrofferLouvre, TrofferDisc, TrofferBatten;

        /// <summary>The prefab of a ceiling grid's fixture (the LED panel where the house has no other).</summary>
        public GameObject FixtureOf(CeilingFixture f)
        {
            var own = f == CeilingFixture.Louvre ? TrofferLouvre : f == CeilingFixture.Disc ? TrofferDisc : f == CeilingFixture.Batten ? TrofferBatten : Troffer;
            return own != null ? own : Troffer;
        }
        [Tooltip("A room's reflection probe (RoomProbe): one a room, several in a corridor or an L.")]
        [SerializeField] internal GameObject RoomProbe;
        [Tooltip("The live picture of the nearest mirror looked at (LiveMirror): one per house.")]
        [SerializeField] internal GameObject LiveMirror;
        [Tooltip("Facade window: frame, glass, blinds on the interior side (local +Z).")]
        [SerializeField] internal GameObject Window;
        [Tooltip("The narrow facade window (LevelMetrics.NarrowWindowWidth), for a program-first hospital's narrow rooms.")]
        [SerializeField] internal GameObject WindowNarrow;
        [Tooltip("Green exit sign over every door, with a small light: the only light in a dark room besides the lamps.")]
        [SerializeField] internal GameObject ExitSign;
        [Tooltip("A hospital's sign hung at a corridor fork: departments, stairs, the way out, with arrows (WaySign); one a design, in the order of SignDesign")]
        [SerializeField] internal GameObject[] WaySigns = new GameObject[0];
        [Tooltip("A hospital stairwell's floor number beside its door (FloorSign); one a design")]
        [SerializeField] internal GameObject[] FloorSigns = new GameObject[0];
        [Tooltip("The plate by a hospital room's door: its number and what it is (RoomPlate); one a design")]
        [SerializeField] internal GameObject[] RoomPlates = new GameObject[0];
        [Tooltip("The sewer between houses: the team sells, pays the quota and votes for the next house there.")]
        [SerializeField] internal GameObject Sewer;

        [Header("Props")]
        [SerializeField] internal GameObject Desk;
        [SerializeField] internal GameObject Chair;
        [SerializeField] internal GameObject ServerRack;
        [SerializeField] internal GameObject Cabinet;
        [SerializeField] internal GameObject MeetingTable;
        [SerializeField] internal GameObject Plant;
        [SerializeField] internal GameObject KitchenCounter;
        [SerializeField] internal GameObject Hatch;
        [SerializeField] internal GameObject Shelf;
        [SerializeField] internal GameObject Boxes;
        [SerializeField] internal GameObject WaterCooler;
        [SerializeField] internal GameObject Whiteboard;
        [SerializeField] internal GameObject Sofa;
        [SerializeField] internal GameObject ToiletStall;
        [SerializeField] internal GameObject Partition;
        [SerializeField] internal GameObject Bookshelf;
        [SerializeField] internal GameObject Printer;
        [SerializeField] internal GameObject Fridge;
        [SerializeField] internal GameObject CoffeeMachine;
        [SerializeField] internal GameObject RoundTable;
        [SerializeField] internal GameObject Armchair;
        [SerializeField] internal GameObject CoffeeTable;
        [SerializeField] internal GameObject TvStand;
        [SerializeField] internal GameObject ReceptionDesk;
        [SerializeField] internal GameObject TrashBin;
        [SerializeField] internal GameObject CoatRack;
        [SerializeField] internal GameObject Lockers;
        [SerializeField] internal GameObject Pallet;
        [SerializeField] internal GameObject WashBasin;
        [SerializeField] internal GameObject VendingMachine;
        [SerializeField] internal GameObject DeskLamp;
        [SerializeField] internal GameObject PingPongTable;
        [SerializeField] internal GameObject BeanBag;
        [SerializeField] internal GameObject ArcadeMachine;
        [SerializeField] internal GameObject Safe;
        [SerializeField] internal GameObject Terminal;
        [SerializeField] internal GameObject FloorLamp;
        [Tooltip("A crate to search (SearchCrate).")]
        [SerializeField] internal GameObject Crate;
        [Tooltip("Points of interest: the med table (hospital), the workbench (garage), the robot programming console (office).")]
        [SerializeField] internal GameObject MedTable, Workbench, Programmer;
        [Tooltip("The entrance of a hidden room: looks like a wall block, players walk through it, robots are kept out.")]
        [SerializeField] internal GameObject IllusionBlock;
        [Tooltip("The house's main job: a lock panel of the vault on a wall (VaultConsole), the hostage's cage (Cage), the vault door's lamps (VaultPanel).")]
        [SerializeField] internal GameObject VaultConsole, Cage, VaultPanel;
        [Tooltip("The vault's round bank door (an AutoDoor that swings), and the heavy doors in the facade.")]
        [SerializeField] internal GameObject VaultDoor, ExteriorDoor;

        /// <summary>The prefab of a door kind (<see cref="DoorRules"/>); a narrow doorway's wooden door is the narrow one. Missing: the sliding door.</summary>
        public GameObject Door(DoorKind kind, bool narrow)
        {
            var go = kind switch
            {
                DoorKind.Wood => narrow ? NarrowDoor : WoodDoor,
                DoorKind.WoodDouble => narrow ? NarrowDoor : WoodDoubleDoor,
                DoorKind.Entry => FlatDoor,
                DoorKind.Entrance => EntranceDoor,
                DoorKind.Steel => ShopDoor,
                DoorKind.Clinic => ClinicDoor,
                DoorKind.ClinicSwing => ClinicSwingDoor,
                DoorKind.Storage => StorageDoor,
                DoorKind.Vehicle => VehicleDoor,
                DoorKind.Vault => VaultDoor,
                _ => AutoDoor,
            };
            return go != null ? go : AutoDoor;
        }
        [Tooltip("The furniture of the themed rooms (gym, library, kitchen run, restrooms…), by kind.")]
        [SerializeField] internal PropPrefab[] RoomProps = new PropPrefab[0];
        [Tooltip("The containers' other models, broken ones and look-alikes, by kind and look (PropLooks).")]
        [SerializeField] internal PropPrefab[] LookProps = new PropPrefab[0];

        /// <summary>The model that stands there: the kind's own, or its broken one or look-alike.</summary>
        public GameObject Prop(PropKind kind, byte look) =>
            look != PropLooks.Works && RoomProp(kind, look) is { } other ? other : Prop(kind);

        public GameObject Prop(PropKind kind) => kind switch
        {
            PropKind.Desk => Desk,
            PropKind.Chair => Chair,
            PropKind.ServerRack => ServerRack,
            PropKind.Cabinet => Cabinet,
            PropKind.MeetingTable => MeetingTable,
            PropKind.Plant => Plant,
            PropKind.KitchenCounter => KitchenCounter,
            PropKind.Hatch => Hatch,
            PropKind.ShaftHatch => ShaftHatch,
            PropKind.Shelf => Shelf,
            PropKind.Boxes => Boxes,
            PropKind.WaterCooler => WaterCooler,
            PropKind.Whiteboard => Whiteboard,
            PropKind.Sofa => Sofa,
            PropKind.ToiletStall => ToiletStall,
            PropKind.Partition => Partition,
            PropKind.Bookshelf => Bookshelf,
            PropKind.Printer => Printer,
            PropKind.Fridge => Fridge,
            PropKind.CoffeeMachine => CoffeeMachine,
            PropKind.RoundTable => RoundTable,
            PropKind.Armchair => Armchair,
            PropKind.CoffeeTable => CoffeeTable,
            PropKind.TvStand => TvStand,
            PropKind.ReceptionDesk => ReceptionDesk,
            PropKind.TrashBin => TrashBin,
            PropKind.CoatRack => CoatRack,
            PropKind.Lockers => Lockers,
            PropKind.Pallet => Pallet,
            PropKind.WashBasin => WashBasin,
            PropKind.VendingMachine => VendingMachine,
            PropKind.DeskLamp => DeskLamp,
            PropKind.FloorLamp => FloorLamp,
            PropKind.PingPongTable => PingPongTable,
            PropKind.BeanBag => BeanBag,
            PropKind.ArcadeMachine => ArcadeMachine,
            PropKind.Safe => Safe,
            PropKind.Terminal => Terminal,
            PropKind.Crate => Crate,
            PropKind.MedTable => MedTable,
            PropKind.Workbench => Workbench,
            PropKind.Programmer => Programmer,
            PropKind.Cage => Cage,
            _ => RoomProp(kind, PropLooks.Works),
        };

        Loadable<GameObject> RoomLoadable((PropKind kind, byte look) piece)
        {
            if (m_ByKind == null || m_ByKindOf != RoomProps || m_ByLookOf != LookProps)
            {
                (m_ByKind, m_ByKindOf, m_ByLookOf) = (new Dictionary<(PropKind, byte), Loadable<GameObject>>(), RoomProps, LookProps);
                if (RoomProps != null) foreach (var p in RoomProps) m_ByKind.TryAdd((p.Kind, PropLooks.Works), p.Prefab);
                if (LookProps != null) foreach (var p in LookProps) m_ByKind.TryAdd((p.Kind, p.Look), p.Prefab);
            }
            return m_ByKind.TryGetValue(piece, out var l) ? l : null;
        }

        [System.NonSerialized] Dictionary<(PropKind kind, byte look), Loadable<GameObject>> m_ByKind;
        [System.NonSerialized] PropPrefab[] m_ByKindOf, m_ByLookOf; // (the builder puts another list in: then it is gone through again)

        /// <summary>The themed pieces this art holds loaded now (playing): what <see cref="LoadSteps"/> loaded, until released.</summary>
        [System.NonSerialized] readonly HashSet<(PropKind kind, byte look)> m_Held = new();
        [System.NonSerialized] readonly HashSet<(PropKind kind, byte look)> m_Wanted = new();
        [System.NonSerialized] readonly HashSet<(PropKind kind, byte look)> m_Warned = new();

        /// <summary>A play starts: nothing is held yet (the asset outlives a play in the editor, its loadables do not).</summary>
        public void ForgetHeld()
        {
            m_Held.Clear();
            m_Wanted.Clear();
            m_Warned.Clear();
        }

        GameObject RoomProp(PropKind kind, byte look)
        {
            var piece = (kind, look);
            var l = RoomLoadable(piece);
            if (l == null) return null;
            if (l.Status == LoadableStatus.Loaded && l.Target != null) return l.Target;
            // (outside play mode — tools, tests — on demand; playing, a piece the house's list missed: loaded now, all
            // the same — never a hole in the room — and said, so the list can be put right)
            if (Application.isPlaying)
            {
                if (m_Warned.Add(piece)) Debug.LogWarning($"[Content] {kind}{PropLooks.Suffix(look)} was not loaded with the house ({l.Status}; HouseManifest missed it?): loaded now");
                m_Held.Add(piece);
                m_Wanted.Add(piece);
            }
            return l.Load();
        }

        /// <summary>
        /// Loads the themed pieces of these kinds and the containers' other models (the house's lists:
        /// <see cref="HouseManifest.PropKinds"/>, <see cref="HouseManifest.Looks"/>) before the house is built. <paramref name="canWait"/>: the steps run over frames (the drive) — loaded asynchronously,
        /// waiting a frame at a time; else in this frame (a house built at once: an async load could never finish).
        /// </summary>
        public IEnumerable<bool> LoadSteps(IEnumerable<PropKind> kinds, IEnumerable<(PropKind kind, byte look)> looks, bool canWait)
        {
            if (!Application.isPlaying) yield break; // (outside play mode they load on demand)
            m_Wanted.Clear();
            s_Asked.Clear();
            foreach (var kind in kinds) s_Asked.Add((kind, PropLooks.Works));
            s_Asked.AddRange(looks);
            foreach (var piece in s_Asked)
            {
                var l = RoomLoadable(piece);
                if (l == null) continue; // (a common piece: always in, linked from here)
                m_Wanted.Add(piece);
                m_Held.Add(piece);
                if (l.Status == LoadableStatus.Loaded || l.Status == LoadableStatus.Loading) continue; // (held from the house before)
                if (canWait) _ = l.LoadAsync();
                else l.Load();
            }
            if (!canWait) yield break;
            while (true)
            {
                bool loading = false;
                foreach (var piece in m_Wanted)
                    if (RoomLoadable(piece)?.Status == LoadableStatus.Loading) { loading = true; break; }
                if (!loading) yield break;
                FrameBudget.EndFrame();
                yield return true;
            }
        }

        /// <summary>Lets go of the themed pieces the house now standing does not place (once the house before is gone).</summary>
        public int ReleaseUnwanted()
        {
            int released = 0;
            s_Drop.Clear();
            foreach (var piece in m_Held) if (!m_Wanted.Contains(piece)) s_Drop.Add(piece);
            foreach (var piece in s_Drop)
            {
                RoomLoadable(piece)?.Release();
                m_Held.Remove(piece);
                released++;
            }
            return released;
        }

        static readonly List<(PropKind kind, byte look)> s_Drop = new(), s_Asked = new();

        /// <summary>How many themed pieces are held loaded now (the scenario "texmem").</summary>
        public int HeldCount => m_Held.Count;

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Drop.Clear();
            s_Asked.Clear();
        }
    }
}
