using Unity.Loading;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The models' baked maps as loadable references (P27): slice by slice in the order of <see cref="ShapeLibrary.Models"/>,
    /// in the game's built content (<see cref="Stealth.Game.GameContent"/>, <c>Data/Content</c>), not in the player — only
    /// the slices of what a house shows are loaded, copied into the arrays and let go (<see cref="ShapeLibrary"/>).
    /// The builder writes it (AssetBuilder.Shapes).
    /// </summary>
    public class ShapeMapsContent : ScriptableObject
    {
        [Tooltip("Normals of the models' detailed versions (BC5, one size), by slice")]
        [SerializeField] internal Loadable<Texture2D>[] Normals = System.Array.Empty<Loadable<Texture2D>>();
        [Tooltip("R occlusion, G outer edges, B cavities (BC7, half the normals' side), by slice")]
        [SerializeField] internal Loadable<Texture2D>[] Masks = System.Array.Empty<Loadable<Texture2D>>();
    }
}
