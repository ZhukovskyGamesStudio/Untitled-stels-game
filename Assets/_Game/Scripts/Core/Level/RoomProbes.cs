using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The rooms' own reflections (pure rules): every room has a reflection probe (a corridor or an
    /// L of rooms several: <see cref="Boxes"/>) — a cube picture from its middle, laid back onto its walls as a box — so that gloss and metal have something to mirror beyond what happens to
    /// be on the screen. A picture only: robots read the light through <see cref="LightSource"/>. A probe is taken again
    /// when its room's lamps change, and its strength follows the lamps at once (a room switched off mirrors nothing
    /// while its new picture is still being taken).
    /// </summary>
    public static class RoomProbes
    {
        /// <summary>Probes are taken only this near the camera, metres: farther lamps are not drawn (<see cref="LightBudget"/>), the picture would be dark.</summary>
        public const float Reach = 14f;
        /// <summary>
        /// The room the camera stands in is taken again this often, seconds: doors, drawers and robots have moved. Each face
        /// is a render of the house round it (~8 ms of main thread, 2026-12-04 scenario "spikes": at 12 s it was a quarter
        /// of all long frames); a 128-pixel blurred picture does not show a moved drawer soon anyway.
        /// </summary>
        public const float RefreshEvery = 60f;
        /// <summary>A room's lamps changed by this share: its picture is stale.</summary>
        public const float Changed = 0.05f;
        /// <summary>The probe's eye above the room's floor, metres.</summary>
        public const float EyeHeight = 1.5f;

        /// <summary>A stretch of a room longer than this and twice its width is cut into several, metres: one picture laid on a 30 m corridor's box is stretched over all of it.</summary>
        public const float Longest = 14f;
        /// <summary>A part of a room under this, m², or narrower than <see cref="Narrow"/>, metres, has no picture of its own: it goes to the part beside it.</summary>
        public const float Least = 6f, Narrow = 1.8f;
        /// <summary>A room that fills this share of its bounding box is one box: a corner cut off or a step in a wall is no second room.</summary>
        public const float Whole = 0.8f;
        /// <summary>The boxes reach this far past the rooms' outlines, metres: these run along the walls' axes, and so do the panes of windows and doors.</summary>
        public const float Past = 0.16f;

        /// <summary>
        /// Where a room's probes stand and the boxes they fill (world), floor to ceiling (all its storeys): one for a room
        /// that is about a rectangle, else one a wing of it, a long one cut along its length; every bit of its floor is in
        /// one. A corridor's bounding box is most of its storey: every room whose own picture was missing mirrored the
        /// corridor stretched over it (play of 2026-12-26). By the plan's cells: <see cref="PlanRoom.Rects"/> is what the
        /// room was drawn from, and cells change hands after that.
        /// </summary>
        public static List<(Vector3 eye, Vector3 centre, Vector3 size)> Boxes(HousePlan plan, PlanRoom room)
        {
            float floor = LevelLayout.FloorY(room.Floor);
            float height = (Mathf.Max(1, room.Levels) - 1) * LevelMetrics.FloorHeight + LevelMetrics.WallHeight;
            var parts = Parts(plan, room);
            var list = new List<(Vector3, Vector3, Vector3)>();
            foreach (var box in parts)
            {
                bool alongX = box.width >= box.height;
                float length = alongX ? box.width : box.height, across = alongX ? box.height : box.width;
                int n = length > Longest && length > 2f * across ? Mathf.CeilToInt(length / Longest) : 1;
                for (int i = 0; i < n; i++)
                {
                    float step = length / n;
                    var r = alongX ? new Rect(box.x + i * step, box.y, step, box.height) : new Rect(box.x, box.y + i * step, box.width, step);
                    // (a whole room: its free point near the middle; a part: the room's own floor nearest its middle)
                    var eye = new Vector2(room.Center.x, room.Center.z);
                    if ((parts.Count > 1 || n > 1) && !Stand(plan, room, r, out eye)) continue; // (none of its floor in it)
                    list.Add((new Vector3(eye.x, floor + EyeHeight, eye.y), new Vector3(r.center.x, floor + height * 0.5f, r.center.y),
                        new Vector3(r.width + 2f * Past, height, r.height + 2f * Past)));
                }
            }
            return list;
        }

        /// <summary>The middle of the room's cell nearest the middle of <paramref name="r"/>, one with the room all round it if there is any.</summary>
        static bool Stand(HousePlan plan, PlanRoom room, Rect r, out Vector2 at)
        {
            bool Its(int x, int z) => plan.KindAt(room.Floor, x, z) == CellKind.Room && plan.IdAt(room.Floor, x, z) == room.Id;
            at = r.center;
            float best = float.MaxValue;
            for (int x = Mathf.FloorToInt(r.xMin / HousePlan.Res); (x + 0.5f) * HousePlan.Res < r.xMax; x++)
                for (int z = Mathf.FloorToInt(r.yMin / HousePlan.Res); (z + 0.5f) * HousePlan.Res < r.yMax; z++)
                {
                    var p = new Vector2((x + 0.5f) * HousePlan.Res, (z + 0.5f) * HousePlan.Res);
                    if (p.x < r.xMin || p.y < r.yMin || !Its(x, z)) continue;
                    float far = (p - r.center).sqrMagnitude;
                    if (!Its(x - 1, z) || !Its(x + 1, z) || !Its(x, z - 1) || !Its(x, z + 1)) far += 1e4f; // (by a wall)
                    if (far >= best) continue;
                    best = far;
                    at = p;
                }
            return best < float.MaxValue;
        }

        /// <summary>A room's wings, each with the leftovers beside it (metres).</summary>
        static List<Rect> Parts(HousePlan plan, PlanRoom room)
        {
            var whole = new List<Rect> { room.Bounds };
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res) - 1, z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res) - 1;
            int nx = Mathf.CeilToInt(room.Bounds.width / HousePlan.Res) + 2, nz = Mathf.CeilToInt(room.Bounds.height / HousePlan.Res) + 2;
            var left = new bool[nx, nz];
            int cells = 0;
            for (int x = 0; x < nx; x++)
                for (int z = 0; z < nz; z++)
                    if (plan.KindAt(room.Floor, x0 + x, z0 + z) == CellKind.Room && plan.IdAt(room.Floor, x0 + x, z0 + z) == room.Id)
                    {
                        left[x, z] = true;
                        cells++;
                    }
            const float cell = HousePlan.Res * HousePlan.Res;
            if (cells * cell >= Whole * room.Bounds.width * room.Bounds.height) return whole;
            var found = new List<RectInt>();
            while (true)
            {
                var best = Largest(left, nx, nz);
                if (best.width * best.height * cell < Least || Mathf.Min(best.width, best.height) * HousePlan.Res < Narrow) break;
                found.Add(best);
                for (int x = best.xMin; x < best.xMax; x++)
                    for (int z = best.yMin; z < best.yMax; z++) left[x, z] = false;
            }
            if (found.Count == 0) return whole;
            var boxes = new List<RectInt>(found);
            foreach (var bit in LevelGeometry.Rectangles(nx, nz, (x, z) => left[x, z]))
            {
                // (to the wing that grows the least by it)
                int to = 0, least = int.MaxValue;
                for (int i = 0; i < boxes.Count; i++)
                {
                    var grown = Around(boxes[i], bit);
                    int by = grown.width * grown.height - boxes[i].width * boxes[i].height;
                    if (by < least) { least = by; to = i; }
                }
                boxes[to] = Around(boxes[to], bit);
            }
            var parts = new List<Rect>();
            Rect World(RectInt r) => new((x0 + r.x) * HousePlan.Res, (z0 + r.y) * HousePlan.Res, r.width * HousePlan.Res, r.height * HousePlan.Res);
            foreach (var b in boxes) parts.Add(World(b));
            return parts;
        }

        static RectInt Around(RectInt a, RectInt b)
        {
            int x = Mathf.Min(a.xMin, b.xMin), z = Mathf.Min(a.yMin, b.yMin);
            return new RectInt(x, z, Mathf.Max(a.xMax, b.xMax) - x, Mathf.Max(a.yMax, b.yMax) - z);
        }

        /// <summary>The largest rectangle of set cells (the row's columns as a histogram, each bar widened both ways).</summary>
        static RectInt Largest(bool[,] set, int nx, int nz)
        {
            var best = new RectInt();
            var tall = new int[nx];
            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++) tall[x] = set[x, z] ? tall[x] + 1 : 0;
                for (int x = 0; x < nx; x++)
                {
                    if (tall[x] == 0 || x > 0 && tall[x - 1] == tall[x]) continue;
                    int a = x, b = x + 1;
                    while (a > 0 && tall[a - 1] >= tall[x]) a--;
                    while (b < nx && tall[b] >= tall[x]) b++;
                    if ((b - a) * tall[x] > best.width * best.height) best = new RectInt(a, z - tall[x] + 1, b - a, tall[x]);
                }
            }
            return best;
        }

        /// <summary>
        /// How far a room's probe sees (pure): to its box's farthest corner from the eye and a little past (the far end of a
        /// long hall must not mirror black), never less than <paramref name="least"/> — no farther: each face is a whole render
        /// of what lies within it.
        /// </summary>
        public static float Sight(Vector3 eye, Vector3 centre, Vector3 size, float least = 8f)
        {
            var far = new Vector3(Mathf.Abs(eye.x - centre.x) + size.x * 0.5f, Mathf.Abs(eye.y - centre.y) + size.y * 0.5f, Mathf.Abs(eye.z - centre.z) + size.z * 0.5f);
            return Mathf.Max(least, far.magnitude + 1f);
        }

        /// <summary>
        /// How much of its picture a room shows: it follows the room's lamps down at once (never up: a brighter room needs a
        /// new picture). A room whose lamps go out mirrors nothing until it is taken dark. A picture taken dark is shown as it
        /// is: without one the room's glass and steel mirrored whatever other room's box they stood in.
        /// </summary>
        public static float Share(float lampsNow, float lampsThen) => lampsThen <= 0.001f ? 1f : Mathf.Clamp01(lampsNow / lampsThen);

        /// <summary>From this smoothness a surface mirrors its room.</summary>
        public const float MirrorFrom = 0.6f;
        /// <summary>From this much metal a surface mirrors its room whatever its smoothness (metal has no colour but what it mirrors).</summary>
        public const float MirrorMetal = 0.5f;

        /// <summary>
        /// Whether a material shows its room's picture at all. Matt things do not: on them the picture was no reflection,
        /// only a veil of light at glancing angles and grain — every bump of the relief mirrored another bit of the room.
        /// </summary>
        public static bool Mirrors(float smoothness, float metal) => smoothness >= MirrorFrom || metal >= MirrorMetal;

        /// <summary>
        /// From this share of its map being gloss or metal a material of many parts in one map (a robot, a guard) mirrors its
        /// room, though it is matt on the whole: Stealth/Lit lets only those pixels do it (SurfaceLighting.hlsl,
        /// STEALTH_MIRROR_BY_PIXEL). By the average alone a robot's bare steel was black wherever the screen had nothing for it.
        /// </summary>
        public const float MirrorPart = 0.05f;

        /// <summary>
        /// Whether a lamp lights what a probe's picture shows (pure): its light reaches within the probe's sight of its eye.
        /// The lamps the shadow budget hides are lit for such a picture (<see cref="LightBudget"/>).
        /// </summary>
        public static bool Reaches(Vector3 lamp, float range, Vector3 eye, float sight) => (lamp - eye).sqrMagnitude <= (range + sight) * (range + sight);

        /// <summary>A probe with a picture is on only this near the camera, metres (the pipeline's probe atlas: see RoomProbeField).</summary>
        public const float ShowWithin = 22f;

        /// <summary>Whether a probe with a picture is on, <paramref name="distance"/> metres from the camera to its box (pure).</summary>
        public static bool Shown(float distance) => distance <= ShowWithin;

        /// <summary>
        /// How far a probe's box is from the camera for being on: a storey up or down counts <see cref="Storey"/> times its
        /// metres — its rooms are seen through a stairwell or an atrium only, and the atlas holds 64.
        /// </summary>
        public static float Away(Bounds box, Vector3 camera)
        {
            var near = box.ClosestPoint(camera) - camera;
            near.y *= Storey;
            return near.magnitude;
        }
        const float Storey = 5f;

        /// <summary>A probe on stays on this much farther than <see cref="ShowWithin"/>, metres: one at the edge no longer goes in and out of the pipeline's probe atlas (a long frame each time) as the camera walks.</summary>
        public const float KeepWithin = 4f;

        /// <summary>Whether a probe is used, held on a little longer once it is (<see cref="KeepWithin"/>).</summary>
        public static bool Shown(float distance, bool on) => distance <= ShowWithin + (on ? KeepWithin : 0f);

        /// <summary>Seconds after a house is built before its rooms' pictures are taken (its lamps have come on).</summary>
        public const float PrimeAfter = 0.5f;

        /// <summary>How long those pictures wait for the house to be merged and its bounce light solved, seconds (a big house: a few).</summary>
        public const float ReadyWithin = 90f;

        /// <summary>The views of a probe's picture.</summary>
        public const int Faces = 6;

        /// <summary>A picture the engine has not finished in this long is not waited for any more, seconds (a window it does not draw).</summary>
        public const float TakeWithin = 3f;

        /// <summary>
        /// Whether the next room may be taken after this one: its views are all drawn (the engine blurs it by itself after
        /// that); the <paramref name="last"/> one is waited for to its end, none longer than <see cref="TakeWithin"/> (pure).
        /// </summary>
        public static bool NextMayStart(int facesDrawn, bool busy, bool last, float took) => !busy || took >= TakeWithin || !last && facesDrawn >= Faces;

        /// <summary>Whether a picture is stale: the lamps burn differently from when it was taken.</summary>
        public static bool Stale(float lampsNow, float lampsThen) => Mathf.Abs(lampsNow - lampsThen) > Changed * Mathf.Max(lampsNow, lampsThen, 0.02f);

        /// <summary>One probe as the chooser sees it.</summary>
        public struct State
        {
            /// <summary>Metres from the camera to the probe's box (0 inside it).</summary>
            public float Distance { get; init; }
            /// <summary>Whether it has a picture at all.</summary>
            public bool Taken { get; init; }
            /// <summary>Its lamps changed since.</summary>
            public bool Stale { get; init; }
            /// <summary>Seconds since its picture was taken.</summary>
            public float Age { get; init; }
        }

        /// <summary>
        /// Which probe to take next, or −1: within <see cref="Reach"/> — one with no picture yet, then a stale one (the
        /// nearest first), then the one the camera stands in when its picture is old.
        /// </summary>
        public static int Next(IReadOnlyList<State> probes)
        {
            int best = -1;
            float bestRank = float.MaxValue;
            for (int i = 0; i < probes.Count; i++)
            {
                var p = probes[i];
                if (p.Distance > Reach) continue;
                float rank;
                if (!p.Taken) rank = p.Distance;
                else if (p.Stale) rank = 1000f + p.Distance;
                else if (p.Distance <= 0f && p.Age >= RefreshEvery) rank = 2000f - p.Age;
                else continue;
                if (rank < bestRank) { bestRank = rank; best = i; }
            }
            return best;
        }
    }
}
