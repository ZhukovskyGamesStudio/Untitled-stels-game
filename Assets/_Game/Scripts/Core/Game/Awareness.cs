using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>What the team does that the house notices (each one raises its awareness by a share).</summary>
    public enum DangerEvent : byte { Alarm, Hack, Computer, Vault, Spotted }

    /// <summary>
    /// How aware the house is of the team, by its thresholds: calm (guards asleep on their docks), patrol (the guards are up
    /// and walking their rounds), search (the rounds turn into an active search for the team), full (armed guards come in
    /// through the street doors, the red zone's robots join the search).
    /// </summary>
    public enum AwarenessStage : byte { Calm, Patrol, Search, Full }

    /// <summary>
    /// Tuning of the house's awareness (RunConfig → Awareness): a meter 0..100 % that fills by itself over the house's time
    /// (bigger and later houses: their own time) and jumps with what the team does; the robots' behaviour follows its stage.
    /// </summary>
    [Serializable]
    public class AwarenessSettings
    {
        [Header("The house's time: how long the meter fills by itself, seconds")]
        [Tooltip("Seconds for a house of no floor area at the first depth (the floor area adds to it).")]
        [SerializeField] internal float BaseSeconds = 180f;
        [Tooltip("Seconds added for every 100 m² of the house's floor: a bigger house takes longer to become aware.")]
        [SerializeField] internal float SecondsPer100M2 = 16f;
        [Tooltip("Each depth of the run (house after house) takes this share off the time.")]
        [Range(0f, 0.5f)] [SerializeField] internal float ShrinkPerDepth = 0.05f;
        [Tooltip("The time never shrinks below this share of a first house's.")]
        [Range(0.1f, 1f)] [SerializeField] internal float ShrinkFloor = 0.6f;
        [Tooltip("The house's time never goes below / above these, seconds.")]
        [SerializeField] internal float MinSeconds = 240f, MaxSeconds = 900f;

        [Header("What raises the awareness, percent of the meter")]
        [Tooltip("An alarm (alarms a few seconds apart count once).")]
        [SerializeField] internal float AlarmPercent = 10f;
        [Tooltip("A robot or a device hacked (by hand or from a terminal).")]
        [SerializeField] internal float HackPercent = 4f;
        [Tooltip("A computer actively used: a door unlocked from a terminal, a vault console solved, a charging room's dial turned (sitting down at one is nothing; a hack from the hacking terminal counts as a hack).")]
        [SerializeField] internal float ComputerPercent = 3f;
        [Tooltip("The same computer counts again only after this many seconds.")]
        [SerializeField] internal float ComputerCooldown = 20f;
        [Tooltip("The big vault opened.")]
        [SerializeField] internal float VaultPercent = 15f;
        [Tooltip("A player spotted by one of the house's robots (a servant: the renegades are not part of the house).")]
        [SerializeField] internal float SpottedPercent = 2f;
        [Tooltip("The same robot's spotting counts again only after this many seconds.")]
        [SerializeField] internal float SpottedCooldown = 20f;

        [Header("Stages, percent of the meter")]
        [Tooltip("From here the guards leave their charging docks and walk their rounds.")]
        [Range(0f, 100f)] public float PatrolAt = 30f;
        [Tooltip("From here the rounds turn into an active search for the team.")]
        [Range(0f, 100f)] public float SearchAt = 70f;

        [Header("Active search")]
        [Tooltip("A searching robot's next spot is a patrol point this near a player, metres (0: anywhere in the house).")]
        public float SearchRadius = 18f;
        [Tooltip("Its pauses at those spots are this share of a patrol's.")]
        [Range(0.1f, 1f)] public float SearchPauseShare = 0.5f;

        [Header("Full awareness")]
        [Tooltip("Armed guards that come in through the street doors once the meter is full.")]
        [SerializeField] internal int ArmedGuards = 3;
        [Tooltip("Seconds between them.")]
        [SerializeField] internal float ArmedEvery = 4f;
    }

    /// <summary>The rules of the house's awareness (pure, unit tested).</summary>
    public static class Awareness
    {
        /// <summary>
        /// The house's time, seconds: how long the meter takes to fill by itself — longer for a bigger house, shorter house by
        /// house (<paramref name="depth"/>: 0 for the run's first house).
        /// </summary>
        public static float HouseTime(float floorArea, int depth, AwarenessSettings s)
        {
            float raw = s.BaseSeconds + s.SecondsPer100M2 * Mathf.Max(0f, floorArea) / 100f;
            float share = Mathf.Max(s.ShrinkFloor, 1f - s.ShrinkPerDepth * Mathf.Max(0, depth));
            return Mathf.Clamp(raw * share, Mathf.Max(1f, s.MinSeconds), Mathf.Max(s.MinSeconds, s.MaxSeconds));
        }

        /// <summary>
        /// The house's clock runs: it <paramref name="startedAt"/> some server time, 0 — nobody has come up yet. What the team does
        /// moves the start back (<see cref="Jump"/>), before the session's own beginning too: a negative start is a clock like any other.
        /// </summary>
        public static bool Runs(double startedAt) => startedAt != 0;

        /// <summary>Seconds on the house's clock (0 while it does not run).</summary>
        public static float Clock(double startedAt, double now) => Runs(startedAt) ? Mathf.Max(0f, (float)(now - startedAt)) : 0f;

        /// <summary>The start of a clock that jumps <paramref name="seconds"/> forward (never the 0 of one that does not run).</summary>
        public static double Jump(double startedAt, float seconds)
        {
            double to = startedAt - seconds;
            return Runs(to) ? to : -0.001;
        }

        /// <summary>The meter, 0..100, after <paramref name="clock"/> seconds on the house's clock (events move the clock forward).</summary>
        public static float Percent(float clock, float houseTime) => houseTime <= 0f ? 0f : Mathf.Clamp(100f * clock / houseTime, 0f, 100f);

        /// <summary>How far the house's clock jumps for an event: its share of the house's time, seconds.</summary>
        public static float Seconds(DangerEvent e, float houseTime, AwarenessSettings s) => Mathf.Max(0f, PercentOf(e, s)) * houseTime / 100f;

        /// <summary>The share of the meter an event fills, percent.</summary>
        public static float PercentOf(DangerEvent e, AwarenessSettings s) => e switch
        {
            DangerEvent.Alarm => s.AlarmPercent,
            DangerEvent.Hack => s.HackPercent,
            DangerEvent.Computer => s.ComputerPercent,
            DangerEvent.Vault => s.VaultPercent,
            DangerEvent.Spotted => s.SpottedPercent,
            _ => 0f,
        };

        /// <summary>The stage of a meter of <paramref name="percent"/>.</summary>
        public static AwarenessStage Stage(float percent, AwarenessSettings s) =>
            percent >= 100f ? AwarenessStage.Full : percent >= s.SearchAt ? AwarenessStage.Search : percent >= s.PatrolAt ? AwarenessStage.Patrol : AwarenessStage.Calm;

        /// <summary>
        /// The stage that gets a robot of zone <paramref name="zone"/> up from its charging dock for good: the red zone's sleepers
        /// at full awareness, the others (the guards) at patrol.
        /// </summary>
        public static AwarenessStage WakesAt(DangerZone zone) => zone == DangerZone.Red ? AwarenessStage.Full : AwarenessStage.Patrol;

        /// <summary>
        /// A servant of zone <paramref name="zone"/> searches actively at <paramref name="stage"/>: from search on, but the red
        /// zone's robots only at full awareness (until then they keep to their rooms).
        /// </summary>
        public static bool Searches(DangerZone zone, AwarenessStage stage) =>
            stage >= AwarenessStage.Search && (zone != DangerZone.Red || stage >= AwarenessStage.Full);

        /// <summary>How many armed guards have come <paramref name="sinceFull"/> seconds after the meter filled (−1: not full).</summary>
        public static int ArmedDue(float sinceFull, AwarenessSettings s)
        {
            if (sinceFull < 0f || s.ArmedGuards <= 0) return 0;
            return Mathf.Min(s.ArmedGuards, 1 + Mathf.FloorToInt(sinceFull / Mathf.Max(0.1f, s.ArmedEvery)));
        }

        /// <summary>The same computer counts again (<see cref="AwarenessSettings.ComputerCooldown"/>): last counted at <paramref name="last"/> (−∞: never).</summary>
        public static bool ComputerCounts(float last, float now, AwarenessSettings s) => now - last >= s.ComputerCooldown;

        /// <summary>The same robot's spotting counts again (<see cref="AwarenessSettings.SpottedCooldown"/>): last counted at <paramref name="last"/> (−∞: never).</summary>
        public static bool SpottingCounts(float last, float now, AwarenessSettings s) => now - last >= s.SpottedCooldown;

        /// <summary>A robot of <paramref name="faction"/> tells the house what it notices: the servants do, the renegades are not part of it.</summary>
        public static bool TellsTheHouse(Faction faction) => faction != Faction.Renegade;
    }
}
