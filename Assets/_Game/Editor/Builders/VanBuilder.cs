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
    /// <see cref="CarSettings.Van"/> is on, the same <see cref="Car"/> as the pickup without its shredder, workbench and
    /// upgrades: the model (Tools/Blender/van.py), a GAZ-322132 route taxi's fourteen seats (the driver and 13 passengers)
    /// behind doors that open (<see cref="CarOpening"/>), the bed's grid on the floor under the back rows, colliders,
    /// lights, the engine's loop.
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
        };

        /// <summary>The seats' cushion tops (van.py CUSHION_Z).</summary>
        const float SeatTop = 1.05f;

        /// <summary>
        /// The seats as van.py SEATS has them, in Blender's metres (x: the driver's side −, the door side +; y: back +) and
        /// the door each is reached through: the driver; the cab's double seat (the window's, the middle) through the
        /// passenger's door; the saloon's rows from the front (doubles on the driver's side, a single on the door side past
        /// the sliding door), the bench of three by the rear doors — all through the sliding door.
        /// </summary>
        static readonly (float x, float y, int door)[] SeatPlan =
        {
            (-0.45f, -0.95f, CarDoors.Driver), (0.78f, -0.95f, CarDoors.Passenger), (0.39f, -0.95f, CarDoors.Passenger),
            (-0.74f, 0.02f, CarDoors.Slide), (-0.31f, 0.02f, CarDoors.Slide),
            (-0.74f, 0.76f, CarDoors.Slide), (-0.31f, 0.76f, CarDoors.Slide), (0.74f, 0.76f, CarDoors.Slide),
            (-0.74f, 1.50f, CarDoors.Slide), (-0.31f, 1.50f, CarDoors.Slide), (0.74f, 1.50f, CarDoors.Slide),
            (-0.62f, 2.22f, CarDoors.Slide), (0f, 2.22f, CarDoors.Slide), (0.62f, 2.22f, CarDoors.Slide),
        };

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

            // the seats where the model has them (the import mirrors Blender's x, Blender's back +y is Unity's −z)
            car.Seats = new Transform[SeatPlan.Length];
            for (int i = 0; i < SeatPlan.Length; i++)
            {
                var (x, y, door) = SeatPlan[i];
                var s = Child(root.transform, $"Seat{i}", new Vector3(-x, SeatTop, -y));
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

            // the bed: its grid on the floor from the rear doors forward, under the back rows' seats (van.py: floor top z 0.65, the doors at y 2.75)
            car.Bed = Child(root.transform, "Bed", new Vector3(0f, 0.66f, -2.68f)).transform;
            car.CargoRoot = Child(root.transform, "Cargo").transform;
            // Linus's den: the floor by the sliding door (van.py: the door side Blender +x = Unity −x, the opening's middle
            // at y −0.1), +Z into the van — he hops out through the door
            car.Den = Child(root.transform, "Den", new Vector3(-0.55f, 0.66f, 0.1f)).transform;
            car.Den.localRotation = Quaternion.Euler(0f, 90f, 0f);
            car.Board = SewerBuilder.BuildBedBoard(car.Bed);

            // solid: the chassis under the floor and the box above it; the hull (for the walls ahead) is not a collider of its own
            var chassis = Child(root.transform, "Chassis").AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.55f, 0f);
            chassis.size = new Vector3(2.04f, 0.5f, 5.6f);
            car.Chassis = chassis;
            var cab = Child(root.transform, "Cab").AddComponent<BoxCollider>();
            cab.center = new Vector3(0f, 1.5f, -0.4f);
            cab.size = new Vector3(2.04f, 1.4f, 4.7f);
            var nose = Child(root.transform, "Nose").AddComponent<BoxCollider>();
            nose.center = new Vector3(0f, 0.95f, 2.35f);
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
