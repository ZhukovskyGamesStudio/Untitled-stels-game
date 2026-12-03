using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The profiler captures of the "isolate" scenario (Logs/profile/*.raw) as text (dev tooling): for each capture, the
    /// main thread's and the render thread's call tree, samples of one name merged, every node's milliseconds per frame on
    /// average, down to <see cref="MinMs"/> — where a frame's CPU time goes, read without opening the Profiler window.
    ///   Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.ProfileReport.Batch -logFile Logs/profile_report.log
    /// → Logs/profile/&lt;capture&gt;.txt
    /// </summary>
    public static class ProfileReport
    {
        const float MinMs = 0.03f;
        const int MaxDepth = 14;
        const char Sep = (char)1; // (between the names of a path: no marker name has it)

        public static void Batch()
        {
            int code = 0;
            try
            {
                foreach (var raw in Directory.GetFiles("Logs/profile", "*.raw").OrderBy(f => File.GetLastWriteTimeUtc(f)))
                {
                    var text = Report(raw);
                    File.WriteAllText(Path.ChangeExtension(raw, ".txt"), text);
                    Debug.Log($"[Profile] {raw}: {text.Split('\n').Length} lines");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            Debug.Log("[Profile] done");
            BatchExit.Quit(code);
        }

        static string Report(string raw)
        {
            ProfilerDriver.ClearAllFrames();
            if (!ProfilerDriver.LoadProfile(Path.GetFullPath(raw), false)) return "could not load " + raw;
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            // (the first and last few frames: the capture starting and stopping)
            first += 5;
            last -= 2;
            var sb = new StringBuilder();
            sb.AppendLine($"{Path.GetFileName(raw)}: frames {first}..{last}");
            if (last <= first) return sb.ToString();
            // the threads, by name, from the first frame
            var threads = new List<(int index, string name)>();
            for (int t = 0; t < 256; t++)
            {
                using var v = ProfilerDriver.GetRawFrameDataView(first, t);
                if (v == null || !v.valid) break;
                threads.Add((t, v.threadGroupName + "/" + v.threadName));
            }
            sb.AppendLine("threads: " + string.Join(", ", threads.Select(t => t.name)));
            foreach (var (index, name) in threads)
            {
                if (!name.EndsWith("/Main Thread") && !name.EndsWith("/Render Thread")) continue;
                var total = new Dictionary<string, double>();
                var calls = new Dictionary<string, double>();
                var order = new List<string>();
                int frames = 0;
                for (int f = first; f <= last; f++)
                {
                    using var h = ProfilerDriver.GetHierarchyFrameDataView(f, index, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                        HierarchyFrameDataView.columnTotalTime, false);
                    if (h == null || !h.valid) continue;
                    frames++;
                    Walk(h, h.GetRootItemID(), "", 0, total, calls, order);
                }
                sb.AppendLine();
                sb.AppendLine($"== {name}: {frames} frames, ms per frame (calls per frame)");
                // a tree: children under their parent, biggest first, the small ones left out
                var kids = new Dictionary<string, List<string>>();
                foreach (var path in order)
                {
                    int cut = path.LastIndexOf(Sep);
                    string parent = cut < 0 ? "" : path.Substring(0, cut);
                    if (!kids.TryGetValue(parent, out var list)) kids[parent] = list = new List<string>();
                    list.Add(path);
                }
                void Print(string parent, int depth)
                {
                    if (!kids.TryGetValue(parent, out var list)) return;
                    foreach (var path in list.OrderByDescending(x => total[x]))
                    {
                        double ms = total[path] / frames;
                        if (ms < MinMs) continue;
                        string leaf = path.Substring(path.LastIndexOf(Sep) + 1);
                        sb.AppendLine($"{new string(' ', depth * 2)}{ms,7:0.00}  {leaf}  ({calls[path] / frames:0.#})");
                        Print(path, depth + 1);
                    }
                }
                Print("", 0);
            }
            return sb.ToString();
        }

        static void Walk(HierarchyFrameDataView h, int id, string path, int depth, Dictionary<string, double> total,
            Dictionary<string, double> calls, List<string> order)
        {
            var children = new List<int>();
            h.GetItemChildren(id, children);
            foreach (var c in children)
            {
                string p = depth == 0 ? h.GetItemName(c) : path + Sep + h.GetItemName(c);
                double ms = h.GetItemColumnDataAsFloat(c, HierarchyFrameDataView.columnTotalTime);
                if (!total.ContainsKey(p)) { total[p] = 0; calls[p] = 0; order.Add(p); }
                total[p] += ms;
                calls[p] += h.GetItemColumnDataAsFloat(c, HierarchyFrameDataView.columnCalls);
                if (depth < MaxDepth && ms >= MinMs * 0.25f) Walk(h, c, p, depth + 1, total, calls, order);
            }
        }
    }
}
