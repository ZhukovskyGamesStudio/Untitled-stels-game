using Stealth.Items;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// Root of the tuning: points to the configs the game reads (Data/Config/GameConfig.asset, reached through the
    /// game's start root — <see cref="Stealth.Game.StartRoot"/>, P27). Swap a config here to try another balance.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        /// <summary>The game's tuning root (the content root's; in the editor, the project's): null if there is none.</summary>
        public static GameConfig Load()
        {
            var root = Stealth.Game.GameContent.Root<Stealth.Game.StartRoot>();
            if (root != null && root.Config != null) return root.Config;
#if UNITY_EDITOR
            // (the editor before the content root is built: the asset itself)
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>(AssetPath);
#else
            return null;
#endif
        }

        /// <summary>Where the tuning root lives in the project.</summary>
        public const string AssetPath = "Assets/_Game/Data/Config/GameConfig.asset";

        public PlayerConfig Player;
        [SerializeField] internal RunConfig Run;
        [SerializeField] internal LevelConfig Level;
        [SerializeField] internal ItemsConfig Items;
        [SerializeField] internal AudioConfig Audio;
        [SerializeField] internal PerceptionConfig Perception;
        [Tooltip("The visual styles (Data/Styles/Styles.asset): a loadable — they reach every material of the game, and the numbers here are read in its first frames")]
        [SerializeField] internal Loadable<StyleConfig> StylesAsset;
        [Tooltip("The camp of survivors (metaprogression): the buildings' thresholds and what their levels open.")]
        [SerializeField] internal MetaConfig Meta;
        [Tooltip("The level settings of the test rooms houses (HouseKind.TestRooms, started from the cheat panel F4): a quiet house of " +
                 "one floor with every room type, workers only (Data/Config/RoomsTest/Level.asset). The rest of the tuning is this root's.")]
        [SerializeField] internal LevelConfig TestRoomsLevel;

        /// <summary>
        /// The visual styles, or null. The game loads them behind the menu (<see cref="Stealth.Game.Boot"/>); asked for before
        /// they are in, they are loaded within the frame, which then stands still for seconds — said in the log.
        /// </summary>
        internal StyleConfig Styles
        {
            get
            {
                if (Application.isPlaying && !Application.isEditor && StylesAsset != null && StylesAsset.Status != LoadableStatus.Loaded)
                    Debug.LogWarning($"[Content] the styles were asked for before the game's content was in ({StylesAsset.Status}): this frame waits for them");
                return Stealth.Game.GameContent.Now(StylesAsset);
            }
        }
    }

    /// <summary>
    /// Read access to the tuning: <c>Tuning.Player.Movement.WalkSpeed</c>. Loads the game config once (<see cref="GameConfig.Load"/>: the content root); a missing
    /// asset or entry falls back to the defaults in code (tests, a fresh checkout before the assets are built).
    /// </summary>
    public static class Tuning
    {
        static GameConfig s_Root;
        static bool s_Loaded;
        static PlayerConfig s_Player;
        static RunConfig s_Run;
        static LevelConfig s_Level;
        static ItemsConfig s_Items;
        static AudioConfig s_Audio;
        static PerceptionConfig s_Perception;
        static StyleConfig s_Styles;
        static MetaConfig s_Meta;

        public static PlayerConfig Player => Pick(Root != null ? Root.Player : null, ref s_Player);
        public static RunConfig Run => Pick(Root != null ? Root.Run : null, ref s_Run);
        public static LevelConfig Level => Pick(Root != null ? Root.Level : null, ref s_Level);
        public static ItemsConfig Items => Pick(Root != null ? Root.Items : null, ref s_Items);
        public static AudioConfig Audio => Pick(Root != null ? Root.Audio : null, ref s_Audio);
        public static PerceptionConfig Perception => Pick(Root != null ? Root.Perception : null, ref s_Perception);
        /// <summary>Visual styles (an empty list without the asset: the game keeps its base look).</summary>
        public static StyleConfig Styles => Pick(Root != null ? Root.Styles : null, ref s_Styles);
        /// <summary>The camp of survivors: thresholds and unlocks of the metaprogression.</summary>
        public static MetaConfig Meta => Pick(Root != null ? Root.Meta : null, ref s_Meta);

        /// <summary>
        /// The level settings a house of <paramref name="kind"/> is built and filled by: the test rooms' own
        /// (<see cref="GameConfig.TestRoomsLevel"/>), every other kind the game's <see cref="Level"/>.
        /// </summary>
        public static LevelConfig LevelOf(Stealth.Level.HouseKind kind) =>
            kind == Stealth.Level.HouseKind.TestRooms && Root != null && Root.TestRoomsLevel != null ? Root.TestRoomsLevel : Level;

        static GameConfig Root
        {
            get
            {
                if (s_Loaded) return s_Root;
                s_Loaded = true;
                s_Root = GameConfig.Load();
                if (s_Root == null) Debug.LogWarning("[Tuning] no GameConfig in the game's content — using defaults from code");
                return s_Root;
            }
        }

        static T Pick<T>(T configured, ref T fallback) where T : ScriptableObject
        {
            if (configured != null) return configured;
            if (fallback == null) fallback = ScriptableObject.CreateInstance<T>();
            return fallback;
        }

        /// <summary>Applies the global parts of the tuning (item colours and values). Called by Boot once the game's content is in.</summary>
        public static void Apply()
        {
            ItemCatalog.Configure(Items.Colors, Items.PointsPerCell);
            ItemCatalog.DiamondValueCells = Items.Gadgets.DiamondValueCells;
            ItemCatalog.ConfigureLoot(Level.Loot.Table);
        }

        /// <summary>Use another root (tests, A/B balance); null returns to the game config (<see cref="GameConfig.Load"/>).</summary>
        public static void Use(GameConfig root)
        {
            s_Root = root;
            s_Loaded = root != null;
            Apply();
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Root = default;
            s_Loaded = default;
            s_Player = default;
            s_Run = default;
            s_Level = default;
            s_Items = default;
            s_Audio = default;
            s_Perception = default;
            s_Styles = default;
            s_Meta = default;
        }
    }
}
