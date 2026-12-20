using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A door's leaf as physics knows it: one collider on every leaf or panel (house doors, the vault's, the lift's), moving with
    /// it and never switched off. Shut, it is solid; on its way or open, it goes to <see cref="LevelMetrics.DoorLeafLayer"/>:
    /// nobody is shoved or trapped by it, and every look, beam and lamp still meets it where it stands.
    /// </summary>
    public static class DoorLeaf
    {
        /// <summary>A house door is solid until it is open this far (0 shut .. 1): never trap anyone in its leaves.</summary>
        public const float SolidUntil = 0.15f;

        public static void SetSolid(Collider leaf, bool solid)
        {
            if (leaf == null) return;
            int layer = solid ? 0 : LevelMetrics.DoorLeafLayer;
            if (leaf.gameObject.layer != layer) leaf.gameObject.layer = layer;
        }
    }
}
