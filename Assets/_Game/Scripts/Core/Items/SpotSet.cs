using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// How the real item lies on a spot of a piece of furniture (<see cref="PropSpots"/>): flat on its face; upright on a
    /// shelf like a book among books — its top up, its spine (the model's +Z) to the front, its thickness along the
    /// board; leaning back against a rack's board like a magazine — its cover (the model's +Y) to the front, its top end
    /// (the model's +X) up, tipped back by the spot's tilt.
    /// </summary>
    public enum SpotPose : byte { Flat, Upright, Leaning }

    /// <summary>
    /// The spots of one piece of furniture as plain data (pure): what <see cref="PropSpots"/> keeps on its prefab, handed to
    /// <see cref="PropDressing.Plan"/> so the dressing is planned and tested without the prefab.
    /// </summary>
    public sealed class SpotSet
    {
        /// <summary>The item of each spot (ItemCatalog shape ids).</summary>
        public readonly string[] Items;
        /// <summary>Where it lies: the middle of its bottom, in the prefab's space.</summary>
        public readonly Vector3[] Points;
        /// <summary>Which way its long side lies, degrees about up in the prefab's space.</summary>
        public readonly float[] Yaws;
        readonly SpotPose[] m_Poses;
        readonly float[] m_Tilts;

        public SpotSet(string[] items, Vector3[] points, float[] yaws, SpotPose[] poses = null, float[] tilts = null)
        {
            Items = items ?? new string[0];
            Points = points ?? new Vector3[0];
            Yaws = yaws ?? new float[0];
            m_Poses = poses;
            m_Tilts = tilts;
        }

        /// <summary>The pose of spot <paramref name="k"/> (flat when missing).</summary>
        public SpotPose PoseOf(int k) => PoseIn(m_Poses, k);

        /// <summary>The tilt of spot <paramref name="k"/>, degrees.</summary>
        public float TiltOf(int k) => TiltIn(m_Tilts, k);

        /// <summary>Spot <paramref name="k"/>'s pose in <paramref name="poses"/>, flat for a prefab built before poses.</summary>
        public static SpotPose PoseIn(SpotPose[] poses, int k) => poses != null && k < poses.Length ? poses[k] : SpotPose.Flat;

        /// <summary>Spot <paramref name="k"/>'s tilt in <paramref name="tilts"/>, 0 when missing.</summary>
        public static float TiltIn(float[] tilts, int k) => tilts != null && k < tilts.Length ? tilts[k] : 0f;
    }
}
