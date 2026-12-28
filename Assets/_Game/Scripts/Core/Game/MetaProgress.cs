using System;

namespace Stealth.Game
{
    /// <summary>The camp's buildings (Docs/Metaprogression.md): each grows from its own all-time counter.</summary>
    public enum CampBuilding : byte
    {
        /// <summary>The crew room's rig: grows from houses cleared, opens the classes.</summary>
        Hr,
        /// <summary>The Supplies (the dispenser): grows from items burned in the engine, opens the start items.</summary>
        Storehouse,
        /// <summary>The barracks: grow from people rescued, open the stalls in the sewers under the houses.</summary>
        Barracks,
        /// <summary>The reactor (the story): grows from the parts handed to the courier.</summary>
        Reactor,
        /// <summary>The radio station: grows from big vaults opened, opens the radios (<see cref="Stealth.Audio.RadioKind"/>).</summary>
        Radio,
    }

    /// <summary>
    /// The camp's progress over all runs: a counter for each building, one per <see cref="CampBuilding"/>, and how far the board has already
    /// shown each building as new. Owned by the host (saved by <see cref="MetaSave"/>), replicated to the others; the levels
    /// are never stored, <see cref="MetaRules"/> derives them from the counters and the thresholds of the config.
    /// </summary>
    public sealed class MetaProgress
    {
        /// <summary>How many buildings (and counters) the camp has.</summary>
        public const int BuildingCount = 5;

        readonly int[] m_Counts = new int[BuildingCount];
        readonly int[] m_Seen = new int[BuildingCount];

        /// <summary>Changes on every counter or seen-level change: the host saves, the network twin pushes.</summary>
        public int Version { get; private set; }

        /// <summary>The counter that grows <paramref name="building"/>.</summary>
        public int Count(CampBuilding building) => m_Counts[(int)building];

        /// <summary>The level of <paramref name="building"/> the camp's board has already shown as new.</summary>
        public int Seen(CampBuilding building) => m_Seen[(int)building];

        /// <summary>The team got to the next house.</summary>
        public void HouseCleared() => Add(CampBuilding.Hr, 1);

        /// <summary>Items went into the car's engine.</summary>
        public void ItemsBurned(int count) => Add(CampBuilding.Storehouse, count);

        /// <summary>A person was rescued (a hostage's cage opened).</summary>
        public void PersonRescued() => Add(CampBuilding.Barracks, 1);

        /// <summary>The courier took a reactor part.</summary>
        public void PartDelivered() => Add(CampBuilding.Reactor, 1);

        /// <summary>A house's big vault was opened.</summary>
        public void VaultOpened() => Add(CampBuilding.Radio, 1);

        /// <summary>Adds to a counter (never below zero, never past int.MaxValue).</summary>
        public void Add(CampBuilding building, int count)
        {
            if (count == 0) return;
            int i = (int)building;
            long next = Math.Clamp((long)m_Counts[i] + count, 0, int.MaxValue);
            if (next == m_Counts[i]) return;
            m_Counts[i] = (int)next;
            Version++;
        }

        /// <summary>Sets a counter outright (the cheat panel, the save file).</summary>
        public void Set(CampBuilding building, int count)
        {
            count = Math.Max(0, count);
            if (m_Counts[(int)building] == count) return;
            m_Counts[(int)building] = count;
            Version++;
        }

        /// <summary>The board has shown <paramref name="building"/> as new up to <paramref name="level"/>.</summary>
        public void MarkSeen(CampBuilding building, int level)
        {
            level = Math.Max(0, level);
            if (m_Seen[(int)building] == level) return;
            m_Seen[(int)building] = level;
            Version++;
        }

        /// <summary>Everything back to nothing (a reset of the camp).</summary>
        public void Clear()
        {
            Array.Clear(m_Counts, 0, BuildingCount);
            Array.Clear(m_Seen, 0, BuildingCount);
            Version++;
        }

        /// <summary>The state for the network: the counters, then the seen levels.</summary>
        public int[] Pack()
        {
            var packed = new int[BuildingCount * 2];
            Array.Copy(m_Counts, 0, packed, 0, BuildingCount);
            Array.Copy(m_Seen, 0, packed, BuildingCount, BuildingCount);
            return packed;
        }

        /// <summary>Client: the host's state (<see cref="Pack"/>); a short or empty array leaves the rest at zero.</summary>
        public void Apply(int[] packed)
        {
            for (int i = 0; i < BuildingCount; i++)
            {
                Set((CampBuilding)i, packed != null && i < packed.Length ? packed[i] : 0);
                MarkSeen((CampBuilding)i, packed != null && BuildingCount + i < packed.Length ? packed[BuildingCount + i] : 0);
            }
        }
    }
}
