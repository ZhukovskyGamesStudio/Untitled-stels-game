using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The rules of the furniture's grey filler (pure, unit tested; the filler itself — <see cref="PropFiller"/>, built into
    /// the prefabs by the asset builder): which compartments of a house hold filler (every peer, from the house's seed —
    /// its own salt per stream), which of a set's looks shows, where in a compartment filler may stand (along its sides:
    /// the middle is the loot's — <see cref="StorageMath.LootPose"/> puts hidden loot there) and whether an item hidden
    /// behind a part would meet the filler there (then it is hidden elsewhere).
    /// </summary>
    public static class FillerRules
    {
        /// <summary>Share of a compartment's width a side strip of filler takes, and its least and greatest width, metres.</summary>
        public const float SideShare = 0.28f, SideMin = 0.07f, SideMax = 0.22f;
        /// <summary>The same for a drawer: its filler lies at the ends of the tray.</summary>
        public const float DrawerShare = 0.26f, DrawerMin = 0.06f, DrawerMax = 0.16f;
        /// <summary>The least width left free in the middle of a compartment with filler on both sides, metres (narrower: one side only).</summary>
        public const float MiddleMin = 0.12f;

        /// <summary>Does compartment <paramref name="part"/> of piece <paramref name="prop"/> hold filler in the house of <paramref name="seed"/>?</summary>
        public static bool Fills(int seed, int prop, int part, float chance) =>
            Unit(LevelRandom.Mix(seed, Salt.Filler, prop * 64 + part)) < chance;

        /// <summary>Which of <paramref name="count"/> looks set <paramref name="set"/> of piece <paramref name="prop"/> shows (the same on every peer).</summary>
        public static int Pick(int seed, int prop, int set, int count) =>
            count <= 1 ? 0 : (int)((uint)LevelRandom.Mix(seed, Salt.FillerLook, prop * 64 + set) % (uint)count);

        static float Unit(int hash) => (hash & 0xFFFFFF) / 16777216f;

        /// <summary>
        /// The strips across a compartment (<paramref name="x0"/>..<paramref name="x1"/>) where filler stands in look
        /// <paramref name="look"/>: 0 — both sides, 1 — the left side, 2 — the right side; a compartment too narrow for
        /// both sides and a free middle gets one. Each strip is <paramref name="share"/> of the width, clamped.
        /// </summary>
        public static List<(float a, float b)> Strips(float x0, float x1, int look, bool drawer = false)
        {
            float width = x1 - x0;
            float w = Mathf.Clamp(width * (drawer ? DrawerShare : SideShare), drawer ? DrawerMin : SideMin, drawer ? DrawerMax : SideMax);
            var list = new List<(float, float)>();
            if (width < w + MiddleMin) return list; // too narrow for any filler beside the loot
            bool both = look == 0 && width >= 2f * w + MiddleMin;
            if (both || look != 2) list.Add((x0, x0 + w));
            if (both || look == 2) list.Add((x1 - w, x1));
            return list;
        }

        /// <summary>
        /// Where an item of this model size would lie hidden behind a part (<see cref="StorageMath.LootPose"/>), as bounds of
        /// its turned model with the part closed: a drawer's loot is posed where the drawer is pulled out to — here it is
        /// taken back in with the drawer, where the drawer's filler is.
        /// </summary>
        public static Bounds LootBox(Vector3 size, Bounds part, Vector3 forward, float depth, bool drawer, float floorY)
        {
            var (pos, rot) = StorageMath.LootPose(size, part, forward, depth, drawer, floorY);
            forward.y = 0f;
            forward.Normalize();
            if (drawer) pos -= forward * StorageMath.Travel(depth);
            var b = PropDressing.Turned(rot, size);
            b.center += pos;
            return b;
        }

        /// <summary>Clear of the filler: <paramref name="box"/> meets none of <paramref name="zones"/> (a millimetre's touch does not count).</summary>
        public static bool Clear(Bounds box, IReadOnlyList<Bounds> zones)
        {
            if (zones == null) return true;
            box.Expand(-0.004f);
            foreach (var z in zones)
                if (z.Intersects(box)) return false;
            return true;
        }
    }
}
