using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A rigged human shown in place of the player model (Tools/Blender/human.py; a humanoid Avatar on the
    /// common skeleton, <see cref="HumanSkeleton"/>). Purely visual: <see cref="PlayerController"/> feeds it the speed,
    /// crouch, downed state, what the body is busy with, the look pitch and whether the hand holds something every frame;
    /// it drives the Animator's layers (<see cref="HumanLayers"/>: the legs, the upper body, the head, the right hand's
    /// grip), brings the right hand to the held thing by IK (<see cref="OnIK"/>), and after the animation puts the feet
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
        HumanRigStrike m_StrikePart;
        /// <summary>A blow that knocks furniture open.</summary>
        public HumanRigStrike Strike => m_StrikePart ??= new HumanRigStrike(this);
        HumanRigEdge m_EdgePart;
        /// <summary>Both hands over an edge the body pulls itself up by.</summary>
        public HumanRigEdge Edge => m_EdgePart ??= new HumanRigEdge(this);
        HumanRigWork m_WorkPart;
        public HumanRigWork Work => m_WorkPart ??= new HumanRigWork(this);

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
        [Tooltip("The right hand's bone: it is brought to the held thing")]
        [SerializeField] internal Transform HandR;
        [Tooltip("The chest's bone: the hands on a wheel, on a dial, in a net and a cocoon are counted from it")]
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
        /// shapes), the hair drawn in under a head torch, the skin in its tone, the hair and the beard tinted their colour, the
        /// height. Call again after a wardrobe swap.
        /// </summary>
        public void ApplyLook(HumanLook look)
        {
            Look = look;
            var hair = HumanLookRules.HairColour(look, out var c) ? new Color(c.r, c.g, c.b) : PresetHairColour;
            var (tr, tg, tb) = HumanLookRules.SkinTone(look);
            string onHead = TryGetComponent<HumanWardrobe>(out var wardrobe) ? wardrobe.ItemIn("head") : null;
            var block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = r.sharedMesh;
                if (mesh == null) continue;
                if (r.gameObject.name.StartsWith("AccentHead"))
                {
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", new Color(tr, tg, tb));
                    r.SetPropertyBlock(block);
                }
                for (int i = 0; i < mesh.blendShapeCount; i++)
                    r.SetBlendShapeWeight(i, 100f * HumanLookRules.ShapeWeight(look, mesh.GetBlendShapeName(i), onHead));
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
                    // the skin's paint (Stealth/Skin): a woman's face's own colour, freckles, lips, the shadow round the eyes (no hair is painted: it is all cards)
                    r.GetPropertyBlock(block);
                    int p = HumanLookRules.FirstPaint;
                    block.SetVector(SkinAmountsId, new Vector4(HumanLookRules.Get(look, HumanLookRules.SexFace), HumanLookRules.Get(look, p + 1), HumanLookRules.Get(look, p + 2), HumanLookRules.Get(look, p + 3)));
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
        /// How the right hand holds the thing in <see cref="Grip"/>: the wrist goes where the grip has it and the fingers take
        /// its turns (<see cref="HeldGrip"/>). Given together with it.
        /// </summary>
        [System.NonSerialized] internal HeldGrip Hold;
        /// <summary>How far the held thing came to a hand that does not get to its place this frame, metres (<see cref="HoldInView"/>).</summary>
        [System.NonSerialized] internal float Came;

        /// <summary>
        /// The held tool at work on a thing of the world (a screwdriver on a screw): its working end goes there, the hand
        /// and the arm with it, the body helping (<see cref="PlaceTool"/>) — in its owner's view and in everyone else's.
        /// </summary>
        [System.NonSerialized] internal ToolAtWork Tool;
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
        /// <summary>The body's height scale for this pass of <see cref="AfterAnimation"/>: read once at its start (nothing in it scales the rig).</summary>
        internal float m_Size;

        /// <summary>How far the body was moved under the eyes last frame (<see cref="FirstPerson"/>): the hands' targets allow for it.</summary>
        internal Vector3 m_EyeShift, m_SeatEye;
        bool m_Seated, m_SeatEyeSet;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        static readonly int DownId = Animator.StringToHash("Down");
        static readonly int SitId = Animator.StringToHash("Sit");
        static readonly int PoseId = Animator.StringToHash("Pose");
        static readonly int HitMoveId = Animator.StringToHash("HitMove");
        static readonly int HitPhaseId = Animator.StringToHash("HitPhase");
        static readonly int HitLeftId = Animator.StringToHash("HitLeft");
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
        // where the right hand held its thing last, in the body's frame (the wrist, its turn, the elbow's side): let go, it eases away from there
        (Vector3 wrist, Quaternion turn, Vector3 elbow)? m_Held;
        internal Transform m_Neck;

        bool m_Planted, m_Holding, m_Crouching;
        /// <summary>Down on its knees at some low work: the hips are where the take has them.</summary>
        internal bool Kneels { get; private set; }
        /// <summary>Crouching: down already, the hips go no lower for a quick hand.</summary>
        internal bool Crouches => m_Crouching;
        float m_CrouchFit;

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
            bool free = pose is BodyPose.None or BodyPose.PullUp; // (the knees drawn in under the edge are the crouch)
            m_Crouching = crouching && !downed && !seated && free;
            Kneels = pose == BodyPose.Kneel;
            m_Seated = seated && !downed;
            m_Holding = HumanMath.Carries(holding, downed, seated && Controls.m_Driving, pose); // (a passenger's hand holds its thing; the driver's are on the wheel)
            m_Hold = Mathf.MoveTowards(m_Hold, m_Holding ? 1f : 0f, Time.deltaTime * 4f);
            m_Type = Mathf.MoveTowards(m_Type, Types && m_Holding ? 1f : 0f, Time.deltaTime * 5f);
            Controls.m_Wheel = Mathf.MoveTowards(Controls.m_Wheel, Controls.m_Driving && seated && !downed ? 1f : 0f, Time.deltaTime * HumanMath.WheelReachRate);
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
            Animator.SetBool(CrouchId, m_Crouching);
            Animator.SetBool(DownId, downed);
            Animator.SetBool(SitId, seated && !downed);
            Animator.SetInteger(PoseId, pose is BodyPose.Struggle or BodyPose.PullUp ? (int)BodyPose.None : (int)pose); // (it stands: the rig moves the arms)
            // the Climb take by the body's height on the ladder: a step of each limb is two rungs (it is posed on them)
            Animator.SetFloat(ClimbId, HumanMath.ClimbShare(ClimbFeet, transform.lossyScale.y));
            // a blow's take by its phase, by the hand or the leg it is struck with (none told yet: no take of one)
            Animator.SetInteger(HitMoveId, Strike.On ? (int)Strike.Move : -1);
            Animator.SetFloat(HitPhaseId, Strike.Phase);
            Animator.SetBool(HitLeftId, Strike.Mirrored);
            // the cocoon freezes the body as it stands once the standing take is reached (not halfway up from lying)
            bool frozen = Wrapped && !Animator.IsInTransition(HumanLayers.Legs) && Animator.GetCurrentAnimatorStateInfo(HumanLayers.Legs).normalizedTime > 0.2f;
            if (frozen != m_Frozen) Animator.speed = frozen ? 0f : 1f;
            m_Frozen = frozen;
            // the right fingers close round the wheel's rim as they do round a handle (the fist, not the cupped palm)
            if (Animator.layerCount > HumanLayers.RightHand) Animator.SetLayerWeight(HumanLayers.RightHand, Mathf.Max(m_Hold, Controls.m_Wheel));
            Animator.SetFloat(CupId, Cupped && Controls.m_Wheel <= 0f ? 1f : 0f, 0.08f, Time.deltaTime);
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
        /// The IK pass of a layer (<see cref="HumanIK"/> relays it): the upper body's brings the right hand to what it holds
        /// (<see cref="Hold"/>); let go, it comes away from where it was.
        /// </summary>
        public void OnIK(int layer)
        {
            if (Animator == null || !Animator.isHuman) return;
            var body = transform;
            float size = Animator.transform.lossyScale.y; // (a person's height is the model's scale)
            if (layer == HumanLayers.UpperBody && Controls.m_Wheel > 0f)
            {
                Controls.OnTheWheel(size);
                return;
            }
            if (layer == HumanLayers.UpperBody)
            {
                Animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
                Animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                Animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                if (m_Hold <= 0f) m_Held = null;
                else if (Grip != null && Hold != null)
                {
                    // (another's body: where it had the thing last frame, PlaceHeld — until then the thing hangs at the head, not
                    // tipped with the look, and an arm that set out for it there came short)
                    var (place, stands) = m_Placed is { } p ? (body.TransformPoint(p.at), body.rotation * p.turn) : (Grip.position, Grip.rotation);
                    // (the body is moved under the eyes after the animation: last frame's shift; HoldInView then puts the hand
                    // there exactly)
                    var at = place - m_EyeShift + stands * Hold.Wrist;
                    var side = at + stands * (HeldGripRules.ElbowFromWrist.normalized * (0.3f * size));
                    m_Held = (body.InverseTransformPoint(at), Quaternion.Inverse(body.rotation) * (stands * Hold.WristTurn), body.InverseTransformPoint(side));
                }
                float held = m_Held.HasValue ? m_Hold : 0f;
                Animator.SetIKPositionWeight(AvatarIKGoal.RightHand, held);
                Animator.SetIKRotationWeight(AvatarIKGoal.RightHand, held);
                Animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, held);
                if (m_Held is not { } hand) return;
                Animator.SetIKPosition(AvatarIKGoal.RightHand, body.TransformPoint(hand.wrist));
                Animator.SetIKRotation(AvatarIKGoal.RightHand, body.rotation * hand.turn);
                Animator.SetIKHintPosition(AvatarIKHint.RightElbow, body.TransformPoint(hand.elbow));
            }
            // (the head's look is not an IK look-at: on this Avatar it bowed every head — the head is turned after the
            // animation instead, LateUpdate)
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("HumanRig.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            AfterAnimation(Time.deltaTime);
        }

        /// <summary>
        /// What the rig does to the pose the animator left (every frame in the game; a still picture's tool calls it after
        /// its own Animator.Update): the feet onto the floor, the owner's body under his eyes, the limbs onto a ladder's
        /// rungs, the head where the player looks, the hand to the thing the view holds or the thing into the hand.
        /// <paramref name="dt"/>: the time since the last call (a hand's way to a place goes by it: <see cref="HumanRigReach"/>).
        /// </summary>
        public void AfterAnimation(float dt)
        {
            m_Dt = dt;
            m_Size = transform.lossyScale.y;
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
            m_AtThing = Work.AtThing || Controls.AtDial;
            Controls.AtDial = false;
            FirstPerson();
            if (AtTool) Reach.Help(false, ToolWrist(), Tool.Weight, Tool.Lean);
            Reach.Body();
            Strike.Body();
            ViewAtTheEyes();
            Captive.WrapLimbs();
            Captive.StruggleLimbs();
            OnTheRungs();
            Edge.Arms(dt);
            Controls.GripTheRim();
            PlaceHeld();
            PlaceTool();
            HoldInView();
            Reach.Arms();
            Strike.Limb();
            Strike.OffTheEyes();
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
            float size = m_Size, feet = transform.position.y - m_Ladder.Zero;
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
        /// <see cref="HeldGripRules.ElbowFromWrist"/>), the arm solved between it and the shoulder where the body has it.
        /// </summary>
        void HoldInView()
        {
            if (Grip == null || Hold == null || m_Hold <= 0f || HandR == null) return;
            BindBones();
            HandTo(false, Hold);
            // (past the reach of the arm and its shoulder — a short person looking up — the thing comes to the hand: short of
            // it the fingers stood in the thing; whoever gives the thing its place does so every frame)
            Came = 0f;
            if (HoldLeft == null && m_UpperArmR != null && m_ForearmR != null)
            {
                var way = Grip.position + Grip.rotation * Hold.Wrist - m_UpperArmR.position;
                float arm = (m_ForearmR.position - m_UpperArmR.position).magnitude + (HandR.position - m_ForearmR.position).magnitude;
                Came = Mathf.Max(0f, way.magnitude - arm * LimbIK.MaxReach) * m_Hold * (1f - Tool.Weight);
                Grip.position -= way.normalized * Came;
            }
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
            float size = m_Size;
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

        /// <summary>A hand to its grip in <see cref="Grip"/>'s frame.</summary>
        void HandTo(bool left, HeldGrip g)
        {
            var fromWrist = HeldGripRules.ElbowFromWrist;
            if (left) fromWrist.x = -fromWrist.x;
            HandAt(left, Grip.position + Grip.rotation * g.Wrist, Grip.rotation * g.WristTurn, fromWrist, g.Fingers, m_Hold);
        }

        /// <summary>
        /// A hand's wrist to a place and a turn in the world, its elbow <paramref name="fromWrist"/> of the wrist (in
        /// <see cref="Grip"/>'s frame), its fingers as given; <paramref name="weight"/> 0…1 from the pose as it is.
        /// </summary>
        void HandAt(bool left, Vector3 wrist, Quaternion keep, Vector3 fromWrist, Quaternion[] fingers, float weight)
        {
            Transform upperArm = left ? m_UpperArmL : m_UpperArmR, forearm = left ? m_ForearmL : m_ForearmR, hand = left ? m_HandL : HandR;
            if (upperArm == null || forearm == null || hand == null || weight <= 0f) return;
            float size = m_Size;
            float upper = (forearm.position - upperArm.position).magnitude, fore = (hand.position - forearm.position).magnitude;
            // (the elbow by the VIEW, not by the thing: a screwdriver turned in the hand swung the elbow up to the shoulder with it)
            var view = Eyes != null ? Eyes.rotation : Quaternion.AngleAxis(m_Look, transform.right) * transform.rotation;
            if (!left && AtTool) view = Quaternion.Slerp(view, FacesTool, Tool.Weight); // (a tool at a thing: the arm is turned to it, wherever the look goes)
            var elbow = wrist + view * fromWrist.normalized * fore;
            Girdle(left, upperArm, forearm, elbow, weight);
            // the wrist kept near straight: the elbow lifts and goes out until the forearm runs on in the hand's line (a hand
            // bent far back at the wrist under a hanging upper arm is what made the held things look held unnaturally)
            if (StraightForearm(forearm, hand, keep, out var along))
                elbow = LimbIK.EaseWrist(elbow, wrist, along, fore, upperArm.position, transform.up, HeldGripRules.WristEase, HeldGripRules.ElbowRise * size);
            // (the open map is wider than the arms are long, and a thing held before eyes that look up is out of an arm's
            // reach: short of its place the hand stopped with its fingers in the thing)
            float forward = HoldLeft != null ? 1f : !left && AtTool ? Tool.Weight : 0f;
            StretchTo(left, wrist, weight * Mathf.Max(forward, ReachRules.Raised(wrist - upperArm.position, transform.up, transform.forward)));
            LimbIK.Reach(upperArm, forearm, hand, wrist, elbow, weight);
            keep = Quaternion.Slerp(hand.rotation, keep, weight);
            TurnForearmWith(forearm, keep);
            hand.rotation = keep;
            CloseFingers(left, fingers, weight);
        }

        /// <summary>
        /// A hand to a place in the world (<see cref="HumanRigReach"/>), <paramref name="weight"/> of the way from where the
        /// take has it, turned as given (none: straight on its forearm; <paramref name="turned"/>: that much of the turn, the
        /// rest straight): the elbow bending as an elbow does (<see cref="ReachRules.ElbowPole"/>, eased from the take's), the
        /// shoulder girdle going with the arm.
        /// </summary>
        internal void ReachTo(bool left, Vector3 wrist, Quaternion? turn, float weight, float turned = 1f)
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
            StretchTo(left, target, weight);
            var was = hand.rotation;
            LimbIK.Reach(upperArm, forearm, hand, target, Hint());
            var straight = was;
            foreach (var f in Forearms)
                if (f.Bone == forearm && f.HandRest != default) straight = forearm.rotation * f.HandRest;
            var keep = Quaternion.Slerp(was, turn.HasValue ? Quaternion.Slerp(straight, turn.Value, turned) : straight, weight);
            if (turn.HasValue && turned > 0f) TurnForearmWith(forearm, keep);
            hand.rotation = keep;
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
            m_Standing = m_SitsUp = false;
            if (Eyes == null || HeadBone == null || Hips == null || Wrapped) { AsItsOwnerHasIt(); return; }
            if (LyingEyes && m_FaceKnown)
            {
                // knocked out: the body lies where it fell (pulled under the standing eyes, the view was inside its chest):
                // the view goes to the lying head's eyes and looks where its face looks — up at the ceiling, as a body lies
                m_EyeShift = Vector3.zero;
                float size = m_Size;
                var face = HeadBone.rotation * m_FaceLocal;
                var up = HeadBone.rotation * m_FaceUpLocal;
                var eyes = HeadBone.position + up * (HumanMath.EyesUp * size) + face * (HumanMath.EyesAhead * size);
                var look = Quaternion.LookRotation(face, up);
                float k = m_LyingView ? 1f - Mathf.Exp(-LyingEyeEase * m_Dt) : 0.15f;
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
            if (m_Seated && AtDesk)
            {
                // in the chair at a console: the body stays on it, the view goes to the sitting head's eyes as to a standing one's
                // (ViewAtTheEyes) and looks at the screens from there; as far as the body was moved under it standing, it is let go of
                m_EyeShift = Vector3.MoveTowards(m_EyeShift, Vector3.zero, SettleSpeed * m_Dt);
                Hips.position += m_EyeShift;
                m_SeatEyeSet = false;
                m_SitsUp = true;
                return;
            }
            if (m_Seated)
            {
                // in a seat the body stays on it (pulled under the standing eyes it went back through the backrest and up off
                // the cushion): the view moves to the sitting head instead, a little ahead of it and over it — held in the
                // body's frame (it sits still in the car) and eased: the Sit take's breathing moved the head, and the head
                // the camera, so the whole dashboard shook back and forth on the drive
                m_EyeShift = Vector3.zero;
                var want = transform.InverseTransformPoint(HumanMath.SeatEyes(HeadBone.position, transform.forward, transform.up, m_Size));
                m_SeatEye = m_SeatEyeSet ? Vector3.Lerp(m_SeatEye, want, 1f - Mathf.Exp(-HumanMath.SeatEyeEase * m_Dt)) : want;
                m_SeatEyeSet = true;
                Eyes.position = transform.TransformPoint(m_SeatEye);
                return;
            }
            m_SeatEyeSet = false;
            // (kept: the wheel's IK targets allow for last frame's shift)
            // (the body upright under the view: a bow to reach something carried the view with the head last frame, m_Bowed)
            // (a blow is struck where its take has the body: the view goes along with the eyes, m_Lunged)
            m_EyeShift = HumanMath.OwnShift(Eyes.position - m_Bowed - m_Lunged, EyesNow(), transform.forward, m_Size, m_Planted, m_OnLadder > 0f, -Eyes.forward.y) * (1f - Strike.Frees);
            Hips.position += m_EyeShift;
            m_Standing = m_Planted;
        }

        /// <summary>
        /// Another player's body, its hands at a thing of the house: standing as its owner has it under
        /// their view, the eyes over the middle of the capsule — the takes hold the head ahead of it (a crouch a third of a
        /// metre), and from there the arms were folded up against the door their owner reached for at ease.
        /// </summary>
        void AsItsOwnerHasIt()
        {
            m_EyeShift = Vector3.zero;
            bool under = m_AtThing && m_Planted && !m_Seated && !Wrapped && Eyes == null;
            m_Under = Mathf.MoveTowards(m_Under, under ? 1f : 0f, m_Dt / UnderTime);
            if (m_Under <= 0f || HeadBone == null || Hips == null || !m_Planted || m_Seated) return;
            m_EyeShift = HumanMath.OwnShift(transform.position, EyesNow(), transform.forward, m_Size, true) * HandMotion.MinJerk(m_Under);
            Hips.position += m_EyeShift;
        }

        float m_Under;
        /// <summary>It goes there with the step up to the thing, seconds.</summary>
        const float UnderTime = 0.35f;

        /// <summary>The hands are at a thing of the house this frame (<see cref="HumanRigWork.AtThing"/>, a safe's dial).</summary>
        bool m_AtThing;

        /// <summary>Its owner's body stands under the view this frame; sits up in the chair at a console.</summary>
        bool m_Standing, m_SitsUp;
        /// <summary>How far the bow to reach something has carried the view (world); how far before the body's middle a sitting head has it (the body's frame).</summary>
        Vector3 m_Bowed, m_Ahead;
        /// <summary>How far a blow at furniture has the eyes off the body's middle, and the view with them (world, level).</summary>
        Vector3 m_Lunged;
        /// <summary>A body that sits down is let go of from under the view this fast, metres a second.</summary>
        const float SettleSpeed = 0.4f;

        /// <summary>
        /// After the body bent to help a hand reach (<see cref="HumanRigReach"/>): standing, and in the chair at a console, the
        /// view is in these eyes — it comes to their height (<see cref="EyeHeight"/>, eased: a step's bob is the view's own)
        /// and goes with a bowing head at once (<see cref="ViewLean"/>: left behind over it, it looked out of the hood), over to
        /// a sitting one's and back from it eased; <see cref="PlayerMotor"/> takes both.
        /// </summary>
        void ViewAtTheEyes()
        {
            if (!m_Standing && !m_SitsUp) { EyeHeight = 0f; ViewLean = m_Bowed = m_Ahead = m_Lunged = Vector3.zero; return; }
            float ease = 1f - Mathf.Exp(-(Strike.Frees > 0f ? StrikeEase : EyeHeightEase) * m_Dt);
            var eyes = EyesNow() - transform.position;
            m_Bowed = m_SitsUp ? Vector3.zero : Reach.m_EyesMoved;
            m_Ahead = Vector3.Lerp(m_Ahead, m_SitsUp ? Quaternion.Inverse(transform.rotation) * Vector3.ProjectOnPlane(eyes, transform.up) : Vector3.zero, ease);
            m_Lunged = m_SitsUp ? Vector3.zero : Strike.ViewGoes(eyes, m_Bowed);
            ViewLean = m_Bowed + m_Lunged + transform.rotation * m_Ahead;
            float over = eyes.y - m_Bowed.y;
            // (typing on one's feet: once it is there — got up from a crouch to it, it hung under the eyes for a second)
            float gap = Mathf.Abs(over - EyeHeight);
            m_Nods = Work.Types && !m_SitsUp && gap < (m_Nods ? NodsWithin : ThereWithin);
            EyeHeight = EyeHeight > 0f ? Mathf.Lerp(EyeHeight, over, m_Nods ? 1f - Mathf.Exp(-TypingEase * m_Dt) : ease) : over;
            m_Rises = Kneels || m_SitsUp ? RiseTime : Mathf.Max(0f, m_Dt > 0f ? m_Rises - m_Dt : m_Rises);
            m_Standing = m_SitsUp = false;
            if (Rises) EyeHeight = Mathf.Max(EyeHeight, over - HumanMath.EyesUnder);
        }

        /// <summary>
        /// Getting up off its knees, or out of a console's chair: the view keeps up with the head (no farther under it than <see cref="HumanMath.EyesUnder"/>)
        /// — eased as a step's bob it was left behind in the neck, looking out through the collar.
        /// </summary>
        public bool Rises => m_Rises > 0f && !Kneels;
        float m_Rises;
        /// <summary>From the knees to standing, the view settled, seconds (the Kneel take's blend and a little more).</summary>
        const float RiseTime = 0.7f;

        /// <summary>
        /// The owner's body's own eyes over its feet, metres (0: not standing — on a ladder, in a car's seat, lying; in a console's chair over the root of its sitting body): where his view
        /// goes (<see cref="PlayerMotor"/>), so it looks out of the head and not out of the chin or the forehead — but for a
        /// bow to reach something (<see cref="ViewLean"/>).
        /// </summary>
        public float EyeHeight { get; private set; }
        /// <summary>
        /// How far the owner's body moved its eyes this frame to help a hand reach (<see cref="HumanRigReach"/>, world):
        /// his view goes with them (<see cref="PlayerMotor"/>) — a person leaning over a table looks from over the table.
        /// </summary>
        public Vector3 ViewLean { get; private set; }
        /// <summary>How fast <see cref="EyeHeight"/> follows the head, 1/s: the crouch's sinking, not a step's bob.</summary>
        const float EyeHeightEase = 6f;
        /// <summary>...and with a blow at furniture: the view goes with the body's weight behind it.</summary>
        const float StrikeEase = 20f;
        /// <summary>...and typing on one's feet: the take nods from the keys to the screens and back, the view on the screens does not rock with it.</summary>
        const float TypingEase = 1f;
        /// <summary>A nod is no more than this, metres: farther off its eyes the body is getting up from a crouch, the view with it — until it is this near them.</summary>
        const float NodsWithin = 0.12f, ThereWithin = 0.02f;
        /// <summary>The view is there, and only the typing take's nods take the eyes off it.</summary>
        bool m_Nods;

        /// <summary>
        /// After the animation and the feet, for everyone's view of the body: a crouching body brought down to
        /// <see cref="HumanMath.CrouchEyes"/> (the crouch take stands taller than the crouch capsule — its head was out of
        /// it), the feet kept where they stand and the knees bending for it.
        /// </summary>
        void FitCrouch()
        {
            m_CrouchFit = Mathf.MoveTowards(m_CrouchFit, m_Crouching && !Kneels ? 1f : 0f, m_Dt * HumanMath.CrouchFitRate);
            if (m_CrouchFit <= 0f || HeadBone == null || Hips == null || FootL == null || FootR == null) return;
            BindBones();
            if (m_ThighL == null || m_ShinL == null || m_ThighR == null || m_ShinR == null) return;
            float size = m_Size;
            float eyes = EyesNow().y - transform.position.y;
            float drop = HumanMath.CrouchDrop(eyes, size, m_CrouchFit);
            if (drop <= 0f) return;
            if (!HoldFeet()) return;
            Hips.position -= transform.up * drop;
            PutFeetBack();
        }

        /// <summary>A passenger in a car's seat (the player's body sets it): his legs drawn in, see <see cref="DrawKneesIn"/>.</summary>
        [System.NonSerialized] internal bool Passenger;

        /// <summary>In the chair at a console's keyboard (the player's body sets it): the view stays in this head's eyes, looking at the screens.</summary>
        [System.NonSerialized] internal bool AtDesk;

        /// <summary>The floor under a passenger's feet over the body's root, metres (<see cref="Vehicles.CarSeat.Height"/>).</summary>
        [System.NonSerialized] internal float SeatFloor;

        /// <summary>
        /// After the animation, a passenger: his knees and feet drawn in to <see cref="HumanMath.KneesIn"/>, the hands on
        /// them with them — the Sit take's legs are as wide as a newcomer's seat lets them, in the car they went through
        /// the neighbour's, the gear console and the wheel's housing.
        /// </summary>
        void DrawKneesIn()
        {
            if (!Passenger || !m_Seated) return;
            BindBones();
            float size = m_Size;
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
            float size = m_Size;
            LimbIK.Reach(m_ThighL, m_ShinL, FootL, m_FootAtL, m_ShinL.position + transform.forward * (0.5f * size));
            LimbIK.Reach(m_ThighR, m_ShinR, FootR, m_FootAtR, m_ShinR.position + transform.forward * (0.5f * size));
            FootL.rotation = m_FootTurnL;
            FootR.rotation = m_FootTurnR;
        }

        /// <summary>
        /// After the animation and the feet: another player's held thing. It hangs before
        /// this body's own eyes exactly where its owner's view has it — the anchor's place under the camera
        /// (<see cref="HeldGripRules.AnchorFromEyes"/>) counted from the head's bone, tipped with the whole look — and the
        /// hand is then brought to it as in the owner's view (<see cref="HoldInView"/>): what he sees and what the others
        /// see is one hold.
        /// </summary>
        void PlaceHeld()
        {
            m_Placed = null;
            if (Held == null || Hold == null || HeadBone == null || !m_Holding) return;
            var look = Quaternion.AngleAxis(m_Look, transform.right) * transform.rotation;
            Vector3 at = EyesNow() + look * HeldAt;
            var turn = look * HeldTurn;
            Held.SetPositionAndRotation(at, turn);
            m_Placed = (transform.InverseTransformPoint(at), Quaternion.Inverse(transform.rotation) * turn);
        }

        /// <summary>Where <see cref="PlaceHeld"/> put another player's held thing, in the body's space; null when it put none.</summary>
        (Vector3 at, Quaternion turn)? m_Placed;

        /// <summary>The held tool is on its way to a thing or on it.</summary>
        bool AtTool => Tool.Weight > 0f && Grip != null && Hold != null && m_Hold > 0f;

        /// <summary>The farthest from the shoulder the right wrist gets while it turns the tool on the thing the trunk leans for.</summary>
        Vector3 ToolWrist()
        {
            Vector3 Wrist(float spin)
            {
                HeldGripRules.AtWork(FacesTool, Tool.Tip, Tool.End, Tool.LeansFor, Tool.Into, spin, out var at, out var turn);
                return at + turn * Hold.Wrist;
            }
            Vector3 a = Wrist(Tool.SpinFrom), b = Wrist(Tool.SpinTo), shoulder = m_UpperArmR != null ? m_UpperArmR.position : transform.position;
            return (a - shoulder).sqrMagnitude > (b - shoulder).sqrMagnitude ? a : b;
        }

        /// <summary>
        /// Which way one faces with a tool at its thing: a wall squarely, wherever the look (and the body under it) turns — with the
        /// body the wrist swung round the tool as its owner looked over to the next screw; a floor as the body stands.
        /// </summary>
        Quaternion FacesTool
        {
            get
            {
                var level = Vector3.ProjectOnPlane(Tool.Into, transform.up);
                return level.magnitude > 0.3f * Tool.Into.magnitude ? Quaternion.LookRotation(level, transform.up) : transform.rotation;
            }
        }

        /// <summary>
        /// After the held thing has its place before the eyes: a tool at work goes from there to its thing
        /// (<see cref="Tool"/>); the hand is then brought to it as to any held thing (<see cref="HoldInView"/>).
        /// </summary>
        void PlaceTool()
        {
            if (!AtTool) return;
            HeldGripRules.AtWork(FacesTool, Tool.Tip, Tool.End, Tool.Point, Tool.Into, Tool.Spin, out var at, out var turn);
            // (out of the arm's reach: as near as it gets, not out of the hand)
            if (Reach.ArmNow(false, out var shoulder, out float arm) && m_ClavicleR != null)
            {
                var wrist = at + turn * Hold.Wrist;
                shoulder = ReachRules.Stretched(m_ClavicleR.position, shoulder, wrist, ReachRules.Stretch(m_ClavicleR.position, shoulder, wrist, arm));
                HeldGripRules.AsFarAsTheArm(shoulder, arm * ReachRules.StretchArm, Hold.Wrist, Tool.End, Tool.Point, ref at, ref turn);
            }
            Grip.SetPositionAndRotation(Vector3.Lerp(Grip.position, at, Tool.Weight), Quaternion.Slerp(Grip.rotation, turn, Tool.Weight));
        }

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
            float size = m_Size;
            if (onFloor)
            {
                float sole = Mathf.Min(SoleOf(FootL, ToeL, size), SoleOf(FootR, ToeR, size));
                want = HumanMath.PlantShift(sole, floor, 0f);
            }
            m_Ground = HumanMath.PlantFollow(m_Ground, want, m_Dt);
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

        /// <summary>The floor under a point of the body (not a player's), within a step below its feet.</summary>
        bool Floor(Vector3 at, out float y)
        {
            y = 0f;
            var from = at + Vector3.up * 0.6f;
            if (!Physics.Raycast(from, Vector3.down, out var hit, 1.0f, Level.LevelMetrics.SolidMask & ~Level.LevelMetrics.PlayersMask, QueryTriggerInteraction.Ignore)) return false;
            y = hit.point.y;
            return true;
        }
    }
}
