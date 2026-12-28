using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// What is used with one press besides the doors (<see cref="HandWorkPrefabTests"/>): the hand goes onto the thing itself —
    /// a lever's grip, a lid's bar, a car door's handle, a wheel's ball, a keyhole, a drawer's front —, not into the air beside it.
    /// </summary>
    public class HandThingPrefabTests
    {
        static GameObject Make(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab");
            Assert.IsNotNull(prefab, path);
            return Object.Instantiate(prefab);
        }

        /// <summary>The fist's bar runs through a piece of the thing: its middle line is a bar's half thickness from the surface.</summary>
        static void Held(Transform thing, in HandPlace on, string what, float within = 0.008f)
        {
            Assert.AreEqual(HandJob.Lever, on.Job, what);
            Assert.That(on.Radius, Is.InRange(0.004f, 0.06f), what);
            Assert.AreEqual(1f, on.Normal.magnitude, 1e-3f, what);
            Assert.AreEqual(0f, Vector3.Dot(on.Along, on.Normal), 0.05f, $"{what}: the bar lies along the face");
            Assert.That(HandWorkPrefabTests.ToMesh(thing.GetComponentsInChildren<MeshFilter>(), on.Point), Is.EqualTo(on.Radius).Within(within), $"{what}: the fist on its bar");
            Assert.That(HandWorkPrefabTests.Under(thing, on), Is.EqualTo(on.Radius).Within(within + 0.004f), $"{what}: in its bar, not beside it ({HandWorkPrefabTests.Nearest(thing, on)} before it)");
        }

        [Test]
        public void TheGatesLeverIsHeldByItsGrip()
        {
            var go = Make("Level/Sewer/Gate");
            try
            {
                var lever = go.GetComponentInChildren<GateLever>(true);
                Assert.IsNotNull(lever.Gate);
                Assert.AreEqual(HandJob.Lever, lever.HandFor(lever.transform.position + lever.transform.forward, false, out int side));
                var on = lever.HandOn(HandJob.Lever, side);
                Held(lever.Gate.Handle, on, "the gate's lever");
                lever.Gate.Handle.localRotation *= Quaternion.Euler(70f, 0f, 0f);
                var pulled = lever.HandOn(HandJob.Lever, side).Point;
                Assert.Less(pulled.y, on.Point.y - 0.1f, "pulled down");
                Assert.Greater(Vector3.Dot(pulled - on.Point, lever.transform.forward), 0.1f, "and out, to the person");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AHatchsLidIsLiftedByItsBarAndPushedOverFromBehind([Values("ShaftHatch", "Hatch", "SealedHatch")] string name)
        {
            var go = Make("Level/" + name);
            try
            {
                var hatch = go.GetComponentInChildren<ShaftHatch>(true);
                float half = Basement.ShaftHalf;
                foreach (float z in new[] { 1.1f, -1.1f })
                {
                    var from = hatch.transform.TransformPoint(new Vector3(0f, 0f, z));
                    Assert.AreEqual(HandJob.Lever, hatch.HandFor(from, false, out int side));
                    var on = hatch.HandOn(HandJob.Lever, side);
                    Held(hatch.Lid, on, $"the shut lid, from z {z}");
                    Assert.Greater(Vector3.Dot(from - on.Point, on.Normal), 0f, "towards the person");
                }
                Assert.AreEqual(HandJob.None, hatch.HandFor(hatch.transform.position + Vector3.down * 1.5f, false, out _), "on the ladder both hands are on it");

                // the step up: to its rim, never onto it
                for (float a = 0f; a < 360f; a += 15f)
                {
                    var from = hatch.transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 1.9f;
                    var at = hatch.transform.InverseTransformPoint(from + hatch.StepClear(from, hatch.transform.position - from));
                    Assert.Greater(Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.z)), half + 0.2f, $"from {a}°");
                }

                hatch.Lid.localRotation = Quaternion.Euler(ShaftHatch.OpenAngle, 0f, 0f);
                var under = hatch.HandOn(HandJob.Lever, 3);
                Held(hatch.Lid, under, "the standing lid, from the hole's side");
                Assert.Greater(hatch.transform.InverseTransformDirection(under.Normal).z, 0.5f, "the bar under the lid faces over the hole");
                var top = hatch.HandOn(HandJob.Shove, 2);
                Assert.Less(HandWorkPrefabTests.ToFace(hatch.Lid.GetComponentsInChildren<MeshFilter>(), top.Point), 0.04f, "the palm on the lid's top");
                Assert.Less(hatch.transform.InverseTransformDirection(top.Normal).z, -0.5f, "from behind it");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ACeilingGratesLidIsTakenByThePalm()
        {
            var go = Make("Level/VentGrate");
            try
            {
                var grate = go.GetComponent<VentGrate>();
                foreach (var (y, side, way) in new[] { (-2.8f, 0, Vector3.down), (0.1f, 1, Vector3.up) })
                {
                    Assert.AreEqual(HandJob.Shove, grate.HandFor(Vector3.up * y, false, out int s));
                    Assert.AreEqual(side, s);
                    var on = grate.HandOn(HandJob.Shove, s);
                    Assert.Greater(Vector3.Dot(on.Normal, way), 0.99f, "its face towards the person");
                    Assert.Less(HandWorkPrefabTests.ToFace(grate.Lid.GetComponentsInChildren<MeshFilter>(), on.Point), 0.03f, "on the lid");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EveryDoorOfTheVanHasItsHandles([Values(false, true)] bool mirrored)
        {
            var go = Make("Vehicles/Van");
            try
            {
                var van = go.GetComponent<Car>();
                if (mirrored) CarLook.Mirror(van.Model);
                foreach (var door in van.Doors)
                {
                    string what = $"{door.name}{(mirrored ? ", mirrored" : "")}";
                    Assert.IsNotEmpty(door.Bars, what);
                    bool lifts = door.Moves == CarOpening.Motion.Lift;
                    for (int i = 0; i < door.Bars.Length; i++)
                    {
                        var bar = door.Bars[i];
                        if (bar.Radius <= 0f) continue;
                        Held(go.transform, bar.Held, $"{what}, bar {i}", lifts ? 0.03f : 0.008f);
                        // whoever stands on that side of it takes that one
                        var from = bar.On.position + bar.Face * 0.6f;
                        Assert.AreEqual(HandJob.Lever, door.HandFor(from, false, out int side), what);
                        Assert.Less((door.HandOn(HandJob.Lever, side).Point - bar.Held.Point).magnitude, 0.7f, what);
                    }
                    if (lifts) continue;
                    var middle = van.transform.position;
                    Assert.Less(Vector3.Dot(door.Bars[0].Face, Flat(middle - door.Bars[0].On.position)), 0f, $"{what}: the first is outside");
                    Assert.Greater(Vector3.Dot(door.Bars[CarOpening.Inside].Face, Flat(middle - door.Bars[CarOpening.Inside].On.position)), 0f, $"{what}: the second inside");
                    if (door.Moves != CarOpening.Motion.Hinge) continue;
                    door.Pose(1f);
                    var outside = door.Bars[0].On.position + door.Bars[0].Face * 0.6f;
                    Assert.AreEqual(HandJob.Shove, door.HandFor(outside, false, out int s), $"{what}: open, pushed shut from outside");
                    var palm = door.HandOn(HandJob.Shove, s);
                    Assert.That(door.GetComponentsInChildren<MeshFilter>().Min(m => HandWorkPrefabTests.Before(m, palm.Point, -palm.Normal)), Is.InRange(-0.04f, 0.04f), $"{what}: by the palm on its sheet");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NoHingedDoorOfTheVanComesThroughWhoeverPullsIt([Values(false, true)] bool mirrored)
        {
            var go = Make("Vehicles/Van");
            try
            {
                var van = go.GetComponent<Car>();
                if (mirrored) CarLook.Mirror(van.Model);
                foreach (var door in van.Doors.Where(d => d.Moves == CarOpening.Motion.Hinge))
                {
                    var from = door.Bars[0].On.position + door.Bars[0].Face * 0.7f;
                    from.y = go.transform.position.y;
                    var step = door.StepClear(from, door.Bars[0].Face * -0.3f);
                    Assert.Less(step.magnitude, 0.75f, $"{door.name}: no walk");
                    var body = from + step + Vector3.up;
                    for (float open = 0f; open <= 1f; open += 0.05f)
                    {
                        foreach (var d in van.Doors.Where(d => d.Door == door.Door)) d.Pose(open);
                        foreach (var d in van.Doors.Where(d => d.Door == door.Door))
                        {
                            var box = d.GetComponent<MeshFilter>().sharedMesh.bounds;
                            float off = (d.transform.TransformPoint(box.ClosestPoint(d.transform.InverseTransformPoint(body))) - body).magnitude;
                            Assert.Greater(off, 0.2f, $"{door.name}{(mirrored ? ", mirrored" : "")}: {d.name}, {open:0.00} open");
                        }
                    }
                    foreach (var d in van.Doors) d.Pose(0f);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        [Test]
        public void AFrontSeatsDoorIsOpenedByItsInsideHandle([Values(0, 1)] int seat)
        {
            var go = Make("Vehicles/Van");
            try
            {
                var van = go.GetComponent<Car>();
                var use = go.GetComponentsInChildren<CarDoor>(true).FirstOrDefault(d => d.Seat == seat);
                Assert.IsNotNull(use, "the way out of a front seat");
                var sits = van.Seats[seat].position;
                Assert.AreEqual(HandJob.Lever, use.HandFor(sits, false, out int side));
                var on = use.HandOn(HandJob.Lever, side);
                Assert.Greater(Vector3.Dot(sits - on.Point, on.Normal), 0f, "its face to the seat");
                Assert.Less((sits + Vector3.up * 0.6f - on.Point).magnitude, 1f, "within an arm's reach of who sits there");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheVaultsWheelIsHauledByTwoOfItsBalls()
        {
            var go = Make("Level/VaultDoor");
            try
            {
                var wheel = go.GetComponent<VaultHandle>();
                var from = go.transform.position - go.transform.forward * 1f;
                Assert.AreEqual(HandJob.Lever, wheel.HandFor(from, false, out int side));
                Assert.AreEqual(HandJob.None, wheel.HandFor(go.transform.position + go.transform.forward, false, out _), "no wheel inside");
                HandPlace right = wheel.HandOn(HandJob.Lever, side), left = wheel.Beside;
                var meshes = wheel.Door.Wheel;
                // (its spoke runs on into the ball: the ball's own face, from the wheel's rim and from the person)
                foreach (var (on, what) in new[] { (right, "the right ball"), (left, "the left ball") })
                    foreach (var way in new[] { -on.Along, -on.Normal, Vector3.Cross(on.Along, on.Normal) })
                        Assert.That(-meshes.GetComponentsInChildren<MeshFilter>().Min(m => HandWorkPrefabTests.Before(m, on.Point, way)), Is.EqualTo(on.Radius).Within(0.012f), $"{what}: the fist round it");
                var aside = Vector3.Cross(Vector3.up, go.transform.forward); // (to the right of who faces the door)
                Assert.Greater(Vector3.Dot(right.Point - left.Point, aside), 0.7f, "each hand its own side");
                // from anywhere it is used, one step up to it has a ball before each shoulder, an arm off
                foreach (float off in new[] { 0.7f, 1.1f, 1.6f, 2.2f })
                {
                    var body = go.transform.position - go.transform.forward * off + aside * 0.3f;
                    var step = HandThings.StepUp(wheel, HandJob.Lever, side, false, body, body + Vector3.up * 1.4f + aside * 0.18f, new HandWorkSettings());
                    foreach (var (on, hand) in new[] { (right, 1f), (left, -1f) })
                        Assert.Less((on.Point - (body + step + Vector3.up * 1.4f + aside * (0.18f * hand))).magnitude, 0.55f * HandWorkRules.DoorReach, $"{off} m off, the hand of {hand}");
                }
                wheel.Door.Wheel.localRotation = Quaternion.Euler(0f, 0f, -30f);
                Assert.Less(wheel.HandOn(HandJob.Lever, side).Point.y, right.Point.y - 0.1f, "the right one hauls down");
                Assert.Greater(wheel.Beside.Point.y, left.Point.y + 0.1f, "the left one up");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AKeyGoesIntoTheLockOnThePersonsSide([Values("WoodDoor", "AutoDoor", "FlatDoor")] string name)
        {
            var go = Make("Level/" + name);
            try
            {
                var keyLock = go.GetComponent<KeyLock>();
                Assert.IsNotNull(keyLock);
                foreach (var panel in keyLock.Panels.Where(p => p != null))
                {
                    var from = panel.transform.position + panel.transform.forward * 0.6f;
                    Assert.AreEqual(HandJob.Turn, keyLock.HandFor(from, false, out int side));
                    Assert.AreSame(panel, keyLock.Panels[side]);
                    var on = keyLock.HandOn(HandJob.Turn, side);
                    Assert.Greater(Vector3.Dot(on.Normal, panel.transform.forward), 0.99f);
                    var ring = panel.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name.Contains("EyeLock")).bounds.center; // (it glows round the keyhole)
                    Assert.Less((on.Point - ring).magnitude, 0.01f, "the keyhole");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        static IEnumerable<string> Furniture() => AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Props" }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).TryGetComponent<Storage>(out _)).Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(n => n);

        [Test]
        public void EveryDrawerAndDoorIsTakenAndPushedOnItself([ValueSource(nameof(Furniture))] string name)
        {
            var go = Make("Props/" + name);
            try
            {
                var storage = go.GetComponent<Storage>();
                storage.Configure(0);
                for (int i = 0; i < storage.PartCount; i++)
                {
                    storage.StandFlung(0f);
                    Physics.SyncTransforms();
                    var hand = storage.PartAt(i);
                    var on = storage.HandPlaceOf(i, HandJob.Lever);
                    string what = $"{name}, part {i} ({storage.MotionOf(i)})";
                    Assert.Less(ToPart(storage, i, on.Point), 0.03f, $"{what}: the fist on it");
                    var bars = storage.PartBody(i).GetComponentsInChildren<MeshFilter>().Where(m => PartHandle.Is(m.name)).ToArray();
                    if (bars.Length > 0) Assert.Less(HandWorkPrefabTests.ToFace(bars, on.Point), 0.025f, $"{what}: on its handle");
                    Assert.Greater(Vector3.Dot(on.Normal, storage.Front), 0.99f, $"{what}: from its front");
                    Assert.AreEqual(-1, Side(hand, on.Point - storage.Front * 1.5f), $"{what}: none from behind");
                    storage.StandFlung(10f);
                    var open = storage.HandPlaceOf(i, storage.MotionOf(i) == PartMotion.Sash ? HandJob.Lever : HandJob.Shove);
                    Assert.Less(ToPart(storage, i, open.Point), storage.MotionOf(i) is PartMotion.Door or PartMotion.Flap ? 0.005f : 0.03f, $"{what}: open, the hand still on it");
                    if (storage.MotionOf(i) != PartMotion.Drawer) continue;
                    Assert.Greater(Vector3.Dot(open.Point - on.Point, storage.Front), 0.05f, $"{what}: it has come out with the drawer");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Handles that no name tells: one mesh with the door, or riding on it as something else. How far off the piece's middle, how
        /// high (and how far along it a hand may be) and how far out before the piece's middle the model scripts have them.
        /// </summary>
        [TestCase("KitchenSink", 0, 0.06f, 0.72f, 0.08f, 0.29f)] // rooms_wet.py: in the door's own mesh, held off it
        [TestCase("KitchenSink", 1, 0.06f, 0.72f, 0.08f, 0.29f)]
        [TestCase("Cabinet", 0, 0f, 0.286f, 0.015f, 0.28f)] // office_storage.py: AccentDrawer, a label's frame over it
        [TestCase("Cabinet", 2, 0f, 1.01f, 0.015f, 0.28f)]
        [TestCase("FumeHood", 3, 0f, 0.985f, 0.015f, 0.395f)] // rooms2_fun.py: TrimSash
        [TestCase("PartsCabinet", 0, 0.035f, 0.55f, 0.08f, 0.2365f)] // rooms_fun.py: sunk into the door
        [TestCase("TvStand", 1, 0.05f, 0.3f, 0.06f, 0.189f)] // generate_models.py: sunk into the door
        [TestCase("WashingMachine", 0, 0.228f, 0.43f, 0.05f, 0.291f)] // home_appliances.py: a lug on the door's ring
        public void AHandleIsFoundWhateverItIsCalled(string name, int part, float aside, float high, float along, float before)
        {
            var go = Make("Props/" + name);
            try
            {
                var storage = go.GetComponent<Storage>();
                storage.Configure(0);
                var on = go.transform.InverseTransformPoint(storage.HandPlaceOf(part, HandJob.Lever).Point);
                Assert.AreEqual(aside, Mathf.Abs(on.x), 0.015f, $"aside: {on:F3}");
                Assert.AreEqual(high, on.y, along, $"high: {on:F3}");
                Assert.AreEqual(before, on.z, 0.015f, $"out: {on:F3}");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static int Side(StoragePart hand, Vector3 from)
        {
            hand.HandFor(from, false, out int side);
            return side;
        }

        static float ToPart(Storage storage, int part, Vector3 at) => HandWorkPrefabTests.ToFace(storage.PartBody(part).GetComponentsInChildren<MeshFilter>(), at);

        [Test]
        public void ABlowLandsOnTheFrontsLine([ValueSource(nameof(Furniture))] string name)
        {
            var go = Make("Props/" + name);
            try
            {
                var storage = go.GetComponent<Storage>();
                Assert.IsFalse(storage.Knockable, "not of a house: nothing to knock open");
                storage.Configure(0);
                Physics.SyncTransforms();
                var from = go.transform.position + storage.Front * 1.2f + go.transform.right * 0.1f;
                var piece = storage.PieceFor(from, out var on);
                Assert.Less(piece.Low, piece.High, name);
                Assert.Greater(Vector3.Dot(on.Normal, storage.Front), 0.99f);
                Assert.AreEqual(from.y, on.Point.y, 1e-4f, "at the floor they stand on");
                var fronts = Enumerable.Range(0, storage.PartCount).Select(i => Vector3.Dot(storage.ClosedMiddle(i) - on.Point, storage.Front)).ToArray();
                Assert.Less(fronts.Max(), 0.001f, "no part's middle before the line the blow lands on");
                Assert.Greater(fronts.Max(), -0.6f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
