using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.Level
{
    /// <summary>
    /// Puts a <see cref="VisualStyle"/> on screen, on this peer only: the post-processing volume of the scene,
    /// ambient and fog, and the colours of the world's materials
    /// (originals are kept and restored). Purely visual: robots read the light through <see cref="LightSource"/> and the
    /// gameplay ambient (<see cref="GameplayAmbient"/>), which no style changes.
    /// </summary>
    public static class VisualStyles
    {
        static StyleConfig s_Config;
        static VisualStyle s_Current;
        static VolumeProfile s_BaseProfile, s_Profile;

        /// <summary>How many stops at most the picture brightens in a dark room, the way an eye gets used to it; 0 — never (the style's StyleGrade.EyeAdapt).</summary>
        public static float EyeAdapt;
        /// <summary>The most the picture brightens in a room whose own lamps burn (the style's StyleGrade.EyeLiftLit).</summary>
        public static float EyeLiftLit;
        static int s_EyeRoom = -1;
        static float s_EyeLogAt;
        /// <summary>The rest of the eye's policy (pivot, compression, how far it darkens, how fast): the style's StyleGrade; <see cref="EyeAdapt"/> is its Up.</summary>
        public static EyeExposure.Policy Eye;
        /// <summary>Stops added to the style's exposure (the look tools; 0 in the game).</summary>
        public static float ExposureOffset;
        /// <summary>How long the eye keeps what it wanted where no room answers (a doorway, a wall's cell), seconds.</summary>
        const float AdaptHold = 0.7f;
        static float s_Exposure, s_Lift, s_Want, s_Unanswered, s_ExposureShown = float.NaN;

        /// <summary>The eye's adaptation now, stops (+ brighter): the look tools log it.</summary>
        public static float EyeLift => s_Lift;
        /// <summary>A picture tool sets the adaptation itself (no house to meter).</summary>
        internal static void ShowEyeLift(float stops) => PublishLift(s_Lift = stops);
        static readonly int EyeLiftId = Shader.PropertyToID("_EyeLift");
        /// <summary>For the shaders whose light looks the same whatever the eye is used to (Stealth/Beam).</summary>
        static void PublishLift(float stops) => Shader.SetGlobalFloat(EyeLiftId, stops);

        /// <summary>
        /// The eye's adaptation, every frame (<see cref="EyeExposure"/>): metered by the light of the room the eye is in
        /// (its mean solved light — lamps as they burn, night state, windows; not the pixels, not one probe), the picture
        /// moves a part of the room's difference from the pivot, up to <see cref="EyeAdapt"/> stops brighter and the
        /// policy's Down darker. The picture only: robots count lamps (LightSource).
        /// </summary>
        public static void TickEye(Vector3 eye, float dt)
        {
            var policy = Eye;
            policy.Up = EyeAdapt;
            bool on = policy.Up > 0f || policy.Down > 0f;
            // (only where a room's solved light answers: a house still waiting for its solve, a style without the bounce,
            // the street and the sewer do not move the picture)
            if (on && RoomFillField.GIReady && RoomFillField.RoomLightAt(eye, out float level, out int room, out bool lampsOn))
            {
                // a room lit by its own lamps is lit as designed (pools and the dark between): only a little brighter
                policy.Up = EyeExposure.UpFor(lampsOn, policy.Up, EyeLiftLit);
                s_Want = EyeExposure.Target(level * RoomFillField.GIStrength, policy);
                s_Unanswered = 0f;
                if (Debug.isDebugBuild && room != s_EyeRoom && Time.unscaledTime >= s_EyeLogAt)
                {
                    s_EyeRoom = room;
                    s_EyeLogAt = Time.unscaledTime + 1f; // (a doorway between two rooms: not a line every frame)
                    Debug.Log($"[Eye] room {room}: level {level * RoomFillField.GIStrength:0.000}, lamps {(lampsOn ? "on" : "off")}, target {s_Want:+0.00;-0.00} stops");
                }
            }
            else if ((s_Unanswered += dt) > AdaptHold || !on) s_Want = 0f;
            float want = Mathf.Clamp(s_Want, -policy.Down, policy.Up);
            s_Lift = EyeExposure.Step(s_Lift, want, dt, policy);
            PublishLift(s_Lift);
            float shown = s_Exposure + ExposureOffset + s_Lift;
            if (s_Profile == null || shown == s_ExposureShown) return;
            s_ExposureShown = shown;
            Get<ColorAdjustments>(s_Profile).postExposure.Override(shown);
        }
        static Volume s_Volume;
        static bool s_Active;
        static Color s_BaseAmbient;
        static readonly Dictionary<Material, (Color color, float smoothness)> s_Originals = new();
        static readonly VisualStyle s_Default = null;

        /// <summary>Style on screen now; null = the look the game is built with.</summary>
        public static VisualStyle Current => s_Current;

        /// <summary>The look of the kind of house now standing (null: no house, or none of its own).</summary>
        public static HouseLook Look => LookOf(ActiveLevel.Layout);

        /// <summary>The look of a house's kind (null: none of its own).</summary>
        public static HouseLook LookOf(LevelLayout l) => l == null || Config == null ? null : Config.LookOf(l.PlanKind);

        static StyleWorld s_HouseWorld;
        static (VisualStyle style, HouseLook look, DayTime time) s_HouseWorldOf;

        /// <summary>
        /// The time the house now standing is visited at (<see cref="HouseWeather"/>: by its seed; night with no house).
        /// </summary>
        public static DayTime Daytime
        {
            get
            {
                if (Stealth.Game.DevFlags.ForcedTime >= 0) return Stealth.Game.DevFlags.ForcedTime > 0 ? DayTime.Day : DayTime.Night;
                var l = ActiveLevel.Layout;
                if (l == null) return DayTime.Night;
                if (!ReferenceEquals(l, s_TimeOf)) // (read several times a frame: drawn once a house)
                {
                    s_TimeOf = l;
                    s_Time = HouseWeather.Of(l.Seed, Tuning.LevelOf(l.Kind).Weather);
                }
                return s_Time;
            }
        }
        static LevelLayout s_TimeOf;
        static DayTime s_Time;

        /// <summary>The time changed under a standing house (a test's switch): the sky, the gas and the windows follow.</summary>
        public static void RefreshSky()
        {
            if (s_Active) ApplyWorld(World);
        }

        /// <summary>The style's air under the sky of <paramref name="time"/> (a copy; pure).</summary>
        public static StyleWorld Under(StyleWorld air, DayTime time)
        {
            var w = air.Clone();
            var sky = air.SkyAt(time);
            if (sky == null) return w;
            w.GasFog = sky.GasFog;
            w.SkyExposure = air.SkyExposure * sky.SkyExposure;
            if (sky.Sky != null) w.Sky = sky.Sky;
            return w;
        }

        /// <summary>The player asked for the style's light and colour as they were before the rework (<see cref="StyleOldLook"/>). Picture only.</summary>
        public static bool OldLook
        {
            get => s_OldLook;
            set
            {
                if (s_OldLook == value) return;
                s_OldLook = value;
                s_HouseWorld = null;
                s_OldWorld = null;
                if (!s_Active) return;
                ApplyVolume(s_Current);
                ApplyWorld(World);
            }
        }
        static bool s_OldLook;
        static StyleWorld s_OldWorld;
        static StyleGrade s_OldGrade;
        static VisualStyle s_OldOf;

        /// <summary>The style's own air, or as it was before the rework.</summary>
        static StyleWorld OwnWorld(VisualStyle style)
        {
            if (!s_OldLook || style.Old == null || !style.Old.Has) return style.World;
            if (s_OldWorld == null || s_OldOf != style)
            {
                s_OldWorld = style.World.Clone();
                s_OldWorld.Ambient = style.Old.Ambient;
                s_OldWorld.LampPool = style.Old.LampPool;
                s_OldGrade = style.Grade.Clone();
                s_OldGrade.Tonemap = style.Old.Tonemap;
                s_OldGrade.Exposure = style.Old.Exposure;
                s_OldGrade.Contrast = style.Old.Contrast;
                s_OldGrade.Saturation = style.Old.Saturation;
                s_OldGrade.RoomFill = style.Old.RoomFill;
                s_OldGrade.RoomGI = 0f; // (the old look had the even fill only)
                s_OldGrade.EyeAdapt = 0f;
                s_OldGrade.EyeStopDown = 0f;
                s_OldGrade.HouseExposure = 0f;
                s_OldGrade.PanelLamps = false;
                s_OldGrade.ScreenGlow = Color.black;
                s_OldOf = style;
            }
            return s_OldWorld;
        }

        /// <summary>The style's own grade, or as it was before the rework.</summary>
        static StyleGrade OwnGrade(VisualStyle style)
        {
            if (!s_OldLook || style.Old == null || !style.Old.Has) return style.Grade;
            OwnWorld(style);
            return s_OldGrade;
        }

        /// <summary>The air of the current style (the defaults when there is none) in the house now standing.</summary>
        public static StyleWorld World
        {
            get
            {
                if (s_Current == null) return s_DefaultWorld;
                var look = Look;
                var time = Daytime;
                if (s_HouseWorld == null || s_HouseWorldOf != (s_Current, look, time))
                {
                    var own = OwnWorld(s_Current);
                    s_HouseWorld = Under(look != null ? look.Air.Over(own) : own, time);
                    s_HouseWorldOf = (s_Current, look, time);
                }
                return s_HouseWorld;
            }
        }
        static readonly StyleWorld s_DefaultWorld = new();

        /// <summary>The rigged human the current style shows instead of the player model (null = none of its own).</summary>
        public static GameObject PlayerRig => s_Active && s_Current != null ? s_Current.Geometry.PlayerRig : null;

        /// <summary>
        /// The rigged human of a player in slot <paramref name="slot"/>: the style's own if it has one (the derelict station's
        /// scientist), else the human of the player's department (null: the player model).
        /// </summary>
        public static GameObject PlayerRigFor(int slot) => PlayerRigFor(Stealth.Player.PlayerLooks.DepartmentOf(slot));

        /// <summary>The rigged human of a player dressed as <paramref name="department"/> (the style's own wins).</summary>
        public static GameObject PlayerRigFor(Stealth.Player.Department department)
        {
            if (PlayerRig != null) return PlayerRig;
            var humans = Config != null ? Config.PlayerHumans : null;
            if (humans == null || humans.Length == 0) return null;
            return humans[(int)department % humans.Length];
        }

        /// <summary>What a department's rigged human wears (item names; empty — the person's own outfit).</summary>
        public static IReadOnlyList<string> OutfitFor(Stealth.Player.Department department) =>
            Config != null ? Config.OutfitFor((int)department) : System.Array.Empty<string>();

        /// <summary>Every item the rigged humans can wear (made for every person's build).</summary>
        public static IReadOnlyList<Stealth.Player.WearItem> Wardrobe =>
            Config != null && Config.Wardrobe != null ? Config.Wardrobe : System.Array.Empty<Stealth.Player.WearItem>();

        /// <summary>The ambient light robots reckon with: the game's own, whatever a style shows.</summary>
        public static Color GameplayAmbient => s_Active ? s_BaseAmbient : RenderSettings.ambientLight;

        public static StyleConfig Config
        {
            get
            {
                if (s_Config == null) s_Config = Tuning.Styles;
                return s_Config;
            }
        }

        public static IReadOnlyList<VisualStyle> All => Config != null ? Config.Styles : System.Array.Empty<VisualStyle>();

        /// <summary>
        /// The game's own look (StyleConfig.Default) goes on once the game's content is in (Boot): reading the styles
        /// before that loads them all in one frame, and the window stands still (P27).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyDefault() => Stealth.Game.Boot.WhenReady(_ =>
        {
            var style = Config != null ? Config.Default : null;
            if (style != null) Apply(style);
        });

        /// <summary>Finds a style by asset name or title (case-insensitive); null if there is none.</summary>
        public static VisualStyle Find(string name)
        {
            foreach (var s in All)
                if (s != null && (string.Equals(s.name, name, System.StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(s.Title, name, System.StringComparison.OrdinalIgnoreCase)))
                    return s;
            return null;
        }

        /// <summary>The table key of a style's name for the player: <c>style.&lt;asset name&gt;</c> ("style.s01_nightshift").</summary>
        public static string TitleKey(VisualStyle style) => "style." + style.name.ToLowerInvariant();

        /// <summary>Applies a style (null = the base look). Safe to call again after a level is built.</summary>
        public static void Apply(VisualStyle style)
        {
            if (!s_Active)
            {
                s_BaseAmbient = RenderSettings.ambientLight;
                Application.quitting += Restore;
            }
            s_Active = true;
            s_Current = style;
            if (style != null && style.Geometry != null && Config != null) Config.Keep(style.Geometry.Family); // (players, loot, the car wear it too: never let go)
            ApplyVolume(style);
            ApplyWorld(World);
            ApplyPalette(style != null ? style.Palette : null);
            ApplyGeometry(style != null ? style.Geometry : null);
        }

        /// <summary>A level was (re)built: the game's atmosphere was reset, put the style back on.</summary>
        public static void Reapply()
        {
            foreach (var _ in ReapplySteps()) { }
        }

        /// <summary>
        /// Development builds: names every renderer of the house (and the car, the players) that would draw pink — a
        /// material slot whose material is gone (let go with content, never loaded) or whose shader is missing or not
        /// supported — with the material it had. Once per house, after the styles went on.
        /// </summary>
        public static void AuditMissing()
        {
            int bad = 0;
            foreach (var r in SceneQuery.AllRenderers())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    string why = ReferenceEquals(m, null) ? null
                        : m == null ? "material destroyed"
                        : m.shader == null ? "no shader"
                        : !m.shader.isSupported ? $"shader {m.shader.name} not supported"
                        : m.shader.name == "Hidden/InternalErrorShader" ? "error shader" : null;
                    if (why == null) continue;
                    if (++bad <= 40)
                    {
                        string was = ReferenceEquals(m, null) ? "" : s_MatOriginal.TryGetValue(m, out var o) && o != null ? o.name : "?";
                        Debug.LogWarning($"[Pink] {Path(r.transform)} slot {i}: {why} (original {was}, mesh {(r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null ? f.sharedMesh.name : "-")})");
                    }
                }
            }
            Debug.Log($"[Pink] {bad} material slots would draw pink");
        }

        static string Path(Transform t)
        {
            string p = t.name;
            for (int k = 0; k < 4 && t.parent != null; k++) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        /// <summary>
        /// The same a piece of the frame at a time (<see cref="FrameBudget"/>): the house put up on the drive — dressing
        /// every renderer, the style's architecture and the merge of the furniture were one long frame at its end.
        /// </summary>
        public static IEnumerable<bool> ReapplySteps()
        {
            if (!s_Active)
            {
                if (Application.isPlaying)
                    foreach (var step in PropBatches.RebuildSteps(Config != null ? Config.Batch : null)) yield return step;
                yield break;
            }
            s_BaseAmbient = RenderSettings.ambientLight;
            s_Building = false;
            var style = s_Current;
            ApplyVolume(style);
            ApplyWorld(World);
            ApplyPalette(style != null ? style.Palette : null);
            foreach (var step in ApplyGeometrySteps(style != null ? style.Geometry : null)) yield return step;
        }

        /// <summary>Back to the base look; the materials get their own colours back (they are assets in the editor).</summary>
        public static void Restore()
        {
            PropBatches.Clear();
            UndoReplacements();
            s_Family = s_HouseFamily = ModelFamily.None;
            s_HouseLook = null;
            foreach (var r in SceneQuery.AllRenderers()) DressRenderer(r);
            StyleDecor.Clear();
            foreach (var (mat, orig) in s_Originals)
            {
                if (mat == null) continue;
                SetColor(mat, orig.color);
                if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, orig.smoothness);
            }
            s_Originals.Clear();
            if (s_Volume != null && s_BaseProfile != null) s_Volume.sharedProfile = s_BaseProfile;
            if (s_Active) RenderSettings.ambientLight = s_BaseAmbient;
            LightSource.VisualScale = 1f;
            LightSource.GlowScale = 1f;
            LightSource.CeilingGlow = 0f;
            LightSource.LampPool = 0f;
            Shader.SetGlobalFloat(FinishWearId, 0f);
            s_Current = s_Default;
            s_Active = false;
        }

        /// <summary>Puts the fog of the style on at once (the player's fog otherwise eases towards it over a second).</summary>
        public static void SnapFog(bool outside)
        {
            var w = World;
            // the gas outside is the gas pass (GasView); the engine's fog is the dark haze everywhere
            RenderSettings.fogColor = w.IndoorFog;
            RenderSettings.fogDensity = w.IndoorFogDensity;
        }

        // ------------------------------------------------------------------ geometry

        static ModelFamily s_Family;
        /// <summary>The models the house itself is furnished with (its <see cref="HouseLook"/>; None: the style's), and that look.</summary>
        static ModelFamily s_HouseFamily;
        /// <summary>The family of models the house in place is furnished with (None: the style's own).</summary>
        public static ModelFamily HouseFamily => s_HouseFamily;
        static HouseLook s_HouseLook;

        /// <summary>A renderer of the house (its shell and furniture — not what comes and goes: players, loot, robots, the car).</summary>
        static bool InHouse(Transform t) => ActiveLevel.Root != null && t.root == ActiveLevel.Root.transform;

        static bool s_Loaded;
        static readonly Dictionary<Mesh, Mesh>[] s_MeshVariants = NewMaps<Mesh>();
        static readonly Dictionary<Mesh, Mesh> s_MeshOriginal = new();
        static readonly Dictionary<Material, Material>[] s_MatVariants = NewMaps<Material>();
        static readonly Dictionary<Material, Material> s_MatOriginal = new();
        /// <summary>Wear levels of a material (family version → its levels); a level's material maps back to the original.</summary>
        static readonly Dictionary<Material, Material[]> s_Wear = new();
        static readonly Dictionary<Mesh, PropReplacement>[] s_Props = NewMaps2();
        /// <summary>Models of the current style itself (its own guard, the players by department), over the family's; key = variant.</summary>
        static readonly Dictionary<int, Dictionary<Mesh, Mesh>> s_StyleMeshes = new();
        static VisualStyle s_StyleMeshesOf;
        static bool s_StyleMeshesLoaded;
        /// <summary>Objects that take a variant of the style models (players: their slot picks the department).</summary>
        static readonly Dictionary<Transform, int> s_Variants = new();
        static readonly List<Transform> s_Dead = new();

        /// <summary>Marks an object (a player model) to take the style models of this variant (its department slot).</summary>
        public static void SetVariant(GameObject root, int variant)
        {
            if (root == null) return;
            // players come and go (reconnects, a new run): the destroyed ones are forgotten
            if (s_Variants.Count > 16)
            {
                s_Dead.Clear();
                foreach (var t in s_Variants.Keys) if (t == null) s_Dead.Add(t);
                foreach (var t in s_Dead) s_Variants.Remove(t);
            }
            s_Variants[root.transform] = variant;
            Dress(root);
        }

        static int VariantOf(Transform t)
        {
            for (; t != null; t = t.parent)
                if (s_Variants.TryGetValue(t, out var v)) return v;
            return -1;
        }
        /// <summary>Models replaced as a whole: their root, the replacement and the renderers hidden for it.</summary>
        static readonly List<(Transform root, GameObject replacement, List<Renderer> hidden)> s_Replaced = new();

        static Dictionary<T, T>[] NewMaps<T>()
        {
            var a = new Dictionary<T, T>[System.Enum.GetValues(typeof(ModelFamily)).Length];
            for (int i = 0; i < a.Length; i++) a[i] = new Dictionary<T, T>();
            return a;
        }

        static Dictionary<Mesh, PropReplacement>[] NewMaps2()
        {
            var a = new Dictionary<Mesh, PropReplacement>[System.Enum.GetValues(typeof(ModelFamily)).Length];
            for (int i = 0; i < a.Length; i++) a[i] = new Dictionary<Mesh, PropReplacement>();
            return a;
        }

        /// <summary>The models of the world were swapped for a style (before the furniture is merged again).</summary>
        public static readonly Signal GeometryChanged = new();

        /// <summary>A mesh of the current style's own models (its bestiary), not the base model or a family's version of it.</summary>
        public static bool IsOwnStyleMesh(Mesh m)
        {
            if (m == null) return false;
            foreach (var map in s_StyleMeshes.Values)
                if (map.ContainsValue(m)) return true;
            return false;
        }

        /// <summary>A copy of a mesh made for the house (<see cref="ScreenFaces"/>): a style swaps it as it would the mesh itself.</summary>
        public static void KnowCopy(Mesh copy, Mesh of)
        {
            Load();
            s_MeshOriginal[copy] = s_MeshOriginal.TryGetValue(of, out var original) ? original : of;
        }

        /// <summary>The family of models on screen now.</summary>
        public static ModelFamily Family => s_Family;

        static void ApplyGeometry(StyleGeometry g)
        {
            foreach (var _ in ApplyGeometrySteps(g)) { }
        }

        static IEnumerable<bool> ApplyGeometrySteps(StyleGeometry g)
        {
            var family = g != null ? g.Family : ModelFamily.None;
            var look = g != null ? Look : null;
            var house = look != null ? look.FurnitureFor(family) : ModelFamily.None;
            PropBatches.Clear(); // the furniture is about to change: it draws itself until merged again
            if (family != s_Family || house != s_HouseFamily) UndoReplacements();
            s_Family = family;
            s_HouseFamily = house;
            s_HouseLook = look;
            StyleParts.ShowAll(s_Current != null && g != null ? s_Current.name : null); // things with a model of their own in a style
            foreach (var r in SceneQuery.AllRenderers())
            {
                if (r != null) DressRenderer(r);
                if (FrameBudget.Over) yield return true;
            }
            GeometryChanged.Raise(); // (furniture dressed in variants picks its own parts or the style's)
            if (!Application.isPlaying) yield break;
            var holder = Config != null ? Config.Batch : null;
            foreach (var step in StyleDecor.RebuildSteps(g, Config != null ? Config.KitFor(house != ModelFamily.None ? house : family) : null, holder)) yield return step;
            foreach (var step in PropBatches.RebuildSteps(holder)) yield return step;
        }

        /// <summary>The swap tables of the families on screen (the style's, the house's), filled from their loaded content.</summary>
        static void Load()
        {
            if (!s_Loaded)
            {
                s_Loaded = true;
                foreach (var set in Config != null && Config.StyleModels != null ? Config.StyleModels : new StyleMeshes[0])
                    for (int i = 0; i < set.From.Length && i < set.To.Length; i++)
                        if (set.From[i] != null && set.To[i] != null) s_MeshOriginal[set.To[i]] = set.From[i];
            }
            Know(s_Family);
            Know(s_HouseFamily);
        }

        /// <summary>The content each family's tables were filled from (null: empty), and the keys it put in the shared tables.</summary>
        static readonly FamilyContent[] s_Filled = new FamilyContent[System.Enum.GetValues(typeof(ModelFamily)).Length];
        static readonly List<Mesh>[] s_FilledMeshes = NewLists<Mesh>();
        static readonly List<Material>[] s_FilledMats = NewLists<Material>();

        static List<T>[] NewLists<T>()
        {
            var a = new List<T>[System.Enum.GetValues(typeof(ModelFamily)).Length];
            for (int i = 0; i < a.Length; i++) a[i] = new List<T>();
            return a;
        }

        /// <summary>Fills a family's tables from its content (P27: loaded with the house or kept by the style), once per load.</summary>
        static void Know(ModelFamily family)
        {
            if (family == ModelFamily.None || Config == null) return;
            int f = (int)family;
            var c = Config.FamilyOf(family);
            if (ReferenceEquals(c, s_Filled[f])) return;
            Forget(family);
            s_Filled[f] = c;
            if (c == null) return;
            var meshes = c.Meshes;
            if (meshes != null)
                for (int i = 0; i < meshes.From.Length && i < meshes.To.Length; i++)
                    if (meshes.From[i] != null && meshes.To[i] != null)
                    {
                        s_MeshVariants[f][meshes.From[i]] = meshes.To[i];
                        s_MeshOriginal[meshes.To[i]] = meshes.From[i];
                        s_FilledMeshes[f].Add(meshes.To[i]);
                    }
            var mats = c.Materials;
            if (mats != null)
                for (int i = 0; i < mats.From.Length && i < mats.To.Length; i++)
                    if (mats.From[i] != null && mats.To[i] != null)
                    {
                        s_MatVariants[f][mats.From[i]] = mats.To[i];
                        s_MatOriginal[mats.To[i]] = mats.From[i];
                        s_FilledMats[f].Add(mats.To[i]);
                    }
            foreach (var w in c.Wear ?? new WearVariants[0])
            {
                if (w.From == null || w.To == null || w.To.Length == 0) continue;
                s_Wear[w.From] = w.To;
                s_FilledMats[f].Add(w.From);
                var back = s_MatOriginal.TryGetValue(w.From, out var o) ? o : w.From;
                foreach (var m in w.To)
                    if (m != null) { s_MatOriginal[m] = back; s_FilledMats[f].Add(m); }
            }
            foreach (var p in c.Props ?? new PropReplacement[0])
                if (p.Key != null) s_Props[f][p.Key] = p;
        }

        /// <summary>Empties a family's tables (its content let go, or loaded anew).</summary>
        static void Forget(ModelFamily family)
        {
            int f = (int)family;
            s_Filled[f] = null;
            s_MeshVariants[f].Clear();
            s_MatVariants[f].Clear();
            s_Props[f].Clear();
            foreach (var m in s_FilledMeshes[f]) s_MeshOriginal.Remove(m);
            // (not the palette's originals: in the editor the material is the asset, already tinted — taken as its own colour
            // again it would be tinted twice; a let-go one is dropped from them once destroyed, ReleaseUnwanted)
            foreach (var m in s_FilledMats[f]) { s_MatOriginal.Remove(m); s_Wear.Remove(m); }
            s_FilledMeshes[f].Clear();
            s_FilledMats[f].Clear();
        }

        /// <summary>
        /// Loads what a house needs of the styles before it is built (P27 step 4): its kind's look, the families it shows
        /// and their replacements of the furniture <paramref name="kinds"/> it places — see <see cref="StyleConfig.LoadSteps"/>.
        /// </summary>
        public static IEnumerable<bool> LoadSteps(LevelLayout layout, ICollection<PropKind> kinds, bool canWait)
        {
            var c = Config;
            if (c == null || layout == null) yield break;
            var style = s_Current != null ? s_Current : c.Default;
            var family = style != null && style.Geometry != null ? style.Geometry.Family : ModelFamily.None;
            foreach (var step in c.LoadSteps(layout.PlanKind, family, kinds, canWait)) yield return step;
            s_Building = true; // (until the styles go on the new house: ReapplySteps)
        }

        /// <summary>
        /// A house is being put up: its pieces are dressed as they appear, still by the families of the house before — no
        /// whole-model replacement then (it would load a scan the new house did not ask for); the styles going on puts them.
        /// </summary>
        static bool s_Building;

        /// <summary>Lets go of the looks, families and replacements the house now standing does not show; how many.</summary>
        public static int ReleaseUnwanted()
        {
            var c = Config;
            if (c == null) return 0;
            int released = c.ReleaseUnwanted();
            if (released == 0) return 0;
            foreach (ModelFamily f in System.Enum.GetValues(typeof(ModelFamily)))
                if (f != s_Family && f != s_HouseFamily && s_Filled[(int)f] != null) Forget(f);
            s_Gone.Clear();
            foreach (var m in s_Originals.Keys) if (m == null) s_Gone.Add(m);
            foreach (var m in s_Gone) s_Originals.Remove(m);
            return released;
        }

        static readonly List<Material> s_Gone = new();

        /// <summary>How many looks, families and replacements the styles hold loaded now.</summary>
        public static int HeldCount => Config != null ? Config.HeldCount : 0;

        static void LoadStyleMeshes()
        {
            if (s_StyleMeshesLoaded && s_StyleMeshesOf == s_Current) return;
            s_StyleMeshesLoaded = true;
            s_StyleMeshesOf = s_Current;
            s_StyleMeshes.Clear();
            if (Config == null || s_Current == null) return;
            foreach (var set in Config.StyleModels ?? new StyleMeshes[0])
            {
                if (set.Style != s_Current) continue;
                if (!s_StyleMeshes.TryGetValue(set.Variant, out var map)) s_StyleMeshes[set.Variant] = map = new Dictionary<Mesh, Mesh>();
                for (int i = 0; i < set.From.Length && i < set.To.Length; i++)
                    if (set.From[i] != null && set.To[i] != null) map[set.From[i]] = set.To[i];
            }
        }

        static bool StyleMesh(Mesh original, Transform at, out Mesh mesh)
        {
            mesh = null;
            if (s_StyleMeshes.Count == 0) return false;
            int v = VariantOf(at);
            if (v >= 0 && s_StyleMeshes.TryGetValue(v, out var own) && own.TryGetValue(original, out mesh)) return true;
            return s_StyleMeshes.TryGetValue(-1, out var all) && all.TryGetValue(original, out mesh);
        }

        /// <summary>
        /// Gives a freshly spawned object (robot, item, player) the models and materials of the current style. Cheap and
        /// safe to call for anything: what has no variant stays as it is.
        /// </summary>
        public static void Dress(GameObject go)
        {
            if (!s_Active || go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) DressRenderer(r);
        }

        /// <summary>
        /// The robots' own make looks the same in every style (their creature models, Tools/Blender/creatures; the charging
        /// room's pieces): no mesh, material or palette of a style on them. The spider keeps its style versions.
        /// </summary>
        public static bool Invariant(Renderer r)
        {
            var d = r.GetComponentInParent<Enemies.Detector>(true);
            if (d != null) return !Styled.Contains("robot_" + d.Kind.ToString().ToLowerInvariant());
            return r.GetComponentInParent<Enemies.LaserGate>(true) != null;
        }

        /// <summary>
        /// The robots' creature models (Tools/Blender/creatures): the same in every style, so the editor does not collect
        /// their style versions (the spider and its web keep theirs).
        /// </summary>
        public static bool Creature(string model) =>
            !Styled.Contains(model) && (model.StartsWith("robot_") || model.StartsWith("sensor_") || model.StartsWith("attach_")
                || model == "security_camera" || model == "laser_emitter" || model == "worker_lift");

        /// <summary>
        /// The robots that do have a version in every style (Tools/Blender/build_bestiary.py): the spider and the robots
        /// of the danger zones. The old creature robots stay the same everywhere, and so does the nurse (her own model,
        /// Tools/Blender/nurse.py, since 2026-12-14).
        /// </summary>
        public static readonly HashSet<string> Styled = new()
        {
            "robot_spider", "robot_warden", "robot_repairman", "robot_smoker", "robot_relay", "robot_mimic",
            "robot_salesman", "robot_gunner", "robot_driller", "robot_exterminator", "robot_banshee", "robot_maniac",
        };

        /// <summary>The robots' own materials (the charging room): never recoloured by a style's palette.</summary>
        static bool OnSurface(Material m) => m.shader != null && m.shader.name == "Stealth/Surface";

        static bool RobotMade(Material m) => m.name.StartsWith("RobotShell") || m.name.StartsWith("RobotFlesh") || m.name.StartsWith("RobotGlow");

        /// <summary>The house's own material in place of one of the models' (<see cref="HouseLook.Materials"/>).</summary>
        static bool Swapped(Material original, out Material to)
        {
            to = null;
            if (s_HouseLook == null || s_HouseLook.Materials == null) return false;
            foreach (var m in s_HouseLook.Materials)
                if (m.From == original && m.To != null)
                {
                    to = m.To;
                    if (!s_MatOriginal.ContainsKey(to) && !s_MatVariants[(int)s_Family].ContainsKey(to)) s_MatOriginal[to] = original;
                    return true;
                }
            return false;
        }

        static void DressRenderer(Renderer r)
        {
            if (r == null || Invariant(r)) return;
            Load();
            LoadStyleMeshes();
            bool inHouse = (s_HouseFamily != ModelFamily.None || s_HouseLook != null) && InHouse(r.transform);
            bool own = inHouse && s_HouseFamily != ModelFamily.None; // furnished with models of its own, not the style's
            int f = (int)(own ? s_HouseFamily : s_Family);
            var surfaces = inHouse && s_HouseLook != null ? s_HouseLook.SurfacesFor(s_Family) : null;
            Mesh model = null;
            if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
            {
                var mesh = mf.sharedMesh;
                var original = model = s_MeshOriginal.TryGetValue(mesh, out var o) ? o : mesh;
                var target = !own && StyleMesh(original, r.transform, out var styled) ? styled
                           : s_MeshVariants[f].TryGetValue(original, out var v) ? v : original;
                if (target != mesh) mf.sharedMesh = target;
                if (s_Props[f].TryGetValue(original, out var prop)) Replace(mf.transform.parent, prop);
            }
            var mats = r.sharedMaterials;
            bool changed = false;
            int wear = -1;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                // (a material let go with the house before reads as null, but its original is still known: dressed anew)
                if (m == null && (ReferenceEquals(m, null) || !s_MatOriginal.TryGetValue(m, out var lost) || lost == null)) continue;
                var original = s_MatOriginal.TryGetValue(m, out var o) && o != null ? o : m;
                if (RobotMade(original)) continue; // the robots' own make (the charging room): the same in every style
                var target = s_MatVariants[f].TryGetValue(original, out var v) ? v : original;
                if (surfaces != null && surfaces.TryGet(model, original, out var surface))
                {
                    target = surface;
                    if (surface != original) s_MatOriginal.TryAdd(surface, original);
                }
                if (inHouse && Swapped(original, out var swap)) target = swap;
                if (s_Wear.TryGetValue(target, out var levels))
                {
                    if (wear < 0) wear = WearMath.PartLevel(ObjectRoot(r.transform).position, r.name, levels.Length);
                    target = levels[Mathf.Min(wear, levels.Length - 1)] ?? target;
                }
                if (target != m) { mats[i] = target; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
            // the maps of the mesh now shown, if it has any (after the materials: only those that read the maps are told)
            if (model != null && Config != null && Config.Shapes != null) ShapeMaps.Tag(r, Config.Shapes);
        }

        /// <summary>The object a renderer belongs to: the scene root's child it is under (a prop of the house), or its own root.</summary>
        static Transform ObjectRoot(Transform t)
        {
            while (t.parent != null && t.parent.parent != null) t = t.parent;
            return t;
        }

        /// <summary>
        /// Hides our model under <paramref name="root"/> and puts the replacement in its place (colliders stay). Glowing
        /// parts (Eye*: bulbs) stay, unless the replacement has its own (<see cref="PropReplacement.HideGlow"/>: the scanned
        /// desk's monitor — ours, its casing hidden, hung over the desk as a glowing sheet).
        /// </summary>
        static void Replace(Transform root, PropReplacement prop)
        {
            if (root == null || !Application.isPlaying || s_Building) return;
            if (root.GetComponentInParent<Items.Storage>() != null) return; // opening furniture keeps its own moving parts
            foreach (var (r0, _, _) in s_Replaced) if (r0 == root) return;
            var prefab = Config != null ? Config.PrefabOf(prop) : null; // (loaded with the house that places it)
            if (prefab == null) return;
            var hidden = new List<Renderer>();
            Material screen = null; // what our screen shows in this house (off, static, the boot menu…): the replacement's shows it too
            ScreenLook? look = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.enabled && (prop.HideGlow || !r.gameObject.name.StartsWith("Eye")))
                {
                    if (r.gameObject.name.StartsWith("Eye"))
                    {
                        screen = r.sharedMaterial;
                        if (LiveScreens.TryGet(r, out var shown)) look = shown;
                    }
                    r.enabled = false;
                    hidden.Add(r);
                }
            var go = Object.Instantiate(prefab, root);
            if (screen != null)
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    if (r.gameObject.name.StartsWith("EyeScreen"))
                    {
                        r.sharedMaterial = screen;
                        if (look.HasValue) LiveScreens.Add(r, look.Value);
                    }
            go.transform.localPosition = prop.Position;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = prop.Scale;
            s_Replaced.Add((root, go, hidden));
        }

        static void UndoReplacements()
        {
            foreach (var (_, go, hidden) in s_Replaced)
            {
                if (go != null) Object.Destroy(go);
                foreach (var r in hidden) if (r != null) r.enabled = true;
            }
            s_Replaced.Clear();
        }

        // ------------------------------------------------------------------ post-processing

        static void ApplyVolume(VisualStyle style)
        {
            if (s_Volume == null)
            {
                s_Volume = SceneQuery.GlobalVolume();
                if (s_Volume == null) return;
                s_BaseProfile = s_Volume.sharedProfile;
            }
            if (style == null) { s_Volume.sharedProfile = s_BaseProfile; return; }
            if (s_Profile == null) s_Profile = Object.Instantiate(s_BaseProfile);
            s_GradeShare = HouseShare;
            var look = Look;
            var g = look != null ? look.Grade.Over(OwnGrade(style), s_GradeShare) : OwnGrade(style);
            if (look != null) g.Exposure += g.HouseExposure * s_GradeShare; // (g is the house's own copy)

            var bloom = Get<Bloom>(s_Profile);
            bloom.intensity.Override(g.BloomIntensity);
            bloom.threshold.Override(g.BloomThreshold);
            bloom.scatter.Override(g.BloomScatter);
            bloom.tint.Override(g.BloomTint);
            bloom.active = g.BloomIntensity > 0f;

            var tone = Get<Tonemapping>(s_Profile);
            tone.mode.Override(g.Tonemap switch
            {
                StyleTonemap.Aces => TonemappingMode.ACES,
                StyleTonemap.AgX => TonemappingMode.AgX,
                StyleTonemap.None => TonemappingMode.None,
                _ => TonemappingMode.Neutral,
            });
            tone.agxContrast.Override(g.AgxContrast);
            tone.agxMidGrey.Override(g.AgxMidGrey);

            var vignette = Get<Vignette>(s_Profile);
            vignette.intensity.Override(g.Vignette);
            vignette.color.Override(g.VignetteColor);

            var color = Get<ColorAdjustments>(s_Profile);
            s_Exposure = g.Exposure;
            color.postExposure.Override(g.Exposure + ExposureOffset + s_Lift);
            color.contrast.Override(g.Contrast);
            color.saturation.Override(g.Saturation);
            color.colorFilter.Override(g.ColorFilter);
            color.hueShift.Override(g.HueShift);

            var split = Get<SplitToning>(s_Profile);
            split.shadows.Override(g.SplitShadows);
            split.highlights.Override(g.SplitHighlights);
            split.balance.Override(g.SplitBalance);

            var wb = Get<WhiteBalance>(s_Profile);
            wb.temperature.Override(g.Temperature);
            wb.tint.Override(g.Tint);

            var ca = Get<ChromaticAberration>(s_Profile);
            ca.intensity.Override(g.ChromaticAberration);

            var grain = Get<FilmGrain>(s_Profile);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(g.FilmGrain);
            grain.response.Override(0.6f);

            Get<LensDistortion>(s_Profile).intensity.Override(g.LensDistortion);

            Reflect(s_Profile, g.Reflections);
            Bounce(g.Bounce, g.BounceReach);
            RoomFillField.Strength = g.RoomFill;
            RoomFillField.GIStrength = g.RoomGI;
            RoomFillField.ScreenGlow = new Vector3(g.ScreenGlow.r, g.ScreenGlow.g, g.ScreenGlow.b);
            EyeAdapt = Mathf.Max(0f, g.EyeAdapt);
            EyeLiftLit = Mathf.Max(0f, g.EyeLiftLit);
            Eye = new EyeExposure.Policy
            {
                Pivot = g.EyePivot, Compression = g.EyeCompression, Up = EyeAdapt, Down = Mathf.Max(0f, g.EyeStopDown),
                ToBright = g.EyeToBright, ToDark = g.EyeToDark,
            };
            Shader.SetGlobalFloat(OwnShadingId, g.PanelLamps ? 1f : 0f);
            Shader.SetGlobalFloat(PanelLampsId, g.PanelLamps ? 1f : 0f);
            RoomProbeField.Strength = g.Probes;
            ContactShadows.Strength = g.Contact;

            s_Volume.sharedProfile = s_Profile;
        }

        static readonly int BounceStrengthId = Shader.PropertyToID("_BounceStrength"), BounceReachId = Shader.PropertyToID("_BounceReach"),
            OwnShadingId = Shader.PropertyToID("_StealthBrdf"), PanelLampsId = Shader.PropertyToID("_StealthArea");

        /// <summary>Bounced light of the picture (Art/Shaders/ScreenBounce.shader, the pass ScreenBounce on the renderer): its strength and reach; 0 — the pass does nothing.</summary>
        public static void Bounce(float strength, float reach)
        {
            Shader.SetGlobalFloat(BounceStrengthId, Mathf.Max(0f, strength));
            Shader.SetGlobalFloat(BounceReachId, reach > 0f ? reach : 4.5f);
        }

        /// <summary>The strength <see cref="Reflect"/> last set (dev tooling puts it back after a comparison).</summary>
        public static float ReflectionsShown { get; private set; }

        /// <summary>
        /// Screen-space reflections of a profile: half resolution, blurred by roughness, only on what is smooth enough, never
        /// the sky; a ray that leaves the screen finds nothing (RenderSettings.reflectionIntensity stays 0).
        /// </summary>
        public static void Reflect(VolumeProfile profile, float strength)
        {
            ReflectionsShown = strength;
#if URP_SCREEN_SPACE_REFLECTION
            if (!profile.TryGet<ScreenSpaceReflectionVolumeSettings>(out var s)) s = profile.Add<ScreenSpaceReflectionVolumeSettings>(false);
            s.active = true;
            s.mode.Override(strength > 0f ? ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly : ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
            s.reflectionStrength.Override(strength);
            s.clampReflectedColor.Override(true);
            s.maxColorValue.Override(4f); // a lamp in a steel door is bright, not a hole burnt in the picture
            s.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            // (dull steel, 0.4–0.6, needs these: from 0.5 and 0.62 a curtain rail and a drip stand went black in blotches,
            // 2026-12-10. What keeps a low-sheen wall, 0.51–0.57, out of the trace is the surface shader: what does not
            // mirror its room writes no smoothness for this pass — Surface.shader, DepthNormals)
            s.minimumSmoothness.Override(0.2f);
            s.smoothnessFadeStart.Override(0.45f);
            s.reflectSky.Override(false);
            // A ray passing behind something near (a car's door frame, a window's mullion) took it for a hit and painted it on
            // what lies far behind — seen through glass, the street and the tunnel gate got blotches (2026-12-04 play): a
            // thinner hit shell than the profile's 0.01 (the hierarchical trace reads only this one; ray length and the fine
            // thickness are the linear march's). (Tracing after the opaques instead blends the reflection over the whole
            // pixel, no Fresnel: every satin floor a mirror — the feature stays before them, feeding the Surface shader.)
            s.objectThickness.Override(0.004f);
#endif
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var c)) c = profile.Add<T>(true);
            c.active = true;
            return c;
        }

        // ------------------------------------------------------------------ air

        /// <summary>The ambient light the style sets (the picture only; gameplay uses <see cref="GameplayAmbient"/>): dimmed underground by the player's view.</summary>
        public static Color StyleAmbient
        {
            get
            {
                if (s_Current == null) return s_BaseAmbient;
                var mood = RoomLighting.MoodOf(ActiveLevel.Layout); // the house's soft warm light: its fill light too
                return mood != null ? mood.Ambient(World.Ambient) : World.Ambient;
            }
        }

        /// <summary>
        /// How far the player's view is under the ground, 0 (in a house) … 1 (the sewer): the lamps' look goes from the
        /// style's <see cref="StyleWorld.LightScale"/> to that times <see cref="StyleWorld.UndergroundLights"/>. Set by the
        /// view (PlayerController.UpdateFog), eased: climbing a shaft, the lamps do not jump.
        /// </summary>
        public static float Underground
        {
            get => s_Underground;
            set
            {
                s_Underground = Mathf.Clamp01(value);
                LightSource.VisualScale = LampScale(World);
                // the house's own colours fade out on the way down (and in on the way up)
                if (s_Active && s_Current != null && s_Profile != null && Look != null && (Mathf.Abs(HouseShare - s_GradeShare) > 0.03f || (HouseShare != s_GradeShare && HouseShare is 0f or 1f)))
                    ApplyVolume(s_Current);
            }
        }
        static float s_Underground;
        static float s_GradeShare;

        /// <summary>How much of the house's own colours is on the picture: all of it in the house, none underground.</summary>
        static float HouseShare => 1f - s_Underground;

        static float LampScale(StyleWorld w)
        {
            if (s_Current == null || w.LightScale <= 0f) return 1f;
            return w.LightScale * Mathf.Lerp(1f, Mathf.Max(0.01f, w.UndergroundLights), s_Underground);
        }

        static void ApplyWorld(StyleWorld w)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = StyleAmbient;
            LightSource.VisualScale = LampScale(w);
            LightSource.GlowScale = s_Current != null && w.LampGlow >= 0f ? w.LampGlow : 1f;
            LightSource.CeilingGlow = s_Current != null ? Mathf.Max(0f, w.CeilingGlow) : 0f;
            LightSource.LampPool = s_Current != null ? Mathf.Max(0f, w.LampPool) : 0f;
            Shader.SetGlobalFloat(FinishWearId, s_Current != null ? Mathf.Clamp01(w.FinishWear) : 0f);
            Shader.SetGlobalFloat(PieceVaryId, s_Current != null ? Mathf.Clamp(w.PieceVary, 0f, 0.15f) : 0f);
            ApplySky(s_Current != null ? w.SkyAt(Daytime) : null);
        }

        /// <summary>
        /// The light in the sky as the time of the house draws it: its colour, how much brighter than robots count it,
        /// what the windows give their rooms. No style (or its old look): the game's own light, no glow.
        /// </summary>
        static void ApplySky(StyleSky sky)
        {
            bool old = s_OldLook && s_Current != null && s_Current.Old != null && s_Current.Old.Has;
            LightSource.MoonShown = sky != null ? Mathf.Max(0f, sky.SunShown) : 1f;
            RoomFillField.WindowGlow = sky != null && !old ? new Vector3(sky.WindowGlow.r, sky.WindowGlow.g, sky.WindowGlow.b) : Vector3.zero;
            if (sky == null) return;
            foreach (var source in LightSource.All)
            {
                var l = source != null ? source.Light : null;
                if (l != null && l.type == LightType.Directional) source.Tint(sky.SunColor); // (robots count its own colour)
            }
        }

        /// <summary>Stealth/Surface's global: how worn the style's finishes are (<see cref="StyleWorld.FinishWear"/>).</summary>
        public static readonly int FinishWearId = Shader.PropertyToID("_FinishWear");
        static readonly int PieceVaryId = Shader.PropertyToID("_PieceVary");

        // ------------------------------------------------------------------ palette

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        static void ApplyPalette(StylePalette p)
        {
            var c = Config;
            if (c == null) return;
            Recolor(c.Building, p?.Building);
            Recolor(c.Furniture, p?.Furniture);
            // (the robots keep their own colours in every style: Invariant — the spider's palette went with them)
            Recolor(c.Players, p?.Players);
            Recolor(c.Loot, p?.Loot);
            // the family versions of those materials, and their wear levels: of the families on screen (loaded)
            var style = s_Current != null && s_Current.Geometry != null ? s_Current.Geometry.Family : ModelFamily.None;
            var look = Look;
            var house = look != null ? look.FurnitureFor(style) : ModelFamily.None;
            foreach (var f in house != style ? new[] { style, house } : new[] { style })
            {
                if (f == ModelFamily.None) continue;
                var own = c.FamilyOf(f);
                if (own == null) continue;
                Recolor(own.Building, p?.Building);
                Recolor(own.Furniture, p?.Furniture);
                Recolor(own.Players, p?.Players);
            }
        }

        static void Recolor(Material[] materials, StyleTint tint)
        {
            if (materials == null) return;
            foreach (var mat in materials)
            {
                if (mat == null || !mat.HasProperty(BaseColorId) || RobotMade(mat)) continue;
                if (!s_Originals.TryGetValue(mat, out var orig))
                {
                    orig = (mat.GetColor(BaseColorId), mat.HasProperty(SmoothnessId) ? mat.GetFloat(SmoothnessId) : 0f);
                    s_Originals[mat] = orig;
                }
                SetColor(mat, tint == null ? orig.color : tint.Apply(orig.color));
                // (a real surface keeps its own smoothness: on Stealth/Surface _Smoothness scales the texture's, calibrated
                // per surface by the builder — the palette's absolute 0.25 made every powder coat and steel nearly matt); glass
                // keeps its own too (at 0.25 its reflection was a blurred haze)
                if (mat.HasProperty(SmoothnessId) && !OnSurface(mat) && mat.renderQueue < (int)UnityEngine.Rendering.RenderQueue.Transparent)
                    mat.SetFloat(SmoothnessId, tint != null && tint.Smoothness >= 0f ? tint.Smoothness : orig.smoothness);
            }
        }

        static void SetColor(Material mat, Color c)
        {
            mat.SetColor(BaseColorId, c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Application.quitting -= Restore; // (Apply hooks it again)
            foreach (ModelFamily f in System.Enum.GetValues(typeof(ModelFamily))) Forget(f); // the families' swap tables
            s_Config = default;
            s_Current = default;
            s_BaseProfile = default;
            s_Profile = default;
            s_Volume = default;
            s_Active = default;
            s_BaseAmbient = default;
            s_Originals.Clear();
            s_HouseWorld = default;
            s_HouseWorldOf = default;
            s_OldLook = default;
            s_OldWorld = default;
            s_OldGrade = default;
            s_OldOf = default;
            s_Family = default;
            s_HouseFamily = default;
            s_HouseLook = default;
            s_Loaded = default;
            s_MeshOriginal.Clear();
            s_MatOriginal.Clear();
            s_Wear.Clear();
            s_StyleMeshes.Clear();
            s_StyleMeshesOf = default;
            s_StyleMeshesLoaded = default;
            s_Variants.Clear();
            s_Dead.Clear();
            s_Replaced.Clear();
            s_Building = default;
            s_Gone.Clear();
            s_Underground = default;
            s_GradeShare = default;
            EyeAdapt = EyeLiftLit = ExposureOffset = default;
            Eye = default;
            s_EyeRoom = -1;
            s_EyeLogAt = default;
            s_Exposure = s_Lift = s_Want = s_Unanswered = default;
            PublishLift(0f);
            s_ExposureShown = float.NaN;
            s_TimeOf = default;
            s_Time = default;
            ReflectionsShown = default;
        }
    }
}
