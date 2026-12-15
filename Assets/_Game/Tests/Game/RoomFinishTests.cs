using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Rooms are as bright as real ones. Lighting design counts on ceilings that reflect 0.7–0.9 of the light, walls 0.5–0.8
    /// and floors 0.2–0.4 (EN 12464-1), and the lamps are sized for that: the office set was half of it (walls 0.27, the
    /// ceiling 0.47, carpets 0.04, panelling 0.011), so under the same lamps that light a ward its rooms had next to no
    /// bounce light. Held here for the houses people work and live in; a coloured wall, a carpet and bare concrete are
    /// darker than the standard's white room, and the limits leave them room.
    /// </summary>
    public class RoomFinishTests
    {
        static readonly HouseKind[] Kinds =
        {
            HouseKind.Office, HouseKind.Business, HouseKind.Headquarters, HouseKind.DataCenter, HouseKind.Apartments, HouseKind.Hospital,
        };

        /// <summary>The share of light a finish reflects: its colour times its picture's average, linear.</summary>
        static float Albedo(Material m)
        {
            var c = m.GetColor("_BaseColor").linear;
            var map = m.GetTexture("_BaseMap");
            var t = map != null ? MaterialGloss.Mean(map).linear : Color.white;
            return 0.2126f * c.r * t.r + 0.7152f * c.g * t.g + 0.0722f * c.b * t.b;
        }

        static bool Named(Material m, params string[] words) => words.Any(m.name.Contains);

        [Test]
        public void WallsCeilingsAndFloorsReflectWhatRealOnesDo([ValueSource(nameof(Kinds))] HouseKind kind)
        {
            var styles = GameConfig.Load().Styles;
            var g = styles.LookOf(kind).Dress(styles.Default.Geometry);
            var walls = new HashSet<Material> { g.Wall };
            var ceilings = new HashSet<Material> { g.CeilingFinish };
            var floors = new HashSet<Material> { g.Floor };
            foreach (var r in g.RoomLooks)
            {
                if (r.Wall != null) walls.Add(r.Wall);
                if (r.Ceiling != null) ceilings.Add(r.Ceiling);
            }
            foreach (var f in g.RoomFloors) floors.Add(f.Material);
            foreach (var set in new[] { walls, ceilings, floors }) set.Remove(null);
            Assert.IsNotEmpty(walls, "walls");
            Assert.IsNotEmpty(ceilings, "ceilings");
            Assert.IsNotEmpty(floors, "floors");

            var off = new List<string>();
            void Hold(Material m, string what, float from, float to)
            {
                float a = Albedo(m);
                if (a < from || a > to) off.Add($"{m.name} ({what}) {a:0.000}, not {from}–{to}");
            }
            foreach (var m in ceilings)
                Hold(m, "ceiling", Named(m, "Concrete") ? 0.25f : 0.68f, 0.9f);
            foreach (var m in walls)
                // (panelling, brick, bare boards and concrete are what they are; a painted or papered wall is pale)
                Hold(m, "wall", Named(m, "PaneledWood") ? 0.05f : Named(m, "Brick", "Planks", "Concrete") ? 0.15f : 0.3f, 0.85f);
            foreach (var m in floors)
                // (a gym's black rubber; polished white stone and glazed white tiles do reflect 0.6)
                Hold(m, "floor", Named(m, "Rubber") ? 0.01f : 0.06f, Named(m, "Marble", "SmallTiles") ? 0.65f : 0.5f);
            Assert.IsEmpty(off, $"{kind}: finishes darker or brighter than real ones (AssetBuilder.Families / Surfaces / StyleKit: their colours)");
        }

        static readonly HouseKind[] AllKinds = System.Enum.GetValues(typeof(HouseKind)).Cast<HouseKind>().Where(k => k != HouseKind.TestRooms).ToArray();

        /// <summary>
        /// Every wall, lower wall, floor and ceiling a house can have is made of something: its own relief (a normal map)
        /// and its own sheen (a mask, not the flat one). The shader lays no gloss pattern of its own since 2026-12-13
        /// (<c>_ShaderSheenOn</c>): a finish on the flat mask is one gloss from wall to wall.
        /// </summary>
        [Test]
        public void EveryRoomFinishHasItsOwnReliefAndSheen([ValueSource(nameof(AllKinds))] HouseKind kind)
        {
            var styles = GameConfig.Load().Styles;
            var g = styles.LookOf(kind).Dress(styles.Default.Geometry);
            var all = new HashSet<Material> { g.Wall, g.CeilingFinish, g.Floor };
            foreach (var r in g.RoomLooks) { all.Add(r.Wall); all.Add(r.Lower); all.Add(r.Ceiling); }
            foreach (var f in g.RoomFloors) all.Add(f.Material);
            all.Remove(null);
            var off = new List<string>();
            foreach (var m in all)
            {
                if (m == null) continue;                                 // (a reference to nothing, as Unity counts it)
                if (m.shader == null) { off.Add($"{m.name}: no shader"); continue; }
                if (m.shader.name != "Stealth/Surface") continue;

                var mask = m.GetTexture("_MetallicGlossMap");
                if (mask == null || mask.name == "mask" && UnityEditor.AssetDatabase.GetAssetPath(mask).Contains("/flat/")) off.Add($"{m.name}: the flat mask");
                if (m.GetTexture("_BumpMap") == null) off.Add($"{m.name}: no normal map");
            }
            Assert.IsEmpty(off, $"{kind}: finishes without a surface of their own (AssetBuilder.Families: Finish / WallPaint / Scan)");
        }

        [Test]
        public void AnOfficeIsAPaleRoom()
        {
            var styles = GameConfig.Load().Styles;
            var g = styles.Default.Geometry;
            Assert.That(Albedo(g.Wall), Is.InRange(0.5f, 0.8f), $"{g.Wall.name}: the style's wall");
            Assert.That(Albedo(g.CeilingFinish), Is.InRange(0.7f, 0.9f), $"{g.CeilingFinish.name}: the style's ceiling");
            Assert.That(Albedo(g.Floor), Is.InRange(0.2f, 0.4f), $"{g.Floor.name}: the style's floor");
        }
    }
}
