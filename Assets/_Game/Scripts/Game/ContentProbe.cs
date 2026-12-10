using Unity.Loading;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// A catalogue of one picture, to prove the content pipeline end to end (P27 step 1): built into the content
    /// directory, shipped with the player, registered, its picture loaded and released on demand (scenario "content").
    /// Dev tooling; the real catalogues follow the same path.
    /// </summary>
    public class ContentProbe : ScriptableObject
    {
        [Tooltip("A picture loaded only when asked for (one model's baked normals)")]
        [SerializeField] internal Loadable<Texture2D> Picture;
    }
}
