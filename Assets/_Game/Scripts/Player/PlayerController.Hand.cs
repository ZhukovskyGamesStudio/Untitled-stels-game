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
    /// <summary>The player: the hand: the flashlight and the held map (see <see cref="PlayerController"/>).</summary>
    public partial class PlayerController
    {
        // ------------------------------------------------------------------ the hand: flashlight

        [Tooltip("The flashlight's beam (off unless a charged flashlight in the hand is switched on).")]
        public Light Flashlight;
        [Tooltip("A faint light round the eyes, only its owner's (the style sets its strength: StyleWorld.EyeGlow).")]
        public Light EyeGlow;
        [Tooltip("The hand holding the flashlight, seen in the first-person view while a flashlight is in the hand slot (owner only).")]
        public GameObject ViewFlashlight;
        [Tooltip("The shelter map held open in front of the face while it is in the hand slot (every peer sees it: a thing in the world, not UI).")]
        public GameObject HeldMap;
        [Tooltip("Anything else in the hand slot (not the flashlight, not the map: they have their own), shown low in front of the view; every peer sees it. Its parent is the anchor that is shown and hidden.")]
        public MeshFilter HeldThing;
        [Tooltip("The right hand closed round what it holds, in the first-person view (owner only; a child of the held thing's anchor, its fist at the anchor).")]
        public GameObject HeldHand;
        [Tooltip("How the hand holds each thing (Data/HeldGrips, baked by Stealth → Bake Held Grips); none or no grip of a thing: the old fist at the anchor.")]
        public HeldGrips Grips;
        [Tooltip("The items' meshes, colours and models (Data/ItemVisuals).")]
        public Items.ItemVisuals Visuals;
        /// <summary>The flashlight in the hand shines (server-decided, replicated).</summary>
        public bool FlashlightOn { get; private set; }
        float m_Drain;

        /// <summary>Owner: the hand key (R) — use what the hand holds, whatever it is (no other key uses a held thing).</summary>
        void UpdateHand()
        {
            if (!Controls.Pressed(GameAction.UseHand) || CursorMode || Downed) return;
            // the tablet opens and closes its map on this peer only
            var inv = GetComponent<PlayerInventory>();
            if (inv != null && inv.Holds(Items.ItemCatalog.Tablet)) { TabletOpen = !TabletOpen; return; }
            // the stunner: every robot and camera of the house freezes (the server takes it out of the hand)
            if (inv != null && inv.Holds(Items.ItemCatalog.Stun)) { Link.SendGadget(); return; }
            if (UseCraftedInHand(inv)) return;
            Link.SendUseHand();
        }

        /// <summary>Owner: the tablet is raised to the eyes (the hand key toggles it while the tablet is held).</summary>
        public bool TabletOpen { get; private set; }

        bool m_HasScreen;              // the held model has a screen (the tablet): its box in the held thing's space
        Bounds m_ScreenBox;
        float m_Raise;                 // 0 the tablet low in the hand .. 1 up before the eyes
        Vector3 m_HolderPos;           // the hand's anchor as built
        Quaternion m_HolderRot;
        bool m_HolderKnown;

        /// <summary>
        /// Owner: the tablet in the hand — where its screen face is (<paramref name="parent"/>: the held thing, whose space
        /// is the model's: X along it, +Y up; <paramref name="box"/>: the screen face's box there). False without one.
        /// </summary>
        public bool HeldScreen(out Transform parent, out Bounds box)
        {
            parent = HeldThing != null ? HeldThing.transform : null;
            box = m_ScreenBox;
            return IsOwner && m_HasScreen && parent != null && parent.gameObject.activeInHierarchy;
        }

        /// <summary>
        /// Owner, every frame: the hand's anchor between its place low on the right and up before the eyes (the tablet
        /// raised: its screen centred in the view, facing it).
        /// </summary>
        void UpdateRaise(GameObject anchor)
        {
            // (its place by the rule: before the eyes, or on its way out of the pocket and back)
            AnchorNow(out m_HolderPos, out m_HolderRot);
            m_HolderKnown = true;
            if (!m_HasScreen) TabletOpen = false;
            m_Raise = Mathf.MoveTowards(m_Raise, TabletOpen && m_HasScreen ? 1f : 0f, Time.deltaTime * 4f);
            float k = m_Raise * m_Raise * (3f - 2f * m_Raise);
            var t = anchor.transform;
            if (k <= 0f) { t.SetLocalPositionAndRotation(m_HolderPos, m_HolderRot); return; }
            // the screen's centre in the anchor's own space; raised, it sits RaisedAt before the eyes, facing them
            var centre = new Vector3(m_ScreenBox.center.x, m_ScreenBox.max.y, m_ScreenBox.center.z);
            var inAnchor = t.InverseTransformPoint(HeldThing.transform.TransformPoint(centre));
            // (however the hand holds it low: raised, its screen — the model's +Y — faces the eyes, its length level)
            var up = Quaternion.LookRotation(Vector3.up, Vector3.back) * Quaternion.Inverse(HeldThing.transform.localRotation);
            var upPos = RaisedAt - up * inAnchor;
            t.SetLocalPositionAndRotation(Vector3.Lerp(m_HolderPos, upPos, k), Quaternion.Slerp(m_HolderRot, up, k));
        }

        /// <summary>Where the raised tablet's screen is, in the head's space (metres before the eyes, a touch low).</summary>
        static readonly Vector3 RaisedAt = new(0f, -0.012f, 0.17f);

        /// <summary>
        /// Server: the hand key. A flashlight switches on (if it has charge) or off; a battery goes into the first flashlight
        /// in the backpack that is not full.
        /// </summary>
        public void UseHandServer()
        {
            var inv = GetComponent<PlayerInventory>();
            int hand = inv.HandIndex();
            if (Downed || hand < 0) return;
            var e = inv.Items[hand];
            if (UseConsumableServer(inv, e)) return;
            if (e.Shape == Items.ItemCatalog.Flashlight)
            {
                FlashlightOn = !FlashlightOn && e.Color > 0;
                return;
            }
            if (e.Shape == Items.ItemCatalog.Battery)
                for (int i = 0; i < inv.Items.Count; i++)
                    if (inv.CanRecharge(i)) { inv.RechargeServer(hand, i); return; }
        }

        /// <summary>Server: the flashlight drains while it shines; it goes out when empty, put away or when its holder falls.</summary>
        void UpdateFlashlightServer(float dt)
        {
            if (!FlashlightOn) { m_Drain = 0f; return; }
            var inv = GetComponent<PlayerInventory>();
            int hand = inv.HandIndex();
            if (Downed || InHatch || hand < 0 || inv.Items[hand].Shape != Items.ItemCatalog.Flashlight || inv.Items[hand].Color == 0)
            {
                FlashlightOn = false;
                return;
            }
            float seconds = Mathf.Max(1f, Configs.Tuning.Items.Gadgets.FlashlightSeconds);
            m_Drain += dt * Items.ItemCatalog.FullCharge / seconds;
            if (m_Drain < 1f) return;
            int used = Mathf.FloorToInt(m_Drain);
            m_Drain -= used;
            int charge = Mathf.Max(0, inv.Items[hand].Color - used);
            inv.SetChargeServer(hand, (byte)charge);
            if (charge == 0) FlashlightOn = false;
        }

        /// <summary>The flashlight is held by its baked grip, as every thing is (else: the old view model with a hand of its own).</summary>
        bool TorchByGrip => Grips != null && Grips.Of(Items.ItemCatalog.Flashlight) != null;

        /// <summary>
        /// The held thing's anchor from the eyes now, for every peer: on its way out of the pocket or back
        /// (<see cref="HeldGripRules.Anchor"/>), and — the hands at work with a screwdriver in them — brought to the work
        /// and turned (<see cref="HeldGripRules.Unscrew"/>).
        /// </summary>
        void AnchorNow(out Vector3 at, out Quaternion turn)
        {
            HeldGripRules.Anchor(m_Lowered, out at, out turn);
            bool screws = Pose == BodyPose.Work && m_Lowered <= 0f && m_HeldShape is Items.ItemCatalog.Screwdriver or Items.ItemCatalog.ProScrewdriver && WorksAScrew();
            if (Time.frameCount != m_UnscrewFrame)
            {
                m_UnscrewFrame = Time.frameCount;
                m_Unscrew = Mathf.MoveTowards(m_Unscrew, screws ? 1f : 0f, Time.deltaTime * 5f);
            }
            var grip = m_Unscrew > 0f && Grips != null && m_HeldShape >= 0 ? Grips.Of(m_HeldShape) : null;
            if (grip == null || HeldThing == null) return;
            // the tool's own axis in the anchor: a model lies along X, its middle half its height up; the working end by its held pose
            var size = Items.ItemCatalog.ModelSize(m_HeldShape);
            float end = Items.ItemCatalog.HeldPoseOf(m_HeldShape).Forward < 0f ? -1f : 1f;
            var pivot = grip.Thing + grip.ThingTurn * (new Vector3(0f, size.y * 0.5f, 0f) * HeldThing.transform.localScale.x);
            HeldGripRules.Unscrew(ref at, ref turn, pivot, grip.ThingTurn * (Vector3.right * end), m_Unscrew, Time.time);
        }

        float m_Unscrew;
        int m_UnscrewFrame = -1;

        /// <summary>
        /// At work on something that really is unscrewed (a crawl way's grille, a duct's grate, a device taken apart) — the
        /// screwdriver turns only then, not while a drawer or a door is worked with it in the hand. The owner knows his
        /// target; everyone else sees such a thing within reach before the body (what is worked on is not on the wire).
        /// </summary>
        bool WorksAScrew()
        {
            if (IsOwner)
                return (UseTarget != null && UseTarget.Kind is Level.UseKind.VentGrille or Level.UseKind.VentGrate && UseProgress > 0f)
                       || (Unscrewing && HackTarget != null);
            foreach (var i in Level.Interactable.All)
            {
                if (i == null || i.Kind is not (Level.UseKind.VentGrille or Level.UseKind.VentGrate)) continue;
                var to = i.Point - transform.position;
                if (to.magnitude <= i.Reach + 1f && (new Vector2(to.x, to.z).sqrMagnitude < 0.25f || Vector3.Dot(new Vector3(to.x, 0f, to.z).normalized, transform.forward) > 0.2f)) return true;
            }
            return Unscrewing || WorksOnDevice();
        }

        int m_HeldShape = -1, m_HeldColor = -1;
        float m_Lowered = 1f;          // 0 the thing held up .. 1 in the pocket (HeldGripRules.Anchor)
        GameObject m_HeldModel;
        Quaternion? m_HeldRot;
        Vector3? m_HeldPos;

        /// <summary>A mesh with no bounds is taken as this big, metres.</summary>
        const float HeldSize = 0.12f;
        /// <summary>The top of the closed fist over the anchor (the grip's axis), metres: a compact thing rests there.</summary>
        const float FistTop = 0.035f;

        /// <summary>
        /// Every peer: what the hand slot holds is in the hand — its own model if it has one (a key, the speaker, the
        /// screwdriver…), else its piece in its colour, sized to the hand. The flashlight and the map have their own.
        /// </summary>
        void UpdateHeldThing()
        {
            if (HeldThing == null || Visuals == null) return;
            var anchor = HeldThing.transform.parent != null ? HeldThing.transform.parent.gameObject : HeldThing.gameObject;
            var inv = GetComponent<PlayerInventory>();
            int hand = inv != null ? inv.HandIndex() : -1;
            int shape = -1, color = 0;
            var game = GameManager.Instance;
            bool picking = game != null && game.Picking;
            UpdateBeltThing(picking);
            if (picking)
            {
                // the run's start screen: the class's main tool is in the hand already, the extra item hangs on the belt
                // (UpdateBeltThing) — the team in the row sees what everyone takes (the backpack gets both when the run
                // starts: GiveLoadoutServer)
                shape = Items.ItemCatalog.ClassTools[Mathf.Clamp(LoadoutClass, 0, Items.ItemCatalog.ClassTools.Length - 1)];
                color = Items.ItemCatalog.FreshColor(shape, 0);
            }
            else if (hand >= 0 && !Downed && !InHatch && UsingTerminal == null && SeatIndex < 0 && Pose != BodyPose.Ladder && !Netted)
            {
                // (not on a ladder: both hands are on its rungs; not in a net: they are in it)
                var e = inv.Items[hand];
                // (the flashlight too, by its grip like any thing; without a grip of it: its own view model, below)
                bool ownWay = e.Shape == Items.ItemCatalog.ShelterMap || (e.Shape == Items.ItemCatalog.Flashlight && !TorchByGrip);
                if (!ownWay) { shape = e.Shape; color = e.Color; }
            }
            // Out of the pocket and back: the hand goes down with what it holds, the thing changes there, and it comes up
            // with the new one (or empty). A hand that is taken off at once — its owner falls, takes a ladder, a seat, a
            // terminal — just lets go.
            bool up = shape >= 0 && shape == m_HeldShape;
            if (up && color != m_HeldColor) ShowHeld(shape, color);
            if (shape < 0 && hand >= 0) m_Lowered = 1f;
            m_Lowered = Mathf.MoveTowards(m_Lowered, up ? 0f : 1f, Time.deltaTime / (up ? HeldGripRules.DrawTime : HeldGripRules.StowTime));
            if (!up && m_Lowered >= 1f)
            {
                if (shape >= 0) ShowHeld(shape, color);
                else m_HeldShape = -1;
            }
            bool show = m_HeldShape >= 0;
            if (anchor.activeSelf != show) anchor.SetActive(show);
            if (!show && IsOwner && m_HolderKnown && (m_Raise > 0f || TabletOpen))
            {
                m_Raise = 0f;
                TabletOpen = false;
                anchor.transform.SetLocalPositionAndRotation(m_HolderPos, m_HolderRot);
            }
            // the view's own hand only while looking out of the body (on the start screen the body holds it: UpdateRig)
            bool viewHand = show && IsOwner && !m_BodyShown;
            if (HeldHand != null && HeldHand.activeSelf != viewHand) HeldHand.SetActive(viewHand);
            if (!show) return;
            if (IsOwner) UpdateRaise(anchor);
            // a remote player's head does not pitch: the thing follows their look up and down
            // (with a rigged human the rig then carries it in its right palm, after the animation: HumanRig.PlaceHeld)
            if (!IsOwner)
                anchor.transform.SetLocalPositionAndRotation(m_HeldPos ??= anchor.transform.localPosition,
                    (m_HeldRot ??= anchor.transform.localRotation) * Quaternion.Euler(LookPitch * 0.6f, 0f, 0f));
        }

        GameObject m_BeltModel;
        int m_BeltShape = -1;

        /// <summary>How far out from the hips' middle the belt's thing hangs (on the left hip: the right hand holds), metres.</summary>
        const float BeltSide = 0.185f;
        /// <summary>The belt's height under the hips' bone, metres.</summary>
        const float BeltDrop = 0.02f;

        /// <summary>
        /// Every peer, the start screen: the extra item picked hangs on the rig's belt by the left hip, its longest side
        /// down, sized as it is in the hand (the main tool is in the hand: <see cref="UpdateHeldThing"/>). Gone otherwise.
        /// </summary>
        void UpdateBeltThing(bool picking)
        {
            int want = picking && m_Rig != null && m_Rig.Hips != null && m_BodyShownOrRemote
                ? Items.ItemCatalog.StartItems[Mathf.Clamp(LoadoutItem, 0, Items.ItemCatalog.StartItems.Length - 1)] : -1;
            var model = want >= 0 && Visuals != null && Visuals.Models != null && want < Visuals.Models.Length ? Visuals.Models[want] : null;
            if (model == null) want = -1;
            if (want != m_BeltShape)
            {
                if (m_BeltModel != null) Destroy(m_BeltModel);
                m_BeltModel = null;
                m_BeltShape = want;
                if (want >= 0)
                {
                    m_BeltModel = Instantiate(model, transform);
                    foreach (var c in m_BeltModel.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
            }
            if (m_BeltModel == null) return;
            var b = ModelBounds(want);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float scale = longest > 1e-3f ? Items.ItemCatalog.HeldPoseOf(want).Length / longest : 1f;
            // its longest side down: model X or Z turned onto the vertical
            var hang = b.size.y >= b.size.x && b.size.y >= b.size.z ? Quaternion.identity
                     : b.size.x >= b.size.z ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
            var body = m_Rig.transform;
            var turn = body.rotation * Quaternion.Euler(0f, 90f, 0f) * hang;  // its broad face against the thigh
            var e = b.extents * scale;
            float halfUp = Mathf.Abs((turn * Vector3.right).y) * e.x + Mathf.Abs((turn * Vector3.up).y) * e.y + Mathf.Abs((turn * Vector3.forward).y) * e.z;
            var top = m_Rig.Hips.position - body.right * BeltSide - body.up * BeltDrop;
            m_BeltModel.transform.SetPositionAndRotation(top - body.up * halfUp - turn * (b.center * scale), turn);
            m_BeltModel.transform.localScale = Vector3.one * scale / Mathf.Max(1e-4f, transform.lossyScale.x);
        }

        /// <summary>The body is seen here (its owner on the start screen, or anyone else's): the belt's thing is worth showing.</summary>
        bool m_BodyShownOrRemote => !IsOwner || m_BodyShown;

        void ShowHeld(int shape, int color)
        {
            m_HeldShape = shape;
            m_HeldColor = color;
            if (m_HeldModel != null) Destroy(m_HeldModel);
            m_HeldModel = null;
            m_HasScreen = false;
            var renderer = HeldThing.GetComponent<MeshRenderer>();
            var model = Visuals.Models != null && shape < Visuals.Models.Length ? Visuals.Models[shape] : null;
            Bounds b;
            if (model != null)
            {
                m_HeldModel = Instantiate(model, HeldThing.transform);
                m_HeldModel.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                HeldThing.sharedMesh = null;
                if (renderer != null) renderer.enabled = false;
                b = ModelBounds(shape);
                var mode = IsOwner ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var r in m_HeldModel.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
                foreach (var c in m_HeldModel.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                m_HasScreen = ScreenBox(m_HeldModel.transform, out m_ScreenBox);
            }
            else
            {
                var mesh = Visuals.Meshes[Mathf.Clamp(shape, 0, Visuals.Meshes.Length - 1)];
                HeldThing.sharedMesh = mesh;
                if (renderer != null)
                {
                    renderer.enabled = true;
                    renderer.sharedMaterial = Visuals.ColorMaterials[Mathf.Clamp(color, 0, Visuals.ColorMaterials.Length - 1)];
                    renderer.shadowCastingMode = IsOwner ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                }
                b = mesh != null ? mesh.bounds : new Bounds(Vector3.zero, Vector3.one * HeldSize);
            }
            HeldLocal(shape, b, out var position, out var rotation, out float scale);
            // the hand's own grip of it: the thing where a hand at ease has it (the hand is then brought to it: UpdateRig)
            var grip = Grips != null && model != null ? Grips.Of(shape) : null;
            if (grip != null) { position = grip.Thing; rotation = grip.ThingTurn; }
            var t = HeldThing.transform;
            t.localScale = Vector3.one * scale;
            t.SetLocalPositionAndRotation(position, rotation);
            VisualStyles.Dress(HeldThing.gameObject);
        }

        /// <summary>The bounds a held model is fitted by: its catalogue size (a model lies along X, centred, on the floor).</summary>
        public static Bounds ModelBounds(int shape)
        {
            var size = Items.ItemCatalog.ModelSize(shape);
            return new Bounds(new Vector3(0f, size.y / 2f, 0f), size);
        }

        /// <summary>
        /// How a thing of <paramref name="shape"/> (its mesh or model within <paramref name="b"/>) sits in the fist, in the
        /// hand's anchor (+Z ahead, the grip at the origin): a long thing points ahead along +Z with its held end in the fist
        /// (turned about that way), a compact one rests on the closed fingers (<see cref="Items.ItemCatalog.HeldPoseOf"/>).
        /// The first-person hand and another player's rigged hand (HumanRig.PlaceHeld) hold it the same way.
        /// </summary>
        public static void HeldLocal(int shape, Bounds b, out Vector3 position, out Quaternion rotation, out float scale)
        {
            var pose = Items.ItemCatalog.HeldPoseOf(shape);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            scale = longest > 1e-3f ? pose.Length / longest : 1f;
            if (pose.Compact)
            {
                // on the fingers: rolled (stood up), turned, then tilted (−: its far edge up, towards the eyes)
                rotation = Quaternion.Euler(pose.Pitch, 0f, 0f) * Quaternion.Euler(0f, pose.Yaw, 0f) * Quaternion.Euler(0f, 0f, pose.Roll);
                var e = b.extents * scale; // its half height as it now stands, resting on the fist
                float halfUp = Mathf.Abs((rotation * Vector3.right).y) * e.x + Mathf.Abs((rotation * Vector3.up).y) * e.y + Mathf.Abs((rotation * Vector3.forward).y) * e.z;
                position = new Vector3(0f, FistTop + halfUp, 0f) - rotation * (b.center * scale);
            }
            else
            {
                // model X (its length) onto +Z: yaw −90 when +X is ahead, +90 when −X is; rolled about it, tipped up by the pitch
                rotation = Quaternion.Euler(-pose.Pitch, 0f, 0f) * Quaternion.Euler(0f, 0f, pose.Roll)
                           * Quaternion.Euler(0f, pose.Forward > 0f ? -90f : 90f, 0f);
                var grip = new Vector3(b.center.x - pose.Forward * b.size.x * (0.5f - pose.Grip), b.center.y, b.center.z); // model space
                position = -(rotation * (grip * scale));
            }
        }

        /// <summary>The box of a model's screen face (its EyeScreen part, the tablet's) in the model's own space; false without one.</summary>
        static bool ScreenBox(Transform model, out Bounds box)
        {
            box = default;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.gameObject.name.StartsWith("EyeScreen") || f.sharedMesh == null) continue;
                var b = f.sharedMesh.bounds;
                bool first = true;
                for (int i = 0; i < 8; i++)
                {
                    var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = model.InverseTransformPoint(f.transform.TransformPoint(c));
                    if (first) { box = new Bounds(p, Vector3.zero); first = false; }
                    else box.Encapsulate(p);
                }
                return true;
            }
            return false;
        }

        /// <summary>Every peer: the beam where the holder looks.</summary>
        void UpdateFlashlightView()
        {
            UpdateHeldThing();
            if (HeldMap != null)
            {
                var inv = GetComponent<PlayerInventory>();
                int hand = inv != null ? inv.HandIndex() : -1;
                bool show = hand >= 0 && inv.Items[hand].Shape == Items.ItemCatalog.ShelterMap && !Downed && !InHatch && UsingTerminal == null;
                if (HeldMap.activeSelf != show) HeldMap.SetActive(show);
                // a remote player's head does not pitch: the map follows their look up and down
                if (show && !IsOwner) HeldMap.transform.localRotation = (m_HeldMapRot ??= HeldMap.transform.localRotation) * Quaternion.Euler(LookPitch * 0.6f, 0f, 0f);
            }
            if (ViewFlashlight != null)
            {
                var inv = GetComponent<PlayerInventory>();
                int hand = inv != null ? inv.HandIndex() : -1;
                bool show = IsOwner && !TorchByGrip && hand >= 0 && inv.Items[hand].Shape == Items.ItemCatalog.Flashlight && !Downed && !InHatch && UsingTerminal == null
                            && Pose != BodyPose.Ladder && !Netted;
                if (ViewFlashlight.activeSelf != show) ViewFlashlight.SetActive(show);
            }
            if (EyeGlow != null)
            {
                // what is right before the eyes is never pitch black (a drawer's inside, a corner in one's own shadow): the
                // picture's only — robots see by LightSource lights, and no other player draws this one
                var air = VisualStyles.World;
                bool glow = IsOwner && air.EyeGlow > 0f && !Downed && Watching == null;
                if (EyeGlow.enabled != glow) EyeGlow.enabled = glow;
                if (glow) { EyeGlow.intensity = air.EyeGlow; EyeGlow.range = air.EyeGlowRange; }
            }
            if (Flashlight == null) return;
            bool on = (FlashlightOn || (IsOwner && Stealth.Game.DevFlags.ForceFlashlight)) && !Downed && !InHatch;
            if (Flashlight.enabled != on) Flashlight.enabled = on;
            if (on && !IsOwner) Flashlight.transform.localRotation = Quaternion.Euler(LookPitch, ShownLookYaw, 0f); // the head of a remote player does not pitch or turn
            if (!on) return;
            if (IsOwner && !m_FlashSharp)
            {
                // one's own beam: its shadows are right before the eyes (4 mm steps of a 512² map showed on every cabinet)
                m_FlashSharp = true;
                if (Flashlight.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(out var data))
                    data.additionalLightsShadowResolutionTier = UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
            }
            // close to a surface the lamp dims (no white blown-out spot): the nearest thing in front that is not this player
            if (m_FlashBase < 0f)
            {
                // the intensity as built, without the style's visual scale (LightSource writes that over the light)
                var source = Flashlight.GetComponent<LightSource>();
                m_FlashBase = source != null ? source.RawIntensity : Flashlight.intensity;
            }
            var t = Flashlight.transform;
            float d = FlashNear;
            int n = Physics.RaycastNonAlloc(t.position, t.forward, s_FlashHits, FlashNear, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (s_FlashHits[i].distance < d && !s_FlashHits[i].collider.transform.IsChildOf(transform)) d = s_FlashHits[i].distance;
            Flashlight.intensity = m_FlashBase * PlayerRules.FlashlightNear(d, FlashNear);
        }

        Quaternion? m_HeldMapRot;              // the held map's pose as built (a remote holder's pitch is added to it)
        const float FlashNear = 1.6f;          // closer than this the flashlight dims (metres)
        bool m_FlashSharp;
        float m_FlashBase = -1f;               // its intensity as built
        static readonly RaycastHit[] s_FlashHits = new RaycastHit[8];
    }
}
