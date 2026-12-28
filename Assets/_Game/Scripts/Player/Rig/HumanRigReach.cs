using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A hand to a place in the world with the whole body helping (<see cref="ReachRules"/>), moving as a person's hand
    /// moves (<see cref="HandMotion"/>): whoever wants a hand somewhere says so every frame (<see cref="Want"/>). The hand
    /// goes there from wherever it is along a way that is slow at both ends and fast in the middle, taking the longer the
    /// farther and the finer the place, falling a little short and closing the rest; a place that moves on is followed,
    /// one that jumps (the next key) gets a new way that carries the hand's speed. Not wanted any more, it goes back to
    /// what the take does with it the same way. After the animation the knees bend for a low place and the trunk leans
    /// towards one out of the arm's easy reach, the hips going back (<see cref="Body"/>, after the body is put upright
    /// under the owner's view: the view then goes with the leaning head, <see cref="HumanRig.ViewLean"/>) — the trunk a
    /// little ahead of the hand; after the held things' hands the arm goes to the way's place, the shoulder girdle with it,
    /// and the hand takes its shape on the way (<see cref="Arms"/>). A touch (<see cref="Touch"/>) puts a fingertip's pad
    /// or the palm on a point of a surface: the primary move aims off it and the closing one comes in along its normal,
    /// the fingers keep off it, a tap (<see cref="Tap"/>) presses the finger in and out, and let go the hand comes off it first.
    /// A bar (<see cref="Grip"/>) is taken in the fist: the open hand comes over it, the fingers close round it. A hand that
    /// something else moves (it holds a tool that is at work) only has the body's help (<see cref="Help"/>).
    /// </summary>
    public sealed class HumanRigReach
    {
        readonly HumanRig m_Rig;

        internal HumanRigReach(HumanRig owner)
        {
            m_Rig = owner;
        }

        /// <summary>One hand: what is wanted of it this frame, and the way it is on.</summary>
        struct Hand
        {
            public bool Wanted;
            public Vector3 Place;
            public Quaternion? Turn;
            public float Width;
            /// <summary>The shape the hand takes for it (none: the take's fingers), and the one it had on its way back.</summary>
            public HandShape? Shape, LastShape;
            /// <summary>A touch: the point and the surface's normal, by the fingertip or by the palm (<see cref="Touch"/>).</summary>
            public bool Touches, ByPalm;
            public Vector3 Point, Normal;
            /// <summary>How the palm lies on it (<see cref="HandContact.Slant"/>): once it is on it stays so, whichever way the leaf under it turns.</summary>
            public float Slant;
            /// <summary>A bar taken in the fist (<see cref="Grip"/>): <see cref="Point"/> is its middle.</summary>
            public bool Grips;
            public RimGrip Bar;
            public ReachPace Pace;
            /// <summary>The mark of the place it is on its way to (<see cref="ReachPace.Mark"/>).</summary>
            public int Mark;
            /// <summary>A tap under way (<see cref="Tap"/>): seconds into it.</summary>
            public bool Tapping;
            public float Tapped;
            /// <summary>On a way to a place (or on its way back: <see cref="Back"/> &gt; 0).</summary>
            public bool Busy;
            public HandMotion.Path Path;
            /// <summary>Going back to the take: the share of the way back gone, and how long it takes, seconds.</summary>
            public float Back, BackTime;
            public Quaternion? LastTurn;
            /// <summary>From one thing touched or held straight to another: the turn and the shape it had there, which go over into the new ones on the way.</summary>
            public Quaternion? FromTurn;
            public HandShape? FromShape;
            /// <summary>How much of its turn the hand had (<see cref="ReachPace.HeldOut"/>: the rest straight on its forearm).</summary>
            public float LastTurned;
            /// <summary>The way began at the take's own hand (not from another place): the arm is taken over from it, not at once.</summary>
            public bool Fresh;
            /// <summary>How much of the way the hand was drawn with last frame, and when this way (or the way back) began: whenever it turns to another, it goes on from there.</summary>
            public Has Had, Began;
            /// <summary>How far the body went down and bowed for this hand's place (its way back takes as long as the body needs to come up).</summary>
            public float Drop, Bow;
            /// <summary>The place the body stoops for (<see cref="ReachPace.Stoops"/>): it comes after the hand's, unhurriedly.</summary>
            public Vector3 StoopsFor;
            public bool Stooping;
            /// <summary>Its place on the thing itself, however little of the way there the hand is held out (<see cref="ReachPace.HeldOut"/>).</summary>
            public Vector3 Whole;
            /// <summary>Where the hand was drawn last frame, and how fast it went (world).</summary>
            public Vector3 Drawn, Speed;
            public bool DrawnKnown;
        }

        /// <summary>How much of a hand its way has, 0…1: the arm's place, the turn to the thing, the shape, the fingers closed round a bar.</summary>
        struct Has
        {
            public float Weight, Turned, Shaped, Closed;
        }

        Hand m_Left, m_Right;

        /// <summary>A hand something else moves, the body helping it (<see cref="Help"/>): where its wrist is, how much, and how far the trunk may lean, degrees; the help it had last frame.</summary>
        struct Aided
        {
            public Vector3 Wrist;
            public float Weight, Most, HadWeight, Drop, Bow;
        }

        Aided m_HelpLeft, m_HelpRight;

        /// <summary>How far the body's help moved its eyes this frame.</summary>
        internal Vector3 m_EyesMoved;

        /// <summary>How far the trunk leant this frame, degrees (the reach stand's log: <c>HumanReachSheet</c>).</summary>
        internal float m_Leant;

        /// <summary>A place that jumps farther than this from where the hand was going gets a new way, metres (nearer: the way's end follows it).</summary>
        const float NewWay = 0.02f;

        /// <summary>
        /// A hand's wrist to <paramref name="wrist"/> this frame, turned to <paramref name="turn"/> (none: straight on its
        /// forearm); <paramref name="width"/>: how big the place is, metres (a key 0.02, a table top 0.15) — the finer, the slower the reach
        /// (or as <paramref name="pace"/> has it).
        /// </summary>
        public void Want(bool left, Vector3 wrist, Quaternion? turn, float width = 0.05f, HandShape? shape = null, ReachPace pace = default)
        {
            ref var hand = ref left ? ref m_Left : ref m_Right;
            hand.Wanted = true;
            hand.Touches = false;
            hand.Grips = false;
            hand.Tapping = false;
            hand.Pace = pace;
            hand.Place = wrist;
            hand.Turn = turn;
            hand.Width = width;
            hand.Shape = shape;
        }

        /// <summary>
        /// A hand to touch <paramref name="point"/> on a surface facing <paramref name="normal"/> this frame, shaped as
        /// <paramref name="shape"/>: by the index fingertip's pad (a key, a button: <see cref="HandShape.Point"/>) or, with
        /// <paramref name="palm"/>, by the palm's middle (a table, a door: <see cref="HandShape.Flat"/>) — the hand turned as
        /// a hand meets a surface (<see cref="HandContact"/>), the wrist put so that its pad or palm is on the point.
        /// </summary>
        public void Touch(bool left, Vector3 point, Vector3 normal, HandShape shape, bool palm = false, float width = 0.02f, ReachPace pace = default)
        {
            ref var hand = ref left ? ref m_Left : ref m_Right;
            hand.Wanted = true;
            hand.Touches = true;
            hand.Grips = false;
            hand.ByPalm = palm;
            hand.Pace = pace;
            hand.Point = point;
            hand.Normal = normal;
            hand.Shape = shape;
            hand.Width = width;
        }

        /// <summary>
        /// A hand to take a bar in its fist this frame — a door's lever, a handle — at <paramref name="at"/>, its middle, the
        /// bar going <paramref name="along"/>, <paramref name="radius"/> thick from its middle line, <paramref name="off"/>
        /// the way out of the thing it is on (to the person): the hand comes over its top, the palm on it, the fingers round
        /// it on the thing's side (<see cref="RimGrip"/>: a bar is a rim with its hub far away).
        /// </summary>
        public void Grip(bool left, Vector3 at, Vector3 along, Vector3 off, float radius, ReachPace pace = default)
        {
            ref var hand = ref left ? ref m_Left : ref m_Right;
            off = off.normalized;
            var over = Vector3.Cross(off, along).normalized;
            if (Vector3.Dot(over, m_Rig.transform.up) < 0f) over = -over;
            hand.Wanted = true;
            hand.Touches = false;
            hand.Tapping = false;
            hand.Grips = true;
            hand.Bar = new RimGrip(at - over * BarHub, off, BarHub, new Vector2(radius, radius));
            hand.Point = at;
            hand.Normal = (over + off * 0.5f).normalized;
            hand.Shape = s_Open;
            hand.Width = 0.05f;
            hand.Pace = pace;
        }

        /// <summary>A straight bar as a rim: its hub this far under it, metres.</summary>
        const float BarHub = 20f;

        /// <summary>The hand open to take a bar.</summary>
        static readonly HandShape s_Open = new(0.14f, 0.16f, 0.18f, 0.2f, 0.12f, 0.1f, 0.15f);

        /// <summary>The fingers close round a bar from this share of the way's time on.</summary>
        const float ClosesFrom = 0.72f;

        /// <summary>
        /// The body helps a hand that something else moves (a tool at work held in it: <see cref="HumanRig.Tool"/>): the
        /// trunk leans (<paramref name="most"/> degrees at most) and the knees bend for its <paramref name="wrist"/> this frame, <paramref name="weight"/> of the way.
        /// </summary>
        internal void Help(bool left, Vector3 wrist, float weight, float most = ReachRules.MostLean)
        {
            ref var help = ref left ? ref m_HelpLeft : ref m_HelpRight;
            help.Wrist = wrist;
            help.Weight = weight;
            help.Most = most;
        }

        /// <summary>How far in the touching finger presses now, 0…1 of <see cref="HandContact.PressDepth"/>.</summary>
        public float Pressed(bool left)
        {
            var hand = left ? m_Left : m_Right;
            return hand.Tapping && hand.Touches ? HandContact.Tap(hand.Tapped) : 0f;
        }

        /// <summary>
        /// The touching finger taps: in by a key's travel and out again (<see cref="HandContact.Tap"/>); a tap asked for while
        /// one is under way is not started again. Nothing without a touch.
        /// </summary>
        public void Tap(bool left)
        {
            ref var hand = ref left ? ref m_Left : ref m_Right;
            if (!hand.Touches || hand.Tapping) return;
            hand.Tapping = true;
            hand.Tapped = 0f;
        }

        /// <summary>How far a hand is bent on its forearm as it is drawn, degrees (its twist counted too).</summary>
        internal float WristBend(bool left)
        {
            Transform fore = left ? m_Rig.m_ForearmL : m_Rig.m_ForearmR, wrist = left ? m_Rig.m_HandL : m_Rig.HandR;
            if (wrist == null) return 0f;
            foreach (var f in m_Rig.Forearms)
                if (f.Bone == fore) return Quaternion.Angle(fore.rotation * f.HandRest, wrist.rotation);
            return 0f;
        }

        /// <summary>
        /// How far all of the turn its place asks for would bend a hand on its forearm as that is drawn, degrees: one held out
        /// to it has only a part of it yet (<see cref="ReachPace.HeldOut"/>). The twist is the forearm's own. No turn asked: 0.
        /// </summary>
        internal float GripBend(bool left)
        {
            if ((left ? m_Left : m_Right).LastTurn is not { } turn) return 0f;
            var fore = left ? m_Rig.m_ForearmL : m_Rig.m_ForearmR;
            foreach (var f in m_Rig.Forearms)
                if (f.Bone == fore) return Vector3.Angle(f.Axis, Quaternion.Inverse(fore.rotation) * turn * Quaternion.Inverse(f.HandRest) * f.Axis);
            return 0f;
        }

        /// <summary>Whether a hand is at its place: its way done, not on its way back.</summary>
        public bool There(bool left)
        {
            var hand = left ? m_Left : m_Right;
            return hand.Busy && hand.Back <= 0f && hand.Path.Done >= 1f;
        }

        /// <summary>Whether a hand's tap is under way.</summary>
        public bool Tapping(bool left) => (left ? m_Left : m_Right).Tapping;

        /// <summary>
        /// A thing out of reach yet (<see cref="ReachPace.HeldOut"/>): the hand's place is before it on the arm's way to it, the elbow
        /// a little bent. A body going down to it: from the shoulder as it is bent, not as the take has it upright — the hand
        /// hung in the air by the face as that came down.
        /// </summary>
        void HoldOut(ref Hand hand, bool left)
        {
            if (hand.Pace.HeldOut <= 0f || !Arm(left, out var shoulder, out float arm)) return;
            if (hand.Pace.Stoops) shoulder += left ? m_BentLeft : m_BentRight;
            hand.Place = Vector3.Lerp(hand.Place, shoulder + Vector3.ClampMagnitude(hand.Place - shoulder, arm * OutShare), hand.Pace.HeldOut);
        }

        /// <summary>
        /// Where a place will be for the body once the step it is on is done: it bows for how low the thing is, not for what it is
        /// walking up to — bowed and straight again in half a second, the owner's view nodded.
        /// </summary>
        Vector3 SteppedUpTo(Vector3 place, bool left)
        {
            if (!Arm(left, out var shoulder, out _)) return place;
            var over = Vector3.ProjectOnPlane(place - shoulder, m_Rig.transform.up);
            float far = over.magnitude;
            return far < 1e-3f ? place : place - over * (Mathf.Clamp(Vector3.Dot(m_Going, over / far) * StepAhead, 0f, Mathf.Max(0f, far - StepsTo * m_Rig.transform.lossyScale.y)) / far);
        }

        Vector3 m_Going, m_StoodAt;  // how fast the body goes over the floor (world, metres a second), and where it stood a frame ago
        bool m_StoodKnown;
        /// <summary>A quick step goes on for this long at its pace, seconds, and ends this far from the thing, metres; nobody walks up to one faster than this, metres a second (put somewhere else).</summary>
        const float StepAhead = 0.25f, StepsTo = 0.4f, StepFastest = 4f;

        void Going()
        {
            var now = m_Rig.transform.position;
            var gone = Vector3.ProjectOnPlane(now - m_StoodAt, m_Rig.transform.up);
            m_Going = !m_StoodKnown || m_Rig.m_Dt <= 1e-5f || gone.magnitude > StepFastest * m_Rig.m_Dt ? Vector3.zero : gone / m_Rig.m_Dt;
            (m_StoodAt, m_StoodKnown) = (now, true);
        }

        /// <summary>A hand held out to what it does not reach yet is this far from its shoulder, in arm's lengths.</summary>
        const float OutShare = 0.82f;

        Vector3 m_BentLeft, m_BentRight;  // how far the bent body took each shoulder a frame ago (world)

        /// <summary>A touch made a place for the wrist and a turn for the hand, from the shoulder's way to the point (in by the tap's depth).</summary>
        void Place(ref Hand hand, bool left, Transform wrist)
        {
            var rig = m_Rig;
            var shoulder = left ? rig.m_UpperArmL : rig.m_UpperArmR;
            if (!rig.Fingers.Axes(left, out var along, out var palmLocal) || shoulder == null) { hand.Place = hand.Point; hand.Turn = null; return; }
            if (hand.Grips)
            {
                var fore = left ? rig.m_ForearmL : rig.m_ForearmR;
                hand.Bar.Lie(hand.Point, fore != null ? fore.position : shoulder.position, out var ahead, out var face);
                hand.Turn = HandContact.Turn(along, palmLocal, ahead, face);
                hand.Place = HandContact.Wrist(hand.Point - face * hand.Bar.Half(hand.Point, face), hand.Turn.Value, Vector3.Scale(rig.Fingers.BarOnPalm(left), wrist.lossyScale));
                return;
            }
            var approach = hand.Point - shoulder.position;
            Vector3 finger, palm;
            if (hand.ByPalm)
            {
                bool planted = hand.Busy && hand.Back <= 0f && hand.Pace.Mark == hand.Mark && hand.Path.Done >= ShapeLead && !float.IsNaN(hand.Slant);
                if (!planted) hand.Slant = HandContact.Slant(hand.Normal, approach, rig.transform.up, rig.transform.right, left);
                HandContact.Flat(hand.Normal, approach, rig.transform.up, hand.Slant, out finger, out palm);
            }
            else HandContact.Tip(hand.Normal, approach, rig.transform.up, out finger, out palm);
            var turn = HandContact.Turn(along, palmLocal, finger, palm);
            var contact = hand.ByPalm ? rig.Fingers.PalmMiddle(left) : rig.Fingers.Tip(left, hand.Shape ?? HandShape.Point);
            float depth = HandContact.PressDepth * rig.transform.lossyScale.y * HandContact.Tap(hand.Tapped);
            hand.Place = HandContact.Wrist(hand.Point - hand.Normal.normalized * depth, turn, Vector3.Scale(contact, wrist.lossyScale));
            hand.Turn = turn;
        }

        /// <summary>Where a hand is on its way to, or is (the wrist, world), and how far off it is still, metres.</summary>
        internal Vector3 Goal(bool left, out float off)
        {
            var hand = left ? m_Left : m_Right;
            off = (hand.Path.To - hand.Path.At).magnitude;
            return hand.Path.To;
        }

        /// <summary>
        /// Where a hand on its way to the place marked so was last frame (the wrist, world) and how far it had yet to go, metres (0: it is
        /// there); false — it is on another way, or on none.
        /// </summary>
        internal bool OnWay(bool left, int mark, out Vector3 at, out float yet)
        {
            var hand = left ? m_Left : m_Right;
            (at, yet) = (hand.Path.At, (hand.Path.To - hand.Path.At).magnitude);
            return hand.Busy && hand.Back <= 0f && hand.Mark == mark;
        }

        /// <summary>The hand is on a way, or wanted somewhere.</summary>
        public bool Reaching(bool left) => left ? m_Left.Busy || m_Left.Wanted : m_Right.Busy || m_Right.Wanted;

        /// <summary>Nothing wanted any more and no way gone on (a frame the rig does not pose: dragged off).</summary>
        internal void Forget()
        {
            m_Left = m_Right = default;
            m_HelpLeft = m_HelpRight = default;
            m_Bent = default;
            m_BentLeft = m_BentRight = m_EyesMoved = Vector3.zero;
            m_Leant = 0f;
        }

        /// <summary>Each hand a step on its way: started, followed, turned back, done.</summary>
        void Go(ref Hand hand, bool left, Transform wrist, float dt)
        {
            if (hand.Wanted)
            {
                if (hand.Tapping && (hand.Tapped += dt) >= HandContact.TapTime) hand.Tapping = false;
                if (hand.Touches || hand.Grips) Place(ref hand, left, wrist);
                hand.Whole = hand.Place;
                HoldOut(ref hand, left);
                var from = hand.DrawnKnown ? hand.Drawn : wrist.position;
                // a place with a mark of its own is the same place wherever it goes; one without is another one when it jumps
                bool another = !hand.Busy || hand.Back > 0f || hand.Pace.Mark != hand.Mark
                    || (hand.Pace.Mark == 0 && (hand.Place - hand.Path.To).sqrMagnitude > NewWay * NewWay);
                if (another)
                {
                    // (let go of a louvre for the thigh, the hand turned over and opened in one frame)
                    bool over = hand.Busy && hand.Back <= 0f && (hand.Touches || hand.Grips);
                    var (turn, shape) = (over ? TurnOf(hand) : null, over ? ShapeOf(hand) : null);
                    (hand.FromTurn, hand.FromShape) = (turn, shape);
                    hand.Fresh = !hand.Busy;
                    // (the arm is all the way's from where it was drawn; the turn was as much of it as the arm)
                    hand.Began = hand.Had;
                    hand.Began.Turned *= hand.Had.Weight;
                    // (from one place of a thing to another, a knob and beside it, it does not swing out again)
                    bool straight = hand.Busy && hand.Back <= 0f && !hand.Touches && !hand.Grips;
                    hand.Path = HandMotion.Path.Start(from, hand.DrawnKnown ? hand.Speed : Vector3.zero, hand.Place, hand.Width, straight ? Vector3.zero : Hover(hand, (hand.Place - from).magnitude));
                    if (hand.Pace.Time > 0f) hand.Path.Length = hand.Pace.Time;
                    hand.Path.Time = -hand.Pace.After;
                }
                else hand.Path.To = hand.Place;
                hand.Mark = hand.Pace.Mark;
                hand.Busy = true;
                hand.Back = 0f;
                hand.LastTurn = hand.Turn;
                hand.LastTurned = 1f - hand.Pace.HeldOut;
                hand.LastShape = hand.Shape;
                hand.Path.Time += dt;
                // (it leaves after the body: till then the arm is the take's, and it sets out from where that has it — held to where
                // the hand was when the body came near, the arms trailed behind one walking on; as it was drawn, on the bowed body)
                if (Waits(hand)) (hand.Path.From, hand.Path.Speed) = (from, Vector3.zero);
                return;
            }
            if (!hand.Busy) return;
            if (hand.Back <= 0f)
            {
                // let go: back to the take, as long as a reach of that length to a loose place (where the arm hangs)
                hand.BackTime = Mathf.Max(HandMotion.Duration((hand.Path.At - wrist.position).magnitude, BackWidth), HandMotion.BodyTime(hand.Drop, hand.Bow), HandMotion.MinTime);
                hand.Back = 1e-4f;
                hand.Began = hand.Had;
            }
            hand.Back += dt / hand.BackTime;
            if (hand.Back >= 1f) hand = new Hand { Drawn = hand.Drawn, Speed = hand.Speed, DrawnKnown = hand.DrawnKnown };
        }

        /// <summary>Where a primary move of <paramref name="distance"/> metres aims off its place: a touch's out along the surface's normal, another's as its owner has it (<see cref="ReachPace.Swing"/>).</summary>
        Vector3 Hover(in Hand hand, float distance) => !hand.Touches && !hand.Grips ? Vector3.ClampMagnitude(hand.Pace.Swing, distance * HandContact.HoverShare)
            : hand.Normal.normalized * HandContact.Stand((hand.ByPalm || hand.Grips ? HandContact.HoverPalm : HandContact.HoverTip) * m_Rig.transform.lossyScale.y, distance);

        /// <summary>
        /// Where a hand is drawn: on its way; let go of a touch or of what it swung round to, first off it the way it came (over the first
        /// <see cref="LiftShare"/> of the way back) while the arm goes back to the take — not dragged through a table top.
        /// </summary>
        Vector3 At(in Hand hand) => hand.Path.At + (hand.Back > 0f ? Hover(hand, float.MaxValue) * HandMotion.MinJerk(hand.Back / LiftShare) : Vector3.zero);

        /// <summary>The share of the way back the hand takes to come off the surface it touched.</summary>
        const float LiftShare = 0.4f;

        /// <summary>How the hand is turned now: as its place asks, come over from the turn at the place before.</summary>
        static Quaternion? TurnOf(in Hand hand) => hand is { FromTurn: { } from, LastTurn: { } to } ? Quaternion.Slerp(from, to, Over(hand)) : hand.LastTurn;

        /// <summary>...and its shape; one closed round a bar is a hook.</summary>
        static HandShape? ShapeOf(in Hand hand)
        {
            if (hand.LastShape is not { } to) return null;
            if (hand.FromShape is { } from) to = HandShape.Lerp(from, to, Over(hand));
            return hand.Had.Closed > 0f ? HandShape.Lerp(to, HandShape.Hooked, hand.Had.Closed) : to;
        }

        /// <summary>How far it has come over from the turn and the shape at the place before; let go half way, it stays as it is.</summary>
        static float Over(in Hand hand) => HandMotion.MinJerk(hand.Path.Done / ShapeLead);

        /// <summary>How big the place a hand let go of goes back to is, metres: loose, but not flung.</summary>
        const float BackWidth = 0.05f;

        /// <summary>It has not left the take's hand yet: the body goes first (<see cref="ReachPace.After"/>).</summary>
        static bool Waits(in Hand hand) => hand.Fresh && hand.Back <= 0f && hand.Path.Time < 0f;

        /// <summary>How much of its turn the hand has: with its shape, on the way; let go of a bar, the wrist is straight again long before the arm is back.</summary>
        static float Turned(in Hand hand) => hand.Back > 0f ? hand.Began.Turned * (hand.Grips ? 1f - HandMotion.MinJerk(hand.Back * hand.BackTime / WristBack) : 1f)
            : Mathf.Lerp(hand.Began.Turned, hand.LastTurned, HandMotion.MinJerk(hand.Path.Done / ShapeLead));

        /// <summary>A wrist bent by what the hand held straightens in this long, seconds: a door's leaf had folded it over, and it hung there bent through the leaf.</summary>
        const float WristBack = 0.15f;

        /// <summary>How much of the arm the way has (1 out there, easing to 0 on the way back; taken over from the take in <see cref="TakesOver"/>: at once, the elbow jumped).</summary>
        static float Weight(in Hand hand) => !hand.Busy || Waits(hand) ? 0f : hand.Back > 0f ? hand.Began.Weight * (1f - HandMotion.MinJerk(hand.Back))
            : hand.Fresh ? HandMotion.MinJerk(hand.Path.Time / Mathf.Max(1e-3f, Mathf.Min(TakesOver, hand.Path.Length * ShapeLead))) : 1f;

        /// <summary>The way takes the arm over from the take in this long, seconds (a quick one, by <see cref="ShapeLead"/> of its time).</summary>
        const float TakesOver = 0.12f;

        /// <summary>How much of a steady hand's help the body gives (it follows at its own pace: <see cref="Heavy"/>).</summary>
        static float SteadyWeight(in Hand hand) => !hand.Busy || Waits(hand) ? 0f : hand.Back > 0f ? 1f - HandMotion.MinJerk(hand.Back) : 1f;

        /// <summary>How much of the body's help the hand has now: the trunk is a little ahead of the hand (it starts first), and lets go with it.</summary>
        static float BodyWeight(in Hand hand) => !hand.Busy ? 0f : hand.Back > 0f ? 1f - HandMotion.MinJerk(hand.Back)
            : HandMotion.MinJerk(Mathf.Clamp01((hand.Path.Time + hand.Pace.After) / Mathf.Max(1e-3f, hand.Path.Length * BodyLead)));

        /// <summary>How much of its shape the hand has: formed by <see cref="ShapeLead"/> of the way's time, let go with the arm.</summary>
        static float ShapeWeight(in Hand hand) => !hand.Busy ? 0f : hand.Back > 0f ? hand.Began.Shaped * (1f - HandMotion.MinJerk(hand.Back))
            : Mathf.Lerp(hand.Began.Shaped, 1f, HandMotion.MinJerk(hand.Path.Done / ShapeLead));

        /// <summary>The share of a reach's time the hand takes to form its shape (Jeannerod: the grasp is shaped by about 70 % of the reach).</summary>
        const float ShapeLead = 0.7f;

        /// <summary>The share of a reach's time the body takes to bend.</summary>
        const float BodyLead = 0.8f;

        /// <summary>
        /// After the feet, the crouch and the body put under the view: each hand a step on its way, then the body bends for
        /// the hands' places — the hips go down for a low one, the trunk leans (the pelvis, the loins, the chest each their
        /// share) towards one out of reach and the hips go back — the feet kept where they stand, the head still looking
        /// where it looked (the neck takes the lean back).
        /// </summary>
        internal void Body()
        {
            m_EyesMoved = Vector3.zero;
            m_Leant = 0f;
            var rig = m_Rig;
            rig.BindBones();
            Going();
            if (rig.HandR != null) Go(ref m_Right, false, rig.HandR, rig.m_Dt);
            if (rig.m_HandL != null) Go(ref m_Left, true, rig.m_HandL, rig.m_Dt);
            var helpLeft = m_HelpLeft;
            var helpRight = m_HelpRight;
            m_HelpLeft = m_HelpRight = default; // (asked for every frame)
            m_BentLeft = m_BentRight = Vector3.zero;
            if (!m_Left.Busy && !m_Right.Busy && helpLeft.Weight <= 0f && helpRight.Weight <= 0f && m_Bent.Upright) { m_Bent = default; return; }
            var hips = rig.Hips;
            if (hips == null || rig.HeadBone == null) return;
            var help = ReachRules.Help.None;
            m_Leads = false;
            if (helpRight.Weight > 0f) m_HelpRight = Pick(ref help, false, helpRight);
            else Pick(ref help, false, ref m_Right);
            if (helpLeft.Weight > 0f) m_HelpLeft = Pick(ref help, true, helpLeft);
            else Pick(ref help, true, ref m_Left);
            if (help.Lean <= 0f && help.Drop <= 0f && m_Bent.Upright || !rig.HoldFeet()) return;
            var body = rig.transform;
            float size = body.lossyScale.y;
            var before = rig.EyesNow();
            var look = rig.HeadBone.rotation;
            var stands = new Stands(rig);
            Arm(true, out var stoodLeft, out _);
            Arm(false, out var stoodRight, out _);
            var bend = new Bent { Bow = help.Axis * help.Lean, Drop = help.Drop };
            // the loins and the chest bend about their own joints, higher than the hips: the shoulder came less far than the
            // rule had it — the rest is the hips' (asked again of the bones as they are then)
            for (int pass = 0; pass < LeanPasses && m_Leads; pass++)
            {
                Bend(bend, size);
                var axis = Vector3.zero;
                float more = !Arm(m_LeadsLeft, out var shoulder, out float arm) ? 0f : Mathf.Min(ReachRules.LeanFor(shoulder, arm, hips.position, body.up, size, m_LeadsTo, out axis) * m_LeadsShare, m_Most * m_LeadsShare - bend.Lean);
                stands.Put(rig);
                if (more < 0.5f) break;
                bend.Rest += axis * more;
            }
            m_Bent.Follow(bend, Heavy, rig.m_Dt);
            Bend(m_Bent, size);
            m_Leant = m_Bent.Lean;
            if (Arm(true, out var left, out _)) m_BentLeft = left - stoodLeft;
            if (Arm(false, out var right, out _)) m_BentRight = right - stoodRight;
            rig.PutFeetBack();
            rig.HeadBone.rotation = look;
            m_EyesMoved = rig.EyesNow() - before;
        }

        /// <summary>The trunk bent on its bones as they are: the hips down and back, the pelvis, the loins and the chest each their share of the bow, the rest of it the hips'.</summary>
        void Bend(in Bent bent, float size)
        {
            var rig = m_Rig;
            var hips = rig.Hips;
            var up = rig.transform.up;
            hips.position += ReachRules.HipsShift((bent.Bow + bent.Rest).normalized, up, bent.Lean, size) - up * bent.Drop;
            hips.rotation = About(bent.Rest) * About(bent.Bow * ReachRules.PelvisShare) * hips.rotation;
            var spine = rig.m_Spine;
            if (spine != null && spine != hips) spine.rotation = About(bent.Bow * ReachRules.LoinsShare) * spine.rotation;
            if (rig.Chest != null && rig.Chest != spine) rig.Chest.rotation = About(bent.Bow * ReachRules.ChestShare) * rig.Chest.rotation;
        }

        /// <summary>A turn given as its axis, as long as it is deep in degrees.</summary>
        static Quaternion About(Vector3 bow) => bow.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.AngleAxis(bow.magnitude, bow.normalized);

        /// <summary>
        /// How far the trunk is bent: the bow all of it shares, the rest of it (the hips' alone) — each its axis (world), as
        /// long as it is deep in degrees — and the hips' way down, metres.
        /// </summary>
        struct Bent
        {
            public Vector3 Bow, Rest;
            public float Drop;
            Vector3 m_BowRate, m_RestRate;
            float m_DropRate;

            public readonly float Lean => (Bow + Rest).magnitude;
            public readonly bool Upright => Bow.sqrMagnitude + Rest.sqrMagnitude < 0.01f && Drop < 0.001f;

            /// <summary>
            /// The trunk is heavier than the hands: it follows what they ask of it, slow at both ends — a new place, a key
            /// pressed after a look at it, a hand moved over never move it, and the view with it, in one frame.
            /// </summary>
            public void Follow(in Bent asked, float time, float dt)
            {
                if (dt <= 0f) return;
                Bow = Vector3.SmoothDamp(Bow, asked.Bow, ref m_BowRate, time, Mathf.Infinity, dt);
                Rest = Vector3.SmoothDamp(Rest, asked.Rest, ref m_RestRate, time, Mathf.Infinity, dt);
                Drop = Mathf.SmoothDamp(Drop, asked.Drop, ref m_DropRate, time, Mathf.Infinity, dt);
            }
        }

        Bent m_Bent;

        /// <summary>How long the trunk takes after what the hands ask of it, seconds (nine tenths of the way in twice that).</summary>
        const float Heavy = 0.12f;

        /// <summary>The trunk's bones as the take has them, to be put back.</summary>
        readonly struct Stands
        {
            readonly Vector3 m_At;
            readonly Quaternion m_Hips, m_Spine, m_Chest;

            public Stands(HumanRig rig)
            {
                (m_At, m_Hips) = (rig.Hips.position, rig.Hips.rotation);
                m_Spine = rig.m_Spine != null ? rig.m_Spine.localRotation : Quaternion.identity;
                m_Chest = rig.Chest != null ? rig.Chest.localRotation : Quaternion.identity;
            }

            public void Put(HumanRig rig)
            {
                if (rig.m_Spine != null) rig.m_Spine.localRotation = m_Spine;
                if (rig.Chest != null) rig.Chest.localRotation = m_Chest;
                rig.Hips.SetPositionAndRotation(m_At, m_Hips);
            }
        }

        /// <summary>How many times the lean is made good on the bones as they are.</summary>
        const int LeanPasses = 2;

        /// <summary>The hand that wants the most help this frame, how much of it, where it goes, and how far the trunk may lean for it, degrees.</summary>
        bool m_Leads, m_LeadsLeft;
        float m_LeadsShare, m_Most;
        Vector3 m_LeadsTo;

        /// <summary>The trunk leans no further than this for a quick press or a door taken in passing (<see cref="ReachPace.Steady"/>), degrees: the view does not sway with every key.</summary>
        const float SteadyLean = 5f;

        /// <summary>...as its owner has it: whose eyes are elsewhere sees the whole body bend for the thing, this far at most, degrees.</summary>
        const float SeenLean = 30f;

        /// <summary>An arm's shoulder, and its length.</summary>
        bool Arm(bool left, out Vector3 shoulder, out float arm)
        {
            var rig = m_Rig;
            Transform upper = left ? rig.m_UpperArmL : rig.m_UpperArmR, fore = left ? rig.m_ForearmL : rig.m_ForearmR, wrist = left ? rig.m_HandL : rig.HandR;
            shoulder = upper != null ? upper.position : default;
            arm = upper != null && fore != null && wrist != null ? (fore.position - upper.position).magnitude + (wrist.position - fore.position).magnitude : 0f;
            return arm > 0f;
        }

        /// <summary>Where a hand's shoulder is now and how long its arm is (world, metres): how far a thing is for it.</summary>
        internal bool ArmNow(bool left, out Vector3 shoulder, out float arm)
        {
            m_Rig.BindBones();
            return Arm(left, out shoulder, out arm);
        }

        /// <summary>The help for a hand on its way or at its place (a way just begun is given the time the body needs).</summary>
        void Pick(ref ReachRules.Help help, bool left, ref Hand hand)
        {
            if (!hand.Busy) return;
            bool steady = hand.Pace.Steady, seen = m_Rig.Eyes == null;
            float most = hand.Pace.Lean > 0f ? hand.Pace.Lean : !steady ? ReachRules.MostLean : seen ? SeenLean : SteadyLean;
            // (a quick hand's way is too short to bend by: the trunk goes at its own pace, and from one key to the next stays as it is)
            float share = steady ? SteadyWeight(hand) : BodyWeight(hand);
            float deepest = steady && (m_Rig.Crouches || !seen && !hand.Pace.Stoops) ? 0f : hand.Pace.Deepest > 0f ? hand.Pace.Deepest * m_Rig.m_Size : float.MaxValue;
            // (a low thing is out of reach just because the body has not gone down to it yet)
            var to = hand.Pace.Stoops ? hand.Whole : hand.Path.To;
            if (hand.Pace.Stoops || hand.Stooping && hand.Back > 0f)
            {
                // (from key to key: the rows of a pad are hand's breadths apart, the hips jumped up and down with every key)
                to = hand.StoopsFor = hand.Stooping ? Vector3.Lerp(hand.StoopsFor, to, 1f - Mathf.Exp(-StoopFollow * m_Rig.m_Dt)) : to;
                hand.Stooping = true;
                // (after the easing: before it, it came too late for a step of a quarter of a second)
                if (hand.Back <= 0f) to = SteppedUpTo(to, left);
            }
            else hand.Stooping = false;
            // (let go: no more help than it had — up from its knees, the body went down again after the low place its hand came from)
            if (hand.Back > 0f) (deepest, most) = (Mathf.Min(deepest, hand.Drop), Mathf.Min(most, hand.Bow));
            Pick(ref help, left, to, share, most, deepest, out var h);
            hand.Drop = h.Drop;
            hand.Bow = h.Lean;
            // a way just begun: as long as the body needs to bend for it, if that is longer than the arm's (and it has no time of its own)
            if (hand.Back <= 0f && hand.Pace.Time <= 0f && hand.Path.Time <= m_Rig.m_Dt + 1e-5f)
                hand.Path.Length = Mathf.Max(hand.Path.Length, HandMotion.BodyTime(h.Drop, h.Lean));
        }

        /// <summary>How fast a stooping body follows its hand from place to place, 1/s.</summary>
        const float StoopFollow = 6f;

        /// <summary>The help for a hand something else moves; on its way back, as a hand let go, no more than it had. What it had is kept for the next frame.</summary>
        Aided Pick(ref ReachRules.Help help, bool left, in Aided aided)
        {
            bool back = aided.Weight < aided.HadWeight;
            Pick(ref help, left, aided.Wrist, aided.Weight, back ? Mathf.Min(aided.Most, aided.Bow) : aided.Most, back ? aided.Drop : float.MaxValue, out var h);
            return new Aided { HadWeight = aided.Weight, Drop = h.Drop, Bow = h.Lean };
        }

        /// <summary>
        /// The more of the two hands' help, each as much as it has now (<paramref name="share"/>): the deeper drop and the further
        /// lean (with its way), for the place one goes to — <paramref name="most"/>: the trunk leans no further, degrees;
        /// <paramref name="deepest"/>: the hips go down no further, metres.
        /// </summary>
        void Pick(ref ReachRules.Help help, bool left, Vector3 to, float share, float most, float deepest, out ReachRules.Help h)
        {
            h = ReachRules.Help.None;
            if (!Arm(left, out var shoulder, out float arm)) return;
            var body = m_Rig.transform;
            // (down on the knees already: the hips stay where the take has them)
            h = ReachRules.For(shoulder, arm, m_Rig.Hips.position, body.position.y, body.up, body.lossyScale.y, to, most, m_Rig.Kneels ? 0f : deepest);
            float lean = h.Lean * share;
            if (!m_Leads || lean >= help.Lean) (m_Leads, m_LeadsLeft, m_LeadsTo, m_LeadsShare, m_Most) = (true, left, to, share, most);
            // (both hands ahead: between their two ways — bowing the one shoulder's way left the other behind, its arm straight)
            var axis = help.Axis * help.Lean + h.Axis * lean;
            float more = Mathf.Max(help.Lean, lean);
            help = new ReachRules.Help(Mathf.Max(help.Drop, h.Drop * share), more, axis.magnitude > 0.2f * more ? axis.normalized : lean >= help.Lean ? h.Axis : help.Axis);
        }

        /// <summary>After the held things' hands: each hand on a way to the way's place; then each hand's drawn place kept, and what was wanted forgotten till it is wanted again.</summary>
        internal void Arms()
        {
            var rig = m_Rig;
            if (m_Right.Busy) rig.ReachTo(false, PastTheEyes(m_Right), TurnOf(m_Right), Weight(m_Right), Turned(m_Right));
            if (m_Left.Busy) rig.ReachTo(true, PastTheEyes(m_Left), TurnOf(m_Left), Weight(m_Left), Turned(m_Left));
            Shape(false, ref m_Right);
            Shape(true, ref m_Left);
            Drawn(ref m_Right, rig.HandR, rig.m_Dt);
            Drawn(ref m_Left, rig.m_HandL, rig.m_Dt);
        }

        /// <summary>Where a hand is drawn (<see cref="At"/>): under its owner's eyes it goes round them (<see cref="HandMotion.RoundEyes"/>).</summary>
        Vector3 PastTheEyes(in Hand hand) => m_Rig.Eyes != null ? HandMotion.RoundEyes(At(hand), hand.Path.To, m_Rig.Eyes.position, m_Rig.transform.lossyScale.y, hand.Back) : At(hand);

        /// <summary>
        /// The hand takes its shape on the way, done well before it gets there (the grasp opens and forms in flight); on a
        /// touch the fingers keep off the surface (all of them on the palm's touch, all but the pressing index on a fingertip's).
        /// </summary>
        void Shape(bool left, ref Hand hand)
        {
            if (!hand.Busy) return;
            var fingers = m_Rig.Fingers;
            if (hand.LastShape is { } shape)
                fingers.Put(left, hand.FromShape is { } from ? HandShape.Lerp(from, shape, Over(hand)) : shape, ShapeWeight(hand));
            if (hand.Grips) fingers.Wrap(left, hand.Bar, hand.Point, Closed(hand));
            if (hand.Touches) fingers.KeepOff(left, hand.Point, hand.Normal, !hand.ByPalm, Weight(hand) * hand.LastTurned);
        }

        /// <summary>How far the fingers are closed round a bar: open on the way (and as long as it is out of reach), shut at its end; let go, they open first.</summary>
        static float Closed(in Hand hand) => hand.Back > 0f ? hand.Began.Closed * (1f - HandMotion.MinJerk(hand.Back / LiftShare))
            : hand.LastTurned * HandMotion.MinJerk((hand.Path.Done - ClosesFrom) / (1f - ClosesFrom));

        static void Drawn(ref Hand hand, Transform wrist, float dt)
        {
            hand.Wanted = false;
            hand.Had = !hand.Busy ? default : new Has { Weight = Weight(hand), Turned = Turned(hand), Shaped = ShapeWeight(hand), Closed = hand.Grips ? Closed(hand) : 0f };
            if (wrist == null) return;
            var now = wrist.position;
            hand.Speed = hand.DrawnKnown && dt > 1e-5f ? (now - hand.Drawn) / dt : Vector3.zero;
            hand.Drawn = now;
            hand.DrawnKnown = true;
        }
    }

    /// <summary>How a hand goes to a place when not at its own unhurried pace (<see cref="HumanRigReach"/>); nothing set: at its own.</summary>
    public struct ReachPace
    {
        /// <summary>How long the way takes, seconds (0: as long as a hand takes for such a way, and the body for its bend).</summary>
        public float Time;
        /// <summary>The hand leaves this long after the body has begun to bend for it, seconds.</summary>
        internal float After;
        /// <summary>
        /// Which place it is (not 0): the same mark is the same place however far it moves in a frame (a lever on a swinging
        /// door: the hand rides on it), another mark another place. 0: a place that jumps is another one.
        /// </summary>
        public int Mark;
        /// <summary>A key pressed, a door opened in passing: the owner's body does not help but for a touch of the trunk (their view does not sway with it); the others see it bend for the thing.</summary>
        internal bool Steady;
        /// <summary>The trunk leans no further than this, degrees (0: as far as it takes; steady: that touch).</summary>
        internal float Lean;
        /// <summary>Steady, but the thing may be low: the body goes down to it all the same, the knees too, under its owner's eyes as well — and stays down from one place to the next.</summary>
        internal bool Stoops;
        /// <summary>...the hips no further than this, metres of a person of scale 1 (0: as far as it takes).</summary>
        internal float Deepest;
        /// <summary>How far the thing is out of reach yet, 0…1: the hand is only held out to it, open, straight on its forearm (<see cref="HandWorkRules.HeldOut"/>).</summary>
        internal float HeldOut;
        /// <summary>The hand swings out this far on its way from where it hangs, and as it is let go, metres (world): round what it would go through (a knob above it). None: straight.</summary>
        internal Vector3 Swing;
    }
}
