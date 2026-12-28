using System;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>How long the hands take over the things of the world (<see cref="HandWorkRules"/>).</summary>
    [Serializable]
    public class HandWorkSettings
    {
        [Tooltip("The longest a use (a door, a key) waits for the hand to get to the thing, seconds; at a run nothing waits.")]
        [Range(0f, 0.5f)] public float Wait = 0.25f;
        [Tooltip("How fast a hand goes to what it uses, metres a second on average.")]
        [SerializeField] internal float Speed = 2.4f;
        [Tooltip("The hand is held ready before a keypad after the eyes have rested on one of its keys this long, seconds.")]
        public float ReadyAfter = 0.12f;
        [Tooltip("The hand stays by the keypad this long after the eyes have left it, seconds.")]
        public float Linger = 0.45f;
        [Tooltip("A door's lever: how long the hand takes to turn it down, seconds.")]
        [SerializeField] internal float LeverTime = 0.12f;
        [Tooltip("The hand leads a door's leaf until it has opened (or shut) by this share.")]
        [Range(0f, 1f)] [SerializeField] internal float LeadShare = 0.55f;
        [Tooltip("...and no longer than this after the use, seconds.")]
        [SerializeField] internal float LeadTime = 0.5f;
        [Tooltip("A door being pulled shut: the hand is held out to the leaf as it comes and leads it home, no longer than this after the use, seconds.")]
        [SerializeField] internal float ShutTime = 0.9f;
        [Tooltip("Work with the hands (a grille's screws, a terminal's keys) brings the body up to the thing at this speed, metres a second; 0: it stays where it stands.")]
        public float StepSpeed = 1.1f;
        [Tooltip("A person who stands steps up to what they use (a door, a keypad, a safe's dial), as far as the hand needs but no more than this, metres; 0: they stay where they stand. Any key of their own movement takes over.")]
        [Range(0f, 0.8f)] public float QuickStep = 0.6f;
        [Tooltip("...as fast as this, metres a second.")]
        public float QuickStepSpeed = 2.4f;
        [Tooltip("...a crouching person creeps up to it, metres a second: slower than a motion sensor notices.")]
        public float CreepSpeed = 0.3f;
        [Tooltip("At a grille the look goes along with the screwdriver from screw to screw, degrees a second at most; 0: it stays where the player looks. Any move of the mouse takes over.")]
        public float LookAlong = 80f;
        [Tooltip("The hands come up to a terminal's keyboard in this long, seconds.")]
        public float KeysTime = 0.45f;
    }

    /// <summary>
    /// The timing of a hand at work (pure, tested): how long it takes to get to a thing, when the use is sent, how far a
    /// lever is turned and when the hand lets go of it. Every peer plays an act by the same numbers from the moment it hears of it.
    /// </summary>
    public static class HandWorkRules
    {
        /// <summary>
        /// How long a hand <paramref name="distance"/> metres off takes to its thing, seconds: quicker than an unhurried
        /// reach (<see cref="HandMotion.Duration"/>) — the player has pressed the key and waits for it.
        /// </summary>
        public static float Reach(float distance, HandWorkSettings s) =>
            Mathf.Clamp(distance / Mathf.Max(0.1f, s.Speed), HandMotion.MinTime, Mathf.Max(HandMotion.MinTime, s.Wait));

        /// <summary>
        /// How long after E the use goes off, seconds, for a hand that takes <paramref name="reach"/> to the thing: a key at
        /// the bottom of its press, a door as the lever goes down — never later than <see cref="HandWorkSettings.Wait"/>; at
        /// once when <paramref name="hurry"/> (a run: the way is not held up by a hand). What one walks up to first
        /// (<paramref name="walk"/> metres: the vault's wheel) waits for that.
        /// </summary>
        public static float SendAfter(HandJob job, float reach, bool hurry, HandWorkSettings s, float walk = 0f)
        {
            if (hurry) return 0f;
            if (job == HandJob.Turn) return KeyGoesIn + KeyTurns; // (seen whole: once a house, and the key is gone with it)
            float touch = job switch
            {
                HandJob.Press => reach + HandContact.TapIn,
                HandJob.Lever => reach + s.LeverTime * 0.5f,
                HandJob.Shove => reach,
                _ => 0f,
            };
            float walks = walk <= 0f ? 0f : Mathf.Min(walk / Mathf.Max(0.1f, s.QuickStepSpeed) + WalkSlows, WalkMost);
            return Mathf.Max(Mathf.Min(touch, s.Wait), walks);
        }

        /// <summary>A walk up to a thing ends slower than it goes: so much longer, seconds; and nothing waits for one longer than this.</summary>
        const float WalkSlows = 0.12f, WalkMost = 1f;

        /// <summary>
        /// Somebody on their own way is leaving a thing they have just used: <paramref name="now"/> metres off it, farther than
        /// they were at the press (<paramref name="from"/>) — who walks up to it is not.
        /// </summary>
        public static bool LeftBehind(float now, float from) => now > AtHand && now > from + Leaves;

        /// <summary>One who walks is still at a thing this near, metres (every thing is used from farther); so much farther than at the press they leave it.</summary>
        const float AtHand = 1.2f, Leaves = 0.1f;

        /// <summary>
        /// Which hand: the left one when the right holds a thing, or for a thing out to the left of a free-handed person
        /// (<paramref name="side"/>: metres to the right of the body's middle). A hand already at work there keeps it (<paramref name="at"/>).
        /// </summary>
        public static bool Left(bool rightHolds, float side, bool? at)
        {
            if (rightHolds) return true;
            return at ?? side < -SideOf;
        }

        /// <summary>A free-handed person takes with the left hand what is farther to the left than this, metres.</summary>
        const float SideOf = 0.2f;

        /// <summary>
        /// A door by hand: its lever or handle (<paramref name="bar"/>: it has one), or the palm on its leaf — when it swings
        /// away from the person and nothing holds it (it stands open, it has no handle, or they come at a run and shoulder
        /// through). A leaf that comes at them with nothing on it to take has no hand.
        /// </summary>
        public static HandJob OnDoor(bool shut, bool swingsAway, bool hurry, bool bar) =>
            swingsAway && (!shut || hurry || !bar) ? HandJob.Shove : bar ? HandJob.Lever : HandJob.None;

        /// <summary>
        /// How far a lever is turned (0…1) <paramref name="time"/> seconds after the hand got to it: down in
        /// <see cref="HandWorkSettings.LeverTime"/> and held there (let go, it springs back: <see cref="SpringTime"/>).
        /// </summary>
        public static float Lever(float time, HandWorkSettings s) => HandMotion.MinJerk(time / Mathf.Max(0.02f, s.LeverTime));

        /// <summary>
        /// How far a key has turned in its lock (0…1) <paramref name="time"/> seconds after its way there began: it goes in first,
        /// then turns, and stays a moment (<see cref="KeyDone"/>).
        /// </summary>
        public static float Key(float time) => HandMotion.MinJerk((time - KeyGoesIn) / KeyTurns);

        /// <summary>A key turned is let go of from here on.</summary>
        public static bool KeyDone(float time) => time >= KeyGoesIn + KeyTurns + KeyStays;

        // a key is in its lock after this long, turns this long and is held turned this long, seconds
        const float KeyGoesIn = 0.36f, KeyTurns = 0.24f, KeyStays = 0.14f;

        /// <summary>...as far as this, degrees; and it goes this deep into its lock, metres.</summary>
        public const float KeyTurn = 90f, KeyDeep = 0.018f;

        /// <summary>A lever or a key let go is back in this long, seconds.</summary>
        public const float SpringTime = 0.16f;

        /// <summary>
        /// The hand lets go of a door: it has swung far enough (<paramref name="moved"/>: the share of its swing since the
        /// use), or the leaf has gone out of the arm's reach (<paramref name="stretch"/>: how far the place is from the
        /// shoulder, in arm's lengths; not while it still comes nearer, <paramref name="nears"/>: the body is on its way down to a
        /// hatch, or up to a van) — but not before the hand was seen on it (<paramref name="touched"/> seconds there;
        /// at a run the door is told at once and the hand comes after) — or it took long enough (<paramref name="since"/>
        /// seconds since the use went off).
        /// </summary>
        public static bool LetsGo(float moved, float since, float touched, float stretch, bool nears, HandWorkSettings s) =>
            since >= 0f && (since >= s.LeadTime || (touched >= TouchTime && moved >= s.LeadShare) || (touched >= FarTime && stretch > DoorReach && !nears));

        /// <summary>
        /// The same for a door pulled shut: its leaf is far out as a rule and comes to the hand held out for it, which leads it
        /// home — until it is shut, or it took too long (somebody stands in the doorway and it does not shut).
        /// </summary>
        public static bool LetsGoShut(float moved, float since, HandWorkSettings s) => since >= 0f && (since >= s.ShutTime || moved >= Home);

        /// <summary>A thing <paramref name="stretch"/> arm's lengths off, and <paramref name="was"/> <paramref name="dt"/> seconds ago, comes nearer: the hand held out will have it.</summary>
        public static bool Nears(float was, float stretch, float dt) => was - stretch > NearsBy * dt;

        /// <summary>...by this many arm's lengths a second at least (a body at rest sways).</summary>
        const float NearsBy = 0.3f;

        /// <summary>A door is home from this share of its swing on.</summary>
        const float Home = 0.97f;

        /// <summary>
        /// How much a hand that goes to a thing <paramref name="stretch"/> arm's lengths off is only held out towards it, open: 0 —
        /// within reach, it goes on it; 1 — far out (the body is on its way there, or a leaf on its way here). A fist
        /// closed in the air was all one saw of a door used from too far off.
        /// </summary>
        public static float HeldOut(float stretch) => HandMotion.MinJerk((stretch - DoorReach) / (FarOut - DoorReach));

        /// <summary>From this many arm's lengths on.</summary>
        const float FarOut = 1.7f;

        /// <summary>A hand put on a door stays there at least this long, seconds; one that does not reach it is held out this long (the body may still be stepping up).</summary>
        public const float TouchTime = 0.1f, FarTime = 0.17f;

        /// <summary>The trunk bends no further than this for a low keypad, degrees (the knees bend for it too).</summary>
        public const float PressLean = 45f;

        /// <summary>A hand bent this far on its forearm lets go of a door's lever, degrees: a leaf pulled open turns the lever round in the fist.</summary>
        public const float WristMost = 80f;

        /// <summary>...and one with its palm on the leaf: flat on what it pushes it is bent back nearly square as it is.</summary>
        public const float PalmMost = 105f;

        /// <summary>
        /// A hand is folded over by the leaf it is on: the grip bends it <paramref name="bend"/> degrees, past <paramref name="most"/>,
        /// or will in the next frame (<paramref name="was"/>: a frame ago) — <paramref name="touched"/> seconds after its way there
        /// was over. One still held out to it has only <paramref name="taken"/> of the grip's turn (0…1; <paramref name="wasTaken"/>
        /// a frame ago), yet what counts is how the whole of it bends the wrist (<c>HumanRigReach.GripBend</c>): one that just did
        /// not reach a van's door was folded right over. The next frame counts only for one that had hold of it a frame ago: a
        /// hand that has just closed on a hatch's bar is bent by its own arm coming straight, and let go of the bar at once.
        /// </summary>
        public static bool FoldsOver(float touched, float bend, float was, float taken, float wasTaken, float most) =>
            touched > TouchTime && taken > TakenLeast && bend + (wasTaken > TakenWhole ? Mathf.Max(0f, bend - was) : 0f) > most;

        /// <summary>A hand with less of its grip than this is nearly straight, however the whole of it would be.</summary>
        const float TakenLeast = 0.25f;

        /// <summary>...and one with this much has hold of the thing.</summary>
        const float TakenWhole = 0.95f;

        /// <summary>
        /// A leaf coming at the person's own face (a grate's lid let down overhead) is let go of: the hand's place on it is
        /// <paramref name="now"/> metres from the eyes, and <paramref name="taken"/> from them is where it was as the hand got to it.
        /// Led on, the hand came down over the eyes with it.
        /// </summary>
        public static bool AtTheFace(float now, float taken, float size) => now < HandMotion.EyesClear * size && now < taken - Comes;

        /// <summary>So much nearer than it was taken is coming, metres (the body sways).</summary>
        const float Comes = 0.02f;

        /// <summary>
        /// The most a person bows and goes down on the knees for what is low and opened by one pull (a bottom drawer, a hatch), as they
        /// see it themselves, degrees and metres: a little less than the others see it — as deep as a crouch, the hand so near that it looks to be on it. All the way,
        /// the view dived to the floor and back for every drawer; less, the hand hung in the air before it.
        /// </summary>
        public const float StoopLean = 38f, StoopDrop = 0.34f;

        /// <summary>
        /// A use that waited for the hand still goes off: the thing stands as it did when E was pressed
        /// (<paramref name="same"/>), or it was the person's own use before that changed it (<paramref name="sinceOwn"/>
        /// seconds ago: E twice at a door opens and shuts it) — somebody else's change is not undone. Pressed again at a door
        /// still <paramref name="open"/>, which waited for the doorway and has shut since, it wanted just that.
        /// </summary>
        public static bool StillGoes(bool same, float sinceOwn, bool open) => same || (sinceOwn < OwnEcho && !open);

        /// <summary>
        /// E pressed again at a door that is on its way shut (<paramref name="shut"/> by the house's word, its leaf still
        /// <paramref name="open"/>) by the person's own use <paramref name="sinceOwn"/> seconds ago: it wanted that, not the door open again.
        /// </summary>
        public static bool ShutsAlready(bool shut, bool open, float sinceOwn) => shut && open && sinceOwn < OwnEcho;

        /// <summary>A person's own use shows on the thing within this long, seconds (the word goes to the server and back).</summary>
        const float OwnEcho = 1f;

        /// <summary>
        /// Farther from the shoulder than this many arm's lengths a thing is out of the hand's reach (the body leans a
        /// little for it); and what is still worth stretching the hand out to, without touching it.
        /// </summary>
        public const float ArmsLength = 1.12f, WorthStretching = 2.4f;

        /// <summary>...a door's lever is within reach from a little farther: the trunk leans for it (<see cref="DoorLean"/> degrees at most) and the shoulder goes after the hand.</summary>
        public const float DoorReach = 1.26f, DoorLean = 18f;

        /// <summary>From how far a hand is on its thing with the elbow a little bent, metres over the floor from its shoulder: a fist on a door, a palm on it (nearer: the elbow down, the wrist not bent back too far), a fingertip on a key, the fingers round a dial.</summary>
        static float Before(HandJob job) => job switch { HandJob.Lever => 0.42f, HandJob.Shove => 0.36f, _ => 0.5f };

        /// <summary>A body's middle comes no nearer to the thing than this, metres over the floor (its own width, and room for the hand).</summary>
        const float Nearest = 0.33f;

        /// <summary>
        /// The step (over the floor) a person at <paramref name="body"/> takes up to what they use, as the hand of the
        /// shoulder at <paramref name="shoulder"/> goes to <paramref name="place"/> on it: straight at it, as far as the hand
        /// needs, no farther than <see cref="HandWorkSettings.QuickStep"/> (or <paramref name="walks"/> metres, if that is more: a
        /// thing worth walking up to) nor onto the thing.
        /// </summary>
        public static Vector3 StepUpTo(HandJob job, Vector3 body, Vector3 shoulder, Vector3 place, HandWorkSettings s, float walks = 0f)
        {
            Vector3 way = place - shoulder, near = place - body;
            way.y = near.y = 0f;
            float most = Mathf.Min(s.QuickStep > 0f ? Mathf.Max(s.QuickStep, walks) : 0f, Mathf.Max(0f, near.magnitude - Nearest));
            return Vector3.ClampMagnitude(way, Mathf.Clamp(way.magnitude - Before(job), 0f, most));
        }

        /// <summary>
        /// The most a hand must go for a use to be shown at all: farther than <see cref="WorthStretching"/> arm's lengths off
        /// (a door opened from two metres away) the thing is used without one.
        /// </summary>
        public static bool Shows(float stretch) => stretch <= WorthStretching;

        /// <summary>Where the hand held ready at a key goes after the eyes from one key to the next, 1/s.</summary>
        public const float ReadyFollow = 12f;

        /// <summary>How far before a terminal's keyboard a person stands who types on their feet, metres; the trunk bows over the desk for it, this much at most, degrees.</summary>
        public const float BeforeKeys = 0.44f, KeysLean = 40f;

        /// <summary>
        /// ...and before the middle of a kiosk's screen, metres: as near as its foot lets one, the trunk leaning a little for the
        /// finger (<see cref="DoorLean"/>). From half a metre the owner's own hand did not reach it: their body is drawn a hand's
        /// breadth farther back, under the view.
        /// </summary>
        public const float BeforeScreen = 0.43f;

        /// <summary>A pointing finger, the trunk leaning for it, reaches the screen from this many arm's lengths off the shoulder: farther than a fist does a lever (<see cref="DoorReach"/>), and a tall person's too, who looks down on it from farther up.</summary>
        public const float ScreenReach = 1.45f;

        /// <summary>
        /// ...and before the knob of a power dial, metres: it is as low as the hip, one crouches before it as before a safe's, and from
        /// there sees the knob and the screen over it. (From 0.6 m the owner's own hand never went to it: crouched, their body is
        /// drawn still farther back under the view than before a kiosk's screen.)
        /// </summary>
        public const float BeforeKnob = 0.45f;

        /// <summary>
        /// The hand goes to a power dial from this near on, arm's lengths from the shoulder to its knob: as the body goes down before it,
        /// and from beside the stand when something is left on its place (the trunk leans the rest of the way);
        /// once <paramref name="there"/> it stays a little farther off, as on a keyboard (<see cref="KeysReach"/>).
        /// </summary>
        public static float KnobReach(bool there) => 1.6f + (there ? 0.13f : 0f);

        /// <summary>
        /// The hand stays on a power dial this long after a turn, for the next one, seconds; then it waits open beside it: on the
        /// knob it hides the pointer one reads the setting by.
        /// </summary>
        public const float KnobLingers = 0.8f;

        /// <summary>The finger stays before a kiosk's screen this long after a touch, for the next one, seconds; then the arm hangs: one reads with the hands down.</summary>
        public const float TouchLingers = 0.9f;

        /// <summary>While a kiosk hacks (E held) its screen is touched this often, seconds.</summary>
        public const float TouchEvery = 0.45f;

        /// <summary>
        /// Where a person at <paramref name="at"/> steps next on the way to <paramref name="spot"/> before a keyboard, whose desk's
        /// front looks <paramref name="outward"/> (over the floor): from beside the desk out past its corner first, then along its
        /// front — straight there one stops at the corner, the screens seen edge-on.
        /// </summary>
        public static Vector3 RoundTheDesk(Vector3 at, Vector3 spot, Vector3 outward)
        {
            var off = at - spot;
            off.y = 0f;
            float before = Vector3.Dot(off, outward);
            if ((off - outward * before).magnitude < AtTheKeys) return spot;
            return before < OffTheDesk ? at + outward * (OffTheDesk + Overshoot - before) : spot + outward * OffTheDesk;
        }

        /// <summary>So near to the side of its place one is before the keyboard; the way along the desk's front runs this far off that place, and out to it one steps a little farther, metres.</summary>
        const float AtTheKeys = 0.3f, OffTheDesk = 0.05f, Overshoot = 0.15f;

        /// <summary>
        /// The hands go to the keys of a terminal from this near on, arm's lengths from the shoulder to the keyboard: from its
        /// chair, and on one's feet (the trunk bowing). Once <paramref name="there"/> they stay on them a little farther off: a
        /// breath does not take them away.
        /// </summary>
        public static float KeysReach(bool seated, bool there) => (seated ? 1.5f : 2f) + (there ? 0.13f : 0f);

        /// <summary>
        /// The screwdriver is on a grille's screws from this near on, arm's lengths from the shoulder to where its end goes (the tool, a
        /// lean and a step over reach most of it, and it points at its screw from as near as the arm gets); once <paramref name="there"/>,
        /// a little farther off.
        /// </summary>
        public static float ToolReach(bool there) => there ? 2.4f : 2.2f;

        /// <summary>
        /// How much of its way the look goes along with a work (0…1) <paramref name="rested"/> seconds after the player last moved
        /// it, <paramref name="aside"/> degrees to a side of the thing worked at: theirs as they move it, along again once they let it
        /// rest before the work — whoever watches a door beside it is left to.
        /// </summary>
        public static float LooksAlong(float rested, float aside) => Mathf.Abs(aside) > LooksAway ? 0f : HandMotion.MinJerk((rested - LookRests) / LookRests);

        /// <summary>The look rests from this long after the mouse on, seconds; farther to a side of the work than this the player looks at something else, degrees.</summary>
        const float LookRests = 0.5f, LooksAway = 40f;

        /// <summary>...and it had rested this long as the work began, seconds.</summary>
        public const float LookRested = 2f * LookRests;

        /// <summary>
        /// How the look turns — right (x) and down (y), degrees — to stay on what it was on while the eyes moved by themselves
        /// from <paramref name="was"/> to <paramref name="eyes"/> (a step up to a keypad, a stoop to it): on the plane of the thing
        /// through <paramref name="on"/>. Without it the key pressed slid out from under the crosshair, and the next press was another key's.
        /// </summary>
        public static Vector2 LookStays(Vector3 was, Vector3 eyes, Vector3 look, Vector3 on, Vector3 normal)
        {
            float facing = Vector3.Dot(look, normal);
            if (facing > -0.1f) return Vector2.zero;
            float far = Vector3.Dot(on - was, normal) / facing;
            if (far <= 0f || far > 3f) return Vector2.zero;
            var to = was + look * far - eyes;
            if (FlatMath.Length(to) < 0.05f) return Vector2.zero;
            return new Vector2(Mathf.DeltaAngle(FlatMath.Yaw(look), FlatMath.Yaw(to)), Down(to) - Down(look));
        }

        static float Down(Vector3 way) => Mathf.Atan2(-way.y, FlatMath.Length(way)) * Mathf.Rad2Deg;

        /// <summary>
        /// Low work is done kneeling: when the screws are less than this over the floor one stands on, metres (a high
        /// crawl way's are at the chest).
        /// </summary>
        const float KneelsUnder = 0.8f;

        /// <summary>Whether one goes down on the knees for work <paramref name="over"/> metres over the floor.</summary>
        public static bool Kneels(float over) => over < KneelsUnder;

        /// <summary>The finger waits this far off a key's face, and this far below its middle (its symbol stays in sight), metres.</summary>
        public const float ReadyOff = 0.045f, ReadyUnder = 0.03f;
    }
}
