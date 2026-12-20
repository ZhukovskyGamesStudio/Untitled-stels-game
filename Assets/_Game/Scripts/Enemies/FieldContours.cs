using System.Collections.Generic;
using Stealth.Level;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What the detectors near the camera sense, drawn over the view on every peer (on the level's root; the user 2026-12-17/18):
    /// a camera's or a seeing robot's view in blue, a motion sensor's in violet, a thumper's smothering circle on the floor in
    /// yellow — a barely seen tint on every surface inside the field, with no line round it. The ceiling vacuum's wedge is its light
    /// itself: a red strip, plain to see.
    /// The drawing is the full-screen pass <c>Art/Shaders/FieldContour.shader</c> (<see cref="FieldShape"/>); this feeds it the
    /// nearest <see cref="MaxFields"/> fields every frame: their pose now, and for each a small map of what its lens sees
    /// along a grid of rays (a cone) or a ring of flat rays (a floor field). Aiming the rays, casting them and writing the maps is
    /// done by the worker threads, the maps are read the next frame: the main thread only gathers the fields and looks at the
    /// rays a body stopped — up to 9,216 rays a frame, so nothing here may ask the engine anything per ray (until
    /// 2026-12-20 each ray asked every door leaf near it for its transform: 57 ms of a frame). A thumper also gets rings
    /// drawn in to it.
    /// </summary>
    public class FieldContours : MonoBehaviour
    {
        /// <summary>At most this many fields at once (the shader's arrays).</summary>
        public const int MaxFields = 16;

        /// <summary>A cone's map is Res × Res rays; a floor field's ring and a wedge's fan 2 × Res.</summary>
        public const int Res = 24;

        const int Stride = Res * Res;

        /// <summary>Only the fields this close to the camera are drawn, metres; a storey away — none.</summary>
        const float Near = 30f, Storey = 2.6f;

        /// <summary>
        /// Dim and see-through (the user 2026-12-18: «too bright»; 2026-12-19: some seven times dimmer still, and no contour): the
        /// tint's alpha over what is behind it, and the colour's dim. Measured on the screen: Tools/field_shots.sh.
        /// </summary>
        const float FillAlpha = 0.0095f, Dim = 0.8f;

        /// <summary>A wedge is a light, not a hint: how much of what it falls on it covers, and how bright it is (with <see cref="Dim"/>; past some 0.5 the tonemapper turns red orange).</summary>
        const float WedgeAlpha = 0.7f, WedgeGlow = 0.45f;

        /// <summary>A floor field's rays run this high over the feet: over the skirting, under a desk's top.</summary>
        const float RayHeight = 0.35f;

        /// <summary>Seconds between two rings drawn into a thumper.</summary>
        const float RingEvery = 1.1f;

        struct Slot
        {
            public Detector Detector;
            public FieldView Cast;      // its pose when its map was cast
            public bool Casting, Ready;
            public int Fan;             // its place among the last batch's fans
            public bool Seen;           // still among the nearest this frame
        }

        /// <summary>One field's rays in the batch: where they and its map lie in the shared arrays.</summary>
        struct Fan
        {
            public FieldView View;
            public int First, Count, Map;
        }

        /// <summary>The fans' rays (a fan a step).</summary>
        struct Aim : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Fan> Fans;
            public QueryParameters Query;
            public PhysicsScene Scene;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<RaycastCommand> Commands;

            public void Execute(int n)
            {
                var fan = Fans[n];
                var f = fan.View;
                var from = f.Kind == FieldKind.Floor ? f.From + Vector3.up * RayHeight : f.From;
                var axis = f.Forward.normalized;
                float tan = FieldShape.TanHalf(f);
                for (int i = 0; i < fan.Count; i++)
                {
                    var dir = f.Kind switch
                    {
                        FieldKind.Cone => FieldShape.ConeCell(axis, tan, Res, i % Res, i / Res),
                        FieldKind.Wedge => FieldShape.WedgeCell(f.Forward, f.Angle * 0.5f, Res * 2, i),
                        _ => FieldShape.FloorCell(Res * 2, i),
                    };
                    Commands[fan.First + i] = new RaycastCommand(Scene, from, dir, Query, f.Range);
                }
            }
        }

        /// <summary>The maps of what the rays met (a fan a step). A body counts as a wall here: the main thread looks past it after.</summary>
        struct Meet : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Fan> Fans;
            [ReadOnly] public NativeArray<RaycastCommand> Commands;
            [ReadOnly] public NativeArray<RaycastHit> Hits;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<Vector4> Maps;

            public void Execute(int n)
            {
                var fan = Fans[n];
                for (int i = 0; i < fan.Count; i++)
                {
                    var hit = Hits[fan.First + i];
                    bool met = hit.colliderEntityId != default;
                    Maps[fan.Map + i] = Cell(fan.View.Kind, Commands[fan.First + i], met ? hit.distance : fan.View.Range, met ? hit.normal : Vector3.zero);
                }
            }
        }

        /// <summary>A map's cell: a ray that went <paramref name="length"/> and met a surface (no <paramref name="normal"/>: only the length is known).</summary>
        static Vector4 Cell(FieldKind kind, in RaycastCommand ray, float length, Vector3 normal) =>
            kind == FieldKind.Floor ? new Vector4(0f, 0f, 0f, length) : FieldShape.Met(ray.direction, length, normal);

        readonly Slot[] m_Slots = new Slot[MaxFields];
        readonly List<(Detector d, FieldView f, float far)> m_Near = new();
        readonly Dictionary<EntityId, bool> m_Bodies = new();
        readonly Dictionary<Detector, float> m_NextRing = new();
        readonly Plane[] m_Frustum = new Plane[6];
        readonly Vector4[] m_Pos = new Vector4[MaxFields], m_Dir = new Vector4[MaxFields], m_Color = new Vector4[MaxFields],
            m_MapPos = new Vector4[MaxFields], m_MapDir = new Vector4[MaxFields];
        NativeArray<RaycastCommand> m_Commands;
        NativeArray<RaycastHit> m_Hits;
        NativeArray<Vector4> m_Maps;
        NativeArray<Fan> m_Fans;
        JobHandle m_Job;
        bool m_Pending;
        GraphicsBuffer m_Buffer;

        static readonly int CountId = Shader.PropertyToID("_FieldCount"), PosId = Shader.PropertyToID("_FieldPos"),
            DirId = Shader.PropertyToID("_FieldDir"), ColorId = Shader.PropertyToID("_FieldColor"),
            MapPosId = Shader.PropertyToID("_FieldMapPos"), MapDirId = Shader.PropertyToID("_FieldMapDir"),
            LookId = Shader.PropertyToID("_FieldLook"), MapsId = Shader.PropertyToID("_FieldMaps");

        void OnEnable()
        {
            m_Commands = new NativeArray<RaycastCommand>(MaxFields * Stride, Allocator.Persistent);
            m_Hits = new NativeArray<RaycastHit>(MaxFields * Stride, Allocator.Persistent);
            m_Maps = new NativeArray<Vector4>(MaxFields * Stride, Allocator.Persistent);
            m_Fans = new NativeArray<Fan>(MaxFields, Allocator.Persistent);
            m_Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_Maps.Length, sizeof(float) * 4) { name = "FieldMaps" };
            Shader.SetGlobalBuffer(MapsId, m_Buffer);
            Shader.SetGlobalFloat(CountId, 0f);
        }

        void OnDisable()
        {
            m_Job.Complete();
            m_Pending = false;
            Shader.SetGlobalFloat(CountId, 0f);
            if (m_Commands.IsCreated) m_Commands.Dispose();
            if (m_Hits.IsCreated) m_Hits.Dispose();
            if (m_Maps.IsCreated) m_Maps.Dispose();
            if (m_Fans.IsCreated) m_Fans.Dispose();
            m_Buffer?.Dispose();
            m_Buffer = null;
            for (int i = 0; i < MaxFields; i++) m_Slots[i] = default;
        }

        void LateUpdate()
        {
            ReadCast();
            var cam = SceneQuery.ViewCamera();
            if (cam == null) { Shader.SetGlobalFloat(CountId, 0f); return; }
            var eyes = cam.transform.position;
            GatherNear(eyes);
            AssignSlots();
            Publish(cam);
            Cast();
            Rings();
        }

        /// <summary>The fields near the camera, the nearest first, at most <see cref="MaxFields"/>.</summary>
        void GatherNear(Vector3 eyes)
        {
            m_Near.Clear();
            foreach (var d in Detector.All)
            {
                if (d == null || !d.Field(out var f)) continue;
                if (Mathf.Abs(f.From.y - eyes.y) > Storey + 1.6f) continue;
                float far = (f.From - eyes).sqrMagnitude;
                if (far > Near * Near) continue;
                m_Near.Add((d, f, far));
            }
            // (a wedge is the trap itself, not a hint at one: never left out for a nearer zone)
            m_Near.Sort((a, b) => a.f.Kind == b.f.Kind || a.f.Kind != FieldKind.Wedge && b.f.Kind != FieldKind.Wedge ? a.far.CompareTo(b.far) : a.f.Kind == FieldKind.Wedge ? -1 : 1);
            if (m_Near.Count > MaxFields) m_Near.RemoveRange(MaxFields, m_Near.Count - MaxFields);
        }

        /// <summary>A field keeps its slot (and its map) while it stays near; a new one takes a free slot.</summary>
        void AssignSlots()
        {
            for (int s = 0; s < MaxFields; s++) m_Slots[s].Seen = false;
            foreach (var (d, _, _) in m_Near)
            {
                int s = SlotOf(d);
                if (s < 0)
                {
                    s = SlotOf(null);
                    if (s < 0) continue;
                    m_Slots[s] = new Slot { Detector = d };
                }
                m_Slots[s].Seen = true;
            }
            for (int s = 0; s < MaxFields; s++)
                if (!m_Slots[s].Seen && m_Slots[s].Detector != null) m_Slots[s] = default;
        }

        int SlotOf(Detector d)
        {
            for (int s = 0; s < MaxFields; s++) if (m_Slots[s].Detector == d) return s;
            return -1;
        }

        /// <summary>
        /// The shader's arrays: every near field whose map is ready, its pose now and its map's. Only those that may be in the
        /// picture: every pixel of the screen asks every field given.
        /// </summary>
        void Publish(Camera cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, m_Frustum);
            // (the same on the screen whatever the eye is used to: a dark room's picture is brightened by up to 1.8 stops, and the
            // zone with it was 3.5 times as bright there as in a lit one)
            Shader.SetGlobalVector(LookId, new Vector4(FillAlpha, Dim * Mathf.Pow(2f, -VisualStyles.EyeLift), WedgeAlpha, Res));
            int n = 0;
            foreach (var (d, f, _) in m_Near)
            {
                int s = SlotOf(d);
                if (s < 0 || !m_Slots[s].Ready) continue;
                FieldShape.Ball(f, out var middle, out float radius);
                if (!GeometryUtility.TestPlanesAABB(m_Frustum, new Bounds(middle, Vector3.one * (radius * 2f + 1f)))) continue; // (and half a metre for the soft edge)
                var c = m_Slots[s].Cast;
                bool wedge = f.Kind == FieldKind.Wedge;
                float glow = wedge ? WedgeGlow : 1f;
                m_Pos[n] = new Vector4(f.From.x, f.From.y, f.From.z, f.Range);
                m_Dir[n] = new Vector4(f.Forward.x, f.Forward.y, f.Forward.z, f.Angle * 0.5f * Mathf.Deg2Rad);
                m_Color[n] = new Vector4(f.Color.r * glow, f.Color.g * glow, f.Color.b * glow, (float)f.Kind);
                m_MapPos[n] = new Vector4(c.From.x, c.From.y, c.From.z, wedge ? f.Thin : FieldShape.TanHalf(c));
                m_MapDir[n] = new Vector4(c.Forward.x, c.Forward.y, c.Forward.z, s * Stride);
                n++;
            }
            if (n > 0)
            {
                Shader.SetGlobalVectorArray(PosId, m_Pos);
                Shader.SetGlobalVectorArray(DirId, m_Dir);
                Shader.SetGlobalVectorArray(ColorId, m_Color);
                Shader.SetGlobalVectorArray(MapPosId, m_MapPos);
                Shader.SetGlobalVectorArray(MapDirId, m_MapDir);
            }
            Shader.SetGlobalFloat(CountId, n);
        }

        /// <summary>One batch of rays for every near field's map, from its pose now; read the next frame.</summary>
        void Cast()
        {
            int rays = 0, fans = 0;
            foreach (var (d, f, _) in m_Near)
            {
                int s = SlotOf(d);
                if (s < 0) continue;
                var fan = new Fan { View = f, First = rays, Count = f.Kind == FieldKind.Cone ? Stride : Res * 2, Map = s * Stride };
                rays += fan.Count;
                m_Slots[s].Cast = f;
                m_Slots[s].Casting = true;
                m_Slots[s].Fan = fans;
                m_Fans[fans++] = fan;
            }
            if (rays == 0) return;
            var commands = m_Commands.GetSubArray(0, rays);
            var hits = m_Hits.GetSubArray(0, rays);
            var aim = new Aim
            {
                Fans = m_Fans, Commands = m_Commands, Scene = Physics.defaultPhysicsScene,
                Query = new QueryParameters(Perception.SightMask, false, QueryTriggerInteraction.Ignore, false),
            }.Schedule(fans, 1);
            var cast = RaycastCommand.ScheduleBatch(commands, hits, 32, aim);
            m_Job = new Meet { Fans = m_Fans, Commands = m_Commands, Hits = m_Hits, Maps = m_Maps }.Schedule(fans, 1, cast);
            JobHandle.ScheduleBatchedJobs();
            m_Pending = true;
        }

        /// <summary>The last batch's maps go to the shader: a body (a player, a robot) does not stop a field — its rays are cast again past it.</summary>
        void ReadCast()
        {
            if (!m_Pending) return;
            m_Job.Complete();
            m_Pending = false;
            for (int s = 0; s < MaxFields; s++)
            {
                ref var slot = ref m_Slots[s];
                if (!slot.Casting) continue;
                slot.Casting = false;
                if (slot.Detector == null) continue;
                var fan = m_Fans[slot.Fan];
                var self = slot.Detector.transform;
                for (int i = 0; i < fan.Count; i++)
                {
                    var hit = m_Hits[fan.First + i];
                    if (hit.colliderEntityId == default || !ClassifyBody(hit)) continue;
                    var ray = m_Commands[fan.First + i];
                    m_Maps[fan.Map + i] = Cell(fan.View.Kind, ray, Perception.BeamLength(ray.from, ray.direction, fan.View.Range, self), Vector3.zero);
                }
                m_Buffer.SetData(m_Maps, fan.Map, fan.Map, fan.Count);
                slot.Ready = true;
            }
        }

        /// <summary>A player's or a detector's collider; asked of the engine once, then known by its id.</summary>
        bool ClassifyBody(in RaycastHit hit)
        {
            var id = hit.colliderEntityId;
            if (m_Bodies.TryGetValue(id, out bool body)) return body;
            if (m_Bodies.Count > 4096) m_Bodies.Clear();
            var c = hit.collider;
            body = c != null && (c.GetComponentInParent<IIntruder>() != null || c.GetComponentInParent<Detector>() != null);
            m_Bodies[id] = body;
            return body;
        }

        /// <summary>Rings from a thumper's field's edge drawn in to it: it pulls the sound in.</summary>
        void Rings()
        {
            float now = Time.time;
            foreach (var (d, f, _) in m_Near)
            {
                if (f.Kind != FieldKind.Floor || d is not RobotController robot || robot.StompRipplePrefab == null) continue;
                if (m_NextRing.TryGetValue(d, out float next) && now < next) continue;
                m_NextRing[d] = now + RingEvery;
                var ring = Instantiate(robot.StompRipplePrefab, robot.transform.position, Quaternion.identity);
                ring.StartRadius = f.Range;
                ring.EndRadius = 0.35f;
                ring.Duration = 1.3f;
                ring.Width = 0.07f;
                ring.Follow = robot.transform; // (the play of 2026-12-18: the rings met where it had stood, not where it is)
            }
            if (m_NextRing.Count > 64) m_NextRing.Clear();
        }
    }
}
