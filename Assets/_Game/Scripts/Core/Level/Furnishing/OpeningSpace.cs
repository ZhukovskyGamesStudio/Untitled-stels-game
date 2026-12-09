using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Room to open doors and drawers: where every placed piece swings, so nothing new stands in the way and nothing opens into another.
    /// </summary>
    internal sealed class OpeningSpace : FurnishWorker
    {
        public OpeningSpace(FurnishSite site) : base(site) { }

        // per storey: the footprints that stand in the way of a low piece's doors and drawers / of a wall cupboard's doors,
        // and the strips the placed pieces open into (low and up on the wall)
        RectGrid[] m_LowAt, m_HighAt, m_SwingLow, m_SwingHigh;

        internal void InitOpening(int floors)
        {
            m_LowAt = new RectGrid[floors];
            m_HighAt = new RectGrid[floors];
            m_SwingLow = new RectGrid[floors];
            m_SwingHigh = new RectGrid[floors];
            for (int f = 0; f < floors; f++)
            {
                m_LowAt[f] = new RectGrid();
                m_HighAt[f] = new RectGrid();
                m_SwingLow[f] = new RectGrid();
                m_SwingHigh[f] = new RectGrid();
            }
        }

        /// <summary>A piece now stands here: what it is in the way of, and the strip it opens into.</summary>
        internal void NoteOpening(int f, PropKind k, Vector3 p, float yaw)
        {
            if (f < 0 || f >= m_LowAt.Length) return;
            var r = PropFootprints.FootAt(k, p, yaw);
            if (PropOpening.BlocksLow(k)) m_LowAt[f].Add(r);
            if (PropOpening.BlocksHigh(k)) m_HighAt[f].Add(r);
            if (PropOpening.NeedsFront(k)) (PropOpening.OpensHigh(k) ? m_SwingHigh : m_SwingLow)[f].Add(PropOpening.SwingAt(k, p, yaw));
        }

        /// <summary>After groups were taken out: the same from the furniture that is left.</summary>
        internal void RenoteOpening()
        {
            for (int f = 0; f < m_LowAt.Length; f++)
            {
                m_LowAt[f].Clear();
                m_HighAt[f].Clear();
                m_SwingLow[f].Clear();
                m_SwingHigh[f].Clear();
            }
            foreach (var p in Layout.Props) NoteOpening(LevelLayout.FloorOf(p.Position.y + 0.1f), p.Kind, p.Position, p.RotationY);
        }

        /// <summary>
        /// A group may go in: none of its pieces stands in the strip a piece already there opens into, and each of its own
        /// pieces that opens has its strip on the room's floor (its front is not to a wall), free of the furniture there and
        /// of the group's other pieces, and crossing no other piece's strip (two never open into each other).
        /// </summary>
        internal bool RoomToOpen(PlanRoom room, PieceBatch b)
        {
            int f = room.Floor;
            for (int i = 0; i < b.Pieces.Count; i++)
            {
                var p = b.Pieces[i];
                var r = PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw);
                if (PropOpening.BlocksLow(p.Kind) && m_SwingLow[f].Overlaps(r)) return false;
                if (PropOpening.BlocksHigh(p.Kind) && m_SwingHigh[f].Overlaps(r)) return false;
                if (!PropOpening.NeedsFront(p.Kind)) continue;
                bool high = PropOpening.OpensHigh(p.Kind);
                var s = PropOpening.SwingAt(p.Kind, p.Pos, p.Yaw);
                if (!Inside.OnFloor(f, room.Id, s, PropFootprints.WallClear)) return false;
                if ((high ? m_HighAt : m_LowAt)[f].Overlaps(s) || (high ? m_SwingHigh : m_SwingLow)[f].Overlaps(s)) return false;
                for (int j = 0; j < b.Pieces.Count; j++)
                {
                    if (j == i) continue;
                    var q = b.Pieces[j];
                    if (!PropOpening.BlocksOpening(p.Kind, q.Kind)) continue;
                    if (PropFootprints.FootAt(q.Kind, q.Pos, q.Yaw).Overlaps(s)) return false;
                    if (j > i && PropOpening.NeedsFront(q.Kind) && PropOpening.BlocksOpening(q.Kind, p.Kind) && PropOpening.SwingAt(q.Kind, q.Pos, q.Yaw).Overlaps(s)) return false;
                }
            }
            return true;
        }
    }
}
