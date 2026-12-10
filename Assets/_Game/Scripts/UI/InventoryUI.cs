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
        InventoryBedView m_BedView;
        InventoryBenchView m_BenchView;
        InventoryShelfView m_ShelfView;
        /// <summary>The car's bed as a surface to drop on.</summary>
        internal InventoryBedView BedView => m_BedView ??= new InventoryBedView(this);
        /// <summary>The car's workbench panel.</summary>
        internal InventoryBenchView BenchView => m_BenchView ??= new InventoryBenchView(this);
        /// <summary>The trunk's shelves as surfaces to drop on.</summary>
        internal InventoryShelfView ShelfView => m_ShelfView ??= new InventoryShelfView(this);

        public static InventoryUI Instance { get; private set; }

        public const float Cell = 32f;
        public const float CompactScale = 0.55f;
        /// <summary>Mouse travel (pixels) below which a world drag counts as a click.</summary>
        const float ClickTravel = 12f;
        /// <summary>Aim assist: an item this close to the crosshair ray (meters) counts as aimed at.</summary>
        const float AimAssist = 0.12f;

        [Header("Layout")]
        public RectTransform Canvas;
        public RectTransform Panel;
        public Image GridBackground;
        public GameObject Header;
        public Image HeaderBackground;
        public Text ValueLabel;
        public RectTransform Grid;
        [Tooltip("Pre-built cell backgrounds, one per InventoryLayout cell.")]
        public Image[] Cells;

        [Header("Dynamic elements")]
        public RectTransform ItemLayer;
        public RectTransform HighlightLayer;
        public RectTransform Ghost;
        public InventoryBlockView BlockPrefab;
        public Image HighlightPrefab;
        public Text Tooltip;

        [Header("Belt bag")]
        [Tooltip("The belt bag's 4 x 4 grid left of the backpack (shown while one is worn): its cells' columns start at BeltUi in the grid's cells.")]
        public GameObject BeltPanel;
        public RectTransform BeltGrid;
        public Image[] BeltCells;
        /// <summary>The belt's first column in the backpack grid's cell space (left of it, a cell apart).</summary>
        public const int BeltUi = -(Backpack.BeltSize + 1);

        /// <summary>Where an inventory column is drawn in the grid's cells: the belt's columns left of the backpack.</summary>
        static int UiColumn(int x) => x >= Backpack.BeltX0 && x < Backpack.BeltX0 + Backpack.BeltSize ? x - Backpack.BeltX0 + BeltUi : x;

        [Header("Hand slot")]
        [Tooltip("The hand slot next to the backpack: one item held (the flashlight, batteries), used with the hand key.")]
        public RectTransform HandSlot;
        public Image HandBackground;
        [Tooltip("Where the held item is drawn (top-left pivot, cells like the grid).")]
        public RectTransform HandItems;
        public Text HandLabel;

        internal enum DragSource { None, Inventory, World, Stash, Cargo, Bench, Shelf, Robot }
        internal enum Target { None, Backpack, Stash, Sell, Hand, Belt, Bench, Combine, Info, Shelf, Bed }

        internal DragSource Source;
        internal int DragIndex = -1;
        WorldItem m_DragWorld;
        InventoryEntry m_DragStashed;
        internal int DragShape, DragColor, DragRot;
        float m_DragTravel;
        internal Vector2Int GrabCell;
        WorldItem m_Hover, m_Highlighted;
        Vehicles.CargoPiece m_HoverCargo;
        /// <summary>A worker whose bed's thing is under the crosshair / cursor (it lies there like on a shelf), and the one dragged from.</summary>
        Enemies.RobotController m_HoverRobot, m_DragRobot;
        internal Vehicles.CargoItem DragCargo;
        internal float FullUntil = -1f;
        internal string TooltipText;
        float m_Expand; // 0 = compact (just carrying), 1 = hands mode (Tab / dragging)
        UiPool<InventoryBlockView> m_Items, m_GhostBlocks, m_StashItems;
        UiPool<Image> m_Highlights, m_StashHighlights;
        UiPool<Image> m_Icons, m_GhostIcons, m_StashIcons; // pictures of real items over their cells (ItemVisuals.Icons)
        UiPool<InventoryBlockView> m_HandBlocks;
        Color m_HandColor; // the hand slot's own colour
        UiPool<Image> m_HandIcons;
        float m_FullChargeUntil = -1f;

        /// <summary>World item under the crosshair / cursor (in reach), null if none.</summary>
        public WorldItem Hover => m_Hover;

        internal static PlayerController Me => PlayerController.Local;
        static StashBoard Board => StashBoard.Instance;
        /// <summary>The stash of the hatch the local player is at (the entry's or the exit's), null elsewhere.</summary>
        static TeamStash Stash => GameManager.Instance != null && PlayerController.Local != null
            ? GameManager.Instance.Sewer.StashAt(PlayerController.Local.transform.position) : null;

        void Awake()
        {
            Instance = this;
            m_Items = new UiPool<InventoryBlockView>(BlockPrefab, ItemLayer);
            m_GhostBlocks = new UiPool<InventoryBlockView>(BlockPrefab, Ghost);
            m_Highlights = new UiPool<Image>(HighlightPrefab, HighlightLayer);
            m_Icons = new UiPool<Image>(HighlightPrefab, ItemLayer);
            m_GhostIcons = new UiPool<Image>(HighlightPrefab, Ghost);
            if (HandItems != null)
            {
                m_HandBlocks = new UiPool<InventoryBlockView>(BlockPrefab, HandItems);
                m_HandIcons = new UiPool<Image>(HighlightPrefab, HandItems);
            }
            BenchView.AwakeBench();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PlayerController.HoldCursor = false;
        }

        // ------------------------------------------------------------------ input

        internal Vector2 MouseScreen => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        internal static bool CellIn(RectTransform grid, Camera cam, Vector2 screen, out Vector2Int cell)
        {
            bool hit = RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screen, cam, out var local);
            cell = new Vector2Int(Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(-local.y / Cell));
            return hit && grid.rect.Contains(local);
        }

        bool MouseCell(out Vector2Int cell) => CellIn(Grid, null, MouseScreen, out cell);

        bool StashActive(PlayerController me)
        {
            var gm = GameManager.Instance;
            return Board != null && gm != null && !DevFlags.HideStashBoard && gm.CanTradeAt(me.transform.position);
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
            if (HandSlot != null && RectTransformUtility.RectangleContainsScreenPoint(HandSlot, MouseScreen, null)) return Target.Hand;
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

        Vector2 MouseCanvas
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
            if (me == null || Mouse.current == null || atTerminal)
            {
                CancelDrag();
                m_Hover = null; m_HoverCargo = null; m_HoverShelf = -1;
                HideDynamic();
                if (Board != null) Board.Show(false);
                return;
            }
            if (me.Watching != null && me.Watching.TryGetComponent<PlayerInventory>(out var watched))
            {
                // knocked out, watching a teammate: their backpack, to look at only
                CancelDrag();
                m_Hover = null; m_HoverCargo = null; m_HoverShelf = -1;
                if (Board != null) Board.Show(false);
                Draw(me, watched);
                return;
            }
            var inv = me.GetComponent<PlayerInventory>();
            UpdateBoard(me);
            HandleInput(me, inv);
            Draw(me, inv);
        }

        void UpdateBoard(PlayerController me)
        {
            if (Board == null) return;
            bool on = StashActive(me), was = Board.Visible;
            Board.Show(on);
            if (!on) return;
            Board.Fit(Stash.Columns, Stash.Rows); // (the storage robot's box grows with its backpack)
            // the entry hatch is the tank's filler: its board has a zone that burns what is dropped on it; the exit's has none
            bool burn = GameManager.Instance.Sewer.CanBurnStashAt(me.transform.position, Stash); // (the storage robot's crate: no fire)
            Board.SetSell(burn);
            // Turns towards the viewer while the camera moves freely; stays still under the cursor.
            if (!me.CursorMode || !was)
            {
                if (me.InHatch) Board.PlaceInFront(me.Camera.transform);
                else if (GameManager.Instance.TradePosition is Vector3 at) Board.Place(at, me.Camera.transform.position);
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
            var mouse = Mouse.current;
            if (me.Downed || GameMenu.IsOpen || me.UsingTerminal != null) { CancelDrag(); m_Hover = null; m_HoverCargo = null; m_HoverShelf = -1; return; } // at a terminal the camera is far away
            if (Controls.Pressed(GameAction.StashAll)) StashAll(me, inv);

            if (!me.CursorMode && !PlayerController.HoldCursor)
            {
                CancelDrag();
                var look = new Ray(me.Camera.transform.position, me.Camera.transform.forward);
                m_Hover = RaycastWorldItem(me, look);
                m_HoverCargo = m_Hover == null ? RaycastCargo(me, look) : null;
                m_HoverShelf = m_Hover == null && m_HoverCargo == null ? InventoryShelfView.ShelvedUnder(me, look, out m_HoverShelved, out m_HoverShelfCell) : -1;
                m_HoverRobot = m_Hover == null && m_HoverCargo == null && m_HoverShelf < 0 ? RaycastRobotCargo(me, look) : null;
                // "backpack full" is about the thing one tried to take: looking away from anything to take, it goes
                // (it stayed its 1.5 s, and clicking again kept it up — play of P46, 2026-12-05)
                if (m_Hover == null && m_HoverCargo == null && m_HoverShelf < 0 && m_HoverRobot == null) FullUntil = -1f;
                // Grab it: the camera freezes and the cursor appears until the button is released.
                if (m_Hover != null && mouse.leftButton.wasPressedThisFrame)
                {
                    BeginWorldDrag(m_Hover);
                    PlayerController.HoldCursor = true;
                }
                else if (m_HoverCargo != null && mouse.leftButton.wasPressedThisFrame)
                {
                    BeginCargoDrag(m_HoverCargo);
                    PlayerController.HoldCursor = true;
                }
                else if (m_HoverShelf >= 0 && mouse.leftButton.wasPressedThisFrame)
                {
                    BeginShelvedDrag(m_HoverShelf, m_HoverShelved, m_HoverShelfCell);
                    PlayerController.HoldCursor = true;
                }
                else if (m_HoverRobot != null && mouse.leftButton.wasPressedThisFrame)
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

            m_DragTravel += mouse.delta.ReadValue().magnitude;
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
            if (!mouse.leftButton.isPressed) // released (or the press was lost)
            {
                Drop(me, inv, over, cell - GrabCell, mouseRay, cell);
                CancelDrag();
            }
        }

        void BeginDrag(Target over, Vector2Int cell, PlayerInventory inv)
        {
            bool press = Mouse.current.leftButton.wasPressedThisFrame;
            if (over is Target.Backpack or Target.Belt)
            {
                int idx = inv.Backpack.IndexAt(cell);
                // an empty belt: the bag itself is taken off (into the backpack, the stash, the hopper's fire)
                if (idx < 0 && over == Target.Belt && inv.Backpack.BeltCount() == 0) idx = inv.Backpack.WornIndex();
                if (idx < 0) return;
                var e = inv.Items[idx];
                TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
                if (!press) return;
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
            else if (over == Target.Hand)
            {
                int idx = inv.Backpack.HandIndex();
                if (idx < 0) return;
                var e = inv.Items[idx];
                TooltipText = ItemCatalog.Describe(e.Shape, e.Color);
                if (!press) return;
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
        void ClickToBackpack(PlayerInventory inv)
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
            var gm = GameManager.Instance;
            if (gm == null) return false;
            foreach (var c in gm.Cargo.Items) if (c.Equals(item)) return true;
            return false;
        }

        /// <summary>The thing in the car's bed nearest to the ray (within its aim radius and the hands' reach), or null.</summary>
        static Vehicles.CargoPiece RaycastCargo(PlayerController me, Ray ray)
        {
            var car = Vehicles.Car.Active;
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

        /// <summary>Whether the ray points at the car's hopper (a thing let go there burns into fuel).</summary>
        static bool AtHopper(PlayerController me, Ray ray)
        {
            var hopper = Vehicles.Car.Active != null ? Vehicles.Car.Active.Hopper : null;
            if (hopper == null || (hopper.Point - me.transform.position).magnitude > hopper.Reach + 0.8f) return false;
            var v = hopper.Point - ray.origin;
            float along = Vector3.Dot(v, ray.direction);
            return along > 0f && (v - ray.direction * along).magnitude < hopper.AimRadius + 0.25f;
        }

        void Drop(PlayerController me, PlayerInventory inv, Target over, Vector2Int target, Ray mouseRay, Vector2Int cell)
        {
            int dropRot = DragRot;
            if (over is Target.Bed or Target.Shelf) // a grid in the world: turned as it is seen from here (GridView)
            {
                dropRot = BedView.InWorldGrid(me, over, cell, out var gridGrab);
                target = cell - gridGrab;
            }
            byte x = (byte)Mathf.Clamp(target.x, 0, 254), y = (byte)Mathf.Clamp(target.y, 0, 254), rot = (byte)dropRot;
            var bank = Sfx.Bank;
            bool inside = target.x >= 0 && target.y >= 0;
            // a click (a press and release without a drag) on a thing of Linus's pack, the car's bed or a shelf takes it
            // into the backpack's first free spot, as a click on a thing in the world (play of P48c, 2026-12-06)
            if (m_DragTravel < ClickTravel && Source is DragSource.Stash or DragSource.Cargo or DragSource.Shelf)
            {
                ClickToBackpack(inv);
                return;
            }
            // batteries dropped onto a flashlight (in the backpack or in the hand) recharge it
            if (DragShape == ItemCatalog.Battery && (over == Target.Backpack || over == Target.Hand) && Source != DragSource.Stash)
            {
                int flash = over == Target.Hand ? inv.Backpack.HandIndex() : inv.Backpack.IndexAt(cell);
                if (flash >= 0 && flash != DragIndex && inv.Items[flash].Shape == ItemCatalog.Flashlight)
                {
                    if (!inv.Backpack.CanRecharge(flash)) { m_FullChargeUntil = Time.time + 1.5f; return; } // already full: the battery stays
                    if (Source == DragSource.Inventory) inv.RequestRecharge(DragIndex, flash);
                    else if (Source == DragSource.World) { inv.RequestRechargeWorld(m_DragWorld, flash); m_DragWorld.HideWhileTaking(Time.time); }
                    Sfx.Ui(bank?.Click, 0.7f);
                    return;
                }
            }
            switch (over)
            {
                case Target.Hand:
                    if (!HandTakes(inv)) return;
                    // from outside (the floor, the car's bed, the stash): the held thing makes way on the server
                    if (Source == DragSource.World) Take(inv, Backpack.HandX, 0, 0);
                    else if (Source == DragSource.Cargo) { inv.CarBed.RequestTakeCargo(DragCargo, Backpack.HandX, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Robot) { inv.CarBed.RequestTakeRobotCargo(m_DragRobot, Backpack.HandX, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Stash) { inv.Stash.RequestUnstash(m_DragStashed, Backpack.HandX, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Bench) { inv.Bench.RequestUnbench(DragBenched, Backpack.HandX, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Shelf) ShelfView.UnshelfTo(inv, Backpack.HandX, 0, 0);
                    else if (Source == DragSource.Inventory && inv.Backpack.CanPlace(DragShape, 0, Backpack.HandX, 0, DragIndex)) { inv.RequestMove(DragIndex, Backpack.HandX, 0, 0); Sfx.Ui(bank?.Click, 0.5f); }
                    // the hand is busy: the two swap (the held one where this one was, if there is room)
                    else if (Source == DragSource.Inventory && inv.Backpack.CanSwapHand(DragIndex, out _, out _, out _)) { inv.RequestSwapHand(DragIndex); Sfx.Ui(bank?.Click, 0.5f); }
                    return;
                case Target.Backpack:
                case Target.Belt:
                    if (!inside) return;
                    if (Source == DragSource.World && inv.Backpack.CanPlace(DragShape, rot, x, y)) Take(inv, x, y, rot);
                    else if (Source == DragSource.Inventory && inv.Backpack.CanPlace(DragShape, rot, x, y, DragIndex)) { inv.RequestMove(DragIndex, x, y, rot); Sfx.Ui(bank?.Click, 0.5f); }
                    else if (Source == DragSource.Stash && inv.Backpack.CanPlace(DragShape, rot, x, y)) { inv.Stash.RequestUnstash(m_DragStashed, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Cargo && inv.Backpack.CanPlace(DragShape, rot, x, y)) { inv.CarBed.RequestTakeCargo(DragCargo, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Robot && inv.Backpack.CanPlace(DragShape, rot, x, y)) { inv.CarBed.RequestTakeRobotCargo(m_DragRobot, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Bench && inv.Backpack.CanPlace(DragShape, rot, x, y)) { inv.Bench.RequestUnbench(DragBenched, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (Source == DragSource.Shelf && inv.Backpack.CanPlace(DragShape, rot, x, y)) ShelfView.UnshelfTo(inv, x, y, rot);
                    return;
                case Target.Shelf:
                    if (inside) ShelfView.DropOnShelf(inv, x, y, rot);
                    return;
                case Target.Bed:
                    if (inside) BedView.DropOnBed(inv, x, y, rot);
                    return;
                case Target.Bench:
                    if (inside) BenchView.DropOnBench(inv, x, y, rot);
                    return;
                case Target.Combine:
                case Target.Info:
                    if (Source == DragSource.Bench) BenchView.BenchToBackpack(inv);
                    return;
                case Target.Stash:
                    if (!inside || Stash == null) return;
                    bool placed = true;
                    if (Source == DragSource.Inventory && Stash.CanPlace(DragShape, rot, x, y)) inv.Stash.RequestStash(DragIndex, x, y, rot);
                    else if (Source == DragSource.World && Stash.CanPlace(DragShape, rot, x, y)) { inv.Stash.RequestStashWorld(m_DragWorld, x, y, rot); m_DragWorld.HideWhileTaking(Time.time); }
                    else if (Source == DragSource.Stash && Stash.CanPlace(DragShape, rot, x, y, Stash.IndexOf(m_DragStashed))) inv.Stash.RequestStashMove(m_DragStashed, x, y, rot);
                    else placed = false;
                    if (placed) Sfx.At(bank?.Stash, Board.Root.position, 0.9f, Sfx.Group.Items);
                    return;
                case Target.Sell:
                    if (Source == DragSource.Inventory) inv.RequestDeposit(DragIndex);
                    else if (Source == DragSource.World) { inv.Stash.RequestSellWorld(m_DragWorld); m_DragWorld.HideWhileTaking(Time.time); }
                    else if (Source == DragSource.Stash) inv.Stash.RequestSellStashed(m_DragStashed);
                    return;
            }
            if (Source == DragSource.Inventory && DragShape == ItemCatalog.Cassette && AtRadio(mouseRay))
            {
                // onto the car's radio: it goes in and plays (the one in it comes out into the backpack)
                inv.RequestCassette(DragIndex);
                Sfx.At(bank?.Pickup, Vehicles.CarRadio.Active.transform.position, 0.8f, Sfx.Group.Items);
            }
            else if (Source == DragSource.Inventory && AtHopper(me, mouseRay))
            {
                // into the shredder: this one thing burns into fuel
                inv.RequestDeposit(DragIndex);
                Sfx.At(bank?.Stash, Vehicles.Car.Active.Hopper.Point, 0.9f, Sfx.Group.Items);
            }
            else if (Source == DragSource.Inventory) DropIntoWorld(me, inv, mouseRay);
            // a thing from the bed let go anywhere but a cell: into the first free spot
            else if (Source == DragSource.Cargo)
            {
                if (inv.Backpack.FindSpot(DragShape, out var cx, out var cy, out var cr)) { inv.CarBed.RequestTakeCargo(DragCargo, cx, cy, cr); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                else FullUntil = Time.time + 1.5f;
            }
            // a worker's bed's thing let go anywhere but a cell: into the first free spot, like a thing off a shelf
            else if (Source == DragSource.Robot)
            {
                if (inv.Backpack.FindSpot(DragShape, out var rx, out var ry, out var rr)) { inv.CarBed.RequestTakeRobotCargo(m_DragRobot, rx, ry, rr); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                else FullUntil = Time.time + 1.5f;
            }
            // from the team stash straight onto the floor, the same way as from the backpack
            else if (Source == DragSource.Stash) DropIntoWorld(me, inv, mouseRay, stashed: true);
            // off the bench anywhere but a grid: into the backpack's first free spot
            else if (Source == DragSource.Bench) BenchView.BenchToBackpack(inv);
            // off the shelf anywhere but a grid: the same
            else if (Source == DragSource.Shelf) ShelfView.ShelfToBackpack(inv);
            // A world item released anywhere but a grid (a click, or a drag that missed): into the first free spot.
            else if (Source == DragSource.World)
            {
                if (inv.Backpack.FindSpot(DragShape, out var fx, out var fy, out var fr)) Take(inv, fx, fy, fr);
                else FullUntil = Time.time + 1.5f;
            }
        }

        /// <summary>Whether the dragged thing can be let go on the hand slot (the same from everywhere; a held thing swaps).</summary>
        bool HandTakes(PlayerInventory inv)
        {
            if (Source == DragSource.Inventory)
                return inv.Backpack.CanPlace(DragShape, 0, Backpack.HandX, 0, DragIndex) || inv.Backpack.CanSwapHand(DragIndex, out _, out _, out _);
            return inv.Backpack.CanTake(DragShape, 0, Backpack.HandX, 0);
        }

        /// <summary>The whole backpack onto Linus's backpack, or at the car onto its bed (the server puts in what fits).</summary>
        void StashAll(PlayerController me, PlayerInventory inv)
        {
            var gm = GameManager.Instance;
            if (inv.Items.Count == 0 || gm == null) return;
            if (StashActive(me))
            {
                inv.Stash.RequestStashAll();
                Sfx.At(Sfx.Bank?.Stash, Board.Root.position, 0.9f, Sfx.Group.Items);
            }
            else if (gm.Phase is RunPhase.Sewer or RunPhase.Playing && gm.Sewer.AtCar(me.transform.position))
            {
                inv.Stash.RequestStashAll();
                var car = Vehicles.Car.Active;
                Sfx.At(Sfx.Bank?.Stash, car.Bed != null ? car.Bed.position : car.transform.position, 0.9f, Sfx.Group.Items);
            }
        }

        /// <summary>Pick the dragged world item up into the backpack; it vanishes at once (the server confirms).</summary>
        void Take(PlayerInventory inv, byte x, byte y, byte rot)
        {
            inv.RequestPickup(m_DragWorld, x, y, rot);
            m_DragWorld.HideWhileTaking(Time.time);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
        }

        void DropIntoWorld(PlayerController me, PlayerInventory inv, Ray ray, bool stashed = false)
        {
            const int mask = ~(1 << LevelMetrics.CeilingLayer);
            float yaw = me.transform.eulerAngles.y;
            var at = me.transform.position + me.transform.forward * 0.8f;
            if (Physics.Raycast(ray, out var hit, PlayerInventory.ReachDistance, mask, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                if (hit.normal.y < 0.5f &&
                    Physics.Raycast(hit.point + hit.normal * 0.3f + Vector3.up * 0.2f, Vector3.down, out var floor, 3f, mask, QueryTriggerInteraction.Ignore))
                    at = floor.point;
                at += Vector3.up * 0.01f;
                Sfx.At(Sfx.Bank?.Drop, at, 0.8f, Sfx.Group.Items);
            }
            if (stashed) inv.Stash.RequestDropStashed(m_DragStashed, at, yaw);
            else inv.RequestDrop(DragIndex, at, yaw);
        }

        /// <summary>The mouse is over the car's radio (fitted, within reach): a cassette let go there goes in.</summary>
        static bool AtRadio(Ray ray)
        {
            var radio = Vehicles.CarRadio.Active;
            return radio != null && radio.Slot != null && radio.isActiveAndEnabled
                   && radio.Slot.Raycast(ray, out _, PlayerInventory.ReachDistance + 0.5f);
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

        void Draw(PlayerController me, PlayerInventory inv)
        {
            m_Expand = Mathf.MoveTowards(m_Expand, me.CursorMode ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            // Compact while walking around: small and quiet, it only shows what you carry.
            Panel.localScale = Vector3.one * Mathf.Lerp(CompactScale, 1f, m_Expand);
            float alpha = Mathf.Lerp(0.3f, 0.6f, m_Expand);
            Ui.Alpha(GridBackground, Mathf.Lerp(0.7f, 1f, m_Expand)); // the backpack itself: solid when open
            Ui.Alpha(HeaderBackground, alpha);
            bool header = m_Expand > 0.5f || inv.Items.Count > 0;
            Ui.Show(Header, header);
            if (header) SetIfChanged(ValueLabel, Loc.F("common.points", inv.Backpack.TotalValue));
            // the grid shows only while something is dragged: otherwise it is just the backpack with its things in it
            float cellAlpha = Source != DragSource.None ? 0.16f : 0f;
            foreach (var c in Cells) Ui.Alpha(c, cellAlpha);

            m_Items.Begin();
            m_Icons.Begin();
            m_HandBlocks?.Begin();
            m_HandIcons?.Begin();
            for (int i = 0; i < inv.Items.Count; i++)
            {
                if (Source == DragSource.Inventory && i == DragIndex) continue;
                var e = inv.Items[i];
                if (Backpack.Worn(e)) continue; // the bag itself: its belt's grid shows it
                if (Backpack.InHand(e))
                {
                    // the hand: the item upright in the slot, centred
                    if (m_HandBlocks == null) continue;
                    var size = ItemCatalog.Size(ItemCatalog.Shapes[e.Shape].Cells);
                    HandItems.anchoredPosition = new Vector2(-size.x * Cell / 2f, size.y * Cell / 2f);
                    AddShape(m_HandBlocks, m_HandIcons, Vector2Int.zero, e.Shape, e.Color, 0, 1f);
                    continue;
                }
                AddShape(m_Items, m_Icons, new Vector2Int(UiColumn(e.X), e.Y), e.Shape, e.Color, e.Rot, 1f);
            }
            m_Items.End();
            if (BeltPanel != null)
            {
                bool belt = inv.Backpack.HasBelt;
                if (BeltPanel.activeSelf != belt) BeltPanel.SetActive(belt);
                if (belt) foreach (var c in BeltCells) Ui.Alpha(c, Source != DragSource.None ? 0.16f : 0.06f);
            }
            m_Icons.End();
            m_HandBlocks?.End();
            m_HandIcons?.End();
            if (HandSlot != null)
            {
                Ui.Alpha(HandBackground, Mathf.Lerp(0.55f, 0.85f, m_Expand));
                // something dragged over it: green if it can be held, red if not
                var back = HandBackground.color;
                bool overHand = Source != DragSource.None && MouseTarget(me, out _) == Target.Hand;
                if (m_HandColor.a <= 0f) m_HandColor = new Color(back.r, back.g, back.b, 1f);
                var tint = !overHand ? m_HandColor : HandTakes(inv) ? UiPalette.Good : UiPalette.Stamp;
                HandBackground.color = new Color(tint.r, tint.g, tint.b, back.a);
                SetIfChanged(HandLabel, Loc.T("inventory.hand")); // (its key is a hint of the stack, while there is something to use)
            }

            bool board = Board != null && Board.Visible && m_StashItems != null;
            if (board) DrawStashItems();
            BenchView.DrawBench(me, inv);
            ShelfView.DrawShelf(me);
            BedView.DrawBed(me);

            m_Highlights.Begin();
            m_GhostBlocks.Begin();
            m_GhostIcons.Begin();
            BenchView.BenchHighlightPool?.Begin();
            ShelfView.BeginShelfHighlights();
            BedHighlightPool?.Begin();
            if (board) m_StashHighlights.Begin();
            bool dragging = Source != DragSource.None;
            string hint = null;
            bool overSell = false;
            if (dragging)
            {
                var over = MouseTarget(me, out var cell);
                var target = cell - GrabCell;
                if (over is Target.Backpack or Target.Belt)
                {
                    bool ok = Source == DragSource.Inventory
                        ? inv.Backpack.CanPlace(DragShape, DragRot, target.x, target.y, DragIndex)
                        : inv.Backpack.CanPlace(DragShape, DragRot, target.x, target.y);
                    Highlight(m_Highlights, target, ok);
                }
                else if (over == Target.Bench && InventoryBenchView.BenchStash != null)
                {
                    int ignore = Source == DragSource.Bench ? InventoryBenchView.BenchStash.IndexOf(DragBenched) : -1;
                    BenchView.HighlightBench(target, InventoryBenchView.BenchStash.CanPlace(DragShape, DragRot, target.x, target.y, ignore));
                }
                else if (over is Target.Shelf or Target.Bed)
                {
                    int gridRot = BedView.InWorldGrid(me, over, cell, out var gridGrab);
                    if (over == Target.Shelf) ShelfView.HighlightShelf(cell - gridGrab, gridRot);
                    else BedView.HighlightBed(cell - gridGrab, gridRot);
                }
                else if (over == Target.Stash && board)
                {
                    int ignore = Source == DragSource.Stash ? Stash.IndexOf(m_DragStashed) : -1;
                    Highlight(m_StashHighlights, target, Stash.CanPlace(DragShape, DragRot, target.x, target.y, ignore));
                }
                else if (over == Target.Sell)
                {
                    overSell = true;
                    hint = Loc.F("inventory.sell_value", ItemCatalog.Value(DragShape, DragColor));
                }
                else if (Source == DragSource.Inventory && AtHopper(me, me.Camera.ScreenPointToRay(MouseScreen)))
                    hint = Loc.F("use.hopper", ItemCatalog.Value(DragShape, DragColor));
                Ghost.anchoredPosition = MouseCanvas - new Vector2(GrabCell.x * Cell + Cell / 2f, -(GrabCell.y * Cell + Cell / 2f));
                AddShape(m_GhostBlocks, m_GhostIcons, Vector2Int.zero, DragShape, DragColor, DragRot, 0.75f);
            }
            m_Highlights.End();
            m_GhostBlocks.End();
            m_GhostIcons.End();
            BenchView.BenchHighlightPool?.End();
            ShelfView.EndShelfHighlights();
            BedHighlightPool?.End();
            if (board)
            {
                m_StashHighlights.End();
                Board.SellBackground.color = overSell ? UiPalette.MarkYellow : UiPalette.NoteYellow;
            }

            string tip = hint ?? (me.CursorMode && !dragging ? TooltipText : null);
            bool full = Time.time < FullUntil;
            if (full && tip == null) tip = Loc.T("inventory.full");
            if (tip == null && Time.time < m_FullChargeUntil) tip = Loc.T("inventory.full_charge");
            Ui.Show(Tooltip, tip != null);
            if (tip == null) return;
            var rt = Tooltip.rectTransform;
            if (Tooltip.text != tip)
            {
                // the note as wide as its words up to TooltipWidth, then as many lines tall as they take (its slip follows: UiBacking)
                Tooltip.text = tip;
                rt.sizeDelta = new Vector2(TooltipWidth, TooltipLine);
                float width = Mathf.Min(TooltipWidth, Mathf.Ceil(Tooltip.preferredWidth) + 2f);
                rt.sizeDelta = new Vector2(width, TooltipLine);
                rt.sizeDelta = new Vector2(width, Mathf.Max(TooltipLine, Mathf.Ceil(Tooltip.preferredHeight) + 2f));
            }
            // Without a cursor the note sits under the crosshair; near the screen's right or bottom edge it goes the other way.
            var at = me.CursorMode ? MouseCanvas : Canvas.rect.size / 2f;
            var pos = at + new Vector2(16f, -8f);
            var note = rt.sizeDelta;
            if (pos.x + note.x + 10f > Canvas.rect.width) pos.x = at.x - 16f - note.x;
            if (pos.y - note.y - 6f < 0f) pos.y = note.y + 6f;
            rt.anchoredPosition = pos;
        }

        /// <summary>The widest a tooltip note gets before its words wrap, and the height of one of its lines (canvas units).</summary>
        const float TooltipWidth = 420f, TooltipLine = 22f;

        void DrawStashItems()
        {
            var stash = Stash;
            m_StashItems.Begin();
            m_StashIcons.Begin();
            if (stash != null)
                for (int i = 0; i < stash.Items.Count; i++)
                {
                    var e = stash.Items[i];
                    if (Source == DragSource.Stash && e.Equals(m_DragStashed)) continue;
                    AddShape(m_StashItems, m_StashIcons, new Vector2Int(e.X, e.Y), e.Shape, e.Color, e.Rot, 1f);
                }
            m_StashItems.End();
            m_StashIcons.End();
            SetIfChanged(Board.ValueLabel, Loc.F("stash.title", stash != null ? stash.TotalValue : 0));
        }

        internal static void SetIfChanged(Text t, string text)
        {
            if (t.text != text) t.text = text;
        }

        /// <summary>Marks the cells the dragged item would take at <paramref name="target"/>: green if it fits.</summary>
        void Highlight(UiPool<Image> pool, Vector2Int target, bool ok)
        {
            foreach (var cc in ItemCatalog.RotatedCells(DragShape, DragRot))
            {
                var h = pool.Next();
                h.rectTransform.anchoredPosition = new Vector2((UiColumn(target.x) + cc.x) * Cell + 1, -((target.y + cc.y) * Cell + 1));
                h.color = ok ? UiPalette.MarkGreen.A(0.45f) : UiPalette.Stamp.A(0.4f);
            }
        }

        internal static void AddShape(UiPool<InventoryBlockView> pool, UiPool<Image> icons, Vector2Int origin, int shape, int color, int rot, float alpha)
        {
            var c = ItemCatalog.UiColor(shape, color);
            foreach (var cell in ItemCatalog.RotatedCells(shape, rot))
                pool.Next().Set(new Vector2((origin.x + cell.x) * Cell + 2, -((origin.y + cell.y) * Cell + 2)), Cell - 4, c, alpha);
            var sprite = IconOf(shape);
            if (sprite == null) return;
            // the picture over the cells (made for the base turn), turned and mirrored with the item
            var size = ItemCatalog.Size(ItemCatalog.Shapes[shape].Cells);
            var turned = ItemCatalog.Size(ItemCatalog.RotatedCells(shape, rot));
            var img = icons.Next();
            var rt = img.rectTransform;
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, alpha);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size.x * Cell - 2, size.y * Cell - 2);
            rt.anchoredPosition = new Vector2((origin.x + turned.x / 2f) * Cell, -(origin.y + turned.y / 2f) * Cell);
            rt.localScale = new Vector3(ItemCatalog.IsMirrored(rot) ? -1f : 1f, 1f, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -90f * (rot & 3)); // a quarter turn clockwise per step (RotatedCells)
            rt.SetAsLastSibling();                                         // over the cells
            if (shape == ItemCatalog.Blueprint) { InventoryBenchView.DrawBlueprint(icons, origin, color, turned, alpha); return; }
            if (shape != ItemCatalog.Flashlight) return;
            // the flashlight's charge: a thin bar along the bottom of its cells, green when full, red when nearly empty
            float k = Mathf.Clamp01(color / (float)ItemCatalog.FullCharge);
            var bar = icons.Next();
            var b = bar.rectTransform;
            bar.sprite = null;
            bar.raycastTarget = false;
            bar.color = new Color(Mathf.Lerp(1f, 0.3f, k), Mathf.Lerp(0.25f, 0.95f, k), 0.2f, alpha);
            b.pivot = new Vector2(0f, 0f);
            b.localScale = Vector3.one;
            b.localRotation = Quaternion.identity;
            float w = turned.x * Cell - 8f, h = turned.y * Cell;
            b.sizeDelta = new Vector2(Mathf.Max(2f, w * k), 4f);
            b.anchoredPosition = new Vector2(origin.x * Cell + 4f, -(origin.y * Cell + h) + 4f);
            b.SetAsLastSibling();
        }

        static ItemVisuals s_Visuals;

        /// <summary>The backpack picture of a shape (the item prefab's visuals), null if it has none.</summary>
        internal static Sprite IconOf(int shape)
        {
            if (s_Visuals == null && GameManager.Instance != null && GameManager.Instance.ItemPrefab != null)
                s_Visuals = GameManager.Instance.ItemPrefab.GetComponent<WorldItem>().Visuals;
            var icons = s_Visuals != null ? s_Visuals.Icons : null;
            return icons != null && shape < icons.Length ? icons[shape] : null;
        }

        void HideDynamic()
        {
            m_Items.Begin(); m_Items.End();
            m_Icons.Begin(); m_Icons.End();
            m_GhostBlocks.Begin(); m_GhostBlocks.End();
            m_GhostIcons.Begin(); m_GhostIcons.End();
            m_HandBlocks?.Begin(); m_HandBlocks?.End();
            m_HandIcons?.Begin(); m_HandIcons?.End();
            m_Highlights.Begin(); m_Highlights.End();
            BenchView.HideBench();
            ShelfView.HideShelf();
            BedView.HideBed();
            Ui.Show(Tooltip, false);
        }

        internal UiPool<Image> BedHighlightPool;

        [Header("Workbench (the car's)")]
        [Tooltip("The bench's panel (shown while the local player has the car's bench open).")]
        public GameObject BenchPanel;

        [Tooltip("The bench's 4 x 4 grid (top-left pivot, cells like the backpack's).")]
        public RectTransform BenchGrid;

        public Image[] BenchCells;

        public RectTransform BenchItems, BenchHighlights;

        [Tooltip("«Combine»: a press makes what lies on the bench into its recipe's result (or one thing may break).")]
        public RectTransform CombineButton;

        public Image CombineBackground;

        public Text CombineLabel;

        [Tooltip("Over the button: the known result's picture (hidden when unknown) and its name / «result unknown».")]
        public Image ResultIcon;

        public Text ResultLabel;

        [Tooltip("The (i): hovering it shows the rules (InfoTip).")]
        public RectTransform InfoZone;

        public GameObject InfoTip;

        [Tooltip("The «?» a blueprint shows for the thing it makes while the team has not made it yet.")]
        public Sprite QuestionIcon;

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
