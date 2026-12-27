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
    /// The live floor in a real house's room, without the game: <c>Logs/floor/&lt;seed&gt;.png</c> — a column a moment (rest, warning, on,
    /// tripped), rows: from the doorway with a person's eyes, from a corner under the ceiling, the control box.
    /// Menu Stealth → Live Floor Pictures, or Tools/floor_shots.sh (SEED=55433 LEVEL=0 TILE=640).
    /// </summary>
    public static class LiveFloorShots
    {
        static int Env(string name, int usual) => int.TryParse(System.Environment.GetEnvironmentVariable(name), out int v) ? v : usual;

        [MenuItem("Stealth/Live Floor Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int seed = Env("SEED", 55433), level = Env("LEVEL", 0), tile = Env("TILE", 640);
            var config = GameConfig.Load();
            var house = LevelGenerator.Generate(seed, level, config.Level.Building, config.Level.Security);
            if (house.LiveFloors.Count == 0) { Debug.LogError($"[Floor] house {seed} has no live floor"); return; }
            var root = ActiveLevel.Load(house, AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset"));
            foreach (var light in Object.FindObjectsByType<Light>()) light.enabled = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.11f, 0.13f);
            var room = house.Plan.Rooms[house.LiveFloors[0]];
            float y = LevelLayout.FloorY(room.Floor);
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 14f;
            lamp.intensity = 5f;
            lamp.color = new Color(1f, 0.9f, 0.75f);
            lamp.transform.position = new Vector3(room.Center.x, y + 2.5f, room.Center.z);

            var spawn = house.RobotSpawns.First(r => r.Kind == RobotKind.LiveFloor);
            var floor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Sensors/SensorFloor.prefab"), spawn.Position, spawn.Rotation).GetComponent<LiveFloor>();
            floor.Spawned(null, 1, true);
            floor.Lay(house);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.05f;
            var into = new RenderTexture(tile, tile * 3 / 4, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            camera.targetTexture = into;
            var read = new Texture2D(into.width, into.height, TextureFormat.RGB24, false);
            var beat = floor.Profile.Beat;
            var moments = new[] { (beat.Off * 0.4f, 0), (beat.Off - beat.Warning / 6f, 0), (beat.Off + beat.On * 0.4f, 0), (beat.Off + beat.On * 0.7f, 2) };
            var sheet = new Texture2D(read.width * moments.Length, read.height * 3, TextureFormat.RGB24, false);
            var middle = new Vector3(room.Center.x, y + 0.4f, room.Center.z);
            var door = LiveFloorPlan.Doors(house, room)[0];
            var from = new Vector3(door.x, y + 1.65f, door.y);
            from += Vector3.ProjectOnPlane(middle - from, Vector3.up).normalized * 0.35f;
            var b = room.Bounds;
            var corner = new[] { new Vector2(b.xMin, b.yMin), new Vector2(b.xMax, b.yMin), new Vector2(b.xMin, b.yMax), new Vector2(b.xMax, b.yMax) }
                .Select(c => Vector2.MoveTowards(c, b.center, 0.6f)).Where(c => house.Plan.SpaceAt(room.Floor, c) == room.Id).OrderByDescending(c => (c - door).sqrMagnitude).First();
            for (int k = 0; k < moments.Length; k++)
            {
                floor.SetMode((byte)moments[k].Item2);
                floor.Show(moments[k].Item1);
                floor.RefreshStatus();
                void Shoot(int row, Vector3 at, Vector3 look, float view)
                {
                    camera.fieldOfView = view;
                    camera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
                    for (int i = 0; i < 2; i++) camera.Render();
                    RenderTexture.active = into;
                    read.ReadPixels(new Rect(0, 0, read.width, read.height), 0, 0);
                    read.Apply();
                    RenderTexture.active = null;
                    sheet.SetPixels(k * read.width, row * read.height, read.width, read.height, read.GetPixels());
                }
                Shoot(2, from, middle, 68f);
                Shoot(1, new Vector3(corner.x, y + 2.5f, corner.y), middle - Vector3.up * 0.4f, 72f);
                var box = floor.transform;
                Shoot(0, box.position + box.forward * 1.15f + box.right * 0.35f + Vector3.up * 0.12f, box.position, 40f);
            }
            sheet.Apply();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "floor");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"{seed}.png"), sheet.EncodeToPNG());
            Debug.Log($"[Floor] {seed}: {room.Type} {room.Area:0} m2, {LiveFloorPlan.Islands(house, room).Count} things to climb onto, {floor.Sheet.Filter.sharedMesh.vertexCount} vertices");
            ActiveLevel.Clear();
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
