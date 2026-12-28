using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The guards' bodies (Tools/Blender/guards): one file with a skeleton, its takes, the body common to all three and a kit
    /// of found things for each look. A look's prefab keeps its own kit; the lens rides on the head, the battery's bar on the
    /// chest, the key it may carry on the hips (<see cref="RobotTakes"/> moves it all).
    /// </summary>
    public static class GuardBuilder
    {
        /// <summary>The rigged guards' folder: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string Models = ModelsDir + "/Robots/Guard";

        const string Fbx = Models + "/guard.fbx";
        const string Textures = Root + "/Art/Textures/Guard";
        const string Data = Root + "/Data/Guard";
        const string ControllerPath = Data + "/Guard.controller";

        /// <summary>Stamped on the import: change it with the import settings below.</summary>
        const string ImportVersion = "guard: generic, takes by action name, Idle/Walk/Run/Rest loop, four blows";

        static readonly string[] Loops = { "Idle", "Walk", "Run", "Rest" };

        /// <summary>The speed of the ground under the takes (Tools/Blender/guards/rig.py SPEED), metres a second.</summary>
        const float WalkSpeed = 1.8f, RunSpeed = 4f;

        /// <summary>The middle of the right hand's grip and its eye in the rest stance (body.py PALM, lens), the robot's own space.</summary>
        static readonly Vector3 PalmAt = new(0.289f, 0.813f, 0.268f), EyeAt = new(0.074f, 1.72f, 0.34f);

        static AnimationClip[] ImportedClips()
        {
            RiggedRobots.ConfigureModel(Fbx, ImportVersion, Loops);
            RiggedRobots.ConfigureMaps(Textures, "guard_");
            return RiggedRobots.Clips(Fbx);
        }

        /// <summary>
        /// The guards' one controller: a state for every <see cref="RobotTake"/>, Move blending Walk to Run by Speed at the
        /// rate Stride, a blow's by Blow. No transitions: <see cref="RobotTakes"/> cross-fades.
        /// </summary>
        static AnimatorController Controller(AnimationClip[] clips)
        {
            AnimationClip Clip(string n) => clips.First(c => c.name == n);
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null && !s_Force && clips.All(existing.animationClips.Contains)) return existing;
            EnsureFolder(Data);
            AssetDatabase.DeleteAsset(ControllerPath);                  // generated, never tuned by hand
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter(new AnimatorControllerParameter { name = "Stride", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var states = c.layers[0].stateMachine;
            var idle = states.AddState(nameof(RobotTake.Idle));
            idle.motion = Clip("Idle");
            var move = c.CreateBlendTreeInController(nameof(RobotTake.Move), out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Walk"), WalkSpeed);
            tree.AddChild(Clip("Run"), RunSpeed);
            move.speedParameterActive = true;
            move.speedParameter = "Stride";
            states.AddState(nameof(RobotTake.Rest)).motion = Clip("Rest");
            states.AddState(nameof(RobotTake.Off)).motion = Clip("Off");
            RiggedRobots.AddBlows(c, clips, RobotTake.Thrust, RobotTake.Chop, RobotTake.Sweep, RobotTake.Rise);
            states.defaultState = idle;
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>The three looks' bodies: the kit's name in the file and the prefab's.</summary>
        static readonly (string kit, string prefab)[] Looks =
        {
            ("KitA", "RobotGuardBody"), ("KitB", "RobotGuardBBody"), ("KitC", "RobotGuardCBody"),
        };

        /// <summary>The bodies of the three looks, the first the guard's own.</summary>
        internal static RobotBody[] Bodies()
        {
            var clips = ImportedClips();
            // (made once for all three: made anew for each, the bodies before would lose theirs; and only when a body is built)
            AnimatorController controller = null;
            AnimatorController Shared() => controller != null ? controller : controller = Controller(clips);
            return Looks.Select(look => Prefab($"{ActorsBuilder.RobotBodies}/{look.prefab}.prefab", () => Body(look.prefab, look.kit, clips, Shared())).GetComponent<RobotBody>()).ToArray();
        }

        static GameObject Body(string name, string kit, AnimationClip[] clips, AnimatorController controller)
        {
            var root = new GameObject(name);
            var body = root.AddComponent<RobotBody>();
            body.Model = Child(root.transform, "Model").transform;
            var file = Model("guard");
            file.name = "Guard";
            file.transform.SetParent(body.Model, false);
            file.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // (a rigged file faces -Z)

            foreach (var other in Looks.Where(l => l.kit != kit)) Object.DestroyImmediate(Find(file, other.kit).gameObject);
            var skins = file.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins)
            {
                skin.sharedMaterial = RiggedRobots.Make($"{Data}/Guard{skin.name}.mat", $"{Textures}/guard_{skin.name.ToLowerInvariant()}");
                skin.updateWhenOffscreen = false;
            }
            RiggedRobots.Stand(skins);
            Transform Bone(string n) => Find(file, n);

            body.Radius = 0.4f;
            body.Height = body.AgentHeight = 1.92f;
            body.CenterY = 0.96f;
            body.Eye = body.Point = Child(root.transform, "EyePoint", EyeAt).transform;
            body.StatusLight = ActorsBuilder.StatusLight(root.transform, EyeAt + new Vector3(0f, 0.05f, 0.15f), 3.5f, 2.5f, 35f);
            var lens = Find(file, "Eye");
            lens.SetParent(Bone("head"), true);
            body.Lens = new[] { lens.GetComponent<Renderer>() };
            lens.GetComponent<Renderer>().sharedMaterial = M("SensorGlow");

            // the battery's bar in the window on its chest-piece's back: scaled up from its lower edge (BatteryGauge)
            var bar = Find(file, "EyeBatteryFill");
            var fill = Child(Child(Bone("chest"), "Battery").transform, "Fill").transform;
            // (its Y runs up the bar, whatever axes the file came in with: the bar's origin is the middle of its lower edge)
            var up = (bar.GetComponent<Renderer>().bounds.center - bar.position).normalized;
            fill.parent.SetPositionAndRotation(bar.position, Quaternion.LookRotation(Vector3.Cross(Vector3.right, up), up));
            bar.SetParent(fill, true);
            var gauge = root.AddComponent<BatteryGauge>();
            gauge.Fill = fill;
            gauge.Bar = bar.GetComponent<Renderer>();
            gauge.Bar.sharedMaterial = M("SensorGlow");
            gauge.Bar.shadowCastingMode = ShadowCastingMode.Off;

            // what a guard may carry (the hostage's cage key) hangs at its belt behind, off to one side, where a player
            // sneaking up sees it
            var cargo = Child(root.transform, "Cargo", new Vector3(0.15f, 0.98f, -0.17f)).transform;
            cargo.localRotation = Quaternion.Euler(0f, 0f, 12f);
            cargo.SetParent(Bone("hips"), true);
            body.CargoSlot = cargo;

            var takes = root.AddComponent<RobotTakes>();
            takes.StaffUpperArm = Bone("upper_arm.L");
            takes.StaffForearm = Bone("forearm.L");
            takes.StaffHand = Bone("hand.L");
            takes.Hips = Bone("hips");
            takes.Legs = new[] { "R", "L" }.Select(s => new RobotTakes.Leg
            {
                Thigh = Bone("thigh." + s), Shin = Bone("shin." + s), Foot = Bone("foot." + s), Toe = Bone("toe." + s),
            }).ToArray();
            takes.AnkleHeight = takes.Legs[0].Foot.position.y;
            takes.ToeHeight = takes.Legs[0].Toe.position.y;
            RiggedRobots.DragArm(body, takes, Bone("upper_arm.R"), Bone("forearm.R"), Bone("hand.R"), PalmAt);
            takes.Animator = RiggedRobots.Animate(file, controller);
            takes.Gait = new RobotGait
            {
                WalkSpeed = WalkSpeed, WalkTime = clips.First(c => c.name == "Walk").length,
                RunSpeed = RunSpeed, RunTime = clips.First(c => c.name == "Run").length,
            };
            clips.First(c => c.name == "Idle").SampleAnimation(file, 0f);
            return root;
        }
    }
}
