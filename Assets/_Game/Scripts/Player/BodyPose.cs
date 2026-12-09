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
    }
}
