using Object = UnityEngine.Object;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Stealth.Configs;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The robots of the danger zones (warden, repairman, smoke machine, relay, nurse, mimic, salesman, armed guard,
    /// driller, exterminator, banshee, maniac), the patches they leave (goo, smoke, gas) and what a held player wears
    /// (a cocoon, a net). Models: Tools/Blender/danger_bots_*.py; until a model is exported its stand-in is used.
    /// </summary>
    public static class DangerBuilder
    {
        /// <summary>
        /// The gunner's gun arm (<see cref="RobotGun"/>): the model's parts …GunUpper… on a pivot at the shoulder, …GunFore… on
        /// one at the elbow, …GunBarrel… on one on the gun's axis under it (they spin about the bore); the muzzle on the
        /// forearm, the laser sight and its spot, a few rounds' streaks and the muzzle's flash.
        /// </summary>
        static RobotGun GunArm(GameObject root, Vector3 shoulder, Vector3 elbow, Vector3 axis, float muzzleZ)
        {
            var anim = root.GetComponent<RobotAnimator>();
            var model = anim.Model;
            var upper = Child(model, "GunUpperPivot", shoulder).transform;
            var fore = Child(model, "GunForePivot", elbow).transform;
            var barrels = Child(fore, "GunBarrelPivot", new Vector3(axis.x, axis.y, elbow.z) - elbow).transform;
            int moved = 0;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t == upper || t == fore || t == barrels) continue;
                if (t.name.Contains("GunBarrel")) { t.SetParent(barrels, true); moved++; }
                else if (t.name.Contains("GunUpper")) { t.SetParent(upper, true); moved++; }
                else if (t.name.Contains("GunFore")) { t.SetParent(fore, true); moved++; }
            }
            if (moved == 0) Debug.LogError($"[Builder] {root.name}: the model has no *GunUpper / *GunFore / *GunBarrel parts for its gun arm");
            var gun = root.AddComponent<RobotGun>();
            gun.Model = model;
            gun.Upper = upper;
            gun.Fore = fore;
            gun.Barrels = barrels;
            gun.Shoulder = shoulder;
            gun.Elbow = elbow;
            gun.Bore = new Vector3(axis.x, axis.y, muzzleZ);
            gun.BoreDir = Vector3.forward;
            gun.Muzzle = Child(fore, "Muzzle", gun.Bore - elbow).transform;

            LineRenderer Line(string name, Transform parent, string material, float width)
            {
                var line = Child(parent, name).AddComponent<LineRenderer>();
                line.sharedMaterial = M(material);
                line.widthMultiplier = width;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.numCapVertices = 0;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                return line;
            }
            Transform Card(string name, Transform parent, Vector3 at, float size, string material)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = name;
                q.transform.SetParent(parent, false);
                q.transform.localPosition = at;
                q.transform.localScale = new Vector3(size, size, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = M(material);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                q.SetActive(false);
                return q.transform;
            }
            gun.Laser = Line("Laser", root.transform, "GunLaser", 0.008f);
            gun.Dot = Card("LaserDot", root.transform, Vector3.zero, 0.05f, "GunDot");
            gun.Rounds = new LineRenderer[6];
            for (int i = 0; i < gun.Rounds.Length; i++) gun.Rounds[i] = Line($"Round{i}", root.transform, "Tracer", 0.012f);
            gun.Flash = Card("MuzzleFlash", gun.Muzzle, new Vector3(0f, 0f, 0.05f), 0.22f, "GunFlash");
            return gun;
        }

        /// <summary>The model if it is there, else its stand-in (a new kind before its own model is exported).</summary>
        static string ModelOr(string file, string standIn)
        {
            foreach (var guid in AssetDatabase.FindAssets(file + " t:Model", new[] { ModelsDir }))
                if (Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)) == file) return file;
            Debug.LogWarning($"[Builder] Model {file}.fbx is not there yet: {standIn} stands in");
            return standIn;
        }

        internal static void DangerMaterials()
        {
            const string fx = "FX";
            Mat(fx, "Goo", new Color(0.36f, 0.62f, 0.22f), smoothness: 0.85f);
            Mat(fx, "Tracer", new Color(1.6f, 1.3f, 0.5f), unlit: true);
            // the gunner's laser sight: a thin, half-seen red line (a pointer, not a beam weapon), its spot where it ends,
            // the rounds' streaks and the muzzle's flash (RobotGun)
            Beam(Mat(fx, "GunLaser", LaserRed(0.34f, 0.5f), unlit: true));
            Beam(Mat(fx, "GunDot", LaserRed(0.5f, 0.95f), unlit: true), "SoftGlow");
            SoftAdditive(Mat(fx, "GunFlash", new Color(2.4f, 1.6f, 0.7f, 1f), unlit: true), "SoftGlow");
        }

        static Material SoftAdditive(Material m, string sprite)
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SpritesDir}/{sprite}.png"));
            Additive(m);
            return m;
        }

        /// <summary>
        /// The material of a cloud's puffs: the room's light and its lamps light the smoke (in a dark room it is dark),
        /// counted once a puff, at its middle, by the shader Stealth/Cloud — URP's lit particles asked every lamp's shadow at
        /// every pixel of every puff, 6 ms of a frame seen from inside a cloud; alpha blended (premultiplied in the
        /// shader), the puff sheet as its picture; the colour comes from each particle.
        /// </summary>
        internal static Material CloudMaterial(string name)
        {
            var mat = FamiliesBuilder.LitAsset($"{MaterialsDir}/FX/{name}.mat");
            var cloud = Shader.Find(CloudShader);
            if (cloud == null) throw new System.InvalidOperationException($"The shader {CloudShader} is missing: a cloud's puffs would be drawn pink");
            mat.shader = cloud;
            foreach (var keyword in mat.shaderKeywords) mat.DisableKeyword(keyword); // (URP's particle keywords of an older build of it)
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SpritesDir}/SmokePuff.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The shader of a cloud's puffs (Art/Shaders/Cloud.shader).</summary>
        internal const string CloudShader = "Stealth/Cloud";

        /// <summary>What a cloud's particles send that shader: it lights a puff at its middle (the Center stream, after the UV).</summary>
        internal static readonly System.Collections.Generic.List<ParticleSystemVertexStream> CloudStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Center,
        };

        /// <summary>A patch a robot leaves: a puddle (the model scaled to its radius) or a cloud (particles).</summary>
        internal static HazardView BuildPatch(string name, HazardKind kind)
        {
            return Prefab($"{PrefabsDir}/FX/{name}.prefab", () =>
            {
                var go = new GameObject(name);
                var view = go.AddComponent<HazardView>();
                view.Kind = kind;
                if (kind == HazardKind.Goo)
                {
                    GameObject body;
                    if (ModelOr("goo_puddle", "") == "goo_puddle") body = Model("goo_puddle");
                    else
                    {
                        body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        body.transform.localScale = new Vector3(2f, 0.01f, 2f);
                        var holder = new GameObject("Model");
                        body.transform.SetParent(holder.transform, false);
                        body = holder;
                    }
                    body.name = "Body";
                    body.transform.SetParent(go.transform, false);
                    body.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                    foreach (var c in body.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        r.sharedMaterial = M("Goo");
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    view.Body = body.transform;
                    return go;
                }
                // a cloud of billowing puffs (Tools/Art/generate_smoke.py: four shapes on a sheet), lit by the room's lamps:
                // born small and thin, each swells, turns slowly, drifts on a gentle turbulence and thins out; the smoke
                // rises a little and rolls along the ceiling, the gas hugs the floor
                bool smokeKind = kind == HazardKind.Smoke;
                var cloud = Child(go.transform, "Cloud", Vector3.up * (smokeKind ? 0.9f : 0.5f));
                var ps = cloud.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.duration = 5f;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = smokeKind
                    ? new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.63f, 0.66f, 0.55f), new Color(0.42f, 0.43f, 0.46f, 0.7f))
                    : new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.9f, 0.36f, 0.4f), new Color(0.45f, 0.75f, 0.25f, 0.55f));
                main.gravityModifier = smokeKind ? -0.012f : 0.006f;
                main.maxParticles = 220;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.playOnAwake = true;
                main.prewarm = false;
                var emission = ps.emission;
                emission.rateOverTime = smokeKind ? 22f : 16f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(smokeKind ? 26 : 18)) }); // the puff it starts with
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 2f;
                shape.radiusThickness = 1f;
                shape.scale = new Vector3(1f, smokeKind ? 0.55f : 0.3f, 1f); // a low dome, not a ball through the floor
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                var grow = ps.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 1.6f), new Keyframe(0.35f, 0.9f), new Keyframe(1f, 1.35f)));
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                var drift = ps.noise;
                drift.enabled = true;
                drift.strength = 0.22f;
                drift.frequency = 0.35f;
                drift.scrollSpeed = 0.15f;
                drift.damping = true;
                var slow = ps.limitVelocityOverLifetime;
                slow.enabled = true;
                slow.limit = 0.45f;
                slow.dampen = 0.2f;
                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 2;
                sheet.numTilesY = 2;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f); // one shape per puff, picked at birth
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.999f / 4f);
                var pr = cloud.GetComponent<ParticleSystemRenderer>();
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.sortMode = ParticleSystemSortMode.Distance;
                pr.sharedMaterial = CloudMaterial(smokeKind ? "SmokeCloud" : "GasCloud");
                pr.SetActiveVertexStreams(CloudStreams);
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = true;
                view.Cloud = ps;
                return go;
            }).GetComponent<HazardView>();
        }

        /// <summary>What a held player wears (a cocoon, a net): a model under the player's root, hidden until needed.</summary>
        static GameObject HeldView(GameObject player, string name, string model, string standIn, Vector3 at, Vector3 scale, Material material)
        {
            var view = Model(ModelOr(model, standIn));
            view.name = name;
            view.transform.SetParent(player.transform, false);
            view.transform.localPosition = at;
            view.transform.localScale = scale;
            foreach (var c in view.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in view.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.gameObject.name.StartsWith("Accent")) r.sharedMaterial = material;
                else r.sharedMaterial = M("RobotAccent");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            view.SetActive(false);
            return view;
        }

        /// <summary>The cocoon and the net on the player prefab (PlayerController.CocoonView / NetView).</summary>
        internal static void AddHeldViews(GameObject player)
        {
            var pc = player.GetComponent<PlayerController>();
            pc.CocoonView = HeldView(player, "Cocoon", "cocoon", "web_sheet", Vector3.zero, Vector3.one, WebMaterial());
            pc.NetView = HeldView(player, "Net", "net", "web_sheet", Vector3.zero, Vector3.one, WebMaterial());
        }

        /// <summary>The sweeper leaves goo (its patch prefab); called for its prefab.</summary>
        static void GivePatch(GameObject robot, HazardView patch) => robot.GetComponent<RobotController>().PatchPrefab = patch;

        // The nurse's joints as Tools/Blender/nurse.py builds them, in the model's space (Unity: x = -Blender x, y = Blender z,
        // z = -Blender y): her left arm drags a body and swings the hammer, her right holds the syringe up.
        static readonly Vector3 NurseEye = new(0f, 1.62f, 0.14f);
        static readonly Vector3 NurseDragShoulder = new(-0.2f, 1.4f, 0f), NurseDragElbow = new(-0.235f, 1.12f, -0.01f), NurseDragHand = new(-0.24f, 0.84f, 0.04f);
        static readonly Vector3 NurseToolShoulder = new(0.2f, 1.4f, 0f), NurseToolElbow = new(0.25f, 1.13f, 0.02f), NurseToolHand = new(0.24f, 1.25f, 0.27f);

        /// <summary>
        /// One of the nurse's bodies (a <see cref="RobotBody"/> prefab from <paramref name="file"/>): the arm she drags with,
        /// the arm with the syringe, the hammer on her belt and the same hammer in her hand, the serum in its own colour.
        /// </summary>
        static RobotBody NurseBody(string name, string file) =>
            Prefab($"{ActorsBuilder.RobotBodies}/{name}.prefab", () => ActorsBuilder.RobotBodyRoot(name, file, "RobotBody", 0.32f, NurseEye, body =>
            {
                ActorsBuilder.DragArm(body, NurseDragShoulder, NurseDragElbow, NurseDragHand);
                ActorsBuilder.ToolArm(body, NurseToolShoulder, NurseToolElbow, NurseToolHand);
                ActorsBuilder.Weapon(body, "AccentHammerBelt", "AccentHammerHand");
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var part = r.gameObject.name;
                    if (part.StartsWith("Serum")) r.sharedMaterial = M("Goo");
                    else if (part.StartsWith("Bronze")) r.sharedMaterial = NurseSurface("NurseBronze", "steel", "8A6A44", 0.62f, 0.5f);
                    else if (part.StartsWith("Grey")) r.sharedMaterial = NurseSurface("NurseGrey", "powdercoat", "9C9EA1", 0.5f, 0.5f);
                    else if (part.StartsWith("Metal") || part.StartsWith("AccentHammer"))
                        r.sharedMaterial = NurseSurface("NurseGunmetal", "steel", "5E6166", 0.6f, 0.4f);
                    else if (part.StartsWith("Body")) r.sharedMaterial = NurseSurface("NurseEnamel", "gloss", "E6E2DA", 0.85f, 0.5f);
                    else if (part.StartsWith("Accent")) r.sharedMaterial = NurseSurface("NurseGraphite", "rubber", "2B2C30", 0.55f, 0.3f);
                }
            })).GetComponent<RobotBody>();

        /// <summary>
        /// The nurse's own make (made once, then tuned by hand — the builder never overwrites it), the palette the user
        /// chose on 2026-12-15: off-white enamel shells (`Body*`), a graphite latex under-suit, gloves and the cap's cross
        /// (`Accent*`), small aged-bronze trim (`Bronze*`: rims, rings, fittings, buttons, buckles, hubs), grey composite
        /// (`Grey*`: the fork), gunmetal (`Metal*`, the hammers). Stealth/Surface over our neutral surfaces at the small
        /// scale of a thing, <paramref name="wear"/> as a kept unit in long service (0 new … 1 years left); a robot is never
        /// worn by a room's floor or walls. Robots keep their make in every style (VisualStyles.Invariant).
        /// </summary>
        static Material NurseSurface(string name, string surface, string hex, float smoothness, float wear)
        {
            var path = $"{MaterialsDir}/Robots/{name}.mat";
            var have = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (have != null && have.shader != null && have.shader.name == "Stealth/Surface") return have;
            var m = FamiliesBuilder.LitAsset(path);
            SurfacesBuilder.SetSurface(m, surface, SurfacesBuilder.Hex(hex), wear: wear, thing: true);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_SheenVary", 0.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The nurse's own voice lines (Tools/Audio/nurse_voices.py → Art/Audio/Robots/Nurse/nurse_&lt;line&gt;_&lt;n&gt;.wav): a line
        /// set made once beside her sounds and given to her sound set when it has none; a line is filled with the takes on
        /// disk when it is empty or holds the first of them (new takes added to the script join it), and a line tuned by
        /// hand stays as it is.
        /// </summary>
        static void NurseLines(RobotSoundSet sounds)
        {
            if (sounds == null) return;
            var set = ConfigBuilder.TuningAsset<RobotLineSet>($"{ActorsBuilder.RobotPrefabs}/RobotNurseLines.asset");
            bool dirty = false;
            AudioClip[] Fill(AudioClip[] have, string line)
            {
                var takes = new System.Collections.Generic.List<AudioClip>();
                for (int i = 0; ; i++)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioBuilder.AudioDir}/Robots/Nurse/nurse_{line}_{i}.wav");
                    if (clip == null) break;
                    takes.Add(clip);
                }
                if (takes.Count == 0) Debug.LogWarning($"[Builder] No nurse lines «{line}»: run Tools/Audio/nurse_voices.py");
                have ??= new AudioClip[0];
                bool ours = have.Length < takes.Count;
                for (int i = 0; ours && i < have.Length; i++) ours = have[i] == takes[i];
                if (!ours) return have; // filled, or tuned by hand
                dirty = true;
                return takes.ToArray();
            }
            set.Spotted = Fill(set.Spotted, "spotted");
            set.Chase = Fill(set.Chase, "chase");
            set.Lost = Fill(set.Lost, "lost");
            set.Downed = Fill(set.Downed, "downed");
            set.Dragging = Fill(set.Dragging, "dragging");
            set.Bedded = Fill(set.Bedded, "bedded");
            set.Foe = Fill(set.Foe, "foe");
            set.Rounds = Fill(set.Rounds, "rounds");
            if (dirty) EditorUtility.SetDirty(set);
            if (sounds.Lines == null) { sounds.Lines = set; EditorUtility.SetDirty(sounds); }
        }

        /// <summary>She is silent standing; her wheel and parts are heard in full at this speed (her chase is 3.6 m/s), m/s.</summary>
        const float NurseRollFull = 3.2f;

        /// <summary>
        /// The nurse's own body sounds (Tools/Audio/nurse_sounds.py): her wheel and parts heard only while she rolls (no hum
        /// standing), her arm's joints for the windup and the thrust, in place of the generic motor and the common servo
        /// and whoosh. Fills a sound set made before they existed; a clip set by hand (anything but the generic motor or an
        /// empty slot) stays.
        /// </summary>
        static void NurseSounds(RobotSoundSet sounds)
        {
            if (sounds == null) return;
            bool dirty = false;
            AudioClip Own(AudioClip have, AudioClip generic, string path)
            {
                if (have != null && have != generic) return have;
                var clip = AudioBuilder.Clip(path);
                if (clip == null || clip == have) return have;
                dirty = true;
                return clip;
            }
            var motor = Own(sounds.Motor, AudioBuilder.Bank.RobotMotor, "Robots/Nurse/motor_nurse");
            // her own motor is heard only while she rolls (set with it: a speed tuned by hand on her own motor stays)
            if (motor != sounds.Motor) sounds.MotorFullSpeed = NurseRollFull;
            sounds.Motor = motor;
            sounds.Windup = Own(sounds.Windup, null, "Robots/Nurse/nurse_windup");
            sounds.Strike = Own(sounds.Strike, null, "Robots/Nurse/nurse_strike");
            if (dirty) EditorUtility.SetDirty(sounds);
        }

        /// <summary>The new kinds' prefabs. <paramref name="robot"/>: registers a prefab for a kind (BuildActors' Robot).</summary>
        internal static void BuildDangerRobots(Action<RobotKind, string, Func<GameObject>> robot, Action<RobotKind, string, Func<GameObject>> look, RadioRipple ripple, Stealth.Items.ItemVisuals visuals, HazardView goo, HazardView smoke, HazardView gas)
        {
            robot(RobotKind.Warden, ActorsBuilder.RobotPrefabs + "/RobotWarden.prefab", () => ActorsBuilder.MobileRobot("RobotWarden", ModelOr("robot_warden", "robot_worker"), "WorkerBody", 0.4f, new Vector3(0, 1.2f, 0.27f), ripple, (s, t, anim) =>
            {
                s.ViewDistance = 9f; s.ViewAngle = 90f; s.DetectionSpeed = 0.5f; s.HearingMultiplier = 0.4f;
                t.CanAttack = false; t.WarningTime = 3f; t.AlarmRadius = 35f; // staff: takes fright, then reports
                t.CanUseStairs = false;
                t.PatrolSpeed = 1.5f; t.InvestigateSpeed = 1.8f; t.ChaseSpeed = 1.8f;
                t.Role = RobotRole.Warden; t.RolePeriod = 12f; t.RoleRadius = 14f; t.RoleLimit = 3; // three locks (set again or hung) per charge, then off to a charging dock
            }));
            robot(RobotKind.Repairman, ActorsBuilder.RobotPrefabs + "/RobotRepairman.prefab", () => ActorsBuilder.MobileRobot("RobotRepairman", ModelOr("robot_repairman", "robot_thumper"), "WorkerBody", 0.4f, new Vector3(0.15f, 0.58f, 0.22f), ripple, (s, t, anim) =>
            {
                s.ViewDistance = 8f; s.ViewAngle = 90f; s.DetectionSpeed = 0.45f; s.HearingMultiplier = 0f; // only eyes: deaf to the players
                t.CanAttack = false; t.WarningTime = 3f; t.AlarmRadius = 35f;
                t.PatrolSpeed = 1.6f; t.InvestigateSpeed = 2f; t.ChaseSpeed = 2f;
                t.Role = RobotRole.Repairman; t.RolePeriod = 10f; t.RoleRadius = 18f;
            }));
            robot(RobotKind.Smoker, ActorsBuilder.RobotPrefabs + "/RobotSmoker.prefab", () =>
            {
                var go = ActorsBuilder.MobileRobot("RobotSmoker", ModelOr("robot_smoker", "robot_sweeper"), "SweeperBody", 0.45f, new Vector3(0, 0.8f, 0.3f), ripple, (s, t, anim) =>
                {
                    s.HasEyes = false; s.HearingMultiplier = 0f; // it senses nothing: it only smokes
                    t.CanAttack = false; t.CanUseStairs = false;
                    t.PatrolSpeed = 1.2f; t.InvestigateSpeed = 1.2f; t.ChaseSpeed = 1.2f;
                    t.PatrolWaitMin = 1f; t.PatrolWaitMax = 3f;
                    t.Role = RobotRole.Smoker; t.RolePeriod = 22f; t.RoleRadius = 3.5f; t.RoleDuration = 14f;
                });
                GivePatch(go, smoke);
                return go;
            });
            // a floor washer gone wrong: it notices nobody, rolls about the house and now and then leaves a puddle of the
            // sticky goo it should have mopped up
            robot(RobotKind.Polluter, ActorsBuilder.RobotPrefabs + "/RobotPolluter.prefab", () =>
            {
                var go = ActorsBuilder.MobileRobot("RobotPolluter", ModelOr("robot_polluter", "robot_sweeper"), "SweeperBody", 0.42f, new Vector3(0, 0.6f, 0.3f), ripple, (s, t, anim) =>
                {
                    s.HasEyes = false; s.HearingMultiplier = 0f; // it senses nothing
                    t.CanAttack = false; t.CanUseStairs = false;
                    t.PatrolSpeed = 1.3f; t.InvestigateSpeed = 1.3f; t.ChaseSpeed = 1.3f;
                    t.PatrolWaitMin = 1f; t.PatrolWaitMax = 3f;
                    t.Role = RobotRole.Mopper; t.RolePeriod = 9f; t.RoleRadius = 1.4f; t.RoleDuration = 35f;
                });
                GivePatch(go, goo);
                // what leaks out of it is the puddles' own goo
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.gameObject.name.StartsWith("Goo")) r.sharedMaterial = M("Goo");
                return go;
            });
            // The nurse is made of parts (Docs/RobotComposition.md) and has three looks, all on one wheel (Tools/Blender/nurse.py):
            // the uniform (robot_nurse), the corset (robot_nurse_corset) and the micro dress (robot_nurse_micro). Each look is a shell with its own body; the
            // behaviour, the animation and the sounds are the same assets. Which one a nurse is — GameManager.RobotLooks.
            var nurseBody = NurseBody("RobotNurseBody", ModelOr("robot_nurse", "robot_guard"));
            var corsetBody = NurseBody("RobotNurseCorsetBody", ModelOr("robot_nurse_corset", "robot_nurse"));
            var microBody = NurseBody("RobotNurseMicroBody", ModelOr("robot_nurse_micro", "robot_nurse_corset"));
            var nurse = ActorsBuilder.RobotDefinitionAsset("RobotNurse", nurseBody, RobotKind.Nurse, (s, t, anim) =>
            {
                s.ViewDistance = 11f; s.ViewAngle = 110f; s.DetectionSpeed = 0.6f; s.HearingMultiplier = 0.6f;
                t.CanUseStairs = false;
                t.PatrolSpeed = 1.6f; t.InvestigateSpeed = 2.6f; t.ChaseSpeed = 3.6f;
                t.Attack = AttackKind.Sedate; t.CarriesPlayers = true; // the patient is put to sleep and dragged to a bed of her bay
                t.DragGrip = new Vector3(-0.3f, 0.9f, -0.3f);
                // a renegade with a bay of her own; a servant seen dragging a player gets the hammer, and so do the rest after
                t.KeepsToRoom = true; t.FightsServants = true;
            }, sounds =>
            {
                sounds.Motor = AudioBuilder.Clip("Robots/Nurse/motor_nurse");
                sounds.MotorFullSpeed = NurseRollFull;
                sounds.Windup = AudioBuilder.Clip("Robots/Nurse/nurse_windup");
                sounds.Strike = AudioBuilder.Clip("Robots/Nurse/nurse_strike");
                sounds.Steps = Stealth.Audio.AudioRules.StepOf(RobotKind.Nurse);
                sounds.VoicePitch = Stealth.Audio.AudioRules.VoicePitch(RobotKind.Nurse);
            });
            NurseLines(nurse.Sounds);
            NurseSounds(nurse.Sounds);
            robot(RobotKind.Nurse, ActorsBuilder.RobotPrefabs + "/RobotNurse.prefab", () => ActorsBuilder.RobotShell("RobotNurse", nurse, ripple, visuals));
            var corset = ActorsBuilder.RobotLookAsset("RobotNurseCorset", nurse, corsetBody);
            look(RobotKind.Nurse, ActorsBuilder.RobotPrefabs + "/RobotNurseCorset.prefab", () => ActorsBuilder.RobotShell("RobotNurseCorset", corset, ripple, visuals));
            var micro = ActorsBuilder.RobotLookAsset("RobotNurseMicro", nurse, microBody);
            look(RobotKind.Nurse, ActorsBuilder.RobotPrefabs + "/RobotNurseMicro.prefab", () => ActorsBuilder.RobotShell("RobotNurseMicro", micro, ripple, visuals));
            robot(RobotKind.Mimic, ActorsBuilder.RobotPrefabs + "/RobotMimic.prefab", () =>
            {
                var go = ActorsBuilder.MobileRobot("RobotMimic", ModelOr("robot_mimic", "robot_thumper"), "WorkerBody", 0.42f, new Vector3(0, 0.49f, 0.29f), ripple, (s, t, anim) =>
                {
                    s.ViewDistance = 9f; s.ViewAngle = 120f; s.DetectionSpeed = 0.8f; s.HearingMultiplier = 0.4f;
                    t.PatrolSpeed = 1.8f; t.InvestigateSpeed = 3f; t.ChaseSpeed = 4.4f; t.LoseTargetAfter = 3f;
                    t.WarningTime = 0.5f; t.AlarmHuntTime = 6f; // it wakes fast and soon freezes again somewhere else
                    t.Role = RobotRole.Mimic;
                });
                go.AddComponent<MimicBait>().Robot = go.GetComponent<RobotController>();
                // painted as the crate it passes for (the Crate prop: wood and metal), not as a robot
                var crate = go.GetComponent<RobotAnimator>().Model;
                foreach (var r in crate.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = r.gameObject.name;
                    if (n.StartsWith("Sensor") || r.transform.parent != null && r.transform.parent.name.StartsWith("Sensor")) continue;
                    if (n.StartsWith("Accent")) r.sharedMaterial = M("Metal");
                    else if (n.StartsWith("Body")) r.sharedMaterial = M("Wood");
                }
                // a crate does not hum
                foreach (var loop in go.GetComponents<Stealth.Audio.LoopSound>())
                {
                    var source = loop.Source;
                    Object.DestroyImmediate(loop, true); // first: it requires its source, which could not go before it
                    if (source != null) Object.DestroyImmediate(source, true);
                }
                return go;
            });
            robot(RobotKind.Salesman, ActorsBuilder.RobotPrefabs + "/RobotSalesman.prefab", () => ActorsBuilder.MobileRobot("RobotSalesman", ModelOr("robot_salesman", "robot_listener"), "ListenerBody", 0.4f, new Vector3(0, 1.52f, 0.18f), ripple, (s, t, anim) =>
            {
                s.ViewDistance = 12f; s.ViewAngle = 120f; s.DetectionSpeed = 0.9f; s.HearingMultiplier = 0.5f;
                t.CanUseStairs = false;
                t.PatrolSpeed = 1.6f; t.InvestigateSpeed = 3f; t.ChaseSpeed = 4.2f; t.LoseTargetAfter = 6f; t.WarningTime = 0.8f;
                t.Attack = AttackKind.Pester; t.AttackRange = 2.5f; t.AttackCooldown = 2.2f; t.RoleRadius = 14f; // how far its talk carries
            }));
            robot(RobotKind.Gunner, ActorsBuilder.RobotPrefabs + "/RobotGunner.prefab", () =>
            {
                var go = ActorsBuilder.MobileRobot("RobotGunner", ModelOr("robot_gunner", "robot_guard"), "RobotBody", 0.45f, new Vector3(0, 1.84f, 0.29f), ripple, (s, t, anim) =>
                {
                    anim.Bob = 0.06f;
                    s.ViewDistance = 15f; s.ViewAngle = 100f; s.DetectionSpeed = 0.7f;
                    t.PatrolSpeed = 1.8f; t.InvestigateSpeed = 2.8f; t.ChaseSpeed = 3.6f;
                    t.Attack = AttackKind.Shoot; t.AttackRange = 11f; t.AttackCooldown = 2.8f; // break the line of sight between shots
                    // a rotary gun: a 5 s burst into the point its aim stopped on, then off to a dock to reload (MinigunRules)
                    t.BurstTime = 5f; t.BurstRate = 12f; t.BurstSpread = 0.35f; t.AttacksPerCharge = 1; t.RechargeTime = 20f;
                    t.CarriesPlayers = true;
                    t.AlarmOnDetect = true; // a guard: a chase sounds the house's alarm
                    t.DragGrip = new Vector3(-0.45f, 0.85f, -0.35f);
                });
                // the gun is its right forearm: it drags with the left arm, the fist (S16_Derelict.gunner — sh, el, the fist at Blender +x)
                ActorsBuilder.DragArm(go, new Vector3(-0.44f, 1.58f, 0f), new Vector3(-0.5f, 1.18f, 0.06f), new Vector3(-0.5f, 0.8f, 0.13f));
                var rc = go.GetComponent<RobotController>();
                // the gun arm aims itself (RobotGun): the shoulder and elbow of S16_Derelict.gunner's right arm, the gun's axis
                // along +Z at x 0.5, y 1.1, the muzzle ring's face at z 0.99 (Blender -x and -y: the import mirrors X)
                rc.Gun = GunArm(go, shoulder: new Vector3(0.44f, 1.58f, 0f), elbow: new Vector3(0.5f, 1.12f, 0.18f), axis: new Vector3(0.5f, 1.1f, 0f), muzzleZ: 0.99f);
                var muzzle = rc.Gun.Muzzle.gameObject;
                rc.Muzzle = muzzle.transform;
                var tracer = Child(muzzle.transform, "Tracer").AddComponent<LineRenderer>();
                tracer.sharedMaterial = M("Tracer");
                tracer.widthMultiplier = 0.03f;
                tracer.positionCount = 2;
                tracer.useWorldSpace = false;
                tracer.SetPosition(0, Vector3.zero);
                tracer.SetPosition(1, Vector3.forward * 11f);
                tracer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tracer.enabled = false;
                rc.Tracer = tracer;
                return go;
            });
            robot(RobotKind.Driller, ActorsBuilder.RobotPrefabs + "/RobotDriller.prefab", () => ActorsBuilder.MobileRobot("RobotDriller", ModelOr("robot_driller", "robot_thumper"), "ThumperBody", 0.6f, new Vector3(0, 1.15f, 0.23f), ripple, (s, t, anim) =>
            {
                s.ViewDistance = 10f; s.ViewAngle = 90f; s.DetectionSpeed = 0.6f; s.HearingMultiplier = 0.6f;
                t.CanUseStairs = false;
                t.PatrolSpeed = 1.2f; t.InvestigateSpeed = 2.4f; t.ChaseSpeed = 3.4f; t.AttackRange = 1.9f;
                t.Role = RobotRole.Driller; t.RoleRadius = 2.2f; t.RoleLimit = 4; // how far ahead a door or a wall is broken; walls per house
            }));
            robot(RobotKind.Exterminator, ActorsBuilder.RobotPrefabs + "/RobotExterminator.prefab", () =>
            {
                var go = ActorsBuilder.MobileRobot("RobotExterminator", ModelOr("robot_exterminator", "robot_thumper"), "SweeperBody", 0.5f, new Vector3(0, 1.04f, 0.27f), ripple, (s, t, anim) =>
                {
                    s.ViewDistance = 9f; s.ViewAngle = 110f; s.DetectionSpeed = 0.6f; s.HearingMultiplier = 0.4f;
                    t.CanUseStairs = false;
                    t.PatrolSpeed = 1.1f; t.InvestigateSpeed = 1.8f; t.ChaseSpeed = 2.4f;
                    t.Attack = AttackKind.Gas; t.AttackRange = 5f; t.AttackCooldown = 9f; t.RoleRadius = 5.5f; t.RoleDuration = 12f;
                });
                GivePatch(go, gas);
                return go;
            });
            robot(RobotKind.Banshee, ActorsBuilder.RobotPrefabs + "/RobotBanshee.prefab", () => ActorsBuilder.MobileRobot("RobotBanshee", ModelOr("robot_banshee", "robot_listener"), "ListenerBody", 0.33f, new Vector3(0, 1.8f, 0.22f), ripple, (s, t, anim) =>
            {
                s.HasEyes = false; s.HearingMultiplier = 1.4f; // blind: it comes to what it hears
                t.HoverHeight = 0.3f;
                t.PatrolSpeed = 1.4f; t.InvestigateSpeed = 3f; t.ChaseSpeed = 3.8f;
                t.Attack = AttackKind.Shriek; t.AttackRange = 6f; t.AttackCooldown = 7f; t.RoleRadius = 8f; t.RoleDuration = 3.5f;
            }));
            // (it drags with the right arm, the three-claw clamp: S16_Derelict.maniac — sh, el, the claws' middle at Blender -x)
            robot(RobotKind.Maniac, ActorsBuilder.RobotPrefabs + "/RobotManiac.prefab", () => ActorsBuilder.DragArm(ActorsBuilder.MobileRobot("RobotManiac", ModelOr("robot_maniac", "robot_guard"), "ThumperBody", 0.4f, new Vector3(0, 1.735f, 0.37f), ripple, (s, t, anim) =>
            {
                s.ViewDistance = 13f; s.ViewAngle = 110f; s.DetectionSpeed = 0.8f; s.HearingMultiplier = 0.5f;
                t.PatrolSpeed = 1.7f; t.InvestigateSpeed = 2.8f; t.ChaseSpeed = 4.3f; t.AttackRange = 1.6f;
                t.Role = RobotRole.Maniac; t.RolePeriod = 25f; t.RoleRadius = 6f; // how well it knows where its prey is
                t.CarriesPlayers = true;
                t.DragGrip = new Vector3(0.3f, 0.7f, -0.35f);
            }), new Vector3(0.34f, 1.6f, 0.08f), new Vector3(0.38f, 1.18f, 0.1f), new Vector3(0.34f, 0.64f, 0.21f)));
            robot(RobotKind.Relay, ActorsBuilder.SensorPrefabs + "/SensorRelay.prefab", () => ActorsBuilder.Device<LureRelay>("SensorRelay", ModelOr("robot_relay", "sensor_lidar"), "TurretBody", false, false, (root, r) =>
            {
                r.Profile = ConfigBuilder.Profile<RelayProfile>("SensorRelay", p => p.ForgetRate = 1f);
                // the loudspeaker plays a teammate's recorded words: a player's voice, made tinny (no lows, a little grit)
                r.Voice = AudioBuilder.AddVoice(root.transform);
                r.Voice.transform.localPosition = r.Point.localPosition;
                var tinny = r.Voice.gameObject.AddComponent<AudioHighPassFilter>();
                tinny.cutoffFrequency = 650f;
                tinny.highpassResonanceQ = 1.6f;
                r.Voice.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = 0.3f;
            }));
        }
    }
}
