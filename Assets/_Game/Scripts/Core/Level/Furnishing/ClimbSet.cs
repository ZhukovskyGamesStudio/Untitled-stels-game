using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a room's way up is made of: the piece under the grate (one, or two side by side) and the step beside it.</summary>
    public readonly struct ClimbSet
    {
        public readonly PropKind Top, Step;
        public readonly bool Pair;
        public ClimbSet(PropKind top, PropKind step, bool pair = false) { Top = top; Step = step; Pair = pair; }
    }
}
