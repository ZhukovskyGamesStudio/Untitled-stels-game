using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The frames of the doorways and openings (casings, arches) and the reveals that line their sides.
    /// </summary>
    public static class OpeningDecor
    {
        internal static void PlanOpening(List<DecorPiece> list, WallOpening o, StyleGeometry g, LevelLayout layout = null)
        {
            // a vent and a squeeze slot carry their own frames (Level/VentFrame, Level/SqueezeFrame): a door trim would clash with them
            if (o.Vent || o.Squeeze || o.Vault || o.Exterior || g.Doors == DoorTrim.None) return; // the vault: its ring
            var n = new Vector3(-o.Along.z, 0f, o.Along.x);
            foreach (var side in new[] { n, -n })
            {
                var at = o.Center + side * (T / 2f);
                var rot = Quaternion.LookRotation(side);
                var scale = new Vector3(o.Width / 1.6f, 1f, 1f); // the kit is modelled for a 1.6 m doorway
                switch (g.Doors)
                {
                    case DoorTrim.Casing:
                        list.Add(new DecorPiece { Kind = DecorKind.Casing, Position = at, Rotation = rot, Scale = scale });
                        break;
                    case DoorTrim.SteelFrame:
                        // (jambs of one width whatever the doorway's: only the head is stretched)
                        foreach (float s in new[] { -1f, 1f })
                            list.Add(new DecorPiece { Kind = DecorKind.FrameJamb, Position = at + o.Along * (s * (o.Width / 2f + FrameFace / 2f)), Rotation = rot, Scale = Vector3.one });
                        list.Add(new DecorPiece { Kind = DecorKind.FrameHead, Position = at, Rotation = rot, Scale = new Vector3(o.Width + 2f * FrameFace, 1f, 1f) });
                        break;
                    case DoorTrim.Arch:
                        // its spandrels are wall: the finish of the room on this side (two rooms, two papers, each its own half)
                        list.Add(new DecorPiece { Kind = DecorKind.Arch, Position = at, Rotation = rot, Scale = scale, Variant = Mathf.Max(0, WallFaceDecor.SideFinish(o, side, g, layout).upper) });
                        goto case DoorTrim.Pilasters;
                    case DoorTrim.Pilasters:
                        foreach (float s in new[] { -1f, 1f })
                            list.Add(new DecorPiece
                            {
                                // full height, or up to the cornice that then runs over its capital
                                Kind = DecorKind.Pilaster, Position = at + o.Along * (s * (o.Width / 2f + PilasterOffset)), Rotation = rot,
                                Scale = new Vector3(1f, (g.Crown ? LevelMetrics.WallHeight - CrownDrop : LevelMetrics.WallHeight) / PilasterHeight, 1f),
                            });
                        break;
                }
            }
        }

        /// <summary>
        /// The wall's finish carried into a doorway: both reveals and the head, across the wall's thickness, so the opening
        /// reads as cut into the same wall instead of a bare block between two papered faces. Each half of the thickness
        /// takes the finish of the room on its side (with its band of tiles), so a doorway between a tiled restroom and a
        /// papered corridor meets in the middle of the wall like a real one. Vents have their lining.
        /// </summary>
        internal static void PlanReveals(List<DecorPiece> list, WallOpening o, StyleGeometry g, LevelLayout layout = null)
        {
            if (o.Vent || o.Exterior || o.Vault) return; // the vault's steel sleeve lines its bore
            float w = o.Width, h = o.Height;
            const float lift = FinishLift, half = T / 2f;
            var n = new Vector3(-o.Along.z, 0f, o.Along.x);
            // the texture runs across the wall by the world (Across), like an arch's soffit over it (MeshBatcher.Project)
            var across = Across(o.Along);
            foreach (var side in new[] { n, -n })
            {
                var (upper, lower, split) = WallFaceDecor.SideFinish(o, side, g, layout);
                foreach (float s in new[] { -1f, 1f })
                {
                    // the reveal at the +s end faces back into the opening (−s along the wall); this side's half of it
                    var c = o.Center + o.Along * (s * (w / 2f - lift)) + side * (half / 2f);
                    float sign = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, o.Along * s), across));
                    void Band(int variant, float y0, float y1)
                    {
                        if (variant < 0 || y1 - y0 < 0.02f) return;
                        var at = c + Vector3.up * ((y0 + y1) / 2f);
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.WallFinish, Position = at, Rotation = Quaternion.LookRotation(o.Along * s), Variant = variant,
                            Scale = new Vector3(half, y1 - y0, 1f), Surface = new Vector4(half * sign, y1 - y0, Vector3.Dot(at, across) - sign * half / 2f, y0),
                        });
                    }
                    if (lower >= 0) { Band(lower, 0f, Mathf.Min(split, h)); Band(upper, Mathf.Min(split, h), h); }
                    else Band(upper, 0f, h);
                }
                if (upper >= 0)
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.WallFinish, Position = o.Center + side * (half / 2f) + Vector3.up * (h - lift), Variant = upper,
                        Rotation = Quaternion.LookRotation(Vector3.up, o.Along), Scale = new Vector3(half, w, 1f), Surface = new Vector4(half, w, 0f, h),
                    });
            }
        }
    }
}
