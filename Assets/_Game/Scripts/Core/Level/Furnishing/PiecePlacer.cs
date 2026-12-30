using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// Commits a group of pieces only if every one stands on the room's floor, clear of everything else, out of the
    /// windows, doors and walkways, and the room stays walkable; and puts single pieces where it is told.
    /// </summary>
    internal sealed class PiecePlacer : FurnishWorker
    {
        public PiecePlacer(FurnishSite site) : base(site) { }

        /// <summary>(The trace's: which kept rectangle a footprint lies on — its size and middle.)</summary>
        string KeptAt(int floor, Rect r)
        {
            var hit = new List<Rect>();
            KeepClear[floor].Query(r, hit);
            foreach (var k in hit)
                if (k.Overlaps(r)) return $"[{k.width:0.0}x{k.height:0.0} at {k.center.x:0.0},{k.center.y:0.0}]";
            return "[?]";
        }

        internal bool Clear(int floor, Rect r, float gap)
        {
            var g = Grow(r, gap);
            if (Taken[floor].Overlaps(g)) return false;
            if (KeepClear[floor].Overlaps(r)) return false;
            return true;
        }

        /// <summary>Commits a batch if every solid piece stands on the room's floor and clear of everything else.</summary>
        internal bool TryCommit(PlanRoom room, PieceBatch b, float gap = 0.04f, float aisle = 0f, Vector3? front = null, float ahead = Aisle)
        {
            int f = room.Floor;
            if (HasFridge && b.Pieces.Exists(p => p.Kind == PropKind.Fridge)) return WalkReport.No("a second fridge"); // one fridge a kitchen
            var rects = CommitRects;
            rects.Clear();
            // windows: a tall piece in front of one fails the group; a thing hung on the wall there is left out of it
            // (the kitchen run stays, its cupboards over the window do not) unless the group is only that
            if (Windows != null)
                for (int i = b.Pieces.Count - 1; i >= 0; i--)
                {
                    var p = b.Pieces[i];
                    bool tall = PropFootprints.Tall.Contains(p.Kind), hangs = PropFootprints.OnWall.Contains(p.Kind);
                    if ((!tall && !hangs) || !Windows[f].Overlaps(PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw))) continue;
                    // (a bed's curtain runs on a ceiling track: over a window it is left out, not the bed with it)
                    if (tall && p.Kind is PropKind.BedCurtain or PropKind.BedCurtainOpen && room.Type is RoomType.IntensiveCare or RoomType.Ward && i > 0) { b.Pieces.RemoveAt(i); continue; }
                    if (tall || i == 0) return WalkReport.No("before a window");
                    b.Pieces.RemoveAt(i);
                }
            // what the house would not have (a hospital's arcade machine, its robot arm)
            // (the vault is the vault whatever the room was: its cash shelves, boxes and gold stand in a hospital's lab too)
            if (room.Id != Layout.VaultRoom)
                foreach (var p in b.Pieces)
                    if (!PropBelonging.Belongs(Layout.PlanKind, p.Kind) || !PropBelonging.BelongsIn(Layout.PlanKind, room.Type, p.Kind)
                        || (Layout.InBasement(room) && !PropBelonging.InBasement(p.Kind))) return WalkReport.No("does not belong here");
            // one water cooler, one clock… per room
            foreach (var p in b.Pieces)
            {
                int cap = PropBelonging.CapOf(p.Kind);
                if (cap == int.MaxValue) continue;
                if (p.Kind == PropKind.AdvancedPc && room.Type == RoomType.IntensiveCare) cap = 2; // (the bays' nurse station: two workstations back to back)
                if (p.Kind == PropKind.SortingTable && room.Type == RoomType.Archive) cap = 2; // (the vent climb's step besides the one in the middle)
                int n = RoomCounts.TryGetValue(p.Kind, out int have) ? have : 0;
                foreach (var q in b.Pieces) if (q.Kind == p.Kind) n++;
                if (n > cap * CapScale) return WalkReport.No("over the room's cap");
            }
            foreach (var p in b.Pieces)
            {
                // a thing hung on the wall (cupboards, a dart board, foam): nothing to walk into, but never over a doorway
                if (!p.Solid)
                {
                    var hung = PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw);
                    if (KeepClear[f].Overlaps(Grow(hung, 0.06f)) || Taken[f].Overlaps(Grow(hung, -0.02f))) return WalkReport.No("hung over a doorway or a piece"); // a thin thing: a margin round it
                    if (!Inside.OnFloor(f, room.Id, PropFootprints.HungSpan(p.Kind, p.Pos, p.Yaw), PropFootprints.WallClear)) return WalkReport.No("hung off the wall's end"); // its ends off the side walls
                    continue;
                }
                var r = PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw);
                if (!Inside.OnFloor(f, room.Id, r, PropFootprints.WallClear)) return WalkReport.No("off the room's floor");
                if (!Clear(f, r, gap)) return WalkReport.No(!WalkReport.TraceRefusals ? null : KeepClear[f].Overlaps(r) ? $"{p.Kind} on a kept spot {KeptAt(f, r)}" : $"{p.Kind} on a piece");
                if (front is Vector3 n)
                {
                    // a walkway in front of a group along a wall: nothing placed there already, and still the room's floor
                    var way = Rect.MinMaxRect(Mathf.Min(r.xMin, r.xMin + n.x * ahead), Mathf.Min(r.yMin, r.yMin + n.z * ahead),
                                              Mathf.Max(r.xMax, r.xMax + n.x * ahead), Mathf.Max(r.yMax, r.yMax + n.z * ahead));
                    if (Taken[f].Overlaps(way)) return WalkReport.No("a piece in its walkway");
                }
                rects.Add(r);
            }
            if (aisle > 0f && rects.Count > 0)
            {
                var all = rects[0];
                foreach (var r in rects) all = Union(all, r);
                // an aisle to the other furniture and most of one to the walls; the kept spots (a doorway's own depth,
                // the square a patrol stands on) only need a step: an aisle more around them kept every table out of
                // a room under 7 × 5 m
                if (Taken[f].Overlaps(Grow(all, aisle)) || KeepClear[f].Overlaps(Grow(all, 0.3f)) || !Inside.OnFloor(f, room.Id, all, aisle * 0.7f)) return WalkReport.No("no aisle round it");
            }
            if (!Openings.RoomToOpen(room, b)) return WalkReport.No("no room to open"); // doors and drawers: room to open, nothing put in the way of those already there
            if (rects.Count > 0 && !Walker.StaysWalkable(room, rects)) return WalkReport.No("cuts the room's walk");
            // pieces of one group may touch each other, but not other groups
            int group = GroupCount++;
            foreach (var p in b.Pieces)
            {
                Layout.Props.Add(new PropPlacement { Kind = p.Kind, Position = p.Pos, RotationY = p.Yaw });
                GroupOf.Add(group);
                RoomCounts[p.Kind] = (RoomCounts.TryGetValue(p.Kind, out int have) ? have : 0) + 1;
                Taken[f].Add(PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw)); // hung and standing-on things too: nothing else goes under or into them
                Openings.NoteOpening(f, p.Kind, p.Pos, p.Yaw);
                if (p.Solid && PropFootprints.InTheWay(p.Kind)) Solid[f].Add(PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw));
            }
            foreach (var i in b.Items) { Layout.ItemSpots.Add(i); ItemGroup.Add(group); }
            if (room.Id == Layout.StorageRoom) Layout.StorageDrops.AddRange(b.Drops);
            foreach (var p in b.Pieces)
            {
                HasFridge |= p.Kind == PropKind.Fridge;
                HasTable |= p.Kind is PropKind.RoundTable or PropKind.BarCounter;
            }
            return true;
        }

        /// <summary>
        /// Under every high vent, on both sides: an ordinary desk against the wall (the players climb it to reach the duct —
        /// furniture that happens to stand there, not a staircase someone built). Never removed by the walkability check;
        /// the space in front of it stays free so nothing blocks the climb.
        /// </summary>
        public void PlaceVentDesks()
        {
            float face = LevelMetrics.WallThickness / 2f;
            foreach (var d in Layout.Doorways)
            {
                if (!d.High) continue;
                var across = d.Rotation * Vector3.forward;
                foreach (float side in new[] { -1f, 1f })
                {
                    var n = across * side;
                    var room = Plan.RoomAt(d.Position + n * (face + WallGap + PropFootprints.Foot[PropKind.Desk].height / 2f) + Vector3.up * 0.1f);
                    if (room == null) continue;
                    // (a hospital's medical room has no office desk with its PC: the doctor's desk, as high, stands there)
                    var kind = PropBelonging.BelongsIn(Layout.PlanKind, room.Type, PropKind.Desk) ? PropKind.Desk : PropKind.DoctorDesk;
                    float half = PropFootprints.Foot[kind].height / 2f;
                    var pos = d.Position + n * (face + WallGap + half);
                    float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg; // its front (+Z) to the room, its back to the wall
                    Put(room, kind, pos, yaw);
                    Keep(d.Floor, pos + n * half - d.Rotation * Vector3.right * 0.9f, pos + n * (half + LevelMetrics.VentDeskAisle) + d.Rotation * Vector3.right * 0.9f);
                }
            }
        }

        public void Put(PlanRoom room, PropKind k, Vector3 p, float yaw)
        {
            Layout.Props.Add(new PropPlacement { Kind = k, Position = p, RotationY = yaw });
            GroupOf.Add(-1);
            Taken[room.Floor].Add(PropFootprints.FootAt(k, p, yaw));
            Openings.NoteOpening(room.Floor, k, p, yaw);
            if (PropFootprints.InTheWay(k)) Solid[room.Floor].Add(PropFootprints.FootAt(k, p, yaw));
        }
    }
}
