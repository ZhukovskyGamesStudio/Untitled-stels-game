using System.Collections.Generic;
using System.Linq;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>
    /// The houses of the rooms test level (<c>Data/Config/RoomsTest/Level.asset</c>), shared like the rest of
    /// <see cref="TestHouses"/>: apart from it because the level is a config asset (the Game layer), and TestHouses serves the Core tests too.
    /// </summary>
    public static class RoomsTestHouses
    {
        static Configs.LevelConfig s_RoomsTest;

        static Configs.LevelConfig RoomsTestLevel =>
            s_RoomsTest ??= UnityEditor.AssetDatabase.LoadAssetAtPath<Configs.LevelConfig>("Assets/_Game/Data/Config/RoomsTest/Level.asset");

        /// <summary>
        /// The k-th house of the rooms test (<c>Data/Config/RoomsTest/Level.asset</c>: one floor with every room type), house
        /// <paramref name="house"/> for a team of <paramref name="players"/>: the same houses for every test of that level.
        /// </summary>
        public static TestHouses.Spec RoomsTestSpec(int k, int house = 0, int players = 1) =>
            new TestHouses.Spec(HouseKinds.TestRoomsSeed(7919 * (k + 1) + house), house, RoomsTestLevel.Building, RoomsTestLevel.Security, players, RoomsTestLevel.Features);

        public static LevelLayout RoomsTest(int k, int house = 0, int players = 1) => TestHouses.Many(new[] { RoomsTestSpec(k, house, players) })[0];

        /// <summary>The first <paramref name="count"/> houses of the rooms test (house 0, one player), made at once.</summary>
        public static List<LevelLayout> RoomsTests(int count) => TestHouses.Many(Enumerable.Range(0, count).Select(k => RoomsTestSpec(k)));
    }
}
