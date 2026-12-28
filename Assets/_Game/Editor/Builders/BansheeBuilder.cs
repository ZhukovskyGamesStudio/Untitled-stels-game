using Stealth.Enemies;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>The banshee's body (Tools/Blender/banshees): a sheaf of loudspeaker horns over a skirt of tarpaulin, in rigid pieces with baked maps, each on a pivot at its joint (<see cref="SpeakersBody"/>).</summary>
    public static class BansheeBuilder
    {
        /// <summary>The horns' necks (HORN_AT in Tools/Blender/banshees/speakers.py; the ninth hangs on its wire: HANG).</summary>
        static readonly Vector3[] Necks =
        {
            RigidRobot.At(0f, -0.1300f, 1.6993f), RigidRobot.At(0.0453f, -0.1305f, 1.7660f), RigidRobot.At(-0.0435f, -0.1304f, 1.7707f), RigidRobot.At(0.0946f, -0.0653f, 1.7280f),
            RigidRobot.At(-0.0969f, -0.0622f, 1.7398f), RigidRobot.At(0.0096f, -0.0907f, 1.8395f), RigidRobot.At(0.0597f, 0.0098f, 1.7882f), RigidRobot.At(-0.0632f, 0.0029f, 1.7927f),
        };

        /// <summary>The file has the robot's feet at 0: its hem; the agent carries the whole robot over the floor (<see cref="RobotTraits.HoverHeight"/>).</summary>
        internal static RobotBody Body() => RigidRobot.Prefab("Banshee", robot =>
        {
            // (points as the model's script has them: NECK, HORN_AT, HAIR, HANG, HINGE, SHOULDER, ELBOW, WRIST, KNUCKLE, ACROSS)
            var her = robot.Root.AddComponent<SpeakersBody>();
            robot.Hang("Body", robot.Model);
            her.Head = robot.Joint("Head", RigidRobot.At(0f, 0.0120f, 1.5000f), robot.Model);
            for (int k = 0; k < Necks.Length; k++) her.Horns[k] = robot.Joint("Horn" + k, Necks[k], her.Head);
            her.Hung = robot.Joint("Horn8", RigidRobot.At(0.0620f, -0.0980f, 1.6280f), her.Head);
            her.Hair = robot.Joint("Hair", RigidRobot.At(0.0200f, 0.0180f, 1.7200f), her.Head);
            her.Skirt = new[]
            {
                robot.Joint("SkirtRight", RigidRobot.At(-0.0958f, -0.0173f, 1.1500f), robot.Model), robot.Joint("SkirtFront", RigidRobot.At(-0.0117f, -0.0791f, 1.1500f), robot.Model),
                robot.Joint("SkirtLeft", RigidRobot.At(0.0989f, -0.0025f, 1.1500f), robot.Model), robot.Joint("SkirtBack", RigidRobot.At(0.0140f, 0.0893f, 1.1500f), robot.Model),
            };
            Arm(robot, her, 0, "L", RigidRobot.At(0.1760f, 0.0080f, 1.3920f), RigidRobot.At(0.3384f, 0.0449f, 1.0228f), RigidRobot.At(0.3817f, -0.0488f, 0.6623f),
                RigidRobot.At(0.3858f, -0.0650f, 0.5944f), RigidRobot.At(-0.8349f, 0.5218f, -0.1749f));
            Arm(robot, her, 1, "R", RigidRobot.At(-0.1760f, 0.0080f, 1.3920f), RigidRobot.At(-0.3248f, 0.0675f, 1.0200f), RigidRobot.At(-0.3590f, -0.0829f, 0.6782f),
                RigidRobot.At(-0.3618f, -0.1050f, 0.6119f), RigidRobot.At(-0.5758f, -0.7677f, 0.2813f));
            var lens = robot.Lens(her.Head);
            robot.Size(0.33f, 2.05f, lens.bounds.center, light: false, on: her.Head);
        });

        static void Arm(RigidRobot robot, SpeakersBody her, int i, string side, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 knuckles, Vector3 across)
        {
            her.Uppers[i] = robot.Joint($"Arm{side}Upper", shoulder, robot.Model);
            her.Lowers[i] = robot.Joint($"Arm{side}Lower", elbow, her.Uppers[i]);
            her.Hands[i] = robot.Joint($"Hand{side}", wrist, her.Lowers[i]);
            her.Fingers[i] = robot.Joint($"Fingers{side}", knuckles, her.Hands[i], across);
        }
    }
}
