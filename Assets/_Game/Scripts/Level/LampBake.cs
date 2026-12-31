using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The house's lamp shadows baked as it is put up (the game's lighting since 2026-12-27; rendering only, every peer): for every point of a grid in the air (<see cref="LampBakeGrid"/>, 12.5 cm) the share
    /// of its room's burning ceiling fixtures' light that arrives past the walls and the furniture, found by the software
    /// ray tracer (<see cref="LampBaker"/>) over what stands still — the merged house, its shadow meshes, the furniture
    /// that draws itself; no doors' leaves, lifts, robots, loot or people. The surface shader (SurfaceLighting.hlsl) reads
    /// the map where it lights a pixel by the ceiling fixtures of the pixel's own room, told by a small table
    /// (<see cref="LampBakeRooms"/>). A second map holds the light
    /// each room gets through its openings from the rooms behind them (<see cref="LampBakeDoors"/>), a table what each
    /// opening gives now — the room behind as it burns, its door as far as it stands open. No ceiling fixture is an
    /// engine light then: the surfaces walk their room's fixtures (<see cref="LampFixtures"/>), what moves casts in small
    /// maps of its own (<see cref="MoverShadows"/>). Until a house's maps are whole, on a device that cannot bake them, or
    /// where the bake gives up, the fixtures are engine lights with shadow maps (the fallback, plainer: a lamp without a
    /// Light of its own has no highlight there). A room whose burning fixtures change (a switch in a partly lit room)
    /// is baked anew, that room's own share alone — and with doors the light through the openings of the rooms it lights —,
    /// a part a frame (<see cref="RaysAFrame"/>) into a scratch, shown when it is whole: no frame waits for a whole room.
    /// Ticked by <see cref="LightBudget"/>; the loading waits for it (<see cref="RoomGIField.LightReady"/>).
    /// </summary>
    public static class LampBake
    {
        /// <summary>The ray tracer is in this build (the scripting define INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND, or the editor).</summary>
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
        public const bool Compiled = true;
#else
        public const bool Compiled = false;
#endif

        /// <summary>
        /// The house built next bakes its lamp shadows: read as it is built (its merged meshes ask for buffers a compute
        /// shader reads, <see cref="MeshBatcher.RawBuffers"/>, and nothing is statically batched) and by the bounce
        /// solve's thread (the probes then carry their fixtures' light unhidden: the map hides it).
        /// </summary>
        public static bool Wanted => s_Able && !Stealth.Game.DevFlags.NoLampBake;

        /// <summary>This device can bake: asked once as the game starts; never in the editor outside play (tools and tests light by the fixtures' Lights).</summary>
        internal static bool s_Able;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AskDevice()
        {
            string cannot = Unsupported();
            s_Able = cannot == null;
            Application.quitting -= Leave;
            Application.quitting += Leave; // (out of play in the editor: the tools light by the fixtures' Lights again)
            if (cannot != null) Debug.LogWarning($"[LampBake] the ceiling fixtures stay engine lights: {cannot}");
        }

        static void Leave() => s_Able = false;

        /// <summary>
        /// The room's probes carry their fixtures' straight light with nothing hiding it (<see cref="RoomRadiosity.Room.Direct"/>):
        /// the map hides it where the surfaces are drawn. Not once the bake gave up — the light is then solved anew, hidden
        /// as the game has it. Read by the bounce solve's thread.
        /// </summary>
        public static bool Unhidden => Wanted && Failure == null;

        /// <summary>
        /// This Light is a ceiling fixture's and is not to be drawn: the surfaces light themselves from the fixtures' list
        /// and the standing house's maps. Asked by <see cref="LightBudget"/>, which puts it out; while the maps are being
        /// baked, or are not shown, the fixture is a light as ever.
        /// </summary>
        public static bool OnePathFor(Light light)
        {
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
            return OnePathNow && s_FixtureLights.Contains(light);
#else
            return false;
#endif
        }

        /// <summary>The surfaces walk the fixtures' list now: nothing else is to draw a ceiling fixture's light or its highlight.</summary>
        public static bool OnePathNow => Wanted && Ready && s_Shown && LampFixtures.Live;

        /// <summary>Why this build or device cannot bake (null: it can). One that cannot has the fixtures as engine lights.</summary>
        public static string Unsupported()
        {
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
            return LampBaker.Unsupported(LampBakeKit.Load());
#else
            return "the ray tracer is not in this build (the scripting define INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND)";
#endif
        }

        /// <summary>The standing house's map is whole and the shaders have it.</summary>
        public static bool Ready { get; private set; }
        /// <summary>Why the standing house has no map (null: it has one, or is getting one).</summary>
        public static string Failure { get; private set; }

        /// <summary>The house of this seed needs no more waiting for its lamp shadows: baked, not wanted, or given up.</summary>
        public static bool Settled(int seed) => !Wanted || Failure != null || (Ready && !GlassRooms.Busy && s_Of != null && s_Of.Seed == seed);

        /// <summary>The surfaces read the map (development: put out to see the same frame without it — the probes still carry their fixtures unhidden).</summary>
        public static bool Shown
        {
            get => s_Shown;
            set { s_Shown = value; Tell(); }
        }

        /// <summary>The shaders are told whether the maps and the fixtures' list are there (_LampBake).</summary>
        static void Tell() => Shader.SetGlobalFloat(ModeId, OnePathNow ? 1f : 0f);

        /// <summary>What the last bake was, for the logs: points, megabytes of the map, what cast, how long from the first dispatch to the GPU's last.</summary>
        public struct Report
        {
            internal Vector3Int Size;
            internal float Cell;
            internal long Points, Rays;
            internal float Megabytes;
            internal int Instances, Refused, RefusedMeshes, Fixtures, Frames, Rooms;
            /// <summary>Openings the doors' map was baked with, each counted from both its rooms (0: no doors' map); of them, with a door.</summary>
            internal int Sides, Doored;
            internal long Triangles;
            internal double GatherMs, BakeMs;
            /// <summary>The meshes that cast nothing (a compute shader cannot read them), most asked first.</summary>
            internal string[] RefusedNames;
        }
        public static Report Last { get; private set; }
        /// <summary>Rooms' maps baked anew since the house's bake (their lamps changed, or the lamps of a room that lights them).</summary>
        public static int Rebakes { get; private set; }
        /// <summary>Rooms' maps that wait to be baked anew or are being baked (0: the maps are as the lamps burn).</summary>
        public static int Pending { get; private set; }
        /// <summary>
        /// Rays a frame gives the rooms that are baked anew (a trial: a code default; a scenario's -rebakerays n, "all" a room at
        /// once). A room of the hospital baked whole in one frame took it 64–103 ms (2026-12-26).
        /// </summary>
        public const long RaysAFrame = 600_000;
        /// <summary>What a part costs at the least, in rays: its dispatch, however few points it asks.</summary>
        const long UnitFloor = 20_000;
        /// <summary>The rays the parts baked anew in this house were counted to cost (a scenario measures the count against the frames).</summary>
        public static long AnewRays { get; private set; }
        /// <summary>The points of the boxes baked anew in this house (each is copied once and filled twice).</summary>
        public static long AnewPoints { get; private set; }

        static readonly int MapId = Shader.PropertyToID("_LampBakeTex"), RoomsId = Shader.PropertyToID("_LampBakeRooms"), GridId = Shader.PropertyToID("_LampBakeGrid"),
            SizeId = Shader.PropertyToID("_LampBakeSize"), PlanId = Shader.PropertyToID("_LampBakePlan"), TuneId = Shader.PropertyToID("_LampBakeTune"),
            ModeId = Shader.PropertyToID("_LampBake"), DoorMapId = Shader.PropertyToID("_LampBakeDoorTex"), DoorTableId = Shader.PropertyToID("_LampBakeDoors");

        static LevelLayout s_Of;
        static int s_Merge = -1;
        static bool s_Shown = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Able = default;
            Ready = default;
            Failure = default;
            Last = default;
            Rebakes = default;
            AnewRays = default;
            AnewPoints = default;
            Pending = default;
            s_Of = default;
            s_Merge = -1;
            s_Shown = true;
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
            s_Baker = default;
            s_Table = default;
            s_Probe = default;
            s_House.Clear();
            s_Boxes.Clear();
            s_Next = s_Storey = s_Pass = default;
            s_Begun = default;
            s_Stage = default;
            s_Run = default;
            s_Done = default;
            s_Clock = default;
            s_Frames = default;
            s_LampsAt = -1;
            s_Report = default;
            s_Lamps.Clear();
            s_Fixtures.Clear();
            s_Runs.Clear();
            s_Signs.Clear();
            s_Queue.Clear();
            s_AnewSince = null;
            s_AnewFrame = s_AnewMaps = default;
            s_AnewRays = default;
            s_AnewRooms.Clear();
            s_Units.Clear();
            s_Working = default;
            s_WorkBox = default;
            s_Work = default;
            s_WorkStorey = s_WorkNext = default;
            s_Rooms.Clear();
            s_Weights = default;
            s_DoorTable = default;
            s_Entries = default;
            s_Sides.Clear();
            s_Ways.Clear();
            s_Lit.Clear();
            s_Burning.Clear();
            s_FixtureLights.Clear();
            s_TableAt = -1;
#endif
        }

        /// <summary>The house is gone, or its map is not good any more: nothing reads it, everything of it is let go.</summary>
        public static void Clear()
        {
            Ready = false;
            Failure = null;
            s_Of = null;
            s_Merge = -1;
            Shader.SetGlobalFloat(ModeId, 0f);
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
            Release();
#endif
        }

        /// <summary>Once a frame while a house stands: starts its bake when its furniture is merged, moves it on a frame's share at a time, then keeps it to the lamps.</summary>
        public static void Step()
        {
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
            if (!Wanted || ActiveLevel.Layout == null || !ActiveLevel.Ready || ActiveLevel.Root == null)
            {
                if (s_Of != null || s_Baker != null) Clear();
                return;
            }
            var layout = ActiveLevel.Layout;
            if (s_Of != layout || s_Merge != PropBatches.Version) // (another house, or this one merged anew: a style change)
            {
                if (s_Of != null || s_Baker != null) Clear();
                if (!PropBatches.Complete) return;
                s_Of = layout;
                s_Merge = PropBatches.Version;
                s_Begun = Begin(layout);
            }
            if (s_Begun != null)
            {
                bool more = false;
                try { more = FrameBudget.Run(s_Begun); }
                catch (Exception e) { Fail($"{e.GetType().Name}: {e.Message}"); }
                if (!more) s_Begun = null;
                return;
            }
            if (Failure != null || s_Baker == null) return;
            try { Advance(layout); }
            catch (Exception e) { Fail($"{e.GetType().Name}: {e.Message}"); }
#endif
        }

#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
        enum Stage { Baking, Filling, Waiting, Kept }

        static System.Collections.IEnumerator s_Begun; // the house read for its bake, by the frame's budget
        internal static LampBaker s_Baker;
        static Texture3D s_Table;
        static GraphicsBuffer s_Probe;
        // the house's own bake: the parts of the storey and pass in work (a pass of the kernel, then of the fill), the next of them
        static readonly List<LampBakeGrid.Unit> s_House = new();
        static readonly List<LampBakeGrid.Box> s_Boxes = new();
        static int s_Next, s_Storey, s_Pass;
        static Stage s_Stage;
        static int s_Run;
        static bool s_Done;
        static System.Diagnostics.Stopwatch s_Clock;
        static int s_Frames;
        static int s_LampsAt = -1;
        static Report s_Report;
        // the house's fixtures as the baker has them, sorted by room; each one's lamp; a room's run of them; what each
        // room's map was baked for (its burning fixtures and how they weigh against each other); rooms waiting to be baked anew
        static readonly List<RoomLight> s_Lamps = new();
        static readonly List<LampBaker.Fixture> s_Fixtures = new();
        static readonly Dictionary<int, Vector2Int> s_Runs = new();
        static readonly Dictionary<int, int> s_Signs = new();
        // a map of a room that is baked anew: the room, which of its two — 0 its own fixtures' share, 1 the light through
        // its openings — and of the second the one room behind an opening whose lamps changed (−1: more than one, or its own)
        struct Job
        {
            internal int Room, Mode, Cause;
        }
        static readonly List<Job> s_Queue = new();
        // the one in work: which storey of the room it is at (from the room's first), that storey's parts and the next of them (−1: the storey is not begun)
        static Job s_Work;
        static bool s_Working;
        static int s_WorkStorey, s_WorkNext;
        static LampBakeGrid.Box s_WorkBox; // (what of the storey is baked: LampBaker.PlanAnew)
        static readonly List<LampBakeGrid.Unit> s_Units = new();
        static readonly Dictionary<int, PlanRoom> s_Rooms = new();
        static float[] s_Weights; // (a room's weights while they are compared)
        // the doors (LampBakeDoors): the openings' sides as the baker has them; each side's door and what it last let
        // through; the rooms each room lights; each room's light as it burns (colour, the strongest face, the lamp's
        // gain straight down); the table the shader reads an opening's light from and its entries; the fixtures' Lights
        struct Way
        {
            internal AutoDoor Door;
            internal VentGrille Grille;
            internal bool Glazed;
            internal float Let;
            /// <summary>Its entry in the table (−1 none); no other side has its byte — its entry is written in every row (a pixel at a room's edge may ask by the next room's colour).</summary>
            internal int Entry;
            internal bool Alone;
        }
        static readonly List<LampBakeDoors.Side> s_Sides = new();
        static readonly List<Way> s_Ways = new();
        static readonly Dictionary<int, List<int>> s_Lit = new();
        static readonly Dictionary<int, (Vector3 colour, float strongest, float gain)> s_Burning = new();
        static readonly HashSet<Light> s_FixtureLights = new();
        static Texture2D s_DoorTable;
        static Vector4[] s_Entries;
        static int s_TableAt = -1;

        static void Release()
        {
            s_Run++; // (a readback still on its way answers nobody)
            s_Begun = null;
            s_Baker?.Dispose();
            s_Baker = null;
            LampFixtures.Release();
            GlassRooms.Release();
            s_Probe?.Dispose();
            s_Probe = null;
            if (s_Table != null) UnityEngine.Object.Destroy(s_Table);
            s_Table = null;
            if (s_DoorTable != null) UnityEngine.Object.Destroy(s_DoorTable);
            s_DoorTable = null;
            s_Entries = null;
            s_Sides.Clear();
            s_Ways.Clear();
            s_Lit.Clear();
            s_Burning.Clear();
            s_FixtureLights.Clear();
            s_TableAt = -1;
            s_House.Clear();
            s_Lamps.Clear();
            s_Fixtures.Clear();
            s_Runs.Clear();
            s_Signs.Clear();
            s_Queue.Clear();
            s_AnewSince = null;
            s_AnewRooms.Clear();
            s_Units.Clear();
            s_Working = false;
            Pending = 0;
            s_Rooms.Clear();
        }

        static void Fail(string why)
        {
            Debug.LogWarning($"[LampBake] no baked lamp shadows in this house: {why}");
            Release();
            Ready = false;
            Shader.SetGlobalFloat(ModeId, 0f);
            Failure = why;
            RoomGIField.RereadSurfaces(); // (the probes' straight light was solved unhidden for the map: once more, hidden)
        }

        static System.Collections.IEnumerator Begin(LevelLayout layout)
        {
            var kit = LampBakeKit.Load();
            string why = LampBaker.Unsupported(kit);
            if (why != null) { Fail(why); yield break; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var plan = new LightGrid(layout.Plan);
            bool tall = false;
            foreach (var room in layout.Rooms)
            {
                s_Rooms[room.Id] = room;
                tall |= room.Levels > 1;
            }
            var grid = new LampBakeGrid(Vector2.zero, plan.NX * HousePlan.Res, plan.NZ * HousePlan.Res, plan.Floors, tall);
            s_Baker = new LampBaker(kit, grid, plan, true);
            // (the house's ceiling lamps, every one: its parts cast nothing, its face is a fixture, its Light is told by the table)
            var root = ActiveLevel.Root.transform;
            if (FrameBudget.Over) yield return null;
            var lamps = new List<RoomLight>();
            foreach (var lamp in RoomLight.All)
                if (lamp != null && lamp.transform.IsChildOf(root)) lamps.Add(lamp);
            foreach (var _ in Gather(lamps)) yield return null;
            lamps.RemoveAll(l => l == null); // (gone while the house was read)
            if (s_Baker.Instances == 0) { Fail("no mesh of the house can be read by a compute shader"); yield break; }
            s_Baker.Build();
            s_Baker.Shrink();
            FrameBudget.EndFrame();
            yield return null;
            ListFixtures(lamps);
            Weigh(true);
            s_Baker.SetFixtures(s_Fixtures);
            if (FrameBudget.Over) yield return null;
            var colourOf = Colours(layout, lamps);
            if (FrameBudget.Over) yield return null;
            s_Table = Table(plan, lamps, colourOf);
            if (FrameBudget.Over) yield return null;
            ListDoors(layout, colourOf);
            s_Report = new Report
            {
                Size = new Vector3Int(grid.NX, grid.NY, grid.NZ), Cell = grid.Cell, Points = grid.Points, Megabytes = grid.Points * 12 / 1048576f,
                Instances = s_Baker.Instances, Triangles = s_Baker.Triangles, Refused = s_Baker.Refused, RefusedMeshes = s_Baker.RefusedMeshes.Count,
                RefusedNames = s_Baker.RefusedMeshes.OrderByDescending(kv => kv.Value).Take(16).Select(kv => $"{(kv.Key != null ? kv.Key.name : "?")} x{kv.Value}").ToArray(),
                Fixtures = s_Fixtures.Count, Rooms = s_Runs.Count, GatherMs = clock.Elapsed.TotalMilliseconds,
                Sides = s_Sides.Count, Doored = s_Ways.Count(w => w.Door != null),
            };
            s_House.Clear();
            s_Next = s_Storey = s_Pass = 0;
            s_Stage = Stage.Baking;
            s_Frames = 0;
            s_Clock = System.Diagnostics.Stopwatch.StartNew();
            Rebakes = 0;
            AnewRays = 0;
            AnewPoints = 0;
            Pending = 0;
        }

        /// <summary>The glass's share of the rays, from the start with a <paramref name="begin"/>: a fault there is the glass's alone, the lamps' maps stay.</summary>
        static void MeasureGlass(LevelLayout begin, LampBakeGrid grid)
        {
            try
            {
                if (begin != null) GlassRooms.Begin(new LightGrid(begin.Plan), grid.Origin, ActiveLevel.Root.transform);
                else GlassRooms.Step(s_Baker);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LampBake] the glass mirrors its rooms by their boxes only: {e}");
                GlassRooms.Release();
            }
        }

        /// <summary>
        /// What the house's bake gives the graphics card in a frame, in rays: as much as the frames stay short with
        /// (<see cref="CardShare"/>). A frame waits for what it was given: a storey at a time held the picture and the
        /// voice for up to 0.7 s; a million whatever the card, in small parts, held up the arrival for 36 s in a big house (2026-12-31).
        /// </summary>
        static readonly CardShare s_Share = new(1_000_000, HousePart, 16_000_000); // survives Play: every bake begins it anew
        static long FrameRays => Stealth.Game.DevFlags.BakeRays > 0 ? Stealth.Game.DevFlags.BakeRays : s_Share.Now;
        /// <summary>Milliseconds a frame may take while the house is baked: with the drive around it, and behind the loading screen.</summary>
        const double WantedFrame = 22.0, WantedBehind = 60.0;
        /// <summary>
        /// The most rays a part of the house's bake is planned with, and the first frame's share (about 10 ms of an RTX
        /// 3070): the card does a part after another and waits for the slowest point of each, so in parts of half a million
        /// the same house took it twice as long, in parts of four hardly less than in these.
        /// </summary>
        const long HousePart = 2_000_000, SmallPart = 500_000;
        /// <summary>The most points a part of the fill is.</summary>
        const long FillPart = 4_000_000;
        /// <summary>What a frame builds the structure of, in triangles (<see cref="LampBaker.Unbuilt"/>); behind the loading screen, how many times that.</summary>
        const long TrianglesAFrame = 300_000, CoveredBuild = 4;

        /// <summary>This frame's share of the house's bake. False: every storey is baked in every pass.</summary>
        static bool BakeShare(LampBakeGrid grid)
        {
            long most = FrameRays;
            for (long left = most; left > 0;)
            {
                if (s_Next >= s_House.Count)
                {
                    if (s_Pass >= s_Baker.Modes) (s_Storey, s_Pass) = (s_Storey + 1, 0);
                    if (s_Storey >= grid.Floors)
                    {
                        s_Storey = s_Pass = s_Next = 0;
                        s_Boxes.Clear();
                        return false;
                    }
                    s_House.Clear();
                    s_Baker.PlanWhole(s_Storey, s_Pass++, HousePart, s_House);
                    s_Next = 0;
                    continue;
                }
                // (as many of the part's layers as the frame has left; a sliver of one waits for the next frame, but something is always done)
                var part = s_House[s_Next];
                int layers = LampBakeGrid.Fits(part, left);
                if (layers < part.Box.Size.y && left < System.Math.Min(most, SmallPart)) return true;
                var now = LampBakeGrid.Cut(part, layers, out var rest);
                if (rest.Box.Points > 0) s_House[s_Next] = rest; else s_Next++;
                s_Baker.Bake(now.Box, s_Pass - 1);
                s_Report.Rays += now.Rays;
                left -= System.Math.Max(now.Rays, UnitFloor);
            }
            return true;
        }

        /// <summary>This frame's share of the fill, a run over a whole storey after another (a point of a run: half a ray). False: all is filled.</summary>
        static bool FillShare(LampBakeGrid grid)
        {
            long most = FrameRays;
            for (long left = most; left > 0;)
            {
                if (s_Next >= s_Boxes.Count)
                {
                    if (s_Pass >= s_Baker.FillRuns) (s_Storey, s_Pass) = (s_Storey + 1, 0);
                    if (s_Storey >= grid.Floors) return false;
                    s_Boxes.Clear();
                    LampBakeGrid.Split(grid.Storey(s_Storey), (int)System.Math.Min(most, FillPart), s_Boxes);
                    s_Pass++;
                    s_Next = 0;
                    continue;
                }
                var box = s_Boxes[s_Next++];
                s_Baker.Fill(box, s_Pass - 1);
                left -= System.Math.Max(box.Points / 2, UnitFloor);
            }
            return true;
        }

        /// <summary>How long the last frame took, to the share (not the first one: that was the structure's).</summary>
        static void TellShare()
        {
            if (s_Frames == 0) s_Share.Restart();
            else s_Share.Took(Time.unscaledDeltaTime * 1000.0, FrameBudget.Covered ? WantedBehind : WantedFrame);
        }

        static void Advance(LevelLayout layout)
        {
            var grid = s_Baker.Grid;
            switch (s_Stage)
            {
                case Stage.Baking:
                    TellShare();
                    s_Frames++;
                    if (BakeShare(grid)) break;
                    s_Stage = Stage.Filling;
                    break;
                case Stage.Filling:
                    TellShare();
                    s_Frames++;
                    if (FillShare(grid)) break;
                    // (the GPU has done all of it when it comes to hand this back: the map is shown only then)
                    s_Probe = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(uint)) { name = "LampBake done" };
                    s_Probe.SetData(new uint[1]);
                    s_Done = false;
                    int run = s_Run;
                    AsyncGPUReadback.Request(s_Probe, _ => { if (run == s_Run) s_Done = true; });
                    s_Stage = Stage.Waiting;
                    break;
                case Stage.Waiting:
                    s_Frames++;
                    if (!s_Done) break;
                    s_Probe?.Dispose();
                    s_Probe = null;
                    s_House.Clear();
                    s_Report.BakeMs = s_Clock.Elapsed.TotalMilliseconds;
                    s_Report.Frames = s_Frames;
                    Last = s_Report;
                    Bind(layout, grid);
                    MeasureGlass(layout, grid);
                    s_Stage = Stage.Kept;
                    Debug.Log($"[LampBake] house {layout.Seed}: {grid.NX} x {grid.NY} x {grid.NZ} points at {grid.Cell:0.###} m ({Last.Megabytes:0} MB), "
                        + $"{Last.Instances} submeshes of {Last.Triangles} triangles cast ({Last.Refused} of {Last.RefusedMeshes} meshes cannot be read and cast nothing), "
                        + $"{Last.Fixtures} fixtures in {Last.Rooms} rooms{(Last.Sides > 0 ? $", {Last.Sides} sides of openings ({Last.Doored} with a door)" : "")}; "
                        + $"gathered and built in {Last.GatherMs:0} ms, baked in {Last.BakeMs:0} ms over {Last.Frames} frames, {Last.Rays / 1e6:0} M rays");
                    break;
                case Stage.Kept:
                    if (s_LampsAt != RoomLight.StateVersion && Weigh(false)) s_Baker.SetFixtures(s_Fixtures);
                    LampFixtures.Tick();
                    if (s_DoorTable != null) TellDoors();
                    if (GlassRooms.Busy) MeasureGlass(null, grid); else Anew(grid);
                    break;
            }
        }

        /// <summary>
        /// This frame's share of the rooms that wait to be baked anew (their lamps' new weights are with the baker already):
        /// the room the eye sees most of first; a storey of it at a time — the map into the scratch, its parts, the fill
        /// back into the map — until the frame's rays are spent.
        /// </summary>
        static void Anew(LampBakeGrid grid)
        {
            long rays = AnewRays;
            AnewShare(grid);
            if (!Debug.isDebugBuild) return;
            FrameEvents.Add("k rays baked anew", (int)((AnewRays - rays) / 1000));
            if (s_Queue.Count == 0 && !s_Working)
            {
                if (s_AnewSince == null) return;
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[LampBake] {0} maps baked anew in {1:0} ms over {2} frames, {3:0.0} M rays; lamps changed in {4}",
                    Rebakes - s_AnewMaps, s_AnewSince.Elapsed.TotalMilliseconds, Time.frameCount - s_AnewFrame, (AnewRays - s_AnewRays) / 1e6, string.Join(", ", s_AnewRooms));
                s_AnewSince = null;
                s_AnewRooms.Clear();
            }
        }

        // the rooms baked anew since the queue was last empty, for the log (a development build): when it began, what was counted then, whose lamps changed
        static System.Diagnostics.Stopwatch s_AnewSince;
        static int s_AnewFrame, s_AnewMaps;
        static long s_AnewRays;
        static readonly List<string> s_AnewRooms = new();

        static void AnewShare(LampBakeGrid grid)
        {
            int asked = Stealth.Game.DevFlags.RebakeRays;
            long most = asked > 0 ? asked : asked < 0 ? long.MaxValue : RaysAFrame, left = most;
            while (left > 0)
            {
                if (!s_Working)
                {
                    if (s_Queue.Count == 0) break;
                    int next = 0;
                    float best = RoomCulling.ViewShare(s_Queue[0].Room);
                    for (int i = 1; i < s_Queue.Count; i++)
                    {
                        float share = RoomCulling.ViewShare(s_Queue[i].Room);
                        if (share > best) { best = share; next = i; }
                    }
                    s_Work = s_Queue[next];
                    s_Queue.RemoveAt(next);
                    if (!s_Rooms.ContainsKey(s_Work.Room) || !s_Baker.Bakes(s_Work.Room, s_Work.Mode)) continue;
                    s_Working = true;
                    s_WorkStorey = 0;
                    s_WorkNext = -1;
                }
                var room = s_Rooms[s_Work.Room];
                int storey = room.Floor + s_WorkStorey;
                if (s_WorkStorey >= Mathf.Max(1, room.Levels) || storey >= grid.Floors)
                {
                    s_Working = false;
                    Rebakes++;
                    continue;
                }
                if (s_WorkNext < 0)
                {
                    s_Units.Clear();
                    // (parts of half a frame's rays: a frame goes over what it is given by less than one of them)
                    s_WorkBox = s_Baker.PlanAnew(grid.RoomBox(room.Bounds, storey), s_Work.Room, s_Work.Mode, s_Work.Cause, most == long.MaxValue ? most : System.Math.Max(1, most / 2), s_Units);
                    if (s_Units.Count == 0 || s_WorkBox.Points <= 0) { s_WorkStorey++; continue; }
                    s_Baker.BeginAnew(s_WorkBox, s_Work.Room, s_Work.Mode);
                    s_WorkNext = 0;
                    AnewPoints += s_WorkBox.Points;
                    if (most != long.MaxValue) left -= s_WorkBox.Points / 4; // (the copy: a read and a write a point)
                    continue;
                }
                if (s_WorkNext < s_Units.Count)
                {
                    var unit = s_Units[s_WorkNext++];
                    s_Baker.BakeAnew(unit.Box);
                    AnewRays += unit.Rays;
                    if (most != long.MaxValue) left -= System.Math.Max(unit.Rays, UnitFloor);
                    continue;
                }
                s_Baker.EndAnew();
                if (most != long.MaxValue) left -= s_WorkBox.Points; // (the fill's two runs)
                s_WorkStorey++;
                s_WorkNext = -1;
            }
            Pending = s_Queue.Count + (s_Working ? 1 : 0);
        }

        /// <summary>
        /// A room's map waits to be baked anew — its doors' map as far as the fixtures of <paramref name="cause"/> reach
        /// into it (asked for a second room: all of it); the one in work starts again from its first storey (the weights
        /// moved under it).
        /// </summary>
        static void Ask(int room, int mode, int cause)
        {
            if (s_Working && s_Work.Room == room && s_Work.Mode == mode)
            {
                if (s_Work.Cause != cause) s_Work.Cause = -1;
                s_WorkStorey = 0;
                s_WorkNext = -1;
                return;
            }
            for (int i = 0; i < s_Queue.Count; i++)
            {
                var job = s_Queue[i];
                if (job.Room != room || job.Mode != mode) continue;
                if (job.Cause != cause) { job.Cause = -1; s_Queue[i] = job; }
                return;
            }
            s_Queue.Add(new Job { Room = room, Mode = mode, Cause = cause });
        }

        static void Bind(LevelLayout layout, LampBakeGrid grid)
        {
            Shader.SetGlobalTexture(MapId, s_Baker.Map);
            Shader.SetGlobalTexture(RoomsId, s_Table);
            Shader.SetGlobalVector(GridId, new Vector4(grid.Origin.x, grid.Origin.y, 1f / grid.Cell, grid.Cell));
            Shader.SetGlobalVector(SizeId, new Vector4(grid.NX, grid.Layers, grid.NZ, grid.Floors));
            Shader.SetGlobalVector(PlanId, new Vector4(s_Table.width, s_Table.depth, 1f / HousePlan.Res, LevelMetrics.FloorHeight));
            // (the map read half a cell off the surface, its room a wall's step off it — as the room's solved light is)
            Shader.SetGlobalVector(TuneId, new Vector4(LampBakeGrid.ReadOff, LightGrid.NormalOffset, 0f, 0f));
            Shader.SetGlobalTexture(DoorMapId, s_Baker.DoorMap);
            Shader.SetGlobalTexture(DoorTableId, s_DoorTable);
            s_TableAt = -1;
            TellDoors();
            // (the fixtures as the baker has them, for the surfaces to walk)
            LampFixtures.Bind(new LightGrid(layout.Plan), grid.Origin, s_Lamps, s_Fixtures, s_Runs);
            Ready = true;
            Tell();
        }

        /// <summary>
        /// What stands still and casts, into the baker: every mesh under the house's root and the merged meshes, as the
        /// lamps' shadow maps take them — but nothing that moves, no lamp's own parts, nothing see-through, and what a
        /// merged mesh stands for only once. A room the camera does not see into is hidden (RoomCulling) and still cast.
        /// </summary>
        static IEnumerable<bool> Gather(List<RoomLight> lamps)
        {
            var root = ActiveLevel.Root.transform;
            var lampParts = new HashSet<Renderer>();
            foreach (var lamp in lamps)
            {
                foreach (var r in lamp.GetComponentsInChildren<Renderer>(true)) lampParts.Add(r);
                if (lamp.Panels != null)
                    foreach (var p in lamp.Panels)
                        if (p != null) lampParts.Add(p);
            }
            var wallParts = new HashSet<Renderer>();
            if (ActiveLevel.Shell != null)
                foreach (var r in ActiveLevel.Shell.WallParts)
                    if (r != null) wallParts.Add(r);
            // a merged mesh with a cut-out material keeps casting, and its solid submeshes are in its group's shadow mesh
            // too (MeshBatcher.BakeShadowsSteps): those go in once, by the shadow mesh
            var twice = new HashSet<Renderer>();
            var batches = new List<MeshRenderer>();
            foreach (var list in new[] { PropBatches.Batches, StyleDecor.Batches })
            {
                var own = new List<MeshRenderer>();
                foreach (var go in list)
                    if (go != null && go.TryGetComponent<MeshRenderer>(out var held)) own.Add(held);
                bool proxies = own.Any(x => x.shadowCastingMode == ShadowCastingMode.ShadowsOnly);
                foreach (var mr in own)
                    if (proxies && mr.shadowCastingMode != ShadowCastingMode.ShadowsOnly) twice.Add(mr);
                batches.AddRange(own);
            }
            var moving = new Dictionary<AutoDoor, Transform[]>();
            var seen = new HashSet<MeshRenderer>();
            if (FrameBudget.Over) yield return true;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false).Concat(batches))
            {
                if (FrameBudget.Over) yield return true;
                if (r == null || !seen.Add(r) || !r.enabled || !r.gameObject.activeInHierarchy || r.shadowCastingMode == ShadowCastingMode.Off || lampParts.Contains(r)) continue;
                // (hidden for good: a merged mesh draws and casts in its place; hidden by the culling of unseen rooms: it stands there all the same)
                if (r.forceRenderingOff && (PropBatches.IsMerged(r) || wallParts.Contains(r))) continue;
                if (!r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || Moves(r, moving)) continue;
                var mesh = mf.sharedMesh;
                // (a statically batched renderer shows a run of its batch's submeshes, already in the batch root's space)
                bool batched = r.isPartOfStaticBatch;
                var mats = r.sharedMaterials;
                int start = batched ? r.subMeshStartIndex : 0;
                int count = batched ? Mathf.Min(mats.Length, mesh.subMeshCount - start) : mesh.subMeshCount;
                for (int s = 0; s < count; s++)
                {
                    var m = s < mats.Length ? mats[s] : null;
                    if (m != null && m.renderQueue >= 3000) continue; // (glass, decals)
                    if (twice.Contains(r) && MeshBatcher.CastsSolid(m)) continue;
                    s_Baker.Add(mesh, start + s, r.localToWorldMatrix);
                    if (s_Baker.Unbuilt < (FrameBudget.Covered ? CoveredBuild : 1) * TrianglesAFrame) continue;
                    s_Baker.Build();
                    FrameBudget.EndFrame(); // (the card has its share, however little this took here)
                    yield return true;
                    if (r == null) break; // (gone meanwhile)
                }
            }
        }

        /// <summary>A door's leaves and locks, a crawl way's grille, a lift's cab, a robot or a device, loot, a person: they move, the map knows nothing of them.</summary>
        static bool Moves(MeshRenderer r, Dictionary<AutoDoor, Transform[]> moving)
        {
            var door = r.GetComponentInParent<AutoDoor>();
            if (door != null)
            {
                if (!moving.TryGetValue(door, out var parts)) moving[door] = parts = door.MovingParts();
                foreach (var part in parts)
                    if (part != null && r.transform.IsChildOf(part)) return true;
            }
            var grille = r.GetComponentInParent<VentGrille>();
            if (grille != null && grille.Moves(r.transform)) return true; // (its slats count by the share they leave free: LampBakeDoors.Grille)
            return r.GetComponentInParent<LiftCab>() != null || r.GetComponentInParent<Stealth.Enemies.Detector>() != null
                || r.GetComponentInParent<Stealth.Items.WorldItem>() != null || r.GetComponentInParent<Stealth.Player.HumanRig>() != null;
        }

        /// <summary>The house's ceiling fixtures that can burn, each as the rectangle of its diffusers, sorted by room.</summary>
        static void ListFixtures(List<RoomLight> lamps)
        {
            s_Lamps.Clear();
            s_Fixtures.Clear();
            s_Runs.Clear();
            foreach (var lamp in lamps.Where(l => !l.Dead && l.Room >= 0).OrderBy(l => l.Room))
            {
                bool has = false;
                var box = new Bounds();
                if (lamp.Panels != null)
                    foreach (var p in lamp.Panels)
                    {
                        if (p == null) continue;
                        if (!has) { box = p.bounds; has = true; } else box.Encapsulate(p.bounds);
                    }
                if (!has || box.size.x <= 0f || box.size.z <= 0f)
                    box = new Bounds(lamp.transform.position + Vector3.down * PanelLights.FaceDrop, new Vector3(2f * PanelLights.HalfWidth, 0.02f, 2f * PanelLights.HalfDepth));
                var light = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>(true); // (as the lamp itself finds its Light)
                int at = s_Fixtures.Count;
                s_Runs[lamp.Room] = s_Runs.TryGetValue(lamp.Room, out var had) ? new Vector2Int(had.x, had.y + 1) : new Vector2Int(at, 1);
                s_Lamps.Add(lamp);
                s_Fixtures.Add(new LampBaker.Fixture
                {
                    Face = new Vector3(box.center.x, box.min.y, box.center.z), HalfX = Mathf.Max(box.extents.x, 0.05f), HalfZ = Mathf.Max(box.extents.z, 0.05f), Room = lamp.Room,
                    Range = light != null ? light.range : 0f,
                });
            }
        }

        /// <summary>
        /// Each room's fixtures weighed by what they give now (what a square metre of the face sends; one that is out, 0).
        /// A room with none burning keeps the weights it was baked with — at first all alike, so that its switch finds
        /// the map right. True when a room's burning fixtures or their weights against each other changed: that room
        /// waits to be baked anew (not at <paramref name="first"/>: the whole house is about to be). While an
        /// alarm lasts (every floor's lamps burn red) the rooms keep their maps: every partly lit room was baked anew as its
        /// unlit lamps came up red, and once more when the alarm, about as short as that baking, was over; they are weighed again then.
        /// </summary>
        static bool Weigh(bool first)
        {
            s_LampsAt = RoomLight.StateVersion;
            bool changed = false;
            foreach (var kv in s_Runs)
            {
                int from = kv.Value.x, to = from + kv.Value.y;
                if (!first && !Stealth.Game.DevFlags.AlarmRebakes && RoomLight.Alarmed) continue;
                float most = 0f;
                if (s_Weights == null || s_Weights.Length < kv.Value.y) s_Weights = new float[Mathf.Max(64, kv.Value.y)];
                var weights = s_Weights;
                for (int i = from; i < to; i++)
                {
                    var lamp = s_Lamps[i];
                    var c = lamp != null && !lamp.Dead && lamp.isActiveAndEnabled ? lamp.Output : Color.clear; // (one put out as a component gives nothing, as in the room's solve)
                    float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                    var f = s_Fixtures[i];
                    weights[i - from] = lum > 1e-4f ? lum / (4f * f.HalfX * f.HalfZ) : 0f;
                    most = Mathf.Max(most, weights[i - from]);
                }
                if (most <= 0f)
                {
                    if (!first) continue;
                    for (int i = from; i < to; i++) most = Mathf.Max(most, weights[i - from] = 1f / (4f * s_Fixtures[i].HalfX * s_Fixtures[i].HalfZ));
                }
                int sign = 17;
                for (int i = from; i < to; i++) sign = unchecked(sign * 31 + Mathf.RoundToInt(16f * weights[i - from] / most));
                if (s_Signs.TryGetValue(kv.Key, out int was) && was == sign) continue;
                s_Signs[kv.Key] = sign;
                for (int i = from; i < to; i++)
                {
                    var f = s_Fixtures[i];
                    f.Weight = weights[i - from];
                    s_Fixtures[i] = f;
                }
                changed = true;
                if (first) continue;
                if (Debug.isDebugBuild)
                {
                    if (s_AnewSince == null) (s_AnewSince, s_AnewFrame, s_AnewMaps, s_AnewRays) = (System.Diagnostics.Stopwatch.StartNew(), Time.frameCount, Rebakes, AnewRays);
                    if (s_AnewRooms.Count < 20) s_AnewRooms.Add($"{(s_Rooms.TryGetValue(kv.Key, out var changedRoom) ? changedRoom.Type : default)} {kv.Key}");
                }
                Ask(kv.Key, 0, -1);
                // (the rooms it lights through its openings were baked with its fixtures as they weighed before: their doors' map)
                if (s_Lit.TryGetValue(kv.Key, out var lit))
                    foreach (int other in lit) Ask(other, 1, kv.Key);
            }
            return changed;
        }

        /// <summary>
        /// The openings that pass light, each from both its rooms, into the baker; each one's door, if it has one; the
        /// table the shader reads what an opening gives now from — a column a byte, a row a room's colour.
        /// </summary>
        static void ListDoors(LevelLayout layout, Dictionary<int, byte> colourOf)
        {
            s_Sides.Clear();
            s_Ways.Clear();
            s_Lit.Clear();
            var sides = LampBakeDoors.Sides(layout.Plan);
            // (a side between rooms with no fixture on either side gives nothing either way: its byte is saved)
            sides.RemoveAll(side => !s_Runs.ContainsKey(side.Behind));
            LampBakeDoors.Bytes(sides, colourOf);
            s_Sides.AddRange(sides);
            s_Baker.SetDoors(s_Sides);
            var doorAt = new Dictionary<int, AutoDoor>();
            var root = ActiveLevel.Root.transform;
            foreach (var door in AutoDoor.All)
            {
                if (door == null || door.Spot < 0 || !door.transform.IsChildOf(root)) continue;
                int opening = LampBakeDoors.OpeningAt(layout.Plan, door.transform.position);
                if (opening >= 0) doorAt[opening] = door;
            }
            var grilleAt = new Dictionary<int, VentGrille>();
            foreach (var grille in root.GetComponentsInChildren<VentGrille>(true))
            {
                int opening = LampBakeDoors.OpeningAt(layout.Plan, grille.transform.position);
                if (opening >= 0) grilleAt[opening] = grille;
            }
            int cols = 1, rows = 1;
            foreach (var side in s_Sides)
            {
                cols = Mathf.Max(cols, side.Byte + 1);
                if (colourOf.TryGetValue(side.Room, out byte c)) rows = Mathf.Max(rows, c + 1);
            }
            foreach (var side in s_Sides)
            {
                AutoDoor door = null;
                VentGrille grille = null;
                if (side.Opening >= 0) { doorAt.TryGetValue(side.Opening, out door); grilleAt.TryGetValue(side.Opening, out grille); }
                // (the outer doors come after the inner ones and have no look of their own in the layout)
                bool glazed = door != null && door.Spot < layout.AutoDoors.Count && RoomSight.ShutState(DoorRules.Of(layout, door.Spot).Kind) == RoomSight.Open;
                colourOf.TryGetValue(side.Room, out byte row);
                s_Ways.Add(new Way { Door = door, Grille = grille, Glazed = glazed, Let = -1f, Entry = side.Byte == 0 || row == 0 ? -1 : row * cols + side.Byte });
                if (!s_Lit.TryGetValue(side.Behind, out var lit)) s_Lit[side.Behind] = lit = new List<int>();
                if (!lit.Contains(side.Room)) lit.Add(side.Room);
            }
            var uses = new int[256];
            foreach (var side in s_Sides) uses[side.Byte]++;
            for (int i = 0; i < s_Ways.Count; i++)
            {
                var way = s_Ways[i];
                way.Alone = way.Entry >= 0 && uses[s_Sides[i].Byte] == 1;
                s_Ways[i] = way;
            }
            s_Entries = new Vector4[cols * rows];
            s_DoorTable = new Texture2D(cols, rows, TextureFormat.RGBAFloat, false, true)
            {
                name = "LampBake doors", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            s_DoorTable.SetPixelData(s_Entries, 0);
            s_DoorTable.Apply(false, false);
            s_TableAt = -1;
        }

        /// <summary>
        /// Once a frame while the maps are kept: what each opening gives now — the room behind as it burns, its door as
        /// far as it stands open — into the table, when a door moved or a lamp changed.
        /// </summary>
        static void TellDoors()
        {
            bool lamps = s_TableAt != RoomLight.StateVersion;
            if (lamps)
            {
                s_TableAt = RoomLight.StateVersion;
                s_Burning.Clear();
                foreach (var kv in s_Runs)
                {
                    Vector3 colour = default;
                    float strongest = 0f, gain = 1f;
                    for (int i = kv.Value.x; i < kv.Value.x + kv.Value.y; i++)
                    {
                        var lamp = s_Lamps[i];
                        if (lamp == null || lamp.Dead || !lamp.isActiveAndEnabled) continue;
                        var c = lamp.Output;
                        float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                        if (lum <= 1e-4f) continue;
                        colour += new Vector3(c.r, c.g, c.b);
                        var f = s_Fixtures[i];
                        strongest = Mathf.Max(strongest, lum / (4f * f.HalfX * f.HalfZ));
                        // (the drawn lamp's shape: RoomGIField.UnitOf — a pooled lamp is a flat panel, brighter straight down)
                        bool pooled = lamp.Lamp != null && lamp.Lamp.type != LightType.Spot && LightSource.LampPool > 0f && lamp.PoolCookie != null;
                        if (pooled) gain = LightMath.PoolGain(LightSource.LampPool);
                    }
                    if (strongest > 0f) s_Burning[kv.Key] = (colour, strongest, gain);
                }
            }
            bool changed = lamps;
            for (int i = 0; i < s_Ways.Count; i++)
            {
                var way = s_Ways[i];
                float let = way.Door == null ? (way.Grille == null || way.Grille.Off ? 1f : LampBakeDoors.Grille) : LampBakeDoors.Let(true, way.Glazed, way.Door.Shut, way.Door.OpenAmount);
                // (a door that has come to stand shut or wide open is told whatever the step: nothing leaks by a shut one)
                bool stands = (let <= 0f || let >= 1f) && let != way.Let;
                if (!lamps && !stands && Mathf.Abs(let - way.Let) < 0.004f) continue;
                way.Let = let;
                s_Ways[i] = way;
                changed = true;
                if (way.Entry < 0) continue;
                Vector3 entry = s_Burning.TryGetValue(s_Sides[i].Behind, out var b) ? LampBakeDoors.Entry(b.colour, b.strongest, b.gain, let) : Vector3.zero;
                var value = new Vector4(entry.x, entry.y, entry.z, let);
                s_Entries[way.Entry] = value;
                if (!way.Alone) continue;
                int cols = s_DoorTable.width;
                for (int at = way.Entry % cols; at < s_Entries.Length; at += cols) s_Entries[at] = value;
            }
            if (!changed) return;
            s_DoorTable.SetPixelData(s_Entries, 0);
            s_DoorTable.Apply(false, false);
        }

        /// <summary>A colour for each room, by its id: no two rooms within a lamp's reach of each other share one (<see cref="LampBakeRooms.Colour"/>).</summary>
        static Dictionary<int, byte> Colours(LevelLayout layout, List<RoomLight> lamps)
        {
            float reach = 8f;
            foreach (var lamp in lamps)
            {
                if (lamp.Dead || lamp.Room < 0) continue;
                var light = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>(true); // (as the lamp itself finds its Light)
                if (light != null) reach = Mathf.Max(reach, light.range);
            }
            var rooms = layout.Rooms;
            var boxes = new Bounds[rooms.Count];
            for (int i = 0; i < rooms.Count; i++)
            {
                var b = rooms[i].Bounds;
                float low = LevelLayout.FloorY(rooms[i].Floor), high = LevelLayout.FloorY(rooms[i].Floor + Mathf.Max(1, rooms[i].Levels) - 1) + LevelMetrics.WallHeight;
                boxes[i] = new Bounds(new Vector3(b.center.x, (low + high) * 0.5f, b.center.y), new Vector3(b.width, high - low, b.height));
            }
            var colours = LampBakeRooms.Colour(boxes, reach + 1f);
            var colourOf = new Dictionary<int, byte>();
            for (int i = 0; i < rooms.Count; i++) colourOf[rooms[i].Id] = colours[i];
            return colourOf;
        }

        /// <summary>The table the shader tells a pixel's room by (<see cref="LampBakeRooms"/>); and the fixtures' Lights are noted, for the light budget to put out.</summary>
        static Texture3D Table(LightGrid plan, List<RoomLight> lamps, Dictionary<int, byte> colourOf)
        {
            s_FixtureLights.Clear();
            foreach (var lamp in lamps)
            {
                if (lamp.Dead || lamp.Room < 0) continue;
                var light = lamp.Lamp != null ? lamp.Lamp : lamp.GetComponentInChildren<Light>(true); // (as the lamp itself finds its Light)
                if (light != null) s_FixtureLights.Add(light);
            }
            var table = new Texture3D(plan.NX, plan.Floors, plan.NZ, TextureFormat.R8, false)
            {
                name = "LampBake rooms", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            table.SetPixelData(LampBakeRooms.Table(plan, colourOf), 0);
            table.Apply(false, true);
            return table;
        }
#endif
    }
}
