using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>Tuning of the things that belong to a piece of furniture (LevelConfig → Loot): how often each piece has its own.</summary>
    [System.Serializable]
    public class DressingSettings
    {
        [Tooltip("Chance of a toilet cubicle to have a spare roll of paper on the duct over the cistern.")]
        [Range(0, 1)] public float ToiletPaperChance = 0.4f;
        [Tooltip("Chance of a waste bin to have a piece of junk in it.")]
        [Range(0, 1)] public float BinChance = 0.3f;
        [Tooltip("What lies in a waste bin (shape ids, one cell or a long one: it must fit in).")]
        public string[] BinJunk = { "applecore", "tape", "matches", "pills", "socks", "gloves", "tomatoes" };
        [Tooltip("Chance of each of a piece's own spots (PropSpots: where its model had a keyboard, a magazine, shoes…) to have the real thing on it.")]
        [Range(0, 1)] public float SpotChance = 0.3f;
    }

    /// <summary>
    /// The things that belong to furniture (pure, unit tested): the pieces show no loose things of their own any more — a
    /// book baked onto a board, a keyboard on a desk, a roll of paper on its holder looked like things to take and were not —
    /// so now and then the real thing lies there instead: on the piece's own spots (<see cref="PropSpots"/>: where its model
    /// had them, a bookcase's boards), a spare roll on a toilet cubicle's duct, junk in a waste bin. Placed by the server
    /// with the loot (its own stream), on top of the house's loot.
    /// </summary>
    public static class PropDressing
    {
        public struct Thing
        {
            public Vector3 Position;
            public float Yaw;
            public byte Shape;
        }

        /// <summary>The top of a toilet cubicle's duct over the cistern, and its middle front to back (the model's +Z is the door: the duct is at the back).</summary>
        public const float DuctTop = 1.115f, DuctZ = -0.64f;
        /// <summary>How high over a waste bin's floor its junk is let go (it falls to the bottom).</summary>
        public const float BinDrop = 0.25f;

        /// <summary>
        /// What lies with the furniture of this house (in the order of its props; the same for the same seed).
        /// <paramref name="spotsOf"/>: a kind's own spots (its prefab's <see cref="PropSpots"/>), or none.
        /// </summary>
        public static List<Thing> Plan(LevelLayout l, System.Random rng, DressingSettings s = null, System.Func<PropKind, PropSpots> spotsOf = null)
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
                var spots = spotsOf?.Invoke(p.Kind);
                if (spots != null)
                    for (int k = 0; k < spots.Items.Length && k < spots.Points.Length; k++)
                    {
                        if (rng.NextDouble() >= s.SpotChance) continue;
                        int shape = System.Array.FindIndex(ItemCatalog.Shapes, x => x.Id == spots.Items[k]);
                        if (shape < 0) continue;
                        float yaw = k < spots.Yaws.Length ? spots.Yaws[k] : 0f;
                        result.Add(new Thing { Position = At(spots.Points[k] + Vector3.up * 0.02f), Yaw = p.RotationY + yaw + rng.Range(-6f, 6f), Shape = (byte)shape });
                    }
                switch (p.Kind)
                {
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
