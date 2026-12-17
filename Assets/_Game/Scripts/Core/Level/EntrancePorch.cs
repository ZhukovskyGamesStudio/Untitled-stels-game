using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The canopies over a hospital's street doors (pure, from the house's seed: <see cref="Salt.Porch"/>), so the building is
    /// read from the street: over the main entrance a concrete slab on posts, a steel and glass roof, a stone portal or a
    /// coloured fascia, with a lit cross above and downlights under it; over the ambulances' door a red band, a forecourt
    /// and a drive to the street with an ambulance on it. On the building line it hangs shallow over the pavement, in a
    /// forecourt it stands deep on posts. Boxes and the street's own models into the city's lists, as the rest of the yard
    /// (<see cref="YardPlan"/>); posts keep off the paths and the doors' aprons.
    /// </summary>
    internal static class EntrancePorch
    {
        enum Style { Slab, Glass, Portal, Fascia }

        const float Res = HousePlan.Res;
        /// <summary>The soffit over the doors (2.3 m of door and its frame) and the wall's outer face off the raster's line, metres.</summary>
        const float Soffit = 2.85f, Face = 0.14f;
        /// <summary>The cross of light over the canopy: its middle and its size (under the next floor's windows), metres.</summary>
        const float CrossAt = 3.95f, CrossSize = 0.78f;
        /// <summary>How deep a canopy is on the building line and in a forecourt, metres.</summary>
        const float Shallow = 2.2f, Deep = 4.6f, DeepEmergency = 5.5f;
        /// <summary>The paved forecourt before a main entrance's canopy, metres.</summary>
        const float Court = 7f;
        /// <summary>The way an ambulance drives in, metres wide.</summary>
        const float DriveWide = 3.5f;

        static readonly CitySlot[] Bands = { CitySlot.CarWhite, CitySlot.CarBlue, CitySlot.CarGreen, CitySlot.Wood, CitySlot.Frame, CitySlot.CarSilver };

        /// <summary>One canopy's own frame: u along the wall, v out of it, from the middle of its doors.</summary>
        readonly struct Place
        {
            public readonly Vector2 At, Out, Along;
            public Place(Vector2 at, Vector2 o) { At = at; Out = o; Along = new Vector2(-o.y, o.x); }
            public Vector2 P(float u, float v) => At + Along * u + Out * v;
            public Rect R(float u0, float u1, float v0, float v1)
            {
                var a = P(u0, v0); var b = P(u1, v1);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
        }

        /// <summary>Every canopy of a site; returns how many real lamps it lit. After the paths, before the car parks and the lawns.</summary>
        internal static int Build(Yard y, YardSite site, City c)
        {
            int lit = 0;
            foreach (var kind in new[] { StreetDoor.Main, StreetDoor.Emergency })
            {
                var doors = site.Doors.FindAll(d => d.Street == kind);
                if (doors.Count == 0) continue;
                var mid = Vector2.zero;
                float half = 0f;
                foreach (var d in doors) mid += d.At / doors.Count;
                foreach (var d in doors) half = Mathf.Max(half, (d.At - mid).magnitude + d.Width / 2f);
                lit += Canopy(y, site, c, new Place(mid, doors[0].Out), half, kind == StreetDoor.Emergency);
            }
            return lit;
        }

        static int Canopy(Yard y, YardSite site, City c, Place p, float doorHalf, bool emergency)
        {
            var rng = new System.Random(LevelRandom.Mix(site.Seed, Salt.Porch, emergency ? 1 : 0));
            var style = emergency ? (rng.Next(2) == 0 ? Style.Slab : Style.Fascia) : (Style)rng.Next(4);
            var band = emergency ? CitySlot.CarRed : Bands[rng.Next(Bands.Length)];
            float side = 0.9f + 0.5f * rng.Next(4);
            float room = Room(y, p);
            bool street = room < 2.5f; // on the building line (or a step behind it): it hangs over the pavement
            float depth = street ? (style == Style.Portal ? 1.3f : Shallow) : Mathf.Min(room, (emergency ? DeepEmergency : Deep) - 0.5f * rng.Next(3));
            // as wide as the straight wall behind it and the free ground before it let it be
            float half = doorHalf + 0.3f;
            bool Fits(float w) => Clear(y, site, p, w + (style == Style.Portal ? PortalOver : 0f), depth, street);
            while (depth > 1f && !Fits(half)) // (a wing's corner beside wide doors)
            {
                depth -= Res;
                if (depth <= 1f && style == Style.Portal) (style, depth) = (Style.Slab, street ? Shallow : Mathf.Min(room, Deep)); // (no room for its stone legs: a plain one)
            }
            if (!Fits(half)) return 0;
            for (float w = half + 0.25f; w <= doorHalf + side + 1e-3f; w += 0.25f)
            {
                if (!Fits(w)) break;
                half = w;
            }
            Keep(y, p.R(-half, half, 0f, depth));
            if (street) ClearPavement(c, p.R(-half - 0.3f, half + 0.3f, 0f, depth + 0.3f));

            void Box(float u0, float u1, float v0, float v1, float y0, float y1, CitySlot sides, CitySlot top)
            {
                var r = p.R(u0, u1, v0, v1);
                c.Boxes.Add(new CityBox(new Vector3(r.xMin, y0, r.yMin), new Vector3(r.xMax, y1, r.yMax), sides, top));
            }
            bool Post(float u, float v, float size, CitySlot slot)
            {
                var r = p.R(u - size / 2f, u + size / 2f, v - size / 2f, v + size / 2f);
                var probe = new Rect(r.xMin - 0.05f, r.yMin - 0.05f, r.width + 0.1f, r.height + 0.1f);
                foreach (var a in y.Aprons) if (a.Overlaps(probe)) return false;
                foreach (var t in y.Things) if (t.Overlaps(probe)) return false;
                foreach (var q in new[] { probe.min, probe.max - Vector2.one * 1e-3f, new Vector2(probe.xMin, probe.yMax - 1e-3f), new Vector2(probe.xMax - 1e-3f, probe.yMin) })
                    if (y.At(q) is YardCell.Out or YardCell.House || OnPath(y, q)) return false;
                Box(u - size / 2f, u + size / 2f, v - size / 2f, v + size / 2f, CityPlan.WalkTop, Soffit + 0.02f, slot, slot);
                YardPlan.Thing(y, c, r, CityPlan.WalkTop, Soffit);
                return true;
            }

            float top;
            switch (style)
            {
                case Style.Glass:
                {
                    // a steel frame with rafters, a sheet of glass on it
                    top = Soffit + 0.21f;
                    Box(-half, half, depth - 0.12f, depth, Soffit, Soffit + 0.16f, CitySlot.Frame, CitySlot.Frame);
                    Box(-half, half, Face, Face + 0.1f, Soffit, Soffit + 0.16f, CitySlot.Frame, CitySlot.Frame);
                    int bays = Mathf.Max(2, Mathf.RoundToInt(2f * half / 1.3f));
                    for (int k = 0; k <= bays; k++)
                    {
                        float u = Mathf.Lerp(-half + 0.05f, half - 0.05f, k / (float)bays);
                        Box(u - 0.05f, u + 0.05f, Face + 0.1f, depth - 0.12f, Soffit + 0.02f, Soffit + 0.15f, CitySlot.Frame, CitySlot.Frame);
                    }
                    Box(-half - 0.1f, half + 0.1f, Face, depth + 0.1f, Soffit + 0.17f, top, CitySlot.Glass, CitySlot.Glass);
                    Box(-half, half, depth, depth + 0.03f, Soffit - 0.02f, Soffit + 0.16f, band, band);
                    break;
                }
                case Style.Portal:
                {
                    // a deep stone frame round the doors
                    top = Soffit + 0.75f;
                    Box(-half - PortalOver, half + PortalOver, Face, depth, Soffit, top, CitySlot.Stone, CitySlot.Concrete);
                    Box(-half - 0.55f, half + 0.55f, Face, depth + 0.1f, top, top + 0.12f, CitySlot.Stone, CitySlot.Stone);
                    Box(-half * 0.8f, half * 0.8f, depth, depth + 0.04f, Soffit + 0.22f, top - 0.2f, band, band);
                    top += 0.12f;
                    break;
                }
                case Style.Fascia:
                {
                    // a thin roof behind a tall coloured band on three sides, a wooden soffit
                    top = Soffit + 0.6f;
                    Box(-half + 0.08f, half - 0.08f, Face, depth - 0.08f, Soffit + 0.1f, Soffit + 0.28f, CitySlot.Wood, CitySlot.Roof);
                    Box(-half, half, depth - 0.08f, depth, Soffit - 0.02f, top, band, CitySlot.Metal);
                    foreach (float s in new[] { -1f, 1f }) Box(s * half, s * (half - 0.08f), Face, depth - 0.08f, Soffit - 0.02f, top, band, CitySlot.Metal);
                    break;
                }
                default:
                {
                    top = Soffit + 0.34f;
                    Box(-half, half, Face, depth, Soffit, top, CitySlot.Concrete, CitySlot.Roof);
                    Box(-half, half, depth, depth + 0.03f, Soffit + 0.06f, top - 0.06f, band, band);
                    break;
                }
            }
            // what carries it: posts under the outer corners (and the middle of a wide one), else brackets to the wall
            bool posts = false;
            if (!street)
            {
                float size = style == Style.Glass ? 0.14f : style == Style.Portal ? 0.5f : 0.32f;
                var slot = style == Style.Glass ? CitySlot.Frame : style == Style.Portal ? CitySlot.Stone : style == Style.Fascia ? CitySlot.Metal : CitySlot.Concrete;
                foreach (float s in new[] { -1f, 1f })
                    for (float u = half - size / 2f - 0.1f; u > doorHalf * 0.5f; u -= 0.5f)
                        if (Post(s * u, depth - size / 2f - 0.15f, size, slot)) { posts = true; break; }
            }
            if (!posts)
                foreach (float s in new[] { -1f, 1f })
                {
                    float u = s * (half - 0.12f);
                    if (style == Style.Portal) Box(s * half, s * (half + PortalOver), Face, 0.55f, CityPlan.WalkTop, Soffit, CitySlot.Stone, CitySlot.Stone);
                    else Box(u - 0.04f, u + 0.04f, Face, Mathf.Min(depth - 0.2f, 1.5f), Soffit - 0.14f, Soffit, CitySlot.Frame, CitySlot.Frame);
                }
            // the downlights, and the cross over it
            float glow = style == Style.Fascia ? Soffit + 0.1f : Soffit;
            int lights = Mathf.Max(2, Mathf.RoundToInt(2f * half / 2f));
            for (int row = 0; row < (depth > 3.4f ? 2 : 1); row++)
                for (int k = 0; k < lights; k++)
                {
                    float u = Mathf.Lerp(-half, half, (k + 0.5f) / lights), v = depth > 3.4f ? (row == 0 ? 1.2f : depth - 1.1f) : depth / 2f + 0.1f;
                    Box(u - 0.15f, u + 0.15f, v - 0.15f, v + 0.15f, glow - 0.025f, glow + 0.005f, CitySlot.LampGlow, CitySlot.LampGlow);
                }
            Cross(Box, Mathf.Max(CrossAt, top + CrossSize / 2f + 0.15f), emergency ? CitySlot.CarRed : rng.Next(2) == 0 ? CitySlot.CarGreen : CitySlot.CarBlue,
                rng.Next(2) == 0 ? 0f : (rng.Next(2) == 0 ? 1f : -1f) * (half - CrossSize * 0.7f));

            if (emergency) Ambulance(y, c, p, doorHalf, half, depth, room, rng);
            else if (!street)
            {
                // the forecourt before it is paved the width of the canopy: no tree hides the way in from the street
                Keep(y, p.R(-half, half, depth, Mathf.Min(room, depth + Court)));
                Outside(y, c, p, half, depth, rng);
            }
            // a lamp of its own only where its pool of light keeps off the house (as every lamp of the yard)
            float pool = Soffit * Mathf.Tan(YardPlan.LampCone / 2f * Mathf.Deg2Rad);
            var under = p.P(0f, depth - 0.4f);
            var cell = y.CellOf(under);
            if (street || y.WallAt(cell.x, cell.y) * Res < pool + 1f) return 0;
            c.Lamps.Add(new Vector3(under.x, CityPlan.WalkTop + Soffit - 0.05f, under.y));
            return 1;
        }

        static bool OnPath(Yard y, Vector2 q)
        {
            var cell = y.CellOf(q);
            foreach (var line in y.Paths)
                foreach (var at in line)
                    if (Mathf.Max(Mathf.Abs(at.x - cell.x), Mathf.Abs(at.y - cell.y)) <= 1) return true;
            return false;
        }

        /// <summary>The stone portal goes past its opening on each side, metres.</summary>
        const float PortalOver = 0.45f;

        /// <summary>How far out of the doors the plot's ground goes on free, metres (0: the doors open onto the pavement).</summary>
        static float Room(Yard y, Place p)
        {
            float v = 0f;
            while (v < 40f)
            {
                foreach (float u in new[] { -0.75f, 0.25f, 0.75f })
                    if (y.At(p.P(u, v + Res / 2f)) is YardCell.Out or YardCell.House) return v;
                v += Res;
            }
            return v;
        }

        /// <summary>Whether a canopy of this half width has the house's straight wall behind it and none of the house under it, nor (off the street) ground beyond the plot.</summary>
        static bool Clear(Yard y, YardSite site, Place p, float half, float depth, bool street)
        {
            bool House(Vector2 q)
            {
                int x = Mathf.FloorToInt((q.x - site.House.xMin) / Res), z = Mathf.FloorToInt((q.y - site.House.yMin) / Res);
                return x >= 0 && z >= 0 && x < site.Built.GetLength(0) && z < site.Built.GetLength(1) && site.Built[x, z];
            }
            foreach (float s in new[] { -1f, 1f })
            {
                if (!House(p.P(s * (half - 0.05f), -Res / 2f))) return false;
                for (float v = Res / 2f; v < depth + 0.15f; v += Res / 2f)
                {
                    var q = p.P(s * (half + 0.1f), v);
                    if (House(q) || !street && v < depth && y.At(q) == YardCell.Out) return false;
                }
            }
            return true;
        }

        /// <summary>The ground under a canopy is paved as the doors' aprons: no lawn, no car park.</summary>
        static void Keep(Yard y, Rect r)
        {
            for (int j = 0; j < y.NZ; j++)
                for (int i = 0; i < y.NX; i++)
                    if (y.At(i, j) == YardCell.Paving && r.Contains(y.Centre(i, j))) y.Set(i, j, YardCell.Apron);
        }

        /// <summary>The street's lamps, trees and benches make way for a canopy over the pavement (a tree with its crown).</summary>
        static void ClearPavement(City c, Rect r)
        {
            const float crown = 1.8f;
            c.Props.RemoveAll(q =>
            {
                if (!CityPlan.OnPavement(q.Kind)) return false;
                bool tree = q.Kind is CityPropKind.TreeA or CityPropKind.TreeB or CityPropKind.TreeC;
                float more = tree ? crown : 0.6f;
                var at = new Vector2(q.Position.x, q.Position.z);
                if (at.x < r.xMin - more || at.x > r.xMax + more || at.y < r.yMin - more || at.y > r.yMax + more) return false;
                c.Solids.RemoveAll(b => b.size.x < 4f && b.size.z < 4f && Mathf.Abs(b.center.x - at.x) < 0.3f && Mathf.Abs(b.center.z - at.y) < 0.3f);
                if (q.Kind == CityPropKind.Lamp) c.Lamps.RemoveAll(l => new Vector2(l.x - at.x, l.z - at.y).magnitude < 2f);
                return true;
            });
        }

        /// <summary>A lit cross on a coloured board on the facade: a hospital in every language.</summary>
        static void Cross(System.Action<float, float, float, float, float, float, CitySlot, CitySlot> box, float at, CitySlot board, float u)
        {
            const float b = CrossSize / 2f, arm = CrossSize * 0.39f, thick = CrossSize * 0.12f;
            box(u - b, u + b, Face, Face + 0.1f, at - b, at + b, board, board);
            float v0 = Face + 0.1f, v1 = Face + 0.14f;
            box(u - thick, u + thick, v0, v1, at - arm, at + arm, CitySlot.LampGlow, CitySlot.LampGlow);
            box(u - arm, u - thick, v0, v1, at - thick, at + thick, CitySlot.LampGlow, CitySlot.LampGlow);
            box(u + thick, u + arm, v0, v1, at - thick, at + thick, CitySlot.LampGlow, CitySlot.LampGlow);
        }

        /// <summary>Before a main entrance in its forecourt: planters or bollards beside the way in, a bench under the canopy.</summary>
        static void Outside(Yard y, City c, Place p, float half, float depth, System.Random rng)
        {
            bool planters = rng.Next(2) == 0;
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < (planters ? 1 : 2); k++)
                {
                    float size = planters ? 1.1f : 0.22f;
                    var at = p.P(s * (half - 0.2f - k * 1.3f), depth + 0.9f);
                    var foot = new Rect(at - Vector2.one * (size / 2f), Vector2.one * size);
                    if (!y.Free(foot) || y.Aprons.Exists(a => a.Overlaps(foot))) continue;
                    c.Props.Add(new CityProp(planters ? CityPropKind.Planter : CityPropKind.Bollard, new Vector3(at.x, CityPlan.WalkTop, at.y), FlatMath.Yaw(p.Out), Vector3.one));
                    YardPlan.Thing(y, c, foot, CityPlan.WalkTop, planters ? 0.8f : 0.95f);
                    Keep(y, new Rect(foot.min - Vector2.one * 0.5f, foot.size + Vector2.one));
                }
        }

        /// <summary>
        /// The ambulance before its door where the forecourt has the room: beside the way in, its back to the door (else along
        /// the wall), white with a light bar; and the drive it came by, straight to the street.
        /// </summary>
        static void Ambulance(Yard y, City c, Place p, float doorHalf, float half, float depth, float room, System.Random rng)
        {
            float length = CityPlan.CarLength(CityPropKind.Van);
            const float wide = 2f;
            float first = rng.Next(2) == 0 ? 1f : -1f;
            bool parked = false;
            foreach (bool along in new[] { false, true })
                foreach (float s in new[] { first, -first })
                    for (int more = 0; more < 5 && !parked; more++)
                    {
                        float u = s * (doorHalf + 0.6f + more * 0.5f + (along ? length : wide) / 2f), v = 1.2f + (along ? wide : length) / 2f;
                        var foot = along ? p.R(u - length / 2f, u + length / 2f, v - wide / 2f, v + wide / 2f) : p.R(u - wide / 2f, u + wide / 2f, v - length / 2f, v + length / 2f);
                        if (v + (along ? wide : length) / 2f > room || !FreeForCar(y, foot)) continue;
                        parked = true;
                        var forward = along ? p.Along * s : p.Out;
                        var at = p.P(u, v);
                        c.Props.Add(new CityProp(CityPropKind.Van, new Vector3(at.x, YardPlan.PathTop, at.y), FlatMath.Yaw(forward), Vector3.one, CitySlot.CarWhite));
                        LightBar(c, new Place(at, forward));
                        Keep(y, foot);
                        YardPlan.Thing(y, c, foot, YardPlan.PathTop, 2f);
                    }
            // the drive: from the canopy's edge to the plot's, where it runs out onto the street or the alley
            for (float v = depth + Res / 2f; v < room; v += Res)
                for (float u = -DriveWide / 2f + Res / 2f; u < DriveWide / 2f; u += Res)
                {
                    var cell = y.CellOf(p.P(u, v));
                    if (y.At(cell.x, cell.y) is YardCell.Paving or YardCell.Path) y.Set(cell.x, cell.y, YardCell.Drive); // (one walks in along it too)
                }
        }

        static bool FreeForCar(Yard y, Rect foot)
        {
            foreach (var t in y.Things) if (t.Overlaps(foot)) return false;
            foreach (var a in y.Aprons) if (a.Overlaps(foot)) return false;
            for (float x = foot.xMin + 0.05f; x < foot.xMax; x += 0.45f)
                for (float z = foot.yMin + 0.05f; z < foot.yMax; z += 0.45f)
                {
                    var q = new Vector2(x, z);
                    if (y.At(q) is YardCell.Out or YardCell.House || OnPath(y, q)) return false;
                }
            return true;
        }

        /// <summary>A blue and red light bar on the van's roof and a red stripe along its box (street.py m_van: the roof at 1.99 m).</summary>
        static void LightBar(City c, Place van)
        {
            void Box(float u0, float u1, float v0, float v1, float y0, float y1, CitySlot s)
            {
                var r = van.R(u0, u1, v0, v1);
                c.Boxes.Add(new CityBox(new Vector3(r.xMin, y0, r.yMin), new Vector3(r.xMax, y1, r.yMax), s, s));
            }
            float roof = YardPlan.PathTop + 1.98f;
            Box(-0.6f, -0.12f, 0.2f, 0.38f, roof, roof + 0.13f, CitySlot.CarBlue);
            Box(-0.12f, 0.12f, 0.2f, 0.38f, roof, roof + 0.1f, CitySlot.LampGlow);
            Box(0.12f, 0.6f, 0.2f, 0.38f, roof, roof + 0.13f, CitySlot.TailLight);
            foreach (float s in new[] { -1f, 1f }) Box(s * 0.8f, s * 0.825f, -2.2f, 0.3f, 1.35f, 1.55f, CitySlot.CarRed);
        }
    }
}
