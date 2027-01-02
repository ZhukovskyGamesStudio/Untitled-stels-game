using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The minibus (Vehicles/Van, Tools/Blender/van.py, minibus/ and van_interior.py, built left-hand drive): six seats, four of them a couch along the
    /// driver's wall, doors that open outwards on either side of the road, the shredder under the bonnet, the terminal, the workbench, the
    /// crates over Linus's bed along the other wall, the loot behind the couch, and a clear walkway one goes through upright.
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
            Assert.AreEqual(6, van.SeatCount, "the driver, the passenger, four on the couch");
            var seats = van.Seats.Select(s => s.localPosition).ToArray();
            Assert.AreEqual(seats[0].z, seats[1].z, 0.01f, "the front two side by side");
            Assert.IsTrue(seats.Skip(2).All(p => p.z < seats[0].z - 0.8f), "the couch behind them");
            Assert.IsTrue(seats.Skip(2).All(p => Mathf.Abs(p.x - seats[2].x) < 0.01f && p.x < -0.6f), "…along the driver's wall");
            for (int i = 0; i < seats.Length; i++)
            {
                Assert.AreEqual(i, van.Seats[i].GetComponent<CarSeat>().Seat);
                Assert.AreEqual(i < 2 ? 0f : 90f, van.Seats[i].localEulerAngles.y, 0.1f, $"seat {i}: at the road, the couch across the car");
                for (int j = i + 1; j < seats.Length; j++)
                    Assert.Greater(Vector3.Distance(seats[i], seats[j]), 0.5f, $"seats {i} and {j} a shoulder's width apart");
            }
            CollectionAssert.AreEqual(new[] { CarDoors.Driver, CarDoors.Passenger }.Concat(Enumerable.Repeat(CarDoors.Slide, 4)),
                Enumerable.Range(0, van.SeatCount).Select(van.DoorOf), "the front seats through their doors, the couch through the sliding door");
            // each seat point on a cushion's top: the seats' and the couch's meshes have their top faces there
            var tops = van.GetComponentsInChildren<MeshFilter>().Where(m => m.name is "Seat" or "CabCouch").SelectMany(m => InCar(van, m)).ToArray();
            foreach (var p in seats)
                Assert.IsTrue(tops.Any(v => Mathf.Abs(v.y - p.y) < 0.03f && new Vector2(v.x - p.x, v.z - p.z).magnitude < 0.32f), $"a seat point at {p} on a cushion");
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

        /// <summary>
        /// The van on its own maps (Tools/Blender/minibus): every door of the painted sheet with its fittings and its card hung under it, the lamps and
        /// the glass with their pictures, the cab and the couch on their sheets, four wheels that turn about their axles and stand on the ground.
        /// </summary>
        [Test]
        public void TheVanWearsItsOwnMapsAndItsFittingsRideOnTheirDoors()
        {
            var van = AssetDatabase.LoadAssetAtPath<Car>(VanPath);
            var parts = van.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var door in van.Doors)
            {
                Assert.AreEqual("VanBody", door.GetComponent<MeshRenderer>().sharedMaterial.name, $"{door.name}: painted sheet");
                var trim = parts.FirstOrDefault(r => r.name == "Trim" + door.name);
                Assert.IsTrue(trim != null && trim.transform.IsChildOf(door.transform), $"{door.name}: its fittings ride on it");
                if (door.Door == CarDoors.Rear || door.Door == CarDoors.Bonnet)
                {
                    var own = parts.FirstOrDefault(r => r.name == "Custom" + door.name);
                    Assert.IsTrue(own != null && own.transform.IsChildOf(door.transform), $"{door.name}: what the crew bolted onto it rides on it");
                }
                if (door.Door == CarDoors.Bonnet) continue;
                var card = parts.FirstOrDefault(r => r.name == "CabPanel" + door.name);
                Assert.IsTrue(card != null && card.transform.IsChildOf(door.transform), $"{door.name}: its card rides on it");
            }
            foreach (var (part, material, maps) in new[]
            {
                ("Body", "VanBody", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }), ("Trim", "VanTrim", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }),
                ("EyeHead", "VanLamp", new[] { "_BaseMap", "_EmissionMap" }), ("EyeTail", "VanTail", new[] { "_BaseMap", "_EmissionMap" }), ("Glass", "VanGlass", new[] { "_BaseMap" }),
                ("Seat", "VanCab", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }), ("CabDash", "VanCab", new[] { "_BaseMap" }), ("AccentSteering", "VanCab", new[] { "_BaseMap" }),
                ("CabCouch", "VanSaloon", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }), ("CabLuggage", "VanSaloon", new[] { "_BaseMap" }),
                ("Custom", "VanCustom", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" }),
            })
            {
                var m = parts.Single(r => r.name == part && r.GetComponent<MeshFilter>() != null).sharedMaterial;
                Assert.AreEqual(material, m.name, part);
                foreach (var map in maps) Assert.IsNotNull(m.GetTexture(map), $"{material}: {map}");
                if (maps.Contains("_EmissionMap")) Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), $"{material} is lit");
            }
            Assert.AreEqual(4, van.Wheels.Length);
            foreach (var wheel in van.Wheels)
            {
                var on = wheel.GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.Less(Mathf.Abs(on.center.y) + Mathf.Abs(on.center.z), 0.01f, $"{wheel.name}: its axle through its middle");
                float axle = van.transform.InverseTransformPoint(wheel.position).y;
                Assert.AreEqual(axle, on.extents.y, 0.01f, $"{wheel.name}: on the ground");
            }
        }

        /// <summary>How high the shut bonnet's underside (its frame with it) is over a point of the car (its own x and z); nothing over it — as high as one likes.</summary>
        static System.Func<float, float, float> LidOver(Car van)
        {
            var faces = new System.Collections.Generic.List<(Vector3 a, Vector3 b, Vector3 c)>();
            foreach (var m in van.GetComponentsInChildren<MeshFilter>().Where(m => m.name.EndsWith("DoorBonnet")))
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
            var teeth = van.GetComponent<CarUpgradeLook>().Teeth;
            Assert.AreEqual(2, teeth.Length, "the engine's last level caps the teeth of both drums");
            foreach (var drum in new[] { van.Grinder, van.Grinder2 })
            {
                Assert.AreEqual(1, teeth.Count(p => p != null && p.transform.IsChildOf(drum)), $"{drum.name}: its caps turn with it");
                Assert.AreEqual(4, drum.GetComponentsInChildren<MeshRenderer>(true).Length, $"{drum.name}: its cutters, their edges and caps turn with it");
                var on = drum.GetComponentsInChildren<MeshFilter>(true);
                Bounds Of(string part) { var b = new Bounds(); bool any = false; foreach (var p in InCar(van, on.First(m => m.name.StartsWith(part)))) { if (!any) b = new Bounds(p, Vector3.zero); any = true; b.Encapsulate(p); } return b; }
                Bounds caps = Of("CabGoldEngine3Teeth"), edges = Of("CabChromeBayEdges");
                Assert.Less(Vector3.Distance(caps.center, edges.center) + Vector3.Distance(caps.size, edges.size), 0.01f, $"{drum.name}: its own caps, on its own teeth");
            }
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
        /// What stands in it: along the door side's wall, from the front — the terminal, the workbench, the rack with the crates and
        /// Linus's bed under them; behind the couch the places things lie on loose, every spot of them over their board and
        /// clear of what stands there.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void EverythingStandsAlongTheWallsAndTheLootBehindTheCouch(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                float driver = Mathf.Sign(van.Seats[0].localPosition.x);
                var terminal = t.InverseTransformPoint(van.Terminal.Point);
                var bench = t.InverseTransformPoint(van.Bench.Point);
                var lamp = t.InverseTransformPoint(van.GetComponentsInChildren<Light>(true).First(l => l.name == "BenchLight").transform.position);
                Assert.IsTrue(lamp.y > bench.y + 0.4f && Mathf.Abs(lamp.x - bench.x) < 0.3f, $"its lamp over it, on whichever wall it stands ({lamp}, the bench {bench})");
                var crates = t.InverseTransformPoint(van.Crates.Point);
                foreach (var (what, at) in new[] { ("the terminal", terminal), ("the workbench", bench), ("the crates", crates) })
                    Assert.IsTrue(at.x * -driver > 0.6f && at.y > 1.4f && at.y < 1.75f, $"{what} along the door side's wall, at one's chest ({at})");
                Assert.IsTrue(terminal.z > bench.z + 0.8f && bench.z > crates.z + 0.8f, "one behind the other");

                // every spot things may lie on: over the floor, behind the couch, out of the way through
                var shell = van.Shell;
                var solid = shell.Boxes.Where(b => !b.name.StartsWith("Floor") && b.name != "LootShelves" && b != shell.SlideRamp && b != shell.RearRamp).ToArray();
                Assert.IsTrue(van.Floor.Any(a => a.Up == 0) && van.Floor.Count(a => a.Up > 50) >= 2, "a floor and two shelves over it");
                float couchEnd = van.Seats.Skip(2).Min(s => t.InverseTransformPoint(s.position).z);
                float area = 0f;
                foreach (var a in van.Floor)
                {
                    var r = a.Spot;
                    area += r.width * r.height;
                    for (float x = r.xMin + 1f; x <= r.xMax - 1f + 0.01f; x += Mathf.Max(1f, (r.width - 2f) / 6f))
                        for (float z = r.yMin + 1f; z <= r.yMax - 1f + 0.01f; z += Mathf.Max(1f, (r.height - 2f) / 6f))
                        {
                            var at = van.Bed.TransformPoint(new Vector3(x, a.Up, z) / 100f);
                            var local = t.InverseTransformPoint(at);
                            Assert.AreEqual(0.55f + a.Up / 100f, local.y, 0.02f, $"spot {x},{z} at its height");
                            Assert.IsTrue(shell.Holds(local + Vector3.up * 0.05f), $"spot {x},{z} in the car ({local})");
                            Assert.IsTrue(local.x * driver > 0.4f && local.z < couchEnd - 0.4f, $"spot {x},{z} behind the couch, off the walkway ({local})");
                            foreach (var b in solid)
                            {
                                var inBox = b.transform.InverseTransformPoint(at + t.up * 0.05f) - b.center;
                                bool inside = Mathf.Abs(inBox.x) < b.size.x / 2f && Mathf.Abs(inBox.y) < b.size.y / 2f && Mathf.Abs(inBox.z) < b.size.z / 2f;
                                Assert.IsFalse(inside, $"spot {x},{z} ({local}) clear of {b.name}");
                            }
                        }
                }
                Assert.Greater(area, 18000f, "nearly two square metres in all");
                // the boards of the shelves are where the model has them: what lies there stands on ply, not in the air
                var ply = van.GetComponentsInChildren<MeshFilter>().Where(m => m.name is "CabPly" or "CabChequer").SelectMany(m => InCar(van, m)).ToArray();
                foreach (var a in van.Floor.Where(a => a.Up > 0))
                    Assert.IsTrue(ply.Any(v => Mathf.Abs(v.y - 0.55f - a.Up / 100f) < 0.015f && v.x * driver > 0.6f), $"a board at {a.Up} cm");
                // a thing dropped anywhere in the car lands there; outside the walls, behind the rear doors, on the ground, over the bonnet — not
                foreach (var inside in new[] { new Vector3(-0.2f * driver, 1.0f, 0.3f), new Vector3(-0.4f * driver, 0.7f, -1.6f), new Vector3(0f, 0.7f, -3.3f), new Vector3(0.2f, 0.7f, 1.5f) })
                    Assert.IsTrue(van.OverBed(t.TransformPoint(inside), out _), $"dropped in the car at {inside}");
                foreach (var outside in new[] { new Vector3(1.4f, 1.0f, 0.3f), new Vector3(-1.4f, 1.0f, 0.3f), new Vector3(0f, 1.0f, -4.0f), new Vector3(0.3f, 0.05f, 0.3f), new Vector3(0f, 1.1f, 2.4f) })
                    Assert.IsFalse(van.OverBed(t.TransformPoint(outside), out _), $"dropped at {outside}: not through the body");

                // Linus sleeps on his bed under the crates, his nose to the walkway
                var den = t.InverseTransformPoint(van.Den.position);
                Assert.Less(Mathf.Abs(den.z - crates.z), 0.3f, "under the crates");
                Assert.AreEqual(-driver, Mathf.Sign(den.x), "at the door side's wall");
                Assert.AreEqual(0.665f, den.y, 0.03f, "pressed into his bed");
                // (curled up his head lies back along his side: his nose tells where he looks, not the way his body lies)
                var fur = van.GetComponentInChildren<CarUpgradeLook>(true).KennelMule.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Body");
                int skull = System.Array.FindIndex(fur.bones, b => b.name == "head");
                var rest = fur.sharedMesh.bindposes[skull];
                var weights = fur.sharedMesh.boneWeights;
                var tip = fur.sharedMesh.vertices.Where((_, i) => weights[i].boneIndex0 == skull).Select(v => rest.MultiplyPoint3x4(v)).OrderByDescending(v => v.sqrMagnitude).First(); // (the farthest of his head from its joint)
                var nose = t.InverseTransformPoint(fur.bones[skull].TransformPoint(tip));
                Assert.Greater((nose.x - t.InverseTransformPoint(fur.bones[skull].position).x) * driver, 0.1f, $"his nose to the walkway ({nose})");
                Assert.IsTrue(van.Seats.All(s => Vector3.Distance(s.position, van.Den.position) > 1.5f), "no seat near the den");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>
        /// The results where everyone sees them: the wide screen's middle before the eyes of all four on the couch, within a turn of
        /// the head, nothing of the car between; the dash's before the front two. Each picture stands just off its glass and reads the
        /// right way round, whichever side the wheel is on.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void EverySeatSeesAScreen(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                foreach (var c in van.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var f in van.Model.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null)) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
                Physics.SyncTransforms();
                Assert.AreEqual(2, van.OwnScreens.Count, "the wide one and the dash's");
                for (int seat = 0; seat < van.SeatCount; seat++)
                {
                    var screen = van.OwnScreens[seat < 2 ? 1 : 0].transform;
                    var eyes = van.Seats[seat].position + Vector3.up * 0.75f;
                    var to = screen.position - eyes;
                    Assert.Less(Vector3.Angle(screen.forward, to), 48f, $"seat {seat}: not from the side or the back"); // (the front two share the one between them)
                    Assert.Less(Vector3.Angle(van.SeatRotation(seat) * Vector3.forward, to), 50f, $"seat {seat}: within a turn of the head");
                    Assert.IsFalse(Physics.Raycast(eyes, to.normalized, out var hit, to.magnitude - 0.02f), $"seat {seat}: {(hit.collider != null ? $"{hit.collider.name} at {van.transform.InverseTransformPoint(hit.point):0.000}" : "")} before the screen, eyes {van.transform.InverseTransformPoint(eyes):0.000}, screen {van.transform.InverseTransformPoint(screen.position):0.000}");
                }
                foreach (var screen in van.OwnScreens)
                {
                    var s = screen.transform;
                    Assert.IsTrue(s.lossyScale.x > 0f && s.lossyScale.y > 0f, "the words not mirrored");
                    for (int x = -1; x <= 1; x++)
                        for (int y = -1; y <= 1; y++)
                        {
                            var at = s.TransformPoint(new Vector3(x * screen.Picture.x * 0.48f, y * screen.Picture.y * 0.48f, 0f));
                            Assert.IsTrue(Physics.Raycast(at - s.forward * 0.1f, s.forward, out var glass, 0.13f), $"{screen.name} ({x},{y}): glass behind it");
                            StringAssert.Contains("Screen", glass.collider.name, $"{screen.name} ({x},{y})");
                            Assert.Greater(glass.distance, 0.1f, $"{screen.name} ({x},{y}): the picture before the glass, not in it");
                        }
                }
                var tube = van.Terminal.transform;
                Assert.IsTrue(Physics.Raycast(tube.position - tube.forward * 0.1f, tube.forward, out var behind, 0.13f) && behind.distance > 0.1f, "the terminal's letters on its tube");
                Assert.Greater(tube.lossyScale.x, 0f);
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
                foreach (var part in van.Seats.Concat(new[] { van.Bed, van.CargoRoot, van.Den, van.Shell.transform, van.Crates.transform, van.Bench.transform, van.Terminal.transform }.Concat(van.OwnScreens.Select(s => s.transform))))
                    Assert.IsTrue(part.IsChildOf(body), $"{part.name} under the body");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>Nothing the engine's levels add stands in the room over the hopper's rim where the loot heaps up (<see cref="Shredder.InTheMouth"/>).</summary>
        static void AssertTheHeapHasItsRoom(Car van, System.Collections.Generic.IEnumerable<MeshFilter> parts)
        {
            var mouth = van.transform.InverseTransformPoint(van.GetComponentInChildren<CarHopper>().transform.position);
            Vector3 lo = mouth + new Vector3(-Shredder.RoomSide, 0.012f, -Shredder.RoomBack), hi = mouth + new Vector3(Shredder.RoomSide, 0.5f, 0.5f);
            foreach (var m in parts)
            {
                var v = InCar(van, m);
                var tris = m.sharedMesh.triangles;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]], min = Vector3.Min(a, Vector3.Min(b, c)), max = Vector3.Max(a, Vector3.Max(b, c));
                    Assert.IsFalse(min.x < hi.x && max.x > lo.x && min.y < hi.y && max.y > lo.y && min.z < hi.z && max.z > lo.z, $"{m.name} in the heap's room at {a - mouth}");
                }
            }
        }

        /// <summary>
        /// The upgrades as the van wears them: the engine's three levels on the shredder, all under the shut bonnet; the
        /// trunk's crates in the rack's bays, a net over each bay without one; the radio with its loudspeakers, the
        /// teleport's two buttons; Linus asleep on his bed.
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
                AssertTheHeapHasItsRoom(van, look.Shredder.SelectMany(l => l.GetComponentsInChildren<MeshFilter>(true)));
                for (int level = 0; level <= CarUpgrades.MaxLevel(CarUpgrade.Engine); level++)
                {
                    var fitted = new CarUpgrades();
                    fitted.Set(CarUpgrade.Engine, level);
                    look.Show(fitted, true);
                    for (int k = 0; k < look.Shredder.Length; k++) Assert.AreEqual(k < level, look.Shredder[k].activeSelf, $"engine {level}: what level {k + 1} adds");
                    Assert.IsTrue(look.Teeth.All(p => p.activeSelf == (level == look.Shredder.Length)), $"engine {level}: gold teeth with the last level only");
                }
                Assert.AreEqual(CarCrates.Count, look.Crates.Length);
                Assert.AreEqual(CarCrates.Count - 1, look.Nets.Length);
                for (int k = 0; k < CarCrates.Count; k++)
                {
                    var parts = look.Crates[k].GetComponentsInChildren<MeshRenderer>(true);
                    Assert.Greater(parts.Length, 0, $"crate {k + 1} has its parts");
                    var rack = van.Shell.Boxes.First(b => b.name == "RackCrates");
                    foreach (var mesh in look.Crates[k].GetComponentsInChildren<MeshFilter>(true))
                        foreach (var v in mesh.sharedMesh.vertices)
                        {
                            var inBox = rack.transform.InverseTransformPoint(mesh.transform.TransformPoint(v)) - rack.center;
                            Assert.IsTrue(Mathf.Abs(inBox.x) < rack.size.x / 2f + 0.05f && Mathf.Abs(inBox.y) < rack.size.y / 2f + 0.05f && Mathf.Abs(inBox.z) < rack.size.z / 2f + 0.05f,
                                $"crate {k + 1}'s {mesh.name} in the rack ({inBox})");
                        }
                    if (k > 0) Assert.Greater(look.Nets[k - 1].GetComponentsInChildren<MeshRenderer>(true).Length, 0, $"a net over bay {k + 1} (the first is never empty)");
                }
                Assert.IsNotNull(look.Radio, "the radio");
                Assert.IsNotNull(look.PanicButton, "the panic button");
                float driver = Mathf.Sign(van.Seats[0].localPosition.x);
                var buttons = look.PanicButton.GetComponentsInChildren<CarPanicButton>(true).OrderBy(b => b.Number).ToArray();
                CollectionAssert.AreEqual(new[] { 0, 1 }, buttons.Select(b => b.Number), "the glovebox's and the one over the windscreen");
                Assert.AreEqual(-driver, Mathf.Sign(t.InverseTransformPoint(buttons[0].Point).x), "over the glovebox");
                Assert.IsTrue(t.InverseTransformPoint(buttons[1].Point).y is > 1.9f and < 2.35f && buttons[1].Charge.Length >= 5, "over the windscreen, in reach of one standing, with its lamps");
                look.PanicButton.SetActive(true);
                Assert.IsTrue(buttons.All(b => b.isActiveAndEnabled), "both come with the upgrade");
                Assert.IsTrue(look.Radio.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name.EndsWith("_Speakers")), "the loudspeakers come with the radio");
                Assert.IsNotNull(look.KennelMule, "Linus asleep");
                var lies = van.Den.TransformPoint(Vector3.Scale(StorageBotDen, new Vector3(-driver, 1f, 1f))); // (the model's mirror reflects him; the real one lies unmirrored)
                Assert.Less(Vector3.Distance(look.KennelMule.transform.position, lies), 0.02f, "curled on his bed");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        static Vector3 StorageBotDen => Stealth.Game.StorageBot.InDen;

        /// <summary>
        /// E at either rear leaf opens and shuts both (one door); a seat is taken through its open door, the cab door shuts
        /// behind; out of the car the couch leads on the sliding door's side, the front seats each on its own.
        /// </summary>
        [Test]
        public void EitherRearLeafWorksTheRearDoorsAndTheCouchGetsOutAtTheSlidingDoor()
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
                Assert.IsTrue(van.CanSit(0) && !van.CanSit(1) && !van.CanSit(2), "each front door its own seat");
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
        /// Upright, one walks in through the open sliding door, forward to between the front seats, back down the walkway past the couch, the
        /// terminal, the workbench and the rack, and out at the rear doors, and the same way crouched; a shut door is a wall. On either side of the road.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void OneWalksThroughTheCarUpright(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath), new Vector3(0f, 500f, 0f), Quaternion.Euler(0f, 30f, 0f));
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();
            try
            {
                ground.size = new Vector3(24f, 1f, 24f);
                ground.transform.position = new Vector3(0f, 499.5f, 0f);
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                float side = Mathf.Sign(van.transform.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).ShutPosition).x);
                Vector2 At(float x, float z) => new(x * side, z);
                const float Outside = 2.0f, Mid = 0.05f;
                float door = van.transform.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).ShutPosition).z;
                var inside = new[] { At(Outside, door), At(Mid, door), At(Mid, 0.55f), At(Mid, -0.8f), At(Mid, -1.9f), At(Mid, -3.2f) };
                var through = inside.Append(At(Mid, -4.8f)).ToArray();
                float crouched = PlayerController.CrouchHeight, standing = PlayerController.StandHeight;
                Assert.Greater(Walk(van, standing, 0.03f, inside).x * side, 1.35f, "the sliding door shut: outside");
                van.SetDoorServer(CarDoors.Slide, true);
                foreach (float height in new[] { standing, crouched })
                {
                    foreach (float stride in new[] { 0.01f, 0.03f, 0.06f, 0.1f }) // (a frame's step at a high and a low frame rate)
                        foreach (float z in new[] { -0.25f, 0f, 0.25f })         // (the length of the doorway, brushing the terminal and the front seat's back)
                        {
                            var first = Walk(van, height, stride, At(Outside, door + z), At(Mid, door + z));
                            Assert.IsTrue(van.Shell.Holds(first) && Mathf.Abs(first.x * side - Mid) < 0.1f && Mathf.Abs(first.y - 0.55f) < 0.06f,
                                $"{height} m high: on the floor inside the sliding door (from {z}, a step of {stride}: {first})");
                            var left = Walk(van, height, stride, At(Outside, door + z), At(Mid, door + z), At(Outside, door + z));
                            Assert.IsTrue(left.x * side > Outside - 0.1f && left.y < 0.1f, $"{height} m high: and out again ({left})");
                        }
                    var back = Walk(van, height, 0.03f, inside);
                    Assert.Less(Vector2.Distance(new Vector2(back.x, back.z), inside[^1]), 0.1f, $"{height} m high: to the front seats and down the walkway to the back ({back})");
                    Assert.IsTrue(van.Shell.Holds(back));
                    van.SetDoorServer(CarDoors.Rear, false);
                    Assert.Greater(Walk(van, height, 0.03f, through).z, -3.65f, "the rear doors shut: a wall");
                    van.SetDoorServer(CarDoors.Rear, true);
                    var outside = Walk(van, height, 0.03f, through);
                    Assert.IsTrue(outside.z < -4.7f && outside.y < 0.1f, $"{height} m high: out at the rear doors, on the ground ({outside})");
                    Assert.Less(Vector2.Distance(new Vector2(Walk(van, height, 0.03f, through.Reverse().ToArray()).x, 0f), new Vector2(Outside * side, 0f)), 0.1f, $"{height} m high: and back in there, out at the side");
                }
                // the walkway's width: a body walks it off its middle line too, past anyone standing there
                foreach (float aside in new[] { -0.13f, 0.13f })
                {
                    var end = Walk(van, standing, 0.03f, At(Outside, door), At(Mid + aside, door), At(Mid + aside, -3.2f));
                    Assert.Less(Vector2.Distance(new Vector2(end.x, end.z), At(Mid + aside, -3.2f)), 0.1f, $"{aside} off the middle ({end})");
                }
            }
            finally
            {
                Object.DestroyImmediate(van.gameObject);
                Object.DestroyImmediate(ground.gameObject);
            }
        }

        /// <summary>Whoever crouched inside, or jumped under the roof, stands up again, all along the walkway.</summary>
        [Test]
        public void OneStandsUpInsideAfterACrouchOrAJump()
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath), new Vector3(0f, 500f, 0f), Quaternion.identity);
            try
            {
                van.ApplySides(new CarSettings());
                foreach (float z in new[] { 0.55f, 0f, -0.8f, -1.9f, -3.2f })
                    foreach (float x in new[] { -0.08f, 0.05f, 0.18f })
                        foreach (var down in new[] { new PlayerInputState { CrouchHeld = true }, new PlayerInputState { Jump = true } })
                        {
                            var motor = CrawlTests.Body(van.transform.TransformPoint(new Vector3(x, 0.58f, z)));
                            try
                            {
                                CrawlTests.Tick(motor, default, 5);
                                CrawlTests.Tick(motor, down, down.Jump ? 1 : 20);
                                if (down.CrouchHeld) Assert.IsTrue(motor.IsCrouching);
                                CrawlTests.Tick(motor, default, 90);
                                string where = $"{(down.Jump ? "a jump" : "a crouch")} at ({x}, {z})";
                                Assert.IsFalse(motor.IsCrouching, $"{where}: still down");
                                Assert.AreEqual(PlayerController.StandHeight, motor.GetComponent<CharacterController>().height, 0.01f, where);
                                Assert.IsTrue(van.Shell.Holds(van.transform.InverseTransformPoint(motor.transform.position)), $"{where}: on the floor inside");
                            }
                            finally { Object.DestroyImmediate(motor.gameObject); }
                        }
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>Getting up from any seat one stands upright inside, on the walkway, clear of everything.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void GettingUpOneStandsInTheWalkway(bool leftHand)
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
                    Assert.IsNotNull(stand, $"seat {seat}");
                    Assert.IsTrue(van.Inside(stand.Value), $"seat {seat}: inside the car");
                    Assert.IsTrue(van.GotUpInside(seat), $"seat {seat}: its door shut, one stands inside");
                    foreach (var box in van.Shell.Boxes.Where(b => b.enabled && b.name != "Floor"))
                        for (float h = r + 0.01f; h <= PlayerController.StandHeight - r; h += 0.1f)
                        {
                            var p = stand.Value + t.up * h;
                            Assert.Greater(Vector3.Distance(box.ClosestPoint(p), p), r - 0.005f, $"seat {seat}: getting up clear of {box.name}");
                        }
                }
                van.SetDoorServer(CarDoors.Driver, true);
                Assert.IsFalse(van.GotUpInside(0), "the driver's door open behind the driver: got out through it");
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
                Assert.IsTrue(dash.Tank != null && dash.Need != null, "the big fuel dial over the windscreen");
                foreach (var needle in new[] { dash.Fuel, dash.Revs, dash.Speed, dash.Heat, dash.Tank, dash.Need })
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

        /// <summary>From the sliding door's opening every place on the couch can be looked at and is the one offered; not through the other wall.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void EveryPlaceOnTheCouchIsTakenFromTheSlidingDoorsOpening(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                var opening = t.InverseTransformPoint(van.Doors.First(d => d.Door == CarDoors.Slide).ShutPosition);
                float side = Mathf.Sign(opening.x);
                for (int seat = 2; seat < van.SeatCount; seat++)
                {
                    var point = van.Seats[seat].GetComponent<CarSeat>().Point;
                    var offered = new[] { -0.45f, -0.2f, 0f, 0.3f }.Select(dz =>
                    {
                        var feet = t.TransformPoint(new Vector3(side * 1.5f, 0f, opening.z + dz));
                        var eye = feet + Vector3.up * 1.62f;
                        return van.SeatLookedAt(CarDoors.Slide, feet, new Stealth.Player.Aim(eye, point - eye));
                    }).ToArray();
                    CollectionAssert.Contains(offered, seat, $"seat {seat} looked at from the opening");
                }
                var behind = t.TransformPoint(new Vector3(-side * 1.5f, 0f, -0.8f));
                var seen = van.Seats[2].GetComponent<CarSeat>().Point;
                Assert.AreEqual(-1, van.SeatLookedAt(CarDoors.Slide, behind, new Stealth.Player.Aim(behind + Vector3.up * 1.62f, seen - behind - Vector3.up * 1.62f)), "not through the wall of the other side");
            }
            finally { Object.DestroyImmediate(van.gameObject); }
        }

        /// <summary>
        /// Sitting, one looks at a free seat and it is the one offered — in the van any of them, its middle is one walkway; in the
        /// pickup not from the cab into the bed; eyes ahead (the road, the couch — its screen) — none (E gets up); a taken one — none.
        /// The wheel on either side.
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
                        var facing = car.SeatRotation(from);
                        var eye = car.Seats[from].position + t.up * up + facing * Vector3.forward * 0.1f;
                        foreach (float pitch in from < 2 || !car.HasDoors ? new[] { 0f, 6f, 15f } : new[] { -15f, -5f, 5f })
                            foreach (float yaw in new[] { -20f, 0f, 20f })
                                Assert.AreEqual(-1, car.SeatBeside(from, new Stealth.Player.Aim(eye, facing * Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward)), $"from {from}, eyes {up} up, looking ahead {pitch}° down, {yaw}° aside");
                        for (int to = 0; to < car.SeatCount; to++)
                        {
                            var aim = new Stealth.Player.Aim(eye, car.Seats[to].position + t.up * 0.2f - eye);
                            if (to == from) continue;
                            if (!car.HasDoors && from < 2 != to < 2) { Assert.AreNotEqual(to, car.SeatBeside(from, aim), $"{from} → {to}: through the wall"); continue; }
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

        /// <summary>The server moves one over at once, anywhere in the car, touching no door; one's own seat gets one up inside; a front seat's own door lets one out.</summary>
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
                van.SitServer(who, 4);
                Assert.AreEqual(4, van.SeatOf(id), "moved over to the couch");
                Assert.AreEqual(1, van.Occupants.Count(o => o == id), "…off the first seat");
                Assert.AreEqual(0, van.DoorsOpen, "…no door touched");
                van.SitServer(who, 1);
                Assert.AreEqual(1, van.SeatOf(id), "and to the front again");
                van.SitServer(who, 1);
                Assert.AreEqual(-1, van.SeatOf(id), "one's own seat: up");
                Assert.AreEqual(0, van.DoorsOpen, "…inside, the doors as they were");
                van.SitServer(who, 1, anyDoor: true);
                van.LeaveByDoorServer(who, 0);
                Assert.AreEqual(1, van.SeatOf(id), "not through another's door");
                van.LeaveByDoorServer(who, 1);
                Assert.IsTrue(van.SeatOf(id) < 0 && van.DoorOpen(CarDoors.Passenger), "out through one's own door, which stands open");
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
