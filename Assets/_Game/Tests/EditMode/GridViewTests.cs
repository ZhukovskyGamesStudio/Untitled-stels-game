using NUnit.Framework;
using Stealth.Items;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A thing dragged over a grid lying in the world (the car's bed, a shelf) goes onto the cells that look on screen the
    /// way it is drawn under the cursor, from any side the player looks at the grid from (play of P48c).
    /// </summary>
    public class GridViewTests
    {
        /// <summary>How a step along the grid's columns and down its rows look on screen (y up), for the views tested.</summary>
        static readonly (Vector2 col, Vector2 row, string name)[] Views =
        {
            (new Vector2(1, 0), new Vector2(0, -1), "straight"),
            (new Vector2(0, 1), new Vector2(1, 0), "from the left"),
            (new Vector2(-1, 0), new Vector2(0, 1), "from behind"),
            (new Vector2(0, -1), new Vector2(-1, 0), "from the right"),
            (new Vector2(0.9f, 0.2f), new Vector2(0.3f, -0.6f), "a little askew"),
            (new Vector2(1, 0), new Vector2(0, 1), "mirrored"),
        };

        static Vector2Int Snap(Vector2 v) =>
            Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? new Vector2Int(v.x >= 0f ? 1 : -1, 0) : new Vector2Int(0, v.y >= 0f ? 1 : -1);

        /// <summary>The grid cells of a thing as they show on screen (backpack cells: x right, y down), normalized.</summary>
        static Vector2Int[] Seen(Vector2Int[] grid, Vector2 colStep, Vector2 rowStep)
        {
            var col = Snap(colStep);
            var row = Snap(rowStep);
            var seen = new Vector2Int[grid.Length];
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            for (int i = 0; i < grid.Length; i++)
            {
                var p = col * grid[i].x + row * grid[i].y;
                seen[i] = new Vector2Int(p.x, -p.y);
                min = Vector2Int.Min(min, seen[i]);
            }
            for (int i = 0; i < seen.Length; i++) seen[i] -= min;
            return seen;
        }

        [Test]
        public void ADraggedThingLiesOnTheCellsThatLookLikeItFromEverySide()
        {
            for (int shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
                foreach (var (col, row, name) in Views)
                    for (int rot = 0; rot < 8; rot++)
                    {
                        int screenRot = (rot & 3) | (rot >= 4 ? ItemCatalog.MirrorBit : 0);
                        var screen = ItemCatalog.RotatedCells(shape, screenRot);
                        var grab = screen[screen.Length - 1];
                        int gridRot = GridView.ToGrid(shape, screenRot, col, row, grab, out var gridGrab);
                        var grid = ItemCatalog.RotatedCells(shape, gridRot);
                        var seen = Seen(grid, col, row);
                        for (int i = 0; i < grid.Length; i++)
                        {
                            Assert.AreEqual(screen[i], seen[i], $"shape {shape} turned {screenRot} seen {name}: cell {i}");
                            if (screen[i] == grab)
                                Assert.AreEqual(grid[i], gridGrab, $"shape {shape} turned {screenRot} seen {name}: the hand's cell");
                        }
                    }
        }

        [Test]
        public void ALyingThingIsDrawnUnderTheCursorTheWayItIsSeenAndGoesBackTheSame()
        {
            for (int shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
                foreach (var (col, row, name) in Views)
                    for (int rot = 0; rot < 8; rot++)
                    {
                        int gridRot = (rot & 3) | (rot >= 4 ? ItemCatalog.MirrorBit : 0);
                        var grid = ItemCatalog.RotatedCells(shape, gridRot);
                        var grab = grid[0];
                        int screenRot = GridView.ToScreen(shape, gridRot, col, row, grab, out var screenGrab);
                        var screen = ItemCatalog.RotatedCells(shape, screenRot);
                        Assert.AreEqual(screen, Seen(grid, col, row), $"shape {shape} lying {gridRot} seen {name}");
                        Assert.AreEqual(screen[0], screenGrab, $"shape {shape} lying {gridRot} seen {name}: the hand's cell");

                        int back = GridView.ToGrid(shape, screenRot, col, row, screenGrab, out var backGrab);
                        Assert.AreEqual(Seen(grid, col, row), Seen(ItemCatalog.RotatedCells(shape, back), col, row),
                            $"shape {shape} lying {gridRot} seen {name}: put back as it was");
                        Assert.AreEqual(ItemCatalog.RotatedCells(shape, back)[0], backGrab,
                            $"shape {shape} lying {gridRot} seen {name}: the hand's cell put back");
                    }
        }

        /// <summary>The hand may hold an empty corner of an L or a T (after a turn mid-drag it holds the box's corner): it stays under the cursor.</summary>
        [Test]
        public void TheHandsCellStaysUnderTheCursorWhenItIsAnEmptyCorner()
        {
            for (int shape = 0; shape < ItemCatalog.Shapes.Length; shape++)
                foreach (var (col, row, name) in Views)
                    for (int rot = 0; rot < 8; rot++)
                    {
                        int screenRot = (rot & 3) | (rot >= 4 ? ItemCatalog.MirrorBit : 0);
                        var size = ItemCatalog.Size(ItemCatalog.RotatedCells(shape, screenRot));
                        for (int x = 0; x < size.x; x++)
                            for (int y = 0; y < size.y; y++)
                            {
                                var grab = new Vector2Int(x, y);
                                int gridRot = GridView.ToGrid(shape, screenRot, col, row, grab, out var gridGrab);
                                var grid = ItemCatalog.RotatedCells(shape, gridRot);
                                // the grab cell, seen from the player, is where the hand is
                                var all = new Vector2Int[grid.Length + 1];
                                grid.CopyTo(all, 0);
                                all[grid.Length] = gridGrab;
                                var seen = Seen(all, col, row);
                                var cells = Seen(grid, col, row);
                                var shift = cells[0] - seen[0]; // (the extra cell lies in the box: no new minimum)
                                Assert.AreEqual(Vector2Int.zero, shift, $"shape {shape} turned {screenRot} seen {name}: grab {grab} out of the box");
                                Assert.AreEqual(grab, seen[grid.Length], $"shape {shape} turned {screenRot} seen {name}: grab {grab}");

                                GridView.ToScreen(shape, gridRot, col, row, gridGrab, out var back);
                                Assert.AreEqual(grab, back, $"shape {shape} turned {screenRot} seen {name}: grab {grab} back on screen");
                            }
                    }
        }

        [Test]
        public void AnUprightBarOnScreenLiesAcrossABedSeenFromTheSide()
        {
            int bar = -1, turn = 0;
            for (int s = 0; s < ItemCatalog.Shapes.Length && bar < 0; s++)
                for (int r = 0; r < 2 && bar < 0; r++)
                {
                    var size = ItemCatalog.Size(ItemCatalog.RotatedCells(s, r));
                    if (size.x == 1 && size.y >= 3) { bar = s; turn = r; }
                }
            Assert.GreaterOrEqual(bar, 0, "no straight bar among the shapes");

            // The bed seen from its left side: its columns run up the screen, its rows to the right.
            int gridRot = GridView.ToGrid(bar, turn, new Vector2(0, 1), new Vector2(1, 0), Vector2Int.zero, out _);
            var size2 = ItemCatalog.Size(ItemCatalog.RotatedCells(bar, gridRot));
            Assert.AreEqual(1, size2.y, "upright on screen is one row of the bed");
            Assert.GreaterOrEqual(size2.x, 3, "and runs along its columns");
        }

        [Test]
        public void AGridSeenEdgeOnKeepsTheBackpacksTurn()
        {
            int rot = GridView.ToGrid(ItemCatalog.Flashlight, 1, new Vector2(1, 0), new Vector2(1, 0.1f), new Vector2Int(0, 1), out var grab);
            Assert.AreEqual(1, rot);
            Assert.AreEqual(new Vector2Int(0, 1), grab);
        }
    }
}
