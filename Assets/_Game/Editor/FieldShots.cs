using System.IO;
using System.Linq;
using System.Reflection;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What a robot or a camera senses as the player sees it (<see cref="FieldContours"/>) and the light it shines, without
    /// the game: each stands in a dark corridor with a side wall's corner and a doorway, seen from behind. Six pictures a
    /// robot → Logs/fields/&lt;robot&gt;_{base,beam,zone,both,litbase,lit}.png: neither, its light alone, its zone alone, both, both
    /// with the corridor's lamps on. Tools/field_check.py measures them: how much brighter the zone makes the picture and
    /// whether the light falls where the zone is. Menu Stealth → Field Pictures, or Tools/field_shots.sh (ONLY=worker,warden; DEVICES=1 — the traps and sensors).
    /// </summary>
    public static class FieldShots
    {
        static readonly string[] Robots = { "Worker", "Warden", "Guard", "Nurse", "Drone", "Repairman", "Gunner", "Driller", "Exterminator", "Maniac", "Salesman", "Mimic", "Thumper", "Listener", "Banshee", "SecurityCamera" };
        const int W = 1280, H = 800;

        [MenuItem("Stealth/Field Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var style = styles.Default;
            var only = (System.Environment.GetEnvironmentVariable("ONLY") ?? "").ToLowerInvariant().Split(',').Where(s => s.Length > 0).ToArray();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "fields");
            Directory.CreateDirectory(dir);

            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.reflectionIntensity = 0f;
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paint.SetColor("_BaseColor", new Color(0.72f, 0.7f, 0.66f));
            paint.SetFloat("_Smoothness", 0.1f);
            void Box(Vector3 min, Vector3 max)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.transform.position = (min + max) * 0.5f;
                g.transform.localScale = max - min;
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = paint;
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
            }
            // a corridor along Z with a corner on its left, a doorway on its right and an end wall 9 m ahead
            Box(new Vector3(-6f, -0.2f, -6f), new Vector3(6f, 0f, 12f));
            Box(new Vector3(-6f, 2.75f, -6f), new Vector3(6f, 2.95f, 12f));
            Box(new Vector3(-2.2f, 0f, -6f), new Vector3(-2f, 2.75f, 2.5f));
            Box(new Vector3(-6f, 0f, 2.5f), new Vector3(-2f, 2.75f, 2.7f));
            Box(new Vector3(-6f, 0f, 5.5f), new Vector3(-2f, 2.75f, 5.7f));
            Box(new Vector3(-2.2f, 0f, 5.5f), new Vector3(-2f, 2.75f, 12f));
            Box(new Vector3(2f, 0f, -6f), new Vector3(2.2f, 2.75f, 3.4f));
            Box(new Vector3(2f, 2.1f, 3.4f), new Vector3(2.2f, 2.75f, 4.5f));
            Box(new Vector3(2f, 0f, 4.5f), new Vector3(2.2f, 2.75f, 12f));
            Box(new Vector3(-6f, 0f, 9f), new Vector3(6f, 2.75f, 9.2f));
            Box(new Vector3(6f, 0f, -6f), new Vector3(6.2f, 2.75f, 12f));
            Box(new Vector3(-6.2f, 0f, -6f), new Vector3(-6f, 2.75f, 12f));
            Box(new Vector3(1.2f, 0f, 6.2f), new Vector3(2f, 0.9f, 7f)); // (a cupboard by the wall)

            var grade = style.Grade;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(grade.Tonemap == StyleTonemap.Aces ? TonemappingMode.ACES : grade.Tonemap == StyleTonemap.AgX ? TonemappingMode.AgX : TonemappingMode.Neutral);
            tonemap.agxContrast.Override(grade.AgxContrast);
            tonemap.agxMidGrey.Override(grade.AgxMidGrey);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.contrast.Override(grade.Contrast);
            var volume = new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 62f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var fields = new GameObject("Fields").AddComponent<FieldContours>();
            void Call(string method) => typeof(FieldContours).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fields, null);
            Call("OnEnable");

            if (System.Environment.GetEnvironmentVariable("DEVICES") == "1")
            {
                var bloom = profile.Add<Bloom>(true); // (a laser's core catches it)
                bloom.intensity.Override(grade.BloomIntensity);
                bloom.threshold.Override(grade.BloomThreshold);
                bloom.scatter.Override(grade.BloomScatter);
                bloom.tint.Override(grade.BloomTint);
                Devices(styles, style, Box, (shot, at, look, fov) =>
                {
                    cam.transform.position = at;
                    cam.transform.LookAt(look);
                    cam.fieldOfView = fov;
                    foreach (bool lit in new[] { false, true })
                    {
                        RenderSettings.ambientLight = Color.white * (lit ? 0.42f : 0.07f);
                        float lift = lit ? 0f : grade.EyeAdapt;
                        adjust.postExposure.Override(grade.Exposure + lift);
                        Level.VisualStyles.ShowEyeLift(lift); foreach (var d in Detector.All) d.RefreshStatus(); // (its lamps follow the eye in play)
                        for (int i = 0; i < 3; i++) Call("LateUpdate");
                        for (int i = 0; i < 3; i++) cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(dir, $"device_{shot}_{(lit ? "lit" : "dark")}.png"), tex.EncodeToPNG());
                    }
                });
                Call("OnDisable");
                return;
            }

            foreach (string name in Robots)
            {
                if (only.Length > 0 && !only.Contains(name.ToLowerInvariant())) continue;
                bool fixedCamera = name == "SecurityCamera";
                var go = AttackShots.PlaceRobotPrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{(fixedCamera ? "Sensors/" : "Robots/Robot")}{name}.prefab"));
                SurfaceSheet.Dress(go, styles, style, null, true);
                foreach (var line in go.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
                var detector = go.GetComponent<Detector>();
                float hover = detector is RobotController robot ? robot.Traits.HoverHeight : 0f;
                go.transform.SetPositionAndRotation(fixedCamera ? new Vector3(0f, 2.4f, -1f) : new Vector3(0.2f, hover, 0f), Quaternion.Euler(0f, fixedCamera ? 0f : -12f, 0f));
                if (detector is SecurityCamera sc) sc.Pivot.localRotation = Quaternion.Euler(sc.Profile.Tilt, 0f, 0f);
                detector.Spawned(null, 1, false);
                Physics.SyncTransforms();
                var light = detector is SecurityCamera c ? c.Spot : detector.Status.Light;
                var data = light != null ? new SerializedObject(light.GetUniversalAdditionalLightData()) : null; // (a blind robot shines none)
                if (data != null) data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium; // (FieldBeam sets it in play)
                data?.ApplyModifiedPropertiesWithoutUndo();
                detector.Field(out var field);
                if (light != null)
                {
                    Debug.Log($"[Fields] {name}: zone from {field.From:0.00} along {field.Forward:0.00}, {field.Angle:0} deg, {field.Range:0.0} m; light from {light.transform.position:0.00} along {light.transform.forward:0.00}, {light.spotAngle:0} deg, {light.range:0.0} m, {light.intensity:0.00}");
                    // what of its own body stands in the beam, and how far before the lens (its shadow would lie across the zone)
                    var own = go.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null && m.TryGetComponent<MeshRenderer>(out var r) && r.enabled && r.shadowCastingMode != ShadowCastingMode.Off)
                        .Select(m => (m.name, depth: m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v) - field.From)
                            .Where(v => Vector3.Angle(v, field.Forward) < field.Angle * 0.5f).Select(v => Vector3.Dot(v, field.Forward)).DefaultIfEmpty(0f).Max()))
                        .Where(m => m.depth > light.shadowNearPlane).OrderByDescending(m => m.depth).ToArray();
                    Debug.Log($"[Fields] {name}: in its own beam past {light.shadowNearPlane:0.00} m: {(own.Length == 0 ? "nothing" : string.Join(", ", own.Select(m => $"{m.name} {m.depth:0.00}")))}");
                }
                cam.transform.position = new Vector3(0.7f, 2.05f, -2.6f);
                cam.transform.LookAt(new Vector3(-0.2f, 0.95f, 3f));
                foreach (var (shot, beam, zone, lit) in new[] { ("base", false, false, false), ("beam", true, false, false), ("zone", false, true, false), ("both", true, true, false), ("litbase", true, false, true), ("lit", true, true, true) })
                {
                    // (a dark room, the eye used to it; and one whose lamps burn)
                    RenderSettings.ambientLight = Color.white * (lit ? 0.42f : 0.07f);
                    float lift = lit ? 0f : grade.EyeAdapt;
                    adjust.postExposure.Override(grade.Exposure + lift);
                    Level.VisualStyles.ShowEyeLift(lift); foreach (var d in Detector.All) d.RefreshStatus(); // (its lamps follow the eye in play)
                    if (light != null) light.enabled = beam; // (after the refresh: it lights a seeing robot's beam)
                    if (zone) for (int i = 0; i < 3; i++) Call("LateUpdate");
                    else Shader.SetGlobalFloat("_FieldCount", 0f);
                    // (a thumper's ring does not run outside play: it lay as a stray stroke on this picture and the next ones)
                    foreach (var ring in Object.FindObjectsByType<RadioRipple>()) Object.DestroyImmediate(ring.gameObject);
                    for (int i = 0; i < 3; i++) cam.Render(); // (the first frames of a new material are drawn wrong)
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"{name.ToLowerInvariant()}_{shot}.png"), tex.EncodeToPNG());
                }
                detector.Despawned();
                Object.DestroyImmediate(go);
            }
            Call("OnDisable");
        }

        /// <summary>
        /// DEVICES=1: the traps and sensors with a light of their own, in the same corridor, calm and alarmed →
        /// Logs/fields/device_&lt;name&gt;_&lt;state&gt;_{dark,lit}.png: the three laser gates, the spinning lidars, the ceiling
        /// vacuum's light, the turret's sight, the plate, the camera and a guard in an alarm, the motion sensor by phase.
        /// </summary>
        static void Devices(StyleConfig styles, VisualStyle style, System.Action<Vector3, Vector3> box, System.Action<string, Vector3, Vector3, float> shoot)
        {
            GameObject Place(string path, Vector3 at, float yaw)
            {
                var go = AttackShots.PlaceRobotPrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{path}.prefab"));
                SurfaceSheet.Dress(go, styles, style, null, true);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                return go;
            }
            void Tick(Component c, string method)
            {
                c.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(c, null);
            }
            void Drop(GameObject go)
            {
                if (go.TryGetComponent<Detector>(out var d)) d.Despawned();
                Object.DestroyImmediate(go);
            }
            // the player's eyes, a few steps back down the corridor
            Vector3 eye = new(0.5f, 1.65f, -2.4f), ahead = new(0f, 1f, 2f);

            // a doorway 1.6 m clear across the corridor for the laser gates
            var before = Object.FindObjectsByType<BoxCollider>();
            box(new Vector3(-2f, 0f, 1.35f), new Vector3(-0.8f, 2.75f, 1.65f));
            box(new Vector3(0.8f, 0f, 1.35f), new Vector3(2f, 2.75f, 1.65f));
            box(new Vector3(-0.8f, 2.3f, 1.35f), new Vector3(0.8f, 2.75f, 1.65f));
            var doorway = Object.FindObjectsByType<BoxCollider>().Except(before).Select(b => b.gameObject).ToArray();
            foreach (var pattern in new[] { Level.LaserPattern.Low, Level.LaserPattern.Blinking, Level.LaserPattern.Moving })
            {
                var go = Place("Sensors/LaserGate", new Vector3(0f, 0f, 1.5f), 0f);
                var gate = go.GetComponent<LaserGate>();
                gate.Configure(pattern, 1.6f);
                gate.Spawned(5, false);
                Tick(gate, "Update");
                shoot($"laser_{pattern.ToString().ToLowerInvariant()}", eye, new Vector3(0f, 1.1f, 1.5f), 55f);
                if (pattern == Level.LaserPattern.Blinking) shoot("laser_near", new Vector3(0.15f, 1.55f, 0.75f), new Vector3(-0.75f, 1.35f, 1.5f), 50f);
                Object.DestroyImmediate(go);
            }
            foreach (var g in doorway) Object.DestroyImmediate(g);

            {
                var go = Place("Sensors/SensorLidar", new Vector3(0.2f, 0f, 1.2f), 0f);
                var lidar = go.GetComponent<LidarScanner>();
                lidar.Spawned(null, 4, false);
                Physics.SyncTransforms();
                Tick(lidar, "TickLocal");
                shoot("lidar_calm", eye, new Vector3(0f, 0.6f, 1.5f), 60f);
                lidar.SetMode(2);
                shoot("lidar_alarm", eye, new Vector3(0f, 0.6f, 1.5f), 60f);
                Drop(go);
            }
            {
                var go = Place("Robots/RobotSweeper", new Vector3(0.2f, 0f, 1.2f), -20f);
                var d = go.GetComponent<Detector>();
                d.Spawned(null, 5, false);
                Physics.SyncTransforms();
                Tick(go.GetComponentInChildren<RobotLidar>(), "LateUpdate");
                shoot("sweeper_calm", eye, new Vector3(0f, 0.5f, 1.5f), 60f);
                Drop(go);
            }
            {
                var go = Place("Robots/RobotVacuum", new Vector3(0f, 0f, 1.8f), 0f);
                var vacuum = go.GetComponent<CeilingVacuum>();
                vacuum.Spawned(null, 1, false); // (on the floor: that is how high it takes its floor to be)
                go.transform.SetPositionAndRotation(new Vector3(0f, 2.7f, 1.8f), Quaternion.Euler(180f, 0f, 0f));
                var known = Object.FindObjectsByType<BoxCollider>();
                box(new Vector3(0.35f, 0f, 1.5f), new Vector3(1.15f, 0.75f, 2.5f)); // (a desk in its light)
                Physics.SyncTransforms();
                vacuum.Sweep(Quaternion.Euler(0f, 65f, 0f) * Vector3.forward);
                shoot("vacuum_calm", eye, new Vector3(0f, 1.4f, 1.8f), 62f);
                vacuum.SetMode(2);
                shoot("vacuum_alarm", eye, new Vector3(0f, 1.4f, 1.8f), 62f);
                foreach (var g in Object.FindObjectsByType<BoxCollider>().Except(known).Select(b => b.gameObject).ToArray()) Object.DestroyImmediate(g);
                Drop(go);
            }
            {
                var go = Place("Robots/RobotTurret", new Vector3(-0.3f, 0f, 2.6f), 180f);
                var turret = go.GetComponent<SentryTurret>();
                turret.Spawned(null, 1, false);
                turret.Sight.enabled = false;
                shoot("turret_calm", eye, new Vector3(-0.1f, 1f, 2.6f), 55f);
                // locked on whoever stands a step to the right of the viewer
                turret.SetMode(2);
                Vector3 from = go.transform.position + Vector3.up * 1.35f, to = new(1.3f, 1.2f, -2f);
                turret.Head.localRotation = Quaternion.Euler(0f, Vector3.SignedAngle(go.transform.forward, Vector3.ProjectOnPlane(to - from, Vector3.up), Vector3.up), 0f);
                turret.Sight.enabled = true;
                turret.Sight.SetPosition(0, from);
                turret.Sight.SetPosition(1, to);
                shoot("turret_alarm", eye, new Vector3(-0.1f, 1f, 2.6f), 55f);
                Drop(go);
            }
            {
                var go = Place("Sensors/SensorFloor", new Vector3(-1.99f, LiveFloorPlan.BoxHeight, 0.6f), 90f);
                var floor = go.GetComponent<LiveFloor>();
                floor.Spawned(null, 1, false);
                floor.Lay(null);
                var beat = floor.Profile.Beat;
                foreach (var (name, clock) in new[] { ("rest", beat.Off * 0.4f), ("warning", beat.Off - beat.Warning / 6f), ("on", beat.Off + beat.On * 0.4f) })
                {
                    floor.Show(clock);
                    shoot($"floor_{name}", eye, new Vector3(-1f, 0.2f, 0.8f), 60f);
                }
                Drop(go);
            }
            {
                var go = Place("Sensors/SecurityCamera", new Vector3(0f, LevelMetrics.WallHeight - 0.3f, -1f), 0f);
                var camera = go.GetComponent<SecurityCamera>();
                camera.Pivot.localRotation = Quaternion.Euler(camera.Profile.Tilt, 0f, 0f);
                camera.Spawned(null, 1, false);
                Physics.SyncTransforms();
                shoot("camera_calm", new Vector3(0.7f, 2.05f, -2.6f), new Vector3(-0.2f, 0.95f, 3f), 62f);
                shoot("camera_near", new Vector3(0.75f, 1.9f, 0.05f), new Vector3(0f, 2.45f, -1f), 34f);
                shoot("camera_behind", new Vector3(-0.8f, 2.0f, -2.1f), new Vector3(0f, 2.45f, -1f), 34f);
                camera.SetMode(2);
                shoot("camera_alarm", new Vector3(0.7f, 2.05f, -2.6f), new Vector3(-0.2f, 0.95f, 3f), 62f);
                Drop(go);
            }
            {
                var go = Place("Robots/RobotGuard", new Vector3(0.2f, 0f, 0f), -12f);
                var guard = go.GetComponent<RobotController>();
                guard.Spawned(null, 1, false);
                Physics.SyncTransforms();
                shoot("guard_calm", new Vector3(0.7f, 2.05f, -2.6f), new Vector3(-0.2f, 0.95f, 3f), 62f);
                guard.SetMode((byte)RobotState.Chase);
                shoot("guard_alarm", new Vector3(0.7f, 2.05f, -2.6f), new Vector3(-0.2f, 0.95f, 3f), 62f);
                Drop(go);
            }
            foreach (var phase in new[] { MotionPhase.Idle, MotionPhase.Tracking, MotionPhase.Scanning, MotionPhase.Intruder })
            {
                var go = Place("Sensors/SensorMotion", new Vector3(0f, 2.75f, 1.8f), 0f);
                var motion = go.GetComponent<MotionSensor>();
                motion.Spawned(null, 1, false);
                Physics.SyncTransforms();
                motion.SetVariant((sbyte)phase);
                if (phase != MotionPhase.Idle) motion.SetAnchor(new Vector3(0.6f, 1.2f, -0.6f)); // (someone in front of the viewer)
                for (int i = 0; i < 150; i++) motion.TurnHeads(1f / 30f);
                Debug.Log($"[Fields] motion {phase}: heads {string.Join(" ", motion.Heads.Select(h => h.localEulerAngles.ToString("0")))}");
                string name = phase.ToString().ToLowerInvariant();
                shoot($"motion_{name}", eye, new Vector3(0f, 1.5f, 1.8f), 65f);
                shoot($"motionnear_{name}", new Vector3(0.55f, 1.6f, 0.15f), new Vector3(0f, 2.45f, 1.8f), 42f);
                Drop(go);
            }
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
