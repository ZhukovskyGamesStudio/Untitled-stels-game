using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The lid over the shaft in the lobby's floor (prefab Level/ShaftHatch), the way down to the basement the team arrives
    /// in (<see cref="Basement"/>). E opens or closes it for everyone (the server keeps it: <see cref="World"/>, a key in
    /// GameManager.Opened); closed it is floor to walk on, open it swings up on its hinge and the ladder below is free
    /// (<see cref="ShaftLadder"/>).
    /// </summary>
    public class ShaftHatch : Interactable
    {
        [Tooltip("The lid: turns about its local X on the hinge edge (−Z).")]
        [SerializeField] internal Transform Lid;
        [Tooltip("Solid while the lid is (almost) shut.")]
        [SerializeField] internal Collider LidCollider;
        [Tooltip("The exit hatch's lid (its shaft goes down to the passage in the sewer), else the entry's.")]
        [SerializeField] internal bool Exit;
        [Tooltip("Lamps in the frame's corners, lit in the hatch's colour (the map's).")]
        [SerializeField] internal Renderer[] Glow;

        /// <summary>The key it opens by (<see cref="OpenKeys"/>).</summary>
        public int Key => Sealed ? OpenKeys.ConspiracyShaft : Exit ? OpenKeys.ExitShaft : OpenKeys.Shaft;

        [Tooltip("The hatch down into the conspiracy theorist's room: its two code locks (HatchLock) open first.")]
        [SerializeField] internal bool Sealed;

        /// <summary>The navmesh link up the shaft (set by the builder): open only while the lid is.</summary>
        internal Unity.AI.Navigation.NavMeshLink Link
        {
            get => m_Link;
            set { m_Link = value; Follow(); }
        }
        Unity.AI.Navigation.NavMeshLink m_Link;
        public const float OpenAngle = -105f, SwingTime = 0.6f;


        public override UseKind Kind => UseKind.ShaftHatch;
        /// <summary>The lid's middle: looking anywhere at it (from the lobby or from the ladder under it) takes it.</summary>
        public override Vector3 Point => transform.position + Vector3.up * 0.05f;
        public override float AimRadius => Basement.ShaftHalf + 0.25f;

        /// <summary>
        /// Shut: round the lid's middle. Open: along the standing lid, hinge to top edge — the middle point was left at the
        /// floor, and only the lid's bottom took the crosshair (play of P46, 2026-12-05).
        /// </summary>
        protected override (Vector3 from, Vector3 to, float radius) Span
        {
            get
            {
                if (m_Open.Value < 0.5f || LidCollider is not BoxCollider box) return base.Span;
                var t = box.transform;
                var along = t.TransformVector(new Vector3(0f, 0f, box.size.z * 0.5f));
                float half = t.TransformVector(new Vector3(box.size.x * 0.5f, 0f, 0f)).magnitude;
                var middle = t.TransformPoint(box.center);
                return (middle - along, middle + along, half);
            }
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            bool open = World.IsOpened(Key);
            available = !open || !ShaftLadder.Busy(Key); // (not shut on somebody in the shaft)
            if (Sealed && !open && !Items.HatchLock.BothOpen())
            {
                available = false;
                return Loc.T("use.sealed_locked");
            }
            return Loc.T(open ? "use.shaft_close" : "use.shaft_open");
        }

        // the lifting bar on the lid by its free edge and the grab bar under it, across the lid: their middles from its hinge,
        // their half thickness; and the palm on the standing lid, so far under its edge, metres (Tools/Blender/hatches.py)
        const float LidSide = 2f * (Basement.ShaftHalf + 0.03f), LidThick = 0.035f, BarRadius = 0.011f, PalmUnder = 0.2f;
        static readonly Vector3 LiftBar = new(0f, 0.065f, LidSide - 0.1f), GrabBar = new(0f, -0.06f, LidSide - 0.23f), PalmOn = new(0f, LidThick, LidSide - PalmUnder);

        /// <summary>A person whose feet are this far under the floor is on the ladder, metres: both hands are on its rungs.</summary>
        const float OnLadder = 0.3f;

        /// <summary>The way the lid runs from its hinge, shut, over the floor.</summary>
        Vector3 Runs => Lid.parent.TransformDirection(m_LidBase * Vector3.forward);

        /// <summary>
        /// Shut, it is lifted by the bar at its free edge (from past the edge: 0, from the hinge's side: 1). Standing, it is pushed
        /// over from behind (2) or pulled down by the bar under it (3).
        /// </summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = -1;
            if (Lid == null || from.y < transform.position.y - OnLadder) return HandJob.None;
            if (OpenShare <= 0.5f) side = Vector3.Dot(from - Lid.TransformPoint(LiftBar), Runs) >= 0f ? 0 : 1;
            else side = Vector3.Dot(from - Lid.position, Lid.up) > 0f ? 2 : 3;
            return side == 2 ? HandJob.Shove : HandJob.Lever;
        }

        public override HandPlace HandOn(HandJob job, int side)
        {
            if (side < 0 || Lid == null) return default;
            if (job == HandJob.Shove) return new HandPlace { Job = job, Point = Lid.TransformPoint(PalmOn), Normal = Lid.up };
            return new HandPlace
            {
                Job = job, Point = Lid.TransformPoint(side == 3 ? GrabBar : LiftBar), Along = Lid.right, Radius = BarRadius,
                Normal = side == 3 ? -Lid.up : side == 1 ? -Runs : Runs, // (it turns in the fist as the lid goes up)
            };
        }

        public override float OpenShare => m_Open.Smooth;
        internal override int StandsAs => World.IsOpened(Key) ? 1 : 0;
        internal override bool Stoops => true;

        /// <summary>Up to the lid, not onto it, nor into the hole under it.</summary>
        internal override Vector3 StepClear(Vector3 from, Vector3 step)
        {
            const int parts = 8;
            for (int i = parts; i > 0; i--)
            {
                var some = step * (i / (float)parts);
                if (!Over(from + some)) return some;
            }
            return Vector3.zero;
        }

        /// <summary>Whether a body there stands on the lid or over the hole.</summary>
        bool Over(Vector3 at)
        {
            var p = transform.InverseTransformPoint(at);
            const float edge = Basement.ShaftHalf + PlayerController.BodyRadius;
            return Mathf.Abs(p.x) < edge && Mathf.Abs(p.z) < edge && Mathf.Abs(p.y) < 1f;
        }

        OpenTween m_Open;
        static readonly System.Collections.Generic.List<ShaftHatch> s_Standing = new();

        /// <summary>How far the lid with this key stands open now, 0…1 (no such lid: 0).</summary>
        public static float OpenShareOf(int key)
        {
            foreach (var hatch in s_Standing)
                if (hatch.Key == key) return hatch.OpenShare;
            return 0f;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetStanding() => s_Standing.Clear();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");

        Quaternion m_LidBase = Quaternion.identity;
        float m_OpenAngle = OpenAngle;
        bool m_Hinged;

        void Start()
        {
            if (Glow == null) return;
            var block = new MaterialPropertyBlock();
            var c = Sealed ? UI.UiPalette.Danger : Exit ? Hatch.ExitColor : Hatch.EntryColor;
            foreach (var r in Glow)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                block.SetColor(EmissionId, c * 2.4f);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// The exit's lid hinges on the side with the nearest wall (its frame's turn follows the shaft below, not the room):
        /// opened, it stands back against that wall instead of rising like a dark slab in the room before the hole. Not on
        /// the climber's side (+Z, where one steps off the ladder). Close to the wall it opens to just past upright.
        /// </summary>
        void HingeAgainstWall()
        {
            if (Lid == null) return;
            var from = transform.position + Vector3.up * 0.6f;
            float half = Basement.ShaftHalf;
            float best = float.PositiveInfinity, yaw = 0f;
            // the sides a hinge can take (local): −Z as built, −X, +X; the yaw that turns the built hinge (−Z) there
            foreach (var (dir, turn) in new[] { (Vector3.back, 0f), (Vector3.left, 90f), (Vector3.right, -90f) })
            {
                var world = transform.TransformDirection(dir);
                int n = Physics.RaycastNonAlloc(from, world, s_Hits, half + 1.5f, LevelMetrics.SolidAndCeilingMask & ~LevelMetrics.PlayersMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (s_Hits[i].collider.transform.IsChildOf(transform)) continue;
                    if (s_Hits[i].distance < best) { best = s_Hits[i].distance; yaw = turn; }
                }
            }
            if (float.IsInfinity(best)) return; // open floor all round: as built
            m_LidBase = Quaternion.Euler(0f, yaw, 0f);
            var p = Lid.localPosition;
            Lid.localPosition = m_LidBase * p;
            // the lid's top swings past the hinge when opened beyond upright: not into a near wall
            float room = best - half;
            m_OpenAngle = room < 0.5f ? -92f : OpenAngle;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[8];
        static readonly Collider[] s_Overlaps = new Collider[16];

        /// <summary>The lid stops this far short of a wall it would swing into, degrees (it rests against it, not in it).</summary>
        const float WallGap = 2f;

        /// <summary>
        /// The lid swings only as far as it is free: it is tried open step by step (its collider's box, a centimetre thinner),
        /// and stops at the last angle where it touches nothing of the house — a wall beside the shaft or over it stops it,
        /// as a real lid stops against a wall instead of going into it.
        /// </summary>
        void StopAtWalls()
        {
            if (Lid == null || LidCollider is not BoxCollider box) return;
            var keep = Lid.localRotation;
            const float step = 3f;
            float free = 0f, sign = Mathf.Sign(m_OpenAngle);
            // what the shut lid already touches (the floor's edge round the hole, the frame) does not stop it
            var touched = new System.Collections.Generic.HashSet<Collider>();
            int Overlap(float angle)
            {
                Lid.localRotation = m_LidBase * Quaternion.Euler(sign * angle, 0f, 0f);
                var t = box.transform;
                var half = Vector3.Max(Vector3.Scale(box.size * 0.5f, t.lossyScale) - Vector3.one * 0.015f, Vector3.one * 0.005f);
                return Physics.OverlapBoxNonAlloc(t.TransformPoint(box.center), half, s_Overlaps, t.rotation, LevelMetrics.SolidAndCeilingMask & ~(LevelMetrics.PlayersMask | LevelMetrics.LooseMask), QueryTriggerInteraction.Ignore);
            }
            for (int i = 0, n = Overlap(0f); i < n; i++) touched.Add(s_Overlaps[i]);
            for (float a = step; a <= Mathf.Abs(m_OpenAngle) + 0.01f; a += step)
            {
                float angle = Mathf.Min(a, Mathf.Abs(m_OpenAngle));
                int n = Overlap(angle);
                bool hit = false;
                for (int i = 0; i < n && !hit; i++)
                {
                    var c = s_Overlaps[i];
                    if (touched.Contains(c) || c.transform.IsChildOf(transform)) continue;
                    hit = true;
                }
                if (hit) break;
                free = angle;
            }
            Lid.localRotation = keep;
            if (free < Mathf.Abs(m_OpenAngle)) m_OpenAngle = sign * Mathf.Max(0f, free - WallGap);
        }

        KeyWatch m_Watch;
        WhileMoving m_Swing;

        protected override void OnEnable()
        {
            base.OnEnable();
            s_Standing.Add(this);
            (m_Watch ??= new KeyWatch(this, Follow)).Set(Key);
            Follow();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            s_Standing.Remove(this);
            m_Watch?.Stop();
            m_Swing?.Stop();
        }

        /// <summary>Its key changed (or its link came): the lid follows it until it stands.</summary>
        void Follow() => (m_Swing ??= new WhileMoving(this, Step)).Wake();

        /// <summary>One frame of the swing; false once the lid stands where its key wants it and its hinge is picked.</summary>
        bool Step()
        {
            if (Lid == null) return false;
            bool open = World.IsOpened(Key);
            // (decided once the house round it is built, while it is still shut: decided as it opened, the shut lid first turned
            // a quarter round on the floor to its hinge's side, then swung — 2026-12-21 play)
            if (!m_Hinged && ActiveLevel.Ready && m_Open.Value <= 0f)
            {
                m_Hinged = true;
                if (Exit) HingeAgainstWall();
                StopAtWalls();
            }
            float was = m_Open.Value;
            var move = m_Open.Step(open, Time.deltaTime, SwingTime);
            if (move == OpenMove.StartedOpening) Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.HatchOpen : null, transform.position, 0.8f, Audio.Sfx.Group.Items);
            else if (move == OpenMove.StartedShutting) DoorSounds.Play(DoorSound.Heavy, transform.position, false);
            Lid.localRotation = m_LidBase * Quaternion.Euler(m_Open.Smooth * m_OpenAngle, 0f, 0f);
            if (LidCollider != null) LidCollider.enabled = m_Open.Value < 0.1f;
            if (m_Open.Value != was) FitAim();
            if (Link != null && Link.activated != open) Link.activated = open;
            // shut and the hinge not picked yet: every frame until the house is built (ActiveLevel.Ready tells nobody)
            if (!m_Hinged && m_Open.Value <= 0f) return true;
            return open ? m_Open.Value < 1f : m_Open.Value > 0f; // (a paused frame moves nothing: still on its way)
        }
    }
}
