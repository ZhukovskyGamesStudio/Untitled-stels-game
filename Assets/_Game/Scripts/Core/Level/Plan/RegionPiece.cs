using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>What a piece of a block became (it decides the room type later).</summary>
    internal enum RegionPiece : byte { Single, Row, Open, Pod, ClusterRoom, ClusterHall, Anteroom, Atrium }
}
