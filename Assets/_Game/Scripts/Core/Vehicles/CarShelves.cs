using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The trunk upgrade's shelves in the car's bed (pure, unit tested): their number doubles with each level — 1, 2, 4
    /// (<see cref="CountAt"/>: the low shelf on the right wall's top, the rack over it, then the same pair on the left
    /// wall; play of P48b, 2026-12-06), each a grid of its own (<see cref="Columns"/> × <see cref="Rows"/>: the board is
    /// 1.36 m long, a cell 22 cm — the things lie there in their own size, along the board), the team's for the whole run
    /// (<see cref="GameManager.Shelves"/>). A shelf takes things once its level is bought.
    /// </summary>
    public static class CarShelves
    {
        /// <summary>All the shelves the trunk's last level has.</summary>
        public const int Count = 4;
        /// <summary>A shelf's grid: six cells along the board, one across it (geometry of the board, not tuning).</summary>
        public const int Columns = 6, Rows = 1;

        /// <summary>How many shelves the trunk has at this level: none, then 1, 2, 4 (doubling).</summary>
        public static int CountAt(int trunkLevel) => trunkLevel <= 0 ? 0 : Mathf.Min(Count, 1 << (trunkLevel - 1));

        /// <summary>The shelf of this number is in the car (its trunk level is bought).</summary>
        public static bool Fitted(int shelf, int trunkLevel) => shelf >= 0 && shelf < CountAt(trunkLevel);

        /// <summary>
        /// The shelf of this number is in a car that has <paramref name="own"/> shelves of its own (the van's behind the cab,
        /// numbered first): those always, the trunk's levels add theirs after them, up to <see cref="Count"/> in all.
        /// </summary>
        public static bool Fitted(int shelf, int trunkLevel, int own) =>
            shelf >= 0 && shelf < Count && (shelf < own || Fitted(shelf - own, trunkLevel));

        /// <summary>
        /// Where a thing of a shelf's grid lies on its board (in the board's space: the corner of the grid on the board's
        /// top, +X along the board's length, rows along −Z, +Y up): over the middle of the cells it covers, turned and
        /// mirrored as in the grid (<see cref="CartGrid.Place"/>'s turn: the same flat models as the cart and the pack).
        /// </summary>
        public static (Vector3 position, Quaternion rotation, Vector3 scale) Place(InventoryEntry e)
        {
            var size = ItemCatalog.Size(ItemCatalog.RotatedCells(e.Shape, e.Rot));
            var centre = new Vector3((e.X + size.x / 2f) * CartGrid.Cell, 0f, -(e.Y + size.y / 2f) * CartGrid.Cell);
            var (_, turn, scale) = CartGrid.Place(e);
            return (centre, turn, scale);
        }

        /// <summary>The board's length and depth the grid takes, metres.</summary>
        public static Vector2 GridSize => new(Columns * CartGrid.Cell, Rows * CartGrid.Cell);
    }
}
