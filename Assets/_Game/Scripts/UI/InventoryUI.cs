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
    /// <item>Hold Tab: the cursor appears; drag items between the backpack, the world (the car's floor too: a thing let go
    /// over it lies there), Linus's backpack (<see cref="StashBoard"/>), the car's workbench and crates. R rotates the dragged item.</item>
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

        InventoryBenchView m_BenchView;
        InventoryCratesView m_CratesView;
        InventoryGridView m_GridView;
        InventoryDrops m_Drops;
        /// <summary>The grids and things drawn each frame.</summary>
        internal InventoryGridView GridView => m_GridView ??= new InventoryGridView(this);
        /// <summary>Where a dragged thing lands.</summary>
        internal InventoryDrops Drops => m_Drops ??= new InventoryDrops(this);
        /// <summary>The car's workbench panel.</summary>
        internal InventoryBenchView BenchView => m_BenchView ??= new InventoryBenchView(this);
        /// <summary>The car's crates' panel.</summary>
        internal InventoryCratesView CratesView => m_CratesView ??= new InventoryCratesView(this);
        /// <summary>The one-thing slots: the hand, the quick slots, the body's slots.</summary>
        internal InventorySlotsView SlotsView => m_SlotsView ??= new InventorySlotsView(this);
        InventorySlotsView m_SlotsView;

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

        [Header("Radio")]
        [Tooltip("The radio everybody carries, under the blueprint: its row, picture and name; pointed at, its fault is the tooltip.")]
        [SerializeField] internal RectTransform RadioRow;
        [SerializeField] internal Image RadioIcon;
        [SerializeField] internal Text RadioName;
        [Tooltip("The radios' pictures, one per RadioKind.")]
        [SerializeField] internal Sprite[] RadioIcons = System.Array.Empty<Sprite>();
        readonly LabelCache m_RadioName = new(), m_RadioTip = new();

        internal enum DragSource { None, Inventory, World, Stash, Cargo, Bench, Crate, Robot }
        internal enum Target { None, Backpack, Stash, Sell, Slot, Belt, Bench, Combine, Info, Crate, Body }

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
        /// <summary>The things' pictures are at hand (they come with a game).</summary>
        internal static bool HasIcons
        {
            get
            {
                if (s_Visuals == null && InRun && Items.ItemPrefab != null)
                    s_Visuals = Items.ItemPrefab.GetComponent<WorldItem>().Visuals;
                return s_Visuals != null;
            }
        }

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
            CratesView.AwakeCrates();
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
            var crate = CratesView.CrateTarget(me, out var crateCell);
            if (crate != Target.None) { cell = crateCell; return crate; }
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

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("InventoryUI.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var me = Me;
            if (me != null && me.Choosing) me = null; // the start screen: no backpack, no hand
            bool atTerminal = me != null && me.UsingTerminal != null; // its screen fills the view (the map terminal's sheet sat under the backpack)
            Ui.Show(Panel, me != null && !atTerminal);
            TooltipText = null;
            if (me == null || !Controls.HasPointer || atTerminal)
            {
                CancelDrag();
                m_Hover = null; m_HoverCargo = null;
                GridView.HideDynamic();
                if (Board != null) Board.Show(false);
                return;
            }
            var watched = me.Watching != null ? me.Watching.Inventory : null;
            if (watched != null)
            {
                // knocked out, watching a teammate: their backpack, to look at only
                CancelDrag();
                m_Hover = null; m_HoverCargo = null;
                if (Board != null) Board.Show(false);
                ShowRadio(me.Watching);
                GridView.Draw(me, watched);
                return;
            }
            var inv = me.Inventory;
            UpdateBoard(me);
            HandleInput(me, inv);
            ShowRadio(me);
            GridView.Draw(me, inv);
        }

        /// <summary>The radio <paramref name="player"/> carries on the body panel, and under the cursor what is wrong with it.</summary>
        void ShowRadio(PlayerController player)
        {
            if (RadioRow == null || m_Expand <= 0f) return;
            int kind = (int)player.LoadoutRadio;
            var sprite = kind < RadioIcons.Length ? RadioIcons[kind] : null;
            if (RadioIcon.sprite != sprite) RadioIcon.sprite = sprite;
            Ui.Set(RadioName, m_RadioName.Track(kind) ? m_RadioName.Keep(Loc.T(Audio.RadioRules.NameKey(player.LoadoutRadio))) : m_RadioName.Text, UiPalette.Etch);
            if (m_Expand <= 0.5f || Source != DragSource.None || !RectTransformUtility.RectangleContainsScreenPoint(RadioRow, MouseScreen, null)) return;
            TooltipText = m_RadioTip.Track(kind) ? m_RadioTip.Keep(Loc.T(Audio.RadioRules.EffectKey(player.LoadoutRadio))) : m_RadioTip.Text;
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
            if (me.Downed || GameMenu.IsOpen || me.UsingTerminal != null) { CancelDrag(); m_Hover = null; m_HoverCargo = null; return; } // at a terminal the camera is far away
            if (Controls.Pressed(GameAction.StashAll)) Drops.StashAll(me, inv);

            if (!me.CursorMode && !PlayerController.HoldCursor)
            {
                CancelDrag();
                var look = new Ray(me.Camera.transform.position, me.Camera.transform.forward);
                m_Hover = RaycastWorldItem(me, look);
                m_HoverCargo = m_Hover == null ? RaycastCargo(me, look) : null;
                m_HoverRobot = m_Hover == null && m_HoverCargo == null ? RaycastRobotCargo(me, look) : null;
                // "backpack full" is about the thing one tried to take: looking away from anything to take, it goes
                // (it stayed its 1.5 s, and clicking again kept it up — play of P46, 2026-12-05)
                if (m_Hover == null && m_HoverCargo == null && m_HoverRobot == null) FullUntil = -1f;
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
            if (Source == DragSource.Crate && !CratesView.StillThere()) { CancelDrag(); return; }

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
                TooltipText = Describe(e.Shape, e.Color);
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
                TooltipText = Describe(e.Shape, e.Color);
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
                TooltipText = Describe(e.Shape, e.Color);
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
            else if (over == Target.Crate)
            {
                CratesView.BeginCrateDrag(cell, press);
            }
            else if (over == Target.Sell)
            {
                TooltipText = null;
            }
            else if (m_Hover != null)
            {
                TooltipText = Describe(m_Hover.Shape, m_Hover.Color);
                if (press) BeginWorldDrag(m_Hover);
            }
            else if (m_HoverCargo != null)
            {
                TooltipText = Describe(m_HoverCargo.Item.Shape, m_HoverCargo.Item.Color);
                if (press) BeginCargoDrag(m_HoverCargo);
            }
            else if (m_HoverRobot != null)
            {
                var (shape, color) = Enemies.Detector.DecodeCargo(m_HoverRobot.Cargo);
                TooltipText = Describe(shape, color);
                if (press) BeginRobotDrag(m_HoverRobot);
            }
        }

        internal void StartShape(InventoryEntry e, Vector2Int cell)
        {
            DragShape = e.Shape; DragColor = e.Color; DragRot = e.Rot;
            GrabCell = Backpack.Worn(e) ? Vector2Int.zero : cell - new Vector2Int(e.X, e.Y);
            m_DragTravel = 0f;
        }

        /// <summary>A clicked thing of Linus's pack, the car's floor or a crate: into the backpack's first free spot (or "full").</summary>
        internal void ClickToBackpack(PlayerInventory inv)
        {
            if (!inv.Backpack.FindSpot(DragShape, out var x, out var y, out var r)) { FullUntil = Time.time + 1.5f; return; }
            if (Source == DragSource.Stash) inv.Stash.RequestUnstash(m_DragStashed, x, y, r);
            else if (Source == DragSource.Cargo) inv.CarBed.RequestTakeCargo(DragCargo, x, y, r);
            else if (Source == DragSource.Crate) inv.Bench.RequestUncrate(CratesView.DragCrate, CratesView.DragCrated, x, y, r);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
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
            DragShape = piece.Item.Shape; DragColor = piece.Item.Color; DragRot = 0;
            GrabCell = Vector2Int.zero;
            m_DragTravel = 0f;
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
            int n = Physics.SphereCastNonAlloc(ray, aim, s_Met, PlayerInventory.ReachDistance + 0.5f, LevelMetrics.RobotsMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var robot = s_Met[i].collider.GetComponentInParent<Enemies.RobotController>();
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

        /// <summary>The thing on the car's floor nearest to the ray (within its aim radius and the hands' reach), or null.</summary>
        static Vehicles.CargoPiece RaycastCargo(PlayerController me, Ray ray)
        {
            var car = TheCar;
            if (car == null || (car.transform.position - me.transform.position).magnitude > InventoryCarBed.CarReach) return null;
            return Vehicles.CargoPiece.LookedAt(new Aim(ray.origin, ray.direction));
        }

        void CancelDrag()
        {
            Source = DragSource.None;
            DragIndex = -1;
            m_DragWorld = null;
            m_DragRobot = null;
            PlayerController.HoldCursor = false;
        }

        static readonly RaycastHit[] s_Met = new RaycastHit[64];

        readonly LabelCache m_Tooltip = new();

        /// <summary>
        /// <see cref="ItemCatalog.Describe"/> of the thing under the cursor, made again only when it (or its points: a
        /// blueprint's follow the run's recipes) or the language changes — hovering asks every frame.
        /// </summary>
        internal string Describe(int shape, int color) =>
            m_Tooltip.Track(shape, ((long)color << 32) | (uint)ItemCatalog.Value(shape, color))
                ? m_Tooltip.Keep(ItemCatalog.Describe(shape, color)) : m_Tooltip.Text;

        static WorldItem RaycastWorldItem(PlayerController me, Ray ray)
        {
            WorldItem best = null;
            float bestDist = float.MaxValue, wallDist = float.MaxValue;
            int n = Physics.RaycastNonAlloc(ray, s_Met, PlayerInventory.ReachDistance, LevelMetrics.SightMask & ~LevelMetrics.AimMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var h = s_Met[i];
                var item = h.collider.GetComponentInParent<WorldItem>();
                if (item != null)
                {
                    if (h.distance < bestDist) { best = item; bestDist = h.distance; }
                }
                else if (!h.collider.isTrigger && !h.collider.transform.IsChildOf(me.transform)) // (no player sits under another one)
                {
                    wallDist = Mathf.Min(wallDist, h.distance);
                }
            }
            if (best != null && bestDist <= wallDist + 0.05f) return best;

            // A near miss: the item closest to the ray within a few centimetres (small things among the clutter on desks) — the same look, thicker.
            WorldItem near = null;
            float nearMiss = float.MaxValue;
            n = Physics.SphereCastNonAlloc(ray, AimAssist, s_Met, PlayerInventory.ReachDistance, LevelMetrics.LooseMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var item = s_Met[i].collider.GetComponentInParent<WorldItem>();
                if (item == null || item.Taking || item.Collider == null) continue;
                var bounds = item.Collider.bounds;
                var v = bounds.center - ray.origin;
                float along = Vector3.Dot(v, ray.direction);
                if (along <= 0f || along > PlayerInventory.ReachDistance || along > wallDist + 0.3f) continue;
                float miss = (v - ray.direction * along).magnitude - bounds.extents.magnitude * 0.5f;
                if (miss >= nearMiss) continue;
                if (Physics.Linecast(ray.origin, bounds.center, out var block, LevelMetrics.SightMask, QueryTriggerInteraction.Ignore) &&
                    block.collider.GetComponentInParent<WorldItem>() != item && !block.collider.transform.IsChildOf(me.transform))
                    continue;
                near = item;
                nearMiss = miss;
            }
            return near;
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("InventoryUI.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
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
            var icons = HasIcons ? s_Visuals.Icons : null;
            return icons != null && shape < icons.Length ? icons[shape] : null;
        }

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

        [Header("Crates (the car's)")]
        [Tooltip("The crates' panel (shown while the crates or the workbench are open): a grid per crate in a row, the bottom crate first.")]
        [SerializeField] internal GameObject CratesPanel;

        [Tooltip("Each crate's part of the panel (hidden while that crate is not fitted).")]
        [SerializeField] internal GameObject[] CrateBoxes;

        [Tooltip("Each crate's 4 x 4 grid (top-left pivot, cells like the backpack's).")]
        [SerializeField] internal RectTransform[] CrateGrids;

        [SerializeField] internal RectTransform[] CrateItems, CrateHighlights;

        [SerializeField] internal Image[] CrateCells;

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
            s_Visuals = default;
        }
    }
}
