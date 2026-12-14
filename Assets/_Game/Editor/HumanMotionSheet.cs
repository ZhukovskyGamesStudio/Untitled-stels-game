using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A person's motions frame by frame, as the OTHER players see them (the body where the take has it, the held thing
    /// hung before its own head: HumanRig.PlaceHeld), every part of the body painted by the bone it follows — skin and
    /// clothes alike, so a shoulder that leaves the body, a sleeve that stays behind or a hood that does not follow shows
    /// at a glance. A picture a motion → Logs/motion/&lt;who&gt;/&lt;motion&gt;.png: a column a frame, a row a view (front,
    /// the right side, three quarters from behind). Menu Stealth → Human Motion Pictures, or Tools/human_motion.sh
    /// (WHO=backend, MOTION=stow,pitch,unscrew,type,walk, ITEM=finder, TILE=400, PLAIN=1 — the person's own colours).
    /// Seated (a passenger, the barrel by the fire): "sit" — ITEM in the hand, "sitmap" — the shelter map, the look swept up and down.
    /// </summary>
    public static class HumanMotionSheet
    {
        const float EyeHeight = 1.6f;
        const int Frames = 8;

        // the bones' colours: the trunk in blues and greens, the right arm warm, the left arm cold, the legs grey
        static readonly (HumanBodyBones bone, Color colour)[] Palette =
        {
            (HumanBodyBones.Hips, new Color(0.45f, 0.4f, 0.35f)), (HumanBodyBones.Spine, new Color(0.15f, 0.45f, 0.5f)),
            (HumanBodyBones.Chest, new Color(0.2f, 0.65f, 0.6f)), (HumanBodyBones.UpperChest, new Color(0.45f, 0.85f, 0.7f)),
            (HumanBodyBones.Neck, new Color(1f, 0.6f, 0.75f)), (HumanBodyBones.Head, new Color(0.95f, 0.93f, 0.88f)),
            (HumanBodyBones.RightShoulder, new Color(0.95f, 0.1f, 0.6f)), (HumanBodyBones.RightUpperArm, new Color(0.9f, 0.15f, 0.12f)),
            (HumanBodyBones.RightLowerArm, new Color(1f, 0.55f, 0.1f)), (HumanBodyBones.RightHand, new Color(0.95f, 0.9f, 0.15f)),
            (HumanBodyBones.LeftShoulder, new Color(0.55f, 0.2f, 0.9f)), (HumanBodyBones.LeftUpperArm, new Color(0.2f, 0.3f, 0.95f)),
            (HumanBodyBones.LeftLowerArm, new Color(0.2f, 0.7f, 0.95f)), (HumanBodyBones.LeftHand, new Color(0.3f, 0.95f, 0.9f)),
            (HumanBodyBones.RightUpperLeg, new Color(0.5f, 0.5f, 0.55f)), (HumanBodyBones.RightLowerLeg, new Color(0.38f, 0.38f, 0.42f)),
            (HumanBodyBones.RightFoot, new Color(0.25f, 0.25f, 0.28f)), (HumanBodyBones.LeftUpperLeg, new Color(0.6f, 0.6f, 0.62f)),
            (HumanBodyBones.LeftLowerLeg, new Color(0.46f, 0.46f, 0.5f)), (HumanBodyBones.LeftFoot, new Color(0.32f, 0.32f, 0.35f)),
        };

        [MenuItem("Stealth/Human Motion Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var humans = styles.PlayerHumans;
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var grips = AssetDatabase.LoadAssetAtPath<HeldGrips>(HeldGripBaker.Path);
            string Env(string n, string or) => string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable(n)) ? or : System.Environment.GetEnvironmentVariable(n);
            string who = Env("WHO", "backend");
            var motions = Env("MOTION", "stow,pitch,unscrew,type,walk").Split(',').Select(s => s.Trim()).ToArray();
            string item = Env("ITEM", "finder");
            int tile = int.Parse(Env("TILE", "400"));
            bool plain = Env("PLAIN", "0") == "1";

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
            var tint = new Material(Shader.Find("Hidden/Stealth/BoneTint"));

            var prefab = humans.FirstOrDefault(h => h != null && h.name.Replace("HumanRig_", "").ToLowerInvariant() == who);
            if (prefab == null) { Debug.LogError($"[Motion] no person '{who}'"); return; }
            var dept = (Department)System.Array.IndexOf(humans, prefab);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "motion", who);
            Directory.CreateDirectory(dir);

            foreach (string motion in motions)
            {
                // what is in the hand for this motion
                bool map = motion is "map" or "sitmap", seated = motion is "sit" or "sitmap";
                string id = motion == "unscrew" ? "screwdriver" : motion == "type" ? "keyboard" : map ? null : item;
                int shape = id == null ? -1 : System.Array.FindIndex(ItemCatalog.Shapes, s => s.Id == id);
                var strip = new Texture2D(tile * Frames, tile * 3, TextureFormat.RGB24, false);
                for (int frame = 0; frame < Frames; frame++)
                {
                    float k = frame / (float)(Frames - 1);
                    // a new person a frame: what the rig adds after the animation is added to a clean pose
                    var go = Object.Instantiate(prefab);
                    var rig = go.GetComponent<HumanRig>();
                    if (go.TryGetComponent<HumanWardrobe>(out var wardrobe)) wardrobe.Dress(styles.OutfitFor((int)dept), styles.Wardrobe);
                    rig.ApplyLook(rig.PresetLook);
                    PlayerPaint.Paint(go.transform, (int)dept, dept);
                    foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        skin.updateWhenOffscreen = true;
                        skin.forceMatrixRecalculationPerRender = true;
                    }
                    rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    rig.Animator.Rebind();

                    // the motion's state at this frame
                    float lowered = 0f, pitch = 0f, speed = 0f, clock = -1f;
                    var pose = BodyPose.None;
                    float advance = 0.9f;                         // seconds of the takes played before the picture
                    switch (motion)
                    {
                        case "stow": lowered = k; break;
                        case "pitch": pitch = Mathf.Lerp(-55f, 55f, k); break;
                        case "unscrew": pose = BodyPose.Work; pitch = 30f; clock = k * (HeldGripRules.UnscrewGo + HeldGripRules.UnscrewBack); break;
                        case "type": pose = BodyPose.Work; pitch = 30f; clock = k * 3f / HeldGripRules.TapsPerSecond; break;
                        case "walk": speed = 1.4f; advance = 0.9f + k * 1.0f; break;
                        case "map": break;
                        case "sit": pitch = Mathf.Lerp(-30f, 40f, k); break;
                    }

                    var anchor = new GameObject("Anchor").transform;
                    GameObject thing = null;
                    HeldGrip held = null;
                    if (map)
                    {
                        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
                        thing = Object.Instantiate(player.HeldMap);
                        thing.SetActive(true);
                        foreach (var r in thing.GetComponentsInChildren<Renderer>(true))
                            if (r.name.StartsWith("AccentHand") || r.name.StartsWith("AccentSleeve")) Object.DestroyImmediate(r.gameObject);
                        Object.DestroyImmediate(anchor.gameObject);
                        anchor = thing.transform;
                        rig.Hold = grips.Map(false);
                        rig.HoldLeft = grips.Map(true);
                        rig.HeldAt = HeldGripRules.MapFromEyes;
                        rig.HeldTurn = thing.transform.localRotation;
                        pitch = Mathf.Lerp(-30f, 40f, k);
                    }
                    else if (shape >= 0 && visuals.Models[shape] != null)
                    {
                        held = grips.Of(shape);
                        thing = Object.Instantiate(visuals.Models[shape], anchor, false);
                        PlayerHand.HeldLocal(shape, PlayerHand.ModelBounds(shape), out var p, out var q, out float s);
                        thing.transform.localScale = Vector3.one * s;
                        thing.transform.SetLocalPositionAndRotation(held != null ? held.Thing : p, held != null ? held.ThingTurn : q);
                        rig.Hold = held;
                        HeldGripRules.Anchor(lowered, out rig.HeldAt, out rig.HeldTurn);
                        if (motion == "unscrew" && held != null)
                        {
                            var size = ItemCatalog.ModelSize(shape);
                            float end = ItemCatalog.HeldPoseOf(shape).Forward < 0f ? -1f : 1f;
                            HeldGripRules.Unscrew(ref rig.HeldAt, ref rig.HeldTurn, held.Thing + held.ThingTurn * (new Vector3(0f, size.y * 0.5f, 0f) * s),
                                held.ThingTurn * (Vector3.right * end), 1f, clock);
                        }
                        if (motion == "type")
                        {
                            rig.Types = true;
                            rig.TypeOn = thing.transform;
                            rig.TypeBox = PlayerHand.ModelBounds(shape);
                            rig.TypeHand = grips.Typing;
                        }
                    }
                    // as another player's body: no eyes of its own to hang from, the thing hung before its head
                    rig.Eyes = null;
                    rig.Held = anchor;
                    rig.Grip = anchor;
                    rig.UseClock = clock;
                    rig.Cupped = shape >= 0 && ItemCatalog.HeldPoseOf(shape).Compact;
                    rig.Pose(speed, false, false, pitch, seated, pose, 0f, holding: true);
                    rig.Settle();
                    for (float t = 0f; t < advance; t += 1f / 30f)
                    {
                        rig.Pose(speed, false, false, pitch, seated, pose, 0f, holding: true);
                        rig.Animator.SetFloat("Speed", HumanMath.WalkSpeed(speed, pose != BodyPose.None));     // (the rig eases it by the game's clock, which stands still here)
                        rig.Animator.Update(1f / 30f);
                        rig.AfterAnimation(1f / 30f);
                    }
                    go.transform.position = Vector3.zero;         // (a take's root motion: the person stays before the cameras)

                    if (!plain) PaintByBones(go, rig, tint);

                    for (int view = 0; view < 3; view++)
                    {
                        var centre = new Vector3(0f, seated ? 0.95f : 1.18f, 0.1f);
                        var from = view == 0 ? new Vector3(0.5f, 0.25f, 3.1f) : view == 1 ? new Vector3(3.1f, 0.2f, 0.4f) : new Vector3(1.9f, 0.5f, -2.5f);
                        cam.transform.position = centre + from;
                        cam.transform.rotation = Quaternion.LookRotation(centre - cam.transform.position);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        strip.SetPixels(frame * tile, (2 - view) * tile, tile, tile, tex.GetPixels());
                    }
                    Object.DestroyImmediate(go);
                    if (thing != null) Object.DestroyImmediate(thing);
                    if (anchor != null) Object.DestroyImmediate(anchor.gameObject);
                }
                strip.Apply();
                File.WriteAllBytes(Path.Combine(dir, motion + ".png"), strip.EncodeToPNG());
                Object.DestroyImmediate(strip);
                Debug.Log($"[Motion] {who}: {motion}");
            }
        }

        /// <summary>Every skinned part of the person in its bones' colours (a vertex: the bone it follows most).</summary>
        static void PaintByBones(GameObject go, HumanRig rig, Material tint)
        {
            var an = rig.Animator;
            var colourOf = new Dictionary<Transform, Color>();
            foreach (var (bone, colour) in Palette)
            {
                var t = an.GetBoneTransform(bone);
                if (t != null) colourOf[t] = colour;
            }
            Color Of(Transform bone)
            {
                // a bone the Avatar does not know (fingers aside: a twist bone, a helper, a toe): its nearest known parent's, a shade lighter
                float lighter = 0f;
                for (var t = bone; t != null; t = t.parent)
                {
                    if (colourOf.TryGetValue(t, out var c)) return Color.Lerp(c, Color.white, Mathf.Min(0.45f, lighter));
                    lighter += 0.22f;
                }
                return new Color(0.7f, 0.7f, 0.7f);
            }
            foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null || !skin.enabled) continue;
                var mesh = Object.Instantiate(skin.sharedMesh);
                var weights = mesh.boneWeights;
                var bones = skin.bones;
                var perBone = bones.Select(b => b != null ? Of(b) : Color.grey).ToArray();
                var colours = new Color[weights.Length];
                for (int v = 0; v < weights.Length; v++)
                {
                    var c = perBone[weights[v].boneIndex0];
                    c.a = 1f;
                    colours[v] = c;
                }
                mesh.colors = colours;
                skin.sharedMesh = mesh;
                skin.sharedMaterials = skin.sharedMaterials.Select(_ => tint).ToArray();
            }
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
