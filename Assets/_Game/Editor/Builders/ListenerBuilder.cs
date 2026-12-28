using System.Linq;
using Stealth.Enemies;
using UnityEngine;
using static Stealth.EditorTools.RigidRobot;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The listener's body (Tools/Blender/listeners/recorder.py): a tape recorder on a surveyor's tripod, a microphone on a boom
    /// over it. <see cref="TripodRig"/> poses its legs, head and boom, <see cref="RecorderBody"/> winds its reels.
    /// </summary>
    public static class ListenerBuilder
    {
        /// <summary>The reels' spindles in the model (recorder.py REELS, SPINDLE).</summary>
        static readonly Vector3 ReelA = At(-0.1032f, -0.1607f, 1.1684f), ReelB = At(0.1066f, -0.1607f, 1.1611f), Spindle = At(0.0030f, -0.9962f, 0.0871f);

        internal static RobotBody Body() => Prefab("Listener", robot =>
        {
            var rig = robot.Root.AddComponent<TripodRig>();
            rig.Crown = robot.Joint("Crown", TripodGait.Crown, robot.Model);
            rig.Head = robot.Joint("Column", TripodGait.Crown, robot.Model);
            rig.Holder = robot.Joint("Holder", TripodGait.BoomJoint, rig.Head);
            rig.Boom = robot.Joint("Boom", TripodGait.BoomJoint, rig.Holder);
            rig.Legs = Enumerable.Range(0, 3).Select(i =>
            {
                var outward = TripodGait.Dir(i * 120f);
                return robot.Pivot("Leg" + i, TripodGait.Crown + outward * TripodGait.HingeRadius, robot.Model, outward);
            }).ToArray();
            for (int i = 0; i < 3; i++)
            {
                // (each under the hinge nearest to it: the import mirrors the model's X)
                var leg = robot.Hang("Leg" + i, robot.Model);
                var at = leg.bounds.center;
                leg.transform.SetParent(rig.Legs.OrderBy(l => new Vector2(l.position.x - at.x, l.position.z - at.z).sqrMagnitude).First(), true);
            }
            var recorder = robot.Root.AddComponent<RecorderBody>();
            recorder.ReelA = robot.Joint("ReelA", ReelA, rig.Head, Spindle);
            recorder.ReelB = robot.Joint("ReelB", ReelB, rig.Head, Spindle);
            robot.Lens(rig.Head);
            // (as it stands, its feet half a metre and a hand out; blind: no light of its own)
            robot.Size(0.55f, 1.75f, new Vector3(0f, 1.45f, 0.1f), light: false);
        });
    }
}
