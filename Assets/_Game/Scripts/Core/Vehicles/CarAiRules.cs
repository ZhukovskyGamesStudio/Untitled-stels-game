using Stealth.Game;

namespace Stealth.Vehicles
{
    /// <summary>What the Bunker's AI says over the van's terminal (<see cref="CarAiRules"/>), each a line of the string table and a clip.</summary>
    public enum CarAiLine : byte { None, Give, Errand, Done, Refuel, Ready, Board, Go, Results, Arrive }

    /// <summary>What the car's terminal goes by: the run as the AI in the Bunker sees it.</summary>
    public struct CarAiState
    {
        public RunPhase Phase;
        /// <summary>In the camp, before the run's first drive.</summary>
        public bool InCamp;
        /// <summary>The car is on its way to the next house.</summary>
        public bool Driving;
        /// <summary>The drive has a house's results to show.</summary>
        public bool Results;
        /// <summary>The Bunker's errand the team is on (−1: none), and whether there is one to take now.</summary>
        public int Errand;
        public bool Offers;
        /// <summary>The errand was asked of this terminal, not of the camp's chief.</summary>
        public bool AskedHere;
        /// <summary>A tunnel is chosen (the car stands in it).</summary>
        public bool Chosen;
        /// <summary>The fuel in the tank and what the way on takes.</summary>
        public int Fuel, Need;

        public bool Fuelled => Fuel >= Need;
    }

    /// <summary>What the AI keeps in mind between its lines (<see cref="CarAiRules.Next"/>).</summary>
    public struct CarAiMemory
    {
        /// <summary>An errand is done and it has not said so yet: something else was to be said first.</summary>
        internal bool DoneOwed;
        /// <summary>The fuel and the need it last called short: it does not say so twice.</summary>
        internal int ShortFuel, ShortNeed;
    }

    /// <summary>
    /// What the AI says over the van's terminal (<see cref="CarTerminal"/>) and when (pure, unit tested): by itself only when
    /// something has happened — an errand given or done, the way on fuelled, a drive begun, the car there; asked (E at the terminal) — what the team
    /// should do now. Its lines are heard and typed on the terminal's tube.
    /// </summary>
    public static class CarAiRules
    {
        /// <summary>How long a line stays on the tube after it is typed out, seconds; how fast it is typed, letters a second.</summary>
        public const float Stays = 9f, Typed = 26f;

        /// <summary>How long after a line is typed out the next one waits, seconds (its voice is about done by then).</summary>
        public const float Breath = 2.5f;

        /// <summary>
        /// What it says by itself now, the run having gone from <paramref name="was"/> to <paramref name="now"/>; nothing —
        /// <see cref="CarAiLine.None"/>. An errand is often done by the very arrival it speaks of (a house cleared): that is
        /// said after, not over what it is <paramref name="speaking"/>.
        /// </summary>
        public static CarAiLine Next(in CarAiState was, in CarAiState now, bool speaking, ref CarAiMemory memory)
        {
            if (now.Phase == RunPhase.Failed || now.Errand >= 0) memory.DoneOwed = false;
            else if (was.Errand >= 0) memory.DoneOwed = true;
            var line = Notice(was, now);
            if (line == CarAiLine.Refuel)
            {
                // (a car rocking over a tunnel's mouth leaves and enters it: the same want is told once)
                if (memory.ShortFuel == now.Fuel && memory.ShortNeed == now.Need) line = CarAiLine.None;
                (memory.ShortFuel, memory.ShortNeed) = (now.Fuel, now.Need);
            }
            if (now.Driving) (memory.ShortFuel, memory.ShortNeed) = (0, 0);
            if (line != CarAiLine.None) return line;
            if (!memory.DoneOwed || speaking || now.Driving) return CarAiLine.None;
            memory.DoneOwed = false;
            return CarAiLine.Done;
        }

        /// <summary>What has just happened that it speaks of, as the run goes from <paramref name="was"/> to <paramref name="now"/> (an errand done aside: <see cref="Next"/>).</summary>
        static CarAiLine Notice(in CarAiState was, in CarAiState now)
        {
            if (now.Phase == RunPhase.Failed) return CarAiLine.None;
            if (now.Driving && !was.Driving) return now.Results ? CarAiLine.Results : CarAiLine.Go;
            if (!now.Driving && was.Driving) return CarAiLine.Arrive;
            if (now.Driving) return CarAiLine.None;
            if (now.Errand >= 0 && was.Errand < 0 && now.InCamp && now.AskedHere) return CarAiLine.Give;
            if (now.Chosen && !was.Chosen && !now.Fuelled) return CarAiLine.Refuel;
            // (fuel put in, not a cheaper tunnel driven into: that is no news)
            if (now.Fuel > was.Fuel && now.Fuelled && !was.Fuelled) return now.Chosen ? CarAiLine.Board : CarAiLine.Ready;
            return CarAiLine.None;
        }

        /// <summary>What it answers one who asks: first what keeps the car from going, then the errand.</summary>
        public static CarAiLine Answer(in CarAiState now)
        {
            if (now.Errand < 0 && now.Offers) return CarAiLine.Give;
            if (!now.InCamp && !now.Fuelled) return CarAiLine.Refuel;
            if (now.Chosen) return CarAiLine.Board;
            if (now.Errand >= 0) return CarAiLine.Errand;
            return CarAiLine.Ready;
        }

        /// <summary>The table key of a line: <c>car.ai.refuel</c>.</summary>
        public static string Key(CarAiLine line) => "car.ai." + line.ToString().ToLowerInvariant();

        /// <summary>The clip of a line in a language: <c>ai_refuel_ru</c> (SoundBank.AiVoice; Tools/Audio/generate_voices.py).</summary>
        public static string ClipName(CarAiLine line, Language language) =>
            "ai_" + line.ToString().ToLowerInvariant() + (language == Language.Ru ? "_ru" : "_en");

        /// <summary>How many letters of a line stand on the tube <paramref name="since"/> seconds after it began.</summary>
        public static int Letters(float since, int length) => since <= 0f ? 0 : UnityEngine.Mathf.Min(length, (int)(since * Typed));

        /// <summary>The line is still being said, as far as its letters tell.</summary>
        public static bool Speaking(float since, int length) => since >= 0f && since < length / Typed + Breath;

        /// <summary>The line is still on the tube.</summary>
        public static bool Shown(float since, int length) => since >= 0f && since < length / Typed + Stays;
    }
}
