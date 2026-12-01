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
    /// Bakes the grip of every thing that has a model into Data/HeldGrips (<see cref="HeldGrips"/>): a human of the model's
    /// own size and shape (no department's look: the people are one model) under a view as the game has it, each thing
    /// in the held anchor the way it should show, the grip made on it by <see cref="HeldGripSolver"/>. Menu Stealth → Bake
    /// Held Grips, or Tools/held_grips.sh. Pictures of the same grips to look at: Stealth → Human Held Pictures.
    /// </summary>
    public static class HeldGripBaker
    {
        public const string Path = "Assets/_Game/Data/HeldGrips.asset";
        const float EyeHeight = 1.6f;

        [MenuItem("Stealth/Bake Held Grips")]
        public static void Bake()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = GameConfig.Load().Styles.PlayerHumans.First(h => h != null);
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            var grips = new HeldGrip[ItemCatalog.Shapes.Length];
            int made = 0;
            for (int shape = 0; shape < grips.Length; shape++)
            {
                grips[shape] = new HeldGrip();
                var model = visuals.Models != null && shape < visuals.Models.Length ? visuals.Models[shape] : null;
                if (model == null) continue;
                var log = new System.Text.StringBuilder();
                grips[shape] = Make(prefab, model, shape, log, out var person);
                Object.DestroyImmediate(person);
                Debug.Log("[Grip] " + log);
                made++;
            }
            // the shelter map, open in both hands
            var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponent<PlayerController>();
            var mapLog = new System.Text.StringBuilder();
            MakeMap(prefab, player.HeldMap, mapLog, out var holder, out var mapRight, out var mapLeft);
            Object.DestroyImmediate(holder);
            Debug.Log("[Grip] the open map: " + mapLog);
            var asset = AssetDatabase.LoadAssetAtPath<HeldGrips>(Path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<HeldGrips>();
                AssetDatabase.CreateAsset(asset, Path);
            }
            asset.ByShape = grips;
            asset.MapRight = mapRight;
            asset.MapLeft = mapLeft;
            asset.Typing = MakeTyping(prefab, grips[ItemCatalog.Key]);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Grip] {made} grips in {Path}");
        }

        /// <summary>
        /// A person holding the thing of <paramref name="shape"/> by a grip made now: the rig posed as the game holds a
        /// thing (the anchor before its eyes), the thing a child of the anchor. The person (with its head and anchor) is the
        /// caller's to destroy.
        /// </summary>
        public static HeldGrip Make(GameObject prefab, GameObject model, int shape, System.Text.StringBuilder log, out GameObject person)
        {
            var rig = Stand(prefab, HeldGripRules.AnchorFromEyes, HeldGripRules.AnchorTurn, ItemCatalog.HeldPoseOf(shape).Compact, out var head, out var anchor, out var rest);
            person = rig.gameObject;
            var thing = Object.Instantiate(model, anchor, false);
            PlayerController.HeldLocal(shape, PlayerController.ModelBounds(shape), out var p, out var q, out float s);
            thing.transform.localScale = Vector3.one * s;
            thing.transform.SetLocalPositionAndRotation(p, q);
            var grip = HeldGripSolver.Solve(rig, anchor, head, thing.transform, shape, rest, log);
            rig.Hold = grip;
            return grip;
        }

        /// <summary>
        /// The left hand as it types: the fingers a key's pinch tucks (the grip of the key, mirrored) with the index finger
        /// and the thumb left loose as the model rests them; the index fingertip and the hand's axes measured on the
        /// model's own left hand.
        /// </summary>
        public static TypingHand MakeTyping(GameObject prefab, HeldGrip pinch)
        {
            var rig = Stand(prefab, HeldGripRules.AnchorFromEyes, HeldGripRules.AnchorTurn, false, out _, out _, out var rest);
            var an = rig.Animator;
            var fingers = new Quaternion[HeldGrip.FingerBones];
            for (int i = 0; i < fingers.Length; i++) fingers[i] = HeldGrip.Flip(i < 6 ? rest[i] : pinch.Fingers[i]);     // (0…2 the thumb, 3…5 the index finger)
            var bones = Enumerable.Range(0, HeldGrip.FingerBones).Select(i => an.GetBoneTransform(HeldGrip.Bone(i, true))).ToArray();
            for (int i = 0; i < bones.Length; i++) bones[i].localRotation = fingers[i];
            var hand = an.GetBoneTransform(HumanBodyBones.LeftHand);
            float size = rig.transform.lossyScale.y;
            Vector3 Local(Vector3 world) => hand.InverseTransformDirection(world).normalized;
            var along = Local(bones[6].position - hand.position);
            var palm = Vector3.Cross(along, Local(bones[3].position - bones[12].position)).normalized;
            if (Vector3.Dot(palm, Local(bones[1].position - bones[3].position)) < 0f) palm = -palm;       // (the thumb lies on the palm's side)
            // the fingertip's pad: past the last bone's joint by its own length, a pad's depth to the palm's side
            var last = bones[5].position - bones[4].position;
            var tip = bones[5].position + last.normalized * (last.magnitude * 0.85f) + hand.TransformDirection(palm) * (0.006f * size);
            var made = new TypingHand { Fingers = fingers, Tip = Quaternion.Inverse(hand.rotation) * (tip - hand.position) / Mathf.Max(1e-4f, size), Along = along, Palm = palm };
            Object.DestroyImmediate(rig.gameObject);
            return made;
        }

        /// <summary>The size of the open map's sheet in its own frame (Tools/Blender/apartments.py held_map: 0.62 × 0.46, tilted back 20°).</summary>
        static readonly Vector3 MapSize = new(0.62f, 0.43f, 0.16f);

        /// <summary>
        /// A person holding the shelter map open in both hands: the right hand's grip made on the sheet's right part (a
        /// flat thing on the fingers, the thumb over it), kept as the hand's place ON the sheet — the sheet itself stays
        /// where the view has it, upright before the eyes — and the left hand's the same mirrored. The sheet is the
        /// player's HeldMap without its own plain hands.
        /// </summary>
        public static void MakeMap(GameObject prefab, GameObject heldMap, System.Text.StringBuilder log, out GameObject person, out HeldGrip right, out HeldGrip left)
        {
            var rig = Stand(prefab, HeldGripRules.MapFromEyes, Quaternion.identity, true, out var head, out var anchor, out var rest);
            person = rig.gameObject;
            var sheet = Object.Instantiate(heldMap, anchor, false);
            sheet.SetActive(true);
            sheet.transform.localPosition = Vector3.zero;
            var turn = sheet.transform.localRotation;
            foreach (var r in sheet.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("AccentHand") || r.name.StartsWith("AccentSleeve")) Object.DestroyImmediate(r.gameObject);
            var g = HeldGripSolver.Solve(rig, anchor, head, sheet.transform, ItemCatalog.ShelterMap, rest, log, GripKind.Plate, MapSize);
            // the hand on the sheet, in the sheet's own frame
            var back = Quaternion.Inverse(g.ThingTurn);
            right = new HeldGrip
            {
                Wrist = back * (g.Wrist - g.Thing), WristTurn = back * g.WristTurn, Thing = Vector3.zero, ThingTurn = Quaternion.identity,
                Fingers = g.Fingers, Kind = g.Kind, Strain = g.Strain,
            };
            left = right.Mirrored();
            sheet.transform.SetLocalPositionAndRotation(Vector3.zero, turn);
            rig.Grip = sheet.transform;
            rig.Hold = right;
            rig.HoldLeft = left;
        }

        /// <summary>A person standing as the game holds a thing: a view at its eyes, the thing's anchor before them, the right hand brought to it the old way.</summary>
        public static HumanRig Stand(GameObject prefab, Vector3 anchorAt, Quaternion anchorTurn, bool cupped, out Transform head, out Transform anchor, out Quaternion[] rest)
        {
            var person = Object.Instantiate(prefab);
            var rig = person.GetComponent<HumanRig>();
            // (the loose hand of the model's rest pose: what a grip's fingers close from)
            rest = Enumerable.Range(0, HeldGrip.FingerBones).Select(i => rig.Animator.GetBoneTransform(HeldGrip.Bone(i)).localRotation).ToArray();
            rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.Animator.Rebind();
            head = new GameObject("Head").transform;
            head.SetParent(person.transform, false);
            head.SetPositionAndRotation(new Vector3(0f, EyeHeight, 0f), Quaternion.identity);
            anchor = new GameObject("Anchor").transform;
            anchor.SetParent(head, false);
            anchor.SetLocalPositionAndRotation(anchorAt, anchorTurn);
            rig.Eyes = head;
            rig.Grip = anchor;
            rig.Cupped = cupped;
            rig.Pose(0f, false, false, 0f, holding: true);
            rig.Settle();
            for (float t = 0f; t < 0.9f; t += 1f / 30f)
            {
                rig.Animator.Update(1f / 30f);
                rig.AfterAnimation();
            }
            return rig;
        }

        public static void Batch()
        {
            try { Bake(); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
