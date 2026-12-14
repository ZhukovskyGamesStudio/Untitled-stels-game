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
    /// Pictures of what a player sees of himself, without the game: each department's human looked out of the way the game
    /// does it (the view in its eyes: <see cref="HumanMath.OwnShift"/> and <see cref="HumanRig.EyeHeight"/>, the skin
    /// without a head, the body's own right hand round a thing by its grip), looking ahead and down, standing, crouched and
    /// walking, and the log says how far the body's eyes are off the view →
    /// Logs/poses/_own/&lt;who&gt;_&lt;pose&gt;.png. Menu Stealth → Human Own View Pictures, or in batch with graphics:
    /// <c>Unity -batchmode -projectPath . -executeMethod Stealth.EditorTools.HumanOwnViewSheet.Batch</c>.
    /// </summary>
    public static class HumanOwnViewSheet
    {
        struct Shot
        {
            public string Name;
            public float Pitch, Speed, Eyes;
            public bool Crouch;
            public int Item;
        }

        [MenuItem("Stealth/Human Own View Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var humans = styles.PlayerHumans;
            var baked = AssetDatabase.LoadAssetAtPath<HeldGrips>(HeldGripBaker.Path);
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poses", "_own");
            Directory.CreateDirectory(dir);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, 160f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.42f, 0.45f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 2f;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.fieldOfView = player.Camera.fieldOfView;
            cam.nearClipPlane = player.Camera.nearClipPlane;
            var rt = new RenderTexture(960, 600, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(960, 600, TextureFormat.RGB24, false);
            var shots = new[]
            {
                new Shot { Name = "ahead", Item = -1, Eyes = 1.6f },
                new Shot { Name = "down40", Pitch = 40f, Item = -1, Eyes = 1.6f },
                new Shot { Name = "down85", Pitch = 85f, Item = -1, Eyes = 1.6f },
                new Shot { Name = "walk_down60", Pitch = 60f, Speed = 1.5f, Item = -1, Eyes = 1.6f },
                new Shot { Name = "run_ahead", Pitch = 10f, Speed = 4.5f, Item = -1, Eyes = 1.6f },
                new Shot { Name = "crouch_ahead", Crouch = true, Item = -1, Eyes = 0.95f },
                new Shot { Name = "crouch_down60", Pitch = 60f, Crouch = true, Item = -1, Eyes = 0.95f },
                new Shot { Name = "torch_ahead", Item = ItemCatalog.Flashlight, Eyes = 1.6f },
                new Shot { Name = "torch_down50", Pitch = 50f, Item = ItemCatalog.Flashlight, Eyes = 1.6f },
                new Shot { Name = "screwdriver", Item = ItemCatalog.Screwdriver, Eyes = 1.6f },
                new Shot { Name = "radio", Item = ItemCatalog.Radio, Eyes = 1.6f },
                new Shot { Name = "tablet", Item = ItemCatalog.Tablet, Eyes = 1.6f },
                new Shot { Name = "medkit", Item = ItemCatalog.Medkit, Eyes = 1.6f },
                new Shot { Name = "finder", Item = ItemCatalog.Finder, Eyes = 1.6f },
                new Shot { Name = "key", Item = ItemCatalog.Key, Eyes = 1.6f },
            };
            var only = System.Environment.GetEnvironmentVariable("WHO");
            foreach (var prefab in humans.Where(h => h != null))
            {
                string who = prefab.name.Replace("HumanRig_", "").ToLowerInvariant();
                if (!string.IsNullOrEmpty(only) && who != only) continue;
                var dept = (Department)System.Array.IndexOf(humans, prefab);
                foreach (var shot in shots)
                {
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
                    // as PlayerController.UpdateOwnLook and UpdateRig do: no head, the body under the eyes, its own right
                    // hand round what the view holds (HumanRig.Grip)
                    var eyes = new Vector3(0f, shot.Eyes, 0f);
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == rig.OwnSkin) r.enabled = true;
                        else if (HumanMath.OnTheHead(r.name) || r == rig.Skin) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }
                    bool holds = shot.Item >= 0;
                    var head = new GameObject("Head").transform;
                    head.SetPositionAndRotation(eyes, Quaternion.Euler(shot.Pitch, 0f, 0f));
                    cam.transform.SetPositionAndRotation(head.position, head.rotation);
                    Transform anchor = null;
                    if (holds)
                    {
                        var at = player.HeldThing.transform.parent;
                        anchor = new GameObject("Anchor").transform;
                        anchor.SetParent(head, false);
                        anchor.SetLocalPositionAndRotation(at.localPosition, at.localRotation);
                    }
                    rig.Eyes = head;
                    rig.Grip = anchor;
                    rig.Cupped = shot.Item >= 0 && ItemCatalog.HeldPoseOf(shot.Item).Compact;
                    rig.Pose(shot.Speed, shot.Crouch, false, shot.Pitch, holding: holds);
                    rig.Settle();
                    rig.Animator.SetFloat("Speed", shot.Speed);
                    for (float t = 0f; t < 0.9f; t += 1f / 30f)
                    {
                        rig.Animator.Update(1f / 30f);
                        rig.AfterAnimation(1f / 30f);
                    }
                    // as PlayerMotor does: the view at the height of the body's own eyes (HumanRig.EyeHeight)
                    var bodyEyes = rig.EyesNow();
                    head.position = new Vector3(head.position.x, bodyEyes.y, head.position.z);
                    cam.transform.SetPositionAndRotation(head.position, head.rotation);
                    for (int n = 0; n < 4; n++)
                    {
                        rig.Animator.Update(1f / 30f);
                        rig.AfterAnimation(1f / 30f);
                    }
                    if (holds)
                    {
                        var model = visuals.Models != null && shot.Item < visuals.Models.Length ? visuals.Models[shot.Item] : null;
                        if (model != null)
                        {
                            var thing = Object.Instantiate(model, anchor, false);
                            PlayerHand.HeldLocal(shot.Item, PlayerHand.ModelBounds(shot.Item), out var p, out var q, out float s);
                            thing.transform.localScale = Vector3.one * s;
                            thing.transform.SetLocalPositionAndRotation(p, q);
                            // the grip the game holds it by (Data/HeldGrips), the arm brought to it as the game does
                            var held = baked != null ? baked.Of(shot.Item) : null;
                            if (held != null)
                            {
                                thing.transform.SetLocalPositionAndRotation(held.Thing, held.ThingTurn);
                                rig.Hold = held;
                                for (int n = 0; n < 4; n++)
                                {
                                    rig.Animator.Update(1f / 30f);
                                    rig.AfterAnimation(1f / 30f);
                                }
                            }
                        }
                    }
                    // where the body's own eyes are against the view (the camera): how far the body hangs off it
                    var own = rig.EyesNow();
                    var off = Quaternion.Inverse(go.transform.rotation) * (own - head.position);
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        if (r.name.StartsWith("Sclera"))
                        {
                            var ball = Quaternion.Inverse(go.transform.rotation) * (r.bounds.center - own);
                            Debug.Log($"[OwnView] {who} {shot.Name}: the eyeballs off the body's eyes {ball.x * 100f:0.0} right, {ball.y * 100f:0.0} up, {ball.z * 100f:0.0} ahead (cm)");
                        }
                    Debug.Log($"[OwnView] {who} {shot.Name}: the body's eyes off the view {off.x * 100f:0.0} right, {off.y * 100f:0.0} up, {off.z * 100f:0.0} ahead (cm)");
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 960, 600), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"{who}_{shot.Name}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(go);
                    Object.DestroyImmediate(head.gameObject);
                }
            }
            Debug.Log($"[OwnView] pictures in {dir}");
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
