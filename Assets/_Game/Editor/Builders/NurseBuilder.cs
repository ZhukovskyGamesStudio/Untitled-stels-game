using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The nurse's bodies (Tools/Blender/nurses): three files with one skeleton, the same takes and the same machine, each in a
    /// dress of its own. The lens rides on her head, the wheel on its axle, the mallet on her belt and once more in her hand
    /// (<see cref="RobotTakes"/> moves it all).
    /// </summary>
    public static class NurseBuilder
    {
        /// <summary>Her files begin so: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string Files = ModelsDir + "/Robots/robot_nurse";

        const string Textures = Root + "/Art/Textures/Nurse";
        const string Data = Root + "/Data/Nurse";
        const string ControllerPath = Data + "/Nurse.controller";

        /// <summary>Stamped on the import: change it with <see cref="RiggedRobots.ConfigureModel"/> or the looping takes.</summary>
        const string ImportVersion = "nurse: generic, takes by action name, eight of them loop, the mallet drawn and put back, six blows";

        /// <summary>Tools/Blender/nurses/acts.py: the takes that go round (her look at the needle, her start, drawing the mallet, putting it back and the switching off play once).</summary>
        static readonly string[] Loops = { "Idle", "Hip", "Alert", "Ride", "Chase", "Fight", "Rush", "Drag" };

        /// <summary>Her stance as modelled (Tools/Blender/nurses/machine.py EYE, GRIP), in her own space: the lens, the middle of the left hand's grip.</summary>
        static readonly Vector3 EyeAt = new(0f, 1.62f, 0.11f), PalmAt = new(-0.24f, 0.84f, 0.04f);

        /// <summary>machine.py WHEEL_R, metres.</summary>
        const float WheelRadius = 0.14f;

        /// <summary>The looks: the file, the dress's maps and material, the body's prefab.</summary>
        static readonly (string file, string dress, string prefab)[] Looks =
        {
            ("robot_nurse", "Uniform", "RobotNurseBody"), ("robot_nurse_corset", "Corset", "RobotNurseCorsetBody"), ("robot_nurse_micro", "Micro", "RobotNurseMicroBody"),
        };

        /// <summary>The bodies of the three looks, the first the nurse's own.</summary>
        internal static RobotBody[] Bodies()
        {
            RiggedRobots.ConfigureMaps(Textures, "nurse_");
            foreach (var look in Looks) RiggedRobots.ConfigureModel(ModelPath(look.file), ImportVersion, Loops);
            // (the takes are the same in all three files: the first one's serve them all)
            var clips = RiggedRobots.Clips(ModelPath(Looks[0].file));
            // (made once for all three: made anew for each, the bodies before would lose theirs; and only when a body is built)
            AnimatorController controller = null;
            AnimatorController Shared() => controller != null ? controller : controller = Controller(clips);
            return Looks.Select(look => Prefab($"{ActorsBuilder.RobotBodies}/{look.prefab}.prefab", () => Body(look.prefab, look.file, look.dress, clips, Shared())).GetComponent<RobotBody>()).ToArray();
        }

        /// <summary>Her one controller: a state for each of her takes, a blow's played by Blow. No transitions: <see cref="RobotTakes"/> cross-fades.</summary>
        static AnimatorController Controller(AnimationClip[] clips)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null && !s_Force && clips.All(existing.animationClips.Contains)) return existing;
            EnsureFolder(Data);
            AssetDatabase.DeleteAsset(ControllerPath);                  // generated, never tuned by hand
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var states = c.layers[0].stateMachine;
            foreach (var take in new[]
            {
                RobotTake.Idle, RobotTake.Needle, RobotTake.Hip, RobotTake.Notice, RobotTake.Alert, RobotTake.Ride, RobotTake.Chase,
                RobotTake.Draw, RobotTake.Fight, RobotTake.Rush, RobotTake.Stow, RobotTake.Drag, RobotTake.Off,
            })
                states.AddState(take.ToString()).motion = clips.First(clip => clip.name == take.ToString());
            RiggedRobots.AddBlows(c, clips, RobotTake.Jab, RobotTake.Plunge, RobotTake.Hook, RobotTake.Smash, RobotTake.Swing, RobotTake.Scoop);
            states.defaultState = states.states.First(s => s.state.name == nameof(RobotTake.Idle)).state;
            EditorUtility.SetDirty(c);
            return c;
        }

        static GameObject Body(string name, string model, string dress, AnimationClip[] clips, AnimatorController controller)
        {
            var root = new GameObject(name);
            var body = root.AddComponent<RobotBody>();
            body.Model = Child(root.transform, "Model").transform;
            var file = Model(model);
            file.name = "Nurse";
            file.transform.SetParent(body.Model, false);
            file.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // (a rigged file faces -Z)

            Material Maps(string part) => RiggedRobots.Make($"{Data}/Nurse{part}.mat", $"{Textures}/nurse_{part.ToLowerInvariant()}");
            Material machine = Maps("Machine"), cloth = Maps(dress), serum = M("Goo");
            var skins = file.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins)
            {
                skin.sharedMaterial = skin.name.StartsWith("Serum") ? serum : skin.name == "Body" ? cloth : machine;
                skin.updateWhenOffscreen = false;
            }
            RiggedRobots.Stand(skins);

            // what is rigid rides on its bone
            Transform Bone(string n) => Find(file, n);
            Renderer Hang(string part, Transform on, Material material)
            {
                var hung = Find(file, part);
                hung.SetParent(on, true);
                var r = hung.GetComponent<Renderer>();
                r.sharedMaterial = material;
                return r;
            }

            body.Radius = 0.32f;
            body.Height = body.AgentHeight = 1.85f;
            body.CenterY = 0.925f;
            body.Eye = body.Point = Child(root.transform, "EyePoint", EyeAt).transform;
            body.StatusLight = ActorsBuilder.StatusLight(root.transform, EyeAt + new Vector3(0f, 0.05f, 0.18f), 3.5f, 2.5f, 35f);
            body.Lens = new[] { Hang("Eye", Bone("head"), M("SensorGlow")) };
            Hang("SerumVials", Bone("pelvis"), serum);
            body.WeaponStowed = Hang("AccentHammerBelt", Bone("hammer_belt"), machine).gameObject;
            body.WeaponDrawn = Hang("AccentHammerHand", Bone("hammer"), machine).gameObject;
            body.WeaponDrawn.SetActive(false);

            var takes = root.AddComponent<RobotTakes>();
            takes.Nurse = true;
            RiggedRobots.DragArm(body, takes, Bone("upper_arm.L"), Bone("forearm.L"), Bone("hand.L"), PalmAt);
            // the wheel turns on a pivot of its own, its X along the axle, whatever axes the bone came in with
            var pivot = Child(Bone("wheel"), "Wheel" + RobotAnimator.PivotSuffix).transform;
            pivot.SetPositionAndRotation(Find(file, "AccentWheel0").position, root.transform.rotation);
            Hang("AccentWheel0", pivot, machine);
            takes.Wheel = pivot;
            takes.WheelRadius = WheelRadius;
            takes.Animator = RiggedRobots.Animate(file, controller);
            clips.First(c => c.name == nameof(RobotTake.Idle)).SampleAnimation(file, 0f);
            return root;
        }
    }
}
