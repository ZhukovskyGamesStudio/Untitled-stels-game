using System.Collections.Generic;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The team's shared stash at the hatch (pure, unit tested): a rectangular grid anyone standing at the hatch can
    /// put loot into and take loot out of. It stays with the team for the whole run — loot kept here can be sold later,
    /// for a harder quota in a deeper house. Server-authoritative: <see cref="GameManager"/> owns it, the network twin
    /// replicates <see cref="Items"/>.
    /// </summary>
    public sealed class TeamStash
    {
        /// <summary>The storage robot's box with its backpack at level 0 (Vehicles.CarUpgradeSettings.KennelStash).</summary>
        public const int Width = 5, Height = 3;
        /// <summary>The biggest box (the backpack's top level): the stash board and the pack's load are built for it.</summary>
        public const int MaxWidth = 7, MaxHeight = 6;

        readonly List<InventoryEntry> m_Items = new();

        /// <summary>This grid's size in cells (the storage robot's box: by its backpack's level; the car's workbench: 4 x 4).</summary>
        public int Columns { get; private set; }
        public int Rows { get; private set; }

        /// <summary>
        /// The grid's size now (the storage robot's box grows with its backpack: Vehicles.CarUpgrades.StashSize). It never
        /// shrinks under a thing lying in it: those columns and rows stay until it is empty.
        /// </summary>
        public void SetSize(int columns, int rows)
        {
            int right = 0, lowest = 0;
            foreach (var e in m_Items)
                foreach (var c in e.Cells)
                {
                    right = Mathf.Max(right, e.X + c.x + 1);
                    lowest = Mathf.Max(lowest, e.Y + c.y + 1);
                }
            columns = Mathf.Max(Mathf.Max(1, columns), right);
            rows = Mathf.Max(Mathf.Max(1, rows), lowest);
            if (columns == Columns && rows == Rows) return;
            Columns = columns;
            Rows = rows;
            Version++;
        }

        public TeamStash() : this(Width, Height) { }

        public TeamStash(int columns, int rows)
        {
            Columns = columns;
            Rows = rows;
        }

        public IReadOnlyList<InventoryEntry> Items => m_Items;
        /// <summary>Bumped on every change (the network twin replicates on change).</summary>
        public int Version { get; private set; }

        public int TotalValue
        {
            get
            {
                int sum = 0;
                foreach (var e in m_Items) sum += e.Value;
                return sum;
            }
        }

        public bool IsCell(int x, int y) => x >= 0 && y >= 0 && x < Columns && y < Rows;

        HashSet<Vector2Int> Occupied(int ignoreIndex)
        {
            var set = new HashSet<Vector2Int>();
            for (int i = 0; i < m_Items.Count; i++)
            {
                if (i == ignoreIndex) continue;
                var e = m_Items[i];
                foreach (var c in e.Cells) set.Add(new Vector2Int(e.X + c.x, e.Y + c.y));
            }
            return set;
        }

        public bool CanPlace(int shape, int rot, int x, int y, int ignoreIndex = -1) => Fits(shape, rot, x, y, Occupied(ignoreIndex));

        bool Fits(int shape, int rot, int x, int y, HashSet<Vector2Int> occupied)
        {
            foreach (var c in ItemCatalog.RotatedCells(shape, rot))
            {
                var p = new Vector2Int(x + c.x, y + c.y);
                if (!IsCell(p.x, p.y) || occupied.Contains(p)) return false;
            }
            return true;
        }

        public int IndexAt(Vector2Int cell)
        {
            for (int i = 0; i < m_Items.Count; i++)
            {
                var e = m_Items[i];
                foreach (var c in e.Cells)
                    if (e.X + c.x == cell.x && e.Y + c.y == cell.y) return i;
            }
            return -1;
        }

        /// <summary>Index of exactly this entry (requests name the entry they saw: the list may have changed meanwhile).</summary>
        public int IndexOf(InventoryEntry entry)
        {
            for (int i = 0; i < m_Items.Count; i++) if (m_Items[i].Equals(entry)) return i;
            return -1;
        }

        public bool Add(byte shape, byte color, byte x, byte y, byte rot)
        {
            if (!CanPlace(shape, rot, x, y)) return false;
            m_Items.Add(new InventoryEntry { Shape = shape, Color = color, X = x, Y = y, Rot = rot });
            Version++;
            return true;
        }

        /// <summary>First free position for a shape, trying every rotation (row by row from the top left).</summary>
        public bool FindSpot(int shape, out byte x, out byte y, out byte rot)
        {
            var occupied = Occupied(-1);
            for (int r = 0; r < 4; r++)
                for (int yy = 0; yy < Rows; yy++)
                    for (int xx = 0; xx < Columns; xx++)
                        if (Fits(shape, r, xx, yy, occupied))
                        {
                            x = (byte)xx; y = (byte)yy; rot = (byte)r;
                            return true;
                        }
            x = y = rot = 0;
            return false;
        }

        /// <summary>
        /// Puts the items into the first free spots, the biggest first (they are the hardest to fit). Returns how many went in;
        /// <paramref name="left"/> — the ones that did not fit, unchanged.
        /// </summary>
        public int AddAll(IReadOnlyList<InventoryEntry> items, out List<InventoryEntry> left)
        {
            left = new List<InventoryEntry>();
            var order = new List<InventoryEntry>(items);
            order.Sort((a, b) => b.Cells.Length.CompareTo(a.Cells.Length));
            int added = 0;
            foreach (var e in order)
            {
                if (FindSpot(e.Shape, out var x, out var y, out var r) && Add(e.Shape, e.Color, x, y, r)) added++;
                else left.Add(e);
            }
            return added;
        }

        public bool Move(InventoryEntry entry, byte x, byte y, byte rot)
        {
            int i = IndexOf(entry);
            if (i < 0 || !CanPlace(entry.Shape, rot, x, y, i)) return false;
            entry.X = x; entry.Y = y; entry.Rot = rot;
            m_Items[i] = entry;
            Version++;
            return true;
        }

        public bool Take(InventoryEntry entry)
        {
            int i = IndexOf(entry);
            if (i < 0) return false;
            m_Items.RemoveAt(i);
            Version++;
            return true;
        }

        public void Clear()
        {
            m_Items.Clear();
            Version++;
        }

        /// <summary>Client: contents as decided by the server.</summary>
        public void ApplyReplicated(IEnumerable<InventoryEntry> items)
        {
            m_Items.Clear();
            m_Items.AddRange(items);
            Version++;
        }
    }
}
