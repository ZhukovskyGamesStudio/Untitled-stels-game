using Stealth.Configs;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// Plays a blow that knocks furniture open (<see cref="HitRules"/>) on <see cref="HumanRig"/>, by its own clock from the
    /// moment it hears of it — the same for the owner and for everyone who watches. The take of the blow
    /// (<see cref="BodyPose.Hit"/>, one for each <see cref="HitMove"/>) has the swing; as it lands the fist, the sole or the palm is put
    /// on the very spot of the piece (<see cref="HitRules.Meets"/>), the knees bending for a low top (<see cref="HitRules.Sink"/>).
    /// The body stands where the take has it and its owner's view goes along in its eyes (<see cref="Frees"/>).
    /// </summary>
    public sealed class HumanRigStrike
    {
        readonly HumanRig m_Rig;

        internal HumanRigStrike(HumanRig rig) => m_Rig = rig;

        static FurnitureHitSettings Settings => Tuning.Player.FurnitureHit;

        HandAct m_Act;
        Storage m_Storage;
        float m_Time;
        bool m_Landed;
        float m_Frees;
        Vector3 m_Shift; // how far the whole body is brought to the spot (world); let go of with the blow
        float m_Sinks;   // how far the hips go down for a low top, metres: the swinging shoulder does not jolt them (below 0: not known yet)

        /// <summary>A blow is on.</summary>
        internal bool On => m_Act.Job == HandJob.Hit;

        /// <summary>Which blow it is; its take's phase, 0…1 (<see cref="HitRules.Phase"/>); mirrored, by the left hand or leg. Kept after it: the take fades out from there.</summary>
        internal HitMove Move { get; private set; }
        internal float Phase { get; private set; }
        internal bool Mirrored { get; private set; }

        /// <summary>
        /// How far the body is let go of from under its owner's view (0…1): it swings where the take has it, and the view goes
        /// with its eyes — held under them, the lunge of a blow was taken back out of the body.
        /// </summary>
        internal float Frees => HandMotion.MinJerk(m_Frees);

        /// <summary>This is the blow the body strikes now, or none; asked every frame. <paramref name="at"/>: the very piece (a film of it, no house built).</summary>
        public void Play(HandAct act, Component at = null)
        {
            if (act.Job != HandJob.Hit) act = default;
            if (act.GoesOn(m_Act)) return;
            if (On && !m_Landed && m_Storage != null) m_Storage.Struck(0f); // (the key let go before it landed)
            m_Act = act;
            if (!On) return; // (the body is let go of, not dropped: Frees)
            m_Storage = at as Storage ?? Storage.ByIndex(act.Index);
            if (at == null && m_Storage != null && (m_Storage.transform.position - m_Rig.transform.position).sqrMagnitude > Farthest * Farthest) m_Storage = null; // (a number of another house)
            Move = HitRules.MoveOf(act.Count);
            Mirrored = act.Left;
            Phase = m_Time = 0f;
            m_Landed = false;
            m_Sinks = -1f;
            if (m_Storage != null) m_Storage.Struck(Settings.HoldTime + ToldWithin);
        }

        /// <summary>Nothing is struck from farther off than this, metres; the server's word that it is open comes within this long of the blow, seconds.</summary>
        const float Farthest = 5f, ToldWithin = 0.8f;

        /// <summary>One frame of it, before the rig is posed.</summary>
        public void Step(float dt)
        {
            m_Frees = Mathf.MoveTowards(m_Frees, On ? 1f : 0f, dt / FreesIn);
            if (!On)
            {
                if (m_Frees <= 0f) m_Storage = null;
                return;
            }
            m_Time += dt;
            Phase = HitRules.Phase(m_Time, Settings);
            if (m_Landed || Phase < HitRules.Contact) return;
            m_Landed = true;
            if (m_Storage != null) m_Storage.Knocked(Spot(out var at, out _, out _) ? at : m_Storage.transform.position + Vector3.up);
        }

        const float FreesIn = 0.18f;

        /// <summary>Where the blow lands (world), the piece's way out to the person, how high its top is (world), for this frame's place of the body, while it strikes and is let go of; false: nowhere (no top there to bring a fist down on).</summary>
        bool Spot(out Vector3 at, out Vector3 normal, out float top)
        {
            at = normal = default;
            top = 0f;
            if (m_Storage == null || !On && m_Frees <= 0f) return false;
            var piece = m_Storage.PieceFor(m_Rig.transform.position, out var on);
            float height = HitRules.Height(Move, piece);
            if (float.IsInfinity(height)) return false;
            normal = on.Normal;
            top = on.Point.y + piece.Top;
            at = on.Point + Vector3.up * height;
            if (Move == HitMove.Fist) at -= normal * Storage.TopIn;
            return true;
        }

        Transform Upper => Mirrored ? m_Rig.m_UpperArmL : m_Rig.m_UpperArmR;
        Transform Fore => Mirrored ? m_Rig.m_ForearmL : m_Rig.m_ForearmR;
        Transform Hand => Mirrored ? m_Rig.m_HandL : m_Rig.HandR;
        Transform Knuckle => Mirrored ? m_Rig.m_KnuckleL : m_Rig.m_KnuckleR;

        /// <summary>What of the body lands on the piece, where the pose has it now.</summary>
        Vector3 Lands(Vector3 ahead)
        {
            var rig = m_Rig;
            float size = rig.m_Size;
            var up = rig.transform.up;
            switch (Move)
            {
                case HitMove.Fist: return Vector3.Lerp(Hand.position, Knuckle.position, 0.6f) - up * (FistHalf * size);
                case HitMove.Slap: return Hand.TransformPoint(rig.Fingers.PalmMiddle(Mirrored));
                case HitMove.Kick: return (Mirrored ? rig.ToeL : rig.ToeR).position + ahead * (Sole * size);
                case HitMove.Hip: return rig.Hips.position + ahead * (HipHalf * size);
                default: return rig.EyesNow() + (ahead * ForeheadAhead + up * ForeheadUp) * size;
            }
        }

        // half a fist from its middle to the little finger's side; the ball's joint over the sole; the hips' middle to their
        // side in trousers; the forehead before and over the eyes: metres of a person of scale 1
        const float FistHalf = 0.043f, Sole = 0.035f, HipHalf = 0.175f, ForeheadAhead = 0.05f, ForeheadUp = 0.045f;

        bool HasBones
        {
            get
            {
                var rig = m_Rig;
                rig.BindBones();
                return rig.Hips != null && rig.HeadBone != null && Upper != null && Fore != null && Hand != null && Knuckle != null && (Mirrored ? rig.ToeL : rig.ToeR) != null;
            }
        }

        /// <summary>
        /// After the body has its place: the knees bend for a fist on a low top; the hip and the forehead are brought to the
        /// front by the whole body, the feet kept. A blow that ends lets go of it as of the body (<see cref="Frees"/>), from where it was.
        /// </summary>
        internal void Body()
        {
            if (!On && m_Frees <= 0f || !HasBones) return;
            if (On) m_Shift = Spot(out var at, out var normal, out _) ? ShiftTo(at, normal) : Vector3.zero;
            var shift = On ? m_Shift : m_Shift * Frees;
            if (shift.sqrMagnitude < 1e-8f || !m_Rig.HoldFeet()) return;
            m_Rig.Hips.position += shift;
            m_Rig.PutFeetBack();
        }

        /// <summary>How far the whole body is brought to the spot now (world).</summary>
        Vector3 ShiftTo(Vector3 at, Vector3 normal)
        {
            if (Move == HitMove.Fist)
            {
                float arm = (Fore.position - Upper.position).magnitude + (Hand.position - Fore.position).magnitude;
                var wrist = at + (Hand.position - Lands(-normal));
                float sink = HitRules.Sink(Upper.position, wrist, arm);
                m_Sinks = m_Sinks < 0f ? sink : Mathf.Lerp(m_Sinks, sink, 1f - Mathf.Exp(-SinkFollow * m_Rig.m_Dt));
                return m_Rig.transform.up * -(m_Sinks * HitRules.Sinks(Phase));
            }
            if (Move is not (HitMove.Hip or HitMove.Head)) return Vector3.zero;
            return -normal * (Mathf.Clamp(Vector3.Dot(Lands(-normal) - at, normal), -LeansMost, LeansMost) * HitRules.Meets(Phase));
        }

        /// <summary>How fast the hips follow what the arm needs of them, 1/s.</summary>
        const float SinkFollow = 8f;

        /// <summary>The whole body is brought no farther than this to the front, metres: the take is for a person of a middling size.</summary>
        const float LeansMost = 0.15f;

        /// <summary>After the arms: the fist, the palm or the sole onto the spot as it lands.</summary>
        internal void Limb()
        {
            float weight = HitRules.Meets(Phase) * (On ? 1f : Frees);
            if (weight <= 0f || Move is HitMove.Hip or HitMove.Head || !HasBones || !Spot(out var at, out var normal, out _)) return;
            var rig = m_Rig;
            Vector3 lands = Lands(-normal), side = Vector3.Cross(Vector3.up, normal), off = at - lands;
            // (it lands before the shoulder or the hip it comes from, not in the middle: only so far to a side as the piece is narrow)
            float aside = Vector3.Dot(off, side);
            off -= side * Mathf.Clamp(aside, -AsideFree, AsideFree);
            if (Move == HitMove.Kick)
            {
                Transform thigh = Mirrored ? rig.m_ThighL : rig.m_ThighR, shin = Mirrored ? rig.m_ShinL : rig.m_ShinR, foot = Mirrored ? rig.FootL : rig.FootR;
                if (thigh == null || shin == null || foot == null) return;
                var sole = foot.rotation;
                LimbIK.Reach(thigh, shin, foot, foot.position + off, shin.position + (rig.transform.up - normal) * (0.3f * rig.m_Size), weight);
                foot.rotation = sole;
                return;
            }
            var turn = Hand.rotation;
            LimbIK.Reach(Upper, Fore, Hand, Hand.position + off, Fore.position, weight);
            Hand.rotation = turn;
        }

        /// <summary>Last, in its owner's own view only: no hand of the blow comes up against the eyes (<see cref="HitRules.OffEyes"/>); two that hold one another go together.</summary>
        internal void OffTheEyes()
        {
            var eyes = m_Rig.Eyes;
            if (eyes == null || m_Frees <= 0f || !HasBones || m_Rig.m_HandL == null || m_Rig.m_KnuckleL == null) return;
            var rig = m_Rig;
            Vector3 left = Vector3.Lerp(rig.m_HandL.position, rig.m_KnuckleL.position, 0.6f), right = Vector3.Lerp(rig.HandR.position, rig.m_KnuckleR.position, 0.6f);
            float Off(Vector3 palm) => HitRules.OffEyes(Quaternion.Inverse(eyes.rotation) * (palm - eyes.position) / rig.m_Size) * rig.m_Size * Frees;
            float offL = Off(left), offR = Off(right), together = Mathf.InverseLerp(Apart, Clasped, (left - right).magnitude / rig.m_Size);
            Ahead(rig.m_UpperArmL, rig.m_ForearmL, rig.m_HandL, eyes.forward * Mathf.Max(offL, offR * together));
            Ahead(rig.m_UpperArmR, rig.m_ForearmR, rig.HandR, eyes.forward * Mathf.Max(offR, offL * together));
        }

        static void Ahead(Transform upper, Transform fore, Transform hand, Vector3 by)
        {
            if (upper == null || fore == null || by.sqrMagnitude < 1e-8f) return;
            var turn = hand.rotation;
            LimbIK.Reach(upper, fore, hand, hand.position + by, fore.position);
            hand.rotation = turn;
        }

        /// <summary>Two hands this near to each other hold one another; so far apart they do not, metres.</summary>
        const float Clasped = 0.14f, Apart = 0.3f;

        /// <summary>A blow lands up to this far to a side of the person's middle, metres.</summary>
        const float AsideFree = 0.16f;

        /// <summary>
        /// How far its owner's view goes with the eyes from over the body's middle (world, level): all of what the take has them
        /// off it, but no nearer to the front of a piece as high as they are than <see cref="ViewOff"/> — the forehead is on the door, the
        /// view is not in it. Over a lower one's top it goes all the way with them: held back, it looked out of the hood.
        /// </summary>
        internal Vector3 ViewGoes(Vector3 eyes, Vector3 bowed)
        {
            if (m_Frees <= 0f) return Vector3.zero;
            var goes = Vector3.ProjectOnPlane(eyes - bowed, m_Rig.transform.up);
            if (!Spot(out var at, out var normal, out float top)) return goes;
            float off = Vector3.Dot(m_Rig.transform.position + bowed + goes - at, normal);
            return goes + normal * (Mathf.Max(0f, ViewOff - off) * HitRules.InTheWay(top - m_Rig.transform.position.y - eyes.y));
        }

        const float ViewOff = 0.13f;
    }
}
