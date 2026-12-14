using System.IO;
using System.Linq;
using Stealth.Configs;
using Stealth.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of a hand reaching places with the whole body helping (<see cref="HumanRigReach"/>, <see cref="ReachRules"/>),
    /// without the game: a table near and far, the floor, a high shelf, a keypad on a wall, low to the side — each from the
    /// side (as the others see the body) and out of its own eyes (as the player does, the view carried with the leaning
    /// head), side by side → Logs/poses/_reach/&lt;who&gt;_&lt;place&gt;.png; the log says how far the wrist is off its place,
    /// how far the body went down and leant, and where the view is. <c>FILM=1</c>: the reach in time instead — still, the
    /// hand to the place, held, let go, 30 frames a second → Logs/poses/_reach/film/&lt;who&gt;_&lt;place&gt;/ (and the hand's
    /// speed each frame in the log). Menu Stealth → Human Reach Pictures, or in batch with graphics: <c>Tools/human_reach.sh</c>.
    /// </summary>
    public static class HumanReachSheet
    {
        struct Place
        {
            public string Name;
            public Vector3 Wrist;
            public bool Left;
            /// <summary>What the place is on: 0 nothing (the floor), 1 a table top under the wrist, 2 a wall behind it.</summary>
            public int On;
        }

        const int W = 960, H = 600;

        [MenuItem("Stealth/Human Reach Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var styles = GameConfig.Load().Styles;
            var humans = styles.PlayerHumans;
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poses", "_reach");
            Directory.CreateDirectory(dir);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.42f, 0.45f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 2f;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f);
            cam.nearClipPlane = player.Camera.nearClipPlane;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            var red = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.9f, 0.15f, 0.1f) };
            var wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.42f, 0.3f) };
            var places = new[]
            {
                // (where the wrist goes, from the view's foot: a hand touching a thing has its wrist a palm short of it)
                new Place { Name = "table_near", Wrist = new Vector3(0.15f, 0.9f, 0.35f), On = 1 },
                new Place { Name = "table_far", Wrist = new Vector3(0.1f, 0.88f, 0.65f), On = 1 },
                new Place { Name = "floor", Wrist = new Vector3(0.15f, 0.12f, 0.4f) },
                new Place { Name = "shelf_high", Wrist = new Vector3(0.15f, 1.85f, 0.35f), On = 2 },
                new Place { Name = "keypad", Wrist = new Vector3(0.18f, 1.3f, 0.4f), On = 2 },
                new Place { Name = "low_side", Wrist = new Vector3(0.5f, 0.45f, 0.2f) },
                new Place { Name = "left_table", Wrist = new Vector3(-0.15f, 0.9f, 0.4f), Left = true, On = 1 },
            };
            // (the first renders light the floor wrong)
            cam.Render();
            cam.Render();
            var only = System.Environment.GetEnvironmentVariable("WHO");
            var onlyPlace = System.Environment.GetEnvironmentVariable("PLACE");
            bool film = System.Environment.GetEnvironmentVariable("FILM") == "1";
            foreach (var prefab in humans.Where(h => h != null))
            {
                string who = prefab.name.Replace("HumanRig_", "").ToLowerInvariant();
                if (!string.IsNullOrEmpty(only) && who != only) continue;
                var dept = (Department)System.Array.IndexOf(humans, prefab);
                foreach (var place in places)
                {
                    if (!string.IsNullOrEmpty(onlyPlace) && place.Name != onlyPlace) continue;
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
                    // the place and what it is on
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    marker.transform.localScale = Vector3.one * 0.04f;
                    marker.transform.position = place.Wrist;
                    marker.GetComponent<Renderer>().sharedMaterial = red;
                    GameObject stand = null;
                    if (place.On == 1)
                    {
                        stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        stand.transform.localScale = new Vector3(1.2f, 0.04f, 0.7f);
                        stand.transform.position = new Vector3(0f, place.Wrist.y - 0.08f, place.Wrist.z + 0.2f);
                    }
                    else if (place.On == 2)
                    {
                        stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        stand.transform.localScale = new Vector3(1.6f, 2.4f, 0.05f);
                        stand.transform.position = new Vector3(0f, 1.2f, place.Wrist.z + 0.1f);
                    }
                    if (stand != null) stand.GetComponent<Renderer>().sharedMaterial = wood;
                    // the look at the place, out of standing eyes
                    var start = new Vector3(0f, 1.6f, 0f);
                    var to = place.Wrist - start;
                    float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                    var head = new GameObject("Head").transform;
                    head.SetPositionAndRotation(start, Quaternion.Euler(pitch, 0f, 0f));
                    rig.Eyes = head;
                    rig.Pose(0f, false, false, pitch, holding: false);
                    rig.Settle();
                    float hips0 = 0f;
                    rig.BindBones();
                    var hand = place.Left ? rig.m_HandL : rig.HandR;
                    var was = Vector3.zero;
                    var upperBone = place.Left ? rig.m_UpperArmL : rig.m_UpperArmR;
                    var foreBone = place.Left ? rig.m_ForearmL : rig.m_ForearmR;
                    var hinge = Vector3.zero;          // the elbow's bend as the take has it, in the upper arm's own axes
                    float worst = 180f;
                    // a still: wanted from the fifth frame on, shot when it is there; a film: still, reach, hold, let go
                    int frames = film ? FilmFrames : 45;
                    string shots = Path.Combine(dir, "film", $"{who}_{place.Name}");
                    if (film) Directory.CreateDirectory(shots);
                    for (int n = 0; n < frames; n++)
                    {
                        rig.Animator.Update(1f / 30f);
                        bool wanted = film ? n >= FilmReach && n < FilmLetGo : n >= 4;
                        if (wanted) rig.Reach.Want(place.Left, place.Wrist, null, place.On == 2 ? 0.03f : 0.1f);
                        rig.AfterAnimation(1f / 30f);
                        // as PlayerMotor does: the view at the body's own eyes' height, carried with the leaning head
                        // (straight from the eyes: no time passes here for EyeHeight's easing)
                        head.position = new Vector3(0f, rig.EyesNow().y, 0f) + rig.ViewLean;
                        if (n == 3) hips0 = rig.Hips.position.y;
                        // the elbow's bend, signed: against the take's own bend it is bent backwards
                        var bendAxis = Quaternion.Inverse(upperBone.rotation) * Vector3.Cross(foreBone.position - upperBone.position, hand.position - foreBone.position);
                        if (n == 3) hinge = bendAxis.normalized;
                        float bend = Vector3.Angle(foreBone.position - upperBone.position, hand.position - foreBone.position) * Mathf.Sign(Vector3.Dot(bendAxis, hinge));
                        if (n > 3) worst = Mathf.Min(worst, bend);
                        if (!film) continue;
                        float speed = n > 0 ? (hand.position - was).magnitude * 30f : 0f;
                        was = hand.position;
                        Debug.Log($"[ReachFilm] {who} {place.Name} {n / 30f:0.000} {speed:0.000} {(hand.position - place.Wrist).magnitude:0.000} {bend:0}");
                        Picture(go, rig, cam, rt, tex, head, player.Camera.fieldOfView);
                        File.WriteAllBytes(Path.Combine(shots, $"f{n:000}.png"), tex.EncodeToPNG());
                    }
                    Debug.Log($"[Reach] {who} {place.Name}: the elbow bent {worst:0}° at the least (below 0: bent backwards)");
                    if (film)
                    {
                        Object.DestroyImmediate(go);
                        Object.DestroyImmediate(head.gameObject);
                        Object.DestroyImmediate(marker);
                        if (stand != null) Object.DestroyImmediate(stand);
                        continue;
                    }
                    var upper = place.Left ? rig.m_UpperArmL : rig.m_UpperArmR;
                    float arm = (rig.m_ForearmL.position - rig.m_UpperArmL.position).magnitude + (rig.m_HandL.position - rig.m_ForearmL.position).magnitude;
                    float bow = Vector3.Angle(Vector3.up, rig.HeadBone.parent.position - rig.Hips.position);
                    Debug.Log($"[Reach] {who} {place.Name}: the wrist {(hand.position - place.Wrist).magnitude * 100f:0.0} cm off its place " +
                              $"(the shoulder {(place.Wrist - upper.position).magnitude * 100f:0} cm from it, the arm {arm * 100f:0}); " +
                              $"the hips {(rig.Hips.position.y - hips0) * 100f:0} cm up, the trunk bowed {bow:0}° (leant {rig.Reach.m_Leant:0}°); " +
                              $"the view {head.position.x * 100f:0} right {head.position.z * 100f:0} ahead {head.position.y * 100f:0} up (cm)");
                    Picture(go, rig, cam, rt, tex, head, player.Camera.fieldOfView);
                    File.WriteAllBytes(Path.Combine(dir, $"{who}_{place.Name}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(go);
                    Object.DestroyImmediate(head.gameObject);
                    Object.DestroyImmediate(marker);
                    if (stand != null) Object.DestroyImmediate(stand);
                }
            }
            Debug.Log($"[Reach] pictures in {dir}");
        }

        /// <summary>From the side, as the others see the body | out of its own eyes.</summary>
        static void Picture(GameObject go, HumanRig rig, Camera cam, RenderTexture rt, Texture2D tex, Transform head, float fov)
        {
            Show(go, rig, own: false);
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(3.2f, 1.0f, 0.35f);
            cam.transform.LookAt(new Vector3(0f, 0.95f, 0.35f));
            Grab(cam, rt, tex, 0);
            Show(go, rig, own: true);
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(head.position, head.rotation);
            Grab(cam, rt, tex, W);
            tex.Apply();
        }

        /// <summary>A film's frames (30 a second): the hand wanted from <see cref="FilmReach"/>, let go at <see cref="FilmLetGo"/>.</summary>
        const int FilmFrames = 72, FilmReach = 8, FilmLetGo = 44;

        /// <summary>The body as the others see it (the whole skin and the head), or as its owner does (no head, the own skin).</summary>
        static void Show(GameObject go, HumanRig rig, bool own)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == rig.OwnSkin) r.enabled = own;
                else if (r == rig.Skin) { r.enabled = true; r.shadowCastingMode = own ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }
                else if (HumanMath.OnTheHead(r.name)) r.shadowCastingMode = own ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        static void Grab(Camera cam, RenderTexture rt, Texture2D tex, int x)
        {
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), x, 0);
            RenderTexture.active = null;
        }

        public static void Batch()
        {
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); BatchExit.Quit(1); return; }
            BatchExit.Quit(0);
        }
    }
}
