using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The perf scenario's look inside a frame (dev tooling, not used in the game): the main and render thread and the GPU
    /// from <see cref="FrameTimingManager"/>, and — in a development player (<c>DEV=1 Tools/dev.sh player</c>) — every
    /// profiler marker of the scripts and the engine's big systems, so the worst offenders can be listed by milliseconds.
    /// </summary>
    public sealed class PerfProfile : IDisposable
    {
        readonly List<(string name, ProfilerRecorder rec)> m_Markers = new();
        readonly Dictionary<string, double> m_Total = new();
        // the main thread's own list (mainThread): every timed marker there is, each with its category; those that have
        // not fired yet are read a slice a frame (thousands of them never fire on the main thread)
        readonly bool m_MainOnly;
        readonly ProfilerRecorderOptions m_How;
        readonly HashSet<string> m_Known = new();
        readonly Dictionary<string, string> m_Category = new();
        readonly List<(string name, ProfilerRecorder rec)> m_Quiet = new();
        readonly List<ProfilerRecorderHandle> m_Handles = new();
        int m_Available, m_Timed, m_QuietAt;
        /// <summary>The player loop's phases (Update.ScriptRunBehaviourUpdate, PostLateUpdate.FinishFrameRendering…): the frame split whole.</summary>
        const string LoopCategory = "PlayerLoop";
        /// <summary>The usual list takes this many markers, in the engine's order.</summary>
        const int UsualMarkers = 3000;
        /// <summary>Quiet markers are read once in this many frames.</summary>
        const int QuietEvery = 16;
        readonly FrameTiming[] m_Timing = new FrameTiming[1];
        double m_Cpu, m_Wait, m_Render, m_Gpu, m_Alloc;
        float m_Worst;
        int m_Frames, m_AllFrames, m_Hitches, m_Gc0;
        ProfilerRecorder m_GcAlloc, m_GfxMemory, m_TextureMemory;
        readonly List<float> m_Times = new();
        // what the main thread worked in each frame (its time less the wait for the picture to be shown), and what reading all this cost it
        readonly List<float> m_Work = new();
        readonly Dictionary<string, (double ms, int frames)> m_Where = new();
        readonly System.Diagnostics.Stopwatch m_Clock = new();
        double m_Own, m_OwnLast, m_Idle;
        /// <summary>
        /// The whole frame of the main thread, and where it only waits: for the frame limit and the last picture, for the video
        /// card to take this one. (The frame timings' own "present wait" is left out of their main thread time with the limit
        /// on and is in it without: their difference says nothing.)
        /// </summary>
        const string WholeFrame = "Main Thread";
        static readonly string[] WaitNames = { "TimeUpdate.WaitForLastPresentationAndUpdateTime", "Gfx.WaitForPresentOnGfxThread" };
        ProfilerRecorder m_Whole;
        readonly List<ProfilerRecorder> m_Waits = new();
        /// <summary>The renderer's counters (batches, set-pass calls, draw calls, triangles, shadow casters…): their sum over the phase.</summary>
        readonly List<(string name, ProfilerRecorder rec)> m_Counters = new();
        readonly Dictionary<string, double> m_Counted = new();
        static readonly string[] CounterNames =
        {
            "Batches Count", "SetPass Calls Count", "Draw Calls Count", "Triangles Count", "Vertices Count", "Shadow Casters Count",
            "Visible Skinned Meshes Count", "Render Textures Changes Count", "Used Buffers Count",
        };
        long m_GfxPeak, m_TexturePeak;

        /// <summary>
        /// Without <paramref name="markers"/> only the threads and the GPU are timed: reading a few thousand markers every
        /// frame is work on the very main thread that is measured (2026-12-16: a frame the GPU held looked held by the CPU).
        /// With <paramref name="mainThread"/> a marker counts only what the main thread spent in it (2026-12-17: summed over
        /// every thread, the list says nothing of a frame the main thread holds — its render jobs alone fill the top), and
        /// every timed marker of every category is taken, the scripts' and the player loop's phases first (2026-12-18: the
        /// usual list stops at <see cref="UsualMarkers"/> in the engine's order and leaves the player loop's category out —
        /// no script marker was in it, and 5–6 ms of a 12.8 ms main thread had no name).
        /// </summary>
        public PerfProfile(bool markers = true, bool mainThread = false)
        {
            var how = ProfilerRecorderOptions.Default | (mainThread ? ProfilerRecorderOptions.CollectOnlyOnCurrentThread : 0);
            m_MainOnly = markers && mainThread;
            m_How = how;
            m_GcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            m_GfxMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            m_TextureMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            if (!markers) return;
            foreach (var name in CounterNames) m_Counters.Add((name, ProfilerRecorder.StartNew(ProfilerCategory.Render, name)));
            if (mainThread) { TakeNew(); return; }
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                // (Loading and Internal too: a shader variant compiled on its first draw — Shader.CreateGPUProgram — and
                // asset loading are reported there; the spikes on coming into a new room, 2026-11-30)
                if (d.Category != ProfilerCategory.Scripts && d.Category != ProfilerCategory.Render && d.Category != ProfilerCategory.Physics &&
                    d.Category != ProfilerCategory.Ai && d.Category != ProfilerCategory.Animation && d.Category != ProfilerCategory.Gui &&
                    d.Category != ProfilerCategory.Lighting && d.Category != ProfilerCategory.Loading && d.Category != ProfilerCategory.Internal) continue;
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                m_Markers.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, 1, how)));
                if (m_Markers.Count >= UsualMarkers) break;
            }
        }

        /// <summary>
        /// The main thread's list: recorders for the timed markers not taken yet — a marker exists from its first use on, so
        /// the caller asks again now and then (<see cref="Sample"/> does, every few seconds). Returns how many were new.
        /// </summary>
        int TakeNew()
        {
            var handles = m_Handles;
            handles.Clear();
            ProfilerRecorderHandle.GetAvailable(handles);
            if (handles.Count == m_Available) return 0; // (no marker made since: nothing to read through again)
            m_Available = handles.Count;
            m_Timed = 0;
            int taken = 0;
            // (scripts and the loop's phases first: were a limit ever to cut the list, not them)
            for (int pass = 0; pass < 2; pass++)
                foreach (var h in handles)
                {
                    var d = ProfilerRecorderHandle.GetDescription(h);
                    if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                    string category = d.Category.Name;
                    bool first = d.Category == ProfilerCategory.Scripts || category == LoopCategory;
                    if (first != (pass == 0)) continue;
                    m_Timed++;
                    if (!m_Known.Add(category + "/" + d.Name)) continue;
                    m_Category.TryAdd(d.Name, category); // (a name two categories share: the scripts' or the loop's, taken first)
                    var rec = ProfilerRecorder.StartNew(d.Category, d.Name, 1, m_How);
                    m_Quiet.Add((d.Name, rec));
                    if (d.Name == WholeFrame) m_Whole = rec;
                    else if (Array.IndexOf(WaitNames, d.Name) >= 0) m_Waits.Add(rec);
                    taken++;
                }
            return taken;
        }

        /// <summary>The main thread's list: its markers that have fired are read every frame, a slice of the others; one that fires joins the first.</summary>
        void ReadQuiet(bool all)
        {
            if (m_AllFrames % 60 == 59) TakeNew();
            // (the first frames whole: what runs every frame is found at once; and a long frame whole — what made it long
            // fires once, a shader compiled at its first draw, a texture loaded)
            int n = all || m_AllFrames < 8 ? m_Quiet.Count : (m_Quiet.Count + QuietEvery - 1) / QuietEvery;
            for (int k = 0; k < n && m_Quiet.Count > 0; k++)
            {
                if (m_QuietAt >= m_Quiet.Count) m_QuietAt = 0;
                var (name, rec) = m_Quiet[m_QuietAt];
                if (rec.Valid && rec.LastValue > 0)
                {
                    m_Markers.Add((name, rec));
                    m_Quiet[m_QuietAt] = m_Quiet[m_Quiet.Count - 1];
                    m_Quiet.RemoveAt(m_Quiet.Count - 1);
                }
                else m_QuietAt++;
            }
        }

        /// <summary>The main thread's list: how many markers it reads, of how many there are, and by category.</summary>
        public string Recorded()
        {
            if (!m_MainOnly) return $"{m_Markers.Count} markers read";
            var by = m_Markers.GroupBy(m => m_Category.TryGetValue(m.name, out var c) ? c : "?").OrderByDescending(g => g.Count())
                .Select(g => $"{g.Key} {g.Count()}");
            return $"{m_Markers.Count} markers fired on the main thread, {m_Quiet.Count} never did, of {m_Timed} timed ({m_Available} in all); fired by category: {string.Join(", ", by)}";
        }

        /// <summary>The main thread's list: the player loop's phases, ms per frame, biggest first — together they are the frame.</summary>
        public IEnumerable<string> Phases() => m_Total.Where(kv => m_Category.TryGetValue(kv.Key, out var c) && c == LoopCategory)
            .OrderByDescending(kv => kv.Value).Where(kv => kv.Value / Math.Max(1, m_AllFrames) >= 0.005)
            .Select(kv => $"{kv.Value / Math.Max(1, m_AllFrames):0.00} ms  {kv.Key}");

        public void Begin()
        {
            m_Cpu = m_Wait = m_Render = m_Gpu = m_Alloc = 0;
            m_Worst = 0f;
            m_Frames = m_Hitches = 0;
            m_Gc0 = GC.CollectionCount(0);
            m_Times.Clear();
            m_Work.Clear();
            m_Where.Clear();
            m_Own = m_Idle = 0;
            m_GfxPeak = m_TexturePeak = 0;
            m_Counted.Clear();
        }

        /// <summary>Once a frame.</summary>
        public void Sample()
        {
            m_Clock.Restart();
            Read();
            m_OwnLast = m_Clock.Elapsed.TotalMilliseconds;
            m_Own += m_OwnLast;
        }

        void Read()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timing) > 0)
            {
                m_Cpu += m_Timing[0].cpuMainThreadFrameTime;
                m_Wait += m_Timing[0].cpuMainThreadPresentWaitTime;
                m_Render += m_Timing[0].cpuRenderThreadFrameTime;
                m_Gpu += m_Timing[0].gpuFrameTime;
            }
            if (m_Whole.Valid && m_Whole.LastValue > 0)
            {
                double idle = 0;
                foreach (var wait in m_Waits) if (wait.Valid) idle += wait.LastValue * 1e-6;
                m_Idle += idle;
                // (less this very reading, as the last frame had it)
                float work = (float)Math.Max(0, m_Whole.LastValue * 1e-6 - idle - m_OwnLast);
                m_Work.Add(work);
                var (ms, frames) = m_Where.TryGetValue(Where, out var was) ? was : default;
                m_Where[Where] = (ms + work, frames + 1);
            }
            float dt = Time.unscaledDeltaTime * 1000f;
            if (m_Frames > 0) { m_Worst = Mathf.Max(m_Worst, dt); if (dt > 33f) m_Hitches++; m_Times.Add(dt); }
            if (m_GfxMemory.Valid) m_GfxPeak = Math.Max(m_GfxPeak, m_GfxMemory.LastValue);
            if (m_TextureMemory.Valid) m_TexturePeak = Math.Max(m_TexturePeak, m_TextureMemory.LastValue);
            if (m_GcAlloc.Valid) m_Alloc += m_GcAlloc.LastValue;
            foreach (var (name, rec) in m_Counters)
                if (rec.Valid) m_Counted[name] = (m_Counted.TryGetValue(name, out var c) ? c : 0) + rec.LastValue;
            m_Frames++;
            m_AllFrames++;
            bool spike = m_Frames > 1 && dt > SpikeMs;
            if (spike) s_Frame.Clear();
            if (m_MainOnly) ReadQuiet(spike);
            foreach (var (name, rec) in m_Markers)
            {
                if (!rec.Valid) continue;
                double ms = rec.LastValue * 1e-6;
                if (ms <= 0 || ms > 1e5) continue; // (a few markers count things, not time: billions of "ms")
                m_Total[name] = (m_Total.TryGetValue(name, out var t) ? t : 0) + ms;
                if (spike && ms > 1.0) s_Frame.Add((name, ms));
            }
            if (spike)
                Spikes.Add($"{dt:0} ms [{Tag}] (main {m_Timing[0].cpuMainThreadFrameTime:0.0}, this log {m_OwnLast:0.0}, render {m_Timing[0].cpuRenderThreadFrameTime:0.0}, gpu {m_Timing[0].gpuFrameTime:0.0}): " + string.Join(", ", s_Frame.OrderByDescending(m => m.ms).Take(14).Select(m => $"{m.name} {m.ms:0.0}"))
                    + " | events " + Stealth.Level.FrameEvents.Recent(4));
        }

        /// <summary>A frame longer than this is a spike: its biggest markers are written down (<see cref="Spikes"/>).</summary>
        public float SpikeMs { get; init; } = 33f;

        /// <summary>What the caller is doing now (written beside each spike).</summary>
        internal string Tag = "";

        /// <summary>The kind of place the player is in now: the main thread's work is averaged by it (<see cref="Work"/>).</summary>
        internal string Where = "";

        /// <summary>Every spike so far: its length and the markers that took more than a millisecond in it, biggest first.</summary>
        public readonly List<string> Spikes = new();

        static readonly List<(string name, double ms)> s_Frame = new();

        /// <summary>The renderer's counters, per frame on average over the phase (a development player has them).</summary>
        public string Counts() => m_Frames == 0 || m_Counted.Count == 0 ? "(no counters)" :
            string.Join(", ", m_Counted.Select(kv => $"{kv.Key.Replace(" Count", "").ToLowerInvariant()} {kv.Value / m_Frames:0}"));

        public string Summary() => m_Frames == 0 ? "" :
            $"main {m_Cpu / m_Frames:0.0} ms (waiting for present {m_Wait / m_Frames:0.0}), render {m_Render / m_Frames:0.0} ms, gpu {m_Gpu / m_Frames:0.0} ms, worst frame {m_Worst:0} ms, " +
            $"{m_Hitches} hitches > 33 ms, GC {m_Alloc / m_Frames / 1024:0.0} KB/frame, {GC.CollectionCount(0) - m_Gc0} collections" +
            (m_Markers.Count == 0 ? " (no markers read)" : "");

        /// <summary>
        /// The processor alone: what the main thread worked a frame — without its wait for the picture and without this reading —
        /// its spread, the render thread and the video card beside it, and the average by place (<see cref="Where"/>).
        /// </summary>
        internal string Work()
        {
            if (m_Work.Count == 0) return "(no timings)";
            var t = m_Work.OrderBy(x => x).ToList();
            float P(float q) => t[Mathf.Clamp(Mathf.RoundToInt(q * (t.Count - 1)), 0, t.Count - 1)];
            return $"main thread works {t.Average():0.00} ms a frame (p50 {P(0.5f):0.00}, p95 {P(0.95f):0.00}, p99 {P(0.99f):0.00}; {100f * t.Count(x => x > 6.25f) / t.Count:0} % of frames over 6.25), " +
                   $"waits {m_Idle / t.Count:0.00}, render thread {m_Render / m_Frames:0.00}, gpu {m_Gpu / m_Frames:0.00}, this log {m_Own / m_Frames:0.00}; " +
                   $"allocates {m_Alloc / m_Frames / 1024:0.0} KB a frame, {GC.CollectionCount(0) - m_Gc0} collections; by place: " +
                   string.Join(", ", m_Where.OrderByDescending(w => w.Value.frames).Take(12).Select(w => $"{w.Key} {w.Value.ms / w.Value.frames:0.00} ({100f * w.Value.frames / t.Count:0} %)"));
        }

        /// <summary>The spread of the frames (percentiles), how many were over 18 and 25 ms, and the video memory at its most.</summary>
        public string Spread()
        {
            if (m_Times.Count == 0) return "";
            var t = m_Times.OrderBy(x => x).ToList();
            float P(float q) => t[Mathf.Clamp(Mathf.RoundToInt(q * (t.Count - 1)), 0, t.Count - 1)];
            return $"frames {t.Count}: p50 {P(0.5f):0.0} ms, p95 {P(0.95f):0.0}, p99 {P(0.99f):0.0}, p99.9 {P(0.999f):0.0}; " +
                   $"{t.Count(x => x > 18f)} over 18 ms, {t.Count(x => x > 25f)} over 25 ms; " +
                   $"gfx memory peak {m_GfxPeak / 1048576} MB, textures {m_TexturePeak / 1048576} MB";
        }

        /// <summary>The markers that took the most, ms per frame over every sampled frame.</summary>
        public IEnumerable<string> Top(int n) => m_Total.OrderByDescending(kv => kv.Value).Take(n)
            .Select(kv => $"{kv.Value / Math.Max(1, m_AllFrames):0.00} ms  {kv.Key}" + (m_MainOnly && m_Category.TryGetValue(kv.Key, out var c) ? $"  [{c}]" : ""));

        /// <summary>Frames sampled since the minute began.</summary>
        public int Frames => m_Frames;

        /// <summary>
        /// The game's own markers (scripts) from <paramref name="least"/> ms a frame up, the most first — inner ones too
        /// (LB.*, a device kind's tick), which the whole list's top never reaches.
        /// </summary>
        public IEnumerable<string> Scripts(float least) => m_Total
            .Where(kv => m_Category.TryGetValue(kv.Key, out var c) && c == "Scripts" && kv.Value / Math.Max(1, m_AllFrames) >= least)
            .OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value / Math.Max(1, m_AllFrames):0.000} ms  {kv.Key}");

        /// <summary>Forget the markers' totals (<see cref="Top"/> then covers only what is sampled from here on).</summary>
        public void ClearTop()
        {
            m_Total.Clear();
            m_AllFrames = 0;
        }

        public void Dispose()
        {
            foreach (var (_, rec) in m_Markers) rec.Dispose();
            foreach (var (_, rec) in m_Quiet) rec.Dispose();
            m_Quiet.Clear();
            foreach (var (_, rec) in m_Counters) rec.Dispose();
            m_GcAlloc.Dispose();
            m_GfxMemory.Dispose();
            m_TextureMemory.Dispose();
            m_Markers.Clear();
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Frame.Clear();
        }
    }
}
