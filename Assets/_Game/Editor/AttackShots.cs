using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// «Ready — act» of every robot that attacks (Enemies.TelegraphRules, RobotAnimator.Telegraph), without the game:
    /// each robot runs its attack frame by frame at a post standing where a player would. A picture a robot →
    /// Logs/attacks/&lt;robot&gt;.png: a column a moment (at rest, half the windup, drawn all the way back, the blow, on
    /// the way back), rows: from the side, from the front quarter. A gun's sight line and the spider's coil are set by
    /// the tool the way the game sets them. Menu Stealth → Attack Pictures, or Tools/attack_shots.sh (ONLY=guard,nurse; TILE=384).
    /// </summary>
    public static class AttackShots
    {
        static readonly string[] Robots =
        {
            "Guard", "Gunner", "Maniac", "Nurse", "NurseCorset", "NurseMicro", "Thumper", "Sweeper", "Driller", "Mimic", "Drone", "Banshee",
            "Exterminator", "Salesman", "Spider", "Worker", "Listener",
        };
        static readonly StaffBlow[] Staff = { StaffBlow.Thrust, StaffBlow.Chop, StaffBlow.Sweep, StaffBlow.Rise };
        /// <summary>The nurse's: with the needle at a player, with the mallet at another robot.</summary>
        static readonly StaffBlow[] Needle = { StaffBlow.Jab, StaffBlow.Plunge, StaffBlow.Hook }, Mallet = { StaffBlow.Smash, StaffBlow.Swing, StaffBlow.Scoop };
        /// <summary>Seconds: the nurse turns on a robot at 0 and is done with it at <see cref="Done"/> — the moments of her drawing the mallet and of her putting it back.</summary>
        static readonly float[] MalletMoments = { -1f, 0.2f, 0.4f, 0.55f, 0.75f, 0.95f, 1.3f, Done + 0.25f, Done + 0.45f, Done + 0.75f, Done + 0.95f, Done + 1.2f };
        const float Done = 1.6f;
        const float Step = 1f / 60f;

        [MenuItem("Stealth/Attack Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var style = styles.Default;
            string Env(string n, string or) => string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable(n)) ? or : System.Environment.GetEnvironmentVariable(n);
            var only = Env("ONLY", "").ToLowerInvariant().Split(',').Where(s => s.Length > 0).ToArray();
            int tile = int.Parse(Env("TILE", "384"));

            foreach (var l in new[] { (1.2f, new Vector3(50f, 150f, 0f)), (0.6f, new Vector3(20f, -40f, 0f)), (0.5f, new Vector3(30f, 0f, 0f)) })
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = l.Item1;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(l.Item2);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
            cam.fieldOfView = 34f;
            var rt = new RenderTexture(tile, tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(tile, tile, TextureFormat.RGB24, false);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(40f, 0.2f, 40f);
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            // the player's place: a post of a person's size, its own colour
            var post = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            post.transform.localScale = new Vector3(0.5f, 0.88f, 0.5f);
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.95f, 0.55f, 0.15f) };
            post.GetComponent<Renderer>().sharedMaterial = paint;
            Physics.SyncTransforms();
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2f, -5f), Quaternion.identity);
            cam.Render(); // (the first frame of a new material is drawn wrong)

            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "attacks");
            Directory.CreateDirectory(dir);
            // a robot with takes: each of its blows on its own (guard_thrust.png, nurse_jab.png…); the nurse also draws her
            // mallet from her belt and puts it back (nurse_mallet.png: MalletMoments)
            var shows = Robots.Where(name => only.Length == 0 || only.Contains(name.ToLowerInvariant()))
                .SelectMany(name => name.StartsWith("Guard") ? Staff.Select(b => (name, b)) : name.StartsWith("Nurse") ? Needle.Concat(Mallet).Append(StaffBlow.None).Select(b => (name, b)) : new[] { (name, StaffBlow.None) }).ToArray();
            foreach (var (name, blow) in shows)
            {
                var go = PlaceRobot(name);
                SurfaceSheet.Dress(go, styles, style, null, true);
                foreach (var line in go.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
                var robot = go.GetComponent<RobotController>();
                var spider = go.GetComponent<SpiderBot>();
                var anim = go.GetComponent<RobotAnimator>();
                var legs = go.GetComponentInChildren<ProceduralLegs>(true);
                var takes = go.GetComponentInChildren<RobotTakes>(true);
                var tripod = robot != null ? robot.Tripod : null;
                var model = anim != null && anim.Model != null ? anim.Model : go.transform.Find("Model");
                float hover = robot != null ? robot.Traits.HoverHeight : 0f;
                go.transform.SetPositionAndRotation(Vector3.up * hover, Quaternion.identity);
                bool atRobot = Mallet.Contains(blow), draws = blow == StaffBlow.None && name.StartsWith("Nurse"), loads = name == "Worker";
                var kind = robot == null || atRobot ? AttackKind.Hit : robot.Traits.Attack;
                float windup = robot != null ? BlowRules.Of(robot.Traits.Blows, blow)?.Windup ?? (atRobot ? robot.Traits.FoeWindup : robot.Traits.Windup) : spider.Profile.CoilTime;
                float reach = robot != null ? Mathf.Min(robot.Traits.AttackRange * 0.85f, 3.2f) : 2.4f;
                post.transform.position = new Vector3(0f, 0.88f, reach);
                post.SetActive(!loads); // (it strikes no one: its arm takes a thing off the floor into its bed)
                Physics.SyncTransforms();
                if (anim != null) anim.Setup();
                if (legs != null) legs.Setup();
                // settle on its legs before anything starts
                for (int i = 0; i < 30; i++)
                {
                    if (anim != null) anim.Tick(Step);
                    if (takes != null) takes.Step(Step);
                    if (spider != null) spider.Body.Step(-1f, windup, spider.Profile.LeapTime, false, Step);
                    if (legs != null) legs.Step(Step);
                    if (tripod != null) tripod.Step(Step);
                }

                float act = TelegraphRules.ActTime;
                float[] moments = draws ? MalletMoments : loads ? new[] { -1f, 0.16f, CargoMotion.TouchAt, 0.74f, CargoMotion.StowAt }.Select(m => m * robot.Traits.LootHandleTime).ToArray() : new[] { -1f, windup * 0.5f, windup - 0.01f, windup + act, windup + act + TelegraphRules.RecoverTime * 0.45f };
                var strip = new Texture2D(tile * moments.Length, tile * 2, TextureFormat.RGB24, false);
                float clock = 0f;
                bool started = false;
                for (int shot = 0; shot < moments.Length; shot++)
                {
                    while (moments[shot] >= 0f && clock < moments[shot])
                    {
                        if (draws) robot.SetMode((byte)(clock < Done ? (int)RobotState.Alerted | 0x20 : (int)RobotState.Patrol));
                        else if (!started)
                        {
                            started = true;
                            if (loads) anim.HandleCargo(SwingKind.Pickup, robot.Traits.LootHandleTime);
                            else if (anim != null && robot != null) anim.Telegraph(kind, windup, atRobot, blow);
                            if (tripod != null) tripod.Strike(windup / TripodGait.StrikeHit); // (as RobotTelegraph does)
                        }
                        clock += Step;
                        if (anim != null) anim.Tick(Step);
                        if (takes != null) takes.Step(Step);
                        if (spider != null)
                        {
                            // (SpiderBot.TickLocal: its needle drawn up and its legs in through the windup, flung out with the leap)
                            spider.Body.Step(clock, windup, spider.Profile.LeapTime, false, Step);
                        }
                        if (legs != null) legs.Step(Step);
                        if (tripod != null) tripod.Step(Step);
                    }
                    // a gun's sight line while it aims, the tracer with the shot (RobotController.ShowAttack)
                    if (robot != null && robot.Tracer != null)
                    {
                        bool aiming = started && clock < windup, firing = started && clock >= windup && clock < windup + act + 0.02f;
                        robot.Tracer.enabled = aiming || firing;
                        var end = post.transform.position + Vector3.up * 0.2f;
                        robot.Tracer.SetPosition(1, robot.Tracer.transform.InverseTransformPoint(end));
                        robot.Tracer.widthMultiplier = firing ? 0.03f : TelegraphRules.Follows(clock, windup) ? 0.009f : 0.017f;
                    }

                    var centre = new Vector3(0f, hover * 0.5f + 0.9f, reach * 0.5f);
                    float back = Mathf.Max(3.6f, reach * 0.9f + 2.6f) + hover * 0.7f;
                    for (int view = 0; view < 2; view++)
                    {
                        var from = view == 0 ? new Vector3(-back, 0.5f, 0f) : new Vector3(back * 0.62f, 1.3f, back * 0.75f);
                        cam.transform.position = centre + from;
                        cam.transform.rotation = Quaternion.LookRotation(centre - cam.transform.position, Vector3.up);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        strip.SetPixels(shot * tile, (1 - view) * tile, tile, tile, tex.GetPixels());
                    }
                }
                Debug.Log($"[Attack] {name}: {kind} {blow}, windup {windup:0.00} s, post at {reach:0.0} m");
                strip.Apply();
                File.WriteAllBytes(Path.Combine(dir, name.ToLowerInvariant() + (draws ? "_mallet" : blow == StaffBlow.None ? "" : "_" + blow.ToString().ToLowerInvariant()) + ".png"), strip.EncodeToPNG());
                Object.DestroyImmediate(strip);
                Object.DestroyImmediate(go);
            }
        }

        static readonly string[] Mobile =
        {
            "Guard", "GuardB", "GuardC", "Gunner", "Warden", "Maniac", "Nurse", "NurseCorset", "NurseMicro", "Drone", "Worker", "Repairman", "Driller", "Mimic",
            "Exterminator", "Salesman", "Listener", "Banshee", "Thumper", "Sweeper", "Smoker", "Polluter",
        };

        /// <summary>
        /// How every mobile robot looks at rest, framed by its own size: from the front quarter and from the front, five
        /// robots a sheet → Logs/attacks/looks0..4.png (what it senses with is modelled into the body: its lens shows here).
        /// Menu Stealth → Robot Looks, or LOOKS=1 Tools/attack_shots.sh.
        /// </summary>
        [MenuItem("Stealth/Robot Looks")]
        public static void Looks()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            string env = System.Environment.GetEnvironmentVariable("TILE");
            int tile = string.IsNullOrEmpty(env) ? 384 : int.Parse(env);
            foreach (var l in new[] { (1.2f, new Vector3(50f, 150f, 0f)), (0.6f, new Vector3(20f, -40f, 0f)), (0.5f, new Vector3(30f, 0f, 0f)) })
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = l.Item1;
                light.shadows = LightShadows.None;
                light.transform.rotation = Quaternion.Euler(l.Item2);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
            cam.fieldOfView = 30f;
            var rt = new RenderTexture(tile, tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "attacks");
            Directory.CreateDirectory(dir);
            const int perSheet = 5;
            Texture2D sheet = null;
            // ONLY=drone,guard — just these; LOW=1 — from below the middle (a lens under a flyer's belly)
            string pick = (System.Environment.GetEnvironmentVariable("ONLY") ?? "").ToLowerInvariant();
            var robots = pick.Length > 0 ? Mobile.Where(m => pick.Split(',').Contains(m.ToLowerInvariant())).ToArray() : Mobile;
            float low = string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("LOW")) ? 0f : -0.5f;
            // HACKED=1 — switched off, settled into its switched-off pose (→ looks_hacked0..4.png)
            bool hacked = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HACKED"));
            for (int i = 0; i < robots.Length; i++)
            {
                if (i % perSheet == 0) sheet = new Texture2D(tile * perSheet, tile * 2, TextureFormat.RGB24, false);
                var go = PlaceRobot(robots[i]);
                SurfaceSheet.Dress(go, styles, styles.Default, null, true);
                foreach (var line in go.GetComponentsInChildren<LineRenderer>(true)) line.enabled = false;
                if (hacked) SwitchOff(go);
                var bounds = new Bounds();
                bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer or SkinnedMeshRenderer))
                {
                    if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                    any = true;
                }
                float back = bounds.extents.magnitude / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                for (int view = 0; view < 2; view++)
                {
                    var from = view == 0 ? new Vector3(0.6f, 0.3f + low, 0.75f).normalized : new Vector3(0f, 0.12f + low, 1f).normalized;
                    cam.transform.position = bounds.center + from * back;
                    cam.transform.rotation = Quaternion.LookRotation(bounds.center - cam.transform.position, Vector3.up);
                    cam.Render();
                    if (i == 0 && view == 0) cam.Render(); // (the first frame of a new material is drawn wrong)
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    sheet.SetPixels(i % perSheet * tile, (1 - view) * tile, tile, tile, tex.GetPixels());
                }
                Object.DestroyImmediate(go);
                if (i % perSheet == perSheet - 1 || i == robots.Length - 1)
                {
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"looks{(hacked ? "_hacked" : "")}{i / perSheet}.png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
            }
        }

        /// <summary>The robot hacked as every peer shows it, its body given three seconds to settle into its switched-off pose.</summary>
        static void SwitchOff(GameObject go)
        {
            var detector = go.GetComponent<Detector>();
            var anim = go.GetComponent<RobotAnimator>();
            if (detector == null || anim == null) return;
            anim.Setup();
            var state = DetectorSnapshot.Initial;
            state.Hacked = true;
            detector.ApplyReplicated(state);
            var takes = go.GetComponentInChildren<RobotTakes>(true);
            var legs = go.GetComponentInChildren<ProceduralLegs>(true);
            if (legs != null) legs.Setup();
            var tripod = go.TryGetComponent<RobotController>(out var robot) ? robot.Tripod : null;
            for (int i = 0; i < 180; i++)
            {
                anim.Tick(Step);
                if (takes != null) takes.Step(Step);
                if (legs != null) legs.Step(Step);
                if (tripod != null) tripod.Step(Step);
            }
        }

        /// <summary>
        /// A copy of robot <c>Robot&lt;name&gt;</c> in the scene, as the game shows it: a shell made of parts is put together
        /// (<see cref="MadeOfParts.Assemble"/>; nothing wakes in edit mode).
        /// </summary>
        internal static GameObject PlaceRobot(string name) =>
            PlaceRobotPrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/Robot{name}.prefab"));

        /// <summary>A copy of a robot or device prefab in the scene, put together if it is made of parts.</summary>
        internal static GameObject PlaceRobotPrefab(GameObject prefab)
        {
            var go = Object.Instantiate(prefab);
            go.name = prefab.name;
            MadeOfParts.Assemble(go);
            // (a skinned body is drawn as it is posed now, not as at the first picture)
            foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            return go;
        }

        public static void Batch()
        {
            bool looks = !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("LOOKS"));
            try { if (looks) Looks(); else Render(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
