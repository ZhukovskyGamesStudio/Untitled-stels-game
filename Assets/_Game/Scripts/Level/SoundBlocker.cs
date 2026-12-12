using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Marks a level piece that muffles sound (walls, slabs, doors). Colliders without it count as furniture.
    /// How much each material lets through — Data/Config/Perception (Hearing).
    /// </summary>
    public class SoundBlocker : MonoBehaviour
    {
        [SerializeField] internal SoundMaterial Material = SoundMaterial.Wall;
    }
}
