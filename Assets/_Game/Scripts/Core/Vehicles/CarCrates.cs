using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The car's crates (pure, unit tested): a stack of them by the workbench, the team's store for the whole run
    /// (<see cref="Game.GameManager.Crates"/>), each a grid of its own (<see cref="Columns"/> × <see cref="Rows"/>). One
    /// always stands there; the trunk upgrade stacks one more on it with each level (<see cref="CountAt"/>; the user,
    /// 2026-12-18: crates in place of the shelves, whose cells lay in the world).
    /// </summary>
    public static class CarCrates
    {
        /// <summary>All the crates the trunk's last level has.</summary>
        public const int Count = 4;
        /// <summary>A crate's grid: as the workbench's (its panel's size, not tuning).</summary>
        public const int Columns = 4, Rows = 4;

        /// <summary>How many crates the stack has at this trunk level: one, and one more with each level.</summary>
        public static int CountAt(int trunkLevel) => Mathf.Clamp(1 + trunkLevel, 1, Count);

        /// <summary>The crate of this number stands in the stack at this trunk level.</summary>
        public static bool Fitted(int crate, int trunkLevel) => crate >= 0 && crate < CountAt(trunkLevel);

        /// <summary>The workbench's number among the car's grids a thing moves between (no crate has it).</summary>
        public const int Bench = 15;

        /// <summary>A move between two of the car's grids (crates, <see cref="Bench"/>) as one number: the source × 16 + the target.</summary>
        public static int Pair(int from, int to) => (from & 0x0F) << 4 | to & 0x0F;

        /// <summary>The source and the target of a <see cref="Pair"/>.</summary>
        public static (int from, int to) Unpair(int pair) => (pair >> 4 & 0x0F, pair & 0x0F);
    }
}
