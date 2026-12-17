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
        readonly FrameTiming[] m_Timing = new FrameTiming[1];
        double m_Cpu, m_Wait, m_Render, m_Gpu, m_Alloc;
        float m_Worst;
        int m_Frames, m_AllFrames, m_Hitches, m_Gc0;
        ProfilerRecorder m_GcAlloc, m_GfxMemory, m_TextureMemory;
        readonly List<float> m_Times = new();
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
        /// </summary>
        public PerfProfile(bool markers = true)
        {
            m_GcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            m_GfxMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            m_TextureMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            if (!markers) return;
            foreach (var name in CounterNames) m_Counters.Add((name, ProfilerRecorder.StartNew(ProfilerCategory.Render, name)));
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
                m_Markers.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, 1)));
                if (m_Markers.Count >= 3000) break;
            }
        }

        public void Begin()
        {
            m_Cpu = m_Wait = m_Render = m_Gpu = m_Alloc = 0;
            m_Worst = 0f;
            m_Frames = m_Hitches = 0;
            m_Gc0 = GC.CollectionCount(0);
            m_Times.Clear();
            m_GfxPeak = m_TexturePeak = 0;
            m_Counted.Clear();
        }

        /// <summary>Once a frame.</summary>
        public void Sample()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, m_Timing) > 0)
            {
                m_Cpu += m_Timing[0].cpuMainThreadFrameTime;
                m_Wait += m_Timing[0].cpuMainThreadPresentWaitTime;
                m_Render += m_Timing[0].cpuRenderThreadFrameTime;
                m_Gpu += m_Timing[0].gpuFrameTime;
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
            foreach (var (name, rec) in m_Markers)
            {
                if (!rec.Valid) continue;
                double ms = rec.LastValue * 1e-6;
                if (ms <= 0 || ms > 1e5) continue; // (a few markers count things, not time: billions of "ms")
                m_Total[name] = (m_Total.TryGetValue(name, out var t) ? t : 0) + ms;
                if (spike && ms > 1.0) s_Frame.Add((name, ms));
            }
            if (spike)
                Spikes.Add($"{dt:0} ms [{Tag}] (main {m_Timing[0].cpuMainThreadFrameTime:0.0}, render {m_Timing[0].cpuRenderThreadFrameTime:0.0}, gpu {m_Timing[0].gpuFrameTime:0.0}): " + string.Join(", ", s_Frame.OrderByDescending(m => m.ms).Take(14).Select(m => $"{m.name} {m.ms:0.0}"))
                    + " | events " + Stealth.Level.FrameEvents.Recent(4));
        }

        /// <summary>A frame longer than this is a spike: its biggest markers are written down (<see cref="Spikes"/>).</summary>
        public float SpikeMs { get; init; } = 33f;

        /// <summary>What the caller is doing now (written beside each spike).</summary>
        internal string Tag = "";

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
            .Select(kv => $"{kv.Value / Math.Max(1, m_AllFrames):0.00} ms  {kv.Key}");

        /// <summary>Forget the markers' totals (<see cref="Top"/> then covers only what is sampled from here on).</summary>
        public void ClearTop()
        {
            m_Total.Clear();
            m_AllFrames = 0;
        }

        public void Dispose()
        {
            foreach (var (_, rec) in m_Markers) rec.Dispose();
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
