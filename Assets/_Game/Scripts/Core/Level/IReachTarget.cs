using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A thing the player works at with their hands (everything used with E — <see cref="Interactable"/> — and a safe's
    /// dial, a terminal, a locked door's lock): what <see cref="ReachSearch.Nearest{T}"/> needs to find the one under the crosshair.
    /// </summary>
    public interface IReachTarget
    {
        /// <summary>Can be worked at now, by a player standing here (a closed safe, a locked door, a set-up terminal).</summary>
        bool CanReach(Vector3 player);
        /// <summary>Where it is, at a standing player's middle height: the flat reach and the floor are measured to here.</summary>
        Vector3 ReachPoint { get; }
        /// <summary>Its own horizontal reach, metres (or <see cref="float.PositiveInfinity"/>: the caller's reach only).</summary>
        float MaxReach { get; }
        /// <summary>The span the crosshair must pass near (bottom, top, radius) for the player to be looking at it.</summary>
        (Vector3 from, Vector3 to, float radius) AimSpan { get; }
        /// <summary>Where the hands go (no wall in between); null: no such check (a door is the wall itself).</summary>
        Vector3? HandsTo { get; }
        /// <summary>Colliders under this do not stand between the hands and <see cref="HandsTo"/> (the thing's own body).</summary>
        Transform ReachRoot { get; }
    }
}
