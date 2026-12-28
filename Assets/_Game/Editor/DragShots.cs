using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A knocked-out person dragged by an ankle (Player.DragRules, HumanRig.Captive.DragBy, RobotAnimator.HoldAnkle), without the
    /// game: each carrier robot walks off from a lying body, round a corner and past a wall's end, and the drag is run
    /// frame by frame as the game runs it. A picture a robot → Logs/drag/&lt;robot&gt;.png: a column a moment (taken hold
    /// of, on the straight, in the turn, after it), rows: from the side, from behind, from above. Menu Stealth → Drag
    /// Pictures, or Tools/drag_shots.sh (ONLY=guard,nurse, WHO=backend, TILE=480).
    /// </summary>
    public static class DragShots
    {
        static readonly string[] Robots = { "Guard", "Gunner", "Maniac", "Nurse" };
        const float Step = 1f / 30f;

        [MenuItem("Stealth/Drag Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var style = styles.Default;
            string Env(string n, string or) => string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable(n)) ? or : System.Environment.GetEnvironmentVariable(n);
            string who = Env("WHO", "backend");
            var only = Env("ONLY", "").ToLowerInvariant().Split(',').Where(s => s.Length > 0).ToArray();
            int tile = int.Parse(Env("TILE", "480"));

            foreach (var l in new[] { (1.2f, new Vector3(50f, 150f, 0f)), (0.6f, new Vector3(20f, -40f, 0f)), (0.5f, new Vector3(30f, 0f, 0f)) })
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = l.Item1;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(l.Item2);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
            cam.fieldOfView = 34f;
            var rt = new RenderTexture(tile, tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(tile, tile, TextureFormat.RGB24, false);

            // a floor, and a wall whose end the body is dragged round (the robot turns right behind it)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(30f, 0.2f, 30f);
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(3f, 2.4f, 0.2f);
            wall.transform.position = new Vector3(2.35f, 1.2f, 3.6f);
            Physics.SyncTransforms();

            var humans = styles.PlayerHumans;
            var person = humans.FirstOrDefault(h => h != null && h.name.Replace("HumanRig_", "").ToLowerInvariant() == who);
            if (person == null) { Debug.LogError($"[Drag] no person '{who}'"); return; }
            var dept = (Department)System.Array.IndexOf(humans, person);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "drag");
            Directory.CreateDirectory(dir);

            // the moments, seconds after the robot takes hold
            float[] moments = { 0.35f, 1.6f, 2.55f, 4.2f };
            foreach (string name in Robots)
            {
                if (only.Length > 0 && !only.Contains(name.ToLowerInvariant())) continue;
                var robotGo = AttackShots.PlaceRobot(name);
                SurfaceSheet.Dress(robotGo, styles, style, null, true);
                foreach (var line in robotGo.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
                var robot = robotGo.GetComponent<RobotController>();
                var arm = robotGo.GetComponent<RobotAnimator>();
                var takes = robotGo.GetComponentInChildren<RobotTakes>(true);
                arm.Setup();

                var go = Object.Instantiate(person);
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
                rig.Captive.DragStep = Step;
                // lying where it fell, its head towards the way the robot will go
                go.transform.SetPositionAndRotation(new Vector3(0.2f, 0f, 0.2f), Quaternion.Euler(0f, 160f, 0f));
                for (float t = 0f; t < 1.2f; t += Step)
                {
                    rig.Pose(0f, false, true, 0f);
                    rig.Animator.Update(Step);
                    rig.AfterAnimation(Step);
                }

                var strip = new Texture2D(tile * moments.Length, tile * 3, TextureFormat.RGB24, false);
                // the robot stood by the body; it walks off along +z, turns right past the wall's end and walks along +x
                var at = new Vector3(0.9f, 0f, 0.6f);
                float yaw = 0f, clock = 0f;
                float speed = robot.Traits.CarrySpeed;
                int shot = 0;
                while (shot < moments.Length)
                {
                    clock += Step;
                    if (at.z < 4.6f) at.z += speed * Step;
                    else
                    {
                        yaw = Mathf.MoveTowards(yaw, 90f, 240f * Step);
                        at += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (speed * Step);
                    }
                    robotGo.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                    Physics.SyncTransforms();
                    var grip = arm.HoldAnkle(robot.Traits.DragGrip);
                    if (takes == null) arm.AnimateDragArm(Step);
                    else
                    {
                        // (its arm goes over its walk, a frame at a time)
                        arm.Tick(Step);
                        takes.Step(Step);
                    }
                    rig.Captive.DragBy(grip, robotGo.transform);
                    rig.Pose(0f, false, true, 0f);
                    rig.Animator.Update(Step);
                    rig.AfterAnimation(Step);
                    if (clock < moments[shot]) continue;

                    var hips = rig.Hips.position;
                    var centre = Vector3.Lerp(hips, at + Vector3.up * 1f, 0.5f);
                    centre.y = 0.8f;
                    var fwd = robotGo.transform.forward;
                    var right = robotGo.transform.right;
                    for (int view = 0; view < 3; view++)
                    {
                        var from = view == 0 ? -right * 4.6f + Vector3.up * 1.2f - fwd * 0.8f
                            : view == 1 ? -fwd * 4.4f + Vector3.up * 1.6f - right * 1.6f
                            : Vector3.up * 6.2f - fwd * 0.01f;
                        cam.transform.position = centre + from;
                        cam.transform.rotation = Quaternion.LookRotation(centre - cam.transform.position, view == 2 ? fwd : Vector3.up);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        strip.SetPixels(shot * tile, (2 - view) * tile, tile, tile, tex.GetPixels());
                    }
                    Debug.Log($"[Drag] {name} t={clock:0.00}: hand {grip:0.00}, hips {hips:0.00}, ankle {rig.FootR.position:0.00}, off the hand {(rig.FootR.position - grip).magnitude * 100f:0} cm");
                    shot++;
                }
                strip.Apply();
                File.WriteAllBytes(Path.Combine(dir, name.ToLowerInvariant() + ".png"), strip.EncodeToPNG());
                Object.DestroyImmediate(strip);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(robotGo);
            }
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
