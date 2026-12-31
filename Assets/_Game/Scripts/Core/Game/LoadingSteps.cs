using System;

namespace Stealth.Game
{
    /// <summary>What the game does before its menu, in order (Boot).</summary>
    public enum BootStep { Content, Shaders, Screens }

    /// <summary>What is done to put up a place behind the loading screen, in order (a house: all of it on the server).</summary>
    public enum HouseStep
    {
        /// <summary>The server is at it, this peer waits for its word.</summary>
        Waiting,
        Despawn, Plan, Furniture, Look, Clear, Slabs, Windows, Walls, Lights, Doors, Batching, City, Utilities, Props, Style, NavSources, NavBake, Content,
        /// <summary>The house stands; its bounce light is being solved.</summary>
        Light,
    }

    /// <summary>
    /// How far a loading bar stands (pure, unit tested): every step takes the part of the bar it takes of the time, by the
    /// seconds it usually lasts. A step that can tell how much of it is done says so; one that cannot creeps — quick at
    /// first, never quite at its end — so the bar keeps moving on a slower computer and never stands full too early.
    /// </summary>
    public static class LoadingSteps
    {
        /// <summary>The seconds each <see cref="BootStep"/> usually takes (after the content is on its way).</summary>
        static readonly float[] s_Boot = { 8f, 1f, 0.6f };

        /// <summary>The seconds each <see cref="HouseStep"/> usually takes (play logs of December 2026).</summary>
        static readonly float[] s_House =
        {
            1.5f, 0.1f, 0.6f, 0.4f, 0.5f, 0.1f, 0.2f, 0.05f, 0.25f, 0.15f, 0.25f, 0.2f, 0.6f, 0.1f, 0.5f, 1.8f, 0.2f, 0.4f, 0.4f, 3.5f,
        };

        /// <summary>The share of the bar reached in <paramref name="step"/>, <paramref name="done"/> of it done (0..1).</summary>
        public static float Reached(BootStep step, float done) => Reached(s_Boot, 0, s_Boot.Length - 1, (int)step, done);

        /// <summary>The same for a place that takes the steps from <paramref name="first"/> to <paramref name="last"/>, <paramref name="seconds"/> in this one.</summary>
        public static float Reached(HouseStep first, HouseStep last, HouseStep step, float seconds) =>
            Reached(s_House, (int)first, (int)last, (int)step, Creep(seconds, s_House[(int)step]));

        /// <summary>The share of a step done after <paramref name="seconds"/>, when all that is known is how long it usually takes.</summary>
        public static float Creep(float seconds, float usual) => seconds <= 0f ? 0f : 1f - (float)Math.Exp(-1.5 * seconds / usual);

        /// <summary>The bar shown, gliding after the one reached; it never goes back (<paramref name="rate"/>: how fast it closes in, a second).</summary>
        public static float Glide(float shown, float reached, float dt, float rate = 8f) =>
            reached <= shown ? shown : shown + (reached - shown) * (1f - (float)Math.Exp(-rate * Math.Max(0f, dt)));

        static float Reached(float[] seconds, int first, int last, int step, float done)
        {
            if (step < first) return 0f;
            if (step > last) return 1f;
            float all = 0f, before = 0f;
            for (int i = first; i <= last; i++)
            {
                all += seconds[i];
                if (i < step) before += seconds[i];
            }
            return (before + seconds[step] * Math.Clamp(done, 0f, 1f)) / all;
        }

        /// <summary>What a step is, for the log of slow steps.</summary>
        public static string Text(HouseStep step) => step switch
        {
            HouseStep.Waiting => "waiting for the server",
            HouseStep.Despawn => "the old house's things despawned",
            HouseStep.Plan => "the plan (generated in the background, else here)",
            HouseStep.Furniture => "the house's own furniture: loading",
            HouseStep.Look => "the house's look, model families and scans: loading",
            HouseStep.Clear => "the house before taken down",
            HouseStep.Slabs => "house: slabs, roof, ground",
            HouseStep.Windows => "house: window cuts",
            HouseStep.Walls => "house: walls",
            HouseStep.Lights => "house: lights, stairs",
            HouseStep.Doors => "house: doors, consoles, facade",
            HouseStep.Batching => "house: static batching",
            HouseStep.City => "house: city",
            HouseStep.Utilities => "house: utilities, switches",
            HouseStep.Props => "house: props",
            HouseStep.Style => "style: dressing, architecture, merging",
            HouseStep.NavSources => "navmesh: sources gathered a piece at a time",
            HouseStep.NavBake => "navmesh: baking on worker threads",
            HouseStep.Content => "the house's content spawned (robots, loot)",
            HouseStep.Light => "the house's light solved",
            _ => throw new ArgumentOutOfRangeException(nameof(step)),
        };
    }
}
