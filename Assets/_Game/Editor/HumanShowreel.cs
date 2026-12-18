using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A film of a rigged human for a look without the game: the person played by its own Animator and <see cref="HumanRig"/>
    /// (the layers, the IK and everything the rig does after the animation, frame by frame as in the game) in an empty lit
    /// scene — a turntable, the face, the walks, a ladder (the game's own model, the hands and feet on its rungs), a thing
    /// carried, the first-person view of the own body with a thing in the hand, the busy takes, the character editor's sliders
    /// swept (shape_*), the wardrobe. Frames go to
    /// Logs/showreel/&lt;who&gt;/&lt;clip&gt;/f_0001.png … (Tools/human_showreel.sh makes the films of them with ffmpeg).
    /// Menu Stealth → Human Showreel, or in batch with graphics:
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.HumanShowreel.Batch</c>;
    /// env WHO=sysadmin (the person), ONLY=ladder_side,own_tool (these clips), STILL=1 (three frames of every clip: a quick look).
    /// </summary>
    public static class HumanShowreel
    {
        const int Width = 1280, Height = 720, Fps = 30;
        const float Dt = 1f / Fps;

        /// <summary>The person on the stage and what drives it a frame at a time.</summary>
        sealed class Stage
        {
            public GameObject Go;
            public HumanRig Rig;
            public Animator Animator;
            public Camera Cam;
            public float Speed, Climb, Pitch, Yaw;
            public bool Crouch, Down, Sit, Hold;
            public BodyPose Pose;
            public float Size => Go.transform.lossyScale.y;

            public void Step(float dt)
            {
                Rig.Pose(Speed, Crouch, Down, Pitch, Sit, Pose, Climb, Hold, Yaw);
                Rig.Settle();
                // (the rig damps these by the game's clock, which stands still here)
                Animator.SetFloat("Speed", Speed);
                Animator.SetFloat("Stride", HumanMath.StrideRate(Speed, Crouch));
                Animator.Update(dt);
                Rig.AfterAnimation(dt);
            }
        }

        delegate void Frame(Stage s, float t, int frame);

        struct Clip
        {
            public string Name;
            public float Seconds;
            public System.Action<Stage> Begin;
            public Frame Each;
            public bool Own;
        }

        static Texture2D s_Tex;
        static RenderTexture s_Rt;
        static readonly List<GameObject> s_Props = new();

        [MenuItem("Stealth/Human Showreel")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var humans = styles.PlayerHumans;
            string who = System.Environment.GetEnvironmentVariable("WHO");
            if (string.IsNullOrEmpty(who)) who = "sysadmin";
            var prefab = humans.FirstOrDefault(h => h != null && h.name.ToLowerInvariant() == "humanrig_" + who);
            if (prefab == null) { Debug.LogError($"[Showreel] no person '{who}'"); return; }
            var dept = (Department)System.Array.IndexOf(humans, prefab);
            var only = (System.Environment.GetEnvironmentVariable("ONLY") ?? "").Split(',').Where(x => x.Length > 0).ToArray();
            bool still = System.Environment.GetEnvironmentVariable("STILL") == "1";
            string root = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "showreel", who);
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();

            Light("Sun", 1.3f, new Vector3(42f, 205f, 0f), true);
            Light("Fill", 0.5f, new Vector3(18f, 35f, 0f), false);
            Light("Rim", 0.35f, new Vector3(25f, -60f, 0f), false);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.44f, 0.46f, 0.5f);
            Floor();
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.19f, 0.21f, 0.24f);
            cam.nearClipPlane = 0.05f;
            s_Rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = s_Rt;
            s_Tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            foreach (var clip in Clips(visuals, player, styles, dept))
            {
                if (only.Length > 0 && !only.Contains(clip.Name)) continue;
                string dir = Path.Combine(root, clip.Name);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                var go = Object.Instantiate(prefab);
                var stage = new Stage { Go = go, Rig = go.GetComponent<HumanRig>(), Cam = cam };
                stage.Animator = stage.Rig.Animator;
                // the department's person as the game shows them: their outfit and hair, their preset's shapes and height
                // (the prefab alone is the one model in the base's own clothes — every department looked the same)
                var preset = stage.Rig.PresetLook;
                if (go.TryGetComponent<HumanWardrobe>(out var worn) && styles.Wardrobe != null)
                {
                    worn.Dress(styles.OutfitFor((int)dept), styles.Wardrobe);
                    worn.WearHair(HumanLookRules.HairItem(preset), styles.Wardrobe);
                }
                PlayerPaint.Paint(go.transform, (int)dept, dept);
                stage.Rig.ApplyLook(preset);
                stage.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                stage.Animator.Rebind();
                cam.fieldOfView = clip.Own ? 75f : 30f;
                if (clip.Own)
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == stage.Rig.OwnSkin) r.enabled = true;
                        else if (HumanMath.OnTheHead(r.name) || r == stage.Rig.Skin) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }
                clip.Begin?.Invoke(stage);
                for (int i = 0; i < 20; i++) stage.Step(Dt);          // (the blends settle before the first frame)
                clip.Each(stage, 0f, 0);
                cam.Render();                                         // (and a new material's first frame is not its own: one for nothing)
                int frames = Mathf.RoundToInt(clip.Seconds * Fps);
                for (int f = 0; f < frames; f++)
                {
                    float t = f * Dt;
                    clip.Each(stage, t, f);
                    stage.Step(Dt);
                    clip.Each(stage, t, f);                           // (the camera after the body moved: the own view hangs on it)
                    // (rendered by hand, frame after frame, a skinned mesh keeps the pose of its first render unless told to
                    // work its bones' matrices out anew — the wardrobe brings new renderers: every frame)
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
                    if (still && f != 0 && f != frames / 3 && f != 2 * frames / 3) continue;
                    if (System.Environment.GetEnvironmentVariable("OUTSIDE") == "1" && clip.Own)
                    {
                        if (stage.Rig.Grip != null)
                        {
                            var lo = stage.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                            Mark("m_hand", stage.Rig.HandR.position, Color.red);
                            Mark("m_knuckle", stage.Rig.FingersR.position, Color.green);
                            Mark("m_grip", stage.Rig.Grip.position, Color.blue);
                            Mark("m_elbow", lo.position, Color.yellow);
                            Mark("m_hips", stage.Rig.Hips.position, Color.magenta);
                            Mark("m_head", stage.Rig.HeadBone.position, Color.white);
                            Mark("m_eyes", stage.Rig.Eyes.position, Color.cyan);
                            Mark("m_handL", stage.Animator.GetBoneTransform(HumanBodyBones.LeftHand).position, Color.black);
                        }
                        // (a look at the own view's body from outside: what the arm really does)
                        cam.fieldOfView = 30f;
                        Orbit(stage, stage.Go.transform.position + Vector3.up * 1.1f, 3.0f, 0.3f, -90f);
                    }
                    if (still && stage.Rig.Grip != null)
                    {
                        var up = stage.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                        var lo = stage.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                        Debug.Log($"[Showreel] dbg {clip.Name} f{f}: grip {stage.Rig.Grip.position:F3} spot {stage.Rig.HeldSpot():F3} hand {stage.Rig.HandR.position:F3} elbow {lo.position:F3} shoulder {up.position:F3} hips {stage.Rig.Hips.position:F3} eyes {stage.Rig.Eyes.position:F3} upperLen {(lo.position - up.position).magnitude:F3} foreLen {(stage.Rig.HandR.position - lo.position).magnitude:F3} knuckle {stage.Rig.FingersR.position:F3} scale {stage.Rig.HandR.lossyScale:F3} handRot {stage.Rig.HandR.rotation.eulerAngles:F0} gripRot {stage.Rig.Grip.rotation.eulerAngles:F0}");
                    }
                    // (twice: a skinned mesh is skinned for the bones of the render before — after one render the body would be
                    // a frame behind the camera and the things that hang on it)
                    cam.Render();
                    cam.Render();
                    RenderTexture.active = s_Rt;
                    s_Tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    s_Tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"f_{f + 1:0000}.png"), s_Tex.EncodeToPNG());
                }
                Object.DestroyImmediate(go);
                foreach (var p in s_Props) if (p != null) Object.DestroyImmediate(p);
                s_Props.Clear();
                Debug.Log($"[Showreel] {who}/{clip.Name}: {frames} frames");
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(s_Rt);
            Object.DestroyImmediate(s_Tex);
            Debug.Log($"[Showreel] frames in {root}");
        }

        static IEnumerable<Clip> Clips(ItemVisuals visuals, PlayerController player, StyleConfig styles, Department dept)
        {
            // ---- the model: a turn round it, the face
            yield return new Clip { Name = "turntable", Seconds = 6f, Each = (s, t, f) => Orbit(s, new Vector3(0f, 0.95f, 0f), 3.9f, 0.5f, 25f + t * 60f) };
            yield return new Clip { Name = "face", Seconds = 5f, Each = (s, t, f) => Orbit(s, Head(s), 1.15f, 0.08f, Mathf.Sin(t * 1.25f) * 75f) };
            // (the hands close up: typing at a terminal — every finger moves)
            yield return new Clip
            {
                Name = "hands", Seconds = 5f,
                Begin = s => s.Pose = BodyPose.Terminal,
                Each = (s, t, f) => Orbit(s, (s.Rig.HandR.position + s.Animator.GetBoneTransform(HumanBodyBones.LeftHand).position) * 0.5f, 1.25f, 0.7f, Mathf.Sin(t * 1.1f) * 80f),
            };

            // ---- walking: the body goes over the floor at the take's own speed, the camera with it
            foreach (var (name, speed, crouch, side) in new[]
                     {
                         ("walk_side", HumanMath.WalkTakeSpeed, false, true), ("walk_front", HumanMath.WalkTakeSpeed, false, false),
                         ("run_side", HumanMath.RunTakeSpeed, false, true), ("run_front", HumanMath.RunTakeSpeed, false, false),
                         ("crouch_walk", HumanMath.CrouchTakeSpeed, true, true),
                     })
                yield return new Clip
                {
                    Name = name, Seconds = 4f,
                    Begin = s => { s.Speed = speed; s.Crouch = crouch; },
                    Each = (s, t, f) =>
                    {
                        s.Go.transform.position = new Vector3(0f, 0f, speed * t);
                        Orbit(s, s.Go.transform.position + Vector3.up * (crouch ? 0.7f : 0.95f), side ? 4.4f : 4.2f, 0.35f, side ? 80f : 22f);
                    },
                };
            yield return new Clip
            {
                Name = "crouch", Seconds = 5f,
                Each = (s, t, f) => { s.Crouch = t > 0.8f && t < 3.6f; Orbit(s, new Vector3(0f, 0.8f, 0f), 3.9f, 0.4f, 35f + t * 8f); },
            };

            // ---- the ladder: the game's own, the hands and feet on its rungs — from the side, from behind, out of the eyes
            foreach (var (name, yaw, own) in new[] { ("ladder_side", 100f, false), ("ladder_back", 165f, false), ("ladder_front", 35f, false), ("ladder_own", 0f, true) })
                yield return new Clip
                {
                    Name = name, Seconds = 7f, Own = own,
                    Begin = s =>
                    {
                        Ladder();
                        s.Pose = BodyPose.Ladder;
                        s.Go.transform.position = new Vector3(0f, 0.25f, 0f);
                        if (own) s.Rig.Eyes = Eyes(s, 0f);
                    },
                    Each = (s, t, f) =>
                    {
                        // up, hanging a moment, down again
                        float y = 0.25f + LadderWay(t);
                        s.Climb = (0.25f + LadderWay(t + Dt) - y) / Dt;
                        s.Go.transform.position = new Vector3(0f, y, 0f);
                        s.Rig.OnLadder(new Vector3(0f, 0f, Level.LadderMath.ColumnToRungs), Vector3.forward, 0f);
                        if (own)
                        {
                            s.Pitch = -10f + 25f * Mathf.Sin(t * 0.9f);
                            s.Rig.Eyes.SetPositionAndRotation(s.Go.transform.position + Vector3.up * 1.6f, Quaternion.Euler(s.Pitch, 0f, 0f));
                            s.Cam.transform.SetPositionAndRotation(s.Rig.Eyes.position, s.Rig.Eyes.rotation);
                        }
                        else Orbit(s, new Vector3(0f, y + 0.95f, 0.1f), 4.6f, 0.2f, yaw);
                    },
                };

            // ---- a thing in the hand: as others see it carried, and out of the own eyes (the body's own arm holds it)
            foreach (var (name, item, speed) in new[] { ("carry_tool", ItemCatalog.Screwdriver, 0f), ("carry_tablet_walk", ItemCatalog.Tablet, HumanMath.WalkTakeSpeed) })
                yield return new Clip
                {
                    Name = name, Seconds = 4f,
                    Begin = s =>
                    {
                        s.Hold = true;
                        s.Speed = speed;
                        s.Rig.Cupped = ItemCatalog.HeldPoseOf(item).Compact;
                        s.Rig.Held = Thing(visuals, item, null).transform;
                    },
                    Each = (s, t, f) =>
                    {
                        s.Go.transform.position = new Vector3(0f, 0f, speed * t);
                        Orbit(s, s.Go.transform.position + Vector3.up * 1.05f, 3.3f, 0.3f, 20f + Mathf.Sin(t * 1.2f) * 55f);
                    },
                };
            foreach (var (name, item, speed, torch) in new[]
                     {
                         ("own_tool", ItemCatalog.Screwdriver, 0f, false), ("own_tablet_walk", ItemCatalog.Tablet, HumanMath.WalkTakeSpeed, false),
                         ("own_radio_run", ItemCatalog.Radio, HumanMath.RunTakeSpeed, false), ("own_torch", -1, HumanMath.WalkTakeSpeed, true),
                         ("own_empty", -1, HumanMath.WalkTakeSpeed, false),
                     })
                yield return new Clip
                {
                    Name = name, Seconds = 5f, Own = true,
                    Begin = s =>
                    {
                        s.Speed = speed;
                        s.Rig.Eyes = Eyes(s, 0f);
                        if (item < 0 && !torch) return;
                        // the view's anchor as the player's prefab has it, the thing in it as the game puts it
                        var at = torch ? player.ViewFlashlight.transform : player.HeldThing.transform.parent;
                        var anchor = new GameObject("Anchor").transform;
                        anchor.SetParent(s.Rig.Eyes, false);
                        anchor.SetLocalPositionAndRotation(at.localPosition, at.localRotation);
                        s.Hold = true;
                        s.Rig.Grip = anchor;
                        if (torch)
                        {
                            var light = Object.Instantiate(player.ViewFlashlight, s.Rig.Eyes, false);
                            light.SetActive(true);
                            foreach (var r in light.GetComponentsInChildren<Renderer>(true))
                                if (r.name.StartsWith("Body") || r.name.StartsWith("AccentSleeve")) r.enabled = false;
                        }
                        else
                        {
                            s.Rig.Cupped = ItemCatalog.HeldPoseOf(item).Compact;
                            Thing(visuals, item, anchor);
                        }
                    },
                    Each = (s, t, f) =>
                    {
                        s.Go.transform.position = new Vector3(0f, 0f, speed * t);
                        // the look goes down to the feet and up again, a little to the sides
                        s.Pitch = 22f + 30f * Mathf.Sin(t * 1.1f);
                        float turn = 14f * Mathf.Sin(t * 0.7f);
                        s.Go.transform.rotation = Quaternion.Euler(0f, turn, 0f);
                        s.Rig.Eyes.SetPositionAndRotation(s.Go.transform.position + Vector3.up * 1.6f, Quaternion.Euler(s.Pitch, turn, 0f));
                        s.Cam.transform.SetPositionAndRotation(s.Rig.Eyes.position, s.Rig.Eyes.rotation);
                    },
                };

            // ---- busy: a terminal's keys, the hands at work, the car's seat, knocked out
            foreach (var (name, pose, sit, down) in new[] { ("terminal", BodyPose.Terminal, false, false), ("work", BodyPose.Work, false, false), ("sit", BodyPose.None, true, false), ("down", BodyPose.None, false, true) })
                yield return new Clip
                {
                    Name = name, Seconds = 4f,
                    Begin = s => { s.Pose = pose; s.Sit = sit; s.Down = down; },
                    Each = (s, t, f) => Orbit(s, new Vector3(0f, down ? 0.3f : sit ? 0.75f : 1.0f, 0f), down ? 4.6f : 3.6f, down ? 0.9f : 0.3f, 30f + Mathf.Sin(t * 0.9f) * 50f),
                };

            // ---- the character editor's sliders: one (or a group) runs to its one end, back, to the other end and back, the
            // camera still — the body's shapes and the clothes on it going with them (the height: the person grows against a
            // still camera); the last walks while the build changes
            foreach (var (name, sliders, walk) in Sweeps)
                yield return new Clip
                {
                    Name = name, Seconds = walk ? 6f : 4f,
                    Begin = s => s.Speed = walk ? HumanMath.WalkTakeSpeed : 0f,
                    Each = (s, t, f) =>
                    {
                        float k = Mathf.Sin(2f * Mathf.PI * t / (walk ? 6f : 4f));
                        var look = s.Rig.PresetLook;
                        foreach (var slider in sliders)
                        {
                            int i = HumanLookRules.Index(slider);
                            float from = HumanLookRules.Get(look, i);
                            // (the form runs 0 … 1: from the person's own to the other and back)
                            look = HumanLookRules.Set(look, i, i == HumanLookRules.Sex ? Mathf.Lerp(from, 1f - from, Mathf.Abs(k)) : k);
                        }
                        s.Rig.ApplyLook(HumanLookRules.Resolve(look, s.Rig.PresetLook));
                        Orbit(s, new Vector3(0f, 0.95f, 0f), walk ? 4.3f : 3.7f, 0.35f, walk ? 60f : 25f);
                    },
                };

            // ---- the wardrobe: other things on the same person
            var outfits = new[]
            {
                new[] { "hoodie", "jeans", "sneakers", "messy", "headphones" }, new[] { "shirt", "slacks", "flats", "bob", "glasses" },
                new[] { "jumper", "wide", "red_sneakers", "bun", "beret" }, new[] { "vest", "jeans", "boots", "messy", "beard", "glasses" },
            };
            yield return new Clip
            {
                Name = "wardrobe", Seconds = 10f,
                Each = (s, t, f) =>
                {
                    if (f % 75 == 0 && s.Go.TryGetComponent<HumanWardrobe>(out var wardrobe) && styles.Wardrobe != null)
                    {
                        int k = f / 75 - 1;
                        if (k >= 0) wardrobe.Dress(outfits[k % outfits.Length], styles.Wardrobe);
                        PlayerPaint.Paint(s.Go.transform, (int)dept, dept);
                    }
                    Orbit(s, new Vector3(0f, 0.95f, 0f), 3.9f, 0.4f, 20f + t * 36f);
                },
            };
        }

        /// <summary>The sliders' clips: a clip's name, the sliders it moves together, whether the person walks meanwhile.</summary>
        static readonly (string name, string[] sliders, bool walk)[] Sweeps =
        {
            ("shape_fullness", new[] { "waist", "belly", "cheek" }, false), ("shape_height", new[] { "height" }, false),
            ("shape_shoulders", new[] { "shoulders", "chest" }, false), ("shape_hips", new[] { "hips" }, false),
            ("shape_limbs", new[] { "limbs" }, false), ("shape_neck", new[] { "neck" }, false), ("shape_sex", new[] { "sex" }, false),
            ("shape_walk", new[] { "waist", "belly", "shoulders", "chest" }, true),
        };

        /// <summary>Up the ladder, a moment hanging on it, down again: the feet's height over where they began, metres.</summary>
        static float LadderWay(float t)
        {
            const float up = 3f, hang = 0.8f, speed = 0.55f;
            if (t < up) return speed * t;
            if (t < up + hang) return speed * up;
            return Mathf.Max(0f, speed * up - speed * (t - up - hang));
        }

        static Vector3 Head(Stage s) => s.Rig.HeadBone.position + Vector3.up * (0.12f * s.Size);

        /// <summary>The camera on a circle round a point: <paramref name="yaw"/> degrees from the figure's front, a little above.</summary>
        static void Orbit(Stage s, Vector3 look, float distance, float up, float yaw)
        {
            var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            s.Cam.transform.position = look + dir * distance + Vector3.up * (up * distance * 0.3f);
            s.Cam.transform.LookAt(look);
        }

        /// <summary>The eyes the own body hangs from (the player's camera: 1.6 m over the feet).</summary>
        static Transform Eyes(Stage s, float pitch)
        {
            var head = new GameObject("Eyes").transform;
            head.SetPositionAndRotation(s.Go.transform.position + Vector3.up * 1.6f, Quaternion.Euler(pitch, 0f, 0f));
            s_Props.Add(head.gameObject);
            return head;
        }

        /// <summary>A held thing as the game shows it: its anchor (under <paramref name="parent"/>, or free for the rig to put in the palm), the model in it.</summary>
        static GameObject Thing(ItemVisuals visuals, int shape, Transform parent)
        {
            var anchor = parent != null ? parent.gameObject : new GameObject("HeldAnchor");
            if (parent == null) s_Props.Add(anchor);
            var thing = new GameObject("HeldThing");
            thing.transform.SetParent(anchor.transform, false);
            var model = visuals.Models != null && shape < visuals.Models.Length ? visuals.Models[shape] : null;
            Bounds b;
            if (model != null)
            {
                Object.Instantiate(model, thing.transform);
                b = PlayerHand.ModelBounds(shape);
            }
            else
            {
                var mesh = visuals.Meshes[Mathf.Clamp(shape, 0, visuals.Meshes.Length - 1)];
                thing.AddComponent<MeshFilter>().sharedMesh = mesh;
                thing.AddComponent<MeshRenderer>().sharedMaterial = visuals.ColorMaterials[0];
                b = mesh != null ? mesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.12f);
            }
            PlayerHand.HeldLocal(shape, b, out var position, out var rotation, out float scale);
            thing.transform.localScale = Vector3.one * scale;
            thing.transform.SetLocalPositionAndRotation(position, rotation);
            return anchor;
        }

        /// <summary>
        /// The game's ladder (Art/Models/Sewer/sewer_ladder: rungs every 0.3 m from 0.3 m over its foot), two of them one on
        /// the other, standing where a climber at the origin facing +Z has its rungs: <see cref="Level.LadderMath.ColumnToRungs"/> ahead.
        /// </summary>
        static void Ladder()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Sewer/sewer_ladder.fbx");
            if (model == null) return;
            var metal = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.75f, 0.6f, 0.2f) };
            for (int k = 0; k < 2; k++)
            {
                var go = Object.Instantiate(model);
                s_Props.Add(go);
                // its flat side to the climber: the model's thin way along the climber's forward
                var size = Bounds(go).size;
                if (size.z > size.x) go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                // the rungs' line is where most of its vertices are (the wall brackets stick out of one side of it: away
                // from the climber)
                if (RungLine(go) > Bounds(go).center.z) go.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * go.transform.rotation;
                var b = Bounds(go);
                go.transform.position += new Vector3(-b.center.x, -b.min.y + k * 3.3f, Level.LadderMath.ColumnToRungs - RungLine(go));
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = metal;
            }
        }

        /// <summary>A small ball at a point (a look at where a bone is: OUTSIDE=1).</summary>
        static void Mark(string name, Vector3 at, Color colour)
        {
            var go = GameObject.Find(name);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = name;
                go.transform.localScale = Vector3.one * 0.035f;
                go.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = colour };
                s_Props.Add(go);
            }
            go.transform.position = at;
        }

        /// <summary>Where along Z most of a ladder's vertices are: its rails and rungs.</summary>
        static float RungLine(GameObject go)
        {
            var zs = new List<float>();
            foreach (var f in go.GetComponentsInChildren<MeshFilter>())
                foreach (var v in f.sharedMesh.vertices) zs.Add(f.transform.TransformPoint(v).z);
            zs.Sort();
            return zs[zs.Count / 2];
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void Light(string name, float intensity, Vector3 euler, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.transform.rotation = Quaternion.Euler(euler);
        }

        /// <summary>A floor with a grid on it (a walk over a plain floor looks like walking on the spot).</summary>
        static void Floor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 12f;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = x < 2 || y < 2 ? new Color(0.30f, 0.32f, 0.35f) : ((x / 32 + y / 32) % 2 == 0 ? new Color(0.50f, 0.52f, 0.55f) : new Color(0.46f, 0.48f, 0.51f));
            tex.SetPixels(px);
            tex.Apply();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { mainTexture = tex };
            mat.mainTextureScale = new Vector2(120f, 120f);      // a square a metre
            mat.SetFloat("_Smoothness", 0.1f);
            floor.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>Batch entry: the frames, then quit.</summary>
        public static void Batch()
        {
            int code = 0;
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }
    }
}
