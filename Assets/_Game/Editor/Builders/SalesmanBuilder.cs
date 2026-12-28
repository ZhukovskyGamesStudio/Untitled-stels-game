using Stealth.Enemies;
using UnityEngine;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>The salesman's body (Tools/Blender/salesmen): a soda water machine in rigid pieces with baked maps, its glass and its niche's lamp in materials of the game (<see cref="VendorBody"/>).</summary>
    public static class SalesmanBuilder
    {
        internal static RobotBody Body() => RigidRobot.Prefab("Salesman", robot =>
        {
            // (points as Tools/Blender/salesmen/soda.py has them: HORN, SHOULDER, ELBOW, WRIST, FLAP_AT, GLASS_AT, WHEELS, EYE_AT)
            var vendor = robot.Root.AddComponent<VendorBody>();
            robot.Hang("Body", robot.Model);
            vendor.Horn = robot.Joint("Horn", RigidRobot.At(0f, 0.060f, 1.706f), robot.Model);
            vendor.Upper = robot.Joint("ArmUpper", RigidRobot.At(-0.352f, 0.090f, 1.130f), robot.Model);
            vendor.Lower = robot.Joint("ArmLower", RigidRobot.At(-0.352f, -0.010f, 0.835f), vendor.Upper);
            vendor.Tray = robot.Joint("Tray", RigidRobot.At(-0.376f, -0.352f, 1.005f), vendor.Lower);
            robot.Hang("TrayGlass", vendor.Tray, M("StairGlass"));
            vendor.Flap = robot.Joint("Flap", RigidRobot.At(0.158f, -0.276f, 0.921f), robot.Model);
            vendor.Glass = robot.Pivot("Glass", RigidRobot.At(-0.092f, -0.185f, 0.894f), robot.Model);
            robot.Hang("Glass", vendor.Glass, M("StairGlass"));
            // (the cabinet is rigid on its castors and tips over their edge: they lean with it)
            vendor.Wheels = new[] { Castor(robot, 1), Castor(robot, 0), Castor(robot, 3), Castor(robot, 2) };
            vendor.LampLit = M("LampBulb");
            vendor.LampDark = M("CarLens");
            vendor.Lamp = robot.Hang("Lamp", robot.Model, vendor.LampLit);
            robot.Lens(robot.Model);
            robot.Size(0.4f, 2f, RigidRobot.At(-0.040f, -0.268f, 1.475f), light: true, on: robot.Model);
        });

        /// <summary>A castor of the file (WHEELS there: 0 and 1 in front, the odd ones on its left).</summary>
        static Transform Castor(RigidRobot robot, int i) => robot.Joint("AccentWheel" + i, RigidRobot.At(i % 2 == 1 ? VendorSway.HalfTrack : -VendorSway.HalfTrack,
            i < 2 ? -VendorSway.HalfBase : VendorSway.HalfBase, VendorSway.WheelRadius), robot.Model);
    }
}
