using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The car gets into the tunnels it is meant for: the whole hull of the van, driving forward only at the speed one takes a
    /// turn at, from the way in to every open tunnel of the halls the sewers roll, and from the camp's bay, with room to spare
    /// on every side. A bigger car (or a narrower tunnel, a smaller lock) that makes the turns a matter of luck fails here:
    /// a graze stops the car (Car.Bump).
    /// </summary>
    public class CarTurnTests
    {
        /// <summary>The speed a tunnel is turned into at, m/s, and about the room the hull keeps from walls and columns all the way, metres.</summary>
        const float Speed = 4f, Room = 1f;
        /// <summary>The walls' map: its step, metres, and how far past the hall it goes.</summary>
        const float Step = 0.125f, Past = 12f;
        /// <summary>
        /// The search: how far it drives at a time, the places and headings it tells apart. A drive on the full lock has to turn
        /// the car past two headings at least (8° on 4.4 m, 3° each): one that stays in its own heading loses the turns.
        /// </summary>
        const float Drive = 0.6f, Place = 0.3f;
        const int Headings = 120;
        static readonly float[] s_Locks = { 0f, 0.5f, -0.5f, 1f, -1f };

        [Test]
        public void TheWholeVanDrivesIntoEveryTunnelWithRoomToSpare()
        {
            var hull = AssetDatabase.LoadAssetAtPath<Car>("Assets/_Game/Prefabs/Vehicles/Van.prefab").Hull;
            var middle = hull.transform.localPosition + hull.center;
            var car = new Rect(middle.z - hull.size.z / 2f, middle.x - hull.size.x / 2f, hull.size.z, hull.size.x); // (x — along the car, y — across it)
            for (int seed = 1; seed <= 4; seed++)
                for (int depth = 0; depth < 2; depth++)
                    EveryTunnelIsReached(SewerPlan.Make(seed * 7919, depth), false, car, $"seed {seed * 7919}, sewer {depth}");
            EveryTunnelIsReached(SewerPlan.Make(7, -1), true, car, "the camp");
        }

        static void EveryTunnelIsReached(SewerPlan plan, bool camp, Rect car, string where)
        {
            var missed = Missed(plan, camp, car, Room);
            Assert.IsEmpty(missed, $"{where}: the van does not get into these mouths forward with {Room} m round it");
        }

        /// <summary>The open tunnels' mouths the car does not get into (a search over places and headings, always forward).</summary>
        static List<int> Missed(SewerPlan plan, bool camp, Rect car, float room)
        {
            var hall = plan.Hall;
            var walls = new Walls(hall, camp);
            var driven = new CarPhysics(new CarSettings());
            float radius = driven.Settings.Wheelbase / Mathf.Tan(driven.SteerLimit(Speed) * Mathf.Deg2Rad);
            var outline = Outline(car);
            var left = hall.Tunnels.ToList();
            var seen = new HashSet<(int, int, int)>();
            var open = new Queue<(Vector2 at, float heading)>();
            open.Enqueue((new Vector2(camp ? plan.CarX - plan.HubX : -7f, 0f), 0f));
            while (open.Count > 0 && left.Count > 0)
            {
                var (at, heading) = open.Dequeue();
                int turn = Mathf.RoundToInt(Mathf.Repeat(heading, 2f * Mathf.PI) / (2f * Mathf.PI) * Headings) % Headings;
                if (!seen.Add((Mathf.RoundToInt(at.x / Place), Mathf.RoundToInt(at.y / Place), turn))) continue;
                left.RemoveAll(m =>
                {
                    var q = InMouth(hall, m, at);
                    var side = hall.MouthSide(m).side;
                    return q.x > 5f && Mathf.Abs(q.y) < SewerLocation.BranchHalf && Mathf.Cos(heading) * side.x + Mathf.Sin(heading) * side.y > 0.98f;
                });
                foreach (float lock01 in s_Locks)
                {
                    float by = lock01 * Drive / radius;
                    var way = new Vector2(Mathf.Cos(heading + by / 2f), Mathf.Sin(heading + by / 2f));
                    var to = at + way * Drive;
                    if (walls.Clear(to, heading + by, outline, room)) open.Enqueue((to, heading + by));
                }
            }
            return left;
        }

        /// <summary>Points round the car's outline, in its own frame (x ahead).</summary>
        static Vector2[] Outline(Rect car)
        {
            var points = new List<Vector2>();
            for (int i = 0; i <= 14; i++)
                foreach (float y in new[] { car.yMin, car.yMax }) points.Add(new Vector2(Mathf.Lerp(car.xMin, car.xMax, i / 14f), y));
            for (int i = 1; i < 5; i++)
                foreach (float x in new[] { car.xMin, car.xMax }) points.Add(new Vector2(x, Mathf.Lerp(car.yMin, car.yMax, i / 5f)));
            return points.ToArray();
        }

        /// <summary>A point of the hall (x, z) in a mouth's own frame: x into the tunnel, y across it.</summary>
        static Vector2 InMouth(SewerHall hall, int mouth, Vector2 at)
        {
            var side = hall.MouthSide(mouth).side;
            var from = hall.Mouths[mouth].position;
            float dx = at.x - from.x, dz = at.y - from.z;
            return new Vector2(dx * side.x + dz * side.y, dz * side.x - dx * side.y);
        }

        /// <summary>How far every place of a hall, its open tunnels and the way in is from the nearest wall or column.</summary>
        sealed class Walls
        {
            readonly float m_X0, m_Z0;
            readonly int m_NX, m_NZ;
            readonly float[] m_Far;

            internal Walls(SewerHall hall, bool camp)
            {
                m_X0 = camp ? 0f : -Past;
                m_Z0 = hall.MinZ - Past;
                m_NX = Mathf.CeilToInt((hall.MaxX + Past - m_X0) / Step);
                m_NZ = Mathf.CeilToInt((hall.MaxZ + Past - m_Z0) / Step);
                m_Far = new float[m_NX * m_NZ];
                for (int i = 0; i < m_NX; i++)
                    for (int k = 0; k < m_NZ; k++)
                        m_Far[i * m_NZ + k] = IsFree(hall, camp, new Vector2(m_X0 + i * Step, m_Z0 + k * Step)) ? 99f : 0f;
                // two sweeps spread the distances over the map
                for (int i = 0; i < m_NX; i++) for (int k = 0; k < m_NZ; k++) Near(i, k, -1);
                for (int i = m_NX - 1; i >= 0; i--) for (int k = m_NZ - 1; k >= 0; k--) Near(i, k, 1);
            }

            void Near(int i, int k, int d)
            {
                float across = Step * 1.41421f;
                float near = Mathf.Min(Mathf.Min(Far(i + d, k) + Step, Far(i, k + d) + Step), Mathf.Min(Far(i + d, k + d), Far(i + d, k - d)) + across);
                if (near < m_Far[i * m_NZ + k]) m_Far[i * m_NZ + k] = near;
            }

            float Far(int i, int k) => i < 0 || k < 0 || i >= m_NX || k >= m_NZ ? 0f : m_Far[i * m_NZ + k];

            static bool IsFree(SewerHall hall, bool camp, Vector2 at)
            {
                foreach (var c in hall.Columns)
                {
                    var middle = SewerHall.Corner(c);
                    if (Mathf.Abs(at.x - middle.x) < SewerHall.ColumnHalf && Mathf.Abs(at.y - middle.z) < SewerHall.ColumnHalf) return false;
                }
                // (a cell inside its walls: SewerHall.CellRect has them in)
                if (hall.Cells.Contains(new Vector2Int(Mathf.FloorToInt((at.x - SewerHall.Wall) / SewerHall.Cell), Mathf.FloorToInt(at.y / SewerHall.Cell + 0.5f)))) return true;
                if (!camp && at.x < SewerHall.Wall + Step && Mathf.Abs(at.y) < SewerHall.IncomingHalf - 0.5f) return true; // (the way in, inside its brick)
                foreach (int m in hall.Tunnels)
                {
                    var q = InMouth(hall, m, at);
                    if (q.x > -SewerHall.Wall - Step && Mathf.Abs(q.y) < SewerLocation.BranchHalf - SewerLocation.BranchRibs) return true;
                }
                return false;
            }

            /// <summary>Every point of the outline, with the car there heading so (radians), is at least this far from anything solid.</summary>
            internal bool Clear(Vector2 at, float heading, Vector2[] outline, float room)
            {
                float c = Mathf.Cos(heading), s = Mathf.Sin(heading);
                foreach (var p in outline)
                    if (Far(Mathf.RoundToInt((at.x + p.x * c - p.y * s - m_X0) / Step), Mathf.RoundToInt((at.y + p.x * s + p.y * c - m_Z0) / Step)) < room) return false;
                return true;
            }
        }
    }
}
