using System.Linq;
using NUnit.Framework;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The minibus (Vehicles/Van, Tools/Blender/van.py): a route taxi's 14 seats, doors that open outwards on either side of the road.</summary>
    public class VanTests
    {
        const string VanPath = "Assets/_Game/Prefabs/Vehicles/Van.prefab";

        [Test]
        public void TheVanHasItsDoorsAndSeatsTheDriverBehindTheWheel()
        {
            var van = AssetDatabase.LoadAssetAtPath<Car>(VanPath);
            Assert.IsNotNull(van, "the minibus prefab");
            Assert.IsTrue(van.HasDoors);
            CollectionAssert.AreEquivalent(new[] { CarDoors.Driver, CarDoors.Passenger, CarDoors.Slide, CarDoors.Rear, CarDoors.Rear },
                van.Doors.Select(d => d.Door), "two cab doors, the sliding door, two rear leaves");
            foreach (var door in van.Doors)
            {
                Assert.IsNotNull(door.GetComponent<Renderer>(), $"{door.name}: the door's own part");
                Assert.IsTrue(door.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("Glass")), $"{door.name}: its window rides on it");
            }
            float wheel = van.transform.InverseTransformPoint(van.Steering.position).x;
            Assert.AreEqual(CarLook.ModelIsLeftHand, wheel < 0f, "built as the pickup: CarLook.ModelIsLeftHand");
            Assert.AreEqual(wheel, van.Seats[0].localPosition.x, 0.05f, "the driver behind the wheel");
            Assert.AreEqual(14, van.SeatCount, "a GAZ-322132 route taxi: the driver and 13 passengers");
            var seats = van.Seats.Select(s => s.localPosition).ToArray();
            Assert.AreEqual(3, seats.Count(p => Mathf.Abs(p.z - seats[0].z) < 0.01f), "the driver and the cab's double seat");
            Assert.IsTrue(seats.Skip(3).All(p => p.z < seats[0].z - 0.8f), "the saloon behind the cab");
            for (int i = 0; i < seats.Length; i++)
            {
                Assert.AreEqual(i, van.Seats[i].GetComponent<CarSeat>().Seat);
                for (int j = i + 1; j < seats.Length; j++)
                    Assert.Greater(Vector3.Distance(seats[i], seats[j]), 0.38f, $"seats {i} and {j} apart");
            }
            CollectionAssert.AreEqual(new[] { CarDoors.Driver, CarDoors.Passenger, CarDoors.Passenger }.Concat(Enumerable.Repeat(CarDoors.Slide, 11)),
                Enumerable.Range(0, van.SeatCount).Select(van.DoorOf), "the cab's seats through their doors, the saloon through the sliding door");
            // each seat point on a cushion's top: the seats' mesh has its top face there
            var mesh = van.GetComponentsInChildren<MeshFilter>().First(m => m.name == "Seat");
            var tops = mesh.sharedMesh.vertices.Select(v => van.transform.InverseTransformPoint(mesh.transform.TransformPoint(v))).ToArray();
            foreach (var p in seats)
                Assert.IsTrue(tops.Any(v => Mathf.Abs(v.y - p.y) < 0.02f && new Vector2(v.x - p.x, v.z - p.z).magnitude < 0.32f), $"a seat point at {p} on a cushion");
            Assert.IsNotNull(van.Bed, "the bed's floor at the rear doors");
            Assert.IsNull(van.GetComponentInChildren<CarHopper>(), "no shredder yet");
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
                // Linus's den: on the floor by the sliding door, out through it, clear of the seats
                Assert.IsNotNull(van.Den);
                var den = van.transform.InverseTransformPoint(van.Den.position);
                Assert.AreEqual(slide, Mathf.Sign(den.x), "the den by the sliding door");
                Assert.AreEqual(slide, Mathf.Sign(van.transform.InverseTransformDirection(-van.Den.forward).x), "he hops out through it");
                Assert.IsTrue(van.Seats.All(s => Vector3.Distance(s.position, van.Den.position) > 0.6f), "no seat over the den");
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
