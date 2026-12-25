using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Level;
using Stealth.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of the pickup's cab as the seated players see it, for a look without the game (Tools/Blender/car.py
    /// interior()): the car prefab in an empty dark scene, inside lit by its own lamps as bright as the style shows them
    /// underground, with the sewer's ambient and haze and the style's grade over the picture, the camera at a sitter's eyes →
    /// Logs/carcab/NN_&lt;view&gt;.png. TAG=&lt;name&gt; prefixes the files (before / after).
    /// VAN=1 takes the minibus (Tools/Blender/van.py) instead, with views from outside lit by a sun; OPEN=1 opens its doors; REPORT=1 puts the drive's
    /// report on its screens (the pickup's before the windscreen). STAGES=1 (the van): instead, every upgrade at each of its
    /// levels → stage_&lt;upgrade&gt;_&lt;level&gt;_&lt;view&gt;.png, and the car with nothing and with everything bought.
    /// LAMPS=&lt;RRGGBB&gt;:&lt;share&gt; tries another colour and a share of the strength on the cab's lamps (ffc26b:0.5).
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
            /// <summary>A seat's view along the seat's own way (its space) instead of at a point of the car.</summary>
            public Vector3 Ahead;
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
            new() { Name = "couch_front", Seat = 2, Ahead = new Vector3(0f, -0.05f, 1f), Fov = 80f },
            new() { Name = "couch_back", Seat = 5, Ahead = new Vector3(0f, -0.05f, 1f), Fov = 80f },
            new() { Name = "from_rear", Seat = -1, From = new Vector3(0.05f, 2.15f, -3.35f), At = new Vector3(0f, 1.35f, 1.2f), Fov = 75f },
            new() { Name = "from_front", Seat = -1, From = new Vector3(0.05f, 2.15f, 0.75f), At = new Vector3(0f, 1.25f, -3.2f), Fov = 75f },
            new() { Name = "terminal", Seat = -1, From = new Vector3(-0.35f, 2.1f, -0.55f), At = new Vector3(0.95f, 1.5f, -0.85f), Fov = 60f },
            new() { Name = "bench_rack", Seat = -1, From = new Vector3(-0.3f, 2.1f, -1.6f), At = new Vector3(0.95f, 1.2f, -2.7f), Fov = 75f },
            new() { Name = "loot", Seat = -1, From = new Vector3(0.55f, 2.1f, -1.9f), At = new Vector3(-0.85f, 1.1f, -3.0f), Fov = 75f },
            new() { Name = "header", Seat = -1, From = new Vector3(0.05f, 2.1f, 0.1f), At = new Vector3(0f, 2.2f, 1.3f), Fov = 75f },
            new() { Name = "bonnet", Seat = -1, From = new Vector3(0.5f, 2.1f, 3.6f), At = new Vector3(0f, 0.85f, 2.35f), Fov = 45f, Outside = true },
            new() { Name = "front34", Seat = -1, From = new Vector3(-4.5f, 2.4f, 6.2f), At = new Vector3(0f, 1.0f, 0f), Fov = 44f, Outside = true },
            new() { Name = "slide_side", Seat = -1, From = new Vector3(7.5f, 1.4f, 0.4f), At = new Vector3(0f, 1.0f, 0f), Fov = 44f, Outside = true },
            new() { Name = "rear34", Seat = -1, From = new Vector3(4.2f, 2.6f, -6.6f), At = new Vector3(0f, 1.0f, -0.3f), Fov = 44f, Outside = true },
            new() { Name = "driver_side", Seat = -1, From = new Vector3(-7.5f, 1.4f, 0f), At = new Vector3(0f, 1.0f, 0f), Fov = 44f, Outside = true },
        };

        /// <summary>Linus with his pack, behind the van (the pack goes where he goes: asleep in the car he wears none). Before the views: they are made of it.</summary>
        static readonly Vector3 LinusAt = new(0f, 0f, -7f);

        /// <summary>Where each of the van's upgrades is seen (null: the whole car, with nothing and with everything bought).</summary>
        static readonly (CarUpgrade? upgrade, View view)[] StageViews =
        {
            (CarUpgrade.Engine, new() { Name = "bonnet", Seat = -1, From = new Vector3(0.55f, 2.05f, 3.65f), At = new Vector3(0f, 0.95f, 2.35f), Fov = 48f, Outside = true }),
            (CarUpgrade.Engine, new() { Name = "shredder", Seat = -1, From = new Vector3(0.35f, 2.05f, 3.05f), At = new Vector3(0.02f, 0.9f, 2.38f), Fov = 48f, Outside = true }),
            (CarUpgrade.Trunk, new() { Name = "crates", Seat = -1, From = new Vector3(-0.75f, 2.0f, -2.35f), At = new Vector3(0.75f, 1.45f, -3.1f), Fov = 70f }),
            (CarUpgrade.Kennel, new() { Name = "pack", Seat = -1, From = LinusAt + new Vector3(-1.5f, 1.35f, -1.6f), At = LinusAt + new Vector3(0f, 0.6f, 0f), Fov = 40f, Outside = true }),
            (CarUpgrade.Teleport, new() { Name = "glovebox", Seat = -1, From = new Vector3(0.15f, 1.75f, 0.35f), At = new Vector3(0.45f, 1.3f, 1.4f), Fov = 55f }),
            (CarUpgrade.Teleport, new() { Name = "over_windscreen", Seat = -1, From = new Vector3(0.05f, 2.1f, 0.1f), At = new Vector3(0f, 2.2f, 1.3f), Fov = 60f }),
            (CarUpgrade.Radio, new() { Name = "dash", Seat = -1, From = new Vector3(0.05f, 1.75f, 0.35f), At = new Vector3(-0.05f, 1.25f, 1.4f), Fov = 55f }),
            (CarUpgrade.Radio, new() { Name = "over_windscreen", Seat = -1, From = new Vector3(0.05f, 2.1f, 0.1f), At = new Vector3(0f, 2.2f, 1.3f), Fov = 60f }),
            (null, new() { Name = "from_rear", Seat = -1, From = new Vector3(0.05f, 2.15f, -3.35f), At = new Vector3(0f, 1.35f, 1.2f), Fov = 75f }),
            (null, new() { Name = "from_front", Seat = -1, From = new Vector3(0.05f, 2.15f, 0.75f), At = new Vector3(0f, 1.25f, -3.2f), Fov = 75f }),
        };

        [MenuItem("Stealth/Car Cab Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string tag = System.Environment.GetEnvironmentVariable("TAG");
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "carcab");
            Directory.CreateDirectory(dir);
            RenderSettings.ambientMode = AmbientMode.Flat;
            bool van = System.Environment.GetEnvironmentVariable("VAN") == "1";
            var views = van ? VanViews : Views;
            var prefab = AssetDatabase.LoadAssetAtPath<Car>($"Assets/_Game/Prefabs/Vehicles/{(van ? "Van" : "Car")}.prefab");
            var car = Object.Instantiate(prefab);
            car.ApplySides(GameConfig.Load().Run.Car);
            if (System.Environment.GetEnvironmentVariable("OPEN") == "1")
                foreach (var door in car.GetComponentsInChildren<CarOpening>(true)) door.Pose(1f);
            var reports = new System.Collections.Generic.List<UI.DriveReportView>();
            if (System.Environment.GetEnvironmentVariable("REPORT") == "1")
            {
                bool own = car.OwnScreens.Count > 0;
                for (int i = 0; i < (own ? car.OwnScreens.Count : 1); i++)
                {
                    var report = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UI.DriveReportView>($"Assets/_Game/Prefabs/UI/{(own ? "DriveScreen" : "DriveReport")}.prefab"));
                    report.Panel.SetActive(true);
                    if (own) report.PlaceOn(car.OwnScreens[i]);
                    else report.PlaceBefore(car);
                    reports.Add(report);
                }
            }
            bool stages = van && System.Environment.GetEnvironmentVariable("STAGES") == "1";
            var style = GameConfig.Load().Styles.Default;
            Lamps(car, style);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.02f;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            var volume = new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LookDev.Grade(style);
            RenderSettings.reflectionIntensity = 0f; // (as in the game: no sky to mirror)
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Player.PlayerAir.UndergroundFog;
            RenderSettings.fogColor = style.World.IndoorFog * 0.1f;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32); // (no MSAA of its own: the game's passes after the grade want the plain picture)
            cam.targetTexture = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            int taken = 0;
            bool outside = false;

            void Shoot(View v, string name)
            {
                sun.enabled = v.Outside;
                camData.renderPostProcessing = !v.Outside; // (outside is a look at the body in a cloudy day's plain light, not the game's)
                RenderSettings.fog = !v.Outside;
                RenderSettings.ambientLight = v.Outside ? new Color(0.33f, 0.35f, 0.38f) : style.World.Ambient * Player.PlayerAir.UndergroundAmbient;
                cam.backgroundColor = v.Outside ? new Color(0.03f, 0.03f, 0.035f) : RenderSettings.fogColor;
                var t = car.transform;
                var from = v.Seat >= 0 ? car.Seats[v.Seat].position + t.up * EyesOverSeat : t.TransformPoint(v.From);
                // (a seat's view looks ahead on that seat's own side: the target's x goes to the seat's side of the car)
                var at = v.Seat >= 0 ? t.TransformPoint(new Vector3(Mathf.Sign(t.InverseTransformPoint(car.Seats[v.Seat].position).x) * Mathf.Abs(v.At.x), v.At.y, v.At.z)) : t.TransformPoint(v.At);
                cam.transform.position = from;
                if (v.Ahead != Vector3.zero) cam.transform.rotation = Quaternion.LookRotation(car.SeatRotation(v.Seat) * v.Ahead, t.up);
                else cam.transform.LookAt(at, t.up);
                cam.fieldOfView = v.Fov;
                if (taken++ == 0 || v.Outside != outside) cam.Render(); // (the first frame in either light lacks the materials whose shader is not compiled yet)
                outside = v.Outside;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, (string.IsNullOrEmpty(tag) ? "" : tag + "_") + name + ".png"), tex.EncodeToPNG());
            }

            if (stages) Stages(car, Shoot);
            else for (int i = 0; i < views.Length; i++) Shoot(views[i], $"{i:00}_{views[i].Name}");
            Debug.Log($"[CarCab] {taken} pictures in {dir}");
            Object.DestroyImmediate(sun.gameObject);
            Object.DestroyImmediate(volume.sharedProfile);
            Object.DestroyImmediate(volume.gameObject);
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            foreach (var report in reports) Object.DestroyImmediate(report.gameObject);
            Object.DestroyImmediate(car.gameObject);
        }

        /// <summary>
        /// The car's lamps as bright as the game shows them underground: outside play nothing scales them (LightSource.Show), and
        /// the style's lamps down there are several times what the prefab says — pictures without it were judged far too dim.
        /// </summary>
        static void Lamps(Car car, VisualStyle style)
        {
            float scale = style.World.LightScale * style.World.UndergroundLights;
            var trial = (System.Environment.GetEnvironmentVariable("LAMPS") ?? "").Split(':');
            bool other = ColorUtility.TryParseHtmlString("#" + trial[0], out var color) && trial[0].Length == 6;
            if (!(trial.Length > 1 && float.TryParse(trial[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float share))) share = 1f;
            foreach (var source in car.GetComponentsInChildren<LightSource>(true))
            {
                var l = source.Light;
                l.intensity *= scale;
                if (!other || car.Headlights.Contains(l)) continue;
                l.color = color;
                l.intensity *= share;
            }
        }

        /// <summary>Every upgrade at each of its levels, the others not bought; then the car with nothing and with everything.</summary>
        static void Stages(Car car, System.Action<View, string> shoot)
        {
            var look = car.GetComponent<CarUpgradeLook>();
            var all = new CarUpgrades();
            foreach (var upgrade in StageViews.Where(s => s.upgrade.HasValue).Select(s => s.upgrade.Value)) all.Set(upgrade, CarUpgrades.MaxLevel(upgrade));
            var doors = car.GetComponentsInChildren<CarOpening>(true);
            var linus = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Vehicles/StorageBot.prefab"), LinusAt, Quaternion.identity);
            var pack = linus.GetComponentInChildren<Game.RaccoonPack>(true);
            foreach (var (upgrade, view) in StageViews)
            {
                foreach (var door in doors) door.Pose(upgrade == CarUpgrade.Engine ? 1f : 0f);
                linus.SetActive(upgrade == CarUpgrade.Kennel);
                if (upgrade is not { } u)
                {
                    look.Show(null, true);
                    shoot(view, $"stage_nothing_{view.Name}");
                    look.Show(all, true);
                    shoot(view, $"stage_everything_{view.Name}");
                    continue;
                }
                for (int level = 0; level <= CarUpgrades.MaxLevel(u); level++)
                {
                    var levels = new CarUpgrades();
                    levels.Set(u, level);
                    look.Show(levels, u != CarUpgrade.Kennel);
                    var grid = CarUpgrades.StashSize(level, null);
                    if (u == CarUpgrade.Kennel) pack.Show(level, grid.x, grid.y, System.Array.Empty<Player.InventoryEntry>());
                    shoot(view, $"stage_{u.ToString().ToLowerInvariant()}_{level}_{view.Name}");
                }
            }
            Object.DestroyImmediate(linus);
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
