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
    /// its lights with no shadow map are shut in by its walls. Picture only; owned and ticked by <see cref="SewerLocation"/>.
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

        /// <summary>Nothing is being worked out: the camp's light is there to show (or none can be: no graphics device, a failed solve).</summary>
        public bool Ready => m_Task == null;

        /// <summary><paramref name="origin"/>: the sewer's own origin in the world (it stands unturned).</summary>
        public CampLight(CampPlan camp, Vector3 origin)
        {
            m_Camp = camp;
            m_Corner = origin - CampLightPlan.InPlan(camp, Vector3.zero);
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
                Parallel.For(0, rooms.Length, r =>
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
            if (inside == shown && (!inside || m_Map.Layers.w == bright)) return;
            m_Map.Layers.w = bright;
            if (inside) RoomLightView.Below = m_Map;
            else RoomLightView.Below = null;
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
            if (RoomLightView.Below == m_Map) RoomLightView.Below = null;
            m_Map.Cells.Dispose();
            m_Map.Probes.Dispose();
            m_Map.Direct.Dispose();
            m_Map = null;
        }

        public void Dispose()
        {
            m_Task = null;
            Drop();
        }
    }
}
