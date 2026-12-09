using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The hospital's own rooms under the office's room types. A hospital shares the types (an office, a lab) with the
    /// other houses, but not their furniture: its lab is a clinical one (benches with a microscope and a centrifuge, the
    /// sample fridge, a steel sink), its offices are the doctors' and the staff's (<see cref="Practice"/>). The groups
    /// themselves stand in the furnisher's tables, as cases <c>when Clinic</c> before the office's. No office desk with its
    /// PC stands in a hospital: a room's computer is the workstation on wheels (<see cref="PropKind.MedWorkstation"/>),
    /// one a room, as the doctor's desk is. Here: what each morgue, lab and office is, and the measures of their benches.
    /// </summary>
    public static class ClinicRooms
    {
        /// <summary>What a morgue is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static MorgueLayout MorgueLayoutOf(int seed, int room) => (MorgueLayout)new System.Random(LevelRandom.Mix(seed, Salt.Morgue, room)).Next(3);

        /// <summary>What a hospital's lab is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static LabLayout LabLayoutOf(int seed, int room) => (LabLayout)new System.Random(LevelRandom.Mix(seed, Salt.ClinicLab, room)).Next(3);

        /// <summary>
        /// What a hospital's office is (pure): by the house's seed and the room, a stream of its own — six in ten
        /// consulting rooms, two the records, two on call, so a floor of offices is not one room repeated.
        /// </summary>
        public static Practice PracticeOf(int seed, int room)
        {
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.Practice, room)).Next(10);
            return roll < 6 ? Practice.Consulting : roll < 8 ? Practice.Records : Practice.OnCall;
        }

        /// <summary>Between the middles of the autopsy suite's tables, side by side: a table's 0.8 m and a walk of 1.3 m (the lamps over them, 2.04 m across, clear each other).</summary>
        internal const float MorgueTableStep = 2.1f;

        /// <summary>The lab island (hospital_lab.py): a stool's middle from the island's, its worktop's height and a free strip on it for loot (each long side), metres.</summary>
        internal const float LabIslandStool = 0.98f, LabIslandTop = 0.925f, LabIslandLoot = 0.45f;

        /// <summary>A lab's rows (<see cref="AnchorOption.LabRows"/>): how many rows side by side and how many bench modules in each, biggest first (five at most: option 10 is <see cref="AnchorOption.Signature"/>). Every lab kind gets them.</summary>
        internal static readonly (int rows, int modules)[] LabRowShapes = { (3, 2), (2, 2), (1, 3), (1, 2), (2, 1) }; // (a longer row before two stubs: the stubs left the middle bare; one module alone is the islands pass)

        /// <summary>Between the middles of two rows of lab benches: a bench's 1.5 m, a stool each side, a walk of 0.85 m between the stools.</summary>
        internal const float LabRowStep = 3.2f;

        internal const float LabIslandAisle = 1.0f; // (the walkway round the lab island: a robot is 0.8 m wide — the full aisle kept it out of labs under 7 m)
    }
}
