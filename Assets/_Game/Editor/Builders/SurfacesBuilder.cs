using Stealth.Configs;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What things are made of: the PBR surfaces of Art/Textures/Surfaces (Tools/Art/generate_surfaces.py) on the furniture
    /// and fittings of a house (<see cref="SurfaceSet"/>, worn by the houses whose <see cref="HouseLook.Surfaces"/> names it)
    /// and on the items. A surface is neutral: a thing keeps its colour, the surface gives it grain, sheen and wear.
    /// </summary>
    public static class SurfacesBuilder
    {
        internal const string SurfaceTextures = Root + "/Art/Textures/Surfaces", CoverTextures = Root + "/Art/Textures/Covers", SurfacesDir = StylesBuilder.StylesDir + "/Surfaces";

        /// <summary>A surface: how many metres one tile covers (the models' UVs are metres), how light its texture is.</summary>
        static readonly Dictionary<string, SurfaceLook> Surfaces = new()
        {
            // Relief (slow waves, 1 ≈ 2°) of the hard, made-flat surfaces is a fraction of a degree: with the textures' own
            // hand-sized waviness at about 1° (ten times a scan of the clean material: measured 2026-12-22 against fifteen
            // CC0 scans) every lamp's highlight on a locker, a shelf's back or a screen broke into pebbles and blotches.
            // (factory paint is even: its clouds at 0.035 mottled a server rack and a steel cabinet like plaster)
            ["powdercoat"] = new(0.6f) { Relief = 0.2f, Clouds = 0.018f, Under = 0.66f, UnderMetal = 1f, UnderSmooth = 0.5f, Smudges = 0.5f, Scratches = 0.45f, Edges = 0.45f },
            // enamel and lacquer (appliances, vending machines, car paint, arcade cabinets): one even gloss — fingerprints dull
            // it in a few places, a chip at an edge shows a dark primer (not steel: under car paint, a cabinet's lacquer or a
            // plastic there is none); heavy prints and a pale rubbed edge read as chalk, not enamel
            ["gloss"] = new(1f) { Relief = 0.1f, Clouds = 0.008f, Under = 0.4f, UnderMetal = 0f, UnderSmooth = 0.35f, Smudges = 0.3f, Scratches = 0.2f, Edges = 0.12f },
            ["plastic"] = new(0.9f) { Relief = 0.15f, Clouds = 0.03f, Lighter = 1.25f, UnderSmooth = 0.6f, Smudges = 0.5f, Scratches = 0.4f, Edges = 0.35f },
            ["plastic_rough"] = new(0.9f) { Relief = 0.2f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.55f, Smudges = 0.6f, Scratches = 0.6f, Edges = 0.5f },
            ["laminate"] = new(0.8f) { Relief = 0.1f, Clouds = 0.025f, Lighter = 0.62f, UnderSmooth = 0.2f, Smudges = 0.55f, Scratches = 0.5f, Edges = 0.4f },
            ["fabric"] = new(0.35f) { Fuzz = 0.6f, Relief = 1.6f, Clouds = 0.06f, Lighter = 1.25f, UnderSmooth = 0.08f, Edges = 0.3f, Stains = 0.25f },
            ["wool"] = new(0.4f) { Fuzz = 0.6f, Relief = 1.6f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.06f, Edges = 0.25f, Stains = 0.2f },
            ["cloth"] = new(0.22f) { Fuzz = 0.35f, Relief = 0.7f, Clouds = 0.05f, Lighter = 1.15f, UnderSmooth = 0.1f, Edges = 0.15f, Stains = 0.15f },
            ["felt"] = new(0.5f) { Fuzz = 0.5f, Relief = 0.5f, Clouds = 0.06f, Lighter = 1.2f, UnderSmooth = 0.08f, Edges = 0.3f, Stains = 0.2f },
            ["leather"] = new(0.45f) { Relief = 1.8f, Clouds = 0.06f, Lighter = 1.28f, UnderSmooth = 0.55f, Smudges = 0.45f, Scratches = 0.25f, Edges = 0.5f },
            ["rubber"] = new(0.25f) { Relief = 0.8f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.3f, Smudges = 0.2f, Scratches = 0.25f, Edges = 0.2f, Stains = 0.25f },
            ["anodised"] = new(0.6f) { Relief = 0f, Clouds = 0.02f, Lighter = 1.2f, UnderMetal = 1f, UnderSmooth = 0.7f, Smudges = 0.4f, Scratches = 0.3f, Edges = 0.2f },   // (an extrusion: dead straight — no slow waves, the critic — and less handled than sheet steel)
            ["steel"] = new(0.6f) { Relief = 0.3f, Clouds = 0.03f, Lighter = 1.2f, UnderMetal = 1f, UnderSmooth = 0.7f, Smudges = 0.6f, Scratches = 0.5f, Edges = 0.3f },
            ["zinc"] = new(0.6f) { Relief = 0.1f, Clouds = 0.015f, Lighter = 1.1f, UnderMetal = 1f, UnderSmooth = 0.6f, Smudges = 0.3f, Scratches = 0.35f, Edges = 0.15f },   // hot-dip galvanized sheet: its crystals, no brushing
            ["ceramic"] = new(0.9f) { Relief = 0.1f, Clouds = 0.01f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.35f, Scratches = 0.1f, Edges = 0.05f, Runs = 0.25f },
            ["cardboard"] = new(0.6f) { Relief = 1.4f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.15f, Edges = 0.5f, Stains = 0.3f, Scratches = 0.2f },
            ["paper"] = new(0.8f) { Relief = 0.8f, Clouds = 0.03f, Lighter = 1f, UnderSmooth = 0.2f, Edges = 0.15f, Stains = 0.1f },
            ["wood"] = new(0.9f) { Relief = 0.15f, Clouds = 0.05f, Lighter = 1.35f, UnderSmooth = 0.25f, Smudges = 0.5f, Scratches = 0.45f, Edges = 0.5f },
            ["oak"] = new(1.1f) { Relief = 0.15f, Clouds = 0.05f, Lighter = 1.25f, UnderSmooth = 0.25f, Smudges = 0.5f, Scratches = 0.4f, Edges = 0.45f },
            ["timber"] = new(1.1f) { Relief = 0.6f, Clouds = 0.06f, Lighter = 1.2f, UnderSmooth = 0.15f, Scratches = 0.4f, Edges = 0.55f, Stains = 0.35f },
            ["leaf"] = new(0.25f) { Relief = 0.0f, Clouds = 0.05f, Lighter = 1.1f, UnderSmooth = 0.4f, Edges = 0f },
            // (the slow waves and clouds are what is left of a wall from across a room — the stipple melts away there: at 0.8 and
            // 0.03 an office wall read blotchy at a distance; its grain close up is the texture's, not these)
            ["wallpaint"] = new(2.5f) { Lighter = 0.8f, UnderSmooth = 0.2f, Smudges = 0.35f, Scratches = 0.4f, Stains = 0.02f, Edges = 0f, Relief = 0.3f, Clouds = 0.012f },
            ["stone"] = new(0.3f) { Relief = 0.6f, Clouds = 0.06f, Lighter = 1.2f, UnderSmooth = 0.3f, Edges = 0.4f, Stains = 0.3f, Runs = 0.3f, Smudges = 0.1f },
            // the rooms' finishes (Tools/Art/generate_finishes.py: the tile is the texture's real size — a room look gives it
            // again as its WallTile / Tile, which is what the decor uses)
            ["tile_square"] = new(0.6f) { Relief = 0.15f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.2f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_subway"] = new(0.6f) { Relief = 0.15f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.2f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_mosaic"] = new(0.3f) { Relief = 0.15f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.7f, Smudges = 0.15f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_floor"] = new(1.2f) { Relief = 0.1f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.4f, Smudges = 0.1f, Scratches = 0.25f, Edges = 0f, Stains = 0.1f },
            ["terrazzo"] = new(2f) { Relief = 0.1f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.6f, Smudges = 0.1f, Scratches = 0.3f, Edges = 0f, Stains = 0.08f },
            ["vinyl"] = new(1.5f) { Relief = 0.12f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.4f, Smudges = 0.1f, Scratches = 0.35f, Edges = 0f, Stains = 0.1f },
            ["wall_guard"] = new(1.2f) { Relief = 0.1f, Clouds = 0.006f, Lighter = 1.1f, UnderSmooth = 0.5f, Smudges = 0.25f, Scratches = 0.3f, Edges = 0f },
            ["carpet_tile"] = new(2f) { Fuzz = 0.4f, Relief = 0.15f, Clouds = 0.015f, Lighter = 1f, UnderSmooth = 0.04f, Smudges = 0f, Scratches = 0f, Edges = 0f, Stains = 0.2f },
            ["acoustic"] = new(1.2f) { Relief = 0.1f, Clouds = 0.01f, Lighter = 1f, UnderSmooth = 0.08f, Edges = 0f },
            ["metal_ceiling"] = new(1.2f) { Relief = 0.05f, Clouds = 0.004f, Lighter = 1f, UnderSmooth = 0.47f, Edges = 0f },
            ["wallpaper_stripe"] = new(0.53f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["wallpaper_diamond"] = new(0.53f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["wallpaper_floral"] = new(0.53f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["block_painted"] = new(1.2f) { Relief = 0.4f, Clouds = 0.02f, Lighter = 1.1f, UnderSmooth = 0.25f, Smudges = 0.25f, Scratches = 0.3f, Edges = 0f },
            ["plaster_ceiling"] = new(2.5f) { Relief = 0.3f, Clouds = 0.012f, Lighter = 1f, UnderSmooth = 0.12f, Edges = 0f },
            // the old kit's finishes made of what they are (2026-12-13; generate_finishes.py, each at the size its room looks give it)
            ["tile_small"] = new(1.2f) { Relief = 0.15f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.2f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_checker"] = new(1.2f) { Relief = 0.1f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.4f, Smudges = 0.1f, Scratches = 0.3f, Edges = 0f, Stains = 0.1f },
            ["wallpaper_damask"] = new(1.2f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["wall_panel"] = new(2f) { Relief = 0.1f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.5f, Smudges = 0.3f, Scratches = 0.25f, Edges = 0f },
            ["padding"] = new(1.2f) { Relief = 0.3f, Clouds = 0.02f, Lighter = 1.15f, UnderSmooth = 0.4f, Smudges = 0.3f, Scratches = 0.2f, Edges = 0f, Stains = 0.15f },
            ["epoxy"] = new(2f) { Relief = 0.1f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.4f, Smudges = 0.1f, Scratches = 0.35f, Edges = 0f, Stains = 0.15f },
            ["corrugated"] = new(1f) { Relief = 0.1f, Clouds = 0.01f, Lighter = 1f, UnderMetal = 1f, UnderSmooth = 0.45f, Edges = 0f },
            ["diamond_plate"] = new(1f) { Relief = 0.1f, Clouds = 0.01f, Lighter = 1.1f, UnderMetal = 1f, UnderSmooth = 0.6f, Smudges = 0.1f, Scratches = 0.35f, Edges = 0f, Stains = 0.1f },
            ["grating"] = new(1f) { Relief = 0f, Clouds = 0.005f, Lighter = 1f, UnderMetal = 1f, UnderSmooth = 0.45f, Scratches = 0f, /* (scratches would float as pale hairlines over its dark gaps) */ Edges = 0f, Stains = 0.1f },
            ["rubber_floor"] = new(1f) { Relief = 0.1f, Clouds = 0.02f, Lighter = 1.2f, UnderSmooth = 0.25f, Smudges = 0.1f, Scratches = 0.3f, Edges = 0f, Stains = 0.2f },
            // the scanned finishes (Art/External/Textures): their wear as of the surface they are
            ["scan_floor"] = new(2f) { Under = 0.38f, Relief = 0.12f, Clouds = 0.01f, Lighter = 1f, UnderSmooth = 0.3f, Smudges = 0.1f, Scratches = 0.3f, Edges = 0f, Stains = 0.08f },
            // (carpet does not scratch or take fingerprints: it stains)
            ["scan_carpet"] = new(2f) { Fuzz = 0.4f, Under = 0.3f, Relief = 0.15f, Clouds = 0.015f, Lighter = 1f, UnderSmooth = 0.04f, Smudges = 0f, Scratches = 0f, Edges = 0f, Stains = 0.2f },
            ["scan_wall"] = new(2.5f) { Under = 0.42f, Relief = 0.25f, Clouds = 0.012f, Lighter = 1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
        };

        /// <summary>
        /// A surface: the metres its tile covers (the models' UVs are metres), what shows where it is rubbed through (a grey of
        /// its own, or its colour so much lighter), and how it wears in a kept house.
        /// </summary>
        sealed class SurfaceLook
        {
            public readonly float Tile;
            public float Under, Lighter = 1.2f, UnderMetal, UnderSmooth = 0.5f, Smudges, Scratches, Stains = 0.06f, Runs, Edges = 0.3f;
            /// <summary>Slow waves and dents (1: about two degrees), how uneven its colour and sheen are from across the room.</summary>
            public float Relief, Clouds;
            /// <summary>Cloth: how much its fibres catch the light at the thing's rim (a wool seat 0.6, a flat-woven curtain 0.35; nothing else has it).</summary>
            public float Fuzz;
            public SurfaceLook(float tile) => Tile = tile;
        }

        /// <summary>How light the plain surfaces' textures are (generate_surfaces.BASE): the tint makes up for it.</summary>
        const float SurfaceLight = Stealth.Level.PhysicalMaterials.NeutralTexture;

        /// <summary>
        /// What one particular material is, on the textures of a surface of its family: how smooth (a value, or a place
        /// between the family's matt and glossy ends), which metal, how even. A rule names a finish where it would name a
        /// surface ("chrome" for "steel"): a chromed tube, a brushed sink, a galvanized duct and a cast-iron foot were all
        /// one "steel" at one smoothness — every model's metal, paint and plastic read as the same stuff (play of
        /// 2026-12-11). Smoothness: Unity's, 1 − perceptual roughness; the metals by their usual mill finishes
        /// (physicallybased.info, makers' gloss data), good to about ±0.05.
        /// </summary>
        sealed class PartFinish
        {
            public readonly string Surface;
            /// <summary>The smoothness it has on the whole (0: the family's own, by <see cref="Gloss"/>).</summary>
            public float Smooth;
            /// <summary>Where it stands between the family's matt (0) and glossy (1) ends (under 0: the middle, as a plain surface).</summary>
            public float Gloss = -1f;
            /// <summary>The metal's reflectance head on (linear), whatever the part was painted as.</summary>
            public Color? F0;
            /// <summary>Times the family's slow waves and dents (a plated or extruded part is straighter than sheet).</summary>
            public float Relief = 1f;
            /// <summary>The colour the part was given darkens the metal (down to a third): black iron is the same iron.</summary>
            public bool Darkens;
            /// <summary>Times the house's grime (stains, runs, dust): a car's clearcoat is washed and waxed, a cabinet's paint is not.</summary>
            public float Grime = 1f;
            /// <summary>Times the handling marks (prints, scratches, chipped edges): a hard clearcoat takes few, and none bare the primer.</summary>
            public float Handling = 1f;
            public PartFinish(string surface) => Surface = surface;
        }

        static readonly Dictionary<string, PartFinish> Finishes = new()
        {
            // metals
            ["chrome"] = new("steel") { Smooth = 0.93f, F0 = Stealth.Level.PhysicalMaterials.Chromium, Relief = 0.2f },             // plated tube, taps, handles, castor forks
            ["steel_polished"] = new("steel") { Smooth = 0.85f, F0 = Stealth.Level.PhysicalMaterials.Stainless, Relief = 0.3f },    // mirror-finished stainless: instruments, kettles, rails
            ["steel_matt"] = new("anodised") { Smooth = 0.45f, F0 = Stealth.Level.PhysicalMaterials.Stainless },                    // satin-brushed stainless: worktops, sinks, coolers (on bare steel's textures until 2026-12-16: its lumps and gloss clouds mottled a morgue cooler's flat doors)
            ["aluminium"] = new("anodised") { Smooth = 0.55f, F0 = Stealth.Level.PhysicalMaterials.Aluminium },                       // anodised extrusion: frames, rails, laptop shells (on the steel's textures until 2026-12-14: its dents bent the reflection on a thin frame into crumpled foil)
            ["aluminium_cast"] = new("steel") { Smooth = 0.4f, F0 = Stealth.Level.PhysicalMaterials.Aluminium * 0.9f, Relief = 0.5f }, // cast or blasted: chair bases, housings
            // (a duct in bare steel's waves and sheen mirrored its room in pale and dark blotches along its whole run — play of 2026-12-11)
            ["galvanized"] = new("zinc") { Smooth = 0.42f, F0 = new Color(0.66f, 0.68f, 0.70f), Relief = 0.25f },                  // zinc-coated sheet: ducts, trays, buckets
            ["iron"] = new("steel") { Darkens = true, Smooth = 0.38f, F0 = Stealth.Level.PhysicalMaterials.Iron * 0.8f },                           // raw, blackened or cast: weights, vices, hooks
            ["brass"] = new("steel") { Smooth = 0.8f, F0 = Stealth.Level.PhysicalMaterials.Brass, Relief = 0.3f },
            ["copper"] = new("steel") { Smooth = 0.72f, F0 = Stealth.Level.PhysicalMaterials.Copper, Relief = 0.3f },
            ["gold"] = new("steel") { Smooth = 0.9f, F0 = Stealth.Level.PhysicalMaterials.Gold, Relief = 0.2f },
            // paints on metal
            ["powdercoat_matt"] = new("powdercoat") { Gloss = 0f },        // textured matt: racks, machine frames, lockers
            ["powdercoat_gloss"] = new("powdercoat") { Gloss = 1f },       // semi-gloss: appliances, medical carts
            // (a car's body: basecoat under a hard clearcoat, washed and waxed; on the enamel's wear it had blotches, runs, a
            // matt dusty roof and dark chipped edges all over — "the wear on the metal cars looks strange", play of 2026-12-15)
            ["carpaint"] = new("gloss") { Smooth = 0.9f, Relief = 0.5f, Grime = 0.15f, Handling = 0.35f },
            // plastics
            ["plastic_gloss"] = new("plastic") { Smooth = 0.85f, Relief = 0.25f },  // polished ABS, polycarbonate, acrylic: bezels, covers, lenses
            ["plastic_satin"] = new("plastic") { Smooth = 0.62f, Relief = 0.5f },   // moulded housings with a light texture: devices, bed panels
            ["leatherette"] = new("leather") { Smooth = 0.55f, Relief = 0.6f },    // wipeable PVC upholstery: exam tables, mattresses, waiting seats
            // boards and wood
            ["laminate_matt"] = new("laminate") { Gloss = 0f }, ["laminate_gloss"] = new("laminate") { Gloss = 1f },
            ["wood_matt"] = new("wood") { Smooth = 0.4f }, ["wood_gloss"] = new("wood") { Gloss = 1f },   // oiled or bare; piano-lacquered
            ["oak_matt"] = new("oak") { Smooth = 0.4f }, ["oak_gloss"] = new("oak") { Gloss = 1f },
            // glazes
            ["ceramic_matt"] = new("ceramic") { Smooth = 0.5f },           // unglazed or satin stoneware
            // printed, coated board: medicine packs, glove boxes, box files (on kraft cardboard's scan its torn, fibrous
            // patches showed pale blue on every white and coloured pack — play of 2026-12-22)
            ["carton"] = new("paper") { Smooth = 0.4f, Relief = 0.4f, Handling = 0.5f, Grime = 0.3f },
        };

        /// <summary>The surface whose textures and wear a rule's name stands on (a finish's family, or the surface itself).</summary>
        static string FamilyOf(string surface) => surface != null && Finishes.TryGetValue(surface, out var f) ? f.Surface : surface;

        /// <summary>The surfaces that are bare metal (the rest are paint, plastic, wood… over whatever is under them).</summary>
        static readonly HashSet<string> Metals = new() { "steel", "anodised", "zinc" };

        /// <summary>
        /// The surface of every material of the furniture and the fittings, and another colour where the plain one was
        /// made for the toy look (nothing: its own). "Ceiling" is not here: it is also the slabs (their stretched cubes take
        /// no texture), so the props painted with it are named part by part.
        /// </summary>
        static readonly Dictionary<string, (string surface, string color)> MaterialSurfaces = new()
        {
            ["PropBody"] = ("powdercoat", null), ["PropAccent"] = ("plastic", null), ["Metal"] = ("steel", null), ["Rack"] = ("powdercoat", null),
            ["Wood"] = ("oak", "9A744C"), ["Rubber"] = ("rubber", null), ["Fabric"] = ("wool", "4A5566"), ["Folders"] = ("plastic", "3E5672"),
            ["Vending"] = ("gloss", "9C1F1C"), ["Cardboard"] = ("cardboard", "A5825A"), ["BeanBag"] = ("fabric", "8A4A2A"), ["Felt"] = ("felt", null),
            ["Lockers"] = ("powdercoat", "5A7183"), ["Stall"] = ("laminate", null), ["ToolRed"] = ("powdercoat", null), ["ShopYellow"] = ("powdercoat", null),
            ["MedicalBlue"] = ("leather", null), ["SurgicalGreen"] = ("cloth", null), ["Curtain"] = ("cloth", null), ["PlantPot"] = ("stone", "8C6A55"),
            ["Plant"] = ("leaf", "35592F"), ["SafeMetal"] = ("powdercoat", null), ["ShopSteel"] = ("powdercoat", null), ["LiftSteel"] = ("steel", null),
            ["DoorFrameAlu"] = ("steel", null), ["ClinicDoor"] = ("laminate", null), ["ClinicLipping"] = ("oak", "C8A478"), ["ClinicFrame"] = ("powdercoat", "8D9394") /* (the trim round it: Clinic_Frame — one pressed frame) */, ["FlatDoor"] = ("leather", null),
            ["FlatDoorTrim"] = ("steel", null), ["WoodDoor"] = ("oak", "94693F"), ["EntranceSteel"] = ("powdercoat", null), ["DoorFrame"] = ("wood", "5E4632"),
            ["DoorSeal"] = ("rubber", null), ["LampHousing"] = ("powdercoat", null), ["Blinds"] = ("fabric", null), ["Arcade"] = ("gloss", null),
            ["PingPong"] = ("laminate", null), ["CarRed"] = ("carpaint", null), ["CarBlue"] = ("carpaint", null), ["CarSilver"] = ("carpaint", null), ["Gold"] = ("steel", null),
            ["Rope"] = ("cloth", null), ["CageWood"] = ("wood", null), ["CageBrass"] = ("steel", null), ["LiftFloor"] = ("rubber", "5A5A5D"),
            ["ClothNavy"] = ("cloth", null), ["ClothGrey"] = ("cloth", null), ["ClothBeige"] = ("cloth", null), ["ClothBlack"] = ("cloth", null),
            // the house's services (UtilityPlan)
            ["UtilDuct"] = ("galvanized", "8A8D90"), ["UtilGrille"] = ("powdercoat", null), ["UtilPipe"] = ("gloss", "A9A8A2"), ["UtilCopper"] = ("steel", null),
            ["UtilConduit"] = ("powdercoat", "7C7E80"), ["UtilPlate"] = ("plastic", "C9C8C2"), ["UtilDark"] = ("rubber", null), ["UtilPanel"] = ("powdercoat", "8E9290"),
            ["UtilWarning"] = ("gloss", "C9961C"),
            ["VaseGreen"] = ("ceramic", null), ["VaseCream"] = ("ceramic", null), ["VaseBlue"] = ("ceramic", null), ["Wicker"] = ("timber", null),
            ["ClothRed"] = ("cloth", null), ["ClothOlive"] = ("cloth", null), ["ClothBrown"] = ("cloth", null), ["ClothDenim"] = ("cloth", null),
            // a hospital's accent on its wards' furniture (RoomsBuilder.HouseAccents)
            ["WardClothBlue"] = ("cloth", null), ["WardPlasticBlue"] = ("plastic_satin", null), ["WardVinylBlue"] = ("leatherette", null),
            ["WardClothSand"] = ("cloth", null), ["WardPlasticSand"] = ("plastic_satin", null), ["WardVinylSand"] = ("leatherette", null),
            ["WardClothSage"] = ("cloth", null), ["WardPlasticSage"] = ("plastic_satin", null), ["WardVinylSage"] = ("leatherette", null),
            ["WardClothClaret"] = ("cloth", null), ["WardPlasticClaret"] = ("plastic_satin", null), ["WardVinylClaret"] = ("leatherette", null),
            ["WardClothTeal"] = ("cloth", null), ["WardPlasticTeal"] = ("plastic_satin", null), ["WardVinylTeal"] = ("leatherette", null),
            // a hospital's signs (WayfindingBuilder)
            ["SignBlue"] = ("powdercoat_matt", null), ["SignSatin"] = ("powdercoat_matt", null), ["SignSage"] = ("plastic_satin", null), ["SignClaret"] = ("powdercoat_matt", null),
            ["SignTeal"] = ("plastic_satin", null), ["SignPaper"] = ("paper", null), ["SignBlack"] = ("plastic_satin", null),
            ["SignAluminium"] = ("aluminium", null),
        };

        /// <summary>"Prefab/Part" (a part's name begins with it) → surface, colour: where the material's own rule says the wrong thing.</summary>
        static readonly Dictionary<string, (string surface, string color)> PartSurfaces = new()
        {
            // the overload terminal (terminals.py overload_terminal_parts): a blue-grey powder-coated console, a dark control
            // panel with a black knob and a white pointer, white ticks over a green-amber-red scale, a yellow bolt badge,
            // a dark-framed monitor on a steel column
            ["Terminal/BodyConsole"] = ("powdercoat", "5E6B73"), ["Terminal/AccentPlinth"] = ("plastic_rough", "2A2B2E"),
            ["Terminal/AccentPanel"] = ("powdercoat", "26282B"), ["Terminal/AccentBezel"] = ("plastic", "1B1C1E"),
            ["Terminal/BodyDialKnob"] = ("plastic", "1E1F21"), ["Terminal/AccentDialLine"] = ("plastic", "ECEAE2"),
            ["Terminal/AccentTicks"] = ("plastic", "E4E2DA"), ["Terminal/AccentScaleGreen"] = ("gloss", "3FA046"),
            ["Terminal/AccentScaleAmber"] = ("gloss", "E0A020"), ["Terminal/AccentScaleRed"] = ("gloss", "C8281E"),
            ["Terminal/AccentBolt"] = ("gloss", "E6B91E"), ["Terminal/AccentMark"] = ("plastic", "151517"),
            ["Terminal/AccentCable"] = ("rubber", "1E1E20"), ["Terminal/TrimSteel"] = ("steel", "B6BABC"),
            // desks and tables: laminate tops and carcasses, the accents are their steel and plastic
            ["Desk/Body"] = ("laminate", "8F8A80"), ["Desk/Accent"] = ("powdercoat", null), ["MeetingTable/Body"] = ("wood_gloss", "7A5638"), ["MeetingTable/Accent"] = ("powdercoat", null),
            
            ["AvCredenza/Body"] = ("laminate", null), ["Credenza/Body"] = ("laminate", "DAD6CE"),
            ["LabBench/Body"] = ("laminate", "A9ABA8"), ["StandingDesk/Accent"] = ("powdercoat", null), ["ExecutiveDesk/Body"] = ("wood_gloss", "7A5034"),
            ["ExecutiveDesk/Trim"] = ("leather", "26302A"), ["ConferenceTable/Body"] = ("wood_gloss", "8A6444"),
            ["RobotTable/Body"] = ("laminate_matt", null), ["StudyCarrel/Trim"] = ("oak", "B08A5E"), ["DoctorDesk/Body"] = ("laminate", "A08A6C"), ["Terminal/Body"] = ("powdercoat", null),
            // seats
            ["StudioCouch/Body"] = ("leather", null),
            ["EggChair/Body"] = ("plastic_gloss", null), ["Wheelchair/Accent"] = ("leatherette", null), ["ExamTable/Body"] = ("powdercoat", null), ["ExamTable/Accent"] = ("leatherette", null),
            ["WeightBench/Accent"] = ("leather", "3C3D41"), ["PunchingBag/Body"] = ("plastic_rough", "2B2C30"),
            ["RowingMachine/Trim"] = ("rubber", "2E2F32"),
            // the garage (garage.py): a floor-plate two-post lift — blue powder-coated columns and carriages, dark arms with rubber pads,
            // the power unit with its white oil tank, a diamond-plate cover; the car's underside on the lift; jack stands and bare hubs
            ["LiftCar/AccentLiftColumn"] = ("powdercoat", "3A5A85"), ["LiftCar/AccentLiftCap"] = ("powdercoat", "3A5A85"), ["LiftCar/AccentLiftCarriage"] = ("powdercoat", "3A5A85"), ["LiftCar/AccentLiftArm"] = ("powdercoat", "3A3D42"), ["LiftCar/AccentLiftRack"] = ("steel", "8E9398"), ["LiftCar/AccentLiftPlate"] = ("steel", "5A5D62"), ["LiftCar/AccentLiftBolt"] = ("steel", "8E9398"), ["LiftCar/AccentLiftGuard"] = ("rubber", "1E1F22"), ["LiftCar/AccentLiftPost"] = ("steel", "A9AEB3"), ["LiftCar/AccentLiftPad"] = ("rubber", "222326"), ["LiftCar/AccentLiftMotor"] = ("powdercoat", "3A3D42"), ["LiftCar/AccentLiftTank"] = ("plastic", "D8D6CC"), ["LiftCar/AccentLiftButton"] = ("plastic", "2E8B3A"), ["LiftCar/AccentLiftHose"] = ("rubber", "1E1F22"), ["LiftCar/AccentLiftCover"] = ("diamond_plate", "7A7E82"),
            ["LiftEmpty/AccentLiftColumn"] = ("powdercoat", "3A5A85"), ["LiftEmpty/AccentLiftCap"] = ("powdercoat", "3A5A85"), ["LiftEmpty/AccentLiftCarriage"] = ("powdercoat", "3A5A85"), ["LiftEmpty/AccentLiftArm"] = ("powdercoat", "3A3D42"), ["LiftEmpty/AccentLiftRack"] = ("steel", "8E9398"), ["LiftEmpty/AccentLiftPlate"] = ("steel", "5A5D62"), ["LiftEmpty/AccentLiftBolt"] = ("steel", "8E9398"), ["LiftEmpty/AccentLiftGuard"] = ("rubber", "1E1F22"), ["LiftEmpty/AccentLiftPost"] = ("steel", "A9AEB3"), ["LiftEmpty/AccentLiftPad"] = ("rubber", "222326"), ["LiftEmpty/AccentLiftMotor"] = ("powdercoat", "3A3D42"), ["LiftEmpty/AccentLiftTank"] = ("plastic", "D8D6CC"), ["LiftEmpty/AccentLiftButton"] = ("plastic", "2E8B3A"), ["LiftEmpty/AccentLiftHose"] = ("rubber", "1E1F22"), ["LiftEmpty/AccentLiftCover"] = ("diamond_plate", "7A7E82"),
            ["LiftCar/AccentUnderPan"] = ("plastic_rough", "3A3029"), ["LiftCar/AccentUnderAxle"] = ("powdercoat", "2B2C30"), ["LiftCar/AccentUnderDisc"] = ("steel", "A9AEB3"), ["LiftCar/AccentUnderOil"] = ("powdercoat", "2B2C30"), ["LiftCar/AccentUnderTank"] = ("plastic_rough", "1E1F22"), ["LiftCar/AccentUnderExhaust"] = ("steel", "7A5A44"),
            ["CarOnStands/AccentStand"] = ("powdercoat", "B8322A"), ["CarOnStands/AccentStandBar"] = ("steel", "8E9398"), ["CarOnStands/AccentUnderDisc"] = ("steel", "A9AEB3"),
            ["CarOnStands/AccentCaliper"] = ("powdercoat", "B8322A"), ["CarOnStands/AccentRim"] = ("steel", "B6BABC"),
            // the air rower (gym.py): a dark powder-coated frame, a moulded housing and covers over a black fan, an anodised rail
            // with a steel track, a moulded seat on pale rollers, footplates with nylon straps, an alloy handle with rubber grips
            ["RowingMachine/Body"] = ("powdercoat", "3A3D42"), ["RowingMachine/AccentHousing"] = ("plastic_satin", "2E3034"),
            ["RowingMachine/AccentCover"] = ("plastic_rough", "45484D"), ["RowingMachine/AccentHub"] = ("plastic", "8C9096"),
            ["RowingMachine/AccentFan"] = ("plastic_rough", "1C1D20"), ["RowingMachine/AccentLever"] = ("plastic", "B8322A"),
            ["RowingMachine/AccentHandle"] = ("anodised", "B6BABC"), ["RowingMachine/AccentGrip"] = ("rubber", "2E2F32"),
            ["RowingMachine/AccentChain"] = ("steel", "8E9398"), ["RowingMachine/AccentConsole"] = ("plastic_rough", "2E3034"),
            ["RowingMachine/AccentPlate"] = ("plastic_rough", "5A5D62"), ["RowingMachine/AccentStrap"] = ("cloth", "2F4E7A"),
            ["RowingMachine/AccentRail"] = ("anodised", "B8BCC0"), ["RowingMachine/AccentTrack"] = ("steel", "A9AEB3"),
            ["RowingMachine/AccentRoller"] = ("plastic", "C8CBCE"), ["RowingMachine/AccentSeat"] = ("plastic_satin", "2A2B2E"),
            ["RowingMachine/AccentWheel"] = ("plastic", "3A3B3E"),
            // the free-standing bag (gym.py): a black polyethylene base, rubber boot and foot ring, black vinyl ends and piping
            ["PunchingBag/Trim"] = ("rubber", "2A2B2E"), ["PunchingBag/AccentCapEnd"] = ("leatherette", "1E1E21"),
            ["PunchingBag/AccentCap"] = ("plastic", "C8A030"),
            // storage
            ["Bookshelf/Body"] = ("laminate", "B08A60"), ["TallBookcase/Body"] = ("wood", "4E3320"), ["CardCatalog/Body"] = ("oak", "A97C50"), ["Wardrobe/Body"] = ("wood", "8C6646"),
            ["Crate/Body"] = ("timber", "97764E"), ["CrateStack/Body"] = ("timber", "97764E"), ["Pallet/Accent"] = ("timber", "97764E"), ["GoldPallet/Accent"] = ("timber", "97764E"),
            ["OilDrums/Accent"] = ("timber", "8A6E4A"), ["Bench/Body"] = ("oak", "9A7448"), ["BenchIsland/Accent"] = ("oak", "9A7448"), ["HallBench/Body"] = ("oak", "9A7448"),
            ["Workbench/Body"] = ("timber", "B08A5C"), ["DrumPair/Body"] = ("powdercoat", "2F4E74"), ["Boxes/"] = ("cardboard", "A5825A"), ["TapeLibrary/Accent"] = ("plastic", null),
            ["BookCart/Trim"] = ("cardboard", "6C4A3A"), ["MailCart/Trim"] = ("paper", null), ["MailShelf/Accent"] = ("paper", null), ["SupplyShelf/Trim"] = ("paper", null),
            ["PaperStack/Accent"] = ("paper", null), ["PaperBin/Trim"] = ("aluminium", "D8D4C8"), ["Lectern/Trim"] = ("paper", null), ["FilePedestal/Accent"] = ("plastic_rough", "2A2B2E"),
            // paper, boards and signs
            ["Flipchart/Trim"] = ("paper", null), ["NoticeBoard/Body"] = ("cardboard", "8C6A42"), ["MapBoard/Body"] = ("cardboard", "8C6A42"),
            ["MapBoard/Trim"] = ("paper", null), ["Whiteboard/Body"] = ("gloss", "D8DAD8"), ["MobileWhiteboard/Trim"] = ("gloss", "D8DAD8"), ["ProjectorScreen/Trim"] = ("cloth", "DCDCD8"),
            ["WallClock/Body"] = ("plastic", null), ["DartBoard/Accent"] = ("felt", null),
            // glazed ware and enamel
            ["WashBasin/Body"] = ("ceramic", "DCDAD4"), ["Urinal/Body"] = ("ceramic", "DCDAD4"), ["HomeToilet/"] = ("ceramic", "DDDDD8"), ["Bathtub/"] = ("ceramic", "DDDDD8"),
            ["MirrorSink/Body"] = ("ceramic", "DDDDD8"), ["MirrorSink/BodyDoor"] = ("laminate", "8C9AA0") /* (the toilet stalls' laminate: a white box on white tiles had no shape) */, ["ToiletStall/Accent"] = ("ceramic", "DCDAD4"), ["BathVanity/Body"] = ("laminate_gloss", "D2D2CC"),
            ["ShowerStall/Body"] = ("ceramic", "D8D8D4"), ["DoubleSink/Body"] = ("laminate", "CFC9BA"), ["KitchenSink/Body"] = ("laminate", "BFBDB6"), ["KitchenCounter/Body"] = ("laminate", "BFBDB6"),
            ["KitchenCounter/Accent"] = ("laminate", "34353A"), ["KitchenIsland/Body"] = ("laminate", "8296A8"), ["KitchenIsland/Trim"] = ("stone", "DCD8D0"), ["PantryCabinet/Body"] = ("laminate", "CFC9BA"),
            ["WallCabinet/Body"] = ("laminate", "BFBDB6"), ["Fridge/Body"] = ("gloss", "CFD0CE"), ["Fridge/AccentGasket"] = ("rubber", "2A2A2D"), ["Fridge/AccentKick"] = ("plastic_rough", "303236"), ["Lockers/AccentHandle"] = ("chrome", "B6BABC"), ["Lockers/AccentKick"] = ("plastic_rough", "303236"), ["KitchenCounter/AccentHandle"] = ("steel_matt", "B6BABC"), ["KitchenCounter/AccentKick"] = ("plastic_rough", "303236"), ["KitchenSink/AccentKick"] = ("plastic_rough", "303236"), ["Stove/AccentKick"] = ("plastic_rough", "303236"), ["Stove/AccentGrate"] = ("iron", "232325"), ["Stove/AccentGlass"] = ("ceramic", "1B1D20"), ["FilingCabinet/AccentKick"] = ("plastic_rough", "303236"), ["Stove/Body"] = ("gloss", "CFD0CE"), ["Microwave/Body"] = ("powdercoat_gloss", "CFD0CE"),
            ["Dishwasher/Body"] = ("gloss", "CFD0CE"), ["WashingMachine/Body"] = ("gloss", "D6D6D4"), ["HandDryer/Body"] = ("gloss", "D6D6D4"), ["MedTable/Body"] = ("powdercoat_gloss", "CFD2D2"),
            ["DefibCabinet/Body"] = ("powdercoat_gloss", null), ["FireCabinet/Body"] = ("gloss", "8E1B18"), ["GuitarStand/Body"] = ("gloss", "2E5E8C"), ["SynthStand/Body"] = ("powdercoat", "A9322C"),
            ["HandTruck/Body"] = ("powdercoat", "9C2A1E"), ["PaintRack/Body"] = ("aluminium", null), ["PokerTable/Trim"] = ("plastic", null),
            
            // moulded plastic
            ["Copier/Body"] = ("plastic_satin", "E4E2DC"), ["Printer/Body"] = ("plastic_satin", "E4E2DC"), ["Plotter/Body"] = ("plastic_satin", "B8B8B2"), ["Printer3d/Body"] = ("powdercoat", null),
            ["InfoKiosk/Body"] = ("powdercoat", "D2D3D0"), ["LogoTotem/Body"] = ("gloss", "B4B6B6"), ["BinPair/Body"] = ("plastic_rough", null),
            ["RecyclingBins/"] = ("plastic", null), ["JanitorCart/Body"] = ("plastic", "A08A34"), ["CrashCart/Body"] = ("powdercoat_gloss", "A3A6A8"), ["RobotArm/Body"] = ("powdercoat_gloss", null),
            ["SleepPod/Body"] = ("plastic_rough", "CFCDC4"), ["VitalsMonitor/Body"] = ("plastic_satin", "CFCFC8"), ["AirHockey/Body"] = ("laminate", null), ["PingPongTable/Accent"] = ("plastic", null),
            ["VocalBooth/Body"] = ("wool", "BEBAB0"), ["FumeHood/Body"] = ("powdercoat", "B4B6B2"), ["AmpCabinet/Body"] = ("leatherette", "3C3A38"),
            // cloth among the plastics
            ["TowelShelf/Accent"] = ("cloth", "D8D6D0"), ["ShowerStall/Accent"] = ("chrome", null), ["HospitalBed/Body"] = ("powdercoat", "CFD0CE"), ["Gurney/Body"] = ("powdercoat", "CFD0CE"),
            ["SurgicalTable/Body"] = ("powdercoat_gloss", "E0E1DE"), ["CashShelf/Accent"] = ("paper", "5F7A5A"), ["MoneyCart/Trim"] = ("paper", "5F7A5A"),
            ["DrumKit/Body"] = ("gloss", "8E3A32"), ["Sculpture/Body"] = ("stone", "C6C4BC"), ["Sculpture/BodyBase"] = ("stone", "A19E96"), ["Sculpture/AccentGap"] = ("plastic_rough", "26272A"), ["CarOnStands/Body"] = ("carpaint", "C4C6C8"), ["GarageDoor/Body"] = ("powdercoat", "B6B8B8"),
            ["Programmer/Body"] = ("powdercoat", null), ["Cage/"] = (null, null),
            // the designed pieces (skill designed-model, 2026-11-29): every part of another real material its own rule
            // task chair (office_seating.py): fabric over a moulded shell, an aluminium star and chrome column, castors
            ["Chair/Body"] = ("wool", "3E4148"), ["Chair/AccentShell"] = ("plastic_rough", "36373B"), ["Chair/AccentBase"] = ("aluminium", "B4B8BB"),
            ["Chair/AccentCastor"] = ("plastic_rough", "333438"), ["Chair/AccentMech"] = ("powdercoat", "333436"), ["Chair/AccentPad"] = ("rubber", "38383B"),
            ["GuestChair/Body"] = ("wool", "3F5560"), ["GuestChair/AccentShell"] = ("plastic_rough", "36373B"), ["GuestChair/AccentFrame"] = ("chrome", "B8BCBF"),
            ["GuestChair/AccentArmPad"] = ("oak", "A07A52"),
            // upholstered (upholstery.py): wool cover, leather welt, oak legs
            ["Armchair/Body"] = ("wool", "5B6670"), ["Armchair/AccentPiping"] = ("leather", "2E2A28"), ["Armchair/AccentLeg"] = ("oak", "8A6440"),
            ["Sofa/Body"] = ("wool", "5B6670"), ["Sofa/AccentPiping"] = ("leather", "2E2A28"), ["Sofa/AccentLeg"] = ("oak", "8A6440"),
            // storage (office_storage.py): powder-coated steel with steel pulls and a dark plinth; a painted bedside table on oak
            ["Cabinet/Body"] = ("powdercoat", "B8BAB5"), ["Cabinet/AccentDrawer"] = ("aluminium", "B6BABC"), ["Cabinet/AccentKick"] = ("plastic_rough", "303236"),
            ["NightTable/Body"] = ("laminate", "D9D4CA"), ["NightTable/TrimTop"] = ("oak", "A47A4E"), ["NightTable/AccentLeg"] = ("oak_matt", "A47A4E"),
            ["NightTable/AccentKnob"] = ("brass", "B5925A"), ["NightTable/Accent"] = ("ceramic", "2F4A45"),
            // desks (office_desks.py): laminate tops with a dark edge band, powder-coated frames, a pedestal, steel pulls
            ["Desk/AccentEdge"] = ("plastic", "3A3B3E"), ["Desk/AccentFrame"] = ("powdercoat", "3C3F44"), ["Desk/AccentPanel"] = ("powdercoat", "3C3F44"),
            ["Desk/AccentGlide"] = ("rubber", "2A2A2D"), ["Desk/AccentKick"] = ("plastic_rough", "303236"), ["Desk/BodyPedestal"] = ("laminate", "B8B4AA"),
            ["Desk/AccentPull"] = ("aluminium", "B6BABC"), ["Desk/AccentGrommet"] = ("plastic", "2B2B2E"), ["Desk/AccentMonitor"] = ("plastic_satin", "2A2B2E"),
            ["Desk/AccentCable"] = ("rubber", "1E1E20"),
            ["DoctorDesk/BodyCase"] = ("laminate", "D8D6D0"), ["DoctorDesk/AccentKick"] = ("plastic_rough", "303236"), ["DoctorDesk/AccentMonitor"] = ("plastic_satin", "2A2B2E"),
            ["DoctorDesk/BodyDrawer"] = ("laminate", "D8D6D0"), ["DoctorDesk/Trim"] = ("steel", "B6BABC"),
            // storage, second batch (office_storage2.py): a melamine credenza on an oak top and steel legs; an oak cube shelf
            ["Credenza/TrimTop"] = ("laminate", "A47A52"), ["Credenza/AccentHandle"] = ("aluminium", "B6BABC"), ["Credenza/AccentLeg"] = ("powdercoat", "2A2B2E"),
            ["LowShelf/Body"] = ("oak", "B48A5E"), ["LowShelf/AccentBack"] = ("laminate", "D9D5CC"), ["LowShelf/AccentKick"] = ("plastic_rough", "2E2F33"),
            // wall units (wall_units.py): steel pulls and hinge fittings; a powder-coated medicine cabinet with plastic
            // bottles and sign; the vanity's laminate carcass under a ceramic basin, a steel tap and mirror frame
            ["WallCabinet/AccentHandle"] = ("aluminium", "B6BABC"), ["WallCabinet/AccentFitting"] = ("steel", "B6BABC"),
            ["MedicineCabinet/Body"] = ("powdercoat_gloss", "E4E5E1"), ["MedicineCabinet/AccentFrame"] = ("powdercoat", "E4E5E1"),
            ["MedicineCabinet/AccentHandle"] = ("aluminium", "B6BABC"), ["MedicineCabinet/AccentKick"] = ("plastic_rough", "303236"), ["MedicineCabinet/Trim"] = ("plastic", "B23A34"),
            ["MirrorSink/BodyCarcass"] = ("laminate", "D2D2CC"), ["MirrorSink/AccentHandle"] = ("aluminium", "B6BABC"), ["MirrorSink/Accent"] = ("chrome", "C8CCCE"),
            ["MirrorSink/AccentKick"] = ("plastic_rough", "303236"),
            // seating, second batch (office_seating2.py): an oxblood bar stool on chrome, a leather sling meeting chair on
            // polished aluminium ribs, a fabric 24/7 operator chair on a nylon star
            ["BarStool/Body"] = ("leatherette", "6B2A26"), ["BarStool/AccentBase"] = ("chrome", "D2D5D8"), ["BarStool/AccentFoot"] = ("rubber", "3A3A3D"),
            ["BarStool/AccentMech"] = ("powdercoat", "3A3C40"), ["BarStool/AccentShell"] = ("plastic_rough", "333539"),
            ["MeetingChair/Body"] = ("leather", "3A302B"), ["MeetingChair/AccentFrame"] = ("chrome", "C8CBCE"), ["MeetingChair/AccentBase"] = ("aluminium", "C8CBCE"),
            ["MeetingChair/AccentCastor"] = ("plastic_rough", "333539"), ["MeetingChair/AccentShell"] = ("plastic_rough", "333539"), ["MeetingChair/AccentPad"] = ("rubber", "3A3A3D"),
            ["OperatorChair/Body"] = ("wool", "3F434A"), ["OperatorChair/AccentBase"] = ("plastic_rough", "333539"), ["OperatorChair/AccentCastor"] = ("plastic_rough", "333539"),
            ["OperatorChair/AccentFrame"] = ("chrome", "D2D5D8"), ["OperatorChair/AccentMech"] = ("powdercoat", "3A3C40"), ["OperatorChair/AccentShell"] = ("plastic", "3B3E44"),
            ["OperatorChair/AccentPad"] = ("rubber", "3A3A3D"),
            // tech (tech_units.py): a powder-coated 42U rack of dark servers on zinc rails; a gloss hand dryer with a chrome nozzle
            ["ServerRack/Body"] = ("powdercoat_matt", "383A3E"), ["ServerRack/AccentRail"] = ("galvanized", "A9ADB0"), ["ServerRack/AccentHandle"] = ("aluminium", "B6BABC"),
            ["ServerRack/AccentServer"] = ("plastic_rough", "35373B"), ["ServerRack/AccentSilver"] = ("aluminium", "8E9297"), ["ServerRack/AccentBlank"] = ("powdercoat_matt", "2E3033"),
            ["ServerRack/AccentCable"] = ("rubber", "2F6DB5"), ["ServerRack/AccentBundle"] = ("rubber", "44464A"), ["ServerRack/AccentKick"] = ("plastic_rough", "2A2B2E"),
            ["HandDryer/AccentBack"] = ("plastic_rough", "5A5C60"), ["HandDryer/AccentNozzle"] = ("chrome", "C8CCCF"), ["HandDryer/AccentGlass"] = ("plastic_gloss", "1B1D20"),
            // misc (misc_designed.py): a lab bench with an epoxy top and its instruments; a sit-stand desk; a vinyl bean bag
            ["ClinicBench/BodyFront"] = ("laminate", "6C8CA6"), ["ClinicBench/BodyDrawer"] = ("laminate", "6C8CA6"), ["ClinicBench/BodyDoor"] = ("laminate", "6C8CA6"), ["ClinicBench/AccentTop"] = ("laminate_matt", "5A5F64"), ["ClinicBench/AccentKick"] = ("plastic_rough", "303236"),
            ["ClinicBench/AccentFrame"] = ("powdercoat", "C6CACC"), ["ClinicBench/AccentDuct"] = ("powdercoat", "B8BCBE"), ["ClinicBench/Trim"] = ("steel", "B6BABC"),
            ["ClinicBench/AccentBottle"] = ("ceramic", "7A4A20"), ["ClinicBench/AccentCap"] = ("plastic", "2A5FA8"), ["ClinicBench/AccentDevice"] = ("plastic_satin", "E4E2DA"),
            ["ClinicBench/AccentOptic"] = ("plastic_gloss", "25272A"),
            ["StandingDesk/Body"] = ("oak", "B88C5C"), ["StandingDesk/AccentGlide"] = ("rubber", "2A2A2D"), ["StandingDesk/AccentPaddle"] = ("plastic", "1F2022"),
            ["StandingDesk/AccentArm"] = ("aluminium", "B4B7B9"), ["StandingDesk/AccentMonitor"] = ("plastic_satin", "1C1D20"), ["StandingDesk/AccentCable"] = ("rubber", "1A1A1C"),
            ["BeanBag/Body"] = ("fabric", "8C5230"), ["BeanBag/AccentHandle"] = ("cloth", "2E2B28"),   // (woven polyester, as office bean bags are: as leather it shone like a wet ball — the critic, M6)
            // bins and the cooler (bins.py)
            ["TrashBin/Body"] = ("powdercoat", "5B6066"), ["TrashBin/AccentLiner"] = ("plastic", "2A2B2D"), ["TrashBin/AccentFoot"] = ("rubber", "26272A"),
            ["WaterCooler/Body"] = ("plastic", "D8D8D2"), ["WaterCooler/AccentTapHot"] = ("plastic", "B83A32"), ["WaterCooler/AccentTapCold"] = ("plastic", "2F6DB5"),
            ["WaterCooler/AccentTray"] = ("plastic_rough", "3A3D42"), ["WaterCooler/AccentCollar"] = ("plastic_rough", "3A3D42"), ["WaterCooler/AccentKick"] = ("plastic_rough", "303236"),
            // the hospital's scrub trough is stainless steel (it was the dark grey of plastic)
            ["ScrubSink/Body"] = ("steel_matt", "B6BABC"), ["ClinicBench/Body"] = ("laminate", "D2D4D0"), ["MedFridge/Body"] = ("powdercoat_gloss", "D6D8D6"), ["MedWorkstation/Body"] = ("plastic_satin", "D6D8D6"),
            // batch 3 (2026-11-29; the dark woods lifted ~+30 % after the critic: faces away from the lamp fell to black). Shelves (office_shelves.py): a laminate bookshelf, a boltless rack of powder-coated angle
            // with particleboard decks
            ["MetalShelving/Body"] = ("galvanized", "8C9196"), ["MetalShelving/AccentDeck"] = ("laminate_matt", "B89B72"), ["MetalShelving/AccentFoot"] = ("plastic_rough", "2A2B2E"),
            // beds and storage (hospital_ward_bed.py, home_beds.py): a ward bed on a powder-coated chassis with moulded boards and its bedding; a walnut double bed,
            // wardrobe and dresser with steel pulls, a dark plinth and a hardboard back
            ["HospitalBed/AccentBase"] = ("powdercoat", "4A4D52"), ["HospitalBed/AccentCastor"] = ("rubber", "2A2A2D"), ["HospitalBed/AccentBoard"] = ("plastic_satin", "D8D5CA"),
            ["HospitalBed/AccentRail"] = ("plastic_satin", "D8D5CA"), ["HospitalBed/AccentMattress"] = ("leatherette", "4F7186"), ["HospitalBed/AccentBlanket"] = ("cloth", "A9B6BA"),
            ["HospitalBed/AccentSheet"] = ("cloth", "D0CEC8"), ["HospitalBed/BodySheet"] = ("cloth", "D6D4CE"), ["HospitalBed/AccentPillow"] = ("cloth", "DCDAD4"), ["HospitalBed/AccentVinyl"] = ("leatherette", "5D7F8C"),
            // a general hospital's wards (hospital_ward_bay.py): what wears the house's accent is RoomsBuilder.HouseAccents'
            ["WardHeadwall/Body"] = ("aluminium", "B8BCBE"), ["WardHeadwall/TrimFrame"] = ("aluminium", "B8BCBE"), ["WardHeadwall/AccentPanel"] = ("laminate", "B58E62"), ["WardHeadwall/AccentSocket"] = ("plastic_satin", "E4E4E0"), ["WardHeadwall/AccentDark"] = ("plastic_rough", "26282B"),
            ["WardHeadwall/AccentYellow"] = ("plastic_satin", "D0A22C"), ["WardHeadwall/TrimChrome"] = ("chrome", null), ["WardHeadwall/AccentFlow"] = ("ceramic", "BFD0D4"), ["WardHeadwall/AccentCord"] = ("rubber", "CFCFCA"), ["WardHeadwall/AccentHandset"] = ("plastic_satin", "DADAD4"),
            ["WardHeadwall/AccentCall"] = ("plastic_satin", "B0342C"), ["WardHeadwall/AccentLamp"] = ("powdercoat", "E0E0DC"), ["WardHeadwall/AccentDiffuser"] = ("plastic_satin", "E6E4DA"),
            ["BedCurtain/TrimMesh"] = ("cloth", "DEE0DC"), ["BedCurtain/AccentGlider"] = ("plastic_satin", "E8E8E4"),
            ["BedCurtainOpen/Trim"] = ("aluminium", null), ["BedCurtainOpen/TrimMesh"] = ("cloth", "DEE0DC"), ["BedCurtainOpen/AccentGlider"] = ("plastic_satin", "E8E8E4"),
            ["WardTv/Body"] = ("plastic_satin", "24262A"), ["WardTv/TrimArm"] = ("powdercoat", "5A5E62"), ["WardTv/AccentJoint"] = ("plastic_rough", "2A2A2D"), ["WardTv/AccentCable"] = ("rubber", "2A2A2D"), ["WardTv/AccentTrunk"] = ("plastic_satin", "E2E2DE"),
            ["WardWardrobe/Body"] = ("laminate", "D8D6CC"), ["WardWardrobe/AccentBack"] = ("laminate", "CCC9BF"), ["WardWardrobe/AccentKick"] = ("plastic_rough", "303236"), ["WardWardrobe/TrimRail"] = ("chrome", null), ["WardWardrobe/AccentHinge"] = ("steel", "B6BABC"), ["WardWardrobe/AccentHandle"] = ("steel", "B6BABC"),
            ["BedsideLocker/Body"] = ("laminate", "CFD0CE"), ["BedsideLocker/TrimTop"] = ("plastic_satin", "DCDCD6"), ["BedsideLocker/AccentEdge"] = ("plastic", "B8BAB8"), ["BedsideLocker/AccentHandle"] = ("steel", "B6BABC"), ["BedsideLocker/AccentCastor"] = ("rubber", "2A2A2D"),
            ["WardSofa/Body"] = ("plastic_satin", "CFD0CE"), ["WardSofa/AccentSteel"] = ("steel", "B6BABC"), ["WardSofa/AccentGlide"] = ("plastic_rough", "2A2A2D"),
            ["DoubleBed/Body"] = ("wood", "8C6646"), ["DoubleBed/AccentSheet"] = ("cloth", "C6C2BA"), ["DoubleBed/AccentDuvet"] = ("cloth", "7F8FA0"),
            ["Wardrobe/AccentHandle"] = ("aluminium", "B6BABC"), ["Wardrobe/AccentKick"] = ("laminate", "3B2E25"), ["Wardrobe/AccentBack"] = ("laminate", "A08C72"),
            ["Wardrobe/Trim"] = ("chrome", "C8CCCE"),
            ["Dresser/Body"] = ("wood", "8C6646"), ["Dresser/TrimTop"] = ("wood", "96704E"), ["Dresser/AccentHandle"] = ("steel_matt", "B6BABC"),
            ["Dresser/AccentKick"] = ("laminate", "3B2E25"), ["Dresser/AccentBack"] = ("laminate", "A08C72"),
            // boards and machines (office_boards.py): an aluminium-framed whiteboard with its markers; a fabric desk screen; a
            // cast-iron coat stand; a printer on its stand cabinet and a copier, pale plastic with dark trays
            ["Whiteboard/AccentFrame"] = ("aluminium", "C4C8CC"), ["Whiteboard/AccentBack"] = ("galvanized", "A8ACAE"), ["Whiteboard/AccentCap"] = ("plastic", "5A5D62"),
            ["Whiteboard/AccentPost"] = ("powdercoat", "3A3C40"), ["Whiteboard/AccentMarker"] = ("plastic", "E8E8E4"), ["Whiteboard/AccentInkRed"] = ("plastic", "B02A22"),
            ["Whiteboard/AccentInkBlue"] = ("plastic", "2A4A9A"), ["Whiteboard/AccentInkBlack"] = ("plastic", "2A2B2E"), ["Whiteboard/AccentEraser"] = ("plastic_rough", "3C3E42"),
            ["Partition/Body"] = ("wool", "5E6670"), ["Partition/AccentFrame"] = ("aluminium", "B8BCC0"), ["Partition/AccentLower"] = ("laminate", "C8C8C2"),
            ["Partition/AccentGlide"] = ("plastic_rough", "2E2F32"),
            ["CoatRack/Body"] = ("powdercoat", "2C2D30"), ["CoatRack/AccentBase"] = ("powdercoat", "26272A"), ["CoatRack/AccentFoot"] = ("rubber", "2A2A2D"),
            ["CoatRack/AccentWood"] = ("wood", "C8A272"),
            ["Printer/AccentDark"] = ("plastic_rough", "3E4044"), ["Printer/AccentPaper"] = ("paper", "F0F0EA"), ["Printer/AccentKick"] = ("rubber", "2A2A2D"),
            ["Printer/AccentStand"] = ("powdercoat", "8E9196"), ["Printer/AccentBox"] = ("cardboard", "B89A6E"), ["Printer/AccentButton"] = ("plastic", "3A7FC0"),
            ["Copier/AccentDark"] = ("plastic_rough", "3E4044"), ["Copier/AccentPaper"] = ("paper", "F0F0EA"), ["Copier/AccentKick"] = ("plastic_rough", "2E3034"),
            ["Copier/AccentButton"] = ("plastic_gloss", "3A7FC0"),
            // tables (office_tables.py): oak and walnut tops on powder-coated frames, aluminium cable lids; a slatted wooden
            // reception desk with a solid-surface ledge; an executive desk with brass pulls and a banker's lamp
            ["MeetingTable/AccentFrame"] = ("powdercoat", "2E3033"), ["MeetingTable/AccentGlide"] = ("plastic_rough", "2A2A2D"), ["MeetingTable/TrimLid"] = ("aluminium", "B6BABC"),
            ["ConferenceTable/AccentApron"] = ("powdercoat", "26272A"), ["ConferenceTable/AccentKick"] = ("plastic_rough", "303236"), ["ConferenceTable/Trim"] = ("aluminium", "B6BABC"),
            ["ReceptionDesk/Body"] = ("wood", "9C7650"), ["ReceptionDesk/Accent"] = ("laminate", "E6E2DA"), ["ReceptionDesk/AccentTop"] = ("laminate", "D8D5CE"),
            ["ReceptionDesk/AccentBacker"] = ("powdercoat", "1F2022"), ["ReceptionDesk/AccentKick"] = ("plastic_rough", "303236"), ["ReceptionDesk/TrimPin"] = ("chrome", "B6BABC"),
            ["ReceptionDesk/AccentPull"] = ("aluminium", "B6BABC"), ["ReceptionDesk/AccentMonitor"] = ("plastic_satin", "2A2B2E"), ["ReceptionDesk/AccentPhone"] = ("plastic", "3A3B3E"),
            ["ExecutiveDesk/AccentPull"] = ("brass", "B08D57"), ["ExecutiveDesk/AccentLamp"] = ("brass", "B08D57"), ["ExecutiveDesk/AccentShade"] = ("gloss", "1E5C3A"),
            // batch 4. Theatre (hospital_theatre.py): a powder-coated operating table on a steel shroud with vinyl pads; LED theatre
            // lamps on spring arms; an X-ray room set with a carbon table top; a server-room KVM cart on steel posts
            ["SurgicalTable/Trim"] = ("steel", "B8BCBE"), ["SurgicalTable/AccentPad"] = ("leatherette", "2C3038"), ["SurgicalTable/AccentKick"] = ("rubber", "2A2A2D"),
            ["SurgicalTable/AccentHandset"] = ("plastic_satin", "3A3D42"),
            ["SurgicalLights/Body"] = ("powdercoat_gloss", "E0E1DE"), ["SurgicalLights/AccentJoint"] = ("aluminium_cast", "8C9096"), ["SurgicalLights/AccentHandle"] = ("plastic_satin", "C8CACB"),
            ["SurgicalLights/AccentGlass"] = ("plastic_gloss", "1B1D20"),
            ["XrayMachine/Body"] = ("plastic_satin", "DCDAD2"), ["XrayMachine/AccentTop"] = ("plastic_satin", "2C2E32"), ["XrayMachine/Trim"] = ("steel", "B8BCBE"),
            ["XrayMachine/AccentRail"] = ("aluminium", "A8ACAF"), ["XrayMachine/AccentPanel"] = ("plastic", "4A4E54"), ["XrayMachine/AccentKick"] = ("rubber", "2A2A2D"),
            ["XrayMachine/AccentCable"] = ("rubber", "222326"), ["XrayMachine/AccentDetector"] = ("plastic", "C8CACA"),
            ["CrashCart/AccentPost"] = ("chrome", "B6BABC"), ["CrashCart/AccentCaster"] = ("rubber", "2A2A2D"), ["CrashCart/AccentDevice"] = ("plastic_satin", "26272A"),
            ["CrashCart/AccentCable"] = ("rubber", "222326"),
            // bathrooms (bathrooms.py): enamel and vitreous china capped at ~DCDAD4, tiles with dark grout round the bath, a
            // laminate cubicle on steel, a stone vanity slab on brackets
            ["Bathtub/Body"] = ("gloss", "DCDAD4"), ["Bathtub/AccentTile"] = ("ceramic", "9FB9B5"), ["Bathtub/AccentGrout"] = ("stone", "4A4A46"),
            ["Bathtub/AccentHatch"] = ("plastic", "D6D3CA"), ["Bathtub/Trim"] = ("chrome", "C8CCCE"),
            ["HomeToilet/Body"] = ("ceramic", "DCDAD4"), ["HomeToilet/AccentSeat"] = ("plastic_gloss", "D2CCBE"), ["HomeToilet/AccentGasket"] = ("rubber", "2A2A2D"),
            ["HomeToilet/AccentOutlet"] = ("plastic_rough", "8A8C88"), ["HomeToilet/Trim"] = ("chrome", "C8CCCE"),
            ["Urinal/Accent"] = ("chrome", "C8CCCE"), ["Urinal/AccentMat"] = ("plastic", "3F7FB8"),
            ["ToiletStall/Body"] = ("laminate", "8C9AA0"), ["ToiletStall/AccentSeat"] = ("plastic_gloss", "D6D3CB"), ["ToiletStall/AccentRoll"] = ("plastic_rough", "E4E0D6"),
            ["ToiletStall/Trim"] = ("aluminium", "B6BABC"), ["ToiletStall/AccentEdge"] = ("plastic", "5E646B"), ["ToiletStall/AccentIndicator"] = ("plastic", "3F8F4A"),
            ["WashBasin/TrimTop"] = ("stone", "8A8780"), ["WashBasin/Accent"] = ("chrome", "C8CCCE"), ["WashBasin/AccentBracket"] = ("powdercoat", "9A9C9C"),
            ["WashBasin/AccentFrame"] = ("aluminium", "B0B4B6"), ["WashBasin/AccentSensor"] = ("plastic_gloss", "1E1F21"),
            // the ward (hospital_ward.py): a gurney on a plastic shroud with a vinyl mattress, a laminate station counter with a
            // teal band, linked vinyl seats on a beam, a steel drip stand with its pump
            ["Gurney/AccentBase"] = ("plastic_satin", "5A5F66"), ["Gurney/AccentBumper"] = ("rubber", "3A3C40"), ["Gurney/AccentCastor"] = ("rubber", "2E2F33"),
            // the morgue (hospital_morgue.py): stainless steel, rubber seals, chrome latches; the trolley's black vinyl bag
            ["MorgueCooler/Body"] = ("steel_matt", "B6BABC"), ["MorgueCooler/AccentGasket"] = ("rubber", "2A2A2D"), ["MorgueCooler/AccentLatch"] = ("chrome", "D4D7D9"),
            ["MorgueCooler/TrimPlate"] = ("aluminium", "C8CBCD"), ["MorgueCooler/TrimHinge"] = ("chrome", "D4D7D9"), ["MorgueCooler/TrimTray"] = ("steel_matt", "A9ADB0"),
            ["MorgueCooler/AccentKick"] = ("plastic_rough", "303236"), ["MorgueCooler/AccentGrille"] = ("powdercoat", "232325"), ["MorgueCooler/AccentDisplay"] = ("plastic_gloss", "1E1F22"),
            ["MorgueCoolerSmall/Body"] = ("steel_matt", "B6BABC"), ["MorgueCoolerSmall/AccentGasket"] = ("rubber", "2A2A2D"), ["MorgueCoolerSmall/AccentLatch"] = ("chrome", "D4D7D9"),
            ["MorgueCoolerSmall/TrimPlate"] = ("aluminium", "C8CBCD"), ["MorgueCoolerSmall/TrimHinge"] = ("chrome", "D4D7D9"), ["MorgueCoolerSmall/TrimTray"] = ("steel_matt", "A9ADB0"),
            ["MorgueCoolerSmall/AccentKick"] = ("plastic_rough", "303236"), ["MorgueCoolerSmall/AccentGrille"] = ("powdercoat", "232325"), ["MorgueCoolerSmall/AccentDisplay"] = ("plastic_gloss", "1E1F22"),
            ["AutopsyTable/Body"] = ("steel_matt", "B6BABC"), ["AutopsyTable/TrimPanel"] = ("steel_matt", "A9ADB0"), ["AutopsyTable/AccentHeadrest"] = ("rubber", "2A2A2D"),
            ["AutopsyTable/AccentDrain"] = ("rubber", "1E1F22"), ["AutopsyTable/TrimFaucet"] = ("chrome", "D4D7D9"), ["AutopsyTable/AccentHose"] = ("rubber", "2A2A2D"),
            ["AutopsyTable/AccentGrip"] = ("rubber", "2E2F33"), ["AutopsyTable/TrimPipe"] = ("plastic", "9EA3A8"),
            ["BodyTrolley/Body"] = ("steel_matt", "B6BABC"), ["BodyTrolley/TrimFrame"] = ("steel_polished", "C8CBCD"), ["BodyTrolley/AccentCastor"] = ("rubber", "3A3C40"),
            ["BodyTrolley/AccentBag"] = ("leatherette", "232528"), ["BodyTrolley/AccentZip"] = ("steel", "6E7276"), ["BodyTrolley/AccentHandle"] = ("cloth", "2A2B2E"),
            // the morgue's variants (hospital_morgue.py): the steel counter, the sheeted table and trolley, the empty trolley, the light box
            ["MorgueCounter/Body"] = ("steel_matt", "B6BABC"), ["MorgueCounter/TrimShelf"] = ("steel_matt", "A9ADB0"), ["MorgueCounter/TrimLeg"] = ("steel", "C8CBCD"),
            ["MorgueCounter/AccentFoot"] = ("plastic_rough", "2A2A2D"), ["MorgueCounter/TrimFaucet"] = ("chrome", "D4D7D9"), ["MorgueCounter/AccentDrain"] = ("steel_polished", "1E1F22"),
            ["MorgueCounter/TrimPipe"] = ("plastic", "9EA3A8"),
            // the pharmacy's dispensing machine (drug_dispenser.py; its window's pane is the clear glass: RoomsBuilder.LockLikeASafe)
            ["DrugDispenser/BodyShell"] = ("steel", "B6BABC"), ["DrugDispenser/BodyDoor"] = ("steel", "B6BABC"), ["DrugDispenser/BodyDialDoor"] = ("steel", "8E9396"),
            ["DrugDispenser/AccentHandleDoor"] = ("steel", "D4D7D9"), ["DrugDispenser/AccentHingeDoor"] = ("steel", "D4D7D9"), ["DrugDispenser/AccentPanelDoor"] = ("plastic", "1E1F22"),
            ["DrugDispenser/AccentGasket"] = ("rubber", "2A2A2D"), ["DrugDispenser/AccentRack"] = ("steel", "A9ADB0"), ["DrugDispenser/AccentInterior"] = ("plastic_rough", "3A3D42"),
            ["DrugDispenser/AccentPackWhite"] = ("carton", "EEEEEA"), ["DrugDispenser/AccentPackBlue"] = ("carton", "2F6DB5"),
            ["DrugDispenser/AccentPackGreen"] = ("carton", "4E9A5A"), ["DrugDispenser/AccentPackOrange"] = ("carton", "E08A2E"),
            // the intensive care's fittings (hospital_icu_fit.py): a wall counter in dark wood under a stone top, the glass partition's
            // dark frame (its pane is the game's clear glass, SeeThroughGlass), the louvred linen cupboard, the nurse's workstation and its stool
            ["IcuWallCounter/Body"] = ("laminate", "D3D7DA") /* (pale grey laminate doors under the white top: the wood read as a kitchen, not a care unit — user, 2026-12-10) */, ["IcuWallCounter/TrimTop"] = ("stone", "EEEDE8"), ["IcuWallCounter/AccentTile"] = ("ceramic", "E8E8E4"),
            ["IcuWallCounter/AccentKick"] = ("plastic_rough", "303236"), ["IcuWallCounter/AccentHandle"] = ("steel", "B6BABC"), ["IcuWallCounter/AccentSink"] = ("steel", "C8CCCF"),
            ["IcuWallCounter/TrimTap"] = ("steel", "D0D3D6"), ["IcuWallCounter/AccentLight"] = ("plastic", "E8ECEE"), ["IcuWallCounter/AccentDispenser"] = ("plastic", "2E3033"),
            ["IcuWallCounter/AccentSoap"] = ("plastic", "F0F0EC"), ["IcuWallCounter/AccentPaper"] = ("paper", "EEEEEA"),
            ["GlassPartition/Body"] = ("powdercoat", "1E1F21"),
            ["LouvredCupboard/Body"] = ("gloss", "9CA3A7"), ["LouvredCupboard/BodyDoor"] = ("gloss", "9CA3A7"), ["LouvredCupboard/AccentHandleDoor"] = ("steel", "B6BABC"),
            ["LouvredCupboard/AccentKick"] = ("plastic_rough", "303236"), ["LouvredCupboard/AccentLinen"] = ("cloth", "EEEEEA"), ["LouvredCupboard/AccentLinenBlue"] = ("cloth", "A9C3D6"),
            ["LouvredCupboard/AccentBox"] = ("cardboard", "B08A5A"),
            ["AdvancedPc/Body"] = ("powdercoat", "9A9FA5"), ["AdvancedPc/BodyDrawer"] = ("powdercoat", "9A9FA5"), ["AdvancedPc/TrimTop"] = ("laminate", "B89870"),
            ["AdvancedPc/AccentEdge"] = ("plastic", "5A3E2C"), ["AdvancedPc/AccentFoot"] = ("rubber", "2A2A2D"), ["AdvancedPc/AccentKick"] = ("plastic_rough", "303236"),
            ["AdvancedPc/AccentCase"] = ("plastic_rough", "26282B"), ["AdvancedPc/TrimPole"] = ("steel", "B6BABC"), ["AdvancedPc/AccentMonitor"] = ("plastic", "1E1F21"),
            ["AdvancedPc/AccentPhone"] = ("plastic", "2A2B2E"), ["AdvancedPc/AccentPaper"] = ("paper", "EEEEEA"), ["AdvancedPc/AccentTub"] = ("plastic", "F0F0EC"),
            ["AdvancedPc/AccentLid"] = ("plastic", "4A2E5A"), ["AdvancedPc/AccentCable"] = ("rubber", "2A2A2D"), ["AdvancedPc/AccentHandleDrawer"] = ("steel", "B6BABC"),
            ["AdvancedPc/TrimLockDrawer"] = ("steel", "C8CCCF"),
            ["TallStool/Body"] = ("plastic_rough", "26272A"), ["TallStool/AccentCushion"] = ("leather", "222326"), ["TallStool/TrimChrome"] = ("steel", "C8CCCF"),
            ["TallStool/AccentCastor"] = ("plastic", "333438"),
            // the intensive care's own kit (hospital_icu_bedside.py)
            ["OverbedTable/Body"] = ("plastic", "E6E7E3"), ["OverbedTable/AccentBumper"] = ("rubber", "4A7FB8"), ["OverbedTable/AccentLid"] = ("plastic", "D2D6D8"),
            ["OverbedTable/AccentColumn"] = ("powdercoat", "9EA3A8"), ["OverbedTable/TrimColumn"] = ("steel", "B6BABC"), ["OverbedTable/AccentBase"] = ("powdercoat", "D8DAD8"),
            ["OverbedTable/AccentShroud"] = ("plastic", "E2E4E1"), ["OverbedTable/AccentCastor"] = ("rubber", "2E3034"), ["OverbedTable/AccentLever"] = ("plastic_rough", "3A3D42"),
            ["CrrtMachine/Body"] = ("plastic", "E2E3E0"), ["CrrtMachine/AccentPanel"] = ("plastic_rough", "8C9298"), ["CrrtMachine/AccentPump"] = ("plastic_rough", "3A3D42"),
            ["CrrtMachine/TrimRotor"] = ("steel", "C8CCCF"), ["CrrtMachine/AccentFilter"] = ("plastic", "F0F2F0"), ["CrrtMachine/AccentLineRed"] = ("plastic", "B83A3A"),
            ["CrrtMachine/AccentLineBlue"] = ("plastic", "3A6AB8"), ["CrrtMachine/AccentLine"] = ("plastic", "D8DEE0"), ["CrrtMachine/TrimBag"] = ("plastic", "D2DADE"),
            ["CrrtMachine/TrimEffluent"] = ("plastic", "E0D9A8"), ["CrrtMachine/AccentScale"] = ("plastic_rough", "4A4E54"), ["CrrtMachine/AccentBase"] = ("plastic_rough", "3A3D42"),
            ["CrrtMachine/AccentCastor"] = ("rubber", "2E3034"), ["CrrtMachine/AccentCap"] = ("plastic", "3C6EA8"), ["CrrtMachine/AccentBezel"] = ("plastic_rough", "2A2C30"),
            ["CrrtMachine/TrimHandle"] = ("steel", "B6BABC"),
            ["ChartingCart/Body"] = ("plastic", "E6E7E3"), ["ChartingCart/AccentBase"] = ("plastic_rough", "3A3D42"), ["ChartingCart/AccentCastor"] = ("rubber", "2E3034"),
            ["ChartingCart/AccentColumn"] = ("plastic_rough", "4A4E54"), ["ChartingCart/TrimColumn"] = ("steel", "B6BABC"), ["ChartingCart/AccentBattery"] = ("plastic_rough", "303236"),
            ["ChartingCart/AccentTray"] = ("plastic", "D2D4D2"), ["ChartingCart/AccentWrist"] = ("rubber", "2A2A2D"), ["ChartingCart/AccentBin"] = ("plastic_rough", "8E949A"),
            ["ChartingCart/AccentBinFront"] = ("plastic", "3C6EA8"), ["ChartingCart/TrimLock"] = ("steel", "C8CCCF"), ["ChartingCart/TrimHandle"] = ("steel", "B6BABC"),
            ["ChartingCart/TrimPole"] = ("steel", "B6BABC"), ["ChartingCart/AccentMonitor"] = ("plastic", "1E1F21"), ["ChartingCart/AccentBezel"] = ("plastic_rough", "2A2C30"),
            ["ChartingCart/AccentScanner"] = ("plastic", "2A2B2E"), ["ChartingCart/AccentHolster"] = ("plastic_rough", "26282B"),
            // (hospital_icu_carts.py)
            ["IcuCrashCart/Body"] = ("powdercoat", "C8262A"), ["IcuCrashCart/BodyDrawer"] = ("powdercoat", "C8262A"), ["IcuCrashCart/AccentPull"] = ("steel", "B6BABC"),
            ["IcuCrashCart/TrimTop"] = ("plastic", "D3D5D2"), ["IcuCrashCart/AccentBase"] = ("plastic_rough", "303236"), ["IcuCrashCart/AccentBumper"] = ("rubber", "5A5E62"),
            ["IcuCrashCart/AccentCastor"] = ("rubber", "2A2A2D"), ["IcuCrashCart/AccentBrake"] = ("plastic", "8A8D90"), ["IcuCrashCart/AccentHasp"] = ("steel", "B6BABC"),
            ["IcuCrashCart/AccentSeal"] = ("plastic", "F2C230"), ["IcuCrashCart/TrimHandle"] = ("steel", "C8CCCE"), ["IcuCrashCart/TrimPole"] = ("steel", "C8CCCE"),
            ["IcuCrashCart/AccentDefib"] = ("plastic_rough", "2E3034"), ["IcuCrashCart/AccentDefibFace"] = ("plastic", "8E9296"), ["IcuCrashCart/AccentBezel"] = ("ceramic", "1B1D20"),
            ["IcuCrashCart/AccentKnob"] = ("plastic", "232325"), ["IcuCrashCart/AccentPaddle"] = ("plastic", "3A3C40"), ["IcuCrashCart/TrimPaddle"] = ("steel", "B6BABC"),
            ["IcuCrashCart/AccentCable"] = ("rubber", "1E1F22"), ["IcuCrashCart/AccentSharps"] = ("plastic", "E8C21E"), ["IcuCrashCart/AccentSharpsLid"] = ("plastic", "B8282A"),
            ["IcuCrashCart/AccentBottle"] = ("gloss", "2E7D4F"), ["IcuCrashCart/AccentBottleTop"] = ("gloss", "E9E9E4"), ["IcuCrashCart/TrimValve"] = ("steel", "B6BABC"),
            ["IcuCrashCart/AccentGauge"] = ("plastic", "F0F0EC"), ["IcuCrashCart/AccentBracket"] = ("powdercoat", "2A2B2E"), ["IcuCrashCart/AccentBoard"] = ("plastic", "F09A1A"),
            ["IcuCrashCart/AccentStrap"] = ("fabric", "2A2A2D"),
            ["SupplyCart/Body"] = ("steel", "C3C7CA"), ["SupplyCart/TrimPost"] = ("steel", "C8CCCE"), ["SupplyCart/TrimCollar"] = ("steel", "C8CCCE"),
            ["SupplyCart/AccentCastor"] = ("rubber", "2A2A2D"), ["SupplyCart/AccentBumper"] = ("plastic", "6A6E72"), ["SupplyCart/AccentBinBlue"] = ("plastic", "2F6FB3"),
            ["SupplyCart/AccentBinGrey"] = ("plastic", "8C9094"), ["SupplyCart/AccentBinClear"] = ("plastic", "DCE4E8"), ["SupplyCart/AccentGloves"] = ("paper", "E8ECF0"),
            ["SupplyCart/AccentPack"] = ("paper", "F1F0EA"), ["SupplyCart/AccentBandage"] = ("fabric", "EAE4D8"), ["SupplyCart/AccentBag"] = ("plastic", "DDE6EA"),
            ["SupplyCart/AccentCarton"] = ("cardboard", "B38A5C"), ["SupplyCart/AccentCover"] = ("plastic", "DFE5E6"),
            // the records archive (hospital_archive_charts.py)
            ["ChartShelf/Body"] = ("powdercoat", "C4C6C4"), ["ChartShelf/AccentKick"] = ("powdercoat", "4A4D52"), ["ChartShelf/AccentManila"] = ("paper", "D9C08A"),
            ["ChartShelf/AccentFolderRed"] = ("paper", "B83A32"), ["ChartShelf/AccentFolderYellow"] = ("paper", "E3C12F"), ["ChartShelf/AccentFolderGreen"] = ("paper", "3E8E4E"),
            ["ChartShelf/AccentFolderBlue"] = ("paper", "2F63A8"), ["ChartShelf/AccentFolderOrange"] = ("paper", "E07A2A"), ["ChartShelf/AccentFolderPurple"] = ("paper", "6E4A9A"),
            ["ChartShelf/AccentFolderWhite"] = ("paper", "ECECE6"),
            ["ChartShelfDouble/Body"] = ("powdercoat", "C4C6C4"), ["ChartShelfDouble/AccentKick"] = ("powdercoat", "4A4D52"), ["ChartShelfDouble/TrimBrace"] = ("steel", "9EA3A8"),
            ["ChartShelfDouble/TrimHolder"] = ("steel", "B6BABC"), ["ChartShelfDouble/AccentLabel"] = ("paper", "EEEEEA"), ["ChartShelfDouble/AccentManila"] = ("paper", "D9C08A"),
            ["ChartShelfDouble/AccentFolderRed"] = ("paper", "B83A32"), ["ChartShelfDouble/AccentFolderYellow"] = ("paper", "E3C12F"), ["ChartShelfDouble/AccentFolderGreen"] = ("paper", "3E8E4E"),
            ["ChartShelfDouble/AccentFolderBlue"] = ("paper", "2F63A8"), ["ChartShelfDouble/AccentFolderOrange"] = ("paper", "E07A2A"), ["ChartShelfDouble/AccentFolderPurple"] = ("paper", "6E4A9A"),
            ["ChartShelfDouble/AccentFolderWhite"] = ("paper", "ECECE6"),
            ["FileTrolley/Body"] = ("powdercoat", "C4C6C4"), ["FileTrolley/AccentCastor"] = ("rubber", "2A2A2D"), ["FileTrolley/AccentBumper"] = ("rubber", "5A5E63"),
            ["FileTrolley/AccentCap"] = ("plastic_rough", "303236"), ["FileTrolley/AccentGrip"] = ("rubber", "2E3034"), ["FileTrolley/AccentManila"] = ("paper", "D9C08A"),
            ["FileTrolley/AccentFolderRed"] = ("paper", "B83A32"), ["FileTrolley/AccentFolderYellow"] = ("paper", "E3C12F"), ["FileTrolley/AccentFolderGreen"] = ("paper", "3E8E4E"),
            ["FileTrolley/AccentFolderBlue"] = ("paper", "2F63A8"), ["FileTrolley/AccentFolderOrange"] = ("paper", "E07A2A"), ["FileTrolley/AccentFolderPurple"] = ("paper", "6E4A9A"),
            ["FileTrolley/AccentFolderWhite"] = ("paper", "ECECE6"),
            // the records archive (hospital_archive_desks.py)
            ["FilmRack/Body"] = ("powdercoat", "8C9196"), ["FilmRack/AccentKick"] = ("plastic_rough", "303236"), ["FilmRack/AccentLabel"] = ("paper", "EDEBE3"),
            ["FilmRack/AccentEnvelope"] = ("paper", "D9C08E"), ["FilmRack/AccentEnvelopeBrown"] = ("cardboard", "A57C52"),
            ["MicroficheDesk/Body"] = ("powdercoat", "8C9196"), ["MicroficheDesk/TrimTop"] = ("laminate", "C9C6BE"), ["MicroficheDesk/AccentPedestal"] = ("powdercoat", "9AA0A4"), ["MicroficheDesk/BodyDrawer"] = ("powdercoat", "9AA0A4"),
            ["MicroficheDesk/AccentKick"] = ("plastic_rough", "303236"), ["MicroficheDesk/AccentHandle"] = ("steel", "B6BABC"), ["MicroficheDesk/AccentFoot"] = ("rubber", "2A2A2D"),
            ["MicroficheDesk/AccentReader"] = ("plastic", "E2D9C2"), ["MicroficheDesk/AccentHood"] = ("plastic_rough", "2E3033"), ["MicroficheDesk/AccentScreen"] = ("gloss", "1B1D20"),
            ["MicroficheDesk/AccentLens"] = ("plastic", "1E1F21"), ["MicroficheDesk/AccentTray"] = ("steel", "A9AEB2"), ["MicroficheDesk/AccentGlass"] = ("gloss", "9FB3B5"),
            ["MicroficheDesk/AccentKnob"] = ("plastic", "2A2B2E"), ["MicroficheDesk/AccentCable"] = ("rubber", "1F2022"), ["MicroficheDesk/AccentGrommet"] = ("plastic_rough", "2C2D30"),
            ["MicroficheDesk/AccentIndexBox"] = ("powdercoat", "8E9497"), ["MicroficheDesk/AccentFiche"] = ("paper", "EEEAE0"), ["MicroficheDesk/AccentFicheTab"] = ("plastic", "3F6FB0"),
            ["MicroficheDesk/AccentLabel"] = ("paper", "EDEBE3"),
            ["SortingTable/Body"] = ("powdercoat", "8C9196"), ["SortingTable/TrimTop"] = ("laminate", "D8D3C6"), ["SortingTable/AccentFoot"] = ("rubber", "2A2A2D"),
            ["SortingTable/AccentBox"] = ("cardboard", "A9875A"), ["SortingTable/AccentLabel"] = ("paper", "EDEBE3"), ["SortingTable/AccentBoxFile"] = ("plastic", "2F3A4F"),
            ["SortingTable/AccentPaper"] = ("paper", "F0EEE8"), ["SortingTable/AccentFolder"] = ("paper", "D6BC88"), ["SortingTable/AccentFolderRed"] = ("paper", "B5453A"),
            ["SortingTable/AccentFolderBlue"] = ("paper", "3F6A9E"), ["SortingTable/AccentFolderGreen"] = ("paper", "4E8A5A"),
            // the records archive (hospital_archive_store.py)
            ["CompactShelving/Body"] = ("powdercoat", "C9CBC8"), ["CompactShelving/AccentPanel"] = ("powdercoat", "D2C7B0"), ["CompactShelving/AccentBumper"] = ("rubber", "2E2E30"),
            ["CompactShelving/AccentBase"] = ("powdercoat", "4A4D50"), ["CompactShelving/AccentRail"] = ("steel", "8E9296"), ["CompactShelving/AccentWheel"] = ("steel", "D8DADC"),
            ["CompactShelving/AccentKnob"] = ("plastic", "2A2A2D"), ["CompactShelving/AccentHolder"] = ("steel", "B6BABC"), ["CompactShelving/AccentCard"] = ("paper", "EEEBE2"),
            ["CompactShelving/AccentBox"] = ("cardboard", "A88158"), ["CompactShelving/AccentBoxGrey"] = ("carton", "8E8C86"), ["CompactShelving/AccentBoxWhite"] = ("carton", "E2DFD6"),
            ["CompactShelving/AccentBoxLid"] = ("cardboard", "9A754E"), ["CompactShelving/AccentBoxFile"] = ("carton", "3C3F45"), ["CompactShelving/AccentBoxFileBlue"] = ("carton", "3F5A7E"),
            ["CompactShelving/AccentLabel"] = ("paper", "EEEBE2"), ["CompactShelving/AccentFolder"] = ("paper", "D9C08A"), ["CompactShelving/AccentTape"] = ("fabric", "B5474A"),
            ["ArchiveShelf/Body"] = ("powdercoat", "8F9398"), ["ArchiveShelf/AccentFoot"] = ("plastic_rough", "2F3033"), ["ArchiveShelf/AccentBox"] = ("cardboard", "A88158"),
            ["ArchiveShelf/AccentBoxDark"] = ("cardboard", "85613F"), ["ArchiveShelf/AccentBoxWhite"] = ("carton", "E0DDD3"), ["ArchiveShelf/AccentHole"] = ("plastic_rough", "2B2622"),
            ["ArchiveShelf/AccentLabel"] = ("paper", "EEEBE2"), ["ArchiveShelf/AccentFolder"] = ("paper", "D9C08A"), ["ArchiveShelf/AccentTape"] = ("fabric", "B5474A"),
            // the dental clinic (hospital_dental_chair/cabinets/reception.py)
            ["DentalChair/Body"] = ("gloss", "F2F3F1"), ["DentalChair/AccentUpholstery"] = ("leather", "5FB8AC"), ["DentalChair/AccentBase"] = ("steel", "B8BCBE"),
            ["DentalChair/AccentSteel"] = ("steel", "C4C8CA"), ["DentalChair/AccentJoint"] = ("plastic", "B9BEC2"), ["DentalChair/AccentCeramic"] = ("ceramic", "F4F4F0"),
            ["DentalChair/AccentGlass"] = ("gloss", "E6ECEE"), ["DentalChair/AccentHose"] = ("rubber", "3A3D40"), ["DentalChair/AccentHolder"] = ("plastic_rough", "5A6066"),
            ["DentalChair/AccentRubber"] = ("rubber", "2A2A2D"),
            ["OperatorStool/AccentUpholstery"] = ("leather", "5FB8AC"), ["OperatorStool/Body"] = ("plastic", "303236"), ["OperatorStool/AccentBase"] = ("steel", "C8CCCE"),
            ["OperatorStool/AccentCastor"] = ("plastic_rough", "2A2A2D"), ["OperatorStool/AccentSteel"] = ("steel", "C4C8CA"), ["OperatorStool/AccentShroud"] = ("plastic", "232427"),
            ["XrayArm/Body"] = ("gloss", "F0F1EF"), ["XrayArm/AccentJoint"] = ("plastic", "B9BEC2"), ["XrayArm/AccentHead"] = ("gloss", "E8E4D8"),
            ["XrayArm/AccentCone"] = ("plastic", "DCDDD8"), ["XrayArm/AccentRubber"] = ("rubber", "2A2A2D"), ["XrayArm/AccentScreen"] = ("gloss", "1B1D20"),
            ["DentalCounter/Body"] = ("laminate", "E4E5E1"), ["DentalCounter/BodyD"] = ("laminate", "6C8CA6"), ["DentalCounter/TrimTop"] = ("plastic", "A9AEB1"), ["DentalCounter/AccentKick"] = ("plastic_rough", "C9CDD0"),
            ["DentalCounter/AccentHandle"] = ("steel", "B6BABC"), ["DentalCounter/AccentSink"] = ("steel", "B9BDBF"), ["DentalCounter/TrimTap"] = ("steel", "D4D7D9"),
            ["DentalCounter/AccentPanel"] = ("gloss", "CFE5DF"), ["DentalCounter/AccentFrame"] = ("steel", "C2C6C8"), ["DentalCounter/BodyDoor10"] = ("steel", "C2C6C8"), ["DentalCounter/BodyDoor11"] = ("steel", "C2C6C8"), // (the glazed wall doors: their frames)
            ["DentalCounter/AccentGlass"] = ("gloss", "E6ECEC"),
            ["DentalCounter/AccentBox"] = ("carton", "E8E4DA"), ["DentalCounter/AccentAutoclave"] = ("plastic", "F0F1F0"), ["DentalCounter/AccentAutoclaveFace"] = ("plastic", "D9DDE0"),
            ["DentalCounter/AccentSteel"] = ("steel", "BFC3C5"), ["DentalCounter/AccentDisplay"] = ("ceramic", "1B1D20"), ["DentalCounter/AccentFoot"] = ("rubber", "2A2A2D"),
            ["DentalCounter/AccentRack"] = ("steel", "B6BABC"), ["DentalCounter/AccentGloves"] = ("carton", "4F86C6"), ["DentalCounter/AccentGlovesViolet"] = ("carton", "8A6FB8"),
            ["DentalCounter/AccentGlovesWhite"] = ("carton", "E9EAEA"), ["DentalCounter/AccentGlove"] = ("rubber", "7FA6D9"), ["DentalCounter/AccentDispenser"] = ("plastic", "ECEDEC"),
            ["DentalCounter/AccentPaper"] = ("paper", "EEEBE2"),
            ["DentalCart/Body"] = ("plastic", "F2F3F3"), ["DentalCart/AccentFront"] = ("gloss", "DDE2E5"), ["DentalCart/BodyDrawer"] = ("gloss", "6C8CA6"), ["DentalCart/TrimTop"] = ("plastic", "F4F4F1"),
            ["DentalCart/AccentBase"] = ("plastic_rough", "4A4E53"), ["DentalCart/AccentCastor"] = ("rubber", "2A2A2D"), ["DentalCart/AccentHandle"] = ("steel", "B6BABC"),
            ["DentalCart/AccentRail"] = ("steel", "C4C8CA"), ["DentalCart/AccentTray"] = ("steel", "C9CDCF"), ["DentalCart/AccentInstrument"] = ("steel", "D2D5D7"),
            ["DentalCart/AccentCotton"] = ("fabric", "F3F1EA"), ["DentalCart/AccentBurBlock"] = ("steel", "3F7FC0"), ["DentalCart/AccentBur"] = ("steel", "D6D9DB"),
            ["DentalPartition/Body"] = ("laminate", "B7C4CE"), ["DentalPartition/AccentFrame"] = ("steel", "C2C6C8"), ["DentalPartition/AccentGlass"] = ("gloss", "E6ECEC"),
            ["DentalPartition/AccentKick"] = ("powdercoat", "4A4E53"),
            // (the aquarium's glass and water: see-through, AssetBuilder.Rooms.TankGlass)
            ["DentalReception/Body"] = ("wood", "C9A57A"), ["DentalReception/TrimTop"] = ("gloss", "F2F1EC"), ["DentalReception/AccentStrip"] = ("gloss", "7FD1C0"),
            ["DentalReception/AccentKick"] = ("plastic_rough", "303236"), ["DentalReception/AccentLining"] = ("laminate", "EDEDEA"), ["DentalReception/AccentWorktop"] = ("laminate", "D9DADB"),
            ["DentalReception/AccentPedestal"] = ("laminate", "F0F0EE"), ["DentalReception/BodyDrawer"] = ("laminate", "F0F0EE"), ["DentalReception/AccentHandle"] = ("steel", "B6BABC"), ["DentalReception/AccentMonitor"] = ("plastic", "2A2C30"),
            ["DentalReception/AccentPhone"] = ("plastic", "2E3034"), ["DentalReception/AccentBottle"] = ("plastic", "E9EEF0"), ["DentalReception/AccentPump"] = ("plastic", "3A3D42"),
            ["DentalReception/AccentAcrylic"] = ("gloss", "D8E4E6"), ["DentalReception/AccentLeaflet"] = ("paper", "A8DCD2"),
            ["KidsCorner/Body"] = ("wood", "D2B48C"), ["KidsCorner/TrimTop"] = ("laminate", "F2F2EE"), ["KidsCorner/AccentCrate"] = ("wood", "DABF8C"),
            ["KidsCorner/AccentMat"] = ("plastic_rough", "E25B4A"), ["KidsCorner/AccentMatBlue"] = ("plastic_rough", "4A8FD8"), ["KidsCorner/AccentMatGreen"] = ("plastic_rough", "6CBF5A"),
            ["KidsCorner/AccentMatYellow"] = ("plastic_rough", "F2C94C"), ["KidsCorner/AccentPlasticRed"] = ("plastic", "D93A32"), ["KidsCorner/AccentPlasticBlue"] = ("plastic", "2F6FC9"),
            ["KidsCorner/AccentPlasticYellow"] = ("plastic", "F2C230"), ["KidsCorner/AccentPlasticGreen"] = ("plastic", "4DAE4F"),
            ["OralCareDisplay/Body"] = ("laminate", "F2F2F0"), ["OralCareDisplay/AccentBack"] = ("laminate", "CDEBE4"), ["OralCareDisplay/AccentKick"] = ("plastic_rough", "303236"),
            ["OralCareDisplay/AccentLip"] = ("gloss", "DDE8EA"), ["OralCareDisplay/AccentPictogram"] = ("gloss", "4FBFAE"), ["OralCareDisplay/AccentCap"] = ("plastic", "F4F4F4"),
            ["OralCareDisplay/AccentPackRed"] = ("carton", "D8403A"), ["OralCareDisplay/AccentPackBlue"] = ("carton", "2F6DB5"), ["OralCareDisplay/AccentPackWhite"] = ("carton", "ECEEF0"),
            ["OralCareDisplay/AccentPackGreen"] = ("plastic", "5DBE9A"),
            ["Aquarium/Body"] = ("laminate", "3B3E42"), ["Aquarium/AccentKick"] = ("plastic_rough", "202124"), ["Aquarium/AccentGap"] = ("plastic_rough", "141516"),
            ["Aquarium/AccentRim"] = ("plastic", "1E1F21"), ["Aquarium/AccentBackdrop"] = ("plastic", "1C2E4A"), ["Aquarium/AccentGravel"] = ("plastic_rough", "C8B89A"),
            ["Aquarium/AccentRock"] = ("plastic_rough", "7C7A74"), ["Aquarium/AccentWood"] = ("wood", "7A5A3C"), ["Aquarium/AccentPlant"] = ("plastic", "4C8F3A"),
            ["Aquarium/AccentPlantRed"] = ("plastic", "A0453A"), ["Aquarium/AccentFish"] = ("plastic", "E8732A"), ["Aquarium/AccentFishBlue"] = ("plastic", "3A8FD9"),
            ["Aquarium/AccentHood"] = ("plastic", "26282B"), ["Aquarium/AccentLight"] = ("plastic", "F2F4F2"),
            // the eye clinic (hospital_eye_*.py): its screens (the chart's face) keep the prefab's screen material
            ["VisionChart/Body"] = ("plastic", "F2F3F4"), ["VisionChart/AccentLetters"] = ("plastic", "151617"), ["VisionChart/AccentRed"] = ("plastic", "C8262A"),
            ["VisionChart/AccentGreen"] = ("plastic", "2E9E4A"), ["VisionChart/AccentSensor"] = ("gloss", "1B1D20"), ["VisionChart/AccentRemote"] = ("plastic_rough", "3A3D42"),
            ["EyeExamUnit/Body"] = ("plastic", "E6E9EC"), ["EyeExamUnit/AccentUpholstery"] = ("leather", "1F2D4E"), ["EyeExamUnit/AccentBase"] = ("powdercoat", "C3C8CD"),
            ["EyeExamUnit/AccentSteel"] = ("steel", "B6BABC"), ["EyeExamUnit/AccentJoint"] = ("plastic", "3A3D42"), ["EyeExamUnit/AccentInstrument"] = ("plastic", "26282C"),
            ["EyeExamUnit/AccentDial"] = ("plastic_rough", "8A8F95"), ["EyeExamUnit/AccentLens"] = ("gloss", "1B1D20"), ["EyeExamUnit/AccentRubber"] = ("rubber", "2A2A2D"),
            ["EyeExamUnit/TrimTop"] = ("laminate", "F2F2F0"),
            ["EyeInstrumentTable/Body"] = ("powdercoat", "D9DDE0"), ["EyeInstrumentTable/TrimTop"] = ("laminate", "F2F2F0"), ["EyeInstrumentTable/AccentBase"] = ("steel", "A8ADB2"),
            ["EyeInstrumentTable/AccentDevice"] = ("plastic", "D5D9DD"), ["EyeInstrumentTable/AccentInstrument"] = ("plastic", "26282C"), ["EyeInstrumentTable/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["EyeInstrumentTable/AccentLens"] = ("gloss", "1B1D20"), ["EyeInstrumentTable/AccentSteel"] = ("steel", "B6BABC"), ["EyeInstrumentTable/AccentRubber"] = ("rubber", "2A2A2D"),
            ["EyeInstrumentTable/AccentUpholstery"] = ("leather", "1F2D4E"),
            ["FrameDisplayWall/AccentLens"] = ("gloss", "D8E2E6"), ["FrameDisplayWall/AccentFrameBlack"] = ("gloss", "202022"), ["FrameDisplayWall/AccentFrameTortoise"] = ("gloss", "5A3A22"),
            ["FrameDisplayWall/AccentFrameGold"] = ("steel", "C9A65C"), ["FrameDisplayWall/AccentFrameSteel"] = ("steel", "A8ADB2"), ["FrameDisplayWall/AccentFrameRed"] = ("gloss", "9E2A2B"),
            ["FrameDisplayWall/AccentFrameBlue"] = ("gloss", "2B4A86"), ["FrameDisplayWall/AccentFrameClear"] = ("gloss", "C9CDD0"), ["FrameDisplayWall/AccentSteel"] = ("steel", "B8BCBF"),
            ["FrameDisplayWall/AccentBack"] = ("laminate", "EEEEEB"), ["FrameDisplayWall/AccentKick"] = ("powdercoat", "1F2C4A"), ["FrameDisplayWall/Body"] = ("wood", "D9C6A5"),
            ["FrameDisplayWall/TrimTop"] = ("wood", "DCC9A8"), ["FrameDisplayWall/AccentPanel"] = ("laminate", "F0F0EE"), ["FrameDisplayWall/AccentGap"] = ("plastic_rough", "2A2C30"),
            ["FrameDisplayWall/AccentLight"] = ("plastic", "F4F6F8"),
            ["FrameDisplayTower/AccentLens"] = ("gloss", "D8E2E6"), ["FrameDisplayTower/AccentFrameBlack"] = ("gloss", "202022"), ["FrameDisplayTower/AccentFrameTortoise"] = ("gloss", "5A3A22"),
            ["FrameDisplayTower/AccentFrameGold"] = ("steel", "C9A65C"), ["FrameDisplayTower/AccentFrameSteel"] = ("steel", "A8ADB2"), ["FrameDisplayTower/AccentFrameRed"] = ("gloss", "9E2A2B"),
            ["FrameDisplayTower/AccentFrameBlue"] = ("gloss", "2B4A86"), ["FrameDisplayTower/AccentFrameClear"] = ("gloss", "C9CDD0"), ["FrameDisplayTower/AccentSteel"] = ("steel", "B8BCBF"),
            ["FrameDisplayTower/AccentBack"] = ("laminate", "EEEEEB"), ["FrameDisplayTower/AccentKick"] = ("powdercoat", "1F2C4A"), ["FrameDisplayTower/Body"] = ("wood", "D9C6A5"),
            ["FrameDisplayTower/AccentMirror"] = ("steel", "D0D6D9"),
            ["OpticalReception/AccentMirror"] = ("gloss", "BFC6CC"), ["OpticalReception/AccentMirrorFrame"] = ("powdercoat", "26272A"), ["OpticalReception/AccentSteel"] = ("steel", "A9ADB0"),
            ["OpticalReception/AccentVelvet"] = ("fabric", "1E2846"), ["OpticalReception/AccentFrames"] = ("gloss", "1C1C1E"), ["OpticalReception/AccentFramesTortoise"] = ("gloss", "6B4428"),
            ["OpticalReception/AccentFramesMetal"] = ("steel", "C9A85C"), ["OpticalReception/AccentLens"] = ("gloss", "D8E0E4"), ["OpticalReception/Body"] = ("wood", "D9C7A6"),
            ["OpticalReception/TrimTop"] = ("laminate", "EEEEEA"), ["OpticalReception/AccentWorktop"] = ("laminate", "D3D6D8"), ["OpticalReception/AccentCarcass"] = ("laminate", "E6E8E8"), ["OpticalReception/BodyDrawer"] = ("laminate", "E6E8E8"),
            ["OpticalReception/AccentPlinth"] = ("powdercoat", "1F2A44"), ["OpticalReception/AccentHandle"] = ("steel", "B6BABC"), ["OpticalReception/AccentMonitor"] = ("plastic", "2A2B2E"),
            ["OpticalReception/Eye"] = ("gloss", "1B1D20"), ["OpticalReception/AccentTerminal"] = ("plastic_rough", "333539"),
            ["FittingTable/AccentMirror"] = ("gloss", "BFC6CC"), ["FittingTable/AccentMirrorFrame"] = ("powdercoat", "26272A"), ["FittingTable/AccentSteel"] = ("steel", "A9ADB0"),
            // the dental and eye clinics' own rooms (hospital_dental_lab, _dental_imaging, _eye_lab, _eye_diagnostics, _day_surgery.py)
            // the technicians' labs (2026-12-22, chosen from six schemes of one lab path traced): white casework on pale walls read as one flat
            // mass — off-white carcasses, pigeon-blue fronts (a front is its own part: BodyDrawer, BodyDoor; its tray is the same mesh), bench tops of wood in beech's colour (the oak scan), grey tops where it is wet
            // The same through the hospital (2026-12-23, from pictures of every room type of a general and a dental hospital: only
            // fitted casework was white on white — equipment, beds and steel furniture already differ, and medical equipment is
            // white in life): the clinical lab's benches (ClinicBench, LabIsland: blue fronts, a dark grey resin top — traced, the top
            // alone already gives the bench a shape), the dental cart's drawers and the surgeries' partition (a tint of the fronts),
            // the pharmacy counter's drawers, the washstand's doors. Left as they are on purpose: the intensive care's counter
            // (pale grey, the user's choice of 2026-12-10), the eye rooms' own white furniture (their walls are dark slate; their washstand is the common one).
            ["DentalLabBench/Body"] = ("laminate", "E4E5E1"), ["DentalLabBench/BodyDrawer"] = ("laminate", "6C8CA6"), ["DentalLabBench/TrimTop"] = ("oak", "C9AB7C"), ["DentalLabBench/AccentKick"] = ("plastic_rough", "303236"), ["DentalLabBench/AccentHandle"] = ("steel", "B6BABC"), ["DentalLabBench/AccentGrate"] = ("plastic_rough", "2A2C30"), ["DentalLabBench/AccentSteel"] = ("steel", "B6BABC"),
            ["DentalLabBench/AccentJoint"] = ("plastic", "2A2C30"), ["DentalLabBench/AccentGlass"] = ("gloss", "DCE6E8"), ["DentalLabBench/AccentLamp"] = ("plastic", "F2F2EE"), ["DentalLabBench/AccentDisplay"] = ("plastic", "2A2C30"), ["DentalLabBench/AccentDevice"] = ("plastic", "F2F2EE"), ["DentalLabBench/AccentKnob"] = ("rubber", "2A2C30"),
            ["DentalLabBench/AccentCable"] = ("rubber", "3A3C40"), ["DentalLabBench/AccentTray"] = ("plastic", "C8CCCE"), ["DentalLabBench/AccentPlaster"] = ("plastic_rough", "EFE6C8"), ["DentalLabBench/AccentJar"] = ("plastic", "F2F2EE"), ["DentalLabBench/AccentLid"] = ("plastic", "4A9C94"),
            ["PlasterUnit/Body"] = ("laminate", "E4E5E1"), ["PlasterUnit/BodyD"] = ("laminate", "6C8CA6"), ["PlasterUnit/TrimTop"] = ("laminate", "A9AEB1"), ["PlasterUnit/AccentKick"] = ("plastic_rough", "303236"), ["PlasterUnit/AccentHandle"] = ("steel", "B6BABC"), ["PlasterUnit/AccentSink"] = ("steel", "B6BABC"), ["PlasterUnit/TrimTap"] = ("steel", "C4C8CA"),
            ["PlasterUnit/AccentMachine"] = ("plastic", "8C9094"), ["PlasterUnit/AccentWheel"] = ("plastic_rough", "4A4C50"), ["PlasterUnit/AccentSteel"] = ("steel", "B6BABC"), ["PlasterUnit/AccentGlass"] = ("gloss", "DCE6E8"), ["PlasterUnit/AccentKnob"] = ("rubber", "2A2C30"), ["PlasterUnit/AccentCable"] = ("rubber", "3A3C40"),
            ["PlasterUnit/AccentVibrator"] = ("plastic", "F2F2EE"), ["PlasterUnit/AccentRubber"] = ("rubber", "2A2C30"), ["PlasterUnit/AccentBowl"] = ("rubber", "4FA89A"), ["PlasterUnit/AccentSack"] = ("paper", "D8CBA8"), ["PlasterUnit/AccentTub"] = ("plastic", "EDEDEA"), ["PlasterUnit/AccentLid"] = ("plastic", "3D6FA8"),
            ["MillingUnit/Body"] = ("plastic", "C9CDCF"), ["MillingUnit/AccentKick"] = ("plastic_rough", "303236"), ["MillingUnit/AccentSeam"] = ("plastic_rough", "2A2C30"), ["MillingUnit/AccentBezel"] = ("plastic", "8E9398"), ["MillingUnit/AccentGlass"] = ("ceramic", "1B1D20"), ["MillingUnit/AccentScreen"] = ("gloss", "1B1D20"),
            ["MillingUnit/AccentButton"] = ("plastic", "2A2C30"),
            ["PanoramicXray/Body"] = ("plastic", "EDEDEA"), ["PanoramicXray/AccentBase"] = ("plastic_rough", "C8CCCE"), ["PanoramicXray/AccentJoint"] = ("plastic", "C8CCCE"), ["PanoramicXray/AccentHead"] = ("plastic", "2A2C30"), ["PanoramicXray/AccentSensor"] = ("plastic", "5A5E62"), ["PanoramicXray/AccentScreen"] = ("gloss", "1B1D20"),
            ["PanoramicXray/AccentMirror"] = ("gloss", "A8AEB2"), ["PanoramicXray/AccentSteel"] = ("steel", "B6BABC"), ["PanoramicXray/AccentRubber"] = ("rubber", "2A2A2D"),
            ["CbctScanner/Body"] = ("plastic", "EDEDEA"), ["CbctScanner/AccentBase"] = ("plastic_rough", "C8CCCE"), ["CbctScanner/AccentJoint"] = ("plastic", "C8CCCE"), ["CbctScanner/AccentHead"] = ("plastic", "2A2C30"), ["CbctScanner/AccentSensor"] = ("plastic", "5A5E62"), ["CbctScanner/AccentScreen"] = ("gloss", "1B1D20"),
            ["CbctScanner/AccentUpholstery"] = ("leather", "3E8C86"), ["CbctScanner/AccentSteel"] = ("steel", "B6BABC"), ["CbctScanner/AccentRubber"] = ("rubber", "2A2A2D"),
            ["GlazingBench/Body"] = ("laminate", "E4E5E1"), ["GlazingBench/BodyD"] = ("laminate", "6C8CA6"), ["GlazingBench/TrimTop"] = ("oak", "C9AB7C"), ["GlazingBench/AccentKick"] = ("plastic_rough", "303236"), ["GlazingBench/AccentHandle"] = ("steel", "B6BABC"), ["GlazingBench/AccentDevice"] = ("plastic", "EDEDEA"), ["GlazingBench/AccentDeviceGrey"] = ("plastic", "C8CCCE"),
            ["GlazingBench/AccentBlack"] = ("plastic", "2A2C30"), ["GlazingBench/AccentScreen"] = ("ceramic", "1B1D20"), ["GlazingBench/AccentHeater"] = ("plastic", "F2F2EE"), ["GlazingBench/AccentGrille"] = ("powdercoat", "2A2C30"), ["GlazingBench/AccentTrayBlue"] = ("plastic", "2F5FA8"), ["GlazingBench/AccentTrayRed"] = ("plastic", "B8363A"),
            ["GlazingBench/AccentTrayGrey"] = ("plastic", "9A9EA2"), ["GlazingBench/AccentLabel"] = ("paper", "F2F0E8"), ["GlazingBench/AccentLens"] = ("gloss", "D8E4E8"), ["GlazingBench/AccentFrameBlack"] = ("gloss", "26262A"), ["GlazingBench/AccentFrameTortoise"] = ("gloss", "6E4A2E"), ["GlazingBench/AccentToolTray"] = ("plastic_rough", "7C8086"),
            ["GlazingBench/AccentGripRed"] = ("rubber", "B8363A"), ["GlazingBench/AccentGripBlue"] = ("rubber", "2F5FA8"), ["GlazingBench/AccentSteel"] = ("steel", "B6BABC"),
            ["LensEdger/Body"] = ("laminate", "E4E5E1"), ["LensEdger/BodyD"] = ("laminate", "6C8CA6"), ["LensEdger/TrimTop"] = ("laminate", "A9AEB1"), ["LensEdger/AccentKick"] = ("plastic_rough", "303236"), ["LensEdger/AccentHandle"] = ("steel", "B6BABC"), ["LensEdger/AccentMachine"] = ("plastic", "C8CCCE"), ["LensEdger/AccentLid"] = ("plastic", "EDEDEA"),
            ["LensEdger/AccentGlass"] = ("ceramic", "1B1D20"), ["LensEdger/AccentBlack"] = ("plastic", "2A2C30"), ["LensEdger/AccentScreen"] = ("ceramic", "1B1D20"), ["LensEdger/AccentHose"] = ("rubber", "8A8E92"), ["LensEdger/AccentHoseDrain"] = ("rubber", "2A2A2D"), ["LensEdger/AccentRubber"] = ("rubber", "2A2A2D"),
            ["LensTrayRack/Body"] = ("powdercoat", "EEEEEA"), ["LensTrayRack/AccentKick"] = ("powdercoat", "303236"), ["LensTrayRack/AccentRunner"] = ("steel", "B6BABC"), ["LensTrayRack/AccentTrayBlue"] = ("plastic", "2F5FA8"), ["LensTrayRack/AccentTrayRed"] = ("plastic", "B8363A"), ["LensTrayRack/AccentTrayGrey"] = ("plastic", "9A9EA2"),
            ["LensTrayRack/AccentTrayYellow"] = ("plastic", "D8B030"), ["LensTrayRack/AccentLabel"] = ("paper", "F2F0E8"), ["LensTrayRack/AccentLens"] = ("gloss", "D8E4E8"), ["LensTrayRack/AccentFrameBlack"] = ("gloss", "26262A"), ["LensTrayRack/AccentFrameTortoise"] = ("gloss", "6E4A2E"), ["LensTrayRack/AccentEnvelope"] = ("paper", "F4F2EC"),
            ["OctTable/Body"] = ("plastic", "EFEFEB"), ["OctTable/TrimTop"] = ("laminate", "F2F2EE"), ["OctTable/AccentBase"] = ("powdercoat", "C8CCCE"), ["OctTable/AccentDevice"] = ("plastic", "C8CCCE"), ["OctTable/AccentInstrument"] = ("plastic", "2A2C30"), ["OctTable/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["OctTable/AccentLens"] = ("gloss", "1B1D20"), ["OctTable/AccentScreen"] = ("gloss", "16181B"), ["OctTable/AccentSteel"] = ("steel", "B6BABC"), ["OctTable/AccentRubber"] = ("rubber", "2A2A2D"), ["OctTable/AccentCamera"] = ("plastic_rough", "232528"), ["OctTable/AccentDial"] = ("plastic", "C8CCCE"),
            ["FundusTable/Body"] = ("plastic", "EFEFEB"), ["FundusTable/TrimTop"] = ("laminate", "F2F2EE"), ["FundusTable/AccentBase"] = ("powdercoat", "C8CCCE"), ["FundusTable/AccentDevice"] = ("plastic", "C8CCCE"), ["FundusTable/AccentInstrument"] = ("plastic", "2A2C30"), ["FundusTable/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["FundusTable/AccentLens"] = ("gloss", "1B1D20"), ["FundusTable/AccentScreen"] = ("gloss", "16181B"), ["FundusTable/AccentSteel"] = ("steel", "B6BABC"), ["FundusTable/AccentRubber"] = ("rubber", "2A2A2D"), ["FundusTable/AccentHousing"] = ("plastic", "44474D"), ["FundusTable/AccentCamera"] = ("plastic_rough", "232528"),
            ["FundusTable/AccentDial"] = ("plastic", "C8CCCE"),
            ["VisualFieldAnalyzer/Body"] = ("plastic", "EFEFEB"), ["VisualFieldAnalyzer/TrimTop"] = ("laminate", "F2F2EE"), ["VisualFieldAnalyzer/AccentBase"] = ("powdercoat", "C8CCCE"), ["VisualFieldAnalyzer/AccentDevice"] = ("plastic", "C8CCCE"), ["VisualFieldAnalyzer/AccentInstrument"] = ("plastic", "2A2C30"), ["VisualFieldAnalyzer/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["VisualFieldAnalyzer/AccentLens"] = ("gloss", "1B1D20"), ["VisualFieldAnalyzer/AccentScreen"] = ("gloss", "16181B"), ["VisualFieldAnalyzer/AccentSteel"] = ("steel", "B6BABC"), ["VisualFieldAnalyzer/AccentRubber"] = ("rubber", "2A2A2D"), ["VisualFieldAnalyzer/AccentCamera"] = ("plastic_rough", "232528"), ["VisualFieldAnalyzer/AccentDial"] = ("plastic", "C8CCCE"),
            ["OphthalmicMicroscope/Body"] = ("plastic", "EDEDEA"), ["OphthalmicMicroscope/AccentBase"] = ("plastic_rough", "2A2C30"), ["OphthalmicMicroscope/AccentJoint"] = ("plastic", "C8CCCE"), ["OphthalmicMicroscope/AccentOptics"] = ("plastic", "2A2C30"), ["OphthalmicMicroscope/AccentLens"] = ("ceramic", "1B1D20"), ["OphthalmicMicroscope/AccentRubber"] = ("rubber", "2A2A2D"),
            ["OphthalmicMicroscope/AccentCastor"] = ("rubber", "303236"), ["OphthalmicMicroscope/AccentScreen"] = ("ceramic", "1B1D20"), ["OphthalmicMicroscope/AccentSteel"] = ("steel", "B6BABC"), ["OphthalmicMicroscope/AccentCable"] = ("plastic_rough", "8A8F94"),
            ["PhacoMachine/Body"] = ("plastic", "EDEDEA"), ["PhacoMachine/AccentBase"] = ("plastic", "C8CCCE"), ["PhacoMachine/AccentPanel"] = ("plastic", "2A2C30"), ["PhacoMachine/AccentCassette"] = ("plastic_rough", "D6DADC"), ["PhacoMachine/AccentScreen"] = ("ceramic", "1B1D20"), ["PhacoMachine/AccentJoint"] = ("plastic", "C8CCCE"),
            ["PhacoMachine/AccentSteel"] = ("steel", "B6BABC"), ["PhacoMachine/AccentBottle"] = ("gloss", "E4EAEC"), ["PhacoMachine/AccentLine"] = ("gloss", "D8DEE0"), ["PhacoMachine/AccentCastor"] = ("rubber", "303236"), ["PhacoMachine/AccentRubber"] = ("plastic_rough", "2A2C30"), ["PhacoMachine/AccentCable"] = ("rubber", "3A3C40"),
            ["RecoveryRecliner/Body"] = ("plastic", "EDEDEA"), ["RecoveryRecliner/AccentUpholstery"] = ("leather", "3F8C82"), ["RecoveryRecliner/AccentSteel"] = ("steel", "B6BABC"), ["RecoveryRecliner/AccentJoint"] = ("plastic", "C8CCCE"), ["RecoveryRecliner/AccentCastor"] = ("rubber", "303236"), ["RecoveryRecliner/AccentTray"] = ("plastic", "F2F2EE"),
            // a general hospital's specialists (hospital_doctors_a/b/c.py); the ENT unit's and the scale's displays and the lamps are painted, not lights; the ECG's and the ultrasound's screens are screens (ScreenLooks.Shows)
            ["EcgCart/Body"] = ("plastic_satin", "E6E9EC"), ["EcgCart/TrimColumn"] = ("aluminium", "B8BCC0"), ["EcgCart/TrimSteel"] = ("steel", "B6BABC"), ["EcgCart/AccentBase"] = ("powdercoat", "C3C8CD"), ["EcgCart/AccentRubber"] = ("rubber", "2A2A2D"), ["EcgCart/AccentHub"] = ("plastic_rough", "8A8F95"), ["EcgCart/AccentPlastic"] = ("plastic_rough", "3A3D42"), ["EcgCart/AccentPanel"] = ("plastic_satin", "4A4F56"), ["EcgCart/AccentKeys"] = ("plastic", "D9DDE0"), ["EcgCart/AccentBlack"] = ("plastic", "26282C"), ["EcgCart/AccentPaper"] = ("paper", "EAD6D2"), ["EcgCart/AccentTrace"] = ("paper", "26282C"), ["EcgCart/AccentCable"] = ("rubber", "4A4D52"), ["EcgCart/AccentRed"] = ("plastic", "B8322A"), ["EcgCart/AccentYellow"] = ("plastic", "D8AE28"), ["EcgCart/AccentGreen"] = ("plastic", "3F9A4A"),
            ["UltrasoundMachine/Body"] = ("plastic_satin", "E6E9EC"), ["UltrasoundMachine/AccentBase"] = ("plastic_satin", "C3C8CD"), ["UltrasoundMachine/AccentRubber"] = ("rubber", "2A2A2D"), ["UltrasoundMachine/AccentHub"] = ("plastic_rough", "8A8F95"), ["UltrasoundMachine/AccentPlastic"] = ("plastic_rough", "3A3D42"), ["UltrasoundMachine/AccentBlack"] = ("plastic", "26282C"), ["UltrasoundMachine/AccentPanel"] = ("plastic_satin", "4A4F56"), ["UltrasoundMachine/AccentKeys"] = ("plastic", "D9DDE0"), ["UltrasoundMachine/AccentBlue"] = ("plastic_gloss", "3F7E9C"), ["UltrasoundMachine/AccentPaper"] = ("paper", "EAD6D2"), ["UltrasoundMachine/TrimSteel"] = ("steel", "B6BABC"),
            ["MagnifierLamp/Body"] = ("powdercoat_gloss", "E6E9EC"), ["MagnifierLamp/AccentBase"] = ("powdercoat", "C3C8CD"), ["MagnifierLamp/TrimSteel"] = ("chrome", "B6BABC"), ["MagnifierLamp/AccentRubber"] = ("rubber", "2A2A2D"), ["MagnifierLamp/AccentHub"] = ("plastic_rough", "8A8F95"), ["MagnifierLamp/AccentPlastic"] = ("plastic_rough", "3A3D42"), ["MagnifierLamp/AccentLens"] = ("gloss", "9FB4BC"), ["MagnifierLamp/EyeRing"] = ("plastic", "E8EAE4"),
            ["EntChair/Body"] = ("powdercoat_gloss", "E9EBE8"), ["EntChair/AccentUpholstery"] = ("leatherette", "3F6A5A"), ["EntChair/AccentSteel"] = ("chrome", "C8CCCE"), ["EntChair/AccentRubber"] = ("rubber", "2A2A2D"),
            ["EntUnit/Body"] = ("powdercoat_gloss", "ECEEEC"), ["EntUnit/TrimTop"] = ("steel_matt", "C4C8CA"), ["EntUnit/AccentKick"] = ("plastic_rough", "303236"), ["EntUnit/AccentLouvre"] = ("powdercoat_matt", "3A3D42"), ["EntUnit/AccentSteel"] = ("steel_polished", "C8CCCE"), ["EntUnit/AccentHolder"] = ("plastic_rough", "4A5057"), ["EntUnit/AccentHandpiece"] = ("plastic_satin", "D5DADB"), ["EntUnit/AccentHose"] = ("rubber", "4B6E86"), ["EntUnit/AccentGlass"] = ("plastic_gloss", "C9D8DA"), ["EntUnit/AccentAmber"] = ("plastic_gloss", "8A5428"), ["EntUnit/AccentDial"] = ("plastic_satin", "F0EFE8"), ["EntUnit/AccentMark"] = ("plastic", "222428"), ["EntUnit/AccentJoint"] = ("plastic", "5A6066"), ["EntUnit/EyeScreen"] = ("plastic_gloss", "1E3A40"), ["EntUnit/EyeLamp"] = ("plastic_gloss", "E6DEC8"),
            ["BabyScale/Body"] = ("powdercoat_gloss", "E8EAE8"), ["BabyScale/AccentPad"] = ("leatherette", "D2B46C"), ["BabyScale/TrimDeck"] = ("laminate", "EDEBE4"), ["BabyScale/AccentScaleBase"] = ("plastic_satin", "B9C2C8"), ["BabyScale/AccentScale"] = ("plastic_gloss", "EDEEEC"), ["BabyScale/EyeDisplay"] = ("plastic_gloss", "27454A"), ["BabyScale/AccentRule"] = ("plastic_satin", "D9C48C"), ["BabyScale/AccentMark"] = ("plastic", "222428"), ["BabyScale/AccentStop"] = ("plastic_satin", "4E7FA0"), ["BabyScale/AccentRubber"] = ("rubber", "3A3D40"), ["BabyScale/AccentClothBlue"] = ("cloth", "9CC0D6"), ["BabyScale/AccentCloth"] = ("cloth", "ECE9E0"),
            ["AnatomySkeleton/Body"] = ("plastic_rough", "DDD2B8"), ["AnatomySkeleton/TrimCartilage"] = ("plastic_rough", "D3CFBF"), ["AnatomySkeleton/TrimTeeth"] = ("plastic_satin", "E6E0D0"), ["AnatomySkeleton/AccentPole"] = ("chrome", "C8CACC"), ["AnatomySkeleton/AccentHook"] = ("chrome", "C8CACC"), ["AnatomySkeleton/AccentBase"] = ("steel_polished", "C8CACC"), ["AnatomySkeleton/AccentCastor"] = ("rubber", "2A2A2D"),
            ["PlasterTrolley/Body"] = ("steel_matt", "C0C2C4"), ["PlasterTrolley/AccentFrame"] = ("steel_polished", "C8CACC"), ["PlasterTrolley/AccentBasin"] = ("steel_polished", "C8CACC"), ["PlasterTrolley/AccentRack"] = ("steel_polished", "C8CACC"), ["PlasterTrolley/AccentCastor"] = ("rubber", "3A3B3E"), ["PlasterTrolley/AccentBrake"] = ("plastic_satin", "B23A30"), ["PlasterTrolley/AccentGrip"] = ("rubber", "2A2A2D"), ["PlasterTrolley/TrimPlaster"] = ("ceramic_matt", "E4E1D8"), ["PlasterTrolley/TrimBandage"] = ("cloth", "E9E6DC"), ["PlasterTrolley/TrimCore"] = ("plastic", "5F8FB0"), ["PlasterTrolley/AccentCutterGrip"] = ("plastic_rough", "4C5A66"), ["PlasterTrolley/AccentCutter"] = ("plastic_satin", "D9DAD6"), ["PlasterTrolley/AccentBlade"] = ("steel_polished", "C8CACC"), ["PlasterTrolley/AccentCable"] = ("rubber", "2A2A2D"), ["PlasterTrolley/AccentSplint"] = ("aluminium", "C8CACC"), ["PlasterTrolley/TrimSplintPad"] = ("felt", "4F7FA8"),
            ["WallBars/Body"] = ("oak", "B98F5E"), ["WallBars/TrimRung"] = ("oak", "CBA475"), ["WallBars/AccentBracket"] = ("galvanized", "B6BABC"), ["WallBars/AccentScrew"] = ("steel", "B6BABC"), ["WallBars/AccentMat"] = ("rubber", "2F5F94"),
            ["FittingTable/AccentVelvet"] = ("fabric", "1E2846"), ["FittingTable/AccentFrames"] = ("gloss", "1C1C1E"), ["FittingTable/AccentFramesTortoise"] = ("gloss", "6B4428"),
            ["FittingTable/AccentFramesMetal"] = ("steel", "C9A85C"), ["FittingTable/AccentLens"] = ("gloss", "D8E0E4"), ["FittingTable/Body"] = ("wood", "D9C7A6"),
            ["FittingTable/AccentUpholstery"] = ("fabric", "1F2A4A"), ["FittingTable/AccentGlide"] = ("rubber", "2A2A2D"), ["FittingTable/AccentHeater"] = ("plastic", "E4E6E6"),
            ["FittingTable/AccentGrille"] = ("plastic_rough", "232427"),
            ["TrialLensCabinet/Body"] = ("laminate", "EEF0F1"), ["TrialLensCabinet/TrimTop"] = ("laminate", "D9DDE0"), ["TrialLensCabinet/AccentKick"] = ("plastic_rough", "303236"),
            ["TrialLensCabinet/AccentHandle"] = ("steel", "B6BABC"), ["TrialLensCabinet/AccentCase"] = ("steel", "BFC3C7"), ["TrialLensCabinet/AccentVelvet"] = ("fabric", "1F2A4A"),
            ["TrialLensCabinet/AccentRim"] = ("steel", "C2C5C8"), ["TrialLensCabinet/AccentRimRed"] = ("powdercoat", "B0282C"), ["TrialLensCabinet/AccentRimBlack"] = ("powdercoat", "232325"),
            ["TrialLensCabinet/AccentLens"] = ("gloss", "1B1D20"), ["TrialLensCabinet/AccentStrap"] = ("fabric", "141A2E"), ["TrialLensCabinet/AccentTrialFrame"] = ("plastic", "1E1F21"),
            ["KickStool/Body"] = ("plastic", "8A96A3"), ["KickStool/AccentBumper"] = ("rubber", "2A2A2D"), ["KickStool/AccentTread"] = ("rubber", "2E2F31"),
            // the intensive care's bed-side equipment (hospital_icu.py)
            ["IcuBed/Body"] = ("powdercoat", "D8DAD8"), ["IcuBed/AccentBase"] = ("plastic_rough", "9EA3A8"), ["IcuBed/AccentLift"] = ("steel", "A8ACAF"), ["IcuBed/AccentCastor"] = ("rubber", "2E3034"), ["IcuBed/AccentCap"] = ("plastic", "3C6EA8"), ["IcuBed/AccentBoard"] = ("plastic", "E6E7E3"), ["IcuBed/AccentRail"] = ("plastic", "E2E4E1"), ["IcuBed/AccentStripe"] = ("plastic", "2F64A8"), ["IcuBed/AccentBumper"] = ("rubber", "4A7FB8"), ["IcuBed/AccentPanel"] = ("plastic_rough", "3A3D42"), ["IcuBed/AccentMattress"] = ("fabric", "2F6590"), ["IcuBed/AccentSheet"] = ("fabric", "E4E6E4"), ["IcuBed/AccentBlanket"] = ("fabric", "A9BFD0"),
            ["IcuBoom/Body"] = ("powdercoat", "DADCDA"), ["IcuBoom/AccentJoint"] = ("plastic_rough", "8E949A"), ["IcuBoom/AccentMonitor"] = ("plastic", "D2D4D2"), ["IcuBoom/AccentBezel"] = ("plastic_rough", "2A2C30"), ["IcuBoom/AccentOutlet"] = ("plastic", "3E8A55"), ["IcuBoom/AccentSocket"] = ("plastic", "EAEAE6"), ["IcuBoom/TrimHandle"] = ("steel", "B6BABC"), ["IcuBoom/AccentShelf"] = ("plastic", "C8CACA"), ["IcuBoom/AccentCable"] = ("rubber", "2A2A2D"),
            ["Ventilator/Body"] = ("plastic", "E2E3E0"), ["Ventilator/AccentFront"] = ("plastic_rough", "8C9298"), ["Ventilator/AccentBase"] = ("plastic_rough", "3A3D42"), ["Ventilator/AccentCastor"] = ("rubber", "2E3034"), ["Ventilator/TrimPost"] = ("steel", "B6BABC"), ["Ventilator/AccentPort"] = ("plastic_rough", "4A4E54"), ["Ventilator/AccentKnob"] = ("plastic", "5A7FA8"), ["Ventilator/AccentBezel"] = ("plastic_rough", "2A2C30"), ["Ventilator/AccentHose"] = ("plastic", "C9D3DA"), ["Ventilator/TrimHandle"] = ("steel", "B6BABC"), ["Ventilator/AccentHumidifier"] = ("plastic", "B8C8D0"),
            ["InfusionPole/Body"] = ("steel", "B6BABC"), ["InfusionPole/AccentHub"] = ("plastic_rough", "3A3C40"), ["InfusionPole/AccentCastor"] = ("rubber", "2E2F33"), ["InfusionPole/AccentCollar"] = ("plastic_rough", "404348"), ["InfusionPole/AccentRack"] = ("plastic_rough", "4A4E54"), ["InfusionPole/AccentPumpFace"] = ("plastic_rough", "8A9096"), ["InfusionPole/AccentPump"] = ("plastic", "DADCD8"), ["InfusionPole/AccentKeys"] = ("plastic", "2F64A8"), ["InfusionPole/TrimSyringe"] = ("plastic", "E8ECEC"), ["InfusionPole/AccentLine"] = ("plastic", "D8DEE0"), ["InfusionPole/TrimBag"] = ("plastic", "D2DADE"), ["InfusionPole/AccentCable"] = ("rubber", "2A2A2D"),
            ["PatientRecliner/Body"] = ("leather", "7E8388"), ["PatientRecliner/AccentShell"] = ("plastic", "E6E7E4"), ["PatientRecliner/AccentArm"] = ("rubber", "2C2E32"), ["PatientRecliner/AccentFrame"] = ("plastic_rough", "3A3D42"), ["PatientRecliner/AccentCastor"] = ("rubber", "2E3034"), ["PatientRecliner/AccentCap"] = ("plastic", "2F64A8"),
            ["DrugDispenser/AccentScreen"] = ("ceramic", "1B1D20"), ["DrugDispenser/AccentBezel"] = ("plastic", "1E1F22"), ["DrugDispenser/AccentHatch"] = ("plastic", "C9CDD1"),
            ["DrugDispenser/AccentBand"] = ("gloss", "1F6FC4"), ["DrugDispenser/AccentKick"] = ("plastic_rough", "303236"),
            // the pharmacy's furniture (hospital_pharmacy.py): white laminate fronts, wood veneer, grey steel stock shelving; packs of paper board
            ["PharmacyCounter/Body"] = ("laminate", "EDEDEA"), ["PharmacyCounter/BodyDrawer"] = ("laminate", "6C8CA6"), ["PharmacyCounter/TrimTop"] = ("gloss", "F2F2EF"), ["PharmacyCounter/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyCounter/AccentStrip"] = ("plastic", "E8ECEE"), ["PharmacyCounter/AccentHandle"] = ("steel", "B6BABC"), ["PharmacyCounter/AccentPackWhite"] = ("paper", "EEEEEA"),
            ["PharmacyCounter/AccentPackBlue"] = ("paper", "2F5FA8"), ["PharmacyCounter/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyCounter/AccentPackGreen"] = ("paper", "3E9A4A"),
            ["PharmacyCounter/AccentPackYellow"] = ("paper", "E8B82E"), ["PharmacyCounter/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyCounter/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyCounterBow/Body"] = ("laminate", "EDEDEA"), ["PharmacyCounterBow/TrimTop"] = ("stone", "E6DDC6"), ["PharmacyCounterBow/AccentVeneer"] = ("wood", "7A5034"),
            ["PharmacyCounterBow/AccentKick"] = ("steel", "B6BABC"), ["PharmacyCounterBow/AccentHandle"] = ("steel", "B6BABC"), ["PharmacyCounterBow/AccentPackWhite"] = ("paper", "EEEEEA"),
            ["PharmacyCounterBow/AccentPackBlue"] = ("paper", "2F5FA8"), ["PharmacyCounterBow/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyCounterBow/AccentPackGreen"] = ("paper", "3E9A4A"),
            ["PharmacyCounterBow/AccentPackYellow"] = ("paper", "E8B82E"), ["PharmacyCounterBow/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyCounterBow/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyShelf/Body"] = ("laminate", "EDEDEA"), ["PharmacyShelf/AccentBack"] = ("laminate", "E2E2DE"), ["PharmacyShelf/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyShelf/AccentLabel"] = ("plastic", "C4CCD3"), ["PharmacyShelf/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacyShelf/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacyShelf/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyShelf/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacyShelf/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacyShelf/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyShelf/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyShelfWood/Body"] = ("laminate", "EDEDEA"), ["PharmacyShelfWood/AccentBack"] = ("laminate", "E2E2DE"), ["PharmacyShelfWood/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyShelfWood/AccentLabel"] = ("plastic", "C4CCD3"), ["PharmacyShelfWood/AccentVeneer"] = ("wood", "7A5034"), ["PharmacyShelfWood/BodyDoor"] = ("wood", "7A5034"), ["PharmacyShelfWood/TrimTop"] = ("laminate", "E4E0D6"),
            ["PharmacyShelfWood/AccentHandle"] = ("steel", "B6BABC"), ["PharmacyShelfWood/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacyShelfWood/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacyShelfWood/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyShelfWood/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacyShelfWood/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacyShelfWood/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyShelfWood/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyGondola/Body"] = ("laminate", "EDEDEA"), ["PharmacyGondola/AccentBack"] = ("laminate", "E2E2DE"), ["PharmacyGondola/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyGondola/AccentBand"] = ("plastic", "2F6FB8"), ["PharmacyGondola/AccentLabel"] = ("plastic", "C4CCD3"), ["PharmacyGondola/AccentPackWhite"] = ("paper", "EEEEEA"),
            ["PharmacyGondola/AccentPackBlue"] = ("paper", "2F5FA8"), ["PharmacyGondola/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyGondola/AccentPackGreen"] = ("paper", "3E9A4A"),
            ["PharmacyGondola/AccentPackYellow"] = ("paper", "E8B82E"), ["PharmacyGondola/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyGondola/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacySteelShelf/Body"] = ("powdercoat", "8E9399"), ["PharmacySteelShelf/AccentFoot"] = ("rubber", "2A2A2D"), ["PharmacySteelShelf/TrimBrace"] = ("steel", "9EA3A8"),
            ["PharmacySteelShelf/AccentCardboard"] = ("cardboard", "B08A5A"), ["PharmacySteelShelf/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacySteelShelf/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacySteelShelf/AccentPackRed"] = ("paper", "C0282D"), ["PharmacySteelShelf/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacySteelShelf/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacySteelShelf/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacySteelShelf/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyTable/TrimTop"] = ("stone", "E4E2DC"), ["PharmacyTable/Body"] = ("powdercoat", "9A9FA5"), ["PharmacyTable/TrimLeg"] = ("powdercoat", "8E9399"),
            ["PharmacyTable/AccentFoot"] = ("rubber", "2A2A2D"), ["PharmacyTable/AccentKick"] = ("plastic_rough", "303236"), ["PharmacyTable/AccentHandle"] = ("steel", "B6BABC"),
            ["PharmacyTable/AccentCardboard"] = ("cardboard", "B08A5A"), ["PharmacyTable/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacyTable/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacyTable/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyTable/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacyTable/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacyTable/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyTable/AccentTub"] = ("plastic", "F0F0EC"),
            ["AutopsyTableCovered/Body"] = ("steel_matt", "B6BABC"), ["AutopsyTableCovered/TrimPanel"] = ("steel_matt", "A9ADB0"), ["AutopsyTableCovered/AccentHeadrest"] = ("rubber", "2A2A2D"),
            ["AutopsyTableCovered/AccentDrain"] = ("rubber", "1E1F22"), ["AutopsyTableCovered/TrimFaucet"] = ("chrome", "D4D7D9"), ["AutopsyTableCovered/AccentHose"] = ("rubber", "2A2A2D"),
            ["AutopsyTableCovered/AccentGrip"] = ("rubber", "2E2F33"), ["AutopsyTableCovered/TrimPipe"] = ("plastic", "9EA3A8"), ["AutopsyTableCovered/AccentSheet"] = ("cloth", "D8D6D0"),
            ["BodyTrolleySheet/Body"] = ("steel_matt", "B6BABC"), ["BodyTrolleySheet/TrimFrame"] = ("steel_polished", "C8CBCD"), ["BodyTrolleySheet/AccentCastor"] = ("rubber", "3A3C40"),
            ["BodyTrolleySheet/AccentSheet"] = ("cloth", "D8D6D0"),
            ["BodyTrolleyEmpty/Body"] = ("steel_matt", "B6BABC"), ["BodyTrolleyEmpty/TrimFrame"] = ("steel_polished", "C8CBCD"), ["BodyTrolleyEmpty/AccentCastor"] = ("rubber", "3A3C40"),
            ["XrayViewer/Body"] = ("powdercoat", "E6E6E2"), ["XrayViewer/AccentFilm"] = ("plastic_gloss", "2A3540"), ["XrayViewer/TrimRibs"] = ("plastic", "D6DCE0"),
            ["XrayViewer/AccentClip"] = ("plastic", "2E2F33"),
            // the clinical lab (hospital_lab.py): white powder coat, steel, an epoxy worktop; glass as gloss (vials, bottles) or tinted
            // ceramic (a sash, a lid); racks of tubes with coloured caps — what reads from across the room
            ["BloodAnalyser/Body"] = ("powdercoat", "E4E2DC"), ["BloodAnalyser/AccentKick"] = ("plastic_rough", "2E3034"), ["BloodAnalyser/AccentGrip"] = ("plastic_rough", "3A3D42"),
            ["BloodAnalyser/AccentShelf"] = ("plastic", "B8BCC0"), ["BloodAnalyser/AccentRack"] = ("plastic", "7E8A96"), ["BloodAnalyser/AccentTube"] = ("gloss", "7A1F24"),
            ["BloodAnalyser/AccentLid"] = ("ceramic", "3A2F2A"), ["BloodAnalyser/AccentLidHandle"] = ("plastic", "4A4D52"), ["BloodAnalyser/AccentGrille"] = ("plastic_rough", "5A5E64"),
            ["BloodAnalyser/AccentIndicator"] = ("plastic", "3F8F4A"), ["BloodAnalyser/TrimArm"] = ("steel", "B6BABC"), ["BloodAnalyser/AccentScreen"] = ("plastic", "2A2C30"),
            ["BloodAnalyser/AccentCapPurple"] = ("plastic", "7B4FA8"), ["BloodAnalyser/AccentCapRed"] = ("plastic", "C0282D"), ["BloodAnalyser/AccentCapBlue"] = ("plastic", "4D9BD6"), ["BloodAnalyser/AccentCapGreen"] = ("plastic", "3E9A4A"), ["BloodAnalyser/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["ReagentShelf/Body"] = ("powdercoat", "E6E6E2"), ["ReagentShelf/AccentKick"] = ("plastic_rough", "303236"), ["ReagentShelf/AccentHandle"] = ("steel", "B6BABC"),
            ["ReagentShelf/AccentHazard"] = ("plastic", "F2C200"), ["ReagentShelf/TrimLock"] = ("steel", "B6BABC"), ["ReagentShelf/TrimFrame"] = ("steel", "C4C8CA"),
            ["ReagentShelf/AccentBack"] = ("powdercoat", "D4D6D8"), ["ReagentShelf/AccentRack"] = ("plastic", "ECECEA"), ["ReagentShelf/AccentVial"] = ("gloss", "DDE6EA"),
            ["ReagentShelf/AccentAmber"] = ("gloss", "8A4A14"), ["ReagentShelf/AccentGlass"] = ("gloss", "D8E2E6"), ["ReagentShelf/AccentPlastic"] = ("plastic_rough", "F0F0EC"),
            ["ReagentShelf/AccentBox"] = ("plastic_rough", "E8E4DA"),
            ["ReagentShelf/AccentCapPurple"] = ("plastic", "7B4FA8"), ["ReagentShelf/AccentCapRed"] = ("plastic", "C0282D"), ["ReagentShelf/AccentCapBlue"] = ("plastic", "4D9BD6"), ["ReagentShelf/AccentCapGreen"] = ("plastic", "3E9A4A"), ["ReagentShelf/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["LabIsland/Trim"] = ("ceramic", "5A5F64"), ["LabIsland/BodyD"] = ("laminate", "6C8CA6"), ["LabIsland/BodyFront"] = ("laminate", "6C8CA6"), ["LabIsland/AccentFrame"] = ("powdercoat", "C6CACC"), ["LabIsland/AccentFoot"] = ("rubber", "2A2A2D"),
            ["LabIsland/Body"] = ("laminate", "E6E6E2"), ["LabIsland/TrimPull"] = ("steel", "B6BABC"), ["LabIsland/AccentPanel"] = ("powdercoat", "9AA0A4"),
            ["LabIsland/AccentDuct"] = ("powdercoat", "C8CACC"), ["LabIsland/AccentDevice"] = ("plastic", "E0E0DC"), ["LabIsland/AccentDark"] = ("plastic", "3A3D42"),
            ["LabIsland/TrimCock"] = ("steel", "B6BABC"), ["LabIsland/AccentShelf"] = ("powdercoat", "DCDEDD"), ["LabIsland/AccentRack"] = ("plastic", "ECECEA"),
            ["LabIsland/AccentTube"] = ("gloss", "7A1F24"), ["LabIsland/AccentVial"] = ("gloss", "DDE6EA"), ["LabIsland/AccentAmber"] = ("gloss", "8A4A14"),
            ["LabIsland/AccentGlass"] = ("gloss", "D8E2E6"), ["LabIsland/AccentPlastic"] = ("plastic_rough", "F0F0EC"), ["LabIsland/AccentLiquid"] = ("gloss", "2F7FC0"),
            ["LabIsland/AccentBox"] = ("plastic_rough", "E8E4DA"),
            ["LabIsland/AccentCapPurple"] = ("plastic", "7B4FA8"), ["LabIsland/AccentCapRed"] = ("plastic", "C0282D"), ["LabIsland/AccentCapBlue"] = ("plastic", "4D9BD6"), ["LabIsland/AccentCapGreen"] = ("plastic", "3E9A4A"), ["LabIsland/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["BiosafetyCabinet/Body"] = ("powdercoat", "E8E8E4"), ["BiosafetyCabinet/AccentStand"] = ("powdercoat", "4A4D52"), ["BiosafetyCabinet/AccentFoot"] = ("rubber", "2A2A2D"),
            ["BiosafetyCabinet/TrimInterior"] = ("steel", "C4C8CA"), ["BiosafetyCabinet/TrimTray"] = ("steel", "C4C8CA"), ["BiosafetyCabinet/AccentGrille"] = ("steel", "8A8E92"),
            ["BiosafetyCabinet/AccentArmrest"] = ("rubber", "2E3034"), ["BiosafetyCabinet/AccentGlass"] = ("ceramic", "2A3236"), ["BiosafetyCabinet/TrimSash"] = ("steel", "B6BABC"),
            ["BiosafetyCabinet/AccentLamp"] = ("plastic", "F4F4EE"), ["BiosafetyCabinet/AccentPanel"] = ("plastic", "2E3034"), ["BiosafetyCabinet/AccentIndicator"] = ("plastic", "3F8F4A"),
            ["BiosafetyCabinet/TrimCollar"] = ("steel", "B6BABC"), ["BiosafetyCabinet/AccentRack"] = ("plastic", "ECECEA"), ["BiosafetyCabinet/AccentTube"] = ("gloss", "7A1F24"),
            ["BiosafetyCabinet/AccentPlastic"] = ("plastic_rough", "F0F0EC"),
            ["BiosafetyCabinet/AccentCapPurple"] = ("plastic", "7B4FA8"), ["BiosafetyCabinet/AccentCapRed"] = ("plastic", "C0282D"), ["BiosafetyCabinet/AccentCapBlue"] = ("plastic", "4D9BD6"), ["BiosafetyCabinet/AccentCapGreen"] = ("plastic", "3E9A4A"), ["BiosafetyCabinet/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["LabFreezer/Body"] = ("powdercoat", "E8E8E4"), ["LabFreezer/AccentPanel"] = ("plastic", "2E3034"), ["LabFreezer/AccentIndicator"] = ("plastic", "C0282D"),
            ["LabFreezer/TrimLock"] = ("steel", "B6BABC"), ["LabFreezer/AccentKick"] = ("plastic_rough", "303236"), ["LabFreezer/AccentGrille"] = ("plastic_rough", "3A3D42"),
            ["LabFreezer/AccentCastor"] = ("rubber", "2A2A2D"), ["LabFreezer/TrimCastor"] = ("steel", "B6BABC"), ["LabFreezer/TrimHinge"] = ("steel", "B6BABC"),
            ["LabFreezer/TrimPort"] = ("steel", "B6BABC"), ["LabFreezer/TrimShelf"] = ("steel", "C4C8CA"), ["LabFreezer/AccentBox"] = ("plastic_rough", "E8E4DA"),
            ["LabFreezer/AccentHandle"] = ("plastic", "3A3D42"), ["LabFreezer/AccentGasket"] = ("rubber", "1E1E20"),
            ["LabFreezer/AccentCapPurple"] = ("plastic", "7B4FA8"), ["LabFreezer/AccentCapRed"] = ("plastic", "C0282D"), ["LabFreezer/AccentCapBlue"] = ("plastic", "4D9BD6"), ["LabFreezer/AccentCapGreen"] = ("plastic", "3E9A4A"), ["LabFreezer/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["Gurney/AccentPedal"] = ("plastic_rough", "6E747B"), ["Gurney/AccentBellows"] = ("rubber", "34363A"), ["Gurney/AccentMattress"] = ("leatherette", "3F6690"),
            ["Gurney/AccentSheet"] = ("cloth", "C8C8C2"), ["Gurney/AccentGrip"] = ("rubber", "2E2F33"), ["Gurney/TrimRail"] = ("steel_polished", "B6BABC"), ["Gurney/TrimBag"] = ("plastic_gloss", "D2DADE"),
            ["NurseStationDesk/Body"] = ("laminate", "B89A74"), ["NurseStationDesk/AccentBand"] = ("laminate", "4E8C92"), ["NurseStationDesk/AccentKick"] = ("plastic_rough", "3A3C40"),
            ["NurseStationDesk/TrimLedge"] = ("laminate_gloss", "D6D3CB"), ["NurseStationDesk/AccentTop"] = ("laminate", "CFCDC6"), ["NurseStationDesk/BodyDrawer"] = ("laminate", "CFCDC6"), ["NurseStationDesk/AccentPull"] = ("aluminium", "B6BABC"),
            ["NurseStationDesk/AccentMonitor"] = ("plastic_satin", "2E3034"), ["NurseStationDesk/AccentPhone"] = ("plastic", "3A3D42"), ["NurseStationDesk/AccentBinder"] = ("plastic", "3F5F8A"),
            ["WaitingSeats/Body"] = ("leatherette", "4A7F8C"), ["WaitingSeats/AccentShell"] = ("plastic_rough", "55595F"), ["WaitingSeats/AccentArm"] = ("rubber", "2E2F33"),
            ["WaitingSeats/AccentGlide"] = ("rubber", "2A2A2D"), ["WaitingSeats/AccentBeam"] = ("powdercoat", "54575C"), ["WaitingSeats/TrimCast"] = ("aluminium_cast", "A8ACB0"),
            ["IvStand/Body"] = ("chrome", "B6BABC"), ["IvStand/AccentHub"] = ("plastic_rough", "3A3C40"), ["IvStand/AccentCastor"] = ("rubber", "2E2F33"),
            ["IvStand/AccentCollar"] = ("plastic_rough", "404348"), ["IvStand/AccentPump"] = ("plastic_satin", "D4D6D2"), ["IvStand/AccentPumpFace"] = ("plastic_rough", "34373C"),
            ["IvStand/AccentLine"] = ("plastic", "D8DEE0"), ["IvStand/TrimBag"] = ("plastic_gloss", "D2DADE"),
            // the repair shop (garage_shop.py): a red roll cab with steel pulls, a blue tyre rack with orange beams, an engine on
            // its stand (cast-iron block, alloy head, rusty manifold), the work station on a butcher-block top
            ["ToolChest/Body"] = ("powdercoat_gloss", "B3241C"), ["ToolChest/Accent"] = ("rubber", "2E2E31"), ["ToolChest/AccentBumper"] = ("plastic_rough", "303236"),
            ["ToolChest/TrimPull"] = ("aluminium", "B9BDC0"), ["ToolChest/TrimTop"] = ("steel_matt", "C4C7C9"), ["ToolChest/TrimBadge"] = ("chrome", "D0D3D6"),
            ["ToolChest/TrimCaster"] = ("galvanized", "9EA2A6"), ["ToolChest/TrimHandle"] = ("chrome", "C8CBCE"),
            ["TireRack/Body"] = ("powdercoat", "2D5C8E"), ["TireRack/AccentBeam"] = ("powdercoat", "D4601C"), ["TireRack/Accent"] = ("rubber", "333336"), ["TireRack/Trim"] = ("steel", "A8ACAE"),
            ["EngineStand/Body"] = ("powdercoat", "B3241C"), ["EngineStand/Accent"] = ("rubber", "333336"), ["EngineStand/Trim"] = ("steel", "A4A8AC"),
            ["EngineStand/AccentBlock"] = ("iron", "5E6062"), ["EngineStand/TrimAlloy"] = ("aluminium_cast", "A9ACAE"), ["EngineStand/AccentBlack"] = ("powdercoat", "38393B"),
            ["EngineStand/AccentManifold"] = ("iron", "6B4A36"), ["EngineStand/AccentFilter"] = ("gloss", "C8551E"),
            ["Workbench/Accent"] = ("steel", "A4A8AC"), ["Workbench/AccentCabinet"] = ("powdercoat", "4C5156"), ["Workbench/AccentKick"] = ("plastic_rough", "303236"),
            ["Workbench/AccentBoard"] = ("laminate", "8A7458"), ["Workbench/BluePaint"] = ("powdercoat", "2F5C9A"), ["Workbench/Hazard"] = ("powdercoat", "DDAA1E"),
            ["Workbench/Dark"] = ("rubber", "333336"), ["Workbench/TrimChrome"] = ("chrome", "C8CBCE"), ["Workbench/TrimHandle"] = ("gloss", "B8261E"),
            ["Workbench/AccentBlock"] = ("iron", "5E6062"), ["Workbench/TrimAlloy"] = ("aluminium", "A9ACAE"), ["Workbench/AccentManifold"] = ("iron", "6B4A36"),
            // batch 5 (after the critic: dark paints lifted, wood-looking parts on wood not laminate — the laminate grain read as leather). The flat's kitchen and hall (home_kitchen.py): an oak farmhouse table on painted legs, a painted island
            // under quartz, a pantry, a vanity with two basins and a mirror, a walnut shoe cabinet with louvred doors
            ["DiningTable/Body"] = ("oak", "B08A5E"), ["DiningTable/AccentFrame"] = ("laminate_matt", "8E9A88"), ["DiningTable/AccentGlide"] = ("rubber", "2A2A2D"),
            ["KitchenIsland/AccentHandle"] = ("steel_matt", "B6BABC"), ["KitchenIsland/AccentKick"] = ("plastic_rough", "303236"), ["KitchenIsland/AccentBowl"] = ("ceramic", "D9D4C8"),
            ["KitchenIsland/AccentFruit"] = ("plastic", "D07A2E"),
            ["PantryCabinet/AccentHandle"] = ("aluminium", "B6BABC"), ["PantryCabinet/AccentBack"] = ("laminate", "9A9284"), ["PantryCabinet/AccentKick"] = ("plastic_rough", "303236"),
            ["PantryCabinet/AccentGoods"] = ("cardboard", "B5763C"),
            ["DoubleSink/AccentKnob"] = ("chrome", "B6BABC"), ["DoubleSink/Trim"] = ("stone", "4A4A4C"), ["DoubleSink/AccentTile"] = ("ceramic", "D6D2C8"),
            ["DoubleSink/AccentBasin"] = ("ceramic", "DCDCD8"), ["DoubleSink/AccentTap"] = ("chrome", "C8CCCE"), ["DoubleSink/AccentFrame"] = ("aluminium", "A8ACAE"),
            ["DoubleSink/AccentKick"] = ("plastic_rough", "303236"),
            ["ShoeCabinet/Body"] = ("wood", "A27A50"), ["ShoeCabinet/AccentKnob"] = ("chrome", "B6BABC"), ["ShoeCabinet/TrimTop"] = ("wood", "8A6440"),
            ["ShoeCabinet/AccentBack"] = ("laminate", "9A9284"), ["ShoeCabinet/AccentKick"] = ("plastic_rough", "303236"), ["ShoeCabinet/AccentShoe"] = ("leather", "4A3A30"),
            // the game room and the scanner (game_room.py): an oak pool table in green baize with leather pockets, a laminate
            // foosball table on steel rods, a blue arcade cabinet with gold mouldings, a CT gantry and its table
            ["PoolTable/Body"] = ("oak_gloss", "9C6A44"), ["PoolTable/Accent"] = ("wool", "2F6B45"), ["PoolTable/AccentPocket"] = ("leather", "5A3E2C"),
            ["PoolTable/AccentCue"] = ("wood_gloss", "C29A68"), ["PoolTable/AccentBall"] = ("plastic_gloss", "A8322A"), ["PoolTable/TrimBall"] = ("plastic_gloss", "DCDAD2"),
            ["PoolTable/TrimIron"] = ("chrome", "B8BCC0"), ["PoolTable/TrimSight"] = ("plastic", "DCD8CC"),
            ["Foosball/Body"] = ("wood", "C49A6C"), ["Foosball/AccentField"] = ("laminate", "3E7A45"), ["Foosball/AccentLeg"] = ("powdercoat", "5A5D62"),
            ["Foosball/AccentHandle"] = ("rubber", "2E2E30"), ["Foosball/TrimRod"] = ("chrome", "B8BCC0"), ["Foosball/TrimLine"] = ("plastic", "DCDCD6"),
            ["Foosball/TrimTeamA"] = ("plastic", "B83A32"), ["Foosball/TrimTeamB"] = ("plastic", "2F5AA8"), ["Foosball/TrimBall"] = ("plastic", "DCDCD6"),
            ["ArcadeMachine/Body"] = ("laminate", "4A6AAE"), ["ArcadeMachine/AccentMolding"] = ("plastic", "D6A72E"), ["ArcadeMachine/AccentPanel"] = ("powdercoat", "3A3A3E"),
            ["ArcadeMachine/AccentCoinDoor"] = ("steel", "B0B4B8"), ["ArcadeMachine/TrimStick"] = ("plastic_gloss", "D03C30"), ["ArcadeMachine/TrimMarquee"] = ("plastic_gloss", "E0D2A8"),
            ["ArcadeMachine/TrimSideArt"] = ("laminate", "C0442E"),
            ["CtScanner/Body"] = ("plastic_gloss", "DCDCD8"), ["CtScanner/AccentBand"] = ("plastic", "A4A8AC"), ["CtScanner/AccentKick"] = ("rubber", "3C3E42"),
            ["CtScanner/AccentTop"] = ("plastic_rough", "34363A"), ["CtScanner/AccentPad"] = ("leatherette", "3C4654"), ["CtScanner/AccentPanel"] = ("plastic_satin", "4A4D52"),
            ["CtScanner/TrimBore"] = ("plastic", "C8CACC"), ["CtScanner/Trim"] = ("aluminium", "B8BCC0"),
            // appliances (home_appliances.py): white enamel washer, dishwasher and microwave with dark glass and rubber, a
            // bean-to-cup coffee machine in graphite and brushed steel
            ["WashingMachine/AccentTop"] = ("plastic", "DADAD6"), ["WashingMachine/AccentDark"] = ("plastic", "3C3F44"), ["WashingMachine/AccentSoap"] = ("plastic", "D0D2D2"),
            ["WashingMachine/AccentButton"] = ("plastic", "C8CACC"), ["WashingMachine/AccentRing"] = ("chrome", "B6BABC"), ["WashingMachine/AccentKnob"] = ("plastic", "D0D2D3"),
            ["WashingMachine/AccentGasket"] = ("rubber", "2A2A2D"), ["WashingMachine/AccentGlass"] = ("ceramic", "1E2226"), ["WashingMachine/AccentKick"] = ("rubber", "2A2A2D"),
            ["WashingMachine/AccentPlug"] = ("plastic_rough", "5A5C5E"), ["ArcadeMachine/AccentBezel"] = ("gloss", "1C1D20"), ["DoubleSink/AccentBack"] = ("laminate", "9A8C78"),
            ["Dishwasher/AccentHandle"] = ("steel_matt", "B6BABC"), ["Dishwasher/AccentRack"] = ("plastic", "8C9094"), ["Dishwasher/AccentDish"] = ("ceramic", "D8D8D4"),
            ["Dishwasher/Trim"] = ("laminate", "BFBDB6"), ["Dishwasher/AccentDark"] = ("plastic", "3C3F44"), ["Dishwasher/AccentButton"] = ("plastic", "C8CACC"),
            ["Dishwasher/AccentGasket"] = ("rubber", "2A2A2D"), ["Dishwasher/AccentKick"] = ("plastic_rough", "303236"),
            ["Microwave/AccentFrame"] = ("plastic", "33363A"), ["Microwave/AccentGlass"] = ("ceramic", "1B1D20"), ["Microwave/AccentHandle"] = ("chrome", "B6BABC"),
            ["Microwave/AccentPanel"] = ("plastic_satin", "A6AAAE"), ["Microwave/AccentButton"] = ("plastic", "3A3C40"), ["Microwave/AccentKnob"] = ("chrome", "B6BABC"),
            ["Microwave/AccentDark"] = ("plastic", "2A2C30"), ["Microwave/AccentKick"] = ("rubber", "2A2A2D"),
            ["CoffeeMachine/Body"] = ("plastic_satin", "4A4D52"), ["CoffeeMachine/AccentFront"] = ("steel_matt", "B0B4B8"), ["CoffeeMachine/AccentDark"] = ("plastic_gloss", "3A3C40"),
            ["CoffeeMachine/AccentButton"] = ("plastic", "3A3C40"), ["CoffeeMachine/AccentSpout"] = ("chrome", "B6BABC"), ["CoffeeMachine/AccentGrate"] = ("steel_matt", "B0B4B6"),
            ["CoffeeMachine/AccentCup"] = ("ceramic", "D8D8D4"), ["CoffeeMachine/AccentLid"] = ("plastic_rough", "5A6066"),
            // the gym (gym.py): powder-coated frames, rubber treads, mats and feet, leather pads, steel bars and handles
            ["Treadmill/Body"] = ("powdercoat", "B4B8BC"), ["Treadmill/AccentRail"] = ("steel", "A9AEB3"), ["Treadmill/AccentTread"] = ("rubber", "34363A"),
            ["Treadmill/AccentBelt"] = ("rubber", "3A3C3F"), ["Treadmill/AccentHood"] = ("plastic_satin", "4E5156"), ["Treadmill/AccentKeys"] = ("plastic", "8C9096"),
            ["Treadmill/AccentGrip"] = ("rubber", "3A3B3D"), ["Treadmill/AccentFoot"] = ("rubber", "333438"),
            ["ExerciseBike/Body"] = ("plastic", "C8CBCE"), ["ExerciseBike/AccentFrame"] = ("powdercoat", "3E4147"), ["ExerciseBike/AccentDisc"] = ("plastic", "6E737A"),
            ["ExerciseBike/AccentCrank"] = ("aluminium", "B6BABC"), ["ExerciseBike/AccentPedal"] = ("plastic_rough", "3A3B3E"), ["ExerciseBike/AccentPost"] = ("chrome", "B6BABC"),
            ["ExerciseBike/AccentKnob"] = ("plastic", "B8322A"), ["ExerciseBike/AccentSeat"] = ("leatherette", "3A3B3E"), ["ExerciseBike/AccentGrip"] = ("rubber", "3A3B3D"),
            ["ExerciseBike/AccentConsole"] = ("plastic_rough", "45484D"), ["ExerciseBike/AccentFoot"] = ("rubber", "333438"),
            ["WeightBench/Body"] = ("powdercoat", "474A50"), ["WeightBench/AccentBoard"] = ("wood", "9C7650"), ["WeightBench/AccentHook"] = ("steel", "A9AEB3"),
            ["WeightBench/AccentLiner"] = ("plastic_rough", "3A3B3E"), ["WeightBench/AccentPlate"] = ("iron", "55585C"), ["WeightBench/TrimBar"] = ("chrome", "B6BABC"),
            ["WeightBench/AccentFoot"] = ("rubber", "333438"),
            ["DumbbellRack/Body"] = ("powdercoat_matt", "474A50"), ["DumbbellRack/AccentMat"] = ("rubber", "34363A"), ["DumbbellRack/AccentFrame"] = ("powdercoat_matt", "3E4147"),
            ["DumbbellRack/AccentHead"] = ("rubber", "3A3B3E"), ["DumbbellRack/TrimHandle"] = ("chrome", "B6BABC"), ["DumbbellRack/AccentFoot"] = ("rubber", "333438"),
            // batch 6. Lobby and hall (lobby_hall.py): steel speed gates with black glass tops, an oak slatted bench, painted
            // steel mailboxes, a beech hook rail with brass hooks, a side table with a lamp and a book
            ["SecurityTurnstile/Body"] = ("steel", "B4B8BA"), ["SecurityTurnstile/AccentTop"] = ("plastic_gloss", "1E2024"), ["SecurityTurnstile/AccentKick"] = ("plastic_rough", "303236"),
            ["SecurityTurnstile/AccentSeal"] = ("rubber", "2A2A2D"), ["SecurityTurnstile/AccentClamp"] = ("steel_polished", "C0C3C5"), ["SecurityTurnstile/AccentReader"] = ("plastic", "2E3034"),
            ["HallBench/AccentFrame"] = ("powdercoat_matt", "3A3C40"), ["HallBench/AccentGlide"] = ("rubber", "2A2A2D"),
            ["Mailboxes/Body"] = ("powdercoat", "A9B4AE"), ["Mailboxes/AccentBack"] = ("powdercoat", "2A2B2E"), ["Mailboxes/AccentSlot"] = ("plastic_rough", "1F2023"),
            ["Mailboxes/AccentPlate"] = ("plastic", "E2E0D8"), ["Mailboxes/AccentGland"] = ("plastic_rough", "2B2B2B"),
            ["HallHooks/Body"] = ("wood", "B8935E"), ["HallHooks/Accent"] = ("brass", "B08D57"),
            ["SideTable/Body"] = ("wood", "9C7650"), ["SideTable/AccentLeg"] = ("oak", "A9845A"), ["SideTable/AccentFerrule"] = ("brass", "B89A5E"),
            ["SideTable/AccentLampBase"] = ("ceramic", "D8CCB4"), ["SideTable/AccentStem"] = ("brass", "B89A5E"),
            // the library (library.py): oak with brass, green glass shades, a carrel in fabric panels (its printed books, the
            // globe's map and the lectern's pages keep their own materials: no rules for those Trim parts)
            ["ReadingTable/Body"] = ("oak_gloss", "A47B4E"), ["ReadingTable/AccentLamp"] = ("brass", "B08D57"), ["ReadingTable/AccentShade"] = ("gloss", "357A50"),
            ["Globe/Body"] = ("oak", "A47B4E"), ["Globe/Accent"] = ("brass", "B08D57"), ["Globe/AccentHorizon"] = ("paper", "D9CFB4"),
            ["CardCatalog/Accent"] = ("brass", "B08D57"), ["CardCatalog/AccentLabel"] = ("paper", "E6E0D0"),
            ["StudyCarrel/Body"] = ("felt", "5A6470"), ["StudyCarrel/AccentLight"] = ("powdercoat", "C8CACC"), ["StudyCarrel/AccentPower"] = ("plastic_rough", "303236"),
            ["StudyCarrel/AccentGlide"] = ("plastic_rough", "2A2A2D"), ["StudyCarrel/AccentNote"] = ("paper", "E2DCC8"),
            ["Lectern/Body"] = ("oak", "A47B4E"), ["Lectern/Accent"] = ("leather", "6E3A2A"),
            // the server room (server_room.py): powder-coated cabinets behind glass with their 19" gear, a UPS, a tape library
            // of cartridges, a video wall on its stand
            ["NetworkCabinet/Body"] = ("powdercoat_matt", "3A3C40"), ["NetworkCabinet/AccentRail"] = ("galvanized", "B8BCBE"), ["NetworkCabinet/AccentServer"] = ("powdercoat", "2E3034"),
            ["NetworkCabinet/AccentSilver"] = ("aluminium", "A8ACAF"), ["NetworkCabinet/AccentBlank"] = ("powdercoat", "34363A"), ["NetworkCabinet/AccentHandle"] = ("plastic", "2A2B2E"),
            ["NetworkCabinet/AccentCable"] = ("rubber", "2F5FA8"), ["NetworkCabinet/AccentFoot"] = ("steel", "9EA2A4"), ["NetworkCabinet/AccentKick"] = ("plastic_rough", "2A2A2D"),
            ["UpsUnit/Body"] = ("powdercoat", "45484C"), ["UpsUnit/AccentFascia"] = ("plastic", "2B2D30"), ["UpsUnit/AccentGrille"] = ("powdercoat_matt", "33363A"),
            ["UpsUnit/AccentKey"] = ("plastic_rough", "5A5D61"), ["UpsUnit/AccentHandle"] = ("plastic", "2A2B2E"), ["UpsUnit/AccentSilver"] = ("aluminium", "A8ACAF"),
            ["UpsUnit/AccentFan"] = ("plastic_rough", "2C2E31"), ["UpsUnit/AccentKick"] = ("plastic_rough", "303236"), ["UpsUnit/AccentWheel"] = ("rubber", "2A2A2D"),
            ["TapeLibrary/Body"] = ("powdercoat", "3A3C40"), ["TapeLibrary/AccentTape"] = ("plastic", "32343A"), ["TapeLibrary/AccentLabel"] = ("paper", "D8D6CE"),
            ["TapeLibrary/AccentMag"] = ("plastic_rough", "45474B"), ["TapeLibrary/AccentRobot"] = ("aluminium", "B8BCBE"), ["TapeLibrary/AccentSilver"] = ("aluminium", "A8ACAF"),
            ["TapeLibrary/AccentBezel"] = ("plastic", "2A2B2E"), ["TapeLibrary/AccentHandle"] = ("plastic", "2A2B2E"), ["TapeLibrary/AccentVent"] = ("powdercoat", "2E3034"),
            ["TapeLibrary/AccentKick"] = ("plastic_rough", "303236"),
            ["MonitorWall/Body"] = ("plastic_satin", "2E3033"), ["MonitorWall/AccentFrame"] = ("powdercoat", "3A3C40"), ["MonitorWall/AccentMount"] = ("galvanized", "9EA2A4"),
            ["MonitorWall/AccentFoot"] = ("rubber", "2A2A2D"), ["MonitorWall/AccentCable"] = ("rubber", "26272A"), ["MonitorWall/AccentBox"] = ("powdercoat", "34363A"),
            // batch 7. Rest rooms (rest_rooms.py): a gloss nap pod on a dark plinth, a powder-coated bunk bed with timber slats,
            // an oak daybed, a quilted sofa booth
            ["SleepPod/AccentPlinth"] = ("plastic_rough", "4A4C50"), ["SleepPod/AccentRim"] = ("rubber", "3C3D40"), ["SleepPod/AccentPanel"] = ("plastic_satin", "5A5E63"),
            ["SleepPod/AccentBlind"] = ("fabric", "9A968C"), ["SleepPod/AccentMattress"] = ("cloth", "6E7E8E"), ["SleepPod/AccentSheet"] = ("cloth", "C4C4BE"),
            ["SleepPod/AccentBlanket"] = ("wool", "8A5A48"),
            ["BunkBed/Body"] = ("powdercoat_matt", "4C5056"), ["BunkBed/AccentCap"] = ("plastic_rough", "3E3F43"), ["BunkBed/AccentHead"] = ("laminate", "B8B2A6"),
            ["BunkBed/AccentSlat"] = ("timber", "C9A877"), ["BunkBed/AccentMattress"] = ("cloth", "C2C6C8"), ["BunkBed/AccentSheet"] = ("cloth", "C6C6C0"),
            ["BunkBed/AccentBlanket"] = ("wool", "5E6B5A"), ["BunkBed/AccentBlanketLow"] = ("wool", "B87A4E"), ["DrumKit/AccentPort"] = ("rubber", "2A2A2C"), ["VocalBooth/AccentPlate"] = ("steel", "B4B8BC"),
            ["Daybed/Body"] = ("oak", "B08A5E"), ["Daybed/AccentMattress"] = ("cloth", "6F7E86"), ["Daybed/AccentCushion"] = ("wool", "8B8577"),
            ["Daybed/AccentBolster"] = ("wool", "B48A48"), ["Daybed/AccentThrow"] = ("wool", "8C4A3E"),
            ["SofaPod/Body"] = ("wool", "4E5D6B"), ["SofaPod/AccentInner"] = ("felt", "8E8A80"), ["SofaPod/AccentPiping"] = ("wool", "3F4B57"),
            ["SofaPod/AccentLeg"] = ("powdercoat", "45474B"),
            // the music studio, part 2 (studio2.py): a guitar on its stand, a synth on its stand, a vocal booth of laminate panels
            ["GuitarStand/AccentGuard"] = ("plastic_gloss", "DCD8CC"), ["GuitarStand/AccentPickup"] = ("plastic_rough", "3C3C3E"), ["GuitarStand/AccentChrome"] = ("chrome", "C4C8CC"),
            ["GuitarStand/TrimNeck"] = ("wood", "C9A36B"), ["GuitarStand/TrimBoard"] = ("wood", "7A5034"), ["GuitarStand/AccentStand"] = ("powdercoat", "3F4044"),
            ["GuitarStand/AccentPad"] = ("rubber", "404144"), ["GuitarStand/AccentHub"] = ("plastic_rough", "4A4B4E"),
            ["SynthStand/AccentCheek"] = ("wood_gloss", "8A5E3C"), ["SynthStand/AccentPanel"] = ("powdercoat", "46484C"), ["SynthStand/AccentKnob"] = ("plastic", "B8BABC"),
            ["SynthStand/AccentButton"] = ("plastic", "D8D6CE"), ["SynthStand/AccentWheel"] = ("rubber", "404144"), ["SynthStand/AccentBlackKey"] = ("plastic_gloss", "3A3A3D"),
            ["SynthStand/AccentFelt"] = ("felt", "7A2A2A"), ["SynthStand/AccentJack"] = ("chrome", "C0C4C8"), ["SynthStand/TrimKey"] = ("plastic_gloss", "DFDCD3"),
            ["SynthStand/AccentStand"] = ("powdercoat_matt", "3F4044"), ["SynthStand/AccentPad"] = ("rubber", "404144"), ["SynthStand/AccentHub"] = ("plastic_rough", "4A4B4E"),
            ["VocalBooth/AccentFrame"] = ("aluminium", "A2A6AA"), ["VocalBooth/AccentKick"] = ("plastic_rough", "45474B"), ["VocalBooth/AccentLeaf"] = ("laminate", "8E918C"),
            ["VocalBooth/AccentSeal"] = ("rubber", "3E3F42"), ["VocalBooth/AccentHandle"] = ("chrome", "C0C4C8"), ["VocalBooth/AccentSign"] = ("plastic_rough", "3E4044"),
            ["VocalBooth/AccentVent"] = ("powdercoat", "8E9296"), ["VocalBooth/AccentPort"] = ("steel", "A2A6AA"), ["VocalBooth/AccentMic"] = ("powdercoat_matt", "4A4C50"),
            ["VocalBooth/AccentCarpet"] = ("felt", "55575C"), ["VocalBooth/TrimFoam"] = ("felt", "4E5054"),
            // the music studio, part 1 (studio.py): a walnut mixing desk with its console and rack, a wine-lacquered drum kit
            // with bronze cymbals, a mic on its stand, a tolex amp
            ["MixingDesk/Body"] = ("laminate", "8A6446"), ["MixingDesk/AccentArm"] = ("leather", "3E3A37"), ["MixingDesk/AccentKick"] = ("plastic_rough", "3A3B3D"),
            ["MixingDesk/AccentMixer"] = ("powdercoat_matt", "6A6E72"), ["MixingDesk/AccentCheek"] = ("oak_gloss", "A8825A"), ["MixingDesk/AccentKnob"] = ("plastic", "45474B"),
            ["MixingDesk/TrimFader"] = ("plastic", "C9C9C3"), ["MixingDesk/AccentRack"] = ("powdercoat", "3C3D40"), ["MixingDesk/TrimGear"] = ("aluminium", "B8BBBE"),
            ["MixingDesk/AccentHandle"] = ("chrome", "B6BABC"), ["MixingDesk/AccentPc"] = ("powdercoat", "3E3F42"), ["MixingDesk/AccentMonitor"] = ("plastic", "404246"),
            ["MixingDesk/AccentSpeaker"] = ("plastic_rough", "3E3E40"), ["MixingDesk/AccentCone"] = ("paper", "D8D6CE"), ["MixingDesk/AccentPad"] = ("rubber", "46464A"),
            ["DrumKit/AccentHead"] = ("plastic_rough", "DCDAD2"), ["DrumKit/AccentFront"] = ("plastic_rough", "CFC9BC"), ["DrumKit/TrimHoop"] = ("chrome", "C4C8CC"),
            ["DrumKit/AccentStand"] = ("chrome", "B8BCC0"), ["DrumKit/AccentFoot"] = ("rubber", "3A3A3C"), ["DrumKit/TrimCymbal"] = ("brass", "D2B06A"),
            ["DrumKit/AccentSeat"] = ("leatherette", "3F3B38"), ["DrumKit/AccentPedal"] = ("aluminium_cast", "A8AAAC"), ["DrumKit/AccentBeater"] = ("felt", "D8D2C0"),
            ["MicStand/Body"] = ("powdercoat_matt", "3E3F42"), ["MicStand/AccentHub"] = ("aluminium_cast", "4A4B4F"), ["MicStand/AccentFoot"] = ("rubber", "3A3A3C"),
            ["MicStand/AccentMic"] = ("aluminium", "C4C2BA"), ["MicStand/AccentGrille"] = ("steel", "B8B8B4"), ["MicStand/AccentMount"] = ("plastic", "46474B"),
            ["MicStand/AccentElastic"] = ("cloth", "5A5A5E"), ["MicStand/TrimPop"] = ("cloth", "4A4A4E"), ["MicStand/AccentCable"] = ("rubber", "3C3C3E"),
            ["AmpCabinet/AccentInside"] = ("plastic_rough", "3A3836"), ["AmpCabinet/AccentGrille"] = ("cloth", "8C8A84"), ["AmpCabinet/TrimPiping"] = ("plastic", "D0CCC0"),
            ["AmpCabinet/TrimPanel"] = ("aluminium", "B4B6B8"), ["AmpCabinet/TrimLogo"] = ("chrome", "C0C2C4"), ["AmpCabinet/AccentKnob"] = ("plastic", "3E3E40"),
            ["AmpCabinet/AccentJack"] = ("chrome", "B6BABC"), ["AmpCabinet/AccentCorner"] = ("chrome", "B6BABC"), ["AmpCabinet/AccentHandle"] = ("steel", "B6BABC"),
            ["AmpCabinet/AccentFoot"] = ("rubber", "3A3A3C"), ["AmpCabinet/AccentMagnet"] = ("iron", "4A4C50"), ["AmpCabinet/AccentCone"] = ("paper", "4A4642"),
            ["AmpCabinet/AccentChassis"] = ("galvanized", "9A9C9E"), ["AmpCabinet/AccentTube"] = ("ceramic", "6A6660"),
            // control room desks (control_desks.py): pale laminate on dark powder-coated frames, rubber edges; a maple
            // butcher-block work table; a lobby kiosk in white powder coat with a brushed front
            ["SupervisorDesk/Body"] = ("laminate", "D6D4CE"), ["SupervisorDesk/AccentEdge"] = ("rubber", "2C2D30"), ["SupervisorDesk/TrimRail"] = ("aluminium", "A8ACB0"),
            ["SupervisorDesk/AccentKick"] = ("plastic_rough", "2A2B2E"), ["SupervisorDesk/AccentFrame"] = ("powdercoat", "3C3F44"), ["SupervisorDesk/AccentGlide"] = ("rubber", "2A2A2D"),
            ["SupervisorDesk/AccentPanel"] = ("powdercoat", "6E7378"), ["SupervisorDesk/AccentTray"] = ("steel", "8E9296"), ["SupervisorDesk/AccentCable"] = ("rubber", "303236"),
            ["SupervisorDesk/AccentMonitor"] = ("plastic_satin", "2E3034"), ["SupervisorDesk/AccentPhone"] = ("plastic", "3A3C40"), ["SupervisorDesk/AccentMic"] = ("powdercoat_matt", "35373B"),
            ["ConsoleDesk/Body"] = ("laminate", "D2D1CC"), ["ConsoleDesk/AccentEnd"] = ("powdercoat", "3C3F44"), ["ConsoleDesk/AccentEdge"] = ("rubber", "2C2D30"),
            ["ConsoleDesk/AccentBay"] = ("powdercoat", "4A4D52"), ["ConsoleDesk/AccentKick"] = ("plastic_rough", "2A2B2E"), ["ConsoleDesk/AccentPanel"] = ("plastic_rough", "34373C"),
            ["ConsoleDesk/AccentMonitor"] = ("plastic_satin", "2E3034"), ["ConsoleDesk/AccentPhone"] = ("plastic", "3A3C40"), ["ConsoleDesk/TrimLock"] = ("chrome", "B6BABC"),
            ["WorkTable/Body"] = ("oak", "C9A878"), ["WorkTable/AccentFrame"] = ("powdercoat", "5A6470"), ["WorkTable/AccentGlide"] = ("plastic_rough", "2A2A2D"),
            ["WorkTable/AccentBox"] = ("cardboard", "A88B62"), ["WorkTable/TrimPaper"] = ("paper", "DCDAD2"), ["WorkTable/AccentTrimmer"] = ("powdercoat", "5C6B5E"),
            ["WorkTable/TrimRail"] = ("aluminium", "B6BABC"), ["WorkTable/AccentKick"] = ("plastic_rough", "2A2B2E"),
            ["InfoKiosk/AccentBase"] = ("powdercoat", "3A3C40"), ["InfoKiosk/AccentFront"] = ("steel_matt", "B6BABC"), ["InfoKiosk/AccentCap"] = ("powdercoat", "3C3F44"),
            ["InfoKiosk/AccentGlass"] = ("plastic_gloss", "1B1D20"), ["InfoKiosk/AccentSlot"] = ("plastic_rough", "2A2A2D"), ["InfoKiosk/AccentKick"] = ("plastic_rough", "2A2B2E"),
            ["InfoKiosk/TrimLock"] = ("chrome", "B6BABC"), ["InfoKiosk/AccentLed"] = ("plastic", "3F8F4A"),
            // the audit of every model's parts (2026-12-11): what each is made of and how it is finished
            ["AcousticPanel/Body"] = ("felt", "3E4046"), ["AcousticPanel/Accent"] = ("powdercoat_matt", null), ["AirCompressor/Body"] = ("powdercoat_gloss", null), ["AirCompressor/Accent"] = ("powdercoat_matt", null),
            ["AirCompressor/Trim"] = ("aluminium_cast", null), ["AirHockey/Trim"] = ("laminate_gloss", "E2E2DC"), ["AirHockey/Accent"] = ("plastic", null), ["AlarmPanel/Trim"] = ("aluminium", null),
            ["AlarmPanel/Accent"] = ("plastic_gloss", "9C1F1C"), ["AnesthesiaMachine/Body"] = ("powdercoat_gloss", "D4D4CE"), ["AnesthesiaMachine/Accent"] = ("plastic_satin", null), ["AnesthesiaMachine/AccentPull"] = ("aluminium", null),
            ["AnesthesiaMachine/Trim"] = ("chrome", null), ["AreaRug/Body"] = ("wool", null), ["AvCredenza/Accent"] = ("plastic_satin", null), ["BarCounter/Body"] = ("oak_gloss", "9A744C"),
            ["BarCounter/Trim"] = ("wood_gloss", "3E2C22"), ["BarCounter/Accent"] = ("brass", null), ["BathVanity/Trim"] = ("chrome", null), ["BathVanity/TrimDoor"] = ("chrome", null),
            ["BayLines/Model"] = ("powdercoat_matt", null), ["BedCurtain/Trim"] = ("aluminium", null), ["BedHeadwall/Body"] = ("aluminium", null), ["BedHeadwall/Trim"] = ("chrome", null),
            ["BedHeadwall/Accent"] = ("plastic_satin", null), ["Bench/Accent"] = ("powdercoat_matt", "3A3C40"), ["BenchIsland/Body"] = ("powdercoat_matt", "3A3C40"), ["BenchIsland/Trim"] = ("chrome", null),
            ["BinPair/Accent"] = ("plastic_satin", null), ["BinPair/Trim"] = ("plastic_rough", "3E5672"), ["CableMachine/Trim"] = ("chrome", null), ["CableMachine/Accent"] = ("iron", "2E3034"),
            ["CableMachine/Body"] = ("powdercoat_matt", null), ["Cage/Accent"] = ("iron", "2E2F33"), ["Cage/Body"] = ("iron", "6A6C70"), ["CashShelf/Body"] = ("galvanized", null),
            ["ChangingTable/Body"] = ("plastic_satin", null), ["ChangingTable/Trim"] = ("leatherette", "4A5566"), ["ChangingTable/Accent"] = ("steel_polished", null), ["ClinicBench/TrimPull"] = ("aluminium", null),
            ["CoffeeTable/Accent"] = ("powdercoat_matt", "2C2D30"), ["ComponentShelf/Body"] = ("galvanized", null), ["CorridorBench/Body"] = ("leatherette", "4A5566"), ["CorridorBench/Accent"] = ("powdercoat_matt", "2E3034"),
            ["CracUnit/Accent"] = ("powdercoat_matt", null), ["Crate/Accent"] = ("galvanized", null), ["Crate/AccentLid"] = ("timber", "97764E"), ["CrateStack/Accent"] = ("timber", "7E6040"),
            ["CurtainDivider/Body"] = ("chrome", null), ["CurtainDivider/Accent"] = ("cloth", null), ["DefibCabinet/Accent"] = ("plastic_satin", "9C1F1C"), ["DepositWall/Body"] = ("aluminium", null),
            ["DepositWall/Accent"] = ("brass", null), ["DeskLamp/Body"] = ("powdercoat_matt", "33353A"), ["DeskLamp/Accent"] = ("gloss", null), ["DirectoryBoard/Body"] = ("aluminium", "9EA2A5"), ["DirectoryBoard/AccentFoot"] = ("powdercoat_matt", "2E3134"), ["DirectoryBoard/AccentClamp"] = ("powdercoat_matt", "2E3134"), ["DirectoryBoard/TrimPost"] = ("steel_matt", "B0B4B6"), ["DirectoryBoard/TrimFrame"] = ("aluminium", "C2C6C9"),
            ["DisplayCase/Accent"] = ("aluminium", null), ["DisplayCase/Trim"] = ("brass", null), ["DisplayCase/Body"] = ("oak_gloss", "9A744C"), ["DoctorDesk/TrimPull"] = ("aluminium", null),
            ["DrumPair/Trim"] = ("galvanized", null), ["DrumPair/Accent"] = ("plastic_rough", null), ["EggChair/Accent"] = ("chrome", null), ["ElevatorDoors/Body"] = ("steel_matt", null),
            ["EngineHoist/Trim"] = ("galvanized", null), ["EngineHoist/Accent"] = ("iron", "2E2F31"), ["ExamTable/Trim"] = ("paper", "D6D4CC"), ["FilingCabinet/AccentHandle"] = ("aluminium", null),
            ["Flipchart/Body"] = ("laminate_gloss", "DADAD6"), ["Flipchart/Accent"] = ("aluminium", null), ["FloorLamp/Body"] = ("steel_matt", null), ["FloorLamp/Accent"] = ("fabric", null),
            ["Fridge/AccentHandle"] = ("steel_matt", null), ["FumeHood/Trim"] = ("galvanized", null), ["FumeHood/TrimHandle"] = ("steel_matt", null), ["FumeHood/TrimSash"] = ("steel_matt", null),
            ["FumeHood/Accent"] = ("ceramic_matt", "303236"), ["GamingCorner/Accent"] = ("plastic_satin", "26272A"), ["GamingCorner/AccentHandle"] = ("aluminium", null), ["GamingCorner/Trim"] = ("plastic_gloss", "3E5672"),
            ["GarageDoor/Accent"] = ("galvanized", null), ["GoldPallet/Body"] = ("gold", null), ["Hammock/Body"] = ("powdercoat_matt", "34363A"), ["Hammock/Accent"] = ("cloth", "B9AE98"),
            ["HandSanitizer/Trim"] = ("plastic_gloss", "8FA6B0"), ["HandSanitizer/Accent"] = ("plastic_satin", null), ["HoseReel/Trim"] = ("brass", null), ["InstrumentTable/Body"] = ("steel_matt", null),
            ["InstrumentTable/Trim"] = ("steel_polished", null), ["JanitorCart/Trim"] = ("plastic", "4A6E9A"), ["Jukebox/Body"] = ("oak_gloss", "9A744C"), ["Jukebox/Accent"] = ("chrome", null),
            ["KettlebellRack/Body"] = ("powdercoat_matt", null), ["KettlebellRack/Accent"] = ("iron", "2C2D30"), ["KitchenSink/Accent"] = ("steel_matt", null), ["KitchenSink/Trim"] = ("oak_matt", "9A744C"),
            ["LabBench/Trim"] = ("powdercoat_matt", "B4B6B4"), ["LaundryCart/Body"] = ("chrome", null), ["LaundryCart/Accent"] = ("cloth", "C9C2B0"), ["LinenCart/Body"] = ("cloth", null),
            ["LinenCart/Trim"] = ("chrome", null), ["Lockers/Body"] = ("powdercoat_matt", "5A7183"), ["LogoTotem/Accent"] = ("plastic_gloss", null), ["MailCart/Accent"] = ("powdercoat_matt", "2E3033"),
            ["MailCart/Body"] = ("laminate", null), ["MailShelf/Body"] = ("laminate", null), ["MailShelf/BodyKnob"] = ("aluminium", null), ["MatRack/Accent"] = ("rubber", "4A5566"),
            ["MatRack/Trim"] = ("cloth", null), ["MatRack/Body"] = ("oak_matt", null), ["MedFridge/Accent"] = ("plastic_satin", null), ["MedFridge/AccentHandle"] = ("aluminium", null),
            ["MedTable/Accent"] = ("leatherette", "34404C"), ["MedWorkstation/Accent"] = ("plastic_rough", null), ["MedWorkstation/Trim"] = ("aluminium", null), ["MedWorkstation/TrimLock"] = ("chrome", null),
            ["MedicationCart/Body"] = ("powdercoat_gloss", null), ["MedicationCart/Accent"] = ("plastic_satin", null), ["MedicationCart/AccentPull"] = ("aluminium", null), ["MedicationCart/Trim"] = ("chrome", null),
            ["MedicationCart/TrimLabel"] = ("aluminium", null), ["Microwave/AccentGlassDoor"] = ("plastic_gloss", "1B1D20"), ["MobileWhiteboard/Accent"] = ("aluminium", null), ["MobileWhiteboard/Body"] = ("powdercoat", null),
            ["NoticeBoard/Accent"] = ("paper", null), ["OilDrain/Trim"] = ("galvanized", null), ["OilDrain/Body"] = ("powdercoat_gloss", null), ["OilDrums/Trim"] = ("iron", null),
            ["PaintRack/Accent"] = ("powdercoat_matt", null), ["PaperBin/Body"] = ("laminate", null), ["PaperBin/Accent"] = ("plastic_rough", null), ["PaperStack/Trim"] = ("timber", null),
            ["PartsCabinet/Body"] = ("powdercoat_matt", null), ["PartsCabinet/Accent"] = ("plastic_gloss", null), ["PartsCabinet/Trim"] = ("plastic", null), ["Pinball/Accent"] = ("steel_polished", null),
            ["Pinball/Trim"] = ("laminate_gloss", null), ["PingPongTable/Body"] = ("laminate_matt", null), ["Plant/Accent"] = ("ceramic_matt", "8C6A55"), ["PlanterLarge/Trim"] = ("timber", null),
            ["Plotter/Accent"] = ("plastic_rough", null), ["Plotter/Trim"] = ("paper", "CCCCC6"), ["PokerTable/Accent"] = ("leatherette", null), ["PowerCage/Body"] = ("powdercoat_matt", null),
            ["PowerCage/Trim"] = ("chrome", null), ["Printer3d/Trim"] = ("plastic", null), ["Printer3d/Accent"] = ("powdercoat_matt", null), ["PrivacyScreen/Body"] = ("chrome", null),
            ["PrivacyScreen/Accent"] = ("cloth", "4A5566"), ["PunchingBag/Accent"] = ("leatherette", "9C1F1C"), ["QueueBarrier/Body"] = ("chrome", null), ["QueueBarrier/Trim"] = ("cloth", "9C1F1C"),
            ["QueueBarrier/Accent"] = ("iron", null), ["RadioRack/Body"] = ("powdercoat_matt", null), ["RadioRack/Accent"] = ("powdercoat", null), ["RadioRack/Trim"] = ("aluminium", null),
            ["RobotArm/Accent"] = ("aluminium_cast", null), ["RobotTable/Trim"] = ("powdercoat", null), ["RollingCage/Body"] = ("galvanized", null), ["RoundTable/Accent"] = ("aluminium_cast", null),
            ["Safe/Body"] = ("powdercoat_matt", null), ["Safe/AccentHandle"] = ("chrome", null), ["Safe/AccentHinge"] = ("steel_polished", null), ["SanitaryBin/Body"] = ("steel_matt", null),
            ["ScopeCart/Body"] = ("powdercoat", null), ["ScopeCart/Accent"] = ("plastic_satin", null), ["ScrapShrine/Body"] = ("plastic_satin", null), ["ScrubSink/Trim"] = ("chrome", null),
            ["Sculpture/Accent"] = ("powdercoat_gloss", "4E3A29"), ["Sculpture/AccentInside"] = ("brass", "D2B06A"), ["Sculpture/TrimPin"] = ("steel_polished", null), ["Sculpture/TrimPlate"] = ("brass", "B08D57"), ["SectionalSofa/Trim"] = ("wool", "5E6A7C"), ["SectionalSofa/Accent"] = ("plastic_rough", null),
            ["Shelf/Body"] = ("powdercoat_matt", null), ["Shredder/Body"] = ("plastic_satin", null), ["Shredder/Accent"] = ("aluminium", null), ["StorageRack/Body"] = ("powdercoat_matt", "4A6078"), ["StorageRack/BodySlots"] = ("rubber", "232426"), ["StorageRack/Accent"] = ("powdercoat", "BC6A2C"), ["StorageRack/AccentGuard"] = ("powdercoat", "C79C2E"),
            ["StorageRack/Trim"] = ("galvanized", null), ["StorageRack/TrimBolt"] = ("steel_matt", null), ["StudioCouch/Accent"] = ("steel_polished", null), ["SupplyShelf/Body"] = ("laminate", null), ["Terminal/BodyMonitors"] = ("plastic_satin", null),
            ["TowelDispenser/Trim"] = ("paper", "D8D4C8"), ["TowelShelf/Trim"] = ("cloth", "4A5566"), ["TvStand/Accent"] = ("plastic_satin", null), ["UmbrellaStand/Accent"] = ("steel_polished", null),
            ["UmbrellaStand/Trim"] = ("fabric", "4A5566"), ["VaultConsole/Trim"] = ("plastic_satin", null), ["VaultConsole/Stripe"] = ("powdercoat", null), ["VaultConsole/LampBase"] = ("chrome", null),
            ["VendingMachine/AccentCoils"] = ("chrome", null), ["VitalsMonitor/Trim"] = ("chrome", null), ["WashingMachine/AccentRingDrum"] = ("steel_matt", null), ["WeighingScale/Accent"] = ("steel_polished", null),
            ["WeightBench/AccentPad"] = ("leatherette", "3C3D41"), ["Wheelchair/Body"] = ("chrome", null), ["Wheelchair/Trim"] = ("aluminium", null),
        };

        /// <summary>The surface in a house long left (nothing: the house's own paint, with its own wear, stays).</summary>
        static string Worn(string surface) => FamilyOf(surface) switch
        {
            "powdercoat" or "wood" or "oak" or "timber" => null, // the facility's painted steel, every piece worn its own way (WearVariants)
            "plastic" => "plastic_rough",                        // (whatever its finish was: years of dust and sun)
            _ => surface,
        };

        /// <summary>The surface on a material: its textures, its own colour, the wear of a kept thing — or, worn, of one left for years.</summary>
        /// <param name="gloss">Where the finish is known (<see cref="Stealth.Level.PhysicalMaterials.Sheen(string, float)"/>): how glossy a one, from its matt end (0) to its glossy end (1) — a thing left for years is at the matt end.</param>
        internal static void SetSurface(Material m, string surface, Color color, float scale = 1f, float wear = 0f, bool thing = false, string folder = null, bool furniture = false, float gloss = 0.5f)
        {
            // (a finish: its family's textures and wear, its own smoothness and metal)
            Finishes.TryGetValue(surface, out var finish);
            if (finish != null) { surface = finish.Surface; if (finish.Gloss >= 0f) gloss = finish.Gloss; }
            // wear: 0 kept, 0.5 in daily hard use, 1 years without care
            bool worn = wear >= 0.99f;
            float W(float kept, float left) => Mathf.Lerp(kept, left, wear);
            var s = Surfaces[surface];
            m.shader = Shader.Find("Stealth/Surface");
            // measured values (PhysicalMaterials): a metal part reflects what its metal does — the colour it was given says
            // which — and nothing else is darker than coal or lighter than snow; a scan has its own colour
            bool metal = folder == null && Metals.Contains(surface);
            var picked = color; // (how much grime and scuffing shows goes by the colour the part was given)
            if (folder == null) color = metal ? Stealth.Level.PhysicalMaterials.Metal(color) : Stealth.Level.PhysicalMaterials.Albedo(color);
            // (the metal's own colour; iron as dark as the part was given: blackened, oiled, cast)
            if (metal && finish?.F0 != null) { var f0 = (finish.F0.Value * (finish.Darkens ? Mathf.Clamp(picked.grayscale / 0.5f, 0.35f, 1f) : 1f)).gamma; f0.a = color.a; color = f0; }
            float lit = Mathf.GammaToLinearSpace(SurfaceLight);
            var linear = color.linear;
            // (a scan has its own colour: the tint is only a shift of it; our surfaces are neutral round SurfaceLight)
            Color Tint(float k) => folder != null ? color : new(Mathf.LinearToGammaSpace(linear.r / lit * k), Mathf.LinearToGammaSpace(linear.g / lit * k), Mathf.LinearToGammaSpace(linear.b / lit * k), color.a);
            FamiliesBuilder.SetPbr(m, folder ?? $"{SurfaceTextures}/{surface}", Tint(1f), 1f, 1f / (s.Tile * scale));
            if (metal) m.SetFloat("_Metallic", 1f); // (all of it metal: the shader takes the larger of this and the mask's, which says 0.8)
            if (folder == null && Stealth.Level.PhysicalMaterials.Sheen(surface, out _, out _)) m.SetFloat("_Smoothness", SheenOf(surface, Mathf.Lerp(gloss, 0f, wear)));
            // (a finish of a known smoothness: the texture's own level trimmed to it — a fifth duller after years without care)
            // Duller than the texture: the texture times a share. Smoother: every texel brought towards a mirror by the same
            // share (_SmoothLift) — times 1.6, chrome on the steel's texture clipped its brighter half to a perfect mirror.
            m.SetFloat("_SmoothLift", 0f);
            if (finish != null && finish.Smooth > 0f)
            {
                float mean = Mathf.Clamp(Stealth.Level.MaterialGloss.Mean(FamiliesBuilder.Tex($"{SurfaceTextures}/{surface}/mask.png")).a, 0.05f, 0.95f);
                float to = finish.Smooth * Mathf.Lerp(1f, 0.8f, wear);
                m.SetFloat("_Smoothness", Mathf.Min(1f, to / mean));
                m.SetFloat("_SmoothLift", to > mean ? 1f - (1f - to) / (1f - mean) : 0f);
            }
            foreach (var map in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTextureScale(map, m.GetTextureScale("_BaseMap"));
            m.SetTexture("_WearMap", FamiliesBuilder.Tex($"{SurfaceTextures}/wear.png"));
            m.SetTexture("_ReliefMap", FamiliesBuilder.Tex($"{SurfaceTextures}/relief.png"));
            m.SetFloat("_ReliefTile", thing ? 0.35f : 1.6f);
            m.SetFloat("_Relief", s.Relief * (thing ? 0.6f : W(1f, 1.5f)) * (finish?.Relief ?? 1f));
            // (grime shows on a pale thing: a kept white cabinet's dirt is at its edges, handles and plinth, not in blotches
            // over its doors — the critic read our clouds and floor dirt on white laminate as mould and concrete)
            bool pale = furniture && folder == null && !worn && picked.grayscale > 0.6f;
            m.SetFloat("_Clouds", s.Clouds * W(1f, 1.6f) * (pale ? 0.45f : 1f));
            m.SetFloat("_WallBand", 0f);
            m.SetFloat("_Contact", 0f);
            m.SetFloat("_RoomHeight", Stealth.Level.LevelMetrics.WallHeight);
            m.SetFloat("_WearTile", thing ? 0.38f : 1.15f);
            float k = W(1f, 1.9f);
            m.SetFloat("_Smudges", Mathf.Clamp01(s.Smudges * (worn || thing ? 1.2f : pale ? 0.7f : 1f)));
            // One piece is never one gloss (the roughness is the one map that tells what a surface has been through): wiped
            // here and dull there, burnished along the edges hands brush, dust on what faces up, a print the shinier spot on
            // satin paint. The shader had all four, and every material left them at 0 until 2026-12-12: a locker's door
            // was one smoothness to within 0.016 (Docs/PhotorealismTodo.md, section 20).
            m.SetFloat("_SheenVary", W(0.5f, 0.8f));
            m.SetFloat("_EdgePolish", s.Fuzz > 0f || s.Smudges <= 0f ? 0f : thing ? 0.3f : W(0.5f, 0.3f)); // (cloth, paper and leaves do not burnish)
            m.SetFloat("_Dust", furniture ? W(0.22f, 0.7f) : 0f);
            m.SetFloat("_SmudgeSheen", 1f);
            // (on dark paint the scuffs show the pale primer under it: the critic read a dark cabinet's scratches as the veins of
            // marble — fewer the darker the paint, a third at the darkest; 2026-11-30)
            float scuffs = furniture && folder == null && !worn ? Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.12f, 0.4f, picked.grayscale)) : 1f;
            m.SetFloat("_Scratches", Mathf.Clamp01(s.Scratches * k * scuffs));
            m.SetFloat("_Stains", Mathf.Clamp01(W(0f, 0.55f) + s.Stains));
            m.SetFloat("_Streaks", Mathf.Clamp01(W(0f, 0.6f) + s.Runs));
            m.SetFloat("_EdgeWear", Mathf.Clamp01(s.Edges * (thing ? 1.4f : W(1.1f, 1.9f))));
            var under = s.Under > 0f ? new Color(s.Under, s.Under, s.Under) : s.Lighter < 1f ? color * s.Lighter : Color.Lerp(color, new Color(0.86f, 0.84f, 0.8f), (s.Lighter - 1f) * 1.1f); // scuffed paler
            m.SetColor("_WearColor", under);
            m.SetFloat("_WearMetal", metal ? 1f : s.UnderMetal);
            m.SetFloat("_WearSmooth", s.UnderSmooth);
            m.SetFloat("_Fuzz", s.Fuzz);
            m.SetFloat("_GrazeSheen", 0f); // (a wall's paint: WallPaint, Finish)
            m.SetFloat("_Corners", W(pale ? 0.3f : 0.5f, 0.9f));
            m.SetFloat("_FloorDirt", thing ? 0f : W(pale ? 0.18f : 0.45f, 0.95f));
            m.SetFloat("_FloorHeight", Stealth.Level.LevelMetrics.FloorHeight);
            m.SetColor("_DirtColor", Color.Lerp(new Color(0.4f, 0.36f, 0.31f), new Color(0.27f, 0.24f, 0.2f), wear));
            if (finish != null && !worn && (finish.Grime < 1f || finish.Handling < 1f)) // (a car left for years is as grimy as anything there)
            {
                foreach (var p in new[] { "_Stains", "_Streaks", "_Dust" }) m.SetFloat(p, m.GetFloat(p) * finish.Grime);
                foreach (var p in new[] { "_Smudges", "_Scratches", "_EdgeWear" }) m.SetFloat(p, m.GetFloat(p) * finish.Handling);
            }
        }

        /// <summary>
        /// How smooth a wall's paint is seen along the wall (Stealth/Surface's _GrazeSheen): the makers give a low-sheen
        /// wall paint 10–35 gloss units at 85° (MPI G2–G3) — a smoothness of 0.67–0.78 — whatever it reads head on. A
        /// ceiling's flat paint has no such sheen (at most 10 units).
        /// </summary>
        const float PaintGrazeSheen = 0.72f;

        /// <summary>
        /// What to multiply a surface's texture by so that on the whole it is as smooth as the finish is measured
        /// (<paramref name="finish"/>: another finish on the same texture — a ceiling's flat paint on the wall paint's).
        /// </summary>
        static float SheenOf(string surface, float gloss, string finish = null)
        {
            // (the texture is made at about the finish's level — Tools/Art/generate_surfaces.py, generate_finishes.py — so
            // this only trims it: times 2 its unevenness doubled too, and painted steel and oak sparkled like chrome)
            var texture = FamiliesBuilder.Tex($"{SurfaceTextures}/{surface}/mask.png");
            if (texture == null) throw new System.InvalidOperationException($"no mask of the surface {surface}");
            float mask = Stealth.Level.MaterialGloss.Mean(texture).a;
            float times = Stealth.Level.PhysicalMaterials.Sheen(finish ?? surface, gloss) / Mathf.Max(mask, 0.05f);
            if (times > 1.45f) Debug.LogWarning($"[AssetBuilder] the surface {surface} is made {times:0.00} times as smooth as its texture: make the texture at the finish's level");
            return times;
        }

        /// <summary>
        /// A painted wall of the style's kit (a ceiling: clean, nothing reaches it): plaster under roller paint, uneven from
        /// across the room, marked where hands, chairs and feet reach, a little darker where it meets the floor and the ceiling.
        /// </summary>
        /// <param name="gloss">The paint, from its matt end to its glossy end (<see cref="Stealth.Level.PhysicalMaterials.Sheen(string, float)"/>: a wall's velvet 0 … eggshell 1, a ceiling's flat).</param>
        internal static void WallPaint(string name, string hex, float gloss, bool ceiling = false)
        {
            var m = FamiliesBuilder.LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            SetSurface(m, "wallpaint", Hex(hex));
            m.SetFloat("_Finish", 1f); // (its wear lies over the world, in metres: by the UVs it was the size of the look's tile, and the hospital's paint is laid at half the others')
            m.SetFloat("_Smoothness", SheenOf("wallpaint", gloss, ceiling ? "ceiling_paint" : "wallpaint"));
            m.SetFloat("_GrazeSheen", ceiling ? 0f : PaintGrazeSheen);
            m.SetFloat("_WearTile", 1.7f);
            m.SetFloat("_WallBand", 1f);
            m.SetFloat("_Contact", ceiling ? 0f : 0.22f);
            m.SetFloat("_Corners", ceiling ? 0.15f : 0.3f);
            m.SetFloat("_Dust", 0f);
            m.SetFloat("_EdgePolish", 0f);
            m.SetFloat("_SheenVary", ceiling ? 0.25f : 0.5f);
            if (ceiling)
                foreach (var p in new[] { "_Smudges", "_Scratches", "_FloorDirt", "_Streaks" }) m.SetFloat(p, 0f);
            EditorUtility.SetDirty(m);
            StyleKitBuilder.Kit[name] = m;
        }

        /// <summary>
        /// A room finish of the style's kit on Stealth/Surface with its own relief and sheen (a glazed tile's mirror face and
        /// matt grout, a carpet's pile, an acoustic tile's fissures), worn the way a wall, a floor or a ceiling is (the kit's
        /// world-space wear, <see cref="KitWear"/>'s numbers). <paramref name="folder"/>: a scan's folder instead of one of
        /// our neutral surfaces (its own colour, <paramref name="hex"/> null).
        /// </summary>
        /// <param name="sheen">Times the texture's own smoothness — for a finish nothing is measured of (tile, carpet, a scan).</param>
        /// <param name="gloss">For a measured finish (<see cref="Stealth.Level.PhysicalMaterials.Sheen(string, float)"/>), from its matt end (0) to its glossy end (1); not given — a wall's low sheen, a floor's satin.</param>
        internal static void Finish(string name, string surface, string hex, StyleKitBuilder.KitPart part, float sheen = 1f, string folder = null, float gloss = -1f)
        {
            var m = FamiliesBuilder.LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            if (gloss < 0f) gloss = part == StyleKitBuilder.KitPart.Floor ? 0.35f : part == StyleKitBuilder.KitPart.Wall ? 0.1f : 0f;
            SetSurface(m, surface, hex != null ? Hex(hex) : Color.white, folder: folder, gloss: gloss);
            if (folder != null || !Stealth.Level.PhysicalMaterials.Sheen(surface, out _, out _)) m.SetFloat("_Smoothness", sheen);
            if (part == StyleKitBuilder.KitPart.Wall && surface == "block_painted") m.SetFloat("_GrazeSheen", PaintGrazeSheen);
            m.SetFloat("_Finish", 1f);
            m.SetFloat("_WearTile", 1.7f);
            m.SetFloat("_ReliefTile", 1.6f);
            m.SetColor("_DirtColor", new Color(0.4f, 0.36f, 0.31f));
            //                                     smudge scratch stains corners floor band contact
            var (smudges, scratches, stains, corners, floorDirt, band, contact) = part switch
            {
                StyleKitBuilder.KitPart.Wall => (0.22f, 0.25f, 0.02f, 0.3f, 0f, 1f, 0.16f),
                StyleKitBuilder.KitPart.Floor => (0.1f, 0.3f, 0.03f, 0f, 0f, 0f, 0f), // (see KitWear: no floor or corner dirt on a floor; stains at 0.08 were metre-wide dark patches from across a corridor)
                _ => (0f, 0f, 0f, 0.15f, 0f, 0f, 0f),
            };
            var s = Surfaces[surface];
            m.SetFloat("_Smudges", s.Smudges > 0f ? Mathf.Min(smudges, s.Smudges + 0.05f) : 0f);
            m.SetFloat("_Scratches", s.Scratches > 0f ? Mathf.Min(scratches, s.Scratches + 0.05f) : 0f);
            m.SetFloat("_Stains", stains);
            m.SetFloat("_Streaks", 0f);
            m.SetFloat("_EdgeWear", 0f);
            m.SetFloat("_Dust", 0f); // (all of a floor faces up: its dust is its sheen)
            m.SetFloat("_EdgePolish", 0f);
            m.SetFloat("_SheenVary", part == StyleKitBuilder.KitPart.Ceiling ? 0.25f : 0.5f);
            m.SetFloat("_Corners", corners);
            m.SetFloat("_FloorDirt", floorDirt);
            m.SetFloat("_WallBand", band);
            m.SetFloat("_Contact", contact);
            EditorUtility.SetDirty(m);
            StyleKitBuilder.Kit[name] = m;
        }

        /// <summary>
        /// The rooms' finishes made of what they are (<see cref="Finish"/>): tiles, wallpapers, painted block, vinyl,
        /// terrazzo, carpet tiles, acoustic and plaster ceilings in the colours real rooms have them.
        /// </summary>
        internal static void BuildFinishes()
        {
            // (without them every Fin_* is missing: the rooms' looks and floors would no longer pair)
            if (!AssetDatabase.IsValidFolder($"{SurfaceTextures}/tile_square")) throw new System.IO.DirectoryNotFoundException($"{SurfaceTextures}/tile_square is missing: run python Tools/Art/generate_finishes.py");
            var W = StyleKitBuilder.KitPart.Wall; var F = StyleKitBuilder.KitPart.Floor; var C = StyleKitBuilder.KitPart.Ceiling;
            // glazed wall tiles: white, pale blue, sage green, cream; white and bottle-green metro; mosaic
            Finish("Fin_TileWhite", "tile_square", "E6E8E4", W);
            Finish("Fin_TileBlue", "tile_square", "9DB6C6", W);
            Finish("Fin_TileGreen", "tile_square", "A3BFA8", W);
            Finish("Fin_TileCream", "tile_square", "E0D4B8", W);
            Finish("Fin_SubwayWhite", "tile_subway", "E4E5E0", W);
            Finish("Fin_SubwayGreen", "tile_subway", "6F8F7A", W);
            Finish("Fin_MosaicBlue", "tile_mosaic", "7FA2BA", W);
            Finish("Fin_MosaicGrey", "tile_mosaic", "B4B8B8", W);
            // painted block: off-white, grey, and the oil-painted green dado of a service corridor
            Finish("Fin_BlockPainted", "block_painted", "C8C4B8", W);
            Finish("Fin_BlockGrey", "block_painted", "AAAEAE", W);
            Finish("Fin_BlockGreen", "block_painted", "7F967F", W, gloss: 0.2f);
            // wallpapers
            Finish("Fin_PaperStripe", "wallpaper_stripe", "C8BEA6", W);
            Finish("Fin_PaperStripeGreen", "wallpaper_stripe", "A7B29A", W);
            Finish("Fin_PaperDiamond", "wallpaper_diamond", "C2BEAE", W);
            Finish("Fin_PaperBlue", "wallpaper_diamond", "A2AEBA", W);
            Finish("Fin_PaperFloral", "wallpaper_floral", "CCBDA6", W);
            // floors: porcelain tiles, mosaic, terrazzo, vinyl, carpet tiles
            // (2026-12-22: the pale floors a third darker — vinyl, terrazzo, beige and grey tiles reflected 0.42, as much as a painted wall, and
            // a room of them was one colour from floor to ceiling; a floor reflects 0.2–0.3: FinishContrastTests)
            Finish("Fin_FloorTileGrey", "tile_floor", "8E8E8B", F);
            Finish("Fin_FloorTileBeige", "tile_floor", "9A8F7B", F);
            Finish("Fin_FloorTileDark", "tile_floor", "5C5C5A", F);
            Finish("Fin_MosaicFloor", "tile_mosaic", "7E8687", F, 0.8f);
            Finish("Fin_Terrazzo", "terrazzo", "9C9991", F);
            Finish("Fin_TerrazzoWarm", "terrazzo", "A39681", F);
            Finish("Fin_Vinyl", "vinyl", "88928F", F);
            Finish("Fin_VinylBlue", "vinyl", "8E9EB2", F);
            Finish("Fin_VinylBeige", "vinyl", "918A79", F);
            Finish("Fin_CarpetTileGrey", "carpet_tile", "787C81", F); // (carpet tiles reflect 0.17–0.2: they were 0.13–0.15)
            Finish("Fin_CarpetTileBlue", "carpet_tile", "647486", F);
            Finish("Fin_CarpetTileBrown", "carpet_tile", "817465", F);
            // ceilings
            Finish("Fin_Acoustic", "acoustic", "E9E7E1", C);
            Finish("Fin_PlasterCeiling", "plaster_ceiling", "E6E6E0", C);
        }

        internal static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <summary>The material of a surface in a set, one for each material it stands for (a style change must find the way back).</summary>
        /// <summary>What a broken wall is made of (brick, mortar, plaster shards): one material of a surface and a colour, the same in every house.</summary>
        internal static Material RuinMaterial(string name, string surface, string hex)
        {
            var m = FamiliesBuilder.LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            SetSurface(m, surface, Hex(hex), 1f, 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SurfaceMaterial(string set, Material from, string surface, string hex)
        {
            if (!AssetDatabase.IsValidFolder($"{SurfaceTextures}/{FamilyOf(surface)}")) return null;
            var m = FamiliesBuilder.LitAsset($"{SurfacesDir}/{set}/{from.name}_{surface}{(hex != null ? "_" + hex : "")}.mat");
            // (as it was: a material made anew the same as it is on disk stays clean — saving ~2000 of them every run cost 40-80 s;
            // one already changed in this run and not saved yet is not what is on disk: it stays dirty)
            bool saved = !EditorUtility.IsDirty(m);
            string before = saved ? EditorJsonUtility.ToJson(m) : null;
            m.CopyPropertiesFromMaterial(from);
            m.shaderKeywords = from.shaderKeywords;
            var color = hex != null ? Hex(hex) : from.GetColor("_BaseColor");
            if (set == "Worn" && !Metals.Contains(FamilyOf(surface))) color = FamiliesBuilder.Saturate(color, 0.55f, 0.8f); // faded (paint and cloth: a metal's colour is its metal's)
            SetSurface(m, surface, color, 1f, set == "Worn" ? 1f : set == "Used" ? 0.5f : 0f, furniture: true);
            // (the gloss rule too, as OnlyGlossMirrors leaves it at the end: the copy above takes the source's keywords)
            if (Stealth.Level.MaterialGloss.Lit(m) && !MirrorsBuilder.OwnMirror.Contains(m.name)) MirrorsBuilder.GlossMirror(m, out _);
            if (saved && EditorJsonUtility.ToJson(m) == before) { EditorUtility.ClearDirty(m); s_SurfacesKept++; }
            else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>How many surface materials were made anew the same as they were (not saved); logged per run.</summary>
        static int s_SurfacesKept;

        /// <summary>The three sets: clean (kept things: a little handled), used (worked with every day: scuffed, grimy at the floor, its colours whole)
        /// and worn (years without care; faded, scuffs and dirt, no rust).</summary>
        internal static Dictionary<string, SurfaceSet> BuildSurfaceSets()
        {
            var sets = new Dictionary<string, SurfaceSet>();
            if (!AssetDatabase.IsValidFolder(SurfaceTextures)) return sets;
            s_SurfacesKept = 0;
            foreach (var name in new[] { "Clean", "Used", "Worn" })
            {
                EnsureFolder($"{SurfacesDir}/{name}");
                string Of(string surface) => surface == null ? null : name == "Worn" ? Worn(surface) : surface;
                var swaps = new List<MaterialSwap>();
                foreach (var kv in MaterialSurfaces)
                {
                    var from = new[] { "Props", "Environment", "City" }.Select(d => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{d}/{kv.Key}.mat")).FirstOrDefault(m => m != null);
                    // (the services have no paint of the facility's own to keep)
                    string surface = kv.Key.StartsWith("Util") ? kv.Value.surface : Of(kv.Value.surface);
                    if (from == null || surface == null) continue;
                    var to = SurfaceMaterial(name, from, surface, kv.Value.color);
                    if (to != null) swaps.Add(new MaterialSwap { From = from, To = to });
                }
                var parts = new List<PartSurface>();
                var known = new HashSet<(Mesh, Material)>();
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { LevelPrefabBuilder.PropPrefabs }))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var from = r.sharedMaterial;
                        var mesh = r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                        if (from == null || mesh == null || r.name.StartsWith("Eye") || !Stealth.Level.MaterialGloss.Plain(from.shader) || from.IsKeywordEnabled("_EMISSION")) continue;
                        bool own = PartRule(prefab.name, r.name, out var rule);
                        if (!own && from.name == "Ceiling") { rule = ("plastic", "CCCCC6"); own = true; }
                        if (!own || Of(rule.surface) == null || !known.Add((mesh, from))) continue;
                        var to = SurfaceMaterial(name, from, Of(rule.surface), rule.color);
                        if (to != null) parts.Add(new PartSurface { Mesh = mesh, From = from, To = to });
                    }
                }
                var path = $"{SurfacesDir}/{name}.asset";
                var set = AssetDatabase.LoadAssetAtPath<SurfaceSet>(path);
                if (set == null) { set = ScriptableObject.CreateInstance<SurfaceSet>(); AssetDatabase.CreateAsset(set, path); }
                set.Materials = swaps.ToArray();
                set.Parts = parts.ToArray();
                set.Forget();
                EditorUtility.SetDirty(set);
                sets[name] = set;
            }
            Debug.Log($"[Builder] surface sets: {s_SurfacesKept} materials unchanged, not saved");
            AssetDatabase.SaveAssets();
            return sets;
        }

        /// <summary>The rule of a prefab's part: the longest one its name begins with. A container's other model (<see cref="Stealth.Level.PropLooks"/>) goes by its kind's rules, what was made anew for it by its own.</summary>
        static bool PartRule(string prefab, string part, out (string surface, string color) rule)
        {
            rule = default;
            string kind = Stealth.Level.PropLooks.BaseName(prefab);
            if (kind != prefab && LooksBuilder.IsNew(part, out var made)) { rule = (made.surface, made.color); return true; }
            int best = -1;
            foreach (var kv in PartSurfaces)
            {
                int cut = kv.Key.IndexOf('/');
                string p = kv.Key.Substring(cut + 1);
                if (kv.Key.Substring(0, cut) != kind || !part.StartsWith(p) || p.Length <= best) continue;
                best = p.Length;
                rule = kv.Value;
            }
            return best >= 0;
        }

        /// <summary>The set every kind of house wears (a house that names its set by hand keeps it): kept places — clean, the repair shop and the warehouse — used, the abandoned facility — worn.</summary>
        internal static SurfaceSet SurfacesOf(Stealth.Level.HouseKind kind)
        {
            string name = kind switch
            {
                Stealth.Level.HouseKind.Abandoned => "Worn",
                Stealth.Level.HouseKind.Garage or Stealth.Level.HouseKind.Warehouse => "Used",
                _ => "Clean",
            };
            return AssetDatabase.LoadAssetAtPath<SurfaceSet>($"{SurfacesDir}/{name}.asset");
        }

        /// <summary>
        /// What the house's plain window frames are made of in the scanned family (powder-coated aluminium; they were a URP
        /// Lit flat colour, one even sheen end to end — no surface set or house look overrides them).
        /// </summary>
        internal static readonly Dictionary<string, (string surface, float scale)> FamilySurfaces = new()
        {
            ["WindowFrame"] = ("powdercoat", 1f),
            // the car bench (named Accent, so the metal rule would make them painted steel): the wooden worktop and the
            // kennel's boards, the pegboard and trim, the radio's smoked cassette window
            ["CarBench_Accent"] = ("timber", 0.6f), ["CarBench_AccentBoard"] = ("laminate", 0.6f), ["CarBench_AccentWindow"] = ("plastic_gloss", 0.6f),
        };

        /// <summary>The surface of every item's material (Art/Materials/Items), and how small it is drawn (share of its tile).</summary>
        internal static readonly Dictionary<string, (string surface, float scale)> ItemSurfaces = new()
        {
            ["Gear_radio_Body"] = ("plastic", 0.5f), ["Gear_radio_Accent"] = ("rubber", 0.5f), ["Gear_keyboard_Body"] = ("plastic", 0.5f), ["Gear_keyboard_Accent"] = ("plastic", 0.4f),
            ["Gear_tablet_Body"] = ("rubber", 0.5f), ["Gear_tablet_Accent"] = ("plastic", 0.5f), ["Gear_medkit_Body"] = ("plastic", 0.7f), ["Gear_medkit_Accent"] = ("steel", 0.4f),
            ["Gear_medkit_Trim"] = ("plastic", 0.7f), ["Gear_coffee_Body"] = ("ceramic", 0.4f), ["Gear_coffee_Accent"] = ("steel", 0.3f),             ["Gear_finder_Body"] = ("powdercoat", 0.4f), ["Gear_finder_Accent"] = ("steel", 0.3f), ["Gear_boots_Body"] = ("leather", 0.5f), ["Gear_boots_Accent"] = ("rubber", 0.5f),
            ["Gear_boots_Trim"] = ("cloth", 0.5f), ["Gear_tomatoes_Accent"] = ("steel", 0.3f), ["Gear_chess_Body"] = ("wood", 0.4f),
            ["Gear_chess_Accent"] = ("wood", 0.3f), ["Gear_magazine_Accent"] = ("paper", 0.5f), ["Gear_pills_Accent"] = ("steel", 0.2f), ["Gear_diamond_Body"] = ("gloss", 0.02f),
            ["Gear_toothpaste_Body"] = ("plastic", 0.5f), ["Gear_toothpaste_Accent"] = ("plastic", 0.4f), ["Gear_tape_Body"] = ("cloth", 0.5f), ["Gear_tape_Accent"] = ("cardboard", 0.4f),
            ["Gear_mouse_Body"] = ("plastic", 0.5f), ["Gear_mouse_Accent"] = ("plastic", 0.4f), ["Gear_mouse_Trim"] = ("rubber", 0.4f), ["Gear_mouse_TrimSteel"] = ("steel", 0.5f),
            ["Gear_reactor_Body"] = ("steel", 0.5f), ["Gear_reactor_Accent"] = ("steel", 0.4f), ["Gear_reactor_Trim"] = ("rubber", 0.4f),
            ["Gear_stethoscope_Body"] = ("rubber", 0.5f), ["Gear_stethoscope_Accent"] = ("steel", 0.5f), ["Gear_stethoscope_Trim"] = ("rubber", 0.4f),
            ["Gear_matches_Accent"] = ("timber", 0.15f), ["Gear_matches_Trim"] = ("rubber", 0.3f), ["Gear_toiletpaper_Body"] = ("paper", 0.4f),
            ["Gear_toiletpaper_Accent"] = ("cardboard", 0.4f), ["Gear_applecore_Body"] = ("leaf", 0.3f), ["Gear_applecore_Accent"] = ("leaf", 0.4f), ["Gear_applecore_Trim"] = ("timber", 0.1f),
            ["Gear_soap_Body"] = ("ceramic", 0.3f), ["Gear_soap_Accent"] = ("plastic", 0.4f), ["Gear_cassette_Body"] = ("plastic", 0.4f), ["Gear_cassette_Trim"] = ("paper", 0.4f), ["Gear_cassette_AccentStripe"] = ("paper", 0.4f),
            ["Gear_cassette_AccentReel"] = ("plastic", 0.3f), ["Gear_cassette_Accent"] = ("plastic", 0.2f), ["Gear_ssd_Body"] = ("powdercoat", 0.3f), ["Gear_ssd_Accent"] = ("steel", 0.2f),
            ["Gear_ssd_Trim"] = ("paper", 0.4f), ["Gear_gamepad_Body"] = ("plastic", 0.4f), ["Gear_gamepad_Accent"] = ("rubber", 0.4f), ["Gear_gamepad_Trim"] = ("plastic", 0.4f),
            ["Gear_gamekeyboard_Body"] = ("powdercoat", 0.5f), ["Gear_gamekeyboard_Accent"] = ("plastic", 0.4f), ["Gear_gamekeyboard_Trim"] = ("plastic", 0.4f),
            ["Gear_canister_Body"] = ("powdercoat", 0.7f), ["Gear_canister_Accent"] = ("rubber", 0.5f), ["Gear_canister_Trim"] = ("plastic", 0.5f), ["Gear_bandage_Body"] = ("cloth", 0.4f),
            ["Gear_bandage_Accent"] = ("cloth", 0.4f), ["Gear_gloves_Body"] = ("leather", 0.4f), ["Gear_gloves_Accent"] = ("cloth", 0.5f), ["Gear_necklace_Body"] = ("steel", 0.2f),
            ["Gear_necklace_Accent"] = ("ceramic", 0.3f), ["Gear_mop_Body"] = ("gloss", 0.5f), ["Gear_mop_Accent"] = ("cloth", 0.6f), ["Gear_plush_Body"] = ("felt", 0.5f),
            ["Gear_plush_Accent"] = ("felt", 0.5f), ["Gear_plush_Trim"] = ("plastic", 0.3f), ["Gear_socks_Body"] = ("fabric", 0.3f), ["Gear_socks_Accent"] = ("fabric", 0.3f),
            ["Gear_stun_Body"] = ("powdercoat", 0.6f), ["Gear_stun_Accent"] = ("rubber", 0.6f), ["Gear_stun_AccentSteel"] = ("steel", 0.4f), ["Gear_stun_AccentCoil"] = ("steel", 0.3f),
            ["Gear_stun_Trim"] = ("powdercoat", 0.4f),
            // the car bench's crafted things (Tools/Blender/items_more.py, «upgraded tools, gadgets, parts»)
            ["Gear_proscrewdriver_Body"] = ("plastic", 0.4f), ["Gear_proscrewdriver_Accent"] = ("rubber", 0.4f), ["Gear_proscrewdriver_Trim"] = ("steel", 0.2f),
            ["Gear_proscrewdriver_TrimSteel"] = ("steel", 0.2f), ["Gear_prokeyboard_Body"] = ("powdercoat", 0.5f), ["Gear_prokeyboard_Accent"] = ("plastic", 0.4f),
            ["Gear_protablet_Body"] = ("rubber", 0.5f), ["Gear_protablet_Accent"] = ("plastic", 0.5f), ["Gear_espresso_Body"] = ("paper", 0.4f),
            ["Gear_espresso_Trim"] = ("cardboard", 0.4f), ["Gear_espresso_TrimBand"] = ("cardboard", 0.4f), ["Gear_espresso_Accent"] = ("plastic", 0.3f),
            ["Gear_jumpboots_Body"] = ("leather", 0.5f), ["Gear_jumpboots_Accent"] = ("rubber", 0.5f), ["Gear_jumpboots_Trim"] = ("cloth", 0.5f),
            ["Gear_jumpboots_TrimSpring"] = ("steel", 0.3f), ["Gear_gasmask_Body"] = ("rubber", 0.5f), ["Gear_gasmask_Accent"] = ("plastic", 0.3f),
            ["Gear_gasmask_Trim"] = ("plastic", 0.4f), ["Gear_gasmask_AccentFilter"] = ("powdercoat", 0.4f), ["Gear_hammer_Body"] = ("timber", 0.5f),
            ["Gear_hammer_Accent"] = ("steel", 0.4f), ["Gear_hammer_Trim"] = ("rubber", 0.4f), ["Gear_robosensor_Body"] = ("plastic", 0.4f),
            ["Gear_robosensor_Accent"] = ("plastic", 0.3f), ["Gear_robosensor_Trim"] = ("rubber", 0.3f), ["Gear_chessdetector_Body"] = ("plastic", 0.4f),
            ["Gear_chessdetector_Accent"] = ("rubber", 0.4f), ["Gear_chessdetector_Trim"] = ("steel", 0.2f), ["Gear_profinder_Body"] = ("plastic", 0.4f),
            ["Gear_profinder_Accent"] = ("steel", 0.3f), ["Gear_profinder_Trim"] = ("plastic", 0.3f), ["Gear_profinder_TrimLcd"] = ("gloss", 0.3f),
            ["Gear_blueprint_Body"] = ("paper", 0.6f), ["Gear_blueprint_Accent"] = ("paper", 0.6f), ["Gear_circuit_Body"] = ("plastic", 0.3f),
            ["Gear_circuit_Accent"] = ("plastic", 0.2f), ["Gear_circuit_Trim"] = ("steel", 0.2f), ["Gear_circuit_TrimGold"] = ("steel", 0.15f),
            ["Gear_wires_Body"] = ("rubber", 0.3f), ["Gear_wires_Accent"] = ("rubber", 0.3f), ["Gear_wires_AccentYellow"] = ("rubber", 0.3f),
            ["Gear_wires_Trim"] = ("plastic", 0.3f), ["Gear_wires_TrimCopper"] = ("steel", 0.15f), ["Gear_chip_Body"] = ("plastic", 0.2f),
            ["Gear_chip_Accent"] = ("steel", 0.15f), ["Gear_chip_Trim"] = ("steel", 0.15f), ["Gear_magazine_Trim"] = ("paper", 0.5f),
            // the collectible chess pieces: turned wood on a felt base
            ["Gear_pawn_w_Body"] = ("wood", 0.3f), ["Gear_pawn_b_Body"] = ("wood", 0.3f), ["Gear_rook_w_Body"] = ("wood", 0.3f), ["Gear_rook_b_Body"] = ("wood", 0.3f),
            ["Gear_knight_w_Body"] = ("wood", 0.3f), ["Gear_knight_b_Body"] = ("wood", 0.3f), ["Gear_bishop_w_Body"] = ("wood", 0.3f), ["Gear_bishop_b_Body"] = ("wood", 0.3f),
            ["Gear_queen_w_Body"] = ("wood", 0.3f), ["Gear_queen_b_Body"] = ("wood", 0.3f), ["Gear_king_w_Body"] = ("wood", 0.3f), ["Gear_king_b_Body"] = ("wood", 0.3f),
            ["Gear_pawn_w_Accent"] = ("felt", 0.3f), ["Gear_pawn_b_Accent"] = ("felt", 0.3f), ["Gear_rook_w_Accent"] = ("felt", 0.3f), ["Gear_rook_b_Accent"] = ("felt", 0.3f),
            ["Gear_knight_w_Accent"] = ("felt", 0.3f), ["Gear_knight_b_Accent"] = ("felt", 0.3f), ["Gear_bishop_w_Accent"] = ("felt", 0.3f), ["Gear_bishop_b_Accent"] = ("felt", 0.3f),
            ["Gear_queen_w_Accent"] = ("felt", 0.3f), ["Gear_queen_b_Accent"] = ("felt", 0.3f), ["Gear_king_w_Accent"] = ("felt", 0.3f), ["Gear_king_b_Accent"] = ("felt", 0.3f),
            ["BagFabric"] = ("cloth", 0.6f), ["BagStrap"] = ("cloth", 0.5f), ["BatteryLabel"] = ("plastic", 0.4f), ["BatterySteel"] = ("steel", 0.3f), ["CageIron"] = ("powdercoat", 0.5f),
            ["CanLabel"] = ("paper", 0.5f), ["CanTin"] = ("steel", 0.4f), ["FlashlightBody"] = ("rubber", 0.5f), ["FlashlightMetal"] = ("steel", 0.3f), ["KeyBrass"] = ("steel", 0.25f),
            ["KeyTag"] = ("plastic", 0.4f), ["MapPaper"] = ("paper", 1f), ["MapString"] = ("cloth", 0.3f), ["ScrewHandle"] = ("plastic", 0.3f), ["ShovelSteel"] = ("steel", 0.6f),
            ["ShovelWood"] = ("timber", 0.4f),
        };

        /// <summary>The printed covers and the page edges: on the materials themselves, in every style.</summary>
        internal static void PrintCovers()
        {
            void Print(string material, string texture, bool tinted = false, float tiling = 1f)
            {
                Mats.TryGetValue(material, out var m); // (the items' own come after the styles)
                var tex = FamiliesBuilder.Tex($"{CoverTextures}/{texture}.png");
                if (m == null || tex == null) return;
                // (a forced rebuild keeps the material's texture but gives it back its colour: the white goes on again too)
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one * tiling);
                // (the legacy _Color too: the surface copies take it from here, and a tint left in it flipped them between
                // a forced run and a missing-only one)
                if (!tinted) { m.SetColor("_BaseColor", Color.white); m.SetColor("_Color", Color.white); }
                EditorUtility.SetDirty(m);
            }
            foreach (var c in VariantsBuilder.BookColours.Where(Mats.ContainsKey)) Print(c, "spines_" + c.Substring("Book".Length).ToLowerInvariant());
            Print("Printed", "printed");
            Print("Gear_magazine_Body", "printed");
            // labels of the small things (labels.png, Tools/Art/generate_labels.py): they keep their print in every look
            foreach (var label in new[] { "Gear_coffee_Trim", "Gear_tomatoes_Body", "Gear_pills_Body", "Gear_matches_Body" }) Print(label, "labels");
            Print("BookCover", "printed");
            Print("BookPagesFlat", "pages_flat", false, 8f);
            Print("Sheets", "sheets");
            Print("KeyCaps", "keyboard");
            Print("BoardSheet", "boards");
            Print("DirectorySheet", "directory");
            Print("ThingPrint", "wall_things");
            Print("MirrorGlass", "mirror");
            Print("ProjectorCloth", "projector");
            Print("GlobeMap", "globe");
            Print("MachinePrint", "machines");
            // what shines through its own picture
            foreach (var (material, texture) in new[] { ("MachineLit", "machines"), ("MachineGlow", "machine_glow"), ("Displays", "displays") })
            {
                Print(material, texture, true);
                var tex = FamiliesBuilder.Tex($"{CoverTextures}/{texture}.png");
                if (!Mats.TryGetValue(material, out var m) || tex == null || m.GetTexture("_EmissionMap") == tex) continue;
                m.SetTexture("_EmissionMap", tex);
                EditorUtility.SetDirty(m);
            }
            Print("BookPages", "pages", false, 8f);
        }
    }
}
