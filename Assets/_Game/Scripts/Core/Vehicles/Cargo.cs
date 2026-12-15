using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>A thing lying in the pickup's bed: what it is and where (its cells on the bed's grid).</summary>
    public struct CargoItem : System.IEquatable<CargoItem>
    {
        public byte Shape, Color;
        /// <summary>The grid corner of its cells: column across the bed (0 = left), row along it (0 = by the workbench).</summary>
        public byte X, Y;
        /// <summary>Its turn on the grid, as in the backpack (<see cref="ItemCatalog.RotatedCells"/>).</summary>
        public byte Rot;

        public bool Equals(CargoItem o) => Shape == o.Shape && Color == o.Color && X == o.X && Y == o.Y && Rot == o.Rot;
        public int Value => ItemCatalog.Value(Shape, Color);

        /// <summary>The cells it covers, from its corner.</summary>
        public Vector2Int[] Cells => ItemCatalog.RotatedCells(Shape, Rot);

        /// <summary>Packed for the network (one number per item).</summary>
        public ulong Pack() => Shape | (ulong)Color << 8 | (ulong)X << 16 | (ulong)Y << 24 | (ulong)Rot << 32;

        public static CargoItem Unpack(ulong v) => new()
        {
            Shape = (byte)(v & 0xFF), Color = (byte)(v >> 8 & 0xFF), X = (byte)(v >> 16 & 0xFF), Y = (byte)(v >> 24 & 0xFF),
            Rot = (byte)(v >> 32 & 0xFF),
        };
    }

    /// <summary>
    /// The pickup's bed (pure, unit tested): things lie flat on a grid of the backpack's cells (<see cref="Columns"/> ×
    /// <see cref="Rows"/> less Linus's sleeping place by the tailgate, <see cref="Open"/>), each in its own size, as on the
    /// shelves — one layer, nothing on top: a full bed takes nothing more, and what does not fit stays where it came from
    /// (the backpack, Linus's pack — play of P48b, 2026-12-06). More room: the trunk's shelves (<see cref="CarShelves"/>).
    /// Kept by the server in <see cref="Game.GameManager.Cargo"/> for the whole run and replicated to everyone.
    /// </summary>
    public sealed class Cargo
    {
        /// <summary>The bed's inner area, cm: x across (±85), z along (0 = tailgate … 135 = the workbench before the cab).</summary>
        public const short HalfWidth = 85, Length = 135;
        /// <summary>The bed's grid (geometry: 22 cm cells across 170 cm and along 135 cm, not tuning).</summary>
        public const int Columns = 7, Rows = 6;
        /// <summary>
        /// Linus's sleeping place (<see cref="Game.StorageBot.TrunkSpot"/>, x 0.2…0.7 m, 9…71 cm from the tailgate): the grid's
        /// corner from this column and this row on is his, not a cell of the bed (in the van the first row's feet stand there).
        /// </summary>
        public const int LinusColumn = 4, LinusRow = 3;
        /// <summary>A cell, cm (the item models are built on it: <see cref="CartGrid.Cell"/>).</summary>
        public const float Cell = CartGrid.Cell * 100f;
        /// <summary>The grid's row 0 edge along the bed (cm from the tailgate): just before the workbench.</summary>
        public const float TopEdge = Length - 1f;

        /// <summary>Whether this cell is the bed's (inside the grid and not its closed corner).</summary>
        public static bool Open(int x, int y) => x >= 0 && y >= 0 && x < Columns && y < Rows && !(x >= LinusColumn && y >= LinusRow);

        /// <summary>The bed's cells: the grid less its closed corner.</summary>
        public static int CellCount => Columns * Rows - (Columns - LinusColumn) * (Rows - LinusRow);

        readonly List<CargoItem> m_Items = new();
        public IReadOnlyList<CargoItem> Items => m_Items;
        public int Version { get; private set; }
        public int Count => m_Items.Count;

        public int Value
        {
            get
            {
                int v = 0;
                foreach (var i in m_Items) v += i.Value;
                return v;
            }
        }

        /// <summary>The index of this thing in the bed, -1 if it is not there.</summary>
        public int IndexOf(CargoItem item) => m_Items.IndexOf(item);

        /// <summary>Whether a thing of this shape fits at this corner turned so (<paramref name="ignore"/>: a thing being moved).</summary>
        public bool CanPlace(byte shape, byte rot, int x, int y, int ignore = -1) =>
            Fits(ItemCatalog.RotatedCells(shape, rot), x, y, Taken(ignore));

        /// <summary>A thing onto exactly these cells; false if they are not free.</summary>
        public bool Add(byte shape, byte color, byte x, byte y, byte rot)
        {
            if (!CanPlace(shape, rot, x, y)) return false;
            m_Items.Add(new CargoItem { Shape = shape, Color = color, X = x, Y = y, Rot = rot });
            Version++;
            return true;
        }

        /// <summary>A thing of the bed to other cells (or turned); false if they are not free.</summary>
        public bool Move(CargoItem item, byte x, byte y, byte rot)
        {
            int i = m_Items.IndexOf(item);
            if (i < 0 || !CanPlace(item.Shape, rot, x, y, i)) return false;
            item.X = x;
            item.Y = y;
            item.Rot = rot;
            m_Items[i] = item;
            Version++;
            return true;
        }

        /// <summary>
        /// A thing into the bed on the free cells nearest to <paramref name="near"/> (where it was dropped, bed cm: x across,
        /// z from the tailgate), else the first free ones; false (and nothing changes) when there is no room for it.
        /// </summary>
        public bool TryPut(byte shape, byte color, Vector2? near, out CargoItem item)
        {
            if (!Spot(shape, near, out item)) return false;
            item.Color = color;
            m_Items.Add(item);
            Version++;
            return true;
        }

        /// <summary>
        /// Puts several things, the biggest first (they are the hardest to fit); what finds no room goes to
        /// <paramref name="left"/>. Returns how many were put.
        /// </summary>
        public int PutAll(IEnumerable<(byte shape, byte color)> things, List<(byte shape, byte color)> left = null)
        {
            var order = new List<(byte shape, byte color)>(things);
            order.Sort((a, b) => ItemCatalog.Cells(b.shape).CompareTo(ItemCatalog.Cells(a.shape)));
            int put = 0;
            foreach (var (shape, color) in order)
                if (TryPut(shape, color, null, out _)) put++;
                else left?.Add((shape, color));
            return put;
        }

        bool Spot(byte shape, Vector2? near, out CargoItem best)
        {
            var taken = Taken();
            bool found = false;
            best = default;
            float bestDistance = float.MaxValue;
            for (int r = 0; r < 4; r++)
            {
                var cells = ItemCatalog.RotatedCells(shape, r);
                for (int y = 0; y < Rows; y++)
                    for (int x = 0; x < Columns; x++)
                    {
                        if (!Fits(cells, x, y, taken)) continue;
                        var candidate = new CargoItem { Shape = shape, X = (byte)x, Y = (byte)y, Rot = (byte)r };
                        if (near is not { } n) { best = candidate; return true; }
                        float distance = (Centre(candidate) - n).sqrMagnitude;
                        if (distance < bestDistance) { best = candidate; bestDistance = distance; found = true; }
                    }
            }
            return found;
        }

        static bool Fits(Vector2Int[] cells, int x, int y, HashSet<Vector2Int> taken)
        {
            foreach (var c in cells)
            {
                var p = new Vector2Int(x + c.x, y + c.y);
                if (!Open(p.x, p.y) || taken.Contains(p)) return false;
            }
            return true;
        }

        HashSet<Vector2Int> Taken(int ignore = -1)
        {
            var set = new HashSet<Vector2Int>();
            for (int i = 0; i < m_Items.Count; i++)
            {
                if (i == ignore) continue;
                var e = m_Items[i];
                foreach (var c in e.Cells) set.Add(new Vector2Int(e.X + c.x, e.Y + c.y));
            }
            return set;
        }

        /// <summary>The middle of a thing's cells on the bed, cm (x across, z from the tailgate).</summary>
        public static Vector2 Centre(CargoItem e)
        {
            var size = ItemCatalog.Size(e.Cells);
            return new Vector2(-Columns * Cell / 2f + (e.X + size.x / 2f) * Cell, TopEdge - (e.Y + size.y / 2f) * Cell);
        }

        /// <summary>The middle of a cell on the bed, cm (x across, z from the tailgate).</summary>
        public static Vector2 CellCentre(int x, int y) => new(-Columns * Cell / 2f + (x + 0.5f) * Cell, TopEdge - (y + 0.5f) * Cell);

        /// <summary>
        /// Where a thing lies in the bed's space (metres; +X across, +Z towards the cab, +Y up): over the middle of its cells,
        /// on the bed's floor, turned and mirrored as in the grid (<see cref="CartGrid.Place"/>'s turn: rows run along −Z there too).
        /// </summary>
        public static (Vector3 position, Quaternion rotation, Vector3 scale) Place(CargoItem e)
        {
            var c = Centre(e);
            var (_, turn, scale) = CartGrid.Place(new Stealth.Player.InventoryEntry { Shape = e.Shape, Rot = e.Rot });
            return (new Vector3(c.x / 100f, 0f, c.y / 100f), turn, scale);
        }

        /// <summary>Takes this thing out.</summary>
        public bool Remove(CargoItem item)
        {
            int i = m_Items.IndexOf(item);
            if (i < 0) return false;
            m_Items.RemoveAt(i);
            Version++;
            return true;
        }

        public void Clear()
        {
            if (m_Items.Count == 0) return;
            m_Items.Clear();
            Version++;
        }

        public void ApplyReplicated(IEnumerable<ulong> packed)
        {
            m_Items.Clear();
            foreach (var p in packed) m_Items.Add(CargoItem.Unpack(p));
            Version++;
        }
    }
}
