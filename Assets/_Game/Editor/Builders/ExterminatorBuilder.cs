using System.Linq;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The exterminator's body (Tools/Blender/exterminators): a Soviet gas stove on four odd wheels, a gas cylinder on its back
    /// and a gas mask over its hob. Everything hangs on the model, the wheels too: it has no springs, it rocks on their rims
    /// (<see cref="StoveBody"/>, <see cref="StovePressure"/>).
    /// </summary>
    public static class ExterminatorBuilder
    {
        internal static RobotBody Body() => RigidRobot.Prefab("Exterminator", robot =>
        {
            // the model's points (Tools/Blender/exterminators/stove.py: MASK_AT, DOOR_AT, CAPS, GAUGES, ROOTS, the left eye)
            var model = robot.Model;
            var stove = robot.Root.AddComponent<StoveBody>();
            robot.Hang("Body", model);
            stove.Mask = robot.Joint("Mask", RigidRobot.At(0.050f, 0.150f, 1.105f), model);
            robot.Lens(stove.Mask);
            stove.Door = robot.Joint("Door", RigidRobot.At(0.050f, -0.272f, 0.446f), model);
            stove.Caps = new[]
            {
                robot.Joint("CapA", RigidRobot.At(-0.088f, -0.128f, 0.966f), model), robot.Joint("CapB", RigidRobot.At(0.188f, -0.128f, 0.966f), model),
                robot.Joint("CapC", RigidRobot.At(-0.088f, 0.108f, 0.966f), model), robot.Joint("CapD", RigidRobot.At(0.188f, 0.108f, 0.966f), model),
            };
            stove.Needles = new[] { robot.Joint("NeedleA", RigidRobot.At(-0.424f, -0.050f, 1.172f), model), robot.Joint("NeedleB", RigidRobot.At(-0.308f, -0.050f, 1.160f), model) };
            stove.Hoses = new[] { robot.Joint("HoseA", RigidRobot.At(-0.277f, 0.196f, 0.872f), model), robot.Joint("HoseB", RigidRobot.At(0.377f, 0.130f, 0.842f), model) };
            stove.Wheels = StovePressure.Wheels.Select((at, i) => robot.Joint("AccentWheel" + i, at, model)).ToArray();
            robot.Size(0.5f, 1.45f, RigidRobot.At(0.094f, -0.088f, 1.289f), light: true, on: stove.Mask);
        });
    }
}
