using System.Linq;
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
    /// open), the shelf behind the cab (<see cref="CarShelf"/>, always fitted), the pickup's workbench along the cargo
    /// deck's wall, the bed's grid on the deck along the driver's wall with Linus's cushion in its corner (his den),
    /// colliders, lights, the engine's loop.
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
        const float SeatTop = 1.05f;

        /// <summary>
        /// The seats as van.py SEATS has them, in its own metres before its mirror (x: the driver's side −, the door side +,
        /// as Unity's x; y: back +, Unity's −z) and the door each is reached through: the driver; the cab's double seat (the
        /// window's, the middle) through the passenger's door; the saloon's two rows (doubles on the driver's side, a single
        /// on the door side past the sliding door) through the sliding door.
        /// </summary>
        static readonly (float x, float y, int door)[] SeatPlan =
        {
            (-0.45f, -0.95f, CarDoors.Driver), (0.78f, -0.95f, CarDoors.Passenger), (0.39f, -0.95f, CarDoors.Passenger),
            (-0.74f, 0.02f, CarDoors.Slide), (-0.31f, 0.02f, CarDoors.Slide),
            (-0.74f, 0.76f, CarDoors.Slide), (-0.31f, 0.76f, CarDoors.Slide), (0.74f, 0.76f, CarDoors.Slide),
        };

        /// <summary>The cargo deck's top (van.py DECK_Z), the walls' inner face, where along the van the bed's grid and the bench are centred.</summary>
        const float DeckTop = 0.85f, Wall = 0.98f, DeckMiddle = -1.85f;
        /// <summary>The shelf's board top and its middle along the van (van.py SHELF_Z, SHELF_Y), Unity's axes.</summary>
        const float ShelfTop = 1.25f, ShelfMiddle = 0.39f;
        /// <summary>The pickup's workbench model (car_bench.py): its back (the pegboard) and its use point in its own frame.</summary>
        const float BenchBack = 0.37f;
        static readonly Vector3 BenchTop = new(0f, 1.2f, -0.585f);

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

            // the bed: its grid on the cargo deck along the driver's wall — the pickup's tailgate edge on that wall, the grid
            // across the deck (the bed's +Z to the door side) and along it (its +X to the rear doors), Linus's corner of it
            // (Cargo.Open) at the back by the wall, where his cushion is (van.py CUSHION)
            car.Bed = Child(root.transform, "Bed", new Vector3(-Wall, DeckTop + 0.01f, DeckMiddle)).transform;
            car.Bed.localRotation = Quaternion.Euler(0f, 90f, 0f);
            car.CargoRoot = Child(root.transform, "Cargo").transform;
            car.Board = SewerBuilder.BuildBedBoard(car.Bed);
            // Linus's den: on his cushion (the bed's sleeping spot, StorageBot.TrunkSpot), +Z forward — he hops out at the rear doors
            var den = car.Bed.localPosition + car.Bed.localRotation * new Vector3(0.45f, 0f, 0.4f);
            car.Den = Child(root.transform, "Den", new Vector3(den.x, DeckTop + 0.09f, den.z)).transform;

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

            // the shelf across behind the cab, the grid in its middle: along it, its row towards the saloon (−Z)
            var grid = CarShelves.GridSize;
            var shelf = Child(root.transform, "Shelf");
            SewerBuilder.AddShelf(shelf, 0, new Vector3(-grid.x / 2f, ShelfTop + 0.002f, ShelfMiddle + grid.y / 2f), Quaternion.identity);
            car.OwnShelves = 1;

            // the pickup's workbench along the deck's wall on the door side, facing in (its pegboard on the wall, the deck its
            // floor as the bed's was); under the model, so a right-hand car takes it to the other wall (CarLook.Mirror)
            var bench = SewerBuilder.BenchModel(model.transform);
            if (bench != null)
            {
                var turn = Quaternion.Euler(0f, 90f, 0f);
                bench.transform.SetLocalPositionAndRotation(new Vector3(Wall + BenchBack, 0f, DeckMiddle) + turn * bench.transform.localPosition, turn * bench.transform.localRotation);
                Child(bench.transform, "BenchUse", BenchTop).AddComponent<CarWorkbench>();
            }
            else Debug.LogWarning("[Builder] car_workbench.fbx missing: the van has no workbench");

            // solid: the chassis under the floor and the box above it; the hull (for the walls ahead) is not a collider of its own
            var chassis = Child(root.transform, "Chassis").AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.55f, 0f);
            chassis.size = new Vector3(2.04f, 0.5f, 5.6f);
            car.Chassis = chassis;
            var cab = Child(root.transform, "Cab").AddComponent<BoxCollider>();
            cab.center = new Vector3(0f, 1.5f, -0.4f);
            cab.size = new Vector3(2.04f, 1.4f, 4.7f);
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
            // the dome light between the cab and the rear row (van.py dome_light), dim like the pickup's
            car.DomeLight = LevelLightBuilder.Lamp(car.Body, "DomeLight", new Vector3(0f, 1.84f, 0.4f) - car.Body.localPosition, Quaternion.identity, LightType.Point, new Color(1f, 0.86f, 0.62f), 0.8f, 3.2f);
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
