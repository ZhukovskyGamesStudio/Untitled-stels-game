using UnityEngine;

namespace Stealth.Items
{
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
        [SerializeField] internal string[] Items = new string[0];
        [Tooltip("Where it lies: the middle of its bottom, in the prefab's space.")]
        [SerializeField] internal Vector3[] Points = new Vector3[0];
        [Tooltip("Which way its long side lies, degrees about up in the prefab's space.")]
        [SerializeField] internal float[] Yaws = new float[0];
        [Tooltip("How the item lies there (flat when missing).")]
        [SerializeField] internal SpotPose[] Poses = new SpotPose[0];
        [Tooltip("Leaning: degrees its top is tipped back from upright.")]
        [SerializeField] internal float[] Tilts = new float[0];

        /// <summary>The pose of spot <paramref name="k"/> (flat for a prefab built before poses).</summary>
        public SpotPose PoseOf(int k) => SpotSet.PoseIn(Poses, k);

        /// <summary>The tilt of spot <paramref name="k"/>, degrees.</summary>
        public float TiltOf(int k) => SpotSet.TiltIn(Tilts, k);

        /// <summary>These spots as plain data, for the dressing's plan.</summary>
        public SpotSet Set => new(Items, Points, Yaws, Poses, Tilts);
    }
}
