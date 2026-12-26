using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The house's ceiling fixtures as the surfaces' shader walks them when no fixture is an engine light (step 4 of the
    /// render plan, -lampbake 5; the numbers and the layout: <see cref="LampFixtureRules"/>): every fixture that can burn
    /// in one buffer, and for every cell of the plan the list of its room's fixtures that reach it (a table and a
    /// second buffer: <see cref="LampFixtureRules.Cells"/>). Listed by
    /// <see cref="LampBake"/> when its maps are whole (the same fixtures, in the baker's order), kept to what the lamps
    /// show — switch, alarm, flicker — and to the maps of what moves (<see cref="MoverShadows"/>). The picture's only:
    /// robots read <see cref="LightSource"/>.
    /// </summary>
    public static class LampFixtures
    {
        static readonly int ListId = Shader.PropertyToID("_LampFixtures"), RunsId = Shader.PropertyToID("_LampFixtureRuns"), CellsId = Shader.PropertyToID("_LampFixtureCells");

        static GraphicsBuffer s_Buffer, s_Cells;
        static GraphicsBuffer s_NoList, s_NoCells;
        static bool s_Quit;
        static Texture3D s_Runs;
        static Vector4[] s_Data;
        static readonly List<RoomLight> s_Lamps = new();
        static readonly List<Light> s_Lights = new();
        static readonly List<Vector3> s_At = new();
        static readonly List<float> s_Radius = new();
        static readonly List<int> s_Tiled = new();
        static readonly List<float> s_Range = new();
        static readonly List<Vector3> s_Face = new();
        static readonly List<Vector2> s_Half = new();
        static readonly List<int> s_InCells = new();
        static int s_ShownAt = -1, s_StateAt = -1;
        static (float scale, float pool, float shape) s_Look;

        /// <summary>The list is with the shaders: a surface can walk its room's fixtures.</summary>
        public static bool Live => s_Buffer != null;
        /// <summary>How many fixtures the list holds.</summary>
        public static int Count => s_Lamps.Count;
        /// <summary>Where fixture <paramref name="i"/>'s light hangs.</summary>
        public static Vector3 At(int i) => s_At[i];
        /// <summary>Half the side of a square as large as fixture <paramref name="i"/>'s face.</summary>
        public static float Radius(int i) => s_Radius[i];
        /// <summary>Fixture <paramref name="i"/> gives light now.</summary>
        public static bool Burning(int i) => s_Data != null && (Vector3)s_Data[i * LampFixtureRules.Stride + 2] != Vector3.zero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Buffer = default;
            s_Cells = default;
            s_Runs = default;
            s_Range.Clear();
            s_Face.Clear();
            s_Half.Clear();
            s_InCells.Clear();
            s_Data = default;
            s_Lamps.Clear();
            s_Lights.Clear();
            s_At.Clear();
            s_Radius.Clear();
            s_Tiled.Clear();
            s_ShownAt = s_StateAt = -1;
            s_Look = default;
            s_NoList?.Dispose();
            s_NoList = null;
            s_NoCells?.Dispose();
            s_NoCells = null;
            Application.quitting -= Quit;
            s_Quit = false;
        }

        /// <summary>
        /// While no list is live the shaders' two buffers hold an element of nothing each: with none set, every draw of a
        /// shader that declares them went the slow way (2026-12-26, hospital: the render thread 4.5 → 7.9 ms a frame, the
        /// long corridor's frame 12 → 20 ms, in every mode but the one that binds the list). Nothing reads them then:
        /// the shaders walk the list only in the one light path, which is on only while the list is live (LampBake.Mode).
        /// Called with every house (<see cref="RoomGIField"/>) and when the list goes.
        /// </summary>
        internal static void Rest()
        {
            if (Live || s_Quit || !Application.isPlaying) return; // (a tool outside play has nobody to dispose them after it)
            if (s_NoList == null)
            {
                s_NoList = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 4 * sizeof(float)) { name = "LampFixtures (none)" };
                s_NoList.SetData(new Vector4[1]);
                s_NoCells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(int)) { name = "LampFixture cells (none)" };
                s_NoCells.SetData(new int[1]);
                Application.quitting += Quit;
            }
            Shader.SetGlobalBuffer(ListId, s_NoList);
            Shader.SetGlobalBuffer(CellsId, s_NoCells);
        }

        static void Quit()
        {
            Application.quitting -= Quit;
            s_Quit = true;
            s_NoList?.Dispose();
            s_NoList = null;
            s_NoCells?.Dispose();
            s_NoCells = null;
        }

#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR // (the baker's type: LampBaker is compiled only there)
        /// <summary>
        /// Lists the house's fixtures for the shaders: <paramref name="lamps"/> and <paramref name="faces"/> side by side as
        /// the baker has them (a room's together), <paramref name="runs"/> each room's first one and how many;
        /// <paramref name="origin"/> the plan's corner in the world (the bake's grid's).
        /// </summary>
        internal static void Bind(LightGrid plan, Vector2 origin, IReadOnlyList<RoomLight> lamps, IReadOnlyList<LampBaker.Fixture> faces, IReadOnlyDictionary<int, Vector2Int> runs)
        {
            Release();
            if (lamps.Count == 0 || plan == null) return;
            s_Data = new Vector4[lamps.Count * LampFixtureRules.Stride];
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                var light = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>(true); // (as the lamp itself finds its Light)
                var face = faces[i];
                s_Lamps.Add(lamp);
                s_Lights.Add(light);
                s_At.Add(new Vector3(face.Face.x, light != null ? light.transform.position.y : face.Face.y, face.Face.z));
                s_Radius.Add(Mathf.Sqrt(face.HalfX * face.HalfZ));
                s_Range.Add(light != null ? light.range : 0f);
                s_Face.Add(face.Face);
                s_Half.Add(new Vector2(face.HalfX, face.HalfZ));
            }
            s_Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, s_Data.Length, 4 * sizeof(float)) { name = "LampFixtures" };
            // (bytes as they are: a colour format would be read through the sRGB curve)
            s_Runs = new Texture3D(plan.NX, plan.Floors, plan.NZ, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
            {
                name = "LampFixture runs", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            // (a surface looks its cell up a wall's step off itself: LampBake's _LampBakeTune.y)
            s_Runs.SetPixelData(LampFixtureRules.Cells(plan, origin, runs, s_At, s_Range, LightGrid.NormalOffset + 0.05f, s_InCells), 0);
            s_Runs.Apply(false, true);
            s_Cells = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(s_InCells.Count, 1), sizeof(int)) { name = "LampFixture cells" };
            if (s_InCells.Count > 0) s_Cells.SetData(s_InCells);
            s_InCells.Clear();
            Write(true);
            Shader.SetGlobalBuffer(ListId, s_Buffer);
            Shader.SetGlobalBuffer(CellsId, s_Cells);
            Shader.SetGlobalTexture(RunsId, s_Runs);
        }
#endif

        /// <summary>Every fixture as it shows now into the list; <paramref name="whole"/>: and where it hangs, written anew.</summary>
        static void Write(bool whole)
        {
            s_ShownAt = RoomLight.ShownVersion;
            s_StateAt = RoomLight.StateVersion;
            s_Look = (LightSource.VisualScale, LightSource.LampPool, LightMath.PanelShape);
            for (int i = 0; i < s_Lamps.Count; i++)
            {
                var lamp = s_Lamps[i];
                var light = s_Lights[i];
                bool there = lamp != null && light != null && !lamp.Dead && lamp.isActiveAndEnabled; // (a lamp put out as a component gives nothing, as in the room's solve)
                // (where it hangs, how far it reaches and its cone are the fixture's own, burning or not: a lamp that is out
                // when the list is made must light when it comes on, and only its light is rewritten then)
                bool spot = light != null && light.type == LightType.Spot;
                bool pooled = lamp != null && !spot && s_Look.pool > 0f && lamp.PoolCookie != null;
                var colour = there ? LampFixtureRules.Light(lamp.Shown, spot, pooled, s_Look.scale, s_Look.pool) : Vector3.zero;
                if (whole)
                {
                    LampFixtureRules.Pack(s_Data, i, s_Face[i], s_Half[i].x, s_Half[i].y, s_At[i].y, s_Range[i], colour,
                        LampFixtureRules.Flat(spot, pooled, s_Look.shape), spot ? light.spotAngle : 0f, spot ? light.innerSpotAngle : 0f);
                }
                else
                {
                    // (only what a lamp shows changes while the house stands: its light and the form it is drawn in)
                    s_Data[i * LampFixtureRules.Stride + 2] = new Vector4(colour.x, colour.y, colour.z, LampFixtureRules.Flat(spot, pooled, s_Look.shape) ? 1f : 0f);
                }
            }
            if (whole) s_Tiled.Clear(); // (written anew, none with a map)
            s_Buffer.SetData(s_Data);
        }

        /// <summary>Once a frame while the list is live: the fixtures' light as the lamps show it now (a switch, the alarm, a flicker), when any changed.</summary>
        internal static void Tick()
        {
            if (!Live) return;
            if (s_ShownAt == RoomLight.ShownVersion && s_StateAt == RoomLight.StateVersion && s_Look == (LightSource.VisualScale, LightSource.LampPool, LightMath.PanelShape)) return;
            Write(false);
        }

        /// <summary>
        /// The maps of what moves this frame: map k is fixture <paramref name="fixtures"/>[k]'s (indices into the list);
        /// every other fixture has none — the bodies' capsules shade its light.
        /// </summary>
        internal static void Tiles(IReadOnlyList<int> fixtures, int count)
        {
            if (!Live) return;
            bool same = s_Tiled.Count == count;
            for (int k = 0; same && k < count; k++) same = s_Tiled[k] == fixtures[k];
            if (same) return;
            foreach (int i in s_Tiled) s_Data[i * LampFixtureRules.Stride + 1].w = 0f;
            s_Tiled.Clear();
            for (int k = 0; k < count; k++)
            {
                int i = fixtures[k];
                if (i < 0 || i >= s_Lamps.Count) continue;
                s_Data[i * LampFixtureRules.Stride + 1].w = k + 1;
                s_Tiled.Add(i);
            }
            s_Buffer.SetData(s_Data);
        }

        /// <summary>The house is gone, or its maps are: no surface walks this list.</summary>
        internal static void Release()
        {
            s_Buffer?.Dispose();
            s_Buffer = null;
            s_Cells?.Dispose();
            s_Cells = null;
            s_Range.Clear();
            s_Face.Clear();
            s_Half.Clear();
            s_InCells.Clear();
            if (s_Runs != null) Object.Destroy(s_Runs);
            s_Runs = null;
            s_Data = null;
            s_Lamps.Clear();
            s_Lights.Clear();
            s_At.Clear();
            s_Radius.Clear();
            s_Tiled.Clear();
            s_ShownAt = s_StateAt = -1;
            Rest(); // (the shaders' buffers are never left with nothing in them)
        }
    }
}
