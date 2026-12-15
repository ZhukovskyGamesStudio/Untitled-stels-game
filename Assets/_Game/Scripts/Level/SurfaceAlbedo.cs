using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The colour a material's surface reflects, as the lighting gets it (linear albedo): its base colour times its base
    /// texture's average, read back once from the GPU and kept (the player's textures cannot be read on the CPU). For the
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
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), BaseMapId = Shader.PropertyToID("_BaseMap");

        /// <summary>The material's linear albedo (white without a base colour, a texture's average when it has one).</summary>
        public static Vector3 Of(Material m)
        {
            if (m == null) return Vector3.one * 0.5f;
            if (s_Known.TryGetValue(m, out var a)) return a;
            var c = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId).linear : Color.white;
            var t = AverageOf(m.HasProperty(BaseMapId) ? m.GetTexture(BaseMapId) : null);
            a = new Vector3(Mathf.Clamp01(c.r * t.r), Mathf.Clamp01(c.g * t.g), Mathf.Clamp01(c.b * t.b));
            return s_Known[m] = a;
        }

        /// <summary>Forgets what it read (a new style or house: materials may be gone).</summary>
        public static void Forget()
        {
            s_Known.Clear();
            s_Average.Clear();
        }

        /// <summary>A texture's average colour, linear: drawn small into a float target and read back.</summary>
        static Color AverageOf(Texture tex)
        {
            if (tex == null) return Color.white;
            if (s_Average.TryGetValue(tex, out var c)) return c;
            const int size = 32;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active; // (Blit leaves its target active)
            Graphics.Blit(tex, rt);
            RenderTexture.active = was;
            var request = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAFloat);
            request.WaitForCompletion();
            c = Color.white;
            if (!request.hasError)
            {
                var data = request.GetData<float>();
                double r = 0, g = 0, b = 0;
                int n = data.Length / 4;
                for (int i = 0; i < n; i++) { r += data[i * 4]; g += data[i * 4 + 1]; b += data[i * 4 + 2]; }
                if (n > 0) c = new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
            }
            RenderTexture.ReleaseTemporary(rt);
            return s_Average[tex] = c;
        }
    }
}
