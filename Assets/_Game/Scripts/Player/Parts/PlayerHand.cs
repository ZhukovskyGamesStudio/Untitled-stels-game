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
    /// The player: the hand: the flashlight and the held map (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerHand
    {
        readonly PlayerController m_Player;

        internal PlayerHand(PlayerController owner)
        {
            m_Player = owner;
        }

        float m_Drain;

        /// <summary>Owner: the hand key (R) — use what the hand holds, whatever it is (no other key uses a held thing).</summary>
        internal void UpdateHand()
        {
            if (!Controls.Pressed(GameAction.UseHand) || m_Player.CursorMode || m_Player.Downed || m_Player.Driving) return; // (the driver's hands are on the wheel)
            // the tablet opens and closes its map on this peer only
            var inv = m_Player.Inventory;
            // the shelter map: brought up to the face to read it, and lowered again (this peer only)
            if (inv != null && inv.Backpack.Holds(Items.ItemCatalog.ShelterMap)) { m_MapUp = !m_MapUp; return; }
            if (inv != null && inv.Backpack.Holds(Items.ItemCatalog.Tablet)) { m_Player.TabletOpen = !m_Player.TabletOpen; return; }
            // the stunner: every robot and camera of the house freezes (the server takes it out of the hand)
            if (inv != null && inv.Backpack.Holds(Items.ItemCatalog.Stun)) { m_Player.Link.SendGadget(); return; }
            if (m_Player.CraftedGear.UseCraftedInHand(inv)) return;
            m_Player.Link.SendUseHand();
        }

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
            parent = m_Player.HeldThing != null ? m_Player.HeldThing.transform : null;
            box = m_ScreenBox;
            return m_Player.IsOwner && m_HasScreen && parent != null && parent.gameObject.activeInHierarchy;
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
            if (!m_HasScreen) m_Player.TabletOpen = false;
            m_Raise = Mathf.MoveTowards(m_Raise, m_Player.TabletOpen && m_HasScreen ? 1f : 0f, Time.deltaTime * 4f);
            float k = HandMotion.MinJerk(m_Raise);
            var t = anchor.transform;
            Vector3 at = m_HolderPos;
            Quaternion turn = m_HolderRot;
            if (k > 0f)
            {
                // the screen's centre in the anchor's own space; raised, it sits RaisedAt before the eyes, facing them
                var centre = new Vector3(m_ScreenBox.center.x, m_ScreenBox.max.y, m_ScreenBox.center.z);
                var inAnchor = t.InverseTransformPoint(m_Player.HeldThing.transform.TransformPoint(centre));
                // (however the hand holds it low: raised, its screen — the model's +Y — faces the eyes, its length level)
                var up = Quaternion.LookRotation(Vector3.up, Vector3.back) * Quaternion.Inverse(m_Player.HeldThing.transform.localRotation);
                at = Vector3.Lerp(m_HolderPos, RaisedAt - up * inAnchor, k);
                turn = Quaternion.Slerp(m_HolderRot, up, k);
            }
            // a hand is not glued to the eyes: it trails a turning head and rises and falls with the breath
            var view = t.parent != null ? t.parent.rotation : Quaternion.identity;
            m_Trail = HandMotion.Trail(m_TrailSet ? m_Trail : view, view, Time.deltaTime);
            m_TrailSet = true;
            var behind = Quaternion.Inverse(view) * m_Trail;
            HandMotion.Breath(Time.time, out float rise, out float tip);
            var lift = Quaternion.Inverse(view) * Vector3.up * rise;
            t.SetLocalPositionAndRotation(behind * at + lift, behind * Quaternion.AngleAxis(-tip, Vector3.right) * turn);
        }

        Quaternion m_Trail;
        bool m_TrailSet;

        /// <summary>Where the raised tablet's screen is, in the head's space (metres before the eyes, a touch low).</summary>
        static readonly Vector3 RaisedAt = new(0f, -0.012f, 0.17f);

        /// <summary>
        /// Server: the hand key. A flashlight switches on (if it has charge) or off; a battery goes into the first flashlight
        /// in the backpack that is not full.
        /// </summary>
        public void UseHandServer()
        {
            var inv = m_Player.Inventory;
            int hand = inv.Backpack.HandIndex();
            if (m_Player.Downed || hand < 0 || m_Player.Driving) return;
            var e = inv.Items[hand];
            if (m_Player.Loadout.UseConsumableServer(inv, e)) return;
            if (e.Shape == Items.ItemCatalog.Flashlight)
            {
                m_Player.FlashlightOn = !m_Player.FlashlightOn && e.Color > 0;
                return;
            }
            if (e.Shape == Items.ItemCatalog.Battery)
                for (int i = 0; i < inv.Items.Count; i++)
                    if (inv.Backpack.CanRecharge(i)) { inv.RechargeServer(hand, i); return; }
        }

        /// <summary>Server: the flashlight drains while it shines; it goes out when empty, put away or when its holder falls.</summary>
        internal void UpdateFlashlightServer(float dt)
        {
            if (!m_Player.FlashlightOn) { m_Drain = 0f; return; }
            var inv = m_Player.Inventory;
            int hand = inv.Backpack.HandIndex();
            if (m_Player.Downed || m_Player.InHatch || hand < 0 || inv.Items[hand].Shape != Items.ItemCatalog.Flashlight || inv.Items[hand].Color == 0)
            {
                m_Player.FlashlightOn = false;
                return;
            }
            float seconds = Mathf.Max(1f, Configs.Tuning.Items.Gadgets.FlashlightSeconds);
            m_Drain += dt * Items.ItemCatalog.FullCharge / seconds;
            if (m_Drain < 1f) return;
            int used = Mathf.FloorToInt(m_Drain);
            m_Drain -= used;
            int charge = Mathf.Max(0, inv.Items[hand].Color - used);
            inv.SetChargeServer(hand, (byte)charge);
            if (charge == 0) m_Player.FlashlightOn = false;
        }

        /// <summary>The flashlight is held by its baked grip, as every thing is (else: the old view model with a hand of its own).</summary>
        bool TorchByGrip => m_Player.Grips != null && m_Player.Grips.Of(Items.ItemCatalog.Flashlight) != null;

        /// <summary>
        /// The held thing's anchor from the eyes now, for every peer: on its way out of the pocket or back
        /// (<see cref="HeldGripRules.Anchor"/>), and — the hands at work with a screwdriver in them — brought to the work
        /// and turned (<see cref="HeldGripRules.Unscrew"/>).
        /// </summary>
        internal void AnchorNow(out Vector3 at, out Quaternion turn)
        {
            HeldGripRules.Anchor(m_Lowered, out at, out turn);
            bool screws = m_Player.Pose == BodyPose.Work && m_Lowered <= 0f && HeldShape is Items.ItemCatalog.Screwdriver or Items.ItemCatalog.ProScrewdriver && WorksAScrew();
            if (Time.frameCount != m_UnscrewFrame)
            {
                m_UnscrewFrame = Time.frameCount;
                m_Unscrew = Mathf.MoveTowards(m_Unscrew, screws ? 1f : 0f, Time.deltaTime * 5f);
            }
            var grip = m_Unscrew > 0f && m_Player.Grips != null && HeldShape >= 0 ? m_Player.Grips.Of(HeldShape) : null;
            if (grip == null || m_Player.HeldThing == null) return;
            // the tool's own axis in the anchor: a model lies along X, its middle half its height up; the working end by its held pose
            var size = Items.ItemCatalog.ModelSize(HeldShape);
            float end = Items.ItemCatalog.HeldPoseOf(HeldShape).Forward < 0f ? -1f : 1f;
            var pivot = grip.Thing + grip.ThingTurn * (new Vector3(0f, size.y * 0.5f, 0f) * m_Player.HeldThing.transform.localScale.x);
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
            if (m_Player.IsOwner)
                return (m_Player.UseTarget != null && m_Player.UseTarget.Kind is Level.UseKind.VentGrille or Level.UseKind.VentGrate && m_Player.UseProgress > 0f)
                       || (m_Player.Unscrewing && m_Player.HackTarget != null);
            foreach (var i in Level.Interactable.All)
            {
                if (i == null || i.Kind is not (Level.UseKind.VentGrille or Level.UseKind.VentGrate)) continue;
                var to = i.Point - m_Player.transform.position;
                if (to.magnitude <= i.Reach + 1f && (new Vector2(to.x, to.z).sqrMagnitude < 0.25f || Vector3.Dot(new Vector3(to.x, 0f, to.z).normalized, m_Player.transform.forward) > 0.2f)) return true;
            }
            return m_Player.Unscrewing || m_Player.BodyView.WorksOnDevice();
        }

        internal int HeldShape = -1, m_HeldColor = -1;

        float m_Lowered = 1f;          // 0 the thing held up .. 1 in the pocket (HeldGripRules.Anchor)

        internal GameObject HeldModel;

        Quaternion? m_HeldRot;

        Vector3? m_HeldPos;

        /// <summary>A mesh with no bounds is taken as this big, metres.</summary>
        const float HeldSize = 0.12f;

        /// <summary>The top of the closed fist over the anchor (the grip's axis), metres: a compact thing rests there.</summary>
        internal const float FistTop = 0.035f;

        /// <summary>The hands hold the hand slot's thing now (<see cref="PlayerRules.HandsHold"/>): the map and any thing alike.</summary>
        bool HandsHold => PlayerRules.HandsHold(m_Player.Downed, m_Player.InHatch, m_Player.UsingTerminal != null, m_Player.Driving, m_Player.Pose, m_Player.Netted);

        /// <summary>
        /// Every peer: what the hand slot holds is in the hand — its own model if it has one (a key, the speaker, the
        /// screwdriver…), else its piece in its colour, sized to the hand. The flashlight and the map have their own.
        /// </summary>
        void UpdateHeldThing()
        {
            if (m_Player.HeldThing == null || m_Player.Visuals == null) return;
            var anchor = m_Player.HeldThing.transform.parent != null ? m_Player.HeldThing.transform.parent.gameObject : m_Player.HeldThing.gameObject;
            var inv = m_Player.Inventory;
            int hand = inv != null ? inv.Backpack.HandIndex() : -1;
            int shape = -1, color = 0;
            if (hand >= 0 && HandsHold)
            {
                // (a passenger holds their thing: only the driver's hands are on the wheel)
                var e = inv.Items[hand];
                // (the flashlight too, by its grip like any thing; without a grip of it: its own view model, below)
                bool ownWay = e.Shape == Items.ItemCatalog.ShelterMap || (e.Shape == Items.ItemCatalog.Flashlight && !TorchByGrip);
                if (!ownWay) { shape = e.Shape; color = e.Color; }
            }
            // Out of the pocket and back: the hand goes down with what it holds, the thing changes there, and it comes up
            // with the new one (or empty). A hand that is taken off at once — its owner falls, takes a ladder, a seat, a
            // terminal — just lets go.
            bool up = shape >= 0 && shape == HeldShape;
            if (up && color != m_HeldColor) ShowHeld(shape, color);
            if (shape < 0 && hand >= 0) m_Lowered = 1f;
            m_Lowered = Mathf.MoveTowards(m_Lowered, up ? 0f : 1f, Time.deltaTime / (up ? HeldGripRules.DrawTime : HeldGripRules.StowTime));
            if (!up && m_Lowered >= 1f)
            {
                if (shape >= 0) ShowHeld(shape, color);
                else HeldShape = -1;
            }
            bool show = HeldShape >= 0;
            if (anchor.activeSelf != show) anchor.SetActive(show);
            if (!show && m_Player.IsOwner && m_HolderKnown && (m_Raise > 0f || m_Player.TabletOpen))
            {
                m_Raise = 0f;
                m_Player.TabletOpen = false;
                anchor.transform.SetLocalPositionAndRotation(m_HolderPos, m_HolderRot);
            }
            // the view's own hand only while looking out of the body (on the start screen the body holds it: UpdateRig)
            bool viewHand = show && m_Player.IsOwner && !m_Player.BodyView.BodyShown;
            if (m_Player.HeldHand != null && m_Player.HeldHand.activeSelf != viewHand) m_Player.HeldHand.SetActive(viewHand);
            if (!show) return;
            if (m_Player.IsOwner) UpdateRaise(anchor);
            // a remote player's head does not pitch: the thing follows their look up and down
            // (with a rigged human the rig then carries it in its right palm, after the animation: HumanRig.PlaceHeld)
            if (!m_Player.IsOwner)
                anchor.transform.SetLocalPositionAndRotation(m_HeldPos ??= anchor.transform.localPosition,
                    (m_HeldRot ??= anchor.transform.localRotation) * Quaternion.Euler(m_Player.LookPitch * 0.6f, 0f, 0f));
        }

        internal void ShowHeld(int shape, int color)
        {
            HeldShape = shape;
            m_HeldColor = color;
            if (HeldModel != null) Object.Destroy(HeldModel);
            HeldModel = null;
            m_HasScreen = false;
            var renderer = m_Player.HeldThing.GetComponent<MeshRenderer>();
            var model = m_Player.Visuals.Models != null && shape < m_Player.Visuals.Models.Length ? m_Player.Visuals.Models[shape] : null;
            Bounds b;
            if (model != null)
            {
                HeldModel = Object.Instantiate(model, m_Player.HeldThing.transform);
                HeldModel.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                m_Player.HeldThing.sharedMesh = null;
                if (renderer != null) renderer.enabled = false;
                b = PlayerHand.ModelBounds(shape);
                var mode = m_Player.IsOwner ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                foreach (var r in HeldModel.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
                foreach (var c in HeldModel.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                m_HasScreen = ScreenBox(HeldModel.transform, out m_ScreenBox);
            }
            else
            {
                var mesh = m_Player.Visuals.Meshes[Mathf.Clamp(shape, 0, m_Player.Visuals.Meshes.Length - 1)];
                m_Player.HeldThing.sharedMesh = mesh;
                if (renderer != null)
                {
                    renderer.enabled = true;
                    renderer.sharedMaterial = m_Player.Visuals.ColorMaterials[Mathf.Clamp(color, 0, m_Player.Visuals.ColorMaterials.Length - 1)];
                    renderer.shadowCastingMode = m_Player.IsOwner ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                }
                b = mesh != null ? mesh.bounds : new Bounds(Vector3.zero, Vector3.one * HeldSize);
            }
            PlayerHand.HeldLocal(shape, b, out var position, out var rotation, out float scale);
            // the hand's own grip of it: the thing where a hand at ease has it (the hand is then brought to it: UpdateRig)
            var grip = m_Player.Grips != null && model != null ? m_Player.Grips.Of(shape) : null;
            if (grip != null) { position = grip.Thing; rotation = grip.ThingTurn; }
            var t = m_Player.HeldThing.transform;
            t.localScale = Vector3.one * scale;
            t.SetLocalPositionAndRotation(position, rotation);
            VisualStyles.Dress(m_Player.HeldThing.gameObject);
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
        internal void UpdateFlashlightView()
        {
            UpdateHeldThing();
            if (m_Player.HeldMap != null)
            {
                var inv = m_Player.Inventory;
                int hand = inv != null ? inv.Backpack.HandIndex() : -1;
                bool show = hand >= 0 && inv.Items[hand].Shape == Items.ItemCatalog.ShelterMap && HandsHold;
                if (m_Player.HeldMap.activeSelf != show) m_Player.HeldMap.SetActive(show);
                if (!show) m_MapUp = false;
                if (m_Player.IsOwner) RaiseMap(show);
                // a remote player's head does not pitch: the map follows their look up and down
                if (show && !m_Player.IsOwner) m_Player.HeldMap.transform.localRotation = (m_HeldMapRot ??= m_Player.HeldMap.transform.localRotation) * Quaternion.Euler(m_Player.LookPitch * 0.6f, 0f, 0f);
            }
            if (m_Player.ViewFlashlight != null)
            {
                var inv = m_Player.Inventory;
                int hand = inv != null ? inv.Backpack.HandIndex() : -1;
                bool show = m_Player.IsOwner && !TorchByGrip && hand >= 0 && inv.Items[hand].Shape == Items.ItemCatalog.Flashlight && HandsHold;
                if (m_Player.ViewFlashlight.activeSelf != show) m_Player.ViewFlashlight.SetActive(show);
            }
            if (m_Player.EyeGlow != null)
            {
                // what is right before the eyes is never pitch black (a drawer's inside, a corner in one's own shadow): the
                // picture's only — robots see by LightSource lights, and no other player draws this one
                var air = VisualStyles.World;
                // watching a teammate while knocked out it goes with the camera to their eyes (2026-12-18: a black view up close)
                bool watching = m_Player.Watching != null;
                bool glow = m_Player.IsOwner && air.EyeGlow > 0f && (!m_Player.Downed || watching);
                if (m_Player.EyeGlow.enabled != glow) m_Player.EyeGlow.enabled = glow;
                if (glow) { m_Player.EyeGlow.intensity = air.EyeGlow; m_Player.EyeGlow.range = air.EyeGlowRange; }
                // (it hangs on the head that carries the camera: it goes along to the teammate's eyes by itself)
            }
            if (m_Player.Flashlight == null) return;
            bool on = (m_Player.FlashlightOn || (m_Player.IsOwner && Stealth.Game.DevFlags.ForceFlashlight)) && !m_Player.Downed && !m_Player.InHatch && !m_Player.Driving;
            if (m_Player.Flashlight.enabled != on) m_Player.Flashlight.enabled = on;
            if (on && !m_Player.IsOwner) m_Player.Flashlight.transform.localRotation = Quaternion.Euler(m_Player.LookPitch, m_Player.ShownLookYaw, 0f); // the head of a remote player does not pitch or turn
            if (!on) return;
            if (m_Player.IsOwner && !m_FlashSharp)
            {
                // one's own beam: its shadows are right before the eyes (4 mm steps of a 512² map showed on every cabinet)
                m_FlashSharp = true;
                if (m_Player.Flashlight.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(out var data))
                    data.additionalLightsShadowResolutionTier = UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
            }
            // close to a surface the lamp dims (no white blown-out spot): the nearest thing in front that is not this player
            if (m_FlashBase < 0f)
            {
                // the intensity as built, without the style's visual scale (LightSource writes that over the light)
                var source = m_Player.Flashlight.GetComponent<LightSource>();
                m_FlashBase = source != null ? source.RawIntensity : m_Player.Flashlight.intensity;
            }
            var t = m_Player.Flashlight.transform;
            float d = FlashNear;
            int n = Physics.RaycastNonAlloc(t.position, t.forward, s_FlashHits, FlashNear, LevelMetrics.LightMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (s_FlashHits[i].distance < d && !s_FlashHits[i].collider.transform.IsChildOf(m_Player.transform)) d = s_FlashHits[i].distance;
            m_Player.Flashlight.intensity = m_FlashBase * PlayerRules.FlashlightNear(d, FlashNear);
        }

        Quaternion? m_HeldMapRot;              // the held map's pose as built (a remote holder's pitch is added to it)

        bool m_MapUp;                          // owner: the map is brought up to the face (R)

        float m_MapRaise;                      // 0 held low in both hands .. 1 right before the eyes

        /// <summary>Where the raised map sits before the eyes (head space, metres) and how much more it is turned to face them.</summary>
        static readonly Vector3 MapRaisedAt = new(0f, -0.04f, 0.3f);

        const float MapRaisedTilt = -22f;

        /// <summary>Owner: the held map between its place low in the hands and up before the face.</summary>
        void RaiseMap(bool shown)
        {
            var t = m_Player.HeldMap.transform;
            m_HeldMapRot ??= t.localRotation;
            m_MapRaise = shown ? Mathf.MoveTowards(m_MapRaise, m_MapUp ? 1f : 0f, Time.deltaTime * 4f) : 0f;
            float k = m_MapRaise * m_MapRaise * (3f - 2f * m_MapRaise);
            t.SetLocalPositionAndRotation(Vector3.Lerp(HeldGripRules.MapFromEyes, MapRaisedAt, k), m_HeldMapRot.Value * Quaternion.Euler(MapRaisedTilt * k, 0f, 0f));
        }

        const float FlashNear = 1.6f;          // closer than this the flashlight dims (metres)

        bool m_FlashSharp;


        float m_FlashBase = -1f;               // its intensity as built

        static readonly RaycastHit[] s_FlashHits = new RaycastHit[8];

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
                position = new Vector3(0f, PlayerHand.FistTop + halfUp, 0f) - rotation * (b.center * scale);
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
    }
}
