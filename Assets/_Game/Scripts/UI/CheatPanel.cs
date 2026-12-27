using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// Cheats for testing (prefab UI/HUD, F4 — <see cref="GameAction.Cheats"/>), on four tabs: the cheats (switch off every
    /// robot, be invulnerable or invisible to the robots, fill the quota, jump to the hatch, see the whole map), start a house
    /// of any kind right now (the test rooms too), spawn any item in front of you, set any car upgrade to any level, set the camp's buildings to any level or start it from nothing (the
    /// visual style tab went with the storybook, 2026-11-30: the game has one). The server carries them out (<see cref="PlayerCheats.RequestCheat(Cheat,int)"/>);
    /// the panel frees the cursor while it is open.
    /// </summary>
    public class CheatPanel : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static ExplorationMap Exploration => Run.Exploration;
        static bool InRun => Run.Active;
        static MetaProgress RunCamp => Run.Camp;
        static CarUpgrades Upgrades => Run.Upgrades;

        public static bool IsOpen { get => Game.UiFocus.CheatPanel; private set => Game.UiFocus.CheatPanel = value; }
        public static CheatPanel Instance { get; private set; }

        /// <summary>The tabs, in order (index into <see cref="Tabs"/> and <see cref="Pages"/>).</summary>
        public enum Tab { Cheats, Houses, Items, Car, Camp }

        [SerializeField] internal GameObject Root;
        [Header("Tabs")]
        [Tooltip("The tab buttons along the top (index = Tab)")]
        [SerializeField] internal Button[] Tabs = new Button[0];
        [Tooltip("The pages the tabs show (index = Tab)")]
        [SerializeField] internal GameObject[] Pages = new GameObject[0];
        [Tooltip("Tint of the open tab's button, the chosen colour and the current upgrade levels")]
        [SerializeField] internal Color CurrentColor = UiPalette.Amber;

        [Header("Cheats")]
        [SerializeField] internal Button KillRobots;
        [SerializeField] internal Button Invulnerable, Invisible, Quota, ToHatch, RevealMap;
        [Tooltip("Ghost mode on / off: flying through walls (also its own key, GameAction.Ghost).")]
        [SerializeField] internal Button Ghost;

        [Header("Locations")]
        [Tooltip("Start a house of a kind now (index = HouseKind): for testing a kind without waiting for it.")]
        [SerializeField] internal Button[] Houses = new Button[0];
        [Tooltip("Send everyone to the furniture showroom: a flat platform by the house with one of every piece of furniture (FurnitureShowroom).")]
        [SerializeField] internal Button Showroom;
        [Tooltip("Send everyone to the robot zoo: a platform by the house with one robot of every kind, each in a pen of its own it cannot leave (RobotZoo).")]
        [SerializeField] internal Button Zoo;
        [Tooltip("Send everyone to the nurse's ward: a platform by the house with one room, a hospital bed and a nurse who cannot leave it (NurseWard) — to try what her sedative does.")]
        [SerializeField] internal Button Ward;

        [Header("Items")]
        [Tooltip("Spawn this item in front of you (index = ItemCatalog shape; none for the old tetris pieces): its icon and, small, its name.")]
        [SerializeField] internal Button[] Items = new Button[0];
        [Tooltip("The check box 'only the interactive': hides the things that are only fuel (ItemCatalog.Interactive).")]
        [SerializeField] internal Button OnlyInteractive;

        [Header("Car")]
        [Tooltip("A row per upgrade (index = CarUpgrade); hidden for the ones not designed yet.")]
        [SerializeField] internal GameObject[] UpgradeRows = new GameObject[0];
        [Tooltip("The level buttons, row by row: upgrade × (CarUpgrades.MaxLevelled + 1) + level; those above an upgrade's top are hidden.")]
        [SerializeField] internal Button[] UpgradeLevels = new Button[0];

        [Header("Camp")]
        [Tooltip("The level buttons of the camp's buildings, row by row: building × CampLevels + level; those above a building's top are hidden.")]
        [SerializeField] internal Button[] CampButtons = new Button[0];
        [Tooltip("The camp from nothing again (the host's save too).")]
        [SerializeField] internal Button CampReset;

        /// <summary>Level buttons per building on the camp tab (0..4: the crew room's rig and Supplies (the dispenser) have four levels).</summary>
        public const int CampLevels = 5;

        bool m_Invulnerable, m_Invisible;
        /// <summary>The player the panel's flags were last given to: a new one (a respawn) gets them again.</summary>
        PlayerController m_SyncedTo;
        int m_CampVersion = -1;
        Tab m_Tab;
        int m_LocVersion = -1, m_UpgradesVersion = -1;
        bool m_OnlyInteractive;

        const int LevelsPerRow = CarUpgrades.MaxLevelled + 1;

        void Awake()
        {
            Instance = this;
            KillRobots.onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.KillRobots, true));
            Invulnerable.onClick.AddListener(() => { m_Invulnerable = !m_Invulnerable; Me?.Cheats.RequestCheat(Cheat.Invulnerable, m_Invulnerable); });
            Invisible.onClick.AddListener(() => { m_Invisible = !m_Invisible; Me?.Cheats.RequestCheat(Cheat.Invisible, m_Invisible); });
            Quota.onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.FillQuota, true));
            if (Ghost != null) Ghost.onClick.AddListener(() => Me?.SetGhost(!Me.Ghost));
            ToHatch.onClick.AddListener(() =>
            {
                var layout = ActiveLevel.Layout;
                if (Me != null && layout != null) Me.Placement.TeleportOwner(layout.HatchPosition + new Vector3(1.5f, 0.05f, 0f), Me.transform.rotation);
            });
            RevealMap.onClick.AddListener(() => Exploration?.RevealAll());
            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (Tab)i;
                if (Tabs[i] != null) Tabs[i].onClick.AddListener(() => Select(tab));
            }
            for (int i = 0; i < Houses.Length; i++)
            {
                var kind = (HouseKind)i;
                if (Houses[i] != null) Houses[i].onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.StartHouse + (byte)kind, true));
            }
            if (Showroom != null) Showroom.onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.Showroom, true));
            if (Zoo != null) Zoo.onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.Zoo, true));
            if (Ward != null) Ward.onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.Ward, true));
            for (int i = 0; i < Items.Length; i++)
            {
                int shape = i;
                if (Items[i] != null) Items[i].onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.SpawnItem, CheatArgs.Item(shape, 0))); // (its colour: its own rarity)
            }
            if (OnlyInteractive != null) OnlyInteractive.onClick.AddListener(() => { m_OnlyInteractive = !m_OnlyInteractive; m_LocVersion = -1; });
            for (int i = 0; i < UpgradeLevels.Length; i++)
            {
                var upgrade = (CarUpgrade)(i / LevelsPerRow);
                int level = i % LevelsPerRow;
                if (UpgradeLevels[i] != null) UpgradeLevels[i].onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.SetUpgrade, CheatArgs.Upgrade(upgrade, level)));
            }
            for (int i = 0; i < CampButtons.Length; i++)
            {
                var building = (CampBuilding)(i / CampLevels);
                int level = i % CampLevels;
                if (CampButtons[i] == null) continue;
                CampButtons[i].onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.SetCamp, CheatArgs.Camp(building, level)));
                CampButtons[i].gameObject.SetActive(level <= MetaRules.MaxLevel(building, GameManager.CampRules));
            }
            if (CampReset != null) CampReset.onClick.AddListener(() => Me?.Cheats.RequestCheat(Cheat.ResetCamp, true));
            for (int u = 0; u < UpgradeRows.Length; u++)
            {
                int top = CarUpgrades.MaxLevel((CarUpgrade)u);
                if (UpgradeRows[u] != null) UpgradeRows[u].SetActive(top > 0);
                for (int level = 0; level < LevelsPerRow; level++)
                {
                    var b = LevelButton(u, level);
                    if (b != null) b.gameObject.SetActive(level <= top);
                }
            }
            Select(Tab.Cheats);
            Root.SetActive(false);
        }

        static PlayerController Me => PlayerController.Local;

        Button LevelButton(int upgrade, int level)
        {
            int i = upgrade * LevelsPerRow + level;
            return i < UpgradeLevels.Length ? UpgradeLevels[i] : null;
        }

        void OnDestroy()
        {
            IsOpen = false;
            if (Instance == this) Instance = null;
        }

        /// <summary>Test hook (autopilot): open or close the panel.</summary>
        public void SetOpen(bool open) => Show(open);

        /// <summary>Show a tab's page (the others hide).</summary>
        public void Select(Tab tab)
        {
            m_Tab = tab;
            for (int i = 0; i < Pages.Length; i++)
                if (Pages[i] != null && Pages[i].activeSelf != (i == (int)tab)) Pages[i].SetActive(i == (int)tab);
            for (int i = 0; i < Tabs.Length; i++)
                if (Tabs[i] != null && Tabs[i].image != null) Tabs[i].image.color = i == (int)tab ? CurrentColor : Color.white;
            m_LocVersion = -1;
            m_UpgradesVersion = -1;
            m_CampVersion = -1;
        }

        /// <summary>
        /// The toggles of the panel onto the player (owner side): whatever differs is asked for again. The panel lives in
        /// the scene, the player object does not — after a new session or a reconnect a fresh player came without the
        /// cheats while the panel still showed them on, and they had to be switched off and on to work.
        /// </summary>
        public static void Sync(PlayerController me, bool invulnerable, bool invisible)
        {
            if (me == null) return;
            if (me.Invulnerable != invulnerable) me.Cheats.RequestCheat(Cheat.Invulnerable, invulnerable);
            if (me.Invisible != invisible) me.Cheats.RequestCheat(Cheat.Invisible, invisible);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CheatPanel.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Me == null || !BuildVariants.HasCheats) { Show(false); return; } // (a release player has no cheats)
            // (only to a new player: every frame it undid what anything else set — the autopilot's invulnerability)
            if (Me != m_SyncedTo) { Sync(Me, m_Invulnerable, m_Invisible); m_SyncedTo = Me; }
            if (!GameMenu.IsOpen && Controls.Pressed(GameAction.Cheats)) Show(!IsOpen);
            if (GameMenu.IsOpen && IsOpen) Show(false);
            if (!IsOpen) return;
            switch (m_Tab)
            {
                case Tab.Cheats:
                    Label(Invulnerable, Loc.F("cheats.invulnerable", Loc.T(m_Invulnerable ? "cheats.on" : "cheats.off")));
                    Label(Invisible, Loc.F("cheats.invisible", Loc.T(m_Invisible ? "cheats.on" : "cheats.off")));
                    if (Ghost != null) Label(Ghost, Loc.F("cheats.ghost", Loc.T(Me.Ghost ? "cheats.on" : "cheats.off")));
                    break;
                case Tab.Items:
                    RefreshItems();
                    break;
                case Tab.Car:
                    RefreshUpgrades();
                    break;
                case Tab.Camp:
                    RefreshCamp();
                    break;
            }
        }

        /// <summary>The items' names (in the player's language); with "only the interactive" ticked, the fuel-only things hidden.</summary>
        void RefreshItems()
        {
            if (m_LocVersion == Loc.Version) return;
            m_LocVersion = Loc.Version;
            for (int i = 0; i < Items.Length && i < ItemCatalog.Shapes.Length; i++)
            {
                if (Items[i] == null) continue;
                Label(Items[i], ItemCatalog.ShortName(i));
                Items[i].gameObject.SetActive(Shown(i, m_OnlyInteractive));
            }
            if (OnlyInteractive == null) return;
            Label(OnlyInteractive, Loc.T("cheats.only_interactive"));
            if (OnlyInteractive.image != null) OnlyInteractive.image.color = m_OnlyInteractive ? CurrentColor : Color.white; // (ticked: lit like an open tab)
        }

        /// <summary>An item's button is shown (pure): never an old tetris piece or a retired thing; with the filter, only what does something.</summary>
        public static bool Shown(int shape, bool onlyInteractive) => !ItemCatalog.IsPiece(shape) && !ItemCatalog.Retired(shape) && (!onlyInteractive || ItemCatalog.Interactive(shape));

        /// <summary>Each upgrade's current level highlighted.</summary>
        void RefreshUpgrades()
        {
            if (!InRun || Upgrades.Version == m_UpgradesVersion) return;
            m_UpgradesVersion = Upgrades.Version;
            for (int u = 0; u < UpgradeRows.Length; u++)
                for (int level = 0; level < LevelsPerRow; level++)
                {
                    var b = LevelButton(u, level);
                    if (b != null && b.image != null) b.image.color = Upgrades.Level((CarUpgrade)u) == level ? CurrentColor : Color.white;
                }
        }

        /// <summary>Each building's current level highlighted.</summary>
        void RefreshCamp()
        {
            if (!InRun || RunCamp.Version == m_CampVersion) return;
            m_CampVersion = RunCamp.Version;
            for (int i = 0; i < CampButtons.Length; i++)
            {
                var b = CampButtons[i];
                if (b != null && b.image != null)
                    b.image.color = MetaRules.Level((CampBuilding)(i / CampLevels), RunCamp, GameManager.CampRules) == i % CampLevels ? CurrentColor : Color.white;
            }
        }

        void Show(bool on)
        {
            IsOpen = on;
            if (Root.activeSelf != on) Root.SetActive(on);
            if (on) { m_LocVersion = -1; m_UpgradesVersion = -1; m_CampVersion = -1; }
        }

        static void Label(Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null && t.text != text) t.text = text;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
        }
    }
}
