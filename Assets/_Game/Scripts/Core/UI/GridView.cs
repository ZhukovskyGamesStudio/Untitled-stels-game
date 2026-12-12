using Stealth.Items;
using UnityEngine;

namespace Stealth.UI
{
    /// <summary>
    /// A grid lying in the world (the car's bed, a shelf) as the player sees it (pure, unit tested): a dragged thing is
    /// drawn on screen the way it is turned in the backpack, and on a grid seen from the side, from behind or across it
    /// goes onto the cells that look the same from where the player stands — not onto the grid's own fixed turn (play of
    /// P48c, 2026-12-06: the flashlight stood upright under the cursor while its cells lay across the bed).
    /// The grid is given by how a step along its columns and a step down its rows look on screen (y up); each is taken
    /// to its nearest screen axis.
    /// </summary>
    public static class GridView
    {
        /// <summary>The nearest of the four screen axes (y up).</summary>
        static Vector2Int Snap(Vector2 v) =>
            Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? new Vector2Int(v.x >= 0f ? 1 : -1, 0) : new Vector2Int(0, v.y >= 0f ? 1 : -1);

        /// <summary>A grid cell as it shows on screen, in the backpack's cells (x right, y down).</summary>
        static Vector2Int OnScreen(Vector2Int cell, Vector2Int col, Vector2Int row)
        {
            var p = col * cell.x + row * cell.y; // (screen, y up)
            return new Vector2Int(p.x, -p.y);
        }

        /// <summary>Whether the grid's cells of a thing turned <paramref name="gridRot"/> look on screen exactly like its cells turned <paramref name="screenRot"/>, cell by cell.</summary>
        static bool Looks(int shape, int gridRot, int screenRot, Vector2Int col, Vector2Int row)
        {
            var grid = ItemCatalog.RotatedCells(shape, gridRot);
            var screen = ItemCatalog.RotatedCells(shape, screenRot);
            var seen = new Vector2Int[grid.Length];
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            for (int i = 0; i < grid.Length; i++)
            {
                seen[i] = OnScreen(grid[i], col, row);
                min = Vector2Int.Min(min, seen[i]);
            }
            for (int i = 0; i < grid.Length; i++)
                if (seen[i] - min != screen[i]) return false;
            return true;
        }

        /// <summary>Where a grid cell of a thing lying turned as <paramref name="grid"/> shows on screen, in its screen turn's cells (not only its own cells: the hand may hold an empty corner of an L).</summary>
        static Vector2Int Seen(Vector2Int[] grid, Vector2Int cell, Vector2Int col, Vector2Int row)
        {
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            foreach (var g in grid) min = Vector2Int.Min(min, OnScreen(g, col, row));
            return OnScreen(cell, col, row) - min;
        }

        /// <summary>The grid cell that shows on screen at <paramref name="screen"/> (<see cref="Seen"/> backwards; zero if none in the thing's box).</summary>
        static Vector2Int Unseen(Vector2Int[] grid, Vector2Int screen, Vector2Int col, Vector2Int row)
        {
            var size = ItemCatalog.Size(grid);
            for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                    if (Seen(grid, new Vector2Int(x, y), col, row) == screen) return new Vector2Int(x, y);
            return Vector2Int.zero;
        }

        /// <summary>Every turn a thing can have: four quarter turns, plain and mirrored.</summary>
        static int Turn(int i) => (i & 3) | (i >= 4 ? ItemCatalog.MirrorBit : 0);

        /// <summary>
        /// The turn on the grid of a thing seen on screen turned <paramref name="screenRot"/>, and the grid cell of the
        /// thing under the hand for its screen cell <paramref name="grab"/>.
        /// </summary>
        public static int ToGrid(int shape, int screenRot, Vector2 colStep, Vector2 rowStep, Vector2Int grab, out Vector2Int gridGrab)
        {
            var col = Snap(colStep);
            var row = Snap(rowStep);
            gridGrab = grab;
            if (col == row || col == -row) return screenRot; // (seen edge-on: no turn to tell)
            for (int i = 0; i < 8; i++)
            {
                int rot = Turn(i);
                if (!Looks(shape, rot, screenRot, col, row)) continue;
                gridGrab = Unseen(ItemCatalog.RotatedCells(shape, rot), grab, col, row);
                return rot;
            }
            return screenRot;
        }

        /// <summary>
        /// The turn on screen of a thing lying on the grid turned <paramref name="gridRot"/> (as it is seen), and the
        /// screen cell of the thing for its grid cell <paramref name="grab"/>.
        /// </summary>
        public static int ToScreen(int shape, int gridRot, Vector2 colStep, Vector2 rowStep, Vector2Int grab, out Vector2Int screenGrab)
        {
            var col = Snap(colStep);
            var row = Snap(rowStep);
            screenGrab = grab;
            if (col == row || col == -row) return gridRot;
            for (int i = 0; i < 8; i++)
            {
                int rot = Turn(i);
                if (!Looks(shape, gridRot, rot, col, row)) continue;
                screenGrab = Seen(ItemCatalog.RotatedCells(shape, gridRot), grab, col, row);
                return rot;
            }
            return gridRot;
        }
    }
}
