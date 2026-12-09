using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A group being laid out: pieces and loot spots, committed only if everything fits.</summary>
    internal sealed class PieceBatch
    {
        public readonly List<FurniturePiece> Pieces = new();
        public readonly List<Vector3> Items = new();
        /// <summary>Where workers leave loot (the storage room's shelves).</summary>
        public readonly List<StorageDrop> Drops = new();
        public void Add(PropKind k, Vector3 p, float yaw, bool solid = true) => Pieces.Add(new FurniturePiece { Kind = k, Pos = p, Yaw = yaw, Solid = solid });
        public void Item(Vector3 p) => Items.Add(p);
    }
}
