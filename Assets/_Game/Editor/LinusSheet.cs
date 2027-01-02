using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Linus looked at closely, without the game → Logs/look/linus_&lt;TAG&gt;.png, a row a subject: his face sitting (under even light, under the
    /// game's ceiling lamp, by a player's flashlight in the dark, the same from a standing player's eyes), all of him from those eyes, his still copy asleep in the van as a player there sees it, his four backpacks, his movements,
    /// a hand on his head, his sleep, his coat at each of its distances, his eyes close to (in the dark, open, half shut, shut), him before a
    /// player and seen through a wall. The lamp and the flashlight are the game's own, in the look-dev
    /// stand's corner of a room with the game's grade (<see cref="LookDev.Lamp"/>); even light is a plain look at the model. Every picture is many frames blended,
    /// each a little shifted, as the game's smoothing blends them: hairs thinner than a pixel are drawn by that alone. The log says how much longer a picture takes with his coat than without it.
    /// Menu Stealth → Linus Pictures, or Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.LinusSheet.Batch.
    /// </summary>
    public static class LinusSheet
    {
        const int Tile = 640, Columns = 4, Blended = 16;
        const string Prefab = "Assets/_Game/Prefabs/Vehicles/StorageBot.prefab", Van = "Assets/_Game/Prefabs/Vehicles/Van.prefab";

        /// <summary>In place of a take: the Linus asleep in the van, a still model of its own, as the van has it (<see cref="SewerBuilder.SleepingMule"/>).</summary>
        const string InTheVan = "InTheVan";

        enum Lit { Even, Lamp, Flashlight, Dark, BehindAWall }

        /// <summary>A picture: a moment of a take (a share of it), his lids, his pack's level, the light, the camera and what it looks at, its view in degrees; the distance of his coat (-1: as the camera has it).</summary>
        readonly struct Shot
        {
            public readonly string Take;
            public readonly float At, View;
            public readonly MuleLids Lids;
            public readonly int Level, Coat;
            public readonly Lit Light;
            public readonly Vector3 From, To;

            public Shot(string take, float at, int level, Lit light, Vector3 from, Vector3 to, float view, MuleLids lids = default, int coat = -1) =>
                (Take, At, Level, Light, From, To, View, Lids, Coat) = (take, at, level, light, from, to, view, lids, coat);
        }

        static readonly Vector3 Face = new(0f, 0.56f, 0.18f), Middle = new(0f, 0.42f, 0f);
        static readonly MuleLids Glad = new(MuleFace.GladShut, 1f, 0f), Shut = new(1f, 0f, 0f);

        static IEnumerable<Shot> Shots()
        {
            Vector3 near = new(0.35f, 0.72f, 1.35f), side = new(1.9f, 0.9f, 1.3f), eyes = new(0.3f, 1.62f, 1.5f);
            foreach (var lit in new[] { Lit.Even, Lit.Lamp, Lit.Flashlight }) yield return new Shot("Sit", 0f, 0, lit, near, Face, 26f);
            yield return new Shot("Sit", 0f, 0, Lit.Flashlight, eyes, Face, 40f);
            // how he sits and stands as a standing player sees it: from above, a pose sound from the front may read as lying or falling
            Vector3 whole = new(0f, 0.3f, 0f), beside = new(-1.5f, 1.55f, 0.45f), before = new(0.6f, 1.5f, 1.25f);
            foreach (var (take, at, from) in new[] { ("Sit", 0.1f, beside), ("Sit", 0.1f, before), ("Sit", 0.62f, before), ("Idle", 0f, beside) }) yield return new Shot(take, at, 0, Lit.Lamp, from, whole, 34f);
            // and as a player in the van sees him asleep there: from above on either side, his face close to
            Vector3 curled = new(-0.03f, 0.12f, -0.04f), cheek = new(-0.33f, 0.1f, -0.2f);
            foreach (var (lit, from, to, view) in new[]
                     {
                         (Lit.Flashlight, new Vector3(-1.1f, 1.45f, -0.9f), curled, 34f), (Lit.Even, new Vector3(-1.1f, 1.45f, -0.9f), curled, 34f),
                         (Lit.Even, new Vector3(1.1f, 1.4f, 0.7f), curled, 34f), (Lit.Even, new Vector3(-0.75f, 0.6f, -1.05f), cheek, 22f),
                     }) yield return new Shot(InTheVan, 0f, 0, lit, from, to, view);
            for (int level = 0; level < 4; level++) yield return new Shot("Idle", 0f, level, Lit.Even, new Vector3(-1.9f, 1.1f, -1.3f), new Vector3(0f, 0.55f, 0f), 36f);
            foreach (var (take, at) in new[] { ("Walk", 0.3f), ("Run", 0.5f), ("Climb", 0.25f), ("VentUp", 0.65f) }) yield return new Shot(take, at, 1, Lit.Even, side, Middle, 36f);
            yield return new Shot("Pet", 0.5f, 0, Lit.Even, near, new Vector3(0f, 0.5f, 0.15f), 32f, Glad);
            yield return new Shot("PetSat", 0.5f, 0, Lit.Lamp, near, Face, 32f, Glad);
            yield return new Shot("Curl", 0f, 0, Lit.Lamp, new Vector3(-0.5f, 1.1f, -2f), new Vector3(0f, 0.2f, 0f), 30f, Shut);
            yield return new Shot("VentDown", 0.4f, 1, Lit.Even, side, new Vector3(0f, 0.3f, 0f), 36f);
            for (int coat = 0; coat < 3; coat++) yield return new Shot("Idle", 0f, 0, Lit.Even, side, Middle, 26f, default, coat);
            yield return new Shot("Idle", 0f, 0, Lit.Lamp, side, Middle, 26f);
            Vector3 close = new(0.12f, 0.62f, 0.85f), brow = new(0f, 0.585f, 0.18f);
            foreach (var (lit, lids) in new[] { (Lit.Dark, default(MuleLids)), (Lit.Lamp, default), (Lit.Lamp, Glad), (Lit.Lamp, Shut) }) yield return new Shot("Sit", 0f, 0, lit, close, brow, 20f, lids);
            yield return new Shot("Sit", 0f, 2, Lit.Lamp, new Vector3(0.7f, 1.3f, 2.4f), Middle, 32f);
            yield return new Shot("Walk", 0.3f, 3, Lit.Lamp, new Vector3(0.9f, 1.3f, 2.4f), Middle, 32f);
            yield return new Shot("Walk", 0.3f, 0, Lit.BehindAWall, new Vector3(2.6f, 1.5f, 3.2f), Middle, 24f);
            yield return new Shot("Walk", 0.3f, 0, Lit.BehindAWall, new Vector3(7f, 2.5f, 9.5f), Middle, 9f);
        }

        [MenuItem("Stealth/Linus Pictures")]
        public static void Render()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Run(Debug.LogException, () => { });
        }

        public static void Batch()
        {
            int code = 0;
            Run(e => { Debug.LogException(e); code = 1; }, () => BatchExit.Quit(code));
        }

        /// <summary>The work over the editor's ticks: a reflection probe is taken up by the engine only on its next one.</summary>
        static void Run(System.Action<System.Exception> failed, System.Action done)
        {
            bool probes = QualitySettings.realtimeReflectionProbes;
            QualitySettings.realtimeReflectionProbes = true;
            RenderPipelineManager.beginCameraRendering += SoftenHair;
            var steps = Steps();
            void Tick()
            {
                try { if (steps.MoveNext()) return; }
                catch (System.Exception e) { failed(e); }
                EditorApplication.update -= Tick;
                RenderPipelineManager.beginCameraRendering -= SoftenHair;
                Shader.SetGlobalVector(ScreenSmoothing.HairDitherId, Vector4.zero);
                QualitySettings.realtimeReflectionProbes = probes;
                LookDev.LampsAsBuilt();
                done();
            }
            EditorApplication.update += Tick;
        }

        static int s_Frame;

        /// <summary>The hairs cut as in the frames the game blends, whatever camera renders (after the game's own hook, which a Play leaves behind and which softens only what is played).</summary>
        static void SoftenHair(ScriptableRenderContext context, Camera cam) =>
            Shader.SetGlobalVector(ScreenSmoothing.HairDitherId, new Vector4(ScreenSmoothing.HairSpread, s_Frame, 0f, 0f));

        static IEnumerator Steps()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0f; // (as in the game: no sky to mirror)
            var style = GameConfig.Load().Styles.Default;
            // even light: a floor and two suns
            var plain = new GameObject("Even").transform;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(plain);
            floor.transform.localScale = new Vector3(30f, 0.2f, 30f);
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.29f, 0.28f) };
            foreach (var (intensity, turn) in new[] { (1.3f, new Vector3(45f, 200f, 0f)), (0.6f, new Vector3(20f, 60f, 0f)) })
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.transform.SetParent(plain);
                sun.transform.rotation = Quaternion.Euler(turn);
                (sun.type, sun.intensity, sun.shadows) = (LightType.Directional, intensity, LightShadows.Soft);
            }
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            wall.localScale = new Vector3(6f, 6f, 0.1f);
            wall.position = new Vector3(0f, 0f, 1.5f);
            // the game's: a corner of a room under its ceiling lamp, and the player's own flashlight
            var volume = new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            var room = LookDev.Lamp(volume, style, out var probe);
            var lamps = room.GetComponentsInChildren<Light>(true);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            (cam.clearFlags, cam.backgroundColor, cam.nearClipPlane) = (CameraClearFlags.SolidColor, new Color(0.05f, 0.05f, 0.055f), 0.05f);
            cam.cullingMask = ~(1 << LookDev.SoftboxLayer); // (from afar it looks down on him through the ceiling)
            var view = cam.GetUniversalAdditionalCameraData();
            view.antialiasing = AntialiasingMode.None; // (Blend does it)
            var beam = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponentsInChildren<Light>(true).First(l => l.name == "Flashlight");
            var torch = Object.Instantiate(beam.gameObject, cam.transform, false).GetComponent<Light>();
            torch.transform.SetLocalPositionAndRotation(new Vector3(0.18f, -0.2f, 0f), Quaternion.identity);
            torch.cullingMask = ~0;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            // (what the room mirrors: itself under its lamp, empty)
            plain.gameObject.SetActive(false);
            wall.gameObject.SetActive(false);
            yield return null;
            int id = probe.RenderProbe();
            for (int k = 0; k < 200 && !probe.IsFinishedRendering(id); k++) yield return null;
            if (!probe.IsFinishedRendering(id)) Debug.LogWarning("[LinusSheet] the room's reflection was not rendered: his eyes mirror nothing");
            yield return null;

            var linus = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            var body = linus.GetComponent<StorageBotAnimator>();
            var lids = body.Face.Lids;
            var coats = linus.GetComponentInChildren<LODGroup>();
            var skins = linus.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var sleeper = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Van).GetComponentInChildren<CarUpgradeLook>(true).KennelMule);
            sleeper.transform.SetPositionAndRotation(body.Animator.transform.position, body.Animator.transform.rotation);
            foreach (var skin in skins.Concat(sleeper.GetComponentsInChildren<SkinnedMeshRenderer>(true))) skin.forceMatrixRecalculationPerRender = true;
            var clips = RiggedRobots.Clips(RaccoonBuilder.RaccoonFbx);
            var charms = linus.GetComponentsInChildren<Dangle>(true).Concat(sleeper.GetComponentsInChildren<Dangle>(true)).Select(d => (d, rest: d.transform.localRotation)).ToArray();
            void Pose(in Shot shot)
            {
                string take = shot.Take;
                bool still = take == InTheVan;
                sleeper.SetActive(still);
                linus.SetActive(!still);
                if (!still)
                {
                    var clip = clips.First(c => c.name == take);
                    clip.SampleAnimation(body.Animator.gameObject, clip.length * shot.At);
                    RaccoonBuilder.SetLids(lids, shot.Lids);
                }
                (still ? sleeper : linus).GetComponentInChildren<RaccoonPack>().Show(shot.Level, 5, 3, System.Array.Empty<InventoryEntry>());
                foreach (var (charm, turn) in charms)   // (what swings, come to rest)
                {
                    var carrier = charm.transform.parent;
                    Vector3 pivot = charm.transform.position, rest = carrier.TransformDirection(charm.RestDown).normalized, tip = pivot + rest * charm.Length, before = tip;
                    for (int i = 0; i < 240; i++) tip = DangleMath.Step(pivot, rest, charm.Length, tip, ref before, Physics.gravity, 1f / 60f, carrier.TransformDirection(charm.Off));
                    charm.transform.rotation = Quaternion.FromToRotation(rest, (tip - pivot).normalized) * carrier.rotation * turn;
                }
                coats.ForceLOD(shot.Coat);
                bool even = shot.Light is Lit.Even or Lit.BehindAWall, hidden = shot.Light == Lit.BehindAWall;
                wall.gameObject.SetActive(hidden);
                XrayPasses.Show(linus, hidden ? XrayLook.MuleCalled : XrayLook.None, skins);
                plain.gameObject.SetActive(even);
                room.SetActive(!even);
                foreach (var light in lamps) light.enabled = shot.Light == Lit.Lamp;
                torch.enabled = shot.Light == Lit.Flashlight;
                probe.enabled = shot.Light == Lit.Lamp; // (it was taken with the lamp lit: an unlit room mirrors nothing)
                view.renderPostProcessing = !even;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = even ? new Color(0.40f, 0.41f, 0.43f) : style.World.Ambient;
                cam.transform.position = shot.From;
                cam.transform.LookAt(shot.To);
                cam.fieldOfView = shot.View;
            }

            var shots = Shots().ToArray();
            int rows = (shots.Length + Columns - 1) / Columns;
            var sheet = new Texture2D(Tile * Columns, Tile * rows, TextureFormat.RGB24, false);
            var frame = new Texture2D(Tile, Tile, TextureFormat.RGBA32, false);
            for (int i = 0; i < shots.Length; i++)
            {
                Pose(shots[i]);
                if (i == 0 || shots[i].Light != shots[i - 1].Light) // (the engine takes a probe up, or drops it, on its next ticks)
                    for (int k = 0; k < 3; k++) yield return null;
                if (i < 3) cam.Render(); // (the first frame in each light lacks the materials whose shader is not compiled yet)
                sheet.SetPixels32(i % Columns * Tile, (rows - 1 - i / Columns) * Tile, Tile, Tile, Blend(cam, frame));
            }
            sheet.Apply();
            Object.DestroyImmediate(frame);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "look"), tag = System.Environment.GetEnvironmentVariable("TAG") is { Length: > 0 } v ? v : "now";
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"linus_{tag}.png"), sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);

            // what his coat costs at the game's own view: filling the screen, across a room, far off
            var screen = new RenderTexture(2560, 1440, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = screen;
            foreach (var (metres, coat) in new[] { (1f, 0), (2f, 0), (5f, 0), (5f, 1), (12f, 1), (12f, 2) })
            {
                Pose(new Shot("Idle", 0f, 0, Lit.Lamp, Middle + new Vector3(0.6f, 0.5f, 0.62f).normalized * metres, Middle, 75f, default, coat));
                var fur = skins.Where(s => s.name == $"Fur{coat}").ToArray();
                Debug.Log($"[LinusSheet] {metres} m, coat {coat}: {fur[0].sharedMesh.GetIndexCount(0) / 3} triangles, {HumanHairSheet.Longer(cam, screen, fur):0.000} ms");
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(screen);
            Debug.Log($"[LinusSheet] -> Logs/look/linus_{tag}.png");
        }

        /// <summary>What the camera sees with the game's smoothing: frames shifted by parts of a pixel, the hairs cut at another level in each (<see cref="ScreenSmoothing"/>), their light blended (not its numbers: pale hairs over dark ones came out too dark).</summary>
        static Color32[] Blend(Camera cam, Texture2D frame)
        {
            var sum = new float[Tile * Tile * 3];
            var light = Enumerable.Range(0, 256).Select(v => Mathf.GammaToLinearSpace(v / 255f) / Blended).ToArray();
            for (int k = 0; k < Blended; k++)
            {
                s_Frame = k;
                cam.ResetProjectionMatrix();
                var lens = cam.projectionMatrix;
                lens.m02 += (HaltonSequence.Get(k + 1, 2) - 0.5f) * 2f / Tile;
                lens.m12 += (HaltonSequence.Get(k + 1, 3) - 0.5f) * 2f / Tile;
                cam.projectionMatrix = lens;
                cam.Render();
                RenderTexture.active = cam.targetTexture;
                frame.ReadPixels(new Rect(0, 0, Tile, Tile), 0, 0);
                RenderTexture.active = null;
                var seen = frame.GetPixelData<Color32>(0);
                for (int p = 0; p < seen.Length; p++)
                {
                    sum[p * 3] += light[seen[p].r];
                    sum[p * 3 + 1] += light[seen[p].g];
                    sum[p * 3 + 2] += light[seen[p].b];
                }
            }
            cam.ResetProjectionMatrix();
            var mean = new Color32[Tile * Tile];
            byte Seen(float linear) => (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(Mathf.LinearToGammaSpace(linear)));
            for (int p = 0; p < mean.Length; p++) mean[p] = new Color32(Seen(sum[p * 3]), Seen(sum[p * 3 + 1]), Seen(sum[p * 3 + 2]), 255);
            return mean;
        }
    }
}
