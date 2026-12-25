using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A look-dev turntable: furniture one piece at a time, turned in front of a fixed camera, in two lights —
    /// <b>studio</b> (three softboxes that the surfaces also mirror, a neutral tone curve: what the model and its materials
    /// are worth) and <b>lamp</b> (the game's ceiling lamp over it, the style's grade, reflections by the game's rule: what
    /// the game makes of them). A grey ball (18 %) and a chrome ball stand by every piece: the same two things in every
    /// picture, to read the light by. With the pictures, a table of every material shown — its colour, smoothness and metal
    /// on the whole, against the ranges real surfaces keep to (Docs/PbrAssetResearch.md).
    /// Menu Stealth → Look-Dev Turntable, or in batch with graphics and without -quit:
    /// <c>-executeMethod Stealth.EditorTools.LookDev.Batch</c> → Logs/lookdev/&lt;piece&gt;__&lt;light&gt;_&lt;turn&gt;.png and
    /// materials.md; <c>python Tools/Art/lookdev_sheet.py</c> lays them out. ONLY=Desk,Fridge: these pieces; SIZE=1536 (the default: an edge or a seam is judged on a close crop — at 512 a
    /// corner is a few dozen pixels, and its anti-aliasing steps read as a rough model);
    /// TURNS=4; TAG=name: a suffix, to set two runs side by side; HOUSE=Hospital; BRDF=1: our own lighting (Stealth/Surface always has it since 2026-12-17: BRDF=0 only turns its panel rectangles off)
    /// (SurfaceLighting.hlsl) instead of URP's; SHAPES=0: without the models' baked maps; MIRRORS=game|all: which
    /// surfaces mirror the studio (all by default there; the lamp light always keeps the game's rule).
    /// VIEWS=1: with the studio's pictures, what each piece's surface is — &lt;piece&gt;__albedo|smooth|metal|shade_&lt;turn&gt;.png, the
    /// numbers the lighting is given (Stealth/Surface only; no post-processing: the picture holds them, sRGB-encoded) —
    /// <c>lookdev_sheet.py --stats</c> reads them. SET=_EdgePolish:0.6,_SheenVary:0.3: these numbers on every Stealth/Surface
    /// material of the pieces (copies: the assets are not touched) — to try a change before it is built into the materials.
    /// OPEN=1: doors open and drawers out (the inside, a door's edges); TEXHALF=1: textures a mip down (the game's default
    /// half size, the models' baked maps too; SPECAA=0 — without the shader's specular anti-aliasing — SHAPESKIP=n sets their levels left out alone); FLASH=1|only: the player's flashlight from where a player stands on the camera's line (only: the lamp
    /// off), FLASHBIAS=d,n: its shadow bias.
    /// What its pictures do not say: in the studio a softbox's highlight is counted about twice on rough surfaces (the spot's
    /// own, and the sheet in the mirror) — gloss reads a little high there; the lamp light has no room fill (the game's is
    /// 0.45), no screen reflections, one lamp close overhead, full-size textures and SMAA where the game has TAA — it is
    /// harsher than the game, and flatters tops.
    /// The editor may save QualitySettings.asset after a run (realtime probes on): revert that file.
    /// </summary>
    public static class LookDev
    {
        /// <summary>Our own furniture of several materials, and three scanned pieces to set them against.</summary>
        static readonly string[] Pieces =
        {
            "Desk", "FilingCabinet", "Lockers", "KitchenCounter", "Fridge", "Stove", "KitchenSink", "Armchair", "MetalShelving",
            "sofa_02", "ArmChair_01", "drawer_cabinet",
        };

        const float BallRadius = 0.1f;
        /// <summary>The layer of the softboxes and the lamp room's ceiling: the probe sees them, the camera does not.</summary>
        const int SoftboxLayer = 4;

        [MenuItem("Stealth/Look-Dev Turntable")]
        public static void Render()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[LookDev] not in play mode"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // (it works in a new empty scene)
            var steps = Steps();
            void Tick()
            {
                bool more = false;
                try { more = steps.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); }
                if (!more) { EditorApplication.update -= Tick; Restore(); }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>The work in steps: a reflection probe is taken up by the engine only on its next tick.</summary>
        static System.Collections.IEnumerator Steps()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = GameConfig.Load().Styles;
            var style = config.Default;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "lookdev");
            Directory.CreateDirectory(dir);
            string tag = System.Environment.GetEnvironmentVariable("TAG") is { Length: > 0 } t ? "_" + t : "";
            // (this run's pictures only: one with fewer pieces or turns would leave the last run's among them)
            var mine = new System.Text.RegularExpressions.Regex(@"__(studio|lamp|albedo|smooth|metal|shade)_\d+" + System.Text.RegularExpressions.Regex.Escape(tag) + @"\.png$");
            foreach (var old in Directory.GetFiles(dir, "*.png")) if (mine.IsMatch(Path.GetFileName(old))) File.Delete(old);
            var only = (System.Environment.GetEnvironmentVariable("ONLY") ?? "").Split(',').Where(s => s.Length > 0).ToArray();
            int size = (int)Env("SIZE", 1536f), turns = Mathf.Max(1, (int)Env("TURNS", 4f));
            if (!System.Enum.TryParse<HouseKind>(System.Environment.GetEnvironmentVariable("HOUSE"), out var house)) house = HouseKind.Office;
            bool mirrorAll = System.Environment.GetEnvironmentVariable("MIRRORS") != "game";
            bool views = System.Environment.GetEnvironmentVariable("VIEWS") == "1";
            var sets = new Dictionary<string, float>();
            foreach (var pair in (System.Environment.GetEnvironmentVariable("SET") ?? "").Split(',').Where(s => s.Trim().Length > 0))
            {
                var halves = pair.Split(':');
                if (halves.Length == 2 && float.TryParse(halves[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float number))
                    sets[halves[0].Trim()] = number;
                else Debug.LogWarning($"[LookDev] SET: '{pair}' is not name:number — left out");
            }
            // TEXHALF=1: the textures a mip level down, as the game's default "half" texture size has them
            bool half = System.Environment.GetEnvironmentVariable("TEXHALF") == "1";
            QualitySettings.globalTextureMipmapLimit = half ? 1 : 0;
            // the models' baked maps ignore that limit: the game drops their levels itself (Settings → texture size → ShapeLibrary.Skip)
            s_HadSkip = Stealth.Level.ShapeLibrary.Skip;
            Stealth.Level.ShapeLibrary.Skip = (int)Env("SHAPESKIP", half ? 1f : 0f);
            Shader.SetGlobalFloat("_StealthBrdf", Env("BRDF", 0f));
            Shader.SetGlobalFloat("_SpecularAAOff", Env("SPECAA", 1f) > 0.5f ? 0f : 1f); // (SPECAA=0: without specular anti-aliasing)
            Shader.SetGlobalFloat("_ShapesOff", Env("SHAPES", 1f) > 0.5f ? 0f : 1f); // (SHAPES=0: without the models' baked maps, as "old models" in the game's settings)
            Shader.SetGlobalFloat("_StealthArea", 0f);
            s_HadProbes = QualitySettings.realtimeReflectionProbes;
            s_Started = true;
            QualitySettings.realtimeReflectionProbes = true;
            Shader.SetGlobalFloat(VisualStyles.FinishWearId, style.World.FinishWear); // (a wall thing's frame is a kit finish: as worn as the style has it)
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0f; // (as in the game: no sky to mirror; the probes are not scaled by it)

            var prefabs = new List<GameObject>();
            foreach (var name in only.Length > 0 ? only : Pieces)
            {
                var prefab = AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets/_Game/Prefabs/Props", "Assets/_Game/Prefabs/StyleKit/Things", "Assets/_Game/Prefabs/StyleKit/Scanned", "Assets/_Game/Prefabs/Items", "Assets/_Game/Prefabs/Level", "Assets/_Game/Prefabs/Robots", "Assets/_Game/Prefabs/Sensors", "Assets/_Game/Prefabs/Vehicles" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(p => p != null && p.name == name);
                if (prefab != null) prefabs.Add(prefab);
                else Debug.LogWarning($"[LookDev] no prefab '{name}'");
            }

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.05f;
            cam.cullingMask = ~(1 << SoftboxLayer);
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var volume = new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal = true;

            var grey = Ball("GreyBall", new Color(0.18f, 0.18f, 0.18f).gamma, 0.2f, 0f);
            var chrome = Ball("ChromeBall", new Color(0.55f, 0.556f, 0.554f).gamma, 0.95f, 1f);
            var materials = new Dictionary<Material, HashSet<string>>();
            int pictures = 0;

            foreach (string light in new[] { "studio", "lamp" })
            {
                bool studio = light == "studio";
                var set = studio ? Studio(volume, out var probe) : Lamp(volume, style, out probe);
                cam.backgroundColor = studio ? new Color(0.19f, 0.19f, 0.2f) : Color.black;
                // FLASH=1: the player's own flashlight (its beam from the player prefab, as built) shining from the camera in the
                // lamp light; FLASH=only: and the room's lamp off — what a player sees of a surface in the beam
                string flash = System.Environment.GetEnvironmentVariable("FLASH") ?? "";
                if (!studio && flash is "1" or "only")
                {
                    var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab");
                    var beam = player != null ? player.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.name == "Flashlight") : null;
                    if (beam == null) Debug.LogWarning("[LookDev] FLASH: no Flashlight light in Prefabs/Player/Player.prefab");
                    else
                    {
                        var torch = Object.Instantiate(beam.gameObject, cam.transform, false);
                        torch.transform.localPosition = Vector3.zero;
                        torch.transform.localRotation = Quaternion.identity;
                        var l = torch.GetComponent<Light>();
                        l.enabled = true;
                        l.cullingMask = ~0;
                        // FLASHBIAS=d,n: its shadow bias instead of the built one
                        var fb = (System.Environment.GetEnvironmentVariable("FLASHBIAS") ?? "").Split(',');
                        if (fb.Length == 2 && float.TryParse(fb[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float fd)
                            && float.TryParse(fb[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float fn))
                        {
                            l.shadowBias = fd;
                            l.shadowNormalBias = fn;
                            var fdata = torch.GetComponent<UniversalAdditionalLightData>();
                            if (fdata != null) fdata.usePipelineSettings = false;
                        }
                        torch.transform.SetParent(set.transform, true); // (gone with the set; follows the camera below)
                        s_Torch = torch.transform;
                        Debug.Log($"[LookDev] flashlight: spot {l.spotAngle}°, range {l.range}, shadows {l.shadows}, bias {l.shadowBias} / {l.shadowNormalBias}");
                    }
                    if (flash == "only")
                        foreach (var lamp in set.GetComponentsInChildren<Light>(true))
                            if (lamp.transform != s_Torch) lamp.enabled = false;
                }
                // the light's own picture for the surfaces to mirror: the empty set, before anything stands in it
                grey.SetActive(false);
                chrome.SetActive(false);
                yield return null;
                int id = probe.RenderProbe();
                for (int k = 0; k < 200 && !probe.IsFinishedRendering(id); k++) yield return null;
                if (!probe.IsFinishedRendering(id)) Debug.LogWarning($"[LookDev] the {light} light's reflection was not rendered: its pictures mirror nothing");
                yield return null;
                grey.SetActive(true);
                chrome.SetActive(true);

                foreach (var prefab in prefabs)
                {
                    var go = PropCatalogue.Spawn(prefab, config, style, house, 77);
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                        foreach (var m in r.sharedMaterials)
                            if (m != null)
                            {
                                if (!materials.TryGetValue(m, out var where)) materials[m] = where = new HashSet<string>();
                                where.Add(prefab.name);
                            }
                    Copies(go, studio && mirrorAll, sets);
                    if (System.Environment.GetEnvironmentVariable("OPEN") == "1") OpenUp(go); // (OPEN=1: its doors and drawers open)
                    // on the floor, its middle over the origin: it turns in place
                    var b = Bounds(go);
                    go.transform.position += new Vector3(-b.center.x, go.transform.position.y > 0.5f ? 0f : -b.min.y, -b.center.z);
                    b = Bounds(go);
                    float flat = new Vector2(b.extents.x, b.extents.z).magnitude;
                    var from = new Vector3(0.55f, 0.38f, 1f).normalized;
                    var towards = new Vector3(from.x, 0f, from.z).normalized;
                    var right = Vector3.Cross(Vector3.up, -towards);
                    // the two balls by its side, a little towards the camera, on the floor
                    grey.transform.position = -right * (flat + 0.22f) + towards * 0.25f + Vector3.up * BallRadius;
                    chrome.transform.position = grey.transform.position - right * (BallRadius * 2.4f);
                    // (a sphere round what turns and the two balls: the frame is the same at every turn, the balls whole in it)
                    float radius = Mathf.Max(0.2f, new Vector3(flat, b.extents.y, flat).magnitude);
                    foreach (var ball in new[] { grey, chrome })
                        radius = Mathf.Max(radius, (ball.transform.position - b.center).magnitude + BallRadius);
                    cam.transform.position = b.center + from * (radius / Mathf.Sin(13f * Mathf.Deg2Rad) * 0.95f);
                    cam.transform.LookAt(b.center);
                    // (the beam from where a player stands, on the camera's line: from the camera's own distance it is too faint to judge)
                    if (!studio && s_Torch != null) s_Torch.SetPositionAndRotation(b.center + from * (flat + 1.2f), cam.transform.rotation);
                    for (int turn = 0; turn < turns; turn++)
                    {
                        for (int i = 0; i < 4; i++) cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(dir, $"{prefab.name}__{light}_{turn}{tag}.png"), tex.EncodeToPNG());
                        pictures++;
                        if (views && studio)
                        {
                            // what the surface is: the piece alone on magenta (what is not it), unlit, no post-processing
                            set.SetActive(false);
                            grey.SetActive(false);
                            chrome.SetActive(false);
                            var back = cam.backgroundColor;
                            cam.backgroundColor = Color.magenta;
                            camData.renderPostProcessing = false;
                            Shader.EnableKeyword("_SURFACE_VIEW");
                            // (the renderer's full-screen passes run whatever the camera says of post-processing: the
                            // final smoothing would blend the piece's outline with the magenta, the others add light)
                            var passes = new[] { "_FxaaOff", "_ContactStrength" };
                            var were = passes.Select(Shader.GetGlobalFloat).ToArray();
                            Shader.SetGlobalFloat("_FxaaOff", 1f);
                            for (int k = 1; k < passes.Length; k++) Shader.SetGlobalFloat(passes[k], 0f);
                            camData.antialiasing = AntialiasingMode.None;
                            for (int v = 0; v < Views.Length; v++)
                            {
                                Shader.SetGlobalFloat("_SurfaceView", v + 1);
                                for (int i = 0; i < 2; i++) cam.Render();
                                RenderTexture.active = rt;
                                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                                tex.Apply();
                                RenderTexture.active = null;
                                File.WriteAllBytes(Path.Combine(dir, $"{prefab.name}__{Views[v]}_{turn}{tag}.png"), tex.EncodeToPNG());
                            }
                            Shader.SetGlobalFloat("_SurfaceView", 0f);
                            Shader.DisableKeyword("_SURFACE_VIEW");
                            for (int k = 0; k < passes.Length; k++) Shader.SetGlobalFloat(passes[k], were[k]);
                            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                            camData.renderPostProcessing = true;
                            cam.backgroundColor = back;
                            set.SetActive(true);
                            grey.SetActive(true);
                            chrome.SetActive(true);
                        }
                        go.transform.RotateAround(new Vector3(b.center.x, 0f, b.center.z), Vector3.up, 360f / turns);
                    }
                    Object.DestroyImmediate(go);
                    yield return null;
                }
                Object.DestroyImmediate(set);
            }

            File.WriteAllText(Path.Combine(dir, $"materials{tag}.md"), Table(materials));
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Restore();
            Debug.Log($"[LookDev] {pictures} pictures of {prefabs.Count} pieces and materials{tag}.md ({materials.Count} materials) in Logs/lookdev");
        }

        /// <summary>The views of what a surface is (the shader's _SurfaceView 1…4).</summary>
        static readonly string[] Views = { "albedo", "smooth", "metal", "shade" };

        static bool s_Started, s_HadProbes;
        static int s_HadSkip;
        static Transform s_Torch; // (FLASH: the flashlight following the camera)

        /// <summary>What the tool set, put back — at its end, and when it stops on an error (it may run from the menu, in an editor that goes on).</summary>
        static void Restore()
        {
            s_Pixels.Clear(); // (a texture made anew is read anew next time)
            if (!s_Started) return;
            s_Started = false;
            Shader.SetGlobalFloat("_StealthBrdf", 0f);
            Shader.SetGlobalFloat("_SpecularAAOff", 0f);
            Shader.SetGlobalFloat("_ShapesOff", 0f);
            Shader.SetGlobalFloat("_SurfaceView", 0f);
            Shader.DisableKeyword("_SURFACE_VIEW");
            QualitySettings.realtimeReflectionProbes = s_HadProbes;
            QualitySettings.globalTextureMipmapLimit = 0; // (TEXHALF)
            Stealth.Level.ShapeLibrary.Skip = s_HadSkip;
            LightSource.CeilingGlow = 0f;
            LightSource.LampPool = 0f;
            LightSource.GlowScale = 1f;
        }

        // ------------------------------------------------------------------ the two lights

        /// <summary>
        /// The studio: a grey floor (18 %), three softboxes — key from the front left above, fill from the right, rim from
        /// behind — each a spot and the bright sheet it comes from (as bright as a sheet of its size must be to give that
        /// light: π × intensity / area), which the probe pictures for the surfaces to mirror. A neutral tone curve, nothing else.
        /// </summary>
        static GameObject Studio(Volume volume, out ReflectionProbe probe)
        {
            var root = new GameObject("Studio");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            float ambient = Env("AMBIENT", 1f);
            RenderSettings.ambientSkyColor = Grey(0.1f * ambient);
            RenderSettings.ambientEquatorColor = Grey(0.07f * ambient);
            RenderSettings.ambientGroundColor = Grey(0.035f * ambient);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(root.transform);
            floor.transform.localScale = Vector3.one * 3f;
            floor.GetComponent<Renderer>().sharedMaterial = Paint(Grey(0.18f), 0.15f);
            var target = new Vector3(0f, 0.6f, 0f);
            float lights = Env("LIGHTS", 1f); // (LIGHTS / PROBE / AMBIENT = 0: one part of the studio off, to see what each gives)
            Softbox(root, "Key", new Vector3(-2.2f, 3f, 2.4f), target, new Vector2(2f, 1.5f), 14f * lights, true);
            Softbox(root, "Fill", new Vector3(3f, 1.6f, 1.6f), target, new Vector2(2f, 2f), 3f * lights, false);
            Softbox(root, "Rim", new Vector3(0.8f, 2.8f, -3f), target, new Vector2(1.5f, 1f), 10f * lights, false);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            volume.sharedProfile = profile;
            probe = Probe(root, new Vector3(0f, 1f, 0f), new Vector3(40f, 20f, 40f), false, Env("PROBE", 1f));
            return root;
        }

        static void Softbox(GameObject root, string name, Vector3 at, Vector3 target, Vector2 size, float intensity, bool shadows)
        {
            var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sheet.name = name;
            sheet.layer = SoftboxLayer;
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(root.transform);
            sheet.transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - target)); // (a quad shows its face to −z)
            sheet.transform.localScale = new Vector3(size.x, size.y, 1f);
            var glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            float radiance = Mathf.PI * intensity / (size.x * size.y);
            glow.SetColor("_BaseColor", Grey(radiance)); // (a material's colour is given in sRGB: the linear value as it is would be ~25 times brighter)
            var r = sheet.GetComponent<Renderer>();
            r.sharedMaterial = glow;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var l = new GameObject(name + "Light").AddComponent<Light>();
            l.transform.SetParent(root.transform);
            l.transform.SetPositionAndRotation(at + (target - at).normalized * 0.05f, Quaternion.LookRotation(target - at));
            l.type = LightType.Spot;
            l.spotAngle = 90f;
            l.innerSpotAngle = 60f;
            l.range = 14f;
            l.intensity = intensity;
            l.color = Color.white;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>
        /// The game's light: a corner of a room (floor, two walls, ceiling; open to the camera), the game's ceiling lamp over
        /// the piece with the style's look of it, the style's dark ambient and grade, the room's reflection as a house gives
        /// it (its strength the style's). No room fill, bounce or contact shadows: the lamp's own light.
        /// </summary>
        static GameObject Lamp(Volume volume, VisualStyle style, out ReflectionProbe probe)
        {
            var root = new GameObject("LampRoom");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = style.World.Ambient;
            void Box(Vector3 at, Vector3 size, Material m, int layer = 0)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.layer = layer;
                go.transform.SetParent(root.transform);
                go.transform.position = at;
                go.transform.localScale = size;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
            }
            Box(new Vector3(0f, -0.05f, 0f), new Vector3(9f, 0.1f, 9f), Paint(new Color(0.62f, 0.63f, 0.6f), 0.55f));
            Box(new Vector3(0f, 1.4f, -3.05f), new Vector3(9f, 2.8f, 0.1f), Paint(new Color(0.6f, 0.63f, 0.6f), 0.3f));
            Box(new Vector3(-3.55f, 1.4f, 0f), new Vector3(0.1f, 2.8f, 9f), Paint(new Color(0.6f, 0.63f, 0.6f), 0.3f));
            // (the ceiling on the layer the camera does not draw: a tall piece puts the camera above it; the probe sees it)
            Box(new Vector3(0f, 2.85f, 0f), new Vector3(9f, 0.1f, 9f), Paint(new Color(0.72f, 0.72f, 0.7f), 0.1f), SoftboxLayer);
            // (as SurfaceRoom's REAL=1: no LateUpdate here, a pooled lamp's boost for the eye is applied by hand)
            LightSource.CeilingGlow = style.World.CeilingGlow;
            LightSource.LampPool = style.World.LampPool;
            LightSource.GlowScale = Env("LAMPGLOW", style.World.LampGlow >= 0f ? style.World.LampGlow : 1f); // (LAMPGLOW=1: the diffusers as bright as they are — what a glossy thing mirrors)
            float scale = style.World.LightScale * LightMath.PoolGain(LightSource.LampPool);
            var lamp = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/RoomLight.prefab"), new Vector3(0.3f, 2.75f, 0.7f), Quaternion.identity, root.transform);
            lamp.GetComponent<RoomLight>().Init(new Color(1f, 0.95f, 0.88f), LightMath.RoomIntensity * scale, false, 0f);
            // LAMPSHADOWS=0: the lamp without shadows; LAMPBIAS=depth,normal: its shadow bias (to tell a shadow artefact from a texture; URP ignores a point light's normal bias)
            foreach (var l in lamp.GetComponentsInChildren<Light>(true))
            {
                if (System.Environment.GetEnvironmentVariable("LAMPSHADOWS") == "0") l.shadows = LightShadows.None;
                if (System.Environment.GetEnvironmentVariable("LAMPCOOKIE") == "0") l.cookie = null; // (LAMPCOOKIE=0: the lamp without its cookie)
                var bias = (System.Environment.GetEnvironmentVariable("LAMPBIAS") ?? "").Split(',');
                if (bias.Length == 2 && float.TryParse(bias[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float db) && float.TryParse(bias[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float nb))
                {
                    l.shadowBias = db; l.shadowNormalBias = nb;
                    // (URP reads a light's own bias only when it does not follow the pipeline asset's)
                    var urp = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                    if (urp != null) urp.usePipelineSettings = false;
                }
                var data = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                // LAMPTIER=0|1|2: its shadow map low / medium / high; LAMPHARD=1: hard shadows (no soft filter)
                if (data != null && int.TryParse(System.Environment.GetEnvironmentVariable("LAMPTIER"), out int tier))
                {
                    var so = new SerializedObject(data);
                    so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = tier;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                if (System.Environment.GetEnvironmentVariable("LAMPHARD") == "1" && l.shadows != LightShadows.None) l.shadows = LightShadows.Hard;
                Debug.Log($"[LookDev] lamp light {l.name}: {l.type}, shadows {l.shadows}, bias {l.shadowBias} / {l.shadowNormalBias}, pipeline bias {(data != null && data.usePipelineSettings)}, tier {(data != null ? data.additionalLightsShadowResolutionTier : -9)}, near {l.shadowNearPlane}");
            }
            volume.sharedProfile = Grade(style);
            probe = Probe(root, new Vector3(0f, 1.4f, 0f), new Vector3(7f, 2.8f, 6f), true, style.Grade.Probes);
            return root;
        }

        /// <summary>The style's grade as the game puts it over the picture (VisualStyles.ApplyVolume): the tone curve, exposure, colours, bloom, screen reflections.</summary>
        internal static VolumeProfile Grade(VisualStyle style)
        {
            var grade = style.Grade;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(grade.Tonemap == StyleTonemap.Aces ? TonemappingMode.ACES : grade.Tonemap == StyleTonemap.AgX ? TonemappingMode.AgX : grade.Tonemap == StyleTonemap.Neutral ? TonemappingMode.Neutral : TonemappingMode.None);
            tonemap.agxContrast.Override(grade.AgxContrast);
            tonemap.agxMidGrey.Override(grade.AgxMidGrey);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.postExposure.Override(grade.Exposure);
            adjust.contrast.Override(grade.Contrast);
            adjust.saturation.Override(grade.Saturation);
            var toning = profile.Add<SplitToning>(true);
            toning.shadows.Override(grade.SplitShadows);
            toning.highlights.Override(grade.SplitHighlights);
            toning.balance.Override(grade.SplitBalance);
            profile.Add<WhiteBalance>(true).temperature.Override(grade.Temperature);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(grade.BloomIntensity);
            bloom.threshold.Override(grade.BloomThreshold);
            VisualStyles.Reflect(profile, grade.Reflections); // (the screen's reflections, as the game has them)
            return profile;
        }

        static ReflectionProbe Probe(GameObject root, Vector3 at, Vector3 size, bool box, float intensity)
        {
            var go = new GameObject("Probe");
            go.transform.SetParent(root.transform);
            go.transform.position = at;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 256;
            probe.hdr = true;
            probe.size = size;
            probe.boxProjection = box;
            probe.intensity = intensity;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = Grey(0.02f);
            probe.nearClipPlane = 0.05f;
            probe.farClipPlane = 60f;
            return probe;
        }

        // ------------------------------------------------------------------ pieces

        static Color Grey(float linear) => new Color(linear, linear, linear).gamma;

        static Material Paint(Color c, float smooth)
        {
            var m = new Material(Shader.Find(MaterialGloss.LitShader));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>A ball of the game's surface shader with no texture and no wear: only a colour, a smoothness, metal or not.</summary>
        static GameObject Ball(string name, Color colour, float smooth, float metal)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.localScale = Vector3.one * BallRadius * 2f;
            var m = new Material(Shader.Find(MaterialGloss.SurfaceShader));
            var flat = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Textures/Surfaces/flat/mask.png"); // (not metal, unoccluded, smoothness 1)
            if (flat == null) throw new FileNotFoundException("Assets/_Game/Art/Textures/Surfaces/flat/mask.png is missing (the balls would be metal): python Tools/Art/generate_surfaces.py flat");
            m.SetTexture("_MetallicGlossMap", flat);
            m.SetTexture("_OcclusionMap", flat);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            foreach (var wear in new[] { "_Smudges", "_Scratches", "_Stains", "_Streaks", "_EdgeWear", "_Corners", "_FloorDirt", "_Relief", "_Clouds", "_WallBand", "_Contact" })
                m.SetFloat(wear, 0f);
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>
        /// The piece's lit materials as copies (the assets are not touched) where something is asked of them: every one
        /// mirrors the studio (mirror), and the numbers of SET on those of Stealth/Surface.
        /// </summary>
        static void Copies(GameObject go, bool mirror, Dictionary<string, float> sets)
        {
            if (!mirror && sets.Count == 0) return;
            var copies = new Dictionary<Material, Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!MaterialGloss.Lit(m)) continue;
                    bool unmirrored = mirror && m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword);
                    bool numbers = sets.Count > 0 && m.shader.name == MaterialGloss.SurfaceShader;
                    if (!unmirrored && !numbers) continue;
                    if (!copies.TryGetValue(m, out var copy))
                    {
                        copies[m] = copy = new Material(m) { name = m.name };
                        if (unmirrored)
                        {
                            copy.DisableKeyword(MaterialGloss.NoMirrorKeyword);
                            if (copy.HasProperty(MaterialGloss.MirrorProperty)) copy.SetFloat(MaterialGloss.MirrorProperty, 1f);
                        }
                        if (numbers)
                            foreach (var (name, value) in sets)
                                if (copy.HasProperty(name)) copy.SetFloat(name, value);
                                else Debug.LogWarning($"[LookDev] SET: {m.name} has no {name}");
                    }
                    mats[i] = copy;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Its doors swung open and drawers pulled out, as a searching player leaves them (Storage.Pose's rule): what is
        /// seen of a piece only open — the inside, a door's edges and back.
        /// </summary>
        static void OpenUp(GameObject go)
        {
            var doors = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("BodyDoor")).ToList();
            var drawers = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("BodyDrawer")).ToList();
            // a part of another material that rides on a door or drawer (TrimDoor2) moves with it
            foreach (var t in go.GetComponentsInChildren<Transform>(true).ToList())
                foreach (var part in doors.Concat(drawers))
                {
                    string what = part.name.StartsWith("BodyDoor") ? "Door" : "Drawer";
                    if (t != part && !t.IsChildOf(part) && Items.StorageMath.Follows(t.name, what, out int k) && part.name == "Body" + what + k)
                        t.SetParent(part, true);
                }
            Bounds Of(Transform t)
            {
                var rs = t.GetComponentsInChildren<Renderer>(true);
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            var right = go.transform.right; var forward = go.transform.forward;
            var closed = doors.Select(Of).ToList();
            var rightHinged = Items.StorageMath.RightHinged(closed, right);
            for (int i = 0; i < doors.Count; i++)
            {
                var hinge = Items.StorageMath.Hinge(closed[i], right, forward, rightHinged[i]);
                var turn = Quaternion.AngleAxis((rightHinged[i] ? 1f : -1f) * Items.StorageMath.DoorAngle, go.transform.up);
                doors[i].SetPositionAndRotation(hinge + turn * (doors[i].position - hinge), turn * doors[i].rotation);
            }
            foreach (var d in drawers) d.position += forward * Items.StorageMath.DrawerTravel * 0.8f;
        }

        static Bounds Bounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        // ------------------------------------------------------------------ the materials' table

        /// <summary>
        /// The ranges (Docs/PbrAssetResearch.md): a non-metal's colour between 30 (50 by the strict rule) and 240 of 255 in
        /// sRGB, a metal's above 180; metal is 0 or 1. They are rules for every texel, so a material is flagged by the share
        /// of its texels outside them — a mean hides a map that is metal in part, and an atlas's black padding drags it down.
        /// </summary>
        const float DarkLimit = 30f, DarkStrict = 50f, BrightLimit = 240f, MetalDark = 180f, MetalLow = 0.1f, MetalHigh = 0.9f;
        /// <summary>The share of a map's texels out of a range that flags the material; of the strict dark rule — a quarter.</summary>
        const float FlagShare = 0.05f, StrictShare = 0.25f;

        static readonly Dictionary<string, Color32[]> s_Pixels = new();

        /// <summary>A texture's texels from its file (every seventh: no column is skipped), or null where there is no file.</summary>
        static Color32[] Texels(Texture texture)
        {
            string path = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            if (s_Pixels.TryGetValue(path, out var known)) return known;
            var file = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Color32[] texels = null;
            if (file.LoadImage(File.ReadAllBytes(path)))
            {
                var all = file.GetPixels32();
                texels = new Color32[(all.Length + 6) / 7];
                for (int k = 0, n = 0; k < all.Length; k += 7) texels[n++] = all[k];
            }
            Object.DestroyImmediate(file);
            return s_Pixels[path] = texels;
        }

        static float Srgb(Color linear) => Mathf.LinearToGammaSpace(0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b) * 255f;

        static string Table(Dictionary<Material, HashSet<string>> materials)
        {
            var sb = new StringBuilder();
            sb.Append("# Materials on the turntable\n\n");
            sb.Append("Colour: the albedo map's texels times the material's colour, averaged in linear light and shown in sRGB 0–255\n");
            sb.Append("(an atlas's black padding left out; before the wear and the baked maps darken it). Smoothness: the mask's alpha\n");
            sb.Append("times the material's, its mean and how far its texels spread round it (0: one value all over). Metal: the mask's\n");
            sb.Append("mean, or the material's own where more. A flag names the share of texels outside a range.\n\n");
            sb.Append("| Material | Shader | Colour (sRGB) | Brightness | Smoothness | ± | Metal | Mirrors | Flags | On |\n|---|---|---|---|---|---|---|---|---|---|\n");
            int flagged = 0;
            foreach (var (m, where) in materials.OrderBy(p => p.Key.name))
            {
                string shader = m.shader != null ? m.shader.name.Replace("Universal Render Pipeline/", "URP/") : "?";
                string on = string.Join(", ", where.OrderBy(s => s));
                if (!MaterialGloss.Lit(m))
                {
                    sb.Append($"| {m.name} | {shader} | | | | | | | | {on} |\n");
                    continue;
                }
                // the colour: texel by texel
                var tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").linear : Color.white;
                var albedo = Texels(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null) ?? new[] { new Color32(255, 255, 255, 255) };
                Vector3 sum = Vector3.zero;
                int count = 0, tooDark = 0, dark = 0, tooBright = 0;
                // (pure black is the padding between an atlas's islands — unless the whole map is black: then it is its colour)
                bool padded = albedo.Length > 1 && albedo.Any(c => c.r != 0 || c.g != 0 || c.b != 0);
                foreach (var c in albedo)
                {
                    if (padded && c.r == 0 && c.g == 0 && c.b == 0) continue;
                    var lin = new Color(c.r / 255f, c.g / 255f, c.b / 255f).linear * tint;
                    sum += new Vector3(lin.r, lin.g, lin.b);
                    float bright = Srgb(lin);
                    if (bright < DarkLimit) tooDark++;
                    if (bright < DarkStrict) dark++;
                    if (bright > BrightLimit) tooBright++;
                    count++;
                }
                count = Mathf.Max(1, count);
                var mean = new Color(sum.x / count, sum.y / count, sum.z / count);
                var srgb = mean.gamma * 255f;
                float brightness = Srgb(mean);
                // the mask: smoothness and its spread, metal and how much of it is neither metal nor not
                var (smooth, metal) = MaterialGloss.Of(m);
                bool surface = m.shader.name == MaterialGloss.SurfaceShader;
                var mask = (surface || m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) && m.HasProperty("_MetallicGlossMap") ? Texels(m.GetTexture("_MetallicGlossMap")) : null;
                float spread = 0f, between = metal > MetalLow && metal < MetalHigh ? 1f : 0f;
                if (mask != null && mask.Length > 0)
                {
                    float own = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 1f, ownMetal = surface && m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                    double s1 = 0, s2 = 0;
                    int mid = 0;
                    foreach (var c in mask)
                    {
                        float a = c.a / 255f * own;
                        s1 += a;
                        s2 += a * a;
                        float r = Mathf.Max(c.r / 255f, ownMetal);
                        if (r > MetalLow && r < MetalHigh) mid++;
                    }
                    double mu = s1 / mask.Length;
                    spread = Mathf.Sqrt(Mathf.Max(0f, (float)(s2 / mask.Length - mu * mu)));
                    between = (float)mid / mask.Length;
                }
                var flags = new List<string>();
                bool glows = m.IsKeywordEnabled("_EMISSION"); // (a screen, a lamp: its colour is what it gives off, not what it reflects)
                if (glows) flags.Add("glows: not judged");
                else
                {
                    if (between > FlagShare) flags.Add($"metal in between ({between:P0})");
                    if (metal >= MetalHigh && brightness < MetalDark) flags.Add("metal too dark");
                    if (metal <= MetalLow)
                    {
                        float tooDarkShare = (float)tooDark / count, darkShare = (float)dark / count, brightShare = (float)tooBright / count;
                        if (tooDarkShare > FlagShare) flags.Add($"too dark ({tooDarkShare:P0})");
                        else if (darkShare > StrictShare) flags.Add($"dark by the strict rule ({darkShare:P0})");
                        if (brightShare > FlagShare) flags.Add($"too bright ({brightShare:P0})");
                    }
                    if (flags.Count > 0) flagged++;
                }
                sb.Append($"| {m.name} | {shader} | {srgb.r:0}, {srgb.g:0}, {srgb.b:0} | {brightness:0} | {smooth:0.00} | {spread:0.00} | {metal:0.00} | {(m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword) ? "no" : "yes")} | {string.Join("; ", flags)} | {on} |\n");
            }
            sb.Append($"\n{materials.Count} materials, {flagged} flagged.\n");
            return sb.ToString();
        }

        static float Env(string name, float fallback) =>
            float.TryParse(System.Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

        /// <summary>For the command line (with graphics, without -quit: it leaves by itself).</summary>
        public static void Batch()
        {
            var steps = Steps();
            EditorApplication.update += () =>
            {
                try { if (!steps.MoveNext()) BatchExit.Quit(0); }
                catch (System.Exception e) { Debug.LogException(e); Restore(); BatchExit.Quit(1); }
            };
        }
    }
}
