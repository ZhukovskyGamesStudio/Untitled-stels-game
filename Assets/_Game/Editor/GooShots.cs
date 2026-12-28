using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The polluter pouring its goo, without the game: <c>Logs/goo/pour.png</c> (a column a moment; rows: from the front quarter,
    /// close, the floor from a person's eyes) and <c>stairs.png</c> — goo let go at the top of a real house's staircase, the
    /// steps and floors shown as the bare rectangles it runs over. Menu Stealth → Goo Pictures, or Tools/goo_shots.sh (TILE=640).
    /// </summary>
    public static class GooShots
    {
        const float Step = 1f / 60f;

        static Camera s_Camera;
        static RenderTexture s_Into;
        static Texture2D s_Read;
        static Material s_Floor;

        [MenuItem("Stealth/Goo Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string env = System.Environment.GetEnvironmentVariable("TILE");
            int tile = string.IsNullOrEmpty(env) ? 640 : int.Parse(env);
            foreach (var l in new[] { (0.9f, new Vector3(50f, 150f, 0f)), (0.3f, new Vector3(25f, -40f, 0f)) })
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = l.Item1;
                light.shadows = l.Item1 > 0.5f ? LightShadows.Soft : LightShadows.None;
                light.transform.rotation = Quaternion.Euler(l.Item2);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.46f);
            s_Camera = new GameObject("Camera").AddComponent<Camera>();
            s_Camera.clearFlags = CameraClearFlags.SolidColor;
            s_Camera.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
            s_Camera.fieldOfView = 34f;
            s_Into = new RenderTexture(tile, tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            s_Camera.targetTexture = s_Into;
            s_Read = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            s_Floor = new Material(Shader.Find("Stealth/Lit"));
            s_Floor.SetColor("_BaseColor", new Color(0.46f, 0.44f, 0.41f));
            s_Floor.SetFloat("_Smoothness", 0.35f);
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "goo"));
            Pouring();
            Stairs();
        }

        static void Pouring()
        {
            var floor = Block(new Vector3(0f, -0.1f, 0f), new Vector3(40f, 0.2f, 40f));
            var styles = GameConfig.Load().Styles;
            var robot = AttackShots.PlaceRobot("Polluter");
            SurfaceSheet.Dress(robot, styles, styles.Default, null, true);
            foreach (var line in robot.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
            var anim = robot.GetComponent<RobotAnimator>();
            var traits = robot.GetComponent<RobotController>().Traits;
            var washer = robot.GetComponentInChildren<WasherBody>();
            anim.Setup();
            for (int i = 0; i < 60; i++) anim.Tick(Step);
            Scopes.Begin(Scope.House);
            washer.Pour(traits.PourTime, traits.RoleRadius, traits.RoleDuration);
            float[] moments = { 0f, 0.9f, 1.6f, 3.2f, 5.4f, 7f, 12f, 34f };
            var strip = new Texture2D(s_Read.width * moments.Length, s_Read.height * 3, TextureFormat.RGB24, false);
            float clock = 0f;
            bool pours = true;
            for (int shot = 0; shot < moments.Length; shot++)
            {
                while (clock < moments[shot])
                {
                    clock += Step;
                    if (clock > 3.4f && clock < 5.4f) robot.transform.position += Vector3.right * (0.5f * Step); // (it rolls on as it pours)
                    anim.Tick(Step);
                    if (pours) pours = washer.StepPour(Step);
                    if (GooSheet.Now.Sheet != null) GooSheet.Now.Sheet.Tick(Step);
                }
                var at = robot.transform.position;
                Shoot(strip, shot, 2, at + new Vector3(-2.2f, 1.7f, 3.2f), at + Vector3.up * 0.42f);
                Shoot(strip, shot, 1, at + new Vector3(-0.75f, 1.0f, 1.5f), at + new Vector3(0f, 0.42f, 0.1f));
                Shoot(strip, shot, 0, new Vector3(-1.2f, 1.65f, 3.4f), new Vector3(0.2f, 0f, 0.5f));
            }
            Save(strip, "pour.png");
            var goo = GooSheet.Now.Flow;
            Debug.Log($"[Goo] at the end {goo.Wet.Count} spots, {goo.Total * 1000f:0.0} l");
            if (GooSheet.Now.Sheet != null) Object.DestroyImmediate(GooSheet.Now.Sheet.gameObject);
            Object.DestroyImmediate(robot);
            Object.DestroyImmediate(floor);
        }

        static void Stairs()
        {
            var house = LevelGenerator.Generate(7, 1);
            var stair = house.Stairs[0];
            var goo = new GooSheet.HouseGoo(house);
            var sheet = GooSheet.Lay(PolluterBuilder.Sheet(), goo, null);
            float end = stair.Stacked ? LevelMetrics.FlightStart : LevelMetrics.StairSize;
            var top = StairGeometry.ToWorld(stair, new Vector3(end + 0.12f, 0f, (StairGeometry.LaneB0 + StairGeometry.LaneB1) / 2f));
            top.y = LevelLayout.FloorY(stair.Floor + 1);
            float[] moments = { 2f, 5f, 9f, 16f };
            var strip = new Texture2D(s_Read.width * moments.Length, s_Read.height * 2, TextureFormat.RGB24, false);
            var watch = new System.Diagnostics.Stopwatch();
            float clock = 0f;
            int steps = 0, shown = 0;
            for (int shot = 0; shot < moments.Length; shot++)
            {
                while (clock < moments[shot])
                {
                    clock += Step;
                    watch.Start();
                    if (clock < 9f) goo.Flow.Pour(top, top, GooFlow.Volume(1.4f) / 4.5f * Step * 0.6f, 35f);
                    sheet.Tick(Step);
                    watch.Stop();
                    steps++;
                }
                for (; shown < goo.Flow.Ground.Count; shown++)
                {
                    var spot = goo.Flow.Ground[shown];
                    Block(new Vector3(spot.Area.center.x, spot.Y - 0.05f, spot.Area.center.y), new Vector3(spot.Area.width, 0.1f, spot.Area.height));
                }
                Vector3 At(float along, float up, float across) => StairGeometry.ToWorld(stair, new Vector3(along, up, across));
                float lane = (StairGeometry.LaneB0 + StairGeometry.LaneB1) / 2f, half = LevelMetrics.FloorHeight / 2f;
                Shoot(strip, shot, 1, At(-1.6f, half + 3.4f, lane - 2.6f), At(end * 0.55f, half + 0.6f, lane)); // (from over the landing)
                Shoot(strip, shot, 0, At(0.3f, half + 1.65f, lane - 0.3f), At(end * 0.6f, half + 0.75f, lane)); // (a person's eyes on it)
            }
            Save(strip, "stairs.png");
            Debug.Log($"[Goo] stairs: {goo.Flow.Wet.Count} spots wet, {watch.Elapsed.TotalMilliseconds / steps:0.000} ms a frame on average");
            Object.DestroyImmediate(sheet.gameObject);
        }

        static GameObject Block(Vector3 at, Vector3 size)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.localScale = size;
            block.transform.position = at;
            block.GetComponent<MeshRenderer>().sharedMaterial = s_Floor;
            return block;
        }

        static void Shoot(Texture2D strip, int column, int row, Vector3 from, Vector3 at)
        {
            s_Camera.transform.position = from;
            s_Camera.transform.rotation = Quaternion.LookRotation(at - from, Vector3.up);
            if (column == 0) s_Camera.Render(); // (the first frame of a new material is drawn wrong)
            s_Camera.Render();
            RenderTexture.active = s_Into;
            s_Read.ReadPixels(new Rect(0, 0, s_Read.width, s_Read.height), 0, 0);
            s_Read.Apply();
            RenderTexture.active = null;
            strip.SetPixels(column * s_Read.width, row * s_Read.height, s_Read.width, s_Read.height, s_Read.GetPixels());
        }

        static void Save(Texture2D strip, string file)
        {
            strip.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "goo", file), strip.EncodeToPNG());
            Object.DestroyImmediate(strip);
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
