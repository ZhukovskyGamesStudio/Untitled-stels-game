using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;

namespace Stealth.Dev
{
    /// <summary>
    /// The video card's time by render pass (dev tooling, a development player has it): every profiler marker that
    /// samples the card (the render category's: the pipeline's passes) read with a recorder of the card's time and summed over the frames
    /// sampled. A pass inside another is counted in both. A marker exists from its first use on: <see cref="TakeNew"/>
    /// before each stretch that is measured.
    /// </summary>
    sealed class GpuPassTimes : IDisposable
    {
        readonly List<(string name, ProfilerRecorder rec)> m_Passes = new();
        readonly HashSet<string> m_Known = new();
        readonly Dictionary<string, double> m_Total = new();
        readonly List<ProfilerRecorderHandle> m_Handles = new();
        int m_Frames, m_Available;

        public GpuPassTimes() => TakeNew();

        /// <summary>How many passes are read.</summary>
        public int Count => m_Passes.Count;

        /// <summary>Recorders for the card-sampling markers made since the last call. Returns how many were new.</summary>
        public int TakeNew()
        {
            m_Handles.Clear();
            ProfilerRecorderHandle.GetAvailable(m_Handles);
            if (m_Handles.Count == m_Available) return 0;
            m_Available = m_Handles.Count;
            int taken = 0;
            foreach (var h in m_Handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                // (the render passes alone: the pipeline's samplers are all of this category)
                if (d.Category != ProfilerCategory.Render || d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds || (d.Flags & MarkerFlags.SampleGPU) == 0) continue;
                if (!m_Known.Add(d.Category.Name + "/" + d.Name)) continue;
                m_Passes.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.GpuRecorder)));
                taken++;
            }
            return taken;
        }

        /// <summary>A new stretch: the sums start over.</summary>
        public void Begin()
        {
            m_Total.Clear();
            m_Frames = 0;
        }

        /// <summary>Once a frame.</summary>
        public void Sample()
        {
            m_Frames++;
            foreach (var (name, rec) in m_Passes)
            {
                if (!rec.Valid) continue;
                double ms = rec.LastValue * 1e-6;
                if (ms <= 0 || ms > 1e4) continue;
                m_Total[name] = (m_Total.TryGetValue(name, out var t) ? t : 0) + ms;
            }
        }

        /// <summary>The passes that held the card the longest, ms a frame over the stretch, from <paramref name="least"/> up.</summary>
        public IEnumerable<string> Top(int n, double least) => m_Total.Select(kv => (kv.Key, ms: kv.Value / Math.Max(1, m_Frames)))
            .Where(p => p.ms >= least).OrderByDescending(p => p.ms).Take(n).Select(p => $"{p.ms:0.00} {p.Key}");

        public void Dispose()
        {
            foreach (var (_, rec) in m_Passes) rec.Dispose();
            m_Passes.Clear();
        }
    }
}
