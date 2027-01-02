using System.Linq;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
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
    /// (Tools/Blender/van.py, built left-hand drive), its outside, its cab and its couch (minibus/: shapes with maps of their own) and what stands in it (van_interior.py), one walks in upright. Six seats:
    /// the driver's, the passenger's and the found couch along the driver's wall, its four places facing across the car; doors
    /// that open (<see cref="CarOpening"/>); the shredder under the bonnet (<see cref="CarHopper"/>, <see cref="CarShredder"/>:
    /// it takes things with the bonnet open); along the door side's wall the Bunker's terminal (<see cref="CarTerminal"/>) under
    /// the wide screen, the workbench (<see cref="CarWorkbench"/>) and the rack: Linus's bed below (his den), the crates over
    /// it (<see cref="CarCrateStack"/>); behind the couch the loot's floor and shelves (<see cref="Car.FloorAreas"/>); the two
    /// screens (<see cref="CarScreen"/>), the upgrades as it wears them, a hollow body one walks into through the open sliding
    /// or rear doors (<see cref="CarShell"/>), the live dash (<see cref="CarDash"/>), lights, the engine's loop. Everything
    /// inside hangs under the body, so it rides its bounce (<see cref="Car.Frame"/>).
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

        /// <summary>
        /// The doors' handles (outside minibus/trim.py handles(), inside minibus/cab.py front_card, slide_card, rear_card): their middles in the van's space — as its sheets are
        /// shaped, the rear doors bowed 3.5 cm back in the middle —, how far off the leaf's face, how thick from the middle line (0: none there, the palm on the sheet), upright or level.
        /// </summary>
        static readonly (string door, bool inside, Vector3 at, float off, float radius, bool upright)[] HandlePlaces =
        {
            ("DoorFront0", false, new(-1.201f, 1.136f, 0.96f), 0.021f, 0.011f, false),
            ("DoorFront0", true, new(-1.1f, 1.13f, 1.45f), 0.02f, 0.01f, false),
            ("DoorFront1", false, new(1.201f, 1.136f, 0.96f), 0.021f, 0.011f, false),
            ("DoorFront1", true, new(1.1f, 1.13f, 1.45f), 0.02f, 0.01f, false),
            ("DoorSlide", false, new(1.201f, 1.056f, 0.49f), 0.021f, 0.011f, false),
            ("DoorSlide", true, new(1.116f, 0.98f, 0.53f), 0.004f, 0.01f, true),
            ("DoorRearR", false, new(0.15f, 1.166f, -3.706f), 0.021f, 0.011f, false),
            ("DoorRearR", true, new(0.2f, 1.12f, -3.565f), 0.049f, 0.011f, true),
            ("DoorRearL", false, new(-0.3f, 1.16f, -3.684f), 0f, 0f, false),
            ("DoorRearL", true, new(-0.2f, 1.12f, -3.565f), 0.049f, 0.011f, true),
        };

        /// <summary>What a hand takes on a door of the van, outside and inside (<see cref="CarOpening.Bars"/>); the bonnet by the lip at its front.</summary>
        static DoorBar[] Handles(CarOpening of, Transform body)
        {
            var leaf = of.transform;
            DoorBar Bar(string name, Vector3 at, Vector3 outward, float off, float radius, Vector3 along)
            {
                var on = Child(leaf, name).transform;
                on.SetPositionAndRotation(body.TransformPoint(at - outward * off), body.rotation * Quaternion.LookRotation(outward));
                return new DoorBar { On = on, Middle = new Vector3(0f, 0f, off), Along = on.InverseTransformDirection(body.TransformDirection(along)), Radius = radius };
            }
            if (of.Moves == CarOpening.Motion.Lift)
            {
                // the middle of its lowest front edge
                var at = leaf.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => body.InverseTransformPoint(leaf.TransformPoint(v))).ToArray();
                float front = at.Max(v => v.z);
                var lip = at.Where(v => v.z > front - 0.02f).ToArray();
                return new[] { Bar("Lip", new Vector3(0f, lip.Average(v => v.y), front - 0.014f), Vector3.forward, 0f, 0.014f, Vector3.right) };
            }
            bool side = of.Door != CarDoors.Rear; // (the cab's and the sliding door are in the van's sides)
            return HandlePlaces.Where(h => h.door == leaf.name).Select(h =>
            {
                var outward = side ? Vector3.right * Mathf.Sign(h.at.x) : Vector3.back;
                return Bar(h.inside ? "HandleInside" : "HandleOutside", h.at, h.inside ? -outward : outward, h.off, h.radius, h.upright ? Vector3.up : side ? Vector3.forward : Vector3.right);
            }).ToArray();
        }

        /// <summary>The seats' cushion tops (van.py CUSHION_Z, van_interior.py COUCH_SEAT).</summary>
        const float SeatTop = 0.98f;

        /// <summary>A place of the van to sit on: where, which way, through which door, and where one stands getting up from it.</summary>
        readonly struct Place
        {
            /// <summary>The model's own metres before its mirror: x the driver's side −, the door side + (as Unity's x); y back + (Unity's −z).</summary>
            public readonly float X, Y;
            /// <summary>Which way one sits, degrees about up (0: at the road).</summary>
            public readonly float Yaw;
            public readonly int Door;
            /// <summary>Where one stands getting up, across and along the car (Unity's x, z): clear of the shell's boxes by a body.</summary>
            public readonly Vector2 Stand;
            /// <summary>How far down one looks sitting down, degrees.</summary>
            public readonly float Look;

            public Place(float x, float y, float yaw, int door, Vector2 stand, float look) => (X, Y, Yaw, Door, Stand, Look) = (x, y, yaw, door, stand, look);
        }

        /// <summary>
        /// The seats (van.py SEATS, van_interior.py COUCH_Y): the driver, the passenger, then the couch's four places from the front
        /// one back, backs to the driver's wall, looking up at the wide screen across the car.
        /// </summary>
        static readonly Place[] SeatPlan =
        {
            new(-0.62f, -0.95f, 0f, CarDoors.Driver, new(-0.02f, 0.25f), 6f), new(0.72f, -0.95f, 0f, CarDoors.Passenger, new(0.42f, 0.20f), 6f),
            new(-0.80f, -0.055f, 90f, CarDoors.Slide, new(0.05f, 0.055f), -5f), new(-0.80f, 0.475f, 90f, CarDoors.Slide, new(0.05f, -0.475f), -5f),
            new(-0.80f, 1.005f, 90f, CarDoors.Slide, new(0.05f, -1.005f), -5f), new(-0.80f, 1.535f, 90f, CarDoors.Slide, new(0.05f, -1.535f), -5f),
        };

        /// <summary>The floor's top (van.py FLOOR_Z).</summary>
        const float FloorTop = 0.55f;

        /// <summary>
        /// Where loose things lie, cm, the floor's frame (Unity's x and z on the floor's top; van_interior.py loot()): the chequered floor behind
        /// the couch by the wheel housing and to the rear doors, and the two shelves over it. Nowhere else: the way through the car stays
        /// clear. A thing let go elsewhere goes to the nearest of them (<see cref="Cargo.Settle"/>).
        /// </summary>
        static readonly CargoArea[] FloorPlan =
        {
            new(Rect.MinMaxRect(-84f, -252f, -44f, -200f), 0, 66f),
            new(Rect.MinMaxRect(-107f, -352f, -44f, -254f), 0, 66f),
            new(Rect.MinMaxRect(-108f, -349f, -67f, -203f), 72, 36f),
            new(Rect.MinMaxRect(-108f, -349f, -67f, -203f), 114, 80f),
        };

        /// <summary>
        /// Linus's den: the middle of his bed in the rack, under the crates, at the height it is pressed down to under him, and
        /// which way he lies: his nose to the walkway (van_interior.py LINUS, LINUS_TURN), Unity's axes.
        /// </summary>
        static readonly Vector3 Bed = new(0.800f, 0.665f, -3.08f);
        const float BedTurn = -100f;

        /// <summary>
        /// The body as boxes one can walk in between (<see cref="CarShell"/>), Unity's axes: name, the least and the greatest
        /// corner. The rack is solid whatever crates stand in it (an empty bay has a net over it).
        /// </summary>
        static readonly (string name, Vector3 min, Vector3 max)[] ShellPlan =
        {
            ("Floor", new(-1.10f, 0.45f, -3.60f), new(0.86f, 0.55f, 1.66f)),
            ("FloorBehindStep", new(0.85f, 0.45f, -3.60f), new(1.10f, 0.55f, -0.34f)),
            ("FloorAheadOfStep", new(0.85f, 0.45f, 0.67f), new(1.10f, 0.55f, 1.66f)),
            ("Step", new(0.86f, 0.33f, -0.34f), new(1.00f, 0.41f, 0.67f)),       // (well under its ramp: a corner sticking out of it stops who comes in)
            ("WallDriver", new(-1.20f, 0.40f, -3.65f), new(-1.10f, 2.70f, 1.75f)),
            ("WallDoorSide", new(1.10f, 0.40f, -3.65f), new(1.20f, 2.70f, -0.36f)),
            ("WallPassenger", new(1.10f, 0.40f, 0.69f), new(1.20f, 2.70f, 1.75f)),
            ("OverSlide", new(1.08f, 2.42f, -0.37f), new(1.20f, 2.70f, 0.70f)),
            ("OverRear", new(-1.10f, 2.42f, -3.66f), new(1.10f, 2.70f, -3.58f)),
            ("PostDriver", new(-1.20f, 0.40f, -3.66f), new(-1.05f, 2.70f, -3.56f)),
            ("PostDoorSide", new(1.05f, 0.40f, -3.66f), new(1.20f, 2.70f, -3.56f)),
            ("Roof", new(-1.10f, 2.56f, -3.65f), new(1.10f, 2.70f, 1.75f)),
            ("Header", new(-0.95f, 2.10f, 0.78f), new(0.97f, 2.56f, 1.40f)),
            ("Dash", new(-1.10f, 0.45f, 1.45f), new(1.10f, 2.60f, 2.00f)),
            ("Console", new(-0.355f, 0.50f, 1.24f), new(-0.195f, 0.82f, 1.70f)),
            ("CouchSeat", new(-1.10f, 0.55f, -1.90f), new(-0.40f, 0.98f, 0.42f)),
            ("CouchBack", new(-1.10f, 0.98f, -1.90f), new(-0.86f, 1.39f, 0.42f)),
            ("LootShelves", new(-1.10f, 0.55f, -3.54f), new(-0.65f, 2.00f, -1.98f)),
            ("Terminal", new(0.655f, 0.55f, -1.21f), new(1.10f, 1.47f, -0.41f)),
            ("TerminalScreen", new(0.80f, 1.47f, -1.21f), new(1.10f, 2.45f, -0.41f)),
            ("Bench", new(0.605f, 0.55f, -2.58f), new(1.10f, 1.45f, -1.26f)),
            ("BenchBoard", new(0.90f, 1.45f, -2.58f), new(1.10f, 2.10f, -1.26f)),
            ("RackBed", new(0.505f, 0.55f, -3.52f), new(1.10f, 0.68f, -2.66f)),
            ("RackCrates", new(0.64f, 1.20f, -3.53f), new(1.10f, 2.00f, -2.66f)),
        };

        /// <summary>The front seats' boxes from their middle: the cushion's half width and its reach ahead and back, the backrest's back and top.</summary>
        const float SeatHalf = 0.24f, SeatAhead = 0.25f, SeatBack = 0.22f, BackEnd = 0.43f, BackTop = 1.70f;

        /// <summary>
        /// The doorways: where the ramp ends over the floor and starts on the ground. Its top ends a little past the floor box's
        /// edge and over it (<see cref="RampLip"/>): level with it, a body caught on the edge as on a wall
        /// (VanTests walks it) — and lower than the step the motor leaves under a low ceiling, for the way out. The sliding door's
        /// ramp goes over its step.
        /// </summary>
        const float SlideRampIn = 0.84f, SlideRampOut = 1.75f, SlideMiddle = 0.165f, RearRampIn = -3.58f, RearRampOut = -4.44f, RampLip = 0.025f;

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
            for (int i = 0; i < 2; i++)
            {
                float x = SeatPlan[i].X, z = -SeatPlan[i].Y;
                Box($"Seat{i}Cushion", new Vector3(x - SeatHalf, FloorTop, z - SeatBack), new Vector3(x + SeatHalf, SeatTop, z + SeatAhead));
                Box($"Seat{i}Back", new Vector3(x - SeatHalf, FloorTop, z - BackEnd), new Vector3(x + SeatHalf, BackTop, z - SeatBack));
            }
            shell.SlideShut = Box("SlideShut", new Vector3(1.10f, 0.40f, -0.37f), new Vector3(1.18f, 2.50f, 0.70f));
            shell.RearShut = Box("RearShut", new Vector3(-1.05f, 0.40f, -3.66f), new Vector3(1.05f, 2.50f, -3.58f));
            shell.SlideRamp = Ramp("SlideRamp", new Vector3(SlideRampOut, 0f, SlideMiddle), new Vector3(SlideRampIn, FloorTop + RampLip, SlideMiddle), 1.02f);
            shell.RearRamp = Ramp("RearRamp", new Vector3(0f, 0f, RearRampOut), new Vector3(0f, FloorTop + RampLip, RearRampIn), 1.98f);
            shell.Boxes = boxes.ToArray();
            shell.Saloon = new Bounds();
            shell.Saloon.SetMinMax(new Vector3(-1.08f, FloorTop, -3.60f), new Vector3(1.12f, 2.50f, 1.45f));
            return shell;
        }

        /// <summary>The parts of other materials that turn with a part: hung under it where they stand.</summary>
        static void Ride(GameObject model, Transform on, params string[] parts)
        {
            foreach (var name in parts)
            {
                var part = Find(model, name);
                if (part == null || on == null) Debug.LogError($"[Builder] the van has no part {name} to turn with its drum (van.py, van_upgrades.py)");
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

        /// <summary>The clamp lamp's bulb over the worktop (van_interior.py workbench()), Unity's axes.</summary>
        static readonly Vector3 BenchLamp = new(0.78f, 1.94f, -2.23f);
        /// <summary>Where the workbench is used: over its worktop's front edge (van_interior.py bench()), Unity's axes.</summary>
        static readonly Vector3 BenchTop = new(0.70f, 1.46f, -1.92f);
        /// <summary>Where the crates are opened: the rack's front at the chest's height, the middle of its four bays.</summary>
        static readonly Vector3 CratesFront = new(0.655f, 1.585f, -3.09f);

        /// <summary>
        /// The upgrades as the van wears them (Tools/Blender/van_upgrades.py, in the van's frame), shown by
        /// <see cref="CarUpgradeLook"/>: the engine's levels on the shredder under the bonnet, the crates in the rack's bays (the
        /// first always there, one more per trunk level, a net over a bay without one; where E opens them,
        /// <see cref="CarCrateStack"/>), the radio in the dash and the loudspeakers over the windscreen with it, the teleport's
        /// button over the glovebox and the one over the windscreen with it, Linus asleep on his bed. All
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
            // (hung on another upgrade: shown and hidden with it)
            void With(GameObject on, GameObject part)
            {
                if (on == null || part == null) return;
                part.transform.SetParent(on.transform, true);
                part.SetActive(true);
            }
            var crates = Part("van_crates", true);
            if (crates != null)
            {
                crates.name = "Crates";
                look.Crates = SewerBuilder.UpgradeLevels(crates, "Crate", CarCrates.Count);
                look.Nets = SewerBuilder.UpgradeLevels(crates, "Bay", CarCrates.Count - 1, 2);
            }
            var use = Child(body, "CratesUse", CratesFront);
            use.transform.SetParent(model, true);
            car.Crates = use.AddComponent<CarCrateStack>();
            var shredder = Part("van_shredder", true);
            if (shredder != null)
            {
                shredder.name = "ShredderLevels";
                // (the third level's gold teeth turn with the drums: not under the level's holder)
                var teeth = new[] { (car.Grinder, "CabGoldEngine3Teeth"), (car.Grinder2, "CabGoldEngine3Teeth2") };
                look.Teeth = teeth.Select(t => Find(shredder, t.Item2)?.gameObject).ToArray();
                foreach (var (drum, part) in teeth) Ride(shredder, drum, part);
                foreach (var part in look.Teeth.Where(p => p != null)) part.SetActive(false);
                look.Shredder = SewerBuilder.UpgradeLevels(shredder, "Engine");
            }
            look.Radio = SewerBuilder.Radio(Part("van_radio", false));
            With(look.Radio, Part("van_speakers", true));
            look.PanicButton = SewerBuilder.PanicButton(Part("van_panic", false), car);
            With(look.PanicButton, SewerBuilder.PanicButton(Part("van_recall", true), car, 1));
            // (as the real one lies: StorageBot.Berth)
            var mule = SewerBuilder.SleepingMule(body, car.Den.localPosition + car.Den.localRotation * StorageBot.InDen, 180f + BedTurn);
            mule.transform.SetParent(model, true);
            look.KennelMule = mule;
        }

        /// <summary>
        /// What stands in the van (van_interior.py; painted as the car): its big fuel dial's needles to the dash, the AI's eye that looks
        /// round, the workbench's use, the two screens and the terminal with its tube. The screens and the tube hang under the
        /// body, not the model (<see cref="Car.Screens"/>).
        /// </summary>
        static void BuildInterior(Car car, Transform body, Transform model)
        {
            var interior = Model("van_interior");
            interior.transform.SetParent(body, false);
            SewerBuilder.PaintCar(interior);
            foreach (var c in interior.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            interior.transform.SetParent(model, true);

            Transform Part(string name)
            {
                var part = Find(interior, name);
                if (part == null) Debug.LogError($"[Builder] the van's inside has no {name} (van_interior.py)");
                return part;
            }
            car.Dash.Tank = Part("EyeNeedleTank");
            car.Dash.Need = Part("CabAmberNeed");

            // the AI's eye: its parts turn together about the pivot they share
            var lens = Part("CabScreenAiEye");
            if (lens != null)
            {
                var eye = Child(interior.transform, "AiEye");
                eye.transform.position = lens.position;
                foreach (var part in interior.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.EndsWith("AiEye")).ToArray())
                    part.transform.SetParent(eye.transform, true);
                eye.AddComponent<CarAiEye>().Car = car;
            }

            // under the model, so a right-hand car takes it to the other wall with the bench (CarLook.Mirror)
            var bench = Child(body, "BenchUse", BenchTop);
            bench.transform.SetParent(model, true);
            bench.AddComponent<CarWorkbench>();

            // the pictures lie just off the glass (measured on the model), as large as their frames leave it: the wide one hung over the terminal, tipped down to
            // the couch; the one on the dash
            CarScreen Screen(string name, Vector3 glass, Vector3 outward, Vector2 size)
            {
                var screen = Child(body, name, glass + outward.normalized * 0.002f).AddComponent<CarScreen>();
                screen.transform.localRotation = Quaternion.LookRotation(-outward, Vector3.up);
                screen.Size = size;
                return screen;
            }
            car.Screens = new[]
            {
                Screen("WideScreen", new Vector3(0.9392f, 2.12f, -0.95f), new Vector3(-0.9948f, -0.1018f, 0f), new Vector2(1.028f, 0.584f)),
                Screen("DashScreen", new Vector3(0.05f, 1.378f, 1.5954f), new Vector3(0f, 0.1219f, -0.9925f), new Vector2(0.500f, 0.297f)),
            };
            car.Terminal = VanTerminalBuilder.Build(car, body, new Vector3(0.8605f, 1.637f, -0.75f), new Vector2(0.252f, 0.166f));
        }

        /// <summary>
        /// The outside's own materials (<see cref="SewerBuilder"/>, VanPaint): the painted sheet, one sheet of maps for every fitting and the
        /// wheels, the lamps, the dusty glass. A lamp and a pane throw no shadow.
        /// </summary>
        static void PaintOutside(GameObject outside)
        {
            foreach (var r in outside.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name, material = n == "EyeHead" ? "VanLamp" : n == "EyeTail" ? "VanTail" : n.StartsWith("Glass") ? "VanGlass"
                    : n.StartsWith("Trim") || n.StartsWith("AccentWheel") ? "VanTrim" : "VanBody";
                r.sharedMaterial = SewerBuilder.CarMat(material);
                if (r.sharedMaterial == null) Debug.LogError($"[Builder] the van's {n} has no material {material}");
                if (n.StartsWith("Eye") || n.StartsWith("Glass")) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// A model file's parts laid straight under the van's model and its empty root gone: a right-hand car flips the model's own children
        /// one by one (<see cref="CarLook.Mirror"/>), and a door under a flipped parent would open inwards.
        /// </summary>
        static void TakeParts(GameObject from, Transform model)
        {
            from.transform.SetParent(model, false);
            foreach (var part in from.transform.Cast<Transform>().ToArray()) part.SetParent(model, true);
            Object.DestroyImmediate(from);
        }

        /// <summary>What is baked apart from the body, each on a sheet of maps of its own (minibus/inside.py): the cab's seats, dash, wheel and door cards; the couch, its blanket and the luggage over it; what the crew built onto the outside.</summary>
        static readonly (string file, string material)[] OwnSheets = { ("van_cab", "VanCab"), ("van_saloon", "VanSaloon"), ("van_custom", "VanCustom") };

        /// <summary>The three lamps on the ceiling over the walkway (van_interior.py STRIPS_Y): dim, no shadows.</summary>
        static readonly float[] StripsZ = { -0.05f, -1.45f, -2.85f };

        internal static GameObject BuildVan(CargoPiece piece)
        {
            var root = new GameObject("Van");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<CarTransform>();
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
            SewerBuilder.PaintCar(model);
            var outside = Model("van_outside");
            PaintOutside(outside);
            TakeParts(outside, model.transform);
            foreach (var (file, material) in OwnSheets)
            {
                var made = Model(file);
                if (SewerBuilder.CarMat(material) == null) Debug.LogError($"[Builder] no material {material} for {file}: its maps are missing (Art/Textures/Car/van)");
                foreach (var r in made.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = SewerBuilder.CarMat(material);
                TakeParts(made, model.transform);
            }
            car.Body = body.transform;
            car.Model = model.transform;
            car.Windscreen = SewerBuilder.Windscreen(body, new Vector3(0f, 1.585f, 1.721f), 34.55f); // (minibus/build.py glass() after van.form(): the outer face, bowed forward in the middle)
            car.LeftHandModel = true; // (van.py to_left_hand)
            car.Wheels = new[] { "AccentWheelFL", "AccentWheelFR", "AccentWheelRL", "AccentWheelRR" }.Select(n => Find(model, n)).ToArray();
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
                if (leaf == null) { Debug.LogError($"[Builder] the van has no door {name} (minibus/export.py)"); continue; }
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
            foreach (var opening in car.Doors) opening.Bars = Handles(opening, body.transform);
            // (one handle outside opens both rear doors)
            var rear = car.Doors.Where(d => d.Door == CarDoors.Rear).ToArray();
            var handled = rear.FirstOrDefault(d => d.Bars[0].Radius > 0f);
            foreach (var d in rear)
                if (handled != null && d != handled) d.Bars = d.Bars.Append(handled.Bars[0]).ToArray();

            // the seats where the model has them (the scripts' own x is Unity's: their mirror and the import's undo each other)
            car.Seats = new Transform[SeatPlan.Length];
            for (int i = 0; i < SeatPlan.Length; i++)
            {
                var place = SeatPlan[i];
                var s = Child(body.transform, $"Seat{i}", new Vector3(place.X, SeatTop, -place.Y));
                s.transform.localRotation = Quaternion.Euler(0f, place.Yaw, 0f);
                var use = s.AddComponent<CarSeat>();
                use.Car = car;
                use.Seat = i;
                use.Door = place.Door;
                use.Height = SeatTop - FloorTop;
                use.Look = place.Look;
                use.Stand = new Vector3(place.Stand.x, FloorTop + 0.02f, place.Stand.y);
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
            // Linus's den: his bed in the rack under the crates (StorageBot.Berth)
            car.Den = Child(body.transform, "Den", Bed).transform;
            car.Den.localRotation = Quaternion.Euler(0f, BedTurn, 0f);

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

            BuildInterior(car, body.transform, model.transform);
            BuildUpgrades(root, car, body.transform, model.transform);

            // solid: the hollow body (its floor, walls, roof, seats, the shut doors); the chassis under the floor is what the car
            // pushes itself out of walls with and what things on the ground meet — a player goes through it (the doorways' ramps
            // lead over it); the hull (for the walls ahead) is not a collider of its own
            car.Shell = BuildShell(body.transform);
            var chassis = Child(root.transform, "Chassis").AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.4f, -0.45f); // (the car stands about its own middle axle, most of it behind)
            chassis.size = new Vector3(2.34f, 0.28f, 6.5f);
            car.Chassis = chassis;
            chassis.gameObject.layer = Level.LevelMetrics.PlayersPassLayer;
            // the nose up to the engine bay's sill: its top under the shredder's mouth, so the hands reach in under the bonnet
            var nose = Child(root.transform, "Nose").AddComponent<BoxCollider>();
            nose.center = new Vector3(0f, 0.7f, 2.35f);
            nose.size = new Vector3(2.34f, 0.4f, 0.8f);
            var hull = Child(root.transform, "Hull").AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 1.30f, -0.45f);
            hull.size = new Vector3(2.41f, 2.35f, 6.64f);
            hull.enabled = false;
            car.Hull = hull;

            car.Headlights = new[]
            {
                // at the model's inner lamps (minibus/trim.py LAMPS, bent: 0.82 up, the nose at Unity z 2.75), just ahead of the bumper
                LevelLightBuilder.Lamp(root.transform, "HeadlightL", new Vector3(-0.66f, 0.82f, 2.95f), Quaternion.Euler(2f, -4f, 0f), LightType.Spot, new Color(1f, 0.95f, 0.85f), 45f, 65f),
                LevelLightBuilder.Lamp(root.transform, "HeadlightR", new Vector3(0.66f, 0.82f, 2.95f), Quaternion.Euler(2f, 4f, 0f), LightType.Spot, new Color(1f, 0.95f, 0.85f), 45f, 65f),
            };
            foreach (var l in car.Headlights) { l.spotAngle = 72f; l.innerSpotAngle = 10f; } // (as the pickup's: a soft beam)
            // the lamps' light hangs a hand under their lenses: right at them it burned the headliner white and left the rest dark.
            // Warm yellow bulbs, dim: the style shows lamps underground several times brighter than set here (VisualStyles.Underground),
            // so judge them by CarCabPictures, which does the same. The dome's lights the control panel over the windscreen
            var warm = new Color(1f, 0.73f, 0.38f);
            car.DomeLight = LevelLightBuilder.Lamp(body.transform, "DomeLight", new Vector3(0f, 2.26f, 0.42f), Quaternion.identity, LightType.Point, warm, 0.036f, 2.6f);
            LevelLightBuilder.Lamp(body.transform, "DashLight", new Vector3(0f, 1.96f, 1.04f), Quaternion.identity, LightType.Point, warm, 0.054f, 1.9f); // the map lamp under the panel (van_interior.py header())
            foreach (float z in StripsZ) LevelLightBuilder.Lamp(body.transform, "StripLight", new Vector3(0f, 2.28f, z), Quaternion.identity, LightType.Point, warm, 0.054f, 2.8f);
            var bench = LevelLightBuilder.Lamp(body.transform, "BenchLight", BenchLamp, Quaternion.Euler(90f, 0f, 0f), LightType.Spot, warm, 0.09f, 1.6f); // the clamp lamp's pool on the worktop
            bench.spotAngle = 95f;
            bench.innerSpotAngle = 30f;
            bench.transform.SetParent(model.transform, true); // (to the other wall with the bench in a right-hand car, as BenchUse)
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
