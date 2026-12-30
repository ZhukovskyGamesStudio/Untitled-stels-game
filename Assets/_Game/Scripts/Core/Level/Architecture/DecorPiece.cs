using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Pieces of the style architecture kit (Art/Models/StyleKit, prefabs in <see cref="StyleKit"/>). Append only.</summary>
    public enum DecorKind
    {
        Baseboard, Crown, Rail, Wainscot, Pipes, PipeClamp, Strip, Pilaster, Casing, Arch, Beam, IBeam, Coffer, Tray, TrayHanger,
        FloorFinish, WallFinish, CeilingFinish,
        /// <summary>Decals: a quad with one of the style's decay / poster materials (<see cref="DecorPiece.Variant"/>).</summary>
        FloorDecal, WallDecal, Poster,
        /// <summary>Where the pipes along a wall turn up into the ceiling (before a lamp or a panel over a door).</summary>
        PipeBend,
        /// <summary>Something hung on a wall for the look of it: <see cref="DecorPiece.Variant"/> is its <see cref="WallThing"/> (<see cref="StyleKit.Things"/>).</summary>
        WallThing,
        /// <summary>The wall angle of a suspended ceiling: a thin strip under a tiled ceiling all round the room (<see cref="StyleKit.CeilingEdge"/>).</summary>
        CeilingEdge,
        /// <summary>A coved sheet skirting in place of the baseboard (<see cref="StyleGeometry.Cove"/>).</summary>
        CoveBase,
        /// <summary>A corridor's handrail, a metre stretched along the wall (<see cref="StyleGeometry.Handrail"/>), and the piece that turns its end back to the wall.</summary>
        Handrail, HandrailEnd,
        /// <summary>A slim pressed-steel door frame (<see cref="DoorTrim.SteelFrame"/>): a jamb, one each side, and its head, a metre stretched over both.</summary>
        FrameJamb, FrameHead,
        /// <summary>A mark of years of use (<see cref="HouseTraces"/>): a quad with a cell of the marks' sheet (<see cref="DecorPiece.Variant"/>, <see cref="TraceAtlas"/>).</summary>
        Trace,
        /// <summary>A wall guard over an outside corner of a hospital's passages (<see cref="StyleGeometry.Handrail"/>): from the corner along +X and back round it.</summary>
        CornerGuard,
    }

    /// <summary>One piece to place: a kit prefab (or a finish quad) and its transform; finishes carry their size in metres.</summary>
    public struct DecorPiece
    {
        public DecorKind Kind { get; init; }
        public Vector3 Position { get; init; }
        public Quaternion Rotation { get; init; }
        public Vector3 Scale;
        /// <summary>Finish quads: size (x, y) and the world offset of their corner (z, w) in metres, for texture tiling.</summary>
        public Vector4 Surface { get; init; }
        /// <summary>Decals: which material of the style's list.</summary>
        public int Variant { get; init; }
        /// <summary>A finish of the bank vault: its steel cladding and floor plate (<see cref="StyleKit.VaultWall"/>), whatever the style.</summary>
        public bool Vault { get; init; }
        /// <summary>A floor finish that is a door's threshold strip (<see cref="StyleKit.Threshold"/>).</summary>
        public bool Threshold { get; init; }
        /// <summary>A decal of a dead room's ruin (<see cref="StyleKit.RuinFloor"/>, <see cref="StyleKit.RuinWall"/>), whatever the style.</summary>
        public bool Ruin { get; init; }
        /// <summary>A mark drawn from right to left.</summary>
        public bool Mirrored { get; init; }
        /// <summary>A floor finish that is standing water over a flooded dead room (<see cref="StyleKit.Flood"/>).</summary>
        public bool Flood { get; init; }
        /// <summary>A wall finish that is a hospital corridor's stripe in its department's colour (<see cref="StyleKit.UnitBands"/>, <see cref="Wayfinding"/>).</summary>
        public HospitalUnit Unit { get; init; }
        // (Variant of a wall finish: 0 the style's wall, 1 + 2k the k-th room look's wall, 2 + 2k its lower band; of a ceiling
        // finish: 0 the style's, k + 1 the k-th room look's ceiling)

        public bool IsQuad => Kind is DecorKind.FloorFinish or DecorKind.WallFinish or DecorKind.CeilingFinish or
                              DecorKind.FloorDecal or DecorKind.WallDecal or DecorKind.Poster or DecorKind.Trace;
    }
}
