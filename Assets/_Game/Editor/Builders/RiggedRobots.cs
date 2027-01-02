using System.Collections.Generic;
using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What the robots made with a skeleton, takes and baked maps have in common (<see cref="GuardBuilder"/>,
    /// <see cref="NurseBuilder"/>; Linus too, <see cref="RaccoonBuilder"/>): how their files and maps are imported, a mesh's material, a blow's state, the stance a file
    /// was modelled in, the empty links of the arm that drags (<see cref="RobotTakes"/> plays them).
    /// </summary>
    static class RiggedRobots
    {
        /// <summary>A rigged file: generic, its takes by their action names. <paramref name="version"/> is stamped on the import: change it with the settings here or the looping takes.</summary>
        internal static void ConfigureModel(string fbx, string version, string[] loops)
        {
            if (AssetImporter.GetAtPath(fbx) is not ModelImporter imp) return;
            bool dirty = imp.userData != version || imp.clipAnimations.Length != imp.defaultClipAnimations.Length
                         // a take re-timed in Blender: the clips keep their old frame ranges until set anew
                         || imp.clipAnimations.Any(c => imp.defaultClipAnimations.FirstOrDefault(d => d.takeName == c.takeName) is not { } d
                                                        || !Mathf.Approximately(d.lastFrame, c.lastFrame) || !Mathf.Approximately(d.firstFrame, c.firstFrame));
            if (!dirty) return;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.bakeAxisConversion = true;
            imp.isReadable = false;
            imp.importNormals = ModelImporterNormals.Import;              // (the normal maps were baked against these)
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.skinWeights = ModelImporterSkinWeights.Standard;
            imp.importBlendShapeDeformPercent = false;                   // (no take moves a shape: the exporter writes them all as zeros, and the face's own were put back to them)
            imp.userData = version;
            imp.SaveAndReimport();
            // every take by its action name (the exporter writes "Rig|Walk")
            imp.clipAnimations = imp.defaultClipAnimations.Select(c =>
            {
                c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1);
                c.loopTime = loops.Contains(c.name);
                return c;
            }).ToArray();
            imp.SaveAndReimport();
        }

        /// <summary>The baked maps in <paramref name="folder"/> whose names begin with <paramref name="prefix"/> (<paramref name="wrap"/>: Repeat for a thread's, which runs along it over and over;
        /// <paramref name="whole"/>: never halved by the textures' setting — what is read from near or spread thin over a big thing; the streaming still takes only what is seen;
        /// <paramref name="maskMax"/>: the masks no larger than this — metal, occlusion and smoothness change more slowly than the colour; 0: as drawn).</summary>
        internal static void ConfigureMaps(string folder, string prefix, TextureWrapMode wrap = TextureWrapMode.Clamp, bool whole = false, int maskMax = 0)
        {
            foreach (var guid in AssetDatabase.FindAssets($"t:Texture2D {prefix}", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var t = (TextureImporter)AssetImporter.GetAtPath(path);
                var type = path.EndsWith("_normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool srgb = path.EndsWith("_base.png") || path.EndsWith("_glow.png") || path.EndsWith("_fur.png");   // (a coat's hairs: linus/tufts.py writes its numbers so)
                int size = maskMax > 0 && path.EndsWith("_mask.png") ? maskMax : t.maxTextureSize;
                if (t.maxTextureSize == size && t.textureType == type && t.sRGBTexture == srgb && t.wrapMode == wrap && t.filterMode == FilterMode.Trilinear && (!whole || t.ignoreMipmapLimit)) continue;
                t.textureType = type;
                t.sRGBTexture = srgb;
                t.wrapMode = wrap;
                t.mipmapEnabled = true;
                t.filterMode = FilterMode.Trilinear;
                t.anisoLevel = 4;
                t.maxTextureSize = size;
                if (whole) t.ignoreMipmapLimit = true;
                t.SaveAndReimport();
            }
        }

        /// <summary>A mesh's material from its own baked maps, <c>&lt;maps&gt;_base / _normal / _mask</c>: colour, normals, metal / occlusion / smoothness.</summary>
        internal static Material Make(string path, string maps)
        {
            var m = FamiliesBuilder.LitAsset(path);
            var mask = FamiliesBuilder.Tex(maps + "_mask.png");
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", FamiliesBuilder.Tex(maps + "_base.png"));
            m.SetTexture("_BumpMap", FamiliesBuilder.Tex(maps + "_normal.png"));
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetFloat("_OcclusionStrength", 0.8f);
            m.SetFloat("_Smoothness", 1f);
            foreach (var word in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP" }) m.EnableKeyword(word);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static AnimationClip[] Clips(string fbx) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();

        /// <summary>A state for each of these takes, each played by hand by the parameter Blow (BlowRules.TakeAt): a blow lands with its attack however long the windup.</summary>
        internal static void AddBlows(AnimatorController controller, AnimationClip[] clips, params RobotTake[] blows)
        {
            controller.AddParameter("Blow", AnimatorControllerParameterType.Float);
            foreach (var blow in blows)
            {
                var strike = controller.layers[0].stateMachine.AddState(blow.ToString());
                strike.motion = clips.First(c => c.name == blow.ToString());
                strike.timeParameterActive = true;
                strike.timeParameter = "Blow";
            }
        }

        /// <summary>
        /// The arm it drags a body with (these bones): <see cref="RobotAnimator"/> works it out on two empty links, the takes'
        /// arm follows them (<see cref="RobotTakes"/>). <paramref name="palm"/>: the middle of its grip in the stance it was
        /// modelled in, in the robot's own space.
        /// </summary>
        internal static void DragArm(RobotBody body, RobotTakes takes, Transform upper, Transform fore, Transform hand, Vector3 palm)
        {
            takes.UpperArm = upper;
            takes.Forearm = fore;
            takes.Hand = hand;
            takes.Palm = hand.InverseTransformPoint(body.transform.TransformPoint(palm));
            Vector3 At(Transform bone) => body.Model.InverseTransformPoint(bone.position);
            body.DragShoulder = At(upper);
            body.DragElbow = At(fore);
            body.DragHand = At(hand);
            body.DragUpper = Child(body.Model, "DragUpperPivot", body.DragShoulder).transform;
            body.DragFore = Child(body.Model, "DragForePivot", body.DragElbow).transform;
        }

        /// <summary>The animator of a rigged file, played wherever the robot is (its steps and its wheel are heard from behind a wall: it moves unseen too).</summary>
        internal static Animator Animate(GameObject file, RuntimeAnimatorController controller)
        {
            if (!file.TryGetComponent(out Animator animator)) animator = file.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return animator;
        }

        /// <summary>
        /// Puts the skeleton into the stance it was modelled in (the file comes in posed by some take): what hangs on a bone
        /// is hung there.
        /// </summary>
        internal static void Stand(IEnumerable<SkinnedMeshRenderer> skins)
        {
            var at = new Dictionary<Transform, Matrix4x4>();
            foreach (var skin in skins)
            {
                var binds = skin.sharedMesh.bindposes;
                for (int i = 0; i < binds.Length; i++) at[skin.bones[i]] = skin.transform.localToWorldMatrix * binds[i].inverse;
            }
            // parents first: a child is put after what it rides on
            foreach (var (bone, m) in at.OrderBy(b => Depth(b.Key))) bone.SetPositionAndRotation(m.GetPosition(), m.rotation);
        }

        static int Depth(Transform t)
        {
            int n = 0;
            for (; t.parent != null; t = t.parent) n++;
            return n;
        }
    }
}
