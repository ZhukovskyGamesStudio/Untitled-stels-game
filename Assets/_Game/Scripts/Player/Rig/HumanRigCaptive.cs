using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A knocked-out body a robot drags by the right ankle (the limbs trail, swept off the walls, laid on the floor under them), the arms and ankles held in a cocoon, the pull of tearing out of a net — after the animation.
    /// </summary>
    public sealed class HumanRigCaptive
    {
        readonly HumanRig m_Rig;

        internal HumanRigCaptive(HumanRig owner)
        {
            m_Rig = owner;
        }

        internal bool m_Dragged, m_DragKnown;

        Transform m_DragBy;

        internal Vector3 m_Grip, m_GripWas, m_DragHips, m_DragChest, m_DragHandL, m_DragHandR, m_DragFoot, m_DragHead, m_DragLocalAt, m_DragOutAt;

        System.Func<Vector3, Vector3, Vector3> m_Sweep;

        /// <summary>What a dragged body slides along and lies on: the house, not people or robots.</summary>
        const int HouseMask = Level.LevelMetrics.SolidMask & ~(Level.LevelMetrics.PlayersMask | Level.LevelMetrics.RobotsMask);
        static readonly RaycastHit[] s_DragWalls = new RaycastHit[12];

        Quaternion m_DragLocalTurn = Quaternion.identity, m_DragOutTurn = Quaternion.identity;

        internal float m_Drag, m_DragSlack, m_DragOut;

        System.Func<Vector3, float> m_FloorUnder;

        static readonly RaycastHit[] s_DragFloor = new RaycastHit[12];

        /// <summary>
        /// A robot drags this knocked-out body by the right ankle this frame (every frame; <see cref="LetGoOfDrag"/>):
        /// <paramref name="grip"/> — its hand, in the world; <paramref name="robot"/> — the robot (its colliders are not a floor).
        /// </summary>
        public void DragBy(Vector3 grip, Transform robot)
        {
            m_Grip = grip;
            m_DragBy = robot;
            m_Dragged = true;
        }

        /// <summary>The seconds a frame of the drag takes (a still picture sets it; zero or less: the game's own).</summary>
        [System.NonSerialized] internal float DragStep = -1f;

        /// <summary>Not dragged: the body eases back to where its player is.</summary>
        public void LetGoOfDrag() => m_Dragged = false;

        /// <summary>The drag has the body (its place is the drag's, not the player's).</summary>
        public bool Dragged => m_DragKnown;

        /// <summary>The floor under the dragged body's hips: where its player is kept.</summary>
        public Vector3 DragFloor => m_DragHips - Vector3.up * (DragRules.HipLift * m_Rig.transform.lossyScale.y);

        /// <summary>
        /// After the animation (the lying take), dragged: the hips, the chest and the wrists trail the robot's hand over the
        /// floor (<see cref="DragRules"/>), the whole body is laid where they are — feet first, on its back —, the right
        /// ankle goes into the hand, the arms after their wrists. Let go, the body eases back to its player's place.
        /// True while the drag has the body.
        /// </summary>
        internal bool Drag()
        {
            m_Rig.BindBones();
            float dt = DragStep > 0f ? DragStep : Time.deltaTime, size = m_Rig.transform.lossyScale.y;
            bool bones = m_Rig.Hips != null && m_Rig.Chest != null && m_Rig.FootR != null && m_Rig.m_ThighR != null && m_Rig.m_ShinR != null;
            if (!m_Dragged || !bones)
            {
                if (m_DragKnown)
                {
                    // let go: from where the drag left the body to the player's own place (not across the house: put in a cell, it is there at once)
                    m_DragKnown = false;
                    m_DragOutAt = m_Rig.transform.position;
                    m_DragOutTurn = m_Rig.transform.rotation;
                    m_Rig.transform.SetLocalPositionAndRotation(m_DragLocalAt, m_DragLocalTurn);
                    m_DragOut = (m_Rig.transform.position - m_DragOutAt).sqrMagnitude < DragRules.Jump * DragRules.Jump ? 1f : 0f;
                    if (m_DragOut <= 0f) m_Drag = 0f;
                }
                if (m_DragOut <= 0f) return false;
                m_DragOut = Mathf.MoveTowards(m_DragOut, 0f, dt / DragRules.Ease);
                m_Drag = m_DragOut;
                var parent = m_Rig.transform.parent;
                var homeAt = parent != null ? parent.TransformPoint(m_DragLocalAt) : m_DragLocalAt;
                var homeTurn = parent != null ? parent.rotation * m_DragLocalTurn : m_DragLocalTurn;
                if (m_DragOut <= 0f) { m_Rig.transform.SetPositionAndRotation(homeAt, homeTurn); return false; }
                float s = Mathf.SmoothStep(0f, 1f, m_DragOut);
                m_Rig.transform.SetPositionAndRotation(Vector3.Lerp(homeAt, m_DragOutAt, s), Quaternion.Slerp(homeTurn, m_DragOutTurn, s));
                if (bones) DragLimbs(size, false);
                return false; // (the rest of the pose as lying anywhere)
            }

            m_FloorUnder ??= FloorUnder;
            m_Sweep ??= Sweep;
            if (m_Rig.m_Neck == null && m_Rig.Animator != null && m_Rig.Animator.isHuman) m_Rig.m_Neck = m_Rig.Animator.GetBoneTransform(HumanBodyBones.Neck);
            float leg = (m_Rig.m_ShinR.position - m_Rig.m_ThighR.position).magnitude + (m_Rig.FootR.position - m_Rig.m_ShinR.position).magnitude;
            float trunk = (m_Rig.Chest.position - m_Rig.Hips.position).magnitude;
            if (!m_DragKnown)
            {
                // picked up as it lies: the drag starts from the pose it has
                m_DragKnown = true;
                if (m_DragOut <= 0f) { m_DragLocalAt = m_Rig.transform.localPosition; m_DragLocalTurn = m_Rig.transform.localRotation; }
                m_DragOut = 0f;
                m_DragHips = m_Rig.Hips.position;
                m_DragChest = m_Rig.Chest.position;
                m_DragHandL = m_Rig.m_HandL != null ? m_Rig.m_HandL.position : m_DragChest;
                m_DragHandR = m_Rig.HandR != null ? m_Rig.HandR.position : m_DragChest;
                m_DragFoot = m_Rig.FootL != null ? m_Rig.FootL.position : m_DragHips;
                m_DragHead = m_Rig.HeadBone != null ? m_Rig.HeadBone.position : m_DragChest;
                m_DragSlack = DragRules.Slack(m_DragHips, m_Grip, leg);
            }
            else if ((m_Grip - m_GripWas).sqrMagnitude > DragRules.Jump * DragRules.Jump)
            {
                DragRules.LayOut(m_Grip, m_DragBy != null ? -m_DragBy.forward : m_DragChest - m_DragHips, trunk, out m_DragHips, out m_DragChest);
                m_DragHandL = m_DragHandR = m_DragHead = m_DragChest;
                m_DragFoot = m_DragHips;
                m_DragSlack = 0f;
            }
            m_GripWas = m_Grip;
            m_Drag = Mathf.MoveTowards(m_Drag, 1f, dt / DragRules.Ease);

            float rope = DragRules.Rope(leg, ref m_DragSlack, dt);
            m_DragHips = DragRules.Hips(m_DragHips, m_Grip, rope, leg, DragRules.HipLift * size, m_FloorUnder, m_Sweep);
            m_DragChest = DragRules.Pull(m_DragChest, m_DragHips, trunk, DragRules.ChestLift * size, m_FloorUnder, true, m_Sweep);
            m_Rig.transform.rotation = DragRules.Lie(m_DragHips, m_DragChest, m_Rig.transform.rotation);
            m_Rig.transform.position += m_DragHips - m_Rig.Hips.position;
            DragLimbs(size, true);
            return true;
        }

        /// <summary>
        /// The dragged body's limbs: the right ankle in the robot's hand; the free leg after its ankle, which trails the hip
        /// on the floor within what a hip allows; each arm after its wrist trailing the shoulder; the head rolling after
        /// its own weight trailing the neck. <paramref name="pull"/>: the trailing points move (let go, they stay).
        /// </summary>
        internal void DragLimbs(float size, bool pull)
        {
            LimbIK.Reach(m_Rig.m_ThighR, m_Rig.m_ShinR, m_Rig.FootR, m_Grip, m_Rig.m_ShinR.position + Vector3.up * (0.5f * size), m_Drag);
            if (m_Rig.m_ThighL != null && m_Rig.m_ShinL != null && m_Rig.FootL != null)
            {
                float leg = (m_Rig.m_ShinL.position - m_Rig.m_ThighL.position).magnitude + (m_Rig.FootL.position - m_Rig.m_ShinL.position).magnitude;
                if (pull)
                {
                    m_DragFoot = DragRules.Pull(m_DragFoot, m_Rig.m_ThighL.position, leg * DragRules.LegTaut, DragRules.AnkleLift * size, m_FloorUnder, false, m_Sweep);
                    m_DragFoot = DragRules.Splay(m_DragFoot, m_Rig.m_ThighL.position, m_Rig.transform.forward, -m_Rig.transform.right, leg * 0.82f); // (limp: nearly straight, not drawn up)
                }
                // (on its back, limp: the knee falls out to its own side and lies near the floor — raised, the leg looked stood on)
                var knee = m_Rig.m_ShinL.position - m_Rig.transform.right * (0.5f * size) + Vector3.up * (0.04f * size);
                LimbIK.Reach(m_Rig.m_ThighL, m_Rig.m_ShinL, m_Rig.FootL, m_DragFoot, knee, m_Drag);
            }
            void Arm(bool left, Transform upper, Transform fore, Transform hand, ref Vector3 at)
            {
                if (upper == null || fore == null || hand == null) return;
                float arm = (fore.position - upper.position).magnitude + (hand.position - fore.position).magnitude;
                if (pull) at = DragRules.Pull(at, upper.position, arm * DragRules.ArmTaut, DragRules.HandLift * size, m_FloorUnder, false, m_Sweep);
                // (on its back: the elbow lies out to its own side, just off the floor)
                var elbow = fore.position + m_Rig.transform.right * ((left ? -0.3f : 0.3f) * size) + Vector3.up * (0.05f * size);
                LimbIK.Reach(upper, fore, hand, at, elbow, m_Drag);
            }
            Arm(true, m_Rig.m_UpperArmL, m_Rig.m_ForearmL, m_Rig.m_HandL, ref m_DragHandL);
            Arm(false, m_Rig.m_UpperArmR, m_Rig.m_ForearmR, m_Rig.HandR, ref m_DragHandR);
            if (m_Rig.m_Neck != null && m_Rig.HeadBone != null && m_Rig.Chest != null)
            {
                if (pull) m_DragHead = DragRules.Pull(m_DragHead, m_Rig.m_Neck.position, DragRules.HeadRope * size, DragRules.HeadLift * size, m_FloorUnder);
                var roll = Quaternion.Slerp(Quaternion.identity, DragRules.Loll(m_Rig.m_Neck.position - m_Rig.Chest.position, m_DragHead - m_Rig.m_Neck.position), m_Drag);
                // (half at the neck, the whole at the head)
                m_Rig.m_Neck.rotation = Quaternion.Slerp(Quaternion.identity, roll, 0.5f) * m_Rig.m_Neck.rotation;
                m_Rig.HeadBone.rotation = Quaternion.Slerp(Quaternion.identity, roll, 0.5f) * m_Rig.HeadBone.rotation;
            }
        }

        /// <summary>
        /// What is in a dragged point's way along the floor (walls, door frames, furniture; not a stair's riser or a
        /// threshold — the sweep runs a step over the floor —, not robots or players): where the point gets to, sliding
        /// along what it meets.
        /// </summary>
        internal Vector3 Sweep(Vector3 from, Vector3 to)
        {
            float size = m_Rig.transform.lossyScale.y, radius = 0.1f * size, over = 0.32f * size;
            var at = from;
            var move = new Vector3(to.x - from.x, 0f, to.z - from.z);
            for (int pass = 0; pass < 2; pass++)
            {
                float far = move.magnitude;
                if (far < 1e-4f) break;
                var dir = move / far;
                int n = Physics.SphereCastNonAlloc(at + Vector3.up * over, radius, dir, s_DragWalls, far + 0.01f, HouseMask, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                var normal = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    var h = s_DragWalls[i];
                    if (h.distance <= 0f || h.distance >= best || h.normal.y > 0.6f) continue; // (already inside it; a floor)
                    best = h.distance;
                    normal = h.normal;
                }
                if (best == float.MaxValue) { at += move; break; }
                float go = Mathf.Max(0f, best - 0.01f);
                at += dir * Mathf.Min(go, far);
                // the rest of the way along what it met
                normal.y = 0f;
                if (normal.sqrMagnitude < 1e-6f) break;
                move = Vector3.ProjectOnPlane(dir * (far - Mathf.Min(go, far)), normal.normalized);
            }
            return new Vector3(at.x, to.y, at.z);
        }

        /// <summary>
        /// The floor's height under a point of the dragged body (NaN: none): the highest thing to lie on within a step up
        /// from where the point is — a stair, not the sofa it is dragged past —, not a player or a robot.
        /// </summary>
        internal float FloorUnder(Vector3 point)
        {
            const float Over = 0.8f, StepUp = 0.4f;
            int n = Physics.RaycastNonAlloc(point + Vector3.up * Over, Vector3.down, s_DragFloor, Over + 1.5f, HouseMask, QueryTriggerInteraction.Ignore);
            float best = float.NaN;
            for (int i = 0; i < n; i++)
            {
                var h = s_DragFloor[i];
                if (h.normal.y < 0.5f || h.point.y > point.y + StepUp) continue;
                if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
            }
            return best;
        }

        /// <summary>
        /// After the animation, in a cocoon: the ankles together under the hips, side by side; the arms crossed on the chest,
        /// each wrist on the other side, the left forearm over the right (<see cref="HumanMath.WrappedWrist"/>,
        /// <see cref="HumanMath.WrappedAnkle"/>) — the cocoon's lumps of a wrapped body are made for that pose.
        /// </summary>
        internal void WrapLimbs()
        {
            if (!m_Rig.Wrapped || m_Rig.Chest == null) return;
            m_Rig.BindBones();
            float size = m_Rig.transform.lossyScale.y;
            var fwd = m_Rig.transform.forward;
            void Hand(bool left, Transform upper, Transform fore, Transform hand)
            {
                if (upper == null || fore == null || hand == null) return;
                var wrist = m_Rig.transform.TransformPoint(HumanMath.WrappedWrist(m_Rig.transform.InverseTransformPoint(m_Rig.Chest.position), left));
                var elbow = m_Rig.transform.TransformPoint(HumanMath.WrappedElbow(m_Rig.transform.InverseTransformPoint(m_Rig.Chest.position), left));
                LimbIK.Reach(upper, fore, hand, wrist, elbow);
            }
            void Foot(bool left, Transform thigh, Transform shin, Transform foot)
            {
                if (thigh == null || shin == null || foot == null) return;
                var keep = foot.rotation;
                var at = m_Rig.transform.TransformPoint(HumanMath.WrappedAnkle(m_Rig.transform.InverseTransformPoint(foot.position), left));
                LimbIK.Reach(thigh, shin, foot, at, shin.position + fwd * (0.5f * size));
                foot.rotation = Quaternion.AngleAxis(HumanMath.WrappedToesDown, m_Rig.transform.right) * keep; // hanging: the toes droop
            }
            Foot(true, m_Rig.m_ThighL, m_Rig.m_ShinL, m_Rig.FootL);
            Foot(false, m_Rig.m_ThighR, m_Rig.m_ShinR, m_Rig.FootR);
            Hand(true, m_Rig.m_UpperArmL, m_Rig.m_ForearmL, m_Rig.m_HandL);
            Hand(false, m_Rig.m_UpperArmR, m_Rig.m_ForearmR, m_Rig.HandR);
        }

        /// <summary>The middles of the closed hands, world space. False without a skeleton.</summary>
        internal bool Fists(out Vector3 left, out Vector3 right)
        {
            left = right = default;
            m_Rig.BindBones();
            if (m_Rig.m_HandL == null || m_Rig.HandR == null || m_Rig.m_ForearmL == null || m_Rig.m_ForearmR == null) return false;
            left = Fist(m_Rig.m_ForearmL, m_Rig.m_HandL);
            right = Fist(m_Rig.m_ForearmR, m_Rig.HandR);
            return true;
        }

        Vector3 Fist(Transform fore, Transform hand) => hand.position + (hand.position - fore.position).normalized * (0.08f * m_Rig.transform.lossyScale.y);

        /// <summary>
        /// The dressed body as capsules a net lies on, the head first. Measured on the dressed people: the bones run down the
        /// back, the face, the chest and the knees stand out before them. False without a skeleton.
        /// </summary>
        internal bool Limbs(System.Collections.Generic.List<Enemies.NetLimb> into)
        {
            into.Clear();
            m_Rig.BindBones();
            if (m_Rig.HeadBone == null || m_Rig.Chest == null || m_Rig.m_UpperArmL == null || m_Rig.m_UpperArmR == null || m_Rig.m_ThighL == null || m_Rig.m_ThighR == null
                || m_Rig.m_ShinL == null || m_Rig.m_ShinR == null || !Fists(out var fistL, out var fistR)) return false;
            float size = m_Rig.transform.lossyScale.y;
            void Add(Vector3 a, Vector3 b, float radius) => into.Add(new Enemies.NetLimb { A = a, B = b, Radius = radius * size });
            Vector3 armL = m_Rig.m_UpperArmL.position, armR = m_Rig.m_UpperArmR.position;
            var shoulders = (armL + armR) * 0.5f;
            var hips = (m_Rig.m_ThighL.position + m_Rig.m_ThighR.position) * 0.5f;
            var up = (shoulders - hips).normalized;
            var right = (armR - armL).normalized;
            var ahead = Vector3.Cross(right, up);
            var head = m_Rig.HeadBone.position;
            var crown = (head - shoulders + up * (0.3f * size)).normalized;
            var face = Vector3.Cross(right, crown).normalized * (0.035f * size);
            Add(head + face + crown * (0.08f * size), head + face + crown * (0.145f * size), 0.125f);
            foreach (float side in new[] { -0.075f, 0.075f })
                Add(hips + (right * side + ahead * 0.01f) * size, shoulders + (right * side + ahead * 0.015f - up * 0.07f) * size, 0.15f);
            Add(armL, armR, 0.09f);
            Add(armL, m_Rig.m_ForearmL.position, 0.07f);
            Add(armR, m_Rig.m_ForearmR.position, 0.07f);
            Add(m_Rig.m_ForearmL.position, fistL, 0.06f);
            Add(m_Rig.m_ForearmR.position, fistR, 0.06f);
            Leg(m_Rig.m_ThighL, m_Rig.m_ShinL);
            Leg(m_Rig.m_ThighR, m_Rig.m_ShinR);
            return true;

            void Leg(Transform thigh, Transform shin)
            {
                Add(thigh.position, shin.position, 0.1f);
                var foot = shin.childCount > 0 ? shin.GetChild(0).position : shin.position;
                Add(shin.position, foot, 0.085f);
                Add(foot, foot + Vector3.ProjectOnPlane(ahead, Vector3.up).normalized * (0.13f * size), 0.065f);
            }
        }

        /// <summary>
        /// After the animation, tearing out of a net: the chest twists and heaves with the pull, both hands hold the net
        /// before the face and drag it apart and back (<see cref="HumanMath.StrugglePull"/>, <see cref="HumanMath.StruggleWrist"/>) -
        /// before the owner's own eyes, so he sees his hands at it, and before the head of the body the others see.
        /// </summary>
        internal void StruggleLimbs()
        {
            if (m_Rig.m_Struggle <= 0f || m_Rig.Chest == null || m_Rig.HeadBone == null) return;
            m_Rig.BindBones();
            float size = m_Rig.transform.lossyScale.y, w = m_Rig.m_Struggle;
            float clock = m_Rig.StruggleClock >= 0f ? m_Rig.StruggleClock : Time.time;
            float pull = HumanMath.StrugglePull(clock), twist = HumanMath.StruggleTwist(clock);
            var up = m_Rig.transform.up;
            // the chest first (the shoulders go with it): turned to and fro, bent over the pull
            m_Rig.Chest.rotation = Quaternion.AngleAxis(twist * HumanMath.StruggleTwistAngle * w, up)
                             * Quaternion.AngleAxis((HumanMath.StruggleLean + pull * HumanMath.StruggleHeave) * w, m_Rig.transform.right) * m_Rig.Chest.rotation;
            var face = Quaternion.LookRotation(m_Rig.transform.forward, up);
            var from = m_Rig.Eyes != null ? m_Rig.Eyes.position : m_Rig.HeadBone.position;
            void Hand(bool left, Transform upper, Transform fore, Transform hand)
            {
                if (upper == null || fore == null || hand == null) return;
                var wrist = from + face * (HumanMath.StruggleWrist(left, pull, m_Rig.Eyes != null) * size);
                var elbow = fore.position + face * new Vector3((left ? -0.3f : 0.3f) * size, -0.2f * size, 0f);
                LimbIK.Reach(upper, fore, hand, wrist, elbow, w);
            }
            Hand(true, m_Rig.m_UpperArmL, m_Rig.m_ForearmL, m_Rig.m_HandL);
            Hand(false, m_Rig.m_UpperArmR, m_Rig.m_ForearmR, m_Rig.HandR);
        }
    }
}
