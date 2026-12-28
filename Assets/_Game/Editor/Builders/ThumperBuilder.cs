using Stealth.Enemies;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>The thumper's body (Tools/Blender/thumpers): a torn armchair in one piece with baked maps, hung on eight legs of two links that walk by themselves (<see cref="ArmchairBody"/>).</summary>
    public static class ThumperBuilder
    {
        internal static RobotBody Body() => RigidRobot.Prefab("Thumper", robot =>
        {
            robot.Root.AddComponent<ArmchairBody>();
            robot.Hang("Body", robot.Model);
            // (joints as Tools/Blender/thumpers/armchair.py has them; 0-3 stand on its right from front to back, 4-7 on its left)
            for (int k = 0; k < 8; k++)
            {
                var hip = ArmchairSway.Hip(k);
                var foot = ArmchairSway.Foot(k);
                var hint = foot - hip;
                hint.y = 0f;
                // two pairs a side: a pair steps together, in turns with the other pair and crosswise to the other side
                robot.Leg($"AccentLeg{k}Upper", $"AccentLeg{k}Lower", hip, ArmchairSway.Knee(k), foot, hint.normalized + Vector3.up, ArmchairSway.Group(k));
            }
            robot.Lens(robot.Model);
            robot.Size(0.7f, 1.17f, RigidRobot.At(0.030f, -0.4215f, 0.4490f), light: false, on: robot.Model);
        });
    }
}
