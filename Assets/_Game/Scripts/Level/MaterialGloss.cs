using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How smooth and how metal a material is on the whole: its numbers, or, where a mask map carries them, the map's
    /// average. Tells which materials mirror their room (<see cref="RoomProbes.Mirrors"/>) — the asset builder switches the
    /// room's picture off on the rest, and a test holds every material to it.
    /// </summary>
    public static class MaterialGloss
    {
        /// <summary>The shader of things' surfaces: its smoothness comes from the mask (times the material's), its metal is the mask's or the material's own, whichever is more.</summary>
        public const string SurfaceShader = "Stealth/Surface";
        /// <summary>URP's lit shader.</summary>
        public const string LitShader = "Universal Render Pipeline/Lit";
        /// <summary>The game's own version of it, for opaque things: the room's light per pixel and our lighting (Art/Shaders/Lit.shader).</summary>
        public const string RoomLitShader = "Stealth/Lit";
        /// <summary>And of it for glass: a pane mirrors its room where the room's things stand (Art/Shaders/Glass.shader, <see cref="GlassRooms"/>).</summary>
        public const string GlassShader = "Stealth/Glass";
        /// <summary>URP's switch: the material takes no reflection probe (screen reflections stay).</summary>
        public const string NoMirrorKeyword = "_ENVIRONMENTREFLECTIONS_OFF";
        /// <summary>The switch's property on the material (1 — mirrors).</summary>
        public const string MirrorProperty = "_EnvironmentReflections";

        /// <summary>Whether the rule is about this material at all: a lit one of ours.</summary>
        public static bool Lit(Material m) => m != null && m.shader != null && (m.shader.name == SurfaceShader || Plain(m.shader));

        /// <summary>
        /// A see-through material that is a layer on a surface or a thread in a room, not glass or water: a stain of a
        /// room's decay, a spider's web. It wears our version of the lit shader too and reads the room's light as the
        /// surface under it does (with URP's it knew only the engine's lights: lit through walls by a lamp without a
        /// shadow map, dark where no ceiling fixture is an engine light). By the material's name: the asset builder's
        /// rule (RoomLitBuilder) and the tests go by this.
        /// </summary>
        public static bool Layer(string material) =>
            material != null && (material == "Web" || material.StartsWith("Dc_floor_", System.StringComparison.Ordinal) || material.StartsWith("Dc_wall_", System.StringComparison.Ordinal));

        /// <summary>A see-through material that is a pane of glass (not water): by its name, as <see cref="Layer"/>.</summary>
        public static bool Glass(string material) => material is "Window" or "StairGlass" or "CarWindow" or "CarGlass" or "VanGlass" or "MachinePane" or "BunkerGlass";

        /// <summary>URP's lit shader or our versions of it: the same properties and keywords, a material made without a surface of ours.</summary>
        public static bool Plain(Shader shader) => shader != null && shader.name is LitShader or RoomLitShader or GlassShader;

        /// <summary>The material's smoothness and metal on the whole, 0..1.</summary>
        public static (float smoothness, float metal) Of(Material m)
        {
            float smoothness = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f;
            float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            bool surface = m.shader.name == SurfaceShader;
            if ((surface || m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) && m.HasProperty("_MetallicGlossMap"))
            {
                var mask = m.GetTexture("_MetallicGlossMap");
                var mean = mask != null ? Mean(mask) : Color.white; // (no map: the shader reads white)
                smoothness *= mean.a;
                metal = surface ? Mathf.Max(mean.r, metal) : mean.r; // (Stealth/Surface: the mask's, or the material's own where more)
            }
            return (smoothness, metal);
        }

#if UNITY_EDITOR
        static readonly System.Collections.Generic.Dictionary<string, Color> s_Means = new();
        static readonly System.Collections.Generic.Dictionary<(string, float), float> s_Parts = new();

        /// <summary>
        /// Whether a material mirrors its room: gloss or metal on the whole, or — on <see cref="RoomLitShader"/>, which
        /// tells pixel from pixel — in a good part of its mask (<see cref="RoomProbes.MirrorPart"/>).
        /// </summary>
        public static bool Mirrors(Material m)
        {
            var (smoothness, metal) = Of(m);
            return RoomProbes.Mirrors(smoothness, metal) || Part(m) >= RoomProbes.MirrorPart;
        }

        /// <summary>The share of a <see cref="RoomLitShader"/> material's mask that is gloss or metal, 0..1 (0: no mask, another shader).</summary>
        public static float Part(Material m)
        {
            if (m.shader.name != RoomLitShader || !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") || !m.HasProperty("_MetallicGlossMap")) return 0f;
            string path = UnityEditor.AssetDatabase.GetAssetPath(m.GetTexture("_MetallicGlossMap"));
            if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return 0f;
            float smooth = m.GetFloat("_Smoothness");
            if (s_Parts.TryGetValue((path, smooth), out float known)) return known;
            var file = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            int mirrors = 0, count = 0;
            if (file.LoadImage(System.IO.File.ReadAllBytes(path)))
            {
                var pixels = file.GetPixels32();
                for (int k = 0; k < pixels.Length; k += 7, count++) // (as in Mean)
                    if (RoomProbes.Mirrors(pixels[k].a / 255f * smooth, pixels[k].r / 255f)) mirrors++;
            }
            Object.DestroyImmediate(file);
            return s_Parts[(path, smooth)] = mirrors / (float)Mathf.Max(1, count);
        }
#endif

        /// <summary>
        /// A texture's average colour. In the editor — from its file, as stored (a colour map's is sRGB; the asset build and
        /// the tests run with no graphics device: nothing can be drawn and read back there); in a player — drawn small into a
        /// linear target and read back, so a colour map's average comes linear there. The masks this is for are linear data:
        /// the same either way.
        /// </summary>
        public static Color Mean(Texture texture)
        {
#if UNITY_EDITOR
            string path = UnityEditor.AssetDatabase.GetAssetPath(texture);
            if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
            {
                if (s_Means.TryGetValue(path, out var known)) return known;
                var file = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                var mean = Color.white;
                if (file.LoadImage(System.IO.File.ReadAllBytes(path)))
                {
                    var pixels = file.GetPixels32();
                    long r = 0, g = 0, b = 0, a = 0, count = 0;
                    for (int k = 0; k < pixels.Length; k += 7) // (a stride that is no divisor of a power of two: no column is skipped)
                    {
                        var c = pixels[k];
                        r += c.r; g += c.g; b += c.b; a += c.a;
                        count++;
                    }
                    float to = 1f / (255f * Mathf.Max(1, count));
                    mean = new Color(r * to, g * to, b * to, a * to);
                }
                Object.DestroyImmediate(file);
                s_Means[path] = mean;
                return mean;
            }
#endif
            const int n = 8;
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var was = RenderTexture.active;
            Graphics.Blit(texture, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            read.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var sum = Vector4.zero;
            foreach (var c in read.GetPixels()) sum += (Vector4)c;
            if (Application.isPlaying) Object.Destroy(read);
            else Object.DestroyImmediate(read);
            return sum / (n * n);
        }
    }
}
