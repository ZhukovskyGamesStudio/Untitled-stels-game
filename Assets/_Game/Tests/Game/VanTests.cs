using System.Linq;
using NUnit.Framework;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The minibus (Vehicles/Van, Tools/Blender/van.py, built left-hand drive): eight seats, doors that open outwards on
    /// either side of the road, the shredder under the bonnet, the shelf, the workbench and the bed on the floor between the cab and the saloon.
    /// </summary>
    public class VanTests
    {
        const string VanPath = "Assets/_Game/Prefabs/Vehicles/Van.prefab";

        [Test]
        public void TheVanHasItsDoorsAndSeatsTheDriverBehindTheWheel()
        {
            var van = AssetDatabase.LoadAssetAtPath<Car>(VanPath);
            Assert.IsNotNull(van, "the minibus prefab");
            Assert.IsTrue(van.HasDoors);
            CollectionAssert.AreEquivalent(new[] { CarDoors.Driver, CarDoors.Passenger, CarDoors.Slide, CarDoors.Rear, CarDoors.Rear, CarDoors.Bonnet },
                van.Doors.Select(d => d.Door), "two cab doors, the sliding door, two rear leaves, the bonnet");
            foreach (var door in van.Doors.Where(d => d.Door != CarDoors.Bonnet))
            {
                Assert.IsNotNull(door.GetComponent<Renderer>(), $"{door.name}: the door's own part");
                Assert.IsTrue(door.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("Glass")), $"{door.name}: its window rides on it");
            }
            float wheel = van.transform.InverseTransformPoint(van.Steering.position).x;
            Assert.IsTrue(van.LeftHandModel && wheel < 0f, "the model built left-hand drive, and the car knows it");
            Assert.AreEqual(wheel, van.Seats[0].localPosition.x, 0.05f, "the driver behind the wheel");
            Assert.AreEqual(8, van.SeatCount, "the driver, two in the cab, five in the saloon");
            var seats = van.Seats.Select(s => s.localPosition).ToArray();
            Assert.AreEqual(3, seats.Count(p => Mathf.Abs(p.z - seats[0].z) < 0.01f), "the driver and the cab's double seat");
            Assert.IsTrue(seats.Skip(3).All(p => p.z < seats[0].z - 0.8f), "the saloon behind the cab");
            CollectionAssert.AreEqual(new[] { true, true, true, false, false, false, false, false },
                Enumerable.Range(0, van.SeatCount).Select(van.ReachesGlovebox), "the panic button from the cab's three seats only");
            for (int i = 0; i < seats.Length; i++)
            {
                Assert.AreEqual(i, van.Seats[i].GetComponent<CarSeat>().Seat);
                for (int j = i + 1; j < seats.Length; j++)
                    Assert.Greater(Vector3.Distance(seats[i], seats[j]), 0.37f, $"seats {i} and {j} apart");
            }
            CollectionAssert.AreEqual(new[] { CarDoors.Driver, CarDoors.Passenger, CarDoors.Passenger }.Concat(Enumerable.Repeat(CarDoors.Slide, 5)),
                Enumerable.Range(0, van.SeatCount).Select(van.DoorOf), "the cab's seats through their doors, the saloon through the sliding door");
            // each seat point on a cushion's top: the seats' mesh has its top face there
            var mesh = van.GetComponentsInChildren<MeshFilter>().First(m => m.name == "Seat");
            var tops = mesh.sharedMesh.vertices.Select(v => van.transform.InverseTransformPoint(mesh.transform.TransformPoint(v))).ToArray();
            foreach (var p in seats)
                Assert.IsTrue(tops.Any(v => Mathf.Abs(v.y - p.y) < 0.02f && new Vector2(v.x - p.x, v.z - p.z).magnitude < 0.32f), $"a seat point at {p} on a cushion");
            Assert.IsNotNull(van.Bed, "the bed");
        }

        static Bounds PartBounds(Car van, params string[] names)
        {
            var parts = van.GetComponentsInChildren<MeshFilter>().Where(m => names.Contains(m.name)).ToArray();
            Assert.AreEqual(names.Length, parts.Length, string.Join(", ", names));
            var b = new Bounds(van.transform.InverseTransformPoint(parts[0].transform.TransformPoint(parts[0].sharedMesh.vertices[0])), Vector3.zero);
            foreach (var m in parts)
                foreach (var v in m.sharedMesh.vertices) b.Encapsulate(van.transform.InverseTransformPoint(m.transform.TransformPoint(v)));
            return b;
        }

        static Vector3[] InCar(Car van, MeshFilter m) => m.sharedMesh.vertices.Select(v => van.transform.InverseTransformPoint(m.transform.TransformPoint(v))).ToArray();

        /// <summary>How high the shut bonnet's underside (its frame with it) is over a point of the car (its own x and z); nothing over it — as high as one likes.</summary>
        static System.Func<float, float, float> LidOver(Car van)
        {
            var faces = new System.Collections.Generic.List<(Vector3 a, Vector3 b, Vector3 c)>();
            foreach (var m in van.GetComponentsInChildren<MeshFilter>().Where(m => m.name == "DoorBonnet" || m.name == "DarkDoorBonnet"))
            {
                var v = InCar(van, m);
                var tris = m.sharedMesh.triangles;
                for (int i = 0; i < tris.Length; i += 3) faces.Add((v[tris[i]], v[tris[i + 1]], v[tris[i + 2]]));
            }
            Assert.IsNotEmpty(faces, "the bonnet");
            return (x, z) =>
            {
                float low = float.MaxValue;
                foreach (var (a, b, c) in faces)
                {
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, w = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                    if (u >= 0f && w >= 0f && u + w <= 1f) low = Mathf.Min(low, u * a.y + w * b.y + (1f - u - w) * c.y);
                }
                return low;
            };
        }

        /// <summary>Every high corner of these parts under the shut bonnet right over it.</summary>
        static void AssertUnderTheLid(Car van, System.Collections.Generic.IEnumerable<MeshFilter> parts)
        {
            var lid = LidOver(van);
            foreach (var m in parts)
                foreach (var v in InCar(van, m).Where(v => v.y > 0.86f).Distinct())
                    Assert.Less(v.y, lid(v.x, v.z) - 0.005f, $"{m.name} under the shut bonnet at {v}");
        }

        /// <summary>The shredder sits under the bonnet, nothing of it through the lid; its mouth (the hopper) over the drum.</summary>
        [Test]
        public void TheShredderSitsUnderTheShutBonnet()
        {
            var van = AssetDatabase.LoadAssetAtPath<Car>(VanPath);
            var hopper = van.GetComponentInChildren<CarHopper>();
            Assert.IsNotNull(hopper, "the shredder's mouth");
            Assert.IsTrue(van.Grinder != null && van.Grinder2 != null, "its two drums");
            foreach (var drum in new[] { van.Grinder, van.Grinder2 })
                Assert.AreEqual(3, drum.GetComponentsInChildren<MeshRenderer>().Length, $"{drum.name}: its cutters and their edges turn with it");
            Assert.IsNotNull(van.GetComponent<CarShredder>(), "the heap it chews");
            var shredder = PartBounds(van, "AccentHopper", "CabPaintBayHopper", "AccentHopperGrinder", "AccentHopperGrinder2");
            var lid = PartBounds(van, "DoorBonnet");
            AssertUnderTheLid(van, van.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("Hopper") || m.name.Contains("BayShredder") || m.name.Contains("BayMotor")));
            Assert.IsTrue(lid.min.x < shredder.min.x && lid.max.x > shredder.max.x && lid.min.z < shredder.min.z && lid.max.z > shredder.max.z,
                "…and under the lid all round");
            var mouth = van.transform.InverseTransformPoint(hopper.Point);
            Assert.IsTrue(shredder.Contains(mouth) || Mathf.Abs(mouth.y - shredder.max.y) < 0.03f, "the mouth at the hopper's rim");
            Assert.Less(mouth.y, LidOver(van)(mouth.x, mouth.z), "the mouth under the lid");
        }

        /// <summary>
        /// The floor things lie on loose: every spot of it on the floor's top inside the saloon, clear of the seats, the
        /// housings, the workbench, the crates and Linus's cushion; the workbench along the door side's wall clear of the
        /// seats; the saloon's rows (doubles by the driver's wall, the first across from the sliding door, the second behind
        /// it, a single on the door side in line with the second); the crates behind the second row across from the bench;
        /// Linus's den on his cushion in the back corner by the driver's wall.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheFloorHoldsTheThingsTheRowsTheBenchTheCratesAndLinusCushion(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                float driver = Mathf.Sign(van.Seats[0].localPosition.x);
                Assert.IsNotNull(van.Bench, "the workbench");
                var use = t.InverseTransformPoint(van.Bench.transform.position);
                Assert.AreEqual(-driver, Mathf.Sign(use.x), "the bench along the door side's wall");
                Assert.IsTrue(use.z < -1.2f && use.z > -2.65f && Mathf.Abs(use.y - 1.2f) < 0.05f, $"used at its worktop behind the seats ({use})");

                // the rows: seats 3, 4 across from the sliding door, 5, 6 behind them by the driver's wall, 7 the door side's single in line with them
                var seat = van.Seats.Select(s => t.InverseTransformPoint(s.position)).ToArray();
                Assert.AreEqual(8, seat.Length);
                Assert.IsTrue(seat[3].z > -0.55f && seat[3].z < 0.52f && Mathf.Abs(seat[3].z - seat[4].z) < 0.01f, "the first row across from the sliding door's opening");
                Assert.IsTrue(seat[5].z < seat[3].z - 0.6f && Mathf.Abs(seat[5].z - seat[6].z) < 0.01f, "the second row behind it");
                Assert.AreEqual(seat[5].z, seat[7].z, 0.01f, "the single in line with the second row");
                foreach (int i in new[] { 3, 4, 5, 6 }) Assert.AreEqual(driver, Mathf.Sign(seat[i].x), $"seat {i} on the driver's side");
                Assert.AreEqual(-driver, Mathf.Sign(seat[7].x), "the single on the door side");
                Assert.AreEqual(seat[3].x, seat[5].x, 0.01f, "the rows one behind the other");

                // every spot of the floor: on its top, in the saloon, clear of what stands on it
                var shell = van.Shell;
                var solid = shell.Boxes.Where(b => !b.name.StartsWith("Floor") && b != shell.SlideRamp && b != shell.RearRamp).ToArray();
                Assert.Greater(van.Floor.Count, 0, "the floor's areas");
                float area = 0f;
                foreach (var r in van.Floor)
                {
                    area += r.width * r.height;
                    for (float x = r.xMin + 1f; x <= r.xMax - 1f + 0.01f; x += Mathf.Max(1f, (r.width - 2f) / 6f))
                        for (float z = r.yMin + 1f; z <= r.yMax - 1f + 0.01f; z += Mathf.Max(1f, (r.height - 2f) / 6f))
                        {
                            var at = van.Bed.TransformPoint(new Vector3(x, 0f, z) / 100f);
                            var local = t.InverseTransformPoint(at);
                            Assert.AreEqual(0.55f, local.y, 0.02f, $"spot {x},{z} on the floor's top");
                            Assert.IsTrue(shell.Holds(local + Vector3.up * 0.05f), $"spot {x},{z} in the saloon ({local})");
                            foreach (var b in solid)
                            {
                                var inBox = b.transform.InverseTransformPoint(at + t.up * 0.05f) - b.center;
                                bool inside = Mathf.Abs(inBox.x) < b.size.x / 2f && Mathf.Abs(inBox.y) < b.size.y / 2f && Mathf.Abs(inBox.z) < b.size.z / 2f;
                                Assert.IsFalse(inside, $"spot {x},{z} ({local}) clear of {b.name}");
                            }
                        }
                }
                Assert.Greater(area, 15000f, "a metre and a half of floor at least");
                // a thing dropped anywhere on the floor lands on it (the cab's, beside the rows, by the rear doors); outside
                // the walls, behind the rear doors, on the ground, over the bonnet — not
                foreach (var inside in new[] { new Vector3(-0.2f * driver, 1.0f, 0.3f), new Vector3(-0.4f * driver, 0.7f, -1.6f), new Vector3(0f, 0.7f, -2.5f), new Vector3(0.2f, 0.7f, 1.5f) })
                    Assert.IsTrue(van.OverBed(t.TransformPoint(inside), out _), $"dropped over the floor at {inside}");
                foreach (var outside in new[] { new Vector3(1.3f, 1.0f, 0.3f), new Vector3(-1.3f, 1.0f, 0.3f), new Vector3(0f, 1.0f, -3.0f), new Vector3(0.3f, 0.05f, 0.3f), new Vector3(0f, 1.1f, 2.4f) })
                    Assert.IsFalse(van.OverBed(t.TransformPoint(outside), out _), $"dropped at {outside}: not through the body");

                // the crates: behind the second row on the driver's side, across the aisle from the bench, E at the bottom one's face
                Assert.IsNotNull(van.Crates, "the crates' stack");
                Assert.AreEqual(CarCrates.Count, shell.Crates.Length, "a box per crate");
                var bottom = t.InverseTransformPoint(shell.Crates[0].transform.position);
                Assert.Less(bottom.z, seat[5].z - 0.4f, "behind the second row");
                Assert.AreEqual(driver, Mathf.Sign(bottom.x), "on the driver's side");
                Assert.IsTrue(bottom.z < use.z + 0.5f && bottom.z > use.z - 0.5f, "across from the workbench");
                var point = t.InverseTransformPoint(van.Crates.Point);
                Assert.AreEqual(bottom.z, point.z, 0.05f);
                Assert.Less(point.y, 0.55f + 0.3f, "at the bottom crate, there at every trunk level");
                Assert.Less(Mathf.Abs(point.x), Mathf.Abs(bottom.x), "on its face to the aisle");
                for (int k = 1; k < CarCrates.Count; k++)
                    Assert.Greater(shell.Crates[k].transform.position.y, shell.Crates[k - 1].transform.position.y, $"crate {k + 1} on crate {k}");

                // Linus sleeps on his cushion in the back corner, right behind the crates, and hops out at the rear doors
                var den = t.InverseTransformPoint(van.Den.position);
                Assert.Less(den.z, -2.1f, "at the back");
                Assert.Less(den.z, bottom.z, "behind the crates");
                Assert.AreEqual(driver, Mathf.Sign(den.x), "the cushion by the driver's wall");
                Assert.AreEqual(0.59f, den.y, 0.03f, "pressed into the cushion");
                Assert.Less(t.InverseTransformDirection(-van.Den.forward).z, -0.9f, "he hops out at the rear doors");
                Assert.IsTrue(van.Seats.All(s => Vector3.Distance(s.position, van.Den.position) > 0.75f), "no seat over the den");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>
        /// Everything inside rides the body's bounce: the seats, the floor and what lies on it, the den, the crates, the
        /// shell one stands in are the body's, so a bump moves them all as one (the user, 2026-12-18: things and players
        /// stood still while the van shook).
        /// </summary>
        [Test]
        public void EverythingInsideRidesTheBody()
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                var body = van.Body;
                Assert.AreSame(body, van.Frame, "the car's frame is its body");
                foreach (var part in van.Seats.Concat(new[] { van.Bed, van.CargoRoot, van.Den, van.Shell.transform, van.Crates.transform, van.Bench.transform }))
                    Assert.IsTrue(part.IsChildOf(body), $"{part.name} under the body");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>
        /// The upgrades as the van wears them: the engine's three levels on the shredder, all under the shut bonnet; the
        /// trunk's crates stacked on the first, each in its box of the shell; the radio, the panic button; Linus asleep on
        /// his cushion.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheVanWearsTheUpgradesInItsOwnPlaces(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                var look = van.GetComponent<CarUpgradeLook>();
                Assert.IsNotNull(look, "the upgrades' look");
                Assert.AreEqual(3, look.Shredder.Length);
                Assert.IsTrue(look.Shredder.All(l => l != null && l.GetComponentsInChildren<MeshRenderer>(true).Length > 0), "each engine level has its parts");
                AssertUnderTheLid(van, look.Shredder.SelectMany(l => l.GetComponentsInChildren<MeshFilter>(true)));
                Assert.AreEqual(CarCrates.Count, look.Crates.Length);
                for (int k = 0; k < CarCrates.Count; k++)
                {
                    var parts = look.Crates[k].GetComponentsInChildren<MeshRenderer>(true);
                    Assert.Greater(parts.Length, 0, $"crate {k + 1} has its parts");
                    var box = van.Shell.Crates[k];
                    foreach (var mesh in look.Crates[k].GetComponentsInChildren<MeshFilter>(true))
                        foreach (var v in mesh.sharedMesh.vertices)
                        {
                            var inBox = box.transform.InverseTransformPoint(mesh.transform.TransformPoint(v)) - box.center;
                            Assert.IsTrue(Mathf.Abs(inBox.x) < box.size.x / 2f + 0.03f && Mathf.Abs(inBox.y) < box.size.y / 2f + 0.03f && Mathf.Abs(inBox.z) < box.size.z / 2f + 0.03f,
                                $"crate {k + 1}'s {mesh.name} in its box ({inBox})");
                        }
                }
                // the boxes one stands against: as many as stand there
                van.Shell.ShowCrates(CarCrates.CountAt(0));
                Assert.IsTrue(van.Shell.Crates[0].enabled && !van.Shell.Crates[1].enabled, "one crate with no trunk");
                van.Shell.ShowCrates(CarCrates.CountAt(3));
                Assert.IsTrue(van.Shell.Crates.All(b => b.enabled), "four at the last level");
                Assert.IsNotNull(look.Radio, "the radio");
                Assert.IsNotNull(look.PanicButton, "the panic button");
                float driver = Mathf.Sign(van.Seats[0].localPosition.x);
                Assert.AreEqual(-driver, Mathf.Sign(t.InverseTransformPoint(look.PanicButton.GetComponentInChildren<CarPanicButton>(true).Point).x), "over the glovebox");
                Assert.IsNotNull(look.KennelMule, "Linus asleep");
                var lies = t.InverseTransformPoint(van.Den.position) + new Vector3(Stealth.Game.StorageBot.InDen.x * -driver, Stealth.Game.StorageBot.InDen.y, Stealth.Game.StorageBot.InDen.z);
                Assert.Less(Vector3.Distance(t.InverseTransformPoint(look.KennelMule.transform.position), lies), 0.02f, "curled on his cushion");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>
        /// E at either rear leaf opens and shuts both (one door); a seat is taken through its open door, the cab door shuts
        /// behind; the rear row gets out on the sliding door's side.
        /// </summary>
        [Test]
        public void EitherRearLeafWorksTheRearDoorsAndTheRearRowGetsOutAtTheSlidingDoor()
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings());
                var leaves = Enumerable.Range(0, van.Doors.Length).Where(i => van.Doors[i].Door == CarDoors.Rear).ToArray();
                Assert.AreEqual(2, leaves.Length);
                van.ToggleDoorServer(leaves[0]);
                Assert.IsTrue(van.DoorOpen(CarDoors.Rear), "one leaf opens the rear doors");
                van.ToggleDoorServer(leaves[1]);
                Assert.IsFalse(van.DoorOpen(CarDoors.Rear), "the other shuts them");
                Assert.IsFalse(van.CanSit(0), "the driver's door shut: no getting in");
                van.ToggleDoorServer(System.Array.FindIndex(van.Doors, d => d.Door == CarDoors.Driver));
                Assert.IsTrue(van.CanSit(0) && !van.CanSit(1) && !van.CanSit(2));
                float slide = Mathf.Sign(van.transform.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).transform.position).x);
                var hull = van.GetComponentsInChildren<BoxCollider>().Where(c => c.enabled).ToArray();
                var opening = van.transform.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).ShutPosition);
                for (int seat = 0; seat < van.SeatCount; seat++)
                {
                    var exit = van.ExitPoint(seat);
                    var local = van.transform.InverseTransformPoint(exit);
                    if (seat > 0) Assert.AreEqual(slide, Mathf.Sign(local.x), $"seat {seat} gets out on the door side");
                    else Assert.AreNotEqual(slide, Mathf.Sign(local.x), "the driver at the driver's door");
                    if (van.DoorOf(seat) == CarDoors.Slide) Assert.AreEqual(opening.z, local.z, 0.01f, $"seat {seat}: out in front of the sliding door's opening");
                    var capsule = exit + Vector3.up * 0.9f;
                    foreach (var c in hull)
                        Assert.Greater((c.ClosestPoint(capsule) - capsule).magnitude, 0.3f, $"seat {seat} gets out clear of {c.name}");
                }
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>A player's capsule walked through these points of the car (its own x and z) over the ground beside it, as the motor moves it; where it ended, in the car's space.</summary>
        static Vector3 Walk(Car van, float height, float stride, params Vector2[] path)
        {
            var player = TestAssets.Player.GetComponent<CharacterController>();
            var go = new GameObject("Capsule");
            try
            {
                go.layer = Stealth.Level.LevelMetrics.PlayerLayer;
                var cc = go.AddComponent<CharacterController>();
                cc.radius = player.radius;
                cc.skinWidth = player.skinWidth;
                cc.slopeLimit = player.slopeLimit;
                cc.height = height;
                cc.center = new Vector3(0f, height / 2f, 0f);
                var t = van.transform;
                go.transform.position = t.TransformPoint(new Vector3(path[0].x, 0.05f, path[0].y));
                Physics.SyncTransforms();
                foreach (var to in path.Skip(1))
                    for (int i = 0; i < 4f / stride; i++)
                    {
                        var now = t.InverseTransformPoint(go.transform.position);
                        var left = new Vector3(to.x - now.x, 0f, to.y - now.z);
                        if (left.magnitude < stride) break;
                        var step = t.TransformVector(Vector3.ClampMagnitude(left, stride)) + Vector3.down * stride;
                        cc.stepOffset = Stealth.Player.PlayerMotor.StepFor(cc, step, player.stepOffset);
                        cc.Move(step);
                    }
                return t.InverseTransformPoint(go.transform.position);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Crouched, one walks in through the open sliding door, down the aisle past the rows and the workbench, and out at
        /// the rear doors; a shut door is a wall; standing there is no going in. On either side of the road.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void OneWalksThroughTheSaloonCrouched(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath), new Vector3(0f, 500f, 0f), Quaternion.Euler(0f, 30f, 0f));
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();
            try
            {
                ground.size = new Vector3(20f, 1f, 20f);
                ground.transform.position = new Vector3(0f, 499.5f, 0f);
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                float crouched = Stealth.Player.PlayerController.CrouchHeight, side = Mathf.Sign(van.transform.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).ShutPosition).x);
                Vector2 At(float x, float z) => new(x * side, z);
                var inside = new[] { At(1.7f, 0f), At(0.27f, 0f), At(0.27f, -1.0f), At(0.38f, -1.6f), At(0.36f, -2.35f) };
                var through = inside.Append(At(0.36f, -3.9f)).ToArray();
                Assert.Greater(Walk(van, crouched, 0.03f, inside).x * side, 1.2f, "the sliding door shut: outside");
                van.SetDoorServer(CarDoors.Slide, true);
                Assert.Greater(Walk(van, Stealth.Player.PlayerController.StandHeight, 0.03f, inside).x * side, 0.9f, "standing one does not go in under the roof");
                foreach (float stride in new[] { 0.01f, 0.03f, 0.06f })          // (a frame's step at a high and a low frame rate)
                    foreach (float z in new[] { -0.2f, 0f, 0.2f })               // (the length of the doorway)
                    {
                        var first = Walk(van, crouched, stride, At(1.8f, z), At(0.35f, z));
                        Assert.IsTrue(van.Shell.Holds(first) && Mathf.Abs(first.x * side - 0.35f) < 0.1f && Mathf.Abs(first.y - 0.55f) < 0.06f,
                            $"on the floor inside the sliding door (from {z}, a step of {stride}: {first})");
                        var left = Walk(van, crouched, stride, At(1.8f, z), At(0.35f, z), At(1.8f, z));
                        Assert.IsTrue(left.x * side > 1.7f && left.y < 0.1f, $"and out again ({left})");
                    }
                var back = Walk(van, crouched, 0.03f, inside);
                Assert.Less(Vector2.Distance(new Vector2(back.x, back.z), inside[^1]), 0.1f, $"down the aisle to the back ({back})");
                Assert.IsTrue(van.Shell.Holds(back));
                Assert.Greater(Walk(van, crouched, 0.03f, through).z, -2.75f, "the rear doors shut: a wall");
                van.SetDoorServer(CarDoors.Rear, true);
                var outside = Walk(van, crouched, 0.03f, through);
                Assert.IsTrue(outside.z < -3.8f && outside.y < 0.1f, $"out at the rear doors, on the ground ({outside})");
                Assert.Less(Vector2.Distance(new Vector2(Walk(van, crouched, 0.03f, through.Reverse().ToArray()).x, 0f), new Vector2(1.7f * side, 0f)), 0.1f, "and back in there, out at the side");
            }
            finally
            {
                Object.DestroyImmediate(van.gameObject);
                Object.DestroyImmediate(ground.gameObject);
            }
        }

        /// <summary>Getting up from a saloon seat one stands crouched in the aisle clear of everything; the cab's seats are left beside the car.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void GettingUpInTheSaloonOneStandsClearOfTheSeats(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                Physics.SyncTransforms();
                var t = van.transform;
                float r = TestAssets.Player.GetComponent<CharacterController>().radius;
                for (int seat = 0; seat < van.SeatCount; seat++)
                {
                    var stand = van.StandPoint(seat);
                    Assert.AreEqual(van.DoorOf(seat) == CarDoors.Slide, stand != null, $"seat {seat}");
                    if (stand == null) continue;
                    Assert.IsTrue(van.Inside(stand.Value), $"seat {seat}: inside the saloon");
                    foreach (var box in van.Shell.Boxes.Where(b => b.enabled && b.name != "Floor"))
                        for (float h = r + 0.01f; h <= Stealth.Player.PlayerController.CrouchHeight - r; h += 0.1f)
                        {
                            var p = stand.Value + t.up * h;
                            Assert.Greater(Vector3.Distance(box.ClosestPoint(p), p), r - 0.005f, $"seat {seat}: getting up clear of {box.name}");
                        }
                }
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>The dash: four needles lying straight up their dials at rest, on either side of the road; a pressed pedal goes ahead, away from the driver.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheNeedlesTurnAndThePedalsGoDown(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                var dash = van.Dash;
                Assert.IsTrue(dash != null && dash.HasPedals);
                foreach (var needle in new[] { dash.Fuel, dash.Revs, dash.Speed, dash.Heat })
                    Assert.Less(Quaternion.Angle(needle.localRotation, Quaternion.identity), 0.1f, $"{needle.name} rests unturned");
                float Tip(Transform needle) // how far the needle's middle lies to the driver's right of its hub
                    => t.InverseTransformPoint(needle.TransformPoint(needle.GetComponent<MeshFilter>().sharedMesh.bounds.center)).x - t.InverseTransformPoint(needle.position).x;
                var motor = new CarEngine();
                dash.Show(0f, 0f, motor);
                Assert.Less(Tip(dash.Fuel), -0.002f, "the tank empty: the needle to the left");
                Assert.Less(Tip(dash.Speed), -0.002f);
                var rest = new[] { dash.Gas, dash.Brake, dash.Clutch }.Select(p => t.InverseTransformPoint(p.Middle)).ToArray();
                Assert.IsTrue(rest[0].x > rest[1].x && rest[1].x > rest[2].x, "from the right: the gas, the brake, the clutch");
                for (int i = 0; i < 60; i++) motor.Step(15f, 15f, true, new CarInput { Throttle = 1f }, 1f / 30f);
                dash.Show(1f, 70f / 3.6f, motor);
                Assert.Greater(Tip(dash.Fuel), 0.002f, "full: to the right");
                Assert.Greater(Tip(dash.Speed), 0.002f);
                Assert.Greater(Tip(dash.Revs), 0f, "the revs high at full speed");
                Assert.Greater(t.InverseTransformPoint(dash.Gas.Middle).z, rest[0].z + 0.015f, "the gas pressed goes ahead");
                for (int i = 0; i < 30; i++) motor.Step(15f, 15f, true, new CarInput { Brake = true }, 1f / 30f);
                dash.Show(1f, 15f, motor);
                Assert.Greater(t.InverseTransformPoint(dash.Brake.Middle).z, rest[1].z + 0.015f, "the brake pressed goes ahead");
                Assert.AreEqual(rest[0].z, t.InverseTransformPoint(dash.Gas.Middle).z, 0.002f, "…and the gas is let go");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>From the sliding door's opening every saloon seat can be looked at and is the one offered; a taken one gives way to a free one beside it.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void EverySaloonSeatIsTakenFromTheSlidingDoorsOpening(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                var opening = t.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).ShutPosition);
                float side = Mathf.Sign(opening.x);
                for (int seat = 3; seat < van.SeatCount; seat++)
                {
                    var point = van.Seats[seat].GetComponent<CarSeat>().Point;
                    var offered = new[] { -0.45f, -0.2f, 0f, 0.3f }.Select(dz =>
                    {
                        var feet = t.TransformPoint(new Vector3(side * 1.32f, 0f, opening.z + dz));
                        var eye = feet + Vector3.up * 1.62f;
                        return van.SeatLookedAt(CarDoors.Slide, feet, new Stealth.Player.Aim(eye, point - eye));
                    }).ToArray();
                    CollectionAssert.Contains(offered, seat, $"seat {seat} looked at from the opening");
                }
                var behind = t.TransformPoint(new Vector3(-side * 1.32f, 0f, -0.8f));
                var seen = van.Seats[3].GetComponent<CarSeat>().Point;
                Assert.AreEqual(-1, van.SeatLookedAt(CarDoors.Slide, behind, new Stealth.Player.Aim(behind + Vector3.up * 1.62f, seen - behind - Vector3.up * 1.62f)), "not through the wall of the other side");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>
        /// Sitting, one looks at a free seat beside and it is the one offered; eyes on the road or over the row ahead — none
        /// (E gets out); a taken one, and one behind the cab's wall — none. Both cars, the wheel on either side.
        /// </summary>
        [TestCase(VanPath, true)]
        [TestCase(VanPath, false)]
        [TestCase("Assets/_Game/Prefabs/Vehicles/Car.prefab", true)]
        public void OneMovesOverToTheSeatLookedAt(string path, bool leftHand)
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(path));
            try
            {
                car.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                car.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
                var t = car.transform;
                int moves = 0;
                for (int from = 0; from < car.SeatCount; from++)
                    foreach (float up in new[] { 0.65f, 0.75f, 0.85f }) // (short and tall)
                    {
                        var eye = car.Seats[from].position + t.up * up + t.forward * 0.1f;
                        foreach (float pitch in new[] { 0f, 6f, 15f })
                            foreach (float yaw in new[] { -20f, 0f, 20f })
                                Assert.AreEqual(-1, car.SeatBeside(from, new Stealth.Player.Aim(eye, t.rotation * Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward)), $"from {from}, eyes {up} up, looking ahead {pitch}° down, {yaw}° aside");
                        for (int to = 0; to < car.SeatCount; to++)
                        {
                            var aim = new Stealth.Player.Aim(eye, car.Seats[to].position + t.up * 0.2f - eye);
                            if (to == from) continue;
                            bool cab = car.HasDoors ? from < 3 == to < 3 : from < 2 == to < 2;
                            if (!cab) { Assert.AreNotEqual(to, car.SeatBeside(from, aim), $"{from} → {to}: through the wall"); continue; }
                            Assert.AreEqual(to, car.SeatBeside(from, aim), $"{from} → {to}, eyes {up} up");
                            moves++;
                        }
                    }
                Assert.Greater(moves, 10);
                car.ApplySeats(Enumerable.Range(0, car.SeatCount).Select(i => i == 1 ? 7ul : Car.Nobody).ToArray());
                var from0 = car.Seats[0].position + t.up * 0.75f;
                Assert.AreNotEqual(1, car.SeatBeside(0, new Stealth.Player.Aim(from0, car.Seats[1].position + t.up * 0.2f - from0)), "a taken seat is nothing to E");
            }
            finally { Object.DestroyImmediate(car.gameObject); }
        }

        /// <summary>The server moves one over at once, through shut doors, and only within the cab or within the saloon.</summary>
        [Test]
        public void TheServerMovesOneOverInsideTheCar()
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            var player = Object.Instantiate(TestAssets.Player);
            try
            {
                var who = player.GetComponent<Stealth.Player.PlayerController>();
                ulong id = who.ClientId;
                van.SitServer(who, 0);
                Assert.AreEqual(-1, van.SeatOf(id), "all doors shut: not from outside");
                van.SetDoorServer(CarDoors.Driver, true);
                van.SitServer(who, 0);
                Assert.AreEqual(0, van.SeatOf(id));
                Assert.AreEqual(0, van.DoorsOpen, "the door shut behind");
                van.SitServer(who, 2);
                Assert.AreEqual(2, van.SeatOf(id), "moved over");
                Assert.AreEqual(1, van.Occupants.Count(o => o == id), "…off the first seat");
                Assert.AreEqual(0, van.DoorsOpen, "…no door touched");
                van.SetDoorServer(CarDoors.Slide, true);
                van.SitServer(who, 4);
                Assert.AreEqual(2, van.SeatOf(id), "not through the wall into the saloon");
                van.SitServer(who, 2);
                Assert.AreEqual(-1, van.SeatOf(id), "one's own seat: out");
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>Each door opens away from the van — with the wheel on the left (the model mirrored) and on the right.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheDoorsOpenOutwards(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                foreach (var door in van.Doors)
                {
                    var shut = t.InverseTransformPoint(door.GetComponent<Renderer>().bounds.center);
                    door.Pose(1f);
                    var open = t.InverseTransformPoint(door.GetComponent<Renderer>().bounds.center);
                    if (door.Moves == CarOpening.Motion.Slide)
                    {
                        Assert.Less(open.z, shut.z - 0.9f, $"{door.name}: rolls back along the body");
                        Assert.Greater(Mathf.Abs(open.x), Mathf.Abs(shut.x) + 0.04f, "…outside it");
                    }
                    else if (door.Moves == CarOpening.Motion.Lift) Assert.Greater(open.y, shut.y + 0.25f, $"{door.name}: lifts its front up");
                    else if (door.Door == CarDoors.Rear) Assert.Less(open.z, shut.z - 0.3f, $"{door.name}: swings out behind");
                    else Assert.Greater(Mathf.Abs(open.x), Mathf.Abs(shut.x) + 0.3f, $"{door.name}: swings out to its side");
                }
                float slide = t.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).transform.position).x;
                float driver = van.Seats[0].localPosition.x;
                Assert.AreNotEqual(Mathf.Sign(driver), Mathf.Sign(slide), "the sliding door on the passenger's side");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }
    }
}
