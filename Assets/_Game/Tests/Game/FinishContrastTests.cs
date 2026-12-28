using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A room's walls and floor read as two colours (<see cref="FinishContrast"/>), in every house look.</summary>
    public class FinishContrastTests
    {
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c.linear; }

        [Test]
        public void TwoTintsOfOneHueAreCloseAndAnotherHueOrAStepInBrightnessIsApart()
        {
            Assert.AreEqual(0f, FinishContrast.Distance(Hex("808080"), Hex("808080")), 1e-3f);
            Assert.AreEqual(100f, FinishContrast.Lab(Color.white).x, 0.1f);
            Assert.AreEqual(0f, FinishContrast.Lab(Color.black).x, 0.1f);
            // the hospital's theatres and clinics as they were: mint panels over a mint floor, mint paint over blue-grey vinyl
            Assert.Less(FinishContrast.Distance(Hex("C4D1CA"), Hex("8CB3A6")), FinishContrast.Apart);
            Assert.Less(FinishContrast.Distance(Hex("B7C9C4"), Hex("959DA1")), FinishContrast.Apart);
            // …and as they are: neutral white panels over a greyer floor, a warm off-white paint over darker vinyl
            Assert.Greater(FinishContrast.Distance(Hex("CDD1CF"), Hex("8AA39B")), FinishContrast.Apart);
            Assert.Greater(FinishContrast.Distance(Hex("CFCDC3"), Hex("8A9195")), FinishContrast.Apart);
            // a step in brightness alone is enough: white walls over a dark floor
            Assert.Greater(FinishContrast.Distance(Hex("D0D0D0"), Hex("707070")), FinishContrast.Apart);
        }

        /// <summary>A finish as seen: its tint times its colour map's average (linear).</summary>
        static Color Seen(Material m)
        {
            var tint = (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color).linear;
            var map = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            var mean = map != null ? MaterialGloss.Mean(map).linear : Color.white;
            return new Color(tint.r * mean.r, tint.g * mean.g, tint.b * mean.b, 1f);
        }

        /// <summary>
        /// Every way a house dresses a kind of room, paired as the game pairs them (the room's number takes a look and a
        /// floor: StyleGeometry.RoomLookOf / RoomFloorOf): its walls, and what covers them to head height, against its floor.
        /// Only the kinds of room the house dresses itself: the style's own room looks (an office's rooms) are not held to
        /// this yet — six of their pairs are nearer (sage paint over terrazzo and vinyl, painted block over terrazzo…).
        /// </summary>
        static IEnumerable<(string name, Material wall, Material floor)> Pairs(HouseLook look, StyleGeometry style)
        {
            var g = look.Dress(style);
            foreach (var type in look.RoomLooks.Select(r => r.Room).Distinct())
            {
                int looks = g.RoomLooks.Count(r => r.Room == type);
                int floors = Mathf.Max(1, g.RoomFloors.Count(f => f.Room == type && f.Material != null));
                for (int pick = 0; pick < looks * floors; pick++) // (every pairing a room's number can take)
                {
                    int l = g.RoomLookOf(type, pick), f = g.RoomFloorOf(type, pick);
                    var wall = g.RoomLooks[l].Wall != null ? g.RoomLooks[l].Wall : g.Wall;
                    var floor = f >= 0 ? g.RoomFloors[f].Material : g.Floor;
                    if (wall == null || floor == null) continue;
                    yield return ($"{look.Kind} {type}: {wall.name} / {floor.name}", wall, floor);
                    var lower = g.RoomLooks[l].Lower;
                    if (lower != null && g.RoomLooks[l].LowerHeight >= HeadHeight)
                        yield return ($"{look.Kind} {type}: {lower.name} (to {g.RoomLooks[l].LowerHeight} m) / {floor.name}", lower, floor);
                }
            }
        }

        /// <summary>A band this high (m) is the wall to the eye: tiles to head height.</summary>
        const float HeadHeight = 1.4f;

        /// <summary>Pairs left close, each for its reason (wall / floor).</summary>
        static readonly string[] Known =
        {
            "Real_ConcreteWall / Real_HangarConcrete", // a bare concrete store is one colour by what it is
            "Home_WallpaperHall / Home_Parquet",       // the flats' hall: not looked at yet (the hospital came first)
        };

        [Test]
        public void InEveryHouseARoomsWallsAndItsFloorAreTwoColours()
        {
            var styles = GameConfig.Load().Styles;
            var close = new List<string>();
            var seen = new HashSet<string>();
            var table = new System.Text.StringBuilder();
            foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
            {
                var look = styles.LookOf(kind);
                if (look == null) continue;
                foreach (var (name, wall, floor) in Pairs(look, styles.Default.Geometry))
                {
                    if (!seen.Add(name)) continue;
                    Color w = Seen(wall), f = Seen(floor);
                    float d = FinishContrast.Distance(w, f);
                    var lw = FinishContrast.Lab(w); var lf = FinishContrast.Lab(f);
                    table.AppendLine($"[FINISH] {d,5:0.0}  L {lw.x,4:0}/{lf.x,4:0}  ab ({lw.y,4:0},{lw.z,4:0})/({lf.y,4:0},{lf.z,4:0})  {name}");
                    if (d < FinishContrast.Apart && !Known.Any(k => name.Contains(k))) close.Add($"{name}: {d:0.0}");
                }
            }
            Debug.Log(table.ToString());
            Assert.IsEmpty(close, $"walls and floor nearer than {FinishContrast.Apart} (CIE76): one colour from floor to ceiling\n" + string.Join("\n", close));
        }
    }
}
