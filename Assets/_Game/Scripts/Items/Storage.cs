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
        public static readonly List<Storage> All = new();

        [Tooltip("Every door is a compartment of its own (staff lockers): all hinged on the right, handle on the left, no pairs opening from the middle — but a bank of just two opens from the middle like a cupboard (each door stands at its own outer side, neither before the other's compartment)")]
        public bool Individual;

        [Tooltip("The parts open at the back of the piece (the model's −Z): the reception desk's drawers face the receptionist, not the visitor")]
        public bool OpensBack;

        [Tooltip("No loot is hidden behind its parts by the house (a toilet cubicle's door, a safe's door: the safe fills itself when cracked)")]
        public bool NoLoot;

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
            public Transform T;
            public Vector3 ClosedPos;
            public Quaternion ClosedRot;
            public PartMotion Motion;
            public int Side = -1;       // doors: the hinge named in the model (0 left, 1 right seen from the front), -1: by the rule of pairs
            public Vector3 Hinge;       // doors: the vertical axis at the front edge; flaps: a point of the bottom front edge (world)
            public bool RightHinge;     // doors: the right leaf of a pair, hinged on its right edge, swings the other way
            public OpenTween Tween;     // 0 closed .. 1 open (shown)
            public OpenTween Ajar;      // drawers: 0 shut .. 1 left ajar (searched, empty: OpenKeys.Ajar)
            public bool Posed;          // shown at least once (the first step snaps)
            public Bounds Closed;       // world bounds when closed
            public Collider[] Colliders;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Awake() => FindParts();

        void FindParts()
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
            Index = index;
            FindParts();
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
                m_SeenVersion = -1; // (pose it again)
                // (it moves: never merged into the room's furniture — and no property block, which would take it out of the SRP Batcher)
                foreach (var r in p.T.GetComponentsInChildren<Renderer>(true)) MeshBatcher.KeepApart(r);
            }
        }

        IWorldState m_SeenState;
        int m_SeenVersion = -1;
        bool m_Moving;

        void Update()
        {
            if (Index < 0) return;
            // nothing opened or shut since, and nothing still on its way: a frame with nothing to do (~190 pieces a house)
            var state = World.State;
            int version = state.OpenedVersion;
            if (!m_Moving && version == m_SeenVersion && state == m_SeenState) return;
            m_SeenState = state;
            m_SeenVersion = version;
            m_Moving = false;
            for (int i = 0; i < m_Parts.Count; i++)
            {
                var p = m_Parts[i];
                float was = p.Tween.Value, wasAjar = p.Ajar.Value;
                bool open = World.IsOpened(OpenKeys.Storage(Index, i)), ajar = p.Motion == PartMotion.Drawer && World.IsOpened(OpenKeys.Ajar(Index, i));
                var move = p.Tween.Step(open, Time.deltaTime, StorageMath.OpenSeconds);
                if (move != OpenMove.None) Sound(p, move == OpenMove.StartedOpening);
                if (p.Motion == PartMotion.Drawer) p.Ajar.Step(ajar, Time.deltaTime, StorageMath.OpenSeconds);
                // (still on its way to where the state says: not "at an end" — a frame of no time would stop it at the wrong one)
                if (p.Tween.Value != (open ? 1f : 0f) || (p.Motion == PartMotion.Drawer && p.Ajar.Value != (ajar ? 1f : 0f))) m_Moving = true;
                if (p.Posed && p.Tween.Value == was && p.Ajar.Value == wasAjar) continue;
                p.Posed = true;
                Pose(p, p.Tween.Smooth, p.Ajar.Smooth);
                ShadowRests.Stir(this); // (out of the shadow cache while it moves)
            }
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
        /// an open drawer covers those under it (the server shuts the others: GameManager.ToggleStorageServer).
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
        /// An item of this shape fits behind this part (a shovel stands only in a tall compartment) and, where the part holds
        /// grey filler in this house (<see cref="PropFiller"/>), would not meet it.
        /// </summary>
        public bool Fits(int part, int shape)
        {
            if (part < 0 || part >= m_Parts.Count) return false;
            var size = ItemCatalog.ModelSize(shape);
            var closed = m_Parts[part].Closed;
            if (!StorageMath.Fits(size, closed, Front, m_Depth, IsDrawer(part), transform.position.y)) return false;
            if (!m_FillerLooked) { m_Filler = GetComponent<PropFiller>(); m_FillerLooked = true; }
            if (m_Filler == null) return true;
            var zones = m_Filler.ZonesOf(part);
            return zones.Count == 0 || FillerRules.Clear(FillerRules.LootBox(size, closed, Front, m_Depth, IsDrawer(part), transform.position.y), zones);
        }

        PropFiller m_Filler;
        bool m_FillerLooked;

        /// <summary>A part named <c>&lt;Role&gt;Door{k}</c> (not the door itself, <c>BodyDoor{k}</c>) belongs to door k.</summary>
        public static bool Follows(string name, string what, out int k)
        {
            k = -1;
            int at = name.IndexOf(what, System.StringComparison.Ordinal);
            if (at <= 0 || name.StartsWith("Body" + what)) return false;
            return int.TryParse(name.Substring(at + what.Length), out k);
        }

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
                if (panelOnly && mf.transform != t && (Follows(mf.name, "Door", out _) || Follows(mf.name, "Drawer", out _))) continue;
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
    }

    /// <summary>How a moving part of furniture moves (<see cref="Storage"/>; by its name in the model).</summary>
    public enum PartMotion : byte { Drawer, Door, Flap, Sash }

    /// <summary>How storage parts move and where hidden loot goes (pure, unit tested).</summary>
    public static class StorageMath
    {
        /// <summary>
        /// A moving part by its name (pure): <c>BodyDrawer{n}</c>, <c>BodyDoor{n}</c> / <c>BodyDoorL{n}</c> / <c>BodyDoorR{n}</c>,
        /// <c>BodyFlap{n}</c>, <c>BodySash{n}</c>; <paramref name="side"/> — a door's hinge named in it (0: on the piece's own
        /// left, the model's −X in Unity; 1: its right), -1: not named.
        /// </summary>
        public static bool ParsePart(string name, out PartMotion motion, out int n, out int side)
        {
            motion = PartMotion.Door;
            n = -1;
            side = -1;
            string rest;
            if (name.StartsWith("BodyDrawer")) { motion = PartMotion.Drawer; rest = name.Substring(10); }
            else if (name.StartsWith("BodyFlap")) { motion = PartMotion.Flap; rest = name.Substring(8); }
            else if (name.StartsWith("BodySash")) { motion = PartMotion.Sash; rest = name.Substring(8); }
            else if (name.StartsWith("BodyDoor"))
            {
                rest = name.Substring(8);
                if (rest.StartsWith("L") || rest.StartsWith("R")) { side = rest[0] == 'R' ? 1 : 0; rest = rest.Substring(1); }
            }
            else return false;
            return int.TryParse(rest, out n);
        }

        /// <summary>A part riding on moving part n (<c>&lt;Role&gt;Door{n}</c>, …Drawer{n}, …Flap{n}, …Sash{n}; not the part itself).</summary>
        public static bool RiderOf(string name, out int n)
        {
            n = -1;
            if (ParsePart(name, out _, out _, out _)) return false;
            foreach (var word in Riders)
                if (Storage.Follows(name, word, out n)) return true;
            return false;
        }

        static readonly string[] Riders = { "Drawer", "Door", "Flap", "Sash" };

        /// <summary>How far a flap drops, degrees (an oven's door lies flat open).</summary>
        public const float FlapAngle = 88f;
        /// <summary>How far a sash slides up, a share of its own height.</summary>
        public const float SashLift = 0.8f;

        /// <summary>The axis a flap drops about: a point of its bottom front edge (world, from its closed bounds).</summary>
        public static Vector3 FlapHinge(Bounds flap, Vector3 forward)
        {
            forward.y = 0;
            forward.Normalize();
            float halfD = Mathf.Abs(Vector3.Dot(flap.extents, new Vector3(Mathf.Abs(forward.x), 0f, Mathf.Abs(forward.z))));
            return flap.center - Vector3.up * flap.extents.y + forward * halfD;
        }

        /// <summary>Furniture of sheet steel (the rest is wood): what it sounds like.</summary>
        public static bool Steel(PropKind kind) => kind is PropKind.Cabinet or PropKind.Lockers or PropKind.Safe or PropKind.FilingCabinet or PropKind.FilePedestal or PropKind.PartsCabinet
            or PropKind.MedicineCabinet or PropKind.Fridge or PropKind.Dishwasher or PropKind.MedFridge or PropKind.MorgueCooler or PropKind.MorgueCoolerSmall or PropKind.LabFreezer or PropKind.DrugDispenser;

        /// <summary>Seconds to open or close a part.</summary>
        public const float OpenSeconds = 0.35f;
        /// <summary>How far a drawer comes out at most, metres (nearly all of its tray: at 0.32 a wide item lay half under the top).</summary>
        public const float DrawerTravel = 0.38f;
        /// <summary>
        /// How far a door swings, degrees: square to the front. Past it (it was 105°) the leaf leaned across the next
        /// compartment and hid what stood in it from anyone not right in front.
        /// </summary>
        public const float DoorAngle = 90f;

        /// <summary>How far a searched, empty drawer stays out once another of its column is opened, metres: seen at a glance, in nobody's way.</summary>
        public const float AjarGap = 0.07f;

        /// <summary>
        /// How far out a drawer is (pure): <paramref name="open"/> of its travel (0 shut … 1 open), but no further in than
        /// <paramref name="ajar"/> of <see cref="AjarGap"/> (0 … 1: left ajar) — pushed back, it slides in and stops there.
        /// </summary>
        public static float Slide(float open, float ajar, float travel) => Mathf.Max(open * travel, ajar * Mathf.Min(AjarGap, travel));

        /// <summary>How far the drawers of a piece this deep inside come out: <see cref="DrawerTravel"/>, their back staying in the carcass.</summary>
        public static float Travel(float depth) => Mathf.Min(DrawerTravel, Mathf.Max(0.1f, depth - 0.04f));

        /// <summary>The eyes of a standing player over the floor (PlayerMotor), metres.</summary>
        public const float EyeHeight = 1.6f;
        /// <summary>A front taller than this is no drawer's (a dishwasher's pull-out, a deep bin): its floor stays where the model has it.</summary>
        public const float TallFront = 0.5f;
        /// <summary>The least depth of a drawer under its front's top, metres.</summary>
        public const float ShallowDrawer = 0.12f;
        /// <summary>
        /// How deep under its front's top a drawer's floor may lie for every metre the eyes are over that top: looking
        /// down over the front from a step away, this much of the floor behind it is hidden for each such metre.
        /// </summary>
        public const float SightDrop = 0.4f;

        /// <summary>
        /// The height of a drawer's floor (world), where its loot lies: the model's own bottom in a low drawer; in a high
        /// one — its front's top near the eyes — a floor close under that top (the builder puts a board there:
        /// AssetBuilder.Opening), or the tall front hid everything on the bottom from a standing player.
        /// </summary>
        public static float DrawerFloor(Bounds part, float floorY)
        {
            float bottom = part.min.y + 0.03f;
            if (part.size.y > TallFront) return bottom;
            float drop = Mathf.Max(ShallowDrawer, SightDrop * (EyeHeight - (part.max.y - floorY)));
            return Mathf.Max(bottom, part.max.y - drop);
        }

        /// <summary>How much narrower a drawer's tray is inside than its front, metres.</summary>
        public const float TraySides = 0.07f;

        /// <summary>The height inside a drawer, metres: from its floor to a finger under its front's top (what is taller keeps it from shutting).</summary>
        public static float DrawerRoom(Bounds part, float floorY) => part.max.y - DrawerFloor(part, floorY) - 0.02f;

        /// <summary>Two drawers of one column: one over the other (they overlap across by over half the narrower one).</summary>
        public static bool SameColumn(Bounds a, Bounds b, Vector3 right)
        {
            right.y = 0f;
            right.Normalize();
            float ca = Vector3.Dot(a.center, right), cb = Vector3.Dot(b.center, right);
            float ha = Mathf.Abs(Vector3.Dot(a.extents, Abs(right))), hb = Mathf.Abs(Vector3.Dot(b.extents, Abs(right)));
            float overlap = Mathf.Min(ca + ha, cb + hb) - Mathf.Max(ca - ha, cb - hb);
            return overlap > Mathf.Min(ha, hb);
        }

        /// <summary>
        /// The hinge of a door: the front edge on its left (looking at the furniture from the front, <paramref name="forward"/>
        /// pointing at the viewer) — or on its right for the right leaf of a pair — from the door's world bounds.
        /// </summary>
        public static Vector3 Hinge(Bounds door, Vector3 right, Vector3 forward, bool rightHinge = false)
        {
            right.y = 0; forward.y = 0;
            right.Normalize(); forward.Normalize();
            float halfW = Mathf.Abs(Vector3.Dot(door.extents, Abs(right)));
            float halfD = Mathf.Abs(Vector3.Dot(door.extents, Abs(forward)));
            return door.center + right * (rightHinge ? halfW : -halfW) + forward * halfD;
        }

        /// <summary>
        /// Which doors are the right leaves of pairs (pure): doors at the same height (overlapping over half the shorter one)
        /// form a row; in a row read left to right, every second door of a pair of neighbours (nearly touching) is hinged on
        /// its right, so a two-door cupboard opens from the middle. A lone door, or the odd one out, keeps its hinge left.
        /// </summary>
        public static bool[] RightHinged(IReadOnlyList<Bounds> doors, Vector3 right)
        {
            right.y = 0f;
            right.Normalize();
            var result = new bool[doors.Count];
            var used = new bool[doors.Count];
            for (int i = 0; i < doors.Count; i++)
            {
                if (used[i]) continue;
                var row = new List<int>();
                for (int j = 0; j < doors.Count; j++)
                {
                    float overlap = Mathf.Min(doors[i].max.y, doors[j].max.y) - Mathf.Max(doors[i].min.y, doors[j].min.y);
                    if (!used[j] && overlap > 0.5f * Mathf.Min(doors[i].size.y, doors[j].size.y)) { row.Add(j); used[j] = true; }
                }
                row.Sort((a, b) => Vector3.Dot(doors[a].center, right).CompareTo(Vector3.Dot(doors[b].center, right)));
                for (int k = 0; k + 1 < row.Count; k += 2)
                {
                    var a = doors[row[k]];
                    var b = doors[row[k + 1]];
                    float aRight = Vector3.Dot(a.center, right) + Mathf.Abs(Vector3.Dot(a.extents, Abs(right)));
                    float bLeft = Vector3.Dot(b.center, right) - Mathf.Abs(Vector3.Dot(b.extents, Abs(right)));
                    if (bLeft - aRight < 0.06f) result[row[k + 1]] = true; // neighbours: a pair opening from the middle
                }
            }
            return result;
        }

        /// <summary>
        /// Where loot hidden behind a part appears: in a drawer — on its bottom where it is pulled out to; in a locker — on
        /// the floor of the compartment behind the door.
        /// </summary>
        /// <summary>Size of one cell of a loot item, metres (Tools/Blender/generate_models.py ITEM_CELL).</summary>
        public const float ItemCell = 0.22f;

        /// <summary>
        /// How an item (its cells; the model is centred on them in X/Z, one cell thick in +Y) is put behind a part so it
        /// fits (pure). In a drawer it lies flat, its long side along the drawer's width. In a locker it stands on end on
        /// the compartment floor: the long side up, the short side across the width, the thickness front to back.
        /// </summary>
        public static (Vector3 pos, Quaternion rot) LootPose(Vector2Int[] cells, Bounds part, Vector3 forward, float depth, bool drawer, float floorY = 0f)
        {
            var size = ItemCatalog.Size(cells);
            return LootPose(new Vector3(size.x * ItemCell, ItemCell, size.y * ItemCell), part, forward, depth, drawer, floorY);
        }

        /// <summary>
        /// An item of this model size fits behind a part (pure): lying in a drawer — its length across the drawer's width,
        /// its width front to back, its thickness under the front's top (the drawer shuts over it); on end behind a door — its
        /// length up the door's height, its width across the door, its thickness within the compartment's depth.
        /// </summary>
        public static bool Fits(Vector3 size, Bounds part, Vector3 forward, float depth, bool drawer, float floorY = 0f)
        {
            forward.y = 0;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            float width = Mathf.Abs(part.size.x * right.x) + Mathf.Abs(part.size.z * right.z);
            float along = Mathf.Max(size.x, size.z), across = Mathf.Min(size.x, size.z);
            if (drawer) return along <= width - TraySides && across <= Mathf.Min(depth, Travel(depth) + 0.06f) && size.y <= DrawerRoom(part, floorY);
            return along <= part.size.y - 0.04f && across <= width - 0.02f && size.y <= depth;
        }

        /// <summary>
        /// As above, for a model of this size (x its length, y its thickness, z its width: <see cref="ItemCatalog.ModelSize"/>);
        /// <paramref name="depth"/> is the compartment's depth behind a door (the item stands on the compartment's floor,
        /// at the bottom of the door, in its middle); in a drawer it lies on the drawer's floor (<see cref="DrawerFloor"/>,
        /// <paramref name="floorY"/>: the floor the furniture stands on).
        /// </summary>
        public static (Vector3 pos, Quaternion rot) LootPose(Vector3 size, Bounds part, Vector3 forward, float depth, bool drawer, float floorY = 0f)
        {
            forward.y = 0;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            bool alongX = size.x >= size.z;                     // the long side is the model's X (else its Z)
            float along = Mathf.Max(size.x, size.z);
            float thickness = size.y;
            if (drawer)
            {
                var c = part.center + forward * Travel(depth);
                var rot = alongX ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.LookRotation(right, Vector3.up);
                return (new Vector3(c.x, DrawerFloor(part, floorY) + 0.01f, c.z), rot);
            }
            // a locker: the long side up; the model's Y (its thickness) points to the front or the back
            var stand = alongX ? Quaternion.LookRotation(right, forward) : Quaternion.LookRotation(Vector3.up, -forward);
            var thick = stand * Vector3.up;
            var mid = part.center - forward * (depth / 2f + 0.01f);
            var pos = new Vector3(mid.x, part.min.y + 0.01f + along / 2f, mid.z) - thick * (thickness / 2f);
            return (pos, stand);
        }

        public static Vector3 LootSpot(Bounds part, Vector3 forward, float floorY, bool drawer, float travel = DrawerTravel)
        {
            forward.y = 0;
            forward.Normalize();
            if (drawer)
            {
                var c = part.center + forward * (travel * 0.85f);
                return new Vector3(c.x, DrawerFloor(part, floorY) + 0.05f, c.z);
            }
            var back = part.center - forward * 0.22f;
            return new Vector3(back.x, floorY + 0.14f, back.z);
        }

        /// <summary>
        /// Should this loot item hide in furniture, and behind which part: with <paramref name="chance"/>, a random free part
        /// (one item per part) is taken out of <paramref name="free"/> and returned; otherwise (or with none free) −1.
        /// </summary>
        public static int Hide(List<int> free, System.Random rng, float chance, System.Func<int, bool> fits = null)
        {
            if (free.Count == 0 || rng.NextDouble() >= chance) return -1;
            var ok = fits == null ? free : free.FindAll(k => fits(k));
            if (ok.Count == 0) return -1;
            int key = ok[rng.Next(ok.Count)];
            free.Remove(key);
            return key;
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
