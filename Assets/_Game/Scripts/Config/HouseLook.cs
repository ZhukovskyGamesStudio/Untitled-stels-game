using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// What one kind of house looks like over the visual style (Data/Styles/Houses/&lt;kind&gt;.asset, one per
    /// <see cref="HouseKind"/>, edited by hand: the asset builder makes a missing one and never overwrites it): its shell and
    /// finishes, its rooms, its decay, which models its furniture is, its materials, its light and its colours. An empty
    /// part keeps the style's. Picture only: robots see the same light and the same house in any look.
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/House Look")]
    public class HouseLook : ScriptableObject
    {
        public HouseKind Kind;
        [Tooltip("The shell, the rooms and the decay only in styles with these models (empty: in every style): a look made of scanned surfaces has no place in a drawn style")]
        [SerializeField] internal ModelFamily[] ShellIn = new ModelFamily[0];

        [Header("Trims and services")]
        [Tooltip("The house has its own trims and services (below); off: the style's")]
        [SerializeField] internal bool OwnTrim;
        [SerializeField] internal DoorTrim Doors = DoorTrim.Casing;
        [SerializeField] internal bool Baseboard = true, Crown;
        [Tooltip("Height of the wall panels, metres (0 = none)")] [SerializeField] internal float WainscotHeight;
        [Tooltip("Height of a chair rail, metres (0 = none)")] [SerializeField] internal float RailHeight;
        [Tooltip("A handrail along the corridors' walls instead of the rail that caps their lower band")] [SerializeField] internal bool Handrail;
        [Tooltip("Pipes along the walls under the ceiling")] [SerializeField] internal bool Pipes;
        [SerializeField] internal CeilingKind Ceiling;
        [Tooltip("Glowing slits in the walls every this many metres (0 = none)")] [SerializeField] internal float StripSpacing;
        [Tooltip("The staircases (Auto: the style's)")] [SerializeField] internal StairChoice Stairs;

        [Header("Finishes (empty = the style's)")]
        [SerializeField] internal Material Floor;
        [Tooltip("Metres covered by one repeat of the texture")] [SerializeField] internal float FloorTile = 2f;
        [SerializeField] internal Material Wall;
        [SerializeField] internal float WallTile = 2f;
        [Tooltip("Under the ceilings")] [SerializeField] internal Material CeilingFinish;
        [SerializeField] internal float CeilingTile = 1.2f;
        [Tooltip("Skirting, cornices, rails, door casings")] [SerializeField] internal Material Trim;
        [Tooltip("A coved sheet skirting of this material instead of the baseboard (none: the style's)")] public Material Cove;
        [SerializeField] internal Material Panel, Column, Beam, Pipe;
        [Tooltip("The strip in a doorway between two floors (none: the style kit's dark one)")] [SerializeField] internal Material Threshold;

        [Header("One accent a house")]
        [Tooltip("The accents such a house may have, one by its seed (DecorLooks.AccentOf); none: the finishes as they are listed")]
        [SerializeField] internal HouseAccent[] Accents = new HouseAccent[0];

        [Header("Rooms of their own")]
        [Tooltip("Rooms not listed below keep what the style gives them; off: they take the finishes above")]
        [SerializeField] internal bool KeepStyleRooms = true;
        [SerializeField] internal RoomLook[] RoomLooks = new RoomLook[0];
        [SerializeField] internal RoomFloor[] RoomFloors = new RoomFloor[0];

        [Header("Decay (decals scattered over the house from its seed)")]
        [SerializeField] internal Material[] FloorDecay = new Material[0];
        [SerializeField] internal Material[] WallDecay = new Material[0];
        [Tooltip("Floor decals per square metre (walls: per metre of wall × 0.6); 0 = none")] [SerializeField] internal float DecayDensity;
        [SerializeField] internal Material[] Posters = new Material[0];
        [Range(0, 1), Tooltip("Chance of a poster on 4 m of wall")] [SerializeField] internal float PosterChance;

        [Range(0, 3), Tooltip("Marks of use, each where its cause is: scuffs along the passages, cracks at doorways, leaks under wet rooms, papers (Level.HouseTraces); 1 = a lived-in house, 0 = none")]
        [SerializeField] internal float Traces;

        [Header("Furniture")]
        [Tooltip("The models and materials the house is furnished with (None: the style's)")]
        [SerializeField] internal ModelFamily Furniture = ModelFamily.None;
        [Tooltip("…in styles with these models")]
        [SerializeField] internal ModelFamily[] FurnitureIn = { ModelFamily.Realistic };
        [Tooltip("What its furniture and fittings are made of (Data/Styles/Surfaces; none: the models' own materials)")]
        [SerializeField] internal SurfaceSet Surfaces;
        [Tooltip("…in styles with these models")]
        [SerializeField] internal ModelFamily[] SurfacesIn = { ModelFamily.Realistic };
        [Tooltip("Materials of the house's furniture and fittings changed one for another (after the models' own materials)")]
        [SerializeField] internal MaterialSwap[] Materials = new MaterialSwap[0];

        [Header("Light and colour (over the style's)")]
        [SerializeField] internal HouseGrade Grade = new();
        [SerializeField] internal HouseAir Air = new();
        [Tooltip("The colour of its lamps' light: what kind of tubes the building has (the identity is in the light, not in the grade)")]
        public HouseLight Light = new();

        /// <summary>The shell is dressed in a style with these models.</summary>
        public bool ShellAppliesIn(ModelFamily family) => ShellIn == null || ShellIn.Length == 0 || Array.IndexOf(ShellIn, family) >= 0;

        /// <summary>The models its furniture is in a style with these models (None: the style's own).</summary>
        public ModelFamily FurnitureFor(ModelFamily family) =>
            Furniture != ModelFamily.None && FurnitureIn != null && Array.IndexOf(FurnitureIn, family) >= 0 ? Furniture : ModelFamily.None;

        /// <summary>What its things are made of in a style with these models (null: the models' own materials).</summary>
        public SurfaceSet SurfacesFor(ModelFamily family) => Surfaces != null && SurfacesIn != null && Array.IndexOf(SurfacesIn, family) >= 0 ? Surfaces : null;

        bool HasShell => OwnTrim || Stairs != StairChoice.Auto || Floor != null || Wall != null || CeilingFinish != null || Trim != null || Cove != null || Panel != null || Column != null
            || Beam != null || Pipe != null || !KeepStyleRooms || Count(RoomLooks) > 0 || Count(RoomFloors) > 0 || DecayDensity > 0f || PosterChance > 0f || Traces > 0f;

        static int Count(Array a) => a?.Length ?? 0;

        /// <summary>The style's geometry dressed for this house (the style's own when the look has nothing to say about it).</summary>
        public StyleGeometry Dress(StyleGeometry g)
        {
            if (g == null || !HasShell || !ShellAppliesIn(g.Family)) return g;
            var s = g.Clone();
            if (OwnTrim)
            {
                s.Doors = Doors;
                s.Baseboard = Baseboard;
                s.Crown = Crown;
                s.WainscotHeight = WainscotHeight;
                s.RailHeight = RailHeight;
                s.Handrail = Handrail;
                s.Pipes = Pipes;
                s.Ceiling = Ceiling;
                s.StripSpacing = StripSpacing;
            }
            if (Stairs != StairChoice.Auto) s.Stairs = Stairs;
            if (Floor != null) { s.Floor = Floor; s.FloorTile = FloorTile; }
            if (Wall != null) { s.Wall = Wall; s.WallTile = WallTile; }
            if (CeilingFinish != null) { s.CeilingFinish = CeilingFinish; s.CeilingTile = CeilingTile; }
            if (Trim != null) s.Trim = Trim;
            if (Cove != null) s.Cove = Cove;
            if (Panel != null) s.Panel = Panel;
            if (Column != null) s.Column = Column;
            if (Beam != null) s.Beam = Beam;
            if (Pipe != null) s.Pipe = Pipe;
            if (Threshold != null) s.Threshold = Threshold;
            s.RoomLooks = Merge(KeepStyleRooms ? g.RoomLooks : null, RoomLooks, r => r.Room);
            s.RoomFloors = Merge(KeepStyleRooms ? g.RoomFloors : null, RoomFloors, r => r.Room);
            s.FloorDecay = FloorDecay ?? new Material[0];
            s.WallDecay = WallDecay ?? new Material[0];
            s.Posters = Posters ?? new Material[0];
            s.DecayDensity = DecayDensity;
            s.PosterChance = PosterChance;
            s.Traces = Traces;
            return s;
        }

        /// <summary>
        /// The same with the accent this house has (<see cref="Accents"/>, <see cref="Level.DecorLooks.AccentOf"/>): its
        /// rails, and its guard band wherever a room's look has the first accent's.
        /// </summary>
        public StyleGeometry Dress(StyleGeometry g, Level.LevelLayout layout)
        {
            var s = Dress(g);
            if (s == null || ReferenceEquals(s, g) || Count(Accents) == 0) return s;
            var accent = Accents[Level.DecorLooks.AccentOf(layout) % Accents.Length];
            if (accent.Rail != null) s.Rail = accent.Rail;
            if (accent.Band == null || accent.Band == Accents[0].Band) return s;
            s.RoomLooks = (RoomLook[])s.RoomLooks.Clone(); // (Merge may have given the look's own list)
            for (int i = 0; i < s.RoomLooks.Length; i++)
                if (s.RoomLooks[i].Lower != null && s.RoomLooks[i].Lower == Accents[0].Band) { s.RoomLooks[i].Lower = accent.Band; s.RoomLooks[i].LowerTile = accent.BandTile; }
            return s;
        }

        /// <summary>The house's own entries, then the style's for the rooms the house does not list.</summary>
        static T[] Merge<T>(T[] style, T[] own, Func<T, RoomType> room)
        {
            own ??= new T[0];
            if (style == null || style.Length == 0) return own;
            var kept = Array.FindAll(style, e => Array.FindIndex(own, o => room(o) == room(e)) < 0);
            var all = new T[own.Length + kept.Length];
            own.CopyTo(all, 0);
            kept.CopyTo(all, own.Length);
            return all;
        }
    }
}
