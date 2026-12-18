using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>A thing lying on the car's floor: what it is, where (the floor's frame, cm) and which way it lies.</summary>
    public struct CargoItem : System.IEquatable<CargoItem>
    {
        public byte Shape, Color;
        /// <summary>Its middle on the floor, cm in the floor's frame (<see cref="Car.Bed"/>: x across, z along).</summary>
        public short X, Z;
        /// <summary>Its turn about the up axis, in 256ths of a turn (<see cref="Cargo.YawOf"/>).</summary>
        public byte Yaw;

        public bool Equals(CargoItem o) => Shape == o.Shape && Color == o.Color && X == o.X && Z == o.Z && Yaw == o.Yaw;

        public int Value => ItemCatalog.Value(Shape, Color);

        /// <summary>Its middle on the floor, cm.</summary>
        public Vector2 Spot => new(X, Z);

        /// <summary>Packed for the network (one number per item).</summary>
        public ulong Pack() => Shape | (ulong)Color << 8 | (ulong)(ushort)X << 16 | (ulong)(ushort)Z << 32 | (ulong)Yaw << 48;

        public static CargoItem Unpack(ulong v) => new()
        {
            Shape = (byte)(v & 0xFF), Color = (byte)(v >> 8 & 0xFF), X = (short)(ushort)(v >> 16 & 0xFFFF), Z = (short)(ushort)(v >> 32 & 0xFFFF),
            Yaw = (byte)(v >> 48 & 0xFF),
        };
    }

    /// <summary>
    /// The car's floor (pure, unit tested): things lie on it loose, as on a room's floor — where they were let go, turned
    /// as the one who put them faced, as many as anyone puts there (the user, 2026-12-18: the grid of cells was awkward).
    /// A thing let go on another slides off to the nearest spot of the floor where it lies clear of the rest
    /// (<see cref="Settle"/>); with no clear spot left it lies over them. The floor is the car's to say
    /// (<see cref="Car.FloorAreas"/>: rectangles clear of the seats, the workbench, the crates and Linus's cushion). Kept by
    /// the server in <see cref="Game.GameManager.Cargo"/> for the whole run and replicated to everyone.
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

        /// <summary>The index of this thing on the floor, -1 if it is not there.</summary>
        public int IndexOf(CargoItem item) => m_Items.IndexOf(item);

        /// <summary>A turn in degrees as the floor keeps it (256ths of a turn).</summary>
        public static byte YawOf(float degrees) => (byte)Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 256f);

        /// <summary>
        /// A thing onto the floor at the clear spot nearest to <paramref name="near"/> (cm, the floor's frame), turned
        /// <paramref name="yaw"/>: always — the floor has no end.
        /// </summary>
        public CargoItem Put(byte shape, byte color, Vector2 near, byte yaw, IReadOnlyList<Rect> floor)
        {
            var at = Settle(shape, near, floor, m_Items);
            var item = new CargoItem { Shape = shape, Color = color, X = (short)Mathf.RoundToInt(at.x), Z = (short)Mathf.RoundToInt(at.y), Yaw = yaw };
            m_Items.Add(item);
            Version++;
            return item;
        }

        /// <summary>Several things, the biggest first, each at the clear spot nearest to <paramref name="near"/>.</summary>
        public void PutAll(IEnumerable<(byte shape, byte color)> things, Vector2 near, IReadOnlyList<Rect> floor)
        {
            var order = new List<(byte shape, byte color)>(things);
            order.Sort((a, b) => ItemCatalog.Cells(b.shape).CompareTo(ItemCatalog.Cells(a.shape)));
            foreach (var (shape, color) in order) Put(shape, color, near, 0, floor);
        }

        /// <summary>How far a thing of this shape keeps the others off, cm: half its longer side on the grid's cells.</summary>
        public static float Radius(byte shape)
        {
            var size = ItemCatalog.Size(ItemCatalog.RotatedCells(shape, 0));
            return Mathf.Max(size.x, size.y) * CartGrid.Cell * 100f * 0.45f;
        }

        /// <summary>
        /// Where a thing let go at <paramref name="want"/> comes to lie: of the floor's spots (the nearest one to it in each
        /// area and a <see cref="Step"/> grid over it, its middle at least its <see cref="Radius"/> inside the area — or the
        /// area's middle line if it is narrower) the one that overlaps the things lying there least, the nearest of those;
        /// no floor — where it was let go.
        /// </summary>
        public static Vector2 Settle(byte shape, Vector2 want, IReadOnlyList<Rect> floor, IReadOnlyList<CargoItem> lying)
        {
            if (floor == null || floor.Count == 0) return want;
            float r = Radius(shape);
            var best = want;
            float bestScore = float.MaxValue;
            foreach (var area in floor)
            {
                float x0 = area.xMin + r, x1 = area.xMax - r, z0 = area.yMin + r, z1 = area.yMax - r;
                if (x0 > x1) x0 = x1 = area.center.x;
                if (z0 > z1) z0 = z1 = area.center.y;
                Try(new Vector2(Mathf.Clamp(want.x, x0, x1), Mathf.Clamp(want.y, z0, z1)));
                for (float x = x0; x <= x1 + 0.01f; x += Step)
                    for (float z = z0; z <= z1 + 0.01f; z += Step)
                        Try(new Vector2(x, z));
            }
            return best;

            void Try(Vector2 p)
            {
                float overlap = 0f;
                foreach (var e in lying)
                    overlap += Mathf.Max(0f, r + Radius(e.Shape) - Vector2.Distance(p, e.Spot));
                float score = overlap * 1000f + Vector2.Distance(p, want);
                if (score < bestScore) { bestScore = score; best = p; }
            }
        }

        /// <summary>Where a thing lies in the floor's space (metres; +Y up): its middle on the floor, turned as it was put.</summary>
        public static (Vector3 position, Quaternion rotation) Place(CargoItem e) =>
            (new Vector3(e.X / 100f, 0f, e.Z / 100f), Quaternion.Euler(0f, e.Yaw * 360f / 256f, 0f));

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
