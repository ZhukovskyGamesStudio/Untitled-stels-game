using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// Where one group of furniture is laid out: its frame (u along the wall or the island, n into the room) and the batch its
    /// pieces go into, with the shapes most groups take — one piece back to the wall, one hung on it, one lying along it,
    /// a row, chairs round a table.
    /// </summary>
    internal sealed class GroupSpot
    {
        readonly WallFrame m_Frame;
        readonly PieceBatch m_Batch;
        readonly System.Random m_Rng;

        public GroupSpot(WallFrame frame, PieceBatch batch, System.Random rng)
        {
            m_Frame = frame;
            m_Batch = batch;
            m_Rng = rng;
        }

        public Vector3 O => m_Frame.O;
        public Vector3 U => m_Frame.U;
        public Vector3 N => m_Frame.N;
        public float Face => m_Frame.Face;
        public float Back => m_Frame.Back;
        public float AlongU => m_Frame.AlongU;
        public float AgainstU => m_Frame.AgainstU;
        public Vector3 P(float u, float n, float y = 0f) => m_Frame.P(u, n, y);

        public List<FurniturePiece> Pieces => m_Batch.Pieces;
        public List<Vector3> Items => m_Batch.Items;
        public List<StorageDrop> Drops => m_Batch.Drops;
        public void Add(PropKind k, Vector3 p, float yaw, bool solid = true) => m_Batch.Add(k, p, yaw, solid);
        public void Item(Vector3 p) => m_Batch.Item(p);

        /// <summary>One piece, its back to the wall; returns <paramref name="w"/>, the width the group takes.</summary>
        public float Single(PropKind k, float w)
        {
            Add(k, P(0, PropFootprints.BackOf(k)), Face);
            return w;
        }

        /// <summary>A thing on the wall (a clock, a board, a cabinet): nothing on the floor to walk into.</summary>
        public float Hung(PropKind k, float w)
        {
            Add(k, P(0, PropFootprints.BackOf(k)), Face, solid: false);
            return w;
        }

        /// <summary>A piece lying along the wall (its side to it: beds, a rowing machine, pods); returns its length.</summary>
        public float Along(PropKind k, float du = 0f)
        {
            var r = PropFootprints.FootprintOf(k);
            Add(k, P(du, r.width / 2f + WallGap), Face + 90f);
            return r.height + 0.05f;
        }

        /// <summary>A piece standing <paramref name="v"/> out from the wall (a punching bag, a globe).</summary>
        public float Out(PropKind k, float v, float w)
        {
            Add(k, P(0, v), Face);
            return w;
        }

        /// <summary>Now and then a wall clock over the group (something low); returns <paramref name="w"/>.</summary>
        public float Clock(float w)
        {
            if (m_Rng.NextDouble() < 0.3) Add(PropKind.WallClock, P(0, PropFootprints.BackOf(PropKind.WallClock)), Face, solid: false);
            return w;
        }

        /// <summary><paramref name="n"/> pieces side by side along a wall, <paramref name="step"/> apart, backs to it; returns the width.</summary>
        public float Row(PropKind k, int n, float step)
        {
            for (int i = 0; i < n; i++) Add(k, P((i - (n - 1) / 2f) * step, PropFootprints.BackOf(k)), Face);
            return n * step + 0.05f;
        }

        /// <summary>Up to four chairs round a round table at the origin, on its sides, facing it.</summary>
        public void Chairs(int n)
        {
            var sides = new[] { -N, U, N, -U };
            for (int i = 0; i < Mathf.Min(n, 4); i++)
            {
                var d = sides[i];
                Add(PropKind.Chair, O + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
            }
        }
    }
}
