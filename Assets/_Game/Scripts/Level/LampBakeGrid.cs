using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The grid of the house's baked lamp shadows (<see cref="LampBake"/>; pure): points in the air a cell apart over the
    /// plan, a slab of layers a storey — the first layer half a cell under the storey's floor, so the second stands where
    /// a floor reads (half a cell off itself). One 3D texture holds every storey's slab one over another (x, storey ×
    /// layers + layer, z). What a point keeps is the share of its room's burning fixtures' light that arrives there, for
    /// a surface facing up, across x and across z. The shader's reading (SurfaceLighting.hlsl, StealthLampBakeShare) is
    /// <see cref="ReadAt"/> and <see cref="Share"/>, held to it by LampBakeTests.
    /// </summary>
    public sealed class LampBakeGrid
    {
        /// <summary>The cell the measurements were made with (reports/Hospital rooms and render experiments 2026-12-23.md, section m).</summary>
        public const float FinestCell = 0.125f;
        /// <summary>The most points a house's grid may have (four bytes each): a bigger house gets a coarser cell.</summary>
        public const long MostPoints = 32_000_000;
        /// <summary>How much coarser the cell gets at each try.</summary>
        public const float Coarser = 1.25f;
        /// <summary>The most points one dispatch of the kernel takes (its scratch buffer is as long).</summary>
        public const int MostInADispatch = 1 << 20;
        /// <summary>How far off a surface its place in the map is read, in cells: between the points beside it, none inside it.</summary>
        public const float ReadOff = 0.5f;
        /// <summary>How far round a room its points are baked anew when its lamps change: the walls' points that took their value from the room's.</summary>
        public const int RoomMargin = 3;

        public readonly float Cell;
        public readonly int NX, NZ, Layers, Floors;
        /// <summary>The plan's corner in the world (x, z).</summary>
        public readonly Vector2 Origin;

        /// <summary>The texture's height: every storey's slab of layers.</summary>
        public int NY => Layers * Floors;
        public long Points => (long)NX * NY * NZ;

        /// <summary>A box of points inside one storey's slab: its first point (x, layer of the slab, z) and its size.</summary>
        public readonly struct Box
        {
            public readonly int Storey;
            public readonly Vector3Int Min, Size;
            public Box(int storey, Vector3Int min, Vector3Int size) { Storey = storey; Min = min; Size = size; }
            public long Points => (long)Size.x * Size.y * Size.z;
            public override string ToString() => $"storey {Storey} {Min} + {Size}";
        }

        /// <summary>
        /// The grid of a house <paramref name="sizeX"/> by <paramref name="sizeZ"/> metres from <paramref name="origin"/>,
        /// <paramref name="floors"/> storeys. <paramref name="tall"/>: a room rises through a slab (an atrium, a workshop two
        /// storeys high), so a storey's layers go up to the next storey's; else they stop over the ceiling.
        /// </summary>
        public LampBakeGrid(Vector2 origin, float sizeX, float sizeZ, int floors, bool tall, float cell = FinestCell, long most = MostPoints)
        {
            Origin = origin;
            Floors = Mathf.Max(1, floors);
            cell = Mathf.Max(cell, 0.02f);
            for (int tries = 0; ; tries++)
            {
                Cell = cell;
                NX = Mathf.Max(1, Mathf.CeilToInt(sizeX / cell));
                NZ = Mathf.Max(1, Mathf.CeilToInt(sizeZ / cell));
                Layers = tall ? Mathf.CeilToInt(LevelMetrics.FloorHeight / cell) : Mathf.CeilToInt(LevelMetrics.WallHeight / cell) + 2;
                if (Points <= most || tries >= 16) break;
                cell *= Coarser;
            }
        }

        /// <summary>The corner of a storey's slab of points (its first point stands half a cell in).</summary>
        public Vector3 SlabMin(int storey) => new(Origin.x, LevelLayout.FloorY(storey) - Cell, Origin.y);

        /// <summary>Where point (x, y, z) of the texture stands in the world.</summary>
        public Vector3 PointAt(int x, int y, int z) => SlabMin(y / Layers) + new Vector3(x + 0.5f, y % Layers + 0.5f, z + 0.5f) * Cell;

        /// <summary>The storey whose slab a height belongs to (a slab starts a cell under its floor).</summary>
        public int StoreyOf(float y) => Mathf.Clamp(Mathf.FloorToInt((y + Cell) / LevelMetrics.FloorHeight), 0, Floors - 1);

        /// <summary>
        /// Where a surface at <paramref name="at"/> facing <paramref name="normal"/> reads the texture: half a cell off
        /// itself, in texels (point k's middle at k + 0.5), kept inside its own storey's slab — two storeys' layers lie
        /// next to each other in the texture and are never read together. False above the slab or under it (a stair's
        /// upper flight, the inside of a duct, the basement): nothing is baked there, the surface gets its light whole.
        /// </summary>
        public bool ReadAt(Vector3 at, Vector3 normal, out Vector3 texel)
        {
            var q = at + normal * (ReadOff * Cell);
            int storey = StoreyOf(q.y);
            float layer = (q.y - LevelLayout.FloorY(storey) + Cell) / Cell;
            texel = new Vector3((q.x - Origin.x) / Cell, storey * Layers + Mathf.Clamp(layer, 0.5f, Layers - 0.5f), (q.z - Origin.y) / Cell);
            return layer >= -0.5f && layer <= Layers + 0.5f;
        }

        /// <summary>
        /// What a surface facing <paramref name="normal"/> takes of a point's three values (up, across x, across z): each
        /// by the square of the normal's part along it; one facing down, which no ceiling fixture lights, the first.
        /// </summary>
        public static float Share(Vector3 stored, Vector3 normal)
        {
            float up = Mathf.Max(normal.y, 0f), wy = up * up, wx = normal.x * normal.x, wz = normal.z * normal.z, w = wy + wx + wz;
            return w < 1e-4f ? stored.x : (wy * stored.x + wx * stored.y + wz * stored.z) / w;
        }

        /// <summary>The whole grid in boxes the kernel takes one a dispatch: a storey's layers together while they fit, else rows along z.</summary>
        public List<Box> Whole(int most = MostInADispatch)
        {
            var boxes = new List<Box>();
            for (int f = 0; f < Floors; f++) Split(new Box(f, Vector3Int.zero, new Vector3Int(NX, Layers, NZ)), most, boxes);
            return boxes;
        }

        /// <summary>A box in pieces of at most <paramref name="most"/> points (a single row along x is never cut).</summary>
        public static void Split(Box box, int most, List<Box> into)
        {
            if (box.Points <= 0) return;
            long slice = (long)box.Size.x * box.Size.z;
            if (slice <= most)
            {
                int per = (int)Mathf.Max(1, most / slice);
                for (int y = 0; y < box.Size.y; y += per)
                    into.Add(new Box(box.Storey, new Vector3Int(box.Min.x, box.Min.y + y, box.Min.z), new Vector3Int(box.Size.x, Mathf.Min(per, box.Size.y - y), box.Size.z)));
                return;
            }
            int rows = Mathf.Max(1, most / box.Size.x);
            for (int y = 0; y < box.Size.y; y++)
                for (int z = 0; z < box.Size.z; z += rows)
                    into.Add(new Box(box.Storey, new Vector3Int(box.Min.x, box.Min.y + y, box.Min.z + z), new Vector3Int(box.Size.x, 1, Mathf.Min(rows, box.Size.z - z))));
        }

        /// <summary>A part of a box that is baked in one go, and the rays it is counted to cost.</summary>
        public readonly struct Unit
        {
            public readonly Box Box;
            public readonly long Rays;
            public Unit(Box box, long rays) { Box = box; Rays = rays; }
        }

        /// <summary>
        /// A box cut for a bake spread over frames: tiles of <paramref name="tile"/> points along x and z, each cut along
        /// its layers into runs of about <paramref name="most"/> rays and no more than <paramref name="mostPoints"/> points
        /// (a single layer of a tile is never cut). <paramref name="raysALayer"/>: what one layer of a tile costs (its first
        /// point along x and z, its size along x and z); a tile that costs nothing is left out.
        /// </summary>
        public static void Units(Box box, int tile, System.Func<int, int, int, int, long> raysALayer, long most, int mostPoints, List<Unit> into)
        {
            if (box.Points <= 0) return;
            tile = Mathf.Max(1, tile);
            for (int z = 0; z < box.Size.z; z += tile)
                for (int x = 0; x < box.Size.x; x += tile)
                {
                    int sx = Mathf.Min(tile, box.Size.x - x), sz = Mathf.Min(tile, box.Size.z - z);
                    long layer = raysALayer(box.Min.x + x, box.Min.z + z, sx, sz);
                    if (layer <= 0) continue;
                    int per = (int)System.Math.Max(1L, System.Math.Min(System.Math.Min(most / layer, (long)mostPoints / (sx * sz)), box.Size.y));
                    for (int y = 0; y < box.Size.y; y += per)
                    {
                        int sy = Mathf.Min(per, box.Size.y - y);
                        into.Add(new Unit(new Box(box.Storey, new Vector3Int(box.Min.x + x, box.Min.y + y, box.Min.z + z), new Vector3Int(sx, sy, sz)), layer * sy));
                    }
                }
        }

        /// <summary>
        /// The points round a room (its rectangle in the world, x and z) on one storey, <paramref name="margin"/> points
        /// wider each way and every layer of the slab: what is baked anew when the room's lamps change.
        /// </summary>
        public Box RoomBox(Rect room, int storey, int margin = RoomMargin)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((room.xMin - Origin.x) / Cell) - margin, 0, NX), x1 = Mathf.Clamp(Mathf.CeilToInt((room.xMax - Origin.x) / Cell) + margin, 0, NX);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((room.yMin - Origin.y) / Cell) - margin, 0, NZ), z1 = Mathf.Clamp(Mathf.CeilToInt((room.yMax - Origin.y) / Cell) + margin, 0, NZ);
            return new Box(Mathf.Clamp(storey, 0, Floors - 1), new Vector3Int(x0, 0, z0), new Vector3Int(Mathf.Max(0, x1 - x0), Layers, Mathf.Max(0, z1 - z0)));
        }

        /// <summary>A box a point wider each way along x and z, inside the grid (the fill's first run reads a point past its box).</summary>
        public Box Wider(Box box)
        {
            int x0 = Mathf.Max(0, box.Min.x - 1), x1 = Mathf.Min(NX, box.Min.x + box.Size.x + 1);
            int z0 = Mathf.Max(0, box.Min.z - 1), z1 = Mathf.Min(NZ, box.Min.z + box.Size.z + 1);
            return new Box(box.Storey, new Vector3Int(x0, box.Min.y, z0), new Vector3Int(x1 - x0, box.Size.y, z1 - z0));
        }
    }

    /// <summary>
    /// Which room a place belongs to and where its ceiling fixtures' lights hang, as the surface shader asks while it
    /// lights a pixel (<see cref="LampBake"/>; pure): two bytes a plan cell a storey. The first is the room's colour — a
    /// number from 1 that no other room within a lamp's reach has (0: no room); the second, where a ceiling fixture's
    /// light hangs in the cell or next to it in the same room, its height over the storey's floor (0: none). A lamp
    /// whose cell says it is a fixture's and whose room is the pixel's own takes its shadow from the baked grid.
    /// </summary>
    public static class LampBakeRooms
    {
        /// <summary>The colours rooms are told apart by (a byte, 0 kept for "no room").</summary>
        public const int Colours = 255;
        /// <summary>A height's byte: the storey's height over 255 (the shader's tolerance is <see cref="HeightSlack"/>).</summary>
        public static float HeightStep => LevelMetrics.FloorHeight / 255f;
        /// <summary>How far a light's height may be from its cell's: a step of the byte and a little.</summary>
        public const float HeightSlack = 0.05f;

        /// <summary>
        /// A colour for each room (by its box in the world) so that two rooms whose boxes come within <paramref name="reach"/>
        /// of each other differ: the lowest free one, room after room. With more such neighbours than colours the count
        /// wraps (two of them then share one: a lamp of the one would take the other's shadows as its own room's).
        /// </summary>
        public static byte[] Colour(IReadOnlyList<Bounds> rooms, float reach)
        {
            var colours = new byte[rooms.Count];
            var taken = new bool[Colours + 1];
            for (int i = 0; i < rooms.Count; i++)
            {
                System.Array.Clear(taken, 0, taken.Length);
                for (int j = 0; j < i; j++)
                    if (Near(rooms[i], rooms[j], reach)) taken[colours[j]] = true;
                int c = 1;
                while (c <= Colours && taken[c]) c++;
                colours[i] = (byte)(c <= Colours ? c : 1 + i % Colours);
            }
            return colours;
        }

        static bool Near(Bounds a, Bounds b, float reach)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x)), dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
            float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
            return dx * dx + dy * dy + dz * dz <= reach * reach;
        }

        /// <summary>The byte of a light's height over its storey's floor (never 0: that is "no fixture").</summary>
        public static byte HeightByte(float overFloor) => (byte)Mathf.Clamp(Mathf.RoundToInt(overFloor / HeightStep), 1, 255);

        /// <summary>The storey a light hangs in (the shader's rule: its height over whole storeys).</summary>
        public static int StoreyOf(float y, int floors) => Mathf.Clamp(Mathf.FloorToInt(y / LevelMetrics.FloorHeight), 0, floors - 1);

        /// <summary>
        /// The table, two bytes a cell: x by x, storey by storey, z by z (a 3D texture NX × storeys × NZ).
        /// <paramref name="colourOf"/>: a room's colour by its id (a room without one counts as none);
        /// <paramref name="lights"/>: every ceiling fixture's light and its room. A light marks its own cell and the
        /// eight round it that belong to its room — the shader finds a light's cell by its own arithmetic, which may
        /// land a cell off at a border —, its own last: where two lights' marks meet, each keeps its own cell.
        /// </summary>
        public static byte[] Table(LightGrid plan, Vector2 origin, IReadOnlyDictionary<int, byte> colourOf, IReadOnlyList<(Vector3 at, int room)> lights)
        {
            var table = new byte[plan.NX * plan.Floors * plan.NZ * 2];
            int At(int f, int x, int z) => (x + plan.NX * (f + plan.Floors * z)) * 2;
            for (int f = 0; f < plan.Floors; f++)
                for (int z = 0; z < plan.NZ; z++)
                    for (int x = 0; x < plan.NX; x++)
                    {
                        int room = plan.RoomAt(f, x, z);
                        if (room >= 0 && colourOf.TryGetValue(room, out byte c)) table[At(f, x, z)] = c;
                    }
            for (int pass = 0; pass < 2; pass++)
                foreach (var (at, room) in lights)
                {
                    int f = StoreyOf(at.y, plan.Floors);
                    int cx = Mathf.FloorToInt((at.x - origin.x) / HousePlan.Res), cz = Mathf.FloorToInt((at.z - origin.y) / HousePlan.Res);
                    byte height = HeightByte(at.y - LevelLayout.FloorY(f));
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if ((pass == 0) == (dx == 0 && dz == 0)) continue; // (the cells round it first, then its own)
                            if (plan.RoomAt(f, cx + dx, cz + dz) != room) continue;
                            table[At(f, cx + dx, cz + dz) + 1] = height;
                        }
                }
            return table;
        }
    }
}
