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
    /// without the game: a palm laid on a table near and far, on the floor and on a wall high up, a fingertip on a keypad,
    /// a loose hand low to the side, a pinch in the air, a code typed — each from the side (as the others see the body),
    /// out of its own eyes (as the player does, the view carried with the leaning head) and close up at the point, side by
    /// side → Logs/poses/_reach/&lt;who&gt;_&lt;place&gt;.png; the log says how far the fingertip, palm or wrist is off its
    /// place, how far the body went down and leant, and where the view is. <c>FILM=1</c>: the reach in time instead — still,
    /// the hand to the place, held (the code's keys tapped one after another), let go, 30 frames a second →
    /// Logs/poses/_reach/film/&lt;who&gt;_&lt;place&gt;/ (and the hand's speed and the fingertip's depth in the wall
    /// each frame in the log). Menu Stealth → Human Reach Pictures, or in batch with graphics: <c>Tools/human_reach.sh</c>.
    /// </summary>
    public static class HumanReachSheet
    {
        struct Place
        {
            public string Name;
            /// <summary>The point the hand goes to: touched (<see cref="How"/>), or the wrist's place.</summary>
            public Vector3 Point;
            public bool Left;
            /// <summary>What the point is on: 0 the floor or nothing, 1 a table top, 2 a wall (facing the person).</summary>
            public int On;
            /// <summary>How the hand goes there: 0 the wrist to the point, the hand loose; 1 the index fingertip on it; 2 the palm on it; 3 a pinch at it.</summary>
            public int How;
            /// <summary>A code typed: the keys one after another, each tapped (off the point, on the wall: right, up).</summary>
            public Vector2[] Keys;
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
            var tex = new Texture2D(W * 3, H, TextureFormat.RGB24, false);
            var red = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.9f, 0.15f, 0.1f) };
            var wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.42f, 0.3f) };
            var places = new[]
            {
                // (from the view's foot; a touch is on the surface itself)
                new Place { Name = "table_near", Point = new Vector3(0.15f, 0.78f, 0.42f), On = 1, How = 2 },
                new Place { Name = "table_far", Point = new Vector3(0.1f, 0.78f, 0.62f), On = 1, How = 2 },
                new Place { Name = "floor", Point = new Vector3(0.15f, 0f, 0.35f), How = 2 },
                new Place { Name = "shelf_high", Point = new Vector3(0.15f, 1.9f, 0.45f), On = 2, How = 2 },
                new Place { Name = "keypad", Point = new Vector3(0.18f, 1.3f, 0.5f), On = 2, How = 1 },
                new Place { Name = "keypad_low", Point = new Vector3(0.12f, 1.05f, 0.45f), On = 2, How = 1 },
                new Place { Name = "low_side", Point = new Vector3(0.5f, 0.45f, 0.2f) },
                new Place { Name = "pinch", Point = new Vector3(0.2f, 1.1f, 0.4f), How = 3 },
                new Place
                {
                    Name = "code", Point = new Vector3(0.18f, 1.3f, 0.5f), On = 2, How = 1,
                    Keys = new[] { new Vector2(0f, 0.025f), new Vector2(0.025f, -0.025f), new Vector2(-0.025f, 0f), new Vector2(0f, -0.05f) },
                },
                new Place { Name = "left_table", Point = new Vector3(-0.15f, 0.78f, 0.45f), Left = true, On = 1, How = 2 },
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
                    marker.transform.localScale = Vector3.one * 0.015f;
                    marker.transform.position = place.Point;
                    marker.GetComponent<Renderer>().sharedMaterial = red;
                    GameObject stand = null;
                    if (place.On == 1)
                    {
                        stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        stand.transform.localScale = new Vector3(1.2f, 0.04f, 0.7f);
                        stand.transform.position = new Vector3(0f, place.Point.y - 0.02f, place.Point.z + 0.2f);
                    }
                    else if (place.On == 2)
                    {
                        stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        stand.transform.localScale = new Vector3(1.6f, 2.4f, 0.05f);
                        stand.transform.position = new Vector3(0f, 1.2f, place.Point.z + 0.025f);
                    }
                    if (stand != null) stand.GetComponent<Renderer>().sharedMaterial = wood;
                    // the look at the place, out of standing eyes
                    var start = new Vector3(0f, 1.6f, 0f);
                    var to = place.Point - start;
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
                    int frames = film ? (place.Keys != null ? CodeFrames : FilmFrames) : 45;
                    int letGo = place.Keys != null ? CodeLetGo : FilmLetGo;
                    var normal = place.On == 2 ? Vector3.back : Vector3.up;
                    int key = 0;
                    bool tapped = false;
                    string shots = Path.Combine(dir, "film", $"{who}_{place.Name}");
                    if (film) Directory.CreateDirectory(shots);
                    for (int n = 0; n < frames; n++)
                    {
                        rig.Animator.Update(1f / 30f);
                        bool wanted = film ? n >= FilmReach && n < letGo : n >= 4;
                        if (wanted && place.How == 0) rig.Reach.Want(place.Left, place.Point, null, 0.1f, HandShape.Relaxed);
                        if (wanted && place.How == 1 && place.Keys == null) rig.Reach.Touch(place.Left, place.Point, normal, HandShape.Point);
                        if (wanted && place.How == 3) rig.Reach.Want(place.Left, place.Point, null, 0.05f, HandShape.Pinch);
                        if (wanted && place.Keys != null)
                        {
                            // each key: there — a tap — when it is done, the next key
                            var k = place.Keys[key];
                            rig.Reach.Touch(place.Left, place.Point + new Vector3(k.x, k.y, 0f), normal, HandShape.Point);
                            if (!tapped && rig.Reach.There(place.Left)) { rig.Reach.Tap(place.Left); tapped = true; }
                            else if (tapped && !rig.Reach.Tapping(place.Left) && key < place.Keys.Length - 1) { key++; tapped = false; }
                        }
                        if (wanted && place.How == 2) rig.Reach.Touch(place.Left, place.Point, normal, HandShape.Flat, palm: true, width: 0.1f);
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
                        float tipIn = place.How == 1 ? hand.TransformPoint(rig.Fingers.Tip(place.Left, HandShape.Point)).z - place.Point.z : 0f;
                        Debug.Log($"[ReachFilm] {who} {place.Name} {n / 30f:0.000} {speed:0.000} {(hand.position - place.Point).magnitude:0.000} {bend:0} {tipIn * 1000f:0.0}");
                        Picture(go, rig, cam, rt, tex, head, player.Camera.fieldOfView, place.Point, normal);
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
                    var contact = place.How == 1 ? hand.TransformPoint(rig.Fingers.Tip(place.Left, HandShape.Point))
                        : place.How == 2 ? hand.TransformPoint(rig.Fingers.PalmMiddle(place.Left)) : hand.position;
                    var rest = rig.Forearms.FirstOrDefault(f => f.Bone == foreBone).HandRest;
                    float wristBend = Quaternion.Angle(foreBone.rotation * rest, hand.rotation);
                    Debug.Log($"[Reach] {who} {place.Name}: the {(place.How == 1 ? "fingertip" : place.How == 2 ? "palm" : "wrist")} {(contact - place.Point).magnitude * 100f:0.0} cm off its place, the wrist bent {wristBend:0}° " +
                              $"(the shoulder {(place.Point - upper.position).magnitude * 100f:0} cm from it, the arm {arm * 100f:0}); " +
                              $"the hips {(rig.Hips.position.y - hips0) * 100f:0} cm up, the trunk bowed {bow:0}° (leant {rig.Reach.m_Leant:0}°); " +
                              $"the view {head.position.x * 100f:0} right {head.position.z * 100f:0} ahead {head.position.y * 100f:0} up (cm)");
                    Picture(go, rig, cam, rt, tex, head, player.Camera.fieldOfView, place.Point, normal);
                    File.WriteAllBytes(Path.Combine(dir, $"{who}_{place.Name}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(go);
                    Object.DestroyImmediate(head.gameObject);
                    Object.DestroyImmediate(marker);
                    if (stand != null) Object.DestroyImmediate(stand);
                }
            }
            Debug.Log($"[Reach] pictures in {dir}");
        }

        /// <summary>From the side, as the others see the body | out of its own eyes | close up at the point.</summary>
        static void Picture(GameObject go, HumanRig rig, Camera cam, RenderTexture rt, Texture2D tex, Transform head, float fov, Vector3 point, Vector3 normal)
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
            // close up: the hand at its point from the right, a little over it and off the surface
            Show(go, rig, own: false);
            cam.fieldOfView = 40f;
            cam.transform.position = point + Vector3.right * 0.3f + Vector3.up * 0.08f + normal * 0.1f;
            cam.transform.LookAt(point + normal * 0.03f);
            Grab(cam, rt, tex, 2 * W);
            tex.Apply();
        }

        /// <summary>A film's frames (30 a second): the hand wanted from <see cref="FilmReach"/>, let go at <see cref="FilmLetGo"/>.</summary>
        const int FilmFrames = 72, FilmReach = 8, FilmLetGo = 44;
        /// <summary>A code's film: longer, the keys typed one after another.</summary>
        const int CodeFrames = 150, CodeLetGo = 120;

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
