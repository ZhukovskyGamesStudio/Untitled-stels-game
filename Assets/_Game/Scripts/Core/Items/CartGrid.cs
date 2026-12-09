using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// The item grid laid out in the world (pure): one stash cell is <see cref="Cell"/> metres, and a stashed item lies over
    /// its cells turned and mirrored as in the grid. The cart, the car bed, its shelves and the pack all lay items by it.
    /// </summary>
    public static class CartGrid
    {
        /// <summary>Size of an item cell in metres (the item models are built on it).</summary>
        public const float Cell = 0.22f;

        /// <summary>
        /// Where a stashed item lies in the bed (in the bed's space): over the middle of the grid cells it covers, turned and
        /// mirrored like in the stash grid. The item meshes are built with grid x along −X and grid y along +Z (Blender X
        /// becomes Unity −X), the bed runs grid x along +X and rows along −Z: an unturned piece lies half a turn around,
        /// each quarter turn of the grid is +90° of yaw, and a mirrored piece is flipped along the mesh's X first.
        /// </summary>
        public static (Vector3 position, Quaternion rotation, Vector3 scale) Place(InventoryEntry e)
        {
            var size = ItemCatalog.Size(ItemCatalog.RotatedCells(e.Shape, e.Rot));
            var centre = new Vector3((e.X + size.x / 2f) * Cell, 0f, (TeamStash.Height - e.Y - size.y / 2f) * Cell);
            var rotation = Quaternion.Euler(0f, 180f + 90f * (e.Rot & 3), 0f);
            var scale = ItemCatalog.IsMirrored(e.Rot) ? new Vector3(-1f, 1f, 1f) : Vector3.one;
            return (centre, rotation, scale);
        }
    }
}
