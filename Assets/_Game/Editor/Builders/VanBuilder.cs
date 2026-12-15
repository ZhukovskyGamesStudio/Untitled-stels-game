using System.Linq;
using Stealth.Game;
using Stealth.Items;
using Stealth.Net;
using Stealth.Vehicles;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's minibus (see <see cref="AssetBuilder"/>): BuildVan — the team's car while
    /// <see cref="CarSettings.Van"/> is on, the same <see cref="Car"/> as the pickup without its upgrades: the model
    /// (Tools/Blender/van.py, built left-hand drive), eight seats behind doors that open (<see cref="CarOpening"/>), the
    /// shredder under the bonnet (<see cref="CarHopper"/>, <see cref="CarShredder"/>: it takes things with the bonnet
    /// open), the shelf behind the cab (<see cref="CarShelf"/>, always fitted), the model's own workbench along the door
    /// side's wall (<see cref="CarWorkbench"/> on its worktop), the bed's grid on the floor inside the sliding door, Linus's
    /// cushion in the back corner by the driver's wall (his den), the upgrades as it wears them, colliders, lights, the engine's loop.
    /// </summary>
    public static class VanBuilder
    {
        /// <summary>The doors of the model (van.py DOORS) and which <see cref="CarDoors"/> door each is, how it moves.</summary>
        static readonly (string name, int door, CarOpening.Motion moves, float angle)[] Doors =
        {
            ("DoorFront0", CarDoors.Driver, CarOpening.Motion.Hinge, 70f),
            ("DoorFront1", CarDoors.Passenger, CarOpening.Motion.Hinge, 70f),
            ("DoorSlide", CarDoors.Slide, CarOpening.Motion.Slide, 0f),
            ("DoorRearL", CarDoors.Rear, CarOpening.Motion.Hinge, 100f),
            ("DoorRearR", CarDoors.Rear, CarOpening.Motion.Hinge, 100f),
            ("DoorBonnet", CarDoors.Bonnet, CarOpening.Motion.Lift, 62f),
        };

        /// <summary>The seats' cushion tops (van.py CUSHION_Z).</summary>
        const float SeatTop = 1.08f;

        /// <summary>
        /// The seats as van.py SEATS has them, in its own metres before its mirror (x: the driver's side −, the door side +,
        /// as Unity's x; y: back +, Unity's −z) and the door each is reached through: the driver; the cab's double seat (the
        /// window's, the middle) through the passenger's door; the saloon's two rows (doubles on the driver's side, a single
        /// on the door side past the sliding door) through the sliding door.
        /// </summary>
        static readonly (float x, float y, int door)[] SeatPlan =
        {
            (-0.49f, -0.95f, CarDoors.Driver), (0.60f, -0.95f, CarDoors.Passenger), (0.115f, -0.95f, CarDoors.Passenger),
            (-0.70f, 0.81f, CarDoors.Slide), (-0.21f, 0.81f, CarDoors.Slide),
            (-0.54f, 1.55f, CarDoors.Slide), (-0.04f, 1.55f, CarDoors.Slide), (0.75f, 0.81f, CarDoors.Slide),
        };

        /// <summary>The floor's top (van.py FLOOR_Z); the bed's grid: its edge on the driver's side (its aisle's three rows between the seats' feet), its middle along the van.</summary>
        const float FloorTop = 0.65f, BedEdge = -0.735f, BedMiddle = 0.05f;
        /// <summary>
        /// Linus's den: the middle of his cushion (van.py CUSHION_X, CUSHION_Y) at the height its bed is pressed down to
        /// under his lowest point (LINUS_Z), Unity's axes.
        /// </summary>
        static readonly Vector3 Cushion = new(-0.48f, 0.69f, -2.28f);
        /// <summary>The shelf's board top, its middle across and along the van (van.py SHELF_Z, SHELF_X, SHELF_Y), Unity's axes.</summary>
        const float ShelfTop = 1.215f, ShelfAcross = -0.16f, ShelfMiddle = 0.30f;
        /// <summary>The workbench's worktop: where it is used, by its front edge (van.py BENCH_X, BENCH_Y, BENCH_Z), Unity's axes.</summary>
        static readonly Vector3 BenchTop = new(0.75f, 1.21f, -1.925f);

        /// <summary>
        /// The upgrades as the van wears them (Tools/Blender/van_upgrades.py, in the van's frame), shown by
        /// <see cref="CarUpgradeLook"/>: the engine's levels on the shredder under the bonnet, the trunk's shelves after its
        /// own (a second board behind the cab, two over the workbench), the radio in the dash, the panic button over
        /// the glovebox, Linus asleep on his cushion. The look's shelves start with the van's own one (<paramref name="ownShelf"/>,
        /// shown at every level). All under the model, so a right-hand van takes them to the other side
        /// with it (CarLook.Mirror).
        /// </summary>
        static void BuildUpgrades(GameObject root, Car car, Transform body, Transform model, GameObject ownShelf)
        {
            var look = root.AddComponent<CarUpgradeLook>();
            GameObject Part(string file, bool carPaint)
            {
                var part = SewerBuilder.UpgradeModel(file, body, carPaint);
                if (part != null) part.transform.SetParent(model, true);
                return part;
            }
            var shelves = Part("van_shelves", true);
            if (shelves != null)
            {
                shelves.name = "Shelves";
                var levels = SewerBuilder.UpgradeLevels(shelves, "Shelf", CarShelves.Count - car.OwnShelves, car.OwnShelves + 1);
                look.Shelves = new[] { ownShelf }.Concat(levels).ToArray(); // (the own one first: always shown, CarShelves.Fitted)
                for (int k = car.OwnShelves; k < CarShelves.Count; k++) SewerBuilder.BuildCarShelf(look.Shelves[k], k, body);
            }
            var shredder = Part("van_shredder", true);
            if (shredder != null)
            {
                shredder.name = "ShredderLevels";
                look.Shredder = SewerBuilder.UpgradeLevels(shredder, "Engine");
            }
            look.Radio = SewerBuilder.Radio(Part("van_radio", false));
            look.PanicButton = SewerBuilder.PanicButton(Part("van_panic", false), car);
            var mule = SewerBuilder.SleepingMule(body, car.Den.localPosition + StorageBot.InDen); // (as the real one lies)
            mule.transform.SetParent(model, true);
            look.KennelMule = mule;
        }

        internal static GameObject BuildVan(CargoPiece piece)
        {
            var root = new GameObject("Van");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            var car = root.AddComponent<Car>();
            root.AddComponent<CarNet>();
            var body = Child(root.transform, "Body");
            var model = Model("van");
            model.transform.SetParent(body.transform, false);
            SewerBuilder.PaintCar(model, "VanBody");
            car.Body = body.transform;
            car.Model = model.transform;
            car.LeftHandModel = true; // (van.py to_left_hand)
            car.Wheels = new[] { "AccentWheelFL", "AccentWheelFR", "AccentWheelRL", "AccentWheelRR" }.Select(n => Find(model, n)).ToArray();
            car.Steering = Find(model, "AccentSteering");
            car.LightGlow = Parts(model, "EyeHead");
            car.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            car.CargoPrefab = piece;

            // the doors: what rides on a door (its glass, its handle: <Role><Door>) hangs under it, so it swings with it
            var doors = new System.Collections.Generic.List<CarOpening>();
            foreach (var (name, door, moves, angle) in Doors)
            {
                var leaf = Find(model, name);
                if (leaf == null) { Debug.LogError($"[Builder] the van has no door {name} (van.py)"); continue; }
                foreach (var r in model.GetComponentsInChildren<Renderer>(true).Where(r => r.name != name && r.name.EndsWith(name)).ToArray())
                    r.transform.SetParent(leaf, true);
                var opening = leaf.gameObject.AddComponent<CarOpening>();
                opening.Car = car;
                opening.Door = door;
                opening.Moves = moves;
                opening.Angle = angle;
                doors.Add(opening);
            }
            car.Doors = doors.ToArray();

            // the seats where the model has them (van.py's own x is Unity's: its mirror and the import's undo each other)
            car.Seats = new Transform[SeatPlan.Length];
            for (int i = 0; i < SeatPlan.Length; i++)
            {
                var (x, y, door) = SeatPlan[i];
                var s = Child(root.transform, $"Seat{i}", new Vector3(x, SeatTop, -y));
                var use = s.AddComponent<CarSeat>();
                use.Car = car;
                use.Seat = i;
                use.Door = door;
                car.Seats[i] = s.transform;
            }
            // the cab doors from inside: E at the door gets one out
            for (int seat = 0; seat < 2; seat++)
            {
                var door = Child(root.transform, $"Door{seat}").AddComponent<CarDoor>();
                door.Car = car;
                door.Seat = seat;
            }

            // the bed: its grid on the floor inside the sliding door — the grid across the van (the bed's +Z to the door side)
            // and along it (its +X to the rear doors): four columns the floor's width between the cab and the rows, three on
            // down the aisle between the seats; the corner that is not the bed's (Cargo.Open) under the first row's feet
            car.Bed = Child(root.transform, "Bed", new Vector3(BedEdge, FloorTop + 0.01f, BedMiddle)).transform;
            car.Bed.localRotation = Quaternion.Euler(0f, 90f, 0f);
            car.CargoRoot = Child(root.transform, "Cargo").transform;
            car.Board = SewerBuilder.BuildBedBoard(car.Bed);
            // Linus's den: in his cushion in the back corner (StorageBot.TrunkSpot), +Z forward
            car.Den = Child(root.transform, "Den", Cushion).transform;

            // the shredder under the bonnet: the things heap in the hopper's mouth and go under the drum's teeth
            car.Grinder = Find(model, "AccentHopperGrinder");
            var mouth = car.Grinder != null ? car.Grinder.position + Vector3.up * 0.155f : new Vector3(0f, 0.93f, 2.40f);
            var hopper = Child(root.transform, "Hopper", mouth);
            hopper.AddComponent<CarHopper>();
            var shredder = root.AddComponent<CarShredder>();
            shredder.Mouth = hopper.transform;
            shredder.PiecePrefab = piece;
            shredder.Visuals = car.Visuals;
            shredder.Car = car;
            shredder.Chips = SewerBuilder.ShredderChips(hopper.transform);

            // the shelf across behind the cab, the grid in its middle: along it, its row towards the saloon (−Z); under the
            // model, so a right-hand van takes it to the other side with the board (CarLook.Mirror)
            var grid = CarShelves.GridSize;
            var shelf = Child(root.transform, "Shelf");
            shelf.transform.SetParent(model.transform, true);
            SewerBuilder.AddShelf(shelf, 0, new Vector3(ShelfAcross - grid.x / 2f, ShelfTop + 0.002f, ShelfMiddle + grid.y / 2f), Quaternion.identity);
            car.OwnShelves = 1;                                        // (one own shelf: BuildUpgrades puts it first in the look)
            BuildUpgrades(root, car, body.transform, model.transform, shelf);

            // the model's workbench along the door side's wall: used at its worktop; under the model, so a right-hand car takes
            // it to the other wall with the cabinet (CarLook.Mirror)
            var benchUse = Child(root.transform, "BenchUse", BenchTop);
            benchUse.transform.SetParent(model.transform, true);
            benchUse.AddComponent<CarWorkbench>();

            // solid: the chassis under the floor and the box above it; the hull (for the walls ahead) is not a collider of its own
            var chassis = Child(root.transform, "Chassis").AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.45f, 0f);
            chassis.size = new Vector3(2.04f, 0.4f, 5.6f);
            car.Chassis = chassis;
            var cab = Child(root.transform, "Cab").AddComponent<BoxCollider>();
            cab.center = new Vector3(0f, 1.425f, -0.4f);
            cab.size = new Vector3(2.04f, 1.55f, 4.7f);
            // the nose up to the engine bay's sill: its top under the shredder's mouth, so the hands reach in under the bonnet
            var nose = Child(root.transform, "Nose").AddComponent<BoxCollider>();
            nose.center = new Vector3(0f, 0.7f, 2.35f);
            nose.size = new Vector3(2.04f, 0.4f, 0.8f);
            var hull = Child(root.transform, "Hull").AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 1.15f, 0f);
            hull.size = new Vector3(2.11f, 2.0f, 5.7f);
            hull.enabled = false;
            car.Hull = hull;

            car.Headlights = new[]
            {
                // at the model's lamps (van.py head_lights: x ±0.66, 0.82 up, the nose at Unity z 2.75), just ahead of the bumper
                LevelLightBuilder.Lamp(root.transform, "HeadlightL", new Vector3(-0.66f, 0.82f, 2.95f), Quaternion.Euler(2f, -4f, 0f), LightType.Spot, new Color(1f, 0.95f, 0.85f), 45f, 65f),
                LevelLightBuilder.Lamp(root.transform, "HeadlightR", new Vector3(0.66f, 0.82f, 2.95f), Quaternion.Euler(2f, 4f, 0f), LightType.Spot, new Color(1f, 0.95f, 0.85f), 45f, 65f),
            };
            foreach (var l in car.Headlights) { l.spotAngle = 72f; l.innerSpotAngle = 10f; } // (as the pickup's: a soft beam)
            // the dome light under the cab's lens (van.py dome_light), dim like the pickup's
            car.DomeLight = LevelLightBuilder.Lamp(car.Body, "DomeLight", new Vector3(0f, 2.02f, 0.4f) - car.Body.localPosition, Quaternion.identity, LightType.Point, new Color(1f, 0.86f, 0.62f), 0.8f, 3.2f);
            var engine = root.AddComponent<AudioSource>();
            engine.clip = AudioBuilder.Bank != null ? AudioBuilder.Bank.CarEngine : null;
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.minDistance = 3f;
            engine.maxDistance = 35f;
            engine.dopplerLevel = 0f;
            car.Engine = engine;
            return root;
        }
    }
}
