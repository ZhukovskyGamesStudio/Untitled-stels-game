using System;
using System.Collections.Generic;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    public struct InventoryEntry : IEquatable<InventoryEntry>
    {
        public byte Shape, Color, X, Y, Rot;

        public bool Equals(InventoryEntry o) => Shape == o.Shape && Color == o.Color && X == o.X && Y == o.Y && Rot == o.Rot;
        public int Value => ItemCatalog.Value(Shape, Color);
        public Vector2Int[] Cells => ItemCatalog.RotatedCells(Shape, Rot);
    }
}
