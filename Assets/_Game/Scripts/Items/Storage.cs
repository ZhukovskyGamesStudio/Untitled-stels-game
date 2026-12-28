using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// Furniture that opens for real (cupboards, desks, appliances…): every moving part on its own (look at it, press E).
    /// The parts are the model's children, named by how they move (<see cref="PartMotion"/>, the number n unique in the model):
    /// <c>BodyDrawer{n}</c> slides out; <c>BodyDoor{n}</c> swings on a side hinge — <c>BodyDoorL{n}</c> / <c>BodyDoorR{n}</c>
    /// hinged on the piece's own left / right (as it faces you: L is on your right — the model's −X in Unity, Blender's +X),
    /// a plain one by the rule of pairs (<see cref="StorageMath.RightHinged"/>);
    /// <c>BodyFlap{n}</c> drops down on a hinge along its bottom (an oven's door); <c>BodySash{n}</c> slides up (a fume
    /// hood's window). A part of another material that rides on one is <c>&lt;Role&gt;Door{n}</c> (or Drawer, Flap, Sash:
    /// the number says whose — the glass of a door, its handle). Where they move is worked out from their meshes, so every
    /// model family works. The server keeps which parts are open (<see cref="World"/>, replicated with the house's
    /// opened set) and what loot is hidden behind them; every peer only animates. Knocked with one blow (<see cref="HitRules"/>)
    /// all of them fly open together. Moving parts stay out of the merged
    /// furniture (<see cref="MeshBatcher.KeepApart"/>).
    /// </summary>
    public class Storage : MonoBehaviour
    {
        static readonly List<Storage> s_All = new();
        public static readonly Registry<Storage> All = new(s_All);

        /// <summary>The storage furniture with this index in the house, or null (none, or a negative index).</summary>
        public static Storage ByIndex(int index) => s_ByIndex.Of(index);

        static readonly Numbered<Storage> s_ByIndex = new();

        [Tooltip("Every door is a compartment of its own (staff lockers): all hinged on the right, handle on the left, no pairs opening from the middle — but a bank of just two opens from the middle like a cupboard (each door stands at its own outer side, neither before the other's compartment)")]
        [SerializeField] internal bool Individual;

        [Tooltip("The parts open at the back of the piece (the model's −Z): the reception desk's drawers face the receptionist, not the visitor")]
        [SerializeField] internal bool OpensBack;

        [Tooltip("No loot is hidden behind its parts by the house (a toilet cubicle's door, a safe's door: the safe fills itself when cracked)")]
        [SerializeField] internal bool NoLoot;

        /// <summary>Where the parts open to (world, flat): the piece's front, or its back (<see cref="OpensBack"/>).</summary>
        public Vector3 Front => OpensBack ? -transform.forward : transform.forward;
        /// <summary>The right of a viewer facing the parts (world).</summary>
        Vector3 Side => OpensBack ? -transform.right : transform.right;

        SafeBox m_Safe;
        bool m_SafeLooked;

        /// <summary>The door of a safe not cracked yet: it does not open (the dial first, <see cref="SafeBox"/>).</summary>
        public bool Locked
        {
            get
            {
                if (!m_SafeLooked) { m_Safe = GetComponent<SafeBox>(); m_SafeLooked = true; }
                return m_Safe != null && !m_Safe.Opened;
            }
        }


        /// <summary>Index in <see cref="LevelLayout.Props"/>: the same on every peer, names the furniture in requests.</summary>
        public int Index { get; private set; } = -1;

        public int PartCount => m_Parts.Count;

        /// <summary>The vertical axis a door swings about (world; a drawer: unused).</summary>
        public Vector3 HingeOf(int part) => m_Parts[Mathf.Clamp(part, 0, m_Parts.Count - 1)].Hinge;

        /// <summary>Every part is a drawer (they slide; none swings).</summary>
        public bool Drawers => m_Parts.Count > 0 && m_Parts.TrueForAll(p => p.Motion == PartMotion.Drawer);

        /// <summary>This part is a drawer (it slides out, its loot rides on it).</summary>
        public bool IsDrawer(int part) => part >= 0 && part < m_Parts.Count && m_Parts[part].Motion == PartMotion.Drawer;

        /// <summary>How this part moves.</summary>
        public PartMotion MotionOf(int part) => m_Parts[Mathf.Clamp(part, 0, m_Parts.Count - 1)].Motion;
        readonly List<Part> m_Parts = new();
        float m_Depth = 0.46f;  // inside, front to back (from the whole piece's bounds)
        float m_Top;            // of the whole piece, world

        sealed class Part
        {
            public Transform T { get; init; }
            internal Vector3 ClosedPos;
            internal Quaternion ClosedRot;
            public PartMotion Motion { get; init; }
            public int Side { get; init; } = -1; // doors: the hinge named in the model (0 left, 1 right seen from the front), -1: by the rule of pairs
            internal Vector3 Hinge;       // doors: the vertical axis at the front edge; flaps: a point of the bottom front edge (world)
            internal bool RightHinge;     // doors: the right leaf of a pair, hinged on its right edge, swings the other way
            internal OpenTween Tween;     // 0 closed .. 1 open (shown)
            public OpenTween Ajar;      // drawers: 0 shut .. 1 left ajar (searched, empty: OpenKeys.Ajar)
            internal bool Flung;          // knocked open: it flies open and springs back off its stop
            internal float Share = 1f;    // drawers: how much of its travel it comes out (StorageMath.Stair)
            internal List<int> Column;    // drawers: the others of its column
            internal bool Posed;          // shown at least once (the first step snaps)

            /// <summary>How far open it is shown (0 shut … 1).</summary>
            internal float Shown => Flung ? StorageMath.Flung(Tween.Value) : Tween.Smooth;
            public Bounds Closed;       // world bounds when closed
            internal StoragePart Hand;    // as something a hand takes, once one does
            internal (Pose at, HandPlace place) Take, Push; // where: on the part (from its own origin and turn), once asked for
            internal bool Placed;
            public Collider[] Colliders { get; init; }
        }

        void OnEnable()
        {
            s_All.Add(this);
            s_ByIndex.Put(Index, this);
            Look();
        }

        void OnDisable()
        {
            s_All.Remove(this);
            s_ByIndex.Drop(Index, this);
            m_Watch?.Stop();
            m_Moving?.Stop();
        }

        void Awake() => BindParts();

        void BindParts()
        {
            if (m_Parts.Count > 0) return;
            var found = new SortedDictionary<int, (Transform t, PartMotion motion, int side)>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (StorageMath.ParsePart(t.name, out var motion, out int k, out int side) && !found.ContainsKey(k)) found[k] = (t, motion, side);
            // a part of another material that belongs to a moving one (TrimDoor2: the mirror on the bathroom cabinet's door,
            // AccentGlassDoor1: a glass door's pane) rides on it: under it in the hierarchy, so it moves with it
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!StorageMath.RiderOf(t.name, out int k) || !found.TryGetValue(k, out var part) || t == part.t || t.IsChildOf(part.t)) continue;
                t.SetParent(part.t, true);
            }
            foreach (var (t, motion, side) in found.Values)
                m_Parts.Add(new Part { T = t, Motion = motion, Side = side, Colliders = t.GetComponentsInChildren<Collider>(true) });
        }

        /// <summary>Placed in a house: remembers where its parts sit closed (furniture never moves afterwards).</summary>
        public void Configure(int index)
        {
            s_ByIndex.Drop(Index, this);
            Index = index;
            if (isActiveAndEnabled) s_ByIndex.Put(Index, this);
            BindParts();
            var body = WorldBounds(transform);
            m_Top = body.max.y;
            var fwd = transform.forward;
            m_Depth = Mathf.Max(0.1f, Mathf.Abs(body.size.x * fwd.x) + Mathf.Abs(body.size.z * fwd.z) - 0.06f);
            var closed = new List<Bounds>();
            foreach (var p in m_Parts) closed.Add(WorldBounds(p.T, panelOnly: p.Motion != PartMotion.Drawer)); // (a drawer's box may ride on its front: all of it)
            // the rule of pairs among the side-hinged doors whose hinge the model leaves to it
            var auto = new List<int>();
            for (int i = 0; i < m_Parts.Count; i++) if (m_Parts[i].Motion == PartMotion.Door && m_Parts[i].Side < 0) auto.Add(i);
            var paired = StorageMath.RightHinged(auto.ConvertAll(i => closed[i]), Side);
            var rightHinged = new bool[m_Parts.Count];
            for (int j = 0; j < auto.Count; j++) rightHinged[auto[j]] = paired[j];
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var p = m_Parts[i];
                p.ClosedPos = p.T.position;
                p.ClosedRot = p.T.rotation;
                p.Closed = closed[i];
                p.RightHinge = p.Motion == PartMotion.Door && (p.Side >= 0 ? p.Side == 1 : (Individual && m_Parts.Count != 2) || rightHinged[i]);
                p.Hinge = p.Motion == PartMotion.Flap ? StorageMath.FlapHinge(p.Closed, Front) : StorageMath.Hinge(p.Closed, Side, Front, p.RightHinge);
                p.Placed = false;
                p.Tween = default;
                p.Ajar = default;
                p.Posed = p.Flung = false;
                p.Share = 1f;
                p.Column = null;
                // (it moves: never merged into the room's furniture — and no property block, which would take it out of the SRP Batcher)
                foreach (var r in p.T.GetComponentsInChildren<Renderer>(true)) MeshBatcher.KeepApart(r);
            }
            Look(); // (posed as the state has it on the next frame)
        }

        WhileMoving m_Moving;

        void Wake() => (m_Moving ??= new WhileMoving(this, Step)).Wake();

        Level.KeyWatch m_Watch;

        /// <summary>It follows its own drawers and doors in the house's state, and shows them as they are now.</summary>
        void Look()
        {
            if (Index < 0) return;
            var keys = new List<int>();
            for (int i = 0; i < m_Parts.Count; i++)
            {
                keys.Add(OpenKeys.Storage(Index, i));
                if (m_Parts[i].Motion == PartMotion.Drawer) keys.Add(OpenKeys.Ajar(Index, i));
            }
            (m_Watch ??= new Level.KeyWatch(this, Wake)).Set(keys.ToArray());
            Wake();
        }

        /// <summary>What the house's state says of a part: open, a drawer left ajar.</summary>
        (bool open, bool ajar) Word(int part) =>
            (World.IsOpened(OpenKeys.Storage(Index, part)), m_Parts[part].Motion == PartMotion.Drawer && World.IsOpened(OpenKeys.Ajar(Index, part)));

        static bool Arrived(Part p, bool open, bool ajar, float share) =>
            p.Posed && p.Tween.Value == (open ? 1f : 0f) && (p.Motion != PartMotion.Drawer || (p.Ajar.Value == (ajar ? 1f : 0f) && (!open || p.Share == share)));

        /// <summary>How much of its travel a drawer comes out by the house's state: less over others of its column that are out too (<see cref="StorageMath.Stair"/>).</summary>
        float ShareOf(int part)
        {
            var p = m_Parts[part];
            if (p.Motion != PartMotion.Drawer) return 1f;
            int under = 0, open = 1;
            foreach (int other in p.Column ??= Stacked(part))
                if (World.IsOpened(OpenKeys.Storage(Index, other)))
                {
                    open++;
                    if (m_Parts[other].Closed.center.y < p.Closed.center.y) under++;
                }
            return StorageMath.Stair(under, open);
        }

        /// <summary>One frame of its parts on their way to where the state has them; false once all are there.</summary>
        bool Step()
        {
            bool moving = false;
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var p = m_Parts[i];
                float was = p.Tween.Value, wasAjar = p.Ajar.Value, wasShare = p.Share, share = ShareOf(i);
                var (open, ajar) = Word(i);
                var move = p.Tween.Step(open, Time.deltaTime, p.Flung ? Tuning.Player.FurnitureHit.OpenTime / StorageMath.FlungBy : StorageMath.OpenSeconds);
                if (move != OpenMove.None)
                {
                    p.Flung = move == OpenMove.StartedOpening && Time.time < m_StruckUntil;
                    if (!p.Flung) Sound(p, move == OpenMove.StartedOpening);
                    else if (!m_Clatters) { Sound(p, true); m_Clatters = true; } // (one of them: ten at once are a crash of noise)
                }
                if (p.Motion == PartMotion.Drawer) p.Ajar.Step(ajar, Time.deltaTime, StorageMath.OpenSeconds);
                if (open) p.Share = was <= 0f || !p.Posed ? share : Mathf.MoveTowards(p.Share, share, Time.deltaTime / StorageMath.OpenSeconds); // (one that shuts goes in from where it is)
                if (!p.Posed || p.Tween.Value != was || p.Ajar.Value != wasAjar || p.Share != wasShare)
                {
                    p.Posed = true;
                    Pose(p, p.Shown, p.Ajar.Smooth);
                    ShadowRests.Stir(this); // (out of the shadow cache while it moves)
                }
                moving |= !Arrived(p, open, ajar, share);
            }
            return moving;
        }

        /// <summary>Of sheet steel (else wood), by its kind.</summary>
        bool IsSteel
        {
            get
            {
                var layout = ActiveLevel.Layout;
                return layout != null && Index >= 0 && Index < layout.Props.Count && StorageMath.Steel(layout.Props[Index].Kind);
            }
        }

        /// <summary>A drawer or a door opening or shutting, wood or steel, heard by everyone near.</summary>
        void Sound(Part p, bool open)
        {
            var bank = Audio.Sfx.Bank;
            if (bank == null) return;
            bool steel = IsSteel;
            var clip = p.Motion == PartMotion.Drawer ? steel ? (open ? bank.SteelDrawerOpen : bank.SteelDrawerClose) : open ? bank.DrawerOpen : bank.DrawerClose
                : steel ? (open ? bank.SteelCupboardOpen : bank.SteelCupboardClose) : open ? bank.CupboardOpen : bank.CupboardClose;
            Audio.Sfx.At(clip, p.Closed.center, 0.7f, Audio.Sfx.Group.Items, LevelRandom.Shared(RandomChannel.Audio).Range(0.95f, 1.06f));
        }

        float m_StruckUntil = float.NegativeInfinity;
        bool m_Clatters; // one of its parts has been heard flying open from this blow

        /// <summary>Every peer: somebody swings at it — what opens within <paramref name="seconds"/> is knocked open (<see cref="StorageMath.Flung"/>); 0: the blow was not struck.</summary>
        internal void Struck(float seconds)
        {
            if (Time.time >= m_StruckUntil) m_Clatters = false;
            m_StruckUntil = seconds > 0f ? Time.time + seconds : float.NegativeInfinity;
        }

        /// <summary>Every peer: the blow lands on it.</summary>
        internal void Knocked(Vector3 at)
        {
            var bank = Audio.Sfx.Bank;
            if (bank != null) Audio.Sfx.At(IsSteel ? bank.FurnitureHitSteel : bank.FurnitureHitWood, at, 1f, Audio.Sfx.Group.Items, LevelRandom.Shared(RandomChannel.Audio).Range(0.92f, 1.08f));
        }

        /// <summary>A film of a blow, no house built: every part as it stands <paramref name="seconds"/> after it (before it: shut).</summary>
        internal void StandFlung(float seconds)
        {
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var p = m_Parts[i];
                int under = 0;
                foreach (int other in p.Column ??= Stacked(i))
                    if (m_Parts[other].Closed.center.y < p.Closed.center.y) under++;
                p.Share = p.Motion == PartMotion.Drawer ? StorageMath.Stair(under, p.Column.Count + 1) : 1f;
                Pose(p, seconds <= 0f ? 0f : StorageMath.Flung(seconds * StorageMath.FlungBy / Tuning.Player.FurnitureHit.OpenTime), 0f);
            }
        }

        /// <summary>A film of a hand at one of its parts, no house built: the part stands this far on its way open, 0…1.</summary>
        internal void StandPart(int part, float open)
        {
            var p = m_Parts[part];
            p.Tween.Value = open;
            Pose(p, p.Shown, 0f);
        }

        void Pose(Part p, float t, float ajar)
        {
            switch (p.Motion)
            {
                case PartMotion.Drawer:
                    p.T.SetPositionAndRotation(p.ClosedPos + Front * StorageMath.Slide(t * p.Share, ajar, Travel), p.ClosedRot);
                    return;
                case PartMotion.Sash:
                    p.T.SetPositionAndRotation(p.ClosedPos + Vector3.up * (StorageMath.SashLift * p.Closed.size.y * t), p.ClosedRot);
                    return;
                case PartMotion.Flap:
                {
                    // its top falls forward and down about its bottom edge (the axis across the front: up turns into Front)
                    var drop = Quaternion.AngleAxis(StorageMath.FlapAngle * t, Side);
                    p.T.SetPositionAndRotation(p.Hinge + drop * (p.ClosedPos - p.Hinge), drop * p.ClosedRot);
                    return;
                }
            }
            // outwards: a left-hinged door's free edge (its right) swings to the front, a right-hinged one's (its left) too
            var turn = Quaternion.AngleAxis((p.RightHinge ? 1f : -1f) * StorageMath.DoorAngle * t, transform.up);
            p.T.SetPositionAndRotation(p.Hinge + turn * (p.ClosedPos - p.Hinge), turn * p.ClosedRot);
        }

        /// <summary>One of its parts as something a hand takes; null: it has no such part.</summary>
        internal StoragePart PartAt(int part) => part < 0 || part >= m_Parts.Count ? null : m_Parts[part].Hand ??= new StoragePart(this, part);

        /// <summary>A part itself, with what rides on it.</summary>
        internal Transform PartBody(int part) => m_Parts[part].T;

        /// <summary>The middle of a part as it stands shut (world).</summary>
        internal Vector3 ClosedMiddle(int part) => m_Parts[part].Closed.center;

        /// <summary>How far open a part is shown now, 0…1.</summary>
        internal float ShownOpen(int part) => m_Parts[part].Shown;

        /// <summary>Where a hand takes a part to pull it open, or pushes it shut (<see cref="PartHandle"/>), as the part stands now.</summary>
        internal HandPlace HandPlaceOf(int part, HandJob job)
        {
            var p = m_Parts[part];
            if (!p.Placed)
            {
                p.Placed = true;
                var handle = HandleOf(p);
                float level = transform.position.y + TakenAt;
                p.Take = OnPart(p, PartHandle.Take(p.Motion, p.Closed, handle, Front, Side, p.RightHinge, level));
                var (push, how) = OnPart(p, PartHandle.Push(p.Motion, p.Closed, handle, Front, Side, p.RightHinge, level));
                if (p.Motion is PartMotion.Door or PartMotion.Flap) push.position += push.forward * Proud(p, push);
                p.Push = (push, how);
            }
            var (at, place) = job == HandJob.Shove ? p.Push : p.Take;
            var turn = p.T.rotation;
            place.Point = p.T.position + turn * at.position;
            place.Normal = turn * at.forward;
            place.Along = turn * at.up;
            return place;
        }

        /// <summary>A long upright handle, or a tall door's edge, is taken this high over the floor, metres.</summary>
        const float TakenAt = 1.05f;

        /// <summary>A place on a part as it stands shut, kept from the part's own origin and turn (its way out as the pose's forward, its bar's as the up).</summary>
        static (Pose, HandPlace) OnPart(Part p, HandPlace place)
        {
            var back = Quaternion.Inverse(p.ClosedRot);
            var along = place.Along == Vector3.zero ? Vector3.up : place.Along;
            return (new Pose(back * (place.Point - p.ClosedPos), Quaternion.LookRotation(back * place.Normal, back * along)), place);
        }

        /// <summary>The bar of a part's handle, as the part stands shut (world): of the handle that rides on it by its name, or found in all it is made of; null: it has none.</summary>
        Bounds? HandleOf(Part p)
        {
            var handles = new List<Bounds>();
            foreach (var mf in p.T.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && PartHandle.Is(mf.name)) AddPieces(p, mf, handles);
            // (its own front is its largest piece, the panel: its whole box counts a drawer's handle in)
            var pieces = new List<Bounds>();
            if (p.T.TryGetComponent<MeshFilter>(out var own) && own.sharedMesh != null) AddPieces(p, own, pieces);
            var panel = pieces.Count > 0 ? pieces[0] : p.Closed;
            foreach (var b in pieces)
                if (Vector3.Dot(b.size, StorageMath.Abs(Side)) * b.size.y > Vector3.Dot(panel.size, StorageMath.Abs(Side)) * panel.size.y) panel = b;
            float face = Vector3.Dot(panel.center, Front) + Vector3.Dot(panel.extents, StorageMath.Abs(Front));
            if (handles.Count > 0) return PartHandle.Bar(handles, face, Front, Side);
            foreach (var mf in p.T.GetComponentsInChildren<MeshFilter>(true))
                if (mf != own && mf.sharedMesh != null) AddPieces(p, mf, pieces);
            // (what stands out on a door's other half is its hinge)
            if (p.Motion == PartMotion.Door) pieces.RemoveAll(b => Vector3.Dot(b.center - p.Closed.center, Side) * (p.RightHinge ? 1f : -1f) > 0.02f);
            return PartHandle.BuiltIn(pieces, face, Front, Side);
        }

        /// <summary>The separate pieces of a mesh that rides on a part, as they are with the part shut; its whole box where its corners cannot be read.</summary>
        static void AddPieces(Part p, MeshFilter rider, List<Bounds> pieces)
        {
            if (!rider.sharedMesh.isReadable) { pieces.Add(ClosedBounds(p, rider)); return; }
            var shut = Shut(p, rider);
            var corners = rider.sharedMesh.vertices;
            for (int i = 0; i < corners.Length; i++) corners[i] = shut.MultiplyPoint3x4(corners[i]);
            pieces.AddRange(PartHandle.Pieces(corners, rider.sharedMesh.triangles));
        }

        /// <summary>
        /// How far out of a place on a part's front its own face is, metres (below 0: behind it) — by its colliders: its bounds
        /// count the handle on it, and the palm stopped as far off the panel as the handle stands.
        /// </summary>
        static float Proud(Part p, Pose at)
        {
            const float before = 0.02f, behind = 0.06f;
            var way = p.T.rotation * at.forward;
            var ray = new Ray(p.T.position + p.T.rotation * at.position + way * before, -way);
            float nearest = float.PositiveInfinity;
            Physics.SyncTransforms(); // (first asked for as it swings, it is ahead of its colliders; once a part)
            foreach (var c in p.Colliders)
                if (c != null && c.Raycast(ray, out var hit, before + behind)) nearest = Mathf.Min(nearest, hit.distance);
            return float.IsInfinity(nearest) ? 0f : before - nearest;
        }

        /// <summary>From a rider's own space to the world as it is with its part shut.</summary>
        static Matrix4x4 Shut(Part p, MeshFilter rider) =>
            Matrix4x4.TRS(p.ClosedPos, p.ClosedRot, Vector3.one) * Matrix4x4.TRS(p.T.position, p.T.rotation, Vector3.one).inverse * rider.transform.localToWorldMatrix;

        /// <summary>The world bounds of what rides on a part, as they are with the part shut (it may stand open now).</summary>
        static Bounds ClosedBounds(Part p, MeshFilter rider)
        {
            var back = Shut(p, rider);
            var m = rider.sharedMesh.bounds;
            var b = new Bounds(back.MultiplyPoint3x4(m.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                b.Encapsulate(back.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return b;
        }

        /// <summary>The step up to a part to be opened, as far as it leaves room: a drawer comes out at who opens it, a door's leaf swings out (<see cref="PartHandle.StepClear"/>).</summary>
        internal Vector3 StepClear(int part, Vector3 from, Vector3 step)
        {
            var p = m_Parts[part];
            float before = Vector3.Dot(from - p.Closed.center, Front) - Vector3.Dot(p.Closed.extents, StorageMath.Abs(Front));
            return PartHandle.StepClear(step, Front, before, ComesOut(p)); // (all its way: the others of its column go in as it opens)
        }

        /// <summary>How far before its place in the front a part comes on its way open, metres.</summary>
        float ComesOut(Part p) => p.Motion switch
        {
            PartMotion.Drawer => Travel,
            PartMotion.Door => Vector3.Dot(p.Closed.size, StorageMath.Abs(Side)),
            PartMotion.Flap => p.Closed.size.y,
            _ => 0f,
        };

        /// <summary>
        /// How far before a place on the line of its fronts (<paramref name="on"/>, of <see cref="PieceFor"/>) all of it knocked open
        /// comes at a person who stands before that place, metres; what is over their head or to their side does not.
        /// </summary>
        internal float ComesOut(in HandPlace on)
        {
            float most = 0f;
            Vector3 sides = StorageMath.Abs(Side), fronts = StorageMath.Abs(Front);
            foreach (var p in m_Parts)
            {
                var off = p.Closed.center - on.Point;
                if (p.Closed.min.y > on.Point.y + PersonHigh || Mathf.Abs(Vector3.Dot(off, Side)) > Vector3.Dot(p.Closed.extents, sides) + PlayerController.BodyRadius) continue;
                most = Mathf.Max(most, Vector3.Dot(off, Front) + Vector3.Dot(p.Closed.extents, fronts) + ComesOut(p));
            }
            return most;
        }

        const float PersonHigh = 1.8f;

        public bool IsOpen(int part) => Index >= 0 && World.IsOpened(OpenKeys.Storage(Index, part));

        /// <summary>How far out a drawer stands now as shown here, metres (0 shut … <see cref="Travel"/>); its loot rides on it (WorldItem.RideServer).</summary>
        public float OutBy(int part) =>
            !IsDrawer(part) ? Travel : StorageMath.Slide(m_Parts[part].Shown * m_Parts[part].Share, m_Parts[part].Ajar.Smooth, Travel);

        /// <summary>How far this piece's drawers come out, metres (<see cref="StorageMath.Travel"/>).</summary>
        public float Travel => StorageMath.Travel(m_Depth);

        /// <summary>
        /// The other drawers of <paramref name="part"/>'s column (over and under it): one of a column is open at a time —
        /// an open drawer covers those under it (the server shuts the others: GameLocks.ToggleStorageServer).
        /// </summary>
        public List<int> Stacked(int part)
        {
            var others = new List<int>();
            if (!IsDrawer(part)) return others;
            for (int i = 0; i < m_Parts.Count; i++)
                if (i != part && m_Parts[i].Motion == PartMotion.Drawer && StorageMath.SameColumn(m_Parts[part].Closed, m_Parts[i].Closed, Side)) others.Add(i);
            return others;
        }

        /// <summary>The inside of a pulled-out drawer (world, with <see cref="Headroom"/> over it): what lies there goes back in with the drawer.</summary>
        public Bounds OpenInside(int part)
        {
            var p = m_Parts[Mathf.Clamp(part, 0, m_Parts.Count - 1)];
            var b = p.Closed;
            // (as far out as it is shown: asked while the state changes under it — another of its column opened, this one shutting)
            b.center += Front * (Travel * p.Share) + Vector3.up * (Headroom / 2f);
            b.size += new Vector3(0.1f, Headroom, 0.1f);
            return b;
        }

        /// <summary>
        /// How far over a pulled-out drawer's top what lies there still counts as in it, metres. At 0.3 m the box reached
        /// over the desk's top by the drawer: a key lying there went into the drawer as it shut and came out of it at the
        /// next opening — "it fell through the desk" (play of P46, 2026-12-05).
        /// </summary>
        public const float Headroom = 0.06f;

        /// <summary>
        /// The part under the crosshair (a ray of the view): the one whose front — where it stands now — the ray meets first,
        /// however small it is and whatever the thin cast that found the piece touched beside it; −1 when it meets none.
        /// </summary>
        public int PartUnder(Vector3 eye, Vector3 look)
        {
            var ray = new Ray(eye, look);
            int best = -1;
            float nearest = float.MaxValue;
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var b = WorldBounds(m_Parts[i].T); // (with its handle: pointing at the handle opens it)
                // a little room round every front, more round a small one (a pencil drawer is hard to point at)
                b.Expand(Mathf.Min(b.size.x, b.size.y) < 0.2f || Mathf.Max(b.size.x, b.size.z) < 0.3f ? 0.03f : 0.015f);
                if (!b.IntersectRay(ray, out float d) || d >= nearest) continue;
                nearest = d;
                best = i;
            }
            return best;
        }

        /// <summary>Where hidden loot appears when a part opens: in the pulled-out drawer, or at the bottom of the locker.</summary>
        public Vector3 LootSpot(int part)
        {
            var b = m_Parts[Mathf.Clamp(part, 0, m_Parts.Count - 1)].Closed;
            return StorageMath.LootSpot(b, Front, transform.position.y, IsDrawer(part), Travel);
        }

        /// <summary>Where and how an item of this shape is put behind a part so it fits inside (see <see cref="StorageMath.LootPose"/>).</summary>
        public (Vector3 pos, Quaternion rot) LootPose(int part, int shape)
        {
            var b = m_Parts[Mathf.Clamp(part, 0, m_Parts.Count - 1)].Closed;
            return StorageMath.LootPose(ItemCatalog.ModelSize(shape), b, Front, m_Depth, IsDrawer(part), transform.position.y);
        }

        /// <summary>Where and how an item of this shape begins to fly when the part it is hidden behind is knocked open (<see cref="StorageMath.ThrownFrom"/>).</summary>
        internal (Vector3 pos, Quaternion rot) ThrownFrom(int part, int shape) =>
            StorageMath.ThrownFrom(ItemCatalog.ModelSize(shape), m_Parts[part].Closed, Front, m_Depth, IsDrawer(part), transform.position.y);

        /// <summary>Another drawer of its column is over this one: what flies out of it has little room upwards.</summary>
        internal bool Covered(int part)
        {
            foreach (int other in Stacked(part))
                if (m_Parts[other].Closed.center.y > m_Parts[part].Closed.center.y) return true;
            return false;
        }

        /// <summary>It can be knocked open with one blow (<see cref="HitRules"/>): something of it is shut, and it is furniture that holds things.</summary>
        internal bool Knockable
        {
            get
            {
                if (Index < 0 || NoLoot || Locked) return false;
                for (int i = 0; i < m_Parts.Count; i++)
                    if (!IsOpen(i)) return true;
                return false;
            }
        }

        /// <summary>How far to the right of a part's middle (seen into the room) a place is, metres.</summary>
        internal float Aside(int part, Vector3 at) => Vector3.Dot(at - m_Parts[part].Closed.center, Side);

        /// <summary>
        /// Where a blow from a person at <paramref name="person"/> can land on it (its colliders, its closed fronts):
        /// <paramref name="on"/> — the place on the line of its fronts before the person, at the floor they stand on, looking
        /// out to them; and the piece as the blow sees it.
        /// </summary>
        internal HitPiece PieceFor(Vector3 person, out HandPlace on)
        {
            float left = float.MaxValue, right = float.MinValue, front = float.MinValue;
            var side = Side;
            Vector3 sides = StorageMath.Abs(side), fronts = StorageMath.Abs(Front);
            foreach (var p in m_Parts)
            {
                float at = Vector3.Dot(p.Closed.center, side), half = Vector3.Dot(p.Closed.extents, sides);
                left = Mathf.Min(left, at - half);
                right = Mathf.Max(right, at + half);
            }
            float middle = Mathf.Clamp(Vector3.Dot(person, side), Mathf.Min(left + BlowRoom, (left + right) / 2f), Mathf.Max(right - BlowRoom, (left + right) / 2f));
            // the parts right before the person, the foremost of them (a dental counter's cupboards hang back over its drawers)
            bool Before(Part p) => Mathf.Abs(Vector3.Dot(p.Closed.center, side) - middle) <= Vector3.Dot(p.Closed.extents, sides) + BlowRoom;
            float FaceOf(Part p) => Vector3.Dot(p.Closed.center, Front) + Vector3.Dot(p.Closed.extents, fronts);
            foreach (var p in m_Parts) if (Before(p)) front = Mathf.Max(front, FaceOf(p));
            if (front == float.MinValue) foreach (var p in m_Parts) front = Mathf.Max(front, FaceOf(p)); // (a gap in the middle of it)
            float low = float.MaxValue, high = float.MinValue;
            foreach (var p in m_Parts)
            {
                if (!Before(p) || FaceOf(p) < front - OneFace) continue;
                low = Mathf.Min(low, p.Closed.min.y);
                high = Mathf.Max(high, p.Closed.max.y);
            }
            var point = side * middle + Front * front;
            on = new HandPlace { Job = HandJob.Hit, Point = new Vector3(point.x, person.y, point.z), Normal = Front };
            float top = TopAt(on.Point - Front * TopIn);
            // (before a desk's kneehole there is only its top's edge to strike: a kick went into the hole)
            if (low > high) (low, high) = float.IsInfinity(top) ? (transform.position.y, m_Top) : (top - Edge, top);
            return new HitPiece(low - person.y, high - person.y, top - person.y);
        }

        /// <summary>A blow lands at least this far from the fronts' outer edges; a fist on its top, this far in from its front; parts this near to one plane are one front, metres.</summary>
        internal const float BlowRoom = 0.12f, TopIn = 0.1f;
        const float OneFace = 0.1f, Edge = 0.1f; // (and how thick a top is taken for)

        static readonly RaycastHit[] s_Tops = new RaycastHit[16];

        /// <summary>The height of its top over a place (world), by its own colliders; none there: under everything.</summary>
        float TopAt(Vector3 at)
        {
            float top = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, m_Top + 0.1f, at.z), Vector3.down, s_Tops, Mathf.Max(0.2f, m_Top + 0.1f - transform.position.y), LevelMetrics.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (s_Tops[i].collider.transform.IsChildOf(transform)) top = Mathf.Max(top, s_Tops[i].point.y);
            return top;
        }

        /// <summary>
        /// An item of this shape fits behind this part (a shovel stands only in a tall compartment).
        /// </summary>
        public bool Fits(int part, int shape) =>
            part >= 0 && part < m_Parts.Count
            && StorageMath.Fits(ItemCatalog.ModelSize(shape), m_Parts[part].Closed, Front, m_Depth, IsDrawer(part), transform.position.y);

        /// <summary>
        /// The world bounds of a part's meshes. <paramref name="panelOnly"/>: a door's own panel, without what
        /// rides on it (a handle 2–3 cm proud of the face counted in put the hinge that far in front of the door: it swung
        /// out off the carcass).
        /// </summary>
        static Bounds WorldBounds(Transform t, bool panelOnly = false)
        {
            bool any = false;
            var b = new Bounds(t.position, Vector3.zero);
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                if (panelOnly && mf.transform != t && StorageMath.RiderOf(mf.name, out _)) continue; // (an oven door's handle too: it dropped about an axis as far before it as the handle stands)
                var m = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = mf.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                    else b.Encapsulate(c);
                }
            }
            if (!any && panelOnly) return WorldBounds(t); // (no panel of its own: what rides on it is the door)
            return b;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_ByIndex.Clear();
            System.Array.Clear(s_Tops, 0, s_Tops.Length);
        }
    }
}
