using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Stealth.Game;
using Stealth.Level;
using Stealth.Net;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Stealth.EditorTools
{
    public static partial class AssetBuilder
    {
        static void BuildSceneAndSession(LevelArt art, Actors actors, UiPrefabs ui, GameObject car)
        {
            var bot = Prefab(PrefabsDir + "/Vehicles/StorageBot.prefab", BuildStorageBot);
            var session = Prefab(PrefabsDir + "/Network/Session.prefab", () =>
            {
                var root = new GameObject("Session");
                root.AddComponent<NetworkObject>();
                var gm = root.AddComponent<GameManager>();
                root.AddComponent<GameManagerNet>();
                gm.Art = art;
                gm.ItemPrefab = actors.Item;
                gm.RobotPrefabs = actors.Robots.ToArray();
                gm.LaserPrefab = actors.Laser;
                gm.CarPrefab = car;
                gm.StorageBotPrefab = bot;
                return root;
            });
            // fields newer than the prefab: filled without rebuilding it
            var game = session.GetComponent<GameManager>();
            if (game.CarPrefab != car || game.StorageBotPrefab != bot || game.RobotPrefabs == null || game.RobotPrefabs.Length != actors.Robots.Length)
            {
                game.CarPrefab = car;
                game.StorageBotPrefab = bot;
                game.RobotPrefabs = actors.Robots.ToArray();
                EditorUtility.SetDirty(session);
                PrefabUtility.SavePrefabAsset(session);
            }

            var networkPrefabs = new List<GameObject> { actors.Player, actors.Item, actors.Laser, session, car, bot };
            networkPrefabs.AddRange(actors.Robots.Where(r => r != null));
            FixNetworkHashes(networkPrefabs);
            var list = DataAsset<NetworkPrefabsList>(DataDir + "/NetworkPrefabs.asset", l =>
            {
                foreach (var p in l.PrefabList.ToArray()) l.Remove(p);
                foreach (var p in networkPrefabs) l.Add(new NetworkPrefab { Prefab = p });
            });
            // New network prefabs must always be registered, even when the list itself is kept.
            foreach (var p in networkPrefabs)
                if (!list.Contains(p)) { list.Add(new NetworkPrefab { Prefab = p }); EditorUtility.SetDirty(list); }

            // the game's content root (P27): what the scene used to link — the scene only boots it
            EnsureFolder(GameContent.CatalogueFolder);
            var gameRoot = DataAsset<GameRoot>(GameContent.CatalogueFolder + "/Game.asset", r => { });
            gameRoot.Config = AssetDatabase.LoadAssetAtPath<Stealth.Configs.GameConfig>(GameConfigPath);
            gameRoot.Session = session;
            gameRoot.Player = actors.Player;
            gameRoot.NetworkPrefabs = list;
            gameRoot.Screens = ui.Screens.Where(s => s != null).ToArray();
            gameRoot.AudioDirector = s_AudioDirector;
            EditorUtility.SetDirty(gameRoot);

            // (a scene from before the boot links the prefabs itself: made anew)
            string bootGuid = AssetDatabase.AssetPathToGUID(Root + "/Scripts/Game/Boot.cs");
            if (s_Force || !File.Exists(ScenePath) || (bootGuid.Length > 0 && !File.ReadAllText(ScenePath).Contains(bootGuid)) || !File.ReadAllText(ScenePath).Contains("BootScreen")) BuildScene();
            ConfigurePlayerSettings();
        }

        /// <summary>
        /// The team's storage mule (network prefab): the raccoon with its backpack (<see cref="RaccoonModel"/>), a server
        /// NetworkTransform, a navmesh agent (on the server; the shaft's ladder link it climbs itself), <see cref="StorageBot"/>,
        /// its twin, its body language (<see cref="StorageBotAnimator"/>) and the pat (<see cref="StorageBotPet"/>). No
        /// collider: the house's robots and the players walk past it.
        /// </summary>
        static GameObject BuildStorageBot()
        {
            var root = new GameObject("StorageBot");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            var model = RaccoonModel(out var animator, out _);
            model.transform.SetParent(root.transform, false);
            root.AddComponent<StorageBotSounds>(); // (his paws, the backpack, the ducts, his chatter: recorded.py mule_*)
            var anim = root.AddComponent<StorageBotAnimator>();
            anim.Model = model.transform;
            anim.Animator = animator;
            anim.Neck = Find(model, "neck");
            anim.Head = Find(model, "head");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = 0.35f;
            agent.height = 0.7f;
            agent.speed = 2.8f;
            agent.angularSpeed = 360f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.3f;
            agent.autoTraverseOffMeshLink = false;          // (StorageBot climbs the ladder link at its own pace)
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            root.AddComponent<StorageBot>();
            root.AddComponent<StorageBotNet>();
            root.AddComponent<StorageBotPet>();
            return root;
        }

        static void FixNetworkHashes(IEnumerable<GameObject> prefabs)
        {
            var validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            foreach (var prefab in prefabs)
            {
                var no = prefab.GetComponent<NetworkObject>();
                if (no.PrefabIdHash == 0 && validate != null)
                {
                    validate.Invoke(no, null);
                    EditorUtility.SetDirty(prefab);
                    PrefabUtility.SavePrefabAsset(prefab);
                }
                if (no.PrefabIdHash == 0) throw new System.Exception($"NetworkObject hash of {prefab.name} is 0");
            }
        }

        /// <summary>
        /// The boot screen (the scene's own: the only picture before the game's content is in — a minute and more on a cold
        /// disk): the desk's colour and a word in the corner, drawn over everything. Its font is the one thing it shares with
        /// the content (a small copy in the player).
        /// </summary>
        static GameObject BuildBootScreen(Transform parent)
        {
            var go = new GameObject("BootScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            var back = R(go.transform, "Desk", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one; back.offsetMin = back.offsetMax = Vector2.zero;
            back.gameObject.AddComponent<UnityEngine.UI.Image>().color = Stealth.UI.UiPalette.Desk;
            var word = R(go.transform, "Loading", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-48, 40), new Vector2(400, 40));
            Ink(word, L("boot.loading"), 22, TextAnchor.LowerRight, Face.Caps, Stealth.UI.UiPalette.Paper);
            go.SetActive(false);
            return go;
        }

        /// <summary>
        /// The one scene: only what boots the game (P27) — the moon, the menu camera, the network, the input, the light and
        /// the post-processing. The session, the player, the networked prefabs, the screens and the audio director come
        /// from the game's content root (<see cref="GameRoot"/>, <see cref="Boot"/>): a link from here would build them into
        /// the player as well as into the content.
        /// </summary>
        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var boot = new GameObject("Boot").AddComponent<Boot>();
            boot.Screen = BuildBootScreen(boot.transform);

            // The moon: shadows from the roof and walls, so it only shines in through the windows (striped by the blinds).
            var sun = new GameObject("Moonlight");
            var dl = sun.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.intensity = 0.32f;
            dl.color = new Color(0.62f, 0.72f, 1f);
            dl.shadows = LightShadows.Soft;
            dl.shadowStrength = 1f; // anything less lets a share of the moon through every wall and roof
            // Walls are only 20 cm thick: a small bias keeps the moon from leaking through them.
            var moonData = dl.GetUniversalAdditionalLightData();
            moonData.usePipelineSettings = false;
            dl.shadowBias = 0.05f;
            dl.shadowNormalBias = 0.1f;
            sun.AddComponent<LightSource>();
            sun.transform.rotation = Quaternion.Euler(38f, 30f, 0f);

            var menuCam = new GameObject("MenuCamera");
            var mc = menuCam.AddComponent<Camera>();
            ConfigureCamera(mc);
            mc.clearFlags = CameraClearFlags.SolidColor;
            mc.backgroundColor = new Color(0.06f, 0.07f, 0.08f);
            menuCam.AddComponent<AudioListener>();
            menuCam.transform.SetPositionAndRotation(new Vector3(0, 30, -30), Quaternion.Euler(40, 0, 0));

            var net = new GameObject("Network");
            var nm = net.AddComponent<NetworkManager>();
            var utp = net.AddComponent<UnityTransport>();
            var steamTransport = net.AddComponent<SteamNetworkingTransport>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                TickRate = 30, // (the player prefab and the networked prefabs: from the content root, GameNetwork)
                ConnectionApproval = false,
            };
            net.AddComponent<SteamManager>();
            net.AddComponent<SteamLobby>();
            var gn = net.AddComponent<GameNetwork>();
            gn.Manager = nm;
            gn.LocalTransport = utp;
            gn.SteamTransport = steamTransport;
            gn.MenuCamera = mc;
            net.AddComponent<DevAutomation>();

            // Interface: the input here; the screens and the audio director are made by Boot from the content root.
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // Night: no ambient at all — a closed room without lamps is pitch black; the lamps, the moon and glowing things do the rest.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = LightMath.NightAmbient;
            // Fog on in the scene itself: builds strip the fog shader variants of scenes that do not use it (indoor haze,
            // the gas outside — set at runtime — would never render).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = LightMath.NightFog;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0f;

            // Post-processing: bloom on lamps and screens, neutral tone mapping, a soft vignette.
            var volume = new GameObject("PostProcess").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = BuildPostProcess();

            EnsureFolder(Path.GetDirectoryName(ScenePath)!.Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        const string PostProcessPath = DataDir + "/PostProcess.asset";

        static VolumeProfile BuildPostProcess()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProcessPath);
            if (profile != null && !s_Force) return profile;
            if (profile != null) AssetDatabase.DeleteAsset(PostProcessPath);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, PostProcessPath);
            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            var bloom = Add<Bloom>();
            bloom.threshold.value = 1f;
            bloom.intensity.value = 0.9f;
            bloom.scatter.value = 0.7f;
            Add<Tonemapping>().mode.value = TonemappingMode.Neutral;
            var vignette = Add<Vignette>();
            vignette.intensity.value = 0.22f;
            vignette.smoothness.value = 0.45f;
            var color = Add<ColorAdjustments>();
            color.postExposure.value = 0.1f;
            color.contrast.value = 8f;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>Post-processing and anti-aliasing on (player camera, menu camera).</summary>
        static void ConfigureCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
        }

        // ------------------------------------------------------------------ player build

        /// <summary>The development player (the dev cycle's, the autopilot's).</summary>
        public static readonly string PlayerExe = BuildVariants.Exe(BuildVariant.Development);

        [MenuItem("Stealth/Build Player/Development")]
        public static void BuildDevelopmentMenu() => BuildPlayerWindows(BuildVariant.Development);
        [MenuItem("Stealth/Build Player/Release")]
        public static void BuildReleaseMenu() => BuildPlayerWindows(BuildVariant.Release);
        [MenuItem("Stealth/Build Player/Development Shipping")]
        public static void BuildDevelopmentShippingMenu() => BuildPlayerWindows(BuildVariant.DevelopmentShipping);
        [MenuItem("Stealth/Build Player/Release Shipping")]
        public static void BuildReleaseShippingMenu() => BuildPlayerWindows(BuildVariant.ReleaseShipping);

        /// <summary>
        /// The variant a batch build makes: <c>BUILD=dev|release|devship|ship</c> (<see cref="BuildVariants.TryParse"/>);
        /// without it Release, or Development with the older <c>DEV=1</c>. False (logged) for a name it does not know.
        /// </summary>
        public static bool VariantFromEnv(out BuildVariant variant)
        {
            var name = System.Environment.GetEnvironmentVariable("BUILD");
            if (string.IsNullOrWhiteSpace(name))
            {
                variant = System.Environment.GetEnvironmentVariable("DEV") == "1" ? BuildVariant.Development : BuildVariant.Release;
                return true;
            }
            if (BuildVariants.TryParse(name, out variant)) return true;
            Debug.LogError($"[Builder] BUILD={name}: not a build variant (dev, release, devship, ship)");
            return false;
        }

        /// <summary>The application's icon (for now the HUD's eye on the studio's navy, Tools/Art/generate_icons.py → Art/Sprites/AppIcon.png).</summary>
        public static void SetAppIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(SpritesDir + "/AppIcon.png");
            if (icon == null) return;
            var target = UnityEditor.Build.NamedBuildTarget.Unknown; // the default icon, every platform
            var now = PlayerSettings.GetIcons(target, IconKind.Any);
            if (now.Length == 1 && now[0] == icon) return;
            PlayerSettings.SetIcons(target, new[] { icon }, IconKind.Any);
        }

        /// <summary>
        /// A Windows player of this variant into its own folder (<see cref="BuildVariants.Folder"/>). <paramref name="scriptsOnly"/>:
        /// only the code (DevCycle, when no content changed since the last full build).
        /// </summary>
        public static bool BuildPlayerWindows(BuildVariant variant, bool scriptsOnly = false)
        {
            // no Unity splash: the game opens with the studio's own (StudioSplash, over the menu)
            if (PlayerSettings.SplashScreen.show) { PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false; }
            // native graphics jobs (DX11): the draw setup leaves the main thread — 2026-12-03 bench, where the CPU is the limit,
            // main 6.2 → 4.9 ms (whole house, lamps off), 4.5 → 4.1 ms (a room). They were off from A36 to A100: the player crashed now
            // and then at a level's start (ShaderRuntime::Variants::ShaderVariantMonitor::FrameFinished, a race with the workers
            // uploading new shader variants); a soak of 60 house starts on Unity 6.6 did not crash. Split jobs (what DX12 runs) made
            // the GPU ~1 ms slower. A measurement build — GFXJOBS=off|split|native|legacy, P34 — gets its own and puts the default back.
            var jobs = System.Environment.GetEnvironmentVariable("GFXJOBS");
            bool off = string.Equals(jobs, "off", System.StringComparison.OrdinalIgnoreCase);
            GraphicsJobMode mode = GraphicsJobMode.Native;
            bool trial = off || !string.IsNullOrEmpty(jobs) && System.Enum.TryParse(jobs, true, out mode) && System.Enum.IsDefined(typeof(GraphicsJobMode), mode);
            if (!trial) mode = GraphicsJobMode.Native;
            if (PlayerSettings.graphicsJobs != !off) PlayerSettings.graphicsJobs = !off;
            if (!off && PlayerSettings.graphicsJobMode != mode) PlayerSettings.graphicsJobMode = mode;
            Debug.Log(off ? "[Builder] graphics jobs off (a measurement build)" : $"[Builder] graphics jobs on, {PlayerSettings.graphicsJobMode}{(trial ? " (a measurement build)" : "")}");
            // IL2CPP=1: a measurement build on IL2CPP instead of the usual backend (CoreCLR on Unity 7, there is no Mono player) (2026-12-02: URP's frame setup and our scripts are C#,
            // ~4 ms of the main thread), the setting put back afterwards
            var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
            var backend = PlayerSettings.GetScriptingBackend(standalone);
            bool il2cpp = System.Environment.GetEnvironmentVariable("IL2CPP") == "1";
            if (il2cpp)
            {
                PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.IL2CPP);
                Debug.Log("[Builder] IL2CPP (a measurement build)");
            }
            try { return BuildPlayerWithSettings(variant, scriptsOnly); }
            // (saved now: a batch run ends without Unity's teardown, which used to save the project settings — BatchExit)
            finally
            {
                if (trial) { PlayerSettings.graphicsJobs = true; PlayerSettings.graphicsJobMode = GraphicsJobMode.Native; }
                if (il2cpp) PlayerSettings.SetScriptingBackend(standalone, backend);
                AssetDatabase.SaveAssets(); // (the default jobs setting lands in ProjectSettings too)
            }
        }

        /// <summary>
        /// Unity's options for a variant: Development adds Unity's development player (its console of errors, the profiler);
        /// Shipping compresses the player's own data with LZ4 — the fast one, not LZ4HC (Unity's CompressWithLz4HC packs a
        /// little tighter and takes many times longer).
        /// </summary>
        public static BuildOptions OptionsOf(BuildVariant variant, bool scriptsOnly) =>
            (BuildVariants.IsDevelopment(variant) ? BuildOptions.Development : BuildOptions.None)
            | (BuildVariants.IsShipping(variant) ? BuildOptions.CompressWithLz4 : BuildOptions.None)
            | (scriptsOnly ? BuildOptions.BuildScriptsOnly : BuildOptions.None);

        static bool BuildPlayerWithSettings(BuildVariant variant, bool scriptsOnly)
        {
            SetAppIcon();
            // the content the player loads on demand (P27): built first, carried in by ContentIntoPlayer
            // (a scripts-only build: no asset changed since the last full one, so the content built then is still the content)
            bool clean = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CLEANCONTENT"));
            if (scriptsOnly && ContentBuild.IsComplete(variant) && !clean)
                Debug.Log("[Content] scripts only: the content of the last full build kept");
            else
            {
                if (!ContentBuild.Ensure(variant)) { Debug.LogError("[Builder] the content build failed: no player"); return false; }
                // (content built now must reach the player, and a scripts-only build carries none in: a full one, then)
                if (scriptsOnly) Debug.Log("[Content] no finished content for a scripts-only build: a full player build instead");
                scriptsOnly = false;
            }
            string exe = BuildVariants.Exe(variant);
            ContentIntoPlayer.Variant = variant;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            UnityEditor.Build.Reporting.BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    // the build list (RoomsTest first: a new game starts there), or the game scene alone before it is set up
                    scenes = EditorBuildSettings.scenes.Length > 0 ? System.Array.ConvertAll(EditorBuildSettings.scenes, sc => sc.path) : new[] { ScenePath },
                    locationPathName = exe,
                    target = BuildTarget.StandaloneWindows64,
                    options = OptionsOf(variant, scriptsOnly),
                });
            }
            finally { ContentIntoPlayer.Variant = null; }
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            Debug.Log($"[Builder] Player build: {report.summary.result}, {variant}{(scriptsOnly ? " (scripts only)" : "")}, {report.summary.totalErrors} errors, {report.summary.totalSize / (1024 * 1024)} MB in {watch.Elapsed.TotalSeconds:0} s → {exe}");
            if (ok && File.Exists("steam_appid.txt"))
                File.Copy("steam_appid.txt", Path.Combine(Path.GetDirectoryName(exe)!, "steam_appid.txt"), true);
            return ok;
        }

        public static void BuildPlayerBatch()
        {
            // (a failed build — the player's exe locked by a running game — leaves the old player: the caller must hear of it)
            bool ok = false;
            try { ok = VariantFromEnv(out var variant) && BuildPlayerWindows(variant); }
            catch (System.Exception e) { Debug.LogException(e); }
            if (!ok) Debug.Log("[Builder] Player build: Failed"); // (the line Tools/dev.sh waits for, when the build never started)
            BatchExit.Quit(ok ? 0 : 1);
        }
    }
}
