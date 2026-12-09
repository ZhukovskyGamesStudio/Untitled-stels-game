using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// UVs projected from the world like the wall finish quads (<see cref="ArchitecturePlanner"/>): along the wall by
    /// <see cref="Right"/>, up by the height over the floor, one repeat every <see cref="Tile"/> metres. A part dressed in
    /// the wall's finish this way continues its texture without a seam (the spandrels of an arch). Faces turned away from
    /// the wall (an arch's soffit) project along the axes they face, across the wall by <see cref="Across"/> (the same from
    /// both faces, as the doorway's reveals: <see cref="ArchitecturePlanner.Across"/>).
    /// </summary>
    public struct WallProjection
    {
        public Vector3 Right, Normal, Across;
        public float Tile, FloorY;
    }
}
