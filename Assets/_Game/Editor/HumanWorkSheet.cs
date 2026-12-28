using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Films of the hands at work on the game's own things (<see cref="HumanRigWork"/>, <see cref="HandWorkRules"/>), without
    /// the game: a door pushed and one pulled open by the lever, one shut from its own doorway, a crawl way's grille unscrewed
    /// from the room and from inside the wall's other side, a console with three and with six monitors typed at, a map read at one and at a kiosk, a safe's code
    /// pressed, its dial turned, furniture knocked open with every kind of blow, the things used with one press (drawers, cupboards, other doors, the van's, the hatch, the vault's wheel, a lever, a switch, a ceiling grate) — out of the person's own eyes (above), as a teammate sees it and close up (below: the body as the others have it, which bends more), 30 frames
    /// a second → Logs/poses/_work/&lt;who&gt;_&lt;scene&gt;.mp4 (and its frames in the folder of that name), and in the log how far the hand is off its place. The timing is the
    /// game's: the same rules say when the use goes off and when the hand lets go; only who walks and looks where is acted.
    /// <c>ONLY=door,grille</c>, <c>WHO=backend</c>, <c>WEAR=parka,cargo</c> (over their own clothes). In batch with graphics: <c>Tools/human_work.sh</c>.
    /// </summary>
    public static class HumanWorkSheet
    {
        const int W = 1280, H = 720;
        /// <summary>A frame's time: 30 a second; FPS=60 — as a game draws them (a rule that looks a frame ahead sees more of a quick move).</summary>
        static readonly float Dt = 1f / (int.TryParse(System.Environment.GetEnvironmentVariable("FPS"), out int fps) ? fps : 30);

        /// <summary>The person filmed: what the game's player keeps for its rig, frame by frame.</summary>
        sealed class Actor
        {
            public GameObject Go;
            public HumanRig Rig;
            public Transform Head, Anchor;
            public int Shape = -1;
            public Vector3 At;
            public float Yaw, Pitch, Speed;
            public Vector3 LookAt;
            public BodyPose Pose;
            public bool Crouch;
            /// <summary>Down in a chair: how far the body's root is under the floor for it, metres.</summary>
            public float Sink;
            public HandAct Act;
            public Component Thing;
            public float Share = float.NaN;
            /// <summary>The console it looks at the screens of, how far its look has gone to them, 0…1, and how wide it is, degrees (PlayerTerminals).</summary>
            public SecurityTerminal Screens;
            public float ViewWay, Fov, OwnFov;
            public float EyeHeight = 1.6f, EyeRate;
            /// <summary>The body as its teammates have it (it bends more than under its owner's eyes), not as its owner.</summary>
            public bool Others;

            /// <summary>Where one quick step up to a thing takes it.</summary>
            public Vector3 QuickSpot(HandJob job, bool left, Vector3 place) =>
                Rig.Reach.ArmNow(left, out var shoulder, out _) ? At + HandWorkRules.StepUpTo(job, At, shoulder, place, Tuning.Player.HandWork) : At;

            /// <summary>...and how fast: crouching, it creeps.</summary>
            public float StepPace => Crouch ? Tuning.Player.HandWork.CreepSpeed : Tuning.Player.HandWork.QuickStepSpeed;

            /// <summary>Walked towards a spot at a speed; true — it is there.</summary>
            public bool Walk(Vector3 to, float speed, float ease = 5f)
            {
                var way = Vector3.ProjectOnPlane(to - At, Vector3.up);
                Speed = way.magnitude < 0.02f ? 0f : Mathf.Min(speed, way.magnitude * ease);
                At += Vector3.ClampMagnitude(way.normalized * (Speed * Dt), way.magnitude);
                return way.magnitude < 0.03f;
            }

            public void Frame()
            {
                var body = Go.transform;
                body.SetPositionAndRotation(At + Vector3.down * Sink, Quaternion.Euler(0f, Yaw, 0f));
                // the view as PlayerMotor places it: at the body's own eyes' height, eased, going with a bowing body
                float over = !Others && Rig.EyeHeight > 0f ? Rig.EyeHeight - Sink : Rig.EyesNow().y - At.y;
                EyeHeight = Mathf.SmoothDamp(EyeHeight, over, ref EyeRate, 0.09f, Mathf.Infinity, Dt);
                if (Rig.Rises) EyeHeight = Mathf.Max(EyeHeight, over - HumanMath.EyesUnder);
                var eyes = At + Vector3.up * EyeHeight + Rig.ViewLean;
                var to = LookAt - eyes;
                float pitch = Mathf.Atan2(-to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float k = 1f - Mathf.Exp(-7f * Dt);
                Pitch = Mathf.Lerp(Pitch, pitch, k);
                Yaw = Mathf.LerpAngle(Yaw, yaw, k);
                Head.SetPositionAndRotation(eyes, Quaternion.Euler(Pitch, Yaw, 0f));
                Fov = OwnFov;
                ViewWay = Mathf.MoveTowards(ViewWay, Screens != null && Act.Job == HandJob.Keys ? 1f : 0f, 3.5f * Dt);
                if (ViewWay > 0f && Screens.LookFrom(eyes, W / (float)H, out var look, out float wide))
                {
                    float s = Mathf.SmoothStep(0f, 1f, ViewWay);
                    Head.rotation = Quaternion.Slerp(Head.rotation, look, s);
                    Fov = Mathf.Lerp(OwnFov, wide, s);
                }
                bool holds = Anchor != null;
                Vector3 end = default, tip = default;
                if (holds)
                {
                    if (!Others) Anchor.SetLocalPositionAndRotation(HeldGripRules.AnchorFromEyes, HeldGripRules.AnchorTurn);
                    PlayerHand.WorkingEnd(Rig.Hold, Shape, Anchor.GetChild(0).localScale.x, out end, out tip);
                }
                Rig.Strike.Play(Act, Thing);
                Rig.Strike.Step(Dt);
                Rig.Work.Play(Act, Thing);
                Rig.Work.Step(Dt, Others ? float.NaN : Share, Tuning.Player.Interaction.VentGrilleTime, holds, end, tip);
                bool desk = Pose == BodyPose.Sit;
                Rig.AtDesk = Rig.Passenger = desk;
                Rig.SeatFloor = Sink;
                Rig.Pose(Speed, Crouch, false, desk ? DeskSeatRules.LooksDown : Pitch, desk, Pose, 0f, holds);
                Rig.Settle();
                Rig.Animator.SetFloat("Speed", Mathf.Lerp(Rig.Animator.GetFloat("Speed"), HumanMath.WalkSpeed(Speed, Pose != BodyPose.None), 1f - Mathf.Exp(-10.7f * Dt))); // (the rig eases it by the game's clock, which stands still here)
                Rig.Animator.Update(Dt);
                Rig.AfterAnimation(Dt);
                // (the thing stays in the hand that was just drawn: in the game the view has moved before the hand goes to it)
                var held = holds ? new Pose(Anchor.position, Anchor.rotation) : default;
                Head.position += At + Vector3.up * EyeHeight + Rig.ViewLean - eyes;
                if (holds) Anchor.SetPositionAndRotation(held.position, held.rotation);
            }
        }

        struct Scene
        {
            public string Name;
            public float Seconds;
            /// <summary>The set and the person in it; gives back the frame's direction (its time in seconds).</summary>
            public System.Func<Actor, List<GameObject>, System.Action<float>> Make;
            /// <summary>The teammate's camera and the close one: from, at.</summary>
            public (Vector3 from, Vector3 at) Mate, Close;
        }

        static GameObject Load(string path) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab"));

        static void Box(List<GameObject> set, Material paint, Vector3 min, Vector3 max)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.transform.position = (min + max) / 2f;
            b.transform.localScale = max - min;
            b.GetComponent<Renderer>().sharedMaterial = paint;
            set.Add(b);
        }

        /// <summary>A wall along X at z = 0 with a hole in it.</summary>
        static void Wall(List<GameObject> set, Material paint, float width, float bottom, float top)
        {
            float t = LevelMetrics.WallThickness / 2f, h = 2.8f;
            Box(set, paint, new Vector3(-2.5f, 0f, -t), new Vector3(-width / 2f, h, t));
            Box(set, paint, new Vector3(width / 2f, 0f, -t), new Vector3(2.5f, h, t));
            Box(set, paint, new Vector3(-width / 2f, top, -t), new Vector3(width / 2f, h, t));
            if (bottom > 0f) Box(set, paint, new Vector3(-width / 2f, 0f, -t), new Vector3(width / 2f, bottom, t));
        }

        static System.Action<float> Door(Actor a, List<GameObject> set, Material wall, bool pull, string prefab = "WoodDoor")
        {
            var go = Load("Level/" + prefab);
            set.Add(go);
            var door = go.GetComponent<AutoDoor>();
            var handle = go.GetComponent<DoorHandle>();
            Wall(set, wall, door.Width, 0f, LevelMetrics.DoorHeight);
            float z = pull ? 0.95f : -0.9f;
            handle.HandFor(new Vector3(0f, 0f, z), false, out int face);
            float lever = handle.HandOn(HandJob.Lever, face).Point.x;
            a.At = new Vector3(lever + (pull ? 0.25f : -0.2f), 0f, z);
            a.Yaw = pull ? 180f : 0f;
            a.Thing = handle;
            float used = -1f, open = 0f, wait = 0f, begun = 0.5f;
            var spot = a.At;
            bool over = false;
            return t =>
            {
                a.LookAt = over ? new Vector3(a.At.x * 0.5f, 1.35f, pull ? -3f : 3f) : new Vector3(lever - 0.1f, 1.15f, 0f);
                if (t >= begun && a.Act.Job == HandJob.None && !over)
                {
                    var job = handle.HandFor(a.At, false, out int side);
                    float x = a.Go.transform.InverseTransformPoint(handle.HandOn(job, side).Point).x;
                    a.Act = new HandAct(job, HandWorkRules.Left(false, x, null), UseKind.Door, 0, 1);
                    a.Rig.Work.Play(a.Act, handle);
                    wait = HandWorkRules.SendAfter(job, a.Rig.Work.ReachTime, false, Tuning.Player.HandWork);
                    spot = a.At + handle.StepClear(a.At, a.QuickSpot(job, a.Act.Left, handle.HandOn(job, side).Point) - a.At);
                    Debug.Log($"[Work] door: a step of {(spot - a.At).magnitude:0.00} m, {job}, side {side}, the hand there in {a.Rig.Work.ReachTime:0.00} s, the door told in {wait:0.00} s, {a.Rig.Work.Stretch:0.00} arms away");
                }
                if (used < 0f && t >= begun + wait && t >= begun) used = t;
                if (used >= 0f) open = Mathf.MoveTowards(open, 1f, Dt / (door.Swing != null ? door.SwingTime : AutoDoor.SlideTime));
                if (door.Swing != null) door.ShowSwing(open, 0f);
                else door.ShowSlide(open);
                if (!over && used >= 0f && HandWorkRules.LetsGo(open, t - used, t - begun - a.Rig.Work.ReachTime, a.Rig.Work.Stretch, a.Rig.Work.Nears, Tuning.Player.HandWork))
                {
                    over = true;
                    a.Act = default;
                    Debug.Log($"[Work] door: let go {t - used:0.00} s after it, {open:0.00} open, {a.Rig.Work.Stretch:0.00} arms away");
                }
                if (used >= 0f && t > used + (pull ? 0.7f : 0.3f)) a.Walk(new Vector3(0.05f, 0f, pull ? -2f : 2f), 1.7f);
                else a.Walk(spot, Tuning.Player.HandWork.QuickStepSpeed, 10f);
            };
        }

        /// <summary>
        /// A door standing open shut by who stands in its doorway, as one does who has just come through and turns to it: out of
        /// it, the hand held out to the lever, which comes to it as the door shuts (<see cref="DoorRoom.ShutStep"/>);
        /// <paramref name="ahead"/>: from the side its leaf swings to, where it comes round before them.
        /// </summary>
        static System.Action<float> Shut(Actor a, List<GameObject> set, Material wall, bool ahead)
        {
            var go = Load("Level/WoodDoor");
            set.Add(go);
            var door = go.GetComponent<AutoDoor>();
            var handle = go.GetComponent<DoorHandle>();
            Wall(set, wall, door.Width, 0f, LevelMetrics.DoorHeight);
            door.StandAt(1f);
            a.At = ahead ? new Vector3(0.35f, 0f, 0.75f) : new Vector3(0.1f, 0f, 0.1f);
            a.Thing = handle;
            handle.HandFor(a.At, false, out int face);
            var state = new DoorState();
            state.Toggle(false);
            const float begun = 0.6f;
            float open = 1f, wait = 0f, used = -1f, since = 0f, stepLeft = 0f;
            var spot = a.At;
            bool over = false;
            return t =>
            {
                a.LookAt = Vector3.Lerp(handle.HandOn(HandJob.Lever, face).Point, new Vector3(0.1f, 1.1f, 0f), 0.4f);
                if (t >= begun && a.Act.Job == HandJob.None && !over)
                {
                    var job = handle.HandFor(a.At, false, out int side);
                    float x = a.Go.transform.InverseTransformPoint(handle.HandOn(job, side).Point).x;
                    a.Act = new HandAct(job, HandWorkRules.Left(false, x, null), UseKind.Door, 0, 1);
                    a.Rig.Work.Play(a.Act, handle);
                    wait = HandWorkRules.SendAfter(job, a.Rig.Work.ReachTime, false, Tuning.Player.HandWork);
                    var step = handle.StepClear(a.At, a.QuickSpot(job, a.Act.Left, handle.HandOn(job, side).Point) - a.At);
                    spot = a.At + step;
                    stepLeft = Mathf.Max(Tuning.Player.HandWork.QuickStep, step.magnitude) / Tuning.Player.HandWork.QuickStepSpeed + 0.3f;
                    Debug.Log($"[Work] shut: a step of {step.magnitude:0.00} m to {spot}, {job}, side {side}, {a.Rig.Work.Stretch:0.00} arms away");
                }
                float way = (spot - a.At).magnitude;
                bool walks = (stepLeft -= Dt) > 0f && way > 0.03f;
                if (walks) a.Walk(spot, a.StepPace, 10f);
                else a.Speed = 0f;
                bool within = DoorRoom.HasPerson(a.At, door.Width, 1f);
                if (used < 0f && t >= begun + wait)
                {
                    used = t;
                    state.Toggle(within);
                }
                state.Step(new DoorInput { Occupied = within }, Dt, Tuning.Level.Doors);
                if (used >= 0f && !walks) since += Dt;
                open = Mathf.MoveTowards(open, state.Open ? 1f : 0f, Dt / door.SwingTime);
                door.StandAt(open);
                if (!over && used >= 0f && HandWorkRules.LetsGoShut(1f - open, since, Tuning.Player.HandWork))
                {
                    over = true;
                    a.Act = default;
                    Debug.Log($"[Work] shut: let go {t - used:0.00} s after it, {open:0.00} open, {a.Rig.Work.Stretch:0.00} arms away, stands at {a.At}");
                }
            };
        }

        static System.Action<float> Grille(Actor a, List<GameObject> set, Material wall, int side)
        {
            var go = Load("Level/VentFrame");
            set.Add(go);
            var grille = go.GetComponent<VentGrille>();
            Wall(set, wall, LevelMetrics.ClearWidth(LevelMetrics.VentWidth), LevelMetrics.VentSill, LevelMetrics.VentSill + LevelMetrics.VentHeight);
            a.Shape = ItemCatalog.Screwdriver;
            if (!a.Others)
            {
                a.Anchor = new GameObject("Anchor").transform;
                a.Anchor.SetParent(a.Head, false);
            }
            a.Anchor = HeldProp.Give(a.Rig, a.Shape, a.Anchor);
            if (a.Others) set.Add(a.Anchor.gameObject);
            a.Thing = grille;
            float front = side == 0 ? 1f : -1f;
            a.At = new Vector3(0.25f, 0f, 1.35f) * front;
            a.Yaw = side == 0 ? 180f : 0f;
            var on = grille.HandOn(HandJob.Screws, side);
            bool there = false;
            float share = 0f, hold = Tuning.Player.Interaction.VentGrilleTime;
            const float begun = 0.5f;
            return t =>
            {
                a.Speed = 0f;
                if (share >= 1f)
                {
                    a.Act = default;
                    a.Pose = BodyPose.None;
                    grille.Mounted.SetActive(false);
                    grille.Removed.SetActive(true);
                    return;
                }
                a.LookAt = Vector3.Lerp(on.Point, grille.Corner(UnscrewPlan.At(share).Screw, side), 0.8f);
                if (t < begun) return;
                share = Mathf.Min(1f, (t - begun) / hold);
                a.Share = share;
                a.Act = new HandAct(HandJob.Screws, false, UseKind.VentGrille, 0, UnscrewPlan.StepsAt(share));
                var stand = UnscrewPlan.Stand(share, true, grille.ScrewsBefore(side));
                var spot = on.Point + on.Normal * stand.y - Vector3.Cross(Vector3.up, on.Normal) * stand.x;
                spot.y = 0f;
                there |= (spot - a.At).magnitude < 0.25f;
                a.Walk(spot, there ? Tuning.Player.HandWork.QuickStepSpeed : Tuning.Player.HandWork.StepSpeed, there ? 10f : 5f);
                a.Pose = UnscrewPlan.Kneels(share) ? BodyPose.Kneel : there && a.Speed < 0.35f ? BodyPose.Work : BodyPose.None;
            };
        }

        /// <summary>A kiosk's map: walked up to from a little aside, the floors flipped by a finger on its screen — on by two, back by one —, read with the arms down.</summary>
        static System.Action<float> Kiosk(Actor a, List<GameObject> set, Material wall)
        {
            var go = Load("Props/Terminal");
            set.Add(go);
            Box(set, wall, new Vector3(-2.5f, 0f, -0.8f), new Vector3(2.5f, 2.8f, -0.55f));
            var terminal = go.GetComponent<SecurityTerminal>();
            terminal.Configure(0, TerminalKind.Map, kiosk: true);
            terminal.Light(3);
            a.Thing = a.Screens = terminal;
            a.At = new Vector3(-0.35f, 0f, 1.15f);
            a.Yaw = 180f;
            a.LookAt = terminal.WorkedAt.position;
            var spot = terminal.WorkedAt.position + Vector3.forward * HandWorkRules.BeforeScreen;
            spot.y = 0f;
            return t =>
            {
                a.Speed = 0f;
                if (t < 0.4f || t > 6.6f) { a.Act = default; return; }
                a.Walk(spot, Tuning.Player.HandWork.StepSpeed);
                a.Act = Flipped(t);
            };
        }

        /// <summary>The floors of a map flipped: on, on again soon after, and back.</summary>
        static HandAct Flipped(float t) => new(HandJob.Keys, t > 5f, default, 0, t > 5f ? 3 : t > 3.6f ? 2 : t > 3f ? 1 : 0);

        /// <summary>
        /// The console typed at: in its chair, which stands as the furnisher leaves one at a desk — out from it, a little aside and turned — or, <paramref name="seated"/> false, standing before it;
        /// <paramref name="map"/>: a map read there, its floors flipped.
        /// </summary>
        static System.Action<float> Console(Actor a, List<GameObject> set, Material wall, bool seated, int monitors, bool map = false)
        {
            var go = Load("Props/Terminal");
            set.Add(go);
            Box(set, wall, new Vector3(-2.5f, 0f, -0.8f), new Vector3(2.5f, 2.8f, -0.55f));
            var terminal = go.GetComponent<SecurityTerminal>();
            terminal.Configure(0, map ? TerminalKind.Map : TerminalKind.Hacking);
            terminal.Light(monitors);
            a.Thing = a.Screens = terminal;
            a.At = new Vector3(-0.1f, 0f, 1.25f);
            a.Yaw = 180f;
            var spot = terminal.Keyboard.position + Vector3.forward * HandWorkRules.BeforeKeys;
            spot.y = 0f;
            a.LookAt = new Vector3(0f, 1.05f, -0.15f);
            DeskChair chair = null;
            DeskWay way = default;
            var stood = new Vector3(-0.45f, 0f, 1.35f);
            if (seated)
            {
                a.At = stood;
                var chairGo = Load("Props/OperatorChair");
                set.Add(chairGo);
                chairGo.transform.SetPositionAndRotation(new Vector3(0.12f, 0f, 0.78f), Quaternion.Euler(0f, 168f, 0f));
                chair = chairGo.GetComponent<DeskChair>();
                chair.StandAt(0, new PropPlacement { Kind = PropKind.Terminal });
                var facing = chair.Facing * Vector3.forward;
                way = new DeskWay(stood, chair.Seat, facing, chair.SeatUp, DeskSeatRules.SideOf(stood, chair.Seat, facing));
            }
            const float begun = 0.4f;
            float up = map ? 5.8f : 4.6f;
            float along = 0f, pace = 0f;
            return t =>
            {
                a.Speed = 0f;
                if (t < begun) return;
                bool back = chair != null && t > up;
                if (chair != null)
                {
                    var was = a.At;
                    along = DeskSeatRules.Along(along, ref pace, back, way.Whole, Dt);
                    a.At = way.At(along);
                    bool sits = way.Sits(along, back);
                    a.Speed = sits ? 0f : (a.At - was).magnitude / Dt;
                    a.Pose = sits ? BodyPose.Sit : BodyPose.None;
                    a.Sink = Mathf.MoveTowards(a.Sink, sits ? PlayerUseActions.ModelUnderSeat - chair.SeatTop : 0f, 0.35f / DeskSeatRules.SitTime * Dt);
                    if (sits) chair.Carry(a.At);
                }
                else
                {
                    a.Walk(spot, Tuning.Player.HandWork.StepSpeed);
                    a.Pose = (spot - a.At).magnitude > 0.25f ? BodyPose.None : BodyPose.Terminal;
                }
                a.Act = back ? default : map ? Flipped(t) : new HandAct(HandJob.Keys, false, default, 0, t > 2.6f ? 1 : 0);
            };
        }

        static (GameObject go, SafeBox box) SafeOnFloor(List<GameObject> set, Material wall)
        {
            var go = Load("Props/Safe");
            set.Add(go);
            Box(set, wall, new Vector3(-2.5f, 0f, -0.8f), new Vector3(2.5f, 2.8f, -0.5f));
            return (go, go.GetComponent<SafeBox>());
        }

        static System.Action<float> Code(Actor a, List<GameObject> set, Material wall, bool crouched)
        {
            var (_, box) = SafeOnFloor(set, wall);
            box.SetCode(CodeAlphabet.Digits, 4271);
            var keys = box.CodePad.GetComponentsInChildren<SafeKey>(true).OrderBy(k => k.Key).ToArray();
            var typed = new[] { 4, 2, 7, 1, CodeLock.Enter };
            var middle = keys[4].Point;
            a.At = new Vector3(middle.x - 0.05f, 0f, middle.z + 0.62f);
            a.Yaw = 180f;
            a.Crouch = crouched;
            int at = 0;
            float next = 0.9f, told = -1f, sent = -1f;
            return t =>
            {
                if (t > next || at > 0) a.Walk(a.QuickSpot(HandJob.Press, false, keys[typed[Mathf.Min(at, typed.Length - 1)]].Point), a.StepPace, 10f);
                else a.Speed = 0f;
                var key = keys[typed[Mathf.Min(at, typed.Length - 1)]];
                a.LookAt = key.Point;
                a.Thing = key;
                bool left = false;
                if (at >= typed.Length) { if (t > next + 0.3f) { a.Act = default; a.Crouch = false; } return; }
                if (told < 0f && t > 0.5f) a.Act = new HandAct(HandJob.Ready, left, UseKind.SafeKey, key.Key, 0);
                if (told < 0f && t >= next)
                {
                    told = t;
                    a.Act = new HandAct(HandJob.Press, left, UseKind.SafeKey, key.Key, 1 + at);
                    a.Rig.Work.Play(a.Act, key);
                    sent = t + HandWorkRules.SendAfter(HandJob.Press, a.Rig.Work.ReachTime, false, Tuning.Player.HandWork);
                    Debug.Log($"[Work] code: key {key.Key}, the finger there in {a.Rig.Work.ReachTime:0.00} s, typed after {sent - t:0.00} s");
                }
                if (told >= 0f && t > told + a.Rig.Work.ReachTime + HandContact.TapTime)
                {
                    told = -1f;
                    at++;
                    next = t + 0.12f;
                    foreach (var k in keys) k.HandWorks(0, 0f); // (no frames pass for a cap's spring here)
                }
            };
        }

        static System.Action<float> Dial(Actor a, List<GameObject> set, Material wall)
        {
            var (_, box) = SafeOnFloor(set, wall);
            box.Configure(0, 7); // (its dial's parts found)
            a.At = new Vector3(box.KnobPoint.x - 0.05f, 0f, box.KnobPoint.z + 0.6f);
            a.Yaw = 180f;
            a.Crouch = true;
            return t =>
            {
                a.LookAt = box.KnobPoint;
                bool holds = t is > 0.6f and < 4f;
                a.Speed = 0f;
                if (t is > 0.6f and < 2.6f) a.Walk(a.QuickSpot(HandJob.Press, false, box.KnobPoint), a.StepPace, 10f);
                float turn = Mathf.Repeat(Mathf.Sin(Mathf.Max(0f, t - 1.2f) * 1.6f) * 0.28f, 1f);
                box.TurnDial(turn);
                box.PoseDial(1f); // (no frames pass for it here)
                if (holds) a.Rig.Controls.HoldDial(box.KnobPoint, box.Outward, box.DialRadius, turn);
            };
        }

        /// <summary>A charging room's power dial: up to it, down before it, turned a little one way and all the way the other.</summary>
        static System.Action<float> Power(Actor a, List<GameObject> set, Material wall)
        {
            var go = Load("Props/Terminal");
            set.Add(go);
            Box(set, wall, new Vector3(-2.5f, 0f, -0.8f), new Vector3(2.5f, 2.8f, -0.55f));
            var terminal = go.GetComponent<SecurityTerminal>();
            terminal.Configure(0, TerminalKind.Overload);
            terminal.Light(1);
            terminal.PoseDial(Dt);
            a.Thing = a.Screens = terminal;
            a.At = new Vector3(-0.3f, 0f, 1.3f);
            a.Yaw = 180f;
            a.LookAt = new Vector3(0f, 1f, 0.1f);
            var spot = terminal.KnobPoint + terminal.KnobOutward * HandWorkRules.BeforeKnob;
            spot.y = 0f;
            int turned = ChargePower.Default;
            return t =>
            {
                a.Speed = 0f;
                a.Act = t is < 0.4f or > 8.4f ? default : new HandAct(HandJob.Keys, false, default, 0, 0);
                bool there = a.Act.Job != HandJob.None && a.Walk(spot, Tuning.Player.HandWork.StepSpeed);
                a.Crouch = a.Act.Job != HandJob.None && (there || (spot - a.At).magnitude < 0.25f);
                int level = t < 4f ? ChargePower.Default : t < 4.2f ? ChargePower.Default + 1 : t < 5.8f ? ChargePower.Default + 2 : 2;
                if (level != turned) terminal.PreviewLevel(turned = level);
                terminal.PoseDial(Dt); // (no frames pass for it here)
            };
        }

        /// <summary>
        /// A piece of furniture knocked open (<see cref="HitRules"/>): walked up to from a step away and a little aside, struck,
        /// its doors and drawers flying open as the blow lands, and the body getting over it.
        /// </summary>
        static System.Action<float> Hit(Actor a, List<GameObject> set, Material wall, string prop, HitMove move, bool left = false, float hung = 0f)
        {
            var go = Load("Props/" + prop);
            set.Add(go);
            go.transform.position = Vector3.up * hung;
            Box(set, wall, new Vector3(-2.5f, 0f, -0.8f), new Vector3(2.5f, 2.8f, -0.45f));
            var storage = go.GetComponent<Storage>();
            storage.Configure(0);
            a.At = new Vector3(0.12f, 0f, 1.15f);
            a.Yaw = 180f;
            a.Thing = storage;
            Physics.SyncTransforms(); // (its top is felt for)
            var piece = storage.PieceFor(a.At, out var on);
            Debug.Log($"[Work] hit {prop}: fronts from {piece.Low:0.00} to {piece.High:0.00} m, its top {piece.Top:0.00}, {move} {(HitRules.Fits(move, piece) ? "fits" : "does not fit")}, lands at {HitRules.Height(move, piece):0.00}");
            var spot = on.Point + on.Normal * HitRules.Before(move);
            spot.y = 0f;
            var s = Tuning.Player.FurnitureHit;
            const float begun = 0.5f;
            return t =>
            {
                a.LookAt = on.Point + Vector3.up * Mathf.Lerp(HitRules.Height(move, piece), 1.3f, 0.35f);
                storage.StandFlung(t - begun - s.HoldTime);
                if (t < begun || t > begun + s.HoldTime + s.RecoverTime) { (a.Act, a.Pose, a.Speed) = (default, BodyPose.None, 0f); return; }
                a.Act = new HandAct(HandJob.Hit, left, UseKind.FurnitureHit, 0, HitRules.Count(move, 0));
                if (t < begun + s.HoldTime) a.Walk(spot, 1.8f, 9f);
                else a.Speed = 0f;
                if ((spot - a.At).magnitude < 0.15f) a.Pose = BodyPose.Hit;
            };
        }

        /// <summary>
        /// A thing used with one press, as the game's player has it: a step up to it (or out of its way), the hand there, the
        /// thing moving under it — <paramref name="pose"/>, 0…1 of its way in <paramref name="seconds"/> — and let go;
        /// <paramref name="shut"/>: it stands open and is shut.
        /// </summary>
        static System.Action<float> Used(Actor a, Component on, IHandThing thing, Vector3 from, float seconds, System.Action<float> pose, bool shut = false, bool rightHolds = false)
        {
            const float begun = 0.5f;
            float start = shut ? 1f : 0f, open = start, wait = 0f, used = -1f, usedOpen = 0f;
            pose(start);
            a.Thing = on;
            a.At = from;
            var job = thing.HandFor(from, false, out int side);
            var spot = from;
            bool over = false;
            return t =>
            {
                var place = thing.HandOn(job, side).Point;
                a.LookAt = Vector3.Lerp(place, new Vector3(place.x, from.y + 1.35f, place.z), over ? 0.7f : 0.15f);
                if (t >= begun && a.Act.Job == HandJob.None && !over)
                {
                    usedOpen = thing.OpenShare;
                    a.Act = new HandAct(job, HandWorkRules.Left(rightHolds, a.Go.transform.InverseTransformPoint(place).x, null), thing.Kind, thing.Index, 1);
                    a.Rig.Work.Play(a.Act, on);
                    var step = a.Rig.Reach.ArmNow(a.Act.Left, out var shoulder, out _) ? HandThings.StepUp(thing, job, side, a.Act.Left, a.At, shoulder, Tuning.Player.HandWork) : Vector3.zero;
                    wait = HandWorkRules.SendAfter(job, a.Rig.Work.ReachTime, false, Tuning.Player.HandWork, thing.WalksUp > 0f ? step.magnitude : 0f);
                    spot = a.At + step;
                    Debug.Log($"[Work] {on.name}: {job}, side {side}, at {place.y:0.00} m, a step of {(spot - a.At).magnitude:0.00} m, the hand there in {a.Rig.Work.ReachTime:0.00} s, used in {wait:0.00} s, {a.Rig.Work.Stretch:0.00} arms away");
                }
                if (used < 0f && t >= begun + wait) used = t;
                if (used >= 0f) pose(open = Mathf.MoveTowards(open, 1f - start, Dt / seconds));
                float touched = t - begun - a.Rig.Work.ReachTime, moved = Mathf.Max(Mathf.Abs(thing.OpenShare - usedOpen), Mathf.SmoothStep(0f, 1f, Mathf.Abs(open - start)));
                if (!over && used >= 0f && (job == HandJob.Press ? touched >= HandContact.TapTime
                    : shut && job == HandJob.Lever ? HandWorkRules.LetsGoShut(moved, t - used, Tuning.Player.HandWork)
                    : HandWorkRules.LetsGo(moved, t - used, touched, a.Rig.Work.Stretch, a.Rig.Work.Nears, Tuning.Player.HandWork)))
                {
                    over = true;
                    a.Act = default;
                    Debug.Log($"[Work] {on.name}: let go {t - used:0.00} s after it, {open:0.00} of its way, {a.Rig.Work.Stretch:0.00} arms away");
                }
                a.Walk(spot, a.StepPace, 10f);
            };
        }

        /// <summary>A drawer or a door of a piece of furniture: the highest of its kind, or the lowest (<paramref name="low"/>).</summary>
        static System.Action<float> Part(Actor a, List<GameObject> set, Material wall, string prop, bool drawer, bool low = false, bool shut = false)
        {
            var go = Load("Props/" + prop);
            set.Add(go);
            Box(set, wall, new Vector3(-2.5f, 0f, -0.8f), new Vector3(2.5f, 2.8f, -0.45f));
            var storage = go.GetComponent<Storage>();
            storage.Configure(0);
            var parts = Enumerable.Range(0, storage.PartCount).Where(p => storage.IsDrawer(p) == drawer).OrderBy(p => storage.ClosedMiddle(p).y).ToArray();
            int part = low ? parts[0] : parts[^1];
            var thing = storage.PartAt(part);
            var from = storage.ClosedMiddle(part) + storage.Front * (shut ? 1.05f : 0.85f);
            return Used(a, storage, thing, new Vector3(from.x + 0.1f, 0f, from.z), StorageMath.OpenSeconds, t => storage.StandPart(part, t), shut);
        }

        /// <summary>A thing's set turned about so that its place for the hand is over the middle of the stage, facing +Z.</summary>
        static void Centre(GameObject go, IHandThing thing, HandJob job, int side)
        {
            var way = Vector3.ProjectOnPlane(thing.HandOn(job, side).Normal, Vector3.up);
            if (way.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(way, Vector3.forward, Vector3.up), Vector3.up) * go.transform.rotation;
            var at = thing.HandOn(job, side).Point;
            go.transform.position -= new Vector3(at.x, 0f, at.z);
        }

        /// <summary>A door of the van by its outside handle.</summary>
        static System.Action<float> VanDoor(Actor a, List<GameObject> set, int which, bool shut = false)
        {
            var go = Load("Vehicles/Van");
            set.Add(go);
            var leaves = go.GetComponent<Car>().Doors.Where(d => d != null && d.Door == which).ToArray();
            var door = leaves[0];
            var face = door.Bars[0]; // (its face outside; the handle may be on the leaf beside it)
            door.HandFor(face.On.position + face.Face * 0.8f, false, out int side);
            Centre(go, door, HandJob.Lever, side);
            return Used(a, door, door, new Vector3(0.15f, 0f, shut ? 1.3f : 0.8f), door.Swing, t => { foreach (var d in leaves) d.Pose(t); }, shut);
        }

        /// <summary>The floor hatch's lid lifted by its bar.</summary>
        static System.Action<float> HatchLid(Actor a, List<GameObject> set)
        {
            var go = Load("Level/ShaftHatch");
            set.Add(go);
            var hatch = go.GetComponent<ShaftHatch>();
            Centre(go, hatch, HandJob.Lever, 0);
            var rest = hatch.Lid.localRotation;
            return Used(a, hatch, hatch, new Vector3(0.1f, 0f, 0.7f), ShaftHatch.SwingTime, t => hatch.Lid.localRotation = rest * Quaternion.Euler(ShaftHatch.OpenAngle * Mathf.SmoothStep(0f, 1f, t), 0f, 0f));
        }

        /// <summary>The vault's wheel hauled round with both hands.</summary>
        static System.Action<float> VaultWheel(Actor a, List<GameObject> set)
        {
            var go = Load("Level/VaultDoor");
            set.Add(go);
            var handle = go.GetComponentInChildren<VaultHandle>();
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // (its corridor's side to +Z)
            return Used(a, handle, handle, new Vector3(0f, 0f, 1.1f), AutoDoor.VaultSpinTime, handle.Door.StandWheel);
        }

        /// <summary>The sewer gate's lever pulled down.</summary>
        static System.Action<float> SewerLever(Actor a, List<GameObject> set)
        {
            var go = Load("Level/Sewer/Gate");
            set.Add(go);
            var lever = go.GetComponentInChildren<GateLever>();
            Centre(go, lever, lever.HandFor(lever.Point + lever.transform.forward, false, out int side), side);
            var handle = lever.Gate.Handle;
            var rest = handle.localRotation;
            return Used(a, lever, lever, new Vector3(0.1f, 0f, 0.8f), 0.4f, t => handle.localRotation = rest * Quaternion.Euler(70f * Mathf.SmoothStep(0f, 1f, t), 0f, 0f));
        }

        /// <summary>A light switch by the door pressed.</summary>
        static System.Action<float> Switch(Actor a, List<GameObject> set, Material wall)
        {
            var go = Load("Level/LightSwitch");
            set.Add(go);
            var lights = go.GetComponent<LightSwitch>();
            Centre(go, lights, HandJob.Press, 0);
            go.transform.position = new Vector3(go.transform.position.x, go.transform.position.y + 1.1f - lights.HandOn(HandJob.Press, 0).Point.y, go.transform.position.z);
            Box(set, wall, new Vector3(-2.5f, 0f, -0.3f), new Vector3(2.5f, 2.8f, -0.02f));
            return Used(a, lights, lights, new Vector3(0.25f, 0f, 0.95f), 0.1f, _ => { });
        }

        /// <summary>A ceiling grate's lid let down by the palm, off a chest-high piece under it, the right hand busy with its screwdriver.</summary>
        static System.Action<float> CeilingGrate(Actor a, List<GameObject> set, Material wall)
        {
            const float ceiling = 2.8f, stand = 0.9f;
            var go = Load("Level/VentGrate");
            set.Add(go);
            go.transform.position = Vector3.up * ceiling;
            var grate = go.GetComponent<VentGrate>();
            Box(set, wall, new Vector3(-0.45f, 0f, -0.45f), new Vector3(0.45f, stand, 0.45f));
            return Used(a, grate, grate, new Vector3(0f, stand, 0.1f), 1f / 3f, t => grate.Lid.localRotation = Quaternion.Euler(t * 85f, 0f, 0f), rightHolds: true);
        }

        [MenuItem("Stealth/Human Work Films")]
        public static void Render()
        {
            var only = System.Environment.GetEnvironmentVariable("ONLY");
            var whoOnly = System.Environment.GetEnvironmentVariable("WHO");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poses", "_work");
            foreach (var (intensity, turn, soft) in new[] { (1.15f, new Vector3(50f, 215f, 0f), true), (0.5f, new Vector3(35f, 25f, 0f), false) })
            {
                var sun = new GameObject("Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = intensity;
                sun.shadows = soft ? LightShadows.Soft : LightShadows.None;
                sun.transform.rotation = Quaternion.Euler(turn);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.46f);
            Material Paint(Color c) => new(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            Material plaster = Paint(new Color(0.62f, 0.6f, 0.55f)), lino = Paint(new Color(0.42f, 0.4f, 0.37f));
            lino.SetFloat("_Smoothness", 0.1f);
            plaster.SetFloat("_Smoothness", 0.05f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.GetComponent<Renderer>().sharedMaterial = lino;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.nearClipPlane = player.Camera.nearClipPlane;
            cam.cullingMask = ~(1 << Hidden);
            var big = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var small = new RenderTexture(W / 2, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(W, H * 2, TextureFormat.RGBA32, false); // (as the film's encoder takes it)
            var scenes = new[]
            {
                new Scene { Name = "door", Seconds = 2.8f, Make = (a, s) => Door(a, s, plaster, false), Mate = (new Vector3(2.1f, 1.65f, -2.1f), new Vector3(0f, 1.05f, -0.2f)), Close = (new Vector3(0.75f, 1.35f, -0.75f), new Vector3(0.2f, 1f, -0.05f)) },
                new Scene { Name = "door_pull", Seconds = 3f, Make = (a, s) => Door(a, s, plaster, true), Mate = (new Vector3(-1.6f, 1.65f, 2.5f), new Vector3(0.1f, 1.05f, 0.3f)), Close = (new Vector3(-0.35f, 1.35f, 0.75f), new Vector3(0.2f, 1f, 0.15f)) },
                new Scene { Name = "door_shut", Seconds = 3f, Make = (a, s) => Shut(a, s, plaster, false), Mate = (new Vector3(2.1f, 1.65f, -2.1f), new Vector3(0f, 1.05f, -0.1f)), Close = (new Vector3(0.95f, 1.45f, -0.75f), new Vector3(0f, 1.05f, 0.1f)) },
                new Scene { Name = "door_shut_ahead", Seconds = 3f, Make = (a, s) => Shut(a, s, plaster, true), Mate = (new Vector3(2.3f, 1.7f, 2.3f), new Vector3(0f, 1.05f, 0.4f)), Close = (new Vector3(1.3f, 1.5f, 1.1f), new Vector3(0f, 1.05f, 0.4f)) },
                new Scene { Name = "grille", Seconds = 5.6f, Make = (a, s) => Grille(a, s, plaster, 0), Mate = (new Vector3(-1.9f, 1.55f, 1.9f), new Vector3(0f, 0.85f, 0.35f)), Close = (new Vector3(-1.05f, 1.35f, 0.85f), new Vector3(0f, 0.9f, 0.15f)) },
                new Scene { Name = "grille_back", Seconds = 5.6f, Make = (a, s) => Grille(a, s, plaster, 1), Mate = (new Vector3(1.9f, 1.55f, -1.9f), new Vector3(0f, 0.85f, -0.35f)), Close = (new Vector3(1.05f, 1.35f, -0.85f), new Vector3(0f, 0.9f, -0.15f)) },
                new Scene { Name = "console", Seconds = 6f, Make = (a, s) => Console(a, s, plaster, true, 3), Mate = (new Vector3(-1.7f, 1.7f, 1.9f), new Vector3(0.1f, 0.95f, 0.3f)), Close = (new Vector3(-0.75f, 1.3f, 0.12f), new Vector3(0.05f, 0.8f, 0.32f)) },
                new Scene { Name = "map", Seconds = 7.2f, Make = (a, s) => Console(a, s, plaster, true, 3, map: true), Mate = (new Vector3(-1.7f, 1.7f, 1.9f), new Vector3(0.1f, 0.95f, 0.3f)), Close = (new Vector3(-0.75f, 1.3f, 0.12f), new Vector3(0.05f, 0.8f, 0.32f)) },
                new Scene { Name = "map_kiosk", Seconds = 7.4f, Make = (a, s) => Kiosk(a, s, plaster), Mate = (new Vector3(-1.5f, 1.7f, 1.5f), new Vector3(0f, 1.1f, 0.3f)), Close = (new Vector3(-0.75f, 1.65f, 0.4f), new Vector3(0.05f, 1.2f, 0.15f)) },
                new Scene { Name = "console_six", Seconds = 6f, Make = (a, s) => Console(a, s, plaster, true, 6), Mate = (new Vector3(-1.75f, 0.85f, 0.65f), new Vector3(0.1f, 0.8f, 0.45f)), Close = (new Vector3(1.05f, 1.45f, 0.95f), new Vector3(0.05f, 0.8f, 0.35f)) },
                new Scene { Name = "console_one", Seconds = 6f, Make = (a, s) => Console(a, s, plaster, true, 1), Mate = (new Vector3(-1.7f, 1.7f, 1.9f), new Vector3(0.1f, 0.95f, 0.3f)), Close = (new Vector3(-0.75f, 1.3f, 0.12f), new Vector3(0.05f, 0.8f, 0.32f)) },
                new Scene { Name = "console_six_stand", Seconds = 3f, Make = (a, s) => Console(a, s, plaster, false, 6), Mate = (new Vector3(-1.7f, 1.7f, 1.9f), new Vector3(0.1f, 0.95f, 0.3f)), Close = (new Vector3(-0.75f, 1.3f, 0.12f), new Vector3(0.05f, 0.8f, 0.32f)) },
                new Scene { Name = "console_stand", Seconds = 4.6f, Make = (a, s) => Console(a, s, plaster, false, 3), Mate = (new Vector3(-1.7f, 1.7f, 1.9f), new Vector3(0.1f, 0.95f, 0.3f)), Close = (new Vector3(-0.75f, 1.3f, 0.12f), new Vector3(0.05f, 0.8f, 0.32f)) },
                new Scene { Name = "code", Seconds = 5f, Make = (a, s) => Code(a, s, plaster, true), Mate = (new Vector3(-1.5f, 1.3f, 1.5f), new Vector3(0f, 0.65f, 0.45f)), Close = (new Vector3(0.5f, 0.9f, 0.72f), new Vector3(-0.04f, 0.6f, 0.36f)) },
                new Scene { Name = "code_stand", Seconds = 5f, Make = (a, s) => Code(a, s, plaster, false), Mate = (new Vector3(-1.7f, 1.5f, 1.8f), new Vector3(0f, 0.8f, 0.45f)), Close = (new Vector3(0.5f, 0.9f, 0.72f), new Vector3(-0.04f, 0.6f, 0.36f)) },
                new Scene { Name = "dial", Seconds = 4.8f, Make = (a, s) => Dial(a, s, plaster), Mate = (new Vector3(-1.5f, 1.3f, 1.5f), new Vector3(0f, 0.65f, 0.45f)), Close = (new Vector3(0.5f, 0.9f, 0.72f), new Vector3(-0.04f, 0.6f, 0.36f)) },
                new Scene { Name = "power", Seconds = 9f, Make = (a, s) => Power(a, s, plaster), Mate = (new Vector3(-1.6f, 1.45f, 1.7f), new Vector3(0f, 0.8f, 0.4f)), Close = (new Vector3(0.62f, 1.1f, 0.85f), new Vector3(-0.02f, 0.72f, 0.3f)) },
            };
            (Vector3, Vector3) hitMate = (new Vector3(-2.1f, 1.6f, 1.9f), new Vector3(0f, 0.95f, 0.45f)), hitClose = (new Vector3(2.2f, 1.35f, 0.7f), new Vector3(0f, 0.95f, 0.5f));
            scenes = scenes.Concat(new[]
            {
                new Scene { Name = "hit_fist", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "FilePedestal", HitMove.Fist), Mate = hitMate, Close = hitClose },
                new Scene { Name = "hit_fist_high", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "FilingCabinet", HitMove.Fist), Mate = hitMate, Close = hitClose },
                new Scene { Name = "hit_kick", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "Cabinet", HitMove.Kick), Mate = hitMate, Close = hitClose },
                new Scene { Name = "hit_kick_left", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "Dresser", HitMove.Kick, left: true), Mate = hitMate, Close = hitClose },
                new Scene { Name = "hit_hip", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "KitchenCounter", HitMove.Hip), Mate = hitMate, Close = hitClose },
                new Scene { Name = "hit_head", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "Lockers", HitMove.Head), Mate = hitMate, Close = hitClose },
                new Scene { Name = "hit_slap", Seconds = 3f, Make = (a, s) => Hit(a, s, plaster, "WallCabinet", HitMove.Slap), Mate = hitMate, Close = hitClose },
            }).ToArray();
            // (things used with one press: the hand's place is over the middle of the stage, the person before it at +Z)
            (Vector3, Vector3) useMate = (new Vector3(-2f, 1.6f, 1.9f), new Vector3(0f, 0.95f, 0.35f));
            (Vector3, Vector3) At(float high) => (new Vector3(0.95f, high + 0.35f, 0.75f), new Vector3(0f, high, 0.12f));
            scenes = scenes.Concat(new[]
            {
                new Scene { Name = "drawer", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "FilingCabinet", true), Mate = hitMate, Close = (new Vector3(1.05f, 1.5f, 0.85f), new Vector3(0f, 1.1f, 0.4f)) },
                new Scene { Name = "drawer_low", Seconds = 3f, Make = (a, s) => Part(a, s, plaster, "FilingCabinet", true, low: true), Mate = hitMate, Close = (new Vector3(1.15f, 0.8f, 0.9f), new Vector3(0f, 0.35f, 0.4f)) },
                new Scene { Name = "drawer_shut", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "FilingCabinet", true, shut: true), Mate = hitMate, Close = (new Vector3(1.05f, 1.5f, 0.85f), new Vector3(0f, 1.1f, 0.4f)) },
                new Scene { Name = "cupboard", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "Lockers", false), Mate = hitMate, Close = (new Vector3(1.05f, 1.6f, 0.9f), new Vector3(0f, 1.15f, 0.35f)) },
                new Scene { Name = "cupboard_shut", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "Lockers", false, shut: true), Mate = hitMate, Close = (new Vector3(1.05f, 1.6f, 0.9f), new Vector3(0f, 1.15f, 0.35f)) },
                new Scene { Name = "sink", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "KitchenSink", false), Mate = hitMate, Close = (new Vector3(1.05f, 1.1f, 0.9f), new Vector3(0f, 0.6f, 0.35f)) },
                new Scene { Name = "washer", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "WashingMachine", false), Mate = hitMate, Close = (new Vector3(1.05f, 1.1f, 0.9f), new Vector3(0f, 0.55f, 0.35f)) },
                new Scene { Name = "wall_open", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "WallCabinet", false), Mate = hitMate, Close = (new Vector3(1.05f, 1.9f, 0.9f), new Vector3(0f, 1.55f, 0.2f)) },
                new Scene { Name = "wall_shut", Seconds = 2.6f, Make = (a, s) => Part(a, s, plaster, "WallCabinet", false, shut: true), Mate = hitMate, Close = (new Vector3(1.05f, 1.9f, 0.9f), new Vector3(0f, 1.55f, 0.2f)) },
                new Scene { Name = "door_slide", Seconds = 2.8f, Make = (a, s) => Door(a, s, plaster, false, "AutoDoor"), Mate = (new Vector3(2.1f, 1.65f, -2.1f), new Vector3(0f, 1.05f, -0.2f)), Close = (new Vector3(0.75f, 1.35f, -0.75f), new Vector3(0f, 1f, -0.05f)) },
                new Scene { Name = "door_street", Seconds = 2.8f, Make = (a, s) => Door(a, s, plaster, false, "ExteriorDoor"), Mate = (new Vector3(2.1f, 1.65f, -2.1f), new Vector3(0f, 1.05f, -0.2f)), Close = (new Vector3(0.75f, 1.35f, -0.75f), new Vector3(0.2f, 1f, -0.05f)) },
                new Scene { Name = "van_cab", Seconds = 3f, Make = (a, s) => VanDoor(a, s, CarDoors.Driver), Mate = (new Vector3(-2.4f, 1.7f, 2.4f), new Vector3(0f, 1f, 0.4f)), Close = At(1.05f) },
                new Scene { Name = "van_slide", Seconds = 3f, Make = (a, s) => VanDoor(a, s, CarDoors.Slide), Mate = (new Vector3(-2.4f, 1.7f, 2.4f), new Vector3(0f, 1f, 0.4f)), Close = At(1.05f) },
                new Scene { Name = "van_rear", Seconds = 3f, Make = (a, s) => VanDoor(a, s, CarDoors.Rear), Mate = (new Vector3(-2.4f, 1.7f, 2.4f), new Vector3(0f, 1f, 0.4f)), Close = At(1.05f) },
                new Scene { Name = "hatch", Seconds = 3f, Make = (a, s) => HatchLid(a, s), Mate = (new Vector3(-2f, 1.4f, 1.8f), new Vector3(0f, 0.6f, 0.2f)), Close = (new Vector3(1.1f, 0.8f, 0.7f), new Vector3(0f, 0.15f, 0f)) },
                new Scene { Name = "vault", Seconds = 3.4f, Make = (a, s) => VaultWheel(a, s), Mate = useMate, Close = At(1.15f) },
                new Scene { Name = "gate_lever", Seconds = 2.6f, Make = (a, s) => SewerLever(a, s), Mate = useMate, Close = At(1.2f) },
                new Scene { Name = "switch", Seconds = 2.4f, Make = (a, s) => Switch(a, s, plaster), Mate = useMate, Close = At(1.1f) },
                new Scene { Name = "grate", Seconds = 2.8f, Make = (a, s) => CeilingGrate(a, s, plaster), Mate = (new Vector3(-2.2f, 2.1f, 2f), new Vector3(0f, 2f, 0.1f)), Close = (new Vector3(1f, 2.3f, 0.9f), new Vector3(0f, 2.6f, 0.1f)) },
            }).ToArray();
            cam.targetTexture = big;
            cam.Render();
            cam.Render(); // (the first renders light the floor wrong)
            foreach (var prefab in styles.PlayerHumans.Where(h => h != null))
            {
                string who = prefab.name.Replace("HumanRig_", "").ToLowerInvariant();
                if (who != (string.IsNullOrEmpty(whoOnly) ? "backend" : whoOnly)) continue;
                var dept = (Department)System.Array.IndexOf(styles.PlayerHumans, prefab);
                foreach (var scene in scenes)
                {
                    if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(scene.Name)) continue;
                    // twice on one spot, in step: as its owner has the body, and as its teammates do (each its own set, one of them shown at a time)
                    var cast = new (Actor a, List<GameObject> set, System.Action<float> direct)[2];
                    for (int i = 0; i < 2; i++)
                    {
                        var go = Object.Instantiate(prefab);
                        var a = new Actor { Go = go, Rig = go.GetComponent<HumanRig>(), Head = new GameObject("Head").transform, Others = i == 1 };
                        if (go.TryGetComponent<HumanWardrobe>(out var wardrobe)) wardrobe.Dress(styles.OutfitFor((int)dept), styles.Wardrobe);
                        foreach (var item in (System.Environment.GetEnvironmentVariable("WEAR") ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries))
                            wardrobe.Wear(styles.Wardrobe.First(w => w.Item == item && w.Who == wardrobe.Who));
                        a.OwnFov = player.Camera.fieldOfView;
                        a.Rig.ApplyLook(a.Rig.PresetLook);
                        PlayerPaint.Paint(go.transform, (int)dept, dept);
                        foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            skin.updateWhenOffscreen = true;
                            skin.forceMatrixRecalculationPerRender = true;
                        }
                        a.Rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        a.Rig.Animator.Rebind();
                        a.Rig.Eyes = a.Others ? null : a.Head;
                        var set = new List<GameObject>();
                        cast[i] = (a, set, scene.Make(a, set));
                    }
                    string shots = Path.Combine(dir, $"{who}_{scene.Name}");
                    if (Directory.Exists(shots)) Directory.Delete(shots, true);
                    Directory.CreateDirectory(shots);
                    using var film = new MediaEncoder(shots + ".mp4", new VideoTrackAttributes { frameRate = new MediaRational(Mathf.RoundToInt(1f / Dt)), width = (uint)tex.width, height = (uint)tex.height, bitRateMode = VideoBitrateMode.High });
                    foreach (var (a, _, direct) in cast)
                    {
                        direct(0f);
                        a.Yaw = Mathf.Atan2(a.LookAt.x - a.At.x, a.LookAt.z - a.At.z) * Mathf.Rad2Deg;
                        for (float t = 0f; t < 1f; t += Dt) a.Frame(); // (standing before it, the take settled)
                    }
                    var (own, others) = (cast[0].a, cast[1].a);
                    for (int n = 0; n < Mathf.RoundToInt(scene.Seconds / Dt); n++)
                    {
                        foreach (var (a, _, direct) in cast)
                        {
                            direct(n * Dt);
                            if (a.Others) (a.At, a.Yaw, a.Speed) = (own.At, own.Yaw, own.Speed); // (where the owner stands)
                            a.Frame();
                            Say(a.Others ? "others" : "own", scene.Name, n, a);
                        }
                        Stage(cast[1], false);
                        Stage(cast[0], true);
                        Show(own.Go, own.Rig, own: true);
                        cam.fieldOfView = own.Fov;
                        cam.transform.SetPositionAndRotation(own.Head.position, own.Head.rotation);
                        Grab(cam, big, tex, 0, H);
                        Stage(cast[0], false);
                        Stage(cast[1], true);
                        Show(others.Go, others.Rig, own: false);
                        cam.fieldOfView = 42f;
                        cam.transform.position = scene.Mate.from;
                        cam.transform.LookAt(scene.Mate.at);
                        Grab(cam, small, tex, 0, 0);
                        cam.fieldOfView = 34f;
                        cam.transform.position = scene.Close.from;
                        cam.transform.LookAt(scene.Close.at);
                        Grab(cam, small, tex, W / 2, 0);
                        tex.Apply();
                        File.WriteAllBytes(Path.Combine(shots, $"f{n:000}.png"), tex.EncodeToPNG());
                        film.AddFrame(tex);
                    }
                    foreach (var (a, set, _) in cast)
                    {
                        foreach (var o in set) Object.DestroyImmediate(o);
                        Object.DestroyImmediate(a.Go);
                        Object.DestroyImmediate(a.Head.gameObject);
                    }
                }
            }
            Debug.Log($"[Work] films in {dir}");
        }

        /// <summary>The frame's numbers: the act, how far each hand is off where it is wanted, the tool's end off its screw, the elbows' and the wrists' bends (g: by the whole of the grip, held out to it or not).</summary>
        static void Say(string who, string scene, int n, Actor a)
        {
            var rig = a.Rig;
            rig.BindBones();
            string Off(bool left)
            {
                var hand = left ? rig.m_HandL : rig.HandR;
                var fore = left ? rig.m_ForearmL : rig.m_ForearmR;
                var upper = left ? rig.m_UpperArmL : rig.m_UpperArmR;
                float elbow = Vector3.Angle(fore.position - upper.position, hand.position - fore.position);
                var rest = rig.Forearms.FirstOrDefault(f => f.Bone == fore).HandRest;
                float wrist = Quaternion.Angle(fore.rotation * rest, hand.rotation);
                // (the hand as it is drawn, not its way: an arm too short for its place stops before it)
                var goal = rig.Reach.Goal(left, out _);
                float off = rig.Reach.Reaching(left) ? (hand.position - goal).magnitude : 0f;
                string at = rig.Reach.Reaching(left) ? $"{off * 1000f:0} mm" : "free";
                if (a.Screens != null) at += $" {rig.Work.StretchTo(left, a.Screens.Keyboard.position):0.00} arms";
                return $"{at} e{elbow:0} w{wrist:0} g{rig.Reach.GripBend(left):0}";
            }
            string tool = "";
            if (a.Anchor != null && rig.Tool.Weight > 0.99f) tool = $" tool {(a.Anchor.TransformPoint(rig.Tool.End) - rig.Tool.Point).magnitude * 1000f:0} mm {rig.Work.StretchTo(false, rig.Tool.Point):0.00} arms, held {(rig.HandR.position - a.Anchor.TransformPoint(rig.Hold.Wrist)).magnitude * 1000f:0} mm off";
            Debug.Log($"[WorkFrame] {who} {scene} {n * Dt:0.000} {a.Act.Job} L {Off(true)} | R {Off(false)}{tool} | eyes {a.Head.position.y:0.00} hips {rig.Hips.position.y:0.00} lean {rig.Reach.m_Leant:0} | view {Mathf.Abs(a.Head.position.z):0.00} m off the wall, {(a.Head.position - rig.EyesNow()).magnitude * 1000f:0} mm off the eyes, {a.Fov:0} wide, at {a.At.x:0.00} {a.At.z:0.00}");
        }

        /// <summary>The body as the others see it, or as its owner does (no head, the own skin).</summary>
        static void Show(GameObject go, HumanRig rig, bool own)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == rig.OwnSkin) r.enabled = own;
                else if (r == rig.Skin) { r.enabled = true; r.shadowCastingMode = own ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }
                else if (HumanMath.OnTheHead(r.name)) r.shadowCastingMode = own ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        /// <summary>One of the two on the stage, with its set: drawn or not (switched off they would lose their pose).</summary>
        static void Stage((Actor a, List<GameObject> set, System.Action<float> direct) cast, bool on)
        {
            void Layer(GameObject go)
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = on ? 0 : Hidden;
            }
            Layer(cast.a.Go);
            Layer(cast.a.Head.gameObject);
            foreach (var o in cast.set) Layer(o);
        }

        /// <summary>The layer of what the camera leaves out.</summary>
        const int Hidden = 31;

        static void Grab(Camera cam, RenderTexture rt, Texture2D tex, int x, int y)
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), x, y);
            RenderTexture.active = null;
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
