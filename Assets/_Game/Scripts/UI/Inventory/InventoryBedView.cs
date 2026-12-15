using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The inventory and the car's bed: with the inventory open (or a drag) near the car the bed's grid shows on its floor
    /// (so it reads as a place to put things at first sight — play of P48c), and a thing of the backpack or the bed dragged there
    /// (<see cref="BedBoard"/>) goes onto exactly the cells under the cursor (<see cref="InventoryCarBed.RequestCargo"/>,
    /// <see cref="InventoryCarBed.RequestCargoMove"/>) — lit green where it fits, red where not (play of P48b, 2026-12-06).
    /// </summary>
    public sealed class InventoryBedView
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static Cargo RunCargo => Run.Cargo;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;

        readonly InventoryUI m_Ui;

        internal InventoryBedView(InventoryUI owner)
        {
            m_Ui = owner;
        }

        BedBoard m_BedFor;

        internal static BedBoard BedGrid => TheCar != null ? TheCar.Board : null;

        /// <summary>The bed's grid is a place to drop on: shown (<see cref="SurfacesShown"/>), a thing of the backpack or the bed dragged.</summary>
        bool BedOpen(PlayerController me) => BedGrid != null && m_Ui.Source is InventoryUI.DragSource.Inventory or InventoryUI.DragSource.Cargo && m_Ui.ShelfView.SurfacesShown(me);

        /// <summary>The cell of the bed's grid under the cursor (a cell of the bed, not its closed corner).</summary>
        internal InventoryUI.Target BedTarget(PlayerController me, out Vector2Int cell)
        {
            cell = default;
            return BedOpen(me) && InventoryUI.CellIn(BedGrid.Grid, me.Camera, m_Ui.MouseScreen, out cell) && Cargo.Open(cell.x, cell.y) ? InventoryUI.Target.Bed : InventoryUI.Target.None;
        }

        internal void DropOnBed(PlayerInventory inv, byte x, byte y, byte rot)
        {
            if (!InRun) return;
            var cargo = RunCargo;
            bool placed = true;
            if (m_Ui.Source == InventoryUI.DragSource.Inventory && cargo.CanPlace((byte)m_Ui.DragShape, rot, x, y)) inv.CarBed.RequestCargo(m_Ui.DragIndex, x, y, rot);
            else if (m_Ui.Source == InventoryUI.DragSource.Cargo && cargo.CanPlace((byte)m_Ui.DragShape, rot, x, y, cargo.IndexOf(m_Ui.DragCargo))) inv.CarBed.RequestCargoMove(m_Ui.DragCargo, x, y, rot);
            else placed = false;
            if (placed && TheCar != null && TheCar.Bed != null) Sfx.At(Sfx.Bank?.Drop, TheCar.Bed.position, 0.8f, Sfx.Group.Items);
        }

        /// <summary>The bed's grid shown while it is a place to drop on (its cells brighter than the floor).</summary>
        internal void DrawBed(PlayerController me)
        {
            var board = BedGrid;
            if (!ReferenceEquals(board, m_BedFor)) // (not Unity's ==: a destroyed car's board must drop its pool)
            {
                m_BedFor = board;
                m_Ui.BedHighlightPool = board != null ? new UiPool<Image>(m_Ui.HighlightPrefab, board.Highlights) : null;
            }
            if (board != null) board.Show(m_Ui.ShelfView.SurfacesShown(me)); // with the inventory open, not only in a drag: it reads as a place to put things
        }

        internal void HighlightBed(Vector2Int target, int rot)
        {
            var board = BedGrid;
            if (m_Ui.BedHighlightPool == null || board == null || !InRun) return;
            int ignore = m_Ui.Source == InventoryUI.DragSource.Cargo ? RunCargo.IndexOf(m_Ui.DragCargo) : -1;
            bool ok = RunCargo.CanPlace((byte)m_Ui.DragShape, (byte)rot, target.x, target.y, ignore);
            foreach (var cc in ItemCatalog.RotatedCells(m_Ui.DragShape, rot))
            {
                int cx = target.x + cc.x, cy = target.y + cc.y;
                if (!Cargo.Open(cx, cy)) continue; // (off the bed or on Linus: no cell to light)
                var h = m_Ui.BedHighlightPool.Next();
                h.gameObject.layer = board.gameObject.layer;
                h.rectTransform.anchoredPosition = new Vector2(cx * InventoryUI.Cell + 1, -(cy * InventoryUI.Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.55f) : UiPalette.Stamp.A(0.5f);
            }
        }

        /// <summary>The world grid under the cursor (the bed's, or the shelf <see cref="OverShelf"/>'s), null over anything else.</summary>
        RectTransform WorldGrid(InventoryUI.Target over)
        {
            if (over == InventoryUI.Target.Bed) return BedGrid != null ? BedGrid.Grid : null;
            if (over == InventoryUI.Target.Shelf && m_Ui.OverShelf >= 0 && m_Ui.ShelfFor[m_Ui.OverShelf] != null) return m_Ui.ShelfFor[m_Ui.OverShelf].Grid;
            return null;
        }

        /// <summary>How a step along a world grid's columns and a step down its rows look on screen at a cell (y up).</summary>
        static void Steps(Camera cam, RectTransform grid, Vector2Int cell, out Vector2 col, out Vector2 row)
        {
            Vector2 At(float x, float y) => cam.WorldToScreenPoint(grid.TransformPoint(new Vector3(x * InventoryUI.Cell, -y * InventoryUI.Cell, 0f)));
            var o = At(cell.x + 0.5f, cell.y + 0.5f);
            col = At(cell.x + 1.5f, cell.y + 0.5f) - o;
            row = At(cell.x + 0.5f, cell.y + 1.5f) - o;
        }

        /// <summary>The dragged thing over a world grid: its turn there and its cell under the hand, as it is seen from here.</summary>
        internal int InWorldGrid(PlayerController me, InventoryUI.Target over, Vector2Int cell, out Vector2Int grab)
        {
            grab = m_Ui.GrabCell;
            var grid = WorldGrid(over);
            if (grid == null || me == null) return m_Ui.DragRot;
            Steps(me.Camera, grid, cell, out var col, out var row);
            return GridView.ToGrid(m_Ui.DragShape, m_Ui.DragRot, col, row, m_Ui.GrabCell, out grab);
        }

        /// <summary>A thing picked up off a world grid: its turn and its cell under the hand taken into the screen's (as it is seen lying there).</summary>
        internal void GridToScreen(RectTransform grid, Vector2Int at)
        {
            if (InventoryUI.Me == null || grid == null) return;
            Steps(InventoryUI.Me.Camera, grid, at, out var col, out var row);
            m_Ui.DragRot = GridView.ToScreen(m_Ui.DragShape, m_Ui.DragRot, col, row, m_Ui.GrabCell, out m_Ui.GrabCell);
        }

        internal void HideBed()
        {
            var board = BedGrid;
            if (board != null) board.Show(false);
        }
    }
}
