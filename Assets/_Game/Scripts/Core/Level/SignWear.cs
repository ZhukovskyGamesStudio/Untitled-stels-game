using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>What has happened to a sign (<see cref="SignWear"/>).</summary>
    public enum PlateWear
    {
        /// <summary>Whole, a little dusty.</summary>
        Sound,
        /// <summary>A screw is loose: it hangs askew.</summary>
        Crooked,
        /// <summary>It swung down on the one screw that is left.</summary>
        Hanging,
        /// <summary>Somebody hit it.</summary>
        Cracked,
        /// <summary>A letter or two came off its name.</summary>
        Lettering,
        /// <summary>It is gone: the pale place where it hung, and the screws' holes.</summary>
        Gone,
    }

    /// <summary>What the robots did to the plate of a room they took (few: it gives the room away).</summary>
    public enum PlateMark { None, Crossed, Stamped }

    /// <summary>
    /// What time and people did to a hospital's signs (pure, by the house's seed; user, 2026-12-30: some signs are distorted,
    /// damaged, gone). A well-kept hospital has few such plates, a poor one one in four. The direction signs stay readable: at worst
    /// one hangs a little askew and a letter is off a name.
    /// </summary>
    public static class SignWear
    {
        /// <summary>The share of a hospital's plates something has happened to: one that writes its doctors on plates, the others.</summary>
        internal const float KeptShare = 0.1f, PoorShare = 0.26f;

        /// <summary>The share of the robots' rooms whose plate they marked.</summary>
        internal const float MarkShare = 0.3f;

        /// <summary>Out of twenty damaged plates.</summary>
        static readonly PlateWear[] s_Damage =
        {
            PlateWear.Crooked, PlateWear.Crooked, PlateWear.Crooked, PlateWear.Crooked, PlateWear.Crooked, PlateWear.Crooked, PlateWear.Crooked,
            PlateWear.Lettering, PlateWear.Lettering, PlateWear.Lettering, PlateWear.Lettering, PlateWear.Lettering,
            PlateWear.Cracked, PlateWear.Cracked, PlateWear.Cracked, PlateWear.Cracked, PlateWear.Hanging, PlateWear.Hanging, PlateWear.Gone, PlateWear.Gone,
        };

        static float ShareOf(int seed) => HospitalNames.StyleOf(seed) == NameStyle.Plate ? KeptShare : PoorShare;

        /// <summary>The share of the plates nobody dusts, where they are kept and elsewhere.</summary>
        const float KeptDust = 0.25f, PoorDust = 0.85f;

        /// <summary>The fate of plate number <paramref name="index"/> of a house; over a doorway one neither hangs by a screw (across the door) nor is gone.</summary>
        internal static (PlateWear wear, PlateMark mark, bool dusty, int roll) Of(int seed, int index, bool over, bool robots)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.SignWear, index));
            bool hurt = rng.NextDouble() < ShareOf(seed);
            var wear = s_Damage[rng.Next(s_Damage.Length)];
            bool marked = rng.NextDouble() < MarkShare;
            var mark = rng.Next(2) == 0 ? PlateMark.Crossed : PlateMark.Stamped;
            int roll = rng.Next(1, int.MaxValue);
            bool dusty = rng.NextDouble() < (HospitalNames.StyleOf(seed) == NameStyle.Plate ? KeptDust : PoorDust);
            if (!hurt || (over && (wear is PlateWear.Hanging or PlateWear.Gone))) wear = PlateWear.Sound;
            if (!robots || !marked) mark = PlateMark.None;
            else if (wear is PlateWear.Gone or PlateWear.Hanging) wear = PlateWear.Sound; // (the mark is on the plate)
            return (wear, mark, dusty, roll);
        }

        /// <summary>A hanging sign: how far it hangs askew, degrees, and which of its rows lost a letter (−1 none).</summary>
        public static (float tilt, int row, bool dusty, int roll) OfPost(int seed, int index, int rows)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.SignWear, 5000 + index));
            float share = ShareOf(seed);
            float tilt = rng.NextDouble() < share ? (0.8f + 0.9f * (float)rng.NextDouble()) * (rng.Next(2) == 0 ? 1f : -1f) : 0f;
            int row = rng.NextDouble() < share && rows > 0 ? rng.Next(rows) : -1;
            int roll = rng.Next(1, int.MaxValue);
            return (tilt, row, rng.NextDouble() < (HospitalNames.StyleOf(seed) == NameStyle.Plate ? KeptDust : PoorDust), roll);
        }

        /// <summary>
        /// A name with a letter off (two off a long one), never its first: in their place the trace the letters left, in the
        /// colour <paramref name="trace"/> (#RRGGBBAA), so that the others stand where they stood.
        /// </summary>
        public static string Lost(string text, int roll, string trace)
        {
            var letters = new List<int>();
            for (int i = 1; i < text.Length; i++) if (char.IsLetter(text[i])) letters.Add(i);
            if (letters.Count == 0) return text;
            var rng = new System.Random(roll);
            int first = letters[rng.Next(letters.Count)], second = letters.Count > 9 ? letters[rng.Next(letters.Count)] : first;
            var sb = new System.Text.StringBuilder(text.Length + 60);
            for (int i = 0; i < text.Length; i++)
            {
                if (i == first || i == second) sb.Append("<color=").Append(trace).Append('>').Append(text[i]).Append("</color>");
                else sb.Append(text[i]);
            }
            return sb.ToString();
        }
    }
}
