using UnityEngine;

namespace Stealth.Player
{
    /// <summary>What the body is busy with besides walking (replicated by the owner; the rigged human plays a take for it).</summary>
    public enum BodyPose : byte
    {
        None,
        /// <summary>On a ladder: the Climb take, played by the climbing speed (backwards on the way down).</summary>
        Ladder,
        /// <summary>At a terminal's keyboard, a safe's dial, a vault console: typing.</summary>
        Terminal,
        /// <summary>Hands on a lock, a grille, a robot, a teammate: holding E with the progress growing.</summary>
        Work,
        /// <summary>Caught in a drone's net, holding E to tear out: both hands pull it apart before the face, the body
        /// twists and heaves (no take of its own: <see cref="HumanRig"/> moves the limbs after the standing take).</summary>
        Struggle,
        /// <summary>Down on both knees before something low the hands work at (a grille's lower screws).</summary>
        Kneel,
        /// <summary>In the chair at a console's keyboard (<see cref="PlayerDeskSeat"/>): the Sit take, the hands on the keys.</summary>
        Sit,
        /// <summary>Knocking a piece of furniture open: the take of the blow (<see cref="HitMove"/>), played by its phase (<see cref="HitRules.Phase"/>).</summary>
        Hit,
        /// <summary>Both hands on the edge of an open grate or a crawl way up in a wall, the body pulling itself in by them (<see cref="PullUp"/>; no take of its own: <see cref="HumanRigEdge"/>).</summary>
        PullUp,
    }
}
