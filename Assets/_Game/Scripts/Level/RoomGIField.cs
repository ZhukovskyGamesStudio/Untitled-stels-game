using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The house's solved bounce light for the picture (<see cref="RoomRadiosity"/>): solves every room under its own lamps,
    /// windows and screens off the main thread, puts the parts together again when a lamp changes (a switch, an alarm) and
    /// keeps them in the buffers the surfaces' shaders read (Art/Shaders/RoomGI.hlsl) with the plan's cells
    /// (<see cref="LightGrid"/>). Every peer, rendering only; ticked by <see cref="LightBudget"/> on the level's root.
    /// </summary>
    public sealed class RoomGIField : IDisposable
    {
        static readonly int CellsId = Shader.PropertyToID("_RoomGICells"), GridId = Shader.PropertyToID("_RoomGIGrid"),
            HeightsId = Shader.PropertyToID("_RoomGIHeights"), OriginId = Shader.PropertyToID("_RoomGIOrigin"),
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

        static readonly int LampWallRangeId = Shader.PropertyToID("_LampWallRange");

        /// <summary>
        /// The short spots that have no shadow map (<see cref="LightGrid.ShortLamp"/>) are shut in by the plan's walls
        /// (StealthWallBetween in the surfaces' shader). Off only for a comparison (scenario "leaks").
        /// </summary>
        public static bool ShutShortLamps
        {
            get => s_ShutShortLamps;
            set
            {
                s_ShutShortLamps = value;
                Shader.SetGlobalFloat(LampWallRangeId, value ? LightGrid.ShortLamp : 0f);
            }
        }
        static bool s_ShutShortLamps = true;

        /// <summary>What that rule says of a point of the world and a lamp — a wall or a slab of the plan between them (scenario "leaks"; false with no house).</summary>
        public static bool WallBetween(Vector3 point, Vector3 normal, Vector3 lamp)
        {
            var field = s_Bound;
            if (field == null || field.m_Grid == null) return false;
            var corner = new Vector3(field.m_Origin.x, 0f, field.m_Origin.y);
            return field.m_Grid.WallBetween(point - corner, normal, lamp - corner);
        }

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
        /// <summary>
        /// What comes up an open hatch out of its lit shaft (linear RGB, at the hole; StyleGrade.ShaftGlow): a soft emitter
        /// facing up in the hatch's room, as far as its lid is open (<see cref="ShaftHatch.OpenShareOf"/>).
        /// </summary>
        public static Vector3 ShaftGlow;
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
        public static void GlowsOf(Vector3 center, float yaw, List<RoomRadiosity.Glow> into, float width = LevelMetrics.WindowWidth)
        {
            var inward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var along = Vector3.Cross(Vector3.up, inward);
            int nx = Mathf.Max(1, Mathf.RoundToInt(width / GlowPiece)), ny = Mathf.Max(1, Mathf.RoundToInt(LevelMetrics.WindowHeight / GlowPiece));
            float w = width / nx, h = LevelMetrics.WindowHeight / ny;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                    into.Add(new RoomRadiosity.Glow
                    {
                        Position = center + along * ((i + 0.5f) * w - width * 0.5f) + Vector3.up * ((j + 0.5f) * h - LevelMetrics.WindowHeight * 0.5f) + inward * GlowInset,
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
        /// <summary>
        /// Development: the grey (linear albedo) an outer window's part of its wall has in the solve instead of its own
        /// (<see cref="RoomRadiosity.WindowAlbedo"/>); under 0 (the default): its own. To measure what the glass and the
        /// blinds send back beside a traced room (0.6: as wall, as until 2026-12-23). Set before the house is read (the
        /// room export's WINDOWALBEDO).
        /// </summary>
        public static float WindowAlbedo = -1f;
        /// <summary>Development: no bounced light through the doors of glass (as until 2026-12-23), to compare. Set before the house is read (the room export's SHUTGLASS=1).</summary>
        public static bool ShutGlassDoors;
        /// <summary>The cell sides of the house's glass doors the last read found (the room export prints it).</summary>
        public static int GlassDoorSides => s_Bound != null ? s_Bound.m_GlassDoors : 0;
        int m_GlassDoors;
        /// <summary>Development: the surfaces' colours changed under a standing house — read them and solve again.</summary>
        public static void RereadSurfaces()
        {
            s_Reread++;
            if (s_Bound != null) s_Bound.m_SurfaceStale = true; // (not settled from this moment: whoever waits for the light waits for the new solve)
        }

        /// <summary>Development: the bound field has light still to solve (surfaces to read, a solve waiting or running).</summary>
        public static bool GIBusy => s_GIStrength > 0f && s_Bound != null && (s_Bound.m_GiTask != null || s_Bound.m_GiDirty || s_Bound.m_SurfaceStale || s_Bound.m_Recombine.Count > 0);

        /// <summary>The bound house's bounce is solved and shown: <see cref="RoomLightAt(Vector3, out float)"/> answers with light, not with the zeros of a house still waiting for its solve.</summary>
        public static bool GIReady => s_GIStrength > 0f && s_Bound != null && s_Bound.m_Parts != null;

        /// <summary>
        /// The house of this seed has its bounce light to show (the loading waits for it: the ceilings lit from the first
        /// frame, not seconds later): solved, or given up after its retries; true when nothing is solved at all (no bounce
        /// in the style, no graphics device).
        /// </summary>
        public static bool LightReady(int seed) => SolveReady(seed) && LampBake.Settled(seed); // (and its lamp shadows baked)

        static bool SolveReady(int seed)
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

        /// <summary>How many rooms <see cref="RoomLightOf"/> answers for (0: no solve yet).</summary>
        public static int RoomsMetered => s_Bound?.m_Grid != null && s_Bound.m_Parts is { Metered: true } p ? p.Level.Length : 0;

        /// <summary>A room's mean light, and whether any of its own panels burn (0 ≤ room &lt; <see cref="RoomsMetered"/>).</summary>
        public static float RoomLightOf(int room, out bool lampsOn)
        {
            var field = s_Bound;
            lampsOn = field.m_Burning != null && room < field.m_Burning.Length && field.m_Burning[room];
            return field.m_Parts.Level[room];
        }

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
            // (every lamp of the room as it burns now — grid panels, carried or keys, and plain lamps: ten times a second)
            lampsOn = field.m_Burning != null && room < field.m_Burning.Length && field.m_Burning[room];
            return true;
        }

        /// <summary>
        /// Development: where the light of a room's burning ceiling lamps lands in the solve and what its surfaces send on
        /// (<see cref="RoomRadiosity.Room.Balance"/>), each lamp at the colour it burns with now; the lamps counted and
        /// their whole light (π × intensity for a flat panel: what the solve's surfaces can get at most). Null: no solve.
        /// </summary>
        public static float[,] BalanceOf(int room, out int lamps, out float given)
        {
            var burning = BurningIn(room, out given);
            lamps = burning?.Count ?? 0;
            return burning == null ? null : s_Bound.m_GiRooms[room].Balance(burning);
        }

        /// <summary>
        /// Development: <see cref="BalanceOf"/> in finer bands (<see cref="RoomRadiosity.Room.Bands"/>), with what each
        /// band sends in one bounce to points of the room's ceiling: <paramref name="offsets"/> (x, z) from its first
        /// burning lamp, <paramref name="lampAt"/>. Null: no solve, or no lamp burns there.
        /// </summary>
        public static float[,] BandsOf(int room, IReadOnlyList<Vector2> offsets, out Vector3 lampAt)
        {
            lampAt = default;
            var burning = BurningIn(room, out _);
            if (burning == null || burning.Count == 0) return null;
            lampAt = burning[0].Position;
            float ceiling = Mathf.Floor(lampAt.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight + LevelMetrics.WallHeight - 0.02f;
            var points = new List<Vector3>();
            foreach (var o in offsets) points.Add(new Vector3(lampAt.x + o.x, ceiling, lampAt.z + o.y));
            return s_Bound.m_GiRooms[room].Bands(burning, points, Vector3.down);
        }

        /// <summary>A room's burning ceiling lamps as the solve takes them, at the colour they burn with now, and their whole light; null: no solve.</summary>
        static List<RoomRadiosity.Lamp> BurningIn(int room, out float given)
        {
            given = 0f;
            var field = s_Bound;
            var plan = field?.m_Layout?.Plan;
            if (plan == null || field.m_GiRooms == null || room < 0 || room >= field.m_GiRooms.Length) return null;
            var burning = new List<RoomRadiosity.Lamp>();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null || lamp.Lamp == null || lamp.Dead) continue;
                var at = lamp.Lamp.transform.position;
                if (plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y - 0.5f), 0, plan.Floors - 1), new Vector2(at.x, at.z)) != room) continue;
                var output = lamp.Output;
                if (output.maxColorComponent <= 1e-4f) continue;
                var unit = UnitOf(lamp);
                unit.Color = new Vector3(output.r, output.g, output.b);
                burning.Add(unit);
                given += Mathf.PI * (output.r + output.g + output.b) / 3f * (unit.Pool > 0f ? LightMath.PoolGain(unit.Pool) : 1f);
            }
            return burning;
        }

        /// <summary>
        /// A ceiling lamp for the solve, in the light's own shape, at unit colour: the colour it burns with is multiplied
        /// in when it is shown. The shape is the cookie the lamp is drawn with — RoomLight.Apply, LightMath.PoolCookie: a
        /// flat panel's cosine, 2.26 of an even lamp's light straight down, none level with it or up; taken as an even
        /// point the floor's bounce came out too weak and the walls' too strong.
        /// </summary>
        static RoomRadiosity.Lamp UnitOf(RoomLight lamp)
        {
            var light = lamp.Lamp;
            bool spot = light.type == LightType.Spot;
            bool pooled = !spot && LightSource.LampPool > 0f && lamp.PoolCookie != null;
            bool soft = pooled || (LightSource.CeilingGlow > 0f && lamp.SoftCookie != null);
            return new RoomRadiosity.Lamp
            {
                Position = light.transform.position,
                Color = Vector3.one,
                Range = light.range,
                Outer = spot ? light.spotAngle : 0f,
                Inner = spot ? light.innerSpotAngle : 0f,
                Fixture = !spot,
                Up = soft ? LightMath.SoftCeilingShare : 0f,
                Pool = pooled ? LightSource.LampPool : 0f,
            };
        }

        /// <summary>
        /// The room's light on a surface as the surfaces' shader reads it (RoomGI.hlsl's RoomGIRead: the same cells, heights
        /// and weights, without its step toward the eye for a face standing in a wall): <paramref name="total"/> — all the
        /// probes carry there, <paramref name="direct"/> — of that, what comes straight from the fixtures the room carries.
        /// Linear, as lamps give light, times <see cref="GIStrength"/>. Development (the room export's samples, set beside
        /// the path tracer's); false outside the house's rooms or before a solve.
        /// </summary>
        public static bool LightAt(Vector3 point, Vector3 normal, out Vector3 total, out Vector3 direct)
        {
            total = direct = Vector3.zero;
            var field = s_Bound;
            var grid = field?.m_Grid;
            if (grid == null || field.m_GiProbes == null || s_GIStrength <= 0f) return false;
            var q = point + normal * LightGrid.NormalOffset;
            int f = Mathf.FloorToInt(q.y / LevelMetrics.FloorHeight);
            float gx = (q.x - field.m_Origin.x) / HousePlan.Res, gz = (q.z - field.m_Origin.y) / HousePlan.Res;
            int x = Mathf.FloorToInt(gx), z = Mathf.FloorToInt(gz);
            if (grid.RoomAt(f, x, z) < 0) return false;
            float h = q.y - f * LevelMetrics.FloorHeight;
            // (in the slab there is none, unless an atrium goes on up)
            if (h > LevelMetrics.WallHeight + 0.15f && (grid.Cells[RoomRadiosity.CellIndex(grid, f, x, z)] & LightGrid.OpenUp) == 0u) return true;
            float tx = gx - x - 0.5f, tz = gz - z - 0.5f;
            int sx = tx >= 0f ? 1 : -1, sz = tz >= 0f ? 1 : -1;
            tx = Mathf.Abs(tx);
            tz = Mathf.Abs(tz);
            bool openX = grid.Opens(f, x, z, sx, 0), openZ = grid.Opens(f, x, z, 0, sz);
            bool openD = (openX && grid.Opens(f, x + sx, z, 0, sz)) || (openZ && grid.Opens(f, x, z + sz, sx, 0));
            var heights = RoomRadiosity.Heights;
            int lo = h < heights[1] ? 0 : 1;
            float k = Mathf.Clamp01((h - heights[lo]) / (heights[lo + 1] - heights[lo]));
            var sq = Vector3.Scale(normal, normal);
            int ax = normal.x >= 0f ? 0 : 1, ay = normal.y >= 0f ? 2 : 3, az = normal.z >= 0f ? 4 : 5;
            // (one probe, the ambient cube: each axis weighed by the normal's square along it)
            Vector3 Probe(uint[] from, int layer, int cx, int cz)
            {
                int at = RoomRadiosity.ProbeIndex(grid, f, layer, cx, cz) * RoomRadiosity.Axes;
                return RoomRadiosity.Unpack(from[at + ax]) * sq.x + RoomRadiosity.Unpack(from[at + ay]) * sq.y + RoomRadiosity.Unpack(from[at + az]) * sq.z;
            }
            Vector3 Layer(uint[] from, int layer)
            {
                var c = Probe(from, layer, x, z);
                var cx = openX ? Probe(from, layer, x + sx, z) : c;
                var cz = openZ ? Probe(from, layer, x, z + sz) : c;
                var cd = openD ? Probe(from, layer, x + sx, z + sz) : (cx + cz) * 0.5f;
                return Vector3.Lerp(Vector3.Lerp(c, cx, tx), Vector3.Lerp(cz, cd, tx), tz);
            }
            Vector3 Read(uint[] from) => from == null ? Vector3.zero : Vector3.Lerp(Layer(from, lo), Layer(from, lo + 1), k) * s_GIStrength;
            total = Read(field.m_GiProbes);
            direct = Vector3.Min(Read(field.m_GiDirect), total);
            return true;
        }

        /// <summary>The sum of r+g+b over 3 of the first <paramref name="count"/> values.</summary>
        static float SumOf(Vector3[] values, int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += (values[i].x + values[i].y + values[i].z) / 3f;
            return sum;
        }

        // The field whose buffers the shaders read now. The old level's root still ticks for a while after the next house
        // stood up (it adopts that layout too) and is destroyed later: its release must not take the globals from the new one.
        static RoomGIField s_Bound;
        bool m_Idle; // (another field draws this house: this one takes over if that one is released)

        LevelLayout m_Layout;
        LightGrid m_Grid;
        GraphicsBuffer m_Buffer;
        bool[] m_Burning; // (per room: one of its lamps burns)
        // what the lamps were last walked at (RoomLight.StateVersion), for which parts / which house and array: walked again
        // only when one of them changed (five hundred lamps a hospital, ten times a second, burning as they did)
        int m_LampsVersion, m_BurningVersion;
        Parts m_LampsOf;
        LevelLayout m_BurningOf;
        bool[] m_BurningInto;
        float m_Next;
        RoomRadiosity.Room[] m_GiRooms;
        GraphicsBuffer m_GiBuffer;
        uint[] m_GiProbes; // (the whole house's light, then the same again without the fixtures' straight part: what a surface that walks the fixtures itself reads — RoomGI.hlsl)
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
            public int[] ShaftRoom;          // [hatch: the entry, the exit]: its room (−1: none)
            public Vector3[][] Shaft;        // [hatch][probe × axis]: under what comes up it at unit colour; null: nothing
            public Vector3[] ShaftShown;     // [hatch]: the colour last combined at
            public StandingLamp[] Standing;  // the standing lamps of the solve
            public int[] StandingRoom;       // [lamp]: the room it stands in
            public Vector3[][] Down, Up;     // [lamp][probe × axis]: what its drawn cone sends on, what its shade's top sends up — at unit colour; null: nothing
            public Vector3[] DownShown, UpShown; // [lamp]: the colours last combined at
        }
        Parts m_Parts, m_Solving; // (what the probes are combined from; what the solve running now fills)
        Vector3[] m_Sum = new Vector3[0];
        readonly HashSet<int> m_Recombine = new();
        static readonly RoomRadiosity.Lamp[] NoLamps = new RoomRadiosity.Lamp[0];
        /// <summary>The house's hatches down to its lit shafts, as <see cref="Parts.Shaft"/> counts them.</summary>
        static readonly int[] ShaftKeys = { OpenKeys.Shaft, OpenKeys.ExitShaft };
        int m_SurfaceKey = int.MinValue; // (the decor's version and the furniture's count the surfaces were read at)
        float m_SurfaceAt;
        bool m_SurfaceStale;
        int m_Finishes, m_Furnished;
        float m_ReadMs;
        /// <summary>
        /// The heights the furniture's parts are met at from above, a cell's points in a row; where the lowest part met at
        /// each point starts; whose paint is met (kept between reads: a house is read a few times as it fills).
        /// </summary>
        float[] m_Heights, m_Lows;
        int[] m_Owners;
        float m_RetryAt; // after a failed solve: try again then, not every frame
        int m_Faults;
        const int MaxFaults = 3;
        Vector2 m_Origin;

        /// <summary>Puts the rooms' light together as their lamps burn now, and solves what changed under it.</summary>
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
            TellSky();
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
            if (RoomLight.StateVersion != m_BurningVersion || m_Layout != m_BurningOf || m_Burning != m_BurningInto)
            {
                m_BurningVersion = RoomLight.StateVersion;
                m_BurningOf = m_Layout;
                m_BurningInto = m_Burning;
                Burning(m_Layout, m_Burning);
            }
        }

        /// <summary>Which rooms of a house have a ceiling lamp burning, by the lamps that stand in the world (<see cref="RoomLight.All"/>).</summary>
        public static bool[] Burning(LevelLayout layout, bool[] rooms = null)
        {
            var plan = layout.Plan;
            if (rooms == null) rooms = new bool[plan.Rooms.Count];
            else Array.Clear(rooms, 0, rooms.Length);
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null) continue;
                // (a ceiling lamp hangs where it was built: its room is looked up once — five hundred a hospital, ten times a second)
                if (lamp.SpaceOf != layout)
                {
                    var at = lamp.Lamp != null ? lamp.Lamp.transform.position : lamp.transform.position;
                    lamp.Space = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(at.y - 0.5f), 0, plan.Floors - 1), new Vector2(at.x, at.z));
                    lamp.SpaceOf = layout;
                }
                if (lamp.Space >= 0 && lamp.Space < rooms.Length && lamp.Output.maxColorComponent > 0f) rooms[lamp.Space] = true;
            }
            return rooms;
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
            foreach (var (center, yaw, width) in LevelGeometry.WindowSpots(m_Layout))
            {
                var inside = center + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (HousePlan.Res * 0.5f);
                int room = plan.SpaceAt(Mathf.Clamp(LevelLayout.FloorOf(center.y), 0, plan.Floors - 1), new Vector2(inside.x, inside.z));
                if (room < 0 || room >= n) continue;
                GlowsOf(center, yaw, glows[room] ??= new List<RoomRadiosity.Glow>(), width);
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
                var unit = UnitOf(lamp);
                lamps[room][g].Add(unit);
                // (a ceiling grid's panels: those without a Light of their own light the probes themselves; one with a
                // Light does while the light budget has it out — Recombine)
                // (with the one light path no ceiling lamp is drawn as a light, the big lamp neither: LampBake)
                if (lamp.Carried) carried[room][g].Add(unit);
                else if (lamp.IsPanel || LampBake.Wanted) (parts.Keys[room] ??= new List<(RoomLight, RoomRadiosity.Lamp)>()).Add((lamp, unit));
            }
            // the open hatches' light, each in its hatch's room
            var shaftGlow = new RoomRadiosity.Glow[ShaftKeys.Length][];
            parts.ShaftRoom = new int[ShaftKeys.Length];
            parts.Shaft = new Vector3[ShaftKeys.Length][];
            parts.ShaftShown = new Vector3[ShaftKeys.Length];
            for (int i = 0; i < ShaftKeys.Length; i++)
            {
                var hole = i == 0 ? m_Layout.HatchPosition : m_Layout.ExitHatchPosition;
                int room = i == 0 ? m_Layout.EntryRoom : m_Layout.ExitRoom;
                parts.ShaftRoom[i] = room >= 0 && room < n ? room : -1;
                parts.ShaftShown[i] = new Vector3(-1f, -1f, -1f);
                const float side = 2f * Basement.ShaftHalf;
                // (over the lid's frame, whose cells the solve has as furniture)
                shaftGlow[i] = new[] { new RoomRadiosity.Glow { Position = hole + Vector3.up * 0.2f, Normal = Vector3.up, Area = side * side } };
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
                            if (!room.Direct(one, light, LampBake.Unhidden)) continue;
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
                        if (room.Direct(carried[r][g], direct, LampBake.Unhidden)) parts.Direct[r][g] = direct;
                    }
                    if (glows[r] != null)
                        Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = glows[r] }, null, local => parts.Glow[r] = local);
                    if (glows[r] != null && beam.sqrMagnitude > 0.5f)
                        Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = glows[r], Beam = beam }, null, local => parts.Moon[r] = local);
                    if (screens[r] != null)
                        Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = screens[r] }, null, local => parts.Screen[r] = local);
                    for (int i = 0; i < shaftGlow.Length; i++)
                    {
                        int hatch = i;
                        if (parts.ShaftRoom[i] == r)
                            Queue(new RoomRadiosity.Room.Part { Lamps = NoLamps, Glows = shaftGlow[i] }, null, local => parts.Shaft[hatch] = local);
                    }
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
                    // (a room joined only by a door of glass: no lamp's own light is counted through its panes — the lamps
                    // with a light are drawn through them, the panels nothing draws are not)
                    var clear = new bool[beyond.Count];
                    for (int k = 0; k < room.LinkCount; k++)
                    {
                        int b = beyond.IndexOf(room.LinkTo(k).room);
                        if (b >= 0 && room.LinkShare(k) >= 1f) clear[b] = true;
                    }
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
                                incoming[k] = from[g][theirs] * room.LinkShare(k);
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
                            // (with the doors' map that light is in the map, as every fixture's is: LampBake — not
                            // when the bake gave up and the light is solved again as the game has it)
                            if (beyondCarried.Count > 0 && clear[b] && !LampBake.Unhidden)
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
            // (the lamps as they burn: walked only when one changed since, or the parts are new — what they read is all in the version)
            if (RoomLight.StateVersion != m_LampsVersion || parts != m_LampsOf)
            {
                m_LampsVersion = RoomLight.StateVersion;
                m_LampsOf = parts;
                RecombineLamps(parts);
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
                // (as strong as it is outside: the eye's share of it changes from room to room, the rooms' light does not)
                var c = moonLight.color.linear * (moonLight.intensity / Mathf.Max(0.01f, LightSource.MoonShare));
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
            // the hatches as far as they stand open (in steps of a tenth: a swinging lid is not combined anew every frame)
            for (int i = 0; parts.Shaft != null && i < parts.Shaft.Length; i++)
            {
                if (parts.Shaft[i] == null) continue;
                var up = Vector3.Max(ShaftGlow, Vector3.zero) * (Mathf.Round(ShaftHatch.OpenShareOf(ShaftKeys[i]) * 10f) * 0.1f);
                if ((up - parts.ShaftShown[i]).sqrMagnitude < 1e-8f) continue;
                parts.ShaftShown[i] = up;
                m_Recombine.Add(parts.ShaftRoom[i]);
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

        /// <summary>The rooms whose lamps' colours or carried panels changed, marked for <see cref="Combine"/> (<see cref="Recombine"/>).</summary>
        void RecombineLamps(Parts parts)
        {
            for (int r = 0; r < parts.Rooms.Length; r++)
            {
                var group = parts.Lamps[r];
                for (int g = 0; g < group.Count; g++)
                {
                    var lamp = group[g];
                    var colour = Vector3.zero;
                    if (lamp != null && lamp.isActiveAndEnabled)
                    {
                        // (steady: what the lamp gives without flicker or the alarm's pulse)
                        var output = lamp.Output;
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
                    var output = lamp.Output;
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
                        // (the grids' panels alone, as ever: with the one light path the big lamps are among these too —
                        // LampBake — and the eye would meter their rooms brighter than without it)
                        if (!lamp.IsPanel) continue;
                        var output = lamp.Output;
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
                    var output = lamp.Output;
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
            int bounceFrom = m_GiProbes.Length / 2;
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
                for (int i = 0; parts.Shaft != null && i < parts.Shaft.Length; i++)
                    if (parts.ShaftRoom[i] == r) Add(parts.Shaft[i], Vector3.Max(parts.ShaftShown[i], Vector3.zero));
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
                        m_GiProbes[bounceFrom + at + a] = RoomRadiosity.Pack(Vector3.Max(m_Sum[p * axes + a] - m_SumDirect[p * axes + a], Vector3.zero));
                        m_GiDirect[at + a] = RoomRadiosity.Pack(m_SumDirect[p * axes + a]);
                    }
                }
                if (first || parts.Spans[r] == null) continue;
                foreach (var (from, span) in parts.Spans[r])
                {
                    m_GiBuffer.SetData(m_GiProbes, from * axes, from * axes, span * axes);
                    m_GiBuffer.SetData(m_GiProbes, bounceFrom + from * axes, bounceFrom + from * axes, span * axes);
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
            if (m_Moon == null) m_Moon = SkyLight();
            return m_Moon;
        }

        /// <summary>The scene's one parallel light (the sun or the moon), looked for among the lights the game counts; null when there is none.</summary>
        internal static Light SkyLight()
        {
            foreach (var s in LightSource.All)
            {
                if (s == null) continue;
                var l = s.Light; // (its own, kept: no GetComponent per light while there is no moon)
                if (l != null && l.type == LightType.Directional) return l;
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
            // the outer windows: no finish lies over one, and it is no wall — its part of the wall sends back what its
            // blinds and glass do (RoomRadiosity.WindowAlbedo). A wall's piece is a cell wide and about WallStep tall, a
            // window covers some of it: the piece is that much the window's grey.
            var panes = new List<(Vector3 center, Vector3 inward, float width)>();
            foreach (var (center, yaw, width) in LevelGeometry.WindowSpots(m_Layout))
                panes.Add((center, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, width));
            float paneGrey = WindowAlbedo >= 0f ? WindowAlbedo : RoomRadiosity.WindowAlbedo;
            // (a storey's pieces; the lower storey of a hall of several is cut a little taller, its windows' share 2 % short)
            float pieceHeight = LevelMetrics.WallHeight / Mathf.Max(1, Mathf.RoundToInt(LevelMetrics.WallHeight / RoomRadiosity.WallStep));
            Vector3? Finish(Vector3 p, Vector3 n)
            {
                var own = Own(p, n);
                if (Mathf.Abs(n.y) > 0.5f) return own;
                foreach (var (center, inward, width) in panes)
                {
                    float cover = RoomRadiosity.WindowCover(p - center, n, inward, width, res, pieceHeight);
                    if (cover > 0f) return Vector3.Lerp(own ?? Vector3.one * RoomRadiosity.WallAlbedo, Vector3.one * paneGrey, cover);
                }
                return own;
            }
            Vector3? Own(Vector3 p, Vector3 n)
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

            // the furniture: every solid part of a placed piece is met from straight above at a lattice of points; a cell those
            // points mostly cover is a box as high as what is met there on the average, the colour what is seen from above
            const int side = RoomRadiosity.TopSamples, per = side * side;
            float step = res / side;
            var bottom = new float[grid.Count];
            var top = new float[grid.Count];
            var albedo = new Vector3[grid.Count];
            if (m_Heights == null || m_Heights.Length != grid.Count * per)
            {
                m_Heights = new float[grid.Count * per];
                m_Lows = new float[grid.Count * per];
                m_Owners = new int[grid.Count * per];
            }
            else { Array.Clear(m_Heights, 0, m_Heights.Length); Array.Clear(m_Owners, 0, m_Owners.Length); }
            float[] heights = m_Heights; // (over the storey's floor; 0: nothing met)
            float[] lows = m_Lows;       // (where the lowest part met there starts, over the floor; read only where something is met)
            int[] owners = m_Owners;     // (whose paint is met there: its place in paints, from 1)
            var paints = new List<Vector3>();
            var touched = new List<int>();
            var down = new Ray(Vector3.zero, Vector3.down);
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
                int paint = 0;
                foreach (var col in prop.GetComponentsInChildren<Collider>())
                {
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    var b = col.bounds;
                    int f = FloorOfY(b.min.y + 0.1f);
                    float y0 = f * LevelMetrics.FloorHeight;
                    if (b.max.y - y0 < 0.25f || b.min.y - y0 > LevelMetrics.WallHeight * 0.8f) continue; // (low things on the floor, things on the ceiling; a desk's thin top counts)
                    float from = b.max.y + 0.05f, reach = b.size.y + 0.1f, low = Mathf.Max(b.min.y - y0, 0f);
                    int x1 = Mathf.Min(grid.NX * side - 1, Mathf.FloorToInt(b.max.x / step - 0.5f)), z1 = Mathf.Min(grid.NZ * side - 1, Mathf.FloorToInt(b.max.z / step - 0.5f));
                    for (int sx = Mathf.Max(0, Mathf.CeilToInt(b.min.x / step - 0.5f)); sx <= x1; sx++)
                        for (int sz = Mathf.Max(0, Mathf.CeilToInt(b.min.z / step - 0.5f)); sz <= z1; sz++)
                        {
                            int x = sx / side, z = sz / side;
                            if (grid.RoomAt(f, x, z) < 0) continue;
                            down.origin = new Vector3((sx + 0.5f) * step, from, (sz + 0.5f) * step);
                            if (!col.Raycast(down, out var hit, reach)) continue;
                            int c = Cell(f, x, z), s = c * per + (sz - z * side) * side + sx - x * side;
                            // (top is only a mark here: the cell is met; its heights come below, when every piece is in)
                            if (top[c] == 0f) { top[c] = 1f; touched.Add(c); }
                            if (heights[s] == 0f || low < lows[s]) lows[s] = low;
                            float h = Mathf.Max(hit.point.y - y0, 0.001f);
                            if (h <= heights[s]) continue;
                            if (paint == 0) { paints.Add(PaintOf(prop)); paint = paints.Count; }
                            heights[s] = h;
                            owners[s] = paint;
                        }
                }
            }
            foreach (int c in touched)
            {
                int f = c / (grid.NX * grid.NZ), z = c % (grid.NX * grid.NZ) / grid.NX, x = c % grid.NX;
                int walls = (grid.Opens(f, x, z, -1, 0) ? 0 : 1) | (grid.Opens(f, x, z, 1, 0) ? 0 : 2) | (grid.Opens(f, x, z, 0, -1) ? 0 : 4) | (grid.Opens(f, x, z, 0, 1) ? 0 : 8);
                float h = RoomRadiosity.TopOf(heights, c * per, walls);
                if (h <= 0f) { top[c] = 0f; continue; } // (a corner of something: no box)
                top[c] = f * LevelMetrics.FloorHeight + h;
                bottom[c] = f * LevelMetrics.FloorHeight + RoomRadiosity.BottomOf(heights, lows, c * per);
                var sum = Vector3.zero;
                int met = 0;
                for (int i = c * per; i < (c + 1) * per; i++)
                    if (owners[i] > 0) { sum += paints[owners[i] - 1]; met++; }
                albedo[c] = sum / met;
                furnished++;
            }
            var glassDoors = ShutGlassDoors ? null : GlassDoors(m_Layout, grid);
            m_GlassDoors = s_GIMode == 2 ? 0 : glassDoors?.Count ?? 0;
            CrawlWays(m_Layout, grid, ref glassDoors);
            var things = new RoomRadiosity.Surfaces { Finish = Finish, Bottom = bottom, Top = top, Albedo = albedo, Panes = glassDoors };
            try { m_GiTask?.Wait(); } // (none runs: ReadSurfaces waits for it; kept for safety)
            catch (AggregateException e) { Debug.LogException(e); }
            if (s_GIMode == 1) things = new RoomRadiosity.Surfaces { Finish = Finish, Panes = glassDoors };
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

        /// <summary>
        /// The house's doors of glass between two rooms, as the solve takes them (<see cref="RoomRadiosity.Surfaces.Panes"/>):
        /// the sliding doors whose panes cast no shadow — the lamps' own light is drawn through them shut, so the bounced
        /// light follows, as much as the panes' share of the doorway and their satin glass let by. Not in a house
        /// furnished as derelict: its leaf is a steel plate. Read off the doors as built (main thread).
        /// </summary>
        static Dictionary<(int f, int x, int z, int axis), (float passes, float returns, float sill, float head)> GlassDoors(LevelLayout layout, LightGrid grid)
        {
            if (layout?.Plan == null || VisualStyles.HouseFamily == Stealth.Configs.ModelFamily.Derelict) return null;
            Dictionary<(int, int, int, int), (float, float, float, float)> panes = null;
            var sides = new List<(int x, int z, int axis)>();
            for (int i = 0; i < layout.AutoDoors.Count && i < layout.DoorLooks.Count; i++)
            {
                if (layout.DoorLooks[i].Kind != DoorKind.Slide) continue;
                var d = layout.DoorwayOf(i);
                if (d.RoomA < 0 || d.RoomB < 0 || d.Wall < 0 || d.Wall >= layout.Plan.Walls.Count || layout.Plan.Walls[d.Wall].Shaped) continue;
                var door = AutoDoor.ByIndex(i);
                if (door == null) continue;
                float glass = 0f;
                foreach (var r in door.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.shadowCastingMode != ShadowCastingMode.Off || !r.gameObject.name.StartsWith("Glass")) continue;
                    if (r.sharedMaterial == null || !r.sharedMaterial.name.Contains("Glass")) continue;
                    if (!r.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh == null) continue;
                    // (a pane is thin: its face is its two longer sides — the leaf may stand along x or z, shut or slid
                    // aside; a leaf's two panes are one mesh, the rail between them counted in: 5 % over)
                    var s = r.bounds.size;
                    glass += s.x * s.y * s.z / Mathf.Max(1e-4f, Mathf.Min(s.x, Mathf.Min(s.y, s.z)));
                }
                if (glass <= 0f) continue;
                sides.Clear();
                RoomRadiosity.DoorSides(d.Position, d.Rotation * Vector3.right, d.Width, sides);
                OnlyBetween(sides, d, grid);
                if (sides.Count == 0) continue;
                float share = Mathf.Min(RoomRadiosity.SatinPasses, glass * RoomRadiosity.SatinPasses / (sides.Count * HousePlan.Res * LevelMetrics.DoorHeight));
                panes ??= new Dictionary<(int, int, int, int), (float, float, float, float)>();
                foreach (var c in sides) panes[(d.Floor, c.x, c.z, c.axis)] = (share, RoomRadiosity.GlassDoorAlbedo, 0f, LevelMetrics.DoorHeight);
            }
            return panes;
        }

        /// <summary>
        /// The crawl ways, holes and gaps in the walls between two rooms, added to the doors of glass as holes of their own
        /// width and height (<see cref="RoomRadiosity.Surfaces.Panes"/>): to the grid they are wall (nobody walks through),
        /// but a lit room's light comes through them. A grille in its place keeps its slats' share; one taken off counts
        /// from the next time the house's surfaces are read (a third more light through a hole of one and a half square metres).
        /// </summary>
        static void CrawlWays(LevelLayout layout, LightGrid grid, ref Dictionary<(int f, int x, int z, int axis), (float passes, float returns, float sill, float head)> panes)
        {
            if (layout?.Plan == null || ActiveLevel.Root == null) return;
            var off = new HashSet<int>();
            foreach (var g in ActiveLevel.Root.GetComponentsInChildren<VentGrille>(true))
                if (g.Off) off.Add(g.Index);
            var sides = new List<(int x, int z, int axis)>();
            for (int i = 0; i < layout.Doorways.Count; i++)
            {
                var d = layout.Doorways[i];
                if (d.Kind is not (EdgeType.Vent or EdgeType.Hole or EdgeType.Squeeze)) continue;
                if (d.RoomA < 0 || d.RoomB < 0 || d.Wall < 0 || d.Wall >= layout.Plan.Walls.Count || layout.Plan.Walls[d.Wall].Shaped) continue;
                sides.Clear();
                float width = LevelMetrics.OpeningWidth(d.Kind);
                RoomRadiosity.DoorSides(d.Position, d.Rotation * Vector3.right, width, sides);
                OnlyBetween(sides, d, grid);
                if (sides.Count == 0) continue;
                // (the hole stands on whole cells: what it is narrower than they are is wall)
                float share = Mathf.Min(1f, LevelMetrics.ClearWidth(width) / (sides.Count * HousePlan.Res));
                bool vent = d.Kind == EdgeType.Vent;
                float free = share * (vent && !off.Contains(i) ? LampBakeDoors.Grille : 1f);
                float sill = !vent ? 0f : d.High ? LevelMetrics.HighVentSill : LevelMetrics.VentSill;
                float head = vent ? sill + LevelMetrics.VentHeight : d.Kind == EdgeType.Hole ? LevelMetrics.HoleHeight : LevelMetrics.DoorHeight;
                panes ??= new Dictionary<(int, int, int, int), (float, float, float, float)>();
                foreach (var c in sides) panes.TryAdd((d.Floor, c.x, c.z, c.axis), (free, (1f - free) * RoomRadiosity.WallAlbedo, sill, head));
            }
        }

        /// <summary>Leaves only the cell sides between the doorway's own two rooms: on a short wall the clear width may reach past its end.</summary>
        static void OnlyBetween(List<(int x, int z, int axis)> sides, Doorway d, LightGrid grid) => sides.RemoveAll(c =>
        {
            int a = grid.RoomAt(d.Floor, c.x, c.z), b = grid.RoomAt(d.Floor, c.axis == 0 ? c.x + 1 : c.x, c.axis == 0 ? c.z : c.z + 1);
            return !((a == d.RoomA && b == d.RoomB) || (a == d.RoomB && b == d.RoomA));
        });

        /// <summary>
        /// A piece's colour: its drawn materials' albedos weighed by the size of the parts that wear them. Lights, screens
        /// and what is seen through are left out (what stands behind a pane or a cover sends the light back, taken as the
        /// rest of the piece); a piece of nothing else is what its panes send back.
        /// </summary>
        static Vector3 PaintOf(GameObject prop)
        {
            Vector3 sum = Vector3.zero, clearSum = Vector3.zero;
            float weight = 0f, clearWeight = 0f;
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
                    if (SurfaceAlbedo.SeeThrough(m)) { clearSum += SurfaceAlbedo.Of(m) * w; clearWeight += w; continue; }
                    sum += SurfaceAlbedo.Of(m) * w;
                    weight += w;
                }
            }
            return weight > 0f ? sum / weight : clearWeight > 0f ? clearSum / clearWeight : Vector3.one * 0.4f;
        }

        /// <summary>The holes in the slabs the stairs go up through (the light of the room below reaches up them).</summary>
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

        /// <summary>A plan whose every room is lit by this much bounce, set where the plan's corner is in the world (the picture tools: a room without a house, nothing solved).</summary>
        public static RoomGIField Show(HousePlan plan, Vector3 light, Vector2 origin)
        {
            var field = new RoomGIField();
            field.Open(plan, null, origin);
            Array.Fill(field.m_GiProbes, RoomRadiosity.Pack(light));
            field.m_GiBuffer.SetData(field.m_GiProbes);
            return field;
        }

        void Open(HousePlan plan, IEnumerable<(int floor, Rect hole)> holes, Vector2 origin)
        {
            m_Grid = new LightGrid(plan, holes);
            m_Origin = origin;
            m_Burning = new bool[plan.Rooms.Count];
            Shader.SetGlobalVector(OriginId, new Vector4(origin.x, origin.y, 0f, 0f));
            m_Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_Grid.Count, sizeof(uint)) { name = "RoomCells" };
            m_Buffer.SetData(m_Grid.Cells);
            s_Bound = this;
            FurnitureHeights.Clear(); // (another house's map, until this one's furniture is read)
            Shader.SetGlobalBuffer(CellsId, m_Buffer);
            LampFixtures.Rest(); // (while a house has no fixtures' list it still gives the shaders that list's buffers)
            Shader.SetGlobalVector(GridId, new Vector4(m_Grid.NX, m_Grid.NZ, m_Grid.Floors, 1f / HousePlan.Res));
            Shader.SetGlobalVector(HeightsId, new Vector4(LevelMetrics.FloorHeight, LevelMetrics.WallHeight + 0.05f, LightGrid.NormalOffset, 0f));
            Shader.SetGlobalFloat(LampWallRangeId, s_ShutShortLamps ? LightGrid.ShortLamp : 0f);
            m_GiRooms = RoomRadiosity.Build(m_Grid, plan.Rooms.Count);
            LastBiggestRoom = 0;
            for (int i = 0; i < m_GiRooms.Length; i++) LastBiggestRoom = Mathf.Max(LastBiggestRoom, m_GiRooms[i].PatchCount);
            m_SurfaceKey = int.MinValue; // (this house's finishes and furniture are read once they have settled)
            m_GiProbes = new uint[2 * m_Grid.Count * RoomRadiosity.Layers * RoomRadiosity.Axes];
            m_GiBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_GiProbes.Length, sizeof(uint)) { name = "RoomGI" };
            m_GiBuffer.SetData(m_GiProbes);
            Shader.SetGlobalBuffer(GiProbesId, m_GiBuffer);
            m_GiDirect = new uint[m_GiProbes.Length / 2];
            m_GiDirectBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, m_GiDirect.Length, sizeof(uint)) { name = "RoomGIDirect" };
            m_GiDirectBuffer.SetData(m_GiDirect);
            Shader.SetGlobalBuffer(GiDirectId, m_GiDirectBuffer);
            var h = RoomRadiosity.Heights;
            Shader.SetGlobalVector(GiLayersId, new Vector4(h[0], h[1], h[2], RoomRadiosity.MaxLevel));
        }

        Vector3 m_SkyFrom;            // the way the sky's light went when its cells were last asked for (zero: never)
        (int openings, int holes) m_SkyWays; // and how many openings the plan's walls, and holes its slabs, had by then
        System.Threading.Tasks.Task<(bool[] lit, bool[] dark)> m_SkyTask;
        bool[] m_SkyDark;             // the rooms that light falls into nowhere (null: not known yet)
        int m_SkyBatches = -1;        // the furniture's merge they were last told to

        /// <summary>
        /// The cells the light in the sky cannot fall into, told to the shader (<see cref="LightGrid.NoSky"/>), and the rooms
        /// it falls into nowhere, whose furniture that light then need not draw into its shadow map (<see cref="PropBatches.TellSky"/>).
        /// Worked out off the main thread once a house and again when that light turns or a breach or a hole is knocked in
        /// the house (what was known holds until the new answer is there, a fraction of a second).
        /// </summary>
        void TellSky()
        {
            if (m_SkyTask != null)
            {
                if (!m_SkyTask.IsCompleted) return;
                if (m_SkyTask.IsFaulted) Debug.LogException(m_SkyTask.Exception);
                var (lit, dark) = m_SkyTask.IsFaulted ? default : m_SkyTask.Result; // (failed: the light may fall anywhere)
                m_SkyTask = null;
                m_Grid.TellSky(lit);
                m_Buffer.SetData(m_Grid.Cells);
                m_SkyDark = dark;
                m_SkyBatches = -1;
            }
            var sky = MoonLight();
            if (m_Layout?.Plan == null || sky == null) return;
            if (m_SkyBatches != PropBatches.Version && PropBatches.Complete)
            {
                m_SkyBatches = PropBatches.Version;
                PropBatches.TellSky(m_SkyDark, sky);
            }
            var from = sky.transform.forward;
            var plan = m_Layout.Plan;
            var standing = ActiveLevel.Layout; // (the holes knocked are the standing house's: none of them for a house solved ahead)
            var holes = standing == m_Layout ? ActiveLevel.Shell?.FloorHoles : null;
            var ways = (plan.Openings.Count, holes?.Count ?? 0);
            if (from == m_SkyFrom && ways == m_SkyWays) return;
            m_SkyFrom = from;
            m_SkyWays = ways;
            var (layout, grid) = (m_Layout, m_Grid);
            var openings = new List<PlanOpening>(plan.Openings); // (copies: a breach may be knocked while it is worked out)
            var knocked = holes?.ToArray();
            m_SkyTask = System.Threading.Tasks.Task.Run(() =>
            {
                var lit = SkyRooms.Lit(layout, grid, from, openings, knocked);
                return (lit, SkyRooms.Dark(grid, lit, layout.Plan.Rooms.Count));
            });
        }

        void Release()
        {
            m_SkyFrom = Vector3.zero;
            m_SkyWays = default;
            m_SkyTask = null;
            m_SkyDark = null;
            m_SkyBatches = -1;
            if (m_Buffer != null)
            {
                if (s_Bound == this)
                {
                    Shader.SetGlobalVector(GridId, Vector4.zero); // (no floors: the pass reads nothing)
                    FurnitureHeights.Clear();
                    LampBake.Clear(); // (the house's baked lamp shadows go with it)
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
            m_Heights = m_Lows = null;
            m_Owners = null;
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
            s_GIStrength = default;
            s_ShutShortLamps = true;
            WindowGlow = ScreenGlow = ShaftGlow = default;
            NoMoonBounce = NoStandingBounce = default;
            LastSlowRooms = LastSolveInfo = "";
            MoonBounce = 1f;
            s_GIMode = s_Reread = default;
            WindowAlbedo = -1f;
            ShutGlassDoors = false;
            LastSolveMs = default;
            LastBiggestRoom = Solves = default;
            s_Bound = default;
        }
    }
}
