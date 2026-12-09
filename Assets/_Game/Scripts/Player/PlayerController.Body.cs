using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using Stealth.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>The player: the body other players see: the style's rig, the legs, the model's pose (see <see cref="PlayerController"/>).</summary>
    public partial class PlayerController
    {
        /// <summary>How deep the model sits while hiding: only the head looks out of the hatch.</summary>
        public const float HatchDepth = 1.5f;
        float m_ModelSink;

        GameObject m_RigPrefab;
        HumanRig m_Rig;
        /// <summary>The template person the model and the rig are now (<see cref="Person"/> follows the look).</summary>
        Department m_LookDepartment = (Department)(-1);

        /// <summary>
        /// The layer of the owner's own body (TagManager "OwnBody"): the owner's flashlight leaves it out (its culling mask,
        /// set in the prefab), so the beam from his head throws no shadows of his own legs, hair and sleeves before him.
        /// </summary>
        public const int OwnBodyLayer = 11;

        /// <summary>
        /// The person this player made in the character editor (main menu): the owner's from the profile
        /// (<see cref="HumanLookPrefs"/>), everyone else's from the wire (<see cref="ApplyLook"/>). Purely visual.
        /// </summary>
        public HumanLook Look
        {
            get => m_Look;
            private set { m_Look = value; LookSaved = HumanLookRules.Save(value); }
        }
        HumanLook m_Look;

        /// <summary><see cref="Look"/> in its wire form (<see cref="HumanLookRules.Save"/>).</summary>
        public string LookSaved { get; private set; } = HumanLookRules.Save(default);

        /// <summary>Every peer but the owner: the owner's person from the wire.</summary>
        public void ApplyLook(string saved)
        {
            var look = HumanLookRules.Load(saved);
            if (look.Equals(Look)) return;
            Look = look;
            DressOutfit(); // (another template person: UpdateRig swaps the rig and dresses the new one)
            if (m_Rig != null) m_Rig.ApplyLook(ShownLook);
        }

        /// <summary>The look's hairstyle on the rig (after every outfit dressing: an outfit names its own hair).</summary>
        void DressHair()
        {
            if (m_Wardrobe != null && m_Rig != null) m_Wardrobe.WearHair(HumanLookRules.HairItem(HumanLookRules.Resolve(Look, m_Rig.PresetLook)), VisualStyles.Wardrobe);
        }

        /// <summary>What the look wears: its picks over the template person's own outfit (HumanLookRules.Outfit).</summary>
        List<string> Outfit => HumanLookRules.Outfit(Look, VisualStyles.OutfitFor(m_LookDepartment));

        /// <summary>The clothes' colour: the top's (worn on the rig, or the look's pick).</summary>
        Color Clothes => PlayerLooks.ClothesColor(m_Wardrobe != null ? m_Wardrobe.ItemIn("top") : HumanLookRules.WornIn(Look, 0, VisualStyles.OutfitFor(Person)));

        /// <summary>The look's outfit and hairstyle on the rig; boots carried go on again after it.</summary>
        void DressOutfit()
        {
            if (m_Wardrobe == null || m_Rig == null) return;
            m_Wardrobe.Dress(Outfit, VisualStyles.Wardrobe);
            DressHair();
            m_BootsWorn = -1;
        }

        /// <summary>
        /// The look as this peer's rig wears it: the player's own, or the department's preset when they made none; the
        /// owner's own body hangs from the first-person camera, whose height is the game's — a taller body under it would
        /// stand in the floor, a shorter one float — so the owner's is of the model's own height; everyone else sees the
        /// height the player chose.
        /// </summary>
        HumanLook ShownLook
        {
            get
            {
                var look = HumanLookRules.Resolve(Look, m_Rig != null ? m_Rig.PresetLook : default);
                if (IsOwner) look = HumanLookRules.Set(look, HumanLookRules.Height, 0f);
                return look;
            }
        }

        /// <summary>
        /// Owner, the start screen: come as the previous / next of the saved characters (<see cref="HumanRoster"/>; the choice is
        /// saved — the next game starts with it). The figure changes at once; the wire takes the new look. False: fewer than two.
        /// </summary>
        public bool StepOwnCharacter(int by)
        {
            if (!IsOwner) return false;
            var roster = HumanLookPrefs.LoadRoster();
            if (roster.Count < 2) return false;
            roster.Step(by);
            HumanLookPrefs.Save(roster);
            Look = roster.CurrentLook;
            DressOutfit();
            if (m_Rig != null) m_Rig.ApplyLook(ShownLook);
            return true;
        }

        /// <summary>Owner: the person from the profile (on spawning; the editor is in the main menu, before any game).</summary>
        void LoadOwnLook()
        {
            Look = HumanLookPrefs.Load();
            DressOutfit();
            if (m_Rig != null) m_Rig.ApplyLook(ShownLook);
        }

        /// <summary>What other players see of this one: the style's rigged human if it has one, otherwise the model.</summary>
        public Transform Visual => m_Rig != null ? m_Rig.transform : Model;

        /// <summary>
        /// The style's rigged human (VisualStyles.PlayerRig) in place of the player model: swapped in and out when the style
        /// changes, painted for the slot, a shadow only for the owner (like the model), posed every frame. Purely visual.
        /// </summary>
        void UpdateRig()
        {
            // another template person (the look came over the wire): its rig in place of this one
            if (Person != m_LookDepartment) ApplyColor();
            var prefab = VisualStyles.PlayerRigFor(m_LookDepartment);
            if (prefab != m_RigPrefab)
            {
                if (m_Rig != null) Destroy(m_Rig.gameObject);
                m_Rig = null;
                if (IsOwner) HidePlainHands(false);
                m_RigPrefab = prefab;
                if (Model != null)
                    foreach (var r in Model.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = prefab != null;
                if (prefab != null && Model != null)
                {
                    var go = Instantiate(prefab, Model.parent);
                    go.transform.SetLocalPositionAndRotation(Model.localPosition, Quaternion.identity);
                    m_Rig = go.GetComponent<HumanRig>();
                    // the look's outfit (its picks over the template person's own); later swaps repaint
                    m_BootsWorn = -1;
                    m_Wardrobe = null;
                    if (go.TryGetComponent<HumanWardrobe>(out var wardrobe))
                    {
                        m_Wardrobe = wardrobe;
                        DressOutfit();
                        wardrobe.Changed += DressRig;
                    }
                    DressRig();
                }
            }
            UpdateBodyPose();
            ShowDial(); // (the safe's dial turns without a rig too)
            if (!IsOwner) UpdateOwnLook(); // (watched through its eyes or not: the plain model too)
            if (m_Rig == null) return;
            UpdateBootsWorn();
            UpdateOwnLook();
            float speed = IsOwner ? Motor.HorizontalSpeed : m_RemoteSpeed;
            // the hand's thing: everyone sees it carried in the rig's right hand (the owner keeps the first-person one)
            var held = HeldThing != null ? HeldThing.transform.parent : null;
            bool holding = held != null && held.gameObject.activeSelf;
            m_Rig.Held = IsOwner && !m_BodyShown ? null : held; // (the owner's own too while the body is seen: the start screen)
            m_Rig.Cupped = m_HeldShape >= 0 && Items.ItemCatalog.HeldPoseOf(m_HeldShape).Compact;
            // the owner looks out of his own body: it hangs from his eyes, and its own right hand holds what the view
            // holds, where the view holds it (the thing's anchor, or the flashlight's); a knocked-out teammate looking
            // through these eyes sees the body under them the same way (not in a seat: there the rig moves the eyes, and
            // the watcher's camera follows the owner's own)
            bool inside = IsOwner && !m_BodyShown;
            var watcher = WatchedHere && SeatIndex < 0 ? Local.Camera : null;
            m_Rig.Eyes = inside && Camera != null ? Camera.transform : watcher != null ? watcher.transform : null;
            bool torch = ViewFlashlight != null && ViewFlashlight.activeSelf;
            // One way for every eye: the thing hangs before the holder's eyes and his right hand takes it there by its
            // grip — in his own view (the anchor under the camera) and in everyone else's (the rig puts the anchor before
            // its own head the same way: HumanRig.PlaceHeld). A thing without a grip: the old fist, carried before the chest.
            var grip = holding && Grips != null && m_HeldModel != null ? Grips.Of(m_HeldShape) : null;
            m_Rig.Hold = grip;
            m_Rig.HoldLeft = null;
            m_Rig.Grip = inside ? holding ? held : torch ? ViewFlashlight.transform : null : grip != null ? held : null;
            AnchorNow(out m_Rig.HeldAt, out m_Rig.HeldTurn);
            // hacking a robot or a sensor with the keyboard in the hand: the other hand types on it (a door, a lock, a
            // grille worked with the keyboard in hand is not typed at)
            m_Rig.Types = grip != null && Pose == BodyPose.Work && m_HeldShape is Items.ItemCatalog.Keyboard or Items.ItemCatalog.ProKeyboard && WorksOnDevice();
            m_Rig.TypeOn = HeldThing != null ? HeldThing.transform : null;
            m_Rig.TypeBox = m_HeldShape >= 0 ? ModelBounds(m_HeldShape) : default;
            m_Rig.TypeHand = Grips != null ? Grips.Typing : null;
            // the shelter map: open in both of the body's own hands (its sheet is the frame both grips are in)
            var map = HeldMap != null && HeldMap.activeSelf && Grips != null && Grips.Map(false) != null ? HeldMap.transform : null;
            if (map != null)
            {
                holding = true;
                m_Rig.Held = inside ? null : map;
                m_Rig.Grip = map;
                m_Rig.Hold = Grips.Map(false);
                m_Rig.HoldLeft = Grips.Map(true);
                m_Rig.HeldAt = HeldGripRules.MapFromEyes;
                m_Rig.HeldTurn = Quaternion.identity;
            }
            if (HeldMap != null && m_MapHandsHidden != (Grips != null && Grips.Map(false) != null))
            {
                // (the map's own plain hands and sleeves step aside for the body's)
                m_MapHandsHidden = !m_MapHandsHidden;
                foreach (var r in HeldMap.GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("AccentHand") || r.name.StartsWith("AccentSleeve")) r.enabled = !m_MapHandsHidden;
            }
            HoldTheWheel();
            HoldTheLadder();
            m_Rig.Wrapped = Downed && Captive == CaptiveKind.Cocoon;
            DragRig();
            m_Rig.Pose(speed, Crouching, Downed, IsOwner ? Motor.Pitch : LookPitch, SeatIndex >= 0 || Choosing, Pose, m_ClimbSpeed, holding || (inside && torch), ShownLookYaw);
        }

        /// <summary>
        /// In the driver's seat: both hands on the steering wheel's rim, at ten to two, turning with the wheel
        /// (<see cref="Vehicles.CarLook.HandTurn"/>); every peer, by the car's own steering (the driver's, or the replicated one).
        /// </summary>
        void HoldTheWheel()
        {
            var car = Vehicles.Car.Active;
            if (SeatIndex != 0 || Downed || car == null || car.Steering == null)
            {
                m_Rig.LetGoOfWheel();
                return;
            }
            float turn = Vehicles.CarLook.HandTurn(car.WheelTurn), at = Vehicles.CarLook.HandsAt;
            var a = car.WheelGrip(-at, turn, out var hub, out var column);
            var b = car.WheelGrip(at, turn, out _, out _);
            var a0 = car.WheelGrip(-at, 0f, out _, out _);
            var b0 = car.WheelGrip(at, 0f, out _, out _);
            // (which point is the left hand's by where it is: the mirrored car has the wheel's own right on the driver's left)
            if (Vector3.Dot(a0 - hub, m_Rig.transform.right) > 0f) { (a, b) = (b, a); (a0, b0) = (b0, a0); }
            m_Rig.HoldWheel(a, b, a0, b0, hub, column);
        }

        /// <summary>
        /// On a ladder (every peer: the ladders are the level's, the body's place is replicated): its rungs to the rig — the
        /// hands and feet hold the real ones.
        /// </summary>
        void HoldTheLadder()
        {
            var ladder = Pose == BodyPose.Ladder ? m_Ladder != null && IsOwner ? m_Ladder : ShaftLadder.At(transform.position) ?? ShaftLadder.AtHole(transform.position) : null;
            if (ladder == null) { m_Rig.OffLadder(); return; }
            m_Rig.OnLadder(ladder.Rungs, ladder.Facing, ladder.RungZero);
        }

        HumanWardrobe m_Wardrobe;
        int m_BootsWorn = -1;

        /// <summary>
        /// Boots (plain or jump boots) anywhere on the player are on their feet: the wardrobe's boots made for this person;
        /// without them, the outfit's own shoes again (every peer: backpacks are replicated).
        /// </summary>
        void UpdateBootsWorn()
        {
            if (m_Wardrobe == null) return;
            int want = m_Inventory != null && m_Inventory.Backpack.Carries(Items.ItemCatalog.Boots) ? 1 : 0;
            if (want == m_BootsWorn) return;
            m_BootsWorn = want;
            const string slot = "feet", boots = "boots";
            if (want == 1)
            {
                if (m_Wardrobe.ItemIn(slot) == boots) return;
                WearPiece piece = null;
                foreach (var p in VisualStyles.Wardrobe)
                    if (p != null && p.Who == m_Wardrobe.Who && p.Item == boots) { piece = p; break; }
                if (piece != null) m_Wardrobe.Wear(piece);
                else m_Wardrobe.WearOwn(slot); // (the person whose own shoes are the boots)
                return;
            }
            m_Wardrobe.Dress(Outfit, VisualStyles.Wardrobe);
            DressHair();
        }

        /// <summary>
        /// At work on a robot or a sensor (the keyboard is typed at only then): the owner knows his target; everyone else
        /// sees a robot or a device within hacking reach before the body (what is worked on is not on the wire).
        /// </summary>
        bool WorksOnDevice()
        {
            if (IsOwner) return HackTarget is Enemies.Detector;
            float reach = HackReach + 0.6f;
            foreach (var d in Enemies.Detector.All)
            {
                if (d == null) continue;
                var to = d.transform.position - transform.position;
                float vertical = Mathf.Abs(to.y);
                to.y = 0f;
                if (to.magnitude <= reach && vertical < 3.2f && (to.sqrMagnitude < 0.25f || Vector3.Dot(to.normalized, transform.forward) > 0.2f)) return true;
            }
            return false;
        }

        /// <summary>
        /// The rig's renderers as they are now (a wardrobe swap brings new ones): coloured for the slot; the owner's own are
        /// on their own layer (his flashlight casts no shadows of them) and, while he looks out of the body, what is on its
        /// head is a shadow only (<see cref="HumanMath.OnTheHead"/>).
        /// </summary>
        void DressRig()
        {
            if (m_Rig == null) return;
            WidenBounds();
            m_Rig.ApplyLook(ShownLook);                                        // (the new renderers take the person's shapes too)
            PlayerPaint.Paint(m_Rig.transform, PlayerLooks.SlotOf(ClientId), Clothes);
            if (!IsOwner)
            {
                if (m_OwnLook != -1) m_OwnLook = -2; // looked out of here once: the new renderers are drawn anew
                return;
            }
            if (!m_ShownCalling) foreach (var r in m_Rig.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = OwnBodyLayer;
            m_OwnLook = -1;
            UpdateOwnLook();
            HidePlainHands(true);
        }

        int m_OwnLook = -1;

        /// <summary>How much every skinned part's box grows each way, metres (<see cref="WidenBounds"/>).</summary>
        const float BoundsReach = 0.6f;
        readonly HashSet<SkinnedMeshRenderer> m_Widened = new();

        /// <summary>
        /// Every skinned part of the rig gets a box wide enough for the arms wherever they reach. The boxes are the bind
        /// pose's round the hips; an arm held out before the eyes (the owner's body hangs behind them) or on the wheel left
        /// its sleeve outside the box, and the sleeve was culled whenever the hips' box was out of view — the arm went bare
        /// at some turns of the camera. Once per renderer (a wardrobe swap brings new ones).
        /// </summary>
        void WidenBounds()
        {
            foreach (var r in m_Rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!m_Widened.Add(r)) continue;
                var b = r.localBounds;
                b.Expand(2f * BoundsReach);
                r.localBounds = b;
            }
        }
        bool m_MapHandsHidden;

        /// <summary>
        /// How the body is drawn for whoever looks out of it now — its owner, or a knocked-out teammate watching through
        /// its eyes (<see cref="WatchedHere"/>). Looking out of it: no head (a shadow only) and the skin without one
        /// (<see cref="HumanRig.OwnSkin"/>); with the flashlight on, no shadow of it either — the beam starts at the head and
        /// threw the owner's own shadow before him (the culling mask does not keep casters out of it in Forward+).
        /// Anyone else's body, not watched, is drawn whole.
        /// </summary>
        void UpdateOwnLook()
        {
            if (IsOwner && m_Rig == null) return; // (the owner's plain model: ShowOwnBody)
            bool shown = IsOwner ? m_BodyShown : !WatchedHere;
            if (!IsOwner && shown && m_OwnLook == -1) return; // never looked out of here: as the prefab has it
            int look = (shown ? 1 : 0) | (FlashlightOn && !shown ? 2 : 0) | (m_Rig != null ? 4 : 0);
            if (look == m_OwnLook) return;
            m_OwnLook = look;
            bool beam = FlashlightOn && !shown;
            if (!IsOwner) // the plain model, a shadow only like the owner's own (a style with a rigged human hides it anyway)
                foreach (var r in BodyRenderers)
                    if (r != null) r.shadowCastingMode = shown ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            if (m_Rig == null) return;
            foreach (var r in m_Rig.GetComponentsInChildren<Renderer>(true))
            {
                if (r == m_Rig.OwnSkin) { r.enabled = !shown; continue; }
                bool head = !shown && (HumanMath.OnTheHead(r.name) || (r == m_Rig.Skin && (m_Rig.OwnSkin != null || m_Rig.HeadAlone)));
                r.forceRenderingOff = head && beam;
                r.shadowCastingMode = head ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    : beam ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        /// <summary>
        /// Owner: the plain hands of the view (the prefab's mitten round the held thing, the flashlight's own hand and
        /// sleeve) step aside for the rigged body's own right hand, which holds the thing in the view itself
        /// (<see cref="HumanRig.Grip"/>); without a rigged body they are back.
        /// </summary>
        void HidePlainHands(bool hidden)
        {
            foreach (var plain in new[] { HeldHand, ViewFlashlight })
                if (plain != null)
                    foreach (var r in plain.GetComponentsInChildren<Renderer>(true))
                        if (plain == HeldHand || r.name.StartsWith("Body") || r.name.StartsWith("AccentSleeve")) r.enabled = !hidden;
        }

        /// <summary>
        /// What the body is busy with (the owner decides and replicates it; <see cref="HumanRig"/> plays a take for it): on a
        /// ladder, at a terminal or a dial, the hands at work — a hold's progress growing (hacking, a lock, a grille,
        /// reviving a teammate, anything held with E).
        /// </summary>
        public BodyPose Pose { get; private set; }
        float m_ClimbSpeed, m_LastPoseY, m_WorkingUntil, m_RungCarry, m_ClimbFeet;

        /// <summary>
        /// How high the body's feet are over its ladder's rung zero, metres (HumanRig.ClimbFeet; with no rigged body — the
        /// climb summed since it took the ladder): the feet and hands on the rungs sound by it (AudioDirector,
        /// <see cref="ClimbRules.Contacts"/>).
        /// </summary>
        public float ClimbFeet => m_Rig != null ? m_Rig.ClimbFeet : m_ClimbFeet;

        /// <summary>The person's size (the rigged body's scale; 1 without one): how far its limbs reach on a ladder.</summary>
        public float BodySize => m_Rig != null ? m_Rig.transform.lossyScale.y : 1f;
        Vector4 m_HoldWas;

        void UpdateBodyPose()
        {
            float y = transform.position.y, dt = Time.deltaTime;
            // (every peer measures the climb itself: the height is replicated with the position)
            float climb = dt > 0f ? Mathf.Clamp((y - m_LastPoseY) / dt, -4f, 4f) : 0f;
            m_LastPoseY = y;
            m_ClimbSpeed = Pose == BodyPose.Ladder ? Mathf.Lerp(m_ClimbSpeed, climb, 1f - Mathf.Exp(-12f * dt)) : 0f;
            m_ClimbFeet = Pose == BodyPose.Ladder ? m_ClimbFeet + climb * dt : 0f;
            if (!IsOwner) return;
            // a rung of a ladder is heard by the robots (people hear each foot and hand on it: AudioDirector)
            if (Pose != BodyPose.Ladder) m_RungCarry = 0f;
            else if (Audio.AudioRules.Rungs(ref m_RungCarry, climb * dt) > 0 && IsSpawned && Tuning.Player.Noise.LadderRadius > 0f) EmitNoise(Tuning.Player.Noise.LadderRadius);
            var hold = new Vector4(HackTarget != null ? HackProgress : 0f, DoorTarget != null ? DoorProgress : 0f,
                UseTarget != null ? UseProgress : 0f, ReviveTarget != null ? ReviveProgress : 0f);
            if (HumanMath.Growing(hold.x, m_HoldWas.x) || HumanMath.Growing(hold.y, m_HoldWas.y) || HumanMath.Growing(hold.z, m_HoldWas.z)
                || HumanMath.Growing(hold.w, m_HoldWas.w)) m_WorkingUntil = Time.time + 0.2f;
            m_HoldWas = hold;
            // (at a safe's dial the body crouches before it, the right hand on the knob: HumanRig.HoldDial — no take of its own)
            bool atTerminal = UsingTerminal != null || (Cracking != null && CrackingSafe == null) || AtConsole != null;
            Pose = Downed ? BodyPose.None : HumanMath.PoseOf(Climbing, atTerminal, Time.time < m_WorkingUntil, Tearing && Netted);
        }

        bool m_BodyShown;

        /// <summary>
        /// Owner: the view looks out of the own body — what is on its head is a shadow only, the rest is seen under the eyes
        /// (the plain model, where a style has no rigged human, stays a shadow) — but watching a teammate while knocked out,
        /// it lies there to be seen whole, like anyone's.
        /// </summary>
        void ShowOwnBody(bool shown)
        {
            if (shown == m_BodyShown) return;
            m_BodyShown = shown;
            var mode = shown ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            foreach (var r in BodyRenderers) if (r != null) r.shadowCastingMode = mode;
            UpdateOwnLook();
        }

        Transform m_LegL, m_LegR;
        Quaternion m_LegRestL, m_LegRestR;
        float m_StridePhase, m_LegSwing;

        /// <summary>
        /// The legs (parts BodyLegL / BodyLegR hanging from the hip) swing in step with the walk: one step per
        /// <see cref="StepLength"/> metres, wider when running, still when standing, crouched lower, none in the hatch or lying.
        /// </summary>
        void SwingLegs(float speed)
        {
            if (m_LegL == null && Model != null)
                foreach (var t in Model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "BodyLegL") { m_LegL = t; m_LegRestL = t.localRotation; }
                    else if (t.name == "BodyLegR") { m_LegR = t; m_LegRestR = t.localRotation; }
                }
            if (m_LegL == null || m_LegR == null) return;
            if (SeatIndex >= 0)
            {
                // sitting: thighs forward
                m_LegL.localRotation = Quaternion.Slerp(m_LegL.localRotation, m_LegRestL * Quaternion.Euler(-80f, 0f, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime));
                m_LegR.localRotation = Quaternion.Slerp(m_LegR.localRotation, m_LegRestR * Quaternion.Euler(-80f, 0f, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime));
                m_LegSwing = 0f;
                return;
            }
            bool still = Downed || InHatch || speed < 0.3f;
            float amplitude = still ? 0f : PlayerRules.LegSwing(speed, Crouching);
            m_LegSwing = Mathf.MoveTowards(m_LegSwing, amplitude, Time.deltaTime * 160f);
            if (!still) m_StridePhase += speed / StepLength * Mathf.PI * Time.deltaTime;
            else if (m_LegSwing <= 0.01f) m_StridePhase = 0f; // the next walk starts from the rest pose
            float angle = Mathf.Sin(m_StridePhase) * m_LegSwing;
            m_LegL.localRotation = m_LegRestL * Quaternion.Euler(angle, 0f, 0f);
            m_LegR.localRotation = m_LegRestR * Quaternion.Euler(-angle, 0f, 0f);
        }

        /// <summary>Metres per step of the walking animation (the footstep sounds use the same length).</summary>
        const float StepLength = 1.25f;

        void UpdateModelPose()
        {
            UpdateRig();
            if (Model == null) return;
            m_ModelSink = Mathf.MoveTowards(m_ModelSink, InHatch ? HatchDepth : 0f, Time.deltaTime * 4f);
            if (IsOwner) Model.localPosition = Vector3.down * m_ModelSink;
            float y = Downed ? 0.35f : (Crouching ? 0.65f : 1f);
            Model.localScale = new Vector3(1f, Mathf.MoveTowards(Model.localScale.y, y, Time.deltaTime * 4f), 1f);
            if (IsOwner) SwingLegs(Motor.HorizontalSpeed);
            if (IsOwner || Time.deltaTime <= 0f) { FollowRig(); return; }

            // Remote players: turn and tilt the head to the synced look and bob a little while walking.
            m_ShownYaw = Mathf.Lerp(m_ShownYaw, LookYaw, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (HeadPivot != null)
                HeadPivot.localRotation = Quaternion.Slerp(HeadPivot.localRotation,
                    Quaternion.Euler(Mathf.Clamp(LookPitch, -60, 60), m_ShownYaw, 0), 1f - Mathf.Exp(-12f * Time.deltaTime));
            var pos = transform.position;
            var delta = pos - m_LastModelPos;
            m_LastModelPos = pos;
            delta.y = 0;
            float speed = delta.magnitude / Time.deltaTime;
            if (speed > 20f) speed = 0f; // teleport
            m_RemoteSpeed = Mathf.Lerp(m_RemoteSpeed, speed, 1f - Mathf.Exp(-10f * Time.deltaTime));
            float walk = Mathf.Clamp01(m_RemoteSpeed / 3.6f);
            // the bob follows the steps: up at mid-stride, down when a foot lands (two per leg cycle)
            Model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(m_StridePhase)) * 0.035f * walk - m_ModelSink, 0);
            Model.localRotation = Quaternion.Euler(Mathf.Clamp(m_RemoteSpeed * 0.6f, 0f, 4f), 0, Mathf.Sin(m_StridePhase) * 1.5f * walk);
            SwingLegs(m_RemoteSpeed);
            FollowRig();
        }

        /// <summary>The style's rigged human sinks into the hatch with the model (it is a sibling of the model, not its child).</summary>
        void FollowRig()
        {
            // in the car every peer puts the model right on its seat (the synced position lags behind the moving car)
            var car = Vehicles.Car.Active;
            int seat = SeatIndex;
            if (seat >= 0 && car.Seats[seat] != null && Model != null)
            {
                Model.SetPositionAndRotation(car.Seats[seat].position - Vector3.up * ModelUnderSeat, car.transform.rotation);
                Model.localScale = Vector3.one;
            }
            // on the seat by the campfire while picking the look: the player stands on the seat's top, the sitting body
            // under it as in the car (its hips on the seat)
            else if (Choosing && Model != null) Model.localPosition = Vector3.down * (ModelUnderSeat + m_ModelSink);
            if (m_Rig != null && Model != null) m_Rig.transform.localPosition = Model.localPosition;
        }

        void SyncLookPitch()
        {
            m_PitchSyncTimer -= Time.deltaTime;
            if (m_PitchSyncTimer > 0f) return;
            m_PitchSyncTimer = 0.1f;
            var pitch = (sbyte)Mathf.Clamp(Mathf.RoundToInt(Motor.Pitch), -88, 88);
            if (Mathf.Abs(pitch - LookPitch) >= 2) LookPitch = pitch;
            // the head's turn off the held body (the ladder, a seat): back to 0 exactly when let go
            var yaw = (sbyte)Mathf.Clamp(Mathf.RoundToInt(Motor.HeadYaw), -127, 127);
            if (Mathf.Abs(yaw - LookYaw) >= 2 || (yaw == 0 && LookYaw != 0)) LookYaw = yaw;
        }
    }
}
