using System.Collections.Generic;
using Stealth.Level;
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
    /// opened set) and what loot is hidden behind them; every peer only animates. Moving parts stay out of the merged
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
            internal bool Posed;          // shown at least once (the first step snaps)
            public Bounds Closed;       // world bounds when closed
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
                p.Tween = default;
                p.Ajar = default;
                p.Posed = false;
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

        static bool Arrived(Part p, bool open, bool ajar) =>
            p.Posed && p.Tween.Value == (open ? 1f : 0f) && (p.Motion != PartMotion.Drawer || p.Ajar.Value == (ajar ? 1f : 0f));

        /// <summary>One frame of its parts on their way to where the state has them; false once all are there.</summary>
        bool Step()
        {
            bool moving = false;
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var p = m_Parts[i];
                float was = p.Tween.Value, wasAjar = p.Ajar.Value;
                var (open, ajar) = Word(i);
                var move = p.Tween.Step(open, Time.deltaTime, StorageMath.OpenSeconds);
                if (move != OpenMove.None) Sound(p, move == OpenMove.StartedOpening);
                if (p.Motion == PartMotion.Drawer) p.Ajar.Step(ajar, Time.deltaTime, StorageMath.OpenSeconds);
                if (!p.Posed || p.Tween.Value != was || p.Ajar.Value != wasAjar)
                {
                    p.Posed = true;
                    Pose(p, p.Tween.Smooth, p.Ajar.Smooth);
                    ShadowRests.Stir(this); // (out of the shadow cache while it moves)
                }
                moving |= !Arrived(p, open, ajar);
            }
            return moving;
        }

        /// <summary>A drawer or a door opening or shutting, wood or steel, heard by everyone near.</summary>
        void Sound(Part p, bool open)
        {
            var bank = Audio.Sfx.Bank;
            if (bank == null) return;
            var layout = ActiveLevel.Layout;
            bool steel = layout != null && Index >= 0 && Index < layout.Props.Count && StorageMath.Steel(layout.Props[Index].Kind);
            var clip = p.Motion == PartMotion.Drawer ? steel ? (open ? bank.SteelDrawerOpen : bank.SteelDrawerClose) : open ? bank.DrawerOpen : bank.DrawerClose
                : steel ? (open ? bank.SteelCupboardOpen : bank.SteelCupboardClose) : open ? bank.CupboardOpen : bank.CupboardClose;
            Audio.Sfx.At(clip, p.Closed.center, 0.7f, Audio.Sfx.Group.Items, LevelRandom.Shared(RandomChannel.Audio).Range(0.95f, 1.06f));
        }

        void Pose(Part p, float t, float ajar)
        {
            switch (p.Motion)
            {
                case PartMotion.Drawer:
                    p.T.SetPositionAndRotation(p.ClosedPos + Front * StorageMath.Slide(t, ajar, Travel), p.ClosedRot);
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

        public bool IsOpen(int part) => Index >= 0 && World.IsOpened(OpenKeys.Storage(Index, part));

        /// <summary>How far out a drawer stands now as shown here, metres (0 shut … <see cref="Travel"/>); its loot rides on it (WorldItem.RideServer).</summary>
        public float OutBy(int part) =>
            !IsDrawer(part) ? Travel : StorageMath.Slide(m_Parts[part].Tween.Smooth, m_Parts[part].Ajar.Smooth, Travel);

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
            var b = m_Parts[Mathf.Clamp(part, 0, m_Parts.Count - 1)].Closed;
            b.center += Front * Travel + Vector3.up * (Headroom / 2f);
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
                if (panelOnly && mf.transform != t && (StorageMath.Follows(mf.name, "Door", out _) || StorageMath.Follows(mf.name, "Drawer", out _))) continue;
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
        }
    }
}
