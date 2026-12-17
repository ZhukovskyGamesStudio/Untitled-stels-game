using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// Hands the picture the house's room fill (<see cref="RoomFill"/>): sums the ceiling lamps burning in every room,
    /// bakes the cells when that changes (a switch, an alarm) and keeps them in a buffer the full-screen pass reads
    /// (Art/Shaders/ScreenBounce.shader). Every peer, rendering only; ticked by <see cref="LightBudget"/> on the level's root.
    /// </summary>
    public sealed class RoomFillField : IDisposable
    {
        static readonly int CellsId = Shader.PropertyToID("_RoomFillCells"), GridId = Shader.PropertyToID("_RoomFillGrid"),
            HeightsId = Shader.PropertyToID("_RoomFillHeights"), OriginId = Shader.PropertyToID("_RoomFillOrigin"), StrengthId = Shader.PropertyToID("_RoomFillStrength"),
            GiProbesId = Shader.PropertyToID("_RoomGIProbes"), GiDirectId = Shader.PropertyToID("_RoomGIDirect"), GiStrengthId = Shader.PropertyToID("_RoomGIStrength"), GiLayersId = Shader.PropertyToID("_RoomGILayers");

        /// <summary>
        /// How strong the solved bounce light is (<see cref="RoomRadiosity"/>, experiment 2026-12-08; 0 = none). It goes into
        /// the surfaces' own indirect light (Stealth/Surface), so it takes their colour and occlusion.
        /// </summary>
        public static float GIStrength
        {
            get => s_GIStrength;
            set
            {
                s_GIStrength = Mathf.Max(0f, value);
                Shader.SetGlobalFloat(GiStrengthId, s_GIStrength);
            }
        }
        static float s_GIStrength;

        /// <summary>
        /// What a window gives its room at night (linear, as bright as a surface standing in it would be lit; black =
        /// none): the town's glow behind the blinds, soft and without a shadow's edge (StyleSky.WindowGlow). It is part
        /// of the solved bounce, so a wall stops it and it costs no light and no shadow map; in a lit room it is lost in the
        /// lamps' light, in a dark one it is what shows the room's shapes. A picture only.
        /// </summary>
        public static Vector3 WindowGlow;
        /// <summary>
        /// What a piece's glowing screen lights (linear RGB: a surface standing at the screen; StyleGrade.ScreenGlow): the
        /// screens and light panels of furniture without a light of their own are soft emitters of the room's solve, like the windows.
        /// </summary>
        public static Vector3 ScreenGlow;
        /// <summary>The scenario's switch: the moon's patches send nothing round the room (the picture before).</summary>
        public static bool NoMoonBounce;
        /// <summary>The scenario's switch: the standing lamps send nothing round the room (the picture before 2026-12-14).</summary>
        public static bool NoStandingBounce;

        /// <summary>Development: the rooms whose own lights took longest in the last solve.</summary>
        public static string LastSlowRooms = "";
        /// <summary>Trial: how many times stronger than the count the moon's patches light their rooms (an eye used to the dark sees them so).</summary>
        public static float MoonBounce = 1f;

        /// <summary>
        /// The lit screens of a placed piece as emitters: flat parts in a screen's material that glows (a switched-off or
        /// cracked look does not), each facing the way the piece faces (a monitor stands behind its desk's middle: the
        /// bounds cannot tell its front), or up when it lies flat. Pieces stand square to the axes.
        /// </summary>
        public static void ScreensOf(GameObject prop, List<RoomRadiosity.Glow> into)
        {
            foreach (var r in prop.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || !Glows(r.sharedMaterial)) continue;
                var b = r.bounds;
                var s = b.size;
                int thin = s.x <= s.y && s.x <= s.z ? 0 : s.z <= s.y ? 2 : 1;
                float wide = thin == 0 ? Mathf.Min(s.y, s.z) : thin == 1 ? Mathf.Min(s.x, s.z) : Mathf.Min(s.x, s.y);
                float area = thin == 0 ? s.y * s.z : thin == 1 ? s.x * s.z : s.x * s.y;
                if (area < 0.004f || s[thin] > wide * 0.35f) continue; // (a pilot light; a box of parts, not a flat screen)
                var normal = Vector3.zero;
                normal[thin] = 1f;
                if (thin != 1)
                {
                    float facing = Vector3.Dot(normal, prop.transform.forward);
                    if (Mathf.Abs(facing) < 0.5f) continue; // (on the piece's side: which way it faces is not known)
                    if (facing < 0f) normal = -normal;
                }
                into.Add(new RoomRadiosity.Glow { Position = b.center + normal * (s[thin] * 0.5f + 0.05f), Normal = normal, Area = Mathf.Min(area, 0.6f) });
            }
        }

        /// <summary>
        /// A lamp standing in a room — a floor, desk or table lamp, a reading light, a pod's strip (2026-12-14): until then
        /// only ceiling lamps fed the solve, so a room lit by such lamps had no bounce at all and the ceiling over an open
        /// shade stayed black. Its drawn cone sends on what it lights (<see cref="Drawn"/>; the renderer draws the cone
        /// itself); the open top of its shade (<see cref="ShadeGlow.UpShare"/>) is a glow facing up that nothing draws —
        /// its light, ceiling pool and all, is in the probes.
        /// </summary>
        struct StandingLamp
        {
            public Light Drawn;   // the light the eye sees (a table lamp's in its shade)
            public Light Counted; // the game's light (LightSource: robots count it)
            public RoomRadiosity.Glow Top; // the shade's open top, facing up (Area 0: none)
            public float UpFlux;           // the top's brightness at unit colour of Drawn: its up light over the top's area
        }
        readonly List<StandingLamp> m_Standing = new();

        /// <summary>A placed piece's standing lamp, if it has one (its shade by ShadeGlow, or a lamp of the furniture, GlowLamp).</summary>
        static void StandingOf(GameObject prop, List<StandingLamp> into)
        {
            if (prop.GetComponentInChildren<RoomLight>(true) != null || prop.GetComponentInChildren<EquipmentLight>(true) != null) return;
            var furniture = prop.GetComponentInChildren<GlowLamp>(true);
            var shade = prop.GetComponentInChildren<ShadeGlow>(true);
            Light counted = furniture != null ? furniture.Lamp : null;
            if (counted == null)
                foreach (var source in prop.GetComponentsInChildren<LightSource>(true))
                    if (source.Light != null) { counted = source.Light; break; }
            if (counted == null || (furniture == null && shade == null)) return;
            var lamp = new StandingLamp { Drawn = furniture != null && furniture.Picture != null ? furniture.Picture : counted, Counted = counted };
            if (shade != null && shade.UpShare > 0f && shade.Shades != null)
            {
                bool any = false;
                var box = new Bounds();
                foreach (var r in shade.Shades)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (any) box.Encapsulate(r.bounds); else box = r.bounds;
                    any = true;
                }
                if (any)
                {
                    lamp.Top = RoomRadiosity.ShadeTop(box);
                    // (from the light the eye sees, as the down light: the robots' lamp is the game's number, 3–6× the
                    // in-shade light since 2026-12-15, and the shade sends about as much up as down)
                    var drawn = lamp.Drawn;
                    lamp.UpFlux = shade.UpShare * RoomRadiosity.SpotFlux(drawn.type == LightType.Spot ? drawn.spotAngle : 0f, drawn.type == LightType.Spot ? drawn.innerSpotAngle : 0f) / lamp.Top.Area;
                }
            }
            into.Add(lamp);
        }

        /// <summary>
        /// A standing lamp's light now (linear colour × strength of <paramref name="of"/>), or zero when it is off — when the
        /// light the eye sees does not burn (a table lamp's counted light is never drawn: its picture tells).
        /// </summary>
        static Vector3 OutputOf(StandingLamp lamp, Light of)
        {
            if (lamp.Drawn == null || of == null || !lamp.Drawn.isActiveAndEnabled || lamp.Drawn.intensity <= 0f) return Vector3.zero;
            var c = of.color.linear * of.intensity;
            return new Vector3(c.r, c.g, c.b);
        }

        static bool Glows(Material m)
        {
            if (m == null || !m.name.Contains("Screen") || m.name.Contains("Off") || m.name.Contains("Crack") || !m.HasProperty("_EmissionColor")) return false;
            var e = m.GetColor("_EmissionColor");
            return Mathf.Max(e.r, Mathf.Max(e.g, e.b)) > 0.05f;
        }

        /// <summary>A window's glow is solved in pieces about this wide and tall (metres), each a step inside the wall.</summary>
        public const float GlowPiece = 0.6f, GlowInset = 0.2f;

        /// <summary>
        /// A window as the solve's glowing pieces (pure): <paramref name="center"/> on the wall's line, <paramref name="yaw"/>
        /// turning its inner side (+z) into the building (LevelGeometry.WindowSpots).
        /// </summary>
        public static void GlowsOf(Vector3 center, float yaw, List<RoomRadiosity.Glow> into)
        {
            var inward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var along = Vector3.Cross(Vector3.up, inward);
            int nx = Mathf.Max(1, Mathf.RoundToInt(LevelMetrics.WindowWidth / GlowPiece)), ny = Mathf.Max(1, Mathf.RoundToInt(LevelMetrics.WindowHeight / GlowPiece));
            float w = LevelMetrics.WindowWidth / nx, h = LevelMetrics.WindowHeight / ny;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                    into.Add(new RoomRadiosity.Glow
                    {
                        Position = center + along * ((i + 0.5f) * w - LevelMetrics.WindowWidth * 0.5f) + Vector3.up * ((j + 0.5f) * h - LevelMetrics.WindowHeight * 0.5f) + inward * GlowInset,
                        Normal = inward,
                        Area = w * h,
                    });
        }

        /// <summary>
        /// Development: what of the house the solve reads — 0 all (the finishes' colours and the furniture), 1 the colours
        /// without the furniture, 2 nothing (every floor, wall and ceiling the default grey, the rooms empty; their shapes and
        /// passages stay). Changing it reads the house again.
        /// </summary>
        public static int GIMode
        {
            get => s_GIMode;
            set { if (s_GIMode != value) { s_GIMode = value; s_Reread++; } }
        }
        static int s_GIMode;
        static int s_Reread;
        /// <summary>Development: the surfaces' colours changed under a standing house — read them and solve again.</summary>
        public static void RereadSurfaces() => s_Reread++;

        /// <summary>Development: the bound field has light still to solve (surfaces to read, a solve waiting or running).</summary>
        public static bool GIBusy => s_GIStrength > 0f && s_Bound != null && (s_Bound.m_GiTask != null || s_Bound.m_GiDirty || s_Bound.m_SurfaceStale || s_Bound.m_Recombine.Count > 0);

        /// <summary>The bound house's bounce is solved and shown: <see cref="RoomLightAt(Vector3, out float)"/> answers with light, not with the zeros of a house still waiting for its solve.</summary>
        public static bool GIReady => s_GIStrength > 0f && s_Bound != null && s_Bound.m_Parts != null;

        /// <summary>
        /// The house of this seed has its bounce light to show (the loading waits for it: the ceilings lit from the first
        /// frame, not seconds later): solved, or given up after its retries; true when nothing is solved at all (no bounce
        /// in the style, no graphics device).
        /// </summary>
        public static bool LightReady(int seed)
        {
            if (s_GIStrength <= 0f || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return true;
            var field = s_Bound;
            if (field == null || field.m_Layout == null || field.m_Layout.Seed != seed) return false;
            // (solved and nothing waiting: a house put up over many frames is first solved bare, before its furniture —
            // that solve is not the one to show)
            return field.Settled || field.m_Faults > MaxFaults;
        }

        /// <summary>Solved, put together and nothing waiting.</summary>
        bool Settled => m_Parts != null && m_GiTask == null && !m_GiDirty && !m_SurfaceStale && m_Recombine.Count == 0;
        bool m_WasSettled; // (this house's light has been whole once: until then it stands behind the loading screen)

        /// <summary>How long the last full solve took (ms, off the main thread) and how many patches the biggest room had.</summary>
        public static float LastSolveMs { get; private set; }
        public static int LastBiggestRoom { get; private set; }
        /// <summary>The last solve's numbers: rooms solved in its two passes, finishes and furnished cells it read, ms to read them (main thread).</summary>
        public static string LastSolveInfo { get; private set; } = "";
        /// <summary>How many times the house's bounce was solved (dev: a switch must not add one).</summary>
        public static int Solves { get; private set; }

        /// <summary>
        /// The mean light of the room a point is in (the solved bounce, unscaled — times <see cref="GIStrength"/> it is what the shader adds: the mean over its probes and their six
        /// faces, r+g+b over 3), the eye's meter (<see cref="EyeExposure"/>); false outside the house's rooms or before a solve.
        /// </summary>
        public static bool RoomLightAt(Vector3 p, out float level) => RoomLightAt(p, out level, out _, out _);

        /// <summary>As <see cref="RoomLightAt(Vector3, out float)"/>, with the room and whether any of its own panels burn.</summary>
        public static bool RoomLightAt(Vector3 p, out float level, out int room, out bool lampsOn)
        {
            level = 0f;
            room = -1;
            lampsOn = false;
            var field = s_Bound;
            var grid = field?.m_Grid;
            var parts = field?.m_Parts;
            var levels = parts != null && parts.Metered ? parts.Level : null;
            if (grid == null || levels == null) return false;
            int f = Mathf.FloorToInt(p.y / LevelMetrics.FloorHeight);
            int x = Mathf.FloorToInt((p.x - field.m_Origin.x) / HousePlan.Res), z = Mathf.FloorToInt((p.z - field.m_Origin.y) / HousePlan.Res);
            if (f < 0 || f >= grid.Floors || x < 0 || z < 0 || x >= grid.NX || z >= grid.NZ) return false;
            room = grid.RoomAt(f, x, z);
            if (room < 0 || room >= levels.Length) return false;
            level = levels[room];
            // (every lamp of the room as it burns now — grid panels, carried or keys, and plain lamps: Sum, ten times a second)
            var burning = field.m_Rooms;
            lampsOn = burning != null && room < burning.Length && burning[room].maxColorComponent > 0f;
            return true;
        }

        /// <summary>The sum of r+g+b over 3 of the first <paramref name="count"/> values.</summary>
        static float SumOf(Vector3[] values, int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += (values[i].x + values[i].y + values[i].z) / 3f;
            return sum;
        }

        /// <summary>How strong the style shows the fill (StyleGrade.RoomFill; 0 = none).</summary>
        public static float Strength
        {
            get => s_Strength;
            set
            {
                s_Strength = Mathf.Max(0f, value);
                Shader.SetGlobalFloat(StrengthId, s_Strength);
            }
        }
        static float s_Strength;

        // The field whose buffers the shaders read now. The old level's root still ticks for a while after the next house
        // stood up (it adopts that layout too) and is destroyed later: its release must not take the globals from the new one.
        static RoomFillField s_Bound;
        bool m_Idle; // (another field draws this house: this one takes over if that one is released)

        LevelLayout m_Layout;
        RoomFill.Grid m_Grid;
        GraphicsBuffer m_Buffer;
        uint[] m_Cells;
        Color[] m_Rooms, m_Baked;
        float m_Next;
        RoomRadiosity.Room[] m_GiRooms;
        GraphicsBuffer m_GiBuffer;
        uint[] m_GiProbes;
        // (of the probes' light, what comes straight from the fixtures the room carries: the part furniture can shade — FurnitureHeights)
        GraphicsBuffer m_GiDirectBuffer;
        uint[] m_GiDirect;
        Vector3[] m_SumDirect = new Vector3[0];
        System.Threading.Tasks.Task m_GiTask;
        bool m_GiDirty;
        int m_LampCount = -1;

        /// <summary>
        /// The solved bounce, kept apart by whose light it is. Light adds up, so the house is solved once: every room under
        /// each group of its lamps that burn alike (<see cref="RoomLight.Alike"/>) at unit colour, and under what each group
        /// of the room beyond a passage sends through it. What the probes hold is those parts times the groups' colours
        /// now — a switch, the alarm or a power cut is a few multiplications, not a solve.
        /// </summary>
        sealed class Parts
        {
            public RoomRadiosity.Room[] Rooms;
            public List<RoomLight>[] Lamps; // per room, per group: one of its lamps (they burn alike)
            public Vector3[][][] Own;       // [room][group][probe × axis]; null: the group lights nothing
            public int[][] Beyond;          // [room]: the rooms beyond its passages, each once
            public Vector3[][][][] In;      // [room][room beyond, as in Beyond][its group][probe × axis]; null: nothing comes
            public Vector3[][] Shown;       // [room][group]: the colour the probes were last combined at
            public Vector3[][][] Direct;    // [room][group][probe × axis]: the light the group's carried panels (RoomLight.Carried) put straight on the probes, at unit colour; null: none
            public List<(RoomLight lamp, RoomRadiosity.Lamp unit)>[] Keys; // [room]: its panels with a Light of their own — carried while the light budget has one out
            public Vector3[][][] KeyDirect; // [room][panel, as in Keys][probe × axis]: what each puts straight on the probes at unit colour; null: nothing
            public Vector3[][] KeySum;      // [room][panel]: that, summed over every probe and axis (the eye's meter)
            public (int from, int count)[][] Spans; // [room]: the stretches of the house's probe list it lies in, one a storey and height (what is sent to the card when it changes)
            public bool Looked;             // the lamps' colours have been read into these parts (Recombine): before that every room would be put together black
            public Vector3[][] ExtraKept;   // [room]: the array Extra is written in, kept while none are carried (panels come and go as the player walks)
            public Vector3[][] Extra;       // [room][probe × axis]: the light of those carried now, as they burn; null: none are
            public int[] ExtraKey;          // [room]: which of them, and how bright, Extra was made for (0: none)
            public float[] AllLight;        // [room]: the summed light (r+g+b over 3, every probe and axis) all its burning panels put straight on its probes, carried or not — the eye meters the room with it
            public int[] AllKey;            // [room]: which panels, how bright, AllLight was made for (0: none)
            public bool Metered;            // Level has been combined once (a fresh solve's zeros are no meter)
            public float[] Level;           // [room]: its mean light for the eye (EyeExposure): what the probes carry, with every burning panel's direct light whoever draws it
            public Vector3[][] Glow;        // [room][probe × axis]: under its windows' glow at unit colour; null: no window
            public Vector3 GlowShown = new(-1f, -1f, -1f); // the windows' colour the probes were last combined at
            public Vector3[][] Moon;        // [room][probe × axis]: what the moon's patches through its windows send round it, at unit colour; null: none
            public Vector3 MoonShown = new(-1f, -1f, -1f), MoonBeam; // the moon's colour last combined at; the way its light travelled at the solve
            public Vector3[][] Screen;      // [room][probe × axis]: under its furniture's screens at unit colour; null: none
            public Vector3 ScreenShown = new(-1f, -1f, -1f);
            public StandingLamp[] Standing;  // the standing lamps of the solve
            public int[] StandingRoom;       // [lamp]: the room it stands in
            public Vector3[][] Down, Up;     // [lamp][probe × axis]: what its drawn cone sends on, what its shade's top sends up — at unit colour; null: nothing
            public Vector3[] DownShown, UpShown; // [lamp]: the colours last combined at
        }
        Parts m_Parts, m_Solving; // (what the probes are combined from; what the solve running now fills)
        Vector3[] m_Sum = new Vector3[0];
        readonly HashSet<int> m_Recombine = new();
        static readonly RoomRadiosity.Lamp[] NoLamps = new RoomRadiosity.Lamp[0];
        int m_SurfaceKey = int.MinValue; // (the decor's version and the furniture's count the surfaces were read at)
        float m_SurfaceAt;
        bool m_SurfaceStale;
        int m_Finishes, m_Furnished;
        float m_ReadMs;
        float m_RetryAt; // after a failed solve: try again then, not every frame
        int m_Faults;
        const int MaxFaults = 3;
        Vector2 m_Origin;

        /// <summary>The rooms' lamps as they burn now, and a new bake if they changed.</summary>
        public void Tick(float now)
        {
            if (m_GiTask != null && m_GiTask.IsCompleted)
            {
                if (m_GiTask.IsFaulted)
                {
                    Debug.LogException(m_GiTask.Exception);
                    // (tried again a few times: what fails every time would be tried, and logged, for ever)
                    if (++m_Faults <= MaxFaults) { m_GiDirty = true; m_RetryAt = now + 2f; }
                }
                else if (m_Solving != null)
                {
                    // (solved again in a standing house: the light of before stays until each room is put together anew)
                    if (m_Parts != null && m_Parts.Metered && m_Parts.Level.Length == m_Solving.Level.Length)
                    {
                        Array.Copy(m_Parts.Level, m_Solving.Level, m_Parts.Level.Length);
                        m_Solving.Metered = true;
                    }
                    m_Parts = m_Solving;
                    m_Next = now; // (looked at in this very tick: the new parts know no lamp's colour yet)
                    m_Faults = 0;
                    for (int r = 0; r < m_Parts.Rooms.Length; r++) m_Recombine.Add(r);
                }
                m_Solving = null;
                m_GiTask = null;
            }
            var layout = ActiveLevel.Layout;
            if (layout != m_Layout || (m_Idle && s_Bound == null)) Adopt(layout);
            if (m_Grid == null) return;
            // the finishes and the furniture stand up over several frames after the plan: read them once they have settled
            int key = StyleDecor.Version * 7919 + ActiveLevel.Props.Count + s_Reread * 104729
                + Mathf.RoundToInt(LightSource.LampPool * 16f) * 613 + Mathf.RoundToInt(LightSource.CeilingGlow * 16f) * 9973; // (and the lamps' shape: the solve lights with it)
            if (key != m_SurfaceKey) { m_SurfaceKey = key; m_SurfaceStale = true; m_SurfaceAt = now + 1f; }
            // (nothing is solved while the style does not show it — the old look: what is pending waits)
            bool shown = s_GIStrength > 0f;
            if (shown && m_SurfaceStale && now >= m_SurfaceAt && m_GiTask == null) ReadSurfaces();
            // (not before the surfaces are read: a new house would be solved bare, shown, then solved again)
            // (lamps came or went: they are grouped for the solve; a second's wait — a house's lamps come over many frames)
            if (RoomLight.All.Count != m_LampCount) { m_LampCount = RoomLight.All.Count; m_GiDirty = true; m_RetryAt = Mathf.Max(m_RetryAt, now + 1f); }
            if (shown && m_GiDirty && !m_SurfaceStale && m_GiTask == null && now >= m_RetryAt) StartGi();
            if (!m_WasSettled && shown && Settled) m_WasSettled = true;
            if (now < m_Next)
            {
                if (shown && m_Recombine.Count > 0 && m_Parts != null && m_Parts.Looked) Combine(); // (rooms left over from the last look)
                return;
            }
            // (looked at ten times a second, changed or not: the sum walks every lamp of the house and found its room in
            // the plan every frame while nothing changed — the timer was set only after a change)
            m_Next = now + 0.1f;
            if (shown) Recombine();
            Sum(m_Layout, m_Rooms); // (always: the eye asks whether a room's lamps burn — RoomLightAt)
            // (while the fill is not shown — the look of today — no shader reads the levels, only each cell's shut sides, which
            // the first bake put up: the whole house is not spread and sent again for every lamp that changes. Shown again,
            // the rooms differ from what was baked, and it is)
            if (s_Strength <= 0f && m_Baked.Length > 0 && m_Baked[0].r >= 0f) return;
            bool changed = false;
            for (int i = 0; i < m_Rooms.Length; i++)
                if (Mathf.Abs(m_Rooms[i].r - m_Baked[i].r) + Mathf.Abs(m_Rooms[i].g - m_Baked[i].g) + Mathf.Abs(m_Rooms[i].b - m_Baked[i].b) > 0.004f) changed = true;
            if (!changed) return;
            Array.Copy(m_Rooms, m_Baked, m_Rooms.Length);
            m_Grid.Bake(m_Rooms, m_Cells);
            m_Buffer.SetData(m_Cells);
        }

        /// <summary>The level of every room of a house from the lamps that stand in the world (<see cref="RoomLight.All"/>).</summary>
        public static void Sum(LevelLayout layout, Color[] rooms)
        {
            for (int i = 0; i < rooms.Length; i++) rooms[i] = Color.clear;
            var plan = layout.Plan;
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null) continue;
                // (a ceiling lamp hangs where it was built: its room is looked up once — five hundred a hospital, ten times a second)
                if (lamp.FillOf != layout)
                {
                    var at = lamp.Lamp != null ? lamp.Lamp.transform.position : lamp.transform.position;
                    lamp.FillRoom = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y - 0.5f), 0, plan.Floors - 1), new Vector2(at.x, at.z));
                    lamp.FillOf = layout;
                }
                int room = lamp.FillRoom;
                if (room >= 0 && room < rooms.Length) rooms[room] += lamp.Output;
            }
            for (int i = 0; i < rooms.Length; i++) rooms[i] = RoomFill.Level(rooms[i], plan.Rooms[i].Area, 1f, plan.Rooms[i].Levels);
        }

        /// <summary>
        /// The house's bounce solved off the main thread (RoomRadiosity), in parts (<see cref="Parts"/>): every room under
        /// each group of its own lamps at unit colour, then every room under what each of those sends through a passage
        /// into it (one step: light does not go on through a second passage, nor back).
        /// </summary>
        void StartGi()
        {
            m_GiDirty = false;
            if (m_GiRooms == null) return;
            Solves++;
            var plan = m_Layout.Plan;
            var rooms = m_GiRooms;
            int n = rooms.Length;
            var parts = new Parts { Rooms = rooms, Lamps = new List<RoomLight>[n], Own = new Vector3[n][][], Beyond = new int[n][], In = new Vector3[n][][][], Shown = new Vector3[n][], Direct = new Vector3[n][][], Keys = new List<(RoomLight, RoomRadiosity.Lamp)>[n], Extra = new Vector3[n][], ExtraKept = new Vector3[n][], KeyDirect = new Vector3[n][][], KeySum = new Vector3[n][], Spans = new (int, int)[n][], ExtraKey = new int[n], AllLight = new float[n], AllKey = new int[n], Level = new float[n], Glow = new Vector3[n][], Screen = new Vector3[n][], Moon = new Vector3[n][] };
            var moon = MoonLight();
            var beam = moon != null && moon.isActiveAndEnabled ? moon.transform.forward : Vector3.zero;
            parts.MoonBeam = beam;
            var screens = new List<RoomRadiosity.Glow>[n];
            foreach (var spot in m_Screens)
            {
                int at = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(spot.Position.y), 0, plan.Floors - 1), new Vector2(spot.Position.x, spot.Position.z));
                if (at >= 0 && at < n) (screens[at] ??= new List<RoomRadiosity.Glow>()).Add(spot);
            }
            // the windows, each in the room it opens into (their glow stays in that room: it is too weak to matter beyond a passage)
            var glows = new List<RoomRadiosity.Glow>[n];
            int windows = 0;
            foreach (var (center, yaw) in LevelGeometry.WindowSpots(m_Layout))
            {
                var inside = center + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (HousePlan.Res * 0.5f);
                int room = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(center.y), 0, plan.Floors - 1), new Vector2(inside.x, inside.z));
                if (room < 0 || room >= n) continue;
                GlowsOf(center, yaw, glows[room] ??= new List<RoomRadiosity.Glow>());
                windows++;
            }
            var keys = new List<int>[n];
            var lamps = new List<List<RoomRadiosity.Lamp>>[n];
            var carried = new List<List<RoomRadiosity.Lamp>>[n]; // (of each group: the panels nothing draws as lights)
            for (int i = 0; i < n; i++) { parts.Lamps[i] = new List<RoomLight>(); keys[i] = new List<int>(); lamps[i] = new List<List<RoomRadiosity.Lamp>>(); carried[i] = new List<List<RoomRadiosity.Lamp>>(); }
            int groups = 0;
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Lamp == null || lamp.Dead) continue;
                var light = lamp.Lamp;
                var at = light.transform.position;
                int room = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y - 0.5f), 0, plan.Floors - 1), new Vector2(at.x, at.z));
                if (room < 0 || room >= n) continue;
                int g = keys[room].IndexOf(lamp.Alike);
                if (g < 0)
                {
                    g = keys[room].Count;
                    keys[room].Add(lamp.Alike);
                    parts.Lamps[room].Add(lamp);
                    lamps[room].Add(new List<RoomRadiosity.Lamp>());
                    carried[room].Add(new List<RoomRadiosity.Lamp>());
                    groups++;
                }
                // (in the light's own shape, at unit colour: the colour it burns with is multiplied in when it is shown.
                // The shape is the cookie the lamp is drawn with — RoomLight.Apply, LightMath.PoolCookie: a flat panel's
                // cosine, 2.26 of an even lamp's light straight down, none level with it or up; taken as an even point the
                // floor's bounce came out too weak and the walls' too strong)
                bool spot = light.type == LightType.Spot;
                bool pooled = !spot && LightSource.LampPool > 0f && lamp.PoolCookie != null;
                bool soft = pooled || (LightSource.CeilingGlow > 0f && lamp.SoftCookie != null);
                var unit = new RoomRadiosity.Lamp
                {
                    Position = at,
                    Color = Vector3.one,
                    Range = light.range,
                    Outer = spot ? light.spotAngle : 0f,
                    Inner = spot ? light.innerSpotAngle : 0f,
                    Fixture = !spot,
                    Up = soft ? LightMath.SoftCeilingShare : 0f,
                    Pool = pooled ? LightSource.LampPool : 0f,
                };
                lamps[room][g].Add(unit);
                // (a ceiling grid's panels: those without a Light of their own light the probes themselves; one with a
                // Light does while the light budget has it out — Recombine)
                if (lamp.Carried) carried[room][g].Add(unit);
                else if (lamp.IsPanel) (parts.Keys[room] ??= new List<(RoomLight, RoomRadiosity.Lamp)>()).Add((lamp, unit));
            }
            // the standing lamps, each in the room it stands in (their light stays there, like the screens')
            var standing = new List<StandingLamp>();
            var standingRoom = new List<int>();
            var standingDown = new List<RoomRadiosity.Lamp[]>();
            var standingUp = new List<RoomRadiosity.Glow[]>();
            foreach (var s in m_Standing)
            {
                if (s.Drawn == null || s.Counted == null) continue;
                var at = s.Drawn.transform.position;
                int room = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y - 0.3f), 0, plan.Floors - 1), new Vector2(at.x, at.z));
                if (room < 0 || room >= n) continue;
                bool spot = s.Drawn.type == LightType.Spot;
                standing.Add(s);
                standingRoom.Add(room);
                standingDown.Add(new[] { new RoomRadiosity.Lamp { Position = at, Color = Vector3.one, Range = s.Drawn.range, Outer = spot ? s.Drawn.spotAngle : 0f, Inner = spot ? s.Drawn.innerSpotAngle : 0f } });
                standingUp.Add(s.Top.Area > 0f ? new[] { s.Top } : null);
            }
            int lampsStanding = standing.Count;
            parts.Standing = standing.ToArray();
            parts.StandingRoom = standingRoom.ToArray();
            parts.Down = new Vector3[lampsStanding][];
            parts.Up = new Vector3[lampsStanding][];
            parts.DownShown = new Vector3[lampsStanding];
            parts.UpShown = new Vector3[lampsStanding];
            for (int i = 0; i < lampsStanding; i++) { parts.DownShown[i] = new Vector3(-1f, -1f, -1f); parts.UpShown[i] = new Vector3(-1f, -1f, -1f); }
            for (int i = 0; i < n; i++)
            {
                parts.Shown[i] = new Vector3[keys[i].Count];
                for (int g = 0; g < keys[i].Count; g++) parts.Shown[i][g] = new Vector3(-1f, -1f, -1f); // (the first look combines)
            }
            m_Solving = parts;
            var grid = m_Grid;
            int passages = 0;
            m_GiTask = System.Threading.Tasks.Task.Run(() =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                RoomRadiosity.ResetTimes();
                const int axes = RoomRadiosity.Axes;
                var through = new Vector3[n][][]; // [room][group][passage]: what the group's light sends through it
                var standingOf = new List<int>[n];
                for (int i = 0; i < lampsStanding; i++)
                    if (standingRoom[i] >= 0 && standingRoom[i] < n) (standingOf[standingRoom[i]] ??= new List<int>()).Add(i);
                // (a room's lights in one solve: what its patches give each other is worked out once for all of them;
                // the biggest rooms first, so the long ones do not start last)
                var order = new int[n];
                for (int r = 0; r < n; r++) order[r] = r;
                Array.Sort(order, (x, y) => rooms[y].PatchCount.CompareTo(rooms[x].PatchCount));
                var options = new System.Threading.Tasks.ParallelOptions();
                var byRoom = System.Collections.Concurrent.Partitioner.Create(order, true);
                var cpuFrom = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
                // (what sees what, every room, before any light: the rays alone)
                System.Threading.Tasks.Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(order, true), options, r => rooms[r].See());
                float seeMs = (float)watch.Elapsed.TotalMilliseconds;
                var cpuSee = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpuFrom;
                var roomMs = new float[n];
                var roomParts = new int[n];
                System.Threading.Tasks.Parallel.ForEach(byRoom, options, r =>
                {
                    long roomFrom = System.Diagnostics.Stopwatch.GetTimestamp();
                    var room = rooms[r];
                    int count = lamps[r].Count, size = room.ProbeCount * axes;
                    // (each panel with a Light of its own, worked out here once: the light budget takes lamps in and out
                    // as the player walks, and their rays cast then, on the main thread, were a long frame each time)
                    if (parts.Keys[r] != null)
                    {
                        var direct = new Vector3[parts.Keys[r].Count][];
                        var sums = new Vector3[direct.Length];
                        var one = new RoomRadiosity.Lamp[1];
                        for (int k = 0; k < direct.Length; k++)
                        {
                            one[0] = parts.Keys[r][k].unit;
                            var light = new Vector3[size];
                            if (!room.Direct(one, light)) continue;
                            direct[k] = light;
                            for (int i = 0; i < size; i++) sums[k] += light[i];
                        }
                        parts.KeyDirect[r] = direct;
                        parts.KeySum[r] = sums;
                    }
                    parts.Spans[r] = SpansOf(room, grid.NX * grid.NZ);
                    parts.Own[r] = new Vector3[count][];
                    parts.Direct[r] = new Vector3[count][];
                    through[r] = new Vector3[count][];
                    var solve = new List<RoomRadiosity.Room.Part>();
                    var into = new List<Vector3[]>();
                    var thru = new List<Vector3[]>();
                    var keep = new List<Action<Vector3[]>>();
                    void Queue(RoomRadiosity.Room.Part part, Vector3[] passes, Action<Vector3[]> lit)
                    {
                        solve.Add(part); into.Add(new Vector3[size]); thru.Add(passes); keep.Add(lit);
                    }
                    for (int g = 0; g < count; g++)
                    {
                        int group = g;
                        through[r][g] = new Vector3[room.LinkCount];
                        Queue(new RoomRadiosity.Room.Part { Lamps = lamps[r][g] }, through[r][g], local => parts.Own[r][group] = local);
                        if (carried[r][g].Count == 0) continue;
                        var direct = new Vector3[size];
                        if (room.Direct(carried[r][g], direct)) parts.Direct[r][g] = direct;
                    }
                    if (glows[r] != null)
                        Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = glows[r] }, null, local => parts.Glow[r] = local);
                    if (glows[r] != null && beam.sqrMagnitude > 0.5f)
                        Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = glows[r], Beam = beam }, null, local => parts.Moon[r] = local);
                    if (screens[r] != null)
                        Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = screens[r] }, null, local => parts.Screen[r] = local);
                    if (standingOf[r] != null)
                        foreach (int i in standingOf[r])
                        {
                            int lamp = i;
                            Queue(new RoomRadiosity.Room.Part { Lamps = standingDown[i] }, null, local => parts.Down[lamp] = local);
                            if (standingUp[i] != null)
                                Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = standingUp[i] }, null, local => parts.Up[lamp] = local);
                        }
                    if (solve.Count == 0) return;
                    var lit = room.SolveAll(solve, into.ToArray(), thru.ToArray());
                    for (int k = 0; k < lit.Length; k++)
                        if (lit[k]) keep[k](into[k]);
                    roomMs[r] = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - roomFrom) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                    roomParts[r] = solve.Count;
                });
                var slowest = new int[n];
                for (int r = 0; r < n; r++) slowest[r] = r;
                Array.Sort(slowest, (x, y) => roomMs[y].CompareTo(roomMs[x]));
                var rooms5 = new System.Text.StringBuilder();
                for (int k = 0; k < Mathf.Min(5, n); k++)
                {
                    int r = slowest[k];
                    rooms5.Append($"{roomMs[r]:0} ms ({rooms[r].PatchCount} patches, {rooms[r].ProbeCount} probes, {roomParts[r]} parts, {rooms[r].Sights.pairs / 1000}k pairs); ");
                }
                LastSlowRooms = rooms5.ToString();
                float ownMs = (float)watch.Elapsed.TotalMilliseconds - seeMs;
                var cpuOwn = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpuFrom - cpuSee;
                System.Threading.Tasks.Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(order, true), options, r =>
                {
                    var room = rooms[r];
                    int size = room.ProbeCount * axes;
                    // (a passage is many pieces — one a cell side and height step; all that lead to one room carry that
                    // room's light, so they are solved together: a part a room beyond and its group, not a piece)
                    var beyond = new List<int>();
                    for (int k = 0; k < room.LinkCount; k++)
                    {
                        var (other, theirs) = room.LinkTo(k);
                        if (other >= 0 && theirs >= 0 && other < n && !beyond.Contains(other)) beyond.Add(other);
                    }
                    parts.Beyond[r] = beyond.ToArray();
                    parts.In[r] = new Vector3[beyond.Count][][];
                    var solve = new List<RoomRadiosity.Room.Part>();
                    var where = new List<(int b, int g)>();
                    for (int b = 0; b < beyond.Count; b++)
                    {
                        var from = through[beyond[b]];
                        parts.In[r][b] = new Vector3[from.Length][];
                        for (int g = 0; g < from.Length; g++)
                        {
                            var incoming = new Vector3[room.LinkCount];
                            bool lit = false;
                            for (int k = 0; k < room.LinkCount; k++)
                            {
                                var (other, theirs) = room.LinkTo(k);
                                if (other != beyond[b] || theirs < 0 || theirs >= from[g].Length) continue;
                                incoming[k] = from[g][theirs];
                                lit |= incoming[k].sqrMagnitude > 1e-10f;
                            }
                            if (!lit) continue;
                            solve.Add(new RoomRadiosity.Room.Part { Lamps = NoLamps, Incoming = incoming });
                            where.Add((b, g));
                        }
                    }
                    var locals = new Vector3[solve.Count][];
                    for (int k = 0; k < locals.Length; k++) locals[k] = new Vector3[size];
                    var solved = solve.Count > 0 ? room.SolveAll(solve, locals, null) : Array.Empty<bool>();
                    for (int k = 0; k < solved.Length; k++)
                        if (solved[k]) parts.In[r][where[k].b][where[k].g] = locals[k];
                    for (int b = 0; b < beyond.Count; b++)
                        for (int g = 0; g < parts.In[r][b].Length; g++)
                        {
                            // (and the light of that room's panels nothing draws, straight through the open passage:
                            // a lit room open to a corridor lights the corridor's floor at its edge, as robots count it)
                            var local = parts.In[r][b][g];
                            var beyondCarried = carried[beyond[b]][g];
                            if (beyondCarried.Count > 0)
                            {
                                var with = local ?? new Vector3[size];
                                if (room.Spill(grid, beyondCarried, with)) local = with;
                            }
                            parts.In[r][b][g] = local;
                            if (local != null) System.Threading.Interlocked.Increment(ref passages);
                        }
                });
                LastSolveMs = (float)watch.Elapsed.TotalMilliseconds;
                LastSolveInfo = $"visibility {seeMs:0} ms ({cpuSee.TotalSeconds:0.0} s CPU), own lamps, windows, screens, standing lamps {ownMs:0} ms ({cpuOwn.TotalSeconds:0.0} s CPU), passages {LastSolveMs - ownMs - seeMs:0} ms; {RoomRadiosity.Times()}; slowest rooms {LastSlowRooms}biggest room {LastBiggestRoom} patches; {n} rooms, {groups} lamp groups, {windows} windows, {m_Screens.Count} screens, {lampsStanding} standing lamps, {passages} passage parts; {m_Finishes} finishes, {m_Furnished} furnished cells read in {m_ReadMs:0} ms; mode {s_GIMode}";
            });
        }

        /// <summary>
        /// The probes of the rooms whose lamps changed colour (and of the rooms beyond their passages), put together again
        /// from the solved parts. Main thread; cheap: nothing is solved.
        /// </summary>
        void Recombine()
        {
            var parts = m_Parts;
            if (parts == null || m_GiProbes == null) return;
            for (int r = 0; r < parts.Rooms.Length; r++)
            {
                var group = parts.Lamps[r];
                for (int g = 0; g < group.Count; g++)
                {
                    var lamp = group[g];
                    var colour = Vector3.zero;
                    if (lamp != null && lamp.isActiveAndEnabled)
                    {
                        // (steady: what the lamp gives without flicker or the alarm's pulse; as drawn — a tall room's lamp
                        // is brighter than the fill counts it)
                        var output = lamp.Output / Mathf.Max(lamp.FillScale, 1e-4f);
                        colour = new Vector3(output.r, output.g, output.b);
                    }
                    if ((colour - parts.Shown[r][g]).sqrMagnitude < 1e-6f) continue;
                    parts.Shown[r][g] = colour;
                    m_Recombine.Add(r);
                    foreach (int other in parts.Beyond[r]) m_Recombine.Add(other);
                }
            }
            // the panels the light budget has put out: the probes carry their light meanwhile (few a room, seldom changed)
            for (int r = 0; r < parts.Rooms.Length; r++)
            {
                var own = parts.Keys[r];
                if (own == null) continue;
                int key = 0, all = 0;
                for (int k = 0; k < own.Count; k++)
                {
                    var lamp = own[k].lamp;
                    if (lamp == null || !lamp.isActiveAndEnabled) continue;
                    var output = lamp.Output / Mathf.Max(lamp.FillScale, 1e-4f);
                    if (output.maxColorComponent <= 1e-4f) continue;
                    all = HashCode.Combine(all, k, output);
                    if (all == 0) all = 1;
                    if (!lamp.CarriedNow) continue;
                    key = HashCode.Combine(key, k, output);
                    if (key == 0) key = 1;
                }
                if (all != parts.AllKey[r])
                {
                    // (the eye's meter: the room's panels as they burn, whichever the light budget draws with a light of its own)
                    parts.AllKey[r] = all;
                    m_Recombine.Add(r);
                    float light = 0f;
                    for (int k = 0; k < own.Count; k++)
                    {
                        var lamp = own[k].lamp;
                        if (lamp == null || !lamp.isActiveAndEnabled) continue;
                        var output = lamp.Output / Mathf.Max(lamp.FillScale, 1e-4f);
                        var sum = parts.KeySum[r][k];
                        light += (sum.x * output.r + sum.y * output.g + sum.z * output.b) / 3f;
                    }
                    parts.AllLight[r] = light;
                }
                if (key == parts.ExtraKey[r]) continue;
                parts.ExtraKey[r] = key;
                m_Recombine.Add(r);
                if (key == 0) { parts.Extra[r] = null; continue; }
                var extra = parts.ExtraKept[r];
                if (extra == null) extra = parts.ExtraKept[r] = new Vector3[parts.Rooms[r].ProbeCount * RoomRadiosity.Axes];
                else Array.Clear(extra, 0, extra.Length);
                bool any = false;
                for (int k = 0; k < own.Count; k++)
                {
                    var lamp = own[k].lamp;
                    var unit = parts.KeyDirect[r][k];
                    if (unit == null || lamp == null || !lamp.isActiveAndEnabled || !lamp.CarriedNow) continue;
                    var output = lamp.Output / Mathf.Max(lamp.FillScale, 1e-4f);
                    if (output.maxColorComponent <= 1e-4f) continue;
                    any = true;
                    for (int i = 0; i < extra.Length; i++)
                    {
                        ref readonly var u = ref unit[i];
                        extra[i].x += u.x * output.r;
                        extra[i].y += u.y * output.g;
                        extra[i].z += u.z * output.b;
                    }
                }
                parts.Extra[r] = any ? extra : null;
            }
            var glow = Vector3.Max(WindowGlow, Vector3.zero);
            if (parts.Glow != null && (glow - parts.GlowShown).sqrMagnitude > 1e-8f)
            {
                parts.GlowShown = glow;
                for (int r = 0; r < parts.Glow.Length; r++) if (parts.Glow[r] != null) m_Recombine.Add(r);
            }
            var moonLight = MoonLight();
            var moonNow = Vector3.zero;
            if (moonLight != null && moonLight.isActiveAndEnabled)
            {
                var c = moonLight.color.linear * moonLight.intensity;
                moonNow = new Vector3(c.r, c.g, c.b);
                // (turned since the solve: its patches lie elsewhere)
                // (or it came on after it; not while a solve runs or after the solves gave up — the next one reads the moon itself)
                bool turned = parts.MoonBeam.sqrMagnitude < 0.5f || Vector3.Dot(parts.MoonBeam, moonLight.transform.forward) < 0.9995f;
                if (turned && m_GiTask == null && m_Faults <= MaxFaults) m_GiDirty = true;
            }
            moonNow = NoMoonBounce ? Vector3.zero : moonNow * MoonBounce;
            if (parts.Moon != null && (moonNow - parts.MoonShown).sqrMagnitude > 1e-8f)
            {
                parts.MoonShown = moonNow;
                for (int r = 0; r < parts.Moon.Length; r++) if (parts.Moon[r] != null) m_Recombine.Add(r);
            }
            var screen = Vector3.Max(ScreenGlow, Vector3.zero);
            if (parts.Screen != null && (screen - parts.ScreenShown).sqrMagnitude > 1e-8f)
            {
                parts.ScreenShown = screen;
                for (int r = 0; r < parts.Screen.Length; r++) if (parts.Screen[r] != null) m_Recombine.Add(r);
            }
            // the standing lamps as they burn now (a coarse step: a flickering one is not combined again every look)
            if (parts.Standing != null)
                for (int i = 0; i < parts.Standing.Length; i++)
                {
                    var s = parts.Standing[i];
                    var down = NoStandingBounce ? Vector3.zero : OutputOf(s, s.Drawn);
                    var up = NoStandingBounce ? Vector3.zero : OutputOf(s, s.Drawn) * s.UpFlux;
                    if ((down - parts.DownShown[i]).sqrMagnitude < 1e-4f && (up - parts.UpShown[i]).sqrMagnitude < 1e-4f * (1f + s.UpFlux * s.UpFlux)) continue;
                    parts.DownShown[i] = down;
                    parts.UpShown[i] = up;
                    m_Recombine.Add(parts.StandingRoom[i]);
                }
            parts.Looked = true;
            Combine();
        }

        /// <summary>How long the changed rooms may take of one frame, ms: the rest follow in the next ones (an alarm changes every room of the house).</summary>
        const double CombineMs = 0.7;
        readonly List<int> m_Changed = new();
        static int s_EyeRoom;
        // (the eye's room, then those it sees the most of: the corridor beyond an open door before a hundred rooms unseen)
        static readonly Comparison<int> s_BySight = (a, b) => Sight(b).CompareTo(Sight(a));
        static float Sight(int room) => room == s_EyeRoom ? 2f : RoomCulling.ViewShare(room);

        /// <summary>
        /// The changed rooms' probes put together and sent to the card, those in sight first, as many as fit in the
        /// frame (all of them at once until the house's light has settled, behind the loading screen). Only those rooms' stretches of the list are sent:
        /// the whole of a hospital's is 2 × 11 MB, and every lamp the light budget took in or out sent it.
        /// </summary>
        void Combine()
        {
            var parts = m_Parts;
            if (parts == null || m_GiProbes == null) return;
            if (m_Recombine.Count == 0) { parts.Metered = true; return; }
            bool first = !parts.Metered || !m_WasSettled;
            var glow = Vector3.Max(parts.GlowShown, Vector3.zero);
            var moonNow = Vector3.Max(parts.MoonShown, Vector3.zero);
            var screen = Vector3.Max(parts.ScreenShown, Vector3.zero);
            m_Changed.Clear();
            m_Changed.AddRange(m_Recombine);
            var eye = first ? null : SceneQuery.ViewCamera();
            if (eye != null && m_Changed.Count > 1)
            {
                s_EyeRoom = RoomOf(eye.transform.position);
                m_Changed.Sort(s_BySight);
            }
            const int axes = RoomRadiosity.Axes;
            long from0 = System.Diagnostics.Stopwatch.GetTimestamp();
            foreach (int r in m_Changed)
            {
                if (!first && (System.Diagnostics.Stopwatch.GetTimestamp() - from0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > CombineMs) return; // (the rest: next frame)
                m_Recombine.Remove(r);
                var room = parts.Rooms[r];
                int count = room.ProbeCount * axes;
                if (m_Sum.Length < count) { m_Sum = new Vector3[count]; m_SumDirect = new Vector3[count]; }
                Array.Clear(m_Sum, 0, count);
                Array.Clear(m_SumDirect, 0, count);
                void Add(Vector3[] part, Vector3 colour)
                {
                    if (part == null || colour.sqrMagnitude <= 0f) return;
                    for (int i = 0; i < count; i++) m_Sum[i] += Vector3.Scale(part[i], colour);
                }
                for (int g = 0; g < parts.Own[r].Length; g++)
                {
                    var colour = Vector3.Max(parts.Shown[r][g], Vector3.zero);
                    Add(parts.Own[r][g], colour);
                    Add(parts.Direct[r][g], colour);
                    var direct = parts.Direct[r][g];
                    if (direct != null && colour.sqrMagnitude > 0f)
                        for (int i = 0; i < count; i++) m_SumDirect[i] += Vector3.Scale(direct[i], colour);
                }
                Add(parts.Extra[r], Vector3.one);
                if (parts.Extra[r] != null)
                    for (int i = 0; i < count; i++) m_SumDirect[i] += parts.Extra[r][i];
                if (parts.Glow != null) Add(parts.Glow[r], glow);
                if (parts.Screen != null) Add(parts.Screen[r], screen);
                if (parts.Moon != null) Add(parts.Moon[r], moonNow);
                if (parts.Standing != null)
                    for (int i = 0; i < parts.Standing.Length; i++)
                    {
                        if (parts.StandingRoom[i] != r) continue;
                        Add(parts.Down[i], Vector3.Max(parts.DownShown[i], Vector3.zero));
                        Add(parts.Up[i], Vector3.Max(parts.UpShown[i], Vector3.zero));
                    }
                for (int b = 0; b < parts.Beyond[r].Length; b++)
                {
                    var from = parts.In[r][b];
                    int other = parts.Beyond[r][b];
                    for (int g = 0; g < from.Length; g++) Add(from[g], Vector3.Max(parts.Shown[other][g], Vector3.zero));
                }
                // the room's light for the eye: what its probes carry, the panels drawn with a light of their own counted
                // as if carried (the meter must not move when the light budget hands a panel its light)
                float sum = SumOf(m_Sum, count) - (parts.Extra[r] != null ? SumOf(parts.Extra[r], count) : 0f) + parts.AllLight[r];
                parts.Level[r] = count > 0 ? Mathf.Max(0f, sum) / count : 0f;
                for (int p = 0; p < room.ProbeCount; p++)
                {
                    int at = room.ProbeOf(p) * axes;
                    for (int a = 0; a < axes; a++)
                    {
                        m_GiProbes[at + a] = RoomRadiosity.Pack(m_Sum[p * axes + a]);
                        m_GiDirect[at + a] = RoomRadiosity.Pack(m_SumDirect[p * axes + a]);
                    }
                }
                if (first || parts.Spans[r] == null) continue;
                foreach (var (from, span) in parts.Spans[r])
                {
                    m_GiBuffer.SetData(m_GiProbes, from * axes, from * axes, span * axes);
                    m_GiDirectBuffer.SetData(m_GiDirect, from * axes, from * axes, span * axes);
                }
            }
            if (!first) return;
            parts.Metered = true;
            m_GiBuffer.SetData(m_GiProbes);
            m_GiDirectBuffer.SetData(m_GiDirect);
        }

        /// <summary>The stretches of the house's probe list a room lies in (pure): for each layer of <paramref name="layer"/> probes it has any in, from its first to its last.</summary>
        internal static (int from, int count)[] SpansOf(RoomRadiosity.Room room, int layer)
        {
            var ends = new SortedDictionary<int, (int first, int last)>();
            for (int p = 0; p < room.ProbeCount; p++)
            {
                int at = room.ProbeOf(p), of = at / layer;
                ends[of] = ends.TryGetValue(of, out var e) ? (Math.Min(e.first, at), Math.Max(e.last, at)) : (at, at);
            }
            var spans = new (int, int)[ends.Count];
            int k = 0;
            foreach (var e in ends.Values) spans[k++] = (e.first, e.last - e.first + 1);
            return spans;
        }

        /// <summary>The plan's room a point is in by the grid's cells (−1: none).</summary>
        int RoomOf(Vector3 p)
        {
            int f = Mathf.FloorToInt(p.y / LevelMetrics.FloorHeight);
            int x = Mathf.FloorToInt((p.x - m_Origin.x) / HousePlan.Res), z = Mathf.FloorToInt((p.z - m_Origin.y) / HousePlan.Res);
            return f < 0 || f >= m_Grid.Floors || x < 0 || z < 0 || x >= m_Grid.NX || z >= m_Grid.NZ ? -1 : m_Grid.RoomAt(f, x, z);
        }

        /// <summary>
        /// What the house is drawn with where the solve's patches lie — the finish quads' colours (<see cref="StyleDecor.Finishes"/>)
        /// and the furniture's boxes and paint (<see cref="ActiveLevel.Props"/>) — and the rooms built again with them.
        /// </summary>
        readonly List<RoomRadiosity.Glow> m_Screens = new();
        Light m_Moon;

        /// <summary>The night's one parallel light (the scene's moon), or null.</summary>
        Light MoonLight()
        {
            if (m_Moon != null) return m_Moon;
            foreach (var s in LightSource.All)
            {
                if (s == null) continue;
                var l = s.GetComponent<Light>();
                if (l != null && l.type == LightType.Directional) return m_Moon = l;
            }
            return null;
        }

        void ReadSurfaces()
        {
            m_SurfaceStale = false;
            if (m_Grid == null || m_Layout?.Plan == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var grid = m_Grid;
            float res = HousePlan.Res;
            int Cell(int f, int x, int z) => RoomRadiosity.CellIndex(grid, f, x, z);
            int FloorOfY(float y) => Mathf.Clamp(Mathf.FloorToInt(y / LevelMetrics.FloorHeight), 0, grid.Floors - 1);

            // the finishes, filed by the cells they touch
            var finishes = StyleDecor.Finishes;
            var byCell = new Dictionary<int, List<int>>();
            for (int i = 0; i < finishes.Count; i++)
            {
                var box = finishes[i].box;
                int f = FloorOfY(box.center.y);
                for (int x = Mathf.Max(0, Mathf.FloorToInt((box.min.x - 0.05f) / res)); x <= Mathf.Min(grid.NX - 1, Mathf.FloorToInt((box.max.x + 0.05f) / res)); x++)
                    for (int z = Mathf.Max(0, Mathf.FloorToInt((box.min.z - 0.05f) / res)); z <= Mathf.Min(grid.NZ - 1, Mathf.FloorToInt((box.max.z + 0.05f) / res)); z++)
                    {
                        int c = Cell(f, x, z);
                        if (!byCell.TryGetValue(c, out var list)) byCell[c] = list = new List<int>();
                        list.Add(i);
                    }
            }
            Vector3? Finish(Vector3 p, Vector3 n)
            {
                int x = Mathf.FloorToInt(p.x / res), z = Mathf.FloorToInt(p.z / res);
                if (x < 0 || z < 0 || x >= grid.NX || z >= grid.NZ || !byCell.TryGetValue(Cell(FloorOfY(p.y), x, z), out var list)) return null;
                var kind = n.y > 0.5f ? DecorKind.FloorFinish : n.y < -0.5f ? DecorKind.CeilingFinish : DecorKind.WallFinish;
                var axis = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                foreach (int i in list)
                {
                    var (k, box, material) = finishes[i];
                    if (k != kind || Vector3.Dot(box.size, axis) > 0.2f) continue; // (a quad lying across the normal)
                    if (Vector3.Dot(box.center - p, n) < -0.05f) continue;           // (the finish on the other face of the wall)
                    var grown = box;
                    grown.Expand(axis * 0.6f + Vector3.one * 0.04f);
                    if (grown.Contains(p)) return SurfaceAlbedo.Of(material);
                }
                return null;
            }

            // the furniture: every solid box of a placed piece marks the cells under it, the piece's paint its colour
            var bottom = new float[grid.Count];
            var top = new float[grid.Count];
            var albedo = new Vector3[grid.Count];
            int furnished = 0;
            m_Screens.Clear();
            m_Standing.Clear();
            foreach (var prop in ActiveLevel.Props)
            {
                if (prop == null || !prop.activeInHierarchy) continue;
                if (prop.GetComponentInChildren<Light>(true) == null) ScreensOf(prop, m_Screens); // (one with a light of its own lights the room with it)
                else StandingOf(prop, m_Standing);
                // (a lamp: it would shut its own light in; a bench or a fridge with working lights is furniture like any other)
                if ((prop.GetComponentInChildren<Light>(true) != null && prop.GetComponentInChildren<EquipmentLight>(true) == null) || prop.GetComponentInChildren<RoomLight>(true) != null) continue;
                Vector3? paint = null;
                foreach (var col in prop.GetComponentsInChildren<Collider>())
                {
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    var b = col.bounds;
                    int f = FloorOfY(b.min.y + 0.1f);
                    float y0 = f * LevelMetrics.FloorHeight;
                    if (b.max.y - y0 < 0.25f || b.min.y - y0 > LevelMetrics.WallHeight * 0.8f) continue; // (low things on the floor, things on the ceiling; a desk's thin top counts)
                    for (int x = Mathf.Max(0, Mathf.CeilToInt(b.min.x / res - 0.5f)); x <= Mathf.Min(grid.NX - 1, Mathf.FloorToInt(b.max.x / res - 0.5f)); x++)
                        for (int z = Mathf.Max(0, Mathf.CeilToInt(b.min.z / res - 0.5f)); z <= Mathf.Min(grid.NZ - 1, Mathf.FloorToInt(b.max.z / res - 0.5f)); z++)
                        {
                            int c = Cell(f, x, z);
                            if (grid.RoomAt(f, x, z) < 0) continue;
                            paint ??= PaintOf(prop);
                            if (top[c] <= bottom[c]) { bottom[c] = b.min.y; top[c] = b.max.y; albedo[c] = paint.Value; furnished++; }
                            else
                            {
                                if (b.max.y > top[c]) albedo[c] = paint.Value; // (the top one's colour: it is what the light sees)
                                bottom[c] = Mathf.Min(bottom[c], b.min.y);
                                top[c] = Mathf.Max(top[c], b.max.y);
                            }
                        }
                }
            }
            var things = new RoomRadiosity.Surfaces { Finish = Finish, Bottom = bottom, Top = top, Albedo = albedo };
            try { m_GiTask?.Wait(); } // (none runs: ReadSurfaces waits for it; kept for safety)
            catch (AggregateException e) { Debug.LogException(e); }
            if (s_GIMode == 1) things = new RoomRadiosity.Surfaces { Finish = Finish };
            m_GiRooms = RoomRadiosity.Build(grid, m_Layout.Plan.Rooms.Count, s_GIMode == 2 ? null : things);
            LastBiggestRoom = 0;
            for (int i = 0; i < m_GiRooms.Length; i++) LastBiggestRoom = Mathf.Max(LastBiggestRoom, m_GiRooms[i].PatchCount);
            m_GiDirty = true;
            m_Finishes = finishes.Count;
            m_Furnished = furnished;
            m_ReadMs = (float)watch.Elapsed.TotalMilliseconds;
            // (the same furniture from above, for the shade it casts under the fixtures the room carries)
            if (s_Bound == this) FurnitureHeights.Bake(ActiveLevel.Props, m_Origin, grid.NX * res, grid.NZ * res, grid.Floors);
        }

        /// <summary>A piece's colour: its drawn materials' albedos weighed by the size of the parts that wear them (lights, screens and glass left out).</summary>
        static Vector3 PaintOf(GameObject prop)
        {
            var sum = Vector3.zero;
            float weight = 0f;
            foreach (var r in prop.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                if (mats.Length == 0) continue;
                var e = r.bounds.size;
                float w = (e.x * e.y + e.y * e.z + e.z * e.x) / mats.Length;
                foreach (var m in mats)
                {
                    if (m == null) continue;
                    var name = m.name;
                    if (name.Contains("Glow") || name.Contains("Eye") || name.Contains("Screen") || name.Contains("Glass") || name.Contains("Shadow") || name.Contains("Lit")) continue;
                    sum += SurfaceAlbedo.Of(m) * w;
                    weight += w;
                }
            }
            return weight > 0f ? sum / weight : Vector3.one * 0.4f;
        }

        /// <summary>The holes in the slabs the stairs go up through (the fill of the room below reaches up them).</summary>
        public static IEnumerable<(int floor, Rect hole)> Holes(LevelLayout layout)
        {
            foreach (var s in layout.Stairs) yield return (s.Floor, StairHoles.HoleOf(s));
        }

        void Adopt(LevelLayout layout)
        {
            Release();
            m_Layout = layout;
            m_Idle = false;
            if (layout?.Plan == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (s_Bound != null && s_Bound != this && s_Bound.m_Layout == layout) { m_Idle = true; return; }
            Open(layout.Plan, Holes(layout), Vector2.zero);
            m_Next = 0f;
        }

        /// <summary>A plan's fill at given levels of its rooms, set where the plan's corner is in the world (the picture tools: a room without a house).</summary>
        public static RoomFillField Show(HousePlan plan, Color[] levels, Vector2 origin)
        {
            var field = new RoomFillField();
            field.Open(plan, null, origin);
            field.m_Grid.Bake(levels, field.m_Cells);
            field.m_Buffer.SetData(field.m_Cells);
            return field;
        }

        void Open(HousePlan plan, IEnumerable<(int floor, Rect hole)> holes, Vector2 origin)
        {
            m_Grid = new RoomFill.Grid(plan, holes);
            m_Origin = origin;
            m_Cells = new uint[m_Grid.Count];
            m_Rooms = new Color[plan.Rooms.Count];
            m_Baked = new Color[m_Rooms.Length];
            for (int i = 0; i < m_Baked.Length; i++) m_Baked[i] = new Color(-1f, -1f, -1f); // (the first bake always happens)
            Shader.SetGlobalVector(OriginId, new Vector4(origin.x, origin.y, 0f, 0f));
            m_Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_Grid.Count, sizeof(uint)) { name = "RoomFill" };
            m_Buffer.SetData(m_Cells);
            s_Bound = this;
            FurnitureHeights.Clear(); // (another house's map, until this one's furniture is read)
            Shader.SetGlobalBuffer(CellsId, m_Buffer);
            Shader.SetGlobalVector(GridId, new Vector4(m_Grid.NX, m_Grid.NZ, m_Grid.Floors, 1f / HousePlan.Res));
            Shader.SetGlobalVector(HeightsId, new Vector4(LevelMetrics.FloorHeight, LevelMetrics.WallHeight + 0.05f, RoomFill.NormalOffset, RoomFill.MaxLevel));
            m_GiRooms = RoomRadiosity.Build(m_Grid, plan.Rooms.Count);
            LastBiggestRoom = 0;
            for (int i = 0; i < m_GiRooms.Length; i++) LastBiggestRoom = Mathf.Max(LastBiggestRoom, m_GiRooms[i].PatchCount);
            m_SurfaceKey = int.MinValue; // (this house's finishes and furniture are read once they have settled)
            m_GiProbes = new uint[m_Grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes];
            m_GiBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_GiProbes.Length, sizeof(uint)) { name = "RoomGI" };
            m_GiBuffer.SetData(m_GiProbes);
            Shader.SetGlobalBuffer(GiProbesId, m_GiBuffer);
            m_GiDirect = new uint[m_GiProbes.Length];
            m_GiDirectBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_GiDirect.Length, sizeof(uint)) { name = "RoomGIDirect" };
            m_GiDirectBuffer.SetData(m_GiDirect);
            Shader.SetGlobalBuffer(GiDirectId, m_GiDirectBuffer);
            var h = RoomRadiosity.Heights;
            Shader.SetGlobalVector(GiLayersId, new Vector4(h[0], h[1], h[2], RoomRadiosity.MaxLevel));
        }

        void Release()
        {
            if (m_Buffer != null)
            {
                if (s_Bound == this)
                {
                    Shader.SetGlobalVector(GridId, Vector4.zero); // (no floors: the pass reads nothing)
                    FurnitureHeights.Clear();
                    s_Bound = null;
                }
                m_Buffer.Dispose();
            }
            m_Buffer = null;
            m_Grid = null;
            // (a solve still running is left to finish into its own arrays, which nothing reads any more: waiting for it
            // here held the main thread for seconds when a house was taken down)
            m_GiTask = null;
            m_Faults = 0;
            m_GiBuffer?.Dispose();
            m_GiBuffer = null;
            m_GiDirectBuffer?.Dispose();
            m_GiDirectBuffer = null;
            m_GiDirect = null;
            m_GiRooms = null;
            m_GiProbes = null;
            m_Parts = m_Solving = null;
            m_WasSettled = false;
            m_Recombine.Clear();
            m_GiDirty = m_SurfaceStale = false;
            SurfaceAlbedo.Forget();
        }

        public void Dispose()
        {
            m_Idle = false;
            Release();
            m_Layout = null;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_EyeRoom = default;
            s_Strength = default;
            s_GIStrength = default;
            WindowGlow = ScreenGlow = default;
            NoMoonBounce = NoStandingBounce = default;
            LastSlowRooms = LastSolveInfo = "";
            MoonBounce = 1f;
            s_GIMode = s_Reread = default;
            LastSolveMs = default;
            LastBiggestRoom = Solves = default;
            s_Bound = default;
        }
    }
}
