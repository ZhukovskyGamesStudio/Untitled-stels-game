using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>
    /// The player: the body other players see: the style's rig, the legs, the model's pose (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerBodyView
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;

        readonly PlayerController m_Player;

        internal PlayerBodyView(PlayerController owner)
        {
            m_Player = owner;
        }

        float m_ModelSink;

        GameObject m_RigPrefab;

        internal HumanRig Rig;

        /// <summary>The template person the model and the rig are now (<see cref="Person"/> follows the look).</summary>
        internal Department LookDepartment = (Department)(-1);

        internal HumanLook CurrentLook;

        /// <summary>Every peer but the owner: the owner's person from the wire.</summary>
        public void ApplyLook(string saved)
        {
            var look = HumanLookRules.Load(saved);
            if (look.Equals(m_Player.Look)) return;
            m_Player.Look = look;
            DressOutfit(); // (another template person: UpdateRig swaps the rig and dresses the new one)
            if (Rig != null) Rig.ApplyLook(ShownLook);
        }

        /// <summary>The look's hairstyle on the rig (after every outfit dressing: an outfit names its own hair).</summary>
        void DressHair()
        {
            if (m_Wardrobe != null && Rig != null) m_Wardrobe.WearHair(HumanLookRules.HairItem(HumanLookRules.Resolve(m_Player.Look, Rig.PresetLook)), VisualStyles.Wardrobe);
        }

        /// <summary>What the look wears: its picks over the template person's own outfit (HumanLookRules.Outfit).</summary>
        List<string> Outfit => HumanLookRules.Outfit(m_Player.Look, VisualStyles.OutfitFor(LookDepartment));

        /// <summary>The clothes' colour: the top's (worn on the rig, or the look's pick).</summary>
        internal Color Clothes => PlayerLooks.ClothesColor(m_Wardrobe != null ? m_Wardrobe.ItemIn("top") : HumanLookRules.WornIn(m_Player.Look, 0, VisualStyles.OutfitFor(m_Player.Person)));

        /// <summary>The look's outfit and hairstyle on the rig; boots carried go on again after it.</summary>
        void DressOutfit()
        {
            if (m_Wardrobe == null || Rig == null) return;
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
                var look = HumanLookRules.Resolve(m_Player.Look, Rig != null ? Rig.PresetLook : default);
                if (m_Player.IsOwner) look = HumanLookRules.Set(look, HumanLookRules.Height, 0f);
                return look;
            }
        }

        /// <summary>
        /// Owner, the start screen: come as the previous / next of the saved characters (<see cref="HumanRoster"/>; the choice is
        /// saved — the next game starts with it). The figure changes at once; the wire takes the new look. False: fewer than two.
        /// </summary>
        public bool StepOwnCharacter(int by)
        {
            if (!m_Player.IsOwner) return false;
            var roster = HumanLookPrefs.LoadRoster();
            if (roster.Count < 2) return false;
            roster.Step(by);
            HumanLookPrefs.Save(roster);
            m_Player.Look = roster.CurrentLook;
            DressOutfit();
            if (Rig != null) Rig.ApplyLook(ShownLook);
            return true;
        }

        /// <summary>Owner: the person from the profile (on spawning; the editor is in the main menu, before any game).</summary>
        internal void LoadOwnLook()
        {
            m_Player.Look = HumanLookPrefs.Load();
            DressOutfit();
            if (Rig != null) Rig.ApplyLook(ShownLook);
        }

        /// <summary>
        /// The style's rigged human (VisualStyles.PlayerRig) in place of the player model: swapped in and out when the style
        /// changes, painted for the slot, a shadow only for the owner (like the model), posed every frame. Purely visual.
        /// </summary>
        void UpdateRig()
        {
            // another template person (the look came over the wire): its rig in place of this one
            if (m_Player.Person != LookDepartment) m_Player.ApplyColor();
            var prefab = VisualStyles.PlayerRigFor(LookDepartment);
            if (prefab != m_RigPrefab)
            {
                if (Rig != null) Object.Destroy(Rig.gameObject);
                Rig = null;
                if (m_Player.IsOwner) HidePlainHands(false);
                m_RigPrefab = prefab;
                if (m_Player.Model != null)
                    foreach (var r in m_Player.Model.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = prefab != null;
                if (prefab != null && m_Player.Model != null)
                {
                    var go = Object.Instantiate(prefab, m_Player.Model.parent);
                    go.transform.SetLocalPositionAndRotation(m_Player.Model.localPosition, Quaternion.identity);
                    Rig = go.GetComponent<HumanRig>();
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
            m_Player.SafeCracking.ShowDial(); // (the safe's dial turns without a rig too)
            if (!m_Player.IsOwner) UpdateOwnLook(); // (watched through its eyes or not: the plain model too)
            if (Rig == null) return;
            UpdateBootsWorn();
            UpdateOwnLook();
            float speed = m_Player.IsOwner ? m_Player.Motor.HorizontalSpeed : m_Player.RemoteSpeed;
            // the hand's thing: everyone sees it carried in the rig's right hand (the owner keeps the first-person one)
            var held = m_Player.HeldThing != null ? m_Player.HeldThing.transform.parent : null;
            bool holding = held != null && held.gameObject.activeSelf;
            Rig.Held = m_Player.IsOwner && !BodyShown ? null : held; // (the owner's own too while the body is seen: the start screen)
            Rig.Cupped = m_Player.Hand.HeldShape >= 0 && Items.ItemCatalog.HeldPoseOf(m_Player.Hand.HeldShape).Compact;
            // the owner looks out of his own body: it hangs from his eyes, and its own right hand holds what the view
            // holds, where the view holds it (the thing's anchor, or the flashlight's); a knocked-out teammate looking
            // through these eyes sees the body under them the same way (not in a seat: there the rig moves the eyes, and
            // the watcher's camera follows the owner's own)
            bool inside = m_Player.IsOwner && !BodyShown;
            var watcher = m_Player.WatchedHere && m_Player.SeatIndex < 0 ? LocalPlayer.Camera : null;
            Rig.Eyes = inside && m_Player.Camera != null ? m_Player.Camera.transform : watcher != null ? watcher.transform : null;
            if (m_Player.IsOwner)
            {
                m_Player.Motor.BodyEyes = inside ? Rig.EyeHeight : 0f;
                m_Player.Motor.BodyLean = inside ? Rig.ViewLean : Vector3.zero;
            }
            bool torch = m_Player.ViewFlashlight != null && m_Player.ViewFlashlight.activeSelf;
            // One way for every eye: the thing hangs before the holder's eyes and his right hand takes it there by its
            // grip — in his own view (the anchor under the camera) and in everyone else's (the rig puts the anchor before
            // its own head the same way: HumanRig.PlaceHeld). A thing without a grip: the old fist, carried before the chest.
            var grip = holding && m_Player.Grips != null && m_Player.Hand.HeldModel != null ? m_Player.Grips.Of(m_Player.Hand.HeldShape) : null;
            Rig.Hold = grip;
            Rig.HoldLeft = null;
            Rig.Grip = inside ? holding ? held : torch ? m_Player.ViewFlashlight.transform : null : grip != null ? held : null;
            m_Player.Hand.AnchorNow(out Rig.HeldAt, out Rig.HeldTurn);
            // hacking a robot or a sensor with the keyboard in the hand: the other hand types on it (a door, a lock, a
            // grille worked with the keyboard in hand is not typed at)
            Rig.Types = grip != null && m_Player.Pose == BodyPose.Work && m_Player.Hand.HeldShape is Items.ItemCatalog.Keyboard or Items.ItemCatalog.ProKeyboard && WorksOnDevice();
            Rig.TypeOn = m_Player.HeldThing != null ? m_Player.HeldThing.transform : null;
            Rig.TypeBox = m_Player.Hand.HeldShape >= 0 ? PlayerHand.ModelBounds(m_Player.Hand.HeldShape) : default;
            Rig.TypeHand = m_Player.Grips != null ? m_Player.Grips.Typing : null;
            // the shelter map: open in both of the body's own hands (its sheet is the frame both grips are in)
            var map = m_Player.HeldMap != null && m_Player.HeldMap.activeSelf && m_Player.Grips != null && m_Player.Grips.Map(false) != null ? m_Player.HeldMap.transform : null;
            if (map != null)
            {
                holding = true;
                Rig.Held = inside ? null : map;
                Rig.Grip = map;
                Rig.Hold = m_Player.Grips.Map(false);
                Rig.HoldLeft = m_Player.Grips.Map(true);
                Rig.HeldAt = HeldGripRules.MapFromEyes;
                Rig.HeldTurn = Quaternion.identity;
            }
            if (m_Player.HeldMap != null && m_MapHandsHidden != (m_Player.Grips != null && m_Player.Grips.Map(false) != null))
            {
                // (the map's own plain hands and sleeves step aside for the body's)
                m_MapHandsHidden = !m_MapHandsHidden;
                foreach (var r in m_Player.HeldMap.GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("AccentHand") || r.name.StartsWith("AccentSleeve")) r.enabled = !m_MapHandsHidden;
            }
            HoldTheWheel();
            HoldTheLadder();
            Rig.Wrapped = m_Player.Downed && m_Player.Captive == CaptiveKind.Cocoon;
            Rig.LyingEyes = m_Player.Downed && m_Player.Captive != CaptiveKind.Carried; // (carried off: the view from behind, PlayerCarriedView)
            Rig.FaceUp = m_Player.Downed && m_Player.Captive == CaptiveKind.Ward; // laid in her bed: face up at the ceiling
            m_Player.Captivity.DragRig();
            Rig.Passenger = m_Player.SeatIndex > 0;
            if (Rig.Passenger) Rig.SeatFloor = PlayerUseActions.ModelUnderSeat - TheCar.SeatHeight(m_Player.SeatIndex);
            Rig.Pose(speed, m_Player.Crouching, m_Player.Downed, m_Player.IsOwner ? m_Player.Motor.Pitch : m_Player.LookPitch, m_Player.SeatIndex >= 0 || m_Player.Choosing, m_Player.Pose, m_ClimbSpeed, holding || (inside && torch), m_Player.ShownLookYaw);
        }

        /// <summary>
        /// In the driver's seat: the feet on the pedals (<see cref="Vehicles.CarDash.Feet"/>), both hands on the steering wheel's rim, at ten to two, turning with the wheel
        /// (<see cref="Vehicles.CarLook.HandTurn"/>); every peer, by the car's own steering (the driver's, or the replicated one).
        /// </summary>
        void HoldTheWheel()
        {
            var car = TheCar;
            if (m_Player.SeatIndex != 0 || m_Player.Downed || car == null || car.Steering == null)
            {
                Rig.Controls.LetGoOfWheel();
                return;
            }
            float turn = Vehicles.CarLook.HandTurn(car.WheelTurn), at = Vehicles.CarLook.HandsAt;
            var a = car.WheelGrip(-at, turn, out var hub, out var column);
            var b = car.WheelGrip(at, turn, out _, out _);
            // (which point is the left hand's by where it is: the mirrored car has the wheel's own right on the driver's left)
            if (car.HandsCrossed(Rig.transform.right)) (a, b) = (b, a);
            Rig.Controls.HoldWheel(car.transform, a, b, hub, column);
            var dash = car.Dash;
            if (dash != null && dash.HasPedals) dash.Feet(Rig.Controls, car.Motor);
        }

        /// <summary>
        /// On a ladder (every peer: the ladders are the level's, the body's place is replicated): its rungs to the rig — the
        /// hands and feet hold the real ones.
        /// </summary>
        void HoldTheLadder()
        {
            var ladder = m_Player.Pose == BodyPose.Ladder ? m_Player.Placement.Ladder != null && m_Player.IsOwner ? m_Player.Placement.Ladder : ShaftLadder.At(m_Player.transform.position) ?? ShaftLadder.AtHole(m_Player.transform.position) : null;
            if (ladder == null) { Rig.OffLadder(); return; }
            Rig.OnLadder(ladder.Rungs, ladder.Facing, ladder.RungZero);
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
            int want = m_Player.Inventory != null && m_Player.Inventory.Backpack.Wears(Items.ItemCatalog.Boots) ? 1 : 0;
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
        internal bool WorksOnDevice()
        {
            if (m_Player.IsOwner) return m_Player.HackTarget is Enemies.Detector;
            float reach = m_Player.HackReach + 0.6f;
            foreach (var d in Enemies.Detector.All)
            {
                if (d == null) continue;
                var to = d.transform.position - m_Player.transform.position;
                float vertical = Mathf.Abs(to.y);
                to.y = 0f;
                if (to.magnitude <= reach && vertical < 3.2f && (to.sqrMagnitude < 0.25f || Vector3.Dot(to.normalized, m_Player.transform.forward) > 0.2f)) return true;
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
            if (Rig == null) return;
            WidenBounds();
            Rig.ApplyLook(ShownLook);                                        // (the new renderers take the person's shapes too)
            PlayerPaint.Paint(Rig.transform, PlayerLooks.SlotOf(m_Player.ClientId), Clothes);
            if (!m_Player.IsOwner)
            {
                if (m_OwnLook != -1) m_OwnLook = -2; // looked out of here once: the new renderers are drawn anew
                return;
            }
            if (!m_Player.Callouts.ShownCalling) foreach (var r in Rig.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = PlayerController.OwnBodyLayer;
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
            foreach (var r in Rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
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
            if (m_Player.IsOwner && Rig == null) return; // (the owner's plain model: ShowOwnBody)
            bool shown = m_Player.IsOwner ? BodyShown : !m_Player.WatchedHere;
            if (!m_Player.IsOwner && shown && m_OwnLook == -1) return; // never looked out of here: as the prefab has it
            int look = (shown ? 1 : 0) | (m_Player.FlashlightOn && !shown ? 2 : 0) | (Rig != null ? 4 : 0);
            if (look == m_OwnLook) return;
            m_OwnLook = look;
            bool beam = m_Player.FlashlightOn && !shown;
            if (!m_Player.IsOwner) // the plain model, a shadow only like the owner's own (a style with a rigged human hides it anyway)
                foreach (var r in m_Player.BodyRenderers)
                    if (r != null) r.shadowCastingMode = shown ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            if (Rig == null) return;
            foreach (var r in Rig.GetComponentsInChildren<Renderer>(true))
            {
                if (r == Rig.OwnSkin) { r.enabled = !shown; continue; }
                bool head = !shown && (HumanMath.OnTheHead(r.name) || (r == Rig.Skin && (Rig.OwnSkin != null || Rig.HeadAlone)));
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
            foreach (var plain in new[] { m_Player.HeldHand, m_Player.ViewFlashlight })
                if (plain != null)
                    foreach (var r in plain.GetComponentsInChildren<Renderer>(true))
                        if (plain == m_Player.HeldHand || r.name.StartsWith("Body") || r.name.StartsWith("AccentSleeve")) r.enabled = !hidden;
        }

        internal float m_ClimbSpeed, m_LastPoseY, m_WorkingUntil, m_RungCarry, ClimbFeetAt;

        Vector4 m_HoldWas;

        void UpdateBodyPose()
        {
            float y = m_Player.transform.position.y, dt = Time.deltaTime;
            // (every peer measures the climb itself: the height is replicated with the position)
            float climb = dt > 0f ? Mathf.Clamp((y - m_LastPoseY) / dt, -4f, 4f) : 0f;
            m_LastPoseY = y;
            m_ClimbSpeed = m_Player.Pose == BodyPose.Ladder ? Mathf.Lerp(m_ClimbSpeed, climb, 1f - Mathf.Exp(-12f * dt)) : 0f;
            ClimbFeetAt = m_Player.Pose == BodyPose.Ladder ? ClimbFeetAt + climb * dt : 0f;
            if (!m_Player.IsOwner) return;
            // a rung of a ladder is heard by the robots (people hear each foot and hand on it: AudioDirector)
            if (m_Player.Pose != BodyPose.Ladder) m_RungCarry = 0f;
            else if (Audio.AudioRules.Rungs(ref m_RungCarry, climb * dt) > 0 && m_Player.IsSpawned && Tuning.Player.Noise.LadderRadius > 0f) m_Player.Noise.EmitNoise(Tuning.Player.Noise.LadderRadius);
            var hold = new Vector4(m_Player.HackTarget != null ? m_Player.HackProgress : 0f, m_Player.DoorTarget != null ? m_Player.DoorProgress : 0f,
                m_Player.UseTarget != null ? m_Player.UseProgress : 0f, m_Player.ReviveTarget != null ? m_Player.ReviveProgress : 0f);
            if (HumanMath.Growing(hold.x, m_HoldWas.x) || HumanMath.Growing(hold.y, m_HoldWas.y) || HumanMath.Growing(hold.z, m_HoldWas.z)
                || HumanMath.Growing(hold.w, m_HoldWas.w)) m_WorkingUntil = Time.time + 0.2f;
            m_HoldWas = hold;
            // (at a safe's dial the body crouches before it, the right hand on the knob: HumanRig.Controls.HoldDial — no take of its own)
            bool atTerminal = m_Player.UsingTerminal != null || (m_Player.Cracking != null && m_Player.CrackingSafe == null) || m_Player.AtConsole != null;
            m_Player.Pose = m_Player.Downed ? BodyPose.None : HumanMath.PoseOf(m_Player.Climbing, atTerminal, Time.time < m_WorkingUntil, m_Player.Tearing && m_Player.Netted);
        }

        internal bool BodyShown;

        /// <summary>
        /// Owner: the view looks out of the own body — what is on its head is a shadow only, the rest is seen under the eyes
        /// (the plain model, where a style has no rigged human, stays a shadow) — but watching a teammate while knocked out,
        /// it lies there to be seen whole, like anyone's.
        /// </summary>
        internal void ShowOwnBody(bool shown)
        {
            if (shown == BodyShown) return;
            BodyShown = shown;
            var mode = shown ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            foreach (var r in m_Player.BodyRenderers) if (r != null) r.shadowCastingMode = mode;
            UpdateOwnLook();
        }

        readonly List<Renderer> m_MirrorParts = new();
        readonly List<(bool enabled, bool off, UnityEngine.Rendering.ShadowCastingMode shadows)> m_MirrorWas = new();

        /// <summary>
        /// Owner: the body in a live mirror (<see cref="Stealth.Level.LiveMirror.WholeBody"/>) — while the reflection is
        /// filmed it is drawn whole, head and all, like anyone's; after, exactly as it was (what <see cref="UpdateOwnLook"/> set).
        /// </summary>
        internal void MirrorBody(bool whole)
        {
            if (whole)
            {
                m_MirrorParts.Clear();
                m_MirrorWas.Clear();
                if (!m_Player.IsOwner || BodyShown) return; // (seen whole already)
                if (Rig != null) Rig.GetComponentsInChildren(true, m_MirrorParts);
                else foreach (var r in m_Player.BodyRenderers) if (r != null) m_MirrorParts.Add(r);
                foreach (var r in m_MirrorParts)
                {
                    m_MirrorWas.Add((r.enabled, r.forceRenderingOff, r.shadowCastingMode));
                    if (Rig != null && r == Rig.OwnSkin) { r.enabled = false; continue; }
                    r.forceRenderingOff = false;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                return;
            }
            for (int i = 0; i < m_MirrorParts.Count && i < m_MirrorWas.Count; i++)
            {
                var r = m_MirrorParts[i];
                if (r == null) continue;
                var (enabled, off, shadows) = m_MirrorWas[i];
                r.enabled = enabled;
                r.forceRenderingOff = off;
                r.shadowCastingMode = shadows;
            }
            m_MirrorParts.Clear();
            m_MirrorWas.Clear();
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
            if (m_LegL == null && m_Player.Model != null)
                foreach (var t in m_Player.Model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "BodyLegL") { m_LegL = t; m_LegRestL = t.localRotation; }
                    else if (t.name == "BodyLegR") { m_LegR = t; m_LegRestR = t.localRotation; }
                }
            if (m_LegL == null || m_LegR == null) return;
            if (m_Player.SeatIndex >= 0)
            {
                // sitting: thighs forward
                m_LegL.localRotation = Quaternion.Slerp(m_LegL.localRotation, m_LegRestL * Quaternion.Euler(-80f, 0f, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime));
                m_LegR.localRotation = Quaternion.Slerp(m_LegR.localRotation, m_LegRestR * Quaternion.Euler(-80f, 0f, 0f), 1f - Mathf.Exp(-10f * Time.deltaTime));
                m_LegSwing = 0f;
                return;
            }
            bool still = m_Player.Downed || m_Player.InHatch || speed < 0.3f;
            float amplitude = still ? 0f : PlayerRules.LegSwing(speed, m_Player.Crouching);
            m_LegSwing = Mathf.MoveTowards(m_LegSwing, amplitude, Time.deltaTime * 160f);
            if (!still) m_StridePhase += speed / StepLength * Mathf.PI * Time.deltaTime;
            else if (m_LegSwing <= 0.01f) m_StridePhase = 0f; // the next walk starts from the rest pose
            float angle = Mathf.Sin(m_StridePhase) * m_LegSwing;
            m_LegL.localRotation = m_LegRestL * Quaternion.Euler(angle, 0f, 0f);
            m_LegR.localRotation = m_LegRestR * Quaternion.Euler(-angle, 0f, 0f);
        }

        /// <summary>Metres per step of the walking animation (the footstep sounds use the same length).</summary>
        const float StepLength = 1.25f;

        internal void UpdateModelPose()
        {
            UpdateRig();
            if (m_Player.Model == null) return;
            m_ModelSink = Mathf.MoveTowards(m_ModelSink, m_Player.InHatch ? PlayerController.HatchDepth : 0f, Time.deltaTime * 4f);
            if (m_Player.IsOwner) m_Player.Model.localPosition = Vector3.down * m_ModelSink;
            float y = m_Player.Downed ? 0.35f : (m_Player.Crouching ? 0.65f : 1f);
            m_Player.Model.localScale = new Vector3(1f, Mathf.MoveTowards(m_Player.Model.localScale.y, y, Time.deltaTime * 4f), 1f);
            if (m_Player.IsOwner) SwingLegs(m_Player.Motor.HorizontalSpeed);
            if (m_Player.IsOwner || Time.deltaTime <= 0f) { FollowRig(); return; }

            // Remote players: turn and tilt the head to the synced look and bob a little while walking.
            m_Player.ShownYaw = Mathf.Lerp(m_Player.ShownYaw, m_Player.LookYaw, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (m_Player.HeadPivot != null)
                m_Player.HeadPivot.localRotation = Quaternion.Slerp(m_Player.HeadPivot.localRotation,
                    Quaternion.Euler(Mathf.Clamp(m_Player.LookPitch, -60, 60), m_Player.ShownYaw, 0), 1f - Mathf.Exp(-12f * Time.deltaTime));
            // (walking in the car: his own steps in it, not the car's road)
            SmoothCarSpot();
            var pos = m_Player.StepsAt;
            var delta = pos - m_Player.LastModelPos;
            m_Player.LastModelPos = pos;
            delta.y = 0;
            float speed = delta.magnitude / Time.deltaTime;
            if (speed > 20f) speed = 0f; // teleport
            m_Player.RemoteSpeed = Mathf.Lerp(m_Player.RemoteSpeed, speed, 1f - Mathf.Exp(-10f * Time.deltaTime));
            float walk = Mathf.Clamp01(m_Player.RemoteSpeed / 3.6f);
            // the bob follows the steps: up at mid-stride, down when a foot lands (two per leg cycle)
            m_Player.Model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(m_StridePhase)) * 0.035f * walk - m_ModelSink, 0);
            m_Player.Model.localRotation = Quaternion.Euler(Mathf.Clamp(m_Player.RemoteSpeed * 0.6f, 0f, 4f), 0, Mathf.Sin(m_StridePhase) * 1.5f * walk);
            SwingLegs(m_Player.RemoteSpeed);
            FollowRig();
        }

        bool m_WasInCar;

        /// <summary>Where another player walking in the car is shown in it: the replicated spot, smoothed (<see cref="PlayerCarriedView.HoldInCar"/> puts him there).</summary>
        internal Vector3 ShownCarSpot { get; private set; }

        void SmoothCarSpot()
        {
            ShownCarSpot = m_WasInCar ? Vector3.Lerp(ShownCarSpot, m_Player.CarSpot, 1f - Mathf.Exp(-14f * Time.deltaTime)) : m_Player.CarSpot;
            m_WasInCar = m_Player.InCar;
        }

        /// <summary>The style's rigged human sinks into the hatch with the model (it is a sibling of the model, not its child).</summary>
        internal void FollowRig()
        {
            // in the car every peer puts the model right on its seat (the synced position lags behind the moving car)
            var car = TheCar;
            int seat = m_Player.SeatIndex;
            if (seat >= 0 && car.Seats[seat] != null && m_Player.Model != null)
            {
                m_Player.Model.SetPositionAndRotation(car.Seats[seat].position - Vector3.up * PlayerUseActions.ModelUnderSeat, car.transform.rotation);
                m_Player.Model.localScale = Vector3.one;
            }
            // on the seat by the campfire while picking the look: the player stands on the seat's top, the sitting body
            // under it as in the car (its hips on the seat)
            else if (m_Player.Choosing && m_Player.Model != null) m_Player.Model.localPosition = Vector3.down * (PlayerUseActions.ModelUnderSeat + m_ModelSink);
            if (Rig != null && m_Player.Model != null) Rig.transform.localPosition = m_Player.Model.localPosition;
        }

        internal void SyncLookPitch()
        {
            m_Player.PitchSyncTimer -= Time.deltaTime;
            if (m_Player.PitchSyncTimer > 0f) return;
            m_Player.PitchSyncTimer = 0.1f;
            var pitch = (sbyte)Mathf.Clamp(Mathf.RoundToInt(m_Player.Motor.Pitch), -88, 88);
            if (Mathf.Abs(pitch - m_Player.LookPitch) >= 2) m_Player.LookPitch = pitch;
            // the head's turn off the held body (the ladder, a seat): back to 0 exactly when let go
            var yaw = (sbyte)Mathf.Clamp(Mathf.RoundToInt(m_Player.Motor.HeadYaw), -127, 127);
            if (Mathf.Abs(yaw - m_Player.LookYaw) >= 2 || (yaw == 0 && m_Player.LookYaw != 0)) m_Player.LookYaw = yaw;
        }
    }
}
