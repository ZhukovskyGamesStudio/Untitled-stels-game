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
    /// The drone's net from the tube to the floor (<see cref="ThrownNet"/>), without the game: thrown at a person, over them, torn
    /// at, torn off — <c>Logs/net/caught.png</c>; thrown past at a wall — <c>missed.png</c>. A column a moment, rows: from the
    /// side, from the front quarter, close. Menu Stealth → Net Pictures, or Tools/net_shots.sh (TILE=480).
    /// </summary>
    public static class NetShots
    {
        const float Step = 1f / 60f;

        [MenuItem("Stealth/Net Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            string env = System.Environment.GetEnvironmentVariable("TILE");
            int tile = string.IsNullOrEmpty(env) ? 480 : int.Parse(env);
            foreach (var l in new[] { (1.4f, new Vector3(50f, 150f, 0f)), (0.5f, new Vector3(20f, -40f, 0f)) })
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = l.Item1;
                light.shadows = l.Item1 > 1f ? LightShadows.Soft : LightShadows.None;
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
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(40f, 0.2f, 40f);
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(8f, 2.8f, 0.2f);
            wall.transform.position = new Vector3(0f, 1.4f, 4.6f);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "net");
            Directory.CreateDirectory(dir);

            foreach (bool missed in new[] { false, true })
            {
                wall.SetActive(missed);
                Physics.SyncTransforms();
                var drone = AttackShots.PlaceRobot("Drone");
                SurfaceSheet.Dress(drone, styles, styles.Default, null, true);
                foreach (var line in drone.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
                var robot = drone.GetComponent<RobotController>();
                var anim = drone.GetComponent<RobotAnimator>();
                drone.transform.position = Vector3.up * robot.Traits.HoverHeight;
                anim.Setup();
                for (int i = 0; i < 60; i++) anim.Tick(Step);

                var person = Object.Instantiate(styles.PlayerHumans[0]);
                var rig = person.GetComponent<HumanRig>();
                if (person.TryGetComponent<HumanWardrobe>(out var wardrobe)) wardrobe.Dress(styles.OutfitFor(0), styles.Wardrobe);
                rig.ApplyLook(rig.PresetLook);
                PlayerPaint.Paint(person.transform, 0, 0);
                foreach (var skin in person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.updateWhenOffscreen = true;
                    skin.forceMatrixRecalculationPerRender = true;
                }
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                var feet = new Vector3(missed ? 1.6f : 0f, 0f, 3.2f);
                person.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, 160f, 0f));

                float windup = robot.Traits.Windup;
                var aim = new Vector3(0f, 1.1f, 3.2f);
                ThrownNet net = null;
                float flight = 0f, clock = 0f, lands = 99f;
                anim.Telegraph(AttackKind.Net, windup, false, StaffBlow.None);
                // seconds after the throw: on the way, over them, torn at, torn off
                float[] moments = missed ? new[] { 0.06f, 0.16f, 0.3f, 0.45f, 0.7f, 3f } : new[] { 0.03f, 0.1f, 0.18f, 0.32f, 0.5f, 0.75f, 2.5f, 4f, 4.75f, 5.1f, 7f };
                const float struggles = 3f, tears = 4.5f;
                cam.Render(); // (the first frame of a new material is drawn wrong)
                var strip = new Texture2D(tile * moments.Length, tile * 3, TextureFormat.RGB24, false);
                bool caught = false, torn = false;
                for (int shot = 0; shot < moments.Length; shot++)
                {
                    while (clock < windup + moments[shot])
                    {
                        clock += Step;
                        float t = clock - windup;
                        anim.Tick(Step);
                        if (net == null && t >= 0f)
                        {
                            var prefab = drone.GetComponentInChildren<DroneBody>().NetPrefab;
                            net = ThrownNet.Make(prefab);
                            flight = NetThrow.Flight(robot.Muzzle.position, aim);
                            net.Throw(robot.Muzzle.position, aim);
                            drone.GetComponentInChildren<DroneBody>().RolledNet.SetActive(false);
                            lands = t + flight;
                        }
                        bool pulls = !missed && t > struggles && t < tears;
                        rig.m_Struggle = Mathf.MoveTowards(rig.m_Struggle, pulls ? 1f : 0f, Step * 4f);
                        rig.Pose(0f, false, false, 0f);
                        rig.Animator.Update(Step);
                        rig.AfterAnimation(Step);
                        if (net == null) continue;
                        if (!missed && !caught && t >= lands) { caught = true; net.Sheet.Catch(); }
                        if (!torn && caught && t > tears) { torn = true; net.Sheet.Tear(person.transform.forward); }
                        net.Tick(Step, caught && t < tears + 0.9f ? rig : null, feet, PlayerController.StandHeight, pulls);
                    }
                    for (int view = 0; view < 3; view++)
                    {
                        var centre = view == 2 ? feet + Vector3.up * 1f : new Vector3(0f, 1.3f, 1.6f);
                        if (view == 2 && missed) centre = new Vector3(0f, 0.6f, 3.4f);
                        var from = view == 0 ? new Vector3(-7.6f, 0.6f, 0f) : view == 1 ? new Vector3(4.2f, 1.8f, missed ? -5f : 5f) : new Vector3(-1.6f, 0.7f, -3.2f);
                        cam.transform.position = centre + from;
                        cam.transform.rotation = Quaternion.LookRotation(-from, Vector3.up);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        strip.SetPixels(shot * tile, (2 - view) * tile, tile, tile, tex.GetPixels());
                    }
                }
                strip.Apply();
                File.WriteAllBytes(Path.Combine(dir, missed ? "missed.png" : "caught.png"), strip.EncodeToPNG());
                Debug.Log($"[Net] {(missed ? "missed" : "caught")}: windup {windup:0.00} s, flight {flight:0.00} s, middle at the end {net.Sheet.At[NetPattern.Middle]:0.00}, resting {net.Sheet.Resting}");
                foreach (var o in new Object[] { strip, net.gameObject, person, drone }) Object.DestroyImmediate(o);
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
