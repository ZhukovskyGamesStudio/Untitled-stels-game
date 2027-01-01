using System.Collections.Generic;
using Stealth.Game;
using Unity.Loading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// Every model's own baked maps (the builder lists them: AssetBuilder.Shapes), a model a slice in the order of
    /// <see cref="Models"/>. The shaders read them from two texture arrays, one pair for the whole game — so the furniture
    /// of a room can still be merged into one mesh whatever models it is made of (<see cref="ShapeMaps"/>).
    /// <para>
    /// Playing (P27, 2026-11-30), the arrays hold only what is shown: a model gets a slot the first time a renderer shows
    /// it (<see cref="SlotFor"/>), its two pictures are loaded on demand from the built content (<see cref="ShapeMapsContent"/>,
    /// asynchronously), copied into its slot on the card and let go; until then the slot holds the neutral maps. A slot no
    /// renderer shows any more is freed and taken by the next model (<see cref="Tick"/>): slots are never renumbered — a
    /// merged mesh carries its parts' slots in its vertices. Before, the arrays held all 278 models in every house (1.85 GB
    /// at texture size Full, the card paging every few seconds while a house showed ~100 of them).
    /// </para>
    /// Outside play mode (the editor's tools, the tests) the slot is the slice and the whole library is packed at once.
    /// The copy is the card's (compressed blocks as they are): the pictures of one kind are of one size and format.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Shape Library", fileName = "ShapeLibrary")]
    public class ShapeLibrary : ScriptableObject
    {
        [Tooltip("The model files the slices belong to, in order (Tools/Blender/shapebake.py's names).")]
        [SerializeField] internal string[] Models = System.Array.Empty<string>();
        [Tooltip("Every mesh of those models…")]
        [SerializeField] internal Mesh[] Meshes = System.Array.Empty<Mesh>();
        [Tooltip("…and the slice of each (the same order).")]
        [SerializeField] internal int[] Slices = System.Array.Empty<int>();
        [Tooltip("…and which of the mesh's UV sets the maps were baked over (1: the second, 2: the third — a part that came with a spare set of its own has the baked one after it).")]
        [SerializeField] internal int[] Channels = System.Array.Empty<int>();
        [Tooltip("The surface textures that came at twice their old size (2K scans): shown a detail level down when the player asks for the old models.")]
        [SerializeField] internal Texture2D[] HighRes = System.Array.Empty<Texture2D>();
        [Tooltip("A flat normal map of the arrays' size and format: a slot shows it until its model's own arrive.")]
        [SerializeField] internal Texture2D NeutralNormal;
        [Tooltip("An open mask (no occlusion, edge or cavity) of the masks' size and format, the same.")]
        [SerializeField] internal Texture2D NeutralMask;

        static readonly int NormalsId = Shader.PropertyToID("_ShapeNormals"), MasksId = Shader.PropertyToID("_ShapeMasks"), BoundId = Shader.PropertyToID("_ShapesBound");
        static ShapeLibrary s_Bound;
        static Texture2DArray s_Normals, s_Masks; // what the shaders read
        static bool s_Detail = true;
        static int s_Skip;
        static int s_ArraySkip = -1;              // the Skip the arrays are made at (streaming)
        static bool s_Blank;                      // made before the library was in (Reserve): no neutral maps in them yet
        static int s_PackedSkip = -1;             // the same, the whole library packed (outside play mode)

        /// <summary>Whether the arrays hold only what is shown, loaded on demand (playing), or the whole library (the editor's tools).</summary>
        static bool Streams => Application.isPlaying;

        /// <summary>
        /// The detail levels of the baked maps left out from the top (Settings → Picture: texture size; 0 the full 2K).
        /// The pictures ignore the engine's global limit (the builder imports them so): the level is chosen here. Playing,
        /// a new size reloads the shown maps at it — up or down, at once (they come from disk again).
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
                if (bound == null || Streams) return; // (streaming: the next Tick makes the arrays anew)
                s_Bound = null;
                bound.Bind();
            }
        }

        /// <summary>A bigger texture size applies at once now (the maps stream): nothing waits for a restart.</summary>
        public static bool AfterRestart => false;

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

        Dictionary<Mesh, (int slice, int channel)> m_ByMesh;

        /// <summary>The slice of the maps baked for a mesh, −1: it has none (another variant of the model, a model without maps).</summary>
        public int SliceOf(Mesh mesh) => Of(mesh).slice;

        /// <summary>The slice of a mesh's maps (−1: none) and the UV set they lie over (1: the second, 2: the third).</summary>
        public (int slice, int channel) Of(Mesh mesh)
        {
            if (m_ByMesh == null)
            {
                m_ByMesh = new Dictionary<Mesh, (int, int)>();
                for (int i = 0; i < Meshes.Length && i < Slices.Length; i++)
                    if (Meshes[i] != null) m_ByMesh[Meshes[i]] = (Slices[i], i < Channels.Length ? Channels[i] : 1);
            }
            return mesh != null && m_ByMesh.TryGetValue(mesh, out var entry) ? entry : (-1, 1);
        }

        void OnEnable() => m_ByMesh = null;

        /// <summary>The meshes changed (the editor's builder added some): the lookup is built anew.</summary>
        public void Forget() => m_ByMesh = null;

        static bool NoCard => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || SystemInfo.copyTextureSupport == CopyTextureSupport.None;

        /// <summary>The arrays go to the shaders: the whole library outside play mode; playing, they stream (<see cref="Tick"/>).</summary>
        public void Bind()
        {
            // (outside play mode after a play session the arrays are the streamed ones, slot-ordered: pack the whole library anew)
            if (s_Bound == this && (Streams || s_PackedSkip >= 0)) return;
            s_Bound = this;
            Sharpen();
            if (NoCard) return; // (tests on a server: nothing draws)
            if (Streams) return; // (made and filled as slots are asked for)
            DropArrays();
            s_Slots.Clear();
            s_SlotOf.Clear();
            s_FreeSlots.Clear();
            s_Capacity = 0;
            s_ArraySkip = -1;
            var content = GameContent.Root<ShapeMapsContent>();
            if (content == null) { Debug.LogWarning("[Shapes] no ShapeMapsContent: the models go without their maps"); return; }
            s_Normals = PackAll(content.Normals, "ShapeNormals", s_Skip);
            s_Masks = PackAll(content.Masks, "ShapeMasks", s_Skip);
            s_PackedSkip = s_Skip;
            if (s_Normals != null && s_Masks != null) Publish();
        }

        // ------------------------------------------------------------------ slots (playing)

        /// <summary>A slot of the arrays: whose maps it holds, whether they are in, whether they are on the way.</summary>
        sealed class Slot
        {
            internal int Slice = -1;
            public bool Ready, Loading, Free;
        }

        static readonly List<Slot> s_Slots = new();
        static readonly Dictionary<int, int> s_SlotOf = new();
        static readonly Stack<int> s_FreeSlots = new();
        static ShapeMapsContent s_Content;
        static int s_Capacity;
        static float s_NextSweep;
        static int s_SweptAt = -1; // (the frame of the last sweep)

        /// <summary>
        /// The slots the arrays are made with, under the launch's still first screen (<see cref="Reserve"/>): what the widest house shows (a data centre
        /// 157, a headquarters 137, a hospital 135 — the report ShapeRoomAudit) beside the car, the team and the loot. They
        /// never shrink, so a smaller start saved nothing after the first big house — and each growth sends arrays of
        /// hundreds of megabytes to the card, empty, in one go (made on the card alone, a texture cannot be given to a
        /// shader): four of them froze a drive for four seconds in all (2026-12-31), one of 128 for 0.7 s (2027-01-01).
        /// </summary>
        const int Reserved = 192;
        /// <summary>Slots are added this many at a time when a house shows more than that.</summary>
        const int GrowBy = 32;
        /// <summary>Pictures loading at once.</summary>
        const int InFlight = 12;

        /// <summary>The slot of a slice's maps in the arrays (−1: none); playing, the slice is given one and its maps are on their way.</summary>
        public static int SlotFor(int slice)
        {
            if (slice < 0) return -1;
            if (!Streams) return slice;
            if (s_SlotOf.TryGetValue(slice, out int k)) return k;
            // (full: the last house's slots first, if it went since the last sweep — room for two houses would be a growth)
            if (s_FreeSlots.Count == 0 && s_Capacity > 0 && s_Slots.Count >= s_Capacity && s_SweptAt != Time.frameCount) Sweep();
            if (s_FreeSlots.Count > 0)
            {
                k = s_FreeSlots.Pop();
                // (a freed slot still holds the last model's maps: neutral until its new model's arrive — or for good, if they fail)
                var lib = s_Bound;
                if (lib != null && s_Normals != null && k < s_Capacity && lib.NeutralNormal != null && lib.NeutralMask != null)
                {
                    Copy(lib.NeutralNormal, s_Normals, k);
                    Copy(lib.NeutralMask, s_Masks, k);
                }
            }
            else { k = s_Slots.Count; s_Slots.Add(new Slot()); }
            var slot = s_Slots[k];
            slot.Slice = slice;
            slot.Ready = slot.Loading = slot.Free = false;
            s_SlotOf[slice] = k;
            return k;
        }

        /// <summary>How many slots hold a model's maps now, how many of them are in, and the arrays' size (the scenario "texmem").</summary>
        public static (int used, int ready, int capacity) SlotStats()
        {
            int used = 0, ready = 0;
            foreach (var s in s_Slots) { if (s.Free) continue; used++; if (s.Ready) ready++; }
            return (used, ready, s_Capacity);
        }

        /// <summary>
        /// Once a frame, playing (ScreenSmoothing, before the frame is drawn): the arrays made or grown to fit the slots,
        /// the asked-for maps loaded, copied in and let go, and every few seconds the slots no renderer shows freed.
        /// </summary>
        public static void Tick()
        {
            var lib = s_Bound;
            if (!Streams || lib == null || NoCard) return;
            if (s_Content == null) s_Content = GameContent.Root<ShapeMapsContent>();
            if (s_Content == null || lib.NeutralNormal == null || lib.NeutralMask == null) return;
            if (s_ArraySkip != s_Skip || s_Blank && !(Fits(lib.NeutralNormal, s_Normals) && Fits(lib.NeutralMask, s_Masks))) Remake(lib);
            else if (s_Blank) FillBlank(lib);
            if (s_Slots.Count > s_Capacity) Grow(lib, s_Slots.Count);
            if (Time.unscaledTime >= s_NextSweep) { s_NextSweep = Time.unscaledTime + 2f; Sweep(); }
            int loading = 0;
            for (int k = 0; k < s_Slots.Count; k++)
            {
                var slot = s_Slots[k];
                if (slot.Free || slot.Ready) continue;
                if (slot.Slice >= s_Content.Normals.Length || slot.Slice >= s_Content.Masks.Length) { slot.Ready = true; continue; }
                var n = s_Content.Normals[slot.Slice];
                var m = s_Content.Masks[slot.Slice];
                if (n == null || m == null) { slot.Ready = true; continue; } // (a model whose pictures are missing: neutral)
                if (!slot.Loading)
                {
                    if (loading >= InFlight) continue;
                    _ = n.LoadAsync();
                    _ = m.LoadAsync();
                    slot.Loading = true;
                }
                if (n.Status == LoadableStatus.Loading || m.Status == LoadableStatus.Loading) { loading++; continue; }
                slot.Loading = false;
                slot.Ready = true;
                if (n.Target != null && m.Target != null)
                {
                    Copy(n.Target, s_Normals, k);
                    Copy(m.Target, s_Masks, k);
                }
                else Debug.LogWarning($"[Shapes] {lib.Models[slot.Slice]}: its maps did not load ({n.Status}, {m.Status})");
                n.Release();
                m.Release();
            }
        }

        /// <summary>Frees the slots of the models no renderer shows any more (a house taken down): the next model takes them.</summary>
        static void Sweep()
        {
            s_SweptAt = Time.frameCount;
            ShapeMaps.Prune();
            var shown = ShapeMaps.ShownSlices();
            for (int k = 0; k < s_Slots.Count; k++)
            {
                var slot = s_Slots[k];
                if (slot.Free || slot.Loading || shown.Contains(slot.Slice)) continue;
                s_SlotOf.Remove(slot.Slice);
                slot.Free = true;
                slot.Slice = -1;
                s_FreeSlots.Push(k);
            }
        }

        /// <summary>What the pictures of every model are (the builder imports them so, ShapeMapsTests keeps it): a side, a format, all levels.</summary>
        internal const int NormalSide = 2048, MaskSide = 1024;
        internal const GraphicsFormat NormalFormat = GraphicsFormat.RG_BC5_UNorm, MaskFormat = GraphicsFormat.RGBA_BC7_UNorm;

        /// <summary>
        /// The arrays made before the library itself is in (<see cref="Boot"/>, under its still screen): the card takes more
        /// than half a second to give a gigabyte, and every frame meanwhile waits for it — made with the last of the
        /// content, that held the loading screen (2027-01-01). Their neutral maps come with the library (<see cref="Tick"/>).
        /// </summary>
        public static void Reserve(int skip)
        {
            if (!Streams || NoCard || s_Normals != null) return;
            s_Skip = s_ArraySkip = Mathf.Max(0, skip);
            s_Capacity = CapacityFor(0);
            s_Normals = MakeWritten(NormalSide, NormalFormat, "ShapeNormals");
            s_Masks = MakeWritten(MaskSide, MaskFormat, "ShapeMasks");
            s_Blank = true;
        }

        /// <summary>An array with every slot written once: the card gives the memory at the first write, not when the array is made.</summary>
        static Texture2DArray MakeWritten(int side, GraphicsFormat format, string name)
        {
            int levels = Mathf.FloorToInt(Mathf.Log(side, 2f)) + 1;
            var array = Make(side, format, levels, name, s_Capacity);
            var one = Make(side, format, levels, name, 1);
            for (int k = 0; k < s_Capacity; k++)
                for (int mip = 0; mip < array.mipmapCount; mip++) Graphics.CopyTexture(one, 0, mip, array, k, mip);
            Destroy(one);
            return array;
        }

        /// <summary>Whether a picture's levels go into the array as it is now.</summary>
        static bool Fits(Texture2D picture, Texture2DArray array)
        {
            int skip = array != null ? picture.mipmapCount - array.mipmapCount : -1;
            return skip >= 0 && picture.width >> skip == array.width && picture.graphicsFormat == array.graphicsFormat;
        }

        /// <summary>The neutral maps into the arrays made before them, and the arrays to the shaders.</summary>
        static void FillBlank(ShapeLibrary lib)
        {
            s_Blank = false;
            for (int k = 0; k < s_Capacity; k++)
            {
                Copy(lib.NeutralNormal, s_Normals, k);
                Copy(lib.NeutralMask, s_Masks, k);
            }
            Publish();
        }

        /// <summary>New arrays at the texture size now, every slot back on its way (a new size: the maps come from disk again).</summary>
        static void Remake(ShapeLibrary lib)
        {
            DropArrays();
            s_Capacity = 0;
            s_ArraySkip = s_Skip;
            foreach (var slot in s_Slots)
                if (!slot.Free && !slot.Loading) slot.Ready = false;
            Grow(lib, s_Slots.Count);
        }

        /// <summary>The slots the arrays are made with to hold <paramref name="needed"/> models: <see cref="Reserved"/>, then whole steps of <see cref="GrowBy"/>.</summary>
        internal static int CapacityFor(int needed) => needed <= Reserved ? Reserved : Reserved + (needed - Reserved + GrowBy - 1) / GrowBy * GrowBy;

        /// <summary>Bigger arrays (<see cref="CapacityFor"/>): what is in copied over on the card, the new slots neutral.</summary>
        static void Grow(ShapeLibrary lib, int needed)
        {
            int capacity = CapacityFor(needed);
            if (s_Capacity > 0) Debug.Log($"[Shapes] the models' maps need more room: {s_Capacity} → {capacity} slots (a long frame)");
            var normals = Make(lib.NeutralNormal, "ShapeNormals", capacity);
            var masks = Make(lib.NeutralMask, "ShapeMasks", capacity);
            for (int k = 0; k < capacity; k++)
            {
                bool keep = k < s_Capacity && s_Normals != null && k < s_Slots.Count && s_Slots[k].Ready;
                if (keep) { CopyElement(s_Normals, normals, k); CopyElement(s_Masks, masks, k); }
                else { Copy(lib.NeutralNormal, normals, k); Copy(lib.NeutralMask, masks, k); }
            }
            DropArrays();
            s_Normals = normals;
            s_Masks = masks;
            s_Capacity = capacity;
            s_Blank = false;
            Publish();
        }

        static Texture2DArray Make(Texture2D like, string name, int depth) => Make(like.width, like.graphicsFormat, like.mipmapCount, name, depth);

        static Texture2DArray Make(int side, GraphicsFormat format, int levels, string name, int depth)
        {
            int skip = Mathf.Clamp(s_ArraySkip, 0, Mathf.Max(0, levels - 3)); // (blocks of 4 pixels: the last levels stay)
            var array = new Texture2DArray(Mathf.Max(1, side >> skip), Mathf.Max(1, side >> skip), depth, format,
                TextureCreationFlags.MipChain | TextureCreationFlags.DontUploadUponCreate | TextureCreationFlags.DontInitializePixels, levels - skip)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            // An array made in code keeps a copy of itself in system memory, as big as the card's, that nothing here ever
            // fills (the slices are copied card to card): let go of it before the copies (Apply after them would send
            // that empty copy over them). It is not sent to the card at birth as well, nor cleared: every slot is written next.
            array.Apply(false, true);
            return array;
        }

        /// <summary>A picture into a slot, level by level from the array's top level down (the whole-element copy left the smaller levels unwritten).</summary>
        static void Copy(Texture2D picture, Texture2DArray array, int slot)
        {
            int skip = picture.mipmapCount - array.mipmapCount;
            if (!Fits(picture, array))
            {
                Debug.LogWarning($"[Shapes] {picture.name}: {picture.width}×{picture.height} {picture.graphicsFormat} does not fit the array ({array.width}×{array.height} {array.graphicsFormat})");
                return;
            }
            for (int mip = 0; mip < array.mipmapCount; mip++) Graphics.CopyTexture(picture, 0, mip + skip, array, slot, mip);
        }

        static void CopyElement(Texture2DArray from, Texture2DArray to, int slot)
        {
            for (int mip = 0; mip < to.mipmapCount; mip++) Graphics.CopyTexture(from, slot, mip, to, slot, mip);
        }

        // ------------------------------------------------------------------ the whole library (outside play mode)

        static Texture2DArray PackAll(Loadable<Texture2D>[] pictures, string name, int skip)
        {
            Texture2D first = null;
            var loaded = new Texture2D[pictures.Length];
            for (int i = 0; i < pictures.Length; i++)
            {
                loaded[i] = pictures[i] != null ? pictures[i].Load() : null;
                if (first == null) first = loaded[i];
            }
            if (first == null) return null;
            skip = Mathf.Clamp(skip, 0, Mathf.Max(0, first.mipmapCount - 3));
            int levels = first.mipmapCount - skip;
            var array = new Texture2DArray(Mathf.Max(1, first.width >> skip), Mathf.Max(1, first.height >> skip), loaded.Length, first.graphicsFormat, TextureCreationFlags.MipChain, levels)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            array.Apply(false, true); // (see Make)
            for (int i = 0; i < loaded.Length; i++)
                if (loaded[i] != null) Copy(loaded[i], array, i);
            return array;
        }

        // ------------------------------------------------------------------

        static void DropArrays()
        {
            foreach (var a in new[] { s_Normals, s_Masks })
                if (a != null)
                {
                    if (Application.isPlaying) Destroy(a);
                    else DestroyImmediate(a);
                }
            s_Normals = s_Masks = null;
        }

        static void Publish()
        {
            Shader.SetGlobalTexture(NormalsId, s_Normals);
            Shader.SetGlobalTexture(MasksId, s_Masks);
            Shader.SetGlobalFloat(BoundId, 1f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            s_Bound = null;
            s_Skip = 0;
            DropArrays(); // (the editor without a domain reload: the last play's arrays)
            s_PackedSkip = s_ArraySkip = -1;
            s_Slots.Clear();
            s_SlotOf.Clear();
            s_FreeSlots.Clear();
            s_Content = null;
            s_Capacity = 0;
            s_Blank = false;
            s_NextSweep = 0f;
            s_SweptAt = -1;
            Shader.SetGlobalFloat(BoundId, 0f);
            s_Detail = true;
        }
    }
}
