using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Game
{
    /// <summary>
    /// The shader variants the houses draw with, made ready behind the loading screen (Boot). The driver compiles a variant at its
    /// first draw and keeps it on the disk: the first run after a shader change stood still for 4 s, four times, in the
    /// middle of rooms (2026-12-16), the next ones never. The list is traced from real runs of the player
    /// (-traceshaders, Tools/warm_shaders.py → Data/WarmShaders.txt): shader, pass, keywords by tabs, as the player
    /// numbers its passes.
    /// </summary>
    public static class WarmShaders
    {
        /// <summary>The longest the game's readiness waits for it, seconds: what is left is made at its first draw, as before.</summary>
        const float AtMost = 90f;
        /// <summary>
        /// How much of a frame goes to it, seconds: behind the splash, and when the player waits for the game (a variant the
        /// driver has to compile takes longer, one at a time).
        /// </summary>
        const float PerFrame = 0.004f, PerFrameWaited = 0.05f;

        /// <summary>The list as a collection; <paramref name="unknown"/> — lines whose shader or pass is not there.</summary>
        public static GraphicsStateCollection Read(string list, IReadOnlyList<Shader> shaders, out int unknown)
        {
            unknown = 0;
            // (for this device and quality level: a collection of none warned 503 times "WarmUp may be inaccurate due to
            // GraphicsDeviceType mismatch", then "… Quality Level mismatch")
            var all = new GraphicsStateCollection { graphicsDeviceType = SystemInfo.graphicsDeviceType, runtimePlatform = Application.platform, qualityLevelName = QualitySettings.names[QualitySettings.GetQualityLevel()] };
            var keywords = new List<LocalKeyword>();
            foreach (string line in list.Split('\n'))
            {
                var parts = line.TrimEnd('\r').Split('\t');
                if (parts.Length != 3) continue;
                Shader shader = null;
                foreach (var s in shaders) if (s != null && s.name == parts[0]) shader = s;
                if (shader == null || !uint.TryParse(parts[1], out uint pass) || pass >= shader.passCount) { unknown++; continue; }
                keywords.Clear();
                foreach (string name in parts[2].Split(' '))
                {
                    if (name.Length == 0) continue;
                    var keyword = shader.keywordSpace.FindKeyword(name);
                    if (keyword.isValid) keywords.Add(keyword); // (one the shader no longer has: the variant without it)
                }
                all.AddVariant(shader, new PassIdentifier(0u, pass), keywords.ToArray());
            }
            return all;
        }

        /// <summary>Makes them ready, a slice a frame (a bigger one while <paramref name="waited"/> for): the window goes on answering; <paramref name="reached"/> hears the share done.</summary>
        public static IEnumerator WarmUp(TextAsset list, Shader[] shaders, System.Func<bool> waited, System.Action<float> reached)
        {
            if (list == null || shaders == null || Application.isEditor || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            float from = Time.realtimeSinceStartup, frame = from, longest = 0f;
            var all = Read(list.text, shaders, out int unknown);
            int asked = 0, count = all.variantCount;
            while (asked < count && !all.isWarmedUp && Time.realtimeSinceStartup - from < AtMost)
            {
                float step = Time.realtimeSinceStartup;
                all.WarmUpProgressively(1, default).Complete();
                asked++;
                float now = Time.realtimeSinceStartup;
                longest = Mathf.Max(longest, now - step);
                if (now - frame < (waited() ? PerFrameWaited : PerFrame)) continue;
                reached(asked / (float)count);
                yield return null;
                frame = Time.realtimeSinceStartup;
            }
            Debug.Log($"[Boot] shaders made ready: {asked} of {count} asked for in {Time.realtimeSinceStartup - from:0.0} s (longest {longest * 1000f:0} ms){(all.isWarmedUp ? "" : "; NOT all ready")}{(unknown > 0 ? $"; {unknown} of the list unknown" : "")}");
        }
    }
}
