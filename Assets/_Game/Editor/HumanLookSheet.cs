using System.Linq;
using System.IO;
using Stealth.Player;
using Stealth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of the character editor's stage (UI/LookStage) without the game: every department's person under a row of
    /// looks — as made, the other form, each slider at its ends, a random one — → Logs/look/look_sheet.png and look_faces.png (a row per
    /// department). Menu Stealth → Human Look Pictures, or batch: <c>-executeMethod Stealth.EditorTools.HumanLookSheet.Batch</c>.
    /// </summary>
    public static class HumanLookSheet
    {
        const int Tile = 300;
        static readonly System.Reflection.MethodInfo s_LateUpdate =
            typeof(HumanRig).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

        static HumanLook With(HumanLook look, string param, float value) => HumanLookRules.Set(look, HumanLookRules.Index(param), value);

        static HumanLook Dice(int seed)
        {
            var rng = new System.Random(seed);
            return HumanLookRules.Random(() => (float)rng.NextDouble());
        }

        // each column a look made from the department's preset (the row's person)
        static readonly (string name, System.Func<HumanLook, HumanLook> look)[] Looks =
        {
            ("preset", p => p),
            ("other form", p => HumanFaces.Make(p, !HumanFaces.IsWoman(p))),
            ("full", p => With(With(With(p, "waist", 1f), "belly", 1f), "cheek", 1f)),
            ("lean", p => With(With(With(p, "waist", -1f), "belly", -1f), "cheek", -1f)),
            ("broad face", p => With(With(p, "face_w", 1f), "jaw_w", 1f)),
            ("long face", p => With(p, "face_len", 1f)),
            ("big nose", p => With(With(p, "nose_len", 1f), "nose_w", 1f)),
            ("narrow eyes", p => With(With(With(p, "eye_open", -1f), "lid", 1f), "eye_tilt", -1f)),
            ("wide eyes", p => With(With(With(With(p, "eye_open", 1f), "lid", 0f), "eye_tilt", 1f), "eye_size", 1f)),
            ("dice 1", p => Dice(1)), ("dice 2", p => Dice(2)), ("dice 3", p => Dice(3)), ("dice 4", p => Dice(4)), ("dice 5", p => Dice(5)),
        };

        [MenuItem("Stealth/Human Look Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.44f);
            var prefab = AssetDatabase.LoadAssetAtPath<HumanLookStage>("Assets/_Game/Prefabs/UI/LookStage.prefab");
            var stage = Object.Instantiate(prefab);
            Shoot(stage, 0, "look_sheet.png");
            Shoot(stage, 1, "look_faces.png");
            Shoot(stage, 2, "look_eyes.png");
            Object.DestroyImmediate(stage.gameObject);
        }

        /// <summary>A sheet: frame 0 the whole person, 1 the face, 2 the eyes alone.</summary>
        static void Shoot(HumanLookStage stage, int frame, string file)
        {
            var rt = stage.Camera.targetTexture;
            var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            int th = Tile * rt.height / rt.width;
            var sheet = new Texture2D(Tile * Looks.Length, th * PlayerLooks.Slots, TextureFormat.RGB24, false);
            for (int d = 0; d < PlayerLooks.Slots; d++)
            {
                var dept = (Department)d;
                for (int i = 0; i < Looks.Length; i++)
                {
                    stage.Show((Department)((d + 1) % PlayerLooks.Slots), default);     // (a new rig for every picture, see RenderHair)
                    stage.Show(dept, default);
                    var look = Looks[i].look(stage.Preset);
                    stage.Show(dept, look);
                    var rig = stage.Spot.GetComponentInChildren<HumanRig>();
                    // (in edit mode a skin is posed once per editor frame: without this every picture showed the look before it)
                    foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = true;
                    rig.Animator.Rebind();
                    for (int f = 0; f < 3; f++)
                    {
                        rig.Pose(0f, false, false, 0f);
                        rig.Animator.Update(0.05f);
                        s_LateUpdate?.Invoke(rig, null);               // (the feet onto the floor, as in a frame of the game: no messages in edit mode)
                    }
                    stage.Frame(frame > 0);
                    stage.Aim();
                    if (frame == 2)
                    {
                        // the eyes: a narrow view a little above the face's middle
                        stage.Camera.fieldOfView = 3.6f;
                        stage.Camera.transform.position += Vector3.up * 0.035f;
                    }
                    stage.Camera.Render();
                    RenderTexture.active = rt;
                    shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    RenderTexture.active = null;
                    // into the sheet, scaled down (nearest of a 2.56x shrink is enough for a contact sheet)
                    for (int y = 0; y < th; y++)
                    for (int x = 0; x < Tile; x++)
                        sheet.SetPixel(i * Tile + x, (PlayerLooks.Slots - 1 - d) * th + y, shot.GetPixelBilinear((x + 0.5f) / Tile, (y + 0.5f) / th));
                }
            }
            sheet.Apply();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "look");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, file), sheet.EncodeToPNG());
            Debug.Log($"[LookSheet] {Looks.Length} looks x {PlayerLooks.Slots} people -> Logs/look/{file}");
        }

        /// <summary>
        /// The hair close up, as the game draws it (Stealth/Hair): for every department's person two strips in
        /// Logs/look — hair_&lt;department&gt;_styles.png (each hairstyle from the front) and hair_&lt;department&gt;_turn.png
        /// (the person's own hair from three quarters, the side and the back, then blond and grey from the front), and
        /// hair_backend_plain.png (every style on the base's own head). HAIR_BARE=1 — without the skin, the near half only;
        /// HAIR_TILE=4 — only that picture of every strip; HAIR_YAW=90 — every picture from that side.
        /// Batch: <c>-executeMethod Stealth.EditorTools.HumanLookSheet.HairBatch</c> (Tools/human_look.sh hair).
        /// </summary>
        [MenuItem("Stealth/Human Hair Pictures")]
        public static void RenderHair()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.44f);
            var prefab = AssetDatabase.LoadAssetAtPath<HumanLookStage>("Assets/_Game/Prefabs/UI/LookStage.prefab");
            var stage = Object.Instantiate(prefab);
            var old = stage.Camera.targetTexture;
            const int size = 640;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = old != null ? Mathf.Max(1, old.antiAliasing) : 1 };
            stage.Camera.targetTexture = rt;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "look");
            Directory.CreateDirectory(dir);
            for (int d = 0; d < PlayerLooks.Slots; d++)
            {
                var dept = (Department)d;
                stage.Show(dept, default);
                var preset = stage.Preset;
                var styles = new (HumanLook look, float yaw)[HumanLookRules.HairStyles.Length];
                for (int i = 0; i < styles.Length; i++) { var l = preset; l.Hair = (byte)(i + 1); styles[i] = (l, 0f); }
                var blond = preset; blond.HairTone = 6;
                var grey = preset; grey.HairTone = 7;
                var turn = new (HumanLook look, float yaw)[] { (preset, 40f), (preset, 90f), (preset, 180f), (blond, 0f), (grey, 20f) };
                // the base's own head (every slider at rest) under each style: is a flaw the cards' or a shape's?
                var plain = new (HumanLook look, float yaw)[HumanLookRules.HairStyles.Length];
                for (int i = 0; i < plain.Length; i++) plain[i] = (new HumanLook { Custom = true, Hair = (byte)(i + 1), Brow = preset.Brow, HairTone = 3 }, i % 2 == 0 ? 0f : 35f);
                foreach (var (name, shots) in d == 0 ? new[] { ("styles", styles), ("turn", turn), ("plain", plain) } : new[] { ("styles", styles), ("turn", turn) })
                {
                    int across = Mathf.Min(8, shots.Length), down = (shots.Length + across - 1) / across;
                    var sheet = new Texture2D(size * across, size * down, TextureFormat.RGB24, false);
                    for (int i = 0; i < shots.Length; i++)
                    {
                        if (int.TryParse(System.Environment.GetEnvironmentVariable("HAIR_TILE"), out int onlyTile) && i != onlyTile) continue;   // (HAIR_TILE=4: only this picture of every strip)
                        float yaw = float.TryParse(System.Environment.GetEnvironmentVariable("HAIR_YAW"), out float y) ? y : shots[i].yaw;   // (HAIR_YAW=90: every picture from this side)
                        var rig = Head(stage, dept, shots[i].look, yaw);
                        // HAIR_BARE=1: without the skin — is the hair there, under it?
                        bool bare = System.Environment.GetEnvironmentVariable("HAIR_BARE") == "1";
                        foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            if (WardrobeRules.PartOf(r.gameObject.name) == "AccentHead") r.forceRenderingOff = bare;
                        float far = stage.Camera.farClipPlane;
                        if (bare) stage.Camera.farClipPlane = Vector3.Distance(stage.Camera.transform.position, rig.HeadBone.position) - 0.02f;   // (the near half only: not the back of the head seen from inside)
                        stage.Camera.Render();
                        stage.Camera.farClipPlane = far;
                        RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, size, size), i % across * size, (down - 1 - i / across) * size);
                        RenderTexture.active = null;
                    }
                    stage.Spot.localRotation = Quaternion.identity;
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"hair_{dept.ToString().ToLowerInvariant()}_{name}.png"), sheet.EncodeToPNG());
                }
            }
            stage.Camera.targetTexture = old;
            Object.DestroyImmediate(stage.gameObject);
            Object.DestroyImmediate(rt);
            Debug.Log("[LookSheet] hair -> Logs/look/hair_<department>_styles.png, _turn.png");
        }

        /// <summary>A new person on the stage, posed, turned by <paramref name="yaw"/>, the camera on the head alone.</summary>
        internal static HumanRig Head(HumanLookStage stage, Department dept, HumanLook look, float yaw)
        {
            // a new rig for every picture: a hairstyle swapped on a rig already drawn in this editor frame is
            // drawn with part of its cards missing (a bald forehead that the game does not have)
            stage.Show((Department)(((int)dept + 1) % PlayerLooks.Slots), default);
            stage.Show(dept, look);
            var rig = stage.Spot.GetComponentInChildren<HumanRig>();
            foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = true;
            rig.Animator.Rebind();
            for (int f = 0; f < 3; f++)
            {
                rig.Pose(0f, false, false, 0f);
                rig.Animator.Update(0.05f);
                s_LateUpdate?.Invoke(rig, null);
            }
            stage.Spot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            stage.Frame(true);
            stage.Aim();
            stage.Camera.fieldOfView = 6.2f;
            return rig;
        }

        /// <summary>
        /// The ready faces (<see cref="HumanFaces"/>), each with its own hairstyle: Logs/look/faces_men.png, faces_women.png. Four rows: the
        /// front, three quarters, three quarters under one ceiling lamp in a dark room, and as small as the game shows a head five metres
        /// away (its pixels enlarged): whether the hair holds together there.
        /// Batch: <c>-executeMethod Stealth.EditorTools.HumanLookSheet.FacesBatch</c> (Tools/human_look.sh faces).
        /// </summary>
        [MenuItem("Stealth/Human Face Pictures")]
        public static void RenderFaces()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            Color room = new(0.42f, 0.42f, 0.44f), dark = new(0.06f, 0.06f, 0.065f);
            var stage = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HumanLookStage>("Assets/_Game/Prefabs/UI/LookStage.prefab"));
            var own = stage.GetComponentsInChildren<Light>();
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.position = new Vector3(0.5f, 2.7f, 0.7f);
            (lamp.type, lamp.range, lamp.intensity, lamp.color, lamp.shadows) = (LightType.Point, 7f, 5f, new Color(1f, 0.93f, 0.82f), LightShadows.Soft);
            var old = stage.Camera.targetTexture;
            const int size = 480, small = 48;                                 // (a head five metres off at 1080 lines is ~35 pixels high)
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = old != null ? Mathf.Max(1, old.antiAliasing) : 1 };
            stage.Camera.targetTexture = rt;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "look");
            Directory.CreateDirectory(dir);
            var far = new Texture2D(small, small, TextureFormat.RGB24, false);
            foreach (bool woman in new[] { false, true })
            {
                var faces = HumanFaces.Of(woman);
                var sheet = new Texture2D(size * faces.Count, size * 4, TextureFormat.RGB24, false);
                for (int i = 0; i < faces.Count; i++)
                for (int row = 0; row < 4; row++)
                {
                    var look = HumanFaces.Make(new HumanLook { Custom = true }, woman);
                    look = HumanFaces.Put(look, faces[i]);
                    (look.Hair, look.HairTone, look.EyeTone) = (faces[i].Hair, (byte)(1 + i % HumanLookRules.HairColours.Length), (byte)(1 + i % HumanLookRules.EyeColours.Length));
                    look = HumanLookRules.Set(look, HumanLookRules.Skin, faces.Count > 1 ? 2f * i / (faces.Count - 1) - 1f : 0f);      // (the tones from end to end along the row)
                    bool night = row == 2;
                    foreach (var light in own) light.enabled = !night;
                    lamp.enabled = night;
                    RenderSettings.ambientLight = night ? dark : room;
                    Head(stage, (Department)(i % PlayerLooks.Slots), look, row == 0 ? 0f : 38f);
                    if (row == 3) stage.Camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(3.1f * Mathf.Deg2Rad) * size / small);
                    stage.Camera.Render();
                    RenderTexture.active = rt;
                    int x = i * size, y = (3 - row) * size;
                    if (row < 3) sheet.ReadPixels(new Rect(0, 0, size, size), x, y);
                    else
                    {
                        far.ReadPixels(new Rect((size - small) / 2, (size - small) / 2, small, small), 0, 0);
                        for (int v = 0; v < size; v++)
                        for (int u = 0; u < size; u++)
                            sheet.SetPixel(x + u, y + v, far.GetPixel(u * small / size, v * small / size));
                    }
                    RenderTexture.active = null;
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(dir, woman ? "faces_women.png" : "faces_men.png"), sheet.EncodeToPNG());
            }
            stage.Camera.targetTexture = old;
            Object.DestroyImmediate(stage.gameObject);
            Object.DestroyImmediate(lamp.gameObject);
            Object.DestroyImmediate(rt);
            Debug.Log("[LookSheet] the ready faces -> Logs/look/faces_men.png, faces_women.png");
        }

        public static void FacesBatch()
        {
            int code = 0;
            try { RenderFaces(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }

        public static void HairBatch()
        {
            int code = 0;
            try { RenderHair(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }

        public static void Batch()
        {
            int code = 0;
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }
    }
}
