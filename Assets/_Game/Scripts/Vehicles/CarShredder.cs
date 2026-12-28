using System.Collections.Generic;
using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The shredder on the car's hood, seen (every peer, by the server's clock: <see cref="Shredder"/>), like a twin-shaft
    /// shredder: the very things thrown in — at their own size — land on a heap in the hopper's mouth, the ones at the bottom
    /// are grabbed by the shafts (up to <see cref="Shredder.Lanes"/> at once): they shudder, tip over and are pulled down
    /// into the funnel while chips fly up, and the heap settles down onto the shafts as they free up. A
    /// crunch as the shafts take a thing, a burst of fragments and a gulp when it is gone and its fuel is in the tank; the
    /// shafts spin fast meanwhile (<see cref="Car.Grinding"/>). Each thing goes in smallest face down — its longest side
    /// upright, leaning a little (<see cref="Shredder.FeedTurn"/>, by its box measured off its own model) — and the shafts
    /// pull it down end first, its whole length into the funnel.
    /// </summary>
    public class CarShredder : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static Shredder RunShredder => Run.Shredder;

        [Tooltip("The hopper's mouth: the heap sits on it, the shafts are under it.")]
        [SerializeField] internal Transform Mouth;
        [Tooltip("A thing's look (the bed's piece prefab: the thing's model).")]
        [SerializeField] internal CargoPiece PiecePrefab;
        public ItemVisuals Visuals;
        [Tooltip("Chips and fragments flying out of the mouth (emitted by hand).")]
        [SerializeField] internal ParticleSystem Chips;
        [SerializeField] internal Car Car;

        /// <summary>How deep the shafts pull a thing below the mouth before it is gone, metres (out of sight in the funnel).</summary>
        const float PullDepth = 0.6f;
        /// <summary>Where a waiting thing rests over the mouth (its lowest layer), and how much higher each layer is, metres.</summary>
        const float WaitFloor = 0.02f, WaitLayer = 0.06f;

        /// <summary>Where on the mouth the shafts take things: the bottom of the heap (mouth-local, metres).</summary>
        static readonly Vector3[] LaneSpots = { new(-0.1f, 0.02f, 0.04f), new(0.1f, 0.02f, -0.02f), new(0f, 0.02f, -0.1f) };

        class Shown
        {
            public CargoPiece Piece { get; init; }
            public byte Shape { get; init; }
            public byte Color { get; init; }
            public double Start { get; init; }
            public Vector3 Pos;          // mouth-local, eased towards its place (of its box's centre)
            public Quaternion Spin { get; init; } // how it goes in: smallest face down (Shredder.FeedTurn)
            public Vector3 Centre { get; init; } // its box's centre in its own axes (the model's origin is not always there)
            public Vector3 Half { get; init; }    // how far it reaches from its centre as it goes in (Shredder.HalfReach)
            public bool Taken;           // the shafts have it (crunch played)
            public Quaternion? Turn;     // as it is now shown, eased towards its pose (a waiting thing lies, a taken one stands)
            public Quaternion Lying { get; init; } // how it waits: its longest side level, low in the mouth
            public Vector3 LyingHalf { get; init; } // how far it reaches lying
        }

        readonly List<Shown> m_Shown = new();
        readonly Stack<CargoPiece> m_Spare = new();
        int m_LastVersion = -1;
        float m_ChipDebt;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarShredder.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (!InRun || Mouth == null || PiecePrefab == null) return;
            var shredder = RunShredder;
            if (shredder.Version != m_LastVersion) Sync(shredder);
            double now = Session.ServerTime;
            if (Car != null) Car.Grinding = shredder.Busy;
            float dt = Time.deltaTime;

            // the heap: waiting things in the order thrown in, layered over the shafts; the taken ones on their lanes
            int waiting = 0, lane = 0, chewing = 0;
            for (int i = 0; i < m_Shown.Count; i++)
            {
                var s = m_Shown[i];
                float progress = Shredder.Progress(new Shredder.Piece { Start = s.Start }, now);
                var t = s.Piece.transform;
                Vector3 place;
                Quaternion turn;
                if (progress >= 0f)
                {
                    chewing++;
                    if (!s.Taken)
                    {
                        s.Taken = true;
                        Sfx.At(Sfx.Bank?.Grind, Mouth.position, 0.9f, Sfx.Group.Items, 0.9f + 0.05f * (lane % 3));
                    }
                    // grabbed by the teeth: it shudders and is pulled down end first, its whole length out of sight
                    var spot = LaneSpots[lane++ % LaneSpots.Length];
                    float pull = Mathf.SmoothStep(0f, 1f, progress);
                    var shake = new Vector3(Mathf.Sin(Time.time * 47f + i), Mathf.Sin(Time.time * 61f + i * 1.7f), Mathf.Sin(Time.time * 53f + i * 2.3f)) * 0.02f * (1f - progress * 0.5f);
                    place = Shredder.InTheMouth(spot, s.Half) + Vector3.up * s.Half.y + Vector3.down * (pull * (PullDepth + 2f * s.Half.y)) + shake;
                    turn = Quaternion.Euler(Mathf.Sin(Time.time * 37f + i) * 4f, 0f, Mathf.Sin(Time.time * 29f + i) * 4f) * s.Spin;
                    s.Pos = Vector3.Lerp(s.Pos, place, 1f - Mathf.Exp(-14f * dt));
                    s.Piece.gameObject.SetActive(progress < 0.98f);
                }
                else
                {
                    // waiting on the heap: layers over the shafts, settling down as the things under it go
                    int k = waiting++;
                    float a = k * 2.399f;                       // golden angle: spread round the mouth
                    float r = k == 0 ? 0.05f : 0.16f;
                    // lying on the shafts, low in the mouth (standing on its end it towered over the hopper)
                    place = Shredder.InTheMouth(new Vector3(Mathf.Cos(a) * r, WaitFloor + WaitLayer * (k / 3 + (k % 3) * 0.3f) + s.LyingHalf.y, Mathf.Sin(a) * r), s.LyingHalf);
                    turn = s.Lying;
                    // landing: from above the mouth, it falls onto the heap
                    s.Pos = Vector3.Lerp(s.Pos, place, 1f - Mathf.Exp(-9f * dt));
                    s.Piece.gameObject.SetActive(true);
                }
                s.Turn = s.Turn.HasValue ? Quaternion.Slerp(s.Turn.Value, turn, 1f - Mathf.Exp(-10f * dt)) : turn;
                t.rotation = Mouth.rotation * s.Turn.Value;
                t.position = Mouth.TransformPoint(s.Pos) - t.rotation * s.Centre;
            }

            // chips: by hand
            if (Chips != null && chewing > 0)
            {
                m_ChipDebt += dt * 45f * chewing;
                var emit = new ParticleSystem.EmitParams();
                while (m_ChipDebt >= 1f)
                {
                    m_ChipDebt -= 1f;
                    emit.startColor = Vary(ChipColour);
                    Chips.Emit(emit, 1);
                }
            }
            else m_ChipDebt = 0f;
        }

        /// <summary>The chips' grey: torn plastic and tin.</summary>
        static readonly Color ChipColour = new(0.55f, 0.55f, 0.53f);

        static Color Vary(Color c)
        {
            float v = 0.75f + 0.5f * Mathf.Repeat(Time.time * 17.3f, 1f);
            return new Color(Mathf.Clamp01(c.r * v), Mathf.Clamp01(c.g * v), Mathf.Clamp01(c.b * v), 1f);
        }

        /// <summary>The heap changed: a piece per thing (new ones drop in from above); those gone burst into fragments with a gulp.</summary>
        void Sync(Shredder shredder)
        {
            m_LastVersion = shredder.Version;
            var pile = shredder.Pile;
            var keep = new bool[m_Shown.Count];
            var next = new List<Shown>(pile.Count);
            int dropped = 0;
            foreach (var p in pile)
            {
                int found = -1;
                for (int i = 0; i < m_Shown.Count; i++)
                    if (!keep[i] && m_Shown[i].Shape == p.Shape && m_Shown[i].Color == p.Color && System.Math.Abs(m_Shown[i].Start - p.Start) < 0.01) { found = i; break; }
                if (found >= 0)
                {
                    keep[found] = true;
                    next.Add(m_Shown[found]);
                    continue;
                }
                var piece = Take();
                piece.Show(-1, new CargoItem { Shape = p.Shape, Color = p.Color }, Visuals);
                // (the seed by the thing and its start: the same on every peer)
                int seed = p.Shape * 31 + p.Color * 7 + (int)(p.Start * 1000.0 % 100000.0) * 13;
                var box = LocalBox(piece);
                var spin = Shredder.FeedTurn(box.size, seed);
                var half = Shredder.HalfReach(spin, box.size);
                var lying = Quaternion.AngleAxis(90f, Vector3.right) * spin; // its long axis (upright in spin) laid level
                next.Add(new Shown
                {
                    Piece = piece, Shape = p.Shape, Color = p.Color, Start = p.Start,
                    Pos = new Vector3(0f, 0.9f + 0.15f * dropped++ + half.y, 0f),
                    Spin = spin, Centre = box.center, Half = half,
                    Lying = lying, LyingHalf = Shredder.HalfReach(lying, box.size),
                });
            }
            for (int i = 0; i < m_Shown.Count; i++)
            {
                if (keep[i]) continue;
                var gone = m_Shown[i];
                if (gone.Taken)
                {
                    // torn up: a burst of fragments and a gulp
                    if (Chips != null)
                    {
                        var emit = new ParticleSystem.EmitParams();
                        for (int k = 0; k < 18; k++) { emit.startColor = Vary(ChipColour); emit.startSize = 0.035f + 0.005f * (k % 9); Chips.Emit(emit, 1); }
                    }
                    Sfx.At(Sfx.Bank?.FuelGulp, Mouth.position, 0.8f, Sfx.Group.Items);
                }
                Recycle(gone.Piece);
            }
            m_Shown.Clear();
            m_Shown.AddRange(next);
        }

        /// <summary>
        /// The box of what a piece shows, in its own axes (the meshes of its model that are drawn).
        /// The shredder feeds a thing by it (<see cref="Shredder.FeedTurn"/>).
        /// </summary>
        static Bounds LocalBox(CargoPiece piece)
        {
            var toPiece = piece.transform.worldToLocalMatrix;
            bool any = false;
            var box = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            foreach (var f in piece.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.gameObject.activeInHierarchy || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || r.forceRenderingOff) continue;
                var m = toPiece * f.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                    else box.Encapsulate(p);
                }
            }
            return box;
        }

        CargoPiece Take()
        {
            var p = m_Spare.Count > 0 ? m_Spare.Pop() : Instantiate(PiecePrefab, transform);
            p.gameObject.SetActive(true);
            p.transform.localScale = Vector3.one; // at its own size
            foreach (var c in p.GetComponentsInChildren<Collider>(true)) c.enabled = false; // only to look at: not picked up from the hopper
            return p;
        }

        void Recycle(CargoPiece p)
        {
            p.gameObject.SetActive(false);
            m_Spare.Push(p);
        }
    }
}
