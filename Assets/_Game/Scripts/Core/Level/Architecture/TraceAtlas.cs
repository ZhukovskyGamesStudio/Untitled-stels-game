// Written by Tools/Art/generate_traces.py: do not edit by hand.
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A mark on the sheet of a house's traces (<see cref="HouseTraces"/>).</summary>
    public enum TraceMark { Scuff, Heel, Grime, Hand, Leak, CrackCorner, CrackRun, Chip, Damp, Ghost, Tally, Drawing, Ring, Wheels, Turn, Puddle, Drips, Dust, Footprints, Paper }

    /// <summary>Where each mark lies on the sheet (Art/Textures/Traces/traces.png) and how big it is in the house.</summary>
    public static class TraceAtlas
    {
        public const int Sheet = 4096;

        /// <summary>The first cell of each mark; the last entry is how many cells there are.</summary>
        static readonly int[] s_First = { 0, 4, 6, 9, 11, 14, 18, 20, 24, 26, 29, 30, 32, 35, 38, 40, 43, 45, 47, 49, 53 };

        /// <summary>Pixels from the picture's left and top, width and height.</summary>
        static readonly int[,] s_Cells =
        {
            { 2560, 2752, 1024, 256 }, // Scuff 0
            { 0, 3136, 1024, 256 }, // Scuff 1
            { 1024, 3136, 1024, 256 }, // Scuff 2
            { 2048, 3136, 1024, 256 }, // Scuff 3
            { 2560, 3008, 512, 128 }, // Heel 0
            { 3072, 3008, 512, 128 }, // Heel 1
            { 3328, 640, 256, 320 }, // Grime 0
            { 3584, 640, 256, 320 }, // Grime 1
            { 3840, 1024, 256, 320 }, // Grime 2
            { 3456, 1664, 384, 448 }, // Hand 0
            { 0, 2304, 384, 448 }, // Hand 1
            { 0, 0, 512, 1024 }, // Leak 0
            { 512, 0, 512, 1024 }, // Leak 1
            { 1024, 0, 512, 1024 }, // Leak 2
            { 2048, 0, 640, 640 }, // CrackCorner 0
            { 2688, 0, 640, 640 }, // CrackCorner 1
            { 3328, 0, 640, 640 }, // CrackCorner 2
            { 0, 1024, 640, 640 }, // CrackCorner 3
            { 1536, 0, 256, 1024 }, // CrackRun 0
            { 1792, 0, 256, 1024 }, // CrackRun 1
            { 896, 3392, 384, 256 }, // Chip 0
            { 1280, 3392, 384, 256 }, // Chip 1
            { 1664, 3392, 384, 256 }, // Chip 2
            { 2048, 3392, 384, 256 }, // Chip 3
            { 1920, 1664, 768, 576 }, // Damp 0
            { 2688, 1664, 768, 576 }, // Damp 1
            { 1664, 2304, 320, 416 }, // Ghost 0
            { 1984, 2304, 320, 416 }, // Ghost 1
            { 2304, 2304, 320, 416 }, // Ghost 2
            { 3584, 2752, 512, 256 }, // Tally 0
            { 2048, 640, 448, 320 }, // Drawing 0
            { 2688, 640, 448, 320 }, // Drawing 1
            { 640, 1024, 640, 640 }, // Ring 0
            { 1280, 1024, 640, 640 }, // Ring 1
            { 1920, 1024, 640, 640 }, // Ring 2
            { 2624, 2304, 1280, 384 }, // Wheels 0
            { 0, 2752, 1280, 384 }, // Wheels 1
            { 1280, 2752, 1280, 384 }, // Wheels 2
            { 2560, 1024, 640, 640 }, // Turn 0
            { 3200, 1024, 640, 640 }, // Turn 1
            { 0, 1664, 640, 640 }, // Puddle 0
            { 640, 1664, 640, 640 }, // Puddle 1
            { 1280, 1664, 640, 640 }, // Puddle 2
            { 960, 3648, 768, 192 }, // Drips 0
            { 1728, 3648, 768, 192 }, // Drips 1
            { 2432, 3392, 960, 192 }, // Dust 0
            { 0, 3648, 960, 192 }, // Dust 1
            { 3072, 3136, 896, 256 }, // Footprints 0
            { 0, 3392, 896, 256 }, // Footprints 1
            { 384, 2304, 320, 448 }, // Paper 0
            { 704, 2304, 320, 448 }, // Paper 1
            { 1024, 2304, 320, 448 }, // Paper 2
            { 1344, 2304, 320, 448 }, // Paper 3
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
            float x = s_Cells[cell, 0] + edge, w = s_Cells[cell, 2] - 2f * edge, h = s_Cells[cell, 3] - 2f * edge, y = Sheet - s_Cells[cell, 1] - edge - h;
            return mirrored ? new Vector4(-w, h, x + w, y) / Sheet : new Vector4(w, h, x, y) / Sheet;
        }
    }
}
