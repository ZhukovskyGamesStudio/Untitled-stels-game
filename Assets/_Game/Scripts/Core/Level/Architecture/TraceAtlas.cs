// Written by Tools/Art/generate_traces.py: do not edit by hand.
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A mark on the sheet of a house's traces (<see cref="HouseTraces"/>).</summary>
    public enum TraceMark { Scuff, Heel, Grime, Hand, Leak, CrackCorner, CrackRun, Chip, Damp, Ghost, Tally, Drawing, Ring, Wheels, Turn, Puddle, Drips, Dust, Footprints, Paper }

    /// <summary>Where each mark lies on the sheet (Art/Textures/Traces/traces.png) and how big it is in the house.</summary>
    public static class TraceAtlas
    {
        public const int Wide = 4096, High = 8192;

        /// <summary>The first cell of each mark; the last entry is how many cells there are.</summary>
        static readonly int[] s_First = { 0, 4, 6, 9, 11, 14, 18, 20, 24, 26, 29, 30, 32, 35, 38, 40, 43, 45, 47, 49, 53 };

        /// <summary>Pixels from the picture's left and top, width and height.</summary>
        static readonly int[,] s_Cells =
        {
            { 784, 4560, 2048, 512 }, // Scuff 0
            { 0, 5152, 2048, 512 }, // Scuff 1
            { 0, 5680, 2048, 512 }, // Scuff 2
            { 0, 6208, 2048, 512 }, // Scuff 3
            { 1280, 6736, 1024, 256 }, // Heel 0
            { 2320, 6736, 1024, 256 }, // Heel 1
            { 464, 6736, 256, 320 }, // Grime 0
            { 736, 6736, 256, 320 }, // Grime 1
            { 1008, 6736, 256, 320 }, // Grime 2
            { 2848, 4560, 384, 448 }, // Hand 0
            { 3248, 4560, 384, 448 }, // Hand 1
            { 2592, 0, 512, 1024 }, // Leak 0
            { 3120, 0, 512, 1024 }, // Leak 1
            { 0, 1296, 512, 1024 }, // Leak 2
            { 3376, 1296, 640, 640 }, // CrackCorner 0
            { 2576, 2336, 640, 640 }, // CrackCorner 1
            { 3232, 2336, 640, 640 }, // CrackCorner 2
            { 2576, 3120, 640, 640 }, // CrackCorner 3
            { 3648, 0, 256, 1024 }, // CrackRun 0
            { 528, 1296, 256, 1024 }, // CrackRun 1
            { 0, 7072, 384, 256 }, // Chip 0
            { 400, 7072, 384, 256 }, // Chip 1
            { 800, 7072, 384, 256 }, // Chip 2
            { 1200, 7072, 384, 256 }, // Chip 3
            { 3280, 3904, 768, 576 }, // Damp 0
            { 0, 4560, 768, 576 }, // Damp 1
            { 3072, 6208, 320, 416 }, // Ghost 0
            { 3408, 6208, 320, 416 }, // Ghost 1
            { 3744, 6208, 320, 416 }, // Ghost 2
            { 3360, 6736, 512, 256 }, // Tally 0
            { 3376, 1952, 448, 320 }, // Drawing 0
            { 0, 6736, 448, 320 }, // Drawing 1
            { 3232, 3120, 640, 640 }, // Ring 0
            { 0, 3904, 640, 640 }, // Ring 1
            { 656, 3904, 640, 640 }, // Ring 2
            { 800, 1296, 2560, 768 }, // Wheels 0
            { 0, 2336, 2560, 768 }, // Wheels 1
            { 0, 3120, 2560, 768 }, // Wheels 2
            { 0, 0, 1280, 1280 }, // Turn 0
            { 1296, 0, 1280, 1280 }, // Turn 1
            { 1312, 3904, 640, 640 }, // Puddle 0
            { 1968, 3904, 640, 640 }, // Puddle 1
            { 2624, 3904, 640, 640 }, // Puddle 2
            { 1600, 7072, 768, 192 }, // Drips 0
            { 2384, 7072, 768, 192 }, // Drips 1
            { 800, 2080, 960, 192 }, // Dust 0
            { 1776, 2080, 960, 192 }, // Dust 1
            { 2064, 5152, 1792, 512 }, // Footprints 0
            { 2064, 5680, 1792, 512 }, // Footprints 1
            { 3648, 4560, 320, 448 }, // Paper 0
            { 2064, 6208, 320, 448 }, // Paper 1
            { 2400, 6208, 320, 448 }, // Paper 2
            { 2736, 6208, 320, 448 }, // Paper 3
        };

        static readonly Vector2[] s_Metres =
        {
            new(1.6f, 0.4f), // Scuff
            new(0.8f, 0.2f), // Heel
            new(0.36f, 0.45f), // Grime
            new(0.34f, 0.4f), // Hand
            new(0.95f, 1.9f), // Leak
            new(0.9f, 0.9f), // CrackCorner
            new(0.45f, 1.8f), // CrackRun
            new(0.36f, 0.24f), // Chip
            new(1.2f, 0.9f), // Damp
            new(0.32f, 0.42f), // Ghost
            new(0.62f, 0.31f), // Tally
            new(0.32f, 0.23f), // Drawing
            new(1.1f, 1.1f), // Ring
            new(2.2f, 0.66f), // Wheels
            new(1.2f, 1.2f), // Turn
            new(1.2f, 1.2f), // Puddle
            new(1.2f, 0.3f), // Drips
            new(1.6f, 0.32f), // Dust
            new(1.6f, 0.46f), // Footprints
            new(0.227f, 0.318f), // Paper
        };

        public static int Marks => s_Metres.Length;
        public static int Cells => s_Cells.GetLength(0);
        public static int Variants(TraceMark m) => s_First[(int)m + 1] - s_First[(int)m];
        public static int CellOf(TraceMark m, int roll) => s_First[(int)m] + (int)((uint)roll % (uint)Variants(m));

        /// <summary>A mark's size on the wall, metres.</summary>
        public static Vector2 Size(TraceMark m) => s_Metres[(int)m];

        /// <summary>A cell as a texture's scale and offset; mirrored, the picture runs from its right to its left.</summary>
        public static Vector4 Tiling(int cell, bool mirrored)
        {
            const float edge = 1f; // (a pixel in from the neighbours)
            float x = s_Cells[cell, 0] + edge, w = s_Cells[cell, 2] - 2f * edge, h = s_Cells[cell, 3] - 2f * edge, y = High - s_Cells[cell, 1] - edge - h;
            return mirrored ? new Vector4(-w / Wide, h / High, (x + w) / Wide, y / High) : new Vector4(w / Wide, h / High, x / Wide, y / High);
        }
    }
}
