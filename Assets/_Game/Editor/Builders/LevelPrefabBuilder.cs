using Stealth.Enemies;
using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.DoorBuilder;
using static Stealth.EditorTools.LevelLightBuilder;
using static Stealth.EditorTools.PropSpotsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's level (see <see cref="AssetBuilder"/>): BuildLevelArt, BuildFloorHole, BuildLevelRoot, BuildFence, BuildStairs, BuildVentFrame.
    /// </summary>
    public static class LevelPrefabBuilder
    {
        internal const string LevelPrefabs = PrefabsDir + "/Level";

        internal const string PropPrefabs = PrefabsDir + "/Props";

        internal static LevelArt BuildLevelArt()
        {
            // Structure: unit cubes, scaled by the level builder.
            var root = Prefab($"{LevelPrefabs}/LevelRoot.prefab", BuildLevelRoot);
            var wall = Prefab($"{LevelPrefabs}/WallBlock.prefab", () => Muffles(Block("WallBlock", M("Wall")), SoundMaterial.Wall));
            var trim = Prefab($"{LevelPrefabs}/TrimBlock.prefab", () => Muffles(Block("TrimBlock", M("DoorFrame")), SoundMaterial.Wall));
            var slab = Prefab($"{LevelPrefabs}/FloorSlab.prefab", () => Muffles(Block("FloorSlab", M("Floor")), SoundMaterial.Slab));
            var roof = Prefab($"{LevelPrefabs}/Roof.prefab", () => Muffles(Block("Roof", M("Ceiling"), layer: LevelMetrics.CeilingLayer), SoundMaterial.Slab));
            var ground = Prefab($"{LevelPrefabs}/OutsideGround.prefab", () => Block("OutsideGround", M("OutsideGround"), layer: LevelMetrics.CeilingLayer));
            var fence = Prefab($"{LevelPrefabs}/Fence.prefab", BuildFence);
            // the land round the house out to the horizon (Tools/Blender/terrain.py): looks only — no collider, not in the
            // navmesh, no shadows; it wears the ground's material (the earth of the style)
            var terrain = Prefab($"{LevelPrefabs}/OutsideTerrain.prefab", () =>
            {
                var go = Model("outside_terrain");
                go.name = "OutsideTerrain";
                go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.sharedMaterial = M("OutsideGround");
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.gameObject.layer = LevelMetrics.CeilingLayer;
                }
                go.layer = LevelMetrics.CeilingLayer;
                return go;
            });

            // Pieces.
            var stairs = Prefab($"{LevelPrefabs}/Stairs.prefab", () => BuildStairs("Stairs", false));
            var stairsMirrored = Prefab($"{LevelPrefabs}/StairsMirrored.prefab", () => BuildStairs("StairsMirrored", true));
            // the apartment block's stairwell: a flight pair stacked floor over floor (Stair.Stacked)
            var stairsStacked = Prefab($"{LevelPrefabs}/StairsStacked.prefab", () => BuildStairs("StairsStacked", false, true));
            var stairsStackedMirrored = Prefab($"{LevelPrefabs}/StairsStackedMirrored.prefab", () => BuildStairs("StairsStackedMirrored", true, true));
            var vent = Prefab($"{LevelPrefabs}/VentFrame.prefab", () => BuildVentFrame(false));
            var highVent = Prefab($"{LevelPrefabs}/HighVentFrame.prefab", () => BuildVentFrame(true));
            var squeeze = Prefab($"{LevelPrefabs}/SqueezeFrame.prefab", BuildSqueezeFrame);
            var breach = Prefab($"{LevelPrefabs}/BreachFrame.prefab", () => BuildRuin("BreachFrame", "breach", LevelMetrics.BreachWidth, LevelMetrics.DoorHeight, false));
            var hole = Prefab($"{LevelPrefabs}/HoleFrame.prefab", () => BuildRuin("HoleFrame", "hole", LevelMetrics.HoleWidth, LevelMetrics.HoleHeight, true));
            var innerWindow = Prefab($"{LevelPrefabs}/InnerWindowFrame.prefab", BuildInnerWindowFrame);
            var railingBay = Prefab($"{LevelPrefabs}/RailingBay.prefab", StairsBuilder.BuildRailingBay);
            var railingBlock = Prefab($"{LevelPrefabs}/RailingBlock.prefab", StairsBuilder.BuildRailingBlock);
            var door = Prefab($"{LevelPrefabs}/AutoDoor.prefab", () => BuildAutoDoor());
            // the auto repair shop: steel leaves; the paint booth's door as wide as a car needs
            // hinged doors (Tools/Blender/doors.py, DoorRules): steel for the shop and the plant room, the hospital's laminate
            // door-and-a-half and its swing doors, the thin wooden door between rooms, glazed double doors, the street door
            var shopDoor = Prefab($"{LevelPrefabs}/ShopDoor.prefab", () => BuildHingedDoor("ShopDoor", DoorKind.Steel, LevelMetrics.DoorWidth, "steel_leaf", "steel_leaf", "ShopSteel", "Metal", "ShopSteel"));
            var vehicleDoor = Prefab($"{LevelPrefabs}/VehicleDoor.prefab", () => BuildAutoDoor("VehicleDoor", LevelMetrics.VehicleDoorWidth, "ShopSteel"));
            var clinicDoor = Prefab($"{LevelPrefabs}/ClinicDoor.prefab", () => BuildHingedDoor("ClinicDoor", DoorKind.Clinic, LevelMetrics.DoorWidth, "clinic_leaf", "clinic_leaf", "ClinicDoor", "Metal", "ClinicFrame"));
            var clinicSwingDoor = Prefab($"{LevelPrefabs}/ClinicSwingDoor.prefab", () => BuildHingedDoor("ClinicSwingDoor", DoorKind.ClinicSwing, LevelMetrics.DoorWidth, "clinic_swing_leaf", "clinic_swing_leaf", "ClinicDoor", "Metal", "ClinicFrame"));
            var woodDoor = Prefab($"{LevelPrefabs}/WoodDoor.prefab", () => BuildHingedDoor("WoodDoor", DoorKind.Wood, LevelMetrics.DoorWidth, "wood_leaf", "wood_leaf", "WoodDoor", "Metal", "DoorFrame"));
            var woodDoubleDoor = Prefab($"{LevelPrefabs}/WoodDoubleDoor.prefab", () => BuildHingedDoor("WoodDoubleDoor", DoorKind.WoodDouble, LevelMetrics.DoorWidth, "wood_leaf_glass", "wood_leaf_glass", "WoodDoor", "Metal", "DoorFrame"));
            // the apartment block's lift: its doors on a landing (with the call button) and its cab (Tools/Blender/doors.py lift_*)
            var balcony = Prefab($"{LevelPrefabs}/Balcony.prefab", BuildBalcony);
            var liftDoor = Prefab($"{LevelPrefabs}/LiftDoor.prefab", BuildLiftDoor);
            var liftCab = Prefab($"{LevelPrefabs}/LiftCab.prefab", BuildLiftCab);
            var entranceDoor = Prefab($"{LevelPrefabs}/EntranceDoor.prefab", () => BuildHingedDoor("EntranceDoor", DoorKind.Entrance, LevelMetrics.DoorWidth, "entrance_leaf", "entrance_leaf", "EntranceSteel", "Metal", "EntranceSteel", true));
            // the storage room's door: steel leaves with a hazard band, a big lit sign over it and lit bands on the leaves
            var storageDoor = Prefab($"{LevelPrefabs}/StorageDoor.prefab", () => BuildAutoDoor("StorageDoor", LevelMetrics.DoorWidth, "ShopSteel", "storage_leaf", "ShopYellow", true));
            // a flat's entry door off the apartment block's landing (Tools/Blender/apartments.py flat_leaf)
            var flatDoor = Prefab($"{LevelPrefabs}/FlatDoor.prefab", () => BuildHingedDoor("FlatDoor", DoorKind.Entry, LevelMetrics.DoorWidth, "flat_leaf", "flat_side_leaf", "FlatDoor", "FlatDoorTrim", "Metal"));
            var narrowDoor = Prefab($"{LevelPrefabs}/NarrowDoor.prefab", () => BuildHingedDoor("NarrowDoor", DoorKind.Wood, LevelMetrics.NarrowDoorWidth, "wood_leaf", "wood_leaf", "WoodDoor", "Metal", "DoorFrame"));
            var light = Prefab($"{LevelPrefabs}/RoomLight.prefab", BuildRoomLight);
            var basementLight = Prefab($"{LevelPrefabs}/BasementLight.prefab", BuildBasementLight);
            var troffer = Prefab($"{LevelPrefabs}/Troffer.prefab", BuildTroffer);
            var trofferLouvre = Prefab($"{LevelPrefabs}/TrofferLouvre.prefab", BuildTrofferLouvre);
            var trofferDisc = Prefab($"{LevelPrefabs}/TrofferDisc.prefab", BuildTrofferDisc);
            var trofferBatten = Prefab($"{LevelPrefabs}/TrofferBatten.prefab", BuildTrofferBatten);
            var hatch = Prefab($"{LevelPrefabs}/Hatch.prefab", BuildHatch);
            var window = Prefab($"{LevelPrefabs}/Window.prefab", () => BuildWindow("Window", "window", LevelMetrics.WindowWidth));
            var windowNarrow = Prefab($"{LevelPrefabs}/WindowNarrow.prefab", () => BuildWindow("WindowNarrow", "window_narrow", LevelMetrics.NarrowWindowWidth)); // (Tools/Blender/window_narrow.py)
            var exitSign = Prefab($"{LevelPrefabs}/ExitSign.prefab", BuildExitSign);
            // a hospital's signs, one prefab a design: WaySign (blue), WaySignSteel, WaySignSage…
            GameObject[] Signs(string name, System.Func<Stealth.Level.SignDesign, GameObject> build) =>
                System.Array.ConvertAll((Stealth.Level.SignDesign[])System.Enum.GetValues(typeof(Stealth.Level.SignDesign)),
                    d => Prefab($"{LevelPrefabs}/{name}{(d == Stealth.Level.SignDesign.Blue ? "" : d.ToString())}.prefab", () => build(d)));
            var waySigns = Signs("WaySign", WayfindingBuilder.BuildWaySign);
            var floorSigns = Signs("FloorSign", WayfindingBuilder.BuildFloorSign);
            var roomPlates = Signs("RoomPlate", WayfindingBuilder.BuildRoomPlate);

            string p = PropPrefabs + "/";
            var desk = Prefab(p + "Desk.prefab", () => Opening(PropObject("Desk", "desk", "PropBody", "PropAccent", "PropScreen"))); // the pedestal's drawers open (office_desks.py)
            var chair = Prefab(p + "Chair.prefab", () => Rolling(PropObject("Chair", "chair", "PropAccent", "PropBody", "PropScreen"), 0.47f)); // (the foam at 0.49 gives: office_seating.py)
            var rack = Prefab(p + "ServerRack.prefab", () => PropObject("ServerRack", "server_rack", "Rack", "Rack", "RackLights"));
            var cabinet = Prefab(p + "Cabinet.prefab", () =>
            {
                return Opening(PropObject("Cabinet", "cabinet", "PropBody", "PropAccent", "PropScreen")); // the drawers slide out (BodyDrawer0..2)
            });
            var meeting = Prefab(p + "MeetingTable.prefab", () => PropObject("MeetingTable", "meeting_table", "PropBody", "PropAccent", "PropScreen"));
            var plant = Prefab(p + "Plant.prefab", () => PropObject("Plant", "plant", "Plant", "PlantPot", "Plant"));
            var kitchen = Prefab(p + "KitchenCounter.prefab", () => Opening(PropObject("KitchenCounter", "kitchen_counter", "PropBody", "PropAccent", "PropAccent"))); // its doors open (BodyDoor0..3)
            var shelf = Prefab(p + "Shelf.prefab", () => PropObject("Shelf", "shelf", "Rack", "Cardboard", "PropScreen"));
            var boxes = Prefab(p + "Boxes.prefab", () => PropObject("Boxes", "boxes", "Cardboard", "Cardboard", "Cardboard"));
            var cooler = Prefab(p + "WaterCooler.prefab", () => PropObject("WaterCooler", "water_cooler", "PropBody", "PropAccent", "Water"));
            var board = Prefab(p + "Whiteboard.prefab", () => PropObject("Whiteboard", "whiteboard", "Ceiling", "PropAccent", "PropScreen"));
            var sofa = Prefab(p + "Sofa.prefab", () => PropObject("Sofa", "sofa", "Fabric", "PropAccent", "PropAccent"));
            var stall = Prefab(p + "ToiletStall.prefab", () =>
            {
                var go = Opening(PropObject("ToiletStall", "toilet_stall", "Stall", "Ceiling", "Ceiling")); // the door swings open (BodyDoor0; on the left seen from the front, Storage's own side: its continuous hinge)
                var storage = go.GetComponent<Stealth.Items.Storage>();
                storage.NoLoot = true;
                return go;
            });
            var pPartition = Prefab(p + "Partition.prefab", () => PropObject("Partition", "partition", "Fabric", "PropAccent", "PropAccent"));
            // the model's books came off (they looked like things to take): books in muted covers fill the boards, a real one stands among them now and then (PropFiller, PropDressing)
            var pBookshelf = Prefab(p + "Bookshelf.prefab", () => FillerBuilder.ShelfFiller(BookSpots(Strip(Strip(PropObject("Bookshelf", "bookshelf", "Wood", "Folders", "Folders"), "Accent"), "Trim"))));
            var pPrinter = Prefab(p + "Printer.prefab", () => PropObject("Printer", "printer", "Ceiling", "PropAccent", "PropScreen"));
            var pFridge = Prefab(p + "Fridge.prefab", () => Opening(PropObject("Fridge", "fridge", "Ceiling", "Metal", "Metal"))); // fridge and freezer doors open
            var pCoffeeMachine = Prefab(p + "CoffeeMachine.prefab", () => PropObject("CoffeeMachine", "coffee_machine", "Rack", "Metal", "ApplianceDisplay"));
            var pRoundTable = Prefab(p + "RoundTable.prefab", () => PropObject("RoundTable", "round_table", "Wood", "Metal", "Metal"));
            var pArmchair = Prefab(p + "Armchair.prefab", () => PropObject("Armchair", "armchair", "Fabric", "PropAccent", "PropAccent"));
            var pCoffeeTable = Prefab(p + "CoffeeTable.prefab", () => PropObject("CoffeeTable", "coffee_table", "Wood", "Metal", "Metal"));
            var pTvStand = Prefab(p + "TvStand.prefab", () => Opening(PropObject("TvStand", "tv_stand", "Wood", "Rack", "PropScreen")));
            var pReceptionDesk = Prefab(p + "ReceptionDesk.prefab", () =>
            {
                var go = Opening(PropObject("ReceptionDesk", "reception_desk", "Wood", "Ceiling", "PropScreen"));
                go.GetComponent<Stealth.Items.Storage>().OpensBack = true; // the pedestal's drawers face the receptionist
                return go;
            });
            var pTrashBin = Prefab(p + "TrashBin.prefab", () => PropObject("TrashBin", "trash_bin", "Metal", "PropAccent", "PropAccent"));
            // the bare stand (office_boards.py): coats hung on it looked like things to take
            var pCoatRack = Prefab(p + "CoatRack.prefab", () => PropObject("CoatRack", "coat_rack", "Wood", "Metal", "Metal"));
            var pLockers = Prefab(p + "Lockers.prefab", () =>
            {
                var go = PropObject("Lockers", "lockers", "Lockers", "PropAccent", "PropAccent");
                go.AddComponent<Stealth.Items.Storage>().Individual = true; // the doors swing open (BodyDoor0..1: two — from the middle)
                return go;
            });
            var pPallet = Prefab(p + "Pallet.prefab", () => PropObject("Pallet", "pallet", "Cardboard", "Wood", "Wood"));
            var pWashBasin = Prefab(p + "WashBasin.prefab", () => PropObject("WashBasin", "wash_basin", "Ceiling", "Metal", "Mirror"));
            var pVendingMachine = Prefab(p + "VendingMachine.prefab", () =>
            {
                var go = PropObject("VendingMachine", "vending_machine", "Vending", "PropAccent", "VendingGlass");
                var realistic = RealisticModel(go, "vending_window", "Vending", "PropAccent");
                VariantsBuilder.VendingGoods(go, realistic);
                BayLight(go, realistic);
                // Shines forward and a bit down, away from the wall it stands at: nothing reaches the next room or floor.
                var glow = Lamp(go.transform, "Glow", new Vector3(0f, 1.2f, 0.5f), Quaternion.Euler(25f, 0f, 0f), LightType.Spot, new Color(0.7f, 0.85f, 1f), 0.8f, 2.6f);
                glow.spotAngle = 120f;
                glow.innerSpotAngle = 60f;
                return go;
            });
            var pPingPong = Prefab(p + "PingPongTable.prefab", () => PropObject("PingPongTable", "ping_pong_table", "PingPong", "Ceiling", "Ceiling"));
            var pBeanBag = Prefab(p + "BeanBag.prefab", () => PropObject("BeanBag", "bean_bag", "BeanBag", "BeanBag", "BeanBag"));
            // (one designed cabinet for every style, game_room.py: the realistic arcade_cabinet of machines.py it used to
            // swap in for the default style is the same cabinet with less in it)
            var pArcade = Prefab(p + "ArcadeMachine.prefab", () => PropObject("ArcadeMachine", "arcade_machine", "Arcade", "PropAccent", "PropScreen"));
            var pSafe = Prefab(p + "Safe.prefab", () =>
            {
                // Tools/Blender/safe.py: hollow, its door opens once the dial is cracked (Items.Storage, locked by SafeBox),
                // the dial turns on the door itself; the lamp turns from red to green (SafeBox keeps it out of the merged furniture)
                var go = Opening(PropObject("Safe", "safe", "SafeMetal", "Metal", "Keypad"));
                go.GetComponent<Stealth.Items.Storage>().NoLoot = true; // (it fills itself when cracked)
                var box = go.AddComponent<Stealth.Items.SafeBox>();
                box.Keypad = go.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("EyeLamp"));
                box.Digits = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("EyeDigit")).OrderBy(r => r.name).ToArray();
                box.CodePad = CodeSafesBuilder.BuildSafeKeypad(go, box); // (hidden: a code safe shows it in the dial's place, SafeBox.SetCode)
                return go;
            });
            var pTerminal = Prefab(p + "Terminal.prefab", () =>
            {
                // Two looks on one desk's place (Tools/Blender/terminals.py): the robots' control console (hacking, cameras)
                // and the storage door's access kiosk; SecurityTerminal shows the one for its kind. The screens glow in the
                // terminal's colour (SecurityTerminal keeps them out of the merged furniture).
                var go = PropObject("Terminal", "terminal_console", "PropBody", "PropAccent", "Keypad");
                var console = go.transform.GetChild(0).gameObject;
                console.name = "Console";
                var access = Model("terminal_access");
                access.name = "Access";
                access.transform.SetParent(go.transform, false);
                Paint(access, "Metal", "PropAccent", "Keypad");
                foreach (var mf in access.GetComponentsInChildren<MeshFilter>(true)) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                access.SetActive(false);
                // a charging room's overload terminal: the room's charge controller (terminals.py overload_terminal_parts) — a
                // screen that shows the room, and one big power dial; its parts' materials by name (PartSurfaces "Terminal/…")
                var overload = Model("terminal_overload");
                overload.name = "Overload";
                overload.transform.SetParent(go.transform, false);
                Paint(overload, "Metal", "PropAccent", "Keypad");
                foreach (var mf in overload.GetComponentsInChildren<MeshFilter>(true)) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                overload.SetActive(false);
                var terminal = go.AddComponent<Stealth.Level.SecurityTerminal>();
                terminal.Console = console;
                terminal.Access = access;
                terminal.Overload = overload;
                terminal.FirePrefab = FireBuilder.BuildElectricFire();
                {
                    var parts = overload.GetComponentsInChildren<MeshRenderer>(true);
                    terminal.OverloadScreens = parts.FirstOrDefault(r => r.name.StartsWith("Eye") && !r.name.StartsWith("EyeScreen"));
                    terminal.OverloadPictures = parts.FirstOrDefault(r => r.name.StartsWith("EyeScreen"));
                    var knob = parts.FirstOrDefault(r => r.name.StartsWith("BodyDial"));
                    if (terminal.OverloadScreens == null || terminal.OverloadPictures == null || knob == null)
                        Debug.LogWarning("Terminal: terminal_overload.fbx lacks its lamps (Eye), its screen (EyeScreen) or its dial (BodyDial…)");
                    if (terminal.OverloadPictures != null)
                    {
                        var (frame, size) = ScreensBuilder.ScreenFrame(go.transform, (MeshRenderer)terminal.OverloadPictures, terminal.OverloadPictures.transform);
                        terminal.OverloadFrame = frame;
                        terminal.OverloadSize = size;
                    }
                    if (knob != null)
                    {
                        // the dial's frame: on the knob's middle, facing into the panel as a screen's frame does (a hand takes it there, LookFrom has it in the picture)
                        var b = ScreensBuilder.BoundsIn(go.transform, knob);
                        var dial = Child(overload.transform, "DialFrame").transform;
                        dial.position = go.transform.TransformPoint(new Vector3(b.center.x, b.center.y, b.max.z));
                        dial.rotation = go.transform.rotation * Quaternion.LookRotation(Vector3.back, Vector3.up);
                        terminal.DialFrame = dial;
                        terminal.DialSize = new Vector2(0.3f, 0.3f);
                    }
                }
                terminal.Screens = console.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("Eye") && !r.name.StartsWith("EyeScreen"));
                terminal.AccessScreens = access.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("Eye") && !r.name.StartsWith("EyeScreen"));
                // the monitors show the kind's picture (Tools/Art/generate_screens.py) through a glowing screen material — one by
                // one: as many as its work needs (the cameras' feeds, the floors' maps, the hacking list: MonitorRules)
                var screenMat = TerminalScreenMaterial();
                terminal.AccessPictures = access.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("EyeScreen"));
                if (terminal.AccessPictures != null) terminal.AccessPictures.sharedMaterial = screenMat;
                if (terminal.OverloadPictures != null) terminal.OverloadPictures.sharedMaterial = screenMat;
                ScreensBuilder.BuildTerminalMonitors(go, console, access, terminal, screenMat);
                // the console's keyboard (terminals.py, keyboard.py): between its home keys F and J, on the caps' tops —
                // the letters' part of it is where the hands are; the caps go down to the operator (+Z) a little
                terminal.Keyboard = Child(console.transform, "Keyboard", new Vector3(0.183f, 0.772f, 0.2135f)).transform;
                terminal.Keyboard.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.075f, -1f), Vector3.up);
                terminal.KeysSize = new Vector2(0.24f, 0.09f);
                terminal.CamerasPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_cameras.png");
                terminal.HackingPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_hack.png");
                terminal.DoorsPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_doors.png");
                terminal.DoorsOpenPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_doors_open.png");
                terminal.MapPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_map.png");
                return go;
            });
            var pDeskLamp = Prefab(p + "DeskLamp.prefab", () =>
            {
                var go = PropObject("DeskLamp", "desk_lamp", "Metal", "LampShade", "LampLit", collider: false);
                // The light hangs well over the lamp, shining down on the desk: a pool that fades across the top. Under
                // the shade itself, a hand's breadth from the desk, the same light burnt a white disc into it (the
                // inverse square at 0.27 m) with a halo over half the screen. The lamp's own model casts no shadow
                // (the light is above it).
                NoShadows(go);
                var lamp = Lamp(go.transform, "Light", new Vector3(0f, 0.85f, 0.14f), Quaternion.Euler(84f, 0f, 0f), LightType.Spot, new Color(1f, 0.82f, 0.55f), 1.25f, 3.2f,
                    LightShadows.Soft, UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow); // small: low maps (LightBudget.Cost)
                lamp.spotAngle = 96f;
                lamp.innerSpotAngle = 24f;
                lamp.shapeRadius = LevelLightBuilder.DeskShade;
                LitFromInside(go);
                return go;
            });
            var pFloorLamp = Prefab(p + "FloorLamp.prefab", () =>
            {
                var go = PropObject("FloorLamp", "floor_lamp", "Metal", "LampShade", "LampLit");
                var lamp = Lamp(go.transform, "Light", new Vector3(0f, 1.4f, 0f), Quaternion.Euler(90f, 0f, 0f), LightType.Spot, new Color(1f, 0.8f, 0.55f), 1.4f, 4f,
                    LightShadows.Soft);
                lamp.spotAngle = 160f;
                lamp.innerSpotAngle = 90f;
                lamp.shapeRadius = LevelLightBuilder.FloorShade;
                LitFromInside(go).UpShare = FloorLampUp;
                return go;
            });

            var levelArt = DataAsset<LevelArt>(DataDir + "/LevelArt.asset", art =>
            {
                art.LevelRoot = root;
                art.WallBlock = wall;
                art.TrimBlock = trim;
                art.FloorSlab = slab;
                art.Roof = roof;
                art.OutsideGround = ground;
                art.OutsideTerrain = terrain;
                art.Fence = fence;
                art.Stairs = stairs;
                art.StairsMirrored = stairsMirrored;
                art.VentFrame = vent;
                art.HighVentFrame = highVent;
                art.SqueezeFrame = squeeze;
                art.BreachFrame = breach;
                art.HoleFrame = hole;
                art.InnerWindowFrame = innerWindow;
                art.AutoDoor = door;
                art.ShopDoor = shopDoor;
                art.VehicleDoor = vehicleDoor;
                art.RoomLight = light;
                art.BasementLight = basementLight;
                art.Troffer = troffer;
                art.TrofferLouvre = trofferLouvre;
                art.TrofferDisc = trofferDisc;
                art.TrofferBatten = trofferBatten;
                art.Window = window;
                art.ExitSign = exitSign;
                art.DeskLamp = pDeskLamp;
                art.PingPongTable = pPingPong;
                art.BeanBag = pBeanBag;
                art.ArcadeMachine = pArcade;
                art.Safe = pSafe;
                art.Terminal = pTerminal;
                art.FloorLamp = pFloorLamp;
                art.Hatch = hatch;
                art.Desk = desk;
                art.Chair = chair;
                art.ServerRack = rack;
                art.Cabinet = cabinet;
                art.MeetingTable = meeting;
                art.Plant = plant;
                art.KitchenCounter = kitchen;
                art.Shelf = shelf;
                art.Boxes = boxes;
                art.WaterCooler = cooler;
                art.Whiteboard = board;
                art.Sofa = sofa;
                art.ToiletStall = stall;
                art.Partition = pPartition;
                art.Bookshelf = pBookshelf;
                art.Printer = pPrinter;
                art.Fridge = pFridge;
                art.CoffeeMachine = pCoffeeMachine;
                art.RoundTable = pRoundTable;
                art.Armchair = pArmchair;
                art.CoffeeTable = pCoffeeTable;
                art.TvStand = pTvStand;
                art.ReceptionDesk = pReceptionDesk;
                art.TrashBin = pTrashBin;
                art.CoatRack = pCoatRack;
                art.Lockers = pLockers;
                art.Pallet = pPallet;
                art.WashBasin = pWashBasin;
                art.VendingMachine = pVendingMachine;
            });
            // fields newer than the asset: filled without overwriting the rest
            Link(levelArt, ref levelArt.WindowNarrow, windowNarrow);
            Link(levelArt, ref levelArt.RoomProbe, Prefab($"{LevelPrefabs}/RoomProbe.prefab", BuildRoomProbe));
            Link(levelArt, ref levelArt.LiveMirror, Prefab($"{LevelPrefabs}/LiveMirror.prefab", MirrorsBuilder.BuildLiveMirror));
            Link(levelArt, ref levelArt.BreachFrame, breach);
            Link(levelArt, ref levelArt.BasementLight, basementLight);
            Link(levelArt, ref levelArt.HoleFrame, hole);
            Link(levelArt, ref levelArt.InnerWindowFrame, innerWindow);
            Link(levelArt, ref levelArt.HighVentFrame, highVent);
            Link(levelArt, ref levelArt.RailingBay, railingBay);
            Link(levelArt, ref levelArt.RailingBlock, railingBlock);
            Link(levelArt, ref levelArt.OutsideTerrain, terrain);
            Link(levelArt, ref levelArt.Balcony, balcony);
            Link(levelArt, ref levelArt.LiftDoor, liftDoor);
            Link(levelArt, ref levelArt.LiftCab, liftCab);
            Link(levelArt, ref levelArt.WoodDoor, woodDoor);
            Link(levelArt, ref levelArt.WoodDoubleDoor, woodDoubleDoor);
            Link(levelArt, ref levelArt.EntranceDoor, entranceDoor);
            Link(levelArt, ref levelArt.ClinicSwingDoor, clinicSwingDoor);
            Link(levelArt, ref levelArt.NarrowDoor, narrowDoor);
            Link(levelArt, ref levelArt.StairsStacked, stairsStacked);
            Link(levelArt, ref levelArt.StairsStackedMirrored, stairsStackedMirrored);
            Link(levelArt, ref levelArt.FlatDoor, flatDoor);
            Link(levelArt, ref levelArt.ShopDoor, shopDoor);
            Link(levelArt, ref levelArt.VehicleDoor, vehicleDoor);
            Link(levelArt, ref levelArt.ClinicDoor, clinicDoor);
            Link(levelArt, ref levelArt.StorageDoor, storageDoor);
            Link(levelArt, ref levelArt.FloorHole, Prefab($"{LevelPrefabs}/FloorHole.prefab", BuildFloorHole));
            Link(levelArt, ref levelArt.Displays, M("Displays"));
            Link(levelArt, ref levelArt.Mirror, M("Mirror"));
            LinkAll(levelArt, ref levelArt.WaySigns, waySigns);
            LinkAll(levelArt, ref levelArt.FloorSigns, floorSigns);
            LinkAll(levelArt, ref levelArt.RoomPlates, roomPlates);
            LinkAll(levelArt, ref levelArt.Pictures, new[] { M("BoardSheet"), M("MirrorGlass"), M("ProjectorCloth"), M("DirectorySheet") });
            LinkAll(levelArt, ref levelArt.Screens, new[] { M("PropScreen"), M("ScreenOff"), M("ScreenStatic"), M("ScreenCracked"), M("ScreenNoSignal"), M("ScreenBoot") });
            FeaturesBuilder.BuildFeatureArt(levelArt);
            CityPrefabBuilder.BuildCityArt(levelArt);
            RoomsBuilder.BuildRoomProps(levelArt);
            LooksBuilder.BuildLooks(levelArt);
            return levelArt;
        }

        /// <summary>
        /// The heavy hammer's hole in a floor (a unit square, scaled to the hole by <see cref="FloorHoles.Cut"/>; its top is
        /// the floor's level): broken lips of concrete round the edge, a little rubble on the floor below, and a carving
        /// navmesh obstacle through both floors — robots go round the hole above and round the rubble under it.
        /// </summary>
        static GameObject BuildFloorHole()
        {
            var root = new GameObject("FloorHole");
            var mat = M("Floor");
            var rng = new System.Random(0x401E);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float thick = LevelMetrics.SlabThickness;
            // the broken edge: chunks of concrete sticking a few centimetres into the hole on every side, ragged at the top
            for (int side = 0; side < 4; side++)
                for (int k = 0; k < 5; k++)
                {
                    float along = -0.4f + k * 0.2f + R(-0.04f, 0.04f);
                    float into = R(0.02f, 0.07f), h = R(0.25f, thick * 0.8f);
                    var at = side switch
                    {
                        0 => new Vector3(along, -h / 2f - R(0f, 0.04f), -0.5f + into / 2f),
                        1 => new Vector3(along, -h / 2f - R(0f, 0.04f), 0.5f - into / 2f),
                        2 => new Vector3(-0.5f + into / 2f, -h / 2f - R(0f, 0.04f), along),
                        _ => new Vector3(0.5f - into / 2f, -h / 2f - R(0f, 0.04f), along),
                    };
                    var size = side < 2 ? new Vector3(R(0.12f, 0.2f), h, into) : new Vector3(into, h, R(0.12f, 0.2f));
                    var chunk = Cube(root.transform, $"Lip{side}_{k}", at, size, mat, collider: false);
                    chunk.transform.localRotation = Quaternion.Euler(R(-12f, 12f), R(-8f, 8f), R(-12f, 12f));
                }
            // rubble on the floor below
            for (int k = 0; k < 9; k++)
            {
                float sz = R(0.06f, 0.18f);
                var at = new Vector3(R(-0.55f, 0.55f), -LevelMetrics.FloorHeight + sz * 0.4f, R(-0.55f, 0.55f));
                var chunk = Cube(root.transform, $"Rubble{k}", at, new Vector3(sz, sz * R(0.5f, 0.9f), sz * R(0.7f, 1.2f)), mat, collider: false);
                chunk.transform.localRotation = Quaternion.Euler(R(0f, 40f), R(0f, 360f), R(0f, 40f));
            }
            var obstacle = root.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, -LevelMetrics.FloorHeight / 2f, 0f);
            obstacle.size = new Vector3(1.1f, LevelMetrics.FloorHeight + 0.6f, 1.1f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            return root;
        }

        static GameObject BuildLevelRoot()
        {
            var root = new GameObject("LevelRoot");
            root.AddComponent<LightBudget>(); // only the lamps that fit the shadow atlas are drawn
            // the detectors' fields over the view: it feeds the full-screen pass FieldContour (StylesBuilder.AddFieldFeature)
            root.AddComponent<FieldContours>();
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << LevelMetrics.CeilingLayer | LevelMetrics.AimMask);
            return root;
        }

        /// <summary>A unit cube with a material: scaled to size by the level builder.</summary>
        /// <summary>
        /// Structure block (wall, slab, roof). Casts shadows from both faces: walls and slabs are what keeps the moon and
        /// the lamps of other rooms out — without them light shines straight through the building.
        /// </summary>
        internal static GameObject Block(string name, Material mat, bool collider = true, int layer = 0)
        {
            var go = Cube(null, name, Vector3.zero, Vector3.one, mat, collider);
            go.layer = layer;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            return go;
        }

        /// <summary>Sounds passing through this piece are muffled as <paramref name="material"/> (Data/Config/Perception).</summary>
        internal static GameObject Muffles(GameObject go, SoundMaterial material)
        {
            go.AddComponent<SoundBlocker>().Material = material;
            return go;
        }

        /// <summary>Invisible wall around the yard (scaled by the builder). Ceiling layer: not part of the navmesh.</summary>
        static GameObject BuildFence()
        {
            var go = new GameObject("Fence") { layer = LevelMetrics.CeilingLayer };
            go.AddComponent<BoxCollider>().size = Vector3.one;
            return go;
        }

        /// <summary>
        /// U-shaped staircase from <see cref="StairGeometry"/>. The mirrored variant flips the corner frame (u → -x);
        /// the level builder picks the variant so that instances are only rotated.
        /// The whole staircase is NavMesh area "Stairs": robots without legs cannot use it.
        /// </summary>
        static GameObject BuildStairs(string name, bool mirrored, bool stacked = false)
        {
            var root = new GameObject(name);
            var mod = root.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = LevelMetrics.StairsArea;
            foreach (var box in StairGeometry.Boxes(stacked))
            {
                var c = box.Center;
                if (mirrored) c.x = -c.x;
                Cube(root.transform, box.Name, c, box.Size, M("DoorFrame"));
            }
            StairsBuilder.AddStairLooks(root, mirrored, stacked); // what is seen: one of the built looks over these boxes
            return root;
        }

        /// <summary>
        /// A ventilation duct through the wall (modelled along local X; the sill is a wall piece): a sheet-metal lining inside
        /// the hole, a flange on both faces, and the grille someone unscrewed leaning against the wall. A high one sits under
        /// the ceiling with a stack of two crates under it on both sides (the only colliders here): jump onto the low crate,
        /// onto the high one, crouch and step into the duct.
        /// </summary>
        static GameObject BuildVentFrame(bool high)
        {
            var root = new GameObject(high ? "HighVentFrame" : "VentFrame");
            float w = LevelMetrics.ClearWidth(LevelMetrics.VentWidth), h = LevelMetrics.VentHeight, y0 = high ? LevelMetrics.HighVentSill : LevelMetrics.VentSill;
            float t = LevelMetrics.WallThickness, sheet = 0.02f, flange = 0.07f;
            // the lining and the flanges round the hole on both faces (Tools/Blender/vent.py vent_duct: folded seams, screws)
            var duct = Model("vent_duct");
            duct.transform.SetParent(root.transform, false);
            duct.transform.localPosition = new Vector3(0f, y0, 0f);
            Paint(duct, "Metal", "Metal", "Metal");
            // the grille: a frame with louvres (vent_grille, its foot at its origin, sized to its place) — shut in the hole on
            // side A (its collider keeps everyone out) until a player works it loose (VentGrille), then leaning on the wall
            // beside the hole (a high vent's: on the desk under it)
            float gw = w * 0.9f, gh = h * 0.9f;
            GameObject Louvres(Transform grille, float lw, float lh)
            {
                var g = Model("vent_grille");
                g.transform.SetParent(grille, false);
                g.transform.localScale = new Vector3(lw / (w - 2f * sheet), lh / (h - 2f * sheet), 1f);
                Paint(g, "Metal", "Metal", "Metal");
                return g;
            }
            var removed = new GameObject("GrilleRemoved").transform;
            removed.SetParent(root.transform, false);
            removed.localPosition = high ? new Vector3(w / 2f + flange + gw / 2f + 0.06f, LevelMetrics.DeskTop, t / 2f + 0.25f)
                : new Vector3(w / 2f + flange + gw / 2f + 0.06f, 0f, t / 2f + 0.25f); // the top rests on the wall face
            removed.localRotation = Quaternion.Euler(-10f, 0f, 0f); // its foot down, its top against the wall
            foreach (var screw in Parts(Louvres(removed, gw, gh * (high ? 0.8f : 1f)), "Screw").ToList())
                Object.DestroyImmediate(screw.gameObject); // (they are in a pocket)
            removed.gameObject.SetActive(false);
            removed.gameObject.AddComponent<KeepUnmerged>(); // shown and hidden in play: never merged
            var mounted = new GameObject("GrilleMounted").transform;
            mounted.SetParent(root.transform, false);
            mounted.localPosition = new Vector3(0f, y0 + sheet, t / 2f - 0.01f);
            var shutGrille = Louvres(mounted, w - 2f * sheet, h - 2f * sheet);
            // each screw under a pivot of its own in the cross of its head: it is turned out about its middle (VentGrille)
            var screws = Parts(shutGrille, "Screw").ToList().ConvertAll(r =>
            {
                var b = r.bounds;
                var pivot = Child(mounted, r.name + "Pivot").transform;
                pivot.position = new Vector3(b.center.x, b.center.y, b.max.z - 0.002f);
                r.transform.SetParent(pivot, true);
                return pivot;
            });
            mounted.gameObject.AddComponent<KeepUnmerged>();
            var shut = mounted.gameObject.AddComponent<BoxCollider>();
            shut.center = new Vector3(0f, (h - 2f * sheet) / 2f, 0f);
            shut.size = new Vector3(w - 2f * sheet, h - 2f * sheet, 0.06f);
            var hole = Child(root.transform, "Hole", new Vector3(0f, y0 + h / 2f, 0f)).transform;
            var vent = root.AddComponent<VentGrille>();
            vent.Mounted = mounted.gameObject;
            vent.Removed = removed.gameObject;
            vent.Hole = hole;
            vent.Screws = screws.ToArray();
            return root;
        }

        /// <summary>The wall the inner window's frame (Tools/Blender/ruins.py) was made for, metres thick: the prefab stretches it across today's.</summary>
        const float RuinWall = 0.2f;

        /// <summary>How many ways a hole in a wall broke (ruins.py VARIANTS).</summary>
        const int RuinVariants = 3;

        /// <summary>
        /// A breach or a hole knocked through a wall (Tools/Blender/ruins.py breach_k / hole_k): toothed brickwork in the
        /// wall's thickness, the mortar behind it, heaps of rubble on both faces — in <see cref="RuinVariants"/> variants
        /// (<see cref="RuinFrame"/>: the house shows one) — and on each face the torn plaster round the hole
        /// (<see cref="RuinSkin"/>), which the style dresses in the room's wall finish. Along local X, no colliders (the wall
        /// pieces keep the shape). A hole also keeps robots out with a navmesh volume: a player crawls through, a robot does not.
        /// </summary>
        static GameObject BuildRuin(string name, string model, float nominal, float height, bool robotsOut)
        {
            var root = new GameObject(name);
            float w = LevelMetrics.ClearWidth(nominal), wall = LevelMetrics.WallThickness;
            var brick = SurfacesBuilder.RuinMaterial("Ruin_Brick", "stone", "8A4A36");
            var mortar = SurfacesBuilder.RuinMaterial("Ruin_Mortar", "stone", "8C8880");
            var plaster = SurfacesBuilder.RuinMaterial("Ruin_Plaster", "paper", "CFCBC0");
            var frame = root.AddComponent<RuinFrame>();
            frame.Variants = new GameObject[RuinVariants];
            frame.Skins = new MeshRenderer[RuinVariants * 2];
            for (int k = 0; k < RuinVariants; k++)
            {
                var variant = Child(root.transform, $"V{k}", Vector3.zero);
                var m = Model($"{model}_{k}");
                m.name = "Rubble";
                m.transform.SetParent(variant.transform, false);
                foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = r.gameObject.name;
                    r.sharedMaterial = n.StartsWith("Brick") ? brick : n.StartsWith("Mortar") ? mortar : n.StartsWith("Plaster") ? plaster : M("Metal");
                }
                // the plaster skin on both faces: the bare wall's material here, the room's wall finish once StyleDecor
                // dresses it (its +Z looks out of the wall)
                var skin = RuinSkin(w, height, 7919 * (k + 1) + (robotsOut ? 104729 : 0), $"{model}_skin_{k}");
                for (int f = 0; f < 2; f++)
                {
                    var part = Child(variant.transform, f == 0 ? "SkinFront" : "SkinBack", new Vector3(0f, 0f, f == 0 ? -wall / 2f : wall / 2f));
                    if (f == 0) part.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    part.AddComponent<MeshFilter>().sharedMesh = skin;
                    var r = part.AddComponent<MeshRenderer>();
                    r.sharedMaterial = M("Wall");
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    frame.Skins[2 * k + f] = r;
                }
                frame.Variants[k] = variant;
                variant.SetActive(k == 0);
            }
            if (robotsOut)
            {
                var block = root.AddComponent<NavMeshModifierVolume>();
                block.center = new Vector3(0f, 1.2f, 0f);
                block.size = new Vector3(w + 0.6f, 2.4f, 1.6f);
                block.area = 1; // Not Walkable
            }
            return root;
        }

        /// <summary>
        /// The plaster left round a hole in a wall, on one face: a strip from the opening's straight edge (up one jamb, along
        /// the head, down the other) into the gap to a torn line — a few centimetres here, nothing there — with the thickness
        /// of the coat along the tear. In the face's own frame: x along the wall, y up, the face at z 0 looking along +Z.
        /// </summary>
        static Mesh RuinSkin(float width, float height, int seed, string asset)
        {
            const float step = 0.045f, coat = 0.014f;
            var rng = new System.Random(seed);
            float hw = width / 2f;
            // the path round the opening and the way into the gap at every point of it
            var path = new List<(Vector2 at, Vector2 into)>();
            for (float y = 0f; y < height - 0.001f; y += step) path.Add((new Vector2(-hw, y), Vector2.right));
            path.Add((new Vector2(-hw, height), new Vector2(1f, -1f).normalized));
            for (float x = -hw + step; x < hw - 0.001f; x += step) path.Add((new Vector2(x, height), Vector2.down));
            path.Add((new Vector2(hw, height), new Vector2(-1f, -1f).normalized));
            for (float y = height - step; y > 0.001f; y -= step) path.Add((new Vector2(hw, y), Vector2.left));
            path.Add((new Vector2(hw, 0f), Vector2.left));

            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f) (b, c) = (c, b);
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
            }
            float depth = 0.02f, target = 0.03f;
            Vector3 lastOuter = default, lastInner = default;
            for (int i = 0; i < path.Count; i++)
            {
                // the tear wanders: stretches where the coat held, bites where it came away to the edge
                if (rng.NextDouble() < 0.22) target = rng.NextDouble() < 0.3 ? 0.004f : 0.015f + (float)rng.NextDouble() * 0.06f;
                depth = Mathf.Clamp(Mathf.Lerp(depth, target, 0.55f) + ((float)rng.NextDouble() - 0.5f) * 0.016f, 0.003f, 0.08f);
                var (at, into) = path[i];
                Vector3 outer = at, inner = at + into * depth;
                if (i > 0)
                {
                    Tri(lastOuter, outer, inner, Vector3.forward);
                    Tri(lastOuter, inner, lastInner, Vector3.forward);
                    // the coat's thickness along the tear, looking into the gap
                    var back = Vector3.back * coat;
                    var gap = (Vector3)((path[i - 1].into + into) * 0.5f);
                    Tri(lastInner, inner, inner + back, gap);
                    Tri(lastInner, inner + back, lastInner + back, gap);
                }
                lastOuter = outer;
                lastInner = inner;
            }
            var mesh = new Mesh { name = asset };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var uv = new List<Vector2>(verts.Count);
            foreach (var v in verts) uv.Add(new Vector2(v.x, v.y));
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EnsureFolder(Root + "/Art/Models/Level");
            return FeaturesBuilder.SaveMesh(mesh, Root + $"/Art/Models/Level/{asset}.asset");
        }

        /// <summary>The frame of a window between rooms without its glass (Tools/Blender/ruins.py), along local X, no collider.</summary>
        static GameObject BuildInnerWindowFrame()
        {
            var root = new GameObject("InnerWindowFrame");
            var m = Model("inner_window_frame");
            m.name = "Frame";
            m.transform.SetParent(root.transform, false);
            m.transform.localScale = new Vector3(1f, 1f, LevelMetrics.WallThickness / RuinWall); // on both faces of today's wall
            Paint(m, "WindowFrame", "WindowFrame", "WindowFrame");
            return root;
        }

        /// <summary>
        /// Frame of a narrow slot (both faces of the wall, along local X, no collider) and a navmesh volume that keeps
        /// robots out of it: a player squeezes through, a robot does not.
        /// </summary>
        static GameObject BuildSqueezeFrame()
        {
            var root = new GameObject("SqueezeFrame");
            float w = LevelMetrics.ClearWidth(LevelMetrics.SqueezeWidth), h = LevelMetrics.DoorHeight;
            foreach (float z in new[] { LevelMetrics.WallThickness / 2f + 0.02f, -(LevelMetrics.WallThickness / 2f + 0.02f) })
            {
                ChamferBox(root.transform, "Top", new Vector3(0, h, z), new Vector3(w + 0.12f, 0.06f, 0.04f), M("DoorFrame"));
                ChamferBox(root.transform, "Left", new Vector3(-w / 2f - 0.03f, h / 2f, z), new Vector3(0.06f, h, 0.04f), M("DoorFrame"));
                ChamferBox(root.transform, "Right", new Vector3(w / 2f + 0.03f, h / 2f, z), new Vector3(0.06f, h, 0.04f), M("DoorFrame"));
            }
            var block = root.AddComponent<NavMeshModifierVolume>();
            block.center = new Vector3(0f, 1.2f, 0f);
            block.size = new Vector3(w + 0.6f, 2.4f, 1.6f);
            block.area = 1; // Not Walkable
            return root;
        }

        /// <summary>
        /// A balcony of the apartment block (+Z out of the house, origin on the wall's outer face at the floor): a concrete slab
        /// 3.2 x 1.1 m, a solid parapet 1 m high along its front and ends with a steel handrail on it. One can jump off it
        /// (down into the yard, a hard landing from high up): its solid part stops at <see cref="BalconyClimb"/>, under a jump.
        /// </summary>
        static GameObject BuildBalcony()
        {
            var root = new GameObject("Balcony");
            const float L = 3.2f, D = 1.1f, slab = 0.18f, wall = 0.08f;
            // the look: Tools/Blender/balcony.py (a chamfered slab with a drip groove, parapet panels with recessed fields and
            // a coping, a steel handrail on posts); the solid parts: the same boxes as ever
            var model = Model("balcony");
            model.transform.SetParent(root.transform, false);
            Paint(model, "Wall", "Metal", "Metal");
            void Solid(Vector3 c, Vector3 size)
            {
                var b = root.AddComponent<BoxCollider>();
                b.center = c;
                b.size = size;
            }
            Solid(new Vector3(0f, -slab / 2f, D / 2f), new Vector3(L, slab, D));
            // the parapet's solid part is lower than it looks (the handrail on top is for the eye): a jump (1.05 m) clears it
            const float solid = BalconyClimb;
            Solid(new Vector3(0f, solid / 2f, D - wall / 2f), new Vector3(L, solid, wall));
            foreach (float x in new[] { -1f, 1f })
                Solid(new Vector3(x * (L / 2f - wall / 2f), solid / 2f, (D - wall) / 2f), new Vector3(wall, solid, D - wall));
            return root;
        }

        /// <summary>The height of a balcony parapet's collider, metres: under a jump, so one can jump off the balcony.</summary>
        const float BalconyClimb = 0.75f;

        /// <summary>A desk's chair that rolls up to a console with its sitter; <paramref name="seat"/>: its seat's top under them.</summary>
        internal static GameObject Rolling(GameObject go, float seat)
        {
            go.AddComponent<DeskChair>().SeatTop = seat;
            return go;
        }

        /// <summary>
        /// Furniture whose BodyDoor{n} / BodyDrawer{n} parts open for real (Items.Storage). A drawer whose front stands
        /// high gets a floor close under the front's top (<see cref="Stealth.Items.StorageMath.DrawerFloor"/>: a board in
        /// the drawer, with a collider — loot lies and falls on it): on the model's own bottom, a third of a metre under
        /// the front's top at chest height, the front hid the loot from a standing player.
        /// </summary>
        /// <summary>As <see cref="Opening(GameObject)"/>, the parts facing the back for a kind that opens there (<see cref="PropOpening.OpensAtBack"/>).</summary>
        internal static GameObject Opening(GameObject go, PropKind kind)
        {
            Opening(go);
            go.GetComponent<Stealth.Items.Storage>().OpensBack = PropOpening.OpensAtBack.Contains(kind);
            return go;
        }

        internal static GameObject Opening(GameObject go)
        {
            go.AddComponent<Stealth.Items.Storage>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("BodyDrawer")) continue;
                var mf = t.GetComponent<MeshFilter>();
                var mr = t.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null) continue;
                var points = mf.sharedMesh.vertices.Select(v => go.transform.InverseTransformPoint(t.TransformPoint(v))).ToArray();
                if (points.Length == 0) continue;
                var b = new Bounds(points[0], Vector3.zero);
                foreach (var q in points) b.Encapsulate(q);
                float floor = Stealth.Items.StorageMath.DrawerFloor(b, 0f);
                if (floor < b.min.y + 0.06f) continue; // the model's own bottom will do
                // the tray: what lies well behind the front (the front and its handle are wider and stand before it)
                var tray = points.Where(q => q.z < b.max.z - 0.08f && q.y < floor).ToArray();
                if (tray.Length == 0) continue;
                float x0 = tray.Min(q => q.x), x1 = tray.Max(q => q.x), z0 = tray.Min(q => q.z), z1 = b.max.z - 0.06f;
                if (x1 - x0 < 0.12f || z1 - z0 < 0.12f) continue;
                var size = new Vector3(x1 - x0 - 0.04f, 0.014f, z1 - z0 - 0.03f);
                var board = ChamferBox(go.transform, "DrawerFloor", new Vector3((x0 + x1) / 2f, floor - 0.007f, (z0 + 0.03f + z1) / 2f), size, mr.sharedMaterial, 0.003f);
                board.AddComponent<BoxCollider>().size = size;
                board.transform.SetParent(t, true); // it slides with the drawer
            }
            return go;
        }

        /// <summary>A lift button: steel bezel, a pale button, its lamp ring glowing (hidden while unlit).</summary>
        internal static void PaintLiftButton(GameObject button)
        {
            Paint(button, "PropBody", "Metal", "LampBulb");
            NoShadows(button);
            foreach (var r in Parts(button, "Eye")) r.enabled = false;
        }

        /// <summary>
        /// The lift's cab (root on the ground floor in the well, +Z to the landings; <see cref="LiftCab.Car"/> rides): its
        /// model (Tools/Blender/doors.py lift_cab), box colliders for the floor, walls, the front returns, the header and the
        /// ceiling, a small lamp under the ceiling, the floor buttons' panel on the right front return with eight buttons
        /// bottom up (those over the house's storeys are hidden). Left out of the navmesh: robots never ride.
        /// </summary>
        static GameObject BuildLiftCab()
        {
            var root = new GameObject("LiftCab");
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            root.AddComponent<KeepUnmerged>(); // it rides: never batched
            var cab = root.AddComponent<LiftCab>();
            const float W = 2.6f, D = 2.1f, H = 2.4f, T = 0.05f, Door = 1.1f;
            cab.HalfSize = new Vector2(W / 2f, D / 2f);
            var car = new GameObject("Car").transform;
            car.SetParent(root.transform, false);
            cab.Car = car;
            var model = Model("lift_cab");
            model.transform.SetParent(car, false);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                r.sharedMaterial = M(n.StartsWith("Eye") ? "LampBulb" : n.StartsWith("Accent") ? "Metal" : n.StartsWith("Floor") ? "LiftFloor" : "LiftSteel");
                r.shadowCastingMode = n.StartsWith("Eye") ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            void Box(string name, Vector3 c, Vector3 size)
            {
                var b = Child(car, name, Vector3.zero).AddComponent<BoxCollider>();
                b.center = c;
                b.size = size;
            }
            float ret = (W - Door) / 2f;
            Box("FloorCollider", new Vector3(0f, -0.03f, 0f), new Vector3(W, 0.06f, D));
            Box("BackCollider", new Vector3(0f, H / 2f, -D / 2f - T / 2f), new Vector3(W + 2f * T, H, T));
            foreach (float x in new[] { -1f, 1f })
            {
                Box("SideCollider", new Vector3(x * (W / 2f + T / 2f), H / 2f, 0f), new Vector3(T, H, D + 2f * T));
                Box("ReturnCollider", new Vector3(x * (W / 2f - ret / 2f), H / 2f, D / 2f + T / 2f), new Vector3(ret, H, T));
            }
            Box("HeaderCollider", new Vector3(0f, 2.3f + (H - 2.3f) / 2f, D / 2f + T / 2f), new Vector3(Door, H - 2.3f, T));
            Box("CeilingCollider", new Vector3(0f, H + T / 2f, 0f), new Vector3(W + 2f * T, T, D + 2f * T));
            // the cab's ceiling light fills the whole cab: a 30° spot lit a patch of the black floor, and the cab — outside
            // every room — gets no room fill, so its steel walls stayed black (play of P47, 2026-12-05); no shadows: its range
            // (2.5 m from the ceiling) ends at the cab's own floor and walls, short of the landing and the rooms by the shaft
            var cabLight = Lamp(car, "Lamp", new Vector3(0f, H - 0.08f, 0f), Quaternion.Euler(90f, 0f, 0f), LightType.Spot, new Color(1f, 0.93f, 0.82f), 4.5f, 2.5f);
            cabLight.spotAngle = 160f;
            cabLight.innerSpotAngle = 110f;
            // the floor buttons' panel on the inside of the right front return, facing into the cab
            var cop = Model("lift_cop");
            cop.name = "Panel";
            cop.transform.SetParent(car, false);
            float px = W / 2f - ret / 2f;
            cop.transform.localPosition = new Vector3(px, 1.2f, D / 2f);
            cop.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Paint(cop, "Metal", "Metal", "PropScreen");
            NoShadows(cop);
            var buttons = new List<LiftButton>();
            for (int i = 0; i < 8; i++)
            {
                var b = Model("lift_button");
                b.name = $"Floor{i + 1}";
                b.transform.SetParent(car, false);
                b.transform.localPosition = new Vector3(px + (i % 2 == 0 ? -0.045f : 0.045f), 0.86f + (i / 2) * 0.1f, D / 2f - 0.012f);
                b.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                PaintLiftButton(b);
                var lb = b.AddComponent<LiftButton>();
                lb.InCab = true;
                lb.Cab = car;
                lb.Lamp = Parts(b, "Eye").FirstOrDefault();
                buttons.Add(lb);
            }
            cab.Buttons = buttons.ToArray();
            return root;
        }

        internal static Material TerminalScreenMaterial()
        {
            var m = Mat("Props", "TerminalScreen", new Color(0.3f, 0.3f, 0.3f), Color.white * 1.2f, smoothness: 0.85f);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_hack.png");
            if (tex != null && m.GetTexture("_EmissionMap") != tex)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_EmissionMap", tex);
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        /// <summary>Facade window; the glass lets the moonlight in (no shadow), the blinds stripe it.</summary>
        static GameObject BuildWindow(string name, string file, float width)
        {
            var go = PropObject(name, file, "Blinds", "WindowFrame", "Window", collider: false);
            foreach (var r in Parts(go, "Eye")) r.shadowCastingMode = ShadowCastingMode.Off; // the moon shines in through it
            // the glass fills the wall's hole: bodies and items stop at it, sight and light pass (it is glass);
            // sound comes through muffled like a door
            var glass = go.AddComponent<BoxCollider>();
            glass.size = new Vector3(width, LevelMetrics.WindowHeight, LevelMetrics.WallThickness);
            go.AddComponent<SoundBlocker>().Material = SoundMaterial.Door;
            return go;
        }

        /// <summary>Green exit sign over a door (sticks out of both faces of the wall) with a small green light.</summary>
        static GameObject BuildExitSign()
        {
            var root = new GameObject("ExitSign");
            var model = Model("exit_sign");
            model.transform.SetParent(root.transform, false);
            // (modelled for the wall it hangs on either side of, its faces 8 cm out: past the casing's cornice)
            Paint(model, "Ceiling", "ExitSignMark", "ExitSign");
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("AccentLens")) r.sharedMaterial = M("IndicatorOff");
            NoShadows(model);
            // Shines down into the doorway (both rooms): nothing goes up to the floor above.
            var glow = Lamp(root.transform, "Glow", new Vector3(0f, -0.12f, 0f), Quaternion.Euler(90f, 0f, 0f), LightType.Spot, new Color(0.35f, 1f, 0.5f), 0.35f, 2.6f);
            glow.spotAngle = 170f;
            glow.innerSpotAngle = 100f;
            return root;
        }

        /// <summary>
        /// The exit hatch, in the look of the entry's shaft lid (ShaftHatch; models Tools/Blender/hatches.py): a yellow steel
        /// angle frame in the floor with bolts, a dark pit inside it, a ribbed tread-plate lid on a hinge along the +X bar (it
        /// swings up while someone hides in the hatch, <see cref="Hatch"/>), a lifting bar at its free edge; four lamps in
        /// the frame's corners show its colour (the exit's green).
        /// </summary>
        static GameObject BuildHatch()
        {
            Material Util(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{CityPrefabBuilder.CityMaterialsDir}/{name}.mat") ?? M("Metal");
            var util = new Material[System.Enum.GetValues(typeof(UtilitySlot)).Length];
            util[(int)UtilitySlot.Warning] = Util("UtilWarning");
            util[(int)UtilitySlot.Panel] = Util("UtilPanel");
            util[(int)UtilitySlot.Dark] = Util("UtilDark");
            // as the entry's lid (ShaftHatch): the frame right round the hole (3 x 3 plan cells), the lid on a hinge at −Z, the
            // ladder below it (the passage's shaft in the sewer, SewerLocation); lamps in the frame's corners in the exit's colour
            var go = new GameObject("Hatch");
            float half = Basement.ShaftHalf, lip = 0.03f;
            FittingsBuilder.HatchModel("hatch_frame_exit", go.transform, util);
            var lid = new GameObject("Lid").transform;
            lid.SetParent(go.transform, false);
            lid.localPosition = new Vector3(0f, 0.024f, -half - lip);
            float side = 2 * half + 2 * lip;
            FittingsBuilder.HatchModel("hatch_lid_exit", lid, util);
            var plateCollider = lid.gameObject.AddComponent<BoxCollider>();
            plateCollider.center = new Vector3(0f, 0.0175f, side / 2f);
            plateCollider.size = new Vector3(side, 0.035f, side);
            go.AddComponent<KeepUnmerged>();
            var h = go.AddComponent<ShaftHatch>();
            h.Lid = lid;
            h.LidCollider = plateCollider;
            h.Exit = true;
            h.Glow = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Eye")).ToArray();
            return go;
        }

        /// <summary>
        /// Furniture: the model plus a mesh collider on every part, so the colliders follow the shape — an item on a desk
        /// next to the monitor or on a shelf is not buried inside one big bounding box and can be grabbed from any side.
        /// </summary>
        internal static GameObject PropObject(string name, string file, string body, string accent, string eye, bool collider = true)
        {
            var root = new GameObject(name);
            var model = Model(file);
            model.transform.SetParent(root.transform, false);
            LooseSpots(root, model);
            Paint(model, body, accent, eye);
            MachinePaint(model);
            if (collider)
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                    if (MachineMaterial(mf.name) is null or "MachinePrint") mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; // (a keyboard, glass, a glow: nothing to bump into)
            // a desk's monitor and its stand: a player's body goes through them (they stood in the way into the duct over the desk)
            if (collider && ScreensOnDesks.Contains(PropLooks.BaseName(name)))
            {
                foreach (var c in model.GetComponentsInChildren<MeshCollider>(true))
                    if (c.name.StartsWith("Eye") || c.name.StartsWith("AccentMonitor")) PlayersPass(c); // (a designed desk: the monitor's case and stand a part of their own)
            }
            return root; // (no maps wired here: the styles' dressing tells each part the slice of the mesh it shows)
        }

        /// <summary>
        /// A player's body goes through this part, all else meets it: its collider moves to an object of its own on
        /// <see cref="LevelMetrics.PlayersPassLayer"/> (the part's own layer says how it is drawn and merged).
        /// </summary>
        internal static void PlayersPass(MeshCollider part)
        {
            var own = Child(part.transform, "PlayersPass");
            own.layer = LevelMetrics.PlayersPassLayer;
            own.AddComponent<MeshCollider>().sharedMesh = part.sharedMesh;
            Object.DestroyImmediate(part);
        }

        /// <summary>Desks that carry screens: a player's body goes through the screens (<see cref="PlayersPass"/>).</summary>
        static readonly HashSet<string> ScreensOnDesks = new()
        {
            "Desk", "StandingDesk", "SupervisorDesk", "ExecutiveDesk", "DoctorDesk", "ReceptionDesk", "NurseStationDesk", "ConsoleDesk", "WorkTable", "StudyCarrel",
        };

        /// <summary>The material of a part printed or shining through a picture of its own (Tools/Blender/machines.py, keyboard.py), by how its name begins; null: none of these.</summary>
        internal static string MachineMaterial(string part) =>
            part.StartsWith("Keys") ? "KeyCaps" : part.StartsWith("Print") ? "MachinePrint" : part.StartsWith("Glow") ? "MachineGlow"
            : part.StartsWith("Lit") ? "MachineLit" : part.StartsWith("Pane") ? "MachinePane" : null;

        /// <summary>The rendering layer of a lit bay's own light (the project's "Light Layer 1"): only what is inside the bay takes it.</summary>
        const uint BayLayer = 1u << 1;

        /// <summary>
        /// The snack machine's bay lit as a real one: an LED strip behind the window's top shining down the shelves, so the
        /// goods are bright at the top and dimmer low, their tops lit and their undersides not (it was one even glow, a
        /// lightbox — the critic, 2026-12-14). A working light of equipment (<see cref="Stealth.Level.EquipmentLight"/>: no
        /// shadows, robots do not count it); its rendering layer keeps it on the bay's lining, shelves, spirals and goods,
        /// so it reaches neither the wall behind the machine nor its own case. What the white bay throws back about itself
        /// stays the MachineLit material's small glow.
        /// </summary>
        static void BayLight(GameObject go, GameObject model)
        {
            if (model == null) return;
            RoomsBuilder.WorkLightOn(go, RoomsBuilder.WorkLight.BehindGlass("Pane", new Color(0.92f, 0.96f, 1f), 0.3f, 1.6f, 140f, 12f, -0.03f, 0.04f));
            var equipment = go.GetComponent<Stealth.Level.EquipmentLight>();
            if (equipment == null) return;
            foreach (var light in equipment.Lights)
            {
                light.transform.SetParent(model.transform, true); // (hidden with the model where a house's own furniture stands)
                light.GetUniversalAdditionalLightData().renderingLayers = BayLayer;
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == M("MachineLit") || r.name.StartsWith("AccentCoils")) r.renderingLayerMask |= BayLayer; // (the lining, shelves and tags, and every goods model — named after its file)
        }

        internal static void MachinePaint(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = MachineMaterial(r.name);
                if (m == null) continue;
                r.sharedMaterial = M(m);
                if (m is "MachinePane" or "MachineGlow") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// A second model for the realistic style under a prop: the prop's own model shows in the other styles and in a house
        /// furnished with models of its own (<see cref="Stealth.Level.StyleParts"/>). One box stops players and sight for both.
        /// </summary>
        static GameObject RealisticModel(GameObject go, string file, string body, string accent)
        {
            if (!RoomsBuilder.HasModel(file)) return null;
            var old = go.transform.GetChild(0).gameObject;
            old.name = "Plain";
            foreach (var c in old.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var model = Model(file);
            model.name = "Realistic";
            model.transform.SetParent(go.transform, false);
            Paint(model, body, accent, body);
            MachinePaint(model);
            bool first = true;
            var bounds = new Bounds();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            var box = go.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            var parts = go.AddComponent<Stealth.Level.StyleParts>();
            parts.Style = "S16_Derelict";
            parts.NotWhereFurnished = true;
            parts.Own = new[] { model };
            parts.Default = new[] { old };
            return model;
        }
    }
}
