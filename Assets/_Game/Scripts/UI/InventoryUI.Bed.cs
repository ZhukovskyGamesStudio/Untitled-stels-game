using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The inventory and the car's bed: with the inventory open (or a drag) near the car the bed's grid shows on its floor
    /// (so it reads as a place to put things at first sight — play of P48c), and a thing of the backpack or the bed dragged there (<see cref="BedBoard"/>) and the thing goes onto exactly the cells under the cursor
    /// (<see cref="InventoryCarBed.RequestCargo"/>, <see cref="InventoryCarBed.RequestCargoMove"/>) — lit green where it
    /// fits, red where not (play of P48b, 2026-12-06).
    /// </summary>
    public partial class InventoryUI
    {
        UiPool<Image> m_BedHighlights;
        BedBoard m_BedFor;

        static BedBoard BedGrid => Car.Active != null ? Car.Active.Board : null;

        /// <summary>The bed's grid is a place to drop on: shown (<see cref="SurfacesShown"/>), a thing of the backpack or the bed dragged.</summary>
        bool BedOpen(PlayerController me) => BedGrid != null && m_Source is DragSource.Inventory or DragSource.Cargo && SurfacesShown(me);

        /// <summary>The cell of the bed's grid under the cursor (a cell of the bed, not Linus's place).</summary>
        Target BedTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            return BedOpen(me) && CellIn(BedGrid.Grid, me.Camera, MouseScreen, out cell) && Cargo.Open(cell.x, cell.y) ? Target.Bed : Target.None;
        }

        void DropOnBed(PlayerInventory inv, byte x, byte y, byte rot)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            var cargo = gm.Cargo;
            bool placed = true;
            if (m_Source == DragSource.Inventory && cargo.CanPlace((byte)m_DragShape, rot, x, y)) inv.CarBed.RequestCargo(m_DragIndex, x, y, rot);
            else if (m_Source == DragSource.Cargo && cargo.CanPlace((byte)m_DragShape, rot, x, y, cargo.IndexOf(m_DragCargo))) inv.CarBed.RequestCargoMove(m_DragCargo, x, y, rot);
            else placed = false;
            if (placed && Car.Active != null && Car.Active.Bed != null) Sfx.At(Sfx.Bank?.Drop, Car.Active.Bed.position, 0.8f, Sfx.Group.Items);
        }

        /// <summary>The bed's grid shown while it is a place to drop on (its cells brighter than the floor).</summary>
        void DrawBed(PlayerController me)
        {
            var board = BedGrid;
            if (!ReferenceEquals(board, m_BedFor)) // (not Unity's ==: a destroyed car's board must drop its pool)
            {
                m_BedFor = board;
                m_BedHighlights = board != null ? new UiPool<Image>(HighlightPrefab, board.Highlights) : null;
            }
            if (board != null) board.Show(SurfacesShown(me)); // with the inventory open, not only in a drag: it reads as a place to put things
        }

        void HighlightBed(Vector2Int target, int rot)
        {
            var board = BedGrid;
            var gm = GameManager.Instance;
            if (m_BedHighlights == null || board == null || gm == null) return;
            int ignore = m_Source == DragSource.Cargo ? gm.Cargo.IndexOf(m_DragCargo) : -1;
            bool ok = gm.Cargo.CanPlace((byte)m_DragShape, (byte)rot, target.x, target.y, ignore);
            foreach (var cc in ItemCatalog.RotatedCells(m_DragShape, rot))
            {
                int cx = target.x + cc.x, cy = target.y + cc.y;
                if (!Cargo.Open(cx, cy)) continue; // (off the bed or on Linus: no cell to light)
                var h = m_BedHighlights.Next();
                h.gameObject.layer = board.gameObject.layer;
                h.rectTransform.anchoredPosition = new Vector2(cx * Cell + 1, -(cy * Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.55f) : UiPalette.Stamp.A(0.5f);
            }
        }

        /// <summary>The world grid under the cursor (the bed's, or the shelf <see cref="m_OverShelf"/>'s), null over anything else.</summary>
        RectTransform WorldGrid(Target over)
        {
            if (over == Target.Bed) return BedGrid != null ? BedGrid.Grid : null;
            if (over == Target.Shelf && m_OverShelf >= 0 && m_ShelfFor[m_OverShelf] != null) return m_ShelfFor[m_OverShelf].Grid;
            return null;
        }

        /// <summary>How a step along a world grid's columns and a step down its rows look on screen at a cell (y up).</summary>
        static void Steps(Camera cam, RectTransform grid, Vector2Int cell, out Vector2 col, out Vector2 row)
        {
            Vector2 At(float x, float y) => cam.WorldToScreenPoint(grid.TransformPoint(new Vector3(x * Cell, -y * Cell, 0f)));
            var o = At(cell.x + 0.5f, cell.y + 0.5f);
            col = At(cell.x + 1.5f, cell.y + 0.5f) - o;
            row = At(cell.x + 0.5f, cell.y + 1.5f) - o;
        }

        /// <summary>The dragged thing over a world grid: its turn there and its cell under the hand, as it is seen from here.</summary>
        int InWorldGrid(PlayerController me, Target over, Vector2Int cell, out Vector2Int grab)
        {
            grab = m_GrabCell;
            var grid = WorldGrid(over);
            if (grid == null || me == null) return m_DragRot;
            Steps(me.Camera, grid, cell, out var col, out var row);
            return GridView.ToGrid(m_DragShape, m_DragRot, col, row, m_GrabCell, out grab);
        }

        /// <summary>A thing picked up off a world grid: its turn and its cell under the hand taken into the screen's (as it is seen lying there).</summary>
        void GridToScreen(RectTransform grid, Vector2Int at)
        {
            if (Me == null || grid == null) return;
            Steps(Me.Camera, grid, at, out var col, out var row);
            m_DragRot = GridView.ToScreen(m_DragShape, m_DragRot, col, row, m_GrabCell, out m_GrabCell);
        }

        void HideBed()
        {
            var board = BedGrid;
            if (board != null) board.Show(false);
        }
    }
}
