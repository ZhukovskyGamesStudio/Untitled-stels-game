using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The bunker's solved bounced light (<see cref="RoomRadiosity"/> over <see cref="CampLightPlan"/>, as the houses have it
    /// by <see cref="RoomGIField"/>): each room under its own lamps, and what comes in from the rooms beyond its openings.
    /// Nothing is switched down there: the light is solved once for the camp as it stands and again when a stage or a
    /// station changes. While the eye is in the bunker the shaders read this light (<see cref="RoomLightView.Below"/>), and
    /// its lights with no shadow map are shut in by its walls, its lamps throw the contact shadows, and each room's gloss
    /// and metal mirror a picture of it taken in that light (as <see cref="RoomProbe"/> does in a house). Picture only; owned and ticked by <see cref="SewerLocation"/>.
    /// </summary>
    public sealed class CampLight : IDisposable
    {
        /// <summary>How often light goes round between the rooms: into the next one, the one after it and back.</summary>
        const int Rounds = 3;
        /// <summary>The eye this far (metres) up, down or sideways past the building is not in it or before its gates.</summary>
        const float Above = 12f, Around = 60f; // (the gates are out of the fog's reach by then)

        static readonly RoomRadiosity.Lamp[] NoLamps = Array.Empty<RoomRadiosity.Lamp>();

        readonly CampPlan m_Camp;
        readonly Vector3 m_Corner; // (the plan's corner in the world)
        LightGrid m_Grid;          // what the shown map was solved on …
        RoomLightMap m_Map;
        Task<uint[]> m_Task;       // … and the solve running, on the next one
        LightGrid m_Next;
        System.Diagnostics.Stopwatch m_Watch;
        long m_ReadMs;             // (of that, on the main thread)
        readonly List<(Vector3 at, float light)> m_Lamps = new(), m_NextLamps = new(); // the hanging lamps, for the contact shadows (world)
        readonly ReflectionProbe[] m_Probes; // a room's picture each (null: the kit has none)
        int m_Take = int.MaxValue;           // the next room's to take; past the last, none is due
        int m_Taking = -1;                   // the one being taken (the engine's render id)
        float m_TakenBy;                     // … and when it is given up (the loading screen waits for them)
        const float TakeWithin = 2f;
        bool m_AllTaken;                     // every room has had its picture once: the next ones a face a frame, not to be felt
        float m_TakenBright, m_SteadyAt;     // the lamps' strength the pictures are of, and since when it has kept still
        const float SteadyFor = 0.3f, BrightSlack = 0.03f;
        readonly List<Light> m_Shadowed = new(), m_NextShadowed = new(); // the camp's lights with shadow maps: none is drawn for a picture
        readonly List<(Light light, LightShadows shadows, int mask)> m_Muted = new();
        UnityEngine.Rendering.Universal.ScriptableRendererFeature m_Ssao;

        /// <summary>Nothing is being worked out: the camp's light is there to show (or none can be: no graphics device, a failed solve), its rooms' reflections too while the eye is in it.</summary>
        public bool Ready => m_Task == null && !(m_Take < m_Probes.Length && m_Map != null && RoomLightView.Below == m_Map && Pictures);

        /// <summary>Whether the rooms' pictures can be taken now: there are any, and no house stands (its LightBudget sets every probe's camera up its own way).</summary>
        static bool Pictures => RoomProbeField.Strength > 0f && !Stealth.Game.DevFlags.NoRoomProbes && ActiveLevel.Layout == null;

        /// <summary>
        /// <paramref name="origin"/>: the sewer's own origin in the world (it stands unturned); <paramref name="probe"/>: a
        /// room's reflection probe (null: the rooms have none), one put in every room under <paramref name="parent"/>.
        /// </summary>
        public CampLight(CampPlan camp, Vector3 origin, ReflectionProbe probe = null, Transform parent = null)
        {
            m_Camp = camp;
            m_Corner = origin - CampLightPlan.InPlan(camp, Vector3.zero);
            m_Probes = new ReflectionProbe[probe != null ? CampLightPlan.Rooms : 0];
            for (int r = 0; r < m_Probes.Length; r++)
            {
                var (eye, centre, size) = CampLightPlan.ProbeOf((CampRoom)r);
                var p = m_Probes[r] = UnityEngine.Object.Instantiate(probe, parent);
                p.name = $"CampProbe{(CampRoom)r}";
                p.transform.position = m_Corner + eye;
                p.center = centre - eye;
                p.size = size;
                p.farClipPlane = RoomProbes.Sight(eye, centre, size);
                p.enabled = false; // (no picture yet)
            }
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        /// <summary>
        /// The camp stands as it will now: reads what its surfaces and furniture are made of and its lights (main thread) and
        /// solves them off it. <paramref name="pieces"/>: every piece's object, by its place in <see cref="CampPlan.Pieces"/>
        /// (null: not built); <paramref name="things"/>: what else stands in the rooms (stations, beds, the terminal, the board).
        /// </summary>
        public void Solve(int stage, IReadOnlyList<GameObject> pieces, IEnumerable<GameObject> things)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            m_Watch = System.Diagnostics.Stopwatch.StartNew();
            Physics.SyncTransforms(); // (just put there or turned on)
            var grid = CampLightPlan.Grid(CampLightPlan.Make(m_Camp, stage));
            var boxes = new FurnitureBoxes(grid, m_Corner);
            boxes.Begin();
            var lamps = new List<RoomRadiosity.Lamp>[CampLightPlan.Rooms];
            for (int r = 0; r < lamps.Length; r++) lamps[r] = new List<RoomRadiosity.Lamp>();
            m_NextLamps.Clear();
            m_NextShadowed.Clear();
            // the shell's colours: a colour a piece, floors and ceilings by their room
            var paint = new Vector3?[m_Camp.Pieces.Count];
            var floor = new Vector3?[CampLightPlan.Rooms];
            var ceiling = new Vector3?[CampLightPlan.Rooms];
            for (int i = 0; i < pieces.Count; i++)
            {
                var go = pieces[i];
                if (go == null || !go.activeInHierarchy) continue;
                LampsOf(go, grid, lamps);
                var piece = m_Camp.Pieces[i];
                if (piece.Kind is CampPieceKind.Floor or CampPieceKind.Ceiling)
                {
                    int room = RoomOf(grid, CampLightPlan.InPlan(m_Camp, piece.At));
                    if (room >= 0 && room < CampLightPlan.Rooms) (piece.Kind == CampPieceKind.Floor ? floor : ceiling)[room] = RoomGIField.PaintOf(go);
                }
                else if (CampPlan.IsWall(piece.Kind) || piece.Kind is CampPieceKind.OuterWall or CampPieceKind.BlastGate) paint[i] = RoomGIField.PaintOf(go);
                else boxes.Meet(go.GetComponentsInChildren<Collider>(), () => RoomGIField.PaintOf(go));
            }
            foreach (var thing in things)
            {
                if (thing == null || !thing.activeInHierarchy) continue;
                LampsOf(thing, grid, lamps);
                boxes.Meet(thing.GetComponentsInChildren<Collider>(), () => RoomGIField.PaintOf(thing));
            }
            boxes.Settle();
            Vector3? Finish(Vector3 p, Vector3 n)
            {
                if (Mathf.Abs(n.y) > 0.5f)
                {
                    int room = RoomOf(grid, p);
                    return room >= 0 && room < CampLightPlan.Rooms ? (n.y > 0f ? floor : ceiling)[room] : null;
                }
                int wall = CampLightPlan.WallPiece(m_Camp, stage, p);
                return wall >= 0 ? paint[wall] : null;
            }
            var rooms = RoomRadiosity.Build(grid, CampLightPlan.Rooms, new RoomRadiosity.Surfaces { Finish = Finish, Bottom = boxes.Bottom, Top = boxes.Top, Albedo = boxes.Albedo });
            m_Next = grid;
            m_ReadMs = m_Watch.ElapsedMilliseconds;
            m_Task = Task.Run(() => Light(grid, rooms, lamps)); // (one still running ends into its own arrays, which nobody reads)
        }

        /// <summary>
        /// Every room under its lamps and what the rooms beyond its passages send in, gone round <see cref="Rounds"/> times
        /// (pure): the probes as the shader has them — twice, the second time for a surface that walks a house's fixtures
        /// itself: there are none here.
        /// </summary>
        internal static uint[] Light(LightGrid grid, RoomRadiosity.Room[] rooms, IReadOnlyList<IReadOnlyList<RoomRadiosity.Lamp>> lamps)
        {
            int half = grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes;
            var probes = new uint[2 * half];
            var through = new Vector3[rooms.Length][];
            for (int r = 0; r < rooms.Length; r++) through[r] = new Vector3[rooms[r].LinkCount];
            for (int round = 0; round < Rounds; round++)
            {
                var from = through;
                var next = new Vector3[rooms.Length][];
                Parallel.For(0, rooms.Length, BackgroundCores.Options, r =>
                {
                    var room = rooms[r];
                    var incoming = new Vector3[room.LinkCount];
                    for (int k = 0; k < incoming.Length; k++)
                    {
                        var (other, theirs) = room.LinkTo(k);
                        if (other >= 0 && theirs >= 0) incoming[k] = from[other][theirs] * room.LinkShare(k);
                    }
                    next[r] = new Vector3[room.LinkCount];
                    room.Solve(lamps[r] ?? NoLamps, incoming, probes, next[r]);
                });
                through = next;
            }
            Array.Copy(probes, 0, probes, half, half);
            return probes;
        }

        static int RoomOf(LightGrid grid, Vector3 inPlan) => grid.RoomAt(0, Mathf.FloorToInt(inPlan.x / HousePlan.Res), Mathf.FloorToInt(inPlan.z / HousePlan.Res));

        /// <summary>A piece's burning lights, each in the room it hangs in, as strong as the game set them (the style's scale comes when the light is shown).</summary>
        void LampsOf(GameObject go, LightGrid grid, List<RoomRadiosity.Lamp>[] lamps)
        {
            foreach (var light in go.GetComponentsInChildren<Light>())
            {
                if (light.type is not (LightType.Spot or LightType.Point)) continue;
                var at = light.transform.position - m_Corner;
                int room = RoomOf(grid, at);
                if (room < 0 || room >= lamps.Length) continue; // (over the gates, out in the bay)
                var colour = light.color.linear * LightSource.IntensityOf(light);
                bool spot = light.type == LightType.Spot;
                if (light.shadows != LightShadows.None) m_NextShadowed.Add(light);
                if (spot && light.shadows != LightShadows.None) m_NextLamps.Add((light.transform.position, 0.2126f * colour.r + 0.7152f * colour.g + 0.0722f * colour.b));
                lamps[room].Add(new RoomRadiosity.Lamp
                {
                    Position = at, Color = new Vector3(colour.r, colour.g, colour.b), Range = light.range,
                    Outer = spot ? light.spotAngle : 0f, Inner = spot ? light.innerSpotAngle : 0f, Aim = spot ? light.transform.forward : Vector3.zero,
                });
            }
        }

        /// <summary>Takes a finished solve, and hands the shaders this light while the eye is in the bunker.</summary>
        public void Tick(Vector3? eye)
        {
            if (m_Task != null && m_Task.IsCompleted)
            {
                var done = m_Task;
                m_Task = null;
                if (done.IsFaulted) Debug.LogException(done.Exception);
                else Take(done.Result);
            }
            if (m_Map == null) return;
            bool inside = eye is { } at && Within(at);
            // (the lamps as the style shows them down here: one number over the whole light)
            float bright = RoomRadiosity.MaxLevel * LightSource.VisualScale;
            bool shown = RoomLightView.Below == m_Map;
            if (inside != shown || (inside && m_Map.Layers.w != bright))
            {
                if (m_Map.Layers.w != bright) m_SteadyAt = Time.realtimeSinceStartup + SteadyFor; // (the style eases them in on the way down)
                m_Map.Layers.w = bright;
                RoomLightView.Below = inside ? m_Map : null;
                ContactShadows.Below = inside ? m_Lamps : null;
            }
            if (!inside) return;
            ContactShadows.Tick(eye.Value); // (no house's budget ticks them while none stands)
            TakePictures();
        }

        /// <summary>The rooms' reflections after a new light: a room's whole picture at a time, the next once the engine is done with it.</summary>
        void TakePictures()
        {
            // (the engine takes a probe's strength for a colour's)
            float strength = Stealth.Game.DevFlags.NoRoomProbes ? 0f : Mathf.LinearToGammaSpace(Mathf.Max(0f, RoomProbeField.Strength));
            foreach (var p in m_Probes)
                if (Mathf.Abs(p.intensity - strength) > 0.01f) p.intensity = strength;
            if (!Pictures || Time.realtimeSinceStartup < m_SteadyAt) return;
            // (taken in lamps of another strength than the style shows them at now)
            if (Mathf.Abs(m_Map.Layers.w - m_TakenBright) > BrightSlack * m_Map.Layers.w)
            {
                m_TakenBright = m_Map.Layers.w;
                m_Take = 0;
                m_Taking = -1;
            }
            if (m_Take >= m_Probes.Length) return;
            if (m_Taking >= 0 && !m_Probes[m_Take].IsFinishedRendering(m_Taking) && Time.realtimeSinceStartup < m_TakenBy) return;
            if (m_Taking >= 0)
            {
                m_Taking = -1;
                if (++m_Take >= m_Probes.Length)
                {
                    m_Take = int.MaxValue;
                    m_AllTaken = true;
                    Debug.Log($"[CampLight] the bunker's {m_Probes.Length} rooms' reflections taken");
                    return;
                }
            }
            var next = m_Probes[m_Take];
            next.enabled = true;
            next.timeSlicingMode = m_AllTaken ? ReflectionProbeTimeSlicingMode.IndividualFaces : ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            m_Taking = next.RenderProbe();
            m_TakenBy = Time.realtimeSinceStartup + TakeWithin;
        }

        /// <summary>
        /// A room's picture as a house's is taken (LightBudget.BeforeCamera): no shadow maps (the walls hold the lights by
        /// themselves), no ambient occlusion, and not what the players carry or see by: the picture stays when they have gone.
        /// </summary>
        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (m_Muted.Count > 0 || m_Ssao != null) Unmute(); // (one that broke off in the middle)
            if (m_Taking < 0 || camera.cameraType != CameraType.Reflection || ActiveLevel.Layout != null) return;
            foreach (var light in m_Shadowed) Mute(light, false);
            foreach (var player in Stealth.Player.PlayerController.All)
            {
                if (player == null) continue;
                Mute(player.EyeGlow, true);
                Mute(player.Flashlight, true);
            }
            var ssao = LightBudget.Ssao();
            if (ssao == null || !ssao.isActive) return;
            ssao.SetActive(false);
            m_Ssao = ssao;
        }

        void Mute(Light light, bool whole)
        {
            if (light == null) return;
            m_Muted.Add((light, light.shadows, light.cullingMask));
            light.shadows = LightShadows.None;
            if (whole) light.cullingMask = 0;
        }

        void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType == CameraType.Reflection) Unmute();
        }

        void Unmute()
        {
            foreach (var (light, shadows, mask) in m_Muted)
                if (light != null)
                {
                    light.shadows = shadows;
                    light.cullingMask = mask;
                }
            m_Muted.Clear();
            if (m_Ssao != null) m_Ssao.SetActive(true);
            m_Ssao = null;
        }

        bool Within(Vector3 eye)
        {
            var p = eye - m_Corner;
            return p.y > -Above && p.y < Above && p.x > -Around && p.z > -Around
                && p.x < m_Grid.NX * HousePlan.Res + Around && p.z < m_Grid.NZ * HousePlan.Res + Around;
        }

        void Take(uint[] probes)
        {
            Drop();
            m_Grid = m_Next;
            m_Lamps.Clear();
            m_Lamps.AddRange(m_NextLamps);
            m_Shadowed.Clear();
            m_Shadowed.AddRange(m_NextShadowed);
            m_Take = 0;
            m_Taking = -1;
            GraphicsBuffer Buffer(string name, uint[] data)
            {
                var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, data.Length, sizeof(uint)) { name = name };
                b.SetData(data);
                return b;
            }
            var h = RoomRadiosity.HeightsOf(m_Grid.WallHeight);
            m_Map = new RoomLightMap
            {
                Cells = Buffer("CampCells", m_Grid.Cells),
                Probes = Buffer("CampGI", probes),
                Direct = Buffer("CampGIDirect", new uint[probes.Length / 2]), // (no fixture of a house's list hangs here)
                Grid = new Vector4(m_Grid.NX, m_Grid.NZ, m_Grid.Floors, 1f / HousePlan.Res),
                Heights = new Vector4(LevelMetrics.FloorHeight, m_Grid.WallHeight + 0.05f, LightGrid.NormalOffset, 0f),
                Origin = new Vector4(m_Corner.x, m_Corner.z, m_Corner.y, 0f),
                Layers = new Vector4(h[0], h[1], h[2], RoomRadiosity.MaxLevel),
                WallRange = CampLightPlan.LampRange, PointFrom = CampLightPlan.PointFrom,
            };
            Debug.Log($"[CampLight] the bunker's light solved in {m_Watch.ElapsedMilliseconds} ms ({m_ReadMs} ms of it reading the rooms, on the main thread)");
        }

        void Drop()
        {
            if (m_Map == null) return;
            if (RoomLightView.Below == m_Map)
            {
                RoomLightView.Below = null;
                ContactShadows.Below = null;
            }
            m_Map.Cells.Dispose();
            m_Map.Probes.Dispose();
            m_Map.Direct.Dispose();
            m_Map = null;
        }

        public void Dispose()
        {
            m_Task = null;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            Unmute();
            Drop();
            foreach (var p in m_Probes)
            {
                if (p == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(p.gameObject);
                else UnityEngine.Object.DestroyImmediate(p.gameObject); // (the editor's pictures of the bunker)
            }
        }
    }
}
