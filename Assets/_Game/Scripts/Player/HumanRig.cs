using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A rigged human shown in place of the player model (Tools/Blender/human.py; a humanoid Avatar on the
    /// common skeleton, <see cref="HumanSkeleton"/>). Purely visual: <see cref="PlayerController"/> feeds it the speed,
    /// crouch, downed state, what the body is busy with, the look pitch and whether the hand holds something every frame;
    /// it drives the Animator's layers (<see cref="HumanLayers"/>: the legs, the upper body, the head, the right hand's
    /// grip), carries the held thing in the right hand by IK (<see cref="OnIK"/>), and after the animation puts the feet
    /// on the floor, the hands and feet on a ladder's real rungs (<see cref="ClimbRules"/>, <see cref="LimbIK"/>), the
    /// held thing in the palm — or, in its owner's own view, the hand round the thing where the view holds it: the body
    /// seen from the first person is this very model, nothing is made for the view apart — and turns the head where the
    /// player looks. Its parts are named like the player model's (Body…, Accent…, Eye…) so
    /// <see cref="PlayerPaint.Paint"/> colours them per player.
    /// </summary>
    public class HumanRig : MonoBehaviour
    {
        HumanRigCaptive m_CaptivePart;
        HumanRigControls m_ControlsPart;
        HumanRigReach m_ReachPart;
        HumanRigFingers m_FingersPart;
        /// <summary>Dragged by an ankle, in a cocoon, tearing out of a net (<see cref="HumanRigCaptive"/>).</summary>
        public HumanRigCaptive Captive => m_CaptivePart ??= new HumanRigCaptive(this);
        /// <summary>The hands on the steering wheel and a safe's dial (<see cref="HumanRigControls"/>).</summary>
        public HumanRigControls Controls => m_ControlsPart ??= new HumanRigControls(this);
        /// <summary>A hand to a place in the world, the whole body helping (<see cref="HumanRigReach"/>).</summary>
        public HumanRigReach Reach => m_ReachPart ??= new HumanRigReach(this);
        /// <summary>A hand's shape on its bones (<see cref="HumanRigFingers"/>).</summary>
        public HumanRigFingers Fingers => m_FingersPart ??= new HumanRigFingers(this);

        public Animator Animator;
        [Tooltip("The head bone: tilted by the look pitch after the animation")]
        public Transform HeadBone;
        [Tooltip("How much of the look pitch the head follows")]
        [Range(0, 1)] [SerializeField] internal float HeadFollow = 0.7f;
        [Tooltip("The hips (the skeleton's root bone): moved up or down after the animation so the lower foot stands on the floor")]
        [SerializeField] internal Transform Hips;
        [SerializeField] internal Transform FootL, FootR;
        [Tooltip("The toes' bones (their origin is the ball of the foot): a foot standing on its ball is planted by it, not by its raised ankle")]
        [SerializeField] internal Transform ToeL, ToeR;
        [Tooltip("How high the ankle (the foot bone's origin) is over the sole when standing, metres in the rig's space (the builder measures it in the Idle take)")]
        [SerializeField] internal float AnkleHeight = 0.08f;
        [Tooltip("How high the ball of the foot (the toe bone's origin) is over the sole when standing, metres in the rig's space (the builder measures it in the Idle take)")]
        [SerializeField] internal float BallHeight = 0.02f;
        [Tooltip("The right hand and its finger bone: the held thing lies in the palm between them")]
        [SerializeField] internal Transform HandR, FingersR;
        [Tooltip("The chest's bone: the hand carries a thing before it, wherever the take puts it (standing, crouched, bowed)")]
        [SerializeField] internal Transform Chest;
        [Tooltip("Where the chest's bone is when standing, in the body's space (metres for the model's own size; the builder measures it in the Idle take)")]
        [SerializeField] internal Vector3 ChestStanding = new(0f, 1.25f, 0f);

        [Tooltip("The skin with the head on it: its owner, looking out of the head, sees a shadow of it only")]
        [SerializeField] internal SkinnedMeshRenderer Skin;
        [Tooltip("The head's skin is a part of its own (the arms are another) — nothing stands in for it in the own view")]
        [SerializeField] internal bool HeadAlone;
        [Tooltip("An older person's skin (head and hands in one part) without the head and the neck, on the same bones (off but for the owner's own view); none with HeadAlone")]
        [SerializeField] internal SkinnedMeshRenderer OwnSkin;

        [Tooltip("The department's person as the character editor's sliders over the one model (HumanLookRules.Save; human.py's sidecar presets)")]
        [SerializeField] internal string Preset = "";
        [Tooltip("The preset's hair colour (the model's hair is baked light and neutral: the look tints it)")]
        public Color PresetHairColour = new(0.2f, 0.14f, 0.1f);
        [Tooltip("The preset's eye colour (the iris is painted neutral: the look tints it)")]
        public Color PresetIrisColour = new(0.3f, 0.2f, 0.1f);
        [Tooltip("The model's own scale; the editor's height slider scales the rig's root over it")]
        [SerializeField] internal float ModelScale = 1f;

        static readonly int SkinAmountsId = Shader.PropertyToID("_SkinAmounts"), IrisColorId = Shader.PropertyToID("_IrisColor");

        /// <summary>The department's person (<see cref="Preset"/>).</summary>
        public HumanLook PresetLook => HumanLookRules.Load(Preset);

        /// <summary>The character editor's person on this rig now (<see cref="ApplyLook"/>).</summary>
        public HumanLook Look { get; private set; }

        /// <summary>
        /// A person (resolved: <see cref="HumanLookRules.Resolve"/>) on this rig: every skinned renderer's blend shapes by name
        /// (the model's own, the own view's, what the wardrobe put on — made on the same model, they carry the same
        /// shapes), the hair and the beard tinted their colour, the height. Call again after a wardrobe swap.
        /// </summary>
        public void ApplyLook(HumanLook look)
        {
            Look = look;
            var hair = HumanLookRules.HairColour(look, out var c) ? new Color(c.r, c.g, c.b) : PresetHairColour;
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = r.sharedMesh;
                if (mesh == null) continue;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                    r.SetBlendShapeWeight(i, 100f * HumanLookRules.ShapeWeight(look, mesh.GetBlendShapeName(i)));
                string slot = WardrobeRules.SlotOfPart(r.gameObject.name);
                if (slot == "hair" || slot == "beard")
                {
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", hair);
                    r.SetPropertyBlock(block);
                }
                else if (WardrobeRules.PartOf(r.gameObject.name) == "Sclera")
                {
                    r.GetPropertyBlock(block);
                    block.SetColor(IrisColorId, HumanLookRules.EyeColour(look, out var e) ? new Color(e.r, e.g, e.b) : PresetIrisColour);
                    r.SetPropertyBlock(block);
                }
                else if (WardrobeRules.PartOf(r.gameObject.name) == "AccentHead" || r == OwnSkin)
                {
                    // the skin's paint (Stealth/Skin): freckles, lips, the shadow round the eyes (no hair is painted: brows are cards)
                    r.GetPropertyBlock(block);
                    int p = HumanLookRules.FirstPaint;
                    block.SetVector(SkinAmountsId, new Vector4(HumanLookRules.Get(look, p), HumanLookRules.Get(look, p + 1), HumanLookRules.Get(look, p + 2), HumanLookRules.Get(look, p + 3)));
                    block.SetColor(IrisColorId, new Color(0.62f, 0.62f, 0.62f));     // (the skin's blue is the scalp, not an iris)
                    r.SetPropertyBlock(block);
                }
                else if (r.gameObject.name.StartsWith("Brows"))
                {
                    // the brows of hairs: the look's one of the four, the brows' colour
                    r.enabled = r.gameObject.name == "Brows" + (look.Brow - 1);
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", hair * 0.45f);
                    r.SetPropertyBlock(block);
                }
            }
            // (the height: the rig's root, which stands on the floor — scaled inside, round the model's own origin, the
            // person floated off the floor or sank into it)
            transform.localScale = Vector3.one * HumanLookRules.HeightScale(look);
        }

        /// <summary>The held thing's anchor this rig carries in its right hand (another player's; null: nothing to place).</summary>
        [System.NonSerialized] internal Transform Held;
        /// <summary>
        /// The owner's own view: the eyes this body hangs from. Every frame, after the animation, the body is moved so that
        /// its head is at them (a take leans and bobs the head away from the fixed camera: looking down, the player sees
        /// his own chest, arms and legs under him, never the back of his own head). Null: where the animation has it.
        /// </summary>
        [System.NonSerialized] internal Transform Eyes;
        /// <summary>
        /// The owner's own view: where the view holds the hand's thing (its anchor before the eyes: +Z ahead, the grip at its
        /// origin). The right hand goes to it and closes round it — the arm seen from the first person is the body's own.
        /// Null: nothing in the view's hand.
        /// </summary>
        [System.NonSerialized] internal Transform Grip;

        /// <summary>
        /// How the right hand holds the thing in <see cref="Grip"/> (null: the old way — a fist or a cupped palm at the
        /// anchor): the wrist goes where the grip has it and the fingers take its turns (<see cref="HeldGrip"/>).
        /// </summary>
        [System.NonSerialized] internal HeldGrip Hold;
        /// <summary>The left hand's grip of the same thing (the map, held in both hands), in the same frame; null: the left hand is free.</summary>
        [System.NonSerialized] internal HeldGrip HoldLeft;
        /// <summary>Where <see cref="Held"/> hangs from this body's eyes (another player's: <see cref="PlaceHeld"/>) — what its owner's view has it at.</summary>
        /// <summary>
        /// The left hand types on the keyboard the right one holds (<see cref="TypeOn"/>: the keyboard, <see cref="TypeBox"/>:
        /// its box in its own frame, the keys on its top; <see cref="TypeHand"/>: the baked typing hand).
        /// </summary>
        [System.NonSerialized] internal bool Types;
        [System.NonSerialized] internal Transform TypeOn;
        [System.NonSerialized] internal Bounds TypeBox;
        [System.NonSerialized] internal TypingHand TypeHand;
        /// <summary>The time the hands' work is played by (a still picture sets it; below zero: the game's own).</summary>
        [System.NonSerialized] internal float UseClock = -1f;
        [System.NonSerialized] internal Vector3 HeldAt = HeldGripRules.AnchorFromEyes;
        [System.NonSerialized] internal Quaternion HeldTurn = HeldGripRules.AnchorTurn;

        struct Ladder { public Vector3 Rungs, Facing; public float Zero; public bool On; }
        Ladder m_Ladder;
        float m_OnLadder, m_ClimbFeet;

        /// <summary>
        /// On a ladder this frame (<see cref="OffLadder"/> when not): a point on its rungs' line, the way a climber faces
        /// (flat), and the height of its rung zero — the rungs are <see cref="ClimbRules.RungSpacing"/> apart from there.
        /// The take is played by the body's height and the hands and feet go onto the real rungs.
        /// </summary>
        public void OnLadder(Vector3 rungs, Vector3 facing, float rungZero) =>
            m_Ladder = new Ladder { Rungs = rungs, Facing = facing.normalized, Zero = rungZero, On = true };

        public void OffLadder() => m_Ladder.On = false;

        /// <summary>A forearm and the bones that hold its skin back from its twist (<see cref="HumanSkeleton.ForearmUntwist"/>).</summary>
        [System.Serializable]
        public struct Forearm
        {
            [SerializeField] internal Transform Bone;
            [Tooltip("The bone's turn in the rest pose (the builder reads it from the pose the meshes are bound in): its twist is counted from there")]
            public Quaternion Rest;
            [Tooltip("Along the forearm, in the bone's own axes")]
            public Vector3 Axis;
            [SerializeField] internal Transform[] Twists;
            [SerializeField] internal Quaternion[] TwistsRest;
            [Tooltip("The hand's turn on this forearm in the rest pose (the builder reads it from the pose the meshes are bound in)")]
            [SerializeField] internal Quaternion HandRest;
        }

        [Tooltip("The forearms with their twist bones (filled by the builder; none: a model without them)")]
        [SerializeField] internal Forearm[] Forearms = new Forearm[0];

        /// <summary>
        /// After the animation and the IK: every forearm's twist bones turned back by their shares of the forearm's own
        /// turn about its length — the hand turns at the wrist, the elbow's skin stays (not a stick wrung at the elbow).
        /// </summary>
        void UntwistForearms()
        {
            foreach (var f in Forearms)
            {
                if (f.Bone == null || f.Twists == null) continue;
                var twist = LimbIK.Twist(Quaternion.Inverse(f.Rest) * f.Bone.localRotation, f.Axis);
                for (int i = 0; i < f.Twists.Length && i < HumanSkeleton.ForearmUntwist.Length; i++)
                    if (f.Twists[i] != null) f.Twists[i].localRotation = LimbIK.Untwist(twist, HumanSkeleton.ForearmUntwist[i]) * f.TwistsRest[i];
            }
        }

        /// <summary>An upper arm and the helper bone that carries the shoulder's skin part of its way (<see cref="HumanSkeleton.ArmHalfShare"/>).</summary>
        [System.Serializable]
        public struct ArmRoot
        {
            [SerializeField] internal Transform Bone;
            [Tooltip("The upper arm's turn in the rest pose (the builder reads it from the pose the meshes are bound in)")]
            public Quaternion Rest;
            public Transform Half;
            [SerializeField] internal Quaternion HalfRest;
        }

        [Tooltip("The upper arms with their helper bones (filled by the builder; none: a model without them)")]
        [SerializeField] internal ArmRoot[] ArmRoots = new ArmRoot[0];

        /// <summary>After the animation and the IK: each arm's helper bone turned its share of the upper arm's turn.</summary>
        void HalveArmRoots()
        {
            foreach (var a in ArmRoots)
                if (a.Bone != null && a.Half != null)
                    a.Half.localRotation = LimbIK.PartWay(a.Rest, a.Bone.localRotation, a.HalfRest, HumanSkeleton.ArmHalfShare);
        }

        internal Transform m_UpperArmL, m_ForearmL, m_HandL, m_UpperArmR, m_ForearmR, m_ThighL, m_ShinL, m_ThighR, m_ShinR;
        internal Transform m_KnuckleL, m_TipL, m_KnuckleR, m_TipR, m_ClavicleL, m_ClavicleR, m_Spine;
        bool m_BonesKnown;

        /// <summary>The owner lies knocked out (not carried off): the view is in the lying head's eyes (<see cref="FirstPerson"/>).</summary>
        [System.NonSerialized] internal bool LyingEyes;

        /// <summary>
        /// Laid on the back in a bed (the nurse's ward): after the lying take the head is turned face up, the crown towards
        /// the head end (<see cref="FaceTheCeiling"/>) — every peer sees the patient so, and the owner's lying view, which
        /// follows the face, looks at the ceiling (the user, 2026-12-15: the take's head turned aside showed the wall).
        /// </summary>
        [System.NonSerialized] internal bool FaceUp;

        /// <summary>After the animation, laid in a bed: the head straightened to look up at the ceiling (<see cref="FaceUp"/>).</summary>
        void FaceTheCeiling()
        {
            if (!FaceUp || !m_FaceKnown || HeadBone == null || Hips == null) return;
            var crown = HeadBone.position - Hips.position; // the top of the head: from the hips to the head, flat
            crown.y = 0f;
            if (crown.sqrMagnitude < 1e-4f) return;
            var now = Quaternion.LookRotation(HeadBone.rotation * m_FaceLocal, HeadBone.rotation * m_FaceUpLocal);
            HeadBone.rotation = Quaternion.LookRotation(Vector3.up, crown.normalized) * Quaternion.Inverse(now) * HeadBone.rotation;
        }

        bool m_LyingView, m_FaceKnown;

        /// <summary>How fast the view follows the falling head to its lying eyes (1/s).</summary>
        const float LyingEyeEase = 8f;

        Vector3 m_FaceLocal, m_FaceUpLocal;    // where the face looks and its up, in the head bone's frame (from the bind pose)

        internal void BindBones()
        {
            if (m_BonesKnown || Animator == null || !Animator.isHuman) return;
            m_BonesKnown = true;
            var head = Animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                // bound standing, facing the body's way: the face's axes as the head bone carries them
                var inv = Quaternion.Inverse(head.rotation);
                m_FaceLocal = inv * Animator.transform.forward;
                m_FaceUpLocal = inv * Animator.transform.up;
                m_FaceKnown = true;
            }
            // the eyes: the middle of the eyeballs in the head bone's own frame (they follow it rigidly), from the mesh's bind pose
            if (head != null)
                foreach (var eyes in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (WardrobeRules.PartOf(eyes.gameObject.name) != "Sclera" || eyes.sharedMesh == null) continue;
                    int bone = System.Array.IndexOf(eyes.bones, head);
                    var binds = eyes.sharedMesh.bindposes;
                    if (bone < 0 || bone >= binds.Length) continue;
                    m_EyesLocal = binds[bone].MultiplyPoint(eyes.sharedMesh.bounds.center);
                    m_EyesKnown = true;
                    break;
                }
            m_ClavicleL = Animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            m_ClavicleR = Animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            m_Spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
            m_UpperArmL = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            m_ForearmL = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            m_HandL = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            m_UpperArmR = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            m_ForearmR = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            m_ThighL = Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            m_ShinL = Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            m_ThighR = Animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            m_ShinR = Animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            m_KnuckleL = Animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            m_TipL = Animator.GetBoneTransform(HumanBodyBones.LeftMiddleDistal);
            m_KnuckleR = Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            m_TipR = Animator.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
        }

        /// <summary>The time since the last <see cref="AfterAnimation"/>, seconds.</summary>
        internal float m_Dt;

        /// <summary>How far the body was moved under the eyes last frame (<see cref="FirstPerson"/>): the hands' targets allow for it.</summary>
        internal Vector3 m_EyeShift, m_SeatEye;
        bool m_Seated, m_SeatEyeSet;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        static readonly int DownId = Animator.StringToHash("Down");
        static readonly int SitId = Animator.StringToHash("Sit");
        static readonly int PoseId = Animator.StringToHash("Pose");
        static readonly int ClimbId = Animator.StringToHash("ClimbPhase");
        static readonly int CupId = Animator.StringToHash("Cup");
        static readonly int StrideId = Animator.StringToHash("Stride");

        /// <summary>The held thing is a compact one: it lies in the open palm (a long one goes through the fist).</summary>
        [System.NonSerialized] internal bool Cupped;

        /// <summary>
        /// Spun into a spider's cocoon (it hangs upright round the body): standing, the legs together, the arms crossed on
        /// the chest, still — the standing take frozen once it is reached (lying in the Down take the body lay across the cocoon).
        /// </summary>
        [System.NonSerialized] internal bool Wrapped;
        bool m_Frozen;
        /// <summary>How far into the struggle with a net the limbs are (0..1, eased in and out).</summary>
        internal float m_Struggle;
        /// <summary>The time the struggle is played by (a still picture sets it; below zero: the game's own).</summary>
        public float StruggleClock { get; private set; } = -1f;

        /// <summary>
        /// How high the body's feet are over the ladder's rung zero, metres (on no ladder known to the rig: the climb summed
        /// since it took one): what the Climb take is played by and the feet and hands on the rungs are heard by
        /// (<see cref="ClimbRules.Contacts"/>).
        /// </summary>
        public float ClimbFeet => m_Ladder.On ? transform.position.y - m_Ladder.Zero : m_ClimbFeet;

        float m_Pitch, m_Yaw, m_Ground, m_Hold, m_Look, m_Type;
        internal Transform m_Neck;

        bool m_Planted, m_Holding, m_Crouching;
        float m_CrouchFit;
        static readonly RaycastHit[] s_Floor = new RaycastHit[6];

        /// <summary>The state of the player this frame. <paramref name="climb"/>: metres a second up the ladder (negative: down).</summary>
        /// <param name="yaw">The head's turn off the body, degrees, + to the right (the body held on the ladder or in a seat: <see cref="PlayerMotor.HeadYaw"/>).</param>
        public void Pose(float speed, bool crouching, bool downed, float pitch, bool seated = false, BodyPose pose = BodyPose.None, float climb = 0f,
                         bool holding = false, float yaw = 0f)
        {
            // in a cocoon: upright and still, the head straight (it does not look about) — not the lying take
            bool still = downed;
            if (Wrapped) { speed = 0f; crouching = false; seated = false; pose = BodyPose.None; holding = false; downed = false; }
            pose = HumanMath.Shown(pose, downed, seated);
            m_Yaw = HumanMath.HeadYaw(yaw, pose, still);
            m_Planted = HumanMath.Planted(downed, seated, pose);
            m_Crouching = crouching && !downed && !seated && pose == BodyPose.None;
            m_Seated = seated && !downed;
            m_Holding = HumanMath.Carries(holding, downed, seated && Controls.m_Driving, pose); // (a passenger's hand holds its thing; the driver's are on the wheel)
            m_Hold = Mathf.MoveTowards(m_Hold, m_Holding ? 1f : 0f, Time.deltaTime * 4f);
            m_Type = Mathf.MoveTowards(m_Type, Types && m_Holding ? 1f : 0f, Time.deltaTime * 5f);
            Controls.m_Wheel = Mathf.MoveTowards(Controls.m_Wheel, Controls.m_Driving && seated && !downed ? 1f : 0f, Time.deltaTime * HumanMath.WheelReachRate);
            Controls.m_Dial = Mathf.MoveTowards(Controls.m_Dial, Controls.m_Dialing && !seated && !downed ? 1f : 0f, Time.deltaTime * HumanMath.WheelReachRate);
            m_Pitch = HumanMath.HeadPitch(pitch, HumanMath.HeadShare(HeadFollow, pose), still);
            m_Look = pitch;
            m_ClimbFeet = pose == BodyPose.Ladder ? m_ClimbFeet + climb * Time.deltaTime : 0f;
            m_OnLadder = Mathf.MoveTowards(m_OnLadder, pose == BodyPose.Ladder ? 1f : 0f, Time.deltaTime * HumanMath.LadderReachRate);
            m_Struggle = Mathf.MoveTowards(m_Struggle, pose == BodyPose.Struggle ? 1f : 0f, Time.deltaTime * HumanMath.StruggleReachRate);
            if (Animator == null || !Animator.isActiveAndEnabled) return;
            // in a seat the body rides with the car: its speed is the car's, not a walk
            float walk = HumanMath.WalkSpeed(speed, seated || pose != BodyPose.None);
            Animator.SetFloat(SpeedId, walk, 0.1f, Time.deltaTime);
            // faster than the take steps: the steps quicken, the feet do not slide
            Animator.SetFloat(StrideId, HumanMath.StrideRate(walk, crouching), 0.1f, Time.deltaTime);
            Animator.SetBool(CrouchId, crouching && !downed && !seated && pose == BodyPose.None);
            Animator.SetBool(DownId, downed);
            Animator.SetBool(SitId, seated && !downed);
            Animator.SetInteger(PoseId, pose == BodyPose.Struggle ? (int)BodyPose.None : (int)pose); // (it stands: the rig moves the arms)
            // the Climb take by the body's height on the ladder: a step of each limb is two rungs (it is posed on them)
            Animator.SetFloat(ClimbId, HumanMath.ClimbShare(ClimbFeet, transform.lossyScale.y));
            // the cocoon freezes the body as it stands once the standing take is reached (not halfway up from lying)
            bool frozen = Wrapped && !Animator.IsInTransition(HumanLayers.Legs) && Animator.GetCurrentAnimatorStateInfo(HumanLayers.Legs).normalizedTime > 0.2f;
            if (frozen != m_Frozen) Animator.speed = frozen ? 0f : 1f;
            m_Frozen = frozen;
            // the right fingers close round the wheel's rim as they do round a handle (the fist, not the cupped palm)
            if (Animator.layerCount > HumanLayers.RightHand) Animator.SetLayerWeight(HumanLayers.RightHand, Mathf.Max(m_Hold, Mathf.Max(Controls.m_Wheel, Controls.m_Dial)));
            Animator.SetFloat(CupId, Cupped && Controls.m_Wheel <= 0f && Controls.m_Dial <= 0f ? 1f : 0f, 0.08f, Time.deltaTime);
        }

        /// <summary>Skips the blend of the hold (a still picture: Stealth → Human Pose Pictures).</summary>
        public void Settle()
        {
            m_OnLadder = Animator != null && Animator.GetInteger(PoseId) == (int)BodyPose.Ladder ? 1f : 0f;
            m_Hold = m_Holding ? 1f : 0f;
            m_Type = Types && m_Holding ? 1f : 0f;
            m_CrouchFit = m_Crouching ? 1f : 0f;
            Controls.m_Wheel = Controls.m_Driving ? 1f : 0f;
            if (Animator != null && Animator.layerCount > HumanLayers.RightHand) Animator.SetLayerWeight(HumanLayers.RightHand, Mathf.Max(m_Hold, Controls.m_Wheel));
            if (Animator != null) Animator.SetFloat(CupId, Cupped && Controls.m_Wheel <= 0f ? 1f : 0f);
        }

        /// <summary>
        /// The IK pass of a layer (<see cref="HumanIK"/> relays it): the upper body's carries what the hand holds before the
        /// chest (the right hand to <see cref="HumanSkeleton.Carry"/>, the elbow out to the side).
        /// </summary>
        public void OnIK(int layer)
        {
            if (Animator == null || !Animator.isHuman) return;
            var body = transform;
            float size = Animator.transform.lossyScale.y; // (a person's height is the model's scale)
            // before the chest where the take has it now (the bones still hold the last frame's pose here: near enough)
            var chest = Chest != null && size > 1e-4f ? body.InverseTransformPoint(Chest.position) / size : ChestStanding;
            Vector3 At(Vector3 standing) => body.position + body.rotation * (HumanSkeleton.CarryAt(standing, chest, ChestStanding) * size);
            if (layer == HumanLayers.UpperBody && Controls.m_Wheel > 0f)
            {
                Controls.OnTheWheel(size);
                return;
            }
            if (layer == HumanLayers.UpperBody && Controls.m_Dial > 0f)
            {
                Controls.OnTheDial(size);
                return;
            }
            if (layer == HumanLayers.UpperBody)
            {
                Animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
                Animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                Animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                Animator.SetIKPositionWeight(AvatarIKGoal.RightHand, m_Hold);
                Animator.SetIKRotationWeight(AvatarIKGoal.RightHand, m_Hold);
                Animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, m_Hold);
                if (m_Hold <= 0f) return;
                if (Grip != null)
                {
                    // the owner's own view: the hand where the view holds its thing, turned as the view is (the body is moved
                    // under the eyes after the animation: last frame's shift; LateUpdate then puts the grip there exactly)
                    if (Hold != null)
                    {
                        var wrist = Grip.position - m_EyeShift + Grip.rotation * Hold.Wrist;
                        Animator.SetIKPosition(AvatarIKGoal.RightHand, wrist);
                        Animator.SetIKRotation(AvatarIKGoal.RightHand, Grip.rotation * Hold.WristTurn);
                        Animator.SetIKHintPosition(AvatarIKHint.RightElbow, wrist + Grip.rotation * (HeldGripRules.ElbowFromWrist.normalized * (0.3f * size)));
                        return;
                    }
                    Animator.SetIKPosition(AvatarIKGoal.RightHand, Grip.position - m_EyeShift + Grip.rotation * (HumanSkeleton.GripToWrist * size));
                    Animator.SetIKRotation(AvatarIKGoal.RightHand, Grip.rotation * HumanSkeleton.CarryHand);
                    Animator.SetIKHintPosition(AvatarIKHint.RightElbow, Grip.position - m_EyeShift + Grip.rotation * (HumanSkeleton.GripElbow * size));
                    return;
                }
                Animator.SetIKPosition(AvatarIKGoal.RightHand, At(HumanSkeleton.Carry));
                Animator.SetIKRotation(AvatarIKGoal.RightHand, body.rotation * HumanSkeleton.CarryHand);
                Animator.SetIKHintPosition(AvatarIKHint.RightElbow, At(HumanSkeleton.CarryElbow));
            }
            // (the head's look is not an IK look-at: on this Avatar it bowed every head — the head is turned after the
            // animation instead, LateUpdate)
        }

        void LateUpdate() => AfterAnimation(Time.deltaTime);

        /// <summary>
        /// What the rig does to the pose the animator left (every frame in the game; a still picture's tool calls it after
        /// its own Animator.Update): the feet onto the floor, the owner's body under his eyes, the limbs onto a ladder's
        /// rungs, the head where the player looks, the hand to the thing the view holds or the thing into the hand.
        /// <paramref name="dt"/>: the time since the last call (a hand's way to a place goes by it: <see cref="HumanRigReach"/>).
        /// </summary>
        public void AfterAnimation(float dt)
        {
            m_Dt = dt;
            if (Captive.Drag())
            {
                // dragged by an ankle: the body is where the drag has it, limp — no feet to plant, no look to follow
                m_EyeShift = Vector3.zero;
                Reach.Forget();
                UntwistForearms();
                HalveArmRoots();
                return;
            }
            PlantFeet();
            FitCrouch();
            DrawKneesIn();
            Controls.FeetOnPedals(dt);
            FaceTheCeiling();
            TurnHead();
            FirstPerson();
            Reach.Body();
            ViewAtTheEyes();
            Captive.WrapLimbs();
            Captive.StruggleLimbs();
            OnTheRungs();
            Controls.GripTheRim();
            PlaceHeld();
            HoldInView();
            Reach.Arms();
            UntwistForearms();
            HalveArmRoots();
        }

        /// <summary>
        /// After the animation (over whatever the Head layer's take does): the head follows the look — turned with the neck
        /// (a share of the turn), then tipped about its own turned right. Before the view is put in its eyes: a head bowed
        /// to look down carries the eyes ahead and down with it.
        /// </summary>
        void TurnHead()
        {
            if (HeadBone == null || FaceUp || (Mathf.Approximately(m_Pitch, 0f) && Mathf.Approximately(m_Yaw, 0f))) return; // (in the bed the face stays up)
            if (m_Neck == null && Animator != null && Animator.isHuman) m_Neck = Animator.GetBoneTransform(HumanBodyBones.Neck);
            float neck = m_Neck != null ? m_Yaw * HumanMath.NeckShare : 0f;
            if (m_Neck != null && !Mathf.Approximately(neck, 0f)) m_Neck.rotation = Quaternion.AngleAxis(neck, transform.up) * m_Neck.rotation;
            var right = Quaternion.AngleAxis(m_Yaw, transform.up) * transform.right;
            HeadBone.rotation = Quaternion.AngleAxis(m_Pitch, right) * Quaternion.AngleAxis(m_Yaw - neck, transform.up) * HeadBone.rotation;
        }

        /// <summary>
        /// Where this body's eyes are now: the middle of its eyeballs, carried by the head bone (bowed, turned, wherever the
        /// pose has it) — the owner's view is there, and another player's held thing hangs before it.
        /// </summary>
        internal Vector3 EyesNow()
        {
            BindBones();
            return m_EyesKnown ? HeadBone.TransformPoint(m_EyesLocal) : HumanMath.ViewFrom(HeadBone.position, transform.forward, transform.lossyScale.y);
        }

        Vector3 m_EyesLocal;
        bool m_EyesKnown;

        /// <summary>
        /// After the animation, on a ladder: every hand and foot onto the rung <see cref="ClimbRules"/> gives it for the
        /// body's height (the take is posed by the same rule on rungs of the same spacing, so this only takes up what the
        /// person's size and the retargeting left): the fist's hollow round the rung, the ball of the foot on its top;
        /// between two rungs a limb comes off the ladder a little.
        /// </summary>
        void OnTheRungs()
        {
            if (m_OnLadder <= 0f || !m_Ladder.On) return;
            BindBones();
            float size = transform.lossyScale.y, feet = transform.position.y - m_Ladder.Zero;
            var across = Vector3.Cross(Vector3.up, m_Ladder.Facing);       // the climber's right
            Vector3 Spot(float height, float side, float off) =>
                new Vector3(m_Ladder.Rungs.x, m_Ladder.Zero + height, m_Ladder.Rungs.z) + across * side - m_Ladder.Facing * off;

            void Hand(bool left, Transform upper, Transform fore, Transform hand, Transform knuckle, Transform tip)
            {
                if (upper == null || fore == null || hand == null || knuckle == null || tip == null) return;
                ClimbRules.Limb(feet, ClimbRules.HandsOver * size, ClimbRules.Parity(true, left), out float h, out float lift);
                var rung = Spot(h, (left ? -1f : 1f) * ClimbRules.HandsApart * size, lift * ClimbRules.HandLift * size);
                var hollow = HumanMath.FistHollow(hand.position, knuckle.position, tip.position);
                var keep = hand.rotation;
                var elbow = fore.position - Vector3.up * (0.3f * size) + across * ((left ? -1f : 1f) * 0.15f * size);
                LimbIK.Reach(upper, fore, hand, hand.position + (rung - hollow), elbow, m_OnLadder);
                hand.rotation = keep;
            }

            void Foot(bool left, Transform thigh, Transform shin, Transform foot, Transform toe)
            {
                if (thigh == null || shin == null || foot == null || toe == null) return;
                ClimbRules.Limb(feet, ClimbRules.FeetOver * size, ClimbRules.Parity(false, left), out float h, out float lift);
                var rung = Spot(h + HumanMath.RungRadius + BallHeight * size, (left ? -1f : 1f) * ClimbRules.FeetApart * size,
                    lift * ClimbRules.FootLift * size - HumanMath.BallPastRung * size);
                var keep = foot.rotation;
                var knee = shin.position + m_Ladder.Facing * (0.5f * size);
                LimbIK.Reach(thigh, shin, foot, foot.position + (rung - toe.position), knee, m_OnLadder);
                foot.rotation = keep;
            }

            Hand(true, m_UpperArmL, m_ForearmL, m_HandL, m_KnuckleL, m_TipL);
            Hand(false, m_UpperArmR, m_ForearmR, HandR, m_KnuckleR, m_TipR);
            Foot(true, m_ThighL, m_ShinL, FootL, ToeL);
            Foot(false, m_ThighR, m_ShinR, FootR, ToeR);
        }

        // ------------------------------------------------------------------ dragged by an ankle

        /// <summary>
        /// After the animation: the right hand's grip exactly where the view holds its thing (<see cref="Grip"/>) — the
        /// elbow where an arm held before oneself has it (below the wrist, out and back:
        /// <see cref="HumanSkeleton.GripElbowFromWrist"/>), the arm solved between it and the shoulder where the body has it.
        /// </summary>
        void HoldInView()
        {
            if (Grip == null || m_Hold <= 0f || HandR == null || FingersR == null) return;
            BindBones();
            HandTo(false, Hold);
            if (HoldLeft != null) HandTo(true, HoldLeft);
            else TypeOnHeld();
        }

        /// <summary>
        /// After the right hand has its keyboard: the left hand's index finger from key to key on it
        /// (<see cref="HeldGripRules.Typing"/>) — the hand over the keys from the left, palm down, its fingertip on the
        /// keyboard's own top wherever the right hand holds it.
        /// </summary>
        void TypeOnHeld()
        {
            if (m_Type <= 0f || TypeOn == null || TypeHand == null || !TypeHand.Made || m_HandL == null) return;
            float size = transform.lossyScale.y;
            HeldGripRules.Typing(UseClock >= 0f ? UseClock : Time.time, out var key, out float lift);
            var up = TypeOn.up;
            var on = TypeOn.TransformPoint(new Vector3(TypeBox.center.x + key.x * TypeBox.extents.x, TypeBox.max.y, TypeBox.center.z + key.y * TypeBox.extents.z));
            var tip = on + up * (0.003f + lift * HeldGripRules.TapLift);
            // the hand comes over the keys from the body's left: its fingers on to the right and ahead, tipped down to the keys
            var body = Grip.rotation;
            var flat = Vector3.ProjectOnPlane(body * new Vector3(0.75f, 0f, 0.55f), up).normalized;
            const float Down = 38f * Mathf.Deg2Rad;
            var along = flat * Mathf.Cos(Down) - up * Mathf.Sin(Down);
            var palm = -up * Mathf.Cos(Down) - flat * Mathf.Sin(Down);
            var turn = HeldGripRules.Turn(TypeHand.Along, TypeHand.Palm, along, palm);
            HandAt(true, tip - turn * (TypeHand.Tip * size), turn, new Vector3(-0.5f, -0.6f, -0.6f), TypeHand.Fingers, m_Hold * m_Type);
        }

        /// <summary>A hand to its grip in <see cref="Grip"/>'s frame (the right one without a grip: its fist to the anchor, the old way).</summary>
        void HandTo(bool left, HeldGrip g)
        {
            Transform upperArm = left ? m_UpperArmL : m_UpperArmR, forearm = left ? m_ForearmL : m_ForearmR, hand = left ? m_HandL : HandR;
            if (upperArm == null || forearm == null || hand == null) return;
            float size = transform.lossyScale.y;
            var keep = g != null ? Grip.rotation * g.WristTurn : hand.rotation;
            var wrist = g != null ? Grip.position + Grip.rotation * g.Wrist : hand.position + (Grip.position - HeldSpot());
            var fromWrist = g != null ? HeldGripRules.ElbowFromWrist : HumanSkeleton.GripElbowFromWrist;
            if (left) fromWrist.x = -fromWrist.x;
            HandAt(left, wrist, keep, fromWrist, g?.Fingers, m_Hold);
        }

        /// <summary>
        /// A hand's wrist to a place and a turn in the world, its elbow <paramref name="fromWrist"/> of the wrist (in
        /// <see cref="Grip"/>'s frame), its fingers as given; <paramref name="weight"/> 0…1 from the pose as it is.
        /// </summary>
        void HandAt(bool left, Vector3 wrist, Quaternion keep, Vector3 fromWrist, Quaternion[] fingers, float weight)
        {
            Transform upperArm = left ? m_UpperArmL : m_UpperArmR, forearm = left ? m_ForearmL : m_ForearmR, hand = left ? m_HandL : HandR;
            if (upperArm == null || forearm == null || hand == null || weight <= 0f) return;
            float size = transform.lossyScale.y;
            float upper = (forearm.position - upperArm.position).magnitude, fore = (hand.position - forearm.position).magnitude;
            // (the elbow by the VIEW, not by the thing: a screwdriver turned in the hand swung the elbow up to the shoulder with it)
            var view = Eyes != null ? Eyes.rotation : Quaternion.AngleAxis(m_Look, transform.right) * transform.rotation;
            var elbow = wrist + view * fromWrist.normalized * fore;
            Girdle(left, upperArm, forearm, elbow, weight);
            // the wrist kept near straight: the elbow lifts and goes out until the forearm runs on in the hand's line (a hand
            // bent far back at the wrist under a hanging upper arm is what made the held things look held unnaturally)
            if (StraightForearm(forearm, hand, keep, out var along))
                elbow = LimbIK.EaseWrist(elbow, wrist, along, fore, upperArm.position, transform.up, WristEase, ElbowRise * size);
            LimbIK.Reach(upperArm, forearm, hand, wrist, elbow, weight);
            keep = Quaternion.Slerp(hand.rotation, keep, weight);
            TurnForearmWith(forearm, keep);
            hand.rotation = keep;
            CloseFingers(left, fingers, weight);
        }

        /// <summary>
        /// A hand to a place in the world (<see cref="HumanRigReach"/>), <paramref name="weight"/> of the way from where the
        /// take has it, turned as given (none: straight on its forearm): the elbow bending as an elbow does
        /// (<see cref="ReachRules.ElbowPole"/>, eased from the take's), the shoulder girdle going with the arm.
        /// </summary>
        internal void ReachTo(bool left, Vector3 wrist, Quaternion? turn, float weight)
        {
            Transform upperArm = left ? m_UpperArmL : m_UpperArmR, forearm = left ? m_ForearmL : m_ForearmR, hand = left ? m_HandL : HandR;
            if (upperArm == null || forearm == null || hand == null || weight <= 0f) return;
            float upper = (forearm.position - upperArm.position).magnitude, fore = (hand.position - forearm.position).magnitude;
            // part of the way from the take's hand: the elbow leans as the take has it, and as an elbow does out there
            // (ReachRules.ElbowPole: by the body's axes — never bent backwards on the way down to the hip)
            var target = Vector3.Lerp(hand.position, wrist, weight);
            var outward = left ? -transform.right : transform.right;
            Vector3 Hint() => Vector3.Lerp(forearm.position, ReachRules.ElbowPole(upperArm.position, target, transform.up, transform.forward, outward, upper), weight);
            LimbIK.Solve(upperArm.position, upper, fore, target, Hint(), out var elbow, out _);
            Girdle(left, upperArm, forearm, elbow, weight);
            var was = hand.rotation;
            LimbIK.Reach(upperArm, forearm, hand, target, Hint());
            if (turn.HasValue)
            {
                var keep = Quaternion.Slerp(was, turn.Value, weight);
                TurnForearmWith(forearm, keep);
                hand.rotation = keep;
                return;
            }
            foreach (var f in Forearms)
                if (f.Bone == forearm && f.HandRest != default)
                    hand.rotation = Quaternion.Slerp(was, forearm.rotation * f.HandRest, weight);
        }

        /// <summary>
        /// The shoulder girdle after an arm about to be swung to point at <paramref name="elbow"/> (the scapulohumeral rhythm,
        /// <see cref="ReachRules.GirdleLift"/>, <see cref="ReachRules.GirdleSwing"/>): the collar bone lifts and swings as much
        /// more (or less) than for the arm the take has, so a raised arm's shoulder rises with it — the same numbers posed the takes.
        /// </summary>
        void Girdle(bool left, Transform upperArm, Transform forearm, Vector3 elbow, float weight)
        {
            var clavicle = left ? m_ClavicleL : m_ClavicleR;
            if (clavicle == null || !upperArm.IsChildOf(clavicle)) return;
            Vector3 up = transform.up, ahead = transform.forward, hang = -up;
            Vector3 was = forearm.position - upperArm.position, now = elbow - upperArm.position;
            if (was.sqrMagnitude < 1e-8f || now.sqrMagnitude < 1e-8f) return;
            float lift = (ReachRules.GirdleLift(Vector3.Angle(hang, now)) - ReachRules.GirdleLift(Vector3.Angle(hang, was))) * weight;
            float swing = (ReachRules.GirdleSwing(Vector3.Dot(now.normalized, ahead)) - ReachRules.GirdleSwing(Vector3.Dot(was.normalized, ahead))) * weight;
            var outward = upperArm.position - clavicle.position;
            var turned = Vector3.RotateTowards(outward, lift >= 0f ? up : -up, Mathf.Abs(lift) * Mathf.Deg2Rad, 0f);
            turned = Vector3.RotateTowards(turned, swing >= 0f ? ahead : -ahead, Mathf.Abs(swing) * Mathf.Deg2Rad, 0f);
            clavicle.rotation = Quaternion.FromToRotation(outward, turned) * clavicle.rotation;
        }

        /// <summary>The shoulder put forward after a hand that does not get to <paramref name="wrist"/> by the arm alone (<see cref="ReachRules.Stretch"/>).</summary>
        internal void StretchTo(bool left, Vector3 wrist, float weight)
        {
            Transform clavicle = left ? m_ClavicleL : m_ClavicleR, upperArm = left ? m_UpperArmL : m_UpperArmR;
            Transform forearm = left ? m_ForearmL : m_ForearmR, hand = left ? m_HandL : HandR;
            if (clavicle == null || !upperArm.IsChildOf(clavicle)) return;
            float arm = (forearm.position - upperArm.position).magnitude + (hand.position - forearm.position).magnitude;
            float turn = ReachRules.Stretch(clavicle.position, upperArm.position, wrist, arm) * weight;
            if (turn <= 0f) return;
            var to = ReachRules.Stretched(clavicle.position, upperArm.position, wrist, turn);
            clavicle.rotation = Quaternion.FromToRotation(upperArm.position - clavicle.position, to - clavicle.position) * clavicle.rotation;
        }

        /// <summary>How far the elbow goes towards keeping the wrist straight (<see cref="LimbIK.EaseWrist"/>): 0 — as the pose has it, 1 — all the way.</summary>
        const float WristEase = 0.75f;
        /// <summary>The highest the elbow lifts over the shoulder for it, metres of a body of the model's size.</summary>
        const float ElbowRise = 0.1f;

        /// <summary>
        /// The forearm's direction (elbow to wrist, world) with which the hand turned to <paramref name="hand"/> would sit
        /// straight on it — the hand's rest on the forearm (<see cref="Forearm.HandRest"/>) taken back off the hand's turn.
        /// False for a forearm the builder wrote nothing for.
        /// </summary>
        bool StraightForearm(Transform forearm, Transform handBone, Quaternion hand, out Vector3 along)
        {
            along = default;
            foreach (var f in Forearms)
            {
                if (f.Bone != forearm || f.HandRest == default || f.Axis == Vector3.zero) continue;
                along = hand * Quaternion.Inverse(f.HandRest) * f.Axis;
                // (the axis may run either way along the bone: towards the wrist it is)
                if (Vector3.Dot(forearm.rotation * f.Axis, handBone.position - forearm.position) < 0f) along = -along;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The right forearm rolled about its own length as far as the hand (about to be turned to <paramref name="hand"/>)
        /// is turned about it: the reach only swings the arm's bones, so the forearm kept whatever roll the take and the
        /// swing left it — the hand, fixed in the view, then sat on a forearm rolled another way every time the look went
        /// up or down, and the wrist's skin wrung round with it. The wrist only bends and tips; the forearm carries the
        /// twist (its twist bones spread it to the elbow: <see cref="UntwistForearms"/>).
        /// </summary>
        void TurnForearmWith(Transform forearm, Quaternion hand)
        {
            foreach (var f in Forearms)
            {
                if (f.Bone != forearm || f.HandRest == default) continue;
                // the hand on the forearm now, from where it rests: its part about the forearm's length goes to the forearm
                var off = Quaternion.Inverse(forearm.rotation) * hand * Quaternion.Inverse(f.HandRest);
                forearm.localRotation *= LimbIK.Twist(off, f.Axis);
                return;
            }
        }

        Transform[] m_FingerBones, m_FingerBonesLeft;

        /// <summary>A hand's fingers as its grip has them (over whatever the hand's layer plays).</summary>
        void CloseFingers(bool left, Quaternion[] fingers, float weight)
        {
            if (fingers == null || fingers.Length < HeldGrip.FingerBones || Animator == null || !Animator.isHuman) return;
            ref var bones = ref left ? ref m_FingerBonesLeft : ref m_FingerBones;
            if (bones == null)
            {
                bones = new Transform[HeldGrip.FingerBones];
                for (int i = 0; i < bones.Length; i++) bones[i] = Animator.GetBoneTransform(HeldGrip.Bone(i, left));
            }
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation, fingers[i], weight);
        }

        /// <summary>After the animation and the feet: the owner's own body under his eyes (<see cref="Eyes"/>).</summary>
        void FirstPerson()
        {
            m_Standing = false;
            if (Eyes == null || HeadBone == null || Hips == null || Wrapped) { m_EyeShift = Vector3.zero; return; }
            if (LyingEyes && m_FaceKnown)
            {
                // knocked out: the body lies where it fell (pulled under the standing eyes, the view was inside its chest):
                // the view goes to the lying head's eyes and looks where its face looks — up at the ceiling, as a body lies
                m_EyeShift = Vector3.zero;
                float size = transform.lossyScale.y;
                var face = HeadBone.rotation * m_FaceLocal;
                var up = HeadBone.rotation * m_FaceUpLocal;
                var eyes = HeadBone.position + up * (HumanMath.EyesUp * size) + face * (HumanMath.EyesAhead * size);
                var look = Quaternion.LookRotation(face, up);
                float k = m_LyingView ? 1f - Mathf.Exp(-LyingEyeEase * Time.deltaTime) : 0.15f;
                m_LyingView = true;
                Eyes.SetPositionAndRotation(Vector3.Lerp(Eyes.position, eyes, k), Quaternion.Slerp(Eyes.rotation, look, k));
                return;
            }
            if (m_LyingView)
            {
                // up again: the view back in the head
                m_LyingView = false;
                Eyes.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            if (m_Seated)
            {
                // in a seat the body stays on it (pulled under the standing eyes it went back through the backrest and up off
                // the cushion): the view moves to the sitting head instead, a little ahead of it and over it — held in the
                // body's frame (it sits still in the car) and eased: the Sit take's breathing moved the head, and the head
                // the camera, so the whole dashboard shook back and forth on the drive
                m_EyeShift = Vector3.zero;
                var want = transform.InverseTransformPoint(HumanMath.SeatEyes(HeadBone.position, transform.forward, transform.up, transform.lossyScale.y));
                m_SeatEye = m_SeatEyeSet ? Vector3.Lerp(m_SeatEye, want, 1f - Mathf.Exp(-HumanMath.SeatEyeEase * Time.deltaTime)) : want;
                m_SeatEyeSet = true;
                Eyes.position = transform.TransformPoint(m_SeatEye);
                return;
            }
            m_SeatEyeSet = false;
            // (kept: the wheel's IK targets allow for last frame's shift)
            // (the body upright under the view: a bow to reach something carried the view with the head last frame, ViewLean)
            m_EyeShift = HumanMath.OwnShift(Eyes.position - ViewLean, EyesNow(), transform.forward, transform.lossyScale.y, m_Planted, m_OnLadder > 0f, -Eyes.forward.y);
            Hips.position += m_EyeShift;
            m_Standing = m_Planted;
        }

        bool m_Standing;

        /// <summary>
        /// After the body bent to help a hand reach (<see cref="HumanRigReach"/>): standing, the view is in these eyes — it
        /// comes to their height (<see cref="EyeHeight"/>, eased: a step's bob is the view's own) and goes level with a bowing
        /// head (<see cref="ViewLean"/>); <see cref="PlayerMotor"/> takes both.
        /// </summary>
        void ViewAtTheEyes()
        {
            if (!m_Standing) { EyeHeight = 0f; ViewLean = Vector3.zero; return; }
            m_Standing = false;
            ViewLean = Vector3.ProjectOnPlane(Reach.m_EyesMoved, transform.up);
            float over = EyesNow().y - transform.position.y;
            EyeHeight = EyeHeight > 0f ? Mathf.Lerp(EyeHeight, over, 1f - Mathf.Exp(-EyeHeightEase * Time.deltaTime)) : over;
        }

        /// <summary>
        /// The owner's body's own eyes over its feet, metres (0: not standing — on a ladder, in a seat, lying): where his view
        /// goes (<see cref="PlayerMotor"/>), so it looks out of the head and not out of the chin or the forehead.
        /// </summary>
        public float EyeHeight { get; private set; }
        /// <summary>
        /// How far the owner's body moved its eyes level this frame to help a hand reach (<see cref="HumanRigReach"/>, world):
        /// his view goes with them (<see cref="PlayerMotor"/>) — a person leaning over a table looks from over the table.
        /// </summary>
        public Vector3 ViewLean { get; private set; }
        /// <summary>How fast <see cref="EyeHeight"/> follows the head, 1/s: the crouch's sinking, not a step's bob.</summary>
        const float EyeHeightEase = 6f;

        /// <summary>
        /// After the animation and the feet, for everyone's view of the body: a crouching body brought down to
        /// <see cref="HumanMath.CrouchEyes"/> (the crouch take stands taller than the crouch capsule — its head was out of
        /// it), the feet kept where they stand and the knees bending for it.
        /// </summary>
        void FitCrouch()
        {
            m_CrouchFit = Mathf.MoveTowards(m_CrouchFit, m_Crouching ? 1f : 0f, Time.deltaTime * HumanMath.CrouchFitRate);
            if (m_CrouchFit <= 0f || HeadBone == null || Hips == null || FootL == null || FootR == null) return;
            BindBones();
            if (m_ThighL == null || m_ShinL == null || m_ThighR == null || m_ShinR == null) return;
            float size = transform.lossyScale.y;
            float eyes = EyesNow().y - transform.position.y;
            float drop = HumanMath.CrouchDrop(eyes, size, m_CrouchFit);
            if (drop <= 0f) return;
            if (!HoldFeet()) return;
            Hips.position -= transform.up * drop;
            PutFeetBack();
        }

        /// <summary>A passenger in a car's seat (the player's body sets it): his legs drawn in, see <see cref="DrawKneesIn"/>.</summary>
        [System.NonSerialized] internal bool Passenger;

        /// <summary>The floor under a passenger's feet over the body's root, metres (<see cref="Vehicles.CarSeat.Height"/>).</summary>
        [System.NonSerialized] internal float SeatFloor;

        /// <summary>
        /// After the animation, a passenger: his knees and feet drawn in to <see cref="HumanMath.KneesIn"/>, the hands on
        /// them with them — the Sit take's legs are as wide as a barrel by the fire lets them, in the car they went through
        /// the neighbour's, the gear console and the wheel's housing.
        /// </summary>
        void DrawKneesIn()
        {
            if (!Passenger || !m_Seated) return;
            BindBones();
            float size = transform.lossyScale.y;
            void Leg(Transform thigh, Transform shin, Transform foot, Transform upper, Transform fore, Transform hand, bool busy)
            {
                if (thigh == null || shin == null || foot == null) return;
                Vector3 In(Vector3 at)
                {
                    float side = Vector3.Dot(at - transform.position, transform.right) / size;
                    return transform.right * ((HumanMath.DrawnIn(side, HumanMath.KneesIn) - side) * size);
                }
                Vector3 knee = shin.position, ankle = foot.position, moved = In(knee);
                var turn = foot.rotation;
                // (a tall one's shins are longer than the seat is high: his soles on the floor, his knees up)
                var floor = transform.up * Mathf.Max(0f, SeatFloor + AnkleHeight * size - Vector3.Dot(ankle - transform.position, transform.up));
                LimbIK.Reach(thigh, shin, foot, ankle + In(ankle) + floor, knee + moved + (transform.forward + transform.up) * (0.5f * size));
                foot.rotation = turn;
                if (!busy && upper != null && fore != null && hand != null)
                    LimbIK.Reach(upper, fore, hand, hand.position + moved, fore.position - transform.forward * (0.3f * size));
            }
            Leg(m_ThighL, m_ShinL, FootL, m_UpperArmL, m_ForearmL, m_HandL, false);
            Leg(m_ThighR, m_ShinR, FootR, m_UpperArmR, m_ForearmR, HandR, m_Holding);
        }

        Vector3 m_FootAtL, m_FootAtR;
        Quaternion m_FootTurnL, m_FootTurnR;

        /// <summary>The feet's places and turns kept (false: the legs' bones are not known) — the hips are about to move.</summary>
        internal bool HoldFeet()
        {
            BindBones();
            if (FootL == null || FootR == null || m_ThighL == null || m_ShinL == null || m_ThighR == null || m_ShinR == null) return false;
            m_FootAtL = FootL.position;
            m_FootAtR = FootR.position;
            m_FootTurnL = FootL.rotation;
            m_FootTurnR = FootR.rotation;
            return true;
        }

        /// <summary>The hips moved: the feet back where <see cref="HoldFeet"/> kept them, the knees bending ahead for it.</summary>
        internal void PutFeetBack()
        {
            float size = transform.lossyScale.y;
            LimbIK.Reach(m_ThighL, m_ShinL, FootL, m_FootAtL, m_ShinL.position + transform.forward * (0.5f * size));
            LimbIK.Reach(m_ThighR, m_ShinR, FootR, m_FootAtR, m_ShinR.position + transform.forward * (0.5f * size));
            FootL.rotation = m_FootTurnL;
            FootR.rotation = m_FootTurnR;
        }

        /// <summary>
        /// After the animation and the feet: another player's held thing. With a grip (<see cref="Hold"/>) it hangs before
        /// this body's own eyes exactly where its owner's view has it — the anchor's place under the camera
        /// (<see cref="HeldGripRules.AnchorFromEyes"/>) counted from the head's bone, tipped with the whole look — and the
        /// hand is then brought to it as in the owner's view (<see cref="HoldInView"/>): what he sees and what the others
        /// see is one hold. Without a grip: in this body's right hand (in its closed fingers), facing the body's way.
        /// </summary>
        void PlaceHeld()
        {
            if (Held == null || HandR == null || FingersR == null || !m_Holding) return;
            if (Hold != null && HeadBone != null)
            {
                var look = Quaternion.AngleAxis(m_Look, transform.right) * transform.rotation;
                var eyes = EyesNow();
                Held.SetPositionAndRotation(eyes + look * HeldAt, look * HeldTurn);
                return;
            }
            Held.SetPositionAndRotation(HeldSpot(),
                Quaternion.AngleAxis(m_Pitch * 0.6f, transform.right) * transform.rotation);
        }

        /// <summary>Where the held thing's grip is, in the world: in the closed fingers of the right hand (<see cref="HumanMath.Grip"/>).</summary>
        public Vector3 HeldSpot() => HandR == null || FingersR == null ? transform.position + Vector3.up
            : HumanMath.Grip(HandR.position, FingersR.position, transform.up, Animator != null ? Animator.transform.lossyScale.y : 1f, Cupped);

        /// <summary>
        /// After the animation: the lower sole onto the floor under the body. The player's capsule floats a skin's width over
        /// the floor (and a body set down on a spot a few centimetres more), so the take alone left the feet in the air.
        /// A sole is where its foot stands — on its ankle's height when flat, on its ball when the heel is up
        /// (<see cref="HumanMath.Sole"/>); the body comes up at once and goes down slowly, so a run keeps its flight
        /// (<see cref="HumanMath.PlantFollow"/>).
        /// </summary>
        void PlantFeet()
        {
            if (Hips == null || FootL == null || FootR == null) return;
            float want = 0f;
            float floor = 0f;
            bool onFloor = m_Planted && Floor(transform.position, out floor);
            float size = transform.lossyScale.y;
            if (onFloor)
            {
                float sole = Mathf.Min(SoleOf(FootL, ToeL, size), SoleOf(FootR, ToeR, size));
                want = HumanMath.PlantShift(sole, floor, 0f);
            }
            m_Ground = HumanMath.PlantFollow(m_Ground, want, Time.deltaTime);
            if (Mathf.Abs(m_Ground) > 1e-4f) Hips.position += Vector3.up * m_Ground;
            if (onFloor)
            {
                Step(FootL, ToeL, size, ref m_DownL);
                Step(FootR, ToeR, size, ref m_DownR);
            }
            else m_DownL = m_DownR = true; // (lying, seated, on the rungs, in the air: the next step starts from standing)
        }

        bool m_DownL = true, m_DownR = true;

        /// <summary>
        /// A foot of the walking take came down on the floor under it (every peer, by the bones as the take has them):
        /// the sound director plays the step there — the step's sound is this foot's (<see cref="HumanMath.FootLands"/>).
        /// </summary>
        public static readonly Signal<HumanRig, Vector3> FootDown = new();

        /// <summary>One foot's sole over the floor under that foot (the hips already moved): a landing is raised.</summary>
        void Step(Transform foot, Transform toe, float size, ref bool down)
        {
            if (!Floor(foot.position, out float under)) return;
            float height = SoleOf(foot, toe, size) - under;
            if (HumanMath.FootLands(ref down, height, size)) FootDown.Raise(this, new Vector3(foot.position.x, under, foot.position.z));
        }

        float SoleOf(Transform foot, Transform toe, float size) =>
            HumanMath.Sole(foot.position.y, toe != null ? toe.position.y : float.PositiveInfinity, AnkleHeight * size, BallHeight * size);

        /// <summary>The floor under a point of the body (not the player's own colliders), within a step below its feet.</summary>
        bool Floor(Vector3 at, out float y)
        {
            y = 0f;
            var from = at + Vector3.up * 0.6f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, s_Floor, 1.0f, ~(1 << Level.LevelMetrics.CeilingLayer), QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            var owner = transform.parent != null ? transform.parent.root : transform;
            for (int i = 0; i < n; i++)
            {
                if (s_Floor[i].collider.transform.IsChildOf(owner)) continue;
                if (s_Floor[i].point.y > best) best = s_Floor[i].point.y;
            }
            if (float.IsNegativeInfinity(best)) return false;
            y = best;
            return true;
        }
    }
}
