using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Stealth.Configs;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Our takes beside ready-made humanoid clips (Art/External/Animations: free libraries, see CREDITS.md): each pair at
    /// four moments from two sides in three rows — the library's own mannequin playing its clip (what the pose is), one of
    /// our people playing the same clip (do our bones carry it?), our person playing our take →
    /// Logs/poses/_reference/&lt;pair&gt;/; and in Logs/poses/_reference/compare.txt how far our person's limbs point from the
    /// mannequin's on the same clip (a skeleton or an Avatar set up wrong shows here) and the joints' angles of our take
    /// against the reference as the Avatar's muscles. Clips are played through the Animator (a playable graph), as the
    /// game plays them: AnimationClip.SampleAnimation moved a humanoid's root and left every limb where it was.
    /// Menu <b>Stealth → Human Reference Pictures</b>, or
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.HumanReferenceSheet.Batch -logFile Logs/reference.log</c>
    /// (HUMAN_REF_WHO=backend|qa|sysadmin|designer).
    /// </summary>
    public static class HumanReferenceSheet
    {
        const string Library = "Assets/_Game/Art/External/Animations";
        const string OurTakes = "Assets/_Game/Art/Models/Humans/human_sysadmin.fbx";
        const int Width = 420, Height = 560;
        static readonly float[] Moments = { 0f, 0.25f, 0.5f, 0.75f };
        static readonly string[] Rows = { "mannequin", "ours_their_clip", "ours_our_take" };

        /// <summary>(our take, the reference clip's name; the first found in the libraries is taken).</summary>
        static readonly (string Ours, string Theirs)[] Pairs =
        {
            ("Idle", "Idle_Loop"), ("Walk", "Walk_Loop"), ("Run", "Jog_Fwd_Loop"), ("Run", "Sprint_Loop"),
            ("CrouchIdle", "Crouch_Idle_Loop"), ("CrouchWalk", "Crouch_Fwd_Loop"), ("Sit", "Sitting_Idle_Loop"), ("Sit", "Driving_Loop"),
            ("Down", "Death01"), ("Terminal", "Interact"), ("Work", "Fixing_Kneeling"), ("Work", "PickUp_Table"), ("Climb", "ClimbUp_1m"),
        };

        /// <summary>The limbs measured between two figures: from a bone to the next.</summary>
        static readonly (HumanBodyBones From, HumanBodyBones To)[] Limbs =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Head), (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
            (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes),
        };

        [MenuItem("Stealth/Human Reference Pictures")]
        public static void Render()
        {
            var theirs = new List<AnimationClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Library }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter imp && imp.animationType != ModelImporterAnimationType.Human)
                {
                    imp.animationType = ModelImporterAnimationType.Human;       // (bones mapped by their names: these rigs are made for it)
                    imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    imp.importAnimation = true;
                    imp.SaveAndReimport();
                }
                var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                var avatar = assets.OfType<Avatar>().FirstOrDefault();
                var clips = assets.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
                Debug.Log($"[Reference] {path}: avatar {(avatar != null && avatar.isValid && avatar.isHuman ? "humanoid" : "NOT humanoid")}, {clips.Length} clips, humanoid {clips.Count(c => c.humanMotion)}");
                theirs.AddRange(clips.Where(c => c.humanMotion));
            }
            var ours = AssetDatabase.LoadAllAssetsAtPath(OurTakes).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            string who = System.Environment.GetEnvironmentVariable("HUMAN_REF_WHO") ?? "backend";
            var humans = Resources.Load<GameConfig>(GameConfig.ResourcePath).Styles.PlayerHumans;
            var prefab = humans.FirstOrDefault(h => h != null && h.name.ToLowerInvariant().EndsWith(who)) ?? humans.First(h => h != null);
            string root = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poses", "_reference");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);

            ShaderUtil.allowAsyncCompilation = false;                   // (a figure's first picture came out in the placeholder's purple)
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(40f, 200f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.45f;
            fill.transform.rotation = Quaternion.Euler(20f, 40f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 2f;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.fieldOfView = 30f;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            // the library's own figure, shown in turn with ours
            var models = new Dictionary<string, (GameObject Go, Animator Animator)>();
            (GameObject Go, Animator Animator) Mannequin(AnimationClip clip)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                if (!models.TryGetValue(path, out var m))
                {
                    var made = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    var an = made.GetComponent<Animator>();
                    if (an == null) an = made.AddComponent<Animator>();
                    an.avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                    an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    an.applyRootMotion = false;
                    foreach (var r in made.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = r.updateWhenOffscreen = true;
                    models[path] = m = (made, an);
                }
                return m;
            }

            var go = Object.Instantiate(prefab);
            var rig = go.GetComponent<HumanRig>();
            var animator = rig.Animator;
            var ik = animator.GetComponent<HumanIK>();
            if (ik != null) ik.enabled = false;
            var dept = (Department)System.Array.IndexOf(humans, prefab);
            PlayerLooks.Paint(go.transform, (int)dept, dept);
            // (several pictures in one editor frame: without this the skin is posed once a frame, and every picture showed the first pose)
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.forceMatrixRecalculationPerRender = r.updateWhenOffscreen = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;                  // (the clips come by a playable graph, one at a time)
            var handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var helpers = new[] { "UntwistForearms", "HalveArmRoots" }.Select(n => typeof(HumanRig).GetMethod(n, BindingFlags.Instance | BindingFlags.NonPublic)).Where(m => m != null).ToArray();
            var report = new StringBuilder();
            report.AppendLine($"Our takes against ready-made humanoid clips, on {prefab.name}.");
            report.AppendLine($"\"limbs apart\": the angle between a limb of our person and the same limb of the library's mannequin, both playing the reference clip (mean / worst of {Moments.Length} moments) - small if our skeleton carries the clip.");
            report.AppendLine("Then our take against the reference, both on our person: degrees of the Avatar's muscles over their default ranges, the mean of the moments; + / - as the muscle's name says.");

            foreach (var (oursName, theirsName) in Pairs)
            {
                var a = ours.FirstOrDefault(c => c.name == oursName);
                var b = theirs.FirstOrDefault(c => c.name.Split('|').Last() == theirsName);     // ("Armature|Idle_Loop": by its own name, not by its end — Crouch_Idle_Loop ends so too)
                if (a == null || b == null)
                {
                    report.AppendLine($"\n== {oursName} / {theirsName}: {(a == null ? "no take of ours" : "no such reference clip")}");
                    continue;
                }
                string dir = Path.Combine(root, $"{oursName}__{theirsName}");
                Directory.CreateDirectory(dir);
                var mean = new[] { new float[HumanTrait.MuscleCount], new float[HumanTrait.MuscleCount] };
                var height = new float[2];
                var model = Mannequin(b);
                var apart = new float[Limbs.Length];
                var worst = new float[Limbs.Length];
                // rows: 0 the mannequin with its clip, 1 our person with that clip, 2 our person with our take
                for (int row = 0; row < 3; row++)
                {
                    var clip = row == 2 ? a : b;
                    for (int m = 0; m < Moments.Length; m++)
                    {
                        foreach (var other in models.Values) other.Go.SetActive(other.Go == model.Go);
                        go.SetActive(true);
                        float time = Moments[m] * clip.length;
                        if (row != 2) Play(model.Animator, model.Go, clip, time);
                        if (row != 0)
                        {
                            Play(animator, go, clip, time);
                            foreach (var helper in helpers) helper.Invoke(rig, null);
                            var pose = new HumanPose();
                            handler.GetHumanPose(ref pose);
                            int side = row == 2 ? 0 : 1;
                            for (int i = 0; i < HumanTrait.MuscleCount; i++) mean[side][i] += Degrees(i, pose.muscles[i]) / Moments.Length;
                            height[side] += animator.GetBoneTransform(HumanBodyBones.Hips).position.y / Moments.Length;
                        }
                        if (row == 1)
                            for (int i = 0; i < Limbs.Length; i++)
                            {
                                float angle = Vector3.Angle(Way(animator, Limbs[i]), Way(model.Animator, Limbs[i]));
                                apart[i] += angle / Moments.Length;
                                worst[i] = Mathf.Max(worst[i], angle);
                            }
                        var actor = row == 0 ? model.Animator : animator;
                        model.Go.SetActive(row == 0);
                        go.SetActive(row != 0);
                        // the figure kept in the frame whatever the clip's root does
                        var hips = actor.GetBoneTransform(HumanBodyBones.Hips).position;
                        var look = new Vector3(hips.x, Mathf.Max(0.45f, hips.y * 0.95f), hips.z);
                        for (int view = 0; view < 2; view++)
                        {
                            cam.transform.position = look + (view == 0 ? new Vector3(1.9f, 0.5f, 3.6f) : new Vector3(4.2f, 0.2f, 0f));
                            cam.transform.LookAt(look);
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                            tex.Apply();
                            RenderTexture.active = null;
                            File.WriteAllBytes(Path.Combine(dir, $"{(view == 0 ? "a" : "b")}_{row}_{Rows[row]}_{m}.png"), tex.EncodeToPNG());
                        }
                    }
                }
                report.AppendLine($"\n== {oursName} / {theirsName}: limbs apart, our person on the reference clip against the mannequin (mean/worst, degrees)");
                report.AppendLine("   " + string.Join("  ", Limbs.Select((l, i) => $"{l.From}>{l.To} {apart[i]:0}/{worst[i]:0}")));
                // the pose in plain measures over the whole clip (16 moments): what a take's parameters are set from
                report.AppendLine("   measure (min / mean / max over the clip)            our take              the reference");
                var measured = new[] { a, b }.Select(clip => Enumerable.Range(0, 16).Select(k =>
                {
                    Play(animator, go, clip, k / 16f * clip.length);
                    return Measures(animator);
                }).ToArray()).ToArray();
                for (int i = 0; i < MeasureNames.Length; i++)
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "   {0,-46} {1,6:0.0} /{2,6:0.0} /{3,6:0.0}   {4,6:0.0} /{5,6:0.0} /{6,6:0.0}", MeasureNames[i],
                        measured[0].Min(m => m[i]), measured[0].Average(m => m[i]), measured[0].Max(m => m[i]),
                        measured[1].Min(m => m[i]), measured[1].Average(m => m[i]), measured[1].Max(m => m[i])));
                report.AppendLine($"   our take ({a.length:0.00} s) against the reference ({b.length:0.00} s), both on our person; the hips' height {height[0]:0.00} / {height[1]:0.00}");
                foreach (int i in Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => !HumanTrait.MuscleName[i].Contains("Thumb") && !HumanTrait.MuscleName[i].Contains("Index") && !HumanTrait.MuscleName[i].Contains("Middle")
                             && !HumanTrait.MuscleName[i].Contains("Ring") && !HumanTrait.MuscleName[i].Contains("Little") && !HumanTrait.MuscleName[i].Contains("Eye") && !HumanTrait.MuscleName[i].Contains("Jaw"))
                             .OrderByDescending(i => Mathf.Abs(mean[0][i] - mean[1][i])).Take(14))
                    report.AppendLine(string.Format(CultureInfo.InvariantCulture, "  {0,-32} ours {1,6:0}   theirs {2,6:0}   apart {3,6:0}", HumanTrait.MuscleName[i], mean[0][i], mean[1][i], mean[0][i] - mean[1][i]));
            }
            File.WriteAllText(Path.Combine(root, "compare.txt"), report.ToString());
            File.WriteAllLines(Path.Combine(root, "clips.txt"), theirs.Select(c => $"{c.name}\t{c.length:0.00}"));
            Debug.Log($"[Reference] {Pairs.Length} pairs in {root}");
            handler.Dispose();
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        static readonly string[] MeasureNames =
        {
            "feet apart, ankle to ankle sideways, cm", "feet apart fore and aft, left ahead +, cm", "left foot turned out, deg", "left knee bent, deg", "left thigh forward, deg",
            "hips' height, cm", "trunk leaning forward (hips to neck), deg", "trunk turned (shoulders against hips), deg",
            "left upper arm away from the body, deg", "left upper arm forward, deg", "left elbow bent, deg",
            "left hand off the body's middle sideways, cm", "left hand ahead of the hips, cm", "left hand under the shoulder, cm",
            "right upper arm away from the body, deg", "right upper arm forward, deg", "right elbow bent, deg",
            "head leaning forward (neck to head), deg",
        };

        /// <summary>A pose in plain measures (the figure faces +Z over the origin — <see cref="Play"/>): MeasureNames.</summary>
        static float[] Measures(Animator an)
        {
            Vector3 At(HumanBodyBones bone) => an.GetBoneTransform(bone).position;
            float Out(Vector3 v, float side) => Mathf.Atan2(v.x * side, -v.y) * Mathf.Rad2Deg;      // away from the body, from hanging down
            float Fwd(Vector3 v) => Mathf.Atan2(v.z, -v.y) * Mathf.Rad2Deg;
            var hips = At(HumanBodyBones.Hips);
            var armL = At(HumanBodyBones.LeftLowerArm) - At(HumanBodyBones.LeftUpperArm);
            var armR = At(HumanBodyBones.RightLowerArm) - At(HumanBodyBones.RightUpperArm);
            var foreL = At(HumanBodyBones.LeftHand) - At(HumanBodyBones.LeftLowerArm);
            var foreR = At(HumanBodyBones.RightHand) - At(HumanBodyBones.RightLowerArm);
            var thigh = At(HumanBodyBones.LeftLowerLeg) - At(HumanBodyBones.LeftUpperLeg);
            var shin = At(HumanBodyBones.LeftFoot) - At(HumanBodyBones.LeftLowerLeg);
            var foot = At(HumanBodyBones.LeftToes) - At(HumanBodyBones.LeftFoot);
            var trunk = At(HumanBodyBones.Neck) - hips;
            var head = At(HumanBodyBones.Head) - At(HumanBodyBones.Neck);
            var shoulders = At(HumanBodyBones.RightUpperArm) - At(HumanBodyBones.LeftUpperArm);
            return new[]
            {
                (At(HumanBodyBones.RightFoot).x - At(HumanBodyBones.LeftFoot).x) * -100f * Mathf.Sign(At(HumanBodyBones.RightUpperLeg).x - At(HumanBodyBones.LeftUpperLeg).x) * -1f,
                (At(HumanBodyBones.LeftFoot).z - At(HumanBodyBones.RightFoot).z) * 100f,
                Mathf.Atan2(foot.x * Mathf.Sign(At(HumanBodyBones.LeftUpperLeg).x), foot.z) * Mathf.Rad2Deg,
                Vector3.Angle(thigh, shin), Fwd(thigh),
                hips.y * 100f, Mathf.Atan2(trunk.z, trunk.y) * Mathf.Rad2Deg, Mathf.Atan2(shoulders.z, shoulders.x) * Mathf.Rad2Deg,
                Out(armL, Mathf.Sign(At(HumanBodyBones.LeftUpperArm).x)), Fwd(armL), Vector3.Angle(armL, foreL),
                Mathf.Abs(At(HumanBodyBones.LeftHand).x) * 100f, (At(HumanBodyBones.LeftHand).z - hips.z) * 100f, (At(HumanBodyBones.LeftUpperArm).y - At(HumanBodyBones.LeftHand).y) * 100f,
                Out(armR, Mathf.Sign(At(HumanBodyBones.RightUpperArm).x)), Fwd(armR), Vector3.Angle(armR, foreR),
                Mathf.Atan2(head.z, head.y) * Mathf.Rad2Deg,
            };
        }

        static Vector3 Way(Animator animator, (HumanBodyBones From, HumanBodyBones To) limb)
        {
            var from = animator.GetBoneTransform(limb.From);
            var to = animator.GetBoneTransform(limb.To);
            return from == null || to == null ? Vector3.up : (to.position - from.position).normalized;
        }

        /// <summary>
        /// A clip's moment on a figure, through its Animator (the Avatar's retargeting, as the game plays it), the figure
        /// then turned about the vertical to face +Z and set over the origin — whatever the clip's root or the model's own
        /// turn in its prefab does (our takes come out facing the other way than a library's).
        /// </summary>
        static void Play(Animator animator, GameObject figure, AnimationClip clip, float time)
        {
            figure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var graph = PlayableGraph.Create("reference");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "out", animator).SetSourcePlayable(playable);
            graph.Play();
            graph.Evaluate(0f);
            graph.Evaluate(time);                                       // (the time set on the playable alone left every moment the clip's first frame)
            graph.Destroy();
            var left = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var right = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (left == null || right == null) return;
            var across = right.position - left.position;
            figure.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(across.z, across.x) * Mathf.Rad2Deg, 0f);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            figure.transform.position -= new Vector3(hips.x, 0f, hips.z);
        }

        /// <summary>A muscle's value (-1…1 over its range) as degrees from the Avatar's neutral pose.</summary>
        static float Degrees(int muscle, float value) =>
            value >= 0f ? value * HumanTrait.GetMuscleDefaultMax(muscle) : -value * HumanTrait.GetMuscleDefaultMin(muscle);

        /// <summary>Batch entry: the pictures, then quit.</summary>
        public static void Batch()
        {
            try
            {
                Render();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Reference] " + e);
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.Exit(0);
        }
    }
}
