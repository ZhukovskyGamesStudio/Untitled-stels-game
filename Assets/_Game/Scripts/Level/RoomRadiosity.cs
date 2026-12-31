using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Bounced light of a room, solved (pure; experiment, 2026-12-08): the room as the plan's raster sees it — a floor patch
    /// and a ceiling patch on every cell, a strip of wall on every side where the next cell is another room, and the
    /// furniture standing in it as boxes on the cells (their tops, undersides and free sides; a box is as high as what
    /// stands on its cell on the average, <see cref="TopOf"/>) — lit by the room's own
    /// ceiling lamps as the renderer lights it (spot down, inverse square, cone), then a few rounds of radiosity between the
    /// patches. Every patch has the colour of what is drawn there (<see cref="Surfaces"/>: the finish of the floor, wall or
    /// ceiling, the furniture's paint), so a blue band tints the floor beside it; the furniture hides patches from each
    /// other and from the lamps (under a desk is dark, behind a cabinet the wall gets nothing), and so does the room's own
    /// shape (an L-shaped room's arms). An open passage (<see cref="LightGrid.Opens"/>) passes the light that reaches it
    /// into the room on its other side (<see cref="Room.Solve"/>'s through and incoming; doors stop it). From the patches'
    /// light it gathers, at every cell and at three heights, the light falling on a surface facing each of the six axes
    /// (an ambient cube). The surface shader adds that to its indirect light with the material's own colour and occlusion
    /// (Art/Shaders/RoomGI.hlsl). Picture only — robots read the lamps (LightSource).
    /// </summary>
    public static class RoomRadiosity
    {
        /// <summary>Probe heights above a storey's floor: near the floor, mid-wall, under the ceiling.</summary>
        public static readonly float[] Heights = HeightsOf(LevelMetrics.WallHeight);
        /// <summary>The same in rooms of another height (the bunker's).</summary>
        public static float[] HeightsOf(float wall) => new[] { 0.15f, wall * 0.5f, wall - 0.15f };
        public const int Layers = 3, Axes = 6;

        /// <summary>Development and tests: rooms look the rays' cells up in the house-wide tables, not their own copy (the same answers, slower).</summary>
        public static bool NoRoomTables;

        /// <summary>Patches from which a room's bounces and gather run on all cores (a smaller room is one of many side by side).</summary>
        const int WideRoom = 500;

        /// <summary>
        /// Development: CPU time spent in each section of the solves since <see cref="ResetTimes"/> (stopwatch ticks, summed over
        /// threads): which patches and probes see each other, direct light of lamps and of glows, the bounce rounds, the probes' gather.
        /// </summary>
        public static long SeeTicks, SeePairTicks, LampTicks, GlowTicks, BounceTicks, GatherTicks, PairCount, TapCount, GatherCalls;
        public static void ResetTimes() { SeeTicks = SeePairTicks = LampTicks = GlowTicks = BounceTicks = GatherTicks = PairCount = TapCount = GatherCalls = 0; }
        /// <summary>Development: the sections' times as text (CPU seconds over all threads).</summary>
        public static string Times()
        {
            double f = 1.0 / System.Diagnostics.Stopwatch.Frequency;
            return $"see {SeeTicks * f:0.0} s (pairs {SeePairTicks * f:0.0} s, {PairCount / 1000}k pairs, {TapCount / 1000}k probe sights), lamps {LampTicks * f:0.0} s, glows {GlowTicks * f:0.0} s, bounce {BounceTicks * f:0.0} s, gather {GatherTicks * f:0.0} s in {GatherCalls} solves (CPU)";
        }
        static void Spent(ref long counter, long since) => System.Threading.Interlocked.Add(ref counter, System.Diagnostics.Stopwatch.GetTimestamp() - since);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            NoRoomTables = default;
            NoTail = default;
            Back = ProbeBack;
            Rounds = Bounces;
            ResetTimes();
            FloorAlbedo = 0.3f;
            WallAlbedo = 0.6f;
            CeilingAlbedo = 0.75f;
        }

        /// <summary>How far over a piece of furniture the probes that would stand inside it are put.</summary>
        const float OverTop = 0.1f;
        /// <summary>Wall strips and furniture sides are cut into pieces about this tall.</summary>
        public const float WallStep = 0.7f;
        /// <summary>The brightest value a probe holds (linear irradiance, as lamps give it).</summary>
        public const float MaxLevel = 4f;
        /// <summary>Rounds of bouncing (each one more bounce).</summary>
        public const int Bounces = 4;
        /// <summary>
        /// Development and tests: the rounds a solve runs (<see cref="Bounces"/>), to set a short solve beside a long one.
        /// Each round is one more bounce: 1 leaves the room its first bounce alone (the tail is added from 3 rounds on).
        /// </summary>
        public static int Rounds = Bounces;
        /// <summary>
        /// Development and tests: the bounces after the last round are left out (as until 2026-12-22: a pale room lost a
        /// sixth of its ceiling's light, a white one a third and more).
        /// </summary>
        public static bool NoTail;
        /// <summary>
        /// How far behind a probe the bounced light that falls sideways is gathered: half a cell. A wall and the side of
        /// a piece of furniture stand, to the solve, on the edge of a cell and read the probe at the middle of the cell
        /// before them (the shader steps off the face along its normal), so the light on a face that looks along +x is
        /// gathered half a cell back along x — on the face's own plane. Gathered at the probe, the strip of floor and of
        /// ceiling between the two was behind the face's plane, and the patches under and over the probe lay edge-on:
        /// the lit floor at a wall's foot counted for nothing. Measured against traced rooms (2026-12-23, a lab and a
        /// morgue; game ÷ traced): walls 0.83–0.84 before, 0.95–1.02 now; the fronts of furniture 0.77–0.78 before,
        /// 1.01–1.09 now (a step of 0.15 m read 1.04–1.11 and 1.04–1.24: over, though in an empty room of even light
        /// it is the step that reads that light exactly — half a cell reads 0.87 at a wall's foot and top there, each
        /// patch being taken at its middle). The light from above and below is gathered at the probe, which stands at
        /// the floor's and the ceiling's height already (<see cref="Heights"/>). The lamps' own light on the probes
        /// (<see cref="Room.Direct"/>, <see cref="Room.Spill"/>) is still split at the probe: a lamp right over the
        /// cells at a wall's foot gives that wall nothing — not measured, left as it was.
        /// </summary>
        public const float ProbeBack = HousePlan.Res * 0.5f;
        /// <summary>Development and tests: how far behind the probe the sideways light is gathered (0: at the probe itself, as until 2026-12-23), to compare. Set before a solve.</summary>
        public static float Back = ProbeBack;
        /// <summary>The most a room's light is taken to keep from one bounce to the next (a room of mirrors would never end).</summary>
        public const float MaxGain = 0.92f;

        /// <summary>
        /// What the bounces after the last round add, as a share of the last round's step (pure): each further bounce
        /// keeps <paramref name="gain"/> of the one before, so they sum to gain / (1 − gain) of it.
        /// </summary>
        public static float Tail(float gain) { float g = Mathf.Clamp(gain, 0f, MaxGain); return g / (1f - g); }
        /// <summary>Patches farther apart than this give each other nothing (their share is a few per cent at most; it keeps a long corridor's solve short).</summary>
        public const float Reach = 10f;
        /// <summary>How far a patch on a furniture face or a wall stands off it, so a ray from it does not start inside what it lies on.</summary>
        public const float Lift = 0.02f;
        /// <summary>Furniture boxes lower than this, or a box's part within this of the floor or the ceiling, count as touching it.</summary>
        public const float Touch = 0.05f;

        /// <summary>How much light each kind of surface sends back where <see cref="Surfaces"/> says nothing (a pale hospital room: grey floor, light walls, white ceiling).</summary>
        public static float FloorAlbedo = 0.3f, WallAlbedo = 0.6f, CeilingAlbedo = 0.75f;

        /// <summary>A ceiling lamp as the renderer draws it: where, its linear colour × intensity, its range, its cone down (full angles; 0 = a point light).</summary>
        public struct Lamp
        {
            public Vector3 Position, Color;
            public float Range;
            internal float Outer, Inner;
            /// <summary>Where a spot looks (a unit vector; zero: straight down, as a house's lamps).</summary>
            internal Vector3 Aim;
            /// <summary>
            /// A ceiling fixture, not a bare point (the lamp's cookie, <see cref="LightMath.Cookie"/>): above the horizon it
            /// gives <see cref="Up"/> of its light; with <see cref="Pool"/> over 0 it gathers its light under itself as the
            /// style's pooled lamps are drawn (<see cref="LightMath.PoolCookie"/>, brighter below by up to
            /// <see cref="LightMath.PoolBoost"/>). Not for a spot (<see cref="Outer"/> over 0).
            /// </summary>
            internal bool Fixture;
            public float Up, Pool;
        }

        /// <summary>
        /// A sheet that glows by itself with nothing drawing its light: a window at night, the town's light behind it.
        /// Lights what it faces as a patch of the same size and brightness would, and — unlike a lamp, whose direct light
        /// the renderer draws — its direct light is in the probes too. At unit brightness: the colour is multiplied in when
        /// it is shown (RoomGIField).
        /// </summary>
        public struct Glow
        {
            /// <summary>Its middle (a step inside the room, clear of the wall) and the way it faces: into the room.</summary>
            public Vector3 Position, Normal;
            public float Area;
        }

        /// <summary>
        /// The open top of a lampshade as a glow facing up (pure): over the middle of the shade's box, a step above it; its
        /// opening about half the box's plan (a drum's top is a circle in it, an empire shade's narrower than its bottom).
        /// </summary>
        public static Glow ShadeTop(Bounds shade) => new()
        {
            Position = new Vector3(shade.center.x, shade.max.y + 0.05f, shade.center.z),
            Normal = Vector3.up,
            Area = Mathf.Clamp(0.5f * shade.size.x * shade.size.z, 0.01f, 0.4f),
        };

        /// <summary>
        /// The light a spot of unit strength sends out in all (pure; steradians, as URP draws it: full inside the inner
        /// angle, fading to the outer — full angles in degrees; outer 0 — a point light, 4π).
        /// </summary>
        public static float SpotFlux(float outer, float inner)
        {
            if (outer <= 0f) return 4f * Mathf.PI;
            const int steps = 64;
            float half = Mathf.Min(outer * 0.5f, 180f) * Mathf.Deg2Rad, sum = 0f;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps * half;
                sum += 2f * Mathf.PI * Mathf.Sin(t) * LightMath.SpotFactor(t * Mathf.Rad2Deg, inner, outer) * (half / steps);
            }
            return sum;
        }

        /// <summary>How much of a beam through the blinds reaches what it lands on (the slats take the rest).</summary>
        public const float BeamPass = 0.45f;

        /// <summary>
        /// A parallel beam (the moon, travelling along <paramref name="beam"/>) through a window's piece onto a point: the
        /// cosine of its fall where the ray back from the point passes the piece's square, else nothing.
        /// </summary>
        public static float BeamShare(Glow g, Vector3 beam, Vector3 point, Vector3 normal)
        {
            float cos = -Vector3.Dot(normal, beam), into = Vector3.Dot(beam, g.Normal);
            if (cos <= 0f || into <= 0.05f) return 0f;
            float s = Vector3.Dot(point - g.Position, g.Normal) / into;
            if (s <= 0f) return 0f;
            var d = point - beam * s - g.Position;
            float half = Mathf.Sqrt(g.Area) * 0.5f;
            var right = Vector3.Cross(Vector3.up, g.Normal);
            // (half-open: a ray on the edge two pieces share belongs to one of them)
            float u = Vector3.Dot(d, right), v = d.y;
            return u < -half || u >= half || v < -half || v >= half ? 0f : cos * BeamPass;
        }

        /// <summary>
        /// How much of a glow's brightness falls on a point of a surface facing <paramref name="normal"/> (pure): the share
        /// one patch gives another — both cosines over the distance, never more than the sheet's own brightness up close.
        /// </summary>
        public static float GlowShare(Glow g, Vector3 point, Vector3 normal)
        {
            var v = point - g.Position;
            float r2 = v.sqrMagnitude;
            if (r2 < 1e-6f || r2 > Reach * Reach) return 0f;
            float r = Mathf.Sqrt(r2);
            float from = Vector3.Dot(g.Normal, v) / r, onto = -Vector3.Dot(normal, v) / r;
            if (from <= 0f || onto <= 0f) return 0f;
            return g.Area * from * onto / (Mathf.PI * r2 + g.Area);
        }

        /// <summary>
        /// What the house is drawn with where the patches lie. Without it every floor, wall and ceiling has the default grey
        /// and the rooms are empty (only their shape hides one part from another).
        /// </summary>
        public sealed class Surfaces
        {
            /// <summary>The colour (linear albedo) of the finish at a point of a floor, wall or ceiling facing the normal; null: the default.</summary>
            public Func<Vector3, Vector3, Vector3?> Finish;
            /// <summary>
            /// The furniture on every cell of the grid (<see cref="CellIndex"/>): the world heights its boxes start and end at
            /// (nothing: Top ≤ Bottom) and their colour (linear albedo).
            /// </summary>
            internal float[] Bottom;
            public float[] Top;
            internal Vector3[] Albedo;
            /// <summary>
            /// The sides of cells where a door of glass stands shut between two rooms or a crawl way, a hole or a gap leads through the wall (storey, the lower cell of the two,
            /// 0: its +x side, 1: its +z side — <see cref="DoorSides"/>), the share of the light meeting the doorway that
            /// its panes let through and the share the door sends back (the rest it keeps), and the heights over the floor
            /// the way through starts and ends at. Bounced light follows through such a door as through a window between
            /// rooms, that much of it; null: no such doors or holes.
            /// </summary>
            public Dictionary<(int f, int x, int z, int axis), (float passes, float returns, float sill, float head)> Panes;

            public bool HasFurniture(int cell) => Bottom != null && cell < Bottom.Length && Top[cell] > Bottom[cell];
        }

        /// <summary>What a pane of satin glass lets through of the light that meets it (taken from etched glass as sold: 0.75–0.85; not measured).</summary>
        public const float SatinPasses = 0.75f;
        /// <summary>What a sliding door of glass sends back of the light that meets its doorway (linear albedo): its aluminium frame a quarter of it, the satin panes a little.</summary>
        public const float GlassDoorAlbedo = 0.2f;

        /// <summary>
        /// The sides of cells a doorway's clear width stands on (pure): the lower cell of each pair and the axis the side
        /// crosses (0: x, 1: z), as <see cref="Surfaces.Panes"/> names them. <paramref name="centre"/>: the doorway's middle
        /// on its wall's line, the plan's metres; <paramref name="along"/>: the way its wall runs; <paramref name="width"/>:
        /// its nominal width. A cell's side counts when its middle lies in the clear width (as the grid opens a passage).
        /// </summary>
        public static void DoorSides(Vector3 centre, Vector3 along, float width, List<(int x, int z, int axis)> into)
        {
            float res = HousePlan.Res, half = LevelMetrics.ClearWidth(width) / 2f;
            bool alongZ = Mathf.Abs(along.z) > Mathf.Abs(along.x);
            int line = Mathf.RoundToInt((alongZ ? centre.x : centre.z) / res);
            float mid = alongZ ? centre.z : centre.x;
            for (int k = Mathf.FloorToInt((mid - half) / res); k <= Mathf.FloorToInt((mid + half) / res); k++)
            {
                float c = (k + 0.5f) * res;
                if (c < mid - half || c > mid + half) continue;
                into.Add(alongZ ? (line - 1, k, 0) : (k, line - 1, 1));
            }
        }

        /// <summary>What a pane of glass sends back of the light that meets it (both its faces, light from all sides): the rest goes through.</summary>
        public const float GlassReflects = 0.08f;
        /// <summary>The share of an outer window's opening its half-drawn blinds, their rail and the frame's inner edge cover, seen from the room (the window's model).</summary>
        public const float BlindsCover = 0.28f;
        /// <summary>The blinds' own colour (linear albedo, the pale fabric as it is drawn).</summary>
        public const float BlindsAlbedo = 0.58f;
        /// <summary>
        /// What an outer window's part of its wall sends back into the room (linear albedo): the blinds their share, the
        /// glass a little, the rest leaves the house. Taken as wall (0.6), the bounce on the ceiling by a lamp near a
        /// window came out 1.3 times a traced room's. Measured (2026-12-23, a lab traced with its window and with it
        /// black): 0.23 by the ceiling, 0.18–0.27 by the other surfaces — the glass mirrors its share, which one grey
        /// cannot say.
        /// </summary>
        public const float WindowAlbedo = BlindsCover * BlindsAlbedo + (1f - BlindsCover) * GlassReflects;

        /// <summary>
        /// The share of a wall's piece that an outer window covers (pure): the piece <paramref name="pieceWidth"/> wide and
        /// <paramref name="pieceHeight"/> tall, its middle <paramref name="along"/> metres along the wall and
        /// <paramref name="up"/> metres up from the window's middle; the window <paramref name="width"/> wide and
        /// LevelMetrics.WindowHeight tall.
        /// </summary>
        public static float WindowCover(float along, float up, float width, float pieceWidth, float pieceHeight)
        {
            float wide = Mathf.Min(along + pieceWidth * 0.5f, width * 0.5f) - Mathf.Max(along - pieceWidth * 0.5f, -width * 0.5f);
            float tall = Mathf.Min(up + pieceHeight * 0.5f, LevelMetrics.WindowHeight * 0.5f) - Mathf.Max(up - pieceHeight * 0.5f, -LevelMetrics.WindowHeight * 0.5f);
            return wide <= 0f || tall <= 0f ? 0f : Mathf.Clamp01(wide / pieceWidth) * Mathf.Clamp01(tall / pieceHeight);
        }

        /// <summary>A wall's piece this near a window's plane (metres) is the window's wall (the next parallel wall is half a metre off at the least).</summary>
        public const float WindowReach = 0.4f;

        /// <summary>
        /// The share of a wall's piece that one outer window covers (pure), none where the piece is not that window's: it
        /// looks another way (the wall's other face, a wall across it) or stands off its plane. <paramref name="offset"/>:
        /// from the window's middle to the piece's; <paramref name="normal"/>: the way the piece looks;
        /// <paramref name="inward"/>: the way the window looks into its room.
        /// </summary>
        public static float WindowCover(Vector3 offset, Vector3 normal, Vector3 inward, float width, float pieceWidth, float pieceHeight)
        {
            if (Vector3.Dot(normal, inward) < 0.5f || Mathf.Abs(Vector3.Dot(offset, inward)) > WindowReach) return 0f;
            return WindowCover(Vector3.Dot(offset, Vector3.Cross(Vector3.up, inward)), offset.y, width, pieceWidth, pieceHeight);
        }

        /// <summary>A cell's furniture is measured from straight above at this many points a side (10 cm apart).</summary>
        public const int TopSamples = 5;
        /// <summary>A cell is a box when at least this share of its points meets furniture: a stool's corner or a lamp's arm over a cell is none.</summary>
        public const float CoverShare = 0.5f;
        /// <summary>
        /// The rows of a cell's points beside a wall that are not counted against it: they lie in the wall's half and in
        /// the gap furniture keeps from it, so a locker against a wall can cover three rows of five at the most.
        /// </summary>
        public const int WallRows = 2;

        /// <summary>
        /// How high the box on a cell stands over its floor, by the heights met from straight above at its
        /// <see cref="TopSamples"/> × <see cref="TopSamples"/> points (<paramref name="heights"/> from <paramref name="from"/>,
        /// row by row along z; 0: nothing there): the mean of what is met — where a lamp's light really lands, so a thin
        /// part standing over a bench hardly raises its box — or 0 where the points met are fewer than
        /// <see cref="CoverShare"/> of the cell's points off its walls, or than <see cref="TopSamples"/>
        /// (<paramref name="walls"/>: bit 0 a wall on the cell's −x side, 1 +x, 2 −z, 3 +z; furniture stands off a wall,
        /// so the points by it are only left out of the count, not looked at).
        /// (By the parts' bounds a lab's benches stood 1.1–1.6 m high for their lamp arms and rails, and took 1.67 of a
        /// lamp's light where the real surfaces at that height take 0.11: the ceiling over them came out a half too bright.)
        /// </summary>
        public static float TopOf(float[] heights, int from, int walls = 0)
        {
            const int n = TopSamples * TopSamples;
            int met = 0;
            float sum = 0f;
            for (int i = from; i < from + n; i++)
                if (heights[i] > 0f) { met++; sum += heights[i]; }
            int alongX = TopSamples - ((walls & 1) != 0 ? WallRows : 0) - ((walls & 2) != 0 ? WallRows : 0);
            int alongZ = TopSamples - ((walls & 4) != 0 ? WallRows : 0) - ((walls & 8) != 0 ? WallRows : 0);
            // (between two walls a point's width is left: a handful of points met there is no box either)
            return met >= Mathf.Max(CoverShare * alongX * alongZ, TopSamples) ? sum / met : 0f;
        }

        /// <summary>
        /// Where the box on a cell starts over its floor: the mean, over the points that meet furniture, of where the lowest
        /// part met at each starts (<paramref name="lows"/>) — a cupboard on the wall is a box off the floor though a
        /// bench's end reaches under a corner of it.
        /// </summary>
        public static float BottomOf(float[] heights, float[] lows, int from)
        {
            const int n = TopSamples * TopSamples;
            int met = 0;
            float sum = 0f;
            for (int i = from; i < from + n; i++)
                if (heights[i] > 0f) { met++; sum += lows[i]; }
            return met > 0 ? sum / met : 0f;
        }

        /// <summary>The index of a cell of the grid in <see cref="Surfaces"/>' arrays.</summary>
        public static int CellIndex(LightGrid grid, int f, int x, int z) => (f * grid.NZ + z) * grid.NX + x;

        struct Patch
        {
            public Vector3 P, N, Albedo;
            public float Area;
            /// <summary>An open passage: the index of its link (it takes nothing back and sends what comes through), else −1.</summary>
            public int Link;
        }

        /// <summary>What hides one point of a room from another: its own shape (cells that are not the room) and its furniture.</summary>
        internal sealed class Occluders
        {
            public LightGrid Grid;
            public Surfaces Things;
            public int Id;
            /// <summary>The room is not one rectangle on one storey: a ray may leave it through a wall.</summary>
            public bool Shape;
            /// <summary>The heights the room's furniture spans (world): a ray above or below them meets none (rectangular rooms).</summary>
            public float Low = float.MaxValue, High = float.MinValue;

            /// <summary>Something stands between a and b (skipFirst: the cell a stands in does not count — a probe inside a box).</summary>
            public bool Blocked(Vector3 a, Vector3 b, bool skipFirst)
            {
                var d = b - a;
                float t0 = 0f, t1 = 1f;
                if (!Shape)
                {
                    // only furniture can stand in the way: the part of the ray within its heights
                    if (Low > High) return false;
                    if (Mathf.Abs(d.y) < 1e-6f) { if (a.y < Low || a.y > High) return false; }
                    else
                    {
                        float ta = (Low - a.y) / d.y, tb = (High - a.y) / d.y;
                        t0 = Mathf.Max(0f, Mathf.Min(ta, tb));
                        t1 = Mathf.Min(1f, Mathf.Max(ta, tb));
                        if (t0 >= t1) return false;
                    }
                    // and within the box round its furniture's cells, a cell wider each way: the cells cut off hide nothing, and
                    // the first and last cell left are clear too, so trimming their stretch changes no answer — when both ends lie
                    // in the room's copy of the cells (a lamp next door, seen through a passage, meets that room's furniture too)
                    if (m_Local != null && InCopy(a) && InCopy(b))
                    {
                        if (!Clip(a.x, d.x, (m_FurnX0 - 1) * HousePlan.Res, (m_FurnX1 + 2) * HousePlan.Res, ref t0, ref t1)) return false;
                        if (!Clip(a.z, d.z, (m_FurnZ0 - 1) * HousePlan.Res, (m_FurnZ1 + 2) * HousePlan.Res, ref t0, ref t1)) return false;
                    }
                }
                float inv = 1f / HousePlan.Res;
                float ax = a.x * inv, az = a.z * inv, dx = d.x * inv, dz = d.z * inv;
                float sx = ax + dx * t0, sz = az + dz * t0;
                int cx = Mathf.FloorToInt(sx), cz = Mathf.FloorToInt(sz);
                int stepX = dx > 0f ? 1 : -1, stepZ = dz > 0f ? 1 : -1;
                float tDeltaX = Mathf.Abs(dx) > 1e-9f ? 1f / Mathf.Abs(dx) : float.MaxValue;
                float tDeltaZ = Mathf.Abs(dz) > 1e-9f ? 1f / Mathf.Abs(dz) : float.MaxValue;
                float tMaxX = Mathf.Abs(dx) > 1e-9f ? t0 + ((dx > 0f ? cx + 1 : cx) - sx) / dx : float.MaxValue;
                float tMaxZ = Mathf.Abs(dz) > 1e-9f ? t0 + ((dz > 0f ? cz + 1 : cz) - sz) / dz : float.MaxValue;
                float tIn = t0;
                bool first = t0 <= 0f;
                // (a stretch within one storey: every cell's storey is that one — worked out once, not at every cell)
                const float h = LevelMetrics.FloorHeight;
                float yA = a.y + d.y * t0, yB = a.y + d.y * t1;
                int storey = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(yA, yB) / h), 0, Grid.Floors - 1);
                bool oneStorey = m_Local != null && storey == Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(yA, yB) / h), 0, Grid.Floors - 1);
                for (int guard = 0; guard < 4096; guard++)
                {
                    float tOut = Mathf.Min(t1, Mathf.Min(tMaxX, tMaxZ));
                    // (a cell the ray only grazes at a corner — the cell centres lie on a lattice, so ties are common — hides nothing)
                    if (!(skipFirst && first) && tOut - tIn > 1e-5f
                        && (oneStorey ? CellBlocksIn(storey, cx, cz, a.y + d.y * tIn, a.y + d.y * tOut) : CellBlocks(cx, cz, a.y + d.y * tIn, a.y + d.y * tOut))) return true;
                    first = false;
                    if (tOut >= t1) return false;
                    if (tMaxX < tMaxZ) { cx += stepX; tIn = tMaxX; tMaxX += tDeltaX; }
                    else { cz += stepZ; tIn = tMaxZ; tMaxZ += tDeltaZ; }
                }
                return false;
            }

            /// <summary>The point lies within the cells the room keeps its own copy of (its box and the ring round it, a cell in from the ring's edge).</summary>
            bool InCopy(Vector3 p)
            {
                float res = HousePlan.Res;
                return p.x >= (m_X0 + 1) * res && p.x <= (m_X0 + m_W - 1) * res && p.z >= (m_Z0 + 1) * res && p.z <= (m_Z0 + m_D - 1) * res;
            }

            static bool Clip(float a, float d, float min, float max, ref float t0, ref float t1)
            {
                if (Mathf.Abs(d) < 1e-9f) return a >= min && a <= max;
                float ta = (min - a) / d, tb = (max - a) / d;
                t0 = Mathf.Max(t0, Mathf.Min(ta, tb));
                t1 = Mathf.Min(t1, Mathf.Max(ta, tb));
                return t0 < t1;
            }

            // The room's own copy of what the house-wide tables say about the cells round it (its box and a cell more each
            // way, every storey): whether a cell is the room's, and its furniture's heights — the rays look up only these.
            // (2026-12-14: the rays' look-ups were most of a house's solve.) Cells outside it go to the house-wide tables.
            int m_X0, m_Z0, m_W, m_D, m_Floors;
            bool[] m_Mine;
            float[] m_Local; // bottom, top per cell (top ≤ bottom: none)
            int m_FurnX0 = int.MaxValue, m_FurnZ0 = int.MaxValue, m_FurnX1 = int.MinValue, m_FurnZ1 = int.MinValue;

            /// <summary>Makes the room's copy of the tables round its cells (minX..maxX × minZ..maxZ).</summary>
            internal void Prepare(int minX, int maxX, int minZ, int maxZ)
            {
                m_X0 = minX - 1; m_Z0 = minZ - 1; m_W = maxX - minX + 3; m_D = maxZ - minZ + 3; m_Floors = Grid.Floors;
                long size = (long)m_W * m_D * m_Floors;
                if (size > 4_000_000 || NoRoomTables) return;
                m_Mine = new bool[size];
                m_Local = new float[size * 2];
                for (int f = 0; f < m_Floors; f++)
                    for (int lz = 0; lz < m_D; lz++)
                        for (int lx = 0; lx < m_W; lx++)
                        {
                            int x = m_X0 + lx, z = m_Z0 + lz, i = (f * m_D + lz) * m_W + lx;
                            m_Mine[i] = Grid.RoomAt(f, x, z) == Id;
                            if (Things == null || x < 0 || z < 0 || x >= Grid.NX || z >= Grid.NZ) continue;
                            int c = CellIndex(Grid, f, x, z);
                            if (!Things.HasFurniture(c)) continue;
                            m_Local[i * 2] = Things.Bottom[c];
                            m_Local[i * 2 + 1] = Things.Top[c];
                            m_FurnX0 = Mathf.Min(m_FurnX0, x); m_FurnX1 = Mathf.Max(m_FurnX1, x);
                            m_FurnZ0 = Mathf.Min(m_FurnZ0, z); m_FurnZ1 = Mathf.Max(m_FurnZ1, z);
                        }
                if (m_FurnX0 > m_FurnX1) { m_FurnX0 = m_FurnX1 = m_X0; m_FurnZ0 = m_FurnZ1 = m_Z0; } // (none: an empty box far out)
            }

            /// <summary><see cref="CellBlocks"/> for a stretch known to lie within storey s (the same answer, fewer steps).</summary>
            bool CellBlocksIn(int s, int x, int z, float y0, float y1)
            {
                int lx = x - m_X0, lz = z - m_Z0;
                if ((uint)lx >= (uint)m_W || (uint)lz >= (uint)m_D) return CellBlocks(x, z, y0, y1);
                float lo = y0 < y1 ? y0 : y1, hi = y0 < y1 ? y1 : y0;
                int plane = m_W * m_D, i = s * plane + lz * m_W + lx;
                if (Shape)
                {
                    if (!m_Mine[i]) return true;
                    const float h = LevelMetrics.FloorHeight;
                    if (hi > s * h + Grid.WallHeight + 0.01f && lo < (s + 1) * h && (s + 1 >= m_Floors || !m_Mine[i + plane])) return true;
                }
                float bottom = m_Local[i * 2], top = m_Local[i * 2 + 1];
                const float e = 0.01f;
                return top > bottom && hi > bottom + e && lo < top - e;
            }

            bool CellBlocks(int x, int z, float y0, float y1)
            {
                float lo = Mathf.Min(y0, y1), hi = Mathf.Max(y0, y1);
                const float h = LevelMetrics.FloorHeight;
                int fLo = Mathf.Clamp(Mathf.FloorToInt(lo / h), 0, Grid.Floors - 1), fHi = Mathf.Clamp(Mathf.FloorToInt(hi / h), 0, Grid.Floors - 1);
                int lx = x - m_X0, lz = z - m_Z0;
                if (m_Local != null && (uint)lx < (uint)m_W && (uint)lz < (uint)m_D)
                {
                    int column = lz * m_W + lx, plane = m_W * m_D;
                    if (Shape)
                        for (int s = fLo; s <= fHi; s++)
                        {
                            if (!m_Mine[s * plane + column]) return true;
                            if (hi > s * h + Grid.WallHeight + 0.01f && lo < (s + 1) * h && (s + 1 >= m_Floors || !m_Mine[(s + 1) * plane + column])) return true;
                        }
                    int fm = Mathf.Clamp(Mathf.FloorToInt(((lo + hi) * 0.5f) / h), 0, Grid.Floors - 1);
                    int i = (fm * plane + column) * 2;
                    float bottom = m_Local[i], top = m_Local[i + 1];
                    const float e = 0.01f;
                    return top > bottom && hi > bottom + e && lo < top - e;
                }
                if (Shape)
                    for (int s = fLo; s <= fHi; s++)
                    {
                        if (Grid.RoomAt(s, x, z) != Id) return true;
                        // the slab over this storey's cell, unless the room goes on up through it (an atrium's void)
                        if (hi > s * h + Grid.WallHeight + 0.01f && lo < (s + 1) * h && Grid.RoomAt(s + 1, x, z) != Id) return true;
                    }
                int f = Mathf.Clamp(Mathf.FloorToInt(((lo + hi) * 0.5f) / h), 0, Grid.Floors - 1);
                if (Things == null || x < 0 || z < 0 || x >= Grid.NX || z >= Grid.NZ) return false;
                int c = CellIndex(Grid, f, x, z);
                if (!Things.HasFurniture(c)) return false;
                const float eps = 0.01f;
                return hi > Things.Bottom[c] + eps && lo < Things.Top[c] - eps;
            }
        }

        /// <summary>One room's surfaces and where its probes are; solved again whenever its lamps or its neighbours' light change.</summary>
        public sealed class Room
        {
            readonly List<Patch> m_Patches = new();
            readonly List<int> m_Probes = new(); // probe index (into Field)
            readonly List<Vector3> m_ProbeAt = new();
            readonly List<bool> m_ProbeOver = new();   // the probe was lifted out of furniture to just over it
            readonly List<bool> m_ProbeBuried = new(); // the probe stands inside furniture (its own cell does not hide anything)
            int[] m_ProbeFrom; // a buried probe answers with the nearest free one's light (its place in the lists), −1: its own
            readonly List<int> m_LinkPatch = new();
            readonly List<(int room, int link)> m_LinkTo = new();
            readonly List<float> m_LinkShare = new();
            Occluders m_Block;

            public int PatchCount => m_Patches.Count;
            /// <summary>The area of all its patches, passages included, m² (tests: a hole takes from the wall what it adds).</summary>
            internal float TotalArea
            {
                get
                {
                    float sum = 0f;
                    foreach (var p in m_Patches) sum += p.Area;
                    return sum;
                }
            }
            public int ProbeCount => m_Probes.Count;
            /// <summary>Open passages out of the room (the length of <see cref="Solve"/>'s incoming and through).</summary>
            public int LinkCount => m_LinkPatch.Count;
            /// <summary>For each passage: the room on its other side and the passage's index there.</summary>
            public (int room, int link) LinkTo(int link) => m_LinkTo[link];
            /// <summary>How much of the light that reaches a passage from its other side comes out here (1: open; a glass door's panes: less).</summary>
            public float LinkShare(int link) => m_LinkShare[link];

            internal void AddPatch(Vector3 p, Vector3 n, float area, Vector3 albedo, int link = -1) =>
                m_Patches.Add(new Patch { P = p, N = n, Area = area, Albedo = albedo, Link = link });
            internal void AddProbe(int index, Vector3 at, bool buried, bool over = false) { m_Probes.Add(index); m_ProbeAt.Add(at); m_ProbeBuried.Add(buried); m_ProbeOver.Add(over); }

            /// <summary>
            /// The probes left inside furniture (a cabinet up to the ceiling) answer with the light of the nearest free
            /// probe at their height: what stands on an open shelf is lit as what stands before the shelf, not as the
            /// inside of a shut box. Called once every probe is in.
            /// </summary>
            internal void LinkBuried(LightGrid grid)
            {
                m_ProbeFrom = new int[m_Probes.Count];
                var free = new Dictionary<int, int>();
                for (int k = 0; k < m_Probes.Count; k++)
                {
                    m_ProbeFrom[k] = -1;
                    if (!m_ProbeBuried[k]) free[m_Probes[k]] = k;
                }
                const int reach = 4; // cells
                for (int k = 0; k < m_Probes.Count; k++)
                {
                    if (!m_ProbeBuried[k]) continue;
                    int index = m_Probes[k];
                    int x = index % grid.NX, z = index / grid.NX % grid.NZ, layerOfFloor = index / (grid.NX * grid.NZ);
                    int best = int.MaxValue;
                    for (int dz = -reach; dz <= reach; dz++)
                        for (int dx = -reach; dx <= reach; dx++)
                        {
                            int nx = x + dx, nz = z + dz, d = dx * dx + dz * dz;
                            if (d == 0 || d >= best || nx < 0 || nz < 0 || nx >= grid.NX || nz >= grid.NZ) continue;
                            if (free.TryGetValue((layerOfFloor * grid.NZ + nz) * grid.NX + nx, out int other)) { best = d; m_ProbeFrom[k] = other; }
                        }
                }
            }
            internal int AddLink(int patch, float share = 1f) { m_LinkPatch.Add(patch); m_LinkTo.Add((-1, -1)); m_LinkShare.Add(share); return m_LinkPatch.Count - 1; }
            internal void Connect(int link, int room, int theirs) => m_LinkTo[link] = (room, theirs);
            internal void Block(Occluders block) => m_Block = block;

            // Which patches see each other and which patches each probe sees: one bit a pair, found once (the room does not
            // move), the rows side by side on all cores; with the patches' places in flat arrays the bounce and the gather walk
            // only the set bits. (2026-12-14: every bounce of every part walked all pairs through the patch list's 80-byte
            // copies — a hospital's solve took 22 s, a big corridor alone on one core. Keeping each pair's share instead was
            // faster still but held some 600 MB for that house.)
            long[] m_Seen, m_ProbeSeen;
            Vector3[] m_PatchAt, m_PatchNormal;
            float[] m_PatchArea;
            // How much of a round's step the next round's step is, per colour, late in the solve: the room's own number
            // (its shape and its surfaces' colours), measured once under even light on every surface — not under the lamps,
            // so every part of every solve is closed by the same number and a room's light stays the sum of its lamps'.
            Vector3 m_Gain;
            bool m_GainKnown;

            /// <summary>Development and tests: the share of a late round's light the next round keeps, per colour (after the first solve).</summary>
            public Vector3 Gain => m_Gain;

            /// <summary>Development: ordered pairs of patches that see each other, and probe–patch sights (after the first solve).</summary>
            public (long pairs, long taps) Sights => (m_PairCount, m_TapCount);
            long m_PairCount, m_TapCount;

            static void SetBit(long[] bits, long i) => System.Threading.Interlocked.Or(ref bits[i >> 6], 1L << (int)(i & 63));

            /// <summary>Finds which patches and probes see each other (once; a solve does it first if not yet done).</summary>
            public void See()
            {
                if (m_Seen != null) return;
                int n = m_Patches.Count, probes = m_ProbeAt.Count;
                var at = new Vector3[n];
                var normal = new Vector3[n];
                var area = new float[n];
                for (int i = 0; i < n; i++) { var q = m_Patches[i]; at[i] = q.P; normal[i] = q.N; area[i] = q.Area; }
                var block = m_Block;
                long seeFrom = System.Diagnostics.Stopwatch.GetTimestamp();
                var seen = new long[((long)n * n + 63) / 64];
                long pairs = 0;
                System.Threading.Tasks.Parallel.For(0, n, BackgroundCores.Options, i =>
                {
                    int count = 0;
                    for (int j = i + 1; j < n; j++)
                    {
                        var v = at[j] - at[i];
                        float r2 = v.sqrMagnitude;
                        if (r2 > Reach * Reach || r2 < 1e-12f || Vector3.Dot(normal[i], v) <= 0f || Vector3.Dot(normal[j], v) >= 0f) continue;
                        if (block != null && block.Blocked(at[i], at[j], false)) continue;
                        SetBit(seen, (long)i * n + j);
                        SetBit(seen, (long)j * n + i);
                        count += 2;
                    }
                    System.Threading.Interlocked.Add(ref pairs, count);
                });
                System.Threading.Interlocked.Add(ref SeePairTicks, System.Diagnostics.Stopwatch.GetTimestamp() - seeFrom);
                System.Threading.Interlocked.Add(ref PairCount, pairs);
                m_PairCount = pairs;
                var probeSeen = new long[((long)probes * n + 63) / 64];
                long sights = 0;
                System.Threading.Tasks.Parallel.For(0, probes, BackgroundCores.Options, k =>
                {
                    int count = 0;
                    if (m_ProbeFrom != null && m_ProbeFrom[k] >= 0) return; // (never gathers: takes a free probe's light)
                    var p = m_ProbeAt[k];
                    bool buried = m_ProbeBuried[k];
                    for (int j = 0; j < n; j++)
                    {
                        var v = at[j] - p;
                        if (v.sqrMagnitude > Reach * Reach || Vector3.Dot(normal[j], v) >= 0f) continue;
                        if (block != null && block.Blocked(p, at[j], buried)) continue;
                        SetBit(probeSeen, (long)k * n + j);
                        count++;
                    }
                    System.Threading.Interlocked.Add(ref sights, count);
                });
                System.Threading.Interlocked.Add(ref TapCount, sights);
                m_TapCount = sights;
                // (kept only when whole: a solve that failed half way is tried again)
                m_PatchAt = at; m_PatchNormal = normal; m_PatchArea = area;
                m_ProbeSeen = probeSeen;
                m_Seen = seen;
            }

            /// <summary>The first set bit at or after column <paramref name="from"/> in the row starting at bit <paramref name="rowStart"/> of an n-wide bit table, or n.</summary>
            static int NextSet(long[] bits, long rowStart, int n, int from)
            {
                while (from < n)
                {
                    long i = rowStart + from;
                    int shift = (int)(i & 63);
                    ulong word = (ulong)bits[i >> 6] >> shift;
                    if (word != 0)
                    {
                        int at = from + System.Numerics.BitOperations.TrailingZeroCount(word);
                        return at < n ? at : n;
                    }
                    from += 64 - shift;
                }
                return n;
            }

            /// <summary>
            /// Lights the patches by <paramref name="lamps"/> and by what comes in through the room's passages
            /// (<paramref name="incoming"/>, per link, may be null), bounces, writes every probe's six directions into
            /// <paramref name="into"/> and the light that reaches each passage from this side into <paramref name="through"/>
            /// (per link, may be null). Returns whether anything is lit.
            /// </summary>
            public bool Solve(IReadOnlyList<Lamp> lamps, IReadOnlyList<Vector3> incoming, uint[] into, Vector3[] through, IReadOnlyList<Glow> glows = null, Vector3 beam = default)
            {
                m_Local ??= new Vector3[m_Probes.Count * Axes];
                bool any = Solve(lamps, incoming, m_Local, through, glows, beam);
                for (int k = 0; k < m_Probes.Count; k++)
                    for (int a = 0; a < Axes; a++) into[m_Probes[k] * Axes + a] = any ? Pack(m_Local[k * Axes + a]) : 0u;
                return any;
            }

            Vector3[] m_Local;

            /// <summary>The house's probe (its index: six values from index × <see cref="Axes"/>) of the room's k-th.</summary>
            public int ProbeOf(int k) => m_Probes[k];

            /// <summary>
            /// The same, unpacked and in the room's own order: probe k's six directions from k × <see cref="Axes"/> of
            /// <paramref name="local"/> (<see cref="ProbeCount"/> × Axes long). Light adds up: solved once for a lamp of
            /// unit colour, the room's light for any colour of it is that times the colour (RoomGIField).
            /// <paramref name="glows"/> (may be null): sheets that glow by themselves — their light on the patches and,
            /// drawn by nothing else, straight on the probes too.
            /// <paramref name="beam"/> (not zero): the glows are windows a parallel beam of this direction comes through — only
            /// what it lands on is lit (the light itself draws that; the probes get what the lit patches send on).
            /// </summary>
            public bool Solve(IReadOnlyList<Lamp> lamps, IReadOnlyList<Vector3> incoming, Vector3[] local, Vector3[] through, IReadOnlyList<Glow> glows = null, Vector3 beam = default) =>
                SolveAll(new[] { new Part { Lamps = lamps, Incoming = incoming, Glows = glows, Beam = beam } }, new[] { local }, new[] { through })[0];

            /// <summary>One light source of <see cref="SolveAll"/>: what <see cref="Solve(IReadOnlyList{Lamp}, IReadOnlyList{Vector3}, Vector3[], Vector3[], IReadOnlyList{Glow}, Vector3)"/> takes.</summary>
            public struct Part
            {
                public IReadOnlyList<Lamp> Lamps;      // may be null
                internal IReadOnlyList<Vector3> Incoming; // per link, may be null
                internal IReadOnlyList<Glow> Glows;      // may be null
                internal Vector3 Beam;                   // not zero: the glows are windows this beam comes through
            }

            /// <summary>
            /// Every part solved as <see cref="Solve(IReadOnlyList{Lamp}, IReadOnlyList{Vector3}, Vector3[], Vector3[], IReadOnlyList{Glow}, Vector3)"/>
            /// would, side by side: what one patch gives another — the same for every light — is worked out once a pair and
            /// round for all of them (2026-12-14: a house was solved in 990 solves, each finding every pair's share again; the
            /// sums are the same, in the same order). <paramref name="locals"/>[p] (ProbeCount × Axes) and
            /// <paramref name="throughs"/>[p] (per link, may be null) as there; returns which parts light anything.
            /// </summary>
            public bool[] SolveAll(IReadOnlyList<Part> parts, Vector3[][] locals, Vector3[][] throughs)
            {
                long t = System.Diagnostics.Stopwatch.GetTimestamp();
                See();
                Spent(ref SeeTicks, t);
                int n = m_Patches.Count, m = parts.Count, probes = m_Probes.Count;
                var patches = m_Patches;
                var lit = new bool[m];
                var direct = new Vector3[m][];
                var start = new Vector3[m][];
                var live = new List<int>(m);
                for (int p = 0; p < m; p++)
                {
                    var part = parts[p];
                    bool beamed = part.Beam.sqrMagnitude > 0.5f;
                    var d = new Vector3[n];
                    var b0 = new Vector3[n];
                    t = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (part.Lamps != null)
                        for (int i = 0; i < n; i++)
                        {
                            var q = patches[i];
                            if (q.Link >= 0 && q.Albedo.sqrMagnitude <= 0f) continue; // (an open passage takes no light; a door of glass sends some back)
                            foreach (var l in part.Lamps)
                            {
                                var e = DirectAt(l, q.P, q.N);
                                if (e.sqrMagnitude > 0f && (m_Block == null || !m_Block.Blocked(l.Position, q.P, true))) d[i] += e;
                            }
                        }
                    Spent(ref LampTicks, t);
                    t = System.Diagnostics.Stopwatch.GetTimestamp();
                    bool any = false;
                    for (int i = 0; i < n; i++)
                    {
                        var q = patches[i];
                        if (q.Link >= 0)
                            b0[i] = (part.Incoming != null && q.Link < part.Incoming.Count ? part.Incoming[q.Link] : Vector3.zero) + Vector3.Scale(d[i], q.Albedo);
                        else
                        {
                            if (part.Glows != null)
                                foreach (var g in part.Glows)
                                {
                                    float w = beamed ? BeamShare(g, part.Beam, q.P, q.N) : GlowShare(g, q.P, q.N);
                                    if (w > 0f && (m_Block == null || !m_Block.Blocked(g.Position, q.P, true))) d[i] += new Vector3(w, w, w);
                                }
                            b0[i] = Vector3.Scale(d[i], q.Albedo);
                        }
                        any |= b0[i].sqrMagnitude > 1e-10f;
                    }
                    Spent(ref GlowTicks, t);
                    direct[p] = d;
                    start[p] = b0;
                    lit[p] = any;
                    if (any) live.Add(p);
                    else
                    {
                        Array.Clear(locals[p], 0, probes * Axes);
                        if (throughs != null && throughs[p] != null) Array.Clear(throughs[p], 0, throughs[p].Length);
                    }
                }
                int count = live.Count;
                if (count == 0) return lit;

                // the bounces, every live part at once: B[li × n + i] is patch i's light in the li-th live part
                t = System.Diagnostics.Stopwatch.GetTimestamp();
                // The rounds are few, and each bounce after them still carries a good half of the one before in a pale
                // room: the last round's step is carried to the end as a geometric series (Tail). Its ratio is the room's
                // own, measured here the first time in one more part — every surface under even light — beside the others.
                int rounds = Mathf.Max(1, Rounds);
                bool closes = !NoTail && rounds >= 3;
                bool measures = closes && !m_GainKnown;
                int slots = count + (measures ? 1 : 0);
                var B = new Vector3[slots * n];
                var next = new Vector3[slots * n];
                var got = new Vector3[slots * n]; // (what reached each patch in the last round it gathered in: the passages')
                for (int li = 0; li < count; li++) Array.Copy(start[live[li]], 0, B, li * n, n);
                if (measures)
                    for (int i = 0; i < n; i++) B[count * n + i] = patches[i].Link >= 0 ? Vector3.zero : patches[i].Albedo;
                var sum = new Vector3[slots];
                Vector3 step = Vector3.zero, stepBefore = Vector3.zero;
                var seen = m_Seen;
                var patchAt = m_PatchAt;
                var patchNormal = m_PatchNormal;
                var patchArea = m_PatchArea;
                // (a big room's rows side by side too: each row's sums are its own, so nothing changes but the time)
                bool wide = n >= WideRoom;
                for (int round = 1; round <= rounds; round++)
                {
                    bool last = round == rounds; // (the last round only gathers: what reaches each patch, for the passages)
                    var from = B;
                    var to = next;
                    void Row(int i, Vector3[] sum)
                    {
                        var pi = patches[i];
                        if (last && pi.Link < 0) return;
                        Array.Clear(sum, 0, slots);
                        var at = patchAt[i];
                        var facing = patchNormal[i];
                        long row = (long)i * n;
                        // (the patches i sees, in order: each part's sum as its own solve adds it)
                        for (int j = NextSet(seen, row, n, 0); j < n; j = NextSet(seen, row, n, j + 1))
                        {
                            var v = patchAt[j] - at;
                            float r2 = v.sqrMagnitude;
                            float r = Mathf.Sqrt(r2);
                            float ci = Vector3.Dot(facing, v) / r, cj = -Vector3.Dot(patchNormal[j], v) / r;
                            float share = patchArea[j] * ci * cj / (Mathf.PI * r2 + patchArea[j]);
                            for (int li = 0, at2 = j; li < slots; li++, at2 += n)
                            {
                                var bj = from[at2];
                                if (bj.x + bj.y + bj.z <= 0f) continue;
                                sum[li] += bj * share;
                            }
                        }
                        for (int li = 0, k = i; li < count; li++, k += n)
                        {
                            got[k] = sum[li];
                            // (a passage holds what came in through it; a door of glass adds what it sends back of this room's)
                            to[k] = pi.Link >= 0 ? start[live[li]][i] + Vector3.Scale(sum[li], pi.Albedo) : Vector3.Scale(direct[live[li]][i] + sum[li], pi.Albedo);
                        }
                        // (the measuring part: even light, 1, on every surface; nothing comes in through the passages)
                        if (measures) to[count * n + i] = pi.Link >= 0 ? Vector3.zero : Vector3.Scale(Vector3.one + sum[count], pi.Albedo);
                    }
                    if (wide)
                        System.Threading.Tasks.Parallel.For(0, n, BackgroundCores.Options, () => new Vector3[slots], (i, _, sum) => { Row(i, sum); return sum; }, _ => { });
                    else
                        for (int i = 0; i < n; i++) Row(i, sum);
                    if (last) break;
                    (B, next) = (next, B); // (this round's light is the next one's source)
                    if (measures && round >= rounds - 2)
                    {
                        // (this round's step over the room, by area: in order, so the same room measures the same)
                        stepBefore = step;
                        step = Vector3.zero;
                        for (int i = 0, k = count * n; i < n; i++, k++) step += (B[k] - next[k]) * patchArea[i];
                    }
                    if (closes && round == rounds - 1)
                    {
                        if (measures)
                        {
                            m_Gain = new Vector3(stepBefore.x > 1e-9f ? Mathf.Clamp(step.x / stepBefore.x, 0f, MaxGain) : 0f,
                                stepBefore.y > 1e-9f ? Mathf.Clamp(step.y / stepBefore.y, 0f, MaxGain) : 0f,
                                stepBefore.z > 1e-9f ? Mathf.Clamp(step.z / stepBefore.z, 0f, MaxGain) : 0f);
                            m_GainKnown = true;
                        }
                        // every bounce still to come, on top of the last round's (the passages' pieces hold what came in: no step)
                        var tail = new Vector3(Tail(m_Gain.x), Tail(m_Gain.y), Tail(m_Gain.z));
                        for (int li = 0; li < count; li++)
                            for (int i = 0, k = li * n; i < n; i++, k++)
                                B[k] += Vector3.Scale(B[k] - next[k], tail);
                    }
                }
                Spent(ref BounceTicks, t);
                t = System.Diagnostics.Stopwatch.GetTimestamp();
                if (throughs != null)
                    for (int li = 0; li < count; li++)
                    {
                        var through = throughs[live[li]];
                        if (through == null) continue;
                        for (int k = 0; k < m_LinkPatch.Count && k < through.Length; k++) through[k] = got[li * n + m_LinkPatch[k]];
                    }
                // what falls on a surface at each probe, facing +x, −x, +y, −y, +z, −z
                const int stride = Axes * 3;
                float back = Mathf.Max(0f, Back), back2 = back * back;
                void Probe(int k, float[] e3)
                {
                    if (m_ProbeFrom != null && m_ProbeFrom[k] >= 0) return; // (takes a free probe's light: below)
                    var at = m_ProbeAt[k];
                    Array.Clear(e3, 0, e3.Length);
                    long probeRow = (long)k * n;
                    for (int j = NextSet(m_ProbeSeen, probeRow, n, 0); j < n; j = NextSet(m_ProbeSeen, probeRow, n, j + 1))
                    {
                        var v = patchAt[j] - at;
                        float r2 = v.sqrMagnitude;
                        if (r2 < 1e-6f) continue;
                        var nj = patchNormal[j];
                        float area = patchArea[j];
                        float nv = Vector3.Dot(nj, v); // (under 0: the patch faces the point)
                        // from above and below: at the probe
                        int ay = v.y > 0f ? 2 : 3;
                        float wy = nv < 0f ? Falls(area, Mathf.Abs(v.y), r2, nv) : 0f;
                        // sideways: on a face half a cell behind the probe, each way its own (ProbeBack)
                        float wx0 = Falls(area, v.x + back, r2 + 2f * back * v.x + back2, nv + back * nj.x);
                        float wx1 = Falls(area, back - v.x, r2 - 2f * back * v.x + back2, nv - back * nj.x);
                        float wz0 = Falls(area, v.z + back, r2 + 2f * back * v.z + back2, nv + back * nj.z);
                        float wz1 = Falls(area, back - v.z, r2 - 2f * back * v.z + back2, nv - back * nj.z);
                        for (int li = 0, o = 0, bj0 = j; li < count; li++, o += stride, bj0 += n)
                        {
                            var bj = B[bj0];
                            if (bj.x + bj.y + bj.z <= 0f) continue;
                            if (wx0 > 0f) Add(e3, o, 0, wx0, bj);
                            if (wx1 > 0f) Add(e3, o, 1, wx1, bj);
                            if (wy > 0f) Add(e3, o, ay, wy, bj);
                            if (wz0 > 0f) Add(e3, o, 4, wz0, bj);
                            if (wz1 > 0f) Add(e3, o, 5, wz1, bj);
                        }
                    }
                    for (int li = 0, o = 0; li < count; li++, o += stride)
                    {
                        var part = parts[live[li]];
                        if (part.Glows != null && part.Beam.sqrMagnitude <= 0.5f)
                            foreach (var g in part.Glows)
                            {
                                var v = g.Position - at;
                                float r2 = v.sqrMagnitude;
                                if (r2 < 1e-6f || r2 > Reach * Reach) continue;
                                float r = Mathf.Sqrt(r2);
                                var d = v / r;
                                float from = -Vector3.Dot(g.Normal, d);
                                if (from <= 0f || (m_Block != null && m_Block.Blocked(g.Position, at, true))) continue;
                                float w = g.Area * from / (Mathf.PI * r2 + g.Area);
                                Add(e3, o, d.x > 0f ? 0 : 1, Mathf.Abs(d.x) * w, Vector3.one);
                                Add(e3, o, d.y > 0f ? 2 : 3, Mathf.Abs(d.y) * w, Vector3.one);
                                Add(e3, o, d.z > 0f ? 4 : 5, Mathf.Abs(d.z) * w, Vector3.one);
                            }
                        // (a probe lifted over furniture answers for what is inside it too: the lit top right under it is no
                        // light from below for a shelf's underside)
                        if (m_ProbeOver[k]) { e3[o + 9] = 0f; e3[o + 10] = 0f; e3[o + 11] = 0f; }
                        var local = locals[live[li]];
                        for (int a = 0; a < Axes; a++) local[k * Axes + a] = new Vector3(e3[o + a * 3], e3[o + a * 3 + 1], e3[o + a * 3 + 2]);
                    }
                }
                if (wide)
                    System.Threading.Tasks.Parallel.For(0, probes, BackgroundCores.Options, () => new float[count * stride], (k, _, e3) => { Probe(k, e3); return e3; }, _ => { });
                else
                {
                    var e3 = new float[count * stride];
                    for (int k = 0; k < probes; k++) Probe(k, e3);
                }
                if (m_ProbeFrom != null)
                    foreach (int p in live)
                    {
                        var local = locals[p];
                        for (int k = 0; k < probes; k++)
                        {
                            if (m_ProbeFrom[k] < 0) continue;
                            for (int a = 0; a < Axes; a++) local[k * Axes + a] = local[m_ProbeFrom[k] * Axes + a];
                        }
                    }
                Spent(ref GatherTicks, t);
                System.Threading.Interlocked.Add(ref GatherCalls, count);
                return lit;
            }

            /// <summary>The kinds of patch <see cref="Balance"/> tells apart.</summary>
            public static readonly string[] BalanceKinds = { "floor", "ceiling", "upright faces", "tops of furniture", "undersides" };

            /// <summary>
            /// Development: where the lamps' light lands in the room and how much of it the surfaces send on. Per kind of
            /// patch (<see cref="BalanceKinds"/>): its area, the light that falls on it (area × direct light, the mean of
            /// r, g, b) and the part of that it sends on (× its albedo). What lands cannot be more than the lamps give: a
            /// flat panel's whole light is π × its intensity straight down.
            /// </summary>
            public float[,] Balance(IReadOnlyList<Lamp> lamps)
            {
                var kinds = new float[BalanceKinds.Length, 3];
                foreach (var q in m_Patches)
                {
                    if (q.Link >= 0) continue;
                    float h = q.P.y - Mathf.Floor(q.P.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight;
                    int kind = q.N.y > 0.9f ? (h < 0.1f ? 0 : 3) : q.N.y < -0.9f ? (h > LevelMetrics.WallHeight - 0.1f ? 1 : 4) : 2;
                    var e = Vector3.zero;
                    foreach (var l in lamps)
                    {
                        var one = DirectAt(l, q.P, q.N);
                        if (one.sqrMagnitude > 0f && (m_Block == null || !m_Block.Blocked(l.Position, q.P, true))) e += one;
                    }
                    var sent = Vector3.Scale(e, q.Albedo);
                    kinds[kind, 0] += q.Area;
                    kinds[kind, 1] += q.Area * (e.x + e.y + e.z) / 3f;
                    kinds[kind, 2] += q.Area * (sent.x + sent.y + sent.z) / 3f;
                }
                return kinds;
            }

            /// <summary>The bands <see cref="Bands"/> tells apart: a patch by the way it faces and its height over its storey's floor.</summary>
            public static readonly string[] BandNames =
            {
                "floor", "ceiling", "upright under 0.9 m", "upright 0.9-2.1 m", "upright over 2.1 m",
                "top under 0.7 m", "top 0.7-1.1 m", "top 1.1-1.6 m", "top 1.6-2.0 m", "top over 2.0 m", "underside",
            };

            /// <summary>
            /// Development: <see cref="Balance"/> in finer bands (<see cref="BandNames"/>), and what each band's lit
            /// patches send in one bounce to <paramref name="points"/> on surfaces facing <paramref name="facing"/> — to
            /// set beside rays cast at the room's real meshes (Logs/onelamp/landing.py). Per band: its area, the lamps'
            /// light on it, what it sends on, then a value per point (the mean of r, g, b).
            /// </summary>
            public float[,] Bands(IReadOnlyList<Lamp> lamps, IReadOnlyList<Vector3> points, Vector3 facing)
            {
                var bands = new float[BandNames.Length, 3 + points.Count];
                foreach (var q in m_Patches)
                {
                    if (q.Link >= 0) continue;
                    float h = q.P.y - Mathf.Floor(q.P.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight;
                    int band = q.N.y > 0.9f ? (h < 0.1f ? 0 : h < 0.7f ? 5 : h < 1.1f ? 6 : h < 1.6f ? 7 : h < 2f ? 8 : 9)
                        : q.N.y < -0.9f ? (h > LevelMetrics.WallHeight - 0.1f ? 1 : 10)
                        : h < 0.9f ? 2 : h < 2.1f ? 3 : 4;
                    var e = Vector3.zero;
                    foreach (var l in lamps)
                    {
                        var one = DirectAt(l, q.P, q.N);
                        if (one.sqrMagnitude > 0f && (m_Block == null || !m_Block.Blocked(l.Position, q.P, true))) e += one;
                    }
                    var b = Vector3.Scale(e, q.Albedo);
                    float sends = (b.x + b.y + b.z) / 3f;
                    bands[band, 0] += q.Area;
                    bands[band, 1] += q.Area * (e.x + e.y + e.z) / 3f;
                    bands[band, 2] += q.Area * sends;
                    if (sends <= 0f) continue;
                    for (int k = 0; k < points.Count; k++)
                    {
                        // (the share a patch gives a probe in the solve's gather, for a surface facing one way)
                        var v = q.P - points[k];
                        float r2 = v.sqrMagnitude;
                        if (r2 < 1e-6f || r2 > Reach * Reach) continue;
                        float r = Mathf.Sqrt(r2);
                        float ci = Vector3.Dot(facing, v) / r, cj = -Vector3.Dot(q.N, v) / r;
                        // (the sight as the gather takes it: from the point, the patch's own cell hiding it too)
                        if (ci <= 0f || cj <= 0f || (m_Block != null && m_Block.Blocked(points[k], q.P, false))) continue;
                        bands[band, 3 + k] += sends * q.Area * ci * cj / (Mathf.PI * r2 + q.Area);
                    }
                }
                return bands;
            }

            /// <summary>
            /// The share of a patch's light that falls on a face at a point (pure): <paramref name="along"/> is the way to
            /// the patch measured along the face's normal (0 or less: behind the face), <paramref name="r2"/> the distance
            /// squared, <paramref name="nv"/> the patch's normal · the way to it (0 or more: it looks away).
            /// </summary>
            internal static float Falls(float area, float along, float r2, float nv)
            {
                if (along <= 0f || nv >= 0f || r2 < 1e-6f) return 0f;
                // (area × cos at the patch × cos at the face ÷ (π r² + area): the two cosines are −nv ÷ r and along ÷ r)
                return area * -nv * along / (r2 * (Mathf.PI * r2 + area));
            }

            static void Add(float[] e, int offset, int axis, float w, Vector3 b)
            {
                e[offset + axis * 3] += b.x * w;
                e[offset + axis * 3 + 1] += b.y * w;
                e[offset + axis * 3 + 2] += b.z * w;
            }

            /// <summary>
            /// The light <paramref name="lamps"/> put straight on the room's probes (the solve gives them only what
            /// surfaces send on): for lamps nothing else draws — a ceiling grid's panels without a Light of their own.
            /// Behind the room's own shape and its furniture's boxes there is none; no shadow finer than that. Written
            /// over <paramref name="local"/> (probe k's six directions from k × <see cref="Axes"/>). Reads only what the
            /// room was built with: safe beside a running <see cref="Solve(IReadOnlyList{Lamp}, IReadOnlyList{Vector3}, Vector3[], Vector3[], IReadOnlyList{Glow}, Vector3)"/>.
            /// <paramref name="unhidden"/>: nothing hides it here — whoever draws with it takes away what the walls and
            /// the furniture hide by a finer map of its own (the house's baked lamp shadows, <see cref="LampBake"/>:
            /// hidden here too, the same shadow would be taken twice).
            /// </summary>
            public bool Direct(IReadOnlyList<Lamp> lamps, Vector3[] local, bool unhidden = false)
            {
                Array.Clear(local, 0, m_Probes.Count * Axes);
                bool any = false;
                for (int k = 0; k < m_Probes.Count; k++)
                {
                    if (m_ProbeFrom != null && m_ProbeFrom[k] >= 0) continue; // (takes a free probe's light: below)
                    var at = m_ProbeAt[k];
                    foreach (var l in lamps)
                    {
                        var v = l.Position - at;
                        float r2 = v.sqrMagnitude;
                        if (r2 < 1e-6f || r2 >= l.Range * l.Range) continue;
                        // (what a surface facing the lamp gets there; each direction its cosine's share of it)
                        var d = v / Mathf.Sqrt(r2);
                        var e = DirectAt(l, at, d);
                        if (e.sqrMagnitude <= 0f || (!unhidden && m_Block != null && m_Block.Blocked(l.Position, at, true))) continue;
                        any = true;
                        local[k * Axes + (d.x > 0f ? 0 : 1)] += e * Mathf.Abs(d.x);
                        local[k * Axes + (d.y > 0f ? 2 : 3)] += e * Mathf.Abs(d.y);
                        local[k * Axes + (d.z > 0f ? 4 : 5)] += e * Mathf.Abs(d.z);
                    }
                }
                if (m_ProbeFrom != null)
                    for (int k = 0; k < m_Probes.Count; k++)
                    {
                        if (m_ProbeFrom[k] < 0) continue;
                        for (int a = 0; a < Axes; a++) local[k * Axes + a] = local[m_ProbeFrom[k] * Axes + a];
                    }
                return any;
            }

            /// <summary>
            /// Adds to <paramref name="local"/> the light that <paramref name="lamps"/> of a room beyond an open passage
            /// put straight on this room's probes (panels nothing draws: <see cref="Direct"/> lights only their own room):
            /// what of it comes through the passage — every wall the straight line crosses must be open
            /// (<see cref="LightGrid.Opens"/>) — and past this room's furniture. Same storey only.
            /// </summary>
            public bool Spill(LightGrid grid, IReadOnlyList<Lamp> lamps, Vector3[] local)
            {
                bool any = false;
                var spill = new Vector3[m_Probes.Count * Axes];
                for (int k = 0; k < m_Probes.Count; k++)
                {
                    if (m_ProbeFrom != null && m_ProbeFrom[k] >= 0) continue;
                    var at = m_ProbeAt[k];
                    foreach (var l in lamps)
                    {
                        var v = l.Position - at;
                        float r2 = v.sqrMagnitude;
                        if (r2 < 1e-6f || r2 >= l.Range * l.Range) continue;
                        var d = v / Mathf.Sqrt(r2);
                        var e = DirectAt(l, at, d);
                        if (e.sqrMagnitude <= 0f || !Through(grid, l.Position, at)) continue;
                        if (m_Block != null && !m_Block.Shape && m_Block.Blocked(l.Position, at, true)) continue;
                        any = true;
                        spill[k * Axes + (d.x > 0f ? 0 : 1)] += e * Mathf.Abs(d.x);
                        spill[k * Axes + (d.y > 0f ? 2 : 3)] += e * Mathf.Abs(d.y);
                        spill[k * Axes + (d.z > 0f ? 4 : 5)] += e * Mathf.Abs(d.z);
                    }
                }
                if (!any) return false;
                for (int k = 0; k < m_Probes.Count; k++)
                {
                    int from = m_ProbeFrom != null && m_ProbeFrom[k] >= 0 ? m_ProbeFrom[k] : k;
                    for (int a = 0; a < Axes; a++) local[k * Axes + a] += spill[from * Axes + a];
                }
                return true;
            }

            /// <summary>Nothing shut stands on the straight line from a to b on a's storey (pure): every cell side it crosses is open.</summary>
            public static bool Through(LightGrid grid, Vector3 a, Vector3 b)
            {
                const float h = LevelMetrics.FloorHeight;
                int f = Mathf.FloorToInt((a.y - 0.5f) / h);
                if (f != Mathf.FloorToInt(b.y / h) || f < 0 || f >= grid.Floors) return false;
                float inv = 1f / HousePlan.Res;
                float ax = a.x * inv, az = a.z * inv, dx = (b.x - a.x) * inv, dz = (b.z - a.z) * inv;
                int cx = Mathf.FloorToInt(ax), cz = Mathf.FloorToInt(az), ex = Mathf.FloorToInt(b.x * inv), ez = Mathf.FloorToInt(b.z * inv);
                int stepX = dx > 0f ? 1 : -1, stepZ = dz > 0f ? 1 : -1;
                float tDeltaX = Mathf.Abs(dx) > 1e-9f ? 1f / Mathf.Abs(dx) : float.MaxValue;
                float tDeltaZ = Mathf.Abs(dz) > 1e-9f ? 1f / Mathf.Abs(dz) : float.MaxValue;
                float tMaxX = Mathf.Abs(dx) > 1e-9f ? ((dx > 0f ? cx + 1 : cx) - ax) / dx : float.MaxValue;
                float tMaxZ = Mathf.Abs(dz) > 1e-9f ? ((dz > 0f ? cz + 1 : cz) - az) / dz : float.MaxValue;
                for (int guard = 0; guard < 4096 && (cx != ex || cz != ez); guard++)
                {
                    if (Mathf.Min(tMaxX, tMaxZ) > 1f) break; // (past b: rounding at a cell's edge)
                    if (tMaxX < tMaxZ)
                    {
                        if (!grid.Opens(f, cx, cz, stepX, 0)) return false;
                        cx += stepX;
                        tMaxX += tDeltaX;
                    }
                    else
                    {
                        if (!grid.Opens(f, cx, cz, 0, stepZ)) return false;
                        cz += stepZ;
                        tMaxZ += tDeltaZ;
                    }
                }
                return true;
            }

        }

        /// <summary>The light a lamp puts on a point of a surface facing <paramref name="normal"/> (URP's spot: inverse square, cone, cosine).</summary>
        public static Vector3 DirectAt(Lamp l, Vector3 point, Vector3 normal)
        {
            var v = point - l.Position;
            float dist = v.magnitude;
            if (dist < 1e-4f) return Vector3.zero;
            var dir = v / dist;
            float facing = -Vector3.Dot(normal, dir);
            if (facing <= 0f) return Vector3.zero;
            float cone = l.Outer > 0f ? LightMath.SpotFactor(Vector3.Angle(dir, l.Aim == Vector3.zero ? Vector3.down : l.Aim), l.Inner, l.Outer)
                : !l.Fixture ? 1f
                : l.Pool > 0f ? LightMath.PoolCookie(dir.y, l.Up) * LightMath.PoolGain(l.Pool)
                : LightMath.Cookie(dir.y, l.Up);
            return l.Color * (LightMath.Attenuation(dist, l.Range) * cone * facing);
        }

        /// <summary>A probe's direction (11, 11 and 10 bits, square-rooted over <see cref="MaxLevel"/>).</summary>
        public static uint Pack(Vector3 e)
        {
            uint r = (uint)Mathf.RoundToInt(Mathf.Sqrt(Mathf.Clamp01(e.x / MaxLevel)) * 2047f);
            uint g = (uint)Mathf.RoundToInt(Mathf.Sqrt(Mathf.Clamp01(e.y / MaxLevel)) * 2047f);
            uint b = (uint)Mathf.RoundToInt(Mathf.Sqrt(Mathf.Clamp01(e.z / MaxLevel)) * 1023f);
            return (r << 21) | (g << 10) | b;
        }

        public static Vector3 Unpack(uint c)
        {
            float r = ((c >> 21) & 2047u) / 2047f, g = ((c >> 10) & 2047u) / 2047f, b = (c & 1023u) / 1023f;
            return new Vector3(r * r, g * g, b * b) * MaxLevel;
        }

        /// <summary>The probe index of a cell at a height layer (6 uints from index × 6).</summary>
        public static int ProbeIndex(LightGrid grid, int f, int layer, int x, int z) => ((f * Layers + layer) * grid.NZ + z) * grid.NX + x;

        static Vector3 Grey(float a) => new(a, a, a);

        /// <summary>
        /// Every room's patches and probes, from the light grid (the same rooms, the same shut and open sides), coloured and
        /// furnished by <paramref name="things"/> (null: grey and empty); the passages between rooms linked both ways.
        /// </summary>
        public static Room[] Build(LightGrid grid, int rooms, Surfaces things = null)
        {
            var heights = HeightsOf(grid.WallHeight);
            var result = new Room[rooms];
            for (int i = 0; i < rooms; i++) result[i] = new Room();
            var block = new Occluders[rooms];
            var minX = new int[rooms]; var maxX = new int[rooms]; var minZ = new int[rooms]; var maxZ = new int[rooms];
            var cells = new int[rooms]; var floorOf = new int[rooms];
            for (int i = 0; i < rooms; i++) { minX[i] = minZ[i] = int.MaxValue; maxX[i] = maxZ[i] = int.MinValue; floorOf[i] = -1; }
            var open = new Dictionary<(int f, int x, int z, int axis, int k), (int room, int link)>();
            float res = HousePlan.Res, area = res * res;
            for (int f = 0; f < grid.Floors; f++)
                for (int z = 0; z < grid.NZ; z++)
                    for (int x = 0; x < grid.NX; x++)
                    {
                        int id = grid.RoomAt(f, x, z);
                        if (id < 0 || id >= rooms) continue;
                        var room = result[id];
                        block[id] ??= new Occluders { Grid = grid, Things = things, Id = id };
                        cells[id]++;
                        minX[id] = Mathf.Min(minX[id], x); maxX[id] = Mathf.Max(maxX[id], x);
                        minZ[id] = Mathf.Min(minZ[id], z); maxZ[id] = Mathf.Max(maxZ[id], z);
                        if (floorOf[id] < 0) floorOf[id] = f;
                        else if (floorOf[id] != f) block[id].Shape = true; // (a room of several storeys: its ray goes through the slab's hole)
                        float y0 = f * LevelMetrics.FloorHeight;
                        float cx = (x + 0.5f) * res, cz = (z + 0.5f) * res;
                        int c = CellIndex(grid, f, x, z);
                        bool furnished = things != null && things.HasFurniture(c);
                        float bottom = furnished ? things.Bottom[c] - y0 : 0f, top = furnished ? things.Top[c] - y0 : 0f;
                        var paint = furnished ? things.Albedo[c] : Vector3.zero;
                        if (furnished)
                        {
                            block[id].Low = Mathf.Min(block[id].Low, things.Bottom[c]);
                            block[id].High = Mathf.Max(block[id].High, things.Top[c]);
                        }
                        for (int layer = 0; layer < Layers; layer++)
                        {
                            float h = heights[layer];
                            bool buried = furnished && h > bottom && h < top;
                            // a probe inside furniture stands just over it instead: what lies on a bench or a shelf is lit
                            // as the bench's top is, not as the inside of a box (a cabinet up to the ceiling keeps its own)
                            bool over = buried && top + OverTop < grid.WallHeight - 0.05f;
                            if (over) { h = top + OverTop; buried = false; }
                            room.AddProbe(ProbeIndex(grid, f, layer, x, z), new Vector3(cx, y0 + h, cz), buried, over);
                        }
                        bool below = grid.RoomAt(f - 1, x, z) == id, above = grid.RoomAt(f + 1, x, z) == id;
                        if (!below && !(furnished && bottom < Touch))
                        {
                            var p = new Vector3(cx, y0 + Lift, cz);
                            room.AddPatch(p, Vector3.up, area, things?.Finish?.Invoke(p, Vector3.up) ?? Grey(FloorAlbedo));
                        }
                        if (!above && !(furnished && top > grid.WallHeight - Touch))
                        {
                            var p = new Vector3(cx, y0 + grid.WallHeight - Lift, cz);
                            room.AddPatch(p, Vector3.down, area, things?.Finish?.Invoke(p, Vector3.down) ?? Grey(CeilingAlbedo));
                        }
                        if (furnished)
                        {
                            if (top < grid.WallHeight - Touch) room.AddPatch(new Vector3(cx, y0 + top + Lift, cz), Vector3.up, area, paint);
                            if (bottom > Touch) room.AddPatch(new Vector3(cx, y0 + bottom - Lift, cz), Vector3.down, area, paint);
                        }
                        float wallTop = above ? LevelMetrics.FloorHeight : grid.WallHeight;
                        for (int s = 0; s < 4; s++)
                        {
                            int dx = s == 0 ? 1 : s == 1 ? -1 : 0, dz = s == 2 ? 1 : s == 3 ? -1 : 0;
                            Side(grid, room, f, x, z, dx, dz, id, y0, wallTop, things, open, result);
                            if (furnished) FurnitureSide(grid, room, f, x, z, dx, dz, id, y0, bottom, top, paint, things);
                        }
                    }
            for (int i = 0; i < rooms; i++)
            {
                var b = block[i];
                if (b == null) continue;
                // a rectangle on one storey: nothing of its own shape stands in the way, only furniture
                if (cells[i] != (maxX[i] - minX[i] + 1) * (maxZ[i] - minZ[i] + 1)) b.Shape = true;
                if (!(b.Shape || b.Low <= b.High)) continue;
                b.Prepare(minX[i], maxX[i], minZ[i], maxZ[i]);
                result[i].Block(b);
            }
            if (things != null)
                foreach (var room in result) room.LinkBuried(grid);
            return result;
        }

        /// <summary>A wall strip on a side of a cell where the next cell is not the room; an open passage is linked to its other side.</summary>
        static void Side(LightGrid grid, Room room, int f, int x, int z, int dx, int dz, int id, float y0, float top, Surfaces things,
            Dictionary<(int, int, int, int, int), (int room, int link)> open, Room[] rooms)
        {
            if (grid.RoomAt(f, x + dx, z + dz) == id) return;
            float res = HousePlan.Res;
            bool passage = grid.Opens(f, x, z, dx, dz);
            var n = new Vector3(-dx, 0f, -dz);
            float wx = (x + 0.5f + dx * 0.5f) * res, wz = (z + 0.5f + dz * 0.5f) * res;
            // a passage is cut the same on both sides (a storey's height, the same pieces: they pair by index); above it, wall
            // (a window between rooms: the hole from its sill to its head, wall under and over it)
            bool window = !passage && grid.Window(f, x, z, dx, dz);
            // (a shut door of glass between two rooms, a crawl way or a hole in the wall: from its sill to its head, what it lets through)
            (float passes, float returns, float sill, float head) pane = (1f, 0f, 0f, 0f);
            bool glazed = !passage && !window && things?.Panes != null && grid.RoomAt(f, x + dx, z + dz) >= 0
                && things.Panes.TryGetValue((f, dx < 0 ? x - 1 : x, dz < 0 ? z - 1 : z, dx != 0 ? 0 : 1), out pane);
            if (!glazed) pane = (1f, 0f, 0f, 0f);
            float sill = window ? Mathf.Min(top, LevelMetrics.InnerWindowSill) : glazed ? Mathf.Min(top, pane.sill) : 0f;
            float cut = passage ? Mathf.Min(top, grid.HeadOf(f, x, z, dx, dz)) : window ? Mathf.Min(top, LevelMetrics.InnerWindowSill + LevelMetrics.InnerWindowHeight)
                : glazed ? Mathf.Min(top, pane.head) : 0f;
            int underPieces = sill > 0.05f ? Mathf.Max(1, Mathf.RoundToInt(sill / WallStep)) : 0;
            int openPieces = passage || window || glazed ? Mathf.Max(1, Mathf.RoundToInt((cut - sill) / WallStep)) : 0;
            int wallPieces = top - cut > 0.05f ? Mathf.Max(1, Mathf.RoundToInt((top - cut) / WallStep)) : 0;
            for (int k = -underPieces; k < openPieces + wallPieces; k++)
            {
                bool hole = k >= 0 && k < openPieces;
                float h = k < 0 ? sill / underPieces : hole ? (cut - sill) / openPieces : (top - cut) / wallPieces;
                float from = k < 0 ? (k + underPieces) * h : hole ? sill + k * h : cut + (k - openPieces) * h;
                var p = new Vector3(wx, y0 + from + 0.5f * h, wz) + n * Lift;
                if (!hole)
                {
                    room.AddPatch(p, n, res * h, things?.Finish?.Invoke(p, n) ?? Grey(WallAlbedo));
                    continue;
                }
                int link = room.AddLink(room.PatchCount, pane.passes);
                room.AddPatch(p, n, res * h, Grey(pane.returns), link);
                var key = (f, dx < 0 ? x - 1 : x, dz < 0 ? z - 1 : z, dx != 0 ? 0 : 1, k);
                int other = grid.RoomAt(f, x + dx, z + dz);
                if (open.TryGetValue(key, out var them) && them.room == other)
                {
                    room.Connect(link, them.room, them.link);
                    rooms[them.room].Connect(them.link, id, link);
                    open.Remove(key);
                }
                else open[key] = (id, link);
            }
        }

        /// <summary>The free part of a furniture box's side toward the next cell of the room (not against a wall, not against a taller box).</summary>
        static void FurnitureSide(LightGrid grid, Room room, int f, int x, int z, int dx, int dz, int id, float y0, float bottom, float top, Vector3 paint, Surfaces things)
        {
            if (grid.RoomAt(f, x + dx, z + dz) != id) return;
            float lo = bottom, hi = top;
            int nc = CellIndex(grid, f, x + dx, z + dz);
            if (things.HasFurniture(nc))
            {
                float nb = things.Bottom[nc] - y0, nt = things.Top[nc] - y0;
                // what the neighbour's box leaves of this side: the bigger part above or below it
                float above = hi - Mathf.Max(lo, nt), below = Mathf.Min(hi, nb) - lo;
                if (above <= Touch && below <= Touch) return;
                if (above >= below) lo = Mathf.Max(lo, nt); else hi = Mathf.Min(hi, nb);
            }
            float res = HousePlan.Res;
            var n = new Vector3(dx, 0f, dz);
            float wx = (x + 0.5f + dx * 0.5f) * res, wz = (z + 0.5f + dz * 0.5f) * res;
            int pieces = Mathf.Max(1, Mathf.RoundToInt((hi - lo) / WallStep));
            float h = (hi - lo) / pieces;
            for (int k = 0; k < pieces; k++)
                room.AddPatch(new Vector3(wx, y0 + lo + (k + 0.5f) * h, wz) + n * Lift, n, res * h, paint);
        }
    }
}
