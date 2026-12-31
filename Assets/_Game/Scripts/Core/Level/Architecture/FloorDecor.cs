using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;
using static Stealth.Level.DecorGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The floors' finishes room by room and the threshold strips in the doorways where two floors (or two zones) meet.
    /// </summary>
    public static class FloorDecor
    {
        /// <summary>
        /// The floor finish with rooms of their own (<see cref="StyleGeometry.RoomFloors"/>): every cell of the slabs
        /// takes the floor of the room on it (pockets and stair landings that of the style), merged into rectangles per
        /// floor material; <see cref="DecorPiece.Variant"/> = 0 the style's floor, k + 1 its k-th room floor.
        /// </summary>
        internal static IEnumerable<bool> PlanFloors(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            const int vaultCell = -2;
            var plan = layout.Plan;
            for (int f = 0; f < layout.Floors; f++)
            {
                var slabs = new List<FloorRect>();
                foreach (var r in shell.Floors) if (r.Floor == f) slabs.Add(r);
                if (slabs.Count == 0) continue;
                float y = slabs[0].Y;
                var kind = new int[plan.NX, plan.NZ];
                var used = new HashSet<int>();
                for (int x = 0; x < plan.NX; x++)
                {
                    yield return true;
                    for (int z = 0; z < plan.NZ; z++)
                    {
                        var c = HousePlan.CellCenter(x, z);
                        bool slab = false;
                        foreach (var r in slabs)
                            if (c.x > r.Min.x && c.x < r.Max.x && c.y > r.Min.y && c.y < r.Max.y) { slab = true; break; }
                        if (!slab) { kind[x, z] = -1; continue; }
                        // a pocket behind a slanted or round wall belongs to its room: the wall cuts its cells at an angle, and
                        // the half on the room's side must have the room's floor (the style's floor showed there as a saw edge)
                        int id = plan.KindAt(f, x, z) is CellKind.Room or CellKind.Pocket ? plan.IdAt(f, x, z) : -1;
                        int k = id >= 0 && id == layout.VaultRoom ? vaultCell
                            : id >= 0 && id < plan.Rooms.Count ? g.RoomFloorOf(DecorLooks.LookType(plan.Rooms[id], layout), DecorLooks.LookPick(plan.Rooms[id], layout)) + 1 : 0;
                        kind[x, z] = k;
                        used.Add(k);
                    }
                }
                foreach (int k in used)
                {
                    yield return true;
                    if (k == 0 && g.Floor == null) continue; // the style keeps the bare slab
                    foreach (var cells in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => kind[x, z] == k))
                    {
                        float x0 = cells.xMin * HousePlan.Res, x1 = cells.xMax * HousePlan.Res, z0 = cells.yMin * HousePlan.Res, z1 = cells.yMax * HousePlan.Res;
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.FloorFinish, Variant = k == vaultCell ? 0 : k, Vault = k == vaultCell,
                            Position = new Vector3((x0 + x1) / 2f, y + 0.008f, (z0 + z1) / 2f),
                            Rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            Scale = new Vector3(x1 - x0, z1 - z0, 1f),
                            Surface = new Vector4(x1 - x0, z1 - z0, x0, z0),
                        });
                    }
                }
            }
        }

        /// <summary>Which floor finish a room has in this style (−1 none, −2 the vault's plate, 0 the style's, k + 1 its k-th room floor).</summary>
        internal static int FloorKindOf(PlanRoom room, LevelLayout layout, StyleGeometry g)
        {
            if (room == null) return -1;
            if (room.Id == layout.VaultRoom) return -2;
            int k = g.RoomFloorOf(DecorLooks.LookType(room, layout), DecorLooks.LookPick(room, layout)) + 1;
            return k == 0 && g.Floor == null ? -1 : k;
        }

        /// <summary>Thickness of a threshold strip over the floor finish, metres (nearly flat, like a real one).</summary>
        public const float ThresholdLift = 0.014f;

        /// <summary>
        /// Threshold strips: where a doorway joins two rooms with different floors (carpet to tiles, parquet to rubber), a
        /// flat metal strip over the joint, the opening's width, across the wall and a few centimetres into each room.
        /// </summary>
        internal static void PlanThresholds(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            if (layout.Plan == null) return;
            foreach (var o in shell.Openings)
            {
                if (o.Vent || o.Squeeze || o.Exterior || o.Vault) continue;
                var n = new Vector3(-o.Along.z, 0f, o.Along.x);
                var a = layout.Plan.RoomAt(o.Center + n * 0.6f + Vector3.up * 0.5f);
                var b = layout.Plan.RoomAt(o.Center - n * 0.6f + Vector3.up * 0.5f);
                if (a == null || b == null || a == b || (FloorKindOf(a, layout, g) == FloorKindOf(b, layout, g) && !ZoneEdge(layout, a.Id, b.Id))) continue;
                float w = o.Width, d = T + 0.1f;
                var c = o.Center + Vector3.up * ThresholdLift;
                list.Add(new DecorPiece
                {
                    Kind = DecorKind.FloorFinish, Threshold = true,
                    Position = c, Rotation = Quaternion.LookRotation(Vector3.down, o.Along),
                    Scale = new Vector3(d, w, 1f), Surface = new Vector4(d, w, 0f, 0f),
                });
            }
        }

        /// <summary>
        /// A lower band that runs down to the floor itself: glazed tiles and mosaic. A painted or padded band (a ward's
        /// wall protection, a corridor's oil-painted dado) ends on a skirting like any wall: without one the wall met the
        /// floor in a bare line, the first thing that read as drawn (2026-12-13).
        /// </summary>
        /// <summary>
        /// A ceiling of tiles in a grid (acoustic board, metal trays): its edge rests on a wall angle all round the room —
        /// the thin line that ends a wall under it. Plaster runs into the wall with nothing.
        /// </summary>
        public static bool HangsInAGrid(Material ceiling)
        {
            if (ceiling == null) return false;
            string n = ceiling.name;
            return n.Contains("CeilingTiles") || n.Contains("Acoustic") || n.Contains("Clinic_Ceiling");
        }

        public static bool TilesToTheFloor(Material lower)
        {
            if (lower == null) return false;
            string n = lower.name;
            return n.Contains("Tile") || n.Contains("Subway") || n.Contains("Mosaic") || n.Contains("Padding"); // (a gym's mats stand on the floor too)
        }

        /// <summary>
        /// Big decals over the finishes so the tiled surfaces never read as a pattern: chunks on the floors, stains and
        /// leaks on the walls, posters at eye height; all from the house seed (every peer sees the same), never over windows.
        /// </summary>
        /// <summary>A doorway between two zones: a strip across it marks the threshold (Docs/HouseZones.md: noticed, not shouted).</summary>
        public static bool ZoneEdge(LevelLayout l, int a, int b) => l.Zones != null && l.ZoneOf(a) != l.ZoneOf(b);
    }
}
