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
    /// Where a piece of furniture's own things lie (on a prefab, written by the asset builder): a model shows no loose things
    /// of its own — a keyboard, a book, shoes, a stethoscope baked into it looked like things to take and were not — its
    /// script names each such thing <c>Loose&lt;Item&gt;{n}</c> (the item's shape id: LooseGamekeyboard0, LooseBook1…), the
    /// builder takes it off the model and keeps its place here; now and then the real item lies there instead
    /// (<see cref="PropDressing"/>, on the server), in the pose the spot asks for (a book stands on a bookcase's board,
    /// a magazine leans in its rack).
    /// </summary>
    public class PropSpots : MonoBehaviour
    {
        [Tooltip("The item of each spot (ItemCatalog shape ids).")]
        public string[] Items = new string[0];
        [Tooltip("Where it lies: the middle of its bottom, in the prefab's space.")]
        public Vector3[] Points = new Vector3[0];
        [Tooltip("Which way its long side lies, degrees about up in the prefab's space.")]
        public float[] Yaws = new float[0];
        [Tooltip("How the item lies there (flat when missing).")]
        public SpotPose[] Poses = new SpotPose[0];
        [Tooltip("Leaning: degrees its top is tipped back from upright.")]
        public float[] Tilts = new float[0];

        /// <summary>The pose of spot <paramref name="k"/> (flat for a prefab built before poses).</summary>
        public SpotPose PoseOf(int k) => Poses != null && k < Poses.Length ? Poses[k] : SpotPose.Flat;

        /// <summary>The tilt of spot <paramref name="k"/>, degrees.</summary>
        public float TiltOf(int k) => Tilts != null && k < Tilts.Length ? Tilts[k] : 0f;
    }
}
