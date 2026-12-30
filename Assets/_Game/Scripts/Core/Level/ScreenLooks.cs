using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a screen with nothing to show looks like (the house is empty at night). In the order of <see cref="LevelArt.Screens"/>: append only.</summary>
    public enum ScreenLook { Off, Static, Cracked, NoSignal, Boot }

    /// <summary>Whose screen it is: a television, a computer's monitor, a display of some other machine.</summary>
    public enum ScreenKind { Appliance, Tv, Computer }

    /// <summary>
    /// The look of the furniture's screens (pure): a house's TVs and monitors are not all one glowing blue panel — many are
    /// switched off (dark glass), a TV is left on with nothing but static, a computer waits at its boot menu or its monitor
    /// says it has no signal, some are broken (cracked glass). Chosen per piece from the house's seed, so every peer sees
    /// the same (LevelBuilder swaps the screen's material: <see cref="LevelArt.Screens"/>). Screens that are used —
    /// terminals, consoles — have their own pictures.
    /// </summary>
    public static class ScreenLooks
    {
        /// <summary>A glowing part smaller than this (its longest side, metres) is a display on an appliance, not a screen: it keeps its dim glow.</summary>
        public const float SmallScreen = 0.2f;

        static readonly HashSet<PropKind> Tvs = new()
        {
            PropKind.TvStand, PropKind.WardTv, PropKind.GamingCorner, PropKind.AvCredenza, PropKind.ArcadeMachine, PropKind.Pinball,
        };

        static readonly HashSet<PropKind> Computers = new()
        {
            PropKind.Desk, PropKind.ReceptionDesk, PropKind.StandingDesk, PropKind.SupervisorDesk, PropKind.ExecutiveDesk, PropKind.DoctorDesk,
            PropKind.NurseStationDesk, PropKind.ConsoleDesk, PropKind.MixingDesk, PropKind.LabBench, PropKind.MonitorWall, PropKind.AdvancedPc,
        };

        /// <summary>Pictures of small displays on their texture, columns and rows (Tools/Blender/machine_atlas.py DISPLAYS, in this order).</summary>
        public const int DisplayCols = 4, DisplayRows = 6;
        static readonly string[] Displays =
        {
            "synth", "clock", "program", "printer", "treadmill", "score", "vitals", "wave", "server", "power", "temp", "plain", "scan", "turnstile", "welder",
            "balance", "kiosk", "game", "rower", "bars", "paint", "plot", "print3d", "ok",
        };

        static readonly Dictionary<PropKind, string> Shows = new()
        {
            [PropKind.SynthStand] = "synth", [PropKind.Microwave] = "clock", [PropKind.Stove] = "clock", [PropKind.Dishwasher] = "program", [PropKind.WashingMachine] = "program",
            [PropKind.Copier] = "printer", [PropKind.Printer] = "printer", [PropKind.Treadmill] = "treadmill", [PropKind.ExerciseBike] = "treadmill", [PropKind.AirHockey] = "score",
            [PropKind.AnesthesiaMachine] = "vitals", [PropKind.CrashCart] = "vitals", [PropKind.ScopeCart] = "wave", [PropKind.RadioRack] = "wave",
            [PropKind.NetworkCabinet] = "server", [PropKind.TapeLibrary] = "server", [PropKind.UpsUnit] = "power", [PropKind.CracUnit] = "temp", [PropKind.CtScanner] = "scan",
            [PropKind.XrayMachine] = "scan", [PropKind.WeldingCart] = "welder", [PropKind.WheelBalancer] = "balance",
            [PropKind.InfoKiosk] = "kiosk", [PropKind.RowingMachine] = "rower", [PropKind.PaintRack] = "paint", [PropKind.Plotter] = "plot",
            [PropKind.Printer3d] = "print3d", [PropKind.SurgicalTable] = "ok", [PropKind.RobotTable] = "bars", [PropKind.MedTable] = "vitals",
            [PropKind.IcuBoom] = "vitals", [PropKind.IcuBed] = "vitals", [PropKind.Ventilator] = "wave", [PropKind.InfusionPole] = "program",
            [PropKind.EcgCart] = "vitals", [PropKind.UltrasoundMachine] = "scan",
        };

        /// <summary>The plain glow on the displays' texture: lamps, strips of light, rings — what is no display.</summary>
        public static int PlainDisplay => System.Array.IndexOf(Displays, "plain");

        /// <summary>Which picture this machine's display shows (its place on the texture), −1: it has no display of its own.</summary>
        public static int DisplayOf(PropKind kind) => Shows.TryGetValue(kind, out var name) ? System.Array.IndexOf(Displays, name) : -1;

        /// <summary>The display is off, by the piece's stream of the house's seed.</summary>
        public static bool DisplayDark(int seed) => (uint)seed % 100u < 30u;

        public static ScreenKind KindOf(PropKind kind) => Tvs.Contains(kind) ? ScreenKind.Tv : Computers.Contains(kind) ? ScreenKind.Computer : ScreenKind.Appliance;

        /// <summary>The piece's screens are used by the players: never switched off or broken; a display of its own still shows its picture.</summary>
        public static bool InUse(PropKind kind) => kind is PropKind.Terminal or PropKind.Programmer or PropKind.MedTable;

        /// <summary>The look of a piece's screens, from its own stream of the house's seed.</summary>
        public static ScreenLook Pick(int seed, ScreenKind kind)
        {
            int roll = (int)((uint)seed % 100u);
            return kind switch
            {
                ScreenKind.Tv => roll < 45 ? ScreenLook.Off : roll < 85 ? ScreenLook.Static : ScreenLook.Cracked,
                ScreenKind.Computer => roll < 35 ? ScreenLook.Off : roll < 62 ? ScreenLook.NoSignal : roll < 88 ? ScreenLook.Boot : ScreenLook.Cracked,
                _ => roll < 80 ? ScreenLook.Off : ScreenLook.Cracked,
            };
        }

        /// <summary>Where a screen's static is on its texture at a step (pure): it jumps about, never drifting one way.</summary>
        public static Vector2 Jump(int step)
        {
            float x = step * 0.61803398f, y = step * 0.75487766f;
            return new Vector2(x - Mathf.Floor(x), y - Mathf.Floor(y));
        }

        /// <summary>
        /// How far a monitor's "no signal" box stands off the screen's middle at a step, in screens (pure): it moves about, as
        /// monitors do so it does not burn in, its whole box (<see cref="BoxHalf"/>) staying on the screen.
        /// </summary>
        public static Vector2 Drift(int step)
        {
            var j = Jump(step);
            return new Vector2((j.x - 0.5f) * 2f * (0.5f - BoxHalf.x), (j.y - 0.5f) * 2f * (0.5f - BoxHalf.y));
        }

        /// <summary>Half the "no signal" box on its picture, in screens (Tools/Art/generate_screens.py screen_nosignal).</summary>
        public static readonly Vector2 BoxHalf = new(0.24f, 0.17f);
    }
}
