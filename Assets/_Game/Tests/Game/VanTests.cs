using System.Linq;
using NUnit.Framework;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The minibus (Vehicles/Van, Tools/Blender/van.py, built left-hand drive): eight seats, doors that open outwards on
    /// either side of the road, the shredder under the bonnet, the shelf, the workbench and the bed on the cargo deck.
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
            for (int i = 0; i < seats.Length; i++)
            {
                Assert.AreEqual(i, van.Seats[i].GetComponent<CarSeat>().Seat);
                for (int j = i + 1; j < seats.Length; j++)
                    Assert.Greater(Vector3.Distance(seats[i], seats[j]), 0.38f, $"seats {i} and {j} apart");
            }
            CollectionAssert.AreEqual(new[] { CarDoors.Driver, CarDoors.Passenger, CarDoors.Passenger }.Concat(Enumerable.Repeat(CarDoors.Slide, 5)),
                Enumerable.Range(0, van.SeatCount).Select(van.DoorOf), "the cab's seats through their doors, the saloon through the sliding door");
            // each seat point on a cushion's top: the seats' mesh has its top face there
            var mesh = van.GetComponentsInChildren<MeshFilter>().First(m => m.name == "Seat");
            var tops = mesh.sharedMesh.vertices.Select(v => van.transform.InverseTransformPoint(mesh.transform.TransformPoint(v))).ToArray();
            foreach (var p in seats)
                Assert.IsTrue(tops.Any(v => Mathf.Abs(v.y - p.y) < 0.02f && new Vector2(v.x - p.x, v.z - p.z).magnitude < 0.32f), $"a seat point at {p} on a cushion");
            Assert.IsNotNull(van.Bed, "the bed on the cargo deck");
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

        /// <summary>The shredder sits under the bonnet, nothing of it through the lid; its mouth (the hopper) over the drum.</summary>
        [Test]
        public void TheShredderSitsUnderTheShutBonnet()
        {
            var van = AssetDatabase.LoadAssetAtPath<Car>(VanPath);
            var hopper = van.GetComponentInChildren<CarHopper>();
            Assert.IsNotNull(hopper, "the shredder's mouth");
            Assert.IsNotNull(van.Grinder, "the drum");
            Assert.IsNotNull(van.GetComponent<CarShredder>(), "the heap it chews");
            var shredder = PartBounds(van, "AccentHopper", "AccentHopperGrinder");
            var lid = PartBounds(van, "DoorBonnet");
            Assert.Less(shredder.max.y, lid.min.y, "the shredder under the bonnet's lowest point");
            Assert.IsTrue(lid.min.x < shredder.min.x && lid.max.x > shredder.max.x && lid.min.z < shredder.min.z && lid.max.z > shredder.max.z,
                "…and under the lid all round");
            var mouth = van.transform.InverseTransformPoint(hopper.Point);
            Assert.IsTrue(shredder.Contains(mouth) || Mathf.Abs(mouth.y - shredder.max.y) < 0.03f, "the mouth at the hopper's rim");
            Assert.Less(mouth.y, lid.min.y, "the mouth under the lid");
        }

        /// <summary>
        /// The cargo deck: the bed's cells on it clear of the workbench along the door side's wall, Linus's den on his
        /// cushion in the back corner by the driver's wall (the bed's own corner for him), the shelf behind the cab always there.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheDeckHoldsTheBedTheBenchAndLinusCushion(bool leftHand)
        {
            var van = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>(VanPath));
            try
            {
                van.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var t = van.transform;
                float driver = Mathf.Sign(van.Seats[0].localPosition.x);
                Assert.IsNotNull(van.Bench, "the workbench");
                var bench = van.Bench.transform.parent.GetComponentsInChildren<MeshRenderer>()
                    .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Assert.AreEqual(-driver, Mathf.Sign(t.InverseTransformPoint(bench.center).x), "the bench along the door side's wall");
                for (int x = 0; x < Cargo.Columns; x++)
                    for (int y = 0; y < Cargo.Rows; y++)
                    {
                        var cell = new Vector3((x + 0.5f) * Cargo.Cell - Cargo.Columns * Cargo.Cell / 2f, 0f, Cargo.TopEdge - (y + 0.5f) * Cargo.Cell) / 100f;
                        var at = van.Bed.TransformPoint(cell);
                        var local = t.InverseTransformPoint(at);
                        if (!Cargo.Open(x, y))
                        {
                            Assert.AreEqual(driver, Mathf.Sign(local.x), $"Linus's cell {x},{y} by the driver's wall");
                            Assert.Less(local.z, -1.9f, $"Linus's cell {x},{y} at the back");
                            continue;
                        }
                        Assert.Less(Mathf.Abs(local.x), 0.98f, $"cell {x},{y} inside the walls");
                        Assert.IsTrue(local.z < -1.0f && local.z > -2.7f, $"cell {x},{y} on the deck (z {local.z})");
                        Assert.IsFalse(bench.Contains(new Vector3(at.x, bench.center.y, at.z)), $"cell {x},{y} clear of the bench");
                        Assert.AreEqual(0.86f, local.y, 0.03f, $"cell {x},{y} on the deck's top");
                    }
                // a thing dropped over the deck goes into the bed; outside the walls, behind the rear doors, on the ground — not
                var over = t.TransformPoint(new Vector3(-0.4f * driver, 1.2f, -1.6f));
                Assert.IsTrue(van.OverBed(over, out _), "dropped over the deck");
                foreach (var outside in new[] { new Vector3(1.3f, 1.2f, -1.6f), new Vector3(-1.3f, 1.2f, -1.6f), new Vector3(0f, 1.2f, -3.0f), new Vector3(0.5f, 0.05f, -1.6f) })
                    Assert.IsFalse(van.OverBed(t.TransformPoint(outside), out _), $"dropped at {outside}: not through the body");
                var den = t.InverseTransformPoint(van.Den.position);
                var spot = t.InverseTransformPoint(van.Bed.TransformPoint(new Vector3(0.45f, 0f, 0.4f)));
                Assert.Less(new Vector2(den.x - spot.x, den.z - spot.z).magnitude, 0.05f, "the den on the bed's sleeping corner");
                Assert.Less(t.InverseTransformDirection(-van.Den.forward).z, -0.9f, "he hops out at the rear doors");
                Assert.IsTrue(van.Seats.All(s => Vector3.Distance(s.position, van.Den.position) > 1f), "no seat over the den");
                var shelf = van.Shelf(0);
                Assert.IsNotNull(shelf, "the shelf behind the cab");
                Assert.Greater(van.OwnShelves, 0, "…always fitted");
                var board = t.InverseTransformPoint(shelf.Board.position);
                Assert.IsTrue(board.z > van.Seats[3].localPosition.z && board.z < van.Seats[0].localPosition.z, "between the cab and the saloon");
                Assert.AreEqual(1.25f, board.y, 0.02f, "on the board's top");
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
