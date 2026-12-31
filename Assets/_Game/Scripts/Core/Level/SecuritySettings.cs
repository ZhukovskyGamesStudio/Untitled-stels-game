using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>Tuning of the guards (LevelConfig): how many robots, devices, cameras and lasers per house.</summary>
    [System.Serializable]
    public class SecuritySettings
    {
        [Tooltip("Guards at all: off = no robots, devices, cameras, lasers or terminals in the house (a quiet test level).")]
        public bool Enemies = true;

        [Header("Robots by zone: so many per 1000 m² of that zone's floor")]
        [Tooltip("Robots on top of the zones' counts (they go to the yellow rooms).")]
        public int Robots = 0;
        [Tooltip("The green rooms' staff (workers, sweepers, wardens, repairmen…) per 1000 m² of green floor: the living part looks busy, " +
                 "so the team hides from the start. Not by the team; the house's number adds GreenPer1000PerHouse.")]
        [SerializeField] internal float GreenPer1000 = 5f, GreenPer1000PerHouse = 0f;
        [Tooltip("Robots of the yellow rooms per 1000 m² of yellow floor, + so many more with every house; times ByPlayers for the team.")]
        [SerializeField] internal float YellowPer1000 = 2f, YellowPer1000PerHouse = 0.4f;
        [Tooltip("Robots of the red rooms per 1000 m² of red floor, + so many more with every house; times ByPlayers for the team.")]
        [SerializeField] internal float RedPer1000 = 3f, RedPer1000PerHouse = 0.6f;
        [Tooltip("Robots keep to the rooms deep inside: the deepest room is (1 + this) times as likely as one by the lobby (RoomDepth).")]
        [SerializeField] internal float DeepRoomWeight = 2f;
        public int Devices = 0;
        [SerializeField] internal float DevicesPer1000 = 0f, DevicesPer1000PerHouse = 0.17f;
        public int Cameras = 1;
        [SerializeField] internal float CamerasPer1000 = 0f, CamerasPer1000PerHouse = 0.17f;
        [SerializeField] internal int Lasers = 0;
        [SerializeField] internal float LasersPer1000 = 0f, LasersPer1000PerHouse = 0.17f;
        [Tooltip("The counts above by team size (1, 2, 3, 4, 5, 6 players; the last repeats).")]
        [SerializeField] internal float[] ByPlayers = { 1f, 1.15f, 1.3f, 1.45f, 1.6f, 1.75f };

        /// <summary>The run's difficulty on the counts by floor area (<see cref="For"/>; the green staff aside).</summary>
        [System.NonSerialized] float m_Guards = 1f;

        /// <summary>These settings for a run's terms: its difficulty's share of guards, the kinds it leaves out gone from the roster.</summary>
        public SecuritySettings For(Stealth.Game.RunTerms terms, Stealth.Game.DifficultyShare share)
        {
            var s = (SecuritySettings)MemberwiseClone();
            s.m_Guards = share.Guards;
            if (terms.NoSpiders) s.Roster = Roster.Without(RobotKind.Spider);
            return s;
        }

        /// <summary>A count for a house (pure): the base and its share of the floor area, by the house's number and <paramref name="share"/>.</summary>
        static int CountFor(int count, float per1000, float perHouse, float area, int house, float share) =>
            count + Mathf.RoundToInt(area / 1000f * (per1000 + perHouse * Mathf.Max(0, house)) * share);

        /// <summary>What the team's size and the run's difficulty make of the guards' counts.</summary>
        float GuardShare(int players) => TeamShare.Of(ByPlayers, players) * m_Guards;

        /// <summary>
        /// The robots a zone gets (pure): its share of its own floor area, more with every house; the yellow and red ones also by
        /// the team (the green staff only make the house look lived in). The base <see cref="Robots"/> goes to the yellow zone.
        /// </summary>
        public int RobotsIn(DangerZone zone, float zoneArea, int house, int players) => zone switch
        {
            DangerZone.Green => CountFor(0, GreenPer1000, GreenPer1000PerHouse, zoneArea, house, 1f),
            DangerZone.Yellow => CountFor(Robots, YellowPer1000, YellowPer1000PerHouse, zoneArea, house, GuardShare(players)),
            DangerZone.Red => CountFor(0, RedPer1000, RedPer1000PerHouse, zoneArea, house, GuardShare(players)),
            _ => 0,
        };
        public int DevicesFor(float area, int house, int players) => CountFor(Devices, DevicesPer1000, DevicesPer1000PerHouse, area, house, GuardShare(players));
        public int CamerasFor(float area, int house, int players) => CountFor(Cameras, CamerasPer1000, CamerasPer1000PerHouse, area, house, GuardShare(players));
        public int LasersFor(float area, int house, int players) => CountFor(Lasers, LasersPer1000, LasersPer1000PerHouse, area, house, GuardShare(players));

        [Tooltip("House (0-based) from which lasers can move up and down.")]
        [SerializeField] internal int MovingLasersFromHouse = 2;

        [Header("Docked guards and traps")]
        [Tooltip("Guards resting in the charging room, at least (more come from the roster).")]
        [SerializeField] internal int SleepingGuards = 2;
        [Tooltip("Traps on the valuable rooms (Wards).")]
        [SerializeField] internal WardSettings Wards = new();

        [Header("Terminals")]
        [Tooltip("Desks turned into a terminal that shows the house's cameras (only in houses with cameras).")]
        [SerializeField] internal int CameraTerminals = 1;
        [Tooltip("Desks turned into a terminal that hacks robots and devices from afar.")]
        [SerializeField] internal int HackTerminals = 1;
        [Tooltip("Desks turned into a map terminal: sitting at it shows the whole building — floors, players, robots, traps, the ways in and out, " +
                 "the storage room and the other terminals (the HUD has no map of its own). Spread out: each the furthest desk from the terminals before it.")]
        [SerializeField] internal int MapTerminals = 2;
        [Tooltip("Zones a camera terminal may stand in (no desk left there: anywhere).")]
        [SerializeField] internal ZoneMask CameraTerminalZones = ZoneMask.Yellow;
        [Tooltip("Zones a hacking terminal may stand in (no desk left there: anywhere).")]
        [SerializeField] internal ZoneMask HackTerminalZones = ZoneMask.Yellow;
        [Tooltip("Zones a map terminal may stand in (no desk left there: anywhere).")]
        [SerializeField] internal ZoneMask MapTerminalZones = ZoneMask.Yellow;
        [Tooltip("Zones the storage room's door terminal may stand in (no desk left there: anywhere).")]
        [SerializeField] internal ZoneMask DoorTerminalZones = ZoneMask.Yellow;
        [Tooltip("Zones a charging room's overload terminal may stand in (one per charging room; none there: that room has none).")]
        [SerializeField] internal ZoneMask OverloadTerminalZones = ZoneMask.Red;
        [Tooltip("The robots' charging rooms: how many in which zone, how big.")]
        public ChargingSettings Charging = new();

        /// <summary>The zones a terminal of this kind may stand in.</summary>
        public ZoneMask ZonesOf(TerminalKind kind) => kind switch
        {
            TerminalKind.Cameras => CameraTerminalZones,
            TerminalKind.Hacking => HackTerminalZones,
            TerminalKind.Map => MapTerminalZones,
            TerminalKind.Overload => OverloadTerminalZones,
            _ => DoorTerminalZones,
        };

        [Header("Who")]
        public RosterSettings Roster = new();

        [Header("Danger zones")]
        public DangerSettings Danger = new();

        [Header("Robots called to a spot")]
        public Stealth.Enemies.BackupSettings Backup = new();
    }

    /// <summary>A multiplier by the team's size (1, 2, 3, 4… players; the last entry repeats).</summary>
    public static class TeamShare
    {
        public static float Of(float[] byPlayers, int players) =>
            byPlayers == null || byPlayers.Length == 0 ? 1f : byPlayers[Mathf.Clamp(players - 1, 0, byPlayers.Length - 1)];
    }
}
