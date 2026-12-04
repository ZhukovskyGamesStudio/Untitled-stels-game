using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of the camp's start screen without the game (<see cref="PickingRules"/>): the car and the four departments'
    /// humans on their spots, seen through its camera; from above. → Logs/picking/*.png. Menu Stealth → Start Screen
    /// Pictures, or in batch (with graphics):
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.PickingSheet.Batch -logFile Logs/picking.log</c>.
    /// </summary>
    public static class PickingSheet
    {
        const int Width = 1280, Height = 720;

        [MenuItem("Stealth/Start Screen Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = GameConfig.Load();
            var humans = config.Styles.PlayerHumans.Where(h => h != null).Take(4).ToArray();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "picking");
            Directory.CreateDirectory(dir);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 4f;
            // a tunnel's width either side (the sewer's walkways at ±3.1 m): two low kerbs to judge the room by
            foreach (float side in new[] { -3.4f, 3.4f })
            {
                var kerb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                kerb.transform.position = new Vector3(side, 0.1f, 0f);
                kerb.transform.localScale = new Vector3(0.2f, 0.2f, 30f);
            }

            var carPrefab = AssetDatabase.LoadAssetAtPath<Vehicles.Car>("Assets/_Game/Prefabs/Vehicles/Car.prefab");
            var car = Object.Instantiate(carPrefab);
            car.ApplySides(config.Run.Car);
            foreach (var l in car.GetComponentsInChildren<Light>(true)) l.enabled = false;
            var carAt = car.transform.position;
            var carTurn = car.transform.rotation;

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            void Shot(string name)
            {
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }

            var bodies = new List<(GameObject go, HumanRig rig)>();
            for (int i = 0; i < humans.Length; i++)
            {
                var go = Object.Instantiate(humans[i]);
                var rig = go.GetComponent<HumanRig>();
                PlayerLooks.Paint(go.transform, i, (Department)i);
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                bodies.Add((go, rig));
            }
            void Pose(int i, Vector3 at, float yaw, float speed, bool sit)
            {
                var (go, rig) = bodies[i];
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                rig.Animator.Rebind();
                rig.Pose(speed, false, false, 0f, sit, BodyPose.None, 0f, false);
                rig.Settle();
                rig.Animator.SetFloat("Speed", speed);
                for (float t = 0f; t < 0.8f; t += 1f / 30f) rig.Animator.Update(1f / 30f);
            }

            // 1. the start screen: the spots before the car, through its camera
            int n = bodies.Count;
            var spots = Enumerable.Range(0, n).Select(i => PickingRules.Spot(carAt, carTurn, i, PickingRules.Spots)).ToArray();
            for (int i = 0; i < n; i++) Pose(i, spots[i].at, spots[i].yaw, 0f, false);
            var (camAt, camTurn) = PickingRules.Camera(carAt, carTurn);
            cam.transform.SetPositionAndRotation(camAt, camTurn);
            cam.fieldOfView = PickingRules.Fov;
            Shot("01_picking");

            // 2. from above: the spots before the car
            cam.transform.SetPositionAndRotation(carAt + carTurn * new Vector3(0f, 16f, 3.2f), carTurn * Quaternion.Euler(90f, 0f, 0f));
            cam.fieldOfView = 50f;
            Shot("02_from_above");

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log($"[Picking] pictures in {dir}");
        }

        /// <summary>Batch entry: the pictures, then quit.</summary>
        public static void Batch()
        {
            int code = 0;
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
