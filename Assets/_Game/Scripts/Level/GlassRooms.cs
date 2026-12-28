#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// How far each room probe sees, every way, for the glass that mirrors its picture (<see cref="GlassMarch"/>,
    /// Art/Shaders/Glass.hlsl): found by the baked lamp shadows' rays (<see cref="LampBaker"/>) once a house, a few probes a
    /// frame after its maps are whole, and a table of which probe a plan cell's glass reads. Without the bake the
    /// glass lays the picture on the room's box, as before.
    /// </summary>
    public static class GlassRooms
    {
        /// <summary>Points along a probe's square of ways (its octahedron laid flat); probes a frame.</summary>
        public const int Side = 256;
        const int AFrame = 2;

        static readonly int MapsId = Shader.PropertyToID("_GlassMaps"), DepthId = Shader.PropertyToID("_GlassDepth"), CellsId = Shader.PropertyToID("_GlassCells"),
            EyesId = Shader.PropertyToID("_GlassEyes"), PlanId = Shader.PropertyToID("_GlassPlan"), OriginId = Shader.PropertyToID("_GlassOrigin");

        static readonly List<RoomProbe> s_Probes = new();
        static RenderTexture s_Depth;
        static Texture3D s_Cells;
        static Texture2D s_Eyes;
        static int s_Next = -1;

        /// <summary>The standing house's probes are measured and the glass reads them.</summary>
        public static bool Ready { get; private set; }

        /// <summary>The standing house's probes are still being measured.</summary>
        internal static bool Busy => s_Next >= 0;

        /// <summary>The house's maps are whole: its probes are measured from now on.</summary>
        internal static void Begin(LightGrid plan, Vector2 origin, Transform root)
        {
            Release();
            foreach (var p in RoomProbe.All)
                if (p != null && p.Room >= 0 && p.transform.IsChildOf(root)) s_Probes.Add(p);
            int n = s_Probes.Count;
            if (n == 0) return;
            s_Depth = new RenderTexture(Side, Side, 0, GraphicsFormat.R16_SFloat)
            {
                name = "Glass depth", dimension = TextureDimension.Tex3D, volumeDepth = n, enableRandomWrite = true, useMipMap = false,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            s_Depth.Create();
            s_Eyes = new Texture2D(n, 3, TextureFormat.RGBAFloat, false, true) { name = "Glass eyes", filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            var boxes = new List<(int room, Bounds box)>();
            // (a corridor or an L has several probes, their boxes cut in the open air: a mirrored ray goes on to the room's own walls)
            var rooms = new Dictionary<int, Bounds>();
            foreach (var p in s_Probes)
            {
                var whole = p.Box;
                if (rooms.TryGetValue(p.Room, out var had)) whole.Encapsulate(had);
                rooms[p.Room] = whole;
            }
            for (int i = 0; i < n; i++)
            {
                var p = s_Probes[i];
                boxes.Add((p.Room, p.Box));
                s_Eyes.SetPixel(i, 0, (Vector4)p.transform.position);
                s_Eyes.SetPixel(i, 1, (Vector4)rooms[p.Room].min);
                s_Eyes.SetPixel(i, 2, (Vector4)rooms[p.Room].max);
            }
            s_Eyes.Apply(false, true);
            s_Cells = new Texture3D(plan.NX, plan.Floors, plan.NZ, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.None) { name = "Glass cells", filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            s_Cells.SetPixels32(Cells(plan, origin, boxes));
            s_Cells.Apply(false, true);
            Shader.SetGlobalVector(PlanId, new Vector4(plan.NX, plan.Floors, plan.NZ, LevelMetrics.FloorHeight));
            Shader.SetGlobalVector(OriginId, new Vector4(origin.x, origin.y, 1f / HousePlan.Res, Side));
            s_Next = 0;
        }

        /// <summary>
        /// The probe each plan cell's glass reads (pure; x, storey, z; r + 256 g: its place + 1, 0 none): of its own room,
        /// the one whose box the cell is in, the nearest box where none or several are.
        /// </summary>
        internal static Color32[] Cells(LightGrid plan, Vector2 origin, IReadOnlyList<(int room, Bounds box)> boxes)
        {
            var of = new Dictionary<int, List<int>>();
            for (int i = 0; i < boxes.Count; i++)
            {
                if (!of.TryGetValue(boxes[i].room, out var list)) of[boxes[i].room] = list = new List<int>();
                list.Add(i);
            }
            var cells = new Color32[plan.NX * plan.Floors * plan.NZ];
            for (int z = 0; z < plan.NZ; z++)
                for (int f = 0; f < plan.Floors; f++)
                    for (int x = 0; x < plan.NX; x++)
                    {
                        if (!of.TryGetValue(plan.RoomAt(f, x, z), out var list)) continue;
                        int best = -1;
                        float least = float.MaxValue;
                        foreach (int i in list)
                        {
                            var box = boxes[i].box;
                            var p = new Vector3(origin.x + (x + 0.5f) * HousePlan.Res, box.center.y, origin.y + (z + 0.5f) * HousePlan.Res);
                            float far = box.SqrDistance(p) * 1000f + (p - box.center).sqrMagnitude;
                            if (far < least) { least = far; best = i; }
                        }
                        int at = best + 1;
                        cells[(z * plan.Floors + f) * plan.NX + x] = new Color32((byte)(at & 255), (byte)(at >> 8), 0, 0);
                    }
            return cells;
        }

        /// <summary>A way from its place on the octahedron laid flat, −1..1 (the kernel's WayOf).</summary>
        internal static Vector3 Way(Vector2 f)
        {
            var n = new Vector3(f.x, f.y, 1f - Mathf.Abs(f.x) - Mathf.Abs(f.y));
            float t = Mathf.Max(-n.z, 0f);
            n.x += n.x >= 0f ? -t : t;
            n.y += n.y >= 0f ? -t : t;
            return n.normalized;
        }

        /// <summary>A frame's share of the measuring.</summary>
        internal static void Step(LampBaker baker)
        {
            if (s_Next < 0) return;
            for (int k = 0; k < AFrame && s_Next < s_Probes.Count; k++, s_Next++)
                if (s_Probes[s_Next] != null)
                {
                    baker.See(s_Probes[s_Next].transform.position, s_Depth, s_Next);
                    if (Debug.isDebugBuild) FrameEvents.Add("glass map");
                }
            if (s_Next < s_Probes.Count) return;
            s_Next = -1;
            Shader.SetGlobalTexture(DepthId, s_Depth);
            Shader.SetGlobalTexture(CellsId, s_Cells);
            Shader.SetGlobalTexture(EyesId, s_Eyes);
            Shader.SetGlobalFloat(MapsId, 1f);
            Ready = true;
        }

        /// <summary>The house is gone, or its bake: nothing reads the maps, they are let go.</summary>
        internal static void Release()
        {
            Shader.SetGlobalFloat(MapsId, 0f);
            Ready = false;
            s_Next = -1;
            s_Probes.Clear();
            if (s_Depth != null) s_Depth.Release();
            Drop(s_Depth);
            Drop(s_Cells);
            Drop(s_Eyes);
            s_Depth = null;
            s_Cells = null;
            s_Eyes = null;
        }

        static void Drop(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Probes.Clear();
            s_Depth = default;
            s_Cells = default;
            s_Eyes = default;
            s_Next = -1;
            Ready = default;
        }
    }
}
#endif
