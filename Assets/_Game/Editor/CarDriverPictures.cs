using System.IO;
using Stealth.Configs;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The driver at the wheel without the game: the minibus with a body in its driver's seat (<see cref="CarOccupants.Sit"/>),
    /// cruising, braking and changing gear — the driver's own view (as the game has it: no head, the camera at
    /// <see cref="HumanMath.SeatEyes"/>), the dash, the feet and the whole body from the passenger's side →
    /// Logs/cardriver/&lt;how&gt;_&lt;view&gt;.png; into the log, in centimetres: the head's top to the headliner, the hands to
    /// the rim, the balls of the feet to the pads. WHO=&lt;department&gt; (0…3), RIGHT=1 — the car right-hand drive. Menu
    /// Stealth → Car Driver Pictures, or batch (with graphics):
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.CarDriverPictures.Batch -logFile Logs/cardriver.log</c>.
    /// </summary>
    public static class CarDriverPictures
    {
        const int Width = 1280, Height = 800;

        [MenuItem("Stealth/Car Driver Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "cardriver");
            Directory.CreateDirectory(dir);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.36f, 0.38f);
            int.TryParse(System.Environment.GetEnvironmentVariable("WHO"), out int who);
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>("Assets/_Game/Prefabs/Vehicles/Van.prefab"));
            car.ApplySides(new CarSettings { LeftHandDrive = System.Environment.GetEnvironmentVariable("RIGHT") != "1" });
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            void Shoot(string name)
            {
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }

            foreach (var (how, speed, input) in new[] { ("cruise", 6f, new CarInput { Throttle = 1f }), ("brake", 6f, new CarInput { Brake = true }), ("shift", 3f, new CarInput { Throttle = 1f }) })
            {
                // the pedals as the motor has them after a while like this; "shift": just as the gear changes
                var motor = new CarEngine();
                float top = GameConfig.Load().Run.Car.MaxSpeed;
                if (how != "shift") for (int i = 0; i < 60; i++) motor.Step(speed, top, true, input, 1f / 30f);
                else for (int i = 0; i < 37; i++) motor.Step(i < 30 ? 0.2f * top : 0.35f * top, top, true, input, 1f / 30f);
                car.Dash.Show(0.6f, speed, motor);
                var rig = CarOccupants.Sit(car, 0, who);
                car.Dash.Feet(rig.Controls, motor);
                CarOccupants.Settle(rig, car, 0);
                Measure(how, car, rig, motor);

                var t = car.transform;
                float side = Mathf.Sign(t.InverseTransformPoint(car.Seats[0].position).x);
                void From(Vector3 from, Vector3 at, float fov)
                {
                    cam.transform.position = t.TransformPoint(new Vector3(from.x * -side, from.y, from.z));
                    cam.transform.LookAt(t.TransformPoint(new Vector3(at.x * -side, at.y, at.z)), t.up);
                    cam.fieldOfView = fov;
                    cam.nearClipPlane = 0.02f;
                }
                From(new Vector3(0.75f, 1.45f, 1.0f), new Vector3(-0.49f, 1.2f, 1.2f), 80f);
                Shoot($"{how}_side");
                From(new Vector3(0.05f, 1.02f, 1.2f), new Vector3(-0.42f, 0.66f, 1.66f), 70f);
                Shoot($"{how}_feet");

                // each hand on the rim, from its front, from the driver and down the rim
                car.WheelGrip(0f, 0f, out var hub, out var column);
                foreach (var (hand, name) in new[] { (rig.m_HandL, "left"), (rig.HandR, "right") })
                {
                    var outward = Vector3.ProjectOnPlane(hand.position - hub, column).normalized;
                    var at = hub + outward * CarLook.RimRadius;
                    foreach (var (view, way) in new[] { ("ahead", -column + outward * 0.5f - t.right * 0.01f), ("hub", -outward + column * 0.5f), ("top", t.up + column * 0.4f) })
                    {
                        cam.transform.position = at + way.normalized * 0.3f;
                        cam.transform.LookAt(at, t.up);
                        cam.fieldOfView = 42f;
                        cam.nearClipPlane = 0.12f;
                        Shoot($"{how}_hand_{name}_{view}");
                    }
                }

                // his own view: no head, the camera where the game puts it
                foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == rig.OwnSkin) r.enabled = true;
                    else if (HumanMath.OnTheHead(r.name) || r == rig.Skin) r.enabled = false;
                }
                var eyes = HumanMath.SeatEyes(rig.HeadBone.position, rig.transform.forward, rig.transform.up, rig.transform.lossyScale.y);
                cam.fieldOfView = player.Camera.fieldOfView;
                cam.nearClipPlane = player.Camera.nearClipPlane;
                foreach (var (view, pitch) in new[] { ("own", 8f), ("own_dash", 30f), ("own_down", 62f) })
                {
                    cam.transform.SetPositionAndRotation(eyes, t.rotation * Quaternion.Euler(pitch, 0f, 0f));
                    Shoot($"{how}_{view}");
                }
                Object.DestroyImmediate(rig.gameObject);
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(car.gameObject);
            Debug.Log($"[CarDriver] pictures in {dir}");
        }

        static void Measure(string how, Car car, HumanRig rig, CarEngine motor)
        {
            var t = car.transform;
            float top = float.MinValue;
            foreach (var r in rig.GetComponentsInChildren<Renderer>())
                if (r is SkinnedMeshRenderer skin && skin.enabled)
                {
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh, true);
                    foreach (var v in mesh.vertices) top = Mathf.Max(top, t.InverseTransformPoint(skin.transform.TransformPoint(v)).y);
                    Object.DestroyImmediate(mesh);
                }
            float liner = float.MaxValue;
            foreach (var m in car.GetComponentsInChildren<MeshFilter>())
                if (m.name == "CabLiner")
                    foreach (var v in m.sharedMesh.vertices)
                    {
                        var p = t.InverseTransformPoint(m.transform.TransformPoint(v));
                        var seat = t.InverseTransformPoint(car.Seats[0].position);
                        if (Mathf.Abs(p.x - seat.x) < 0.3f && Mathf.Abs(p.z - seat.z) < 0.4f && p.y > 1.9f) liner = Mathf.Min(liner, p.y);
                    }
            var eyes = t.InverseTransformPoint(HumanMath.SeatEyes(rig.HeadBone.position, rig.transform.forward, rig.transform.up, rig.transform.lossyScale.y));
            car.WheelGrip(0f, 0f, out var hub, out var column);
            string Hand(Transform wrist) => $"{Vector3.Distance(wrist.position, hub) * 100f:0.0}";
            string Foot(Transform toe, CarDash.Pedal pedal) => $"{Vector3.Distance(toe.position, pedal.Middle) * 100f:0.0}";
            Debug.Log($"[CarDriver] {how}: the head's top {top:0.00} m, {(liner - top) * 100f:0} cm under the headliner; the eyes {eyes} ; wrists to the hub {Hand(rig.m_HandL)} / {Hand(rig.HandR)} cm (the rim {CarLook.RimRadius * 100f:0.0}); "
                      + $"right ball to the gas {Foot(rig.ToeR, car.Dash.Gas)}, the brake {Foot(rig.ToeR, car.Dash.Brake)}; left to the clutch {Foot(rig.ToeL, car.Dash.Clutch)} cm; pedals {motor.Gas:0.0} {motor.Brake:0.0} {motor.Clutch:0.0}");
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
