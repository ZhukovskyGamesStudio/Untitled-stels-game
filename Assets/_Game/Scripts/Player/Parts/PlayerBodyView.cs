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
    /// The player: the body other players see — the style's rigged human, where it stands and what it is busy with (see <see cref="PlayerController"/>).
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

        /// <summary>How deep the body has sunk into the hatch, metres.</summary>
        float m_Sink;

        /// <summary>How far the body's root is under the floor while it sits in a console's chair, metres: its hips on the seat.</summary>
        float m_DeskSink;

        GameObject m_RigPrefab;

        internal HumanRig Rig;

        /// <summary>The template person the rig is now (<see cref="PlayerController.Person"/> follows the look).</summary>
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

        /// <summary>The look's outfit and hairstyle go on the rig.</summary>
        void Dress() =>
            m_Wardrobe.Dress(Outfit, VisualStyles.Wardrobe, HumanLookRules.HairItem(HumanLookRules.Resolve(m_Player.Look, Rig.PresetLook)));

        /// <summary>What the look wears: its picks over the template person's own outfit (HumanLookRules.Outfit).</summary>
        List<string> Outfit => HumanLookRules.Outfit(m_Player.Look, VisualStyles.OutfitFor(LookDepartment));

        /// <summary>The clothes' colour: the top's (worn on the rig, or the look's pick).</summary>
        internal Color Clothes => PlayerLooks.ClothesColor(m_Wardrobe != null ? m_Wardrobe.ItemIn("top") : HumanLookRules.WornIn(m_Player.Look, 0, VisualStyles.OutfitFor(m_Player.Person)));

        /// <summary>The look's outfit and hairstyle on the rig; boots carried go on again after it.</summary>
        void DressOutfit()
        {
            if (m_Wardrobe == null || Rig == null) return;
            Dress();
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
        /// The style's rigged human (VisualStyles.PlayerRigFor): swapped when the style or the template person changes,
        /// painted for the slot, posed every frame. Purely visual.
        /// </summary>
        void UpdateRig()
        {
            // another template person (the look came over the wire): its rig in place of this one
            LookDepartment = m_Player.Person;
            var prefab = VisualStyles.PlayerRigFor(LookDepartment);
            if (prefab != m_RigPrefab)
            {
                if (Rig != null) Object.Destroy(Rig.gameObject);
                Rig = null;
                m_RigPrefab = prefab;
                if (prefab != null)
                {
                    var go = Object.Instantiate(prefab, m_Player.transform);
                    go.transform.SetLocalPositionAndRotation(Vector3.down * m_Sink, Quaternion.identity);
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
            m_Player.VaultPanels.ShowHand();
            if (Rig == null) return;
            UpdateBootsWorn();
            UpdateOwnLook();
            float speed = m_Player.IsOwner ? m_Player.Motor.HorizontalSpeed : m_Player.RemoteSpeed;
            // the hand's thing: everyone sees it carried in the rig's right hand (the owner keeps the first-person one)
            var held = m_Player.HeldThing != null ? m_Player.HeldThing.parent : null;
            bool holding = held != null && held.gameObject.activeSelf;
            Rig.Held = m_Player.IsOwner && !BodyShown ? null : held; // (the owner's own too while the body is seen: the start screen)
            Rig.Cupped = m_Player.Hand.HeldShape >= 0 && Items.ItemCatalog.HeldPoseOf(m_Player.Hand.HeldShape).Compact;
            // the owner looks out of his own body: it hangs from his eyes, and its own right hand holds what the view
            // holds, where the view holds it (the thing's anchor); a knocked-out teammate looking
            // through these eyes sees the body under them the same way (not in a seat: there the rig moves the eyes, and
            // the watcher's camera follows the owner's own)
            bool inside = m_Player.IsOwner && !BodyShown;
            var watcher = m_Player.WatchedHere && m_Player.SeatIndex < 0 ? LocalPlayer.Camera : null;
            Rig.Eyes = inside && m_Player.Camera != null ? m_Player.Camera.transform : watcher != null ? watcher.transform : null;
            if (m_Player.IsOwner)
            {
                m_Player.Motor.BodyEyes = inside && Rig.EyeHeight > 0f ? Rig.EyeHeight - m_DeskSink : 0f; // (over the player's feet: a sitting body's root is under them)
                m_Player.Motor.BodyRises = inside && Rig.Rises;
                m_Player.Motor.BodyLean = inside ? Rig.ViewLean : Vector3.zero;
            }
            // One way for every eye: the thing hangs before the holder's eyes and his right hand takes it there by its
            // grip — in his own view (the anchor under the camera) and in everyone else's (the rig puts the anchor before
            // its own head the same way: HumanRig.PlaceHeld).
            var grip = holding && m_Player.Grips != null ? m_Player.Grips.Of(m_Player.Hand.HeldShape) : null;
            Rig.Hold = grip;
            Rig.HoldLeft = null;
            Rig.Grip = grip != null ? held : null;
            m_Player.Hand.AnchorNow(out Rig.HeldAt, out Rig.HeldTurn);
            // hacking a robot or a sensor with the keyboard in the hand: the other hand types on it (a door, a lock, a
            // grille worked with the keyboard in hand is not typed at)
            Rig.Types = grip != null && m_Player.Pose == BodyPose.Work && m_Player.Hand.HeldShape is Items.ItemCatalog.Keyboard or Items.ItemCatalog.ProKeyboard && WorksOnDevice();
            Rig.TypeOn = m_Player.HeldThing;
            Rig.TypeBox = m_Player.Hand.HeldShape >= 0 ? PlayerHand.ModelBounds(m_Player.Hand.HeldShape) : default;
            Rig.TypeHand = m_Player.Grips != null ? m_Player.Grips.Typing : null;
            // the shelter map: open in both of the body's own hands (its sheet is the frame both grips are in)
            var map = m_Player.HeldMap != null && m_Player.HeldMap.activeSelf && m_Player.Grips != null && m_Player.Grips.Map(false) != null ? m_Player.HeldMap.transform : null;
            float looks = m_Player.IsOwner ? m_Player.Motor.Pitch : m_Player.LookPitch;
            if (map != null)
            {
                holding = true;
                Rig.Held = inside ? null : map;
                Rig.Grip = map;
                Rig.Hold = m_Player.Grips.Map(false);
                Rig.HoldLeft = m_Player.Grips.Map(true);
                Rig.HeldTurn = HeldGripRules.MapTurn(looks);
                Rig.HeldAt = Rig.HeldTurn * HeldGripRules.MapFromEyes;
            }
            m_Player.HandWork.Show(Rig, holding && grip != null, map != null);
            HoldTheWheel();
            HoldTheLadder();
            m_Player.PullingUp.ShowHands(Rig);
            Rig.Wrapped = m_Player.Downed && m_Player.Captive == CaptiveKind.Cocoon;
            Rig.LyingEyes = m_Player.Downed && m_Player.Captive != CaptiveKind.Carried; // (carried off: the view from behind, PlayerCarriedView)
            Rig.FaceUp = m_Player.Downed && m_Player.Captive == CaptiveKind.Ward; // laid in her bed: face up at the ceiling
            m_Player.Captivity.DragRig();
            // in the chair at a console: the legs under the desk, the eyes on the screens, whatever way the player last looked
            bool desk = m_Player.Pose == BodyPose.Sit;
            Rig.AtDesk = desk;
            Rig.Passenger = m_Player.SeatIndex > 0 || desk;
            if (desk) Rig.SeatFloor = m_DeskSink;
            else if (Rig.Passenger) Rig.SeatFloor = PlayerUseActions.ModelUnderSeat - TheCar.SeatHeight(m_Player.SeatIndex);
            float pitch = desk ? DeskSeatRules.LooksDown : looks;
            Rig.Pose(speed, m_Player.Crouching && !Rig.Work.AtScreen, m_Player.Downed, pitch, m_Player.SeatIndex >= 0 || m_Player.Choosing || desk, m_Player.Pose, m_ClimbSpeed, holding, desk ? 0f : m_Player.ShownLookYaw);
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
        (int version, int count) m_BootsFor = (-1, -1);
        bool m_BootsOn;

        // every frame: the backpack is asked again only when it changed
        bool BootsOn()
        {
            var inv = m_Player.Inventory;
            if (inv == null) return false;
            var stamp = inv.Stamp;
            if (stamp != m_BootsFor)
            {
                m_BootsFor = stamp;
                m_BootsOn = inv.Backpack.Wears(Items.ItemCatalog.Boots);
            }
            return m_BootsOn;
        }

        /// <summary>
        /// Boots (plain or jump boots) anywhere on the player are on their feet: the wardrobe's boots made for this person;
        /// without them, the outfit's own shoes again (every peer: backpacks are replicated).
        /// </summary>
        void UpdateBootsWorn()
        {
            if (m_Wardrobe == null) return;
            int want = BootsOn() ? 1 : 0;
            if (want == m_BootsWorn) return;
            m_BootsWorn = want;
            const string slot = "feet", boots = "boots";
            if (want == 1)
            {
                if (m_Wardrobe.ItemIn(slot) == boots) return;
                WearItem piece = null;
                foreach (var p in VisualStyles.Wardrobe)
                    if (p != null && p.Who == m_Wardrobe.Who && p.Item == boots) { piece = p; break; }
                if (piece != null) m_Wardrobe.Wear(piece);
                else m_Wardrobe.WearOwn(slot); // (the person whose own shoes are the boots)
                return;
            }
            Dress();
        }

        /// <summary>
        /// At work on a robot or a sensor (the keyboard is typed at only then): the owner knows his target; everyone else
        /// sees a robot or a device within hacking reach before the body (what is worked on is not on the wire).
        /// </summary>
        internal bool WorksOnDevice()
        {
            if (m_Player.IsOwner) return m_Player.HackTarget is Enemies.Detector;
            float reach = m_Player.HackReach + 0.6f;
            foreach (var d in Enemies.Detector.Around(m_Player.transform.position + Vector3.up * Level.ReachSearch.Middle, reach + 1f))
            {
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
            PlayerPaint.Paint(Rig.transform, m_Player.Slot, Clothes);
            if (m_Player.Callouts.ShownCalling) m_Player.Callouts.ShowBody();
            if (!m_Player.IsOwner)
            {
                if (m_OwnLook != -1) m_OwnLook = -2; // looked out of here once: the new renderers are drawn anew
                return;
            }
            foreach (var r in Rig.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = PlayerController.OwnBodyLayer;
            m_OwnLook = -1;
            UpdateOwnLook();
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

        /// <summary>
        /// How the body is drawn for whoever looks out of it now — its owner, or a knocked-out teammate watching through
        /// its eyes (<see cref="WatchedHere"/>). Looking out of it: no head (a shadow only) and the skin without one
        /// (<see cref="HumanRig.OwnSkin"/>); with the flashlight on, no shadow of it either — the beam starts at the head and
        /// threw the owner's own shadow before him (the culling mask does not keep casters out of it in Forward+).
        /// Anyone else's body, not watched, is drawn whole.
        /// </summary>
        void UpdateOwnLook()
        {
            if (Rig == null) return;
            bool shown = m_Player.IsOwner ? BodyShown : !m_Player.WatchedHere;
            if (!m_Player.IsOwner && shown && m_OwnLook == -1) return; // never looked out of here: as the prefab has it
            int look = (shown ? 1 : 0) | (m_Player.FlashlightOn && !shown ? 2 : 0);
            if (look == m_OwnLook) return;
            m_OwnLook = look;
            bool beam = m_Player.FlashlightOn && !shown;
            foreach (var r in Rig.GetComponentsInChildren<Renderer>(true))
            {
                if (r == Rig.OwnSkin) { r.enabled = !shown; continue; }
                bool head = !shown && (HumanMath.OnTheHead(r.name) || (r == Rig.Skin && (Rig.OwnSkin != null || Rig.HeadAlone)));
                r.forceRenderingOff = head && beam;
                r.shadowCastingMode = head ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    : beam ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        internal float m_ClimbSpeed, m_LastPoseY, m_WorkingUntil, m_RungCarry;

        Vector4 m_HoldWas;

        void UpdateBodyPose()
        {
            float y = m_Player.transform.position.y, dt = Time.deltaTime;
            // (every peer measures the climb itself: the height is replicated with the position)
            float climb = dt > 0f ? Mathf.Clamp((y - m_LastPoseY) / dt, -4f, 4f) : 0f;
            m_LastPoseY = y;
            m_ClimbSpeed = m_Player.Pose == BodyPose.Ladder ? Mathf.Lerp(m_ClimbSpeed, climb, 1f - Mathf.Exp(-12f * dt)) : 0f;
            if (!m_Player.IsOwner) return;
            // a rung of a ladder is heard by the robots (people hear each foot and hand on it: AudioDirector)
            if (m_Player.Pose != BodyPose.Ladder) m_RungCarry = 0f;
            else if (Audio.AudioRules.Rungs(ref m_RungCarry, climb * dt) > 0 && m_Player.IsSpawned && Tuning.Player.Noise.LadderRadius > 0f) m_Player.Noise.EmitNoise(Tuning.Player.Noise.LadderRadius);
            var hold = new Vector4(m_Player.HackTarget != null ? m_Player.HackProgress : 0f, m_Player.DoorTarget != null ? m_Player.DoorProgress : 0f,
                m_Player.UseTarget != null ? m_Player.UseProgress : 0f, m_Player.ReviveTarget != null ? m_Player.ReviveProgress : 0f);
            if (HumanMath.Growing(hold.x, m_HoldWas.x) || HumanMath.Growing(hold.y, m_HoldWas.y) || HumanMath.Growing(hold.z, m_HoldWas.z)
                || HumanMath.Growing(hold.w, m_HoldWas.w)) m_WorkingUntil = Time.time + 0.2f;
            m_HoldWas = hold;
            // (at a safe's dial the body crouches before it, a hand on the knob: HumanRig.Controls.HoldDial — no take of its own)
            // (at a kiosk it stands as it is, a finger to the screen now and then, before a power dial it crouches: HumanRigWork.TouchScreen, TurnKnob)
            bool atTerminal = (m_Player.UsingTerminal != null && !m_Player.UsingTerminal.HasTouch && !m_Player.UsingTerminal.HasDial) || (m_Player.Cracking != null && m_Player.CrackingSafe == null) || m_Player.AtConsole != null;
            bool stands = !m_Player.HandWork.SteppingUp && !m_Player.DeskSeat.Holds; // (walking up to its work first, or over to the chair)
            m_Player.Pose = m_Player.Downed ? BodyPose.None
                : HumanMath.PoseOf(m_Player.Climbing, atTerminal && stands, Time.time < m_WorkingUntil && stands, m_Player.Tearing && m_Player.Netted, m_Player.HandWork.Kneels && stands, m_Player.DeskSeat.Sits, m_Player.FurnitureHit.Swings, m_Player.PullingUp.Holds);
        }

        internal bool BodyShown;

        /// <summary>
        /// Owner: the view looks out of the own body — what is on its head is a shadow only, the rest is seen under the eyes
        /// — but watching a teammate while knocked out, it lies there to be seen whole, like anyone's.
        /// </summary>
        internal void ShowOwnBody(bool shown)
        {
            if (shown == BodyShown) return;
            BodyShown = shown;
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
                if (!m_Player.IsOwner || BodyShown || Rig == null) return; // (seen whole already)
                Rig.GetComponentsInChildren(true, m_MirrorParts);
                foreach (var r in m_MirrorParts)
                {
                    m_MirrorWas.Add((r.enabled, r.forceRenderingOff, r.shadowCastingMode));
                    if (r == Rig.OwnSkin) { r.enabled = false; continue; }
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

        /// <summary>How fast the body goes down on a console's chair, and up off it, metres a second.</summary>
        const float SinkSpeed = 0.35f / DeskSeatRules.SitTime;

        internal void UpdateBody()
        {
            UpdateRig();
            m_Player.DeskSeat.Show();
            m_DeskSink = Mathf.MoveTowards(m_DeskSink, m_Player.Pose == BodyPose.Sit ? PlayerUseActions.ModelUnderSeat - m_Player.DeskSeat.SeatTop : 0f, Time.deltaTime * SinkSpeed);
            m_Sink = Mathf.MoveTowards(m_Sink, m_Player.InHatch ? PlayerController.HatchDepth : 0f, Time.deltaTime * 4f);
            if (!m_Player.IsOwner && Time.deltaTime > 0f) UpdateRemote();
            FollowRig();
        }

        /// <summary>Another player: the head's turn smoothed, and how fast the body walks, read off where it is.</summary>
        void UpdateRemote()
        {
            m_Player.ShownYaw = Mathf.Lerp(m_Player.ShownYaw, m_Player.LookYaw, 1f - Mathf.Exp(-12f * Time.deltaTime));
            // (walking in the car: his own steps in it, not the car's road)
            SmoothCarSpot();
            var pos = m_Player.StepsAt;
            var delta = pos - m_Player.LastModelPos;
            m_Player.LastModelPos = pos;
            delta.y = 0;
            float speed = delta.magnitude / Time.deltaTime;
            if (speed > 20f) speed = 0f; // teleport
            m_Player.RemoteSpeed = Mathf.Lerp(m_Player.RemoteSpeed, speed, 1f - Mathf.Exp(-10f * Time.deltaTime));
        }

        bool m_WasInCar;

        /// <summary>Where another player walking in the car is shown in it: the replicated spot, smoothed (<see cref="PlayerCarriedView.HoldInCar"/> puts him there).</summary>
        internal Vector3 ShownCarSpot { get; private set; }

        void SmoothCarSpot()
        {
            ShownCarSpot = m_WasInCar ? Vector3.Lerp(ShownCarSpot, m_Player.CarSpot, 1f - Mathf.Exp(-14f * Time.deltaTime)) : m_Player.CarSpot;
            m_WasInCar = m_Player.InCar;
        }

        /// <summary>The rigged human at its place: the player's feet, sunk into the hatch, or on its seat.</summary>
        internal void FollowRig()
        {
            if (Rig == null) return;
            // in the car every peer puts the body right on its seat (the synced position lags behind the moving car)
            var car = TheCar;
            int seat = m_Player.SeatIndex;
            if (seat >= 0 && car.Seats[seat] != null) Rig.transform.position = car.Seats[seat].position - Vector3.up * PlayerUseActions.ModelUnderSeat;
            // on the edge of their bed in the bunkroom while picking the look: the player stands on the seat's top, the sitting body
            // under it as in the car (its hips on the seat)
            else Rig.transform.localPosition = Vector3.down * (m_Sink + m_DeskSink + (m_Player.Choosing ? PlayerUseActions.ModelUnderSeat : 0f));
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
