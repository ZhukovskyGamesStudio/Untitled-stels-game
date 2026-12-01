using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>Tuning of the things that belong to a piece of furniture (LevelConfig → Loot): how often each piece has its own.</summary>
    [System.Serializable]
    public class DressingSettings
    {
        [Tooltip("Chance of an office bookcase to have books lying on its boards (real ones, to take).")]
        [Range(0, 1)] public float BookshelfChance = 0.35f;
        [Tooltip("Books on a bookcase that has them: 1 … this many.")]
        public int MaxBooks = 2;
        [Tooltip("Chance of a toilet cubicle to have a spare roll of paper on the duct over the cistern.")]
        [Range(0, 1)] public float ToiletPaperChance = 0.4f;
        [Tooltip("Chance of a waste bin to have a piece of junk in it.")]
        [Range(0, 1)] public float BinChance = 0.3f;
        [Tooltip("What lies in a waste bin (shape ids, one cell or a long one: it must fit in).")]
        public string[] BinJunk = { "applecore", "tape", "matches", "pills", "socks", "gloves", "tomatoes" };
    }

    /// <summary>
    /// The things that belong to furniture (pure, unit tested): the pieces show no loose things of their own any more — a
    /// book baked onto a board, a roll of paper on its holder looked like things to take and were not — so now and then the
    /// real thing lies there instead: books on an office bookcase's boards, a spare roll on a toilet cubicle's duct, junk in
    /// a waste bin. Placed by the server with the loot (its own stream), on top of the house's loot.
    /// </summary>
    public static class PropDressing
    {
        public struct Thing
        {
            public Vector3 Position;
            public float Yaw;
            public byte Shape;
        }

        /// <summary>The tops of an office bookcase's boards over its floor, metres (Tools/Blender/office_shelves.py: the bottom board, the two adjustable shelves, the fixed middle one).</summary>
        public static readonly float[] BookshelfBoards = { 0.04f, 0.52f, 1.02f, 1.52f };
        /// <summary>How far to either side of its middle a book may lie on a board (the inner sides at ±0.47, a book 0.44 long).</summary>
        public const float BookshelfSpan = 0.2f;
        /// <summary>The top of a toilet cubicle's duct over the cistern, and its middle front to back (the model's +Z is the door: the duct is at the back).</summary>
        public const float DuctTop = 1.115f, DuctZ = -0.64f;
        /// <summary>How high over a waste bin's floor its junk is let go (it falls to the bottom).</summary>
        public const float BinDrop = 0.25f;

        /// <summary>What lies with the furniture of this house (in the order of its props; the same for the same seed).</summary>
        public static List<Thing> Plan(LevelLayout l, System.Random rng, DressingSettings s = null)
        {
            s ??= new DressingSettings();
            var junk = new List<byte>();
            foreach (var id in s.BinJunk ?? new string[0])
            {
                int i = System.Array.FindIndex(ItemCatalog.Shapes, x => x.Id == id);
                if (i >= 0) junk.Add((byte)i);
            }
            var result = new List<Thing>();
            foreach (var p in l.Props)
            {
                var rot = Quaternion.Euler(0f, p.RotationY, 0f);
                float scale = p.Scale > 0f ? p.Scale : 1f;
                Vector3 At(Vector3 local) => p.Position + rot * (local * scale);
                switch (p.Kind)
                {
                    case PropKind.Bookshelf:
                    {
                        if (rng.NextDouble() >= s.BookshelfChance) break;
                        int books = 1 + rng.Next(Mathf.Max(1, s.MaxBooks));
                        var boards = new List<int> { 0, 1, 2, 3 };
                        for (int b = 0; b < books && boards.Count > 0; b++)
                        {
                            int k = boards[rng.Next(boards.Count)];
                            boards.Remove(k); // one a board: two let go on one board fell onto each other
                            float x = rng.Range(-BookshelfSpan, BookshelfSpan);
                            result.Add(new Thing { Position = At(new Vector3(x, BookshelfBoards[k] + 0.03f, 0f)), Yaw = p.RotationY + rng.Range(-8f, 8f), Shape = ItemCatalog.Book });
                        }
                        break;
                    }
                    case PropKind.ToiletStall:
                        if (rng.NextDouble() >= s.ToiletPaperChance) break;
                        result.Add(new Thing { Position = At(new Vector3(rng.Range(-0.3f, 0.3f), DuctTop + 0.02f, DuctZ)), Yaw = p.RotationY + rng.Range(0f, 360f), Shape = ToiletPaper });
                        break;
                    case PropKind.TrashBin:
                        if (junk.Count == 0 || rng.NextDouble() >= s.BinChance) break;
                        result.Add(new Thing { Position = At(new Vector3(0f, BinDrop, 0f)), Yaw = rng.Range(0f, 360f), Shape = junk[rng.Next(junk.Count)] });
                        break;
                }
            }
            return result;
        }

        static byte s_Paper = 255;

        /// <summary>The roll of toilet paper (junk).</summary>
        public static byte ToiletPaper
        {
            get
            {
                if (s_Paper == 255) s_Paper = (byte)System.Array.FindIndex(ItemCatalog.Shapes, x => x.Id == "toiletpaper");
                return s_Paper;
            }
        }
    }
}
