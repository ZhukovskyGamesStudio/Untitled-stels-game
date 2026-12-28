using Stealth.Enemies;
using UnityEngine;
using static Stealth.EditorTools.RigidRobot;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The driller's body: a cast-iron meat grinder on tracks (Tools/Blender/drillers/grinder.py). The points are the script's
    /// (AXIS, DRIVE, STALK_AT, EYE_AT, ENDS, SMALL, LINK_AT). The file has one link and one wheel of a kind, on its left: here they are
    /// repeated along both tracks (<see cref="TrackPath"/>), the right side's wheels turned half round.
    /// </summary>
    public static class DrillerBuilder
    {
        /// <summary>The small wheels, along the script's y, and how high their axles are.</summary>
        const float RollerFront = 0.003f, RollerRear = 0.183f, RollerHeight = 0.123f;

        internal static RobotBody Body() => RigidRobot.Prefab("Driller", r =>
        {
            var body = r.Root.AddComponent<GrinderBody>();
            r.Hang("Body", r.Model);
            body.Auger = r.Joint("AccentDrill", At(0f, 0f, 0.62f), r.Model);
            r.Hang("AccentCrank", body.Auger);
            body.Pulley = r.Joint("Pulley", At(-0.25f, 0.5f, 0.512f), r.Model);
            body.Stalk = r.Joint("AccentStalk", At(0.375f, -0.2f, 0.8f), r.Model);
            r.Lens(body.Stalk);

            var carriage = body.Carriage = r.Pivot("Carriage", Vector3.zero, r.Root.transform);
            r.Hang("BodyTracks", carriage);
            var way = GrinderDrive.Way;
            body.Idlers = Pair(r, "Idler", way.Front, carriage);
            body.Sprockets = Pair(r, "Sprocket", way.Rear, carriage);
            var front = Pair(r, "Roller", new Vector2(-RollerFront, RollerHeight), carriage);
            var rear = r.Pivot("RollerRear", At(GrinderDrive.HalfTrack, RollerRear, RollerHeight), carriage);
            Again(front[0], rear);
            var odd = r.Joint("RollerOdd", At(-GrinderDrive.HalfTrack, RollerRear, RollerHeight), carriage);
            body.Rollers = new[] { front[0], rear, front[1], odd };

            // (the file's link lies on top of the left track, over the robot's middle)
            var link = r.Joint("Link", At(GrinderDrive.HalfTrack, 0f, way.Front.y + way.Radius), carriage);
            body.LinksLeft = Links(r, link, "LinkLeft", -GrinderDrive.HalfTrack, carriage);
            body.LinksRight = Links(r, link, "LinkRight", GrinderDrive.HalfTrack, carriage);
            Object.DestroyImmediate(link.gameObject);

            r.Size(0.6f, 1.35f, At(0.375f, -0.313f, 1.192f), light: true);
        });

        /// <summary>A wheel on the left as the file has it, and the same on the right turned half round, its outer side out.</summary>
        static Transform[] Pair(RigidRobot r, string part, Vector2 axle, Transform on)
        {
            var left = r.Joint(part, new Vector3(-GrinderDrive.HalfTrack, axle.y, axle.x), on);
            var right = r.Pivot(part + "Right", new Vector3(GrinderDrive.HalfTrack, axle.y, axle.x), on);
            Again(left, right).RotateAround(right.position, Vector3.up, 180f);
            return new[] { left, right };
        }

        static Transform[] Links(RigidRobot r, Transform link, string name, float x, Transform on)
        {
            var links = new Transform[GrinderDrive.Way.Links];
            for (int k = 0; k < links.Length; k++)
            {
                links[k] = r.Pivot(name + k, new Vector3(x, 0f, 0f), on);
                Again(link, links[k]);
            }
            GrinderBody.Lay(links, 0f);
            return links;
        }

        /// <summary>What hangs on one pivot, once more on another.</summary>
        static Transform Again(Transform from, Transform on)
        {
            var part = from.GetChild(0);
            var again = Object.Instantiate(part.gameObject, on).transform;
            again.name = part.name;
            again.SetLocalPositionAndRotation(part.localPosition, part.localRotation);
            return again;
        }
    }
}
