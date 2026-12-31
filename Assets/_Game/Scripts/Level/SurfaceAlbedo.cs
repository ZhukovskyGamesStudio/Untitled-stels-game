using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The colour a material's surface reflects, as the lighting gets it (linear albedo): its base colour times its base
    /// texture's average, read back once from the GPU and kept (the player's textures cannot be read on the CPU); of a
    /// see-through material only what is not see-through, and the little its glass sends back. For the
    /// room's solved bounce light (<see cref="RoomRadiosity.Surfaces"/>), picture only. Main thread.
    /// </summary>
    public static class SurfaceAlbedo
    {
        static readonly Dictionary<Material, Vector3> s_Known = new();
        static readonly Dictionary<Texture, Color> s_Average = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Known.Clear();
            s_Average.Clear();
            s_Asked.Clear();
        }

        static readonly HashSet<Texture> s_Asked = new(); // (their averages are on the way from the graphics card)

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), BaseMapId = Shader.PropertyToID("_BaseMap");

        /// <summary>The material's linear albedo (white without a base colour, a texture's average when it has one).</summary>
        public static Vector3 Of(Material m)
        {
            if (m == null) return Vector3.one * 0.5f;
            if (s_Known.TryGetValue(m, out var a)) return a;
            var c = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId).linear : Color.white;
            var t = AverageOf(m.HasProperty(BaseMapId) ? m.GetTexture(BaseMapId) : null);
            a = new Vector3(Mathf.Clamp01(c.r * t.r), Mathf.Clamp01(c.g * t.g), Mathf.Clamp01(c.b * t.b));
            // (a see-through material — a window's pane, water, a machine's pane, a web: the light that goes through is
            // not sent back. Glass drawn opaque, like a door's satin panes, is not asked here: by its name a piece's
            // colour leaves it out)
            if (SeeThrough(m)) a = Through(a, c.a * t.a);
            return s_Known[m] = a;
        }

        /// <summary>Asks for a material's colour ahead of <see cref="Of"/>, which then need not stand and wait for the graphics card; it is there once <see cref="Asking"/> is over.</summary>
        public static void Ask(Material m)
        {
            if (m == null || s_Known.ContainsKey(m) || !m.HasProperty(BaseMapId)) return;
            var tex = m.GetTexture(BaseMapId);
            if (tex == null || s_Average.ContainsKey(tex) || !s_Asked.Add(tex)) return;
            var rt = Small(tex);
            AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAFloat, request =>
            {
                if (s_Asked.Remove(tex)) s_Average[tex] = Mean(request); // (forgotten meanwhile: nobody asks any more)
            });
            RenderTexture.ReleaseTemporary(rt); // (the copy is queued before anything that may take it next)
        }

        /// <summary>Colours asked for ahead are still on their way.</summary>
        public static bool Asking => s_Asked.Count > 0;

        /// <summary>The material lets what is behind it show (it is drawn after the opaque things, blended).</summary>
        public static bool SeeThrough(Material m) => m != null && m.renderQueue >= (int)RenderQueue.Transparent;

        /// <summary>A see-through surface's albedo (pure): its colour where it is not see-through (<paramref name="alpha"/>), the glass's own little elsewhere.</summary>
        public static Vector3 Through(Vector3 colour, float alpha)
        {
            float solid = Mathf.Clamp01(alpha);
            return colour * solid + Vector3.one * (RoomRadiosity.GlassReflects * (1f - solid));
        }

        /// <summary>Forgets what it read (a new style or house: materials may be gone).</summary>
        public static void Forget()
        {
            s_Known.Clear();
            s_Average.Clear();
            s_Asked.Clear();
        }

        /// <summary>A texture's average colour, linear: drawn small into a float target and read back.</summary>
        static Color AverageOf(Texture tex)
        {
            if (tex == null) return Color.white;
            if (s_Average.TryGetValue(tex, out var c)) return c;
            var rt = Small(tex);
            var request = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAFloat);
            request.WaitForCompletion();
            c = Mean(request);
            RenderTexture.ReleaseTemporary(rt);
            return s_Average[tex] = c;
        }

        static RenderTexture Small(Texture tex)
        {
            const int size = 32;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active; // (Blit leaves its target active)
            Graphics.Blit(tex, rt);
            RenderTexture.active = was;
            return rt;
        }

        static Color Mean(AsyncGPUReadbackRequest request)
        {
            var c = Color.white;
            if (!request.hasError)
            {
                var data = request.GetData<float>();
                double r = 0, g = 0, b = 0, a = 0;
                int n = data.Length / 4;
                for (int i = 0; i < n; i++) { r += data[i * 4]; g += data[i * 4 + 1]; b += data[i * 4 + 2]; a += data[i * 4 + 3]; }
                // (the alpha too: how much of a see-through material is there at all — a web's threads)
                if (n > 0) c = new Color((float)(r / n), (float)(g / n), (float)(b / n), (float)(a / n));
            }
            return c;
        }
    }
}
