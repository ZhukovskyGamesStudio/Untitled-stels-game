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
    /// open), the model's own workbench along the door side's wall (<see cref="CarWorkbench"/> on its worktop), the stack
    /// of crates across from it (<see cref="CarCrateStack"/>), the floor things lie on loose (<see cref="Car.FloorAreas"/>),
    /// Linus's cushion in the back corner by the driver's wall (his den), the upgrades as it wears them, a hollow body one
    /// walks into through the open sliding or rear doors (<see cref="CarShell"/>), the live dash (<see cref="CarDash"/>),
    /// lights, the engine's loop. Everything inside hangs under the body, so it rides its bounce (<see cref="Car.Frame"/>).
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
        const float SeatTop = 0.98f;

        /// <summary>
        /// The seats as van.py SEATS has them, in its own metres before its mirror (x: the driver's side −, the door side +,
        /// as Unity's x; y: back +, Unity's −z) and the door each is reached through: the driver; the cab's double seat (the
        /// window's, the middle) through the passenger's door; the saloon's two rows of doubles on the driver's side, the
        /// first across from the sliding door, the second behind it against the wall, and a single on the door side in line
        /// with the second (the user, 2026-12-18), through the sliding door.
        /// </summary>
        static readonly (float x, float y, int door)[] SeatPlan =
        {
            (-0.49f, -0.95f, CarDoors.Driver), (0.60f, -0.95f, CarDoors.Passenger), (0.115f, -0.95f, CarDoors.Passenger),
            (-0.70f, 0.07f, CarDoors.Slide), (-0.21f, 0.07f, CarDoors.Slide),
            (-0.70f, 0.81f, CarDoors.Slide), (-0.21f, 0.81f, CarDoors.Slide), (0.75f, 0.81f, CarDoors.Slide),
        };

        /// <summary>The floor's top (van.py FLOOR_Z).</summary>
        const float FloorTop = 0.55f;

        /// <summary>
        /// The stack of crates (van_upgrades.py CRATE_X, CRATE_Y, CRATE_H): on the floor behind the second row, before
        /// Linus's cushion, across the aisle from the workbench, Unity's x and z; each crate this tall.
        /// </summary>
        static readonly Vector2 CrateX = new(-0.70f, -0.14f), CrateZ = new(-1.86f, -1.28f);
        const float CrateHeight = 0.30f;

        /// <summary>
        /// Where things may lie on the floor, cm, the floor's frame (Unity's x and z on the floor's top): the saloon's floor
        /// clear of the seats, the wheel housings, the workbench, the crates and Linus's cushion, and off the sliding door's
        /// step. A thing let go elsewhere on the floor slides to the nearest of them (<see cref="Cargo.Settle"/>).
        /// </summary>
        static readonly Rect[] FloorPlan =
        {
            Rect.MinMaxRect(-4f, -60f, 70f, 50f),      // the aisle by the sliding door, before the single seat
            Rect.MinMaxRect(-92f, 14f, -4f, 50f),      // before the first row, behind the cab's seats
            Rect.MinMaxRect(-4f, -125f, 57f, -60f),    // the aisle by the second row
            Rect.MinMaxRect(-14f, -190f, 66f, -125f),  // the aisle between the crates and the workbench
            Rect.MinMaxRect(-2f, -268f, 66f, -190f),   // by the cushion, to the rear doors
        };
        /// <summary>
        /// Linus's den: the middle of his cushion (van.py CUSHION_X, CUSHION_Y) at the height its bed is pressed down to
        /// under his lowest point (LINUS_Z), Unity's axes.
        /// </summary>
        static readonly Vector3 Cushion = new(-0.48f, 0.59f, -2.28f);
        /// <summary>
        /// Where one stands getting up from each saloon seat (<see cref="SeatPlan"/> from the fourth on), across and along the
        /// car (Unity's x, z): before the first row, in the aisle by the second — clear of the shell's boxes by a crouched body.
        /// </summary>
        static readonly Vector2[] StandPlan = { new(0.30f, -0.02f), new(0.28f, -0.22f), new(0.27f, -0.95f), new(0.27f, -0.80f), new(0.30f, -0.62f) };

        /// <summary>
        /// The body as boxes one can walk in between (<see cref="CarShell"/>), Unity's axes: name, the least and the greatest
        /// corner. The seats are narrower than the model's towards the aisle (a body half a metre wide goes by them); the
        /// grab pole by the sliding door is left out: a body climbing in there hung on it. The crates are boxes of their own
        /// (<see cref="CarShell.Crates"/>).
        /// </summary>
        static readonly (string name, Vector3 min, Vector3 max)[] ShellPlan =
        {
            ("Floor", new(-1.0f, 0.45f, -2.75f), new(0.71f, 0.55f, 0.55f)),
            ("FloorBehindStep", new(0.70f, 0.45f, -2.75f), new(1.0f, 0.55f, -0.53f)),
            ("Cab", new(-1.02f, 0.45f, 0.52f), new(1.02f, 2.15f, 1.98f)),
            ("WallDriver", new(-1.04f, 0.40f, -2.75f), new(-0.95f, 2.15f, 0.55f)),
            ("WallDoorSide", new(0.96f, 0.40f, -2.75f), new(1.04f, 2.15f, -0.53f)),
            ("OverSlide", new(0.93f, 1.90f, -0.55f), new(1.04f, 2.15f, 0.55f)),
            ("OverRear", new(-1.0f, 1.90f, -2.75f), new(1.0f, 2.15f, -2.68f)),
            ("PostDriver", new(-1.04f, 0.40f, -2.75f), new(-0.90f, 2.15f, -2.64f)),
            ("PostDoorSide", new(0.90f, 0.40f, -2.75f), new(1.04f, 2.15f, -2.64f)),
            ("Roof", new(-1.0f, 2.085f, -2.75f), new(1.0f, 2.20f, 0.55f)),
            ("HousingDriver", new(-0.99f, 0.50f, -1.70f), new(-0.71f, 0.85f, -0.80f)),
            ("HousingDoorSide", new(0.71f, 0.50f, -1.70f), new(0.99f, 0.85f, -0.80f)),
            ("Bench", new(0.668f, 0.50f, -2.60f), new(0.97f, 1.20f, -1.25f)),
            ("Cushion", new(-0.94f, 0.50f, -2.64f), new(-0.02f, 0.68f, -1.92f)),
        };

        /// <summary>The seats' boxes from their middle: the cushion's half width and its reach ahead and back, the backrest's back and top.</summary>
        const float SeatHalf = 0.17f, SeatAhead = 0.20f, SeatBack = 0.22f, BackEnd = 0.44f, BackTop = 1.65f;

        /// <summary>
        /// The doorways: where the ramp ends over the floor and starts on the ground. Its top ends a little past the floor box's
        /// edge and over it (<see cref="RampLip"/>): level with it, a crouched body caught on the edge as on a wall
        /// (VanTests walks it) — and lower than the step the motor leaves under a low ceiling, for the way out.
        /// </summary>
        const float SlideRampIn = 0.69f, SlideRampOut = 1.55f, RearRampIn = -2.73f, RearRampOut = -3.59f, RampLip = 0.025f;

        /// <summary>The hollow body (<see cref="CarShell"/>): the boxes, the two doorways shut and their ramps.</summary>
        static CarShell BuildShell(Transform body)
        {
            var holder = Child(body, "Shell");
            var shell = holder.AddComponent<CarShell>();
            var boxes = new System.Collections.Generic.List<BoxCollider>();
            BoxCollider Box(string name, Vector3 min, Vector3 max)
            {
                var box = Child(holder.transform, name, (min + max) / 2f).AddComponent<BoxCollider>();
                box.size = max - min;
                boxes.Add(box);
                return box;
            }
            // a slab whose top runs from the ground up to the floor's edge, so wide
            BoxCollider Ramp(string name, Vector3 ground, Vector3 sill, float wide)
            {
                const float Thick = 0.08f;
                var along = sill - ground;
                var turn = Quaternion.LookRotation(along.normalized, Vector3.up);
                var ramp = Child(holder.transform, name, (ground + sill) / 2f - turn * Vector3.up * (Thick / 2f)).AddComponent<BoxCollider>();
                ramp.transform.localRotation = turn;
                ramp.size = new Vector3(wide, Thick, along.magnitude);
                ramp.enabled = false;                                           // (the doors stand shut: CarShell.Show)
                boxes.Add(ramp);
                return ramp;
            }
            foreach (var (name, min, max) in ShellPlan) Box(name, min, max);
            for (int i = 3; i < SeatPlan.Length; i++)
            {
                var (x, y, _) = SeatPlan[i];
                Box($"Seat{i}Cushion", new Vector3(x - SeatHalf, FloorTop, -y - SeatBack), new Vector3(x + SeatHalf, SeatTop, -y + SeatAhead));
                Box($"Seat{i}Back", new Vector3(x - SeatHalf, FloorTop, -y - BackEnd), new Vector3(x + SeatHalf, BackTop, -y - SeatBack));
            }
            shell.Crates = new BoxCollider[CarCrates.Count];
            for (int k = 0; k < CarCrates.Count; k++)
                shell.Crates[k] = Box($"Crate{k + 1}", new Vector3(CrateX.x, FloorTop + k * CrateHeight, CrateZ.x), new Vector3(CrateX.y, FloorTop + (k + 1) * CrateHeight, CrateZ.y));
            shell.SlideShut = Box("SlideShut", new Vector3(0.96f, 0.40f, -0.55f), new Vector3(1.04f, 1.95f, 0.55f));
            shell.RearShut = Box("RearShut", new Vector3(-0.95f, 0.40f, -2.75f), new Vector3(0.95f, 1.95f, -2.69f));
            shell.SlideRamp = Ramp("SlideRamp", new Vector3(SlideRampOut, 0f, 0f), new Vector3(SlideRampIn, FloorTop + RampLip, 0f), 1.02f);
            shell.RearRamp = Ramp("RearRamp", new Vector3(0f, 0f, RearRampOut), new Vector3(0f, FloorTop + RampLip, RearRampIn), 1.78f);
            shell.Boxes = boxes.ToArray();
            shell.Saloon = new Bounds();
            shell.Saloon.SetMinMax(new Vector3(-0.95f, FloorTop, -2.72f), new Vector3(0.95f, 2.0f, 0.52f));
            return shell;
        }

        /// <summary>The parts of other materials that turn with a part: hung under it where they stand.</summary>
        static void Ride(GameObject model, Transform on, params string[] parts)
        {
            foreach (var name in parts)
            {
                var part = Find(model, name);
                if (part == null || on == null) Debug.LogError($"[Builder] the van has no part {name} to turn with its wheel or drum (van.py)");
                else part.SetParent(on, true);
            }
        }

        /// <summary>The dash's needles and the pedals (van.py pedal_steel(), pedal_rubber()): the hanging ones go ahead at the bottom, the accelerator at its top.</summary>
        static void BuildDash(Car car, GameObject model)
        {
            var dash = SewerBuilder.Dash(car, model);
            CarDash.Pedal Pedal(string name, float travel)
            {
                var steel = Find(model, $"CabSteel{name}{CarLook.DriverPart}");
                var pad = Find(model, $"CabFloor{name}{CarLook.DriverPart}");
                if (steel == null || pad == null) { Debug.LogError($"[Builder] the van has no pedal {name} (van.py driver_parts())"); return new CarDash.Pedal(); }
                return new CarDash.Pedal { Parts = new[] { steel, pad }, Pad = pad.GetComponent<MeshFilter>(), Travel = travel };
            }
            dash.Gas = Pedal("Gas", 14f);
            dash.Brake = Pedal("Brake", -13f);
            dash.Clutch = Pedal("Clutch", -16f);
        }

        /// <summary>The workbench's worktop: where it is used, by its front edge (van.py BENCH_X, BENCH_Y, BENCH_Z), Unity's axes.</summary>
        static readonly Vector3 BenchTop = new(0.75f, 1.21f, -1.925f);

        /// <summary>
        /// The upgrades as the van wears them (Tools/Blender/van_upgrades.py, in the van's frame), shown by
        /// <see cref="CarUpgradeLook"/>: the engine's levels on the shredder under the bonnet, the stack of crates (the first
        /// always there, one more on it per trunk level; where E opens them, <see cref="CarCrateStack"/>: the bottom crate's
        /// face to the aisle), the radio in the dash, the panic button over the glovebox, Linus asleep on his cushion. All
        /// under the model, so a right-hand van takes them to the other side with it (CarLook.Mirror).
        /// </summary>
        static void BuildUpgrades(GameObject root, Car car, Transform body, Transform model)
        {
            var look = root.AddComponent<CarUpgradeLook>();
            GameObject Part(string file, bool carPaint)
            {
                var part = SewerBuilder.UpgradeModel(file, body, carPaint);
                if (part != null) part.transform.SetParent(model, true);
                return part;
            }
            var crates = Part("van_crates", true);
            if (crates != null)
            {
                crates.name = "Crates";
                look.Crates = SewerBuilder.UpgradeLevels(crates, "Crate", CarCrates.Count);
            }
            var use = Child(body, "CratesUse", new Vector3(CrateX.y, FloorTop + CrateHeight * 0.6f, (CrateZ.x + CrateZ.y) / 2f));
            use.transform.SetParent(model, true);
            car.Crates = use.AddComponent<CarCrateStack>();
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
            nt.UseUnreliableDeltas = true; // (a lost delta is outdated by the next: reliable ones queued up on a lossy link and the client fell tens of seconds behind)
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
            car.Windscreen = SewerBuilder.Windscreen(body, new Vector3(0f, 1.54f, 1.752f), 34.63f); // (van.py glass() after form(): the outer face, bowed forward in the middle)
            car.LeftHandModel = true; // (van.py to_left_hand)
            car.Wheels = new[] { "AccentWheelFL", "AccentWheelFR", "AccentWheelRL", "AccentWheelRR" }.Select(n => Find(model, n)).ToArray();
            foreach (var w in car.Wheels) Ride(model, w, "CabRim" + w.name.Substring(6), "DarkRim" + w.name.Substring(6)); // (AccentWheelFL: CabRimWheelFL)
            car.Steering = Find(model, "AccentSteering");
            BuildDash(car, model);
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
                var s = Child(body.transform, $"Seat{i}", new Vector3(x, SeatTop, -y));
                var use = s.AddComponent<CarSeat>();
                use.Car = car;
                use.Seat = i;
                use.Door = door;
                use.Height = SeatTop - FloorTop;
                if (i >= 3) use.Stand = new Vector3(StandPlan[i - 3].x, FloorTop + 0.02f, StandPlan[i - 3].y);
                car.Seats[i] = s.transform;
            }
            // the cab doors from inside: E at the door gets one out
            for (int seat = 0; seat < 2; seat++)
            {
                var door = Child(body.transform, $"Door{seat}").AddComponent<CarDoor>();
                door.Car = car;
                door.Seat = seat;
            }

            // the floor: things lie on it loose where they were let go (Cargo), in its frame on the floor's top (x across, z
            // along); under the body, so they ride its bounce
            car.Bed = Child(body.transform, "Bed", new Vector3(0f, FloorTop, 0f)).transform;
            car.FloorAreas = FloorPlan;
            car.CargoRoot = Child(body.transform, "Cargo").transform;
            // Linus's den: in his cushion in the back corner (StorageBot.TrunkSpot), +Z forward
            car.Den = Child(body.transform, "Den", Cushion).transform;

            // the shredder under the bonnet: the things heap in the hopper's mouth and go under the drum's teeth
            // (van_shredder.py: two drums turning towards each other, each with its cutters and their bright edges)
            car.Grinder = Find(model, "AccentHopperGrinder");
            car.Grinder2 = Find(model, "AccentHopperGrinder2");
            Ride(model, car.Grinder, "CabSteelBayCutters", "CabChromeBayEdges");
            Ride(model, car.Grinder2, "CabSteelBayCutters2", "CabChromeBayEdges2");
            var mouth = (car.Grinder.position + car.Grinder2.position) / 2f + Vector3.up * 0.155f;
            var hopper = Child(root.transform, "Hopper", mouth);
            hopper.AddComponent<CarHopper>();
            var shredder = root.AddComponent<CarShredder>();
            shredder.Mouth = hopper.transform;
            shredder.PiecePrefab = piece;
            shredder.Visuals = car.Visuals;
            shredder.Car = car;
            shredder.Chips = SewerBuilder.ShredderChips(hopper.transform);

            BuildUpgrades(root, car, body.transform, model.transform);

            // the model's workbench along the door side's wall: used at its worktop; under the model, so a right-hand car takes
            // it to the other wall with the cabinet (CarLook.Mirror)
            var benchUse = Child(root.transform, "BenchUse", BenchTop);
            benchUse.transform.SetParent(model.transform, true);
            benchUse.AddComponent<CarWorkbench>();

            // solid: the hollow body (its floor, walls, roof, seats, the shut doors); the chassis under the floor is what the car
            // pushes itself out of walls with and what things on the ground meet — a player goes through it (the doorways' ramps
            // lead over it); the hull (for the walls ahead) is not a collider of its own
            car.Shell = BuildShell(body.transform);
            var chassis = Child(root.transform, "Chassis").AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.4f, 0f);
            chassis.size = new Vector3(2.04f, 0.28f, 5.6f);
            car.Chassis = chassis;
            chassis.gameObject.AddComponent<Level.PassableForPlayers>().Parts = new Collider[] { chassis };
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
