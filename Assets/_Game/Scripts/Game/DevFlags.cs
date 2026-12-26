using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Every test / debug hook in one place. Set only by the autopilot (DevAutomation, Stealth.Dev: command line) and tests;
    /// in normal play they all keep their defaults. The game only reads them (a flag used once is taken: TakeSeed, TakeLevel —
    /// DevFlagsTests); entering Play puts every one back (the editor does not reload the code).
    /// </summary>
    public static class DevFlags
    {
        /// <summary>The autopilot runs (-autotest): its scenarios use the cheats in a release player too (<see cref="BuildVariants.HasCheats"/>).</summary>
        public static bool AutotestCheats;
        /// <summary>Seed for the next level (0 = random). Consumed once.</summary>
        public static int ForcedSeed;
        /// <summary>Every staircase shows this look (StairStyle index), −1 = the one its family and seed pick (autopilot "floors").</summary>
        public static int ForcedStairStyle = -1;
        /// <summary>The time every house is visited at (-1: by its seed; 0 night, 1 day — <see cref="Stealth.Level.DayTime"/>).</summary>
        public static int ForcedTime = -1;
        /// <summary>Without the models' baked maps, the 2K scans read a level down (a measurement compares them; once a player's setting).</summary>
        public static bool OldTextures;
        /// <summary>The stash board over the hatch stays hidden (autopilot "gallery": robots are shown right behind it).</summary>
        public static bool HideStashBoard;
        /// <summary>Start the run at this level index. Consumed once.</summary>
        public static int ForcedLevel;
        /// <summary>Start the run right in the first house instead of the sewer (autopilot scenarios).</summary>
        public static bool StartInHouse;
        /// <summary>Robots and sensors ignore players (UI screenshots).</summary>
        public static bool Peaceful;
        /// <summary>Robots stand still (gallery screenshots).</summary>
        public static bool FreezeRobots;
        /// <summary>Robots sense and decide but stay where they are (measuring detection times).</summary>
        public static bool HoldRobots;
        /// <summary>No sound at all (autotests run next to a working developer; -autotest-sound turns it back on).</summary>
        public static bool Mute;
        /// <summary>Replaces keyboard / mouse input of the local player.</summary>
        public static PlayerInputState? Autopilot;
        /// <summary>Behave as if E is held.</summary>
        public static bool AutoInteract;
        /// <summary>Behave as if Tab is held (hands mode, cursor visible).</summary>
        public static bool ForceHandsMode;
        /// <summary>No sight rays and no light on players are worked out: nothing is seen (the perf scenario measures what they cost).</summary>
        public static bool BlindRobots;
        /// <summary>The working lights of the equipment (EquipmentLight: bench strips, lit cabinets) are off: the picture without them.</summary>
        public static bool NoEquipmentLights;
        /// <summary>The rooms' reflection probes take no pictures and are off (the spikes scenario measures what they cost).</summary>
        public static bool NoRoomProbes;
        /// <summary>No room lamp casts a shadow (the spikes scenario measures what the lamps' shadow maps cost).</summary>
        public static bool NoLampShadows;
        /// <summary>
        /// The house's lamp shadows baked into a grid of points as it is put up (Stealth.Level.LampBake; -lampbake n, set before the
        /// house is built): 0 none, the game as it is; 1 the light of a room's own ceiling fixtures takes its shadows from
        /// the grid; 2 the same and no lamp draws a shadow map (a fixture's light stops at the plan's walls instead) —
        /// what the frame would cost with every lamp shadow baked; 3 (step 3 of the render plan) the light through the
        /// doorways is baked too, by how far each door stands open, and no ceiling fixture draws a shadow map; 4 the same
        /// and what moves casts in small maps of our own, one face a fixture (Stealth.Level.MoverShadows); 5 (step 4) the
        /// same and no ceiling fixture is an engine light: the surfaces walk their room's fixtures, each a lit rectangle
        /// (Stealth.Level.LampFixtures).
        /// </summary>
        public static int LampBake;
        /// <summary>Rays a frame for the rooms whose baked lamp shadows are baked anew (-rebakerays n; 0: LampBake.RaysAFrame; -rebakerays all, here −1: no limit, a room at once).</summary>
        public static int RebakeRays;
        /// <summary>The standing lamps draw their static shadows themselves instead of leaving them to the cache (StillLamps; perf runs).</summary>
        public static bool LiveStillLamps;
        /// <summary>The ceiling grids' fixtures without a light of their own have no highlight (PanelLights; -perfoff carried, any run).</summary>
        public static bool NoCarriedRects;
        /// <summary>
        /// The engine's fog has no density: clear air for a scenario's far view. The fog itself is never switched off —
        /// the build holds no variants of the game's shaders without it (ShaderVariantRules).
        /// </summary>
        public static bool ClearAir;
        /// <summary>The local player's flashlight shines as if switched on (perf scenarios: what the beam's shadow map costs).</summary>
        public static bool ForceFlashlight;
        /// <summary>The lamps' shadow budget instead of LightBudget.Budget, 0 = the game's (perf scenarios compare budgets).</summary>
        public static float ShadowBudget;
        /// <summary>The models' baked maps packed this many levels down whatever the texture size, −1 = as the size says (finding what the size changes).</summary>
        public static int ShapeSkip = -1;
        /// <summary>Mipmap streaming off whatever the tuning says (-nostream: what streaming saves, measured against the same run without it).</summary>
        public static bool NoStreaming;
        /// <summary>The room lamps stay point lights whatever the tuning says (-pointlamps: the cost of the old lamps against the spots).</summary>
        public static bool PointLamps;
        /// <summary>The merged house casts its shadows a draw per material, not by its shadow meshes (-noshadowproxies: what they save).</summary>
        public static bool NoShadowProxies;
        /// <summary>Every shadowed light's soft-shadow filter (-softshadows low|medium|high; 0 = the pipeline's): what each costs the GPU.</summary>
        public static int SoftShadows;
        /// <summary>Room lamps draw their static shadows every frame, not from the cache (-noshadowcache: what it saves).</summary>
        public static bool NoShadowCache;
        /// <summary>
        /// A measurement has set the camera's smoothing and the renderer's passes itself: ScreenSmoothing leaves them as they are
        /// (it would put TAA and the FXAA pass back the next frame).
        /// </summary>
        public static bool PinnedPicture;
        /// <summary>
        /// A measurement has switched renderer passes off itself: ScreenSmoothing leaves the FXAA pass as it is, but still sets
        /// the camera's smoothing (PinnedPicture pins both).
        /// </summary>
        public static bool PinnedPasses;
        /// <summary>The shadow cache's merge depth test (-mergeztest N, a CompareFunction; 0 = the shader's): finding the right one.</summary>
        public static int MergeZTest;
        /// <summary>Sensors work from the first second of a house (robot checks).</summary>
        public static bool SkipGracePeriod;
        /// <summary>Show these friends' sessions in the main menu instead of asking Steam (menu screenshots).</summary>
        public static System.Collections.Generic.IReadOnlyList<FriendLobby> FriendLobbiesOverride;
        /// <summary>Replaces the driver's pedals and wheel (autopilot drives the car).</summary>
        public static Stealth.Vehicles.CarInput? CarInput;

        /// <summary>Players come into the camp without the start screen, as they are (the autopilot's runs).</summary>
        public static bool SkipPicking;
        /// <summary>The settings are the defaults, not what is saved on this machine, and are not saved (the autopilot's runs: the same picture on any day).</summary>
        public static bool DefaultSettings;
        /// <summary>The camp's save file (<see cref="MetaSave"/>): null — the host's own (<see cref="MetaSave.DefaultPath"/>), empty — none, the camp lives in memory only (the autopilot's runs: the player's camp untouched).</summary>
        public static string CampFile;

        /// <summary>The seed the next level is forced to (0: none), consumed: the flag is cleared.</summary>
        public static int TakeSeed()
        {
            int seed = ForcedSeed;
            ForcedSeed = 0;
            return seed;
        }

        /// <summary>The level index the run is forced to start at (0: none), consumed: the flag is cleared.</summary>
        public static int TakeLevel()
        {
            int level = ForcedLevel;
            ForcedLevel = 0;
            return level;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AutotestCheats = default;
            ForcedSeed = default;
            ForcedStairStyle = -1;
            ForcedTime = -1;
            NoEquipmentLights = default;
            OldTextures = default;
            HideStashBoard = default;
            ForcedLevel = default;
            StartInHouse = default;
            Peaceful = default;
            FreezeRobots = default;
            HoldRobots = default;
            Mute = default;
            Autopilot = default;
            AutoInteract = default;
            ForceHandsMode = default;
            BlindRobots = default;
            NoRoomProbes = default;
            NoLampShadows = default;
            LampBake = default;
            RebakeRays = default;
            LiveStillLamps = default;
            NoCarriedRects = default;
            ClearAir = default;
            ForceFlashlight = default;
            ShadowBudget = default;
            ShapeSkip = -1;
            NoStreaming = default;
            PointLamps = default;
            NoShadowProxies = default;
            SoftShadows = default;
            NoShadowCache = default;
            PinnedPicture = default;
            PinnedPasses = default;
            MergeZTest = default;
            SkipGracePeriod = default;
            FriendLobbiesOverride = default;
            CarInput = default;
            SkipPicking = default;
            DefaultSettings = default;
            CampFile = default;
        }
    }
}
