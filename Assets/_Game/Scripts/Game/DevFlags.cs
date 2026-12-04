using Stealth.Player;

namespace Stealth.Game
{
    /// <summary>
    /// Every test / debug hook in one place. Set only by <see cref="DevAutomation"/> (command line) and tests;
    /// in normal play they all keep their defaults.
    /// </summary>
    public static class DevFlags
    {
        /// <summary>Seed for the next level (0 = random). Consumed once.</summary>
        public static int ForcedSeed;
        /// <summary>Every staircase shows this look (StairStyle index), −1 = the one its family and seed pick (autopilot "floors").</summary>
        public static int ForcedStairStyle = -1;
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
        /// <summary>The rooms' reflection probes take no pictures and are off (the spikes scenario measures what they cost).</summary>
        public static bool NoRoomProbes;
        /// <summary>No room lamp casts a shadow (the spikes scenario measures what the lamps' shadow maps cost).</summary>
        public static bool NoLampShadows;
        /// <summary>The local player's flashlight shines as if switched on (perf scenarios: what the beam's shadow map costs).</summary>
        public static bool ForceFlashlight;
        /// <summary>The lamps' shadow budget instead of LightBudget.Budget, 0 = the game's (perf scenarios compare budgets).</summary>
        public static float ShadowBudget;
        /// <summary>The models' baked maps packed this many levels down whatever the texture size, −1 = as the size says (finding what the size changes).</summary>
        public static int ShapeSkip = -1;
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

        public static void Reset()
        {
            SkipPicking = false;
            DefaultSettings = false;
            CampFile = null;
            ForcedSeed = 0;
            ForcedLevel = 0;
            Peaceful = false;
            FreezeRobots = false;
            HoldRobots = false;
            NoRoomProbes = false;
            NoLampShadows = false;
            ForceFlashlight = false;
            ShadowBudget = 0f;
            ShapeSkip = -1;
            Mute = false;
            Autopilot = null;
            AutoInteract = false;
            ForceHandsMode = false;
            SkipGracePeriod = false;
            BlindRobots = false;
            FriendLobbiesOverride = null;
            CarInput = null;
        }
    }
}
