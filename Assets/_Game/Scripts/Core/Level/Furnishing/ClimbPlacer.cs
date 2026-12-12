using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The room's way up to its grate, first of all its furniture (<see cref="ClimbRules"/>).
    /// </summary>
    internal sealed class ClimbPlacer : FurnishWorker
    {
        public ClimbPlacer(FurnishSite site) : base(site) { }

        /// <summary>
        /// The room's way up to its grate, first of all its furniture: the top under the grate, the step along its side, an
        /// aisle in front of the step kept free — set like any group (no overlap, the room stays walkable) or not at all.
        /// </summary>
        internal void Climb(PlanRoom room)
        {
            if (!Climbs.TryGetValue(room.Id, out var c)) return;
            // (none in the intensive care: nothing of its own is chest-high to stand on, and a shelf and a doctor's wooden desk
            // read as a generic room; its grate stays without a way up — LevelGenerator drops the climb)
            if (room.Type == RoomType.IntensiveCare) return;
            foreach (bool flip in new[] { false, true })
            {
                var pieces = ClimbRules.ClimbPieces(room.Type, c.under, c.side, flip, Layout.PlanKind);
                var b = new PieceBatch();
                foreach (var (kind, pos, yaw) in pieces) b.Add(kind, pos, yaw);
                if (!Placer.TryCommit(room, b, 0.0f)) continue;
                foreach (var (_, pos, _) in pieces) Layout.ClimbPieces.Add(pos);
                var step = pieces[pieces.Count - 1].pos;
                Keep(room.Floor, step + c.side * 0.5f - Vector3.one * 0.55f, step + c.side * 1.5f + Vector3.one * 0.55f); // the aisle to climb from
                return;
            }
        }
    }
}
