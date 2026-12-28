using Stealth.Enemies;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>The repairman's body (Tools/Blender/repairmen): a toolbox on four legs in rigid pieces with baked maps, a drafting lamp it sees with and an arm with a drill (<see cref="ToolboxBody"/>).</summary>
    public static class RepairmanBuilder
    {
        internal static RobotBody Body() => RigidRobot.Prefab("Repairman", robot =>
        {
            // (points as Tools/Blender/repairmen/toolbox.py has them; the joints its rule bends by are ToolboxLife's)
            var box = robot.Root.AddComponent<ToolboxBody>();
            robot.Hang("Body", robot.Model);
            robot.Hang("ArmTurn", robot.Model);
            box.Lid = robot.Joint("Lid", RigidRobot.At(0f, 0.201f, 0.654f), robot.Model);

            var foot = ToolboxLife.LampFoot;
            var way = ToolboxLife.LampHead - foot;
            way.y = 0f;
            var axle = Vector3.Cross(Vector3.up, way); // (turned about it, a link goes over towards the head)
            box.LampTurn = robot.Joint("LampTurn", foot, robot.Model);
            box.LampLower = robot.Joint("LampLower", foot, box.LampTurn, axle);
            box.LampUpper = robot.Joint("LampUpper", ToolboxLife.LampElbow, box.LampLower, axle);
            box.Lamp = robot.Joint("Lamp", ToolboxLife.LampHead, box.LampUpper);
            robot.Lens(box.Lamp);

            box.ArmUpper = robot.Joint("ArmUpper", ToolboxLife.Shoulder, robot.Model);
            box.ArmLower = robot.Joint("ArmLower", ToolboxLife.Elbow, box.ArmUpper);
            box.Driver = robot.Joint("Driver", ToolboxLife.Wrist, box.ArmLower);
            var down = ToolboxLife.ArmRest.z * Mathf.Deg2Rad; // (BIT_WAY, BIT_AT)
            box.Bit = robot.Joint("DriverBit", ToolboxLife.Wrist + new Vector3(0f, -0.050f * Mathf.Cos(down), 0.050f * Mathf.Sin(down)), box.Driver,
                new Vector3(0f, -Mathf.Sin(down), Mathf.Cos(down)));

            for (int i = 0; i < 4; i++)
            {
                Vector3 hip = ToolboxLife.Hip(i), knee = ToolboxLife.Knee(i);
                robot.Leg($"AccentLeg{i}Upper", $"AccentLeg{i}Lower", hip, knee, ToolboxLife.Foot(i), knee - hip, ToolboxLife.Group(i));
            }
            var lens = RigidRobot.At(0f, -0.170f, 1.063f);
            robot.Size(0.4f, 1.17f, lens, light: true, on: box.Lamp);
        });
    }
}
