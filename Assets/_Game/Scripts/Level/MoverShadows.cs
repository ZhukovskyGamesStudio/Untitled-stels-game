using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// The shadows of what moves — robots, people — under the ceiling fixtures whose own shadows are baked
    /// (<see cref="LampBake"/> with the doors' map, -lampbake 4; step 3 of the render plan). A fixture draws no shadow map
    /// then, and what moves had only the bodies' capsules to shade the floor with. Here each of up to
    /// <see cref="MoverShadowRules.Max"/> fixtures with someone under it gets one small map a frame, drawn from its light
    /// straight down with nothing of the house in it — one face in place of the six of a point light's shadow map —
    /// and its coarser copies (the means: <see cref="MoverShadowRules"/>), which make a shadow's wide soft edge one look.
    /// StealthMoverShade (SurfaceLighting.hlsl) reads it for the fixture's light in its own room, in place of the capsules.
    /// Static: <see cref="Tick"/> (from <see cref="LightBudget"/>, every frame) chooses the fixtures, <see cref="Draw"/>
    /// (before the frame's first camera, when the bodies are posed) draws the maps. A picture, not gameplay. Not drawn:
    /// loot, door leaves, the lift's cab.
    /// </summary>
    public static class MoverShadows
    {
        const string ShaderPath = "Lighting/MoverDepth";
        /// <summary>A body's renderers are listed again this often, seconds (a wardrobe or a style changes them).</summary>
        const float ListEvery = 2f;

        static readonly int TexId = Shader.PropertyToID("_MoverShadowTex"), CountId = Shader.PropertyToID("_MoverShadowCount"),
            AtId = Shader.PropertyToID("_MoverShadowAt"), TuneId = Shader.PropertyToID("_MoverShadowTune"),
            SizeId = Shader.PropertyToID("_MoverShadowSize"), DrawAtId = Shader.PropertyToID("_MoverAt"), DrawViewId = Shader.PropertyToID("_MoverView");

        /// <summary>What one body casts with: its renderers and how many parts each mesh has.</summary>
        sealed class Cast
        {
            internal readonly List<Renderer> Renderers = new();
            internal readonly List<int> Parts = new();
            internal float Listed = float.NegativeInfinity;
        }

        static RenderTexture s_Map;
        static Material s_Material;
        static CommandBuffer s_Cmd;
        static readonly Vector4[] s_At = new Vector4[MoverShadowRules.Max];
        static readonly List<(Component who, Transform root)> s_Bodies = new();
        static readonly List<Vector3> s_Feet = new();
        static readonly List<Vector3> s_Lights = new();
        static readonly List<int> s_Picked = new();
        static readonly List<Renderer> s_Found = new();
        static readonly Dictionary<Component, Cast> s_Casts = new();
        static readonly List<Component> s_Gone = new();
        static int s_Drawn = -1;
        static bool s_Told;

        /// <summary>Maps drawn this frame, and renderers drawn into them (the logs).</summary>
        public static int Tiles { get; private set; }
        public static int Renderers { get; private set; }

        /// <summary>The fixtures draw no shadow maps and what moves casts in maps of its own.</summary>
        public static bool Wanted => Stealth.Game.DevFlags.LampBake >= 4 && LampBake.Ready && LampBake.Shown && LampBake.FixtureLights.Count > 0;

        /// <summary>The fixtures are those of the one light path's list (<see cref="LampFixtures"/>: any that burns, with or without a Light that is drawn), not the lights.</summary>
        static bool Listed => LampBake.OnePathNow;
        static bool s_Listed;
        static readonly List<int> s_Tiled = new();

        /// <summary>Once a frame: the fixtures that have someone under them, nearest the eye first.</summary>
        public static void Tick(Vector3 eye)
        {
            s_Picked.Clear();
            s_Bodies.Clear();
            s_Feet.Clear();
            if (!Wanted || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Tell(0); return; }
            float reach = MoverShadowRules.EyeReach + MoverShadowRules.Reach;
            foreach (var p in PlayerController.All)
            {
                if (p == null || !p.IsSpawned || p.InHatch || p.Invisible || p.InCar || p.SeatIndex >= 0) continue;
                var at = p.transform.position;
                if ((at - eye).sqrMagnitude > reach * reach) continue;
                s_Bodies.Add((p, p.Visual != null ? p.Visual : p.transform));
                s_Feet.Add(at);
            }
            foreach (var r in RobotController.Robots)
            {
                if (r == null) continue;
                var at = r.transform.position;
                if ((at - eye).sqrMagnitude > reach * reach) continue;
                s_Bodies.Add((r, r.transform));
                s_Feet.Add(at);
            }
            if (s_Bodies.Count == 0) { Tell(0); return; }
            var fixtures = LampBake.FixtureLights;
            s_Lights.Clear();
            s_Listed = Listed;
            if (s_Listed) for (int i = 0; i < LampFixtures.Count; i++) s_Lights.Add(LampFixtures.At(i));
            else for (int i = 0; i < fixtures.Count; i++) s_Lights.Add(fixtures[i].At);
            MoverShadowRules.Pick(s_Lights, s_Feet, eye, s_Picked);
            // (a fixture the budget has put out lights nothing: no map for it — the next nearest does not take its place this frame)
            for (int k = s_Picked.Count - 1; k >= 0; k--)
            {
                if (s_Listed) { if (!LampFixtures.Burning(s_Picked[k])) s_Picked.RemoveAt(k); continue; }
                var light = fixtures[s_Picked[k]].Light;
                if (light == null || !light.isActiveAndEnabled || light.cullingMask == 0) s_Picked.RemoveAt(k);
            }
            if (s_Picked.Count == 0) Tell(0);
        }

        /// <summary>Before the frame's first camera: draws the chosen fixtures' maps and hands them to the shaders.</summary>
        public static void Draw()
        {
            if (s_Drawn == Time.frameCount) return;
            s_Drawn = Time.frameCount;
            if (s_Picked.Count == 0 || !Wanted || s_Listed != Listed || !Ensure()) { Tell(0); return; }
            var fixtures = LampBake.FixtureLights;
            s_Tiled.Clear();
            float now = Time.unscaledTime;
            s_Cmd.Clear();
            s_Cmd.SetRenderTarget(s_Map);
            s_Cmd.ClearRenderTarget(false, true, Color.white);
            s_Cmd.SetGlobalVector(DrawViewId, new Vector4(MoverShadowRules.Near, MoverShadowRules.Far, 0f, 0f));
            int tiles = 0, drawn = 0;
            foreach (int i in s_Picked)
            {
                if (i >= (s_Listed ? LampFixtures.Count : fixtures.Count)) continue; // (the house changed between the choice and the frame's cameras)
                var f = s_Listed ? new LampBake.FixtureLight(null, LampFixtures.At(i), LampFixtures.Radius(i)) : fixtures[i];
                s_Tiled.Add(i);
                s_Cmd.SetViewport(new Rect(tiles * MoverShadowRules.Side, 0, MoverShadowRules.Side, MoverShadowRules.Side));
                s_Cmd.SetGlobalVector(DrawAtId, new Vector4(f.At.x, f.At.y, f.At.z, 2f * MoverShadowRules.Scale));
                for (int b = 0; b < s_Bodies.Count; b++)
                {
                    var (who, root) = s_Bodies[b];
                    if (who == null || root == null || !MoverShadowRules.InView(f.At, s_Feet[b])) continue;
                    drawn += Draw(s_Cmd, s_Material, CastOf(who, root, now));
                }
                s_At[tiles++] = new Vector4(f.At.x, f.At.y, f.At.z, f.Radius);
            }
            s_Cmd.GenerateMips(s_Map);
            Graphics.ExecuteCommandBuffer(s_Cmd);
            Shader.SetGlobalTexture(TexId, s_Map);
            Shader.SetGlobalVectorArray(AtId, s_At);
            Shader.SetGlobalVector(SizeId, new Vector4(1f / s_Map.width, 1f / s_Map.height, MoverShadowRules.Levels, 0f));
            Shader.SetGlobalVector(TuneId, new Vector4(MoverShadowRules.Scale, MoverShadowRules.Far, MoverShadowRules.Side, MoverShadowRules.Bias));
            Renderers = drawn;
            if (s_Listed) LampFixtures.Tiles(s_Tiled, s_Tiled.Count); // (the list's fixtures know their map by its number)
            Tell(tiles);
            Forget(now);
        }

        /// <summary>One body into the map being drawn; how many renderers went in.</summary>
        static int Draw(CommandBuffer cmd, Material material, Cast cast)
        {
            int n = 0;
            for (int k = 0; k < cast.Renderers.Count; k++)
            {
                var r = cast.Renderers[k];
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                for (int part = 0; part < cast.Parts[k]; part++) cmd.DrawRenderer(r, material, part, 0);
                n++;
            }
            return n;
        }

        /// <summary>
        /// Draws these renderers from a light straight down into tile 0 of <paramref name="map"/> (the tests: the map as the
        /// game draws it, without a house).
        /// </summary>
        internal static void DrawOne(RenderTexture map, Material material, Vector3 light, IReadOnlyList<Renderer> renderers)
        {
            using var cmd = new CommandBuffer { name = "Mover shadows (test)" };
            cmd.SetRenderTarget(map);
            cmd.ClearRenderTarget(false, true, Color.white);
            cmd.SetGlobalVector(DrawViewId, new Vector4(MoverShadowRules.Near, MoverShadowRules.Far, 0f, 0f));
            cmd.SetViewport(new Rect(0, 0, MoverShadowRules.Side, MoverShadowRules.Side));
            cmd.SetGlobalVector(DrawAtId, new Vector4(light.x, light.y, light.z, 2f * MoverShadowRules.Scale));
            foreach (var r in renderers) cmd.DrawRenderer(r, material, 0, 0);
            cmd.GenerateMips(map);
            Graphics.ExecuteCommandBuffer(cmd);
        }

        /// <summary>
        /// The map's texture as the game makes it, <paramref name="tiles"/> maps in a row, with its coarser copies (made
        /// after the maps are drawn; a map's side is a power of two, so a copy's texel never spans two maps).
        /// </summary>
        internal static RenderTexture NewMap(int tiles) => new(tiles * MoverShadowRules.Side, MoverShadowRules.Side, 0, GraphicsFormat.R16G16_SFloat)
        {
            name = "Mover shadows", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = true, autoGenerateMips = false,
            hideFlags = HideFlags.HideAndDontSave,
        };

        /// <summary>The material the maps are drawn with (null: the shader is not in the build).</summary>
        internal static Material NewMaterial()
        {
            var shader = Resources.Load<Shader>(ShaderPath);
            return shader == null ? null : new Material(shader) { name = "Mover shadows", hideFlags = HideFlags.HideAndDontSave };
        }

        static bool Ensure()
        {
            if (s_Material == null) s_Material = NewMaterial();
            if (s_Material == null) return false;
            if (s_Map == null)
            {
                s_Map = NewMap(MoverShadowRules.Max);
                s_Map.Create();
            }
            s_Cmd ??= new CommandBuffer { name = "Mover shadows" };
            return s_Map.IsCreated() || s_Map.Create();
        }

        /// <summary>A body's renderers that cast a shadow, listed again now and then.</summary>
        static Cast CastOf(Component who, Transform root, float now)
        {
            if (!s_Casts.TryGetValue(who, out var cast)) s_Casts[who] = cast = new Cast();
            if (now - cast.Listed < ListEvery) return cast;
            cast.Listed = now;
            cast.Renderers.Clear();
            cast.Parts.Clear();
            root.GetComponentsInChildren(false, s_Found);
            foreach (var r in s_Found)
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                var drawn = r.sharedMaterial;
                if (drawn == null || drawn.renderQueue >= (int)RenderQueue.Transparent) continue; // (a beam, a glow: nothing see-through casts)
                Mesh mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh : r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                cast.Renderers.Add(r);
                cast.Parts.Add(mesh.subMeshCount);
            }
            s_Found.Clear();
            return cast;
        }

        /// <summary>Bodies that are gone, or have not stood under a chosen fixture for a while, give their lists back.</summary>
        static void Forget(float now)
        {
            s_Gone.Clear();
            foreach (var pair in s_Casts)
                if (pair.Key == null || now - pair.Value.Listed > 4f * ListEvery) s_Gone.Add(pair.Key);
            foreach (var who in s_Gone) s_Casts.Remove(who);
        }

        static void Tell(int tiles)
        {
            Tiles = tiles;
            if (tiles == 0) Renderers = 0;
            if (tiles == 0) { s_Tiled.Clear(); LampFixtures.Tiles(s_Tiled, 0); }
            if (tiles == 0 && !s_Told) return; // (nothing was told, nothing to take back)
            Shader.SetGlobalFloat(CountId, tiles);
            s_Told = tiles > 0;
        }

        /// <summary>The house is gone: no maps, and the lists of its bodies with it.</summary>
        public static void Clear()
        {
            s_Picked.Clear();
            s_Bodies.Clear();
            s_Feet.Clear();
            s_Casts.Clear();
            Tell(0);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (s_Map != null)
            {
                s_Map.Release();
                Object.DestroyImmediate(s_Map);
            }
            if (s_Material != null) Object.DestroyImmediate(s_Material);
            s_Map = default;
            s_Material = default;
            s_Cmd?.Release();
            s_Cmd = default;
            s_Bodies.Clear();
            s_Feet.Clear();
            s_Lights.Clear();
            s_Picked.Clear();
            s_Found.Clear();
            s_Casts.Clear();
            s_Gone.Clear();
            s_Drawn = -1;
            s_Told = default;
            s_Listed = default;
            s_Tiled.Clear();
            Tiles = default;
            Renderers = default;
            Shader.SetGlobalFloat(CountId, 0f);
        }
    }
}
