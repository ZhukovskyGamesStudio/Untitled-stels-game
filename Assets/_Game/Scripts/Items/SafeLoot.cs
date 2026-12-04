using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// What lies inside a safe (pure, unit tested; dial and code safes alike): things of the valuable end of the house's loot
    /// table only — the most valuable <see cref="SafeSettings.TopShare"/> of its kinds that fit inside, drawn by their
    /// weights — and together worth at least <see cref="SafeSettings.MinValueTimesLoose"/> times an average loose item
    /// (<see cref="MeanLooseValue"/>): short of it, the most valuable kind is added, then swapped in for the cheapest thing.
    /// </summary>
    public static class SafeLoot
    {
        /// <summary>What an average loose item of the house is worth: the loot table's values by their weights.</summary>
        public static float MeanLooseValue()
        {
            float sum = 0f, weight = 0f;
            foreach (var r in ItemCatalog.LootRows)
            {
                sum += r.Weight * ItemCatalog.Value(r.Shape, ItemCatalog.FreshColor(r.Shape, 0));
                weight += r.Weight;
            }
            return weight > 0f ? sum / weight : 0f;
        }

        /// <summary>
        /// The safe's things (shape, colour byte to spawn with), from <paramref name="rng"/> (the safe's own stream);
        /// <paramref name="fits"/> — whether a shape goes inside (a shovel does not).
        /// </summary>
        public static List<(byte shape, byte color)> Plan(System.Random rng, SafeSettings s, System.Func<int, bool> fits)
        {
            s ??= new SafeSettings();
            var colors = s.LootColors != null && s.LootColors.Length > 0 ? s.LootColors : new[] { 0 };
            int best = 0;
            foreach (int c in colors) best = Mathf.Max(best, c);
            best = Mathf.Clamp(best, 0, ItemCatalog.Colors.Length - 1);
            var top = Valuable(s, fits, best);
            var result = new List<(byte shape, byte color)>();
            if (top.Count == 0) return result;
            float total = 0f;
            foreach (var t in top) total += t.weight;
            int max = Mathf.Max(1, s.MaxItems);
            for (int i = 0; i < Mathf.Clamp(s.LootItems, 1, max); i++)
            {
                byte color = (byte)Mathf.Clamp(colors[rng.Next(colors.Length)], 0, ItemCatalog.Colors.Length - 1);
                float roll = (float)rng.NextDouble() * total;
                var pick = top[top.Count - 1].shape;
                foreach (var t in top)
                {
                    if (roll < t.weight) { pick = t.shape; break; }
                    roll -= t.weight;
                }
                result.Add((pick, ItemCatalog.FreshColor(pick, color)));
            }
            // worth the trouble: at least so many loose things' worth — topped up with the most valuable kind, then swapped
            float min = s.MinValueTimesLoose * MeanLooseValue();
            var richest = (top[0].shape, ItemCatalog.FreshColor(top[0].shape, best));
            while (Value(result) < min && result.Count < max) result.Add(richest);
            for (int k = 0; k < max && Value(result) < min; k++)
            {
                int cheapest = 0;
                for (int i = 1; i < result.Count; i++)
                    if (ItemCatalog.Value(result[i].shape, result[i].color) < ItemCatalog.Value(result[cheapest].shape, result[cheapest].color)) cheapest = i;
                if (ItemCatalog.Value(result[cheapest].shape, result[cheapest].color) >= ItemCatalog.Value(richest.Item1, richest.Item2)) break;
                result[cheapest] = richest;
            }
            return result;
        }

        /// <summary>What these things are worth together.</summary>
        public static int Value(List<(byte shape, byte color)> things)
        {
            int v = 0;
            foreach (var (shape, color) in things) v += ItemCatalog.Value(shape, color);
            return v;
        }

        /// <summary>
        /// The kinds a safe's things come from, the most valuable first: the loot table's rows for anywhere that fit inside
        /// (all of them if none fits), the top <see cref="SafeSettings.TopShare"/> of them by value (at least one), with their weights.
        /// </summary>
        public static List<(byte shape, float weight, int value)> Valuable(SafeSettings s, System.Func<int, bool> fits, int color)
        {
            var all = new List<(byte shape, float weight, int value)>();
            foreach (bool needFit in new[] { true, false })
            {
                foreach (var r in ItemCatalog.LootRows)
                {
                    float w = r.WeightIn(null);
                    if (w <= 0f || (needFit && fits != null && !fits(r.Shape)) || all.Exists(a => a.shape == r.Shape)) continue;
                    all.Add((r.Shape, w, ItemCatalog.Value(r.Shape, ItemCatalog.FreshColor(r.Shape, color))));
                }
                if (all.Count > 0) break;
            }
            // the most valuable first; equal values by the table's order (stable: the same on every peer)
            var order = new List<int>();
            for (int i = 0; i < all.Count; i++) order.Add(i);
            order.Sort((a, b) => all[b].value != all[a].value ? all[b].value.CompareTo(all[a].value) : a.CompareTo(b));
            int keep = Mathf.Clamp(Mathf.CeilToInt(all.Count * Mathf.Clamp01(s.TopShare)), 1, Mathf.Max(1, all.Count));
            var top = new List<(byte shape, float weight, int value)>();
            for (int i = 0; i < keep && i < order.Count; i++) top.Add(all[order[i]]);
            return top;
        }
    }
}
