using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>How a hospital writes whose room it is: on a plate of its own under the room's, on a paper card in a holder, not at all.</summary>
    public enum NameStyle { None, Card, Plate }

    /// <summary>
    /// Who the doctors of a hospital are (pure, by the house's seed; user, 2026-12-30: rich hospitals write the doctor's name as
    /// well). People there are not: the names are a made-up list (<see cref="KeyOf"/>, in both languages), nobody comes twice in a house.
    /// </summary>
    public static class HospitalNames
    {
        /// <summary>How many people the list has.</summary>
        public const int People = 40;

        /// <summary>The text key of person <paramref name="number"/> (from 1).</summary>
        public static string KeyOf(int number) => "person." + number;

        /// <summary>What a hospital does about names: surgical and teaching ones and the clinics have plates; of the others a fifth, and half have paper cards.</summary>
        public static NameStyle StyleOf(int seed)
        {
            if (HospitalProfile.Of(seed).Character is HospitalCharacter.Surgical or HospitalCharacter.Teaching or HospitalCharacter.Clinic) return NameStyle.Plate;
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.HospitalNames, 0)).Next(10);
            return roll < 2 ? NameStyle.Plate : roll < 7 ? NameStyle.Card : NameStyle.None;
        }

        /// <summary>One person sits in the room, not a shift of nurses or a counter.</summary>
        internal static bool Personal(RoomPost post) => post is RoomPost.HeadNurse or RoomPost.Manager || Doctor(post);

        /// <summary>…and is called «Dr» in English.</summary>
        public static bool Doctor(RoomPost post) => post is RoomPost.Gp or RoomPost.Cardiologist or RoomPost.Neurologist or RoomPost.Ent or RoomPost.Surgeon or RoomPost.Orthopaedist
            or RoomPost.Dermatologist or RoomPost.Paediatrician or RoomPost.Physiotherapist or RoomPost.EyeDoctor or RoomPost.Endocrinologist or RoomPost.Psychologist or RoomPost.HeadDoctor
            or RoomPost.DepartmentHead or RoomPost.Radiologist or RoomPost.LabManager or RoomPost.Dentist or RoomPost.Orthodontist or RoomPost.DentalSurgeon;

        /// <summary>The list in this house's order: the first room takes the first of it.</summary>
        internal static List<int> OrderOf(int seed)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.HospitalNames, 1));
            var list = new List<int>();
            for (int i = 1; i <= People; i++) list.Add(i);
            for (int i = People - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }
    }
}
