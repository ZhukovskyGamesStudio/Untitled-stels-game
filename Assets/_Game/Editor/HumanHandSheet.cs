using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Close-ups of the hand's shapes (<see cref="HandShape"/> put on the bones by <see cref="HumanRigFingers"/>): the right
    /// hand held out before the chest, palm down, in each preset shape — from above (its back), from the thumb's side and
    /// from below (its palm) → Logs/poses/_hands/&lt;who&gt;.png (a row a shape). Menu Stealth → Human Hand Shapes, or in
    /// batch with graphics: <c>Tools/human_hands.sh</c>.
    /// </summary>
    public static class HumanHandSheet
    {
        const int W = 420, H = 320;

        static readonly (string Name, HandShape Shape)[] Shapes =
        {
            ("relaxed", HandShape.Relaxed), ("point", HandShape.Point), ("flat", HandShape.Flat),
            ("pinch", HandShape.Pinch), ("hooked", HandShape.Hooked), ("fist", HandShape.Fist),
        };

        [MenuItem("Stealth/Human Hand Shapes")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var humans = styles.PlayerHumans;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poses", "_hands");
            Directory.CreateDirectory(dir);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.5f;
            fill.transform.rotation = Quaternion.Euler(-40f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.02f;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var sheet = new Texture2D(W * 3, H * Shapes.Length, TextureFormat.RGB24, false);
            cam.Render();
            var only = System.Environment.GetEnvironmentVariable("WHO");
            foreach (var prefab in humans.Where(h => h != null))
            {
                string who = prefab.name.Replace("HumanRig_", "").ToLowerInvariant();
                if (!string.IsNullOrEmpty(only) && who != only) continue;
                var dept = (Department)System.Array.IndexOf(humans, prefab);
                for (int row = 0; row < Shapes.Length; row++)
                {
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
                    rig.Pose(0f, false, false, 20f, holding: false);
                    rig.Settle();
                    rig.BindBones();
                    // the hand out before the chest, palm down, fingers ahead
                    rig.Fingers.Axes(false, out var along, out var palm);
                    var turn = HandContact.Turn(along, palm, Vector3.forward, Vector3.down);
                    var wrist = new Vector3(0.12f, 1.15f, 0.35f);
                    for (int n = 0; n < 40; n++)
                    {
                        rig.Animator.Update(1f / 30f);
                        rig.Reach.Want(false, wrist, turn, 0.05f, Shapes[row].Shape);
                        rig.AfterAnimation(1f / 30f);
                    }
                    var hand = rig.HandR;
                    Vector3 A = hand.TransformDirection(along), P = hand.TransformDirection(palm), T = Vector3.Cross(P, A);
                    var centre = hand.position + A * 0.07f - P * 0.01f;
                    (Vector3 from, Vector3 up)[] views = { (-P, A), (T, -P), (P, A) };
                    for (int col = 0; col < 3; col++)
                    {
                        cam.transform.position = centre + views[col].from * 0.36f;
                        cam.transform.LookAt(centre, views[col].up);
                        cam.Render();
                        RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, W, H), col * W, (Shapes.Length - 1 - row) * H);
                        RenderTexture.active = null;
                    }
                    Object.DestroyImmediate(go);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(dir, $"{who}.png"), sheet.EncodeToPNG());
            }
            Debug.Log($"[Hands] pictures in {dir}");
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
