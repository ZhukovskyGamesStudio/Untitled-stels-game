using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// Where a piece of furniture's own things lie (on a prefab, written by the asset builder): a model shows no loose things
    /// of its own — a keyboard, a book, shoes, a stethoscope baked into it looked like things to take and were not — its
    /// script names each such thing <c>Loose&lt;Item&gt;{n}</c> (the item's shape id: LooseGamekeyboard0, LooseBook1…), the
    /// builder takes it off the model and keeps its place here; now and then the real item lies there instead
    /// (<see cref="PropDressing"/>, on the server).
    /// </summary>
    public class PropSpots : MonoBehaviour
    {
        [Tooltip("The item of each spot (ItemCatalog shape ids).")]
        public string[] Items = new string[0];
        [Tooltip("Where it lies: the middle of its bottom, in the prefab's space.")]
        public Vector3[] Points = new Vector3[0];
        [Tooltip("Which way its long side lies, degrees about up in the prefab's space.")]
        public float[] Yaws = new float[0];
    }
}
