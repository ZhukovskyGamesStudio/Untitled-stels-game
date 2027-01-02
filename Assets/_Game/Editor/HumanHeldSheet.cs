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
    /// Pictures of every thing in the hand, without the game: a department's human under a first-person camera the way the
    /// game holds a thing (the anchor before the eyes, the body's own right hand on it: <see cref="HumanRig.Grip"/>), each
    /// thing shot as the holder sees it, as a teammate sees it, and the hand close up — filling the picture, in its own frame
    /// (thumb's side, little finger's side, palm, back, fingertips, from the eyes), every finger its own colour — a picture a thing →
    /// Logs/held/&lt;who&gt;/&lt;NN&gt;_&lt;id&gt;.png. Menu Stealth → Human Held Pictures, or in batch with graphics
    /// (Tools/human_held.sh; WHO=backend — the person, ONLY=hammer,radio — these things, TILE=512 — a view's pixels).
    /// </summary>
    public static class HumanHeldSheet
    {
        const float EyeHeight = 1.6f;
        /// <summary>How deep skin may lie in other skin or in the held thing and still be flesh pressed in, metres.</summary>
        const float Give = 0.002f;

        [MenuItem("Stealth/Human Held Pictures")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var humans = GameConfig.Load().Styles.PlayerHumans;
            var styles = GameConfig.Load().Styles;
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            string onlyWho = System.Environment.GetEnvironmentVariable("WHO");
            if (string.IsNullOrEmpty(onlyWho)) onlyWho = "backend";
            string onlyItems = System.Environment.GetEnvironmentVariable("ONLY");
            var wanted = string.IsNullOrEmpty(onlyItems) ? null : onlyItems.Split(',').Select(s => s.Trim()).ToArray();
            bool grips = System.Environment.GetEnvironmentVariable("GRIPS") != "0";      // (GRIPS=0: the old fist and cupped palm)
            string outName = grips ? "held" : "held_old";
            bool solve = System.Environment.GetEnvironmentVariable("SOLVE") == "1";
            float use = float.TryParse(System.Environment.GetEnvironmentVariable("USE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float u0) ? u0 : -1f;
            float pitch = float.TryParse(System.Environment.GetEnvironmentVariable("PITCH"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p0) ? p0 : 0f;
            var baked = AssetDatabase.LoadAssetAtPath<HeldGrips>(HeldGripBaker.Path);
            int tile = int.TryParse(System.Environment.GetEnvironmentVariable("TILE"), out int t0) ? t0 : 640;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.None;                 // (a shadow passes for a flaw)
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.5f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(20f, -40f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.46f, 0.5f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.26f, 0.3f);
            var rt = new RenderTexture(tile, tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(tile, tile, TextureFormat.RGB24, false);

            foreach (var prefab in humans.Where(h => h != null))
            {
                string who = prefab.name.Replace("HumanRig_", "").ToLowerInvariant();
                if (who != onlyWho) continue;
                var dept = (Department)System.Array.IndexOf(humans, prefab);
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", outName, who);
                Directory.CreateDirectory(dir);
                int pictures = 0;
                var report = new System.Text.StringBuilder();
                for (int shape = 0; shape <= ItemCatalog.Shapes.Length; shape++)
                {
                    // (after the things: the shelter map open in both hands — ONLY=heldmap)
                    bool isMap = shape == ItemCatalog.Shapes.Length;
                    if (isMap && (baked == null || baked.Map(false) == null || !grips)) continue;
                    string id = isMap ? "heldmap" : ItemCatalog.Shapes[shape].Id;
                    if (wanted != null && !wanted.Contains(id)) continue;
                    var model = isMap ? player.HeldMap : visuals.Model(shape);
                    if (model == null) continue;

                    // a new rig a thing: a rig already drawn this editor frame keeps its first pose
                    var go = Object.Instantiate(prefab);
                    var rig = go.GetComponent<HumanRig>();
                    // (the loose hand of the model's rest pose: what a grip's fingers close from)
                    var rest = Enumerable.Range(0, HeldGrip.FingerBones).Select(i => rig.Animator.GetBoneTransform(HeldGrip.Bone(i)).localRotation).ToArray();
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
                    var head = new GameObject("Head").transform;
                    head.SetPositionAndRotation(new Vector3(0f, EyeHeight, 0f), Quaternion.Euler(pitch, 0f, 0f));       // (PITCH=30: looking down)
                    var at = player.HeldThing.parent;
                    var anchor = new GameObject("Anchor").transform;
                    anchor.SetParent(head, false);
                    if (isMap) anchor.SetLocalPositionAndRotation(HeldGripRules.MapFromEyes, Quaternion.identity);
                    else anchor.SetLocalPositionAndRotation(at.localPosition, at.localRotation);
                    rig.Eyes = head;
                    rig.Grip = anchor;
                    rig.Cupped = isMap || ItemCatalog.HeldPoseOf(shape).Compact;
                    rig.Pose(0f, false, false, pitch, holding: true);
                    rig.Settle();
                    for (float t = 0f; t < 0.9f; t += 1f / 30f)
                    {
                        rig.Animator.Update(1f / 30f);
                        rig.AfterAnimation(1f / 30f);
                    }
                    var thing = Object.Instantiate(model, anchor, false);
                    if (isMap)
                    {
                        thing.SetActive(true);
                        thing.transform.localPosition = Vector3.zero;
                        rig.Grip = thing.transform;
                        rig.Hold = baked.Map(false);
                        rig.HoldLeft = baked.Map(true);
                        for (int n = 0; n < 4; n++)
                        {
                            rig.Animator.Update(1f / 30f);
                            rig.AfterAnimation(1f / 30f);
                        }
                        // (an arm too short for its place on the sheet comes nearer to the body, the fingers through the paper)
                        float Off(HeldGrip g, HumanBodyBones hand) => (rig.Grip.position + rig.Grip.rotation * g.Wrist - rig.Animator.GetBoneTransform(hand).position).magnitude * 1000f;
                        Debug.Log($"[Held] {id}: the right wrist {Off(rig.Hold, HumanBodyBones.RightHand):0.0} mm off its place, the left {Off(rig.HoldLeft, HumanBodyBones.LeftHand):0.0} mm");
                    }
                    else
                    {
                        PlayerHand.HeldLocal(shape, PlayerHand.ModelBounds(shape), out var p, out var q, out float s);
                        thing.transform.localScale = Vector3.one * s;
                        thing.transform.SetLocalPositionAndRotation(p, q);
                    }
                    if (grips && !isMap)
                    {
                        // the grip the game holds it by (Data/HeldGrips, baked) — or, SOLVE=1 or none baked, one made now on
                        // this very person (Editor/HeldGripSolver) — then the arm brought to it as the game does
                        var held = solve || baked == null ? null : baked.Of(shape);
                        if (held != null) thing.transform.SetLocalPositionAndRotation(held.Thing, held.ThingTurn);
                        else
                        {
                            var log = new System.Text.StringBuilder();
                            held = HeldGripSolver.Solve(rig, anchor, head, thing.transform, shape, rest, log);
                            Debug.Log("[Held] " + log);
                        }
                        rig.Hold = held;
                        if (use >= 0f && id is "screwdriver" or "proscrewdriver")
                        {
                            // the screwdriver at work, `use` seconds into it (as PlayerController.AnchorNow does)
                            var size = ItemCatalog.ModelSize(shape);
                            float end = ItemCatalog.HeldPoseOf(shape).Forward < 0f ? -1f : 1f;
                            var at0 = anchor.localPosition;
                            var turn0 = anchor.localRotation;
                            HeldGripRules.Unscrew(ref at0, ref turn0, held.Thing + held.ThingTurn * (new Vector3(0f, size.y * 0.5f, 0f) * thing.transform.localScale.x),
                                held.ThingTurn * (Vector3.right * end), 1f, use);
                            anchor.SetLocalPositionAndRotation(at0, turn0);
                        }
                        if (use >= 0f && id is "keyboard" or "prokeyboard" && baked != null)
                        {
                            rig.Types = true;
                            rig.TypeOn = thing.transform;
                            rig.TypeBox = PlayerHand.ModelBounds(shape);
                            rig.TypeHand = baked.Typing;
                            rig.UseClock = use;
                            rig.Pose(0f, false, false, pitch, holding: true);
                            rig.Settle();
                        }
                        float came = 0f;
                        for (int n = 0; n < 4; n++)
                        {
                            rig.Animator.Update(1f / 30f);
                            rig.AfterAnimation(1f / 30f);
                            came = Mathf.Max(came, rig.Came);
                        }
                        if (came > 0.001f) Debug.Log($"[Held] {id}: the arm is {came * 1000f:0.0} mm too short for its place");
                    }

                    // a picture a thing: four views across, two rows
                    var strip = new Texture2D(tile * 4, tile * 2, TextureFormat.RGB24, false);

                    void Shoot(int cell)
                    {
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        var seen = tex.GetPixels();
                        // (the holder's square shows the game's whole 16:9 width: above and below the game's own frame it is darkened)
                        if (cell == 0)
                            for (int i = 0; i < seen.Length; i++)
                                if (Mathf.Abs((i / tile + 0.5f) / tile - 0.5f) > 0.5f * 9f / 16f) seen[i] *= 0.35f;
                        strip.SetPixels((cell % 4) * tile, (1 - cell / 4) * tile, tile, tile, seen);
                    }

                    // 1. as the holder sees it: the game's camera in the eyes, the body without its head
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == rig.OwnSkin) r.enabled = true;
                        else if (HumanMath.OnTheHead(r.name) || r == rig.Skin) r.forceRenderingOff = true;
                    }
                    cam.orthographic = false;
                    cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(Camera.VerticalToHorizontalFieldOfView(player.Camera.fieldOfView, 16f / 9f), 1f);
                    cam.nearClipPlane = player.Camera.nearClipPlane;
                    cam.transform.SetPositionAndRotation(head.position, head.rotation);
                    Shoot(0);

                    // 2. as a teammate sees it: the whole figure's upper half from the front right
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == rig.OwnSkin) r.enabled = false;
                        else r.forceRenderingOff = false;
                    }
                    cam.fieldOfView = 30f;
                    cam.nearClipPlane = 0.05f;
                    var chest = new Vector3(0.05f, 1.32f, 0.12f);
                    cam.transform.position = chest + new Vector3(0.75f, 0.15f, 1.75f);
                    cam.transform.rotation = Quaternion.LookRotation(chest - cam.transform.position);
                    Shoot(1);

                    // 3–8. The hand close up, filling the picture, in the hand's OWN frame (the same six views whatever the
                    // arm does) and painted by the bone each part follows — thumb red, index orange, middle yellow, ring
                    // green, little blue, the palm pale, the forearm grey: a finger through a thing or through another
                    // finger shows at a glance (in the skin's one colour it did not).
                    var an = rig.Animator;
                    var hand = an.GetBoneTransform(HumanBodyBones.RightHand);
                    Vector3 F = (an.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position - hand.position).normalized;
                    Vector3 T = (an.GetBoneTransform(HumanBodyBones.RightIndexProximal).position - an.GetBoneTransform(HumanBodyBones.RightLittleProximal).position).normalized;
                    Vector3 P = Vector3.Cross(F, T).normalized;
                    if (Vector3.Dot(P, an.GetBoneTransform(HumanBodyBones.RightThumbIntermediate).position - an.GetBoneTransform(HumanBodyBones.RightIndexProximal).position) < 0f) P = -P;
                    T = Vector3.Cross(P, F);
                    var palmInHand = hand.InverseTransformDirection(P);
                    var fingerBones = Enumerable.Range(0, HeldGrip.FingerBones).Select(i => an.GetBoneTransform(HeldGrip.Bone(i))).ToArray();
                    var fingerColours = new[] { new Color(0.9f, 0.15f, 0.12f), new Color(1f, 0.55f, 0.1f), new Color(0.95f, 0.9f, 0.15f), new Color(0.2f, 0.75f, 0.25f), new Color(0.2f, 0.45f, 0.95f) };
                    string[] fingerNames = { "thumb", "index", "middle", "ring", "little" };
                    // the palm and the back of the hand apart (both follow the hand's one bone: told by which way the skin faces)
                    Color palmColour = new(0.6f, 0.36f, 0.2f), backColour = new(0.55f, 0.3f, 0.9f), edgeColour = new(0.92f, 0.9f, 0.86f);
                    Color inFinger = new(1f, 0f, 1f, 0f), inThing = new(0f, 1f, 1f, 0f);     // (alpha 0: a cut — drawn over everything, BoneTint's second pass)
                    var forearm = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    var tintMaterial = new Material(Shader.Find("Hidden/Stealth/BoneTint"));
                    // the thing's surface again (the grip's solver took its colliders away): what is inside it is a cut
                    var thingColliders = new System.Collections.Generic.List<MeshCollider>();
                    foreach (var mf in thing.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null) continue;
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        thingColliders.Add(mc);
                    }
                    Physics.SyncTransforms();
                    bool backfaces = Physics.queriesHitBackfaces;
                    Physics.queriesHitBackfaces = true;
                    var cuts = new System.Collections.Generic.SortedDictionary<string, (float deep, int count)>();
                    void Cut(string pair, float deep)
                    {
                        cuts.TryGetValue(pair, out var c);
                        cuts[pair] = (Mathf.Max(c.deep, deep), c.count + 1);
                    }
                    foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (skin != rig.Skin || skin.sharedMesh == null) continue;
                        var mesh = Object.Instantiate(skin.sharedMesh);
                        var weights = mesh.boneWeights;
                        var bonesOf = skin.bones;
                        var normals = mesh.normals;
                        var binds = mesh.bindposes;
                        // The posed skin in the world: every vertex with the bone it follows most, rigidly (its place in that
                        // bone's frame from the mesh's bind pose) — the same skin the grip's solver closes the fingers by.
                        // (SkinnedMeshRenderer.BakeMesh gave vertices a centimetre or two off their bones on this scaled rig,
                        // whichever way its scale was taken: every finger read as inside its neighbour.)
                        var posed = new Mesh();
                        var restVerts = mesh.vertices;
                        var skinAt = new Vector3[restVerts.Length];
                        for (int v = 0; v < restVerts.Length; v++)
                        {
                            int b0 = weights[v].boneIndex0;
                            skinAt[v] = bonesOf[b0] != null ? bonesOf[b0].localToWorldMatrix.MultiplyPoint(binds[b0].MultiplyPoint(restVerts[v])) : Vector3.zero;
                        }
                        // which finger bone (0…14) each vertex follows, −1 the hand, −2 anything else
                        var part = new int[weights.Length];
                        for (int v = 0; v < weights.Length; v++)
                        {
                            var bone = bonesOf[weights[v].boneIndex0];
                            int f = System.Array.IndexOf(fingerBones, bone);
                            part[v] = f >= 0 ? f : bone == hand ? -1 : -2;
                        }
                        // every finger bone as a capsule fitted to its own skin: from its joint to the next (the last: its
                        // skin's far end), as thick as its skin is from that line
                        var boneFrom = new Vector3[HeldGrip.FingerBones];
                        var boneTo = new Vector3[HeldGrip.FingerBones];
                        var thick = new float[HeldGrip.FingerBones];
                        float Off(Vector3 q, int k)
                        {
                            var ab = boneTo[k] - boneFrom[k];
                            float t = Mathf.Clamp01(Vector3.Dot(q - boneFrom[k], ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
                            return (q - (boneFrom[k] + ab * t)).magnitude;
                        }
                        for (int k = 0; k < HeldGrip.FingerBones; k++)
                        {
                            boneFrom[k] = fingerBones[k].position;
                            if (k % 3 < 2) boneTo[k] = fingerBones[k + 1].position;
                            else
                            {
                                var away = (boneFrom[k] - fingerBones[k - 1].position).normalized;
                                float far = 0f;
                                for (int v = 0; v < part.Length; v++)
                                    if (part[v] == k) far = Mathf.Max(far, Vector3.Dot(skinAt[v] - boneFrom[k], away));
                                boneTo[k] = boneFrom[k] + away * Mathf.Max(0.01f, far - 0.006f);
                            }
                            var offs = new System.Collections.Generic.List<float>();
                            for (int v = 0; v < part.Length; v++)
                                if (part[v] == k) offs.Add(Off(skinAt[v], k));
                            offs.Sort();
                            thick[k] = offs.Count > 0 ? Mathf.Clamp(offs[offs.Count / 2], 0.005f, 0.016f) : 0.008f;
                        }
                        var box = new Bounds(thing.transform.position, Vector3.zero);
                        foreach (var r in thing.GetComponentsInChildren<Renderer>()) box.Encapsulate(r.bounds);
                        box.Expand(0.01f);
                        var six = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                        var colours = new Color[weights.Length];
                        for (int v = 0; v < weights.Length; v++)
                        {
                            int k = part[v];
                            if (k >= 0)
                            {
                                var c = fingerColours[k / 3] * (1f - 0.16f * (k % 3));     // (a finger's three bones a shade apart: the joints show)
                                c.a = 1f;
                                colours[v] = c;
                            }
                            else if (k == -1)
                            {
                                var bind = binds[weights[v].boneIndex0];
                                float faces = Vector3.Dot(bind.MultiplyVector(normals[v]).normalized, palmInHand);
                                colours[v] = faces > 0.25f ? palmColour : faces < -0.25f ? backColour : edgeColour;
                            }
                            else
                            {
                                var bone = bonesOf[weights[v].boneIndex0];
                                colours[v] = bone != null && (bone == forearm || bone.IsChildOf(forearm)) ? new Color(0.55f, 0.55f, 0.6f) : new Color(0.8f, 0.7f, 0.66f);
                            }
                            if (k < -1) continue;
                            // (a vertex shared between bones — a web, a joint's crease — is not where this one bone would put it: not judged)
                            if (weights[v].weight0 < 0.5f) continue;
                            // a cut: this skin inside another finger …
                            if (k >= 0)
                            {
                                for (int other = 0; other < HeldGrip.FingerBones; other++)
                                {
                                    if (other / 3 == k / 3) continue;
                                    float deep = thick[other] * 0.9f - Off(skinAt[v], other);
                                    // Skin gives: a finger or a thing up to Give deep in another finger's skin is flesh pressed in, as
                                    // in life (the user's rule, 01.12.2026); deeper is a finger INSIDE a finger — a cut. Neighbours
                                    // share the web at their roots: their first bones are not told apart there.
                                    bool neighbours = k / 3 > 0 && other / 3 > 0 && Mathf.Abs(k / 3 - other / 3) == 1;
                                    if (deep < Give) continue;
                                    if (neighbours && (k % 3 == 0 || other % 3 == 0)) continue;
                                    // (the thumb's root and the index finger's share the web between them, as neighbours' roots do)
                                    if ((k == 0 && other == 3) || (k == 3 && other == 0)) continue;
                                    colours[v] = inFinger;
                                    Cut($"{fingerNames[k / 3]} in {fingerNames[other / 3]}", deep);
                                }
                            }
                            // … or inside the thing: every way out of here goes through the thing's surface from behind
                            if (box.Contains(skinAt[v]))
                            {
                                int inside = 0;
                                float nearest = float.MaxValue;
                                foreach (var d in six)
                                {
                                    float first = float.MaxValue;
                                    bool behind = false;
                                    foreach (var mc in thingColliders)
                                        if (mc.Raycast(new Ray(skinAt[v], d), out var hit, 1f) && hit.distance < first)
                                        {
                                            first = hit.distance;
                                            behind = Vector3.Dot(hit.normal, d) > 0f;
                                        }
                                    if (first < float.MaxValue && behind) { inside++; nearest = Mathf.Min(nearest, first); }
                                }
                                if (inside >= 5 && nearest > Give)
                                {
                                    colours[v] = inThing;
                                    Cut($"{(k >= 0 ? fingerNames[k / 3] : "palm")} in thing", nearest);
                                }
                            }
                        }
                        mesh.colors = colours;
                        skin.sharedMesh = mesh;
                        skin.sharedMaterials = skin.sharedMaterials.Select(_ => tintMaterial).ToArray();
                        Object.DestroyImmediate(posed);
                    }
                    Physics.queriesHitBackfaces = backfaces;
                    foreach (var mc in thingColliders) Object.DestroyImmediate(mc);
                    // the cuts in numbers (a picture can hide one; a number cannot): Logs/held/<who>/cuts.txt
                    string cutLine = cuts.Count == 0 ? "clean" : string.Join("; ", cuts.Select(c => $"{c.Key} {c.Value.deep * 1000f:0.0} mm ({c.Value.count})"));
                    report.AppendLine($"{id}: {cutLine}");
                    Debug.Log($"[Cuts] {id}: {cutLine}");
                    var centre = hand.position + F * 0.075f;
                    cam.orthographic = true;
                    cam.orthographicSize = 0.1f;
                    // from the thumb's side, from the little finger's, onto the palm, onto the back, from the fingertips
                    var from = new[] { T, -T, P, -P, F };
                    var upOf = new[] { F, F, F, F, -P };
                    for (int i = 0; i < from.Length; i++)
                    {
                        cam.transform.position = centre + from[i] * 1f;
                        cam.transform.rotation = Quaternion.LookRotation(-from[i], upOf[i]);
                        cam.nearClipPlane = 1f - 0.16f;                           // (the body and the other arm before the hand: cut away)
                        cam.farClipPlane = 1f + 0.3f;
                        Shoot(2 + i);
                    }
                    // … and from the eyes, the hand filling the picture
                    cam.orthographic = false;
                    cam.farClipPlane = 50f;
                    cam.nearClipPlane = 0.05f;
                    cam.transform.position = head.position;
                    cam.transform.rotation = Quaternion.LookRotation(centre - head.position, Vector3.up);
                    cam.fieldOfView = 2f * Mathf.Atan(0.11f / (centre - head.position).magnitude) * Mathf.Rad2Deg;
                    Shoot(7);
                    Object.DestroyImmediate(tintMaterial);
                    strip.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"{shape:00}_{id}.png"), strip.EncodeToPNG());
                    pictures++;
                    Object.DestroyImmediate(strip);
                    Object.DestroyImmediate(go);
                    Object.DestroyImmediate(head.gameObject);
                }
                File.WriteAllText(Path.Combine(dir, wanted == null ? "cuts.txt" : "cuts_only.txt"), report.ToString());
                Debug.Log($"[Held] {who}: {pictures} pictures in {dir}");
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
