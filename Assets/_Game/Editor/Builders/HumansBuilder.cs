using Stealth.Player;
using Stealth.Level;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The rigged humans shown instead of the player model (Tools/Blender/human.py → Art/Models/Humans): import settings
    /// (a humanoid Avatar described from the common skeleton in a T-pose — <see cref="HumanSkeleton"/> —, looping in-place
    /// takes), one Animator controller for everybody playing one shared set of humanoid takes in layers with avatar masks
    /// (the legs, the upper body with the hands' IK, the head and face, the right hand's grip), each person's materials — URP Lit with the maps baked
    /// from the sculpt (albedo, a tangent-space normal map, occlusion and smoothness in one mask) — and the prefab with
    /// <see cref="HumanRig"/>.
    /// </summary>
    public static class HumansBuilder
    {
        [System.Serializable] sealed class PresetJson { public string who, hair, brow; public float[] hair_colour, iris, values; }
        [System.Serializable] sealed class PresetsJson { public PresetJson[] presets; }

        const string HumanFbx = ModelsDir + "/Humans/human_scientist.fbx";

        const string HumansDataDir = StylesBuilder.StylesDir + "/Humans";

        const string HumanControllerPath = HumansDataDir + "/HumanRig.controller";

        const string HumanPrefabPath = PrefabsDir + "/Player/HumanRig_Scientist.prefab";

        /// <summary>The file whose takes every person plays (humanoid clips retarget onto every Avatar).</summary>
        const string SharedTakes = ModelsDir + "/Humans/human_base.fbx";

        /// <summary>The one model of every player (human.py base): each department's prefab is it with the department's preset.</summary>
        const string BaseFbx = ModelsDir + "/Humans/human_base.fbx";

        const string HumanGripPath = HumansDataDir + "/HumanGrip.anim", HumanCupPath = HumansDataDir + "/HumanCup.anim";

        /// <summary>Builds the rigged human (null when the model has not been exported yet).</summary>
        internal static GameObject BuildHumanRig() => BuildHumanRig(HumanFbx, HumanPrefabPath, "HumanRig_Scientist");

        internal static GameObject BuildHumanRig(string fbx, string prefabPath, string rootName, string preset = null)
        {
            string HumanFbx = fbx, HumanPrefabPath = prefabPath;
            if (!(AssetImporter.GetAtPath(HumanFbx) is ModelImporter imp)) { Debug.LogWarning($"[Builder] {HumanFbx} missing: run Tools/Blender/human.py"); return null; }
            ConfigureHumanImport(imp);
            EnsureFolder(HumansDataDir);
            // one set of humanoid takes for everybody (retargeted onto each person's Avatar): the shared file's
            if (AssetImporter.GetAtPath(SharedTakes) is ModelImporter shared && shared != imp) ConfigureHumanImport(shared);
            var clips = AssetDatabase.LoadAllAssetsAtPath(AssetImporter.GetAtPath(SharedTakes) != null ? SharedTakes : HumanFbx)
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n);
            var controller = BuildHumanController(Clip("Idle"), Clip("Walk"), Clip("Run"), Clip("CrouchIdle"), Clip("CrouchWalk"), Clip("Down"), Clip("Sit"),
                Clip("Climb"), Clip("Terminal"), Clip("Work"), Clip("Kneel"), System.Array.ConvertAll(Hits, m => Clip("Hit" + m)));

            // the person's own maps: the skin and the eyes on one atlas (human_<who>_skin_*), each item of the own outfit on its
            // own as the wardrobe's are (human_<who>__<item>_outfit_*); an older person's outfit all on one (human_<who>_outfit_*)
            string who = System.IO.Path.GetFileNameWithoutExtension(fbx).Substring("human_".Length);
            ConfigureHumanTextures();
            var skin = HumanMaps($"Human_{who}_Skin", who, "skin");
            var eyes = HumanMaps($"Human_{who}_Eyes", who, "skin", normal: false);
            var own = SidecarOf(fbx).Items;
            Material OutfitOf(string slot)
            {
                if (slot == null || !own.TryGetValue(slot, out var item)) return HumanMaps($"Human_{who}_Outfit", who, "outfit");
                if (!HasMaps($"{who}__{item}")) Debug.LogError($"human_{who}: its {item} has no maps (human_{who}__{item}_outfit_*)");
                return HumanMaps($"Human_{who}__{item}", $"{who}__{item}", "outfit");
            }
            return Prefab(HumanPrefabPath, () =>
            {
                // the model under a root: the import turns Blender's front (-Y) to -Z, the root faces +Z like the player
                var go = new GameObject(rootName);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HumanFbx));
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Model";
                model.transform.SetParent(go.transform, false);
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                // every figure is sculpted on the same skeleton (they share the takes); the base's people differ by their
                // preset (the height slider scales the rig's root), an older person's height is the model's scale
                model.transform.localScale = Vector3.one * (preset != null ? 1f : HumanHeight(who));
                foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    // ("<part>.<slot>": a renderer of the person's own outfit — the part says the material)
                    string part = WardrobeRules.PartOf(r.gameObject.name);
                    // (hair cards — the hair, the brows of hairs: the strand material, tinted per player by HumanRig.ApplyLook)
                    bool brows = part.StartsWith("Brows");                 // (fine hairs on the skin: blended, no shadow of their own)
                    r.sharedMaterial = brows ? BrowMaterial($"Human_{who}_Brows", HairColourOf(who))
                        : part == "Hair" ? HairCardMaterial($"Human_{who}_Hair", HairColourOf(who), false, SidecarOf(fbx).Sheen, SidecarOf(fbx).Strands)
                        : part.StartsWith("AccentHead") ? skin : part.StartsWith("Sclera") ? eyes : OutfitOf(WardrobeRules.SlotOfPart(r.gameObject.name));
                    r.shadowCastingMode = brows ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.updateWhenOffscreen = false;
                }
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                if (!model.TryGetComponent<Animator>(out var animator)) animator = model.AddComponent<Animator>(); // (?? misses Unity's fake null)
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                var rig = go.AddComponent<HumanRig>();
                rig.Animator = animator;
                rig.ModelScale = model.transform.localScale.y;
                if (preset != null && PresetOf(fbx, preset) is { } p)
                {
                    rig.Preset = p.look;                                  // (the department's person as the editor's sliders)
                    rig.PresetHairColour = p.hair;
                    rig.PresetIrisColour = p.iris;
                }
                var bones = model.GetComponentsInChildren<Transform>(true);
                rig.HeadBone = bones.FirstOrDefault(t => t.name == "head");
                rig.Hips = bones.FirstOrDefault(t => t.name == "hips");
                rig.FootL = bones.FirstOrDefault(t => t.name == "foot.L");
                rig.FootR = bones.FirstOrDefault(t => t.name == "foot.R");
                rig.ToeL = bones.FirstOrDefault(t => t.name == "toe.L");
                rig.ToeR = bones.FirstOrDefault(t => t.name == "toe.R");
                rig.HandR = bones.FirstOrDefault(t => t.name == "hand.R");
                rig.Chest = bones.FirstOrDefault(t => t.name == "chest");
                // the IK callbacks come to the Animator's own object: a relay hands them to the rig
                model.AddComponent<HumanIK>().Rig = rig;
                // the wardrobe: the person's own outfit, slot by slot (its renderers are "<part>.<slot>"; the item names from human.py's sidecar)
                var wardrobe = go.AddComponent<HumanWardrobe>();
                wardrobe.Who = who;
                wardrobe.Model = model.transform;
                wardrobe.Own = model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Select(r => (slot: WardrobeRules.SlotOfPart(r.gameObject.name), r)).Where(x => x.slot != null)
                    .GroupBy(x => x.slot)
                    .Select(g => new HumanWardrobe.Worn { Slot = g.Key, Item = own.TryGetValue(g.Key, out var it) ? it : null, Renderers = g.Select(x => (Renderer)x.r).ToArray() })
                    .ToArray();
                // the ankle over the sole: the Idle take stands on the floor (HumanRigTests), its lower foot bone's height
                var idle = controller.animationClips.FirstOrDefault(c => c.name == "Idle");
                if (idle != null && rig.FootL != null && rig.FootR != null)
                {
                    idle.SampleAnimation(model, 0f);
                    rig.AnkleHeight = Mathf.Min(rig.FootL.position.y, rig.FootR.position.y) - go.transform.position.y;
                    if (rig.ToeL != null && rig.ToeR != null)
                        rig.BallHeight = Mathf.Min(rig.ToeL.position.y, rig.ToeR.position.y) - go.transform.position.y;
                    // the chest when standing, in the model's own size: what the hand's carrying point is given for
                    if (rig.Chest != null)
                        rig.ChestStanding = go.transform.InverseTransformPoint(rig.Chest.position) / Mathf.Max(1e-4f, model.transform.lossyScale.y);
                }
                // the forearms' twist bones, counted from the pose the meshes are bound in (the model itself stands in a take's frame)
                var bind = Object.Instantiate(model);
                ToBindPose(bind);
                var bound = bind.GetComponentsInChildren<Transform>(true);
                rig.Forearms = new[] { "L", "R" }.Select(side =>
                {
                    Transform At(Transform[] set, string name) => set.FirstOrDefault(t => t.name == name);
                    var twists = Enumerable.Range(1, HumanSkeleton.ForearmUntwist.Length).Select(i => $"{HumanSkeleton.ForearmTwistBone}{i}.{side}").ToArray();
                    var hand = At(bound, "hand." + side);
                    return new HumanRig.Forearm
                    {
                        Bone = At(bones, "forearm." + side),
                        Rest = At(bound, "forearm." + side) != null ? At(bound, "forearm." + side).localRotation : Quaternion.identity,
                        Axis = hand != null ? hand.localPosition.normalized : Vector3.up,
                        Twists = twists.Select(n => At(bones, n)).ToArray(),
                        TwistsRest = twists.Select(n => At(bound, n) != null ? At(bound, n).localRotation : Quaternion.identity).ToArray(),
                        HandRest = hand != null ? hand.localRotation : Quaternion.identity,
                    };
                }).Where(f => f.Bone != null && f.Twists.All(t => t != null)).ToArray();
                rig.ArmRoots = new[] { "L", "R" }.Select(side =>
                {
                    Transform At(Transform[] set, string name) => set.FirstOrDefault(t => t.name == name);
                    var arm = At(bound, "upper_arm." + side);
                    var half = At(bound, HumanSkeleton.ArmHalfBone + side);
                    return new HumanRig.ArmRoot
                    {
                        Bone = At(bones, "upper_arm." + side),
                        Rest = arm != null ? arm.localRotation : Quaternion.identity,
                        Half = At(bones, HumanSkeleton.ArmHalfBone + side),
                        HalfRest = half != null ? half.localRotation : Quaternion.identity,
                    };
                }).Where(a => a.Bone != null && a.Half != null).ToArray();
                Object.DestroyImmediate(bind);
                OwnViewBuilder.AddOwnView(rig, who);
                return go;
            });
        }

        /// <summary>The players' rigged humans, one per department (human.py <c>-- … backend</c> etc.), in PlayerLooks.Department order.</summary>
        internal static GameObject[] BuildDepartmentHumans()
        {
            var list = new System.Collections.Generic.List<GameObject>();
            foreach (var dept in new[] { "backend", "qa", "sysadmin", "designer" })
            {
                string name = "HumanRig_" + char.ToUpperInvariant(dept[0]) + dept.Substring(1);
                var rig = BuildHumanRig(BaseFbx, $"{PrefabsDir}/Player/{name}.prefab", name, dept);
                if (rig == null) return new GameObject[0]; // all four or none: the player models stay
                list.Add(rig);
            }
            return list.ToArray();
        }

        /// <summary>What human.py writes beside a person's or an item's file (human_&lt;who&gt;.json, human_&lt;who&gt;__&lt;item&gt;.json).</summary>
        internal sealed class HumanSidecar
        {
            public string Slot, Item, Strands = "strands";
            public System.Collections.Generic.Dictionary<string, string> Items = new();
            public Color HairColour = new(0.1f, 0.08f, 0.06f);
            public float Female, Sheen = 1f;
        }

        /// <summary>The sidecar of a human's file (json: "slot", "item", "items" {slot: item}, "hair_colour" [r, g, b] linear, "sheen" — how much of hair's shine, "strands" — which picture its cards are cut out of: hair_&lt;strands&gt;.png); empty when missing.</summary>
        internal static HumanSidecar SidecarOf(string fbx)
        {
            var car = new HumanSidecar();
            string path = System.IO.Path.ChangeExtension(fbx, ".json");
            if (!System.IO.File.Exists(path)) return car;
            string json = System.IO.File.ReadAllText(path);
            const System.Text.RegularExpressions.RegexOptions S = System.Text.RegularExpressions.RegexOptions.Singleline;
            string Str(string key)
            {
                var m = System.Text.RegularExpressions.Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
                return m.Success ? m.Groups[1].Value : null;
            }
            car.Slot = Str("slot");
            car.Item = Str("item");
            car.Strands = Str("strands") ?? car.Strands;
            var items = System.Text.RegularExpressions.Regex.Match(json, "\"items\"\\s*:\\s*\\{([^}]*)\\}", S);
            if (items.Success)
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(items.Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*\"([^\"]+)\""))
                    car.Items[m.Groups[1].Value] = m.Groups[2].Value;
            var female = System.Text.RegularExpressions.Regex.Match(json, "\"female\"\\s*:\\s*([0-9.]+)");
            if (female.Success) car.Female = float.Parse(female.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var sheen = System.Text.RegularExpressions.Regex.Match(json, "\"sheen\"\\s*:\\s*([0-9.]+)");
            if (sheen.Success) car.Sheen = float.Parse(sheen.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            var hair = System.Text.RegularExpressions.Regex.Match(json, "\"hair_colour\"\\s*:\\s*\\[([^\\]]*)\\]", S);
            if (hair.Success)
            {
                var v = hair.Groups[1].Value.Split(',').Select(x => float.Parse(x.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (v.Length >= 3) car.HairColour = new Color(v[0], v[1], v[2]).gamma;      // (linear in the file, the material's colour is sRGB)
            }
            return car;
        }

        /// <summary>
        /// A department's person out of the base's sidecar (human.py / human_presets.py "presets": the sliders in
        /// HumanLookRules.Params' order, the hairstyle, the hair's colour): the saved look and the colour; null — none.
        /// </summary>
        static (string look, Color hair, Color iris)? PresetOf(string fbx, string who)
        {
            string path = System.IO.Path.ChangeExtension(fbx, ".json");
            if (!System.IO.File.Exists(path)) return null;
            var all = JsonUtility.FromJson<PresetsJson>(System.IO.File.ReadAllText(path));
            var p = all?.presets?.FirstOrDefault(x => x.who == who);
            if (p == null || p.values == null) return null;
            var look = new HumanLook
            {
                Custom = true, Hair = (byte)(System.Array.IndexOf(HumanLookRules.HairStyles, p.hair) + 1),
                Brow = (byte)(System.Array.IndexOf(HumanLookRules.BrowStyles, p.brow) + 1),
            };
            for (int i = 0; i < p.values.Length && i < HumanLookRules.Params.Length; i++) look = HumanLookRules.Set(look, i, p.values[i]);
            look = HumanLookRules.Set(look, HumanLookRules.Skin, PlayerLooks.DepartmentSkin[System.Array.IndexOf(HumanLookRules.BrowStyles, who)]);   // (the brows are the four people's too, in the departments' order)
            look.Custom = true;
            var c = p.hair_colour != null && p.hair_colour.Length >= 3 ? new Color(p.hair_colour[0], p.hair_colour[1], p.hair_colour[2]).gamma : new Color(0.2f, 0.14f, 0.1f);
            var iris = p.iris != null && p.iris.Length >= 3 ? new Color(p.iris[0], p.iris[1], p.iris[2]).gamma : new Color(0.3f, 0.2f, 0.1f);
            return (HumanLookRules.Save(look), c, iris);
        }

        static Color HairColourOf(string who) => SidecarOf($"{ModelsDir}/Humans/human_{who}.fbx").HairColour;

        const string WearDir = PrefabsDir + "/Player/Wear";

        /// <summary>
        /// Every item made for every person (human.py <c>item=…</c> → Art/Models/Humans/human_&lt;who&gt;__&lt;item&gt;.fbx): a
        /// prefab each (Prefabs/Player/Wear/&lt;who&gt;/&lt;item&gt;) — its skinned meshes with their bones' names
        /// (<see cref="WearPiece"/>), bound to the wearer's skeleton when worn — and its own baked maps.
        /// </summary>
        internal static WearItem[] BuildWardrobe()
        {
            var list = new System.Collections.Generic.List<WearItem>();
            string dir = ModelsDir + "/Humans";
            if (!AssetDatabase.IsValidFolder(dir)) return list.ToArray();
            ConfigureHumanTextures();
            foreach (var guid in AssetDatabase.FindAssets("human_ t:Model", new[] { dir }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                string fbx = AssetDatabase.GUIDToAssetPath(guid);
                string file = System.IO.Path.GetFileNameWithoutExtension(fbx);
                int cut = file.IndexOf("__", System.StringComparison.Ordinal);
                if (cut < 0) continue;
                string who = file.Substring("human_".Length, cut - "human_".Length), item = file.Substring(cut + 2);
                var car = SidecarOf(fbx);
                if (AssetImporter.GetAtPath(fbx) is ModelImporter imp) ConfigureWearImport(imp);
                var mat = HasMaps($"{who}__{item}") ? HumanMaps($"Human_{who}__{item}", $"{who}__{item}", "outfit") : null;
                bool soft = item == "stubble";                            // (hairs finer than a pixel: blended, see Stealth/Hair)
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var hair = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToLookup(r => WardrobeRules.PartOf(r.gameObject.name) == "Hair");
                bool cards = hair[true].Any();
                if (mat == null && hair[false].Any()) Debug.LogError($"[Builder] {item} has no maps: {HumanTextures}/human_{who}__{item}_outfit_base.png");
                var hairMat = cards ? HairCardMaterial($"Human_{who}__{item}_Hair", HairColourOf(who), soft, car.Sheen, car.Strands) : null;
                var piece = Prefab($"{WearDir}/{who}/{item}.prefab", () =>
                {
                    var go = new GameObject(item);
                    var wear = go.AddComponent<WearPiece>();
                    wear.Slot = car.Slot ?? "";
                    wear.Item = item;
                    wear.Who = who;
                    var parts = new System.Collections.Generic.List<WearPiece.Part>();
                    foreach (var src in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var child = new GameObject(src.gameObject.name);
                        child.transform.SetParent(go.transform, false);
                        var r = child.AddComponent<SkinnedMeshRenderer>();
                        r.sharedMesh = src.sharedMesh;
                        r.sharedMaterial = WardrobeRules.PartOf(src.gameObject.name) == "Hair" ? hairMat : mat;
                        r.localBounds = src.localBounds;
                        r.shadowCastingMode = soft ? ShadowCastingMode.Off : ShadowCastingMode.On;
                        r.updateWhenOffscreen = false;
                        parts.Add(new WearPiece.Part { Renderer = r, Bones = src.bones.Select(b => b != null ? b.name : "").ToArray(), Root = src.rootBone != null ? src.rootBone.name : "hips" });
                    }
                    wear.Parts = parts.ToArray();
                    return go;
                });
                if (piece == null || !piece.TryGetComponent<WearPiece>(out var w)) continue;
                bool loaded = w.Slot == "hair";                           // (dozens of hairstyles, a few of them worn)
                list.Add(new WearItem
                {
                    Who = w.Who, Slot = w.Slot, Item = w.Item, Linked = loaded ? null : w,
                    Prefab = loaded ? FamilyContentBuilder.LoadableOf(piece) : null,
                });
            }
            return list.ToArray();
        }

        /// <summary>An item's file: the skeleton and its meshes, no takes, no Avatar (it is worn on a person's skeleton).</summary>
        static void ConfigureWearImport(ModelImporter imp)
        {
            if (imp.animationType == ModelImporterAnimationType.Generic && !imp.importAnimation && imp.materialImportMode == ModelImporterMaterialImportMode.None
                && imp.importNormals == ModelImporterNormals.Import && imp.importTangents == ModelImporterTangents.CalculateMikk && imp.bakeAxisConversion
                && imp.importBlendShapeNormals == ModelImporterNormals.None) return;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            imp.importAnimation = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.bakeAxisConversion = true;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.skinWeights = ModelImporterSkinWeights.Standard;     // (four bones a vertex)
            imp.importBlendShapeNormals = ModelImporterNormals.None;
            // (no shape in the takes: Blender bakes every shape key's value into them, and the Animator set them all to
            // full every frame over the player's look — every slider at both its ends, every face alike)
            imp.importBlendShapeDeformPercent = false; // (no shape curves: as the person's own, HumanRig sets them)
            imp.SaveAndReimport();
        }

        /// <summary>The outfits of the departments as the persons wear them out of the box (a starting point to edit in Styles.asset).</summary>
        internal static Stealth.Configs.HumanOutfit[] DefaultOutfits() => new[] { "backend", "qa", "sysadmin", "designer" }
            .Select(who => new Stealth.Configs.HumanOutfit { Items = SidecarOf($"{ModelsDir}/Humans/human_{who}.fbx").Items.Values.ToArray() }).ToArray();

        /// <summary>
        /// Hair cards: strips of a strand texture (Art/Textures/Humans/hair_strands.png, or hair_locks.png for the hairstyles grown
        /// strand by strand — grown.py; white strands: the colour is the person's hair) cut out by alpha (plain mips: a lock keeps its coverage by itself), seen from
        /// both sides, lit as hair by Stealth/Hair (round locks, a sheen along the hairs, light through them, shade deep in the hair).
        /// </summary>
        static Material HairCardMaterial(string name, Color colour, bool soft = false, float sheen = 1f, string strands = "strands")
        {
            var m = FamiliesBuilder.LitAsset($"{HumansDataDir}/{name}.mat");
            var hair = Shader.Find("Stealth/Hair");
            if (hair != null && m.shader != hair) m.shader = hair;
            m.SetColor("_BaseColor", colour);
            m.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{HumanTextures}/hair_{strands}.png"));
            m.SetFloat("_Cutoff", 0.45f);
            // (named like one of URP's Lit, which LitAsset starts every material from: left at Lit's grey, 0.2, no hair ever shone)
            m.SetColor("_SpecColor", new Color(1f, 0.95f, 0.88f));
            m.SetFloat("_SpecTint", 0.45f);
            m.SetFloat("_SpecStrength", 0.9f * sheen);   // (frizz: hairs that run every way have no shine together)
            m.SetFloat("_Roughness", 0.42f);               // (sharper, each card had a highlight of its own: shining tips on dark ones)
            m.SetFloat("_Through", 1.2f);
            m.SetFloat("_Ambient", 2f);
            m.SetFloat("_Jitter", 0.30f);
            m.SetFloat("_Vary", 0.35f);
            m.SetFloat("_Depth", 0.7f);
            m.SetFloat("_Absorb", 0.22f);                  // (the shade inside the hair, where its hairs were counted: grown.py)
            m.SetFloat("_Round", 0.55f);                 // (rounder, every lock was a tube: noodles)
            m.SetFloat("_AlphaToMask", soft ? 0f : 1f);  // (several samples a pixel: the cut's edge shared among them)
            // soft: blended by the alpha, after the opaque things, no depth written (stubble, brows — hairs finer than a pixel)
            m.SetFloat("_Soft", soft ? 1f : 0f);
            m.SetFloat("_Opacity", 0.85f);
            m.SetFloat("_SrcBlend", (float)(soft ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_DstBlend", (float)(soft ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            m.SetFloat("_ZWrite", soft ? 0f : 1f);
            m.SetOverrideTag("RenderType", soft ? "Transparent" : "TransparentCutout");
            m.renderQueue = soft ? (int)RenderQueue.Transparent : (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The brows and the lashes: a few short hairs each on its own, flat on the skin — firm and dark, little light through them (lit as a head of hair they were a pale haze, whatever its colour).</summary>
        static Material BrowMaterial(string name, Color colour)
        {
            var m = HairCardMaterial(name, colour, true, 0.45f);
            m.SetFloat("_Opacity", 1.4f);
            m.SetFloat("_Through", 0.35f);
            m.SetFloat("_Ambient", 0.7f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>How tall a person is, as a share of the sculpt's 1.80 m (the lanky developer, the short tester, the stocky sysadmin, the designer).</summary>
        static float HumanHeight(string who) => who switch { "backend" => 1.015f, "qa" => 0.93f, "sysadmin" => 0.985f, "designer" => 0.955f, _ => 1f };

        const string HumanTextures = Root + "/Art/Textures/Humans";

        /// <summary>Whether an outfit's or an item's maps are there (human_&lt;who&gt;_outfit_*: hair cards alone have none of their own).</summary>
        static bool HasMaps(string who) => System.IO.File.Exists($"{HumanTextures}/human_{who}_outfit_base.png");

        /// <summary>The baked maps' import: normal maps as normal maps, masks linear, everything trilinear with mips.</summary>
        static void ConfigureHumanTextures()
        {
            if (!AssetDatabase.IsValidFolder(HumanTextures)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { HumanTextures }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                var file = System.IO.Path.GetFileNameWithoutExtension(path);
                var type = file.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool srgb = file.EndsWith("_base");
                if (file is "hair_strands" or "hair_locks")
                {
                    // the strand textures: alpha as transparency; no coverage-keeping mips — a lock keeps its own (40 % of it hair at the first level, 42 % at the sixth)
                    if (imp.alphaIsTransparency && !imp.mipMapsPreserveCoverage && imp.wrapMode == TextureWrapMode.Clamp && imp.sRGBTexture
                        && imp.textureCompression == TextureImporterCompression.CompressedHQ && imp.anisoLevel == 8) continue;
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = true;
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = true;
                    imp.mipMapsPreserveCoverage = false;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.filterMode = FilterMode.Trilinear;
                    imp.anisoLevel = 8;                          // (cards seen along their length are what a head of hair is made of)
                    // (its colours are three separate numbers — strands.py —, which the plain compression mixes into one another)
                    imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    imp.SaveAndReimport();
                    continue;
                }
                if (imp.textureType == type && imp.sRGBTexture == srgb && imp.filterMode == FilterMode.Trilinear && imp.mipmapEnabled
                    && imp.wrapMode == TextureWrapMode.Clamp && imp.anisoLevel == 4) continue;
                imp.textureType = type;
                imp.sRGBTexture = srgb;
                imp.filterMode = FilterMode.Trilinear;
                imp.mipmapEnabled = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
        }

        /// <summary>
        /// A person's material: white (PlayerLooks tints the part) times the baked albedo, lit by the baked normal map, with
        /// the baked occlusion and per-texel smoothness (skin, cloth, leather and glass differ in the mask, not in materials).
        /// </summary>
        static Material HumanMaps(string name, string who, string atlas, bool normal = true)
        {
            var m = FamiliesBuilder.LitAsset($"{HumansDataDir}/{name}.mat");
            // the skin of the one model: its paint laid per player (Stealth/Skin, the masks human.py baked)
            var paint = atlas == "skin" ? FamiliesBuilder.Tex($"{HumanTextures}/human_{who}_{atlas}_paint1.png") : null;
            var skin = paint != null ? Shader.Find("Stealth/Skin") : null;
            if (skin != null && m.shader != skin) m.shader = skin;
            if (skin != null)
            {
                m.SetTexture("_SkinSoftMap", FamiliesBuilder.Tex($"{HumanTextures}/human_{who}_{atlas}_soft_base.png"));
                for (int i = 1; i <= 3; i++) m.SetTexture($"_SkinPaint{i}", FamiliesBuilder.Tex($"{HumanTextures}/human_{who}_{atlas}_paint{i}.png"));
                // wet eyes mirror the room (its probe), the skin does not: its shine is the lamps' and the screen's (MirrorsBuilder leaves this shader alone)
                bool eyes = !normal;
                m.SetFloat(MaterialGloss.MirrorProperty, eyes ? 1f : 0f);
                if (eyes) m.DisableKeyword(MaterialGloss.NoMirrorKeyword); else m.EnableKeyword(MaterialGloss.NoMirrorKeyword);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{HumanTextures}/human_{who}_{atlas}_base.png"));
            var bump = normal ? FamiliesBuilder.Tex($"{HumanTextures}/human_{who}_{atlas}_normal.png") : null;
            m.SetTexture("_BumpMap", bump);
            m.SetFloat("_BumpScale", 1f);
            if (bump != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            var mask = FamiliesBuilder.Tex($"{HumanTextures}/human_{who}_{atlas}_mask.png");
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetFloat("_OcclusionStrength", 0.8f);
            m.SetFloat("_Smoothness", 1f);                    // (the mask's alpha is the smoothness itself)
            m.SetFloat("_Metallic", 0f);
            if (mask != null) { m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_OCCLUSIONMAP"); }
            else { m.DisableKeyword("_METALLICSPECGLOSSMAP"); m.DisableKeyword("_OCCLUSIONMAP"); m.SetFloat("_Smoothness", 0.3f); }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The way the Avatar is described (<see cref="HumanDescriptionOf"/>), stamped on the import: a model imported with
        /// an older description is imported anew. Change it with the description.
        /// </summary>
        const string HumanAvatarVersion = "humanoid: T-pose from the bind pose, facing +Z, palms down, the feet where the rest pose stands; twist on the keyed bone; fifteen finger bones a hand, straight in the T-pose, the palm level by the knuckles; no shape curves in the takes";

        /// <summary>
        /// The stamp of a model's import: the way the Avatar is described and the file it was described from. The
        /// description holds the skeleton's own T-pose: a model exported anew with other proportions (another figure on
        /// the same bone names) kept the old one's — its arms were stretched to the old lengths and every take played 8 cm off.
        /// </summary>
        internal static string HumanStamp(string assetPath)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            using var file = System.IO.File.OpenRead(assetPath);
            return HumanAvatarVersion + " #" + System.BitConverter.ToString(md5.ComputeHash(file), 0, 6);
        }

        /// <summary>
        /// The humanoid description of a rigged human: our bones mapped (<see cref="HumanSkeleton.Map"/>) and every transform
        /// of the model in a T-pose — the arms turned straight out, the spine up, the legs down (<see cref="HumanSkeleton.TPose"/>)
        /// — from its rest pose (an A-pose). Null when the model is not there or lacks a bone.
        /// </summary>
        internal static HumanDescription? HumanDescriptionOf(string fbx)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (asset == null) return null;
            var go = Object.Instantiate(asset);
            go.name = asset.name;
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                var all = go.GetComponentsInChildren<Transform>(true);
                Transform Bone(string n) => all.FirstOrDefault(t => t.name == n);
                if (HumanSkeleton.Map.Any(m => Bone(m.bone) == null)) { Debug.LogError($"[Builder] {fbx}: a bone of the common skeleton is missing"); return null; }
                // the file comes in posed (a frame of a take, not the rest pose): the T-pose is worked out from the pose the
                // meshes were bound in — the real A-pose
                int unbound = ToBindPose(go);
                if (unbound > 0) Debug.LogWarning($"[Builder] {fbx}: {unbound} bones of the common skeleton are bound to no mesh (their rest pose is unknown)");
                var chest = Bone("chest");
                // Unity works out every joint's axes from this pose taking the figure to face +Z: ours faces -Z in the file
                // (the prefab turns the model round), which bent the knees and elbows the wrong way round — the armature is
                // turned to face +Z in the description
                var armature = Bone("hips").parent;
                if (armature != null && armature != go.transform && Facing(all) < 0f)
                {
                    var turnRound = Quaternion.Euler(0f, 180f, 0f);
                    armature.SetPositionAndRotation(turnRound * armature.position, turnRound * armature.rotation);
                }
                // (where the feet stand in the rest pose: the T-pose keeps them there)
                Transform footL = Bone("foot.L"), footR = Bone("foot.R"), hips = Bone("hips");
                var stood = (footL.position + footR.position) * 0.5f;
                foreach (var (bone, child, aim) in HumanSkeleton.TPose)
                {
                    Transform b = Bone(bone), c = child != null ? Bone(child) : null;
                    // straight out to its side: along X exactly (the shoulder's side of the chest)
                    var outward = new Vector3(Mathf.Sign(Bone(bone.EndsWith(".L") ? "upper_arm.L" : "upper_arm.R").position.x - chest.position.x), 0f, 0f);
                    // (a bone with no child — a finger's last — lies along its own Y, as Blender writes bones)
                    var turn = HumanSkeleton.Turn(c != null ? c.position - b.position : b.up, HumanSkeleton.Direction(aim, outward));
                    b.rotation = turn * b.rotation;
                }
                // the legs, turned straight down, reach lower and further back than the rest pose's (its knees are a little
                // bent): the pelvis goes up by that much, so the feet are where the model stands. Unity takes the T-pose's feet
                // for the ground: with them 1.6 cm under it every take was played that much lower than it was made — the
                // feet, held where the take has them, bent a standing leg's knee by 28°
                hips.position += stood - (footL.position + footR.position) * 0.5f;
                // … and the palms face down, the thumbs ahead: the whole arm is rolled about its length until the thumb's side
                // of the hand looks forward (from the A-pose it nearly does; a palm looking ahead is a quarter turn of twist in
                // every take, which Unity then spreads over the upper arm and the forearm)
                foreach (var sd in new[] { "L", "R" })
                {
                    Transform up = Bone("upper_arm." + sd), hand = Bone("hand." + sd);
                    var axis = (hand.position - up.position).normalized;
                    // (the thumb's side by the row of knuckles, little finger to index: it lies in the palm's plane exactly, and
                    // the fingers' one-axis joints then curl about the axis Unity gives them)
                    var thumbSide = Vector3.ProjectOnPlane(Bone("index.1." + sd).position - Bone("little.1." + sd).position, axis);
                    float roll = Vector3.SignedAngle(thumbSide, Vector3.forward, axis);
                    up.rotation = Quaternion.AngleAxis(roll, axis) * up.rotation;
                }
                return new HumanDescription
                {
                    human = HumanSkeleton.Map.Select(m => new HumanBone
                    {
                        boneName = m.bone,
                        humanName = HumanTrait.BoneName[(int)m.human],
                        limit = new HumanLimit { useDefaultValues = true },
                    }).ToArray(),
                    skeleton = all.Select(t => new SkeletonBone
                    {
                        name = t.name,
                        position = t.localPosition,
                        rotation = t.localRotation,
                        scale = t.localScale,
                    }).ToArray(),
                    // a limb's twist stays on the bone that was keyed (no twist bones to spread it over): measured by the audit
                    upperArmTwist = HumanSkeleton.ArmTwist, lowerArmTwist = HumanSkeleton.ArmTwist,
                    upperLegTwist = HumanSkeleton.LegTwist, lowerLegTwist = HumanSkeleton.LegTwist,
                    armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
                };
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Which way the figure faces along Z (+1 / -1): its toes are ahead of its ankles.</summary>
        static float Facing(Transform[] bones)
        {
            Transform foot = bones.FirstOrDefault(t => t.name == "foot.L"), toe = bones.FirstOrDefault(t => t.name == "toe.L");
            return foot == null || toe == null ? 1f : Mathf.Sign(toe.position.z - foot.position.z);
        }

        /// <summary>The blows at furniture, each with a take of its own ("HitFist"…).</summary>
        static readonly HitMove[] Hits = (HitMove[])System.Enum.GetValues(typeof(HitMove));

        /// <summary>
        /// The one controller of every rigged human, in four layers over the humanoid Avatar (<see cref="HumanLayers"/>):
        /// <b>Legs</b> (the base: the whole body, unmasked — the root, the legs and the feet are its own), <b>UpperBody</b> (spine, arms, hands; its IK pass carries the held thing in
        /// the right hand), <b>Head</b> (the head and the face; the look turns it after the animation) — the three play the
        /// same states: Speed (m/s) blends Idle → Walk → Run, Crouch blends crouched idle → crouch walk, Down lies on the
        /// floor, Sit sits in the car, Pose (<see cref="BodyPose"/>) plays Climb (by ClimbPhase — the body's height on the ladder: backwards on the way down,
        /// still when hanging), Terminal, Work, Kneel or a blow at furniture (the take of HitMove by HitPhase, mirrored by HitLeft) — and <b>RightHand</b> (the right fingers) closes them on what the hand holds
        /// (its weight is set while holding).
        /// </summary>
        static AnimatorController BuildHumanController(AnimationClip idle, AnimationClip walk, AnimationClip run,
                                                       AnimationClip crouchIdle, AnimationClip crouchWalk, AnimationClip down, AnimationClip sit,
                                                       AnimationClip climb, AnimationClip terminal, AnimationClip work, AnimationClip kneel, AnimationClip[] hits)
        {
            // (rewritten every time: their muscles are tuned in HumanSkeleton.Grip / Cup)
            var grip = HandClip(HumanGripPath, "Grip", HumanSkeleton.Grip);
            var cup = HandClip(HumanCupPath, "Cup", HumanSkeleton.Cup);
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(HumanControllerPath);
            // left as it is unless it is older than its layers or takes (no Pose, not layered, a take it does not have) or its
            // clips are gone (the takes were exported anew)
            if (existing != null && !s_Force && existing.layers.Length == HumanLayers.Count && !existing.layers[HumanLayers.Head].iKPass
                && existing.parameters.Any(p => p.name == "Pose") && existing.parameters.Any(p => p.name == "Cup")
                && existing.parameters.Any(p => p.name == "Stride") && existing.parameters.Any(p => p.name == "ClimbPhase")
                && existing.parameters.Any(p => p.name == "HitPhase")
                && existing.layers[HumanLayers.Legs].avatarMask == null
                && existing.layers[HumanLayers.Legs].stateMachine.states.All(s => s.state.iKOnFeet)
                && existing.layers[HumanLayers.Legs].stateMachine.states.Any(s => s.state.motion is BlendTree tree
                    && tree.children.Any(m => m.motion == crouchWalk && Mathf.Approximately(m.threshold, HumanMath.CrouchTakeSpeed))) // (the take's own speed)
                && existing.animationClips.All(c => c != null)
                && new[] { idle, walk, run, crouchIdle, crouchWalk, down, sit, climb, terminal, work, kneel }.Concat(hits).All(t => t == null || existing.animationClips.Contains(t))) return existing;
            // (generated, never tuned by hand: emptied and built anew in the same file — every person's prefab refers to it, also one not built now)
            var c = existing != null ? Emptied(existing) : AnimatorController.CreateAnimatorControllerAtPath(HumanControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            c.AddParameter("Down", AnimatorControllerParameterType.Bool);
            c.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            c.AddParameter("Pose", AnimatorControllerParameterType.Int);
            c.AddParameter("ClimbPhase", AnimatorControllerParameterType.Float);
            c.AddParameter("Cup", AnimatorControllerParameterType.Float);
            c.AddParameter("HitMove", AnimatorControllerParameterType.Int);
            c.AddParameter("HitPhase", AnimatorControllerParameterType.Float);
            c.AddParameter("HitLeft", AnimatorControllerParameterType.Bool);
            // (the walking states play at it: 1 until HumanRig sets it)
            c.AddParameter(new AnimatorControllerParameter { name = "Stride", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            // the layers and their masks: the base is the first layer the controller was created with
            var layers = c.layers;
            layers[0].name = "Legs";
            // the base plays the whole body, unmasked (the layers over it play their parts again): a humanoid's pelvis is put
            // by the whole pose's centre of mass, and a base masked down to the legs put it by a pose with the arms and the
            // head left out — 1.6 cm lower and 1.3 cm further back than the take has it; the feet, held where the take has
            // them, then bent a standing leg's knee by 28° (measured: Stealth → Human Showreel against the clip alone)
            layers[0].avatarMask = null;
            c.layers = layers;
            void Layer(string name, AvatarMask mask, bool ik, float weight)
            {
                c.AddLayer(name);
                var all = c.layers;
                var l = all[all.Length - 1];
                l.avatarMask = mask;
                l.iKPass = ik;
                l.defaultWeight = weight;
                l.blendingMode = AnimatorLayerBlendingMode.Override;
                all[all.Length - 1] = l;
                c.layers = all;
            }
            Layer("UpperBody", HumanMask("HumanUpperBody", AvatarMaskBodyPart.Body, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK), true, 1f);
            Layer("Head", HumanMask("HumanHead", AvatarMaskBodyPart.Head), false, 1f);
            Layer("RightHand", HumanMask("HumanRightHand", AvatarMaskBodyPart.RightFingers), false, 0f);
            for (int i = 0; i < HumanLayers.RightHand; i++)
                BodyStates(c, i, idle, walk, run, crouchIdle, crouchWalk, down, sit, climb, terminal, work, kneel, hits);
            var hand = c.layers[HumanLayers.RightHand].stateMachine;
            // one state: the fist round a handle blending into the palm cupped under a compact thing (Cup 0 … 1)
            var held = hand.AddState("Grip");
            var tree = new BlendTree { name = "Grip", blendType = BlendTreeType.Simple1D, blendParameter = "Cup", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, c);
            tree.AddChild(grip, 0f);
            tree.AddChild(cup, 1f);
            held.motion = tree;
            hand.defaultState = held;
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>A controller as a new one is: one empty layer, no parameters, nothing else in its file.</summary>
        static AnimatorController Emptied(AnimatorController c)
        {
            c.layers = System.Array.Empty<AnimatorControllerLayer>();
            c.parameters = System.Array.Empty<AnimatorControllerParameter>();
            foreach (var part in AssetDatabase.LoadAllAssetsAtPath(HumanControllerPath))
                if (part != null && part != c) Object.DestroyImmediate(part, true);
            c.AddLayer("Base Layer");
            return c;
        }

        /// <summary>The same states in a layer of the controller (the legs, the upper body and the head each play them).</summary>
        static void BodyStates(AnimatorController c, int layer, AnimationClip idle, AnimationClip walk, AnimationClip run,
                               AnimationClip crouchIdle, AnimationClip crouchWalk, AnimationClip down, AnimationClip sit,
                               AnimationClip climb, AnimationClip terminal, AnimationClip work, AnimationClip kneel, AnimationClip[] hits)
        {
            var sm = c.layers[layer].stateMachine;
            var move = c.CreateBlendTreeInController("Move", out var moveTree, layer);
            moveTree.blendParameter = "Speed";
            moveTree.useAutomaticThresholds = false;
            // each take where its feet step at the body's speed (HumanMath: the takes' speeds); faster than the fastest,
            // the steps quicken (Stride)
            moveTree.AddChild(idle, 0f);
            moveTree.AddChild(walk, HumanMath.WalkTakeSpeed);
            moveTree.AddChild(run, HumanMath.RunTakeSpeed);
            move.speedParameterActive = true;
            move.speedParameter = "Stride";
            var crouch = c.CreateBlendTreeInController("Crouch", out var crouchTree, layer);
            crouchTree.blendParameter = "Speed";
            crouchTree.useAutomaticThresholds = false;
            crouchTree.AddChild(crouchIdle, 0f);
            crouchTree.AddChild(crouchWalk, HumanMath.CrouchTakeSpeed);
            crouch.speedParameterActive = true;
            crouch.speedParameter = "Stride";
            var lying = sm.AddState("Down");
            lying.motion = down;
            sm.defaultState = move;

            void To(AnimatorState from, AnimatorState to, string param, bool value, float duration)
            {
                var t = from.AddTransition(to);
                t.hasExitTime = false;
                t.duration = duration;
                t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
            }
            To(move, crouch, "Crouch", true, 0.2f);
            To(crouch, move, "Crouch", false, 0.2f);
            var fall = sm.AddAnyStateTransition(lying);
            fall.hasExitTime = false;
            fall.duration = 0.25f;
            fall.canTransitionToSelf = false;
            fall.AddCondition(AnimatorConditionMode.If, 0f, "Down");
            To(lying, move, "Down", false, 0.4f);
            if (sit != null)
            {
                var seated = sm.AddState("Sit");
                seated.motion = sit;
                var sitDown = sm.AddAnyStateTransition(seated);
                sitDown.hasExitTime = false;
                sitDown.duration = 0.3f;
                sitDown.canTransitionToSelf = false;
                sitDown.AddCondition(AnimatorConditionMode.If, 0f, "Sit");
                sitDown.AddCondition(AnimatorConditionMode.IfNot, 0f, "Down");
                To(seated, move, "Sit", false, 0.3f);
            }
            // busy with something (BodyPose): from anywhere but lying and the seat, back to moving when it is over
            void Busy(string name, AnimationClip clip, BodyPose pose, float blend, string phase = null, int hit = -1)
            {
                if (clip == null) return;
                var state = sm.AddState(name);
                state.motion = clip;
                if (phase != null)
                {
                    // (where the body is on the ladder is where the take is, HumanRig: its hands and feet are posed on the rungs; a blow lands when its rule says)
                    state.timeParameterActive = true;
                    state.timeParameter = phase;
                }
                if (hit >= 0)
                {
                    // (struck by the right hand or leg in the take, by the left one mirrored)
                    state.mirrorParameterActive = true;
                    state.mirrorParameter = "HitLeft";
                }
                var into = sm.AddAnyStateTransition(state);
                into.hasExitTime = false;
                into.duration = blend;
                into.canTransitionToSelf = false;
                into.AddCondition(AnimatorConditionMode.Equals, (int)pose, "Pose");
                if (hit >= 0) into.AddCondition(AnimatorConditionMode.Equals, hit, "HitMove");
                into.AddCondition(AnimatorConditionMode.IfNot, 0f, "Down");
                into.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sit");
                var back = state.AddTransition(move);
                back.hasExitTime = false;
                back.duration = blend;
                back.AddCondition(AnimatorConditionMode.NotEqual, (int)pose, "Pose");
            }
            Busy("Climb", climb, BodyPose.Ladder, 0.2f, "ClimbPhase");
            Busy("Terminal", terminal, BodyPose.Terminal, 0.3f);
            Busy("Work", work, BodyPose.Work, 0.22f);
            Busy("Kneel", kneel, BodyPose.Kneel, 0.4f); // (down on the knees and up again: a body's weight takes its time)
            for (int i = 0; i < hits.Length; i++) Busy("Hit" + Hits[i], hits[i], BodyPose.Hit, 0.16f, "HitPhase", (int)Hits[i]);
            // the legs' layer puts the feet where the take put them (Foot IK): the humanoid retargeting alone rebuilds the
            // legs from their muscles and the standing feet slid 2-3 cm under a swaying body (HumanRigTests.TheFeetStayPutStandingStill)
            if (layer == HumanLayers.Legs)
                foreach (var s in sm.states) s.state.iKOnFeet = true;
        }

        /// <summary>A humanoid avatar mask with just these body parts (an asset next to the controller, rewritten each time).</summary>
        static AvatarMask HumanMask(string name, params AvatarMaskBodyPart[] parts)
        {
            string path = $"{HumansDataDir}/{name}.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, path);
            }
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part, System.Array.IndexOf(parts, part) >= 0);
            EditorUtility.SetDirty(mask);
            return mask;
        }

        /// <summary>
        /// The right hand closed round a handle, as a humanoid clip of finger muscles (our hand has one finger bone, mapped as
        /// the index: it curls all four; the thumb comes over them) — the RightHand layer plays it while the hand holds something.
        /// </summary>
        static AnimationClip HandClip(string path, string name, (string muscle, float value)[] muscles)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();
            foreach (var (muscle, value) in muscles)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), AnimationCurve.Constant(0f, 1f, value));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
