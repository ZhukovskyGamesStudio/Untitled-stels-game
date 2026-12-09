using UnityEngine;

namespace Stealth.Player
{
    /// <summary>What the body is busy with besides walking (replicated by the owner; the rigged human plays a take for it).</summary>
    public enum BodyPose : byte
    {
        None,
        /// <summary>On a ladder: the Climb take, played by the climbing speed (backwards on the way down).</summary>
        Ladder,
        /// <summary>At a terminal's keyboard, a safe's dial, a vault console: typing.</summary>
        Terminal,
        /// <summary>Hands on a lock, a grille, a robot, a teammate: holding E with the progress growing.</summary>
        Work,
        /// <summary>Caught in a drone's net, holding E to tear out: both hands pull it apart before the face, the body
        /// twists and heaves (no take of its own: <see cref="HumanRig"/> moves the limbs after the standing take).</summary>
        Struggle,
    }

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
    /// <see cref="PlayerLooks.Paint"/> colours them per player.
    /// </summary>
    public class HumanRig : MonoBehaviour
    {
        public Animator Animator;
        [Tooltip("The head bone: tilted by the look pitch after the animation")]
        public Transform HeadBone;
        [Tooltip("How much of the look pitch the head follows")]
        [Range(0, 1)] public float HeadFollow = 0.7f;
        [Tooltip("The hips (the skeleton's root bone): moved up or down after the animation so the lower foot stands on the floor")]
        public Transform Hips;
        public Transform FootL, FootR;
        [Tooltip("The toes' bones (their origin is the ball of the foot): a foot standing on its ball is planted by it, not by its raised ankle")]
        public Transform ToeL, ToeR;
        [Tooltip("How high the ankle (the foot bone's origin) is over the sole when standing, metres in the rig's space (the builder measures it in the Idle take)")]
        public float AnkleHeight = 0.08f;
        [Tooltip("How high the ball of the foot (the toe bone's origin) is over the sole when standing, metres in the rig's space (the builder measures it in the Idle take)")]
        public float BallHeight = 0.02f;
        [Tooltip("The right hand and its finger bone: the held thing lies in the palm between them")]
        public Transform HandR, FingersR;
        [Tooltip("The chest's bone: the hand carries a thing before it, wherever the take puts it (standing, crouched, bowed)")]
        public Transform Chest;
        [Tooltip("Where the chest's bone is when standing, in the body's space (metres for the model's own size; the builder measures it in the Idle take)")]
        public Vector3 ChestStanding = new(0f, 1.25f, 0f);

        [Tooltip("The skin with the head on it: its owner, looking out of the head, sees a shadow of it only")]
        public SkinnedMeshRenderer Skin;
        [Tooltip("The head's skin is a part of its own (the arms are another) — nothing stands in for it in the own view")]
        public bool HeadAlone;
        [Tooltip("An older person's skin (head and hands in one part) without the head and the neck, on the same bones (off but for the owner's own view); none with HeadAlone")]
        public SkinnedMeshRenderer OwnSkin;

        [Tooltip("The department's person as the character editor's sliders over the one model (HumanLookRules.Save; human.py's sidecar presets)")]
        public string Preset = "";
        [Tooltip("The preset's hair colour (the model's hair is baked light and neutral: the look tints it)")]
        public Color PresetHairColour = new(0.2f, 0.14f, 0.1f);
        [Tooltip("The preset's eye colour (the iris is painted neutral: the look tints it)")]
        public Color PresetIrisColour = new(0.3f, 0.2f, 0.1f);
        [Tooltip("The model's own scale; the editor's height slider scales the rig's root over it")]
        public float ModelScale = 1f;

        static readonly int SkinAmountsId = Shader.PropertyToID("_SkinAmounts"), SkinBrowsId = Shader.PropertyToID("_SkinBrows"), BrowColorId = Shader.PropertyToID("_BrowColor"),
            IrisColorId = Shader.PropertyToID("_IrisColor"), ScalpColorId = Shader.PropertyToID("_ScalpColor"), ScalpAmountId = Shader.PropertyToID("_ScalpAmount");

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
                    // the skin's paint (Stealth/Skin): stubble, freckles, lips, the shadow round the eyes, one brow of the hair's colour
                    r.GetPropertyBlock(block);
                    int p = HumanLookRules.FirstPaint;
                    block.SetVector(SkinAmountsId, new Vector4(HumanLookRules.Get(look, p), HumanLookRules.Get(look, p + 1), HumanLookRules.Get(look, p + 2), HumanLookRules.Get(look, p + 3)));
                    int brow = look.Brow - 1;
                    block.SetVector(SkinBrowsId, new Vector4(brow == 0 ? 1 : 0, brow == 1 ? 1 : 0, brow == 2 ? 1 : 0, brow == 3 ? 1 : 0));
                    block.SetColor(BrowColorId, hair * 0.55f);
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
        [System.NonSerialized] public Transform Held;
        /// <summary>
        /// The owner's own view: the eyes this body hangs from. Every frame, after the animation, the body is moved so that
        /// its head is at them (a take leans and bobs the head away from the fixed camera: looking down, the player sees
        /// his own chest, arms and legs under him, never the back of his own head). Null: where the animation has it.
        /// </summary>
        [System.NonSerialized] public Transform Eyes;
        /// <summary>
        /// The owner's own view: where the view holds the hand's thing (its anchor before the eyes: +Z ahead, the grip at its
        /// origin). The right hand goes to it and closes round it — the arm seen from the first person is the body's own.
        /// Null: nothing in the view's hand.
        /// </summary>
        [System.NonSerialized] public Transform Grip;

        /// <summary>
        /// How the right hand holds the thing in <see cref="Grip"/> (null: the old way — a fist or a cupped palm at the
        /// anchor): the wrist goes where the grip has it and the fingers take its turns (<see cref="HeldGrip"/>).
        /// </summary>
        [System.NonSerialized] public HeldGrip Hold;
        /// <summary>The left hand's grip of the same thing (the map, held in both hands), in the same frame; null: the left hand is free.</summary>
        [System.NonSerialized] public HeldGrip HoldLeft;
        /// <summary>Where <see cref="Held"/> hangs from this body's eyes (another player's: <see cref="PlaceHeld"/>) — what its owner's view has it at.</summary>
        /// <summary>
        /// The left hand types on the keyboard the right one holds (<see cref="TypeOn"/>: the keyboard, <see cref="TypeBox"/>:
        /// its box in its own frame, the keys on its top; <see cref="TypeHand"/>: the baked typing hand).
        /// </summary>
        [System.NonSerialized] public bool Types;
        [System.NonSerialized] public Transform TypeOn;
        [System.NonSerialized] public Bounds TypeBox;
        [System.NonSerialized] public TypingHand TypeHand;
        /// <summary>The time the hands' work is played by (a still picture sets it; below zero: the game's own).</summary>
        [System.NonSerialized] public float UseClock = -1f;
        [System.NonSerialized] public Vector3 HeldAt = HeldGripRules.AnchorFromEyes;
        [System.NonSerialized] public Quaternion HeldTurn = HeldGripRules.AnchorTurn;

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
            public Transform Bone;
            [Tooltip("The bone's turn in the rest pose (the builder reads it from the pose the meshes are bound in): its twist is counted from there")]
            public Quaternion Rest;
            [Tooltip("Along the forearm, in the bone's own axes")]
            public Vector3 Axis;
            public Transform[] Twists;
            public Quaternion[] TwistsRest;
            [Tooltip("The hand's turn on this forearm in the rest pose (the builder reads it from the pose the meshes are bound in)")]
            public Quaternion HandRest;
        }

        [Tooltip("The forearms with their twist bones (filled by the builder; none: a model without them)")]
        public Forearm[] Forearms = new Forearm[0];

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
            public Transform Bone;
            [Tooltip("The upper arm's turn in the rest pose (the builder reads it from the pose the meshes are bound in)")]
            public Quaternion Rest;
            public Transform Half;
            public Quaternion HalfRest;
        }

        [Tooltip("The upper arms with their helper bones (filled by the builder; none: a model without them)")]
        public ArmRoot[] ArmRoots = new ArmRoot[0];

        /// <summary>After the animation and the IK: each arm's helper bone turned its share of the upper arm's turn.</summary>
        void HalveArmRoots()
        {
            foreach (var a in ArmRoots)
                if (a.Bone != null && a.Half != null)
                    a.Half.localRotation = LimbIK.PartWay(a.Rest, a.Bone.localRotation, a.HalfRest, HumanSkeleton.ArmHalfShare);
        }

        Transform m_UpperArmL, m_ForearmL, m_HandL, m_UpperArmR, m_ForearmR, m_ThighL, m_ShinL, m_ThighR, m_ShinR;
        Transform m_KnuckleL, m_TipL, m_KnuckleR, m_TipR;
        bool m_BonesKnown;

        void FindBones()
        {
            if (m_BonesKnown || Animator == null || !Animator.isHuman) return;
            m_BonesKnown = true;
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

        /// <summary>
        /// The car's steering wheel this body drives with, in the world (<see cref="HoldWheel"/>, every frame; <see cref="LetGoOfWheel"/>):
        /// where each hand holds its rim now and where it would with the wheel straight, the hub and the steering column
        /// (from the wheel's face to the driver). Both hands go there by IK and turn with the wheel.
        /// </summary>
        struct WheelHands { public Vector3 Left, Right, Left0, Right0, Hub, Column; }
        WheelHands m_WheelAt;
        bool m_Driving;
        float m_Wheel;
        /// <summary>How far the body was moved under the eyes last frame (<see cref="FirstPerson"/>): the hands' targets allow for it.</summary>
        Vector3 m_EyeShift, m_SeatEye;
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
        [System.NonSerialized] public bool Cupped;

        /// <summary>
        /// Spun into a spider's cocoon (it hangs upright round the body): standing, the legs together, the arms crossed on
        /// the chest, still — the standing take frozen once it is reached (lying in the Down take the body lay across the cocoon).
        /// </summary>
        [System.NonSerialized] public bool Wrapped;
        bool m_Frozen;
        /// <summary>How far into the struggle with a net the limbs are (0..1, eased in and out).</summary>
        float m_Struggle;
        /// <summary>The time the struggle is played by (a still picture sets it; below zero: the game's own).</summary>
        [System.NonSerialized] public float StruggleClock = -1f;

        /// <summary>
        /// How high the body's feet are over the ladder's rung zero, metres (on no ladder known to the rig: the climb summed
        /// since it took one): what the Climb take is played by and the feet and hands on the rungs are heard by
        /// (<see cref="ClimbRules.Contacts"/>).
        /// </summary>
        public float ClimbFeet => m_Ladder.On ? transform.position.y - m_Ladder.Zero : m_ClimbFeet;

        float m_Pitch, m_Yaw, m_Ground, m_Hold, m_Look, m_Type;
        Transform m_Neck;

        /// <summary>The driver's hands on the wheel this frame (world points; see <see cref="HumanMath.WheelWrist"/>).</summary>
        public void HoldWheel(Vector3 left, Vector3 right, Vector3 left0, Vector3 right0, Vector3 hub, Vector3 column)
        {
            m_WheelAt = new WheelHands { Left = left, Right = right, Left0 = left0, Right0 = right0, Hub = hub, Column = column.normalized };
            m_Driving = true;
        }

        /// <summary>Not driving: the hands go back to what the take does with them.</summary>
        public void LetGoOfWheel() => m_Driving = false;

        /// <summary>A safe's dial this body turns (<see cref="HoldDial"/>, every frame; <see cref="LetGoOfDial"/>): the knob's face, its axis out of the door, its radius, the turn.</summary>
        struct DialHand { public Vector3 Knob, Out; public float Radius, Turn; }
        DialHand m_DialAt;
        bool m_Dialing;
        float m_Dial;

        /// <summary>The right hand on a safe's dial this frame (world): the fist on the knob, the wrist twisting with the dial (<see cref="HumanMath.DialRoll"/>).</summary>
        public void HoldDial(Vector3 knob, Vector3 outward, float radius, float turn)
        {
            m_DialAt = new DialHand { Knob = knob, Out = outward.normalized, Radius = radius, Turn = turn };
            m_Dialing = true;
        }

        /// <summary>Off the dial: the hand goes back to what the take does with it.</summary>
        public void LetGoOfDial() => m_Dialing = false;
        bool m_Planted, m_Holding;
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
            m_Seated = seated && !downed;
            m_Holding = HumanMath.Carries(holding, downed, seated, pose);
            m_Hold = Mathf.MoveTowards(m_Hold, m_Holding ? 1f : 0f, Time.deltaTime * 4f);
            m_Type = Mathf.MoveTowards(m_Type, Types && m_Holding ? 1f : 0f, Time.deltaTime * 5f);
            m_Wheel = Mathf.MoveTowards(m_Wheel, m_Driving && seated && !downed ? 1f : 0f, Time.deltaTime * HumanMath.WheelReachRate);
            m_Dial = Mathf.MoveTowards(m_Dial, m_Dialing && !seated && !downed ? 1f : 0f, Time.deltaTime * HumanMath.WheelReachRate);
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
            if (Animator.layerCount > HumanLayers.RightHand) Animator.SetLayerWeight(HumanLayers.RightHand, Mathf.Max(m_Hold, Mathf.Max(m_Wheel, m_Dial)));
            Animator.SetFloat(CupId, Cupped && m_Wheel <= 0f && m_Dial <= 0f ? 1f : 0f, 0.08f, Time.deltaTime);
        }

        /// <summary>Skips the blend of the hold (a still picture: Stealth → Human Pose Pictures).</summary>
        public void Settle()
        {
            m_OnLadder = Animator != null && Animator.GetInteger(PoseId) == (int)BodyPose.Ladder ? 1f : 0f;
            m_Hold = m_Holding ? 1f : 0f;
            m_Type = Types && m_Holding ? 1f : 0f;
            m_Wheel = m_Driving ? 1f : 0f;
            if (Animator != null && Animator.layerCount > HumanLayers.RightHand) Animator.SetLayerWeight(HumanLayers.RightHand, Mathf.Max(m_Hold, m_Wheel));
            if (Animator != null) Animator.SetFloat(CupId, Cupped && m_Wheel <= 0f ? 1f : 0f);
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
            if (layer == HumanLayers.UpperBody && m_Wheel > 0f)
            {
                OnTheWheel(size);
                return;
            }
            if (layer == HumanLayers.UpperBody && m_Dial > 0f)
            {
                OnTheDial(size);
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

        /// <summary>
        /// Both hands on the wheel's rim (the IK pass of the upper body): the wrists where the fingers close round the rim
        /// (<see cref="HumanMath.WheelWrist"/>), turned with the wheel from the way the Sit take holds them, the elbows low and
        /// out. The owner's body is moved under the eyes after the animation: the targets allow for last frame's shift.
        /// </summary>
        void OnTheWheel(float size)
        {
            var w = m_WheelAt;
            var shift = Eyes != null ? m_EyeShift : Vector3.zero;
            var body = transform;
            var chest = Chest != null ? Chest.position : body.position + body.up * (ChestStanding.y * 0.75f * size);
            Hand(AvatarIKGoal.LeftHand, AvatarIKHint.LeftElbow, w.Left, w.Left0, -1f, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleDistal);
            Hand(AvatarIKGoal.RightHand, AvatarIKHint.RightElbow, w.Right, w.Right0, 1f, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleDistal);

            void Hand(AvatarIKGoal goal, AvatarIKHint hint, Vector3 at, Vector3 at0, float side, HumanBodyBones wristBone, HumanBodyBones knuckleBone, HumanBodyBones tipBone)
            {
                // the wrist where the fist's hollow goes round the rim: the hollow from the hand's own bones (last frame's
                // pose: the hand turns slowly), or the rule of thumb before the bones are there
                var wrist = HumanMath.WheelWrist(at, w.Hub, w.Column, size);
                var hand = Animator.GetBoneTransform(wristBone);
                var knuckle = Animator.GetBoneTransform(knuckleBone);
                var tip = Animator.GetBoneTransform(tipBone);
                if (hand != null && knuckle != null && tip != null)
                    wrist = at - (HumanMath.FistHollow(hand.position, knuckle.position, tip.position) - hand.position);
                // (the take's hand as it holds a wheel, turned as far as the rim turned under it)
                var turn = Quaternion.FromToRotation(at0 - w.Hub, at - w.Hub);
                var rotation = turn * Animator.GetIKRotation(goal);
                var elbow = HumanSkeleton.WheelElbow;
                Animator.SetIKPositionWeight(goal, m_Wheel);
                Animator.SetIKRotationWeight(goal, m_Wheel);
                Animator.SetIKHintPositionWeight(hint, m_Wheel);
                Animator.SetIKPosition(goal, wrist - shift);
                Animator.SetIKRotation(goal, rotation);
                Animator.SetIKHintPosition(hint, chest - shift + (body.right * (side * elbow.x) + body.up * elbow.y + body.forward * elbow.z) * size);
            }
        }

        /// <summary>
        /// The right fist on a safe's dial (the IK pass of the upper body): the carrying fist (<see cref="HumanSkeleton.CarryHand"/>)
        /// turned to face the door, its middle on the knob, the wrist twisting with the dial — a few dozen degrees either way,
        /// then it takes a new hold (<see cref="HumanMath.DialRoll"/>); the elbow low and out to the side. The left hand keeps
        /// the take's. The owner's body is moved under the eyes after the animation: the target allows for last frame's shift.
        /// </summary>
        void OnTheDial(float size)
        {
            var d = m_DialAt;
            var shift = Eyes != null ? m_EyeShift : Vector3.zero;
            var up = Vector3.ProjectOnPlane(Vector3.up, d.Out);
            up = up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up;
            var facing = Quaternion.LookRotation(-d.Out, up);               // a body square to the door
            var twist = Quaternion.AngleAxis(HumanMath.DialRoll(d.Turn), d.Out);
            var wrist = d.Knob + d.Out * (HumanMath.DialWristOut * size) - up * (HumanMath.DialWristDrop * size);
            var chest = Chest != null ? Chest.position : transform.position + transform.up * (ChestStanding.y * 0.6f * size);
            var elbow = HumanSkeleton.WheelElbow;
            Animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            Animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            Animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            Animator.SetIKPositionWeight(AvatarIKGoal.RightHand, m_Dial);
            Animator.SetIKRotationWeight(AvatarIKGoal.RightHand, m_Dial);
            Animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, m_Dial);
            Animator.SetIKPosition(AvatarIKGoal.RightHand, wrist - shift);
            Animator.SetIKRotation(AvatarIKGoal.RightHand, twist * facing * HumanSkeleton.CarryHand);
            Animator.SetIKHintPosition(AvatarIKHint.RightElbow, chest - shift + facing * new Vector3(elbow.x, elbow.y, elbow.z) * size);
        }

        void LateUpdate() => AfterAnimation();

        /// <summary>
        /// What the rig does to the pose the animator left (every frame in the game; a still picture's tool calls it after
        /// its own Animator.Update): the feet onto the floor, the owner's body under his eyes, the limbs onto a ladder's
        /// rungs, the hand to the thing the view holds or the thing into the hand, the head where the player looks.
        /// </summary>
        public void AfterAnimation()
        {
            if (Drag())
            {
                // dragged by an ankle: the body is where the drag has it, limp — no feet to plant, no look to follow
                m_EyeShift = Vector3.zero;
                UntwistForearms();
                HalveArmRoots();
                return;
            }
            PlantFeet();
            FirstPerson();
            WrapLimbs();
            StruggleLimbs();
            OnTheRungs();
            GripTheRim();
            PlaceHeld();
            HoldInView();
            UntwistForearms();
            HalveArmRoots();
            // the head follows the look after the animation (over whatever the Head layer's take does): turned with the neck
            // (a share of the turn), then tipped about its own turned right
            if (HeadBone == null || (Mathf.Approximately(m_Pitch, 0f) && Mathf.Approximately(m_Yaw, 0f))) return;
            if (m_Neck == null && Animator != null && Animator.isHuman) m_Neck = Animator.GetBoneTransform(HumanBodyBones.Neck);
            float neck = m_Neck != null ? m_Yaw * HumanMath.NeckShare : 0f;
            if (m_Neck != null && !Mathf.Approximately(neck, 0f)) m_Neck.rotation = Quaternion.AngleAxis(neck, transform.up) * m_Neck.rotation;
            var right = Quaternion.AngleAxis(m_Yaw, transform.up) * transform.right;
            HeadBone.rotation = Quaternion.AngleAxis(m_Pitch, right) * Quaternion.AngleAxis(m_Yaw - neck, transform.up) * HeadBone.rotation;
        }

        /// <summary>
        /// After the animation, on a ladder: every hand and foot onto the rung <see cref="ClimbRules"/> gives it for the
        /// body's height (the take is posed by the same rule on rungs of the same spacing, so this only takes up what the
        /// person's size and the retargeting left): the fist's hollow round the rung, the ball of the foot on its top;
        /// between two rungs a limb comes off the ladder a little.
        /// </summary>
        void OnTheRungs()
        {
            if (m_OnLadder <= 0f || !m_Ladder.On) return;
            FindBones();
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

        bool m_Dragged, m_DragKnown;
        Transform m_DragBy;
        Vector3 m_Grip, m_GripWas, m_DragHips, m_DragChest, m_DragHandL, m_DragHandR, m_DragFoot, m_DragHead, m_DragLocalAt, m_DragOutAt;
        System.Func<Vector3, Vector3, Vector3> m_Sweep;
        static readonly RaycastHit[] s_DragWalls = new RaycastHit[12];
        Quaternion m_DragLocalTurn = Quaternion.identity, m_DragOutTurn = Quaternion.identity;
        float m_Drag, m_DragSlack, m_DragOut;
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
        [System.NonSerialized] public float DragStep = -1f;

        /// <summary>Not dragged: the body eases back to where its player is.</summary>
        public void LetGoOfDrag() => m_Dragged = false;

        /// <summary>The drag has the body (its place is the drag's, not the player's).</summary>
        public bool Dragged => m_DragKnown;
        /// <summary>The floor under the dragged body's hips: where its player is kept.</summary>
        public Vector3 DragFloor => m_DragHips - Vector3.up * (DragRules.HipLift * transform.lossyScale.y);

        /// <summary>
        /// After the animation (the lying take), dragged: the hips, the chest and the wrists trail the robot's hand over the
        /// floor (<see cref="DragRules"/>), the whole body is laid where they are — feet first, on its back —, the right
        /// ankle goes into the hand, the arms after their wrists. Let go, the body eases back to its player's place.
        /// True while the drag has the body.
        /// </summary>
        bool Drag()
        {
            FindBones();
            float dt = DragStep > 0f ? DragStep : Time.deltaTime, size = transform.lossyScale.y;
            bool bones = Hips != null && Chest != null && FootR != null && m_ThighR != null && m_ShinR != null;
            if (!m_Dragged || !bones)
            {
                if (m_DragKnown)
                {
                    // let go: from where the drag left the body to the player's own place (not across the house: put in a cell, it is there at once)
                    m_DragKnown = false;
                    m_DragOutAt = transform.position;
                    m_DragOutTurn = transform.rotation;
                    transform.SetLocalPositionAndRotation(m_DragLocalAt, m_DragLocalTurn);
                    m_DragOut = (transform.position - m_DragOutAt).sqrMagnitude < DragRules.Jump * DragRules.Jump ? 1f : 0f;
                    if (m_DragOut <= 0f) m_Drag = 0f;
                }
                if (m_DragOut <= 0f) return false;
                m_DragOut = Mathf.MoveTowards(m_DragOut, 0f, dt / DragRules.Ease);
                m_Drag = m_DragOut;
                var parent = transform.parent;
                var homeAt = parent != null ? parent.TransformPoint(m_DragLocalAt) : m_DragLocalAt;
                var homeTurn = parent != null ? parent.rotation * m_DragLocalTurn : m_DragLocalTurn;
                if (m_DragOut <= 0f) { transform.SetPositionAndRotation(homeAt, homeTurn); return false; }
                float s = Mathf.SmoothStep(0f, 1f, m_DragOut);
                transform.SetPositionAndRotation(Vector3.Lerp(homeAt, m_DragOutAt, s), Quaternion.Slerp(homeTurn, m_DragOutTurn, s));
                if (bones) DragLimbs(size, false);
                return false; // (the rest of the pose as lying anywhere)
            }

            m_FloorUnder ??= FloorUnder;
            m_Sweep ??= Sweep;
            if (m_Neck == null && Animator != null && Animator.isHuman) m_Neck = Animator.GetBoneTransform(HumanBodyBones.Neck);
            float leg = (m_ShinR.position - m_ThighR.position).magnitude + (FootR.position - m_ShinR.position).magnitude;
            float trunk = (Chest.position - Hips.position).magnitude;
            if (!m_DragKnown)
            {
                // picked up as it lies: the drag starts from the pose it has
                m_DragKnown = true;
                if (m_DragOut <= 0f) { m_DragLocalAt = transform.localPosition; m_DragLocalTurn = transform.localRotation; }
                m_DragOut = 0f;
                m_DragHips = Hips.position;
                m_DragChest = Chest.position;
                m_DragHandL = m_HandL != null ? m_HandL.position : m_DragChest;
                m_DragHandR = HandR != null ? HandR.position : m_DragChest;
                m_DragFoot = FootL != null ? FootL.position : m_DragHips;
                m_DragHead = HeadBone != null ? HeadBone.position : m_DragChest;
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
            transform.rotation = DragRules.Lie(m_DragHips, m_DragChest, transform.rotation);
            transform.position += m_DragHips - Hips.position;
            DragLimbs(size, true);
            return true;
        }

        /// <summary>
        /// The dragged body's limbs: the right ankle in the robot's hand; the free leg after its ankle, which trails the hip
        /// on the floor within what a hip allows; each arm after its wrist trailing the shoulder; the head rolling after
        /// its own weight trailing the neck. <paramref name="pull"/>: the trailing points move (let go, they stay).
        /// </summary>
        void DragLimbs(float size, bool pull)
        {
            LimbIK.Reach(m_ThighR, m_ShinR, FootR, m_Grip, m_ShinR.position + Vector3.up * (0.5f * size), m_Drag);
            if (m_ThighL != null && m_ShinL != null && FootL != null)
            {
                float leg = (m_ShinL.position - m_ThighL.position).magnitude + (FootL.position - m_ShinL.position).magnitude;
                if (pull)
                {
                    m_DragFoot = DragRules.Pull(m_DragFoot, m_ThighL.position, leg * DragRules.LegTaut, DragRules.AnkleLift * size, m_FloorUnder, false, m_Sweep);
                    m_DragFoot = DragRules.Splay(m_DragFoot, m_ThighL.position, transform.forward, -transform.right, leg * 0.82f); // (limp: nearly straight, not drawn up)
                }
                // (on its back, limp: the knee falls out to its own side and lies near the floor — raised, the leg looked stood on)
                var knee = m_ShinL.position - transform.right * (0.5f * size) + Vector3.up * (0.04f * size);
                LimbIK.Reach(m_ThighL, m_ShinL, FootL, m_DragFoot, knee, m_Drag);
            }
            void Arm(bool left, Transform upper, Transform fore, Transform hand, ref Vector3 at)
            {
                if (upper == null || fore == null || hand == null) return;
                float arm = (fore.position - upper.position).magnitude + (hand.position - fore.position).magnitude;
                if (pull) at = DragRules.Pull(at, upper.position, arm * DragRules.ArmTaut, DragRules.HandLift * size, m_FloorUnder, false, m_Sweep);
                // (on its back: the elbow lies out to its own side, just off the floor)
                var elbow = fore.position + transform.right * ((left ? -0.3f : 0.3f) * size) + Vector3.up * (0.05f * size);
                LimbIK.Reach(upper, fore, hand, at, elbow, m_Drag);
            }
            Arm(true, m_UpperArmL, m_ForearmL, m_HandL, ref m_DragHandL);
            Arm(false, m_UpperArmR, m_ForearmR, HandR, ref m_DragHandR);
            if (m_Neck != null && HeadBone != null && Chest != null)
            {
                if (pull) m_DragHead = DragRules.Pull(m_DragHead, m_Neck.position, DragRules.HeadRope * size, DragRules.HeadLift * size, m_FloorUnder);
                var roll = Quaternion.Slerp(Quaternion.identity, DragRules.Loll(m_Neck.position - Chest.position, m_DragHead - m_Neck.position), m_Drag);
                // (half at the neck, the whole at the head)
                m_Neck.rotation = Quaternion.Slerp(Quaternion.identity, roll, 0.5f) * m_Neck.rotation;
                HeadBone.rotation = Quaternion.Slerp(Quaternion.identity, roll, 0.5f) * HeadBone.rotation;
            }
        }

        /// <summary>
        /// What is in a dragged point's way along the floor (walls, door frames, furniture; not a stair's riser or a
        /// threshold — the sweep runs a step over the floor —, not robots or players): where the point gets to, sliding
        /// along what it meets.
        /// </summary>
        Vector3 Sweep(Vector3 from, Vector3 to)
        {
            float size = transform.lossyScale.y, radius = 0.1f * size, over = 0.32f * size;
            var at = from;
            var move = new Vector3(to.x - from.x, 0f, to.z - from.z);
            var owner = transform.parent != null ? transform.parent.root : transform;
            for (int pass = 0; pass < 2; pass++)
            {
                float far = move.magnitude;
                if (far < 1e-4f) break;
                var dir = move / far;
                int n = Physics.SphereCastNonAlloc(at + Vector3.up * over, radius, dir, s_DragWalls, far + 0.01f, ~(1 << Level.LevelMetrics.CeilingLayer), QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                var normal = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    var h = s_DragWalls[i];
                    if (h.distance <= 0f || h.distance >= best || h.normal.y > 0.6f) continue; // (already inside it; a floor)
                    var t = h.collider.transform;
                    if (t.IsChildOf(owner) || (m_DragBy != null && t.IsChildOf(m_DragBy))) continue;
                    if (h.collider.GetComponentInParent<Enemies.Detector>() != null || h.collider.GetComponentInParent<PlayerController>() != null) continue;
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
        /// from where the point is — a stair, not the sofa it is dragged past —, not the player's own colliders or the robot's.
        /// </summary>
        float FloorUnder(Vector3 point)
        {
            const float Over = 0.8f, StepUp = 0.4f;
            int n = Physics.RaycastNonAlloc(point + Vector3.up * Over, Vector3.down, s_DragFloor, Over + 1.5f, ~(1 << Level.LevelMetrics.CeilingLayer), QueryTriggerInteraction.Ignore);
            float best = float.NaN;
            var owner = transform.parent != null ? transform.parent.root : transform;
            for (int i = 0; i < n; i++)
            {
                var h = s_DragFloor[i];
                if (h.normal.y < 0.5f || h.point.y > point.y + StepUp) continue;
                if (h.collider.transform.IsChildOf(owner) || (m_DragBy != null && h.collider.transform.IsChildOf(m_DragBy))) continue;
                if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
            }
            return best;
        }

        /// <summary>
        /// After the animation, in a cocoon: the ankles together under the hips, side by side; the arms crossed on the chest,
        /// each wrist on the other side, the left forearm over the right (<see cref="HumanMath.WrappedWrist"/>,
        /// <see cref="HumanMath.WrappedAnkle"/>) — the cocoon's lumps of a wrapped body are made for that pose.
        /// </summary>
        void WrapLimbs()
        {
            if (!Wrapped || Chest == null) return;
            FindBones();
            float size = transform.lossyScale.y;
            var fwd = transform.forward;
            void Hand(bool left, Transform upper, Transform fore, Transform hand)
            {
                if (upper == null || fore == null || hand == null) return;
                var wrist = transform.TransformPoint(HumanMath.WrappedWrist(transform.InverseTransformPoint(Chest.position), left));
                var elbow = transform.TransformPoint(HumanMath.WrappedElbow(transform.InverseTransformPoint(Chest.position), left));
                LimbIK.Reach(upper, fore, hand, wrist, elbow);
            }
            void Foot(bool left, Transform thigh, Transform shin, Transform foot)
            {
                if (thigh == null || shin == null || foot == null) return;
                var keep = foot.rotation;
                var at = transform.TransformPoint(HumanMath.WrappedAnkle(transform.InverseTransformPoint(foot.position), left));
                LimbIK.Reach(thigh, shin, foot, at, shin.position + fwd * (0.5f * size));
                foot.rotation = Quaternion.AngleAxis(HumanMath.WrappedToesDown, transform.right) * keep; // hanging: the toes droop
            }
            Foot(true, m_ThighL, m_ShinL, FootL);
            Foot(false, m_ThighR, m_ShinR, FootR);
            Hand(true, m_UpperArmL, m_ForearmL, m_HandL);
            Hand(false, m_UpperArmR, m_ForearmR, HandR);
        }

        /// <summary>
        /// After the animation, tearing out of a net: the chest twists and heaves with the pull, both hands hold the net
        /// before the face and drag it apart and back (<see cref="HumanMath.StrugglePull"/>, <see cref="HumanMath.StruggleWrist"/>) -
        /// before the owner's own eyes, so he sees his hands at it, and before the head of the body the others see.
        /// </summary>
        void StruggleLimbs()
        {
            if (m_Struggle <= 0f || Chest == null || HeadBone == null) return;
            FindBones();
            float size = transform.lossyScale.y, w = m_Struggle;
            float clock = StruggleClock >= 0f ? StruggleClock : Time.time;
            float pull = HumanMath.StrugglePull(clock), twist = HumanMath.StruggleTwist(clock);
            var up = transform.up;
            // the chest first (the shoulders go with it): turned to and fro, bent over the pull
            Chest.rotation = Quaternion.AngleAxis(twist * HumanMath.StruggleTwistAngle * w, up)
                             * Quaternion.AngleAxis((HumanMath.StruggleLean + pull * HumanMath.StruggleHeave) * w, transform.right) * Chest.rotation;
            var face = Quaternion.LookRotation(transform.forward, up);
            var from = Eyes != null ? Eyes.position : HeadBone.position;
            void Hand(bool left, Transform upper, Transform fore, Transform hand)
            {
                if (upper == null || fore == null || hand == null) return;
                var wrist = from + face * (HumanMath.StruggleWrist(left, pull, Eyes != null) * size);
                var elbow = fore.position + face * new Vector3((left ? -0.3f : 0.3f) * size, -0.2f * size, 0f);
                LimbIK.Reach(upper, fore, hand, wrist, elbow, w);
            }
            Hand(true, m_UpperArmL, m_ForearmL, m_HandL);
            Hand(false, m_UpperArmR, m_ForearmR, HandR);
        }

        /// <summary>
        /// After the animation, driving: each fist's hollow exactly on its point of the rim. The IK pass only aims the hands
        /// (the humanoid's limits and the owner's body moved under the eyes leave them short of the rim once the wheel is
        /// turned — the fists hung in the air beside it); this solves the arm onto the point, the hand keeping its turn.
        /// </summary>
        void GripTheRim()
        {
            if (m_Wheel <= 0f || !m_Driving) return;
            FindBones();
            float size = transform.lossyScale.y;
            void Hand(bool left, Transform upper, Transform fore, Transform hand, Transform knuckle, Transform tip, Vector3 rim)
            {
                if (upper == null || fore == null || hand == null || knuckle == null || tip == null) return;
                var hollow = HumanMath.FistHollow(hand.position, knuckle.position, tip.position);
                var keep = hand.rotation;
                var elbow = fore.position - transform.up * (0.2f * size) + transform.right * ((left ? -1f : 1f) * 0.12f * size);
                LimbIK.Reach(upper, fore, hand, hand.position + (rim - hollow), elbow, m_Wheel);
                hand.rotation = keep;
            }
            Hand(true, m_UpperArmL, m_ForearmL, m_HandL, m_KnuckleL, m_TipL, m_WheelAt.Left);
            Hand(false, m_UpperArmR, m_ForearmR, HandR, m_KnuckleR, m_TipR, m_WheelAt.Right);
        }

        /// <summary>
        /// After the animation, the owner's own view: the right hand's grip exactly where the view holds its thing
        /// (<see cref="Grip"/>). The body hangs behind the eyes, so the arm would be stretched straight past the camera to
        /// get there: the elbow is put where an arm held before oneself has it (below the wrist, out and back:
        /// <see cref="HumanSkeleton.GripElbowFromWrist"/>) and the shoulder is brought forward after it as far as that takes
        /// (a shoulder reaching: it is behind the view), then the arm is solved between them.
        /// </summary>
        void HoldInView()
        {
            if (Grip == null || m_Hold <= 0f || HandR == null || FingersR == null) return;
            FindBones();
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
            // the wrist kept near straight: the elbow lifts and goes out until the forearm runs on in the hand's line (a hand
            // bent far back at the wrist under a hanging upper arm is what made the held things look held unnaturally)
            if (StraightForearm(forearm, hand, keep, out var along))
                elbow = LimbIK.EaseWrist(elbow, wrist, along, fore, upperArm.position, transform.up, WristEase, ElbowRise * size);
            // the shoulder: an upper arm's length from that elbow, towards where the body has it — as far as it may go
            var root = upperArm.position;
            var want = elbow + (root - elbow).normalized * upper;
            // (only under its owner's eyes, where the body hangs a way behind the view and the shoulder is out of it — and
            // never down: seen by the others, a shoulder pulled off the body tore the sleeve from the hood and the chest,
            // and went down to the hip with a hand going to the pocket)
            if (Eyes != null)
            {
                var bring = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(want - root, transform.up), HumanSkeleton.GripShoulderReach * size) * weight;
                var clavicle = upperArm.parent != null && upperArm.parent != Chest ? upperArm.parent : upperArm;
                clavicle.position += bring;
                upperArm.position += LimbIK.Short(upperArm.position, upper, fore, wrist) * weight;      // (what is still out of reach: the hand must be on its thing)
            }
            LimbIK.Reach(upperArm, forearm, hand, wrist, elbow, weight);
            keep = Quaternion.Slerp(hand.rotation, keep, weight);
            TurnForearmWith(forearm, keep);
            hand.rotation = keep;
            CloseFingers(left, fingers, weight);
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
            if (Eyes == null || HeadBone == null || Hips == null || Wrapped) { m_EyeShift = Vector3.zero; return; }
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
            m_EyeShift = HumanMath.OwnShift(Eyes.position, HeadBone.position, transform.forward, transform.lossyScale.y, m_Planted, m_OnLadder > 0f, -Eyes.forward.y);
            Hips.position += m_EyeShift;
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
                var eyes = HumanMath.ViewFrom(HeadBone.position, transform.forward, transform.lossyScale.y);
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
            if (m_Planted && Floor(out float floor))
            {
                float size = transform.lossyScale.y;
                float sole = Mathf.Min(SoleOf(FootL, ToeL, size), SoleOf(FootR, ToeR, size));
                want = HumanMath.PlantShift(sole, floor, 0f);
            }
            m_Ground = HumanMath.PlantFollow(m_Ground, want, Time.deltaTime);
            if (Mathf.Abs(m_Ground) > 1e-4f) Hips.position += Vector3.up * m_Ground;
        }

        float SoleOf(Transform foot, Transform toe, float size) =>
            HumanMath.Sole(foot.position.y, toe != null ? toe.position.y : float.PositiveInfinity, AnkleHeight * size, BallHeight * size);

        /// <summary>The floor under the body (not the player's own colliders), within a step below its feet.</summary>
        bool Floor(out float y)
        {
            y = 0f;
            var from = transform.position + Vector3.up * 0.6f;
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
        /// How far the wrist is twisted on a safe's dial, degrees (about the dial's axis out of the door): the dial's turn, but
        /// a wrist turns only so far — within ±<see cref="DialRollSpan"/>/2 it follows the knob, then it lets go and takes a
        /// new hold (pure: every peer twists the same from the replicated turn).
        /// </summary>
        public static float DialRoll(float turn) => Mathf.Repeat(-turn * 360f + DialRollSpan / 2f, DialRollSpan) - DialRollSpan / 2f;

        /// <summary>The wrist's twist on a dial between two holds, degrees.</summary>
        public const float DialRollSpan = 90f;
        /// <summary>The wrist on a safe's dial: out of the knob's face (the fist is round the knob), and a little under its middle, metres for a person of scale 1.</summary>
        public const float DialWristOut = 0.09f, DialWristDrop = 0.025f;

        /// <summary>The speed the walk blend gets: none in a seat (riding in the car is not walking) or busy with the hands.</summary>
        public static float WalkSpeed(float speed, bool seated) => seated ? 0f : speed;

        /// <summary>What the body is busy with: a ladder first, then a terminal, then the hands at work.</summary>
        public static BodyPose PoseOf(bool climbing, bool atTerminal, bool working, bool struggling = false) =>
            climbing ? BodyPose.Ladder : struggling ? BodyPose.Struggle : atTerminal ? BodyPose.Terminal : working ? BodyPose.Work : BodyPose.None;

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
        /// The hand carries what it holds before the chest: holding something and free — not lying, not seated, not on a
        /// ladder or at a terminal (those takes have both hands busy; at work the left hand works, the right keeps its tool).
        /// </summary>
        public static bool Carries(bool holding, bool downed, bool seated, BodyPose pose) =>
            holding && !downed && !seated && pose is BodyPose.None or BodyPose.Work;

        /// <summary>
        /// Where a held thing's grip is in the carrying hand (palm up, the fingers folded over it): by the knuckles, a
        /// little over the palm — a long thing goes through the folded fingers there, a compact one rests on them.
        /// <paramref name="size"/>: the person's scale.
        /// </summary>
        /// <summary>Where the eyes are from the head bone (the skull's base): up and ahead, metres of a person of scale 1.</summary>
        public const float EyesUp = 0.1f, EyesAhead = 0.05f;
        /// <summary>The furthest a body is moved to bring its head to its owner's eyes, metres (a pose that leaves the camera far behind is left alone past it).</summary>
        public const float EyeReach = 0.8f;

        /// <summary>How to move a body so that its eyes are at <paramref name="eyes"/> (pure): its head bone is at <paramref name="head"/>, it faces <paramref name="forward"/>.</summary>
        public static Vector3 EyeShift(Vector3 eyes, Vector3 head, Vector3 forward, float size) =>
            Vector3.ClampMagnitude(eyes - (head + Vector3.up * (EyesUp * size) + forward * (EyesAhead * size)), EyeReach);

        /// <summary>
        /// How far behind its owner's eyes his own body stands, metres: with the neck right under the camera one looked down
        /// into an empty collar between two huge shoulders; this far back one sees the chest from above, the arms and the feet.
        /// </summary>
        public const float OwnBack = 0.28f, OwnBackBusy = 0.2f, OwnBackLadder = 0.1f;

        /// <summary>
        /// How to move the owner's own body under his view (pure): its head <see cref="OwnBack"/> behind the eyes, level.
        /// Standing (<paramref name="planted"/>), its feet stay on the floor whatever the person's height; in a seat or on a
        /// ladder it is brought to the eyes' height too, and less far back — the hands are at something.
        /// </summary>
        /// <summary>
        /// Where a body's own eyes are, from its head's bone (pure): what another player's held thing hangs before. Not
        /// where its owner's camera is — that is <see cref="OwnBack"/> further on (his body hangs behind his view), and
        /// hung from there the others saw the arm stretched out straight, the shoulder pulled after it.
        /// </summary>
        public static Vector3 ViewFrom(Vector3 head, Vector3 forward, float size) =>
            head + Vector3.up * (EyesUp * size) + forward * (EyesAhead * size);

        public static Vector3 OwnShift(Vector3 eyes, Vector3 head, Vector3 forward, float size, bool planted, bool onLadder = false, float lookDown = 0f)
        {
            // (on a ladder the hands are on its rungs, an arm's length ahead: the body stays nearly under the eyes — but looking
            // down past them the camera stood between the raised shoulders, big grey shapes at both edges of the screen
            // (2026-12-04 play): the body slides back and down as the look goes down, the shoulders out of the view)
            float down = onLadder && !planted ? LadderLookDown(lookDown) : 0f;
            float back = planted ? OwnBack : onLadder ? Mathf.Lerp(OwnBackLadder, OwnBack, down) : OwnBackBusy;
            var shift = EyeShift(eyes - forward * (back * size), head, forward, size);
            if (planted) shift.y = 0f;
            else shift.y -= LadderDuck * down * size;
            return shift;
        }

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
        /// the eyeballs and what is worn on the head — hair, beard, a hat, glasses. They still cast their shadow. (The skin of
        /// the head is <see cref="HumanRig.Skin"/>: a shadow too, the hands are seen on <see cref="HumanRig.OwnSkin"/>.)
        /// </summary>
        public static bool OnTheHead(string renderer)
        {
            if (string.IsNullOrEmpty(renderer)) return false;
            if (renderer.StartsWith("Sclera", System.StringComparison.Ordinal)) return true;
            int dot = renderer.LastIndexOf('.');
            string slot = dot >= 0 ? renderer.Substring(dot + 1) : "";
            return slot is "hair" or "beard" or "head" or "eyes";
        }

        public static Vector3 Grip(Vector3 hand, Vector3 fingers, Vector3 up, float size, bool cupped = false) =>
            Vector3.Lerp(hand, fingers, cupped ? CupAlong : GripAlong) + up * ((cupped ? CupOverPalm : GripOverPalm) * size);

        /// <summary>
        /// The fist grips by the knuckles, at the height of the hand. A cupped palm carries its thing over its middle: the
        /// place of the thing is counted from the top of a fist (PlayerController.HeldLocal), and the skin of an open palm
        /// lies that much lower.
        /// </summary>
        public const float GripAlong = 0.9f, GripOverPalm = 0f, CupAlong = 0.62f, CupOverPalm = -0.022f;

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

        /// <summary>How fast the hands go to the wheel when the driver sits down (and back when getting out), per second.</summary>
        public const float WheelReachRate = 3f;

        /// <summary>Standing on its feet: not lying, not seated, not on a ladder — the feet are put on the floor.</summary>
        public static bool Planted(bool downed, bool seated, BodyPose pose) => !downed && !seated && pose != BodyPose.Ladder;

        /// <summary>
        /// How far to move the body so the lower ankle stands <paramref name="ankleHeight"/> over the floor (− down), clamped
        /// to a few centimetres: it only takes up the capsule's float, it does not drag a falling body to the ground.
        /// </summary>
        public static float PlantShift(float lowerAnkle, float floor, float ankleHeight) =>
            Mathf.Clamp(floor + ankleHeight - lowerAnkle, -0.15f, 0.08f);

        /// <summary>
        /// The speeds the walking takes step at, metres a second (Tools/Blender/humanlib/anim.py: a planted foot goes back
        /// under the body this fast): where the blend of the legs plays each take, so the feet do not slide.
        /// </summary>
        public const float WalkTakeSpeed = 1.0f, RunTakeSpeed = 4.2f, CrouchTakeSpeed = 0.95f;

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

        /// <summary>How fast the planted body comes up out of the floor and goes down to it, per second.</summary>
        public const float PlantUpRate = 30f, PlantDownRate = 4f;

        /// <summary>The progress of a hold is growing: the hands are at work (it is kept when E is let go, so its being there is not work).</summary>
        public static bool Growing(float now, float before) => now > before + 1e-5f;
    }
}
