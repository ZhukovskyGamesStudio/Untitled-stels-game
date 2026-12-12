using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A piece of a group in world space, not yet committed.</summary>
    internal struct FurniturePiece { public PropKind Kind; public Vector3 Pos; public float Yaw; public bool Solid; }
}
