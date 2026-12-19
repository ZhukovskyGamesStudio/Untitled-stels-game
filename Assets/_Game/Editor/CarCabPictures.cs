using System.IO;
using Stealth.Configs;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of the pickup's cab as the seated players see it, for a look without the game (Tools/Blender/car.py
    /// interior()): the car prefab in an empty dark scene lit by its own dome light and beams, a dim ambient as underground,
    /// the camera at a sitter's eyes → Logs/carcab/NN_&lt;view&gt;.png. TAG=&lt;name&gt; prefixes the files (before / after).
    /// VAN=1 takes the minibus (Tools/Blender/van.py) instead, with views from outside lit by a sun; OPEN=1 opens its doors; REPORT=1 puts the drive's
    /// report before the windscreen.
    /// Run from the menu Stealth → Car Cab Pictures, or in batch (with graphics, not -nographics):
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.CarCabPictures.Batch -logFile Logs/carcab.log</c>.
    /// </summary>
    public static class CarCabPictures
    {
        const int Width = 1280, Height = 800;

        /// <summary>A sitter's eyes over their seat point (metres, the car's up).</summary>
        const float EyesOverSeat = 0.68f;

        /// <summary>A view: from a seat's eyes (seat −1: a point in the car's space), where to look (the car's space), the lens.</summary>
        struct View
        {
            public string Name;
            public int Seat;
            public Vector3 From, At;
            public float Fov;
            public bool Outside;
        }

        static readonly View[] Views =
        {
            new() { Name = "driver", Seat = 0, At = new Vector3(0.40f, 1.05f, 0.72f), Fov = 70f },
            new() { Name = "passenger", Seat = 1, At = new Vector3(0f, 1.0f, 0.65f), Fov = 70f },
            new() { Name = "pedals", Seat = 0, At = new Vector3(0.42f, 0.72f, 0.58f), Fov = 70f },
            new() { Name = "centre", Seat = -1, From = new Vector3(-0.15f, 1.30f, 0.05f), At = new Vector3(0f, 0.98f, 0.55f), Fov = 60f },
            new() { Name = "door", Seat = -1, From = new Vector3(-0.1f, 1.35f, 0.3f), At = new Vector3(-0.85f, 0.95f, 0f), Fov = 75f },
            new() { Name = "roof", Seat = -1, From = new Vector3(-0.25f, 1.30f, 0f), At = new Vector3(0f, 1.72f, 0.35f), Fov = 80f },
            new() { Name = "from_bed", Seat = -1, From = new Vector3(0.3f, 1.75f, -1.1f), At = new Vector3(0f, 1.0f, 0.4f), Fov = 60f },
        };

        static readonly View[] VanViews =
        {
            new() { Name = "driver", Seat = 0, At = new Vector3(0.40f, 1.3f, 2.6f), Fov = 75f },
            new() { Name = "passenger", Seat = 1, At = new Vector3(0f, 1.3f, 2.6f), Fov = 75f },
            new() { Name = "cab_middle", Seat = 2, At = new Vector3(0f, 1.3f, 2.6f), Fov = 75f },
            new() { Name = "saloon_seat", Seat = 6, At = new Vector3(0.3f, 1.3f, 2.4f), Fov = 75f },
            new() { Name = "saloon", Seat = -1, From = new Vector3(0f, 1.68f, -2.5f), At = new Vector3(0f, 0.95f, 1.2f), Fov = 75f },
            new() { Name = "deck", Seat = -1, From = new Vector3(0.1f, 1.7f, -0.6f), At = new Vector3(0f, 0.75f, -2.2f), Fov = 75f },
            new() { Name = "bonnet", Seat = -1, From = new Vector3(0.5f, 2.1f, 3.6f), At = new Vector3(0f, 0.85f, 2.35f), Fov = 45f, Outside = true },
            new() { Name = "front34", Seat = -1, From = new Vector3(-4.5f, 2.4f, 6.2f), At = new Vector3(0f, 1.0f, 0f), Fov = 31f, Outside = true },
            new() { Name = "slide_side", Seat = -1, From = new Vector3(7.5f, 1.4f, 0.4f), At = new Vector3(0f, 1.0f, 0f), Fov = 31f, Outside = true },
            new() { Name = "rear34", Seat = -1, From = new Vector3(4.2f, 2.6f, -6.6f), At = new Vector3(0f, 1.0f, -0.3f), Fov = 31f, Outside = true },
            new() { Name = "driver_side", Seat = -1, From = new Vector3(-7.5f, 1.4f, 0f), At = new Vector3(0f, 1.0f, 0f), Fov = 31f, Outside = true },
        };

        [MenuItem("Stealth/Car Cab Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string tag = System.Environment.GetEnvironmentVariable("TAG");
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "carcab");
            Directory.CreateDirectory(dir);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            bool van = System.Environment.GetEnvironmentVariable("VAN") == "1";
            var views = van ? VanViews : Views;
            var prefab = AssetDatabase.LoadAssetAtPath<Vehicles.Car>($"Assets/_Game/Prefabs/Vehicles/{(van ? "Van" : "Car")}.prefab");
            var car = Object.Instantiate(prefab);
            car.ApplySides(GameConfig.Load().Run.Car);
            if (System.Environment.GetEnvironmentVariable("OPEN") == "1")
                foreach (var door in car.GetComponentsInChildren<Vehicles.CarOpening>(true)) door.Pose(1f);
            UI.DriveReportView report = null;
            if (System.Environment.GetEnvironmentVariable("REPORT") == "1")
            {
                report = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UI.DriveReportView>("Assets/_Game/Prefabs/UI/DriveReport.prefab"));
                report.Panel.SetActive(true);
                report.PlaceBefore(car);
            }
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.035f);
            cam.nearClipPlane = 0.02f;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                sun.enabled = v.Outside;
                RenderSettings.ambientLight = v.Outside ? new Color(0.33f, 0.35f, 0.38f) : new Color(0.07f, 0.075f, 0.08f); // (a cloudy day: the sides away from the sun are judged too)
                var t = car.transform;
                var from = v.Seat >= 0 ? car.Seats[v.Seat].position + t.up * EyesOverSeat : t.TransformPoint(v.From);
                // (a seat's view looks ahead on that seat's own side: the target's x goes to the seat's side of the car)
                var at = v.Seat >= 0 ? t.TransformPoint(new Vector3(Mathf.Sign(t.InverseTransformPoint(car.Seats[v.Seat].position).x) * Mathf.Abs(v.At.x), v.At.y, v.At.z)) : t.TransformPoint(v.At);
                cam.transform.position = from;
                cam.transform.LookAt(at, t.up);
                cam.fieldOfView = v.Fov;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                string name = string.IsNullOrEmpty(tag) ? $"{i:00}_{v.Name}.png" : $"{tag}_{i:00}_{v.Name}.png";
                File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
            }
            Debug.Log($"[CarCab] {views.Length} pictures in {dir}");
            Object.DestroyImmediate(sun.gameObject);
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            if (report != null) Object.DestroyImmediate(report.gameObject);
            Object.DestroyImmediate(car.gameObject);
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
