using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a piece's own picture is drawn on. In the order of <see cref="LevelArt.Pictures"/>: append only.</summary>
    public enum PictureKind { Boards, Mirror, Projector, Directory }

    /// <summary>
    /// One picture of a sheet of them (a texture cut into <see cref="Cols"/> × <see cref="Rows"/> cells, cell 0 top left) for
    /// the flat faces of a mesh (<see cref="ScreenFaces"/>); what is no such face lies on the middle of <see cref="Rest"/>.
    /// </summary>
    public struct PictureSheet
    {
        public int Cols { get; init; }
        public int Rows { get; init; }
        public int Cell { get; init; }
        public int Rest { get; init; }
        /// <summary>A face smaller than this either way gets no picture, metres.</summary>
        public float MinSide { get; init; }
        /// <summary>Faces lying flat count too (a panel's display).</summary>
        public bool Lying { get; init; }
    }
}
