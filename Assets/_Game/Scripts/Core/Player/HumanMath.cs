using UnityEngine;

namespace Stealth.Player
{
    /// <summary>Rules of the rigged human (pure, unit tested).</summary>
    public static class HumanMath
    {
        /// <summary>The Climb take is one step of each hand and foot: this many metres of ladder (two rungs: <see cref="ClimbRules"/>).</summary>
        public const float ClimbCycle = 2f * ClimbRules.RungSpacing;

        /// <summary>How far the head tilts for a look pitch (degrees, + looks down): a share of it, clamped; none when lying.</summary>
        /// <summary>
        /// In a cocoon, the body's own space (metres for scale 1, +Z ahead, +X right): where a wrist of the arms crossed on
        /// the chest is (pure) — on the other side of the chest, a hand's width below the chest bone and before the chest's
        /// front, the left forearm over the right (they cross, not run through each other).
        /// </summary>
        public static Vector3 WrappedWrist(Vector3 chest, bool left) =>
            new(chest.x + (left ? WrappedWristSide : -WrappedWristSide), chest.y - WrappedArmsDrop + (left ? WrappedArmsCross : 0f), chest.z + WrappedWristAhead);

        /// <summary>Where the elbow of a crossed arm goes (pure): at its own side, low and a little ahead — tucked in.</summary>
        public static Vector3 WrappedElbow(Vector3 chest, bool left) =>
            new(chest.x + (left ? -WrappedElbowSide : WrappedElbowSide), chest.y - WrappedArmsDrop - 0.12f, chest.z + 0.06f);

        /// <summary>Where an ankle goes in a cocoon (pure): its own height, the other ankle beside it under the hips.</summary>
        public static Vector3 WrappedAnkle(Vector3 ankle, bool left) => new(left ? -WrappedAnkleSide : WrappedAnkleSide, ankle.y, 0f);

        /// <summary>The crossed arms (metres for scale 1): the wrist past the middle, below the chest bone, ahead of it; the left over the right.</summary>
        public const float WrappedWristSide = 0.09f, WrappedArmsDrop = 0.08f, WrappedWristAhead = 0.15f, WrappedArmsCross = 0.045f, WrappedElbowSide = 0.2f;
        /// <summary>Each ankle this far from the middle in a cocoon (the legs pressed together).</summary>
        public const float WrappedAnkleSide = 0.065f;
        /// <summary>How far a hanging body's feet droop, toes down, degrees (the cocoon narrows to a point under them).</summary>
        public const float WrappedToesDown = 55f;

        /// <summary>How long one heave of the struggle with a net is, seconds.</summary>
        public const float StrugglePeriod = 0.8f;
        /// <summary>How fast the limbs go into the struggle and out of it, 1/s.</summary>
        public const float StruggleReachRate = 5f;
        /// <summary>The chest's turn to and fro (degrees each way), its lean over the net and the heave of each pull, degrees.</summary>
        public const float StruggleTwistAngle = 14f, StruggleLean = 8f, StruggleHeave = 7f;

        /// <summary>
        /// How far the hands have dragged the net apart now (pure, 0 together .. 1 apart): a quick pull out and a slower
        /// gathering back, one each <see cref="StrugglePeriod"/>.
        /// </summary>
        public static float StrugglePull(float time)
        {
            float k = Mathf.Repeat(time / StrugglePeriod, 1f);
            // (clamped: Unity 7's SmoothStep(1, 0, 1) comes out a hair below 0)
            return Mathf.Clamp01(k < 0.35f ? Mathf.SmoothStep(0f, 1f, k / 0.35f) : Mathf.SmoothStep(1f, 0f, (k - 0.35f) / 0.65f));
        }

        /// <summary>The chest's turn now (pure, -1 .. 1): to one side with one heave, to the other with the next.</summary>
        public static float StruggleTwist(float time) => Mathf.Sin(Mathf.PI * time / StrugglePeriod);

        /// <summary>
        /// Where a wrist holds the net, from the eyes (the owner's: his view) or the head's bone (the others'), in the body's
        /// axes, metres for scale 1 (pure): before the face and below it, the hands apart by the pull - the left one on the
        /// left. Before the owner's eyes a little nearer and lower: his body hangs behind them, and he sees his hands at it.
        /// </summary>
        public static Vector3 StruggleWrist(bool left, float pull, bool ownEyes)
        {
            float side = (left ? -1f : 1f) * Mathf.Lerp(0.09f, 0.3f, pull);
            return ownEyes ? new Vector3(side, -0.17f - 0.04f * pull, 0.27f) : new Vector3(side, -0.16f - 0.05f * pull, 0.36f);
        }

        public static float HeadPitch(float lookPitch, float follow, bool downed) =>
            downed ? 0f : Mathf.Clamp(lookPitch * follow, -45f, 45f);

        /// <summary>
        /// How far the head turns off the body for the look's yaw (degrees, + to the right: the body held on the ladder or in
        /// a seat while the player looks round): all of it, within <see cref="MaxHeadYaw"/>; none lying, at a terminal or at
        /// work (the take moves the head there).
        /// </summary>
        public static float HeadYaw(float lookYaw, BodyPose pose, bool downed) =>
            downed || pose is BodyPose.Terminal or BodyPose.Work ? 0f : Mathf.Clamp(lookYaw, -MaxHeadYaw, MaxHeadYaw);

        /// <summary>The head's turn at most, degrees; the neck takes <see cref="NeckShare"/> of it, the head the rest.</summary>
        public const float MaxHeadYaw = 110f, NeckShare = 0.4f;

        /// <summary>
        /// How far the wrist is twisted on a dial, degrees (about the dial's axis out of the door): the dial's turn, but
        /// a wrist turns only so far — within ±<paramref name="span"/>/2 it follows the knob, then it lets go and takes a
        /// new hold (pure: every peer twists the same from the replicated turn).
        /// </summary>
        public static float DialRoll(float turn, float span = DialRollSpan) => Mathf.Repeat(-turn * 360f + span / 2f, span) - span / 2f;

        /// <summary>The wrist's twist on a dial between two holds, degrees.</summary>
        public const float DialRollSpan = 90f;
        /// <summary>...on a power dial, which stops at ±135° (<see cref="Level.ChargePower.Angle"/>): a little more, or the hand would let go for a new hold at the very stop.</summary>
        public const float PowerRollSpan = 96f;
        /// <summary>How fast the wrist goes back for a new hold of a dial, degrees a second.</summary>
        public const float DialRegrip = 700f;

        /// <summary>The speed the walk blend gets: none in a seat (riding in the car is not walking) or busy with the hands.</summary>
        public static float WalkSpeed(float speed, bool seated) => seated ? 0f : speed;

        /// <summary>What the body is busy with: a ladder first, then a terminal (in its chair or before it), then the hands at work (on its knees, if the work is low).</summary>
        public static BodyPose PoseOf(bool climbing, bool atTerminal, bool working, bool struggling = false, bool kneeling = false, bool sitting = false, bool hitting = false, bool pullingUp = false) =>
            climbing ? BodyPose.Ladder : pullingUp ? BodyPose.PullUp : struggling ? BodyPose.Struggle : hitting ? BodyPose.Hit : sitting ? BodyPose.Sit : atTerminal ? BodyPose.Terminal
            : kneeling ? BodyPose.Kneel : working ? BodyPose.Work : BodyPose.None;

        /// <summary>The pose the rig shows: lying or seated, the body is busy with nothing else.</summary>
        public static BodyPose Shown(BodyPose pose, bool downed, bool seated) => downed || seated ? BodyPose.None : pose;

        /// <summary>
        /// Where in the Climb take (0…1) the body is for its feet's height over the ladder's rung zero: the take is one step
        /// of each limb, <see cref="ClimbCycle"/> of ladder for a person of scale 1 — down the ladder it plays backwards,
        /// hanging still it stands.
        /// </summary>
        public static float ClimbShare(float feet, float size) => Mathf.Repeat(feet / (ClimbCycle * Mathf.Max(1e-3f, size)), 1f);

        /// <summary>How fast the hands and feet go to a ladder's rungs when the body takes it (and back when it lets go), per second.</summary>
        public const float LadderReachRate = 6f;
        /// <summary>A rung's radius, and how far past the rung's middle the ball of a foot stands on it, metres.</summary>
        public const float RungRadius = 0.018f, BallPastRung = 0.015f;

        /// <summary>
        /// How much of the look pitch the head follows in a pose: on a ladder the eyes go where the player looks; at a
        /// terminal and at work the take moves the head (the player's camera is on the terminal's screen, not in the head).
        /// </summary>
        public static float HeadShare(float follow, BodyPose pose) => pose is BodyPose.Terminal or BodyPose.Work or BodyPose.Struggle ? 0f : follow;

        /// <summary>
        /// The hand carries what it holds before the chest: holding something and free — not lying, not driving (the hands
        /// are on the wheel), not on a ladder or at a terminal (those takes have both hands busy; at work the left hand
        /// works, the right keeps its tool). Seated a passenger's (a newcomer's seat's, a bench's) hand still holds it.
        /// </summary>
        public static bool Carries(bool holding, bool downed, bool driving, BodyPose pose) =>
            holding && !downed && !driving && pose is BodyPose.None or BodyPose.Work or BodyPose.Kneel or BodyPose.Hit;

        /// <summary>
        /// Where a held thing's grip is in the carrying hand (palm up, the fingers folded over it): by the knuckles, a
        /// little over the palm — a long thing goes through the folded fingers there, a compact one rests on them.
        /// <paramref name="size"/>: the person's scale.
        /// </summary>
        /// <summary>
        /// Where the eyes are from the head bone (the skull's base) of a head facing the body's way: up and ahead, metres of
        /// a person of scale 1 — only where the eyeballs themselves are not known (<see cref="HumanRig.EyesNow"/>).
        /// </summary>
        public const float EyesUp = 0.1f, EyesAhead = 0.05f;
        /// <summary>The furthest a body is moved to bring its eyes to its owner's view, metres (a pose that leaves the camera far behind is left alone past it).</summary>
        public const float EyeReach = 0.8f;

        /// <summary>Where a body's eyes are from its head's bone, the head facing the body's way (pure): see <see cref="EyesUp"/>.</summary>
        public static Vector3 ViewFrom(Vector3 head, Vector3 forward, float size) =>
            head + Vector3.up * (EyesUp * size) + forward * (EyesAhead * size);

        /// <summary>
        /// How far behind its owner's eyes his own body goes on a ladder when the look goes straight down past the rungs
        /// (<see cref="LadderLookDown"/>), metres: with the neck under the camera the raised shoulders stood at both edges of
        /// the screen; how far behind them a seat's view is ahead of the sitting head (<see cref="SeatEyes"/>); how far
        /// behind a body on a ladder looking ahead stands.
        /// </summary>
        public const float LadderBack = 0.28f, OwnBackBusy = 0.2f, OwnBackLadder = 0.1f;

        /// <summary>
        /// How to move the owner's own body under his view <paramref name="view"/> (pure), its eyes now at
        /// <paramref name="eyes"/>. Standing (<paramref name="planted"/>) the view is in its eyes: the body is moved level
        /// only, its feet stay on the floor, and the view comes to the eyes' height instead (<see cref="HumanRig.EyeHeight"/>);
        /// on a ladder it is brought to the eyes' height too, a little behind them.
        /// </summary>
        public static Vector3 OwnShift(Vector3 view, Vector3 eyes, Vector3 forward, float size, bool planted, bool onLadder = false, float lookDown = 0f)
        {
            // (on a ladder the hands are on its rungs, an arm's length ahead: the body stays nearly under the eyes — but looking
            // down past them the camera stood between the raised shoulders, big grey shapes at both edges of the screen
            // (2026-12-04 play): the body slides back and down as the look goes down, the shoulders out of the view)
            float down = onLadder && !planted ? LadderLookDown(lookDown) : 0f;
            float back = planted ? 0f : onLadder ? Mathf.Lerp(OwnBackLadder, LadderBack, down) : OwnBackBusy;
            var shift = Vector3.ClampMagnitude(view - forward * (back * size) - eyes, EyeReach);
            if (planted) shift.y = 0f;
            else shift.y -= LadderDuck * down * size;
            return shift;
        }

        /// <summary>
        /// A crouching body's eyes over the floor, metres of a person of scale 1: under the crouch capsule's top
        /// (<c>PlayerController.CrouchHeight</c> 1.1 m) by the head over the eyes. The view crouches to it.
        /// </summary>
        public const float CrouchEyes = 0.95f;
        /// <summary>How fast a body goes into its crouch's depth (and out of it), per second.</summary>
        public const float CrouchFitRate = 4f;

        /// <summary>
        /// How far to lower a crouching body (pure): the crouch take stands taller than the crouch capsule, its eyes
        /// <paramref name="eyes"/> over the floor are brought down to <see cref="CrouchEyes"/>, the legs bending for it;
        /// <paramref name="fit"/> 0…1 how far into the crouch the body is (eased in: the take sinks along with it).
        /// </summary>
        public static float CrouchDrop(float eyes, float size, float fit) => Mathf.Max(0f, eyes - CrouchEyes * size) * fit * fit * fit;

        /// <summary>How far the own body on a ladder drops when the look is straight down, metres (at size 1).</summary>
        public const float LadderDuck = 0.14f;

        /// <summary>How much the look is down for the body on a ladder (pure): 0 to ~25° under the horizon, 1 from ~55°; <paramref name="lookDown"/> is −(the view's forward).y.</summary>
        public static float LadderLookDown(float lookDown) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.82f, lookDown));

        /// <summary>
        /// Where the owner's view is while he sits (pure): at his sitting head's eyes, <see cref="OwnBackBusy"/> ahead of where
        /// they would be (so he sees his chest and lap, not into his collar) — the body is not moved: it sits on the seat.
        /// </summary>
        /// <summary>How fast the seated view follows the head, 1/s: slow — it settles where the head sits, not where it breathes.</summary>
        public const float SeatEyeEase = 1.5f;

        public static Vector3 SeatEyes(Vector3 head, Vector3 forward, Vector3 up, float size) =>
            head + up * (EyesUp * size) + forward * ((EyesAhead + OwnBackBusy) * size);

        /// <summary>
        /// A part of the body its owner must not see from inside his own head (pure, by the renderer's name, "part.slot"):
        /// the eyeballs, the brows' hairs and what is worn on the head — hair, beard, a hat, glasses. They still cast their shadow. (The skin of
        /// the head is <see cref="HumanRig.Skin"/>: a shadow too, the hands are seen on <see cref="HumanRig.OwnSkin"/>.)
        /// </summary>
        public static bool OnTheHead(string renderer)
        {
            if (string.IsNullOrEmpty(renderer)) return false;
            if (renderer.StartsWith("Sclera", System.StringComparison.Ordinal) || renderer.StartsWith("Brows", System.StringComparison.Ordinal)) return true;
            int dot = renderer.LastIndexOf('.');
            string slot = dot >= 0 ? renderer.Substring(dot + 1) : "";
            return slot is "hair" or "beard" or "head" or "eyes";
        }

        /// <summary>
        /// Where the wrist goes for the fingers to close round the wheel's rim at <paramref name="rim"/>: the fist lies on the
        /// rim with the hand reaching forward over it (towards the wheel's face, down the column), so the wrist is
        /// <see cref="WheelWristBack"/> back towards the driver and <see cref="WheelWristOut"/> out from the hub — the rim
        /// in the palm, not under the wrist. Metres for the model's own size (<paramref name="size"/>: a person's height).
        /// </summary>
        public static Vector3 WheelWrist(Vector3 rim, Vector3 hub, Vector3 column, float size)
        {
            column = column.normalized;
            var outward = Vector3.ProjectOnPlane(rim - hub, column);
            outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector3.zero;
            return rim + (column * WheelWristBack + outward * WheelWristOut) * size;
        }

        /// <summary>
        /// The hollow of a closed fist (what a rim or a bar goes through): halfway between the knuckles' line (most of the
        /// way from the wrist to the middle finger's first joint) and that finger's last joint, curled in under it.
        /// </summary>
        public static Vector3 FistHollow(Vector3 wrist, Vector3 knuckle, Vector3 fingerTip) =>
            (Vector3.Lerp(wrist, knuckle, 0.9f) + fingerTip) * 0.5f;

        /// <summary>The wrist from the rim it holds: along the column towards the driver and out from the hub, metres.</summary>
        public const float WheelWristBack = 0.07f, WheelWristOut = 0.02f;

        /// <summary>How far to its side a passenger's foot (and its knee over it) stands in the car, metres: the Sit take spreads the legs wider than a seat.</summary>
        public const float KneesIn = 0.09f;

        /// <summary>The sideways place of a leg's joint in the body's frame, brought in to <paramref name="limit"/> at most (never out, never across) (pure).</summary>
        public static float DrawnIn(float side, float limit) => Mathf.Clamp(side, -limit, limit);

        /// <summary>The driver's foot: its sole tipped up this far on a pedal, and lying flat on the floor beside the clutch (degrees); his knees point this far to their sides (metres at three metres ahead and up), the left one out to here on the clutch, past the wheel's rim.</summary>
        public const float PedalPitch = 31f, RestPitch = 0f, DriverKnee = 0.16f, ClutchKnee = 1.4f;

        /// <summary>From a pedal pad's middle out to its ribs, as from the floor to the mat's, metres: the sole stands there.</summary>
        public const float PedalPad = 0.013f;

        /// <summary>How fast a driver's foot goes over from one pedal to the other, the whole way per second.</summary>
        public const float PedalFootRate = 7f;

        /// <summary>
        /// Where the ball of the driver's foot is and how far the sole is tipped (pure): on the pedal it stands on
        /// (<paramref name="from"/>), on the other (<paramref name="to"/>), or on the way between them
        /// (<paramref name="over"/> 0…1) — drawn back off the pads as it goes over. <paramref name="sole"/>: the ball's
        /// joint over the sole.
        /// </summary>
        public static void PedalFoot(Vector3 from, Vector3 to, float over, float fromPitch, Vector3 forward, Vector3 up, float sole, out Vector3 ball, out float pitch)
        {
            over = Mathf.Clamp01(over);
            float eased = over * over * (3f - 2f * over);
            pitch = Mathf.Lerp(fromPitch, PedalPitch, eased);
            float r = pitch * Mathf.Deg2Rad;
            var off = (up * Mathf.Cos(r) - forward * Mathf.Sin(r)) * sole;       // out of the pad, square to the sole
            ball = Vector3.Lerp(from, to, eased) + off - forward * (0.05f * Mathf.Sin(over * Mathf.PI));
        }

        /// <summary>How fast the hands go to the wheel when the driver sits down (and back when getting out), per second.</summary>
        public const float WheelReachRate = 3f;

        /// <summary>Standing on its feet: not lying, not seated, not on a ladder or hanging by its hands — the feet are put on the floor.</summary>
        public static bool Planted(bool downed, bool seated, BodyPose pose) => !downed && !seated && pose is not (BodyPose.Ladder or BodyPose.PullUp);

        /// <summary>
        /// How far to move the body so the lower ankle stands <paramref name="ankleHeight"/> over the floor (− down), clamped
        /// to a few centimetres: it only takes up the capsule's float, it does not drag a falling body to the ground.
        /// </summary>
        public static float PlantShift(float lowerAnkle, float floor, float ankleHeight) =>
            Mathf.Clamp(floor + ankleHeight - lowerAnkle, -0.15f, 0.08f);

        /// <summary>The view of a person getting up off their knees is no farther than this under their eyes, metres (<see cref="HumanRig.Rises"/>).</summary>
        public const float EyesUnder = 0.015f;

        /// <summary>
        /// The speeds the walking takes step at, metres a second (Tools/Blender/humanlib/anim.py: a planted foot goes back
        /// under the body this fast): where the blend of the legs plays each take, so the feet do not slide.
        /// </summary>
        public const float WalkTakeSpeed = 1.0f, RunTakeSpeed = 4.2f, CrouchTakeSpeed = 1.45f;

        /// <summary>
        /// How fast the walking takes play for a speed: their own rate up to the fastest take's speed (the blend slows the
        /// steps below it), quicker steps above it — a sprint, a crouched hurry — up to twice.
        /// </summary>
        public static float StrideRate(float speed, bool crouching) =>
            Mathf.Clamp(Mathf.Abs(speed) / (crouching ? CrouchTakeSpeed : RunTakeSpeed), 1f, 2f);

        /// <summary>
        /// The height of the floor a foot stands on by its bones: under the ankle when the foot is flat, under the ball when
        /// the heel is up (the lower of the two; a rig without toe bones passes +infinity for the ball).
        /// </summary>
        public static float Sole(float ankle, float ball, float ankleHeight, float ballHeight) =>
            Mathf.Min(ankle - ankleHeight, ball - ballHeight);

        /// <summary>
        /// The body's shift follows the wanted one: up at once (a foot never stays under the floor), down slowly — both feet
        /// in the air for a moment (a run's flight, a step off a kerb) do not pull the body after them.
        /// </summary>
        public static float PlantFollow(float now, float want, float dt) =>
            Mathf.Lerp(now, want, 1f - Mathf.Exp(-(want > now ? PlantUpRate : PlantDownRate) * Mathf.Max(0f, dt)));

        /// <summary>
        /// A foot's step, by its sole's height over the floor under it (<paramref name="height"/>, metres; the body's size
        /// <paramref name="size"/>): it lands — heard — as it comes down to within <see cref="FootDownAt"/> after it was
        /// lifted past <see cref="FootUpAt"/> (<paramref name="down"/>: it stands now). A step's sound is the take's own
        /// foot coming down (the play of 2026-12-17: steps on a timer did not match the legs).
        /// </summary>
        public static bool FootLands(ref bool down, float height, float size)
        {
            if (down)
            {
                if (height > FootUpAt * size) down = false;
                return false;
            }
            if (height >= FootDownAt * size) return false;
            down = true;
            return true;
        }

        /// <summary>A sole lower than this over the floor stands on it; one higher than <see cref="FootUpAt"/> has been lifted (metres for a body of size 1).</summary>
        public const float FootDownAt = 0.025f, FootUpAt = 0.05f;

        /// <summary>How fast the planted body comes up out of the floor and goes down to it, per second.</summary>
        public const float PlantUpRate = 30f, PlantDownRate = 4f;

        /// <summary>The progress of a hold is growing: the hands are at work (it is kept when E is let go, so its being there is not work).</summary>
        public static bool Growing(float now, float before) => now > before + 1e-5f;
    }
}
