using Stealth.Configs;
using Stealth.Level;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The looks of the kinds of houses (Data/Styles/Houses/&lt;kind&gt;.asset, <see cref="HouseLook"/>): made once from the
    /// definitions below, edited by hand from then on. REBUILD_LOOKS=Hospital,Abandoned (or 1) makes them anew.
    /// </summary>
    public static class HouseLooksBuilder
    {
        const string HouseLooksDir = StylesBuilder.StylesDir + "/Houses";

        internal static HouseLook[] BuildHouseLooks()
        {
            EnsureFolder(HouseLooksDir);
            var again = (Environment.GetEnvironmentVariable("REBUILD_LOOKS") ?? "").Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
            var kinds = (HouseKind[])Enum.GetValues(typeof(HouseKind));
            var looks = new HouseLook[kinds.Length];
            foreach (var kind in kinds)
            {
                var path = $"{HouseLooksDir}/{kind}.asset";
                var look = AssetDatabase.LoadAssetAtPath<HouseLook>(path);
                if (look == null || again.Contains("1") || again.Contains(kind.ToString()))
                {
                    bool fresh = look == null;
                    var made = ScriptableObject.CreateInstance<HouseLook>();
                    made.name = kind.ToString();
                    made.Kind = kind;
                    DefineLook(made);
                    if (fresh) { AssetDatabase.CreateAsset(made, path); look = made; }
                    else { EditorUtility.CopySerialized(made, look); look.name = kind.ToString(); EditorUtility.SetDirty(look); }
                }
                if (look.Surfaces == null && SurfacesBuilder.SurfacesOf(kind) is { } surfaces) { look.Surfaces = surfaces; EditorUtility.SetDirty(look); }
                looks[(int)kind] = look;
            }
            return looks;
        }

        internal static RoomLook Room(RoomType room, string wall, float wallTile, string lower = null, float lowerHeight = 0f, string ceiling = null, float ceilingTile = 1.2f,
            float lowerTile = 1f, bool plain = true) => new()
        {
            Room = room, Wall = StyleKitBuilder.K(wall), WallTile = wallTile, Lower = lower != null ? StyleKitBuilder.K(lower) : null, LowerTile = lowerTile, LowerHeight = lowerHeight, Plain = plain,
            Ceiling = ceiling != null ? StyleKitBuilder.K(ceiling) : null, CeilingTile = ceilingTile,
        };

        static RoomFloor Under(RoomType room, string material, float tile) => new() { Room = room, Material = StyleKitBuilder.K(material), Tile = tile };

        /// <summary>The height of a hospital corridor's handrail, and of the band under it, metres.</summary>
        const float HandrailHeight = 0.92f;

        /// <summary>How many metres a repeat of the roller paint's texture covers in a hospital, and of the vinyl wall protection's (generate_surfaces.wallpaint, generate_finishes.wall_guard).</summary>
        const float PaintTile = 1.25f, GuardTile = 1.2f;

        /// <summary>The material wears the painted plaster's texture (SurfacesBuilder.WallPaint).</summary>
        static bool IsPaint(Material m)
        {
            var map = m != null ? m.GetTexture("_BumpMap") : null;
            return map != null && AssetDatabase.GetAssetPath(map).Contains("/wallpaint/");
        }

        /// <summary>
        /// A hospital's finishes after the first (off-white over the blue guard band), one a house (<see cref="HospitalProfile.FinishOf"/>):
        /// calm walls — white or cream — over a guard band in the house's one accent (<see cref="HouseLook.Accents"/>, the same
        /// order) and a polished floor: warm cream over sand and beige vinyl; white over sage and warm terrazzo; white over
        /// stone, its rails claret, and grey terrazzo; an old building's white over green tiles and grey floor tiles.
        /// </summary>
        static void ClinicFinishes(RoomType t, List<RoomLook> looks, List<RoomFloor> floors)
        {
            bool way = t is RoomType.Corridor or RoomType.Lobby or RoomType.NurseStation;
            void Add(string wall, string lower, float height, float lowerTile, string floor, float tile)
            {
                looks.Add(Room(t, wall, 2.5f, lower, way ? HandrailHeight : height, "Clinic_Ceiling", 1.2f, lowerTile));
                floors.Add(Under(t, floor, tile));
            }
            Add("Clinic_WardWall", "Clinic_GuardSand", 1f, 2f, "Clinic_VinylBeige", 1.5f);
            if (way) Add("Paint_White", "Clinic_GuardSage", 1f, 2f, "Clinic_TerrazzoWarm", 2f); else Add("Paint_White", "Clinic_GuardSage", 1f, 2f, "Clinic_VinylGrey", 1.5f);
            if (way) Add("Paint_White", "Clinic_GuardStone", 1f, 2f, "Clinic_Terrazzo", 2f); else Add("Paint_White", "Clinic_GuardStone", 1f, 2f, "Clinic_VinylGrey", 1.5f);
            if (way) Add("Paint_White", "Fin_TileGreen", 1f, 0.6f, "Fin_FloorTileGrey", 1.2f); else Add("Clinic_Wall", "Fin_TileWhite", 1.2f, 0.6f, "Fin_FloorTileBeige", 1.2f);
        }

        /// <summary>Plain trim: door casings and skirting, no cornices, panels, rails or light slits.</summary>
        static void PlainTrim(HouseLook h, bool pipes, CeilingKind ceiling)
        {
            h.OwnTrim = true;
            h.Doors = DoorTrim.Casing;
            h.Baseboard = true;
            h.Pipes = pipes;
            h.Ceiling = ceiling;
        }

        static void DefineLook(HouseLook h)
        {
            var looks = new List<RoomLook>();
            var floors = new List<RoomFloor>();
            var types = (RoomType[])Enum.GetValues(typeof(RoomType));
            var scanned = new[] { ModelFamily.Realistic };
            switch (h.Kind)
            {
                case HouseKind.Office:
                case HouseKind.TestRooms: // (laid out and furnished as an office)
                    // the style's own: beige paint, carpet, acoustic ceilings
                    h.ShellIn = scanned;
                    break;

                case HouseKind.Business:
                    // a business centre that wants to please: pale plaster, dark wood, parquet where people are received
                    h.ShellIn = scanned;
                    h.Trim = StyleKitBuilder.K("Real_DarkWood");
                    looks.Add(Room(RoomType.Lobby, "Real_Plaster2", 2.5f, "Real_PaneledWood", 1.4f, "Ceiling_Plain", 2f, plain: false));
                    looks.Add(Room(RoomType.Meeting, "Real_Plaster2", 2.5f, "Real_PaneledWood", 0.9f, "Real_CeilingTiles", 1.2f, plain: false));
                    looks.Add(Room(RoomType.Office, "Real_Plaster", 2.5f, null, 0f, "Fin_Acoustic", 1.2f, plain: false));
                    floors.Add(Under(RoomType.Meeting, "Real_Herringbone", 2f));
                    floors.Add(Under(RoomType.Corridor, "Real_Laminate", 2f));
                    floors.Add(Under(RoomType.Hall, "Real_Marble", 2f));
                    h.Grade.Temperature = 0f; // (warm lamps now: HouseLight)
                    h.Grade.Saturation = 3f;
                    break;

                case HouseKind.DataCenter:
                    // machines first: white panels, smooth grey floors, services in the open, cold light
                    h.ShellIn = scanned;
                    PlainTrim(h, pipes: true, CeilingKind.Trays);
                    h.Trim = StyleKitBuilder.K("Trim_Metal");
                    foreach (var t in new[] { RoomType.Server, RoomType.ControlRoom, RoomType.Corridor, RoomType.Hall, RoomType.Lab })
                    {
                        looks.Add(Room(t, "Wall_Panels", 2f, null, 0f, "Fin_Acoustic"));
                        floors.Add(Under(t, t is RoomType.Server or RoomType.ControlRoom ? "Real_ConcreteClean" : "Floor_Lino", 1.2f));
                    }
                    h.Grade.Temperature = 0f; // (cold lamps now: HouseLight)
                    h.Grade.Saturation = -6f;
                    h.Air.AmbientTint = new Color(0.94f, 0.98f, 1.06f);
                    break;

                case HouseKind.Warehouse:
                    // painted block, bare concrete, corrugated deck, everything overhead in sight
                    h.ShellIn = scanned;
                    PlainTrim(h, pipes: true, CeilingKind.Trays);
                    h.Wall = StyleKitBuilder.K("Shop_Wall"); h.WallTile = 2f;
                    h.Floor = StyleKitBuilder.K("Real_HangarConcrete"); h.FloorTile = 3f;
                    h.Trim = StyleKitBuilder.K("Trim_Metal");
                    foreach (var t in new[] { RoomType.Storage, RoomType.Corridor, RoomType.Hall, RoomType.Lobby, RoomType.OpenSpace, RoomType.CopyRoom })
                    {
                        looks.Add(Room(t, "Shop_Wall", 2f, "Shop_WallLower", 1.2f, t is RoomType.Lobby or RoomType.Corridor ? "Ceiling_Concrete" : "Shop_Ceiling", 1.5f, 2f));
                        floors.Add(Under(t, "Real_HangarConcrete", 3f));
                    }
                    h.Grade.Saturation = -5f;
                    h.Grade.Contrast = 3f;
                    break;

                case HouseKind.Headquarters:
                    // the head office: stone underfoot, panelling, deep carpets
                    h.ShellIn = scanned;
                    h.Trim = StyleKitBuilder.K("Real_DarkWood");
                    looks.Add(Room(RoomType.Lobby, "Real_PaneledWood", 2f, null, 0f, "Ceiling_Plain", 2f, plain: false));
                    looks.Add(Room(RoomType.Meeting, "Real_PaneledWood", 2f, null, 0f, "Ceiling_Plain", 2f, plain: false));
                    looks.Add(Room(RoomType.Office, "Real_Plaster2", 2.5f, "Real_PaneledWood", 1.0f, "Ceiling_Plain", 2f, plain: false));
                    looks.Add(Room(RoomType.Corridor, "Real_Plaster2", 2.5f, "Real_PaneledWood", 1.0f, "Ceiling_Plain", 2f, plain: false));
                    floors.Add(Under(RoomType.Corridor, "Real_Marble", 2f));
                    floors.Add(Under(RoomType.Hall, "Real_Marble", 2f));
                    floors.Add(Under(RoomType.Meeting, "Floor_CarpetCharcoal", 1f));
                    floors.Add(Under(RoomType.Office, "Floor_CarpetCharcoal", 1f));
                    h.Grade.Temperature = 0f; // (warm lamps now: HouseLight)
                    h.Grade.Contrast = 4f;
                    h.Air.Ambient = 0.9f;
                    break;

                case HouseKind.Hospital:
                    // washable paint over a wall-protection band to 1 m, acoustic tiles, sheet vinyl; the wards warmer; the
                    // theatres and imaging rooms in white panels over a seamless floor; the plant room and the stairs: the style's plain wall and floor (none of its room looks: KeepStyleRooms is off)
                    PlainTrim(h, pipes: false, CeilingKind.None);
                    // slim steel door frames and a handrail along the corridors (they wore the style's carved brown wood)
                    h.Doors = DoorTrim.SteelFrame;
                    h.Trim = StyleKitBuilder.K("Clinic_Frame");
                    h.Threshold = StyleKitBuilder.K("Clinic_Threshold");
                    h.Handrail = true;
                    // one accent a house, in the order of its finishes (HospitalProfile.FinishOf): blue, sand, sage, claret over
                    // stone, the old building's teal; every guard band and rail of the house wears it
                    HouseAccent Accent(string band, string rail) => new() { Band = StyleKitBuilder.K(band), BandTile = GuardTile, Rail = StyleKitBuilder.K(rail) };
                    h.Accents = new[]
                    {
                        Accent("Clinic_Guard", "Clinic_RailBlue"), Accent("Clinic_GuardSand", "Clinic_RailSteel"), Accent("Clinic_GuardSage", "Clinic_RailSage"),
                        Accent("Clinic_GuardStone", "Clinic_RailClaret"), Accent("Clinic_GuardTeal", "Clinic_RailSteel"),
                    };
                    h.Cove = StyleKitBuilder.K("Clinic_VinylGrey"); // (the floor's sheet turned up the wall: no wooden skirting in a hospital)
                    h.KeepStyleRooms = false;
                    foreach (var t in types)
                    {
                        if (t is RoomType.Utility or RoomType.Hall) continue;
                        // wet rooms tiled to head height (white over porcelain, blue over mosaic), the staff kitchen's splash
                        // band; the corridors, wards and staff rooms in the house's finish (HospitalProfile.FinishOf)
                        if (t is RoomType.Restroom or RoomType.LockerRoom or RoomType.Bathroom or RoomType.DirtyUtility)
                        {
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Fin_TileWhite", 1.8f, "Clinic_CeilingMetal", 1.2f, 0.6f));
                            floors.Add(Under(t, "Fin_FloorTileGrey", 1.2f));
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Fin_TileBlue", 1.5f, "Clinic_CeilingMetal", 1.2f, 0.6f));
                            floors.Add(Under(t, "Fin_MosaicFloor", 0.3f));
                            continue;
                        }
                        if (t == RoomType.Kitchen)
                        {
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Fin_SubwayWhite", 1.4f, "Clinic_CeilingMetal", 1.2f, 0.6f));
                            floors.Add(Under(t, "Clinic_Floor", 2f));
                            continue;
                        }
                        if (t == RoomType.Morgue)
                        {
                            // a morgue is one of four by the seed: theatre panels; white tiles to the ceiling over grey floor
                            // tiles (the cold room); cream tiles to head height under paint over beige tiles (the old
                            // basement morgue); green tiles to 1.5 m under paint over dark tiles
                            looks.Add(Room(t, "Theatre_Wall", 2f, null, 0f, "Clinic_CeilingMetal")); floors.Add(Under(t, "Theatre_Floor", 2f));
                            looks.Add(Room(t, "Fin_TileWhite", 0.6f, null, 0f, "Fin_PlasterCeiling", 2.5f)); floors.Add(Under(t, "Fin_FloorTileGrey", 1.2f));
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Fin_TileCream", 1.9f, "Fin_PlasterCeiling", 2.5f, 0.6f)); floors.Add(Under(t, "Fin_FloorTileBeige", 1.2f));
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Fin_TileGreen", 1.5f, "Fin_PlasterCeiling", 2.5f, 0.6f)); floors.Add(Under(t, "Fin_FloorTileDark", 1.2f));
                            continue;
                        }
                        if (t == RoomType.Pharmacy)
                        {
                            // by what the pharmacy is (ClinicRooms.PharmacyLayoutOf, in its order: DecorLooks.LookPick):
                            // the dispensary's clean white paint over the guard band and light vinyl; the stock room's plain paint
                            // over grey floor tiles; the automated pharmacy's white panels over its glossy seamless floor
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f)); floors.Add(Under(t, "Clinic_VinylBeige", 1.5f));
                            looks.Add(Room(t, "Clinic_Wall", 2f, null, 0f, "Clinic_Ceiling", 1.2f)); floors.Add(Under(t, "Fin_FloorTileGrey", 1.2f));
                            looks.Add(Room(t, "Theatre_Wall", 2f, null, 0f, "Clinic_Ceiling")); floors.Add(Under(t, "Theatre_Floor", 2f));
                            continue;
                        }
                        if (t == RoomType.IntensiveCare)
                        {
                            // by what the intensive care is (ClinicRooms.IcuLayoutOf, in its order: DecorLooks.LookPick):
                            // the single room's white paint over the guard band and grey vinyl; the open bay's warm cream over the
                            // guard band and the clinic floor; the glass cubicles' white paint over terrazzo
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f)); floors.Add(Under(t, "Clinic_VinylGrey", 1.5f));
                            looks.Add(Room(t, "Clinic_WardWall", 2.5f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f)); floors.Add(Under(t, "Clinic_Floor", 2f));
                            looks.Add(Room(t, "Paint_White", 2.5f, null, 0f, "Clinic_Ceiling", 1.2f)); floors.Add(Under(t, "Clinic_Terrazzo", 2f));
                            continue;
                        }
                        if (t == RoomType.Archive)
                        {
                            // by what the archive is (ClinicRooms.ArchiveLayoutOf, in its order: DecorLooks.LookPick): the
                            // chart room's clinic paint over the guard band and blue vinyl; the compact store's plain paint over
                            // dark floor tiles; the box store's painted block under a bare concrete ceiling over grey epoxy
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f)); floors.Add(Under(t, "Fin_VinylBlue", 1.5f));
                            looks.Add(Room(t, "Clinic_Wall", 2.5f, null, 0f, "Clinic_Ceiling", 1.2f)); floors.Add(Under(t, "Fin_FloorTileDark", 1.2f));
                            looks.Add(Room(t, "Fin_BlockPainted", 1.2f, "Fin_BlockGrey", 1.2f, "Ceiling_Concrete", 3f, 1.2f)); floors.Add(Under(t, "Shop_Floor", 2f));
                            continue;
                        }
                        if (t == RoomType.Lab)
                        {
                            // a lab is one of three by the seed: paint over the guard band and vinyl; white subway tile to 1.4 m
                            // over grey floor tiles (the wet benches); the clean room's white panels over its seamless floor
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f)); floors.Add(Under(t, "Clinic_Floor", 2f));
                            looks.Add(Room(t, "Clinic_Wall", 2f, "Fin_SubwayWhite", 1.4f, "Clinic_Ceiling", 1.2f, 0.6f)); floors.Add(Under(t, "Fin_FloorTileGrey", 1.2f));
                            looks.Add(Room(t, "Theatre_Wall", 2f, null, 0f, "Clinic_Ceiling")); floors.Add(Under(t, "Theatre_Floor", 2f));
                            continue;
                        }
                        bool theatre = t is RoomType.Operating or RoomType.Imaging;
                        // ceilings: mineral tiles in a T-bar grid in the rooms, clip-in metal pans along the corridors and in
                        // the theatres (they are washed), plain plaster over the stores (a bare batten hangs there)
                        string over = t is RoomType.Corridor or RoomType.Lobby ? "Clinic_CeilingMetal" : t is RoomType.Storage or RoomType.ChargingStation ? "Fin_PlasterCeiling" : "Clinic_Ceiling";
                        float overTile = over == "Fin_PlasterCeiling" ? 2.5f : 1.2f;
                        looks.Add(theatre ? Room(t, "Theatre_Wall", 2f, null, 0f, "Clinic_CeilingMetal")
                            : Room(t, t == RoomType.Ward ? "Clinic_WardWall" : "Clinic_Wall", 2f, "Clinic_Guard", t is RoomType.Corridor or RoomType.NurseStation or RoomType.Lobby ? HandrailHeight : 1f, over, overTile, 2f));
                        floors.Add(Under(t, theatre ? "Theatre_Floor" : "Clinic_Floor", 2f));
                        if (HospitalProfile.WearsFinish(t)) ClinicFinishes(t, looks, floors);
                        // a dental clinic's (ClinicRooms.SpecialtyOf, second: DecorLooks.LookPick): the surgeries in white
                        // paint over mint subway tile to 1.2 m and grey vinyl; the practice's reception oak-panelled under white
                        // paint over a wood-look floor
                        if (t == RoomType.Infirmary)
                        {
                            looks.Add(Room(t, "Paint_White", 2.5f, "Fin_SubwayGreen", 1.2f, "Clinic_Ceiling", 1.2f, 0.6f));
                            floors.Add(Under(t, "Clinic_VinylGrey", 1.5f));
                        }
                        if (t == RoomType.Lobby)
                        {
                            looks.Add(Room(t, "Paint_White", 2.5f, "Real_PaneledWood", 1.2f, "Clinic_Ceiling", 1.2f, 1.4f));
                            floors.Add(Under(t, "Real_Laminate", 2f));
                        }
                        // an eye clinic's (third): the examination rooms in slate paint (a dim room for the charts and the
                        // slit lamp) over the clinic's guard band and warm terrazzo (blue vinyl under slate blue was one colour); the optician's shop in white over herringbone
                        if (t == RoomType.Infirmary)
                        {
                            looks.Add(Room(t, "Paint_Slate", 2.5f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f));
                            floors.Add(Under(t, "Clinic_TerrazzoWarm", 2f));
                        }
                        if (t == RoomType.Lobby)
                        {
                            looks.Add(Room(t, "Paint_White", 2.5f, null, 0f, "Clinic_Ceiling", 1.2f));
                            floors.Add(Under(t, "Real_Herringbone", 2f));
                        }
                        if (t is RoomType.Infirmary or RoomType.Lobby) ClinicFinishes(t, looks, floors); // (a general hospital's, after the clinics' own)
                        // the clinics' imaging (second the dental clinic's, third the eye clinic's: DecorLooks.LookPick): the X-ray
                        // room in white paint over the guard band and grey vinyl; the eye diagnostics dim, in slate over warm terrazzo
                        if (t == RoomType.Imaging)
                        {
                            looks.Add(Room(t, "Paint_White", 2.5f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f));
                            floors.Add(Under(t, "Clinic_VinylGrey", 1.5f));
                            looks.Add(Room(t, "Paint_Slate", 2.5f, "Clinic_Guard", 1f, "Clinic_Ceiling", 1.2f, 2f));
                            floors.Add(Under(t, "Clinic_TerrazzoWarm", 2f));
                        }
                    }
                    // the paint's roller stipple at its real size (the texture is drawn for 1.25 m; the other houses' looks say 2.5,
                    // twice as coarse), the wall protection's emboss at its own
                    for (int i = 0; i < looks.Count; i++)
                    {
                        var look = looks[i];
                        if (IsPaint(look.Wall)) look.WallTile = PaintTile;
                        if (look.Lower != null && look.Lower.name.StartsWith("Clinic_Guard")) look.LowerTile = GuardTile;
                        looks[i] = look;
                    }
                    h.Traces = 1f; // (years of trolleys, hands and leaks: HouseTraces)
                    h.Grade.Temperature = 0f; // (the lamps carry the colour now: HouseLight)
                    h.Grade.Saturation = -3f;
                    h.Air.AmbientTint = new Color(0.97f, 1f, 1.03f);
                    break;

                case HouseKind.Garage:
                    // the hall, the parts store and the mechanics' rooms in painted block with a dark band, epoxy, a metal deck;
                    // the booth in filter panels over a grating; the front rooms keep the style's
                    PlainTrim(h, pipes: true, CeilingKind.Trays);
                    foreach (var t in new[] { RoomType.Workshop, RoomType.Storage, RoomType.LockerRoom })
                    {
                        looks.Add(Room(t, "Shop_Wall", 2f, "Shop_WallLower", 1.2f, "Shop_Ceiling", 1f, 2f));
                        floors.Add(Under(t, "Shop_Floor", 2f));
                    }
                    looks.Add(Room(RoomType.PaintBooth, "Booth_Wall", 1f, null, 0f, "Booth_Ceiling", 1f));
                    floors.Add(Under(RoomType.PaintBooth, "Booth_Floor", 1f));
                    h.Grade.Contrast = 3f;
                    break;

                case HouseKind.Apartments:
                    // papered flats over parquet, painted kitchens over tiles, tiled bathrooms, the stairwell's oil-painted band
                    PlainTrim(h, pipes: false, CeilingKind.None);
                    h.KeepStyleRooms = false;
                    foreach (var t in types)
                    {
                        switch (t)
                        {
                            // the technical basement (every room under the street floor wears this: DecorLooks.LookType) and
                            // the plant rooms and the whole basement (DecorLooks.LookType): bare concrete walls, ceiling and floor — a real
                            // block basement, not a finished storey (the user, 2026-12-18)
                            case RoomType.Utility:
                                looks.Add(Room(t, "Real_ConcreteWall", 3f, null, 0f, "Ceiling_Concrete", 3f, 3f));
                                floors.Add(Under(t, "Real_HangarConcrete", 3f));
                                break;
                            // every flat is decorated its own way (each room one of these, by the seed): papers of three
                            // patterns over parquet, laminate or carpet; kitchens with a splash band of their own tiles; bathrooms
                            // tiled to the ceiling or to head height, over their own floor tiles or mosaic
                            case RoomType.Living:
                                looks.Add(Room(t, "Home_Wallpaper", 1.2f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Home_Parquet", 1.5f));
                                looks.Add(Room(t, "Fin_PaperStripe", 0.53f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Real_Laminate", 2f));
                                looks.Add(Room(t, "Fin_PaperFloral", 0.53f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Real_Herringbone", 2f));
                                break;
                            case RoomType.Bedroom:
                                looks.Add(Room(t, "Home_WallpaperBed", 1.2f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Home_Parquet", 1.5f));
                                looks.Add(Room(t, "Fin_PaperFloral", 0.53f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Floor_CarpetBlue", 1f));
                                looks.Add(Room(t, "Fin_PaperBlue", 0.53f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Real_Laminate", 2f));
                                break;
                            case RoomType.FlatHall:
                                looks.Add(Room(t, "Home_WallpaperHall", 1.2f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Home_Parquet", 1.5f));
                                looks.Add(Room(t, "Fin_PaperDiamond", 0.53f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Fin_VinylBeige", 1.5f));
                                break;
                            case RoomType.Kitchen:
                                looks.Add(Room(t, "Home_KitchenWall", 2f, "Home_KitchenTile", 1.5f, "Home_Ceiling", 2f, 1.2f)); floors.Add(Under(t, "Home_KitchenFloor", 1.2f));
                                looks.Add(Room(t, "Paint_White", 2.5f, "Fin_SubwayWhite", 1.5f, "Home_Ceiling", 2f, 0.6f)); floors.Add(Under(t, "Fin_FloorTileBeige", 1.2f));
                                looks.Add(Room(t, "Paint_Sage", 2.5f, "Fin_TileCream", 1.4f, "Home_Ceiling", 2f, 0.6f)); floors.Add(Under(t, "Fin_FloorTileDark", 1.2f));
                                break;
                            case RoomType.Bathroom:
                                looks.Add(Room(t, "Home_BathTile", 1.2f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Home_BathFloor", 0.8f));
                                looks.Add(Room(t, "Fin_TileBlue", 0.6f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Fin_MosaicFloor", 0.3f));
                                looks.Add(Room(t, "Paint_White", 2.5f, "Fin_TileWhite", 1.6f, "Home_Ceiling", 2f, 0.6f)); floors.Add(Under(t, "Fin_FloorTileGrey", 1.2f));
                                looks.Add(Room(t, "Fin_MosaicGrey", 0.3f, null, 0f, "Home_Ceiling", 2f)); floors.Add(Under(t, "Fin_FloorTileDark", 1.2f));
                                break;
                            default:
                                looks.Add(Room(t, "Home_StairWall", 2f, "Home_StairLower", 1.5f, "Home_Ceiling", 2f, 2f));
                                floors.Add(Under(t, "Home_StairFloor", 1.2f));
                                break;
                        }
                    }
                    h.Grade.Temperature = 0f; // (warm lamps now: HouseLight)
                    h.Grade.Saturation = 4f;
                    h.Air.AmbientTint = new Color(1.04f, 1f, 0.95f);
                    break;

                case HouseKind.Abandoned:
                    // a dead research station: steel panels and floor plates, vented ceilings, rust, decals of decay, its own
                    // battered furniture, and the sick green light that is this house's alone
                    PlainTrim(h, pipes: true, CeilingKind.Trays);
                    h.KeepStyleRooms = false;
                    h.Wall = StyleKitBuilder.K("Dr_SteelPanels"); h.WallTile = 2.4f;
                    h.Floor = StyleKitBuilder.K("Dr_FloorPlate"); h.FloorTile = 2f;
                    h.CeilingFinish = StyleKitBuilder.K("Dr_CeilingVents"); h.CeilingTile = 2.4f;
                    h.Trim = h.Pipe = StyleKitBuilder.K("Dr_Rust");
                    h.Beam = StyleKitBuilder.K("Dr_PaintedMetal");
                    h.FloorDecay = StyleKitBuilder.KitDecals("Dc_floor_rust", "Dc_floor_oil", "Dc_floor_scorch", "Dc_floor_rubble");
                    h.WallDecay = StyleKitBuilder.KitDecals("Dc_wall_rust", "Dc_wall_rust", "Dc_wall_leak", "Dc_wall_mold", "Dc_wall_peel", "Dc_wall_scorch"); // rust twice as often
                    h.Posters = StyleKitBuilder.KitDecals(Enumerable.Range(0, 6).Select(i => $"Dc_poster_{i}").ToArray());
                    h.DecayDensity = 0.14f;
                    h.PosterChance = 0.25f;
                    foreach (var t in types)
                    {
                        bool wet = t is RoomType.Restroom or RoomType.LockerRoom or RoomType.Kitchen;
                        bool quarters = t is RoomType.Bedroom or RoomType.Lounge or RoomType.Library or RoomType.Office;
                        if (wet) looks.Add(Room(t, "Dr_SteelPanels", 2.4f, "Wall_TilesWhite", 1.4f));
                        if (quarters || wet || t is RoomType.Infirmary or RoomType.Lab) floors.Add(Under(t, "Dr_Vinyl", 2f));
                    }
                    h.Furniture = ModelFamily.Derelict;
                    h.FurnitureIn = scanned;
                    h.Grade.Exposure = -0.05f;
                    h.Grade.Saturation = -8f;
                    h.Grade.Tint = -8f;
                    h.Grade.ColorFilter = new Color(0.93f, 1f, 0.95f);
                    h.Grade.SplitShadows = new Color(0.38f, 0.52f, 0.47f);
                    h.Grade.SplitHighlights = new Color(0.53f, 0.54f, 0.46f);
                    h.Grade.Split = 0.8f;
                    h.Grade.FilmGrain = 0.12f;
                    h.Grade.Vignette = 0.06f;
                    h.Air.AmbientTint = new Color(0.9f, 1.04f, 0.97f);
                    h.Air.Fog = new Color(0.011f, 0.024f, 0.019f);
                    h.Air.FogColor = 1f;
                    h.Air.FogDensity = 1.35f;
                    break;
            }
            h.RoomLooks = looks.ToArray();
            h.RoomFloors = floors.ToArray();
            DefineLight(h);
        }

        /// <summary>
        /// The kind of tubes each house has (research_notes/per-house-look.md): a hospital in a warm white (4000 K to an eye
        /// held at 5000 K) with cold theatres, 840 office tubes a little green, warm flats off a tube-lit stairwell, a garage's old green tubes with a
        /// warm office, the sodium-amber store of a warehouse, a cold data hall, the abandoned station's drifting tubes.
        /// The identity is in the light: the grades of these houses no longer warm or cool the picture.
        /// </summary>
        static void DefineLight(HouseLook h)
        {
            static RoomLamp Lamp(RoomType room, float kelvin, float tint) => new() { Room = room, Kelvin = kelvin, Tint = tint };
            switch (h.Kind)
            {
                case HouseKind.Office: h.Light = new HouseLight { Kelvin = 4000, Tint = 3, Rooms = new RoomLamp[0] }; break;
                case HouseKind.Business: h.Light = new HouseLight { Kelvin = 3800, Tint = 1, Rooms = new RoomLamp[0] }; break;
                case HouseKind.Headquarters: h.Light = new HouseLight { Kelvin = 3500, Tint = 0, Rooms = new[] { Lamp(RoomType.Lobby, 3000, 0), Lamp(RoomType.Meeting, 3000, 0) } }; break;
                case HouseKind.DataCenter: h.Light = new HouseLight { Kelvin = 5500, Tint = 0, Rooms = new[] { Lamp(RoomType.Server, 6000, 0) } }; break;
                case HouseKind.Warehouse: h.Light = new HouseLight { Kelvin = 4200, Tint = 2, Rooms = new[] { Lamp(RoomType.Storage, 2200, 0) } }; break;
                case HouseKind.Hospital: h.Light = new HouseLight { Kelvin = 4000, Tint = 0, Adapted = 5000, Rooms = new[] { Lamp(RoomType.Operating, 5500, -1), Lamp(RoomType.Imaging, 5500, 0), Lamp(RoomType.Morgue, 5500, 4) } }; break;
                case HouseKind.Garage: h.Light = new HouseLight { Kelvin = 4500, Tint = 5, Rooms = new[] { Lamp(RoomType.Office, 3200, 0), Lamp(RoomType.Lounge, 3200, 0), Lamp(RoomType.Kitchen, 3200, 0) } }; break;
                case HouseKind.Apartments: h.Light = new HouseLight { Kelvin = 2900, Tint = 0, Rooms = new[] { Lamp(RoomType.Corridor, 4000, 4), Lamp(RoomType.Lobby, 4000, 4), Lamp(RoomType.Hall, 4000, 4), Lamp(RoomType.Living, 2700, 0), Lamp(RoomType.Bedroom, 2700, 0), Lamp(RoomType.Bathroom, 3000, 0), Lamp(RoomType.Kitchen, 3000, 0) } }; break;
                case HouseKind.Abandoned: h.Light = new HouseLight { Kelvin = 4300, Tint = 6, Rooms = new[] { Lamp(RoomType.Lab, 5000, 3), Lamp(RoomType.Server, 5500, 0) } }; break;
            }
        }
    }
}
