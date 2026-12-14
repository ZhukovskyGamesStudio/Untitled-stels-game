using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// An experiment in how the first-person frame is projected: a department's human in a corridor, holding a screwdriver,
    /// shot from its eyes through a cube of six views and unwrapped into a 16:9 frame by several lenses that share one
    /// scale at the frame's centre — the game's ordinary (rectilinear) camera, stereographic, equidistant — the view in
    /// the body's own eyes as the game has it (<see cref="HumanRig.EyesNow"/>). In the curved frames a pale line marks where
    /// the game's frame ends. (The curved lenses were tried and not taken: the walls bend, a hand at the waist stays out.) → Logs/projection/&lt;scene&gt;_&lt;variant&gt;.png. Menu Stealth → Human Projection
    /// Pictures, or in batch (Tools/human_projection.sh; WHO=backend).
    /// </summary>
    public static class HumanProjectionSheet
    {
        const int FacePixels = 1400, Width = 1280, Height = 720;
        /// <summary>A cube face's field, degrees: a little over 90 so the bilinear sample never runs off its face.</summary>
        const float FaceFov = 92f;
        const float VerticalFov = GameSettings.DefaultFov;

        enum Lens { Rectilinear, Stereographic, Equidistant }

        readonly struct Variant
        {
            public readonly string Name;
            public readonly Lens Lens;
            public Variant(string name, Lens lens) { Name = name; Lens = lens; }
        }

        static readonly Variant[] Variants =
        {
            new("a_rectilinear", Lens.Rectilinear),
            new("b_stereographic", Lens.Stereographic),
            new("c_equidistant", Lens.Equidistant),
        };

        readonly struct Shot
        {
            public readonly string Name;
            public readonly float Pitch, Yaw;
            public readonly Vector3 Anchor;
            public Shot(string name, float pitch, float yaw, Vector3 anchor) { Name = name; Pitch = pitch; Yaw = yaw; Anchor = anchor; }
        }

        /// <summary>Where a person holds a tool they are not using: lower than the game's anchor, near the waist's height.</summary>
        static readonly Vector3 LowCarry = new(0.17f, -0.36f, 0.3f);

        static readonly Shot[] Shots =
        {
            new("1_ahead", 0f, 0f, HeldGripRules.AnchorFromEyes),
            new("2_down45", 45f, 0f, HeldGripRules.AnchorFromEyes),
            new("3_lowcarry", 0f, 0f, LowCarry),
            new("4_doorway", 8f, 40f, HeldGripRules.AnchorFromEyes),
        };

        /// <summary>The six faces of the cube in the view's frame.</summary>
        static readonly Quaternion[] Faces =
        {
            Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(0f, 180f, 0f),
            Quaternion.Euler(0f, -90f, 0f), Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(90f, 0f, 0f),
        };

        [MenuItem("Stealth/Human Projection Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = GameConfig.Load();
            var humans = config.Styles.PlayerHumans;
            var styles = config.Styles;
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            var baked = AssetDatabase.LoadAssetAtPath<HeldGrips>(HeldGripBaker.Path);
            string who = System.Environment.GetEnvironmentVariable("WHO");
            if (string.IsNullOrEmpty(who)) who = "backend";
            int shape = System.Array.FindIndex(ItemCatalog.Shapes, s => s.Id == "screwdriver");
            var model = visuals.Models[shape];
            var anchorTurn = player.HeldThing.transform.parent.localRotation;
            var prefab = humans.First(h => h != null && h.name.Replace("HumanRig_", "").ToLowerInvariant() == who);
            var dept = (Department)System.Array.IndexOf(humans, prefab);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "projection");
            Directory.CreateDirectory(dir);

            Corridor();
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 60f;
            var rt = new RenderTexture(FacePixels, FacePixels, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.fieldOfView = FaceFov;
            var tex = new Texture2D(FacePixels, FacePixels, TextureFormat.RGBA32, false);
            // (the first render of a new scene lights the floor wrong: one thrown away)
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(30f, 0f, 0f));
            cam.Render();
            cam.Render();

            foreach (var shot in Shots)
            foreach (var variant in Variants)
            {
                // a new rig a picture (a rig drawn this editor frame keeps its first pose)
                var go = Object.Instantiate(prefab);
                var rig = go.GetComponent<HumanRig>();
                if (go.TryGetComponent<HumanWardrobe>(out var wardrobe)) wardrobe.Dress(styles.OutfitFor((int)dept), styles.Wardrobe);
                rig.ApplyLook(rig.PresetLook);
                PlayerPaint.Paint(go.transform, (int)dept, dept);
                foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.updateWhenOffscreen = true;
                    skin.forceMatrixRecalculationPerRender = true;
                }
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, shot.Yaw, 0f));

                // the body standing: its own eyes are where the view goes
                rig.Pose(0f, false, false, shot.Pitch, holding: true);
                rig.Settle();
                Run(rig, 27);
                var eyes = rig.EyesNow();
                var look = Quaternion.Euler(shot.Pitch, shot.Yaw, 0f);
                var head = new GameObject("Head").transform;
                head.SetPositionAndRotation(eyes, look);
                var anchor = new GameObject("Anchor").transform;
                anchor.SetParent(head, false);
                anchor.SetLocalPositionAndRotation(shot.Anchor, anchorTurn);
                rig.Eyes = head;
                rig.Grip = anchor;
                var thing = Object.Instantiate(model, anchor, false);
                PlayerHand.HeldLocal(shape, PlayerHand.ModelBounds(shape), out var p, out var q, out float s);
                thing.transform.localScale = Vector3.one * s;
                thing.transform.SetLocalPositionAndRotation(p, q);
                var held = baked != null ? baked.Of(shape) : null;
                if (held != null) thing.transform.SetLocalPositionAndRotation(held.Thing, held.ThingTurn);
                rig.Hold = held;
                rig.Pose(0f, false, false, shot.Pitch, holding: true);
                rig.Settle();
                Run(rig, 8);

                // the holder's own body: without its head
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == rig.OwnSkin) r.enabled = true;
                    // (and the brows' cards: from the body's own eyes they hang over the view)
                    else if (HumanMath.OnTheHead(r.name) || r.name.StartsWith("Brows") || r == rig.Skin) r.forceRenderingOff = true;
                }
                var faces = new Color32[Faces.Length][];
                for (int i = 0; i < Faces.Length; i++)
                {
                    cam.transform.SetPositionAndRotation(head.position, look * Faces[i]);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, FacePixels, FacePixels), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    faces[i] = tex.GetPixels32();
                }
                var frame = Unwrap(faces, variant.Lens);
                File.WriteAllBytes(Path.Combine(dir, $"{shot.Name}__{variant.Name}.png"), frame.EncodeToPNG());
                Object.DestroyImmediate(frame);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(head.gameObject);
            }
            Debug.Log($"[Projection] {Shots.Length * Variants.Length} pictures in {dir}");
        }

        static void Run(HumanRig rig, int frames)
        {
            for (int n = 0; n < frames; n++)
            {
                rig.Animator.Update(1f / 30f);
                rig.AfterAnimation(1f / 30f);
            }
        }

        /// <summary>
        /// The cube's six views as one 16:9 frame through a lens: every lens has the rectilinear frame's scale at the centre
        /// (a radius ρ in units of the frame's half-height is ρ = f·tan θ, 2f·tan(θ/2) or f·θ off the axis, f the game's).
        /// </summary>
        static Texture2D Unwrap(Color32[][] faces, Lens lens)
        {
            float f = 1f / Mathf.Tan(VerticalFov * 0.5f * Mathf.Deg2Rad);
            float aspect = Width / (float)Height, faceTan = Mathf.Tan(FaceFov * 0.5f * Mathf.Deg2Rad);
            var right = Faces.Select(qf => qf * Vector3.right).ToArray();
            var up = Faces.Select(qf => qf * Vector3.up).ToArray();
            var fwd = Faces.Select(qf => qf * Vector3.forward).ToArray();
            var pixels = new Color32[Width * Height];
            var inGame = new bool[Width * Height];
            for (int py = 0; py < Height; py++)
            for (int px = 0; px < Width; px++)
            {
                float x = ((px + 0.5f) / Width * 2f - 1f) * aspect, y = (py + 0.5f) / Height * 2f - 1f;
                float rho = Mathf.Sqrt(x * x + y * y);
                float theta = lens switch
                {
                    Lens.Rectilinear => Mathf.Atan(rho / f),
                    Lens.Stereographic => 2f * Mathf.Atan(rho / (2f * f)),
                    _ => rho / f,
                };
                float sin = Mathf.Sin(theta);
                var d = rho < 1e-6f ? Vector3.forward : new Vector3(sin * x / rho, sin * y / rho, Mathf.Cos(theta));
                int k = 0;
                float best = float.MinValue;
                for (int i = 0; i < 6; i++)
                {
                    float dot = Vector3.Dot(d, fwd[i]);
                    if (dot > best) { best = dot; k = i; }
                }
                float u = Vector3.Dot(d, right[k]) / best / faceTan, v = Vector3.Dot(d, up[k]) / best / faceTan;
                pixels[py * Width + px] = Sample(faces[k], (u + 1f) * 0.5f * FacePixels - 0.5f, (v + 1f) * 0.5f * FacePixels - 0.5f);
                // inside the game's own frame (its rectilinear frustum)?
                inGame[py * Width + px] = d.z > 0f && Mathf.Abs(d.x / d.z) * f <= aspect && Mathf.Abs(d.y / d.z) * f <= 1f;
            }
            if (lens != Lens.Rectilinear)
            {
                // the game's frame's edge as a pale line
                for (int py = 1; py < Height - 1; py++)
                for (int px = 1; px < Width - 1; px++)
                {
                    int i = py * Width + px;
                    if (!inGame[i]) continue;
                    if (inGame[i - 1] && inGame[i + 1] && inGame[i - Width] && inGame[i + Width]) continue;
                    pixels[i] = new Color32(255, 240, 120, 255);
                    pixels[i - 1] = pixels[i + 1] = pixels[i - Width] = pixels[i + Width] = new Color32(255, 240, 120, 255);
                }
            }
            var frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            frame.SetPixels32(pixels);
            frame.Apply();
            return frame;
        }

        static Color32 Sample(Color32[] face, float fx, float fy)
        {
            fx = Mathf.Clamp(fx, 0f, FacePixels - 1.001f);
            fy = Mathf.Clamp(fy, 0f, FacePixels - 1.001f);
            int x0 = (int)fx, y0 = (int)fy;
            float tx = fx - x0, ty = fy - y0;
            Color32 a = face[y0 * FacePixels + x0], b = face[y0 * FacePixels + x0 + 1];
            Color32 c = face[(y0 + 1) * FacePixels + x0], e = face[(y0 + 1) * FacePixels + x0 + 1];
            return Color32.Lerp(Color32.Lerp(a, b, tx), Color32.Lerp(c, e, tx), ty);
        }

        /// <summary>A corridor of the game's materials (2.2 m wide, 2.75 high) with doorways on both sides every 3 m and lamps over the middle.</summary>
        static void Corridor()
        {
            Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Materials/Environment/{name}.mat");
            var root = new GameObject("Corridor").transform;
            void Box(Vector3 at, Vector3 size, Material m, bool collide = false)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.transform.SetParent(root, false);
                b.transform.localPosition = at;
                b.transform.localScale = size;
                b.GetComponent<Renderer>().sharedMaterial = m;
                if (!collide) Object.DestroyImmediate(b.GetComponent<Collider>());
            }
            const float Half = 1.1f, Tall = 2.75f, From = -6f, To = 24f;
            float mid = (From + To) * 0.5f, len = To - From;
            Box(new Vector3(0f, -0.05f, mid), new Vector3(2f * Half, 0.1f, len), M("Floor"), collide: true);
            Box(new Vector3(0f, Tall + 0.05f, mid), new Vector3(2f * Half, 0.1f, len), M("Ceiling"));
            Box(new Vector3(0f, Tall * 0.5f, To), new Vector3(2f * Half, Tall, 0.1f), M("Wall"));
            Box(new Vector3(0f, Tall * 0.5f, From), new Vector3(2f * Half, Tall, 0.1f), M("Wall"));
            foreach (float side in new[] { -1f, 1f })
            {
                Box(new Vector3(side * (Half + 0.05f), Tall * 0.5f, mid), new Vector3(0.1f, Tall, len), M("Wall"));
                Box(new Vector3(side * (Half - 0.01f), 0.05f, mid), new Vector3(0.02f, 0.1f, len), M("DoorFrame"));
                for (float z = -4.5f; z < To - 1f; z += 3f)
                {
                    Box(new Vector3(side * (Half - 0.02f), 1.02f, z), new Vector3(0.04f, 2.04f, 0.86f), M("Door"));
                    Box(new Vector3(side * (Half - 0.03f), 1.05f, z - 0.47f), new Vector3(0.07f, 2.1f, 0.08f), M("DoorFrame"));
                    Box(new Vector3(side * (Half - 0.03f), 1.05f, z + 0.47f), new Vector3(0.07f, 2.1f, 0.08f), M("DoorFrame"));
                    Box(new Vector3(side * (Half - 0.03f), 2.14f, z), new Vector3(0.07f, 0.08f, 1.02f), M("DoorFrame"));
                }
            }
            for (float z = -3f; z < To - 1f; z += 3f)
            {
                Box(new Vector3(0f, Tall - 0.02f, z), new Vector3(0.3f, 0.04f, 1.2f), M("LampPanel"));
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = new Vector3(0f, Tall - 0.15f, z);
                lamp.type = LightType.Point;
                lamp.range = 6f;
                lamp.intensity = 2.5f;
                lamp.shadows = LightShadows.None;
            }
            var sun = new GameObject("Fill").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.5f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(60f, 30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.41f, 0.45f);
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
