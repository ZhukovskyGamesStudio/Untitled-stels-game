using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What a hand works in the world (Interactable.HandOn): the levers, the grille's screws, the keypad's caps, the console's keyboard are where the prefabs say, and move as real ones do.</summary>
    public class HandWorkPrefabTests
    {
        static readonly string[] s_WithBars = { "WoodDoor", "NarrowDoor", "WoodDoubleDoor", "ShopDoor", "ClinicDoor", "ClinicSwingDoor", "EntranceDoor", "FlatDoor", "ExteriorDoor" };

        static GameObject Make(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab");
            Assert.IsNotNull(prefab, path);
            return Object.Instantiate(prefab);
        }

        /// <summary>How far a point is from the nearest of the meshes' surfaces, metres (over their triangles' middles, corners and edges).</summary>
        internal static float ToMesh(IEnumerable<MeshFilter> meshes, Vector3 point)
        {
            float best = float.PositiveInfinity;
            foreach (var f in meshes)
            {
                var v = f.sharedMesh.vertices;
                var t = f.sharedMesh.triangles;
                var m = f.transform.localToWorldMatrix;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                    {
                        var way = q - p;
                        float k = way.sqrMagnitude > 1e-12f ? Mathf.Clamp01(Vector3.Dot(point - p, way) / way.sqrMagnitude) : 0f;
                        best = Mathf.Min(best, (p + way * k - point).magnitude);
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// How far a point is from a surface, the insides of its faces counted: a palm in the middle of a big flat door is far
        /// from all its edges (<see cref="ToMesh"/>).
        /// </summary>
        internal static float ToFace(IEnumerable<MeshFilter> meshes, Vector3 point)
        {
            float best = ToMesh(meshes, point);
            foreach (var f in meshes)
            {
                var v = f.sharedMesh.vertices;
                var t = f.sharedMesh.triangles;
                var m = f.transform.localToWorldMatrix;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                    var n = Vector3.Cross(b - a, c - a);
                    if (n.sqrMagnitude < 1e-16f) continue;
                    n /= n.magnitude; // (Normalize gives nothing for a face of a few millimetres: every point lay on it)
                    float off = Vector3.Dot(point - a, n);
                    var foot = point - n * off;
                    if (Vector3.Dot(Vector3.Cross(b - a, foot - a), n) >= 0f && Vector3.Dot(Vector3.Cross(c - b, foot - b), n) >= 0f && Vector3.Dot(Vector3.Cross(a - c, foot - c), n) >= 0f)
                        best = Mathf.Min(best, Mathf.Abs(off));
                }
            }
            return best;
        }

        /// <summary>How deep a hand's place lies under the face of the thing it is on, as the person sees it, metres (below 0: before it; far below: beside it).</summary>
        internal static float Under(Transform thing, in HandPlace on)
        {
            float before = float.PositiveInfinity;
            foreach (var f in thing.GetComponentsInChildren<MeshFilter>()) before = Mathf.Min(before, Before(f, on.Point, -on.Normal));
            return -before;
        }

        /// <summary>What the person sees first where the hand goes: the name of the mesh.</summary>
        internal static string Nearest(Transform thing, HandPlace on) => thing.GetComponentsInChildren<MeshFilter>().OrderBy(f => Before(f, on.Point, -on.Normal)).First().name;

        /// <summary>How far before a mesh's nearest face a point is, looking along <paramref name="way"/> (behind it: below 0; not before it at all: far).</summary>
        internal static float Before(MeshFilter mesh, Vector3 point, Vector3 way)
        {
            const float back = 0.2f;
            var v = System.Array.ConvertAll(mesh.sharedMesh.vertices, mesh.transform.TransformPoint);
            var t = mesh.sharedMesh.triangles;
            float best = float.PositiveInfinity;
            var from = point - way * back;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], ab = v[t[i + 1]] - a, ac = v[t[i + 2]] - a, p = Vector3.Cross(way, ac);
                float det = Vector3.Dot(ab, p);
                if (Mathf.Abs(det) < 1e-12f) continue;
                float u = Vector3.Dot(from - a, p) / det;
                var q = Vector3.Cross(from - a, ab);
                float w = Vector3.Dot(way, q) / det, d = Vector3.Dot(ac, q) / det;
                if (u >= -1e-4f && w >= -1e-4f && u + w <= 1.0002f && d > 0f) best = Mathf.Min(best, d);
            }
            return best - back;
        }

        [Test]
        public void EveryDoorsHandlesAreWhereTheHandGoes([ValueSource(nameof(s_WithBars))] string name, [Values(false, true)] bool right)
        {
            var go = Make("Level/" + name);
            try
            {
                var handle = go.GetComponent<DoorHandle>();
                if (right) go.GetComponent<AutoDoor>().HingeRight();
                Assert.That(handle.Bars.Length, Is.GreaterThanOrEqualTo(2), "a face each way");
                for (int i = 0; i < handle.Bars.Length; i++)
                {
                    var bar = handle.Bars[i];
                    var on = handle.HandOn(HandJob.Lever, i);
                    var palm = handle.HandOn(HandJob.Shove, i);
                    Assert.AreEqual(i % 2 == 0 ? 1f : -1f, Mathf.Sign(on.Normal.z), "the front's bar first, then the back's");
                    Assert.AreEqual(on.Normal, palm.Normal);
                    var leaf = bar.On.parent;
                    Assert.That(ToFace(leaf.GetComponentsInChildren<MeshFilter>(), palm.Point), Is.LessThan(0.04f), $"{i}: the palm on the leaf");
                    Assert.That(Mathf.Abs(palm.Point.z), Is.LessThan(LevelMetrics.WallThickness / 2f + 0.02f), $"{i}: the palm on the leaf's face");
                    if (bar.Radius <= 0f) continue;
                    Assert.That(ToMesh(leaf.GetComponentsInChildren<MeshFilter>(), on.Point), Is.EqualTo(bar.Radius).Within(0.004f), $"{i}: the bar runs through its middle");
                    Assert.That(Under(leaf, on), Is.EqualTo(bar.Radius).Within(0.006f), $"{i}: in the bar, not beside it");
                    Assert.That(Mathf.Abs(on.Point.z - palm.Point.z), Is.InRange(0.03f, 0.09f), $"{i}: room for the fingers behind it");
                    if (!bar.Turns) continue;
                    handle.HandWorks(i, 1f);
                    Assert.That(handle.HandOn(HandJob.Lever, i).Point.y, Is.LessThan(on.Point.y - 0.03f), $"{i}: a lever goes down");
                    Assert.That(handle.HandOn(HandJob.Lever, i ^ 1).Point.y, Is.LessThan(on.Point.y - 0.03f), $"{i}: the other face's with it");
                    handle.HandWorks(i, 0f);
                    Assert.That((handle.HandOn(HandJob.Lever, i).Point - on.Point).magnitude, Is.LessThan(1e-4f));
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AHandTakesTheDoorOnItsOwnSide()
        {
            var go = Make("Level/WoodDoor");
            try
            {
                var handle = go.GetComponent<DoorHandle>();
                foreach (var (z, side, name) in new[] { (0.8f, 0, "the room it opens into: pulled by its lever"), (-0.8f, 1, "the other side: its lever, pushed") })
                {
                    Assert.AreEqual(HandJob.Lever, handle.HandFor(new Vector3(0.1f, 0f, z), false, out int s), name);
                    Assert.AreEqual(side, s, name);
                }
                Assert.AreEqual(HandJob.Shove, handle.HandFor(new Vector3(0.1f, 0f, -0.8f), true, out _), "at a run: shoved");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Shut from wherever one stands at it, its leaf comes round past the body, not through it, and nobody is in the doorway
        /// any more (play of 2026-12-27: shut from the doorway it stayed open, the hand shut in the air).
        /// </summary>
        [Test]
        public void ADoorIsShutPastWhoShutsIt([ValueSource(nameof(s_WithBars))] string name, [Values(false, true)] bool right, [Values(1f, -1f)] float way)
        {
            var go = Make("Level/" + name);
            try
            {
                var door = go.GetComponent<AutoDoor>();
                if (way < 0f && !door.BothWays) return;
                if (right) door.HingeRight();
                var handle = go.GetComponent<DoorHandle>();
                var leaves = new[] { door.Leaf, door.SecondForRobots ? null : door.LeafB }.Where(l => l != null).Select(l => l.GetComponent<BoxCollider>()).Where(b => b != null).ToArray();
                Assert.IsNotEmpty(leaves);
                var places = new List<Vector3>();
                for (float x = -0.8f; x <= 0.8f; x += 0.2f)
                    for (float z = -0.9f; z <= 1.3f; z += 0.2f)
                    {
                        door.StandAt(1f, way);
                        var from = new Vector3(x, 0f, z * way);
                        var job = handle.HandFor(from, false, out int side); // (none on a swing door: nobody's hand on it, the step the same)
                        // (one who stands in the open leaf itself, or behind it, is not in the way it comes)
                        if (leaves.Any(l => Off(l, from) < 0.25f) || Mathf.Abs(x) > door.Width / 2f) continue;
                        var step = handle.StepClear(from, job == HandJob.None ? Vector3.zero : HandWorkRules.StepUpTo(job, from, from + Vector3.up * 1.4f, handle.HandOn(job, side).Point, new HandWorkSettings()));
                        if (step.magnitude > 0.99f) continue; // (deep under a wide leaf: as far as a step goes)
                        Assert.IsFalse(DoorRoom.HasPerson(from + step, door.Width, way), $"from {from}: out of the doorway, at {from + step}");
                        places.Add(from + step);
                    }
                Assert.IsNotEmpty(places);
                for (float open = 1f; open >= 0f; open -= 0.04f)
                {
                    door.StandAt(open, way);
                    foreach (var at in places)
                        foreach (var leaf in leaves)
                            Assert.Greater(Off(leaf, at), 0.2f, $"at {at}, {open:0.00} open");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>How far a body's middle over that place on the floor is from a leaf, metres.</summary>
        static float Off(BoxCollider leaf, Vector3 floor)
        {
            var at = floor + Vector3.up * 1.1f;
            var local = leaf.transform.InverseTransformPoint(at);
            Vector3 lo = leaf.center - leaf.size / 2f, hi = leaf.center + leaf.size / 2f;
            return (leaf.transform.TransformPoint(Vector3.Max(lo, Vector3.Min(hi, local))) - at).magnitude;
        }

        [Test]
        public void ASwingDoorIsPushedFromBothSides()
        {
            var go = Make("Level/ClinicSwingDoor");
            try
            {
                var handle = go.GetComponent<DoorHandle>();
                foreach (float z in new[] { 0.8f, -0.8f })
                    Assert.AreEqual(handle.Bars[0].Radius > 0f ? HandJob.Lever : HandJob.Shove, handle.HandFor(new Vector3(0.1f, 0f, z), false, out _), $"from z {z}");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ASlidingDoorIsShovedAsideFromBothSides([Values("AutoDoor", "StorageDoor", "VehicleDoor")] string name)
        {
            var go = Make("Level/" + name);
            try
            {
                var handle = go.GetComponent<DoorHandle>();
                foreach (float z in new[] { 0.8f, -0.8f })
                {
                    Assert.AreEqual(HandJob.Shove, handle.HandFor(new Vector3(0.1f, 0f, z), false, out int side), $"from z {z}");
                    var on = handle.HandOn(HandJob.Shove, side);
                    Assert.AreEqual(Mathf.Sign(z), Mathf.Sign(on.Normal.z));
                    Assert.That(handle.Bars[side].On.parent.GetComponentsInChildren<MeshFilter>().Min(m => Before(m, on.Point, -on.Normal)), Is.InRange(-0.03f, 0.03f), "the palm on the leaf");
                    var step = new Vector3(0f, 0f, -z * 0.4f);
                    Assert.AreEqual(step, go.GetComponent<AutoDoor>().StepClear(new Vector3(0.1f, 0f, z), step), "it swings into nobody's way");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AGrillesFourScrewsAreInItsCornersAndComeOut([Values("VentFrame", "HighVentFrame")] string name, [Values(0, 1)] int side)
        {
            var go = Make("Level/" + name);
            try
            {
                var grille = go.GetComponent<VentGrille>();
                Assert.AreEqual(UnscrewPlan.Screws, grille.Screws.Length);
                Assert.AreEqual(HandJob.Screws, grille.HandFor(new Vector3(0f, 0f, side == 0 ? 1f : -1f), false, out int s));
                Assert.AreEqual(side, s);
                Assert.That(grille.Corner(0, side).y, Is.GreaterThan(grille.Corner(3, side).y), "asked before any screw is shown turned: whether it is low work");
                var on = grille.HandOn(HandJob.Screws, side);
                var right = Vector3.Cross(Vector3.up, -on.Normal); // (as the person before it sees it)
                var heads = Enumerable.Range(0, UnscrewPlan.Screws).Select(n => grille.Screw(n, side)).ToArray();
                for (int n = 0; n < heads.Length; n++)
                {
                    var from = heads[n] - on.Point;
                    Assert.AreEqual(n is 1 or 2 ? 1f : -1f, Mathf.Sign(Vector3.Dot(from, right)), $"{n}: up left, up right, down right, down left");
                    Assert.AreEqual(n < 2 ? 1f : -1f, Mathf.Sign(from.y), $"{n}");
                    var screw = grille.Mounted.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("Screw"));
                    Assert.That(ToMesh(screw, heads[n]), Is.LessThan(0.006f), $"{n}: in the cross of a screw");
                    Assert.That(Vector3.Dot(heads[n] - grille.Screw(n, 1 - side), on.Normal), Is.EqualTo(VentGrille.ScrewLength).Within(1e-4f), $"{n}: the end on this side");
                }
                grille.ShowScrews(0.26f, side);
                Assert.AreEqual(3, grille.Screws.Count(t => t.gameObject.activeSelf), "a quarter done: one is out");
                grille.ShowScrews(0.12f, side);
                Assert.AreEqual(3, grille.Screws.Count(t => t.gameObject.activeSelf), "begun anew: what is out stays out");
                grille.ShowScrews(0.38f, side);
                Assert.That(Vector3.Dot(grille.Screw(1, side) - heads[1], on.Normal), Is.InRange(0.002f, UnscrewPlan.ComesOut), "the second on its way out, towards who turns it");
                Assert.That((grille.Screw(2, side) - heads[2]).magnitude, Is.LessThan(1e-4f), "the next one still tight");
                Assert.IsEmpty(grille.Removed.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("Screw")), "off the wall it has none");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EveryKeyOfASafeHasACapThatGoesIn()
        {
            var go = Make("Props/Safe");
            try
            {
                var keys = go.GetComponentsInChildren<SafeKey>(true);
                Assert.AreEqual(CodeLock.Enter + 1, keys.Length);
                foreach (var key in keys)
                {
                    Assert.IsNotNull(key.Cap, key.name);
                    var on = key.HandOn(HandJob.Press, 0);
                    Assert.That(ToMesh(key.GetComponentsInChildren<MeshFilter>(true), on.Point), Is.LessThan(0.012f), $"{key.name}: the finger on its face");
                    var was = key.Cap.position;
                    key.HandWorks(0, 1f);
                    Assert.That(Vector3.Dot(was - key.Cap.position, on.Normal), Is.InRange(0.002f, 0.005f), $"{key.name}: in under the finger");
                    key.HandWorks(0, 0f);
                    Assert.That((was - key.Cap.position).magnitude, Is.LessThan(1e-5f));
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AConsolesChairRollsUpUnderItsSitter([Values("Chair", "OperatorChair")] string name)
        {
            var go = Make("Props/" + name);
            try
            {
                var chair = go.GetComponent<DeskChair>();
                Assert.IsNotNull(chair);
                Assert.AreEqual(-1, chair.Console, "a chair at a plain desk is furniture");
                go.transform.SetPositionAndRotation(new Vector3(3.2f, 0f, 1.05f), Quaternion.Euler(0f, 170f, 0f));
                chair.StandAt(4, new PropPlacement { Kind = PropKind.Terminal, Position = new Vector3(3f, 0f, 0f) });
                Assert.AreEqual(4, chair.Console);
                Vector3 seat = chair.Seat, up = chair.SeatUp;
                Assert.AreEqual(3f + ConsoleSeats.ToTheKeys, up.x, 1e-3f, "before the letters");
                Assert.Less(up.z, seat.z - 0.2f, "nearer to the desk");
                Assert.Greater(Vector3.Dot(chair.Facing * Vector3.forward, Vector3.back), 0.999f, "its sitter faces the console");
                foreach (var body in new[] { seat, up })
                {
                    chair.Carry(body);
                    Physics.SyncTransforms();
                    Assert.IsTrue(Physics.Raycast(body + Vector3.up * 0.75f, Vector3.down, out var hit, 0.7f), "a seat under the sitter");
                    Assert.That(hit.point.y, Is.InRange(chair.SeatTop, chair.SeatTop + 0.045f), "at the height the body sits at (the foam gives)");
                }
                Assert.AreEqual(up.x, go.transform.position.x, 1e-3f, "it went with them");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// The player's own prefab at a terminal: the view stays in the eyes the motor has put it in and turns to the screens, and back to where the head looks when one leaves
        /// (the camera is on the head itself: taken for a thing hung under the head, it went to the player's feet).
        /// </summary>
        [TestCase(TerminalKind.Hacking, false)]
        [TestCase(TerminalKind.Cameras, false)]
        [TestCase(TerminalKind.Map, false)]
        [TestCase(TerminalKind.Map, true)]
        [TestCase(TerminalKind.Overload, false)]
        public void AtATerminalTheViewStaysInTheEyes(TerminalKind kind, bool kiosk)
        {
            GameObject desk = Make("Props/Terminal"), body = Make("Player/Player");
            try
            {
                var terminal = desk.GetComponent<SecurityTerminal>();
                terminal.Configure(0, kind, kiosk);
                terminal.Light(1);
                var player = body.GetComponent<PlayerController>();
                Assert.AreSame(player.Head, player.Camera.transform, "the camera is on the head");
                body.transform.SetPositionAndRotation(new Vector3(0.18f, 0f, 0.7f), Quaternion.Euler(0f, 180f, 0f));
                var eyes = new Vector3(0.18f, 1.27f, 0.68f);
                var ahead = body.transform.rotation * Quaternion.Euler(-20f, 35f, 0f); // (looking past the screens as E is pressed)
                void Frame(System.Action<float> view, string when)
                {
                    player.Head.SetPositionAndRotation(eyes, ahead); // (as the motor does, every frame before it)
                    player.Camera.fieldOfView = 75f;
                    view(0.1f);
                    Assert.Less((player.Camera.transform.position - eyes).magnitude, 1e-3f, when);
                }
                float Off(Quaternion look) => Quaternion.Angle(player.Camera.transform.rotation, look);
                Assert.IsTrue(terminal.LookFrom(eyes, player.Camera.aspect, out var screens, out float wide));
                Assert.Greater(Quaternion.Angle(ahead, screens), 15f, "(it has somewhere to turn)");
                player.UsingTerminal = terminal;
                for (int i = 0; i < 5; i++) Frame(player.Terminals.ShowTerminalView, "at the screens");
                Assert.Less(Off(screens), 0.1f, "on the screens");
                Assert.AreEqual(wide, player.Camera.fieldOfView, 0.1f, "as wide as they are");
                Frame(_ => player.Terminals.StopTerminal(), "getting up");
                Frame(player.Terminals.LookBack, "looking back");
                Assert.Greater(Off(ahead), 1f, "it comes back in time, not in one frame");
                for (int i = 0; i < 5; i++) Frame(player.Terminals.LookBack, "looking back");
                Assert.Less(Off(ahead), 0.1f, "back where the head looks");
                Assert.AreEqual(75f, player.Camera.fieldOfView, 0.1f, "as wide as before");
            }
            finally
            {
                Object.DestroyImmediate(desk);
                Object.DestroyImmediate(body);
            }
        }

        /// <summary>Who crouches before a power dial has room to, and sees the whole of its scale and the screen over it.</summary>
        [Test]
        public void ThePowerDialIsSeenFromBeforeIt([Values(16f / 9f, 16f / 10f)] float aspect, [Values(0.93f, 1.07f)] float size)
        {
            var go = Make("Props/Terminal");
            try
            {
                var terminal = go.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Overload);
                terminal.Light(1);
                Assert.IsTrue(terminal.HasDial);
                Assert.IsFalse(terminal.HasKeys || terminal.HasTouch);
                Assert.AreSame(terminal.DialFrame, terminal.WorkedAt);
                Assert.Greater(Vector3.Dot(terminal.KnobOutward, terminal.transform.forward), 0.999f, "it faces who turns it");
                var knob = terminal.Overload.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("BodyDial")).ToArray();
                Assert.Less(ToMesh(knob, terminal.KnobPoint + Vector3.up * SecurityTerminal.KnobRadius - terminal.KnobOutward * 0.012f), 0.004f, "the knob's rim under the fingertips");
                var stands = terminal.KnobPoint + terminal.KnobOutward * HandWorkRules.BeforeKnob;
                var eyes = new Vector3(stands.x, HumanMath.CrouchEyes * size, stands.z - 0.08f);
                Assert.IsTrue(terminal.LookFrom(eyes, aspect, out var look, out float fov));
                Assert.Less(fov, 85f, "no wider than the player's own view at its widest");
                float half = Mathf.Tan(fov / 2f * Mathf.Deg2Rad);
                Assert.IsTrue(terminal.PictureFrame(0, out var frame, out var centre, out var screen));
                for (int k = 0; k < 8; k++)
                {
                    Vector2 corner = new((k & 1) == 0 ? -0.5f : 0.5f, (k & 2) == 0 ? -0.5f : 0.5f);
                    var at = k < 4 ? frame.TransformPoint(centre + (Vector3)(corner * screen)) : terminal.DialFrame.TransformPoint(corner * terminal.DialSize);
                    var p = Quaternion.Inverse(look) * (at - eyes);
                    Assert.Less(Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.x) / aspect) / p.z / half, 1f, $"corner {k} out of the picture");
                }
                foreach (var c in terminal.Overload.GetComponentsInChildren<MeshCollider>())
                    foreach (var v in c.sharedMesh.vertices)
                        Assert.Less(c.transform.TransformPoint(v).z, stands.z - PlayerController.BodyRadius - 0.02f, $"{c.name} is where they crouch");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>The knob waits for a hand on its way to it — not for ever, and not for a second person's once somebody has it.</summary>
        [Test]
        public void ThePowerDialWaitsForAHand()
        {
            const float dt = 0.05f;
            var go = Make("Props/Terminal");
            try
            {
                var terminal = go.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Overload);
                terminal.PoseDial(dt);
                float Starts(int level, params bool[] hands) => After(level, 0f, hands);
                // (its hand still so far from there for the first so many seconds that the body walks)
                float After(int level, float walk, params bool[] hands)
                {
                    float was = terminal.KnobTurn, t = 0f;
                    terminal.PreviewLevel(level);
                    for (; t < 3f && terminal.KnobTurn == was; t += dt)
                    {
                        foreach (bool on in hands) terminal.HandAtKnob(on, walks: t < walk);
                        terminal.PoseDial(dt);
                    }
                    for (int i = 0; i < 100; i++) terminal.PoseDial(dt);
                    Assert.IsFalse(terminal.KnobTurns, "it gets to its setting");
                    return t;
                }
                Assert.AreEqual(dt, Starts(ChargePower.Default + 2), 1e-3f, "nobody at it (a reconnect, a body not built): at once");
                Assert.AreEqual(dt, Starts(ChargePower.Default, true), 1e-3f, "under a hand: at once");
                Assert.That(Starts(ChargePower.Default + 2, false), Is.InRange(0.6f, 0.85f), "for a hand on its way");
                Assert.AreEqual(dt, Starts(ChargePower.Default, false, true), 1e-3f, "another's hand is not waited for");
                Assert.That(After(ChargePower.Default + 2, 1.2f, false), Is.InRange(1.8f, 2.1f), "while they walk up to it, and then for the hand");
                Assert.That(After(ChargePower.Default, 10f, false), Is.InRange(2.3f, 2.6f), "not for ever: they cannot get to it");
                // …and only once: every next turn of the same hands that cannot reach it goes at once
                for (int turn = 1; turn <= 2; turn++)
                {
                    terminal.PreviewLevel(ChargePower.Default + turn);
                    float t = 0f;
                    for (; t < 5f && (t == 0f || terminal.KnobTurns); t += dt)
                    {
                        terminal.HandAtKnob(false, walks: true);
                        terminal.PoseDial(dt);
                    }
                    if (turn > 1) Assert.Less(t, 1f, "the walk up is waited for once");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>From the eyes of who sits in its chair, or stands before it, every lit monitor and the hands on the keys are in the picture — wide screens and old ones.</summary>
        [Test]
        public void TheConsolesScreensAreSeenFromItsChair([Values(1, 2, 3, 4, 5, 6)] int monitors, [Values(16f / 9f, 16f / 10f)] float aspect, [Values(false, true)] bool stands)
        {
            var go = Make("Props/Terminal");
            try
            {
                var terminal = go.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Hacking);
                terminal.Light(monitors);
                var sits = ConsoleSeats.UpTo(new PropPlacement { Kind = PropKind.Terminal });
                // (standing, the trunk bowed over the desk to the keys)
                var eyes = stands ? new Vector3(terminal.Keyboard.position.x, 1.36f, terminal.Keyboard.position.z + 0.29f) : new Vector3(sits.x, 1.16f, sits.z - 0.02f);
                Assert.IsTrue(terminal.LookFrom(eyes, aspect, out var look, out float fov));
                Assert.That(fov, Is.InRange(45f, !stands || monitors < 4 ? 95f : MonitorRules.LookMost), "no wider than the desk asks for");
                float half = Mathf.Tan(fov / 2f * Mathf.Deg2Rad);
                void Seen(Vector3 at, string what)
                {
                    var p = Quaternion.Inverse(look) * (at - eyes);
                    Assert.Greater(p.z, 0f, what);
                    Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.x) / aspect) / p.z / half, 1f, $"{what} ({fov:0} degrees)");
                }
                Seen(terminal.Keyboard.position, "the keys");
                for (int i = 0; i < terminal.Shown; i++)
                {
                    Assert.IsTrue(terminal.PictureFrame(i, out var frame, out var centre, out var size));
                    foreach (float x in new[] { -0.45f, 0.45f })
                        foreach (float y in new[] { -0.45f, 0.45f })
                            Seen(frame.TransformPoint(centre + new Vector3(size.x * x, size.y * y, 0f)), $"monitor {i}");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Every screen's frame lies on its glass: a list drawn on it, a finger that touches it (the kiosk's stood 45 degrees off, a hand before it).</summary>
        [Test]
        public void TheScreensFramesLieOnTheirScreens()
        {
            var go = Make("Props/Terminal");
            try
            {
                var terminal = go.GetComponent<SecurityTerminal>();
                void Lies(Transform frame, Vector2 size, Renderer screen, string what)
                {
                    foreach (float x in new[] { -0.47f, 0f, 0.47f })
                        foreach (float y in new[] { -0.47f, 0f, 0.47f })
                            Assert.That(Before(screen.GetComponent<MeshFilter>(), frame.TransformPoint(new Vector3(size.x * x, size.y * y, 0f)), frame.forward), Is.InRange(-0.001f, 0.004f), $"{what}: how far its frame is before the glass at {x}, {y}");
                    Assert.AreEqual(1f, size.x / size.y / (16f / 10f), 0.12f, $"{what} is not a screen's shape: {size}");
                }
                Lies(terminal.KioskFrame, terminal.KioskSize, terminal.AccessPictures, "the kiosk");
                for (int i = 0; i < terminal.ScreenFrames.Length; i++) Lies(terminal.ScreenFrames[i], terminal.ScreenSizes[i], terminal.MonitorScreens[i], $"monitor {i}");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Who stands before a kiosk sees its whole screen, and has room to: nothing of it is where they stand.</summary>
        [Test]
        public void TheKiosksScreenIsSeenFromBeforeIt([Values(1, 2, 3)] int floors, [Values(16f / 9f, 16f / 10f)] float aspect)
        {
            var go = Make("Props/Terminal");
            try
            {
                var terminal = go.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Map, kiosk: true);
                terminal.Light(floors);
                Assert.IsTrue(terminal.HasTouch);
                Assert.IsFalse(terminal.HasKeys);
                var stands = terminal.WorkedAt.position - Vector3.ProjectOnPlane(terminal.WorkedAt.forward, Vector3.up).normalized * HandWorkRules.BeforeScreen;
                Assert.Greater(stands.z, terminal.WorkedAt.position.z, "on its front's side");
                var eyes = new Vector3(stands.x, 1.62f, stands.z - 0.08f);
                Assert.IsTrue(terminal.LookFrom(eyes, aspect, out var look, out float fov));
                Assert.That(fov, Is.InRange(MonitorRules.LookLeastKiosk, 42f), "near enough to read its list");
                float half = Mathf.Tan(fov / 2f * Mathf.Deg2Rad);
                foreach (bool back in new[] { false, true })
                {
                    var touch = terminal.TouchOn(back);
                    var p = Quaternion.Inverse(look) * (touch.Point - eyes);
                    Assert.Less(Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.x) / aspect) / p.z / half, 1f, "the finger on it in sight");
                    Assert.Greater(p.x * (back ? -1f : 1f), 0.05f, "back is on the left");
                    Assert.Greater(Vector3.Dot(touch.Normal, (eyes - touch.Point).normalized), 0.6f, "it looks at who touches it");
                }
                Assert.IsNotEmpty(terminal.Access.GetComponentsInChildren<MeshCollider>(), "something to stand before");
                foreach (var c in terminal.Access.GetComponentsInChildren<MeshCollider>())
                    foreach (var v in c.sharedMesh.vertices)
                    {
                        // (its foot is a plate on the floor: a capsule's round end stands over it)
                        var p = c.transform.TransformPoint(v);
                        if (p.y > 0.1f) Assert.Less(p.z, stands.z - PlayerController.BodyRadius - 0.02f, $"{c.name} is where they stand (with the capsule's skin), {p.y:0.00} m up");
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>A sitter's thighs go under the desk, not through its top and the keyboard on it (play of 2026-12-27).</summary>
        [Test]
        public void ASittersLegsFitUnderTheConsole([Values("Chair", "OperatorChair")] string name)
        {
            GameObject desk = Make("Props/Terminal"), go = Make("Props/" + name);
            try
            {
                float under = float.PositiveInfinity; // the lowest thing over the knees
                var chair = go.GetComponent<DeskChair>();
                foreach (var f in desk.GetComponent<SecurityTerminal>().Console.GetComponentsInChildren<MeshFilter>())
                    foreach (var v in f.sharedMesh.vertices)
                    {
                        var p = f.transform.TransformPoint(v);
                        if (p.y > 0.55f && p.z > 0.12f && Mathf.Abs(p.x - ConsoleSeats.ToTheKeys) < 0.25f) under = Mathf.Min(under, p.y);
                    }
                Assert.Less(under, 0.8f, "the desk's top is found");
                Assert.Greater(under, chair.SeatTop + 0.17f, "a thigh in trousers, the foam given");
            }
            finally
            {
                Object.DestroyImmediate(desk);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheConsolesKeyboardIsUnderTheHands()
        {
            var go = Make("Props/Terminal");
            try
            {
                var terminal = go.GetComponent<SecurityTerminal>();
                var keys = terminal.Console.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("Keys")).ToArray();
                Assert.IsNotEmpty(keys);
                foreach (var finger in new[] { new Vector3(-0.0285f, 0f, 0f), new Vector3(0.0285f, 0f, 0f), new Vector3(0.05f, 0f, 0.02f), new Vector3(-0.05f, 0f, -0.02f) })
                    Assert.That(ToMesh(keys, terminal.Keyboard.TransformPoint(finger)), Is.LessThan(0.008f), $"a cap under the finger at {finger}");
                Assert.Greater(terminal.Keyboard.up.y, 0.98f, "out of the caps");
                Assert.Less(Vector3.Dot(terminal.Keyboard.forward, terminal.transform.forward), -0.98f, "away from the operator, who sits on +Z");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
