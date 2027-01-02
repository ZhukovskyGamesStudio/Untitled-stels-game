using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of the team's bunker without the game: the sewer of a run's start put up as the game does
    /// (<see cref="SewerLocation.Build"/>), its lamps as bright as the style shows them underground, its solved bounced light
    /// and its rooms' reflections (<see cref="CampLight"/>), the sewer's ambient and haze and the style's grade — every room from two of its corners at a
    /// person's eyes → Logs/bunker/rooms/&lt;room&gt;_&lt;a|b&gt;.png.
    /// STAGE=0…3: how far the camp has come (3: every station at its top). ONLY=Bunkroom,Server: these rooms. TAG=&lt;name&gt;
    /// prefixes the files (before / after). Menu Stealth → Bunker Pictures, or in batch with graphics (not -nographics, no
    /// -quit): <c>-executeMethod Stealth.EditorTools.BunkerPictures.Batch</c>.
    /// </summary>
    public static class BunkerPictures
    {
        const int Width = 1280, Height = 800;
        /// <summary>The eyes' height and how far off the room's two walls they stand (metres).</summary>
        const float Eyes = 1.68f, OffWall = 0.55f;
        /// <summary>The solved light is worked out on other threads: given up after this long (seconds).</summary>
        const double SolveWithin = 90.0;

        [MenuItem("Stealth/Bunker Pictures")]
        public static void Render()
        {
            var steps = Steps();
            while (steps.MoveNext()) System.Threading.Thread.Sleep(5);
        }

        /// <summary>The batch entry: a step an editor tick (the light's solve runs on other threads meanwhile), then the editor quits.</summary>
        public static void Batch()
        {
            var steps = Steps();
            void Tick()
            {
                try
                {
                    if (steps.MoveNext()) return;
                    EditorApplication.update -= Tick;
                    BatchExit.Quit(0);
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                    EditorApplication.update -= Tick;
                    BatchExit.Quit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        static string Env(string name) => System.Environment.GetEnvironmentVariable(name);

        static CampLight s_Light;

        /// <summary>The pictures, and everything the editor's other pictures would be lit by put back, whatever happened.</summary>
        static IEnumerator Steps()
        {
            bool async = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false; // (a room's reflection is taken once: not of stand-in materials)
                var taking = Take();
                while (taking.MoveNext()) yield return taking.Current;
            }
            finally
            {
                s_Light?.Dispose();
                s_Light = null;
                LightSource.VisualScale = 1f;
                RoomGIField.GIStrength = 0f;
                RoomProbeField.Strength = 0f;
                ContactShadows.Strength = 0f;
                ShaderUtil.allowAsyncCompilation = async;
            }
        }

        static IEnumerator Take()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string tag = Env("TAG");
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "bunker", "rooms");
            Directory.CreateDirectory(dir);
            int stage = int.TryParse(Env("STAGE"), out int s) ? Mathf.Clamp(s, 0, CampPlan.Stages - 1) : CampPlan.Stages - 1;
            var style = GameConfig.Load().Styles.Default;
            float scale = style.World.LightScale * style.World.UndergroundLights;

            var prefab = AssetDatabase.LoadAssetAtPath<SewerLocation>("Assets/_Game/Prefabs/Level/Sewer.prefab");
            var sewer = Object.Instantiate(prefab, SewerLocation.Origin, Quaternion.identity);
            var plan = SewerPlan.Make(7, RunMap.StartDepth);
            sewer.Build(plan);
            var camp = plan.Camp;
            // the camp of that stage, as SewerLocation.UpdateCamp shows the host's
            foreach (var view in sewer.GetComponentsInChildren<CampBuildingView>(true)) view.Show(stage == CampPlan.Stages - 1 ? 9 : stage);
            var pieces = new List<GameObject>();
            for (int n = 0; n < camp.Pieces.Count; n++)
            {
                var found = sewer.transform.Find($"Camp{camp.Pieces[n].Kind}{n}");
                pieces.Add(found != null ? found.gameObject : null);
                if (found != null) found.gameObject.SetActive(camp.Pieces[n].Shown(stage));
            }
            var things = sewer.transform.Cast<Transform>().Select(t => t.gameObject)
                .Where(g => g.name.StartsWith("CampBed") || g.name is "CampBoard" or "CampChief" || g.GetComponent<CampBuildingView>() != null).ToList();
            var light = s_Light = new CampLight(camp, sewer.transform.position, sewer.Camp.Probe, sewer.transform);
            RoomGIField.GIStrength = style.Grade.RoomGI; // (these as VisualStyles sets them in Play: without, no bounced light)
            RoomProbeField.Strength = style.Grade.Probes;
            ContactShadows.Strength = style.Grade.Contact;
            light.Solve(stage, pieces, things); // (on the lamps as the game sets them: the style's strength comes with VisualScale)

            LightSource.VisualScale = scale;
            foreach (var source in sewer.GetComponentsInChildren<LightSource>(true)) source.Light.intensity *= scale; // (outside play nothing shows them so)
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = style.World.Ambient * Player.PlayerAir.UndergroundAmbient;
            RenderSettings.reflectionIntensity = 0f; // (as in the game: no sky to mirror)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Player.PlayerAir.UndergroundFog;
            RenderSettings.fogColor = style.World.IndoorFog * 0.1f;
            Shader.SetGlobalFloat(VisualStyles.FinishWearId, style.World.FinishWear);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 75f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderPostProcessing = true;
            var volume = new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LookDev.Grade(style);
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            var middle = sewer.transform.position + new Vector3(camp.HubX + CampPlan.Inside.center.x, Eyes, CampPlan.Inside.center.y);
            double by = EditorApplication.timeSinceStartup + SolveWithin;
            do
            {
                light.Tick(middle);
                yield return null;
            }
            while (!light.Ready && EditorApplication.timeSinceStartup < by);
            if (RoomLightView.Below == null) Debug.LogWarning("[Bunker] no solved light: the pictures are of the lamps alone");
            else if (!light.Ready) Debug.LogWarning("[Bunker] the rooms' reflections are not all taken: the gloss in the pictures is not the game's");

            var only = (Env("ONLY") ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries);
            int taken = 0;
            for (int r = 0; r < 9; r++)
            {
                var room = (CampRoom)r;
                if (only.Length > 0 && !only.Contains(room.ToString())) continue;
                var floor = CampPlan.Floor(room);
                for (int side = 0; side < 2; side++)
                {
                    // (two corners across from one another, each looking past the room's middle at the far one)
                    var from = side == 0 ? new Vector2(floor.xMin + OffWall, floor.yMin + OffWall) : new Vector2(floor.xMax - OffWall, floor.yMax - OffWall);
                    var to = Vector2.LerpUnclamped(from, floor.center, 1.5f);
                    Vector3 At(Vector2 p, float y) => sewer.transform.position + new Vector3(camp.HubX + p.x, y, p.y);
                    cam.transform.position = At(from, Eyes);
                    cam.transform.LookAt(At(to, 0.95f));
                    light.Tick(cam.transform.position);
                    if (taken++ == 0) // (the first frames are not settled yet: textures and shadows are still on their way)
                        for (int k = 0; k < 3; k++)
                        {
                            cam.Render();
                            yield return null;
                        }
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"{(string.IsNullOrEmpty(tag) ? "" : tag + "_")}{room}_{(side == 0 ? "a" : "b")}.png"), tex.EncodeToPNG());
                    yield return null;
                }
            }
            Debug.Log($"[Bunker] {taken} pictures of stage {stage} in {dir}");
            cam.targetTexture = null;
            Object.DestroyImmediate(volume.sharedProfile);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // (what was put up goes with its scene)
        }
    }
}
