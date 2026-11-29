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
    /// Pictures of the run's start screen without the game (<see cref="PickingRules"/>): the car and the four departments'
    /// humans where the start screen stands them, seen through its camera; the moment they run to the car, half-way; from
    /// above with the ways each runs to its door; everyone seated. → Logs/picking/*.png. Menu Stealth → Start Screen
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
            var config = Resources.Load<GameConfig>(GameConfig.ResourcePath);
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

            // 1. the start screen: the half-circle before the car, through its camera
            int n = bodies.Count;
            var spots = Enumerable.Range(0, n).Select(i => PickingRules.Spot(carAt, carTurn, i, n)).ToArray();
            for (int i = 0; i < n; i++) Pose(i, spots[i].at, spots[i].yaw, 0f, false);
            var (camAt, camTurn) = PickingRules.Camera(carAt, carTurn);
            cam.transform.SetPositionAndRotation(camAt, camTurn);
            cam.fieldOfView = PickingRules.Fov;
            Shot("01_picking");

            // the ways to the doors, walked the way the owners run them (PlayerController.BoardingInput), a 30th of a second at a time
            const float run = 6.2f, dt = 1f / 30f;
            var seatsLocal = PickingRules.SeatsOf(car);
            int SeatOf(int i) => PickingRules.SeatOf(i, n, seatsLocal);
            var ways = new List<List<Vector3>>();
            for (int i = 0; i < n; i++)
            {
                var door = car.ExitPoint(SeatOf(i));
                var p = spots[i].at;
                var way = new List<Vector3> { p };
                for (float t = 0f; t < 6f; t += dt)
                {
                    var flat = door - p;
                    flat.y = 0f;
                    if (flat.magnitude < PickingRules.DoorReach) break;
                    if (t < i * PickingRules.BoardingStagger) { way.Add(p); continue; }
                    var to = PickingRules.BoardingTarget(p, carAt, carTurn, door) - p;
                    to.y = 0f;
                    p += to.normalized * Mathf.Min(run * dt, to.magnitude);
                    way.Add(p);
                }
                ways.Add(way);
            }

            // 2. half-way to the car, still through the start screen's camera
            for (int i = 0; i < n; i++)
            {
                var way = ways[i];
                int k = Mathf.Min(way.Count - 1, Mathf.RoundToInt(0.45f / dt));
                var dir2 = way[Mathf.Min(way.Count - 1, k + 1)] - way[Mathf.Max(0, k - 1)];
                dir2.y = 0f;
                float yaw = dir2.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir2).eulerAngles.y : spots[i].yaw;
                Pose(i, way[k], yaw, 4.5f, false);
            }
            Shot("02_boarding");

            // 3. from above: the spots, the ways (lines) and where each ends, beside its door
            var lines = new List<GameObject>();
            var colors = new[] { Color.red, Color.green, Color.cyan, Color.yellow };
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Way" + i);
                var line = go.AddComponent<LineRenderer>();
                line.positionCount = ways[i].Count;
                line.SetPositions(ways[i].Select(v => v + Vector3.up * 0.05f).ToArray());
                line.widthMultiplier = 0.08f;
                line.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")) { color = colors[i] };
                lines.Add(go);
                var end = ways[i][ways[i].Count - 1];
                var dir3 = car.transform.position - end; // facing the car, by its door
                dir3.y = 0f;
                Pose(i, end, dir3.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir3).eulerAngles.y : car.transform.eulerAngles.y, 0f, false);
            }
            cam.transform.SetPositionAndRotation(carAt + carTurn * new Vector3(0f, 16f, 3.2f), carTurn * Quaternion.Euler(90f, 0f, 0f));
            cam.fieldOfView = 50f;
            Shot("03_from_above");
            foreach (var l in lines) Object.DestroyImmediate(l);

            // 4. everyone in: on the seats the order gives (the driver first), seen from before the car
            for (int i = 0; i < n; i++)
            {
                var seat = car.Seats[SeatOf(i)];
                Pose(i, seat.position - Vector3.up * PlayerController.SeatDrop, car.transform.eulerAngles.y, 0f, true);
            }
            cam.transform.SetPositionAndRotation(carAt + carTurn * new Vector3(2.6f, 3.2f, 7.5f), Quaternion.LookRotation(carAt + Vector3.up * 0.8f - (carAt + carTurn * new Vector3(2.6f, 3.2f, 7.5f))));
            Shot("04_seated");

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
