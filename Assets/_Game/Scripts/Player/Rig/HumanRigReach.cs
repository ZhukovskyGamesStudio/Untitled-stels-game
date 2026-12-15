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
            /// <summary>A tap under way (<see cref="Tap"/>): seconds into it.</summary>
            public bool Tapping;
            public float Tapped;
            /// <summary>On a way to a place (or on its way back: <see cref="Back"/> &gt; 0).</summary>
            public bool Busy;
            public HandMotion.Path Path;
            /// <summary>Going back to the take: the share of the way back gone, and how long it takes, seconds.</summary>
            public float Back, BackTime;
            public Quaternion? LastTurn;
            /// <summary>How far the body went down and bowed for this hand's place (its way back takes as long as the body needs to come up).</summary>
            public float Drop, Bow;
            /// <summary>Where the hand was drawn last frame, and how fast it went (world).</summary>
            public Vector3 Drawn, Speed;
            public bool DrawnKnown;
        }

        Hand m_Left, m_Right;

        /// <summary>How far the body's help moved its eyes this frame.</summary>
        internal Vector3 m_EyesMoved;

        /// <summary>How far the trunk leant this frame, degrees (the reach stand's log: <c>HumanReachSheet</c>).</summary>
        internal float m_Leant;

        /// <summary>A place that jumps farther than this from where the hand was going gets a new way, metres (nearer: the way's end follows it).</summary>
        const float NewWay = 0.02f;

        /// <summary>
        /// A hand's wrist to <paramref name="wrist"/> this frame, turned to <paramref name="turn"/> (none: straight on its
        /// forearm); <paramref name="width"/>: how big the place is, metres (a key 0.02, a table top 0.15) — the finer, the slower the reach.
        /// </summary>
        public void Want(bool left, Vector3 wrist, Quaternion? turn, float width = 0.05f, HandShape? shape = null)
        {
            ref var hand = ref left ? ref m_Left : ref m_Right;
            hand.Wanted = true;
            hand.Touches = false;
            hand.Tapping = false;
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
        public void Touch(bool left, Vector3 point, Vector3 normal, HandShape shape, bool palm = false, float width = 0.02f)
        {
            ref var hand = ref left ? ref m_Left : ref m_Right;
            hand.Wanted = true;
            hand.Touches = true;
            hand.ByPalm = palm;
            hand.Point = point;
            hand.Normal = normal;
            hand.Shape = shape;
            hand.Width = width;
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

        /// <summary>Whether a hand is at its place: its way done, not on its way back.</summary>
        public bool There(bool left)
        {
            var hand = left ? m_Left : m_Right;
            return hand.Busy && hand.Back <= 0f && hand.Path.Done >= 1f;
        }

        /// <summary>Whether a hand's tap is under way.</summary>
        public bool Tapping(bool left) => (left ? m_Left : m_Right).Tapping;

        /// <summary>A touch made a place for the wrist and a turn for the hand, from the shoulder's way to the point (in by the tap's depth).</summary>
        void Place(ref Hand hand, bool left, Transform wrist)
        {
            var rig = m_Rig;
            var shoulder = left ? rig.m_UpperArmL : rig.m_UpperArmR;
            if (!rig.Fingers.Axes(left, out var along, out var palmLocal) || shoulder == null) { hand.Place = hand.Point; hand.Turn = null; return; }
            var approach = hand.Point - shoulder.position;
            Vector3 finger, palm;
            if (hand.ByPalm) HandContact.Flat(hand.Normal, approach, rig.transform.up, out finger, out palm);
            else HandContact.Tip(hand.Normal, approach, rig.transform.up, out finger, out palm);
            var turn = HandContact.Turn(along, palmLocal, finger, palm);
            var contact = hand.ByPalm ? rig.Fingers.PalmMiddle(left) : rig.Fingers.Tip(left, hand.Shape ?? HandShape.Point);
            float depth = HandContact.PressDepth * rig.transform.lossyScale.y * HandContact.Tap(hand.Tapped);
            hand.Place = HandContact.Wrist(hand.Point - hand.Normal.normalized * depth, turn, Vector3.Scale(contact, wrist.lossyScale));
            hand.Turn = turn;
        }

        /// <summary>The hand is on a way, or wanted somewhere.</summary>
        public bool Reaching(bool left) => left ? m_Left.Busy || m_Left.Wanted : m_Right.Busy || m_Right.Wanted;

        /// <summary>Nothing wanted any more and no way gone on (a frame the rig does not pose: dragged off).</summary>
        internal void Forget()
        {
            m_Left = m_Right = default;
            m_EyesMoved = Vector3.zero;
            m_Leant = 0f;
        }

        /// <summary>Each hand a step on its way: started, followed, turned back, done.</summary>
        void Go(ref Hand hand, bool left, Transform wrist, float dt)
        {
            if (hand.Wanted)
            {
                if (hand.Tapping && (hand.Tapped += dt) >= HandContact.TapTime) hand.Tapping = false;
                if (hand.Touches) Place(ref hand, left, wrist);
                var from = hand.DrawnKnown ? hand.Drawn : wrist.position;
                var off = Hover(hand, (hand.Place - from).magnitude);
                if (!hand.Busy || hand.Back > 0f)
                    hand.Path = HandMotion.Path.Start(from, hand.DrawnKnown ? hand.Speed : Vector3.zero, hand.Place, hand.Width, off);
                else if ((hand.Place - hand.Path.To).sqrMagnitude > NewWay * NewWay)
                    hand.Path = HandMotion.Path.Start(from, hand.Speed, hand.Place, hand.Width, off);
                else
                    hand.Path.To = hand.Place;
                hand.Busy = true;
                hand.Back = 0f;
                hand.LastTurn = hand.Turn;
                hand.LastShape = hand.Shape;
                hand.Path.Time += dt;
                return;
            }
            if (!hand.Busy) return;
            if (hand.Back <= 0f)
            {
                // let go: back to the take, as long as a reach of that length to a loose place (where the arm hangs)
                hand.BackTime = Mathf.Max(HandMotion.Duration((hand.Path.At - wrist.position).magnitude, BackWidth), HandMotion.BodyTime(hand.Drop, hand.Bow), HandMotion.MinTime);
                hand.Back = 1e-4f;
            }
            hand.Back += dt / hand.BackTime;
            if (hand.Back >= 1f) hand = new Hand { Drawn = hand.Drawn, Speed = hand.Speed, DrawnKnown = hand.DrawnKnown };
        }

        /// <summary>Where a touch's primary move of <paramref name="distance"/> metres aims off its surface: out along the normal (none without a touch).</summary>
        Vector3 Hover(in Hand hand, float distance) => !hand.Touches ? Vector3.zero
            : hand.Normal.normalized * HandContact.Stand((hand.ByPalm ? HandContact.HoverPalm : HandContact.HoverTip) * m_Rig.transform.lossyScale.y, distance);

        /// <summary>
        /// Where a hand is drawn: on its way; let go of a touch, first off the surface along its normal (over the first
        /// <see cref="LiftShare"/> of the way back) while the arm goes back to the take — not dragged through a table top.
        /// </summary>
        Vector3 At(in Hand hand) => hand.Path.At + (hand.Back > 0f ? Hover(hand, float.MaxValue) * HandMotion.MinJerk(hand.Back / LiftShare) : Vector3.zero);

        /// <summary>The share of the way back the hand takes to come off the surface it touched.</summary>
        const float LiftShare = 0.4f;

        /// <summary>How big the place a hand let go of goes back to is, metres: loose, but not flung.</summary>
        const float BackWidth = 0.05f;

        /// <summary>How much of the arm the way has (1 out there, easing to 0 on the way back).</summary>
        static float Weight(in Hand hand) => !hand.Busy ? 0f : hand.Back > 0f ? 1f - HandMotion.MinJerk(hand.Back) : 1f;

        /// <summary>How much of the body's help the hand has now: the trunk is a little ahead of the hand (it starts first), and lets go with it.</summary>
        static float BodyWeight(in Hand hand) => !hand.Busy ? 0f : hand.Back > 0f ? 1f - HandMotion.MinJerk(hand.Back) : HandMotion.MinJerk(hand.Path.Done / BodyLead);

        /// <summary>How much of its shape the hand has: formed by <see cref="ShapeLead"/> of the way's time, let go with the arm.</summary>
        static float ShapeWeight(in Hand hand) => !hand.Busy ? 0f : hand.Back > 0f ? 1f - HandMotion.MinJerk(hand.Back) : HandMotion.MinJerk(hand.Path.Done / ShapeLead);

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
            if (rig.HandR != null) Go(ref m_Right, false, rig.HandR, rig.m_Dt);
            if (rig.m_HandL != null) Go(ref m_Left, true, rig.m_HandL, rig.m_Dt);
            if (!m_Left.Busy && !m_Right.Busy) return;
            var hips = rig.Hips;
            if (hips == null || rig.HeadBone == null) return;
            var help = ReachRules.Help.None;
            float weight = 0f;
            Pick(ref help, ref weight, false, ref m_Right);
            Pick(ref help, ref weight, true, ref m_Left);
            if (weight <= 0f || !rig.HoldFeet()) return;
            var body = rig.transform;
            float size = body.lossyScale.y, lean = help.Lean * weight;
            var before = rig.EyesNow();
            var look = rig.HeadBone.rotation;
            hips.position += ReachRules.HipsShift(help.Axis, body.up, lean, size) - body.up * (help.Drop * weight);
            hips.rotation = Quaternion.AngleAxis(lean * ReachRules.PelvisShare, help.Axis) * hips.rotation;
            var spine = rig.m_Spine;
            if (spine != null && spine != hips) spine.rotation = Quaternion.AngleAxis(lean * ReachRules.LoinsShare, help.Axis) * spine.rotation;
            if (rig.Chest != null && rig.Chest != spine) rig.Chest.rotation = Quaternion.AngleAxis(lean * ReachRules.ChestShare, help.Axis) * rig.Chest.rotation;
            // the loins and the chest bend about their own joints, higher than the hips: the shoulder came less far than the
            // rule had it — the rest is the hips' (asked again of the bones as they are now)
            for (int pass = 0; pass < LeanPasses; pass++)
            {
                if (!Short(out var shoulder, out float arm, out var target)) break;
                float more = Mathf.Min(ReachRules.LeanFor(shoulder, arm, hips.position, body.up, size, target, out var axis) * weight, ReachRules.MostLean - lean);
                if (more < 0.5f) break;
                hips.position += ReachRules.HipsShift(axis, body.up, lean + more, size) - ReachRules.HipsShift(axis, body.up, lean, size);
                hips.rotation = Quaternion.AngleAxis(more, axis) * hips.rotation;
                lean += more;
            }
            m_Leant = lean;
            rig.PutFeetBack();
            rig.HeadBone.rotation = look;
            m_EyesMoved = rig.EyesNow() - before;
        }

        /// <summary>How many times the lean is made good on the bones as they are.</summary>
        const int LeanPasses = 2;

        /// <summary>The hand that wants the most help (the right one first): its shoulder, its arm's length, its place.</summary>
        bool Short(out Vector3 shoulder, out float arm, out Vector3 target)
        {
            var rig = m_Rig;
            bool left = !m_Right.Busy;
            var hand = left ? m_Left : m_Right;
            Transform upper = left ? rig.m_UpperArmL : rig.m_UpperArmR, fore = left ? rig.m_ForearmL : rig.m_ForearmR, wrist = left ? rig.m_HandL : rig.HandR;
            shoulder = upper != null ? upper.position : default;
            target = hand.Path.To;
            arm = upper != null && fore != null && wrist != null ? (fore.position - upper.position).magnitude + (wrist.position - fore.position).magnitude : 0f;
            return arm > 0f;
        }

        /// <summary>The more of the two hands' help: the deeper drop and the further lean (with its way), for the places they go to (a new way given the time the body needs).</summary>
        void Pick(ref ReachRules.Help help, ref float weight, bool left, ref Hand hand)
        {
            if (!hand.Busy) return;
            var rig = m_Rig;
            Transform upper = left ? rig.m_UpperArmL : rig.m_UpperArmR, fore = left ? rig.m_ForearmL : rig.m_ForearmR, wrist = left ? rig.m_HandL : rig.HandR;
            if (upper == null || fore == null || wrist == null) return;
            float arm = (fore.position - upper.position).magnitude + (wrist.position - fore.position).magnitude;
            var body = rig.transform;
            var h = ReachRules.For(upper.position, arm, rig.Hips.position, body.position.y, body.up, body.lossyScale.y, hand.Path.To);
            hand.Drop = h.Drop;
            hand.Bow = h.Lean;
            // a way just begun: as long as the body needs to bend for it, if that is longer than the arm's
            if (hand.Back <= 0f && hand.Path.Time <= rig.m_Dt + 1e-5f)
                hand.Path.Length = Mathf.Max(hand.Path.Length, HandMotion.BodyTime(h.Drop, h.Lean));
            help = new ReachRules.Help(Mathf.Max(help.Drop, h.Drop), Mathf.Max(help.Lean, h.Lean), h.Lean >= help.Lean ? h.Axis : help.Axis);
            weight = Mathf.Max(weight, BodyWeight(hand));
        }

        /// <summary>After the held things' hands: each hand on a way to the way's place; then each hand's drawn place kept, and what was wanted forgotten till it is wanted again.</summary>
        internal void Arms()
        {
            var rig = m_Rig;
            if (m_Right.Busy) rig.ReachTo(false, At(m_Right), m_Right.LastTurn, Weight(m_Right));
            if (m_Left.Busy) rig.ReachTo(true, At(m_Left), m_Left.LastTurn, Weight(m_Left));
            Shape(false, ref m_Right);
            Shape(true, ref m_Left);
            Drawn(ref m_Right, rig.HandR, rig.m_Dt);
            Drawn(ref m_Left, rig.m_HandL, rig.m_Dt);
        }

        /// <summary>
        /// The hand takes its shape on the way, done well before it gets there (the grasp opens and forms in flight); on a
        /// touch the fingers keep off the surface (all of them on the palm's touch, all but the pressing index on a fingertip's).
        /// </summary>
        void Shape(bool left, ref Hand hand)
        {
            if (!hand.Busy) return;
            var fingers = m_Rig.Fingers;
            if (hand.LastShape.HasValue) fingers.Put(left, hand.LastShape.Value, ShapeWeight(hand));
            if (hand.Touches) fingers.KeepOff(left, hand.Point, hand.Normal, !hand.ByPalm, Weight(hand));
        }

        static void Drawn(ref Hand hand, Transform wrist, float dt)
        {
            hand.Wanted = false;
            if (wrist == null) return;
            var now = wrist.position;
            hand.Speed = hand.DrawnKnown && dt > 1e-5f ? (now - hand.Drawn) / dt : Vector3.zero;
            hand.Drawn = now;
            hand.DrawnKnown = true;
        }
    }
}
