using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>A thing lying in the car, on its floor or on a shelf over it: what it is, where (the floor's frame, cm) and which way it lies.</summary>
    public struct CargoItem : System.IEquatable<CargoItem>
    {
        public byte Shape, Color;
        /// <summary>Its middle on the floor, cm in the floor's frame (<see cref="Car.Bed"/>: x across, z along).</summary>
        public short X, Z;
        /// <summary>Its turn about the up axis, in 256ths of a turn (<see cref="Cargo.YawOf"/>).</summary>
        public byte Yaw;
        /// <summary>How high over the floor what it lies on is, cm (<see cref="CargoArea.Up"/>): 0 the floor, else a shelf's board.</summary>
        public byte Up;

        public bool Equals(CargoItem o) => Shape == o.Shape && Color == o.Color && X == o.X && Z == o.Z && Yaw == o.Yaw && Up == o.Up;

        public int Value => ItemCatalog.Value(Shape, Color);

        /// <summary>Where it lies, cm in the floor's frame: x across, y up, z along.</summary>
        public Vector3 Spot => new(X, Up, Z);

        /// <summary>Packed for the network (one number per item).</summary>
        public ulong Pack() => Shape | (ulong)Color << 8 | (ulong)(ushort)X << 16 | (ulong)(ushort)Z << 32 | (ulong)Yaw << 48 | (ulong)Up << 56;

        public static CargoItem Unpack(ulong v) => new()
        {
            Shape = (byte)(v & 0xFF), Color = (byte)(v >> 8 & 0xFF), X = (short)(ushort)(v >> 16 & 0xFFFF), Z = (short)(ushort)(v >> 32 & 0xFFFF),
            Yaw = (byte)(v >> 48 & 0xFF), Up = (byte)(v >> 56 & 0xFF),
        };
    }

    /// <summary>A place in the car things may lie on: a stretch of its floor, or a shelf's board over it.</summary>
    [System.Serializable]
    public struct CargoArea
    {
        [Tooltip("Its stretch in the floor's frame, cm: x across, y along (Car.Bed's z).")]
        public Rect Spot;
        [Tooltip("How high over the floor its top is, cm (0: the floor itself).")]
        public byte Up;
        [Tooltip("The free height over it, cm (0: up to the roof): a taller thing does not go there.")]
        public float Room;

        public CargoArea(Rect spot, byte up = 0, float room = 0f)
        {
            Spot = spot;
            Up = up;
            Room = room;
        }

        /// <summary>Whether a thing of this shape fits here: under what is over it, and no longer than the place.</summary>
        public bool Takes(byte shape)
        {
            var size = ItemCatalog.ModelSize(shape) * 100f;
            return (Room <= 0f || size.y <= Room) && size.x <= Mathf.Max(Spot.width, Spot.height);
        }

        /// <summary>
        /// The way a thing let go turned <paramref name="yaw"/> lies here: so, unless it is longer than the place is wide —
        /// then along it (a shovel across a shelf would stand out through the wall).
        /// </summary>
        public byte Along(byte shape, byte yaw)
        {
            if (ItemCatalog.ModelSize(shape).x * 100f <= Mathf.Min(Spot.width, Spot.height)) return yaw;
            // (a thing's length is its x: unturned it lies across the car)
            byte one = Cargo.YawOf(Spot.height > Spot.width ? 90f : 0f), other = (byte)(one + 128);
            return Mathf.Abs((sbyte)(byte)(yaw - one)) <= 64 ? one : other;
        }
    }

    /// <summary>
    /// What lies loose in the car (pure, unit tested): on its floor and the shelves over it, as on a room's floor — where it
    /// was let go, turned as the one who put it faced, as many as anyone puts there (the user, 2026-12-18: the grid of cells
    /// was awkward). A thing let go on another slides off to the nearest spot where it lies clear of the rest
    /// (<see cref="Settle"/>); with no clear spot left it lies over them. The places are the car's to say
    /// (<see cref="Car.Floor"/>: the van's corner behind the couch with its shelves, wherever in the van a thing was let go;
    /// the pickup's bed). Kept by the server in <see cref="Game.GameManager.Cargo"/> for the whole run and replicated to everyone.
    /// </summary>
    public sealed class Cargo
    {
        /// <summary>The grid a clear spot is looked for on, cm (geometry, not tuning).</summary>
        const float Step = 6f;

        readonly List<CargoItem> m_Items = new();

        public IReadOnlyList<CargoItem> Items => m_Items;
        public int Version { get; private set; }
        public int Count => m_Items.Count;

        public int Value
        {
            get
            {
                int v = 0;
                foreach (var i in m_Items) v += i.Value;
                return v;
            }
        }

        /// <summary>The index of this thing in the car, -1 if it is not there.</summary>
        public int IndexOf(CargoItem item) => m_Items.IndexOf(item);

        /// <summary>A turn in degrees as the floor keeps it (256ths of a turn).</summary>
        public static byte YawOf(float degrees) => (byte)Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 256f);

        /// <summary>
        /// A thing laid at the clear spot nearest to <paramref name="near"/> (cm, the floor's frame: x across, y up, z along),
        /// turned <paramref name="yaw"/>: always — the car has no end.
        /// </summary>
        public CargoItem Put(byte shape, byte color, Vector3 near, byte yaw, IReadOnlyList<CargoArea> areas)
        {
            var at = Settle(shape, near, areas, m_Items, out int on);
            var item = new CargoItem
            {
                Shape = shape, Color = color, X = (short)Mathf.RoundToInt(at.x), Z = (short)Mathf.RoundToInt(at.z),
                Yaw = on < 0 ? yaw : areas[on].Along(shape, yaw), Up = on < 0 ? (byte)0 : areas[on].Up,
            };
            m_Items.Add(item);
            Version++;
            return item;
        }

        /// <summary>Several things, the biggest first, each at the clear spot nearest to <paramref name="near"/>.</summary>
        public void PutAll(IEnumerable<(byte shape, byte color)> things, Vector3 near, IReadOnlyList<CargoArea> areas)
        {
            var order = new List<(byte shape, byte color)>(things);
            order.Sort((a, b) => ItemCatalog.Cells(b.shape).CompareTo(ItemCatalog.Cells(a.shape)));
            foreach (var (shape, color) in order) Put(shape, color, near, 0, areas);
        }

        /// <summary>How far a thing of this shape keeps the others off, cm: half its longer side on the grid's cells.</summary>
        public static float Radius(byte shape)
        {
            var size = ItemCatalog.Size(ItemCatalog.RotatedCells(shape, 0));
            return Mathf.Max(size.x, size.y) * CartGrid.Cell * 100f * 0.45f;
        }

        /// <summary>
        /// How far (cm) a place is as good as further away for its height over the floor or under the hand: a thing let go
        /// over it falls onto it (<see cref="Fall"/> of the way down counts), one that lies above the hand is not reached
        /// (<see cref="Above"/>), and to one let go aside of it a shelf is a little further than the floor (<see cref="Lift"/> of its height).
        /// </summary>
        const float Fall = 0.5f, Above = 200f, Lift = 0.2f;

        /// <summary>
        /// Where a thing let go at <paramref name="want"/> comes to lie: of the places' spots (the nearest one to it in each
        /// area that takes it and a <see cref="Step"/> grid over it, its middle at least its <see cref="Radius"/> inside the
        /// area — or on the area's middle line if it is narrower) the one that overlaps the things lying there least, the
        /// nearest of those: over a shelf the board under the hand, elsewhere the floor before the shelves. Also which area
        /// it is (<paramref name="on"/>); no areas — where it was let go, on the floor (−1).
        /// </summary>
        public static Vector3 Settle(byte shape, Vector3 want, IReadOnlyList<CargoArea> areas, IReadOnlyList<CargoItem> lying, out int on)
        {
            on = -1;
            var best = new Vector3(want.x, 0f, want.z);
            if (areas == null || areas.Count == 0) return best;
            float r = Radius(shape);
            float bestScore = float.MaxValue;
            bool fits = false;
            for (int i = 0; i < areas.Count && !fits; i++) fits = areas[i].Takes(shape);
            for (int i = 0; i < areas.Count; i++)
            {
                var area = areas[i];
                if (fits && !area.Takes(shape)) continue; // (nowhere it fits: anywhere)
                var spot = area.Spot;
                float over = Mathf.Max(0f, want.y) - area.Up;
                float height = !spot.Contains(new Vector2(want.x, want.z)) ? area.Up * Lift : over < -1f ? Above : over * Fall;
                float x0 = spot.xMin + r, x1 = spot.xMax - r, z0 = spot.yMin + r, z1 = spot.yMax - r;
                if (x0 > x1) x0 = x1 = spot.center.x;
                if (z0 > z1) z0 = z1 = spot.center.y;
                Try(new Vector2(Mathf.Clamp(want.x, x0, x1), Mathf.Clamp(want.z, z0, z1)), area.Up, height, i, ref on);
                for (float x = x0; x <= x1 + 0.01f; x += Step)
                    for (float z = z0; z <= z1 + 0.01f; z += Step)
                        Try(new Vector2(x, z), area.Up, height, i, ref on);
            }
            return best;

            void Try(Vector2 p, byte up, float height, int area, ref int at)
            {
                float overlap = 0f;
                foreach (var e in lying)
                    if (e.Up == up) overlap += Mathf.Max(0f, r + Radius(e.Shape) - Vector2.Distance(p, new Vector2(e.X, e.Z)));
                float score = overlap * 1000f + Vector2.Distance(p, new Vector2(want.x, want.z)) + height;
                if (score >= bestScore) return;
                bestScore = score;
                best = new Vector3(p.x, up, p.y);
                at = area;
            }
        }

        /// <summary>Where a thing lies in the floor's space (metres; +Y up): its middle on what it lies on, turned as it was put.</summary>
        public static (Vector3 position, Quaternion rotation) Place(CargoItem e) =>
            (new Vector3(e.X / 100f, e.Up / 100f, e.Z / 100f), Quaternion.Euler(0f, e.Yaw * 360f / 256f, 0f));

        /// <summary>Takes this thing out.</summary>
        public bool Remove(CargoItem item)
        {
            int i = m_Items.IndexOf(item);
            if (i < 0) return false;
            m_Items.RemoveAt(i);
            Version++;
            return true;
        }

        public void Clear()
        {
            if (m_Items.Count == 0) return;
            m_Items.Clear();
            Version++;
        }

        public void ApplyReplicated(IEnumerable<ulong> packed)
        {
            m_Items.Clear();
            foreach (var p in packed) m_Items.Add(CargoItem.Unpack(p));
            Version++;
        }
    }
}
