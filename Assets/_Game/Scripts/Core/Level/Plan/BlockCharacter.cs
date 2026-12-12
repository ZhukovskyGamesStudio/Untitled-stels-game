using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    /// <summary>A floor's character: mostly rows of rooms along the corridors, mostly clusters (departments), or mixed.</summary>
    internal enum BlockCharacter : byte { Mixed, Rows, Clusters }
}
