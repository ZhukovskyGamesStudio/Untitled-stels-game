using System;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>How hard a run is (chosen in the lobby, the same for the whole run). The numbers travel and are saved: new ones at the end.</summary>
    public enum Difficulty : byte { Normal, Easy, Hard }

    /// <summary>How long a run is (chosen in the lobby; how many houses each is — <see cref="RunSettings.HousesOf"/>). The numbers travel and are saved: new ones at the end.</summary>
    public enum RunLength : byte { Medium, Short, Long }

    /// <summary>What a difficulty changes, as shares of the normal run's numbers (RunConfig → Difficulty).</summary>
    [Serializable]
    public struct DifficultyShare
    {
        [Tooltip("The fuel every drive asks for.")]
        [SerializeField] internal float Quota;
        [Tooltip("The robots of the yellow and red rooms, the devices, cameras and lasers that come with the floor area (not the green rooms' harmless staff).")]
        [SerializeField] internal float Guards;
        [Tooltip("The time a house's awareness takes to fill by itself (more is easier).")]
        public float AwarenessTime;

        public DifficultyShare(float quota, float guards, float awarenessTime) => (Quota, Guards, AwarenessTime) = (quota, guards, awarenessTime);
    }

    /// <summary>
    /// What the host chose in the lobby for the whole run (pure): every peer builds its houses by them, so they travel with
    /// every house (<see cref="LevelInfo.Terms"/>). The default is a normal run with everything in it.
    /// </summary>
    public struct RunTerms : IEquatable<RunTerms>
    {
        /// <summary>The difficulties as the lobby steps through them, the easiest first.</summary>
        public static readonly Difficulty[] Difficulties = { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard };

        /// <summary>The lengths as the lobby steps through them, the shortest first.</summary>
        public static readonly RunLength[] Lengths = { RunLength.Short, RunLength.Medium, RunLength.Long };

        public Difficulty Difficulty;
        /// <summary>How many houses the run's route has.</summary>
        public RunLength Length;
        /// <summary>The arachnophobia mode: no spider in any house, so no web and no cocoon either.</summary>
        public bool NoSpiders;

        // the byte: the difficulty in the low four bits, the length in the next three, the spiders in the last
        const int SpidersBit = 1 << 7, LengthShift = 4, DifficultyMask = 0xF, LengthMask = 0x7;

        /// <summary>The terms in one byte (the network, the lobby's message).</summary>
        public byte Pack() => (byte)((int)Difficulty | (int)Length << LengthShift | (NoSpiders ? SpidersBit : 0));

        /// <summary>The terms of a byte; a difficulty or a length this build does not know is the usual one.</summary>
        public static RunTerms Unpack(byte packed)
        {
            var difficulty = (Difficulty)(packed & DifficultyMask);
            var length = (RunLength)(packed >> LengthShift & LengthMask);
            return new RunTerms
            {
                Difficulty = Array.IndexOf(Difficulties, difficulty) >= 0 ? difficulty : Difficulty.Normal,
                Length = Array.IndexOf(Lengths, length) >= 0 ? length : RunLength.Medium,
                NoSpiders = (packed & SpidersBit) != 0,
            };
        }

        /// <summary>The next difficulty after this one, round again from the hardest.</summary>
        public static Difficulty Next(Difficulty d) => Difficulties[(Array.IndexOf(Difficulties, d) + 1) % Difficulties.Length];

        /// <summary>The next length after this one, round again from the longest.</summary>
        public static RunLength Next(RunLength l) => Lengths[(Array.IndexOf(Lengths, l) + 1) % Lengths.Length];

        /// <summary>The difficulty's name for the player (a key).</summary>
        public static string NameKey(Difficulty d) => d switch
        {
            Difficulty.Easy => "lobby.difficulty_easy",
            Difficulty.Hard => "lobby.difficulty_hard",
            _ => "lobby.difficulty_normal",
        };

        public bool Equals(RunTerms o) => Difficulty == o.Difficulty && Length == o.Length && NoSpiders == o.NoSpiders;
    }
}
