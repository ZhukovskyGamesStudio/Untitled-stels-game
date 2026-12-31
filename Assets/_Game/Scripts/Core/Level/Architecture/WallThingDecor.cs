using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// Things hung on the walls for the look of it (clocks, boards, extinguishers…), off the switches and what is already mounted.
    /// </summary>
    public static class WallThingDecor
    {
        /// <summary>
        /// What people hang on their walls (<see cref="WallThings"/>: prints, certificates, calendars, signs, a thermostat, a
        /// grille by the floor), by whose house it is and what the room is for; from the house seed. Only on walls from the
        /// floor to the ceiling, clear of windows, of the ends of the wall (door frames, corners), of what is mounted or
        /// stands tall there, of posters and of each other, and above a tiled or panelled band.
        /// </summary>
        internal static IEnumerable<bool> PlanThings(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            var mounted = Mounted(shell, layout);
            var low = new List<(int, Rect)>();                 // anything standing there hides a grille by the floor
            foreach (var p in shell.Props) low.Add((p.Floor, p.Area));
            var posters = new List<DecorPiece>();
            foreach (var p in list) if (p.Kind == DecorKind.Poster) posters.Add(p);
            foreach (var f in shell.Walls.ToArray())
            {
                yield return true;
                if (f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f || f.Length < 1.4f || WallFaceDecor.InVault(f, layout)) continue;
                var room = DecorLooks.RoomOf(f, layout);
                if (room == null || TheoristFlat.Pinned(layout, room)) continue; // (his walls are pinned over: TheoristFlat)
                // (a stream a wall: with one for the house every picture jumped when a wall was broken in play)
                var at = (f.A + f.B) / 2f + f.Normal * 0.2f;
                var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.WallThings, LevelRandom.Mix(Mathf.RoundToInt(at.x * 20f), Mathf.RoundToInt(at.y * 20f), Mathf.RoundToInt(at.z * 20f))));
                // (the basement has no signs, plans or thermostats: bare concrete — LevelLayout.InBasement)
                var choice = layout.InBasement(room) ? System.Array.Empty<WallThing>() : WallThings.For(layout.PlanKind, room.Type);
                int n = choice.Length == 0 ? 0 : Count(rng, g.ThingChance * f.Length / 4f);
                if (n == 0) continue;
                int k = g.RoomLooks != null && g.RoomLooks.Length > 0 ? g.RoomLookOf(DecorLooks.LookType(room, layout), DecorLooks.LookPick(room, layout)) : -1;
                float band = k >= 0 && g.RoomLooks[k].Lower != null ? g.RoomLooks[k].LowerHeight : 0f;
                // (a hospital corridor's band has its department's stripe over it: nothing hangs across that either)
                float clear = room.Type == RoomType.Corridor && layout.PlanKind == HouseKind.Hospital ? StripeTo + 0.02f : 0.08f;
                var holes = WindowHoles(f, shell);
                var taken = new List<(float a, float b)>();
                for (int i = 0; i < n; i++)
                {
                    var thing = choice[rng.Next(choice.Length)];
                    var size = WallThings.Size(thing);
                    float half = size.x / 2f, yc = WallThings.Height(thing);
                    float margin = half + 0.4f;
                    if (f.Length < 2f * margin + 0.05f) continue;
                    float u = rng.Range(margin, f.Length - margin);
                    bool floorLevel = yc < 1f;
                    // on the band or above it, never across its top edge (a rail runs there)
                    if (band > 0f && yc - size.y / 2f < band + clear && yc + size.y / 2f > band - 0.08f) continue;
                    if (Inside(holes, u, half + 0.1f) || Inside(taken, u, half + 0.25f)) continue;
                    var piece = new DecorPiece
                    {
                        Kind = DecorKind.WallThing, Variant = (int)thing, Rotation = Quaternion.LookRotation(f.Normal),
                        Position = f.At(u) + f.Normal * 0.008f + Vector3.up * yc, Scale = new Vector3(size.x, size.y, 1f),
                    };
                    if (CoversMounted(piece, f, floorLevel ? low : mounted)) continue;
                    bool onPoster = false;
                    foreach (var p in posters)
                        if (Mathf.Abs(p.Position.y - piece.Position.y) < 1.2f && Vector3.Dot(p.Rotation * Vector3.forward, f.Normal) < -0.9f &&
                            (new Vector2(p.Position.x, p.Position.z) - new Vector2(piece.Position.x, piece.Position.z)).magnitude < half + 0.6f) onPoster = true;
                    if (onPoster) continue;
                    taken.Add((u - half, u + half));
                    piece.Scale = Vector3.one;                 // (the size above was for the checks: the model has its own)
                    list.Add(piece);
                }
            }
        }

        /// <summary>What hangs on the walls or stands tall against them, as floor plan rectangles: no poster under or behind it.</summary>
        internal static List<(int floor, Rect area)> Mounted(LevelShell shell, LevelLayout layout)
        {
            var list = new List<(int, Rect)>();
            foreach (var p in shell.Props)
                if (PropFootprints.OnWall.Contains(p.Kind) || PropFootprints.Tall.Contains(p.Kind)) list.Add((p.Floor, p.Area));
            void Spot(Vector3 at, float half) => list.Add((LevelLayout.FloorOf(at.y), new Rect(at.x - half, at.z - half, 2f * half, 2f * half)));
            foreach (var s in UtilityPlan.SwitchSpots(layout, shell)) Spot(s.Position, 0.08f);
            foreach (var (at, _) in UtilityPlan.PanelSpots(layout, shell)) Spot(at, 0.36f);
            foreach (var p in RoomPlates.Of(layout)) if (!p.Over) Spot(p.Position, RoomPlates.HalfWidth);
            if (Wayfinding.Of(layout) is { } ways) foreach (var p in ways.Plates) Spot(p.Position, Wayfinding.PlateHalfWidth);
            foreach (var spawn in layout.RobotSpawns) if (spawn.Kind == RobotKind.LiveFloor) Spot(spawn.Position, LiveFloorPlan.BoxHalf + 0.06f);
            // what the house puts on its walls besides (the vault's consoles with their levers and lock display), and the
            // flights of stairs that run along a wall (a poster there was half behind the steps)
            foreach (var c in layout.VaultConsoles) Spot(c.position, 0.6f);
            foreach (var s in layout.Stairs) list.Add((s.Floor, StairHoles.StairArea(s, 0.2f)));
            return list;
        }

        internal static bool CoversMounted(DecorPiece p, WallFace f, List<(int floor, Rect area)> mounted)
        {
            // the strip of floor in front of the poster, half a metre out of the wall
            float half = p.Scale.x / 2f;
            var a = p.Position - f.Along * half - f.Normal * 0.05f;
            var b = p.Position + f.Along * half + f.Normal * 0.45f;
            var strip = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            foreach (var (floor, area) in mounted)
                if (floor == f.Floor && area.Overlaps(strip)) return true;
            return false;
        }
    }
}
