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
    /// Inventory grid at the bottom of the screen (prefab UI/Inventory) and the drag-and-drop of loot.
    /// <list type="bullet">
    /// <item>Hold the left mouse button on an item in the world and drag it into the backpack: the camera stays put
    /// until the button is released (a click without dragging puts it into the first free spot).</item>
    /// <item>Hold Tab: the cursor appears; drag items between the backpack, the world, and at the hatch — the team
    /// stash grid hanging above it (<see cref="StashBoard"/>) and its "sell" area. R rotates the dragged item.</item>
    /// </list>
    /// Works on the local player's <see cref="PlayerInventory"/>; the server validates every request.
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IItemSpawner Items => Run.Items;
        static Cargo RunCargo => Run.Cargo;
        static GameSewer Sewer => Run.Sewer;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Car TheCar => Car.Active;
        static StashBoard TheStashBoard => StashBoard.Instance;

        InventoryBedView m_BedView;
        InventoryBenchView m_BenchView;
        InventoryShelfView m_ShelfView;
        InventoryGridView m_GridView;
        InventoryDrops m_Drops;
        /// <summary>The car's bed as a surface to drop on.</summary>
        internal InventoryBedView BedView => m_BedView ??= new InventoryBedView(this);
        /// <summary>The grids and things drawn each frame.</summary>
        internal InventoryGridView GridView => m_GridView ??= new InventoryGridView(this);
        /// <summary>Where a dragged thing lands.</summary>
        internal InventoryDrops Drops => m_Drops ??= new InventoryDrops(this);
        /// <summary>The car's workbench panel.</summary>
        internal InventoryBenchView BenchView => m_BenchView ??= new InventoryBenchView(this);
        /// <summary>The one-thing slots: the hand, the quick slots, the body's slots.</summary>
        internal InventorySlotsView SlotsView => m_SlotsView ??= new InventorySlotsView(this);
        InventorySlotsView m_SlotsView;
        /// <summary>The trunk's shelves as surfaces to drop on.</summary>
        internal InventoryShelfView ShelfView => m_ShelfView ??= new InventoryShelfView(this);

        public static InventoryUI Instance { get; private set; }

        public const float Cell = 32f;
        public const float CompactScale = 0.55f;
        /// <summary>Mouse travel (pixels) below which a world drag counts as a click.</summary>
        internal const float ClickTravel = 12f;
        /// <summary>Aim assist: an item this close to the crosshair ray (meters) counts as aimed at.</summary>
        const float AimAssist = 0.12f;

        [Header("Layout")]
        [SerializeField] internal RectTransform Canvas;
        [SerializeField] internal RectTransform Panel;
        [SerializeField] internal Image GridBackground;
        [SerializeField] internal GameObject Header;
        [SerializeField] internal Image HeaderBackground;
        [SerializeField] internal Text ValueLabel;
        public RectTransform Grid;
        [Tooltip("Pre-built cell backgrounds, one per InventoryLayout cell.")]
        [SerializeField] internal Image[] Cells;

        [Header("Dynamic elements")]
        [SerializeField] internal RectTransform ItemLayer;
        [SerializeField] internal RectTransform HighlightLayer;
        [SerializeField] internal RectTransform Ghost;
        [SerializeField] internal InventoryBlockView BlockPrefab;
        [SerializeField] internal Image HighlightPrefab;
        [SerializeField] internal Text Tooltip;

        [Header("Belt bag")]
        [Tooltip("The belt bag's 4 x 4 grid left of the backpack (shown while one is worn): its cells' columns start at BeltUi in the grid's cells.")]
        [SerializeField] internal GameObject BeltPanel;
        [SerializeField] internal RectTransform BeltGrid;
        [SerializeField] internal Image[] BeltCells;
        /// <summary>The belt's first column in the backpack grid's cell space (left of it, a cell apart).</summary>
        public const int BeltUi = -(Backpack.BeltSize + 1);

        /// <summary>Where an inventory column is drawn in the grid's cells: the belt's columns left of the backpack.</summary>
        internal static int UiColumn(int x) => x >= Backpack.BeltX0 && x < Backpack.BeltX0 + Backpack.BeltSize ? x - Backpack.BeltX0 + BeltUi : x;

        [Header("Slots")]
        [Tooltip("The one-thing slots: the hand, the quick slots above the backpack, the body's head, belt and feet (ItemSlot).")]
        [SerializeField] internal ItemSlot[] Slots = new ItemSlot[0];
        [Tooltip("The body panel (the blueprint with its head, belt and feet slots): shown while the inventory is open.")]
        [SerializeField] internal CanvasGroup BodyPanel;
        [Tooltip("The warning marks on the blueprint's legs and chest: hurt legs, hurt lungs (Trauma).")]
        [SerializeField] internal Image LegsMark, LungsMark;

        internal enum DragSource { None, Inventory, World, Stash, Cargo, Bench, Shelf, Robot }
        internal enum Target { None, Backpack, Stash, Sell, Slot, Belt, Bench, Combine, Info, Shelf, Bed, Body }

        /// <summary>The slot <see cref="MouseTarget"/> found under the cursor (its place code: Backpack.HandX, QuickX0 + n…).</summary>
        internal byte OverSlot;

        internal DragSource Source;
        internal int DragIndex = -1;
        internal WorldItem m_DragWorld;
        internal InventoryEntry m_DragStashed;
        internal int DragShape, DragColor, DragRot;
        internal float m_DragTravel;
        internal Vector2Int GrabCell;
        WorldItem m_Hover, m_Highlighted;
        Vehicles.CargoPiece m_HoverCargo;
        /// <summary>A worker whose bed's thing is under the crosshair / cursor (it lies there like on a shelf), and the one dragged from.</summary>
        internal Enemies.RobotController m_HoverRobot, m_DragRobot;
        internal Vehicles.CargoItem DragCargo;
        internal float FullUntil = -1f;
        internal string TooltipText;
        internal float m_Expand; // 0 = compact (just carrying), 1 = hands mode (Tab / dragging)
        internal UiPool<InventoryBlockView> m_Items, m_GhostBlocks, m_StashItems;
        internal UiPool<Image> m_Highlights, m_StashHighlights;
        internal UiPool<Image> m_Icons, m_GhostIcons, m_StashIcons; // pictures of real items over their cells (ItemVisuals.Icons)
        internal float m_FullChargeUntil = -1f;

        /// <summary>World item under the crosshair / cursor (in reach), null if none.</summary>
        public WorldItem Hover => m_Hover;

        internal static PlayerController Me => LocalPlayer;
        internal static StashBoard Board => TheStashBoard;
        /// <summary>The stash of the hatch the local player is at (the entry's or the exit's), null elsewhere.</summary>
        internal static TeamStash Stash => InRun && LocalPlayer != null
            ? Sewer.StashAt(LocalPlayer.transform.position) : null;

        void Awake()
        {
            Instance = this;
            m_Items = new UiPool<InventoryBlockView>(BlockPrefab, ItemLayer);
            m_GhostBlocks = new UiPool<InventoryBlockView>(BlockPrefab, Ghost);
            m_Highlights = new UiPool<Image>(HighlightPrefab, HighlightLayer);
            m_Icons = new UiPool<Image>(HighlightPrefab, ItemLayer);
            m_GhostIcons = new UiPool<Image>(HighlightPrefab, Ghost);
            SlotsView.Awake();
            BenchView.AwakeBench();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PlayerController.HoldCursor = false;
        }

        // ------------------------------------------------------------------ input

        internal Vector2 MouseScreen => Controls.PointerPosition;

        internal static bool CellIn(RectTransform grid, Camera cam, Vector2 screen, out Vector2Int cell)
        {
            bool hit = RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screen, cam, out var local);
            cell = new Vector2Int(Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(-local.y / Cell));
            return hit && grid.rect.Contains(local);
        }

        bool MouseCell(out Vector2Int cell) => CellIn(Grid, null, MouseScreen, out cell);

        internal bool StashActive(PlayerController me)
        {
            return Board != null && InRun && !DevFlags.HideStashBoard && View.CanTradeAt(me.transform.position);
        }

        /// <summary>What the cursor is over: the backpack grid, the stash grid, the sell area or nothing.</summary>
        internal Target MouseTarget(PlayerController me, out Vector2Int cell)
        {
            if (MouseCell(out cell)) return Target.Backpack;
            if (BeltPanel != null && BeltPanel.activeSelf && CellIn(BeltGrid, null, MouseScreen, out cell))
            {
                cell = new Vector2Int(cell.x + Backpack.BeltX0, cell.y); // the inventory's columns
                return Target.Belt;
            }
            if (SlotsView.Under(MouseScreen, out OverSlot)) return Target.Slot;
            // the body panel's plate round its slots: a thing let go there stays where it was (not thrown on the floor)
            if (BodyPanel != null && m_Expand > 0.5f && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)BodyPanel.transform, MouseScreen, null)) return Target.Body;
            var bench = BenchView.BenchTarget(me, out var benchCell);
            if (bench != Target.None) { cell = benchCell; return bench; }
            var shelfOver = ShelfView.ShelfTarget(me, out var shelfCell);
            if (shelfOver != Target.None) { cell = shelfCell; return shelfOver; }
            var bedOver = BedView.BedTarget(me, out var bedCell);
            if (bedOver != Target.None) { cell = bedCell; return bedOver; }
            if (!StashActive(me) || !Board.Visible) return Target.None;
            if (CellIn(Board.Grid, me.Camera, MouseScreen, out cell)) return Target.Stash;
            if (Board.SellZone.gameObject.activeInHierarchy && RectTransformUtility.ScreenPointToLocalPointInRectangle(Board.SellZone, MouseScreen, me.Camera, out var local) &&
                Board.SellZone.rect.Contains(local)) return Target.Sell;
            return Target.None;
        }

        internal Vector2 MouseCanvas
        {
            get
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(Canvas, MouseScreen, null, out var local);
                return local + Canvas.rect.size * Canvas.pivot; // bottom-left origin
            }
        }

        void Update()
        {
            var me = Me;
            if (me != null && me.Choosing) me = null; // the start screen: no backpack, no hand
            bool atTerminal = me != null && me.UsingTerminal != null; // its screen fills the view (the map terminal's sheet sat under the backpack)
            Ui.Show(Panel, me != null && !atTerminal);
            TooltipText = null;
            if (me == null || !Controls.HasPointer || atTerminal)
            {
                CancelDrag();
                m_Hover = null; m_HoverCargo = null; m_HoverShelf = -1;
                GridView.HideDynamic();
                if (Board != null) Board.Show(false);
                return;
            }
            if (me.Watching != null && me.Watching.TryGetComponent<PlayerInventory>(out var watched))
            {
                // knocked out, watching a teammate: their backpack, to look at only
                CancelDrag();
                m_Hover = null; m_HoverCargo = null; m_HoverShelf = -1;
                if (Board != null) Board.Show(false);
                GridView.Draw(me, watched);
                return;
            }
            var inv = me.GetComponent<PlayerInventory>();
            UpdateBoard(me);
            HandleInput(me, inv);
            GridView.Draw(me, inv);
        }

        void UpdateBoard(PlayerController me)
        {
            if (Board == null) return;
            bool on = StashActive(me), was = Board.Visible;
            Board.Show(on);
            if (!on) return;
            Board.Fit(Stash.Columns, Stash.Rows); // (the storage robot's box grows with its backpack)
            // the entry hatch is the tank's filler: its board has a zone that burns what is dropped on it; the exit's has none
            bool burn = Sewer.CanBurnStashAt(me.transform.position, Stash); // (the storage robot's crate: no fire)
            Board.SetSell(burn);
            // Turns towards the viewer while the camera moves freely; stays still under the cursor.
            if (!me.CursorMode || !was)
            {
                if (me.InHatch) Board.PlaceInFront(me.Camera.transform);
                else if (View.TradePosition is Vector3 at) Board.Place(at, me.Camera.transform.position);
            }
            if (m_StashItems == null)
            {
                m_StashItems = new UiPool<InventoryBlockView>(BlockPrefab, Board.ItemLayer);
                m_StashHighlights = new UiPool<Image>(HighlightPrefab, Board.HighlightLayer);
                m_StashIcons = new UiPool<Image>(HighlightPrefab, Board.ItemLayer);
            }
        }

        void HandleInput(PlayerController me, PlayerInventory inv)
        {
            if (me.Downed || GameMenu.IsOpen || me.UsingTerminal != null) { CancelDrag(); m_Hover = null; m_HoverCargo = null; m_HoverShelf = -1; return; } // at a terminal the camera is far away
            if (Controls.Pressed(GameAction.StashAll)) Drops.StashAll(me, inv);

            if (!me.CursorMode && !PlayerController.HoldCursor)
            {
                CancelDrag();
                var look = new Ray(me.Camera.transform.position, me.Camera.transform.forward);
                m_Hover = RaycastWorldItem(me, look);
                // (the shelf first: its thing is looked at exactly, the bed's under it only passed near)
                m_HoverShelf = m_Hover == null ? InventoryShelfView.ShelvedUnder(me, look, out m_HoverShelved, out m_HoverShelfCell) : -1;
                m_HoverCargo = m_Hover == null && m_HoverShelf < 0 ? RaycastCargo(me, look) : null;
                m_HoverRobot = m_Hover == null && m_HoverCargo == null && m_HoverShelf < 0 ? RaycastRobotCargo(me, look) : null;
                // "backpack full" is about the thing one tried to take: looking away from anything to take, it goes
                // (it stayed its 1.5 s, and clicking again kept it up — play of P46, 2026-12-05)
                if (m_Hover == null && m_HoverCargo == null && m_HoverShelf < 0 && m_HoverRobot == null) FullUntil = -1f;
                // Grab it: the camera freezes and the cursor appears until the button is released.
                if (m_Hover != null && Controls.ClickPressed)
                {
                    BeginWorldDrag(m_Hover);
                    PlayerController.HoldCursor = true;
                }
                else if (m_HoverCargo != null && Controls.ClickPressed)
                {
                    BeginCargoDrag(m_HoverCargo);
                    PlayerController.HoldCursor = true;
                }
                else if (m_HoverShelf >= 0 && Controls.ClickPressed)
                {
                    BeginShelvedDrag(m_HoverShelf, m_HoverShelved, m_HoverShelfCell);
                    PlayerController.HoldCursor = true;
                }
                else if (m_HoverRobot != null && Controls.ClickPressed)
                {
                    BeginRobotDrag(m_HoverRobot);
                    PlayerController.HoldCursor = true;
                }
                return;
            }

            var mouseRay = me.Camera.ScreenPointToRay(MouseScreen);
            var over = MouseTarget(me, out var cell);
            m_Hover = over != Target.None ? null : RaycastWorldItem(me, mouseRay);
            m_HoverCargo = over != Target.None || m_Hover != null ? null : RaycastCargo(me, mouseRay);
            m_HoverShelf = -1;
            m_HoverRobot = over != Target.None || m_Hover != null || m_HoverCargo != null ? null : RaycastRobotCargo(me, mouseRay);

            if (Source == DragSource.None)
            {
                BeginDrag(over, cell, inv);
                return;
            }

            if (Source == DragSource.World && (m_DragWorld == null || !m_DragWorld.isActiveAndEnabled)) { CancelDrag(); return; }
            if (Source == DragSource.Stash && (Stash == null || Stash.IndexOf(m_DragStashed) < 0)) { CancelDrag(); return; }
            if (Source == DragSource.Cargo && !InBed(DragCargo)) { CancelDrag(); return; }
            if (Source == DragSource.Robot && (m_DragRobot == null || !m_DragRobot.GivesCargo)) { CancelDrag(); return; }
            if (Source == DragSource.Bench && (InventoryBenchView.BenchStash == null || InventoryBenchView.BenchStash.IndexOf(DragBenched) < 0)) { CancelDrag(); return; }
            if (Source == DragSource.Shelf && !ShelfView.ShelvedStillThere(me)) { CancelDrag(); return; }

            m_DragTravel += Controls.PointerDelta.magnitude;
            if (Controls.Pressed(GameAction.Rotate))
            {
                DragRot = ItemCatalog.Turned(DragRot);
                GrabCell = Vector2Int.zero;
            }
            if (Controls.Pressed(GameAction.Mirror))
            {
                DragRot = ItemCatalog.Mirrored(DragRot);
                GrabCell = Vector2Int.zero;
            }
            if (!Controls.ClickHeld) // released (or the press was lost)
            {
                Drops.Drop(me, inv, over, cell - GrabCell, mouseRay, cell);
                CancelDrag();
            }
        }

        void BeginDrag(Target over, Vector2Int cell, PlayerInventory inv)
        {
            bool press = Controls.ClickPressed;
            if (over is Target.Backpack or Target.Belt)
            {
                int idx = inv.Backpack.IndexAt(cell);
                // an empty belt: the bag itself is taken off (into the backpack, the stash, the hopper's fire)
                if (idx < 0 && over == Target.Belt && inv.Backpack.BeltCount() == 0) idx = inv.Backpack.WornIndex();
                if (idx < 0) return;
                var e = inv.Items[idx];
                TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
                if (!press || PlayerInventory.Frozen) return; // (in the camp the picks stay where the stands put them)
                Source = DragSource.Inventory;
                DragIndex = idx;
                StartShape(e, cell);
            }
            else if (over == Target.Stash && Stash != null)
            {
                int idx = Stash.IndexAt(cell);
                if (idx < 0) return;
                var e = Stash.Items[idx];
                TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
                if (!press) return;
                Source = DragSource.Stash;
                m_DragStashed = e;
                StartShape(e, cell);
            }
            else if (over == Target.Slot)
            {
                int idx = inv.Backpack.IndexIn(OverSlot);
                if (idx < 0) return;
                var e = inv.Items[idx];
                TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
                if (!press || PlayerInventory.Frozen || inv.Backpack.Locked(idx)) return; // (the belt bag stays on while its belt holds things)
                Source = DragSource.Inventory;
                DragIndex = idx;
                DragShape = e.Shape; DragColor = e.Color; DragRot = 0;
                GrabCell = Vector2Int.zero;
                m_DragTravel = 0f;
            }
            else if (over is Target.Bench or Target.Combine or Target.Info)
            {
                BenchView.BeginBenchDrag(over, cell, inv, press);
            }
            else if (over == Target.Shelf)
            {
                ShelfView.BeginShelfDrag(OverShelf, cell, press);
            }
            else if (over == Target.Sell)
            {
                TooltipText = null;
            }
            else if (m_Hover != null)
            {
                TooltipText = ItemCatalog.Describe(m_Hover.Shape, m_Hover.Color);
                if (press) BeginWorldDrag(m_Hover);
            }
            else if (m_HoverCargo != null)
            {
                TooltipText = ItemCatalog.Describe(m_HoverCargo.Item.Shape, m_HoverCargo.Item.Color);
                if (press) BeginCargoDrag(m_HoverCargo);
            }
            else if (m_HoverRobot != null)
            {
                var (shape, color) = Enemies.Detector.DecodeCargo(m_HoverRobot.Cargo);
                TooltipText = ItemCatalog.Describe(shape, color);
                if (press) BeginRobotDrag(m_HoverRobot);
            }
        }

        internal void StartShape(InventoryEntry e, Vector2Int cell)
        {
            DragShape = e.Shape; DragColor = e.Color; DragRot = e.Rot;
            GrabCell = Backpack.Worn(e) ? Vector2Int.zero : cell - new Vector2Int(e.X, e.Y);
            m_DragTravel = 0f;
        }

        /// <summary>A clicked thing of Linus's pack, the bed or a shelf: into the backpack's first free spot (or "full").</summary>
        internal void ClickToBackpack(PlayerInventory inv)
        {
            if (!inv.Backpack.FindSpot(DragShape, out var x, out var y, out var r)) { FullUntil = Time.time + 1.5f; return; }
            if (Source == DragSource.Stash) inv.Stash.RequestUnstash(m_DragStashed, x, y, r);
            else if (Source == DragSource.Cargo) inv.CarBed.RequestTakeCargo(DragCargo, x, y, r);
            else if (Source == DragSource.Shelf) inv.Bench.RequestUnshelf(DragShelf, DragShelved, x, y, r);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
        }

        /// <summary>A thing lying on a shelf grabbed under the crosshair (the camera free): held by the cell under it.</summary>
        void BeginShelvedDrag(int shelf, InventoryEntry e, Vector2Int cell)
        {
            Source = DragSource.Shelf;
            DragShelved = e;
            DragShelf = shelf;
            StartShape(e, cell);
            if (ShelfFor[shelf] != null) BedView.GridToScreen(ShelfFor[shelf].Grid, new Vector2Int(e.X, e.Y)); // (drawn as it is seen lying there)
        }

        void BeginWorldDrag(WorldItem item)
        {
            Source = DragSource.World;
            m_DragWorld = item;
            DragShape = item.Shape; DragColor = item.Color; DragRot = 0;
            GrabCell = Vector2Int.zero;
            m_DragTravel = 0f;
        }

        void BeginCargoDrag(Vehicles.CargoPiece piece)
        {
            Source = DragSource.Cargo;
            DragCargo = piece.Item;
            DragShape = piece.Item.Shape; DragColor = piece.Item.Color; DragRot = piece.Item.Rot; // (as it lies in the bed)
            GrabCell = Vector2Int.zero;
            m_DragTravel = 0f;
            // held by the cell under the cursor, as in the backpack (so a move keeps it under the hand)
            var board = InventoryBedView.BedGrid;
            if (board == null || Me == null) return;
            var origin = new Vector2Int(piece.Item.X, piece.Item.Y);
            if (CellIn(board.Grid, Me.Camera, MouseScreen, out var c))
            {
                var grab = c - origin;
                foreach (var cc in piece.Item.Cells)
                    if (cc == grab) { GrabCell = grab; break; }
            }
            BedView.GridToScreen(board.Grid, origin); // (drawn under the cursor as it is seen lying there)
        }

        void BeginRobotDrag(Enemies.RobotController robot)
        {
            var (shape, color) = Enemies.Detector.DecodeCargo(robot.Cargo);
            Source = DragSource.Robot;
            m_DragRobot = robot;
            DragShape = shape; DragColor = color; DragRot = 0;
            GrabCell = Vector2Int.zero;
            m_DragTravel = 0f;
        }

        /// <summary>A worker's bed's thing nearest to the ray (within the hands' reach and a small aim radius), or null.</summary>
        static Enemies.RobotController RaycastRobotCargo(PlayerController me, Ray ray)
        {
            const float aim = 0.22f;
            Enemies.RobotController best = null;
            float bestMiss = float.MaxValue;
            foreach (var robot in Enemies.RobotController.Robots)
            {
                if (robot == null || !robot.GivesCargo) continue;
                var v = robot.CargoPoint - ray.origin;
                float along = Vector3.Dot(v, ray.direction);
                if (along <= 0f || along > PlayerInventory.ReachDistance + 0.5f) continue;
                float miss = (v - ray.direction * along).magnitude;
                if (miss < aim && miss < bestMiss) { best = robot; bestMiss = miss; }
            }
            return best;
        }

        static bool InBed(Vehicles.CargoItem item)
        {
            if (!InRun) return false;
            foreach (var c in RunCargo.Items) if (c.Equals(item)) return true;
            return false;
        }

        /// <summary>The thing in the car's bed nearest to the ray (within its aim radius and the hands' reach), or null.</summary>
        static Vehicles.CargoPiece RaycastCargo(PlayerController me, Ray ray)
        {
            var car = TheCar;
            if (car == null || (car.transform.position - me.transform.position).magnitude > InventoryCarBed.CarReach) return null;
            Vehicles.CargoPiece best = null;
            float bestMiss = float.MaxValue;
            foreach (var piece in car.Pieces)
            {
                if (piece == null || !piece.gameObject.activeInHierarchy) continue;
                var v = piece.Point - ray.origin;
                float along = Vector3.Dot(v, ray.direction);
                if (along <= 0f || along > piece.Reach + 0.8f) continue;
                float miss = (v - ray.direction * along).magnitude;
                if (miss < piece.AimRadius && miss < bestMiss) { best = piece; bestMiss = miss; }
            }
            return best;
        }

        void CancelDrag()
        {
            Source = DragSource.None;
            DragIndex = -1;
            m_DragWorld = null;
            m_DragRobot = null;
            PlayerController.HoldCursor = false;
        }

        static WorldItem RaycastWorldItem(PlayerController me, Ray ray)
        {
            var hits = Physics.RaycastAll(ray, PlayerInventory.ReachDistance, ~(1 << LevelMetrics.CeilingLayer), QueryTriggerInteraction.Collide);
            WorldItem best = null;
            float bestDist = float.MaxValue, wallDist = float.MaxValue;
            foreach (var h in hits)
            {
                var item = h.collider.GetComponentInParent<WorldItem>();
                if (item != null)
                {
                    if (h.distance < bestDist) { best = item; bestDist = h.distance; }
                }
                else if (!h.collider.isTrigger && h.collider.GetComponentInParent<PlayerController>() != me)
                {
                    wallDist = Mathf.Min(wallDist, h.distance);
                }
            }
            if (best != null && bestDist <= wallDist + 0.05f) return best;

            // A near miss: the item closest to the ray within a few centimetres (small things among the clutter on desks).
            const int mask = ~(1 << LevelMetrics.CeilingLayer);
            WorldItem near = null;
            float nearMiss = AimAssist;
            foreach (var item in WorldItem.All)
            {
                if (item.Taking || item.Collider == null) continue;
                var bounds = item.Collider.bounds;
                var v = bounds.center - ray.origin;
                float along = Vector3.Dot(v, ray.direction);
                if (along <= 0f || along > PlayerInventory.ReachDistance || along > wallDist + 0.3f) continue;
                float miss = (v - ray.direction * along).magnitude - bounds.extents.magnitude * 0.5f;
                if (miss >= nearMiss) continue;
                if (Physics.Linecast(ray.origin, bounds.center, out var block, mask, QueryTriggerInteraction.Ignore) &&
                    block.collider.GetComponentInParent<WorldItem>() != item && block.collider.GetComponentInParent<PlayerController>() != me)
                    continue;
                near = item;
                nearMiss = miss;
            }
            return near;
        }

        void LateUpdate()
        {
            var want = Source == DragSource.World ? m_DragWorld : m_Hover;
            if (want == m_Highlighted) return;
            if (m_Highlighted != null) m_Highlighted.SetHighlighted(false);
            m_Highlighted = want;
            if (m_Highlighted != null) m_Highlighted.SetHighlighted(true);
        }

        // ------------------------------------------------------------------ drawing

        static ItemVisuals s_Visuals;

        /// <summary>The backpack picture of a shape (the item prefab's visuals), null if it has none.</summary>
        internal static Sprite IconOf(int shape)
        {
            if (s_Visuals == null && InRun && Items.ItemPrefab != null)
                s_Visuals = Items.ItemPrefab.GetComponent<WorldItem>().Visuals;
            var icons = s_Visuals != null ? s_Visuals.Icons : null;
            return icons != null && shape < icons.Length ? icons[shape] : null;
        }

        internal UiPool<Image> BedHighlightPool;

        [Header("Workbench (the car's)")]
        [Tooltip("The bench's panel (shown while the local player has the car's bench open).")]
        [SerializeField] internal GameObject BenchPanel;

        [Tooltip("The bench's 4 x 4 grid (top-left pivot, cells like the backpack's).")]
        [SerializeField] internal RectTransform BenchGrid;

        [SerializeField] internal Image[] BenchCells;

        [SerializeField] internal RectTransform BenchItems, BenchHighlights;

        [Tooltip("«Combine»: a press makes what lies on the bench into its recipe's result (or one thing may break).")]
        [SerializeField] internal RectTransform CombineButton;

        [SerializeField] internal Image CombineBackground;

        [SerializeField] internal Text CombineLabel;

        [Tooltip("Over the button: the known result's picture (hidden when unknown) and its name / «result unknown».")]
        [SerializeField] internal Image ResultIcon;

        [SerializeField] internal Text ResultLabel;

        [Tooltip("The (i): hovering it shows the rules (InfoTip).")]
        [SerializeField] internal RectTransform InfoZone;

        [SerializeField] internal GameObject InfoTip;

        [Tooltip("The «?» a blueprint shows for the thing it makes while the team has not made it yet.")]
        [SerializeField] internal Sprite QuestionIcon;

        internal InventoryEntry DragBenched;

        internal readonly BedBoard[] ShelfFor = new BedBoard[CarShelves.Count];

        internal InventoryEntry DragShelved;

        internal int DragShelf = -1;

        /// <summary>The shelf whose cell <see cref="MouseTarget"/> found under the cursor (−1 none).</summary>
        internal int OverShelf = -1;

        /// <summary>The shelf and its thing under the crosshair (the camera free: a press grabs it, as a thing in the bed).</summary>
        int m_HoverShelf = -1;

        InventoryEntry m_HoverShelved;

        Vector2Int m_HoverShelfCell;

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
            s_Visuals = default;
        }
    }
}
