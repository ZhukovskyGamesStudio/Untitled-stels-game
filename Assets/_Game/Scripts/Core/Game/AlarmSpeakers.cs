using System;
using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// How an alarm sounds and spreads (RunConfig → Alarm sound): the siren of whatever raised it and the house's speakers on
    /// that floor; both are real noises the robots with ears hear.
    /// </summary>
    [Serializable]
    public class AlarmSoundSettings
    {
        [Tooltip("Share of the rooms that are not corridors, halls or lobbies with a speaker under the ceiling (those always have one).")]
        [Range(0f, 1f)] [SerializeField] internal float SpeakerShare = 0.35f;
        [Tooltip("The siren of what raised the alarm is a noise this loud for the robots, metres (as a step's radius).")]
        public float SirenNoise = 14f;
        [Tooltip("Each speaker of the alarm's floor is a noise this loud, metres.")]
        public float SpeakerNoise = 10f;
        [Tooltip("Seconds between two of those noises while the alarm lasts.")]
        public float NoiseEvery = 1f;
    }

    /// <summary>A speaker of the house's alarm: its floor and where it hangs.</summary>
    public readonly struct AlarmSpeaker
    {
        public readonly int Floor;
        public readonly Vector3 Position;
        public AlarmSpeaker(int floor, Vector3 position) { Floor = floor; Position = position; }
    }

    /// <summary>Where the house's alarm speakers hang and which floor an alarm sounds on (pure, unit tested).</summary>
    public static class AlarmSpeakers
    {
        /// <summary>How far under the ceiling a speaker hangs, metres.</summary>
        public const float BelowCeiling = 0.3f;

        /// <summary>
        /// The house's speakers: one in every corridor, hall and lobby, one in <see cref="AlarmSoundSettings.SpeakerShare"/>
        /// of the other rooms (by the house's seed), and at least one on every floor (its biggest room), each in the middle
        /// of its room under the ceiling.
        /// </summary>
        public static List<AlarmSpeaker> Plan(HousePlan plan, int seed, AlarmSoundSettings s)
        {
            var list = new List<AlarmSpeaker>();
            if (plan == null) return list;
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.AlarmSpeakers, 0));
            var floors = new HashSet<int>();
            var biggest = new Dictionary<int, PlanRoom>();
            foreach (var r in plan.Rooms)
            {
                bool always = r.Type is RoomType.Corridor or RoomType.Hall or RoomType.Lobby;
                bool roll = rng.NextDouble() < s.SpeakerShare; // (drawn for every room: the stream does not shift with the room's type)
                if (!biggest.TryGetValue(r.Floor, out var big) || r.Area > big.Area) biggest[r.Floor] = r;
                if (!always && !roll) continue;
                list.Add(At(r));
                floors.Add(r.Floor);
            }
            foreach (var kv in biggest)
                if (!floors.Contains(kv.Key)) list.Add(At(kv.Value));
            return list;
        }

        static AlarmSpeaker At(PlanRoom r) =>
            new(r.Floor, new Vector3(r.Center.x, LevelLayout.FloorY(r.Floor) + LevelMetrics.WallHeight - BelowCeiling, r.Center.z));

        /// <summary>
        /// The floor an alarm raised at <paramref name="at"/> sounds on: its own — one between two floors (on the stairs)
        /// takes the lower until 0.75 m short of the upper's level (<see cref="LevelLayout.FloorOf"/>) — within the house's floors.
        /// </summary>
        public static int FloorOf(Vector3 at, int floors) => Mathf.Clamp(LevelLayout.FloorOf(at.y), 0, Mathf.Max(0, floors - 1));
    }
}
