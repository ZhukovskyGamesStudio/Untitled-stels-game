using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// Every model's own baked maps (the builder lists them: AssetBuilder.Shapes), a model a slice in the order of
    /// <see cref="Models"/>. When the game starts they are copied into two texture arrays, one pair of textures for the
    /// whole game — so the furniture of a room can still be merged into one mesh whatever models it is made of
    /// (<see cref="ShapeMaps"/>). The copy is the graphics card's (compressed blocks as they are): all the pictures of
    /// one kind must be of one size and format, which the builder sees to.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Shape Library", fileName = "ShapeLibrary")]
    public class ShapeLibrary : ScriptableObject
    {
        [Tooltip("Normals of the models' detailed versions: RG, tangent space of the second UV set.")]
        public Texture2D[] Normals = System.Array.Empty<Texture2D>();
        [Tooltip("R occlusion (1 open), G outer edges (0 an edge), B cavities (0 a tight corner).")]
        public Texture2D[] Masks = System.Array.Empty<Texture2D>();
        [Tooltip("The model files the slices belong to, in order (Tools/Blender/shapebake.py's names).")]
        public string[] Models = System.Array.Empty<string>();
        [Tooltip("Every mesh of those models…")]
        public Mesh[] Meshes = System.Array.Empty<Mesh>();
        [Tooltip("…and the slice of each (the same order).")]
        public int[] Slices = System.Array.Empty<int>();
        [Tooltip("…and which of the mesh's UV sets the maps were baked over (1: the second, 2: the third — a part that came with a spare set of its own has the baked one after it).")]
        public int[] Channels = System.Array.Empty<int>();
        [Tooltip("The surface textures that came at twice their old size (2K scans): shown a detail level down when the player asks for the old models.")]
        public Texture2D[] HighRes = System.Array.Empty<Texture2D>();

        static readonly int NormalsId = Shader.PropertyToID("_ShapeNormals"), MasksId = Shader.PropertyToID("_ShapeMasks"), BoundId = Shader.PropertyToID("_ShapesBound");
        static ShapeLibrary s_Bound;
        static Texture2DArray s_Normals, s_Masks;          // what the shaders read
        static Texture2DArray s_TopNormals, s_TopMasks;    // packed from the pictures, at s_PackedSkip: the smaller ones are cut from these
        static bool s_Detail = true;
        static int s_Skip;
        static int s_PackedSkip;                // the Skip the arrays were packed from the pictures at

        /// <summary>
        /// The pictures are let go of once packed (a player's build only): held by the library they stayed in video memory
        /// beside their copies - GBs twice over at full size, past an 8 GB card's room, the driver paging textures in and
        /// out for frames of 100 ms. Read back from disk later they copied as garbage (blotched and black furniture), so
        /// they are never packed again in that run. The editor keeps them (its tools pack again, play after play).
        /// </summary>
        static bool LetsGo => Application.isPlaying && !Application.isEditor;

        /// <summary>
        /// The detail levels of the baked maps left out from the top (Settings → Picture: texture size; 0 the full 2K).
        /// The pictures themselves ignore the engine's global limit (the builder imports them so): the level is chosen here.
        /// Smaller than the arrays were packed at: cut from them on the card (and back to it any time). Bigger: from the next
        /// start of the game (<see cref="AfterRestart"/>; the pictures are gone - <see cref="LetsGo"/>).
        /// </summary>
        public static int Skip
        {
            get => s_Skip;
            set
            {
                value = Mathf.Max(0, value);
                if (s_Skip == value) return;
                s_Skip = value;
                var bound = s_Bound;
                if (bound == null) return;
                if (s_TopNormals != null && s_TopMasks != null && value >= s_PackedSkip)
                {
                    Show(value - s_PackedSkip);
                    return;
                }
                if (!LetsGo) { s_Bound = null; bound.Bind(); }
            }
        }

        /// <summary>A bigger texture size was chosen than the arrays were packed at: it takes effect at the next start (the settings say so).</summary>
        public static bool AfterRestart => s_Bound != null && LetsGo && s_Skip < s_PackedSkip;

        /// <summary>The arrays the shaders read: the packed ones, or copies of them without their top <paramref name="by"/> levels.</summary>
        static void Show(int by)
        {
            if (s_Normals != null && s_Normals != s_TopNormals) Drop(s_Normals);
            if (s_Masks != null && s_Masks != s_TopMasks) Drop(s_Masks);
            s_Normals = Cut(s_TopNormals, by);
            s_Masks = Cut(s_TopMasks, by);
            Publish();
        }

        /// <summary>
        /// The models and surfaces at their new detail (Settings → Look: "new models"). Off, the 2K surface textures are
        /// read one level down — as they were at 1K (the models' own maps are switched off by the shader's _ShapesOff).
        /// </summary>
        public static bool Detail
        {
            get => s_Detail;
            set
            {
                if (s_Detail == value) return;
                s_Detail = value;
                if (s_Bound != null) s_Bound.Sharpen();
            }
        }

        void Sharpen()
        {
            foreach (var t in HighRes)
                if (t != null) t.mipMapBias = s_Detail ? 0f : 1f;
        }

        /// <summary>The slice of a model's maps, −1: it has none.</summary>
        public int SliceOf(string model) => System.Array.IndexOf(Models, model);

        System.Collections.Generic.Dictionary<Mesh, (int slice, int channel)> m_ByMesh;

        /// <summary>The slice of the maps baked for a mesh, −1: it has none (another variant of the model, a model without maps).</summary>
        public int SliceOf(Mesh mesh) => Of(mesh).slice;

        /// <summary>The slice of a mesh's maps (−1: none) and the UV set they lie over (1: the second, 2: the third).</summary>
        public (int slice, int channel) Of(Mesh mesh)
        {
            if (m_ByMesh == null)
            {
                m_ByMesh = new System.Collections.Generic.Dictionary<Mesh, (int, int)>();
                for (int i = 0; i < Meshes.Length && i < Slices.Length; i++)
                    if (Meshes[i] != null) m_ByMesh[Meshes[i]] = (Slices[i], i < Channels.Length ? Channels[i] : 1);
            }
            return mesh != null && m_ByMesh.TryGetValue(mesh, out var entry) ? entry : (-1, 1);
        }

        void OnEnable() => m_ByMesh = null;

        /// <summary>An array packed before (in the editor's tools — the look-dev turntable — nothing plays: destroyed at once).</summary>
        static void Drop(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>Packs the pictures into the two arrays and hands them to the shaders (once: they are global).</summary>
        public void Bind()
        {
            if (s_Bound == this) return;
            s_Bound = this;
            Sharpen();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || SystemInfo.copyTextureSupport == CopyTextureSupport.None) return; // (tests, a server: nothing draws)
            DropAll();
            s_Normals = s_TopNormals = Pack(Normals, "ShapeNormals", s_Skip);
            s_Masks = s_TopMasks = Pack(Masks, "ShapeMasks", s_Skip);
            s_PackedSkip = s_Skip;
            if (s_Normals == null || s_Masks == null) return;
            Publish();
        }

        static void DropAll()
        {
            foreach (var a in new[] { s_Normals, s_Masks, s_TopNormals, s_TopMasks })
                if (a != null) Drop(a);
            s_Normals = s_Masks = s_TopNormals = s_TopMasks = null;
        }

        static void Publish()
        {
            Shader.SetGlobalTexture(NormalsId, s_Normals);
            Shader.SetGlobalTexture(MasksId, s_Masks);
            Shader.SetGlobalFloat(BoundId, 1f);
        }

        /// <summary>A copy of the array without its top <paramref name="by"/> levels, made on the card (0: the array itself).</summary>
        static Texture2DArray Cut(Texture2DArray from, int by)
        {
            by = Mathf.Clamp(by, 0, Mathf.Max(0, from.mipmapCount - 3)); // (as Pack: blocks of 4 pixels, the last levels stay)
            if (by == 0) return from;
            int levels = from.mipmapCount - by;
            var to = new Texture2DArray(Mathf.Max(1, from.width >> by), Mathf.Max(1, from.height >> by), from.depth, from.graphicsFormat, TextureCreationFlags.MipChain, levels)
            {
                name = from.name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            to.Apply(false, true); // (no copy in system memory: only the card's is filled — see Pack)
            for (int i = 0; i < from.depth; i++)
                for (int mip = 0; mip < levels; mip++) Graphics.CopyTexture(from, i, mip + by, to, i, mip);
            return to;
        }

        static Texture2DArray Pack(Texture2D[] pictures, string name, int skip)
        {
            Texture2D first = null;
            foreach (var p in pictures) if (p != null) { first = p; break; }
            if (first == null) return null;
            skip = Mathf.Clamp(skip, 0, Mathf.Max(0, first.mipmapCount - 3)); // (blocks of 4 pixels: the last levels stay)
            int levels = first.mipmapCount - skip;
            var array = new Texture2DArray(Mathf.Max(1, first.width >> skip), Mathf.Max(1, first.height >> skip), pictures.Length, first.graphicsFormat, TextureCreationFlags.MipChain, levels)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            // An array made in code keeps a copy of itself in system memory, as big as the card's, that nothing here ever
            // fills (the slices are copied card to card): 1.85 GB at texture size Full (2026-11-30, scenario "texmem").
            // Let go of it now, before the copies — Apply after them would send that empty copy over them.
            array.Apply(false, true);
            for (int i = 0; i < pictures.Length; i++)
            {
                var p = pictures[i];
                if (p == null) continue;
                if (p.width != first.width || p.height != first.height || p.graphicsFormat != first.graphicsFormat || p.mipmapCount != first.mipmapCount)
                {
                    Debug.LogWarning($"[Shapes] {p.name}: {p.width}×{p.height} {p.graphicsFormat}, the others are {first.width}×{first.height} {first.graphicsFormat} — its model goes without its maps");
                    continue;
                }
                for (int mip = 0; mip < levels; mip++) Graphics.CopyTexture(p, 0, mip + skip, array, i, mip); // (level by level: the whole-element copy left the smaller levels unwritten)
            }
            // the pictures themselves are not drawn, only the arrays (see LetsGo)
            if (LetsGo)
                foreach (var p in pictures)
                    if (p != null) Resources.UnloadAsset(p);
            return array;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            s_Bound = null;
            s_Skip = 0;
            DropAll(); // (the editor without a domain reload: the last play's arrays)
            s_PackedSkip = 0;
            Shader.SetGlobalFloat(BoundId, 0f);
        }
    }
}
