using Stealth.Game;
using Stealth.Items;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.PaperBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The storage mule as a raccoon with a backpack (Tools/Blender/linus): the rigged raccoon and its takes (raccoon.fbx,
    /// Generic) — his body with what he wears, his eyelids (blend shapes), his eyes and his coat of cards at three distances —,
    /// its baked maps (Art/Textures/Raccoon), its animator (Data/Raccoon/Raccoon.controller), and the backpacks
    /// (raccoon_pack.fbx) hung on its bone "pack": one per level of the backpack upgrade, their charms that swing
    /// (<see cref="Dangle"/>), and each level's load — the stash wrapped round the pack (<see cref="RaccoonPack"/>, <see cref="PackWrap"/>).
    /// </summary>
    public static class RaccoonBuilder
    {
        const string RaccoonModelsDir = ModelsDir + "/Raccoon";

        internal const string RaccoonFbx = RaccoonModelsDir + "/raccoon.fbx";

        const string RaccoonPackFbx = RaccoonModelsDir + "/raccoon_pack.fbx";

        const string RaccoonStrapFbx = RaccoonModelsDir + "/raccoon_strap.fbx";

        const string RaccoonTextures = Root + "/Art/Textures/Raccoon";

        const string RaccoonDataDir = Root + "/Data/Raccoon";

        const string RaccoonControllerPath = RaccoonDataDir + "/Raccoon.controller";

        /// <summary>Stamped on the raccoon's import: change it with the import settings below.</summary>
        const string RaccoonImportVersion = "linus: generic, takes by action name, Idle/Walk/Run/Climb/Curl/Sit loop";

        static readonly string[] RaccoonLoops = { "Idle", "Walk", "Run", "Climb", "Curl", "Sit" };

        static readonly string[] RaccoonTakes = { "Idle", "Walk", "Run", "Climb", "VentUp", "VentDown", "Pet", "PetSat", "Curl", "Sit" };

        /// <summary>The size his coat's distances are reckoned for, metres, and how much of the picture's height it fills where each of them gives way to the next (5 m, 12 m, never).</summary>
        const float CoatSize = 0.9f;

        /// <summary>What every one of his takes stays within, metres: his skins are culled by it.</summary>
        static readonly Bounds Reach = new(new Vector3(0f, 0.42f, 0f), new Vector3(0.96f, 1.3f, 1.3f));

        static readonly float[] CoatSteps = { 0.235f, 0.098f, 0.005f };

        /// <summary>The raccoon's file: Generic rig with its takes; the packs' and the strap's: plain models; the maps, and the hairs his coat's cards are cut out of.</summary>
        static void ConfigureRaccoonImport()
        {
            RiggedRobots.ConfigureModel(RaccoonFbx, RaccoonImportVersion, RaccoonLoops);
            foreach (var file in new[] { RaccoonPackFbx, RaccoonStrapFbx })
            {
                if (AssetImporter.GetAtPath(file) is not ModelImporter plain
                    || (plain.materialImportMode == ModelImporterMaterialImportMode.None && !plain.importAnimation && plain.animationType == ModelImporterAnimationType.None)) continue;
                plain.materialImportMode = ModelImporterMaterialImportMode.None;
                plain.importAnimation = false;
                plain.animationType = ModelImporterAnimationType.None;
                plain.SaveAndReimport();
            }
            RiggedRobots.ConfigureMaps(RaccoonTextures, "raccoon_");
            // (its colours are three separate numbers, as the people's hair: the plain compression mixes them into one another)
            if (AssetImporter.GetAtPath($"{RaccoonTextures}/raccoon_fur.png") is TextureImporter hairs
                && (!hairs.alphaIsTransparency || hairs.textureCompression != TextureImporterCompression.CompressedHQ || hairs.anisoLevel != 8 || !hairs.ignoreMipmapLimit))
            {
                hairs.ignoreMipmapLimit = true;                       // (a hair is two of its pixels: at the texture size Half, one)
                hairs.alphaIsTransparency = true;
                hairs.textureCompression = TextureImporterCompression.CompressedHQ;
                hairs.anisoLevel = 8;
                hairs.SaveAndReimport();
            }
        }

        /// <summary>A material of its own baked maps (<see cref="RiggedRobots.Make"/>).</summary>
        static Material Baked(string name, string maps) => RiggedRobots.Make($"{RaccoonDataDir}/{name}.mat", $"{RaccoonTextures}/{maps}");

        /// <summary>One plain colour, or a picture on an even surface.</summary>
        static Material Plain(string name, Color colour, float smooth, float metal = 0f, string picture = null)
        {
            var m = FamiliesBuilder.LitAsset($"{RaccoonDataDir}/{name}.mat");
            m.SetColor("_BaseColor", colour);
            m.SetTexture("_BaseMap", picture != null ? FamiliesBuilder.Tex($"{RaccoonTextures}/{picture}") : null);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// His eyes: wet balls with their picture, a little of its brown given back by themselves (not its glint: in the dark that is a dot of light). Light that enters an eye comes out of the iris from
        /// within; a painted ball has none of that, and under a ceiling lamp, his lids over it, the brown went black.
        /// No more than a little: in a dark room eyes that shine are an enemy's.
        /// </summary>
        static Material Eyes()
        {
            var m = Plain("RaccoonEyes", Color.white, 0.96f, 0f, "raccoon_eyes_base.png");
            m.SetTexture("_EmissionMap", FamiliesBuilder.Tex($"{RaccoonTextures}/raccoon_eyes_glow.png"));
            m.SetColor("_EmissionColor", Color.white * 0.05f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// His coat: cards of hairs (raccoon_fur.png) lit as hair by Stealth/Hair, each wisp in the colour on its points, its hairs grizzled by their
        /// own bands. Duller than a person's hair and no shine of the room's light (reckoned at every point: a coat has a hundred thousand and more).
        /// Lit by the round of his body, hardly by each card's own: every card a leaf of its own light is a coat of scales.
        /// </summary>
        static Material Coat()
        {
            var m = Hairs("RaccoonCoat");
            m.SetFloat("_ByPoint", 1f);
            m.SetFloat("_Spread", 1f);
            m.SetFloat("_Cutoff", 0.25f);                             // (where nothing blends the frames: lower than the people's, or only the thickest of a wisp is left)
            m.SetFloat("_SpecStrength", 0.25f);
            m.SetFloat("_Vary", 0.35f);
            m.SetFloat("_Depth", 1f);
            m.SetFloat("_Round", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>His whiskers: ribbons the shader turns to the eye and keeps a pixel wide, blended.</summary>
        static Material Whiskers()
        {
            var m = Hairs("RaccoonWhiskers");
            m.SetFloat("_Thin", 1f);
            m.SetFloat("_Soft", 1f);
            m.SetFloat("_Opacity", 1f);
            m.SetFloat("_SpecStrength", 0.6f);
            m.SetFloat("_Vary", 0f);
            m.SetFloat("_Depth", 0f);
            m.SetFloat("_Round", 0f);
            m.SetFloat("_AlphaToMask", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>What his coat and his whiskers have in common: the hairs' picture, lit as an animal's.</summary>
        static Material Hairs(string name)
        {
            var m = FamiliesBuilder.LitAsset($"{RaccoonDataDir}/{name}.mat");
            var hair = Shader.Find("Stealth/Hair");
            if (hair != null && m.shader != hair) m.shader = hair;
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{RaccoonTextures}/raccoon_fur.png"));
            m.SetColor("_SpecColor", new Color(1f, 0.95f, 0.88f));
            m.SetFloat("_SpecTint", 0.45f);
            m.SetFloat("_Roughness", 0.5f);
            m.SetFloat("_Through", 0.5f);
            m.SetFloat("_Ambient", 0f);
            m.SetFloat("_Jitter", 0.3f);
            m.SetFloat("_Wrap", 0.4f);
            m.SetFloat("_Soft", 0f);
            m.SetFloat("_AlphaToMask", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            return m;
        }

        /// <summary>
        /// The raccoon's one controller: Move (Idle → Walk → Run by Speed, quickened by Stride past the run), Climb (by
        /// ClimbSpeed: backwards on the way down), VentUp, VentDown, Pet, PetSat (petted where it sits), Curl (asleep in the trunk), Sit (waiting where it was called).
        /// No transitions: StorageBotAnimator cross-fades.
        /// </summary>
        static AnimatorController RaccoonController()
        {
            var clips = RiggedRobots.Clips(RaccoonFbx);
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n);
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(RaccoonControllerPath);
            if (existing != null && !s_Force && existing.animationClips.All(c => c != null) && RaccoonTakes.All(t => existing.animationClips.Any(c => c.name == t)))
                return existing;
            EnsureFolder(RaccoonDataDir);
            AssetDatabase.DeleteAsset(RaccoonControllerPath);           // generated, never tuned by hand
            var c = AnimatorController.CreateAnimatorControllerAtPath(RaccoonControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter(new AnimatorControllerParameter { name = "Stride", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            c.AddParameter(new AnimatorControllerParameter { name = "ClimbSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var sm = c.layers[0].stateMachine;
            var move = c.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Walk"), StorageBotRules.WalkTakeSpeed);
            tree.AddChild(Clip("Run"), StorageBotRules.RunTakeSpeed);
            move.speedParameterActive = true;
            move.speedParameter = "Stride";
            var climb = sm.AddState("Climb");
            climb.motion = Clip("Climb");
            climb.speedParameterActive = true;
            climb.speedParameter = "ClimbSpeed";
            foreach (var n in new[] { "VentUp", "VentDown", "Pet", "PetSat", "Curl", "Sit" }) sm.AddState(n).motion = Clip(n);
            sm.defaultState = move;
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>
        /// A skin's box made <see cref="Reach"/>: the file's is its own round the stance, held still, and his eyes asleep or on a ladder are far out of
        /// it — looked at closely they were culled with his face in view.
        /// </summary>
        static void Widen(SkinnedMeshRenderer skin)
        {
            var space = skin.rootBone != null ? skin.rootBone : skin.transform;
            var box = new Bounds(space.InverseTransformPoint(Reach.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                box.Encapsulate(space.InverseTransformPoint(Reach.center + Vector3.Scale(Reach.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1))));
            skin.updateWhenOffscreen = false;
            skin.localBounds = box;
        }

        /// <summary>
        /// The raccoon with its backpacks, at rest, facing +Z, its paws on y = 0: the animator on the model, the packs on the
        /// bone "pack" and the cap on his kerchief's corner, each level hidden with its charms on <see cref="Dangle"/> clips and its load (the stash wraps round it),
        /// a hidden piece per stash cell, and <see cref="RaccoonPack"/> on the model wiring them.
        /// </summary>
        internal static GameObject RaccoonModel(out Animator animator, out RaccoonPack pack)
        {
            ConfigureRaccoonImport();
            var model = Model("raccoon");
            var body = Baked("RaccoonBody", "raccoon");
            var eyes = Eyes();
            var lids = Baked("RaccoonLids", "raccoon_lids");
            var coat = Coat();
            var whiskers = Whiskers();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                bool fur = r.name.StartsWith("Fur");
                r.sharedMaterial = fur ? coat : r.name switch { "Whiskers" => whiskers, "Eyes" => eyes, "Lids" => lids, _ => body };
                if (fur || r.name is "Eyes" or "Whiskers") r.shadowCastingMode = ShadowCastingMode.Off;   // (the body under it casts his shadow)
            }
            // his coat thins out with the distance; the rest of him is drawn from everywhere
            var thins = model.AddComponent<LODGroup>();
            thins.SetLODs(CoatSteps.Select((step, i) => new LOD(step, model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.name == $"Fur{i}" || (r.name == "Whiskers" && i == 0)).ToArray<Renderer>())).ToArray());
            thins.localReferencePoint = new Vector3(0f, 0.3f, 0f);
            thins.size = CoatSize;
            if (!model.TryGetComponent(out animator)) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = RaccoonController();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            // the file comes in posed (a frame of some take): stood as he was modelled before anything is hung on his bones
            // (the bone "pack" moves with the spine alone: it is where the take has it, which is where it was modelled)
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            RiggedRobots.Stand(skins);
            foreach (var skin in skins) Widen(skin);

            var cap = Find(model, "Tag");
            var bib = Find(model, "bib");
            if (cap != null && bib != null)
            {
                // (it lies on the kerchief: sat up, his breast leans back and the cap would hang into it)
                var hung = Hang(cap, bib);
                var along = (cap.GetComponent<Renderer>().bounds.center - hung.transform.position).normalized;
                hung.RestDown = bib.InverseTransformDirection(along);
                hung.Off = bib.InverseTransformDirection(Vector3.ProjectOnPlane(hung.transform.position - bib.parent.position, along).normalized);   // (away from his chest)
            }
            var bone = Find(model, "pack");
            var backpack = Model("raccoon_pack");
            backpack.name = "Backpack";
            backpack.transform.SetParent(model.transform, false);       // (the pack was modelled in the raccoon's rest space)
            backpack.transform.SetParent(bone != null ? bone : model.transform, true);
            foreach (var col in backpack.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);

            // a holder per level (Pack_L<level>, its charms Dangle<A|B|C>_L<level>, the box it carries Load_L<level>), hidden: RaccoonPack shows the upgrade's one
            int levelCount = Stealth.Vehicles.CarUpgrades.MaxLevelled + 1;
            var levels = new GameObject[levelCount];
            var loads = new Transform[levelCount];
            var boxes = new Vector3[levelCount];
            for (int lv = 0; lv < levelCount; lv++)
            {
                var holder = new GameObject($"Level{lv}").transform;
                holder.SetParent(backpack.transform, false);
                var look = Baked($"RaccoonPack{lv}", $"raccoon_pack{lv}");
                var b = new Bounds(Vector3.up * 0.6f, new Vector3(0.3f, 0.25f, 0.3f));
                foreach (var r in backpack.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.EndsWith($"_L{lv}")).ToArray())
                {
                    if (r.name.StartsWith("Load"))
                    {
                        b = r.bounds;
                        Object.DestroyImmediate(r.gameObject);
                        continue;
                    }
                    r.sharedMaterial = look;
                    r.transform.SetParent(holder, true);
                    if (!r.name.StartsWith("Dangle")) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;        // (charms: no speckled shadows)
                    Hang(r.transform, holder);
                }
                // the load: the middle of its box's top, +Z to the head, +Y up; the box the stash wraps round in the load's space
                // (PackWrap.Box: width, height, length)
                var load = new GameObject("Load").transform;
                load.SetParent(holder, false);
                load.SetPositionAndRotation(new Vector3(b.center.x, b.max.y, b.center.z), Quaternion.LookRotation(Vector3.back)); // (the file's raccoon faces -Z)
                loads[lv] = load;
                boxes[lv] = new Vector3(b.size.x, b.size.y, b.size.z);
                holder.gameObject.SetActive(false);
                levels[lv] = holder.gameObject;
            }
            var strapLook = new Dictionary<string, Material>
            {
                ["Strap"] = Plain("RaccoonPackStrap", new Color(0.25f, 0.20f, 0.15f), 0.15f),       // (his own straps' brown webbing)
                ["Metal"] = Plain("RaccoonPackMetal", new Color(0.66f, 0.66f, 0.68f), 0.65f, 0.85f),
            };
            var pieces = new List<Transform>();
            var straps = new List<Transform>();
            bool hasStrap = AssetDatabase.LoadAssetAtPath<GameObject>(RaccoonStrapFbx) != null;
            for (int i = 0; i < TeamStash.MaxWidth * TeamStash.MaxHeight; i++)
            {
                var piece = new GameObject($"Piece{i}");
                piece.transform.SetParent(loads[0], false);
                pieces.Add(piece.transform);
                // the strap round its thing (RaccoonPack.Fit sizes it): unit boxes, their turn dropped (a cube is a cube)
                if (!hasStrap) { straps.Add(null); continue; }
                var strap = Model("raccoon_strap");
                strap.name = "Strap";
                strap.transform.SetParent(piece.transform, false);
                foreach (var r in strap.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var kind = r.name.Split('_')[0];
                    if (strapLook.TryGetValue(kind, out var m)) r.sharedMaterial = m;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r.name.StartsWith("Strap_")) r.transform.localRotation = Quaternion.identity;
                }
                foreach (var col in strap.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
                strap.SetActive(false);
                straps.Add(strap.transform);
            }
            // a rigged file faces -Z (like the people's): turned round to face +Z, the way the agent walks
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            pack = model.AddComponent<RaccoonPack>();
            pack.Levels = levels;
            pack.Loads = loads;
            pack.Boxes = boxes;
            pack.Straps = straps.ToArray();
            pack.Pieces = pieces.ToArray();
            pack.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            // where each thing's strap goes round it (its slice at the middle: a hammer's handle), read off the models here
            var vis = pack.Visuals;
            pack.StrapFits = new Vector4[ItemCatalog.Shapes.Length];
            for (int shape = 0; vis != null && shape < pack.StrapFits.Length; shape++)
            {
                var thing = vis.Model(shape);
                if (thing != null) pack.StrapFits[shape] = RaccoonPack.StrapFit(thing, RaccoonPack.RestOf(shape, thing));
            }
            return model;
        }

        /// <summary>His eyelids: blend shapes Half, Shut, Smile, Wide.</summary>
        internal static SkinnedMeshRenderer Lids(GameObject model) => model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Lids");

        /// <summary>
        /// His lids set for good: each shape by its name, also those at none, and twice — a renderer that had no weights yet was saved with all four at the one
        /// weight set, and the lids together went through the eye.
        /// </summary>
        internal static void SetLids(SkinnedMeshRenderer lids, MuleLids at)
        {
            for (int time = 0; time < 2; time++)
                foreach (var (shape, weight) in new[] { ("Half", at.Half), ("Shut", at.Shut), ("Smile", at.Smile), ("Wide", at.Wide) })
                    lids.SetBlendShapeWeight(lids.sharedMesh.GetBlendShapeIndex(shape), 100f * weight);
        }

        /// <summary>A charm of a mesh of its own, its origin where it hangs, put on a <see cref="Dangle"/> there under <paramref name="from"/>; he stands as he was modelled.</summary>
        static Dangle Hang(Transform charm, Transform from)
        {
            var pivot = new GameObject(charm.name.Split('_')[0] + "Pivot").transform;
            pivot.SetParent(from, false);
            pivot.SetPositionAndRotation(charm.position, Quaternion.identity);
            charm.SetParent(pivot, true);
            var dangle = pivot.gameObject.AddComponent<Dangle>();
            dangle.Length = Mathf.Max(0.03f, Vector3.Distance(pivot.position, charm.GetComponent<Renderer>().bounds.center));
            dangle.RestDown = from.InverseTransformDirection(Vector3.down);
            return dangle;
        }
    }
}
