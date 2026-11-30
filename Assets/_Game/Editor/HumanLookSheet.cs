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
            ("other form", p => With(p, "sex", 1f - HumanLookRules.Get(p, HumanLookRules.Sex))),
            ("full", p => With(With(With(p, "waist", 1f), "belly", 1f), "cheek", 1f)),
            ("lean", p => With(With(With(p, "waist", -1f), "belly", -1f), "cheek", -1f)),
            ("broad face", p => With(With(p, "face_w", 1f), "jaw_w", 1f)),
            ("long face", p => With(p, "face_len", 1f)),
            ("big nose", p => With(With(p, "nose_len", 1f), "nose_w", 1f)),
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
            foreach (bool close in new[] { false, true }) Shoot(stage, close, close ? "look_faces.png" : "look_sheet.png");
            Object.DestroyImmediate(stage.gameObject);
        }

        static void Shoot(HumanLookStage stage, bool close, string file)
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
                    stage.Frame(close);
                    stage.Aim();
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

        public static void Batch()
        {
            int code = 0;
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
