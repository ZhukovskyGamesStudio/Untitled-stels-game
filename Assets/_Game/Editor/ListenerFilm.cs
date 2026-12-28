using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A film of the listener propping itself round a room, without the game: its own prefab and rules
    /// (<see cref="TripodRig"/>, <see cref="BraceLegs"/>) in the spider's room (<see cref="SpiderFilm.Room"/>). Clips: ways (the
    /// floor, a wall, the ceiling and down), ceiling (from under it), chase (at its fastest, floor to ceiling), off (switched off up there) →
    /// Logs/listener_film/&lt;clip&gt;/f_0001.jpg…; Tools/listener_film.sh makes the film of them. ONLY=ways,off — these clips, STILL=1 — eight frames of each.
    /// </summary>
    public static class ListenerFilm
    {
        const int Width = 1280, Height = 720, Fps = 30, Steps = 2;
        const float Dt = 1f / (Fps * Steps), Off = 1.05f;

        /// <summary>A place on the loop round the room, its corners rounded; it goes with the walls on its left.</summary>
        static (Vector3 at, Vector3 ahead) Loop(float way)
        {
            const float r = 0.7f;
            var room = SpiderFilm.s_Room;
            float x = room.width / 2f - Off, z = room.height / 2f - Off, lx = 2f * (x - r), lz = 2f * (z - r), arc = r * Mathf.PI / 2f;
            way = Mathf.Repeat(way, 2f * (lx + lz) + 4f * arc);
            var turn = 0f;
            for (int side = 0; ; side++)
            {
                float l = side % 2 == 0 ? lx : lz, off = side % 2 == 0 ? z : x;
                var q = Quaternion.Euler(0f, turn, 0f);
                var c = new Vector3(room.center.x, 0f, room.center.y);
                if (way <= l) return (c + q * new Vector3(way - l / 2f, 0f, off), q * Vector3.right);
                way -= l;
                if (way <= arc)
                {
                    float a = way / r;
                    return (c + q * new Vector3(l / 2f + r * Mathf.Sin(a), 0f, off - r + r * Mathf.Cos(a)), q * new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)));
                }
                way -= arc;
                turn += 90f;
            }
        }

        [MenuItem("Stealth/Listener Film")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SpiderFilm.Room(GameConfig.Load().Styles.Default);
            Physics.SyncTransforms();
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.transform.SetParent(cam.transform, false);
            fill.range = 8f;
            fill.intensity = 2f;
            var into = new RenderTexture(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32);
            var small = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
            cam.targetTexture = into;
            var read = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            string Env(string n) => System.Environment.GetEnvironmentVariable(n) ?? "";
            var only = Env("ONLY").Split(',').Where(x => x.Length > 0).ToArray();
            bool still = Env("STILL") == "1";

            void Film(string name, float seconds, float from, float speed, Vector3 eye, float fov, System.Func<float, BraceLane> lane, float off = 99f)
            {
                if (only.Length > 0 && !only.Contains(name)) return;
                string dir = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "Logs", "listener_film", name);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                var go = AttackShots.PlaceRobot("Listener");
                var robot = go.GetComponent<RobotController>();
                var anim = go.GetComponent<RobotAnimator>();
                float way = from, went = 0f;
                void Put()
                {
                    var (at, ahead) = Loop(way);
                    go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(ahead));
                }
                Put();
                anim.Setup();
                robot.SetAnchor(new Vector3(1f, BraceWay.Height(lane(0f)), 0f));
                for (int i = 0; i < 30; i++) { anim.Tick(Dt); robot.Tripod.Step(Dt); }
                int frames = Mathf.RoundToInt(seconds * Fps), every = still ? frames / 8 : 1;
                var watch = robot.Tripod.Head.position;
                for (int f = 0; f < frames; f++)
                {
                    float t = f / (float)Fps;
                    if (t >= off && !robot.IsHacked)
                    {
                        var state = DetectorSnapshot.Initial;
                        state.Hacked = true;
                        state.Anchor = robot.Anchor;
                        robot.ApplyReplicated(state);
                    }
                    else if (t < off) robot.SetAnchor(new Vector3(1f, BraceWay.Height(lane(t)), 0f));
                    for (int i = 0; i < Steps; i++)
                    {
                        went = Mathf.MoveTowards(went, t < off ? speed : 0f, 8f * Dt);
                        way += went * BraceLegs.Pace(robot.Tripod.Props?.Lag ?? 0f) * Dt; // (as the server does)
                        Put();
                        Physics.SyncTransforms();
                        anim.Tick(Dt);
                        robot.Tripod.Step(Dt);
                    }
                    watch = Vector3.Lerp(watch, robot.Tripod.Head.position + robot.Tripod.Head.up * 0.15f, 0.12f);
                    cam.fieldOfView = fov;
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(watch - eye));
                    if (f % every != 0) continue;
                    if (f == 0) for (int i = 0; i < 3; i++) cam.Render(); // (a new material's first frame is not its own)
                    cam.Render();
                    Graphics.Blit(into, small);
                    RenderTexture.active = small;
                    read.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"f_{f / every + 1:0000}.jpg"), read.EncodeToJPG(95));
                }
                Object.DestroyImmediate(go);
            }

            var middle = new Vector3(0f, 1.5f, -0.6f);
            Film("ways", 22f, 0f, 1f, middle, 72f, t => t < 5f ? BraceLane.Floor : t < 11f ? BraceLane.Wall : t < 17f ? BraceLane.Ceiling : BraceLane.Floor);
            Film("ceiling", 8f, 9f, 1f, new Vector3(0f, 0.5f, 0f), 72f, _ => BraceLane.Ceiling);
            Film("chase", 12f, 2f, 1.6f, middle, 72f, t => t < 3f ? BraceLane.Floor : t < 8f ? BraceLane.Ceiling : BraceLane.Floor);
            Film("off", 4f, 1.5f, 1f, new Vector3(0f, 1.2f, -1.2f), 62f, _ => BraceLane.Ceiling, 1.3f);
        }

        /// <summary>For the command line (with graphics).</summary>
        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
